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
using SausageRun3D.GrabElevationV277;

/// <summary>V29.5: restaura prompt dourado G sem liberar o brilho verde fora do contato.
/// Encurta SOMENTE o fallback visual do prompt de pendurar. Nao altera input/fisica.
/// </summary>
public sealed class SRInteractionHUDInstallerV295 : EditorWindow
{
    private const string BackupFolder = "Assets/_SausageRun3D/GameFixV29/HangHUDV295/SceneBackups";
    private SRHUDV27 hud;
    private SRHangHintV291 hang;
    private SRGrabPromptReadyFxV293 fx;
    private MonoBehaviour controller;
    private Transform player;
    private float hangFallback = 0.35f;
    private float contactTolerance = 0.045f;
    private string report = "Abra a cena JOGAVEL e execute o diagnostico. Instale em Edit Mode.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/29.5 - Restaurar G + alcance curto pendurar")]
    private static void Open() { GetWindow<SRInteractionHUDInstallerV295>("HUD V29.5"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD V29.5", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("G normal volta quando o MOVEL esta no alcance 3D permitido. Verde somente com contato lateral. ESPACO+Q usa flag real ou fallback curto por marcador BordaPenduravel (minimo do alcance da borda). Sem mexer em comandos ou arrasto.", MessageType.Info);
        hud = (SRHUDV27)EditorGUILayout.ObjectField("HUD V27", hud, typeof(SRHUDV27), true);
        player = (Transform)EditorGUILayout.ObjectField("Scooby", player, typeof(Transform), true);
        hang = (SRHangHintV291)EditorGUILayout.ObjectField("HUD pendurar", hang, typeof(SRHangHintV291), true);
        controller = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyPendurar", controller, typeof(MonoBehaviour), true);
        fx = (SRGrabPromptReadyFxV293)EditorGUILayout.ObjectField("Destaque G", fx, typeof(SRGrabPromptReadyFxV293), true);
        hangFallback = EditorGUILayout.Slider("Fallback Espaco+Q (m)", hangFallback, .20f, .50f);
        contactTolerance = EditorGUILayout.Slider("Margem contato G (m)", contactTolerance, .015f, .06f);
        EditorGUILayout.Space(6f);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA", GUILayout.Height(35))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + APLICAR V29.5", GUILayout.Height(39))) Install();
        if (GUILayout.Button("3 - VALIDAR NO PLAY", GUILayout.Height(34))) Validate();
        EditorGUILayout.Space(8f);
        EditorGUILayout.HelpBox("ATENCAO: sem um estado/callback de disponibilidade do ScoobyPendurar, o fallback eh apenas geometricamente conservador. Para equivalencia exata ao comando, conecte ReportHangAvailability no evento original.", MessageType.Warning);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> Objects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }

    private static T Find<T>() where T : Component
    {
        foreach (GameObject go in Objects())
        {
            T c = go.GetComponent<T>();
            if (c) return c;
        }
        return null;
    }

    private static MonoBehaviour FindByName(string typeName)
    {
        foreach (GameObject go in Objects())
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
                if (m && m.GetType().Name == typeName) return m;
        return null;
    }

    private static List<Transform> FindEdges()
    {
        var edges = new List<Transform>();
        foreach (GameObject go in Objects())
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
                if (m && m.GetType().Name == "BordaPenduravel")
                { edges.Add(go.transform); break; }
        return edges;
    }

    private static bool IsGrab(string action)
    {
        string value = (action ?? "").ToLowerInvariant();
        return value.Contains("agarrar") || value.Contains("arrastar") || value.Contains("puxar");
    }

    private static List<SRHUDPromptSourceV27> GrabSources()
    {
        var sources = new List<SRHUDPromptSourceV27>();
        foreach (GameObject go in Objects())
            foreach (SRHUDPromptSourceV27 source in go.GetComponents<SRHUDPromptSourceV27>())
                if (source && IsGrab(source.actionLabel)) sources.Add(source);
        return sources;
    }

    private void Resolve()
    {
        if (!hud) hud = Find<SRHUDV27>();
        if (!hang) hang = Find<SRHangHintV291>();
        if (!fx) fx = Find<SRGrabPromptReadyFxV293>();
        if (!controller) controller = FindByName("ScoobyPendurar");
        if (!player)
            foreach (GameObject go in Objects())
                if (go.name == "Scooby") { player = go.transform; break; }
    }

    private static string Name(UnityEngine.Object o) { return o ? o.name : "AUSENTE"; }

    private static string BoolFields(MonoBehaviour m)
    {
        if (!m) return "componente ausente";
        const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        var sb = new StringBuilder();
        foreach (var field in m.GetType().GetFields(f))
            if (field.FieldType == typeof(bool)) sb.Append(field.Name).Append("; ");
        foreach (var prop in m.GetType().GetProperties(f))
            if (prop.PropertyType == typeof(bool) && prop.CanRead && prop.GetIndexParameters().Length == 0)
                sb.Append(prop.Name).Append("; ");
        return sb.Length > 0 ? sb.ToString() : "nenhum bool encontrado";
    }

    private void Diagnose()
    {
        Resolve();
        var edges = FindEdges();
        var sources = GrabSources();
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO HUD V29.5 | " + SceneManager.GetActiveScene().name);
        sb.AppendLine("HUD V27: " + Name(hud) + " | Scooby: " + Name(player));
        sb.AppendLine("Fonte de G: " + sources.Count + " | Marcadores penduraveis: " + edges.Count);
        sb.AppendLine("ScoobyPendurar: " + Name(controller));
        sb.AppendLine("Campos booleanos do ScoobyPendurar: " + BoolFields(controller));
        sb.AppendLine("HUD pendurado: " + Name(hang) + " | FX G: " + Name(fx));
        sb.AppendLine("Colisor do Scooby: " + (SRGrabPhysicalContactV294.HasValidPlayerBody(player) ? "ENCONTRADO" : "NAO ENCONTRADO"));
        foreach (var s in sources)
        {
            var target = s.grabTarget ? s.grabTarget : s.GetComponentInParent<SRDraggableSurfaceV275>();
            sb.AppendLine("G " + s.name + " => " + Name(target) + " | range=" + s.range.ToString("F2") +
                " | estrito=" + s.requireExactGrabEligibility + " | enabled=" + s.isActiveAndEnabled);
        }
        if (sources.Count == 0)
            sb.AppendLine("ATENCAO: nenhuma fonte SRHUDPromptSourceV27 de G encontrada. Revise o objeto agarravel e a origem do aviso antes de instalar.");
        if (hang)
            sb.AppendLine("Espaco+Q atual: fallback " + hang.geometryRange.ToString("F2") + "m; canHangMember='" + hang.canHangMember + "'");
        sb.AppendLine("V29.5 preserva os antigos controles e eventos. Nao substitui a disponibilidade real do script original.");
        report = sb.ToString();
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "PARE o Play, abra e SALVE a cena jogavel antes de instalar."; return; }
        Resolve();
        if (!hud || !player || !controller)
        { report = "Instalacao bloqueada: HUD V27, Scooby e ScoobyPendurar precisam existir na cena."; return; }
        List<SRHUDPromptSourceV27> sources = GrabSources();
        if (sources.Count == 0)
        { report = "Instalacao bloqueada: nao encontrei fontes G dedicadas. Execute DIAGNOSTICAR e identifique o handler original de arrasto."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(BackupFolder);
        string backup = BackupFolder + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_V295_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
        int index = 1;
        string candidate = backup;
        while (File.Exists(candidate))
            candidate = Path.ChangeExtension(backup, null) + "_" + index++ + ".unity";
        File.Copy(scene.path, candidate);
        AssetDatabase.ImportAsset(candidate);

        if (!hang)
        {
            var go = new GameObject("SR_HangHelp_V29_1");
            Undo.RegisterCreatedObjectUndo(go, "Criar painel V29.5");
            SceneManager.MoveGameObjectToScene(go, scene);
            hang = Undo.AddComponent<SRHangHintV291>(go);
        }
        Undo.RecordObject(hang, "Reduzir range visual de pendurar V29.5");
        hang.hudV27 = hud;
        hang.hangController = controller;
        hang.showPreHangPrompt = true;
        hang.geometryRange = hangFallback;
        hang.allowGeometryFallback = true;
        hang.enableCloseLedgeRecovery = true;
        hang.ledgeMarkers = FindEdges();
        hang.jumpKeys = "ESPAÇO";
        hang.jumpAction = "Pular para outra borda";
        hang.pulseReadyHangPrompt = true;
        hang.enabled = true;
        EditorUtility.SetDirty(hang);

        if (!fx) fx = Undo.AddComponent<SRGrabPromptReadyFxV293>(hang.gameObject);
        Undo.RecordObject(fx, "Restaurar destaque verde apenas com contato V29.5");
        fx.hud = hud;
        fx.scooby = player;
        fx.physicalContactGap = contactTolerance;
        fx.enabled = true;
        EditorUtility.SetDirty(fx);

        int corrected = 0;
        int unresolved = 0;
        foreach (SRHUDPromptSourceV27 source in sources)
        {
            Undo.RecordObject(source, "Restaurar G em alcance de arrasto V29.5");
            source.scooby = player;
            source.requireActualSurfaceContact = false; // legado; passou a controlar apenas o FX
            if (!source.grabTarget) source.grabTarget = source.GetComponentInParent<SRDraggableSurfaceV275>();
            if (!source.grabTarget) unresolved++;
            source.enabled = true;
            EditorUtility.SetDirty(source);
            corrected++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V29.5 INSTALADA | " + scene.name + "\nBackup: " + candidate +
                 "\nFontes G atualizadas: " + corrected + "\nFontes sem movel associado: " + unresolved +
                 "\nEspaco+Q fallback maximo: " + hangFallback.ToString("F2") + "m (tambem respeita alcanceMaximo de cada BordaPenduravel)" +
                 "\nG dourado no range permitido, verde SOMENTE com contato." +
                 "\nNenhuma tecla, fisica, camera ou script de gameplay foi alterado.";
    }

    private void Validate()
    {
        Resolve();
        if (!EditorApplication.isPlaying)
        { report = "Entre em Play antes de validar (na CENA JOGAVEL)."; return; }
        var sb = new StringBuilder();
        sb.AppendLine("VALIDACAO PLAY HUD V29.5");
        sb.AppendLine("HUD: " + Name(hud) + " | Scooby: " + Name(player));
        SRDraggableSurfaceV275 touched;
        float gap;
        bool touch = SRGrabPhysicalContactV294.TouchingAnyMovable(player, contactTolerance, out touched, out gap);
        sb.AppendLine("Contato lateral real: " + (touch ? "SIM - " + Name(touched) : "NAO"));
        sb.AppendLine("Distancia superficie-corpo: " + (float.IsInfinity(gap) ? "n/a" : gap.ToString("F3") + "m"));
        if (fx) sb.AppendLine("Verde ativo: " + fx.readyNow + " | Razao: " + fx.readinessSource);
        foreach (SRHUDPromptSourceV27 s in GrabSources())
        {
            SRDraggableSurfaceV275 target = s.grabTarget ? s.grabTarget : s.GetComponentInParent<SRDraggableSurfaceV275>();
            bool allowed = target && SRPromptRangeV292.CanOffer(player, target, s.range,
                s.grabLogic, s.grabEligibilityMember, s.grabRangeMember, s.requireExactGrabEligibility);
            sb.AppendLine("G " + s.name + " | elegivel por alcance/altura: " + allowed + " | alvo: " + Name(target));
        }
        if (hang)
        {
            sb.AppendLine("Pendurar visivel: " + hang.promptVisible + " | pendurado: " + hang.isHanging);
            sb.AppendLine("Fonte: " + hang.eligibilitySource);
            sb.AppendLine("Marcador proximo: " + (float.IsInfinity(hang.closestLedgeDistance) ? "n/a" : hang.closestLedgeDistance.ToString("F3") + "m"));
            sb.AppendLine("Fallback configurado: " + hang.geometryRange.ToString("F2") + "m");
        }
        sb.AppendLine("Para saber o alcance EXATO de pendurar, conecte a flag/callback real do ScoobyPendurar.");
        report = sb.ToString();
    }
}
#endif
