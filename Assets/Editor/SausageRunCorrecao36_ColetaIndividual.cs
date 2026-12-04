using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Diagnostico e reparo conservador: nao cria, nao move, nao exclui biscoitos.
/// Usa backup fisico da cena e valida as cinco referencias da missao.
/// </summary>
public static class SausageRunCorrecao36_ColetaIndividual
{
    [MenuItem("Sausage Run/36 - Corrigir sumico coletivo dos biscoitos")]
    public static void Executar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 36", "Saia do Play Mode antes de continuar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 36", "Abra e salve a cena Sala primeiro.", "OK");
            return;
        }

        DesafioBiscoitos[] desafios = UnityEngine.Object.FindObjectsByType<DesafioBiscoitos>(
            FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(x => x != null && x.gameObject.scene == cena).ToArray();
        if (desafios.Length != 1)
        {
            EditorUtility.DisplayDialog("Correcao 36 - verificar referencias",
                "Foram encontradas " + desafios.Length + " missoes DesafioBiscoitos. " +
                "E necessario haver exatamente UMA nesta cena para reparar sem riscos. " +
                "Nenhuma alteracao foi feita.", "OK");
            return;
        }
        DesafioBiscoitos desafio = desafios[0];

        BiscoitoColetavel[] todos = UnityEngine.Object.FindObjectsByType<BiscoitoColetavel>(
            FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(x => x != null && x.gameObject.scene == cena).ToArray();
        BiscoitoColetavel[] ativos = todos.Where(x => x.gameObject.activeInHierarchy).ToArray();
        BiscoitoColetavel[] atual = desafio.biscoitos ?? new BiscoitoColetavel[0];
        bool listaValida = atual.Length == 5 && atual.All(x => x != null && x.gameObject.scene == cena) &&
                           atual.Distinct().Count() == 5;
        BiscoitoColetavel[] lista;

        if (listaValida)
        {
            lista = atual;
        }
        else if (ativos.Length == 5)
        {
            lista = ativos.OrderBy(x => Caminho(x.transform), StringComparer.OrdinalIgnoreCase).ToArray();
        }
        else
        {
            EditorUtility.DisplayDialog("Correcao 36 - diagnostico",
                "A lista da missao nao tem cinco referencias distintas.\n" +
                "Registrados: " + atual.Length + " | Biscoitos ativos: " + ativos.Length +
                " | Total encontrado: " + todos.Length + "\n\n" +
                "Nao e seguro escolher automaticamente quais sao os cinco itens. " +
                "Verifique DesafioBiscoitos > Biscoitos no Inspector. Nenhuma alteracao foi feita.",
                "OK");
            return;
        }

        foreach (BiscoitoColetavel cookie in lista)
        {
            foreach (BiscoitoColetavel outro in cookie.GetComponentsInChildren<BiscoitoColetavel>(true))
            {
                if (outro == cookie) continue;
                EditorUtility.DisplayDialog("Correcao 36 - hierarquia inadequada",
                    "O objeto '" + Caminho(cookie.transform) + "' CONTEM outro biscoito: '" +
                    Caminho(outro.transform) + "'.\n\n" +
                    "Isso pode fazer outros biscoitos sumirem ao desativar o pai. " +
                    "Separe os biscoitos na Hierarchy, como IRMAOS sob o grupo de biscoitos.\n" +
                    "Nenhum objeto foi modificado.", "OK");
                return;
            }
        }

        GameObject jogador = GameObject.Find("Scooby");
        if (jogador == null)
        {
            EditorUtility.DisplayDialog("Correcao 36", "Nao encontrei Scooby na cena.", "OK");
            return;
        }

        string resumo = "MISSAO: " + Caminho(desafio.transform) + "\n" +
                        "Coletores encontrados: " + todos.Length + "\n" +
                        "Registrados: 5 distintos\n\n";
        for (int i = 0; i < lista.Length; ++i)
        {
            BiscoitoColetavel b = lista[i];
            resumo += (i + 1) + ". " + b.name + " @ " + b.transform.position.ToString("F2") + "\n";
        }
        resumo += "\nAjustar somente distancia individual, Scooby e referencias da missao. " +
                  "Nenhuma posicao, escala, malha ou movel sera alterado.";
        if (!EditorUtility.DisplayDialog("Correcao 36 - diagnostico", resumo,
            "CRIAR BACKUP E CORRIGIR", "Cancelar"))
            return;

        try
        {
            EditorSceneManager.SaveScene(cena);
            string raiz = Directory.GetParent(Application.dataPath).FullName;
            string dir = Path.Combine(raiz, "Backups_SausageRun");
            Directory.CreateDirectory(dir);
            string origem = Path.Combine(raiz, cena.path);
            string destino = Path.Combine(dir, Path.GetFileNameWithoutExtension(cena.path) +
                "_Antes_36_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity");
            File.Copy(origem, destino);
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog("Correcao 36", "Falha ao criar backup. Cancelado:\n" + ex.Message, "OK");
            return;
        }

        Undo.RecordObject(desafio, "Correcao 36 - revisar referencias dos 5 biscoitos");
        desafio.biscoitos = lista;
        foreach (BiscoitoColetavel b in lista)
        {
            Undo.RecordObject(b, "Correcao 36 - restringir alcance individual");
            b.scooby = jogador.transform;
            b.desafio = desafio;
            b.enabled = true;
            b.distanciaDeColeta = 0.42f;
            b.margemAdicionalCollider = 0f;
            b.distanciaContatoDireto = 0.20f;
            EditorUtility.SetDirty(b);
        }
        EditorUtility.SetDirty(desafio);
        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);

        EditorUtility.DisplayDialog("Correcao 36 aplicada",
            "Agora cada biscoito e detectado pela propria posicao e pelo corpo do Scooby. " +
            "Ao coletar, somente a geometria do item alcancado e ocultada.\n\n" +
            "Backup salvo em Backups_SausageRun.\n\n" +
            "Teste: coletar o primeiro deve resultar em 1/5; os outros quatro " +
            "devem continuar visiveis nos seus lugares.", "OK");
    }

    private static string Caminho(Transform t)
    {
        if (t == null) return "(sem referencia)";
        string texto = t.name;
        for (Transform pai = t.parent; pai != null; pai = pai.parent)
            texto = pai.name + "/" + texto;
        return texto;
    }
}
