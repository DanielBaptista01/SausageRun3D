#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV27;
using SausageRun3D.GameFixV29;
using SausageRun3D.GrabSideV275;
using SausageRun3D.GrabElevationV277;

/// <summary>
/// V29.6: repara SOMENTE o efeito verde do prompt G.
/// A logica real de agarrar, a HUD V27, IA e camera nao sao modificadas.
/// </summary>
public sealed class SRGrabGlowInstallerV296 : EditorWindow
{
    private const string BackupDirectory = "Assets/_SausageRun3D/GameFixV29/HangHUDV296/SceneBackups";
    private SRHUDV27 hud;
    private Transform player;
    private SRGrabPromptReadyFxV293 fx;
    private float surfaceDistance = 0.55f;
    private bool preferRealFlag = true;
    private Vector2 scroll;
    private string report = "Abra a cena JOGAVEL, pare o Play e clique em 1 - DIAGNOSTICAR.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/29.6 - Corrigir brilho verde do G")]
    private static void ShowWindow() { GetWindow<SRGrabGlowInstallerV296>("HUD G V29.6"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD G V29.6", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Corrige o G dourado quando Scooby ja esta perto o suficiente para agarrar. " +
            "A permissao real do handler tem prioridade; sem ela mede a distancia dos pes a superficie. " +
            "Preserva o bloqueio quando Scooby esta acima do topo do movel. Nao modifica input, fisica ou IA.", MessageType.Info);
        hud = (SRHUDV27)EditorGUILayout.ObjectField("HUD de jogo V27", hud, typeof(SRHUDV27), true);
        player = (Transform)EditorGUILayout.ObjectField("Scooby", player, typeof(Transform), true);
        fx = (SRGrabPromptReadyFxV293)EditorGUILayout.ObjectField("Destaque G", fx, typeof(SRGrabPromptReadyFxV293), true);
        surfaceDistance = EditorGUILayout.Slider("Folga verde sem flag (m)", surfaceDistance, .08f, 1.0f);
        preferRealFlag = EditorGUILayout.Toggle("Priorizar flag real do handler", preferRealFlag);
        EditorGUILayout.Space(6);
        if (GUILayout.Button("1 - DIAGNOSTICAR FONTES G E FX", GUILayout.Height(36))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR V29.6", GUILayout.Height(38))) Install();
        if (GUILayout.Button("3 - VALIDAR G EM PLAY", GUILayout.Height(34))) Validate();
        EditorGUILayout.HelpBox("Se o comando G original nao expoe uma flag verdadeira de disponibilidade, " +
            "o limite verde usa a distancia a superficie. Ajuste-o com o proprio Scooby " +
            "na posicao em que G realmente comeca a funcionar; NAO aumente o range da mecanica.", MessageType.Warning);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> Objects()
    {
        Scene s = SceneManager.GetActiveScene();
        if (!s.IsValid() || !s.isLoaded) yield break;
        foreach (GameObject root in s.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }
    private static List<T> All<T>() where T : Component
    {
        var result = new List<T>();
        foreach (GameObject o in Objects())
            result.AddRange(o.GetComponents<T>());
        return result;
    }
    private static string Name(UnityEngine.Object o) { return o ? o.name : "AUSENTE"; }
    private static bool IsGrab(SRHUDPromptSourceV27 source)
    {
        if (!source) return false;
        string label = (source.actionLabel ?? "").ToLowerInvariant();
        return label.Contains("agarrar") || label.Contains("arrastar") || label.Contains("puxar");
    }
    private void Resolve()
    {
        if (!hud)
        {
            foreach (SRHUDV27 h in All<SRHUDV27>())
                if (h) { hud = h; break; }
        }
        if (!player)
        {
            foreach (GameObject go in Objects())
                if (go.name == "Scooby") { player = go.transform; break; }
        }
        if (!fx)
        {
            foreach (SRGrabPromptReadyFxV293 instance in All<SRGrabPromptReadyFxV293>())
                if (instance && instance.enabled) { fx = instance; break; }
            // Pode existir efeito antigo DESLIGADO no mesmo objeto da HUD;
            // reaproveitar o componente preserva referencias e evita
            // DisallowMultipleComponent ao adicionar um segundo.
            if (!fx)
                foreach (SRGrabPromptReadyFxV293 instance in All<SRGrabPromptReadyFxV293>())
                    if (instance) { fx = instance; break; }
        }
    }
    private void Diagnose()
    {
        Resolve();
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V29.6 | Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Scooby: " + Name(player) + " | HUD V27: " + Name(hud));
        var effects = All<SRGrabPromptReadyFxV293>();
        sb.AppendLine("Instancias do efeito verde: " + effects.Count);
        foreach (var each in effects)
            if (each) sb.AppendLine(" - " + each.name + " / enabled=" + each.enabled +
                " / limite=" + each.readySurfaceDistance.ToString("F2") + "m");
        if (effects.Count > 1) sb.AppendLine("ATENCAO: efeitos duplicados podem sobrescrever as cores. Instalacao desativa duplicatas.");
        int sources = 0;
        foreach (var src in All<SRHUDPromptSourceV27>())
        {
            if (!IsGrab(src)) continue;
            sources++;
            var target = src.grabTarget ? src.grabTarget : src.GetComponentInParent<SRDraggableSurfaceV275>();
            sb.AppendLine("G: " + src.name + " => " + Name(target) +
                " | range da fonte=" + src.range.ToString("F2") + "m" +
                " | handler=" + Name(src.grabLogic) + " | estrito=" + src.requireExactGrabEligibility);
        }
        sb.AppendLine("Fontes G: " + sources);
        if (sources == 0) sb.AppendLine("Sem fonte V27 de G: o reparo usa o fallback de objetos arrastaveis apenas enquanto a HUD exibe G.");
        if (EditorApplication.isPlaying && fx)
            sb.AppendLine("Em Play | Verde=" + fx.readyNow + " | Fonte=" + fx.readinessSource +
                " | Distancia superficie=" +
                (float.IsInfinity(fx.lastSurfaceDistance) ? "n/a" : fx.lastSurfaceDistance.ToString("F3") + "m"));
        report = sb.ToString();
    }
    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "PARE o Play e abra uma cena jogavel SALVA antes de instalar."; return; }
        Resolve();
        if (!hud || !player)
        { report = "Instalacao bloqueada: selecione HUD V27 e SCOOBY. Nenhum arquivo foi modificado."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(BackupDirectory);
        string candidate = BackupDirectory + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_V296_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
        int n = 1;
        while (File.Exists(candidate))
            candidate = BackupDirectory + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                "_ANTES_V296_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + (n++) + ".unity";
        File.Copy(scene.path, candidate);
        AssetDatabase.ImportAsset(candidate);

        List<SRGrabPromptReadyFxV293> existing = All<SRGrabPromptReadyFxV293>();
        if (!fx)
        {
            fx = Undo.AddComponent<SRGrabPromptReadyFxV293>(hud.gameObject);
            existing.Add(fx);
        }
        int duplicates = 0;
        foreach (var each in existing)
        {
            if (!each || each == fx) continue;
            Undo.RecordObject(each, "Desativar FX G duplicado V29.6");
            each.enabled = false;
            EditorUtility.SetDirty(each);
            duplicates++;
        }
        Undo.RecordObject(fx, "Corrigir alcance verde G V29.6");
        fx.hud = hud;
        fx.scooby = player;
        fx.readySurfaceDistance = Mathf.Clamp(surfaceDistance, .08f, 1f);
        fx.trustConfirmedGameplayEligibility = preferRealFlag;
        fx.allowLegacyPromptFallback = true;
        fx.allowUnmeasuredRangeFallback = false;
        fx.enabled = true;
        EditorUtility.SetDirty(fx);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V29.6 APLICADA | Cena: " + scene.name +
                 "\nBackup: " + candidate +
                 "\nFX G: " + fx.name +
                 "\nInstancias duplicadas desativadas: " + duplicates +
                 "\nDistancia alternativa a superficie: " + fx.readySurfaceDistance.ToString("F2") + " m" +
                 "\nNAO alterados: handler G, trava por altura Y, HUD pendurar, camera, IA, audio, fisica." +
                 "\nAgora entre em Play junto a um movel e use VALIDAR para inspecionar as condicoes.";
    }
    private void Validate()
    {
        Resolve();
        if (!EditorApplication.isPlaying)
        { report = "Entre em Play e posicione Scooby ao lado do movel antes de validar."; return; }
        var sb = new StringBuilder();
        sb.AppendLine("VALIDACAO EM PLAY - HUD G V29.6");
        sb.AppendLine("Scooby: " + Name(player) + " | HUD: " + Name(hud));
        sb.AppendLine("FX: " + Name(fx) + " | ativo=" + (fx && fx.enabled));
        if (fx)
        {
            sb.AppendLine("VERDE: " + (fx.readyNow ? "SIM" : "NAO"));
            sb.AppendLine("Motivo: " + fx.readinessSource);
            sb.AppendLine("Alvo: " + fx.lastTargetName);
            sb.AppendLine("Distancia do pe ate a superficie: " +
                (float.IsInfinity(fx.lastSurfaceDistance) ? "n/a" : fx.lastSurfaceDistance.ToString("F3") + " m"));
            sb.AppendLine("Limite de verde: " + fx.readySurfaceDistance.ToString("F3") + " m (sem flag real)");
        }
        foreach (var src in All<SRHUDPromptSourceV27>())
        {
            if (!IsGrab(src)) continue;
            SRDraggableSurfaceV275 target = src.grabTarget ? src.grabTarget : src.GetComponentInParent<SRDraggableSurfaceV275>();
            if (!target) continue;
            bool allowed = SRPromptRangeV292.CanOffer(player, target, src.range,
                src.grabLogic, src.grabEligibilityMember, src.grabRangeMember, src.requireExactGrabEligibility);
            bool above = player && SRGrabElevationV277.IsAboveFurnitureTop(player, target);
            float d = player ? SRGrabElevationV277.RealDistanceToFurniture(player, target) : float.PositiveInfinity;
            if (allowed || d < 2f)
                sb.AppendLine("G " + target.name + " | range/altura permite=" + allowed +
                    " | acima do topo=" + above + " | distancia=" +
                    (float.IsInfinity(d) ? "n/a" : d.ToString("F3")));
        }
        report = sb.ToString();
    }
}
#endif
