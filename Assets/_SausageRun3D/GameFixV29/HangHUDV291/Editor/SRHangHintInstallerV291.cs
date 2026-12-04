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

public class SRHangHintInstallerV291 : EditorWindow
{
    private const string BackupFolder = "Assets/_SausageRun3D/GameFixV29/HangHUDV291/SceneBackups";
    private MonoBehaviour feedback;
    private MonoBehaviour hanging;
    private MonoBehaviour hud;
    private Animator animator;
    private string hangingStateMember = "";
    private bool useAnimatorFallback = true;
    private string lateralKeys = "A / D";
    private string lateralAction = "Mover pela borda";
    private string climbKeys = "W";
    private string climbAction = "Subir";
    private string descendKeys = "S";
    private string descendAction = "Descer / soltar";
    private Vector2 scroll;
    private string report = "1 - DIAGNOSTICAR identifica as referencias na cena atual sem alterar nada.";
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/29.1 - Espaco + Q e controles pendurado")]
    public static void Open() { GetWindow<SRHangHintInstallerV291>("Pendurar V29.1"); }

    private void OnGUI()
    {
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | PENDURAR V29.1", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Mostra 'Espaço + Q' quando a borda estiver disponivel e uma HUD Canvas com os controles enquanto Scooby estiver pendurado. Apenas apresenta instrucoes: nao altera mecanica ou teclas do ScoobyPendurar.", MessageType.Info);
        feedback = (MonoBehaviour)EditorGUILayout.ObjectField("Gameplay V29", feedback, typeof(MonoBehaviour), true);
        hanging = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyPendurar", hanging, typeof(MonoBehaviour), true);
        hud = (MonoBehaviour)EditorGUILayout.ObjectField("HUD V27", hud, typeof(MonoBehaviour), true);
        animator = (Animator)EditorGUILayout.ObjectField("Animator Scooby", animator, typeof(Animator), true);
        hangingStateMember = EditorGUILayout.TextField("Estado pendurado (bool, opcional)", hangingStateMember);
        useAnimatorFallback = EditorGUILayout.ToggleLeft("Usar clip Hang/Pendurar como alternativa", useAnimatorFallback);
        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("CONTROLES ENQUANTO PENDURADO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("A cena nao inclui o fonte ScoobyPendurar.cs. Confira as teclas reais antes de publicar; ajuste os rotulos abaixo se necessario.", MessageType.Warning);
        using (new EditorGUILayout.HorizontalScope())
        {
            lateralKeys = EditorGUILayout.TextField("Lateral", lateralKeys);
            lateralAction = EditorGUILayout.TextField(lateralAction);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            climbKeys = EditorGUILayout.TextField("Subir", climbKeys);
            climbAction = EditorGUILayout.TextField(climbAction);
        }
        using (new EditorGUILayout.HorizontalScope())
        {
            descendKeys = EditorGUILayout.TextField("Descer", descendKeys);
            descendAction = EditorGUILayout.TextField(descendAction);
        }
        EditorGUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA E ESTADO PENDURADO", GUILayout.Height(36))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR HUD DE PENDURAR", GUILayout.Height(36))) Install();
        if (GUILayout.Button("3 - VALIDAR CONFIGURACAO", GUILayout.Height(36))) Validate();
        if (GUILayout.Button("4 - REVERTER SOMENTE HUD V29.1", GUILayout.Height(36))) Revert();
        if (EditorApplication.isPlaying)
        {
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("TESTE VISUAL (SOMENTE PLAY MODE)", EditorStyles.boldLabel);
            if (GUILayout.Button("Simular Scooby pendurado - so painel, nao gameplay"))
            {
                SRHangHintV291 b = FindInstalled();
                if (b) b.ReportHanging(true);
                Validate();
            }
            if (GUILayout.Button("Retomar deteccao automatica"))
            {
                SRHangHintV291 b = FindInstalled();
                if (b) b.ResumeAutomaticDetection();
                Validate();
            }
        }
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Transform obj in root.GetComponentsInChildren<Transform>(true))
            yield return obj.gameObject;
    }

    private static MonoBehaviour FindComponent(string typeName)
    {
        foreach (GameObject obj in SceneObjects())
        foreach (MonoBehaviour script in obj.GetComponents<MonoBehaviour>())
            if (script && script.GetType().Name == typeName) return script;
        return null;
    }

    private static SRHangHintV291 FindInstalled()
    {
        foreach (GameObject obj in SceneObjects())
        {
            SRHangHintV291 component = obj.GetComponent<SRHangHintV291>();
            if (component) return component;
        }
        return null;
    }

    private void Resolve()
    {
        if (!feedback) feedback = FindComponent("SRGameplayFeedbackV29");
        if (!hanging) hanging = FindComponent("ScoobyPendurar");
        if (!hud) hud = FindComponent("SRHUDV27");
        if (!animator)
        {
            GameObject scooby = null;
            foreach (var obj in SceneObjects())
                if (obj.name == "Scooby") { scooby = obj; break; }
            if (scooby) animator = scooby.GetComponentInChildren<Animator>(true);
        }
    }

    private static string Obj(UnityEngine.Object value) { return value ? value.name : "NAO ENCONTRADO"; }

    private void Diagnose()
    {
        Resolve();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO DE PENDURAR V29.1 (SEM ALTERAR CENA)");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("GameplayFeedbackV29: " + Obj(feedback));
        sb.AppendLine("ScoobyPendurar: " + Obj(hanging));
        sb.AppendLine("HUD V27: " + Obj(hud));
        sb.AppendLine("Animator: " + Obj(animator));
        sb.AppendLine("HUD V29.1 existente: " + Obj(FindInstalled()));
        sb.AppendLine("\nPossiveis campos bool de estado (ScoobyPendurar):");
        int count = 0;
        if (hanging)
        {
            foreach (var field in hanging.GetType().GetFields(Flags))
            {
                if (field.FieldType != typeof(bool)) continue;
                sb.AppendLine(" - " + field.Name);
                count++;
            }
            foreach (var prop in hanging.GetType().GetProperties(Flags))
            {
                if (prop.PropertyType != typeof(bool) || !prop.CanRead || prop.GetIndexParameters().Length > 0) continue;
                sb.AppendLine(" - " + prop.Name + " (propriedade)");
                count++;
            }
        }
        if (count == 0) sb.AppendLine(" - nenhum campo booleano acessivel no componente");
        sb.AppendLine("\nANTES DE INSTALAR: verifique as teclas de A/D, W, S no script ScoobyPendurar.cs.");
        sb.AppendLine("A V29.1 muda apenas o aviso visual para 'Espaço + Q'; nao muda a acao no gameplay.");
        sb.AppendLine("Se o estado nao for detectado automaticamente, defina um campo bool de estado ou use OnHangStarted/OnHangStopped.");
        report = sb.ToString();
    }

    private static string Backup(Scene scene)
    {
        Directory.CreateDirectory(BackupFolder);
        string stem = Path.GetFileNameWithoutExtension(scene.path);
        string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = BackupFolder + "/" + stem + "_ANTES_HANG_V291_" + stamp + ".unity";
        int i = 0;
        while (File.Exists(path)) path = BackupFolder + "/" + stem + "_ANTES_HANG_V291_" + stamp + "_" + (++i) + ".unity";
        File.Copy(scene.path, path);
        AssetDatabase.ImportAsset(path);
        return path;
    }

    private bool CanEdit(out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de alterar a cena."; return false; }
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Abra e salve a cena jogavel para aplicar a V29.1."; return false; }
        Resolve();
        return true;
    }

    private void Install()
    {
        Scene scene;
        if (!CanEdit(out scene)) return;
        if (!feedback || !hud || !hanging)
        {
            report = "Instalacao bloqueada: V29, HUD V27 e ScoobyPendurar precisam estar na cena. Rode DIAGNOSTICAR.";
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = Backup(scene);
        SRHangHintV291 view = FindInstalled();
        if (!view)
        {
            GameObject go = new GameObject("SR_HangHelp_V29_1");
            Undo.RegisterCreatedObjectUndo(go, "Criar painel de pendurar V29.1");
            SceneManager.MoveGameObjectToScene(go, scene);
            view = Undo.AddComponent<SRHangHintV291>(go);
        }
        Undo.RecordObject(view, "Atualizar HUD pendurado V29.1");
        view.gameplayFeedbackV29 = feedback;
        view.hangController = hanging;
        view.hudV27 = hud;
        view.scoobyAnimator = animator;
        view.hangingStateMember = hangingStateMember.Trim();
        view.detectAnimatorHangClips = useAnimatorFallback;
        view.sidewaysKeys = lateralKeys;
        view.sidewaysAction = lateralAction;
        view.climbKeys = climbKeys;
        view.climbAction = climbAction;
        view.descendKeys = descendKeys;
        view.descendAction = descendAction;
        EditorUtility.SetDirty(view);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V29.1 INSTALADA\nCena: " + scene.name + "\nBackup: " + backup +
                 "\nAviso ao chegar na borda: ESPACO + Q — PENDURAR\nPainel de controles enquanto pendurado: configurado" +
                 "\nNao altera os scripts V29/V27, ScoobyPendurar, Input System, audios ou fisica." +
                 "\n\nATENCAO: o aviso de teclas nao altera a combinacao real do script ScoobyPendurar.";
    }

    private void Validate()
    {
        SRHangHintV291 view = FindInstalled();
        if (!view) { report = "V29.1 ainda nao instalada na cena."; return; }
        report = "VALIDACAO V29.1\nCena: " + SceneManager.GetActiveScene().name +
                 "\nV29: " + Obj(view.gameplayFeedbackV29) +
                 "\nHUD: " + Obj(view.hudV27) +
                 "\nScoobyPendurar: " + Obj(view.hangController) +
                 "\nAnimator: " + Obj(view.scoobyAnimator) +
                 "\nModo de estado: " + (string.IsNullOrEmpty(view.hangingStateMember) ? "Automatico (bool/clip)" : view.hangingStateMember) +
                 "\nControles: [" + view.sidewaysKeys + "] " + view.sidewaysAction +
                 " | [" + view.climbKeys + "] " + view.climbAction +
                 " | [" + view.descendKeys + "] " + view.descendAction +
                 (EditorApplication.isPlaying ?
                 "\nEm Play - pendurado: " + view.isHanging +
                 "\nFonte: " + view.detectionSource +
                 "\nPrompt Espaco + Q: " + view.promptVisible :
                 "\nEntre em Play para confirmar estado real, label do prompt e painel.");
    }

    private void Revert()
    {
        Scene scene;
        if (!CanEdit(out scene)) return;
        SRHangHintV291 view = FindInstalled();
        if (!view) { report = "V29.1 nao instalada nesta cena."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = Backup(scene);
        if (view.gameObject.name == "SR_HangHelp_V29_1") Undo.DestroyObjectImmediate(view.gameObject);
        else Undo.DestroyObjectImmediate(view);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V29.1 removida (somente HUD novo).\nBackup: " + backup;
    }
}
#endif
