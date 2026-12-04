#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Atalho independente para encontrar/abrir a janela da Etapa 38.
/// Nao cria nem altera objetos da cena.
/// </summary>
public static class SausageRunEtapa38_MenuAlternativo
{
    [MenuItem("Sausage Run/38 - Abrir casinha (alternativo)", false, 380)]
    private static void AbrirOuDiagnosticar()
    {
        Type janela = ProcurarTipo("SausageRunEtapa38_CasinhaScooby");
        if (janela != null && typeof(EditorWindow).IsAssignableFrom(janela))
        {
            EditorWindow editor = EditorWindow.GetWindow(janela);
            editor.titleContent = new GUIContent("Etapa 38 - Casinha");
            editor.Show();
            editor.Focus();
            return;
        }

        EditorUtility.DisplayDialog(
            "Etapa 38 - diagnostico",
            "A janela SausageRunEtapa38_CasinhaScooby ainda nao foi compilada.\n\n" +
            StatusArquivo("SausageRunEtapa38_CasinhaScooby") + "\n" +
            StatusArquivo("CasinhaScoobyObjetivo") + "\n" +
            StatusArquivo("SausageRunGameManager") + "\n" +
            StatusArquivo("DesafioBiscoitos") + "\n\n" +
            "Abra Window > General > Console, corrija os erros vermelhos (CS....), " +
            "aguarde a compilacao e tente novamente.\n\n" +
            "ATENCAO: nao execute instaladores antigos para tentar corrigir.",
            "OK");
    }

    [MenuItem("Sausage Run/38 - Verificar arquivos da casinha", false, 381)]
    private static void Verificar()
    {
        string relatorio =
            StatusArquivo("SausageRunEtapa38_CasinhaScooby") + "\n" +
            StatusArquivo("CasinhaScoobyObjetivo") + "\n" +
            StatusArquivo("SausageRunGameManager") + "\n" +
            StatusArquivo("DesafioBiscoitos") + "\n" +
            "\nJanela carregada: " +
            (ProcurarTipo("SausageRunEtapa38_CasinhaScooby") != null ? "SIM" : "NAO") +
            "\n\nSe algum arquivo estiver ausente, reinstale o ZIP na RAIZ do projeto. " +
            "Se os arquivos estiverem presentes mas a janela nao carregar, " +
            "verifique os erros vermelhos no Console.";
        Debug.Log("ETAPA 38 - Diagnostico:\n" + relatorio);
        EditorUtility.DisplayDialog("Verificacao Etapa 38", relatorio, "OK");
    }

    private static string StatusArquivo(string nome)
    {
        string[] guids = AssetDatabase.FindAssets(nome);
        foreach (string guid in guids)
        {
            string caminho = AssetDatabase.GUIDToAssetPath(guid);
            if (caminho.EndsWith("/" + nome + ".cs", StringComparison.OrdinalIgnoreCase))
                return "OK: " + caminho;
        }
        return "AUSENTE: " + nome + ".cs";
    }

    private static Type ProcurarTipo(string nome)
    {
        foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type tipo = assembly.GetType(nome, false);
            if (tipo != null) return tipo;
        }
        return null;
    }
}
#endif
