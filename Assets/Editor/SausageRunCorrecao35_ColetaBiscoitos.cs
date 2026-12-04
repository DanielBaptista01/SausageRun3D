using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Repara as referências da missão dos 5 biscoitos sem criar, mover ou apagar objetos.
/// </summary>
public static class SausageRunCorrecao35_ColetaBiscoitos
{
    [MenuItem("Sausage Run/35 - Diagnosticar e corrigir coleta dos biscoitos")]
    public static void Corrigir()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correção 35", "Saia do Play Mode antes de corrigir.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correção 35", "Abra a cena Sala e salve-a primeiro.", "OK");
            return;
        }

        DesafioBiscoitos[] desafios = UnityEngine.Object.FindObjectsByType<DesafioBiscoitos>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        DesafioBiscoitos desafio = desafios.FirstOrDefault(d => d != null && d.isActiveAndEnabled) ??
                                   desafios.FirstOrDefault(d => d != null);
        if (desafio == null)
        {
            EditorUtility.DisplayDialog("Correção 35", "Não encontrei DesafioBiscoitos. Nenhuma alteração aplicada.", "OK");
            return;
        }

        GameObject jogador = GameObject.Find("Scooby");
        if (jogador == null)
        {
            EditorUtility.DisplayDialog("Correção 35", "Não encontrei Scooby ativo. Nenhuma alteração aplicada.", "OK");
            return;
        }

        BiscoitoColetavel[] existentes = UnityEngine.Object.FindObjectsByType<BiscoitoColetavel>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        List<BiscoitoColetavel> ativos = existentes.Where(b => b != null && b.gameObject.activeInHierarchy).ToList();
        BiscoitoColetavel[] listaAtual = desafio.biscoitos ?? new BiscoitoColetavel[0];
        bool listaValida = listaAtual.Length == 5 &&
            listaAtual.All(b => b != null && b.gameObject.scene == cena) &&
            listaAtual.Distinct().Count() == 5;

        BiscoitoColetavel[] listaFinal = listaValida ? listaAtual : null;
        bool reconstruirLista = false;
        if (!listaValida && ativos.Count == 5)
        {
            listaFinal = ativos.OrderBy(b => Caminho(b.transform)).ToArray();
            reconstruirLista = true;
        }

        if (listaFinal == null)
        {
            EditorUtility.DisplayDialog("Correção 35 - Diagnóstico",
                "Não consigo identificar com segurança os 5 biscoitos válidos.\n\n" +
                "Registrados no desafio: " + listaAtual.Length + "\n" +
                "Objetos BiscoitoColetavel ativos: " + ativos.Count + "\n\n" +
                "Se houver duplicatas antigas ativas, desative apenas as duplicatas " +
                "ou atribua manualmente os cinco corretos no campo biscoitos " +
                "de DesafioBiscoitos e execute novamente.\n\n" +
                "Nenhuma alteração foi feita.", "OK");
            return;
        }

        int inativos = listaFinal.Count(b => b != null && !b.gameObject.activeInHierarchy);
        string resumo =
            "Missão: " + Caminho(desafio.transform) + "\n" +
            "Biscoitos registrados: " + listaAtual.Length + "\n" +
            "Biscoitos ativos na cena: " + ativos.Count + "\n" +
            "Biscoitos registrados inativos: " + inativos + "\n" +
            "Reconstruir lista com os 5 ativos: " + (reconstruirLista ? "SIM" : "NÃO") + "\n\n" +
            "Ajustar vínculo com Scooby, missão, alcance e componentes de coleta.\n" +
            "Os biscoitos e móveis NÃO serão reposicionados nem redimensionados.";

        if (!EditorUtility.DisplayDialog("Correção 35 - Diagnóstico", resumo,
                                         "CRIAR BACKUP E CORRIGIR", "Cancelar"))
            return;

        // Não aplicar sem backup físico. Garante recuperação caso o projeto seja diferente.
        try
        {
            EditorSceneManager.SaveScene(cena);
            string raiz = Directory.GetParent(Application.dataPath).FullName;
            string pasta = Path.Combine(raiz, "Backups_SausageRun");
            Directory.CreateDirectory(pasta);
            string destino = Path.Combine(pasta,
                Path.GetFileNameWithoutExtension(cena.path) + "_Antes_35_" +
                DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity");
            File.Copy(Path.Combine(raiz, cena.path), destino);
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("Correção 35", "Erro ao criar backup. Nada foi alterado:\n" + e.Message, "OK");
            return;
        }

        Undo.RecordObject(desafio, "Correção 35 - vincular 5 biscoitos");
        if (reconstruirLista) desafio.biscoitos = listaFinal;

        foreach (BiscoitoColetavel b in listaFinal)
        {
            if (b == null) continue;
            Undo.RecordObject(b, "Correção 35 - habilitar coleta");
            b.scooby = jogador.transform;
            b.desafio = desafio;
            b.enabled = true;
            b.distanciaDeColeta = Mathf.Max(0.90f, b.distanciaDeColeta);
            b.distanciaContatoDireto = Mathf.Max(0.60f, b.distanciaContatoDireto);
            b.margemAdicionalCollider = Mathf.Max(0.10f, b.margemAdicionalCollider);
            EditorUtility.SetDirty(b);
        }

        EditorUtility.SetDirty(desafio);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);

        EditorUtility.DisplayDialog("Correção 35 aplicada",
            "A coleta automática foi reparada nos cinco biscoitos registrados.\n" +
            (inativos > 0 ? "ATENÇÃO: " + inativos + " biscoito(s) ainda está(ão) INATIVO(S). " +
                            "Ative os cinco que fazem parte da fase.\n" : "") +
            "\nBackup: pasta Backups_SausageRun, na raiz do projeto.\n" +
            "Teste encostando no biscoito. O contador deve aumentar imediatamente.", "OK");
    }

    private static string Caminho(Transform t)
    {
        if (t == null) return "(sem referência)";
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent)
            s = p.name + "/" + s;
        return s;
    }
}
