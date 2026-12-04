using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 33: reforca a coleta dos biscoitos e posiciona a bolinha dentro da caixa.
/// Tambem adiciona cor aleatoria para a bolinha.
/// </summary>
public static class SausageRunCorrecao33_BiscoitosBolinha
{
    [MenuItem("Sausage Run/33 - Corrigir biscoitos e bolinha")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Correcao 33", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid())
        {
            EditorUtility.DisplayDialog("Correcao 33", "Nao ha cena ativa.", "OK");
            return;
        }

        int ajustados = 0;
        foreach (BiscoitoColetavel b in Object.FindObjectsByType<BiscoitoColetavel>(FindObjectsSortMode.None))
        {
            Undo.RecordObject(b, "Ajustar biscoito");
            if (b.scooby == null)
            {
                GameObject scooby = GameObject.Find("Scooby");
                if (scooby != null) b.scooby = scooby.transform;
            }
            if (b.distanciaDeColeta < 0.72f) b.distanciaDeColeta = 0.72f;
            if (b.margemAdicionalCollider < 0.10f) b.margemAdicionalCollider = 0.10f;
            EditorUtility.SetDirty(b);
            ajustados++;
        }

        DesafioBiscoitos desafio = Object.FindFirstObjectByType<DesafioBiscoitos>(FindObjectsInactive.Include);
        if (desafio != null)
        {
            List<BiscoitoColetavel> lista = new List<BiscoitoColetavel>(Object.FindObjectsByType<BiscoitoColetavel>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            Undo.RecordObject(desafio, "Reindexar biscoitos");
            desafio.biscoitos = lista.ToArray();
            foreach (BiscoitoColetavel b in desafio.biscoitos)
                if (b != null) b.desafio = desafio;
            EditorUtility.SetDirty(desafio);
        }

        BolinhaColetavel bolinha = Object.FindFirstObjectByType<BolinhaColetavel>(FindObjectsInactive.Include);
        int bolinhaCorrigida = 0;
        if (bolinha != null)
        {
            Undo.RecordObject(bolinha.transform, "Reposicionar bolinha");
            BolinhaNaCaixa helper = bolinha.GetComponent<BolinhaNaCaixa>();
            if (helper == null) helper = Undo.AddComponent<BolinhaNaCaixa>(bolinha.gameObject);
            Undo.RecordObject(helper, "Configurar helper da bolinha");
            helper.detectarAutomaticamente = true;
            helper.randomizarCorAoIniciar = true;
            helper.escalaVisual = Mathf.Max(0.20f, helper.escalaVisual);
            helper.PosicionarAgora();
            EditorUtility.SetDirty(helper);
            EditorUtility.SetDirty(bolinha);
            bolinhaCorrigida = 1;
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);

        EditorUtility.DisplayDialog(
            "Correcao 33 aplicada",
            "Biscoitos ajustados: " + ajustados + "\n" +
            "Bolinha corrigida: " + bolinhaCorrigida + "\n\n" +
            "O script agora:\n" +
            "- melhora a deteccao de coleta dos biscoitos;\n" +
            "- reposiciona a bolinha dentro da caixa;\n" +
            "- gera cor aleatoria da bolinha entre azul, roxo, verde, amarela e vermelha.\n\n" +
            "Entre em Play Mode para testar.",
            "OK");
    }
}
