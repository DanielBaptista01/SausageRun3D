#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configuracao nao destrutiva da Etapa 32: adiciona ScoobyAgachar ao
/// Scooby existente e preserva todos os objetos e colliders da cena.
/// </summary>
public static class SausageRunEtapa32_Mecanicas
{
    private const string Menu = "Sausage Run/32 - Pendurada manual e agachamento";

    [MenuItem(Menu)]
    private static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Etapa 32", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Etapa 32", "Abra e salve a cena Sala antes de continuar.", "OK");
            return;
        }

        ScoobyController[] existentes = Object.FindObjectsByType<ScoobyController>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        ScoobyController scooby = existentes.FirstOrDefault(x => x != null && x.gameObject.scene == cena);
        if (scooby == null)
        {
            EditorUtility.DisplayDialog("Etapa 32", "ScoobyController nao encontrado na cena aberta. Nenhuma alteracao feita.", "OK");
            return;
        }

        if (scooby.GetComponent<CharacterController>() == null)
        {
            EditorUtility.DisplayDialog("Etapa 32", "Scooby nao possui CharacterController. Nenhuma alteracao feita.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Etapa 32",
            "Instalar agachamento no Scooby existente?\n\n" +
            "Q: descer da borda penduravel (sem agarrar sozinho)\n" +
            "C: alternar agachamento | Ctrl: agachar enquanto pressiona\n" +
            "Velocidade menor e Maria detecta com mais dificuldade\n\n" +
            "Nenhum objeto, movel ou geometria sera alterado.\n" +
            "Sera criado um backup da cena.", "Criar backup e aplicar", "Cancelar")) return;

        string baseDir = "Assets/_SausageRun3D";
        if (!AssetDatabase.IsValidFolder(baseDir)) AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
        string cenasDir = baseDir + "/Scenes";
        if (!AssetDatabase.IsValidFolder(cenasDir)) AssetDatabase.CreateFolder(baseDir, "Scenes");
        string backup = AssetDatabase.GenerateUniqueAssetPath(cenasDir + "/Sala_BACKUP_Antes32.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Etapa 32", "Falha ao criar backup. Nenhuma alteracao feita.", "OK");
            return;
        }

        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Etapa 32 - Agachamento Scooby");
        if (scooby.GetComponent<ScoobyAgachar>() == null)
            Undo.AddComponent<ScoobyAgachar>(scooby.gameObject);

        // O ScoobyPendurar atualizado ja esta no ZIP. Nao adicionar um
        // segundo componente se houver um instalado.
        if (scooby.GetComponent<ScoobyPendurar>() == null)
            Undo.AddComponent<ScoobyPendurar>(scooby.gameObject);

        Undo.CollapseUndoOperations(grupoUndo);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        Selection.activeGameObject = scooby.gameObject;
        EditorGUIUtility.PingObject(scooby.gameObject);
        EditorUtility.DisplayDialog("Etapa 32 configurada",
            "ScoobyAgachar e pendurada manual estao configurados.\n" +
            "Backup: " + backup + "\n\n" +
            "Controles: Q para descer e pendurar estando em cima; " +
            "C ou Ctrl para agachar.\n\n" +
            "Teste com uma plataforma penduravel e um vao baixo no Play Mode.", "OK");
    }
}
#endif
