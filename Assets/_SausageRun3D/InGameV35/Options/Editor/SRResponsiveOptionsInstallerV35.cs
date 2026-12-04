#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SausageRun3D.InGameV35;

public sealed class SRResponsiveOptionsInstallerV35 : EditorWindow
{
    private const string BackupDir = "Assets/_SausageRun3D/InGameV35/Options/SceneBackups";
    private SRResponsiveOptionsV35 controller;
    private string report = "Abra a cena JOGAVEL; pare o Play; clique DIAGNOSTICAR.";
    private Vector2 scroll;
    private float maxHeight = .92f;
    private float maxWidth = .83f;
    private int maxPanelWidth = 765;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/35 - Opcoes limpas, divertidas e sem duplicacao")]
    private static void Open() { GetWindow<SRResponsiveOptionsInstallerV35>("Opcoes V35"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | OPÇÕES V35", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Remove a duplicação visual do menu antigo, afina as barras, elimina o texto de fontes detectadas e deixa o painel mais natural, divertido e proporcional ao menu inicial. A lógica dos controles originais é preservada.",
            MessageType.Info);
        controller = (SRResponsiveOptionsV35)EditorGUILayout.ObjectField("Adaptador responsivo", controller, typeof(SRResponsiveOptionsV35), true);
        maxHeight = EditorGUILayout.Slider("Altura máxima da tela", maxHeight, .78f, .98f);
        maxWidth = EditorGUILayout.Slider("Largura máxima da tela", maxWidth, .65f, .95f);
        maxPanelWidth = EditorGUILayout.IntSlider("Largura limite", maxPanelWidth, 590, 930);
        EditorGUILayout.Space(5);
        if (GUILayout.Button("1 - DIAGNOSTICAR MENU E CONTROLES", GUILayout.Height(36))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR LAYOUT V35", GUILayout.Height(40))) Install();
        if (GUILayout.Button("3 - VALIDAR MENU EM PLAY", GUILayout.Height(36))) Validate();
        if (GUILayout.Button("4 - REVERTER ADAPTADOR (BACKUP ANTES)", GUILayout.Height(32))) Revert();
        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox(
            "Esta versão esconde visualmente o menu de opções original enquanto o overlay estiver aberto, evitando a duplicação no fundo. O HUD e as demais interfaces da fase não são alterados.",
            MessageType.Warning);
        EditorGUILayout.LabelField("RELATÓRIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }

    private static string NamedTypes()
    {
        var count = new Dictionary<string, int>();
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
            {
                if (!m) continue;
                string name = m.GetType().Name;
                if (name != "SRInGameOptionsMenuV25" && name != "SROptionsMenuV26" &&
                    name != "SRAudioVolumesV26" && name != "SRResponsiveOptionsV34" && name != "SRResponsiveOptionsV35")
                    continue;
                if (!count.ContainsKey(name)) count[name] = 0;
                count[name]++;
            }
        if (count.Count == 0) return "NENHUM encontrado em Edit Mode";
        var sb = new StringBuilder();
        foreach (var item in count) sb.Append(item.Key).Append("=").Append(item.Value).Append(" ");
        return sb.ToString();
    }

    private SRResponsiveOptionsV35 FindController()
    {
        foreach (GameObject go in SceneObjects())
        {
            SRResponsiveOptionsV35 test = go.GetComponent<SRResponsiveOptionsV35>();
            if (test) return test;
        }
        return null;
    }

    private Component FindOldController()
    {
        foreach (GameObject go in SceneObjects())
        {
            var old = go.GetComponent("SRResponsiveOptionsV34");
            if (old) return old;
        }
        return null;
    }

    private void Diagnose()
    {
        if (!controller) controller = FindController();
        var old = FindOldController();
        int text = 0, sliders = 0, buttons = 0, toggle = 0, canvases = 0;
        foreach (GameObject go in SceneObjects())
        {
            text += go.GetComponents<Text>().Length;
            sliders += go.GetComponents<Slider>().Length;
            buttons += go.GetComponents<Button>().Length;
            toggle += go.GetComponents<Toggle>().Length;
            canvases += go.GetComponents<Canvas>().Length;
        }
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNÓSTICO MENU V35 | Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Scripts: " + NamedTypes());
        sb.AppendLine("Canvas=" + canvases + " | Text=" + text + " | Slider=" + sliders +
            " | Button=" + buttons + " | Toggle=" + toggle);
        sb.AppendLine("Adaptador V35 instalado: " + (controller ? "SIM: " + controller.name : "NÃO"));
        sb.AppendLine("Adaptador V34 ainda presente: " + (old ? "SIM: " + old.name : "NÃO"));
        sb.AppendLine("Obs: menus construídos por script em Start/Awake só aparecem DURANTE PLAY.");
        if (EditorApplication.isPlaying && controller)
        {
            sb.AppendLine("Menu localizado em Play: " + controller.menuFound);
            sb.AppendLine("Menu visível: " + controller.menuVisible);
            sb.AppendLine("Sliders originais: " + controller.originalSliderCount);
            sb.AppendLine("Botões originais: " + controller.originalButtonCount);
            sb.AppendLine("Status: " + controller.currentStatus);
        }
        report = sb.ToString();
        Repaint();
    }

    private static string BackupScene(Scene scene)
    {
        Directory.CreateDirectory(BackupDir);
        string root = BackupDir + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_MENU_V35_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string destination = root + ".unity";
        int i = 1;
        while (File.Exists(destination)) destination = root + "_" + (i++) + ".unity";
        File.Copy(scene.path, destination);
        AssetDatabase.ImportAsset(destination);
        return destination;
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "PARE o Play e abra uma cena JOGÁVEL já salva antes de instalar."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = BackupScene(scene);

        // Remove V34 to avoid double overlay.
        var old = FindOldController();
        if (old)
        {
            Undo.DestroyObjectImmediate(old.gameObject.name == "SR_ResponsiveOptionsLayout_V34" ? old.gameObject : old);
        }

        if (!controller) controller = FindController();
        if (!controller)
        {
            GameObject go = new GameObject("SR_ResponsiveOptionsLayout_V35");
            Undo.RegisterCreatedObjectUndo(go, "Adicionar layout responsivo V35");
            SceneManager.MoveGameObjectToScene(go, scene);
            controller = Undo.AddComponent<SRResponsiveOptionsV35>(go);
        }
        Undo.RecordObject(controller, "Configurar menu responsivo V35");
        controller.enableResponsiveOverlay = true;
        controller.maxViewportHeight = maxHeight;
        controller.maxViewportWidth = maxWidth;
        controller.maxPanelWidth = maxPanelWidth;
        EditorUtility.SetDirty(controller);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V35 INSTALADA na cena: " + scene.name +
            "\nBackup: " + backup +
            "\nAdaptador: " + controller.name +
            "\nCorreções: sem menu duplicado, barras mais finas, texto de fontes removido e visual mais natural/divertido.";
    }

    private void Validate()
    {
        if (!EditorApplication.isPlaying)
        { report = "Entre em Play e ABRA o menu de opções com ESC. Depois execute VALIDAR."; return; }
        Diagnose();
        if (!controller) return;
        report += "\nTESTES: abra/feche ESC; verifique se não existe menu por trás; confira sliders mais finos; " +
                  "confirme ausência de 'Fontes detectadas'; teste Continuar, Reiniciar, Sair e Tela cheia.";
    }

    private void Revert()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "PARE o Play antes de reverter."; return; }
        if (!controller) controller = FindController();
        if (!controller) { report = "Não há adaptador V35 na cena para remover."; return; }
        if (!EditorUtility.DisplayDialog("Reverter V35", "Remover somente o adaptador visual V35? O menu original permanece intacto. Um novo backup será criado.", "Sim", "Cancelar")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = BackupScene(scene);
        if (controller.gameObject.name == "SR_ResponsiveOptionsLayout_V35")
            Undo.DestroyObjectImmediate(controller.gameObject);
        else
            Undo.DestroyObjectImmediate(controller);
        controller = null;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "Layout V35 revertido. Scripts originais preservados. Backup: " + backup;
    }
}
#endif
