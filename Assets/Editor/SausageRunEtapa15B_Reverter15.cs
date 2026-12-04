using System;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao emergencial:
/// - desfaz a etapa 15 visualmente (desativa o grupo 15)
/// - reativa a etapa 14
/// - sobe um pouco os biscoitos e aumenta a distancia de coleta
/// - mantem 10 coracoes, dano de queda e cura de 3 por biscoito
/// A ideia e voltar para um estado mais seguro, natural e sem os bugs visuais criados na etapa 15.
/// </summary>
public static class SausageRunEtapa15B_Reverter15
{
    private const string RootName = "SausageRun_Prototipo";
    private const string DesafioName = "07_Desafio_Biscoitos";
    private const string Group14Name = "14_SalaDeEstar_Anos2000_RotasNaturais";
    private const string Group15Name = "15_SalaNatural_Confortavel";
    private const string ScenesFolder = "Assets/_SausageRun3D/Scenes";

    [MenuItem("Sausage Run/15B - Reverter etapa 15 e corrigir")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("15B", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject root = GameObject.Find(RootName);
        Transform desafioRoot = root ? root.transform.Find(DesafioName) : null;
        DesafioBiscoitos desafio = desafioRoot ? desafioRoot.GetComponent<DesafioBiscoitos>() : null;
        ScoobyVida vida = GameObject.Find("Scooby") ? GameObject.Find("Scooby").GetComponent<ScoobyVida>() : null;
        NavMeshSurface nav = GameObject.Find("Sala_NavMesh") ? GameObject.Find("Sala_NavMesh").GetComponent<NavMeshSurface>() : null;

        if (string.IsNullOrEmpty(scene.path) || root == null || desafio == null || desafio.biscoitos == null)
        {
            EditorUtility.DisplayDialog("15B", "Abra a cena Sala com as etapas anteriores aplicadas.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
                "15B - Correcao emergencial",
                "Esta correcao vai:\n\n" +
                "• desativar a etapa 15 bugada\n" +
                "• reativar a etapa 14\n" +
                "• subir um pouco os 5 biscoitos\n" +
                "• aumentar a distancia de coleta\n\n" +
                "A proposta aqui e voltar para um estado estavel e natural, sem recriar a sala do zero.\n\n" +
                "Um backup da cena sera salvo antes de aplicar.",
                "Aplicar", "Cancelar"))
        {
            return;
        }

        string backup = AssetDatabase.GenerateUniqueAssetPath(ScenesFolder + "/Sala_BACKUP_Antes15B.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("15B", "Nao foi possivel criar o backup da cena.", "OK");
            return;
        }

        try
        {
            // Desfaz visualmente a etapa 15.
            Transform group15 = root.transform.Find(Group15Name);
            if (group15 != null)
            {
                Undo.RecordObject(group15.gameObject, "Desativar etapa 15");
                group15.gameObject.SetActive(false);
                EditorUtility.SetDirty(group15.gameObject);
            }

            // Reativa a etapa 14.
            Transform group14 = root.transform.Find(Group14Name);
            if (group14 != null)
            {
                Undo.RecordObject(group14.gameObject, "Reativar etapa 14");
                group14.gameObject.SetActive(true);
                EditorUtility.SetDirty(group14.gameObject);
            }

            // Sobe levemente todos os biscoitos e melhora a coleta.
            for (int i = 0; i < desafio.biscoitos.Length; i++)
            {
                BiscoitoColetavel b = desafio.biscoitos[i];
                if (b == null) continue;

                Undo.RecordObject(b.transform, "Ajustar altura biscoito");
                Vector3 p = b.transform.position;
                p.y += 0.22f;
                b.transform.position = p;
                EditorUtility.SetDirty(b.transform);

                Undo.RecordObject(b, "Ajustar coleta biscoito");
                b.distanciaDeColeta = 0.85f;
                EditorUtility.SetDirty(b);
            }

            // Garante os valores de vida.
            if (vida != null)
            {
                Undo.RecordObject(vida, "Ajustar vida");
                vida.coracoesMaximos = 10;
                vida.curaPorBiscoito = 3;
                EditorUtility.SetDirty(vida);
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            try
            {
                if (nav != null) nav.BuildNavMesh();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("15B: nao foi possivel rebakear automaticamente a NavMesh. Se necessario, faca manualmente. " + ex.Message);
            }

            EditorSceneManager.SaveScene(scene);
            EditorUtility.DisplayDialog(
                "15B aplicada",
                "Correcao concluida.\n\n" +
                "• etapa 15 bugada desativada\n" +
                "• etapa 14 reativada\n" +
                "• biscoitos elevados e coleta melhorada\n\n" +
                "Backup salvo em:\n" + backup,
                "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Erro ao aplicar a 15B. Backup salvo em: " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("15B", "Ocorreu um erro. Veja o Console. Backup salvo em:\n" + backup, "OK");
        }
    }
}
