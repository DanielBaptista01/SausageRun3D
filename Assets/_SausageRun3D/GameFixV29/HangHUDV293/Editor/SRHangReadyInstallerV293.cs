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

public sealed class SRHangReadyInstallerV293 : EditorWindow
{
    private const string BackupPath = "Assets/_SausageRun3D/GameFixV29/HangHUDV293/SceneBackups";
    private SRHangHintV291 hangPanel;
    private SRHUDV27 hud;
    private Transform scooby;
    private MonoBehaviour hangController;
    private bool enableGlow = true;
    private Vector2 scroll;
    private string report = "Abra a cena jogavel, fora do Play Mode, e execute o diagnostico.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/29.3 - Espaco entre bordas + destaque de interacao")]
    public static void Open() { GetWindow<SRHangReadyInstallerV293>("HUD V29.3"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | HUD PENDURAR V29.3", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Apenas VISUAL: adiciona ESPACO no painel horizontal e realce verde animado nos avisos somente quando o alcance/estado permite. Nao muda fisica, animacao, comandos ou IA.", MessageType.Info);
        hangPanel = (SRHangHintV291)EditorGUILayout.ObjectField("Painel pendurar", hangPanel, typeof(SRHangHintV291), true);
        hud = (SRHUDV27)EditorGUILayout.ObjectField("HUD V27", hud, typeof(SRHUDV27), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        hangController = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyPendurar", hangController, typeof(MonoBehaviour), true);
        enableGlow = EditorGUILayout.ToggleLeft("Destacar G - Agarrar quando habilitado", enableGlow);
        EditorGUILayout.HelpBox("O prompt ESPACO+Q continua exigindo bool/callback real de permissao da V29.2. Sem essa informacao, o instalador NAO simula range para acender um aviso incorreto.", MessageType.None);
        EditorGUILayout.Space(5);
        if (GUILayout.Button("1 - DIAGNOSTICAR HUD E RANGES", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR HUD V29.3", GUILayout.Height(38))) Install();
        if (GUILayout.Button("3 - VALIDAR APRESENTACAO", GUILayout.Height(34))) Validate();
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }

    private static T FindScene<T>() where T : Component
    {
        foreach (var go in SceneObjects())
        {
            T found = go.GetComponent<T>();
            if (found) return found;
        }
        return null;
    }

    private static MonoBehaviour FindScript(string typeName)
    {
        foreach (var go in SceneObjects())
            foreach (var s in go.GetComponents<MonoBehaviour>())
                if (s && s.GetType().Name == typeName) return s;
        return null;
    }

    private static string Short(UnityEngine.Object target) { return target ? target.name : "NAO ENCONTRADO"; }

    private void Resolve()
    {
        if (!hangPanel) hangPanel = FindScene<SRHangHintV291>();
        if (!hud) hud = FindScene<SRHUDV27>();
        if (!hangController) hangController = FindScript("ScoobyPendurar");
        if (!scooby)
            foreach (var go in SceneObjects())
                if (go.name == "Scooby") { scooby = go.transform; break; }
    }

    private static int CountGrabSources()
    {
        int count = 0;
        foreach (var go in SceneObjects())
        {
            foreach (var s in go.GetComponents<SRHUDPromptSourceV27>())
            {
                string name = s && s.actionLabel != null ? s.actionLabel.ToLowerInvariant() : "";
                if (name.Contains("agarrar") || name.Contains("arrastar")) count++;
            }
        }
        return count;
    }

    private void Diagnose()
    {
        Resolve();
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO VISUAL V29.3 (SEM ALTERAR CENA)");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("HUD pendurar: " + Short(hangPanel));
        sb.AppendLine("HUD V27: " + Short(hud));
        sb.AppendLine("Scooby: " + Short(scooby));
        sb.AppendLine("ScoobyPendurar: " + Short(hangController));
        sb.AppendLine("Fontes de aviso G agarrar: " + CountGrabSources());
        sb.AppendLine("Glow instalado: " + (FindScene<SRGrabPromptReadyFxV293>() ? "SIM" : "NAO"));
        if (hangPanel)
        {
            sb.AppendLine("Permissao real da borda: " + (string.IsNullOrEmpty(hangPanel.canHangMember) ? "autodeteccao/callback" : hangPanel.canHangMember));
            sb.AppendLine("Fallback geometrico: " + hangPanel.allowGeometryFallback);
            sb.AppendLine("Estado pendurado: " + (string.IsNullOrEmpty(hangPanel.hangingStateMember) ? "autodeteccao/callback" : hangPanel.hangingStateMember));
            sb.AppendLine("Controles atuais: [" + hangPanel.sidewaysKeys + "] [" + hangPanel.climbKeys + "] [" + hangPanel.descendKeys + "] [" + hangPanel.jumpKeys + "]");
        }
        sb.AppendLine("REGRA: quando G estiver elegivel pela fonte V27, a moldura pulsa em verde. Quando a flag real de Q estiver liberada, aparece ESPACO+Q em verde.");
        sb.AppendLine("Se ScoobyPendurar nao expuser disponibilidade por bool/callback, conecte ReportHangAvailability no ponto exato do gameplay.");
        report = sb.ToString();
        Repaint();
    }

    private static bool CanEdit(out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        return !EditorApplication.isPlayingOrWillChangePlaymode && scene.IsValid() &&
               scene.isLoaded && !string.IsNullOrEmpty(scene.path) && File.Exists(scene.path);
    }

    private static string BackupScene(Scene scene)
    {
        Directory.CreateDirectory(BackupPath);
        string name = Path.GetFileNameWithoutExtension(scene.path);
        string stem = BackupPath + "/" + name + "_ANTES_V293_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = stem + ".unity";
        int i = 1;
        while (File.Exists(path)) path = stem + "_" + i++ + ".unity";
        File.Copy(scene.path, path);
        AssetDatabase.ImportAsset(path);
        return path;
    }

    private void Install()
    {
        Scene scene;
        if (!CanEdit(out scene))
        {
            report = "Pare o Play Mode, abra e SALVE a cena jogavel antes de instalar.";
            return;
        }
        Resolve();
        if (!hud || !scooby || !hangController)
        {
            report = "Instalacao cancelada: nao encontrei SRHUDV27, Scooby e ScoobyPendurar. Instale as V29/V29.2 na CENA JOGAVEL antes.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = BackupScene(scene);

        if (!hangPanel)
        {
            GameObject root = new GameObject("SR_HangHelp_V29_1");
            Undo.RegisterCreatedObjectUndo(root, "Criar HUD pendurar V29.3");
            SceneManager.MoveGameObjectToScene(root, scene);
            hangPanel = Undo.AddComponent<SRHangHintV291>(root);
        }
        Undo.RecordObject(hangPanel, "Configurar ESPACO entre bordas V29.3");
        hangPanel.hudV27 = hud;
        hangPanel.hangController = hangController;
        if (!hangPanel.scoobyAnimator) hangPanel.scoobyAnimator = scooby.GetComponentInChildren<Animator>(true);
        hangPanel.jumpKeys = "ESPAÇO";
        hangPanel.jumpAction = "Pular para outra borda";
        hangPanel.showPreHangPrompt = true;
        hangPanel.pulseReadyHangPrompt = true;
        // Preserva canHangMember, hangingStateMember e fallback da V29.2; nao inventa alcance.
        if (!hangPanel.gameplayFeedbackV29)
            hangPanel.gameplayFeedbackV29 = FindScript("SRGameplayFeedbackV29");
        EditorUtility.SetDirty(hangPanel);

        var glow = FindScene<SRGrabPromptReadyFxV293>();
        if (enableGlow)
        {
            if (!glow) glow = Undo.AddComponent<SRGrabPromptReadyFxV293>(hangPanel.gameObject);
            Undo.RecordObject(glow, "Ativar brilho G V29.3");
            glow.hud = hud;
            glow.scooby = scooby;
            glow.enabled = true;
            EditorUtility.SetDirty(glow);
        }
        else if (glow)
        {
            Undo.RecordObject(glow, "Desativar brilho G V29.3");
            glow.enabled = false;
            EditorUtility.SetDirty(glow);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "HUD V29.3 INSTALADA NA CENA: " + scene.name +
                 "\nBackup: " + backup +
                 "\nEnquanto pendurado: [A/D] Mover | [W] Subir | [S] Descer | [ESPAÇO] Pular para outra borda" +
                 "\nAntes de pendurar: [ESPAÇO + Q] Pendurar (so quando disponibilidade real positiva)" +
                 "\nDestaque visual G: " + (enableGlow ? "ATIVO" : "DESATIVADO") +
                 "\nNENHUMA mecanica do gameplay foi alterada.";
    }

    private void Validate()
    {
        Resolve();
        var sb = new StringBuilder();
        sb.AppendLine("VALIDACAO V29.3 | " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Painel pendurar: " + Short(hangPanel));
        sb.AppendLine("HUD de coracoes e biscoitos: " + Short(hud));
        var glow = FindScene<SRGrabPromptReadyFxV293>();
        sb.AppendLine("Efeito G - Agarrar: " + (glow && glow.enabled ? "INSTALADO" : "AUSENTE/DESLIGADO"));
        if (hangPanel)
        {
            sb.AppendLine("Tecla extra: " + hangPanel.jumpKeys + " - " + hangPanel.jumpAction);
            sb.AppendLine("Espaco + Q configurado: " + hangPanel.showPreHangPrompt);
            sb.AppendLine("Pulso de pendurar pronto: " + hangPanel.pulseReadyHangPrompt);
            if (EditorApplication.isPlaying)
            {
                sb.AppendLine("Scooby pendurado: " + hangPanel.isHanging);
                sb.AppendLine("Aviso [ESPACO+Q] visivel: " + hangPanel.promptVisible);
                sb.AppendLine("Origem da permissao: " + hangPanel.eligibilitySource);
                sb.AppendLine("Origem do estado: " + hangPanel.detectionSource);
                if (glow)
                {
                    sb.AppendLine("G com realce verde: " + glow.readyNow);
                    sb.AppendLine("Origem da validacao G: " + glow.readinessSource);
                }
            }
        }
        sb.AppendLine("TESTAR NO PLAY: longe -> nenhum aviso; no alcance permitido -> verde suave; pendurado -> 4 comandos lado a lado; sair -> painel desaparece.");
        report = sb.ToString();
    }
}
#endif
