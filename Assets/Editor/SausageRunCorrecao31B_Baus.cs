#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Atualiza os baus existentes da Etapa 31. Nao cria/desloca baus nem move
/// nenhum objeto da sala; corrige somente pivos, marcadores e parametros.
/// </summary>
public static class SausageRunCorrecao31B_Baus
{
    private const string MenuPath = "Sausage Run/31B - Corrigir tampa e entrada nos baus";

    [MenuItem(MenuPath)]
    private static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 31B", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Correcao 31B", "Abra e salve a cena Sala primeiro.", "OK");
            return;
        }

        List<BauTesouroEsconderijo> baus = new List<BauTesouroEsconderijo>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            baus.AddRange(root.GetComponentsInChildren<BauTesouroEsconderijo>(true));
        }
        if (baus.Count == 0)
        {
            EditorUtility.DisplayDialog("Correcao 31B", "Nenhum BauTesouroEsconderijo encontrado na cena. Esta correcao nao cria novos baus.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Correcao 31B",
            "Corrigir a dobradica, o centro de entrada e a saida de " + baus.Count + " bau(s) ja existente(s)?\n\n" +
            "O restante da fase, Maria, biscoitos e percurso ficarao intactos.\n" +
            "Um backup da cena sera criado primeiro.", "CRIAR BACKUP E APLICAR", "Cancelar")) return;

        AssegurarPasta("Assets/_SausageRun3D");
        AssegurarPasta("Assets/_SausageRun3D/Scenes");
        string backupPath = AssetDatabase.GenerateUniqueAssetPath("Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes31B.unity");
        if (!EditorSceneManager.SaveScene(scene, backupPath, true))
        {
            EditorUtility.DisplayDialog("Correcao 31B", "Nao foi possivel salvar o backup. Nenhum objeto foi alterado.", "OK");
            return;
        }

        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Correcao 31B - Tampa e entrada baus");
        int atualizados = 0;
        foreach (BauTesouroEsconderijo bau in baus)
        {
            if (bau == null) continue;
            Undo.RecordObject(bau, "Configurar bau 31B");
            bau.corrigirDobradicaDaEtapa31 = true;
            bau.centralizarCameraNoInterior = true;
            bau.ocultarModeloScoobyEnquantoDentro = true;
            bau.alturaOlhosDentro = 0.42f;
            bau.anguloAbertura = 97f;
            bau.velocidadeTampaGraus = 145f;
            bau.duracaoEntrada = 0.80f;
            EditorUtility.SetDirty(bau);

            Transform pivo = bau.tampaPivo;
            if (pivo != null && bau.name.StartsWith("BauTesouro_Esconderijo_", StringComparison.Ordinal))
            {
                Undo.RecordObject(pivo, "Ajustar dobradica traseira");
                pivo.localPosition = new Vector3(0f, 0.73f, 0.43f);
                pivo.localRotation = Quaternion.identity;
                Transform tampa = pivo.Find("Tampa_Madeira");
                if (tampa != null)
                {
                    Undo.RecordObject(tampa, "Centralizar tampa relativa a dobradica");
                    tampa.localPosition = new Vector3(0f, 0f, -0.43f);
                    EditorUtility.SetDirty(tampa);
                }
                EditorUtility.SetDirty(pivo);
            }
            if (bau.pontoInterior != null)
            {
                Undo.RecordObject(bau.pontoInterior, "Centralizar entrada dentro do bau");
                bau.pontoInterior.localPosition = new Vector3(0f, 0.06f, 0f);
                EditorUtility.SetDirty(bau.pontoInterior);
            }
            if (bau.pontoSaida != null)
            {
                Undo.RecordObject(bau.pontoSaida, "Corrigir saida do bau");
                bau.pontoSaida.localPosition = new Vector3(0f, 0.06f, -1.18f);
                EditorUtility.SetDirty(bau.pontoSaida);
            }
            atualizados++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Undo.CollapseUndoOperations(undoGroup);
        EditorUtility.DisplayDialog("Correcao 31B concluida",
            atualizados + " bau(s) corrigido(s)!\n\n" +
            "Backup: " + backupPath + "\n\n" +
            "TESTE: F abrir -> aguardar tampa -> Espaco entrar por cima da borda -> F fechar.\n" +
            "Para sair, F abrir -> Espaco sair.", "OK");
    }

    private static void AssegurarPasta(string caminho)
    {
        if (AssetDatabase.IsValidFolder(caminho)) return;
        int i = caminho.LastIndexOf('/');
        if (i < 0) return;
        string pai = caminho.Substring(0, i);
        string nome = caminho.Substring(i + 1);
        if (!AssetDatabase.IsValidFolder(pai)) AssegurarPasta(pai);
        AssetDatabase.CreateFolder(pai, nome);
    }
}
#endif
