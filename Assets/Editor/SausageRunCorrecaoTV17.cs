using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;

/// <summary>
/// Correcao 17: organizacao LOCALIZADA do canto da TV na cena Sala (Etapa 14 + correcao 16).
/// Nao cria objetos, nao altera scripts de jogabilidade, nem move biscoitos.
/// - alinha TV + rack como um conjunto realista;
/// - organiza o banco de acesso sem encostar no armario;
/// - remove apenas duplicatas visuais antigas que invadem essa regiao.
/// </summary>
public static class SausageRunCorrecaoTV17
{
    private const string RootName = "SausageRun_Prototipo";
    private const string Etapa14 = "14_SalaDeEstar_Anos2000_RotasNaturais";
    private const string PastaCenas = "Assets/_SausageRun3D/Scenes";

    [MenuItem("Sausage Run/17 - Organizar somente o canto da TV")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 17", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path) ||
            !cena.name.Equals("Sala", StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("Correcao 17", "Abra a cena 'Sala' e salve-a antes de continuar.", "OK");
            return;
        }

        GameObject raiz = GameObject.Find(RootName);
        Transform versao14 = raiz != null ? raiz.transform.Find(Etapa14) : null;
        Transform base14 = versao14 != null ? versao14.Find("01_Moveis_Base") : null;
        Transform rack = Filha(base14, "Rack_TV_Corpo");
        Transform tampo = Filha(base14, "Rack_TV_Tampo");
        Transform peTv = Filha(base14, "Rack_TV_TV_Base");
        Transform telaTv = Filha(base14, "Rack_TV_TV_Tela");
        Transform banquinho = Filha(base14, "Banco_TV_Acesso");

        if (versao14 == null || !versao14.gameObject.activeInHierarchy ||
            rack == null || tampo == null || peTv == null || telaTv == null || banquinho == null)
        {
            EditorUtility.DisplayDialog("Correcao 17",
                "A estrutura da Etapa 14 nao foi encontrada/esta desativada. " +
                "Esta correcao nao executa mudancas parciais. Ative a Etapa 14 (correcao 15B) antes.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PastaCenas))
        {
            EditorUtility.DisplayDialog("Correcao 17", "Pasta de backup nao encontrada: " + PastaCenas, "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run — Correcao 17",
            "Organizar somente a regiao da TV, sem criar nada novo?\n\n" +
            "• rack e TV alinhados em uma area livre da parede\n" +
            "• banco de acesso afastado do rack\n" +
            "• duplicatas antigas desligadas APENAS se invadirem essa area\n" +
            "• janela, prateleiras, rampas, biscoitos e demais moveis preservados\n\n" +
            "A cena tera backup antes de qualquer mudanca.", "Corrigir", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaCenas + "/Sala_BACKUP_AntesCorrecao17.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 17", "Nao foi possivel salvar o backup. Nada foi alterado.", "OK");
            return;
        }

        try
        {
            // TV deslocada para a regiao solida da parede, longe da janela (a direita).
            // Medidas absolutas tornam a operacao idempotente (pode ser executada novamente).
            // Nao altere as dimensoes deste conjunto sem ajustar os apoios.
            Ajustar(rack, new Vector3(-1.65f, 0.41f, -3.02f), new Vector3(2.25f, 0.82f, 0.68f));
            Ajustar(tampo, new Vector3(-1.65f, 0.86f, -3.02f), new Vector3(2.31f, 0.10f, 0.74f));
            // topo tampo = .91; base TV inicia em .915 e termina em 1.065.
            Ajustar(peTv, new Vector3(-1.65f, 0.99f, -3.00f), new Vector3(.30f, .15f, .25f));
            // tela TV apoia exatamente sobre a base (sem flutuar ou entrar no rack).
            Ajustar(telaTv, new Vector3(-1.65f, 1.455f, -3.00f), new Vector3(1.38f, .78f, .10f));
            // Banco permanece como primeiro apoio do percurso aereo da TV.
            Ajustar(banquinho, new Vector3(-1.90f, .23f, -1.73f), new Vector3(.88f, .46f, .56f));

            Physics.SyncTransforms();

            // Somente moveis antigos em uma regiao muito localizada. Nao toca no grupo 14,
            // no terreno, nas paredes, nas janelas, na porta nem nos biscoitos.
            int duplicatas = LimparDuplicatasAntigas(raiz.transform);

            // Atualiza a malha de navegacao somente se havia duplicatas com colisores.
            if (duplicatas > 0)
            {
                GameObject objetoNav = GameObject.Find("Sala_NavMesh");
                NavMeshSurface surface = objetoNav != null ? objetoNav.GetComponent<NavMeshSurface>() : null;
                if (surface != null)
                {
                    try { surface.BuildNavMesh(); }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("Correcao 17: faca Bake manual da NavMesh se a Maria travar: " + ex.Message);
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Selection.activeTransform = rack;
            EditorGUIUtility.PingObject(rack.gameObject);

            EditorUtility.DisplayDialog("Correcao 17 aplicada",
                "Canto da TV organizado sem criar objetos.\n\n" +
                "• tela apoiada no rack\n" +
                "• banco de acesso afastado\n" +
                "• objetos antigos em conflito desativados: " + duplicatas + "\n\n" +
                "A rampa e o biscoito nao foram alterados.\n\n" +
                "Backup: " + backup + "\n\n" +
                "Teste em Play: janela, percurso da TV, pegada do biscoito e passagem da Maria.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Sausage Run — Correcao 17: " + ex);
            EditorUtility.DisplayDialog("Correcao 17",
                "Erro ao aplicar. Consulte o Console. O backup original esta em:\n" + backup, "OK");
        }
    }

    private static Transform Filha(Transform pai, string nome)
    {
        return pai != null ? pai.Find(nome) : null;
    }

    private static void Ajustar(Transform objeto, Vector3 posicao, Vector3 escala)
    {
        Undo.RecordObject(objeto, "Organizar canto da TV");
        objeto.position = posicao;
        objeto.localScale = escala;
        EditorUtility.SetDirty(objeto);
    }

    /// <summary>
    /// Busca APENAS nos grupos historicos de moveis. Desativa geometria antiga
    /// no miolo do canto da TV. As partes essenciais sao excluidas por grupo/nome.
    /// </summary>
    private static int LimparDuplicatasAntigas(Transform raiz)
    {
        List<Transform> origens = new List<Transform>();
        // Modulos de moveis de geracoes anteriores, possivelmente ainda ativados.
        Adicionar(origens, raiz, "06B_Expansao/01_Novos_Moveis_Sala");
        Adicionar(origens, raiz, "06B_LabirintosFechados/01_Sala_Labirintos");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/01_Sofa_e_Tunel");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/02_Mesa_de_Jantar");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/03_Forte_de_Almofadas");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/04_Estantes_e_Caixas");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/05_Rack_e_Passagem_Secreta");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/10_Objetos_Extras_Sala");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/06C_Percursos_Obrigatorios");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/06D_SalaDeEstar_ComDesafios");
        Adicionar(origens, raiz, "07_Desafio_Biscoitos/06E_Sala_Mais_Desafiadora");

        // Regiao do rack e area imediata em frente. Fora dela nada muda.
        Bounds zonaTv = new Bounds(new Vector3(-1.45f, 1.0f, -2.80f), new Vector3(4.20f, 2.50f, 2.45f));
        int ocultos = 0;
        foreach (Transform origem in origens)
        {
            if (origem == null || !origem.gameObject.activeInHierarchy) continue;
            foreach (Renderer rend in origem.GetComponentsInChildren<Renderer>(false))
            {
                if (rend == null || !rend.gameObject.activeInHierarchy) continue;
                if (EhEstruturalOuObjetivo(rend.transform)) continue;
                Bounds b = rend.bounds;
                if (!zonaTv.Intersects(b)) continue;
                // Proibe ocultar objetos enormes: nao sao props isolados.
                if (b.size.x > 4.0f || b.size.y > 2.6f || b.size.z > 3.0f) continue;
                if (!zonaTv.Contains(b.center)) continue;

                GameObject go = rend.gameObject;
                Undo.RecordObject(go, "Ocultar duplicata antiga na area da TV");
                go.SetActive(false);
                EditorUtility.SetDirty(go);
                ocultos++;
                Debug.Log("Sausage Run 17: duplicata antiga desativada: " + Caminho(rend.transform));
            }
        }
        return ocultos;
    }

    private static void Adicionar(List<Transform> saida, Transform raiz, string caminho)
    {
        Transform t = raiz.Find(caminho);
        if (t != null) saida.Add(t);
    }

    private static bool EhEstruturalOuObjetivo(Transform t)
    {
        for (Transform atual = t; atual != null; atual = atual.parent)
        {
            string nome = atual.name.ToLowerInvariant();
            if (nome.Contains("biscoito") || nome.Contains("bolinha") ||
                nome.Contains("porta") || nome.Contains("janela") ||
                nome.Contains("parede") || nome.Contains("piso") ||
                nome.Contains("teto") || nome.Contains("navmesh") ||
                nome.Contains("scooby") || nome.Contains("maria") ||
                nome.Contains("grade") || nome.Contains("escada") ||
                nome.Contains("corredor"))
                return true;
        }
        return false;
    }

    private static string Caminho(Transform t)
    {
        string caminho = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            caminho = t.name + "/" + caminho;
        }
        return caminho;
    }
}
