#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Repara SOMENTE as tampas/parametros dos baus existentes da Etapa 31.
/// Nao cria objetos, nao move baus, nao altera a Maria nem a sala.
/// </summary>
public static class SausageRunCorrecao31C_Baus
{
    private const string MenuPath = "Sausage Run/31C - Corrigir tampa e visao escura do bau";

    [MenuItem(MenuPath)]
    private static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 31C", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Correcao 31C", "Abra a cena Sala e salve-a antes de aplicar.", "OK");
            return;
        }

        List<BauTesouroEsconderijo> baus = new List<BauTesouroEsconderijo>();
        foreach (GameObject root in scene.GetRootGameObjects())
            baus.AddRange(root.GetComponentsInChildren<BauTesouroEsconderijo>(true));

        if (baus.Count == 0)
        {
            EditorUtility.DisplayDialog("Correcao 31C", "Nao foram encontrados componentes BauTesouroEsconderijo na cena.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Correcao 31C",
            "Reparar as tampas de " + baus.Count + " bau(s) e ativar escurecimento automatico?\n\n" +
            "Nao serao movidos baus, Scooby, Maria ou quaisquer moveis.\n" +
            "Um backup da cena sera criado primeiro.",
            "CRIAR BACKUP E APLICAR", "Cancelar")) return;

        AssegurarPasta("Assets/_SausageRun3D/Scenes");
        string backup = AssetDatabase.GenerateUniqueAssetPath("Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes31C.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 31C", "Nao foi possivel criar o backup. Nenhuma alteracao foi feita.", "OK");
            return;
        }

        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 31C - Tampa e esconderijo");
        int reparados = 0;

        try
        {
            foreach (BauTesouroEsconderijo bau in baus)
            {
                if (bau == null) continue;
                Undo.RecordObject(bau, "Configurar esconderijo e camera");
                bau.corrigirDobradicaDaEtapa31 = true;
                bau.centralizarCameraNoInterior = true;
                bau.ocultarModeloScoobyEnquantoDentro = true;
                bau.fecharAutomaticamenteAoEntrar = true;
                bau.escurecerQuandoFechado = true;
                bau.alturaOlhosDentro = 0.42f;
                bau.alturaOlhosTampaAberta = 0.77f;
                bau.anguloAbertura = 97f;
                bau.velocidadeTampaGraus = 145f;
                bau.sensibilidadeVisaoDentro = 1.65f;
                EditorUtility.SetDirty(bau);

                if (bau.tampaPivo != null &&
                    bau.name.StartsWith("BauTesouro_Esconderijo_", StringComparison.Ordinal))
                {
                    Transform pivo = bau.tampaPivo;
                    Undo.RecordObject(pivo, "Reparar dobradica traseira");
                    pivo.localPosition = new Vector3(0f, 0.73f, 0.43f);
                    pivo.localRotation = Quaternion.identity;
                    pivo.localScale = Vector3.one;

                    CorrigirParte(pivo, "Tampa_Madeira", new Vector3(0f, 0f, -0.43f), new Vector3(1.48f, 0.14f, 0.94f));
                    CorrigirParte(pivo, "Tampa_Borda_Dourada", new Vector3(0f, 0.09f, -0.43f), new Vector3(1.52f, 0.05f, 0.96f));
                    CorrigirParte(pivo, "Tampa_Cinta_1", new Vector3(-0.50f, 0.12f, -0.43f), new Vector3(0.10f, 0.055f, 0.96f));
                    CorrigirParte(pivo, "Tampa_Cinta_2", new Vector3(0.50f, 0.12f, -0.43f), new Vector3(0.10f, 0.055f, 0.96f));
                    CorrigirParte(pivo, "Tampa_Fecho", new Vector3(0f, 0.01f, -0.90f), new Vector3(0.18f, 0.24f, 0.08f));
                    EditorUtility.SetDirty(pivo);

                    Transform chapa = pivo.Find("Tampa_Madeira");
                    if (chapa != null)
                    {
                        Collider col = chapa.GetComponent<Collider>();
                        if (col != null)
                            bau.collidersTampa = new Collider[] { col };
                    }
                }
                reparados++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(group);
            EditorUtility.DisplayDialog("Correcao 31C concluida",
                reparados + " bau(s) atualizado(s).\n\nBackup em:\n" + backup +
                "\n\nTeste: F abrir -> Espaco entrar -> fecha automaticamente (preto) -> F abrir para olhar com mouse -> Espaco sair.",
                "OK");
        }
        catch (Exception e)
        {
            Debug.LogError("Correcao 31C: " + e);
            Undo.RevertAllDownToGroup(group);
            EditorUtility.DisplayDialog("Correcao 31C", "Falha ao atualizar. Verifique o Console.\n\nBackup:\n" + backup, "OK");
        }
    }

    private static void CorrigirParte(Transform pivo, string nome, Vector3 pos, Vector3 escala)
    {
        Transform parte = pivo.Find(nome);
        if (parte == null) return;
        Undo.RecordObject(parte, "Corrigir " + nome);
        parte.localPosition = pos;
        parte.localRotation = Quaternion.identity;
        parte.localScale = escala;
        EditorUtility.SetDirty(parte);
    }

    private static void AssegurarPasta(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int sep = path.LastIndexOf('/');
        if (sep < 0) return;
        string parent = path.Substring(0, sep);
        if (!AssetDatabase.IsValidFolder(parent)) AssegurarPasta(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(sep + 1));
    }
}
#endif
