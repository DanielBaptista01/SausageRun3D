#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Reparador do menu original: preserva sua arte e demais botoes.
public sealed class SRMenuPlayFixInstallerV40 : EditorWindow
{
    [SerializeField] private SceneAsset menuScene;
    [SerializeField] private SceneAsset gameScene;
    private string report = "Selecione a cena de menu e a cena jogavel. Depois execute DIAGNOSTICAR.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Build/40 - Corrigir JOGAR do executavel")]
    private static void ShowWindow()
    {
        GetWindow<SRMenuPlayFixInstallerV40>("JOGAR V40").Show();
    }

    private void OnEnable()
    {
        if (!menuScene) menuScene = FindScene("SR_MenuPrincipal_V24");
        if (!gameScene) gameScene = FindScene("corrigir_cena") ?? FindScene("corrigir_checkpoint");
    }

    private static SceneAsset FindScene(string sceneName)
    {
        string[] guids = AssetDatabase.FindAssets("t:Scene " + sceneName);
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.Equals(Path.GetFileNameWithoutExtension(path), sceneName, StringComparison.OrdinalIgnoreCase))
                return AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
        }
        return null;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | CORRIGIR JOGAR V40", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("O Menu V24 informa 'Cena do jogo nao encontrada' no executavel. " +
            "V40 vincula JOGAR ao caminho real da cena e organiza a Scene List sem alterar gameplay.", MessageType.Info);
        menuScene = (SceneAsset)EditorGUILayout.ObjectField("Cena do menu (indice 0)", menuScene, typeof(SceneAsset), false);
        gameScene = (SceneAsset)EditorGUILayout.ObjectField("Cena jogavel (indice 1)", gameScene, typeof(SceneAsset), false);
        EditorGUILayout.HelpBox("Escolha a cena MAIS ATUALIZADA: corrigir_cena ou corrigir_checkpoint, " +
            "dependendo de qual contem os ultimos ajustes. Nunca escolha um backup antigo.", MessageType.Warning);
        GUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR", GUILayout.Height(38))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + CORRIGIR JOGAR E BUILD", GUILayout.Height(42))) Repair();
        GUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private bool ValidateSelection(out string menuPath, out string gamePath)
    {
        menuPath = menuScene ? AssetDatabase.GetAssetPath(menuScene) : "";
        gamePath = gameScene ? AssetDatabase.GetAssetPath(gameScene) : "";
        if (string.IsNullOrWhiteSpace(menuPath) || string.IsNullOrWhiteSpace(gamePath) ||
            !File.Exists(menuPath) || !File.Exists(gamePath) || menuPath == gamePath)
        {
            report = "ERRO: selecione DUAS cenas salvas e diferentes: SR_MenuPrincipal_V24 e sua cena jogavel.";
            return false;
        }
        return true;
    }

    private void Diagnose()
    {
        if (!ValidateSelection(out string menuPath, out string gamePath)) return;
        var sb = new StringBuilder();
        sb.AppendLine("MENU: " + menuPath);
        sb.AppendLine("JOGO: " + gamePath);
        var list = EditorBuildSettings.scenes;
        sb.AppendLine("CENAS ATUAIS NO BUILD:");
        foreach (EditorBuildSettingsScene e in list)
            sb.AppendLine("[" + (e.enabled ? "SIM" : "NAO") + "] " + e.path);
        sb.AppendLine("O reparo coloca Menu (0) e Jogo (1), preservando a inclusao das demais cenas.");
        sb.AppendLine("Selecione a cena jogavel que corresponde ao seu projeto mais atualizado.");
        report = sb.ToString();
    }

    private static string BackupMenuScene(string path)
    {
        const string folder = "Assets/_SausageRun3D/MenuV40/SceneBackups";
        Directory.CreateDirectory(folder);
        string name = Path.GetFileNameWithoutExtension(path) + "_ANTES_V40_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff");
        string backup = folder + "/" + name + ".unity";
        File.Copy(path, backup);
        AssetDatabase.ImportAsset(backup);
        return backup;
    }

    private void Repair()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Saia do Play Mode antes de instalar.";
            return;
        }
        if (!ValidateSelection(out string menuPath, out string gamePath)) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene previousScene = SceneManager.GetActiveScene();
        string previousPath = previousScene.path;
        string backup = BackupMenuScene(menuPath);
        Scene menu = EditorSceneManager.OpenScene(menuPath, OpenSceneMode.Single);
        SRMenuPlayFixV40 bridge = null;
        foreach (GameObject root in menu.GetRootGameObjects())
        {
            bridge = root.GetComponentInChildren<SRMenuPlayFixV40>(true);
            if (bridge) break;
        }
        if (!bridge)
        {
            var obj = new GameObject("SR_MenuJogarV40");
            Undo.RegisterCreatedObjectUndo(obj, "Corrigir JOGAR V40");
            bridge = Undo.AddComponent<SRMenuPlayFixV40>(obj);
        }
        bridge.Configure(gamePath);
        EditorUtility.SetDirty(bridge);
        EditorSceneManager.MarkSceneDirty(menu);
        EditorSceneManager.SaveScene(menu);

        // Shared Scene List do perfil Windows visto na captura do usuário.
        // Mantem outras entradas e respectivos estados de habilitacao.
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>();
        scenes.Add(new EditorBuildSettingsScene(menuPath, true));
        scenes.Add(new EditorBuildSettingsScene(gamePath, true));
        foreach (EditorBuildSettingsScene e in EditorBuildSettings.scenes)
        {
            if (string.Equals(e.path, menuPath, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(e.path, gamePath, StringComparison.OrdinalIgnoreCase)) continue;
            scenes.Add(e);
        }
        EditorBuildSettings.scenes = scenes.ToArray();

        if (!string.IsNullOrEmpty(previousPath) && previousPath != menuPath && File.Exists(previousPath))
            EditorSceneManager.OpenScene(previousPath, OpenSceneMode.Single);
        AssetDatabase.SaveAssets();

        report = "V40 APLICADA NA CENA DO MENU.\nBackup: " + backup +
            "\nMenu (0): " + menuPath + "\nJogo (1): " + gamePath +
            "\n\nAtenção: ainda precisa clicar em BUILD AND RUN para gerar um NOVO executavel. " +
            "O .exe antigo nao e modificado pela Unity quando voce altera os scripts.";
        Debug.Log("[SR V40] Menu JOGAR reparado. Build Scenes 0 e 1 atualizadas.");
    }
}
#endif
