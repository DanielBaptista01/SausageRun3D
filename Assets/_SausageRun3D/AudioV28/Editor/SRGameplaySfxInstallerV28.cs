#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.AudioV28;

public class SRGameplaySfxInstallerV28 : EditorWindow
{
    private const string RootFolder = "Assets/_SausageRun3D/AudioV28";
    private const string ComponentName = "SR_AudioEventFix_V28";
    private const string BackupFolder = "Assets/_SausageRun3D/AudioV28/SceneBackups";
    private GameObject scooby;
    private GameObject coinManual;
    private GameObject ballManual;
    private Transform lidManual;
    private MonoBehaviour lidStateOwner;
    private bool includeBiscuits;
    private bool debugEvents;
    private Vector2 scroll;
    private string report = "Clique em DIAGNOSTICAR. Nenhuma cena sera modificada neste passo.";

    [MenuItem("Tools/Sausage Run 3D/Audio/28 - Corrigir sons de moeda, bolinha e bau")]
    public static void ShowWindow()
    {
        GetWindow<SRGameplaySfxInstallerV28>("Audio V28");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | AUDIO V28", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Corrige sons de coleta e da tampa por transicoes reais, com quatro WAVs originais. Nao modifica gameplay, HUD, MariaAI, Input ou volumes existentes.", MessageType.Info);
        scooby = (GameObject)EditorGUILayout.ObjectField("Scooby (opcional)", scooby, typeof(GameObject), true);
        coinManual = (GameObject)EditorGUILayout.ObjectField("Moeda especifica (opcional)", coinManual, typeof(GameObject), true);
        ballManual = (GameObject)EditorGUILayout.ObjectField("Bolinha especifica (opcional)", ballManual, typeof(GameObject), true);
        lidManual = (Transform)EditorGUILayout.ObjectField("Pivo da tampa (opcional)", lidManual, typeof(Transform), true);
        lidStateOwner = (MonoBehaviour)EditorGUILayout.ObjectField("Script do bau (opcional)", lidStateOwner, typeof(MonoBehaviour), true);
        includeBiscuits = EditorGUILayout.ToggleLeft("Tambem usar som de moeda para biscoitos", includeBiscuits);
        debugEvents = EditorGUILayout.ToggleLeft("Registrar eventos no Console durante os testes", debugEvents);
        EditorGUILayout.Space(6);
        if (GUILayout.Button("1 - DIAGNOSTICAR SONS E EVENTOS", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR AUDIO V28 NA CENA", GUILayout.Height(34))) Install();
        if (GUILayout.Button("3 - VALIDAR INSTALACAO", GUILayout.Height(34))) Validate();
        if (GUILayout.Button("4 - REVERTER APENAS AUDIO V28", GUILayout.Height(34))) Revert();
        if (EditorApplication.isPlaying)
        {
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("TESTE DE EMISSAO (som isolado, nao valida interacao)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Ouvir moeda")) Test("coin");
            if (GUILayout.Button("Ouvir bolinha")) Test("ball");
            if (GUILayout.Button("Abrir")) Test("open");
            if (GUILayout.Button("Fechar")) Test("close");
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (var r in scene.GetRootGameObjects())
        {
            if (!r) continue;
            var children = r.GetComponentsInChildren<Transform>(true);
            foreach (var t in children) if (t) yield return t.gameObject;
        }
    }

    private static bool InActiveScene(UnityEngine.Object obj)
    {
        Component c = obj as Component;
        if (c) return c.gameObject.scene == SceneManager.GetActiveScene();
        GameObject go = obj as GameObject;
        return go && go.scene == SceneManager.GetActiveScene();
    }

    private static bool ContainsAny(string haystack, params string[] needles)
    {
        string text = haystack.ToLowerInvariant();
        for (int i = 0; i < needles.Length; i++)
            if (text.Contains(needles[i])) return true;
        return false;
    }

    private static List<GameObject> CollectibleCandidates(bool balls, bool biscuits)
    {
        var found = new List<GameObject>();
        foreach (var go in SceneObjects())
        {
            if (go.name.StartsWith("SR_AudioEventFix_")) continue;
            bool byScript = false;
            foreach (var m in go.GetComponents<MonoBehaviour>())
            {
                if (!m) continue;
                string type = m.GetType().Name;
                if (balls)
                    byScript |= ContainsAny(type, "bolinhacolet", "ballcollect", "bolinhapickup");
                else
                    byScript |= ContainsAny(type, "moedacolet", "coincollect", "moedapickup") ||
                                (biscuits && ContainsAny(type, "biscoitocolet"));
            }
            bool byName = balls
                ? (ContainsAny(go.name, "bolinha_amarela", "bolinhacoletavel", "ball_pickup", "ballcollect"))
                : (ContainsAny(go.name, "moeda", "coin") ||
                   (biscuits && ContainsAny(go.name, "biscoito_") && go.GetComponent<Collider>()));
            if (byScript || byName) found.Add(go);
        }
        // Retem o objeto pai (logica) se foi detectado junto a um filho visual.
        var filtered = new List<GameObject>();
        foreach (var go in found)
        {
            bool childOfCandidate = false;
            foreach (var other in found)
            {
                if (other != go && go.transform.IsChildOf(other.transform))
                { childOfCandidate = true; break; }
            }
            if (!childOfCandidate && !filtered.Contains(go)) filtered.Add(go);
        }
        return filtered;
    }

    private static bool TryGetTransformMember(MonoBehaviour mb, string member, out Transform value)
    {
        value = null;
        if (!mb) return false;
        Type t = mb.GetType();
        BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        try
        {
            FieldInfo f = t.GetField(member, flags);
            if (f != null && typeof(Transform).IsAssignableFrom(f.FieldType))
            { value = f.GetValue(mb) as Transform; return value; }
            PropertyInfo p = t.GetProperty(member, flags);
            if (p != null && p.CanRead && typeof(Transform).IsAssignableFrom(p.PropertyType) && p.GetIndexParameters().Length == 0)
            { value = p.GetValue(mb, null) as Transform; return value; }
        }
        catch (Exception) { }
        return false;
    }

    private sealed class LidCandidate
    {
        public Transform pivot;
        public MonoBehaviour owner;
    }

    private static List<LidCandidate> FindLidCandidates()
    {
        var results = new List<LidCandidate>();
        HashSet<Transform> used = new HashSet<Transform>();
        foreach (var go in SceneObjects())
        {
            foreach (var script in go.GetComponents<MonoBehaviour>())
            {
                if (!script) continue;
                if (!ContainsAny(script.GetType().Name, "bau", "chest", "tampa", "lid")) continue;
                Transform pivot;
                foreach (string fieldName in new [] { "tampaPivo", "tampaPivot", "lidPivot", "tampa", "lidTransform" })
                {
                    if (!TryGetTransformMember(script, fieldName, out pivot) || !pivot || !InActiveScene(pivot)) continue;
                    if (used.Add(pivot)) results.Add(new LidCandidate { pivot = pivot, owner = script });
                }
            }
        }
        foreach (var go in SceneObjects())
        {
            if (!ContainsAny(go.name, "tampa_pivo", "tampa_dobradica", "lidpivot", "bau_tampa")) continue;
            if (used.Add(go.transform)) results.Add(new LidCandidate { pivot = go.transform });
        }
        return results;
    }

    private static Transform FindScooby()
    {
        foreach (var go in SceneObjects())
            if (go.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase)) return go.transform;
        return null;
    }

