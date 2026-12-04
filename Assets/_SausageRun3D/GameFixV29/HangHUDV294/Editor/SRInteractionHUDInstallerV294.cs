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
using SausageRun3D.InGameV27;
using SausageRun3D.GrabSideV275;

public sealed class SRInteractionHUDInstallerV294 : EditorWindow
{
    private const string BackupFolder = "Assets/_SausageRun3D/GameFixV29/HangHUDV294/SceneBackups";
    private SRHUDV27 hud;
    private SRHangHintV291 hang;
    private SRGrabPromptReadyFxV293 glow;
    private Transform scooby;
    private MonoBehaviour pendurar;
    private float contactGap = .045f;
    private float hangFallbackRange = .75f;
    private bool enableConservativeHangFallback = true;
    private string report = "Abra a CENA JOGAVEL, pare Play e execute o diagnostico.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/29.4 - Corrigir verde G + exibir Espaco Q")]
    public static void Open() { GetWindow<SRInteractionHUDInstallerV294>("HUD V29.4"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD DE INTERACOES V29.4", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("G verde APENAS com contato lateral real; ESPACO+Q recuperado junto a marcadores de borda quando o controlador nao expuser bool/callback. Nao altera input nem fisica.", MessageType.Info);
        hud = (SRHUDV27)EditorGUILayout.ObjectField("HUD V27", hud, typeof(SRHUDV27), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        hang = (SRHangHintV291)EditorGUILayout.ObjectField("HUD pendurar", hang, typeof(SRHangHintV291), true);
        pendurar = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyPendurar", pendurar, typeof(MonoBehaviour), true);
        glow = (SRGrabPromptReadyFxV293)EditorGUILayout.ObjectField("Destaque G", glow, typeof(SRGrabPromptReadyFxV293), true);
        contactGap = EditorGUILayout.Slider("Margem de contato (metros)", contactGap, .005f, .075f);
        enableConservativeHangFallback = EditorGUILayout.ToggleLeft("Recuperar aviso ao aproximar de BordaPenduravel (sem bool real)", enableConservativeHangFallback);
        hangFallbackRange = EditorGUILayout.Slider("Proximidade da borda (m)", hangFallbackRange, .3f, 1.1f);
        EditorGUILayout.HelpBox("Se ScoobyPendurar possuir um flag REAL de permissao, ele sempre tem prioridade. A proximidade nao substitui uma permissao explicitamente falsa. A instalacao NAO altera a tecla Espaco+Q.", MessageType.None);
        EditorGUILayout.Space(7);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA E DISPONIBILIDADE", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + APLICAR HUD V29.4", GUILayout.Height(38))) Install();
        if (GUILayout.Button("3 - VALIDAR EM PLAY (status de contato + borda)", GUILayout.Height(34))) Validate();
        if (GUILayout.Button("4 - PREVISUALIZAR ESPACO+Q POR 2s (apenas em PLAY)", GUILayout.Height(28)))
        {
            Resolve();
            if (EditorApplication.isPlaying && hang) hang.PreviewPromptForSeconds(2f);
            else report = "Para ver a previsualizacao, entre em Play com o HUD V29.4 instalado.";
        }
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene sc = SceneManager.GetActiveScene();
        if (!sc.IsValid() || !sc.isLoaded) yield break;
        foreach (GameObject root in sc.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }

    private static T FindScene<T>() where T : Component
    {
        foreach (GameObject go in SceneObjects())
        {
            T found = go.GetComponent<T>();
            if (found) return found;
        }
        return null;
    }

    private static MonoBehaviour FindByTypeName(string type)
    {
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
                if (m && m.GetType().Name == type) return m;
        return null;
    }

    private List<SRHUDPromptSourceV27> GrabPrompts()
    {
        var found = new List<SRHUDPromptSourceV27>();
        foreach (GameObject go in SceneObjects())
            foreach (var p in go.GetComponents<SRHUDPromptSourceV27>())
            {
                if (!p) continue;
                string a = (p.actionLabel ?? "").ToLowerInvariant();
                if (a.Contains("agarrar") || a.Contains("arrastar") || a.Contains("puxar")) found.Add(p);
            }
        return found;
    }

    private List<Transform> FindMarkers()
    {
        var list = new List<Transform>();
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour script in go.GetComponents<MonoBehaviour>())
                if (script && script.GetType().Name == "BordaPenduravel")
                { list.Add(go.transform); break; }
        return list;
    }

    private void Resolve()
    {
        if (!hud) hud = FindScene<SRHUDV27>();
        if (!hang) hang = FindScene<SRHangHintV291>();
        if (!glow) glow = FindScene<SRGrabPromptReadyFxV293>();
        if (!pendurar) pendurar = FindByTypeName("ScoobyPendurar");
        if (!scooby)
            foreach (GameObject go in SceneObjects())
                if (go.name == "Scooby") { scooby = go.transform; break; }
    }

    private static string Name(UnityEngine.Object o) { return o ? o.name : "NAO ENCONTRADO"; }

    private static string BoolMembers(MonoBehaviour script)
    {
        if (!script) return "nao encontrado";
        StringBuilder s = new StringBuilder();
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (FieldInfo f in script.GetType().GetFields(flags))
            if (f.FieldType == typeof(bool)) s.Append(f.Name).Append(" ");
        foreach (PropertyInfo p in script.GetType().GetProperties(flags))
            if (p.PropertyType == typeof(bool) && p.CanRead && p.GetIndexParameters().Length == 0)
                s.Append(p.Name).Append(" ");
        return s.Length > 0 ? s.ToString() : "nenhum booleano exposto";
    }

    private void Diagnose()
    {
        Resolve();
        var list = GrabPrompts();
        var markers = FindMarkers();
        var b = new StringBuilder();
        b.AppendLine("DIAGNOSTICO V29.4 | " + SceneManager.GetActiveScene().name);
        b.AppendLine("Scooby: " + Name(scooby));
        b.AppendLine("Colisor do corpo: " + (SRGrabPhysicalContactV294.HasValidPlayerBody(scooby) ? "SIM" : "NAO - contact gate nao pode ser avaliado"));
        b.AppendLine("HUD V27: " + Name(hud));
        b.AppendLine("Destaque G: " + Name(glow));
        b.AppendLine("Fontes G dedicadas: " + list.Count);
        b.AppendLine("Bordas BordaPenduravel: " + markers.Count);
        b.AppendLine("ScoobyPendurar: " + Name(pendurar));
        b.AppendLine("HUD pendurar: " + Name(hang));
        b.AppendLine("Booleanos disponiveis no ScoobyPendurar: " + BoolMembers(pendurar));
        if (hang)
        {
            b.AppendLine("canHangMember: '" + hang.canHangMember + "'");
            b.AppendLine("Fallback de borda: " + hang.allowGeometryFallback);
            b.AppendLine("Distancia fallback: " + hang.geometryRange.ToString("F2") + "m");
        }
        foreach (var prompt in list)
            b.AppendLine(" - G: " + prompt.name + ", movel=" + Name(prompt.grabTarget) +
                ", exige contato=" + prompt.requireActualSurfaceContact);
        b.AppendLine("Aviso: se o controlador nao expoe bool/callback de pendurar, usa aproximacao conservadora (~0.75m). Para range EXATO, conecte ReportHangAvailability(true/false) no script original.");
        report = b.ToString();
        Repaint();
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "PARE o Play, abra e SALVE a cena jogavel antes de aplicar."; return; }
        Resolve();
        if (!hud || !scooby || !pendurar)
        { report = "Nao instalei: HUD V27, Scooby e ScoobyPendurar sao obrigatorios."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(BackupFolder);
        string stem = BackupFolder + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_ANTES_V294_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string backup = stem + ".unity";
        int n = 1;
        while (File.Exists(backup)) backup = stem + "_" + n++ + ".unity";
        File.Copy(scene.path, backup);
        AssetDatabase.ImportAsset(backup);

        if (!hang)
        {
            GameObject root = new GameObject("SR_HangHelp_V29_1");
            Undo.RegisterCreatedObjectUndo(root, "Criar painel pendurar V29.4");
            SceneManager.MoveGameObjectToScene(root, scene);
            hang = Undo.AddComponent<SRHangHintV291>(root);
        }
        Undo.RecordObject(hang, "Configurar HUD de pendurar V29.4");
        hang.hudV27 = hud;
        hang.hangController = pendurar;
        if (!hang.gameplayFeedbackV29) hang.gameplayFeedbackV29 = FindByTypeName("SRGameplayFeedbackV29");
        if (!hang.scoobyAnimator) hang.scoobyAnimator = scooby.GetComponentInChildren<Animator>(true);
        hang.showPreHangPrompt = true;
        hang.allowGeometryFallback = enableConservativeHangFallback;
        hang.enableCloseLedgeRecovery = enableConservativeHangFallback;
        hang.geometryRange = hangFallbackRange;
        hang.ledgeMarkers = FindMarkers();
        hang.jumpKeys = "ESPAÇO";
        hang.jumpAction = "Pular para outra borda";
        hang.pulseReadyHangPrompt = true;
        EditorUtility.SetDirty(hang);

        if (!glow) glow = Undo.AddComponent<SRGrabPromptReadyFxV293>(hang.gameObject);
        Undo.RecordObject(glow, "Restringir destaque G ao CONTATO V29.4");
        glow.hud = hud;
        glow.scooby = scooby;
        glow.physicalContactGap = contactGap;
        glow.allowLegacyPromptFallback = true;
        glow.enabled = true;
        EditorUtility.SetDirty(glow);

        int updated = 0;
        foreach (var prompt in GrabPrompts())
        {
            Undo.RecordObject(prompt, "Exigir contato fisico G V29.4");
            prompt.requireActualSurfaceContact = true;
            prompt.allowedContactGap = contactGap;
            if (!prompt.grabTarget) prompt.grabTarget = prompt.GetComponentInParent<SRDraggableSurfaceV275>();
            EditorUtility.SetDirty(prompt);
            updated++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V29.4 INSTALADA. Cena " + scene.name +
                 "\nBackup: " + backup +
                 "\nFontes G exigindo contato real: " + updated +
                 "\nColisor do Scooby: " + (SRGrabPhysicalContactV294.HasValidPlayerBody(scooby) ? "SIM" : "NAO: G nunca fica verde sem corpo detectado") +
                 "\nBordas: " + hang.ledgeMarkers.Count +
                 "\nESPACO+Q: bool real/callback prevalece; fallback de borda " + (hang.allowGeometryFallback ? "ATIVO" : "DESATIVADO") +
                 "\nNENHUM controle/IA/fisica foi alterado. Teste no Play e rode 3 - VALIDAR.";
        Repaint();
    }

    private void Validate()
    {
        Resolve();
        if (!EditorApplication.isPlaying)
        { report = "A validacao de alcance exige PLAY. Pare para configurar e instalar."; return; }
        var b = new StringBuilder();
        b.AppendLine("VALIDACAO PLAY V29.4 | " + SceneManager.GetActiveScene().name);
        b.AppendLine("Corpo Scooby: " + (SRGrabPhysicalContactV294.HasValidPlayerBody(scooby) ? "SIM" : "NAO"));
        SRDraggableSurfaceV275 touched;
        float distance;
        bool contact = SRGrabPhysicalContactV294.TouchingAnyMovable(scooby, contactGap, out touched, out distance);
        b.AppendLine("Contato lateral com movel: " + (contact ? "SIM: " + Name(touched) : "NAO"));
        b.AppendLine("Distancia entre superficies: " + (float.IsInfinity(distance) ? "n/a" : distance.ToString("F4") + "m"));
        if (glow)
        {
            b.AppendLine("Verde G ativo: " + glow.readyNow);
            b.AppendLine("Justificativa verde G: " + glow.readinessSource);
        }
        if (hang)
        {
            b.AppendLine("Ja pendurado: " + hang.isHanging + " | " + hang.detectionSource);
            b.AppendLine("Espaco+Q visivel: " + hang.promptVisible);
            b.AppendLine("Fonte da disponibilidade: " + hang.eligibilitySource);
            b.AppendLine("Borda mais proxima: " + (float.IsInfinity(hang.closestLedgeDistance) ? "n/a" : hang.closestLedgeDistance.ToString("F3") + "m"));
            b.AppendLine("Numero de marcadores: " + (hang.ledgeMarkers == null ? 0 : hang.ledgeMarkers.Count));
        }
        b.AppendLine("Se o marcador estiver proximo e o aviso nao aparecer, confira se um bool do ScoobyPendurar esta explicitamente FALSE. Esse bool tem prioridade; a ligacao ao callback original e a solucao exata.");
        report = b.ToString();
        Repaint();
    }
}
#endif
