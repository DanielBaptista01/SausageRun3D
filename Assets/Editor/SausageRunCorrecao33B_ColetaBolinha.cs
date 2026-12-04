using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 33B: repara apenas as referencias dos biscoitos e o posicionamento
/// da bolinha na caixa ORIGINAL da Etapa 7, sem tocar em mobilia ou percursos.
/// </summary>
public static class SausageRunCorrecao33B_ColetaBolinha
{
    [MenuItem("Sausage Run/33B - Corrigir coleta e bolinha na caixa")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 33B",
                "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 33B",
                "Abra e salve a cena Sala antes de aplicar.", "OK");
            return;
        }

        BiscoitoColetavel[] todosBiscoitos = UnityEngine.Object.FindObjectsByType<BiscoitoColetavel>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        DesafioBiscoitos desafio = BuscarDesafio();
        BolinhaColetavel bolinha = BuscarBolinha();
        Transform piso = EncontrarPisoDaCaixa(desafio);

        if (bolinha == null || piso == null)
        {
            string motivo = bolinha == null
                ? "Nao encontrei BolinhaColetavel na cena."
                : "Nao encontrei o piso original 'Bau_Bola_Piso' da caixa da bolinha.";
            EditorUtility.DisplayDialog("Correcao 33B",
                motivo + "\n\nNada foi alterado. Confira a Hierarchy.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Correcao 33B",
            "Corrigir a deteccao dos biscoitos e posicionar a bolinha DENTRO da caixa do objetivo?\n\n" +
            "Biscoitos existentes: " + todosBiscoitos.Length + "\n" +
            "Total registrado na missao: " + (desafio != null ? desafio.Total : 0) + "\n" +
            "Piso encontrado: " + Caminho(piso) + "\n\n" +
            "Nenhum movel, baú, grade ou percurso sera alterado.",
            "CRIAR BACKUP E APLICAR", "Cancelar")) return;

        // Copia de seguranca fisica da cena existente (fora de Assets).
        try
        {
            EditorSceneManager.SaveScene(cena);
            string raizProjeto = Directory.GetParent(Application.dataPath).FullName;
            string pastaBackups = Path.Combine(raizProjeto, "Backups_SausageRun");
            Directory.CreateDirectory(pastaBackups);
            string nome = Path.GetFileNameWithoutExtension(cena.path);
            string backup = Path.Combine(pastaBackups,
                nome + "_Antes_33B_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
            File.Copy(Path.Combine(raizProjeto, cena.path), backup, false);
        }
        catch (Exception e)
        {
            EditorUtility.DisplayDialog("Correcao 33B",
                "Falha ao fazer backup da cena. Nada foi alterado.\n\n" + e.Message, "OK");
            return;
        }

        GameObject scooby = GameObject.Find("Scooby");
        int atualizados = 0;
        // Preservar a lista atual dos 5 biscoitos. Nao adicionamos biscuits
        // de grupos antigos desativados, que poderiam mudar o objetivo 5/5.
        if (desafio != null && desafio.biscoitos != null && desafio.biscoitos.Length > 0)
        {
            foreach (BiscoitoColetavel b in desafio.biscoitos)
            {
                if (b == null) continue;
                Undo.RecordObject(b, "Correcao 33B: biscoito");
                b.desafio = desafio;
                if (b.scooby == null && scooby != null) b.scooby = scooby.transform;
                b.distanciaDeColeta = Mathf.Max(0.80f, b.distanciaDeColeta);
                b.margemAdicionalCollider = Mathf.Max(0.08f, b.margemAdicionalCollider);
                b.distanciaContatoDireto = Mathf.Max(0.28f, b.distanciaContatoDireto);
                EditorUtility.SetDirty(b);
                atualizados++;
            }
        }
        else
        {
            foreach (BiscoitoColetavel b in todosBiscoitos)
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                Undo.RecordObject(b, "Correcao 33B: biscoito");
                if (desafio != null) b.desafio = desafio;
                if (b.scooby == null && scooby != null) b.scooby = scooby.transform;
                b.distanciaDeColeta = Mathf.Max(0.80f, b.distanciaDeColeta);
                EditorUtility.SetDirty(b);
                atualizados++;
            }
        }

        Undo.RecordObject(bolinha.gameObject, "Correcao 33B: tornar bolinha visivel");
        bolinha.gameObject.SetActive(true);

        BolinhaNaCaixa posicionador = bolinha.GetComponent<BolinhaNaCaixa>();
        if (posicionador == null)
            posicionador = Undo.AddComponent<BolinhaNaCaixa>(bolinha.gameObject);
        Undo.RecordObject(posicionador, "Correcao 33B: vincular caixa do objetivo");
        posicionador.pisoDaCaixa = piso;
        posicionador.caixaRaiz = piso.parent;
        posicionador.detectarAutomaticamente = false; // Nunca escolher outro bau.
        posicionador.randomizarCorAoIniciar = true;
        EditorUtility.SetDirty(posicionador);

        Undo.RecordObject(bolinha.transform, "Correcao 33B: colocar bolinha na caixa");
        bool conseguiu = posicionador.PosicionarAgora();
        foreach (Renderer r in bolinha.GetComponentsInChildren<Renderer>(true))
        {
            Undo.RecordObject(r, "Correcao 33B: mostrar bolinha");
            r.enabled = true;
            EditorUtility.SetDirty(r);
        }
        EditorUtility.SetDirty(bolinha);

        if (desafio != null)
        {
            Undo.RecordObject(desafio, "Correcao 33B: referencias da missao");
            desafio.bolinha = bolinha;
            EditorUtility.SetDirty(desafio);
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        Selection.activeGameObject = bolinha.gameObject;
        EditorGUIUtility.PingObject(bolinha.gameObject);

        EditorUtility.DisplayDialog("Correcao 33B aplicada",
            "Biscoitos da missao ajustados: " + atualizados + "\n" +
            "Bolinha posicionada: " + (conseguiu ? "SIM" : "NAO") + "\n" +
            "Piso vinculado: " + Caminho(piso) + "\n" +
            "Cor: aleatoria ao iniciar cada partida.\n\n" +
            "A bolinha fica visivel desde 0/5, mas continua trancada ate 5/5.\n\n" +
            "Backup criado em Backups_SausageRun, fora de Assets.", "OK");
    }

    private static DesafioBiscoitos BuscarDesafio()
    {
        DesafioBiscoitos[] list = UnityEngine.Object.FindObjectsByType<DesafioBiscoitos>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (DesafioBiscoitos d in list) if (d != null && d.enabled) return d;
        return list.Length > 0 ? list[0] : null;
    }

    private static BolinhaColetavel BuscarBolinha()
    {
        BolinhaColetavel[] list = UnityEngine.Object.FindObjectsByType<BolinhaColetavel>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (BolinhaColetavel b in list)
            if (b != null && b.gameObject.name == "Bolinha") return b;
        return list.Length > 0 ? list[0] : null;
    }

    private static Transform EncontrarPisoDaCaixa(DesafioBiscoitos desafio)
    {
        if (desafio != null && desafio.portaoDaBolinha != null)
        {
            Transform pai = desafio.portaoDaBolinha.transform.parent;
            if (pai != null)
            {
                Transform piso = pai.Find("Bau_Bola_Piso");
                if (piso != null) return piso;
            }
        }
        Transform[] todos = UnityEngine.Object.FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Transform t in todos)
        {
            if (t == null) continue;
            if (t.name == "Bau_Bola_Piso" || t.name == "Baú_Bola_Piso" ||
                t.name == "Bau_Bolinha_Piso") return t;
        }
        return null;
    }

    private static string Caminho(Transform t)
    {
        if (t == null) return "(nulo)";
        string caminho = t.name;
        Transform pai = t.parent;
        while (pai != null)
        {
            caminho = pai.name + "/" + caminho;
            pai = pai.parent;
        }
        return caminho;
    }
}