    private static AudioClip GetClip(string filename)
    {
        return AssetDatabase.LoadAssetAtPath<AudioClip>(RootFolder + "/Clips/" + filename);
    }

    private static string Name(UnityEngine.Object obj) { return obj ? obj.name : "NAO ENCONTRADO"; }

    private void Diagnose()
    {
        Scene scene = SceneManager.GetActiveScene();
        var coins = CollectibleCandidates(false, includeBiscuits);
        var balls = CollectibleCandidates(true, includeBiscuits);
        var lids = FindLidCandidates();
        var oldAudios = SceneObjects().SelectMany(go => go.GetComponents<MonoBehaviour>())
            .Where(m => m && ContainsAny(m.GetType().Name, "srcollectibleaudiowatch", "sraudioeventrelay", "srgameplayaudiodirector"))
            .Select(m => m.GetType().Name).Distinct().ToArray();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO AUDIO V28 - SEM ALTERAR CENA");
        sb.AppendLine("Cena: " + scene.name);
        sb.AppendLine("Scooby: " + Name(scooby ? scooby.transform : FindScooby()));
        sb.AppendLine("Moedas encontradas: " + coins.Count + (coinManual ? " + manual" : ""));
        for (int i = 0; i < coins.Count && i < 20; i++) sb.AppendLine("  - " + coins[i].name);
        sb.AppendLine("Bolinha(s) encontradas: " + balls.Count + (ballManual ? " + manual" : ""));
        for (int i = 0; i < balls.Count && i < 20; i++) sb.AppendLine("  - " + balls[i].name);
        sb.AppendLine("Pivos de tampa: " + lids.Count + (lidManual ? " + manual" : ""));
        for (int i = 0; i < lids.Count && i < 20; i++) sb.AppendLine("  - " + lids[i].pivot.name);
        sb.AppendLine();
        sb.AppendLine("Clipes WAV:");
        foreach (string name in new [] { "SR28_Moeda_Coleta.wav", "SR28_Bolinha_Pegar.wav", "SR28_Bau_Abrir.wav", "SR28_Bau_Fechar.wav" })
            sb.AppendLine("  " + name + ": " + (GetClip(name) ? "OK" : "AUSENTE / Unity ainda importando"));
        sb.AppendLine("Audio V28 na cena: " + (FindController() ? "SIM" : "NAO"));
        sb.AppendLine("Outros componentes de audio: " + string.Join(", ", oldAudios));
        if (coins.Count == 0 && !coinManual)
            sb.AppendLine("ATENCAO: moeda nao encontrada. Arraste seu objeto para 'Moeda especifica'.");
        if (balls.Count == 0 && !ballManual)
            sb.AppendLine("ATENCAO: bolinha nao encontrada. Arraste o objeto coletavel para 'Bolinha especifica'.");
        if (lids.Count == 0 && !lidManual)
            sb.AppendLine("ATENCAO: pivo da tampa nao encontrado. Arraste o Transform que gira ao abrir/fechar.");
        report = sb.ToString();
    }

