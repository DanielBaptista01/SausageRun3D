#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Configura os biscoitos ativos da fase para flutuarem suavemente no eixo Y.
/// Nao muda Transform, escala, referencia de coleta ou outros objetos da cena.
/// </summary>
public static class SausageRunCorrecao27_BiscoitosEixoY
{
    [MenuItem("Sausage Run/27 - Fixar biscoitos no eixo Y")]
    private static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 27", "Saia do Play Mode antes de executar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 27", "Abra e salve a cena Sala antes de executar.", "OK");
            return;
        }

        // Da prioridade aos 5 biscoitos oficiais do desafio, sem pegar copias
        // desativadas de etapas antigas.
        HashSet<BiscoitoColetavel> biscoitos = new HashSet<BiscoitoColetavel>();
        foreach (GameObject raiz in cena.GetRootGameObjects())
        {
            foreach (DesafioBiscoitos desafio in raiz.GetComponentsInChildren<DesafioBiscoitos>(true))
            {
                if (desafio == null || !desafio.gameObject.activeInHierarchy || desafio.biscoitos == null)
                    continue;
                foreach (BiscoitoColetavel b in desafio.biscoitos)
                {
                    if (b != null && b.gameObject.scene == cena && b.gameObject.activeInHierarchy)
                        biscoitos.Add(b);
                }
            }
        }
        // Fallback se a lista do Desafio ainda nao estiver atribuida.
        if (biscoitos.Count == 0)
        {
            foreach (GameObject raiz in cena.GetRootGameObjects())
                foreach (BiscoitoColetavel b in raiz.GetComponentsInChildren<BiscoitoColetavel>(true))
                    if (b != null && b.gameObject.activeInHierarchy)
                        biscoitos.Add(b);
        }

        if (biscoitos.Count == 0)
        {
            EditorUtility.DisplayDialog("Correcao 27", "Nao encontrei biscoitos ativos na cena. Nenhuma alteracao foi feita.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Correcao 27",
                "Configurar " + biscoitos.Count + " biscoito(s) ativo(s)?\n\n" +
                "• Somente sobe/desce no Y (0,08 unidade)\n" +
                "• Velocidade suave (1,5)\n" +
                "• Nenhuma rotacao\n\n" +
                "As posicoes, tamanhos, objetivos e demais objetos permanecem iguais.\n" +
                "Um backup da cena sera criado antes.", "Aplicar", "Cancelar"))
            return;

        string pasta = Path.GetDirectoryName(cena.path).Replace('\\', '/');
        string nome = Path.GetFileNameWithoutExtension(cena.path);
        string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + nome + "_BACKUP_Antes27.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 27", "Falha ao criar backup. A cena nao foi alterada.", "OK");
            return;
        }

        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 27 - Biscoitos no eixo Y");
        try
        {
            foreach (BiscoitoColetavel b in biscoitos)
            {
                Undo.RecordObject(b, "Ajustar oscilacao do biscoito");
                b.amplitudeFlutuacao = 0.08f;
                b.velocidadeFlutuacao = 1.5f;
                b.rotacaoPorSegundo = 0f;
                EditorUtility.SetDirty(b);
            }
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Undo.CollapseUndoOperations(grupoUndo);
            EditorUtility.DisplayDialog("Correcao 27 aplicada",
                biscoitos.Count + " biscoito(s) configurado(s).\n" +
                "O script atualizado impede girar ou sair do X/Z inicial.\n\n" +
                "Backup: " + backup + "\n\nTeste no Play Mode.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Correcao 27: " + ex);
            Undo.RevertAllDownToGroup(grupoUndo);
            EditorUtility.DisplayDialog("Correcao 27", "Erro ao aplicar. Verifique o Console.\nBackup: " + backup, "OK");
        }
    }
}
#endif
