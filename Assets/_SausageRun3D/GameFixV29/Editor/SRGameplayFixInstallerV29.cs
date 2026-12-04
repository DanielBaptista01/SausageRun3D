#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.GameFixV29;

public sealed class SRGameplayFixInstallerV29 : EditorWindow
{
    private const string Root = "Assets/_SausageRun3D/GameFixV29";
    private const string BackupDir = Root + "/SceneBackups";
    private Transform scooby;
    private MonoBehaviour challenge;
    private MonoBehaviour hang;
    private GameObject ball;
    private Transform lid;
    private MonoBehaviour lidState;
    private MonoBehaviour hud;
    private string counterMember = "";
    private string hangMember = "";
    private string lidMember = "";
    private bool includeAllHangMarkers = true;
    private bool debug;
    private Vector2 scroll;
    private string report = "Clique em 1 - DIAGNOSTICAR. Nenhum objeto sera modificado.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/29 - HUD biscoitos + Q pendurar + sons")]
    private static void Open() { GetWindow<SRGameplayFixInstallerV29>("Gameplay V29"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | CORRECOES V29", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Corrige a leitura real de biscoitos, exibe Q perto de bordas penduraveis e restaura os sons de coletar biscoito/bolinha e fechar tampa. Mantem controles e gameplay originais.", MessageType.Info);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        challenge = (MonoBehaviour)EditorGUILayout.ObjectField("DesafioBiscoitos", challenge, typeof(MonoBehaviour), true);
        counterMember = EditorGUILayout.TextField("Campo contador (se souber)", counterMember);
        hud = (MonoBehaviour)EditorGUILayout.ObjectField("HUD V27", hud, typeof(MonoBehaviour), true);
        ball = (GameObject)EditorGUILayout.ObjectField("Bolinha coletavel", ball, typeof(GameObject), true);
        hang = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyPendurar", hang, typeof(MonoBehaviour), true);
        hangMember = EditorGUILayout.TextField("Campo pode pendurar", hangMember);
        includeAllHangMarkers = EditorGUILayout.ToggleLeft("Detectar marcadores BordaPenduravel (fallback 3D)", includeAllHangMarkers);
        lid = (Transform)EditorGUILayout.ObjectField("Pivo da tampa (opcional)", lid, typeof(Transform), true);
        lidState = (MonoBehaviour)EditorGUILayout.ObjectField("Script de abertura do bau (opcional)", lidState, typeof(MonoBehaviour), true);
        lidMember = EditorGUILayout.TextField("Campo tampa aberta (opcional)", lidMember);
        debug = EditorGUILayout.ToggleLeft("Logar eventos para teste", debug);
        EditorGUILayout.Space(5);
        if (GUILayout.Button("1 - DIAGNOSTICAR FONTES E EVENTOS", GUILayout.Height(32))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR V29 NA CENA", GUILayout.Height(32))) Install();
        if (GUILayout.Button("3 - VALIDAR A INSTALACAO", GUILayout.Height(32))) Validate();
        if (GUILayout.Button("4 - REVERTER SOMENTE A V29", GUILayout.Height(32))) Revert();
        if (EditorApplication.isPlaying)
        {
            EditorGUILayout.LabelField("Teste isolado de WAV (nao comprova interacao)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Biscoito")) Test(0);
            if (GUILayout.Button("Bolinha")) Test(1);
            if (GUILayout.Button("Fechar bau")) Test(2);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }

    private static bool IsType(MonoBehaviour mb, string name) { return mb && mb.GetType().Name == name; }

    private static MonoBehaviour FindFirstComponent(string typeName)
    {
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
                if (IsType(mb, typeName)) return mb;
        return null;
    }

    private static List<GameObject> FindObjectsWithComponent(string typeName)
    {
        var result = new List<GameObject>();
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
                if (IsType(mb, typeName)) { result.Add(go); break; }
        return result;
    }

    private static List<Transform> FindHangMarkers()
    {
        var list = new List<Transform>();
        foreach (GameObject go in FindObjectsWithComponent("BordaPenduravel"))
            if (go && !list.Contains(go.transform)) list.Add(go.transform);
        return list;
    }

    private static Transform GetTransformField(MonoBehaviour owner, string fieldName)
    {
        if (!owner) return null;
        try
        {
            BindingFlags f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            FieldInfo fi = owner.GetType().GetField(fieldName, f);
            if (fi != null && typeof(Transform).IsAssignableFrom(fi.FieldType)) return fi.GetValue(owner) as Transform;
            PropertyInfo pi = owner.GetType().GetProperty(fieldName, f);
            if (pi != null && pi.CanRead && typeof(Transform).IsAssignableFrom(pi.PropertyType)) return pi.GetValue(owner,null) as Transform;
        }
        catch (Exception) { }
        return null;
    }

    private sealed class FoundLid
    {
        public Transform pivot;
        public MonoBehaviour owner;
    }
    private static List<FoundLid> DetectLids()
    {
        var result = new List<FoundLid>();
        var seen = new HashSet<Transform>();
        foreach (GameObject go in SceneObjects())
        {
            foreach (MonoBehaviour owner in go.GetComponents<MonoBehaviour>())
            {
                if (!owner) continue;
                string type = owner.GetType().Name.ToLowerInvariant();
                if (!(type.Contains("bau") || type.Contains("chest") || type.Contains("tampa") || type.Contains("lid"))) continue;
                foreach (string field in new[] { "tampaPivo", "tampaPivot", "lidPivot", "tampa", "lidTransform" })
                {
                    Transform t = GetTransformField(owner,field);
                    if (!t || t.gameObject.scene != SceneManager.GetActiveScene() || !seen.Add(t)) continue;
                    result.Add(new FoundLid{pivot=t, owner=owner});
                }
            }
        }
        foreach (GameObject go in SceneObjects())
        {
            string n = go.name.ToLowerInvariant();
            if (!(n.Contains("tampa_pivo") || n.Contains("tampa_pivot") || n.Contains("lidpivot") || n.Contains("tampa_pivo_dobrad"))) continue;
            if (seen.Add(go.transform)) result.Add(new FoundLid{pivot=go.transform});
        }
        return result;
    }

    private static Transform FindScooby()
    {
        foreach (GameObject go in SceneObjects())
            if (go.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase)) return go.transform;
        return null;
    }

    private static GameObject FindBall()
    {
        List<GameObject> all = FindObjectsWithComponent("BolinhaColetavel");
        return all.Count > 0 ? all[0] : null;
    }

    private static AudioClip GetAudio(string name)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(Root + "/Audio/" + name);
    }

    private static SRGameplayFeedbackV29 FindBridge()
    {
        foreach (GameObject go in SceneObjects())
        {
            SRGameplayFeedbackV29 bridge = go.GetComponent<SRGameplayFeedbackV29>();
            if (bridge) return bridge;
        }
        return null;
    }

    private static string Obj(UnityEngine.Object obj) { return obj ? obj.name : "NAO LOCALIZADO"; }

    private void ResolveAuto()
    {
        if (!scooby) scooby = FindScooby();
        if (!challenge) challenge = FindFirstComponent("DesafioBiscoitos");
        if (!hud) hud = FindFirstComponent("SRHUDV27");
        if (!ball) ball = FindBall();
        if (!hang) hang = FindFirstComponent("ScoobyPendurar");
    }

    private void Diagnose()
    {
        ResolveAuto();
        var bs = FindObjectsWithComponent("BiscoitoColetavel");
        var ls = DetectLids();
        var ledges = FindHangMarkers();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V29 (SEM ALTERAR CENA)");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Scooby: " + Obj(scooby));
        sb.AppendLine("DesafioBiscoitos: " + Obj(challenge));
        sb.AppendLine("HUD V27: " + Obj(hud));
        sb.AppendLine("BiscoitoColetavel: " + bs.Count);
        foreach (GameObject b in bs) sb.AppendLine(" - " + b.name);
        sb.AppendLine("BolinhaColetavel: " + Obj(ball));
        sb.AppendLine("ScoobyPendurar: " + Obj(hang));
        sb.AppendLine("BordaPenduravel: " + ledges.Count);
        sb.AppendLine("Pivos de tampa detectados: " + ls.Count);
        foreach (FoundLid l in ls) sb.AppendLine(" - " + l.pivot.name + " / " + Obj(l.owner));
        sb.AppendLine("\nPossiveis contadores numéricos de DesafioBiscoitos:");
        if (challenge)
        {
            foreach (FieldInfo field in challenge.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                if (field.FieldType != typeof(int)) continue;
                try { sb.AppendLine(" - " + field.Name + " = " + field.GetValue(challenge)); }
                catch { }
            }
        }
        sb.AppendLine("\nAudio:");
        foreach (string f in new[]{"SR29_Biscoito_Pegar.wav", "SR28_Bolinha_Pegar.wav", "SR28_Bau_Fechar.wav"})
            sb.AppendLine(" - " + f + ": " + (GetAudio(f) ? "OK" : "AUSENTE"));
        sb.AppendLine("\nV29 ja instalada: " + (FindBridge() ? "SIM" : "NAO"));
        sb.AppendLine("Se nao houver contador identificavel, informe o campo manual no formulario.");
        report = sb.ToString();
    }

    private static string Backup(Scene scene)
    {
        Directory.CreateDirectory(BackupDir);
        string stem = Path.GetFileNameWithoutExtension(scene.path);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = BackupDir + "/" + stem + "_ANTES_V29_" + stamp + ".unity";
        int index = 0;
        while (File.Exists(path)) path = BackupDir + "/" + stem + "_ANTES_V29_" + stamp + "_" + (++index) + ".unity";
        File.Copy(scene.path, path);
        AssetDatabase.Refresh();
        return path;
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode antes de instalar."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Abra e salve a cena jogavel correta antes de instalar."; return; }
        ResolveAuto();
        AudioClip biscuitClip = GetAudio("SR29_Biscoito_Pegar.wav");
        AudioClip ballClip = GetAudio("SR28_Bolinha_Pegar.wav");
        AudioClip closeClip = GetAudio("SR28_Bau_Fechar.wav");
        if (!biscuitClip || !ballClip || !closeClip) { report = "WAVs ainda nao importados. Aguarde recompilacao/reimportacao e execute novamente."; return; }
        if (!challenge || !hud || !scooby)
        {
            report = "INSTALACAO BLOQUEADA: Scooby, DesafioBiscoitos e HUD V27 precisam ser associados. Execute DIAGNOSTICAR e preencha as referencias.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = Backup(scene);
        SRGameplayFeedbackV29 bridge = FindBridge();
        if (!bridge)
        {
            GameObject go = new GameObject("SR_GameplayFeedback_V29");
            Undo.RegisterCreatedObjectUndo(go, "Criar bridge V29");
            SceneManager.MoveGameObjectToScene(go, scene);
            bridge = Undo.AddComponent<SRGameplayFeedbackV29>(go);
        }
        Undo.RecordObject(bridge, "Atualizar Gameplay Feedback V29");
        bridge.scooby = scooby;
        bridge.gameBiscuitsController = challenge;
        bridge.collectedCounterMember = counterMember.Trim();
        bridge.hudV27 = hud;
        bridge.ballPickup = ball;
        bridge.hangController = hang;
        bridge.canHangBoolMember = hangMember.Trim();
        bridge.reportEvents = debug;
        bridge.biscuitClip = biscuitClip;
        bridge.ballClip = ballClip;
        bridge.lidCloseClip = closeClip;
        bridge.biscuitsRequired = 5;
        bridge.enableMarkedLedgeFallback = includeAllHangMarkers;
        bridge.biscuits.Clear();
        foreach (GameObject b in FindObjectsWithComponent("BiscoitoColetavel"))
            bridge.biscuits.Add(new SRGameplayFeedbackV29.BiscuitWatch{target=b});
        bridge.hangLedges.Clear();
        if (includeAllHangMarkers)
            bridge.hangLedges.AddRange(FindHangMarkers());
        bridge.lids.Clear();
        var detected = DetectLids();
        if (lid && !detected.Exists(w => w.pivot == lid))
            detected.Add(new FoundLid{pivot=lid, owner=lidState});
        foreach (FoundLid w in detected)
        {
            if (lid && w.pivot == lid && lidState) w.owner = lidState;
            bridge.lids.Add(new SRGameplayFeedbackV29.LidWatch {
                pivot = w.pivot, stateOwner = w.owner,
                stateMember = lid && w.pivot == lid ? lidMember.Trim() : ""
            });
        }
        bridge.previousAudioV28 = FindFirstComponent("SRGameplaySfxFixV28");
        EditorUtility.SetDirty(bridge);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V29 INSTALADA COM BACKUP\nCena: " + scene.name +
                 "\nBackup: " + backup +
                 "\nBiscoitos monitorados: " + bridge.biscuits.Count +
                 "\nBordas Q: " + bridge.hangLedges.Count +
                 "\nTampas: " + bridge.lids.Count +
                 "\nHUD associado: " + Obj(bridge.hudV27) +
                 "\nSem alterar ScoobyPendurar, DesafioBiscoitos, MariaAI ou audio anterior.\n" +
                 "Entre em Play e valide contador, Q e eventos reais (nao apenas clipes isolados).";
    }

    private void Validate()
    {
        SRGameplayFeedbackV29 b = FindBridge();
        if (!b) { report = "A V29 nao esta na cena atual."; return; }
        report = "VALIDACAO GAMEPLAY V29\nCena: " + SceneManager.GetActiveScene().name +
                 "\nDesafio: " + Obj(b.gameBiscuitsController) +
                 "\nHUD: " + Obj(b.hudV27) +
                 "\nBiscoitos configurados: " + b.biscuits.Count +
                 "\nBolinha: " + Obj(b.ballPickup) +
                 "\nBordas Q: " + b.hangLedges.Count +
                 "\nTampas: " + b.lids.Count +
                 "\nWAV biscoito: " + (b.biscuitClip ? "OK" : "FALTA") +
                 "\nWAV bolinha: " + (b.ballClip ? "OK" : "FALTA") +
                 "\nWAV tampa fechar: " + (b.lidCloseClip ? "OK" : "FALTA") +
                 "\nEm Play - HUD biscoitos: " + b.publishedBiscuits + "/" + b.biscuitsRequired +
                 "\nFonte de contagem: " + b.sourceOfCount +
                 "\nQ disponivel: " + b.hangPromptActive +
                 "\nEventos: biscoito=" + b.cookieSounds + " bolinha=" + b.ballSounds + " fechar=" + b.closeSounds +
                 "\nUltimo evento: " + b.lastEvent +
                 "\n\nTeste real: colete biscoito e confira contador+som; aproxime a borda de pendurar para testar Q; pegue a bolinha e feche a tampa duas vezes.";
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode."; return; }
        SRGameplayFeedbackV29 bridge = FindBridge();
        if (!bridge) { report = "V29 nao instalada na cena."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        string backup = Backup(scene);
        if (bridge.gameObject.name == "SR_GameplayFeedback_V29") Undo.DestroyObjectImmediate(bridge.gameObject);
        else Undo.DestroyObjectImmediate(bridge);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V29 removida. Backup da cena pre-reversao: " + backup;
    }

    private void Test(int which)
    {
        SRGameplayFeedbackV29 bridge = FindBridge();
        if (!bridge) { report = "V29 nao instalada."; return; }
        if (which == 0) bridge.TestBiscuitClip();
        if (which == 1) bridge.TestBallClip();
        if (which == 2) bridge.TestLidCloseClip();
        Validate();
    }
}
#endif