    private static SRGameplaySfxFixV28 FindController()
    {
        foreach (var go in SceneObjects())
        {
            SRGameplaySfxFixV28 c = go.GetComponent<SRGameplaySfxFixV28>();
            if (c) return c;
        }
        return null;
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de instalar."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
        { report = "Abra e salve a cena de gameplay antes de instalar."; return; }
        AudioClip coin = GetClip("SR28_Moeda_Coleta.wav");
        AudioClip ball = GetClip("SR28_Bolinha_Pegar.wav");
        AudioClip opening = GetClip("SR28_Bau_Abrir.wav");
        AudioClip closing = GetClip("SR28_Bau_Fechar.wav");
        if (!coin || !ball || !opening || !closing)
        { report = "Faltam WAVs em " + RootFolder + "/Clips. Reimporte o ZIP e aguarde a Unity reconhecer os quatro clipes."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = BackupScene(scene);
        SRGameplaySfxFixV28 controller = FindController();
        if (!controller)
        {
            GameObject go = new GameObject(ComponentName);
            Undo.RegisterCreatedObjectUndo(go, "Instalar audio V28");
            SceneManager.MoveGameObjectToScene(go, scene);
            controller = Undo.AddComponent<SRGameplaySfxFixV28>(go);
        }
        Undo.RecordObject(controller, "Configurar audio V28");
        controller.scooby = scooby ? scooby.transform : FindScooby();
        controller.coinClip = coin;
        controller.ballClip = ball;
        controller.lidOpenClip = opening;
        controller.lidCloseClip = closing;
        controller.debugEvents = debugEvents;
        controller.collectables.Clear();
        controller.lids.Clear();
        var coins = CollectibleCandidates(false, includeBiscuits);
        var balls = CollectibleCandidates(true, includeBiscuits);
        if (coinManual && !coins.Contains(coinManual)) coins.Add(coinManual);
        if (ballManual && !balls.Contains(ballManual)) balls.Add(ballManual);
        foreach (var go in coins)
            controller.collectables.Add(new SRGameplaySfxFixV28.CollectWatch { target = go, kind = SRGameplaySfxFixV28.CollectKind.Coin, monitor = true });
        foreach (var go in balls)
            controller.collectables.Add(new SRGameplaySfxFixV28.CollectWatch { target = go, kind = SRGameplaySfxFixV28.CollectKind.Ball, monitor = true });
        List<LidCandidate> lids = FindLidCandidates();
        if (lidManual && !lids.Any(l => l.pivot == lidManual))
            lids.Add(new LidCandidate { pivot = lidManual, owner = lidStateOwner });
        foreach (var item in lids)
        {
            controller.lids.Add(new SRGameplaySfxFixV28.LidWatch
            {
                pivot = item.pivot,
                stateOwner = item.owner ? item.owner : (item.pivot == lidManual ? lidStateOwner : null)
            });
        }
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "INSTALACAO AUDIO V28 CONCLUIDA\nCena: " + scene.name +
                 "\nBackup: " + backup +
                 "\nMoeda(s): " + coins.Count + "\nBolinha(s): " + balls.Count + "\nTampa(s): " + lids.Count +
                 "\n4 clipes associados ao controlador.\n" +
                 "IMPORTANTE: som apenas quando houver uma transicao real de coleta / movimento da tampa.\n" +
                 "Se um evento nao tocar, habilite Registrar eventos e confirme no Console; e possivel conectar o hook publico ao callback original.";
    }

    private void Validate()
    {
        var c = FindController();
        if (!c) { report = "Audio V28 nao instalado nesta cena."; return; }
        report = "VALIDACAO AUDIO V28\n" +
                 "Cena: " + SceneManager.GetActiveScene().name + "\n" +
                 "Scooby: " + Name(c.scooby) + "\n" +
                 "Moeda: " + (c.coinClip ? "OK" : "SEM CLIP") + "\n" +
                 "Bolinha: " + (c.ballClip ? "OK" : "SEM CLIP") + "\n" +
                 "Tampa abrindo: " + (c.lidOpenClip ? "OK" : "SEM CLIP") + "\n" +
                 "Tampa fechando: " + (c.lidCloseClip ? "OK" : "SEM CLIP") + "\n" +
                 "Coletaveis vigiados: " + c.collectables.Count + "\n" +
                 "Tampas vigiadas: " + c.lids.Count + "\n" +
                 "Em Play - Moeda(s): " + c.coinsPlayed + " | Bolinha(s): " + c.ballsPlayed +
                 " | Abriu: " + c.lidsOpenedPlayed + " | Fechou: " + c.lidsClosedPlayed + "\n" +
                 "Ultimo evento: " + c.lastEvent + "\n" +
                 "Teste real: pegue moeda/bolinha e abra/feche o bau em Play.\n" +
                 "Os botoes 'Ouvir' apenas testam o clip, nao comprovam disparo da interacao.";
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de reverter."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        SRGameplaySfxFixV28 c = FindController();
        if (!c) { report = "Nao ha componente V28 a remover."; return; }
        string backup = BackupScene(scene);
        if (c.gameObject.name == ComponentName)
            Undo.DestroyObjectImmediate(c.gameObject);
        else
            Undo.DestroyObjectImmediate(c);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "Audio V28 removido da cena. Backup: " + backup +
                 "\nOs WAVs permanecem no projeto, e os demais sistemas nao foram modificados.";
    }

    private static string BackupScene(Scene scene)
    {
        Directory.CreateDirectory(BackupFolder);
        string path = BackupFolder + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                      "_ANTES_AUDIO_V28_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
        int i = 0;
        string original = path;
        while (File.Exists(path))
            path = original.Replace(".unity", "_" + (++i) + ".unity");
        File.Copy(scene.path, path);
        AssetDatabase.Refresh();
        return path;
    }

    private void Test(string kind)
    {
        var c = FindController();
        if (!c) { report = "Instale o Audio V28 na cena antes de testar."; return; }
        switch (kind)
        {
            case "coin": c.OnCoinCollected(); break;
            case "ball": c.OnBallCollected(); break;
            case "open": c.OnChestOpened(); break;
            case "close": c.OnChestClosed(); break;
        }
    }
}
#endif
