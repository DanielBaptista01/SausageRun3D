using System;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 18 para a sala da etapa 14/15B/16.
/// Desliga a regiao 17 que foi criada fora da sala e ajusta APENAS a TV/rack
/// existentes na etapa 14, com coordenadas calculadas a partir de Chao_Sala.
/// Nao cria moveis, nao altera prateleiras ou percursos, nao altera scripts runtime.
/// </summary>
public static class SausageRunCorrecao18_DentroDaSala
{
    private const string CaminhoMenu = "Sausage Run/18 - Corrigir regiao da TV fora do mapa";
    private const string PastaCenas = "Assets/_SausageRun3D/Scenes";

    [MenuItem(CaminhoMenu)]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 18", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 18", "Abra e salve a cena Sala antes de continuar.", "OK");
            return;
        }

        GameObject cenaRaiz = GameObject.Find("SausageRun_Prototipo");
        Transform etapa14 = cenaRaiz == null ? null : cenaRaiz.transform.Find("14_SalaDeEstar_Anos2000_RotasNaturais");
        Transform moveis14 = etapa14 == null ? null : etapa14.Find("01_Moveis_Base");
        Transform pisos = cenaRaiz == null ? null : cenaRaiz.transform.Find("01_Pisos");
        Transform pisoSala = pisos == null ? null : pisos.Find("Chao_Sala");
        Renderer rendererPiso = pisoSala == null ? null : pisoSala.GetComponent<Renderer>();

        Transform corpo = Pegar(moveis14, "Rack_TV_Corpo");
        Transform tampo = Pegar(moveis14, "Rack_TV_Tampo");
        Transform suporte = Pegar(moveis14, "Rack_TV_TV_Base");
        Transform tela = Pegar(moveis14, "Rack_TV_TV_Tela");
        Transform banco = Pegar(moveis14, "Banco_TV_Acesso");

        if (etapa14 == null || !etapa14.gameObject.activeInHierarchy ||
            rendererPiso == null || corpo == null || tampo == null ||
            suporte == null || tela == null || banco == null)
        {
            EditorUtility.DisplayDialog("Correcao 18",
                "Nao encontrei a estrutura completa da Etapa 14 ativa ou o Chao_Sala.\n\n" +
                "Por seguranca, nenhuma alteracao foi feita. Restaure a cena Sala da Etapa 14/15B antes de tentar.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PastaCenas))
        {
            EditorUtility.DisplayDialog("Correcao 18", "Nao encontrei a pasta de backup " + PastaCenas + ".", "OK");
            return;
        }

        // Limites reais do piso ampliado: normalmente X[-9,9], Z[-5,9].
        // Rack colocado na parede frontal solida, a esquerda da janela.
        Bounds sala = rendererPiso.bounds;
        float centroX = Mathf.Clamp(sala.center.x - 1.65f,
                                    sala.min.x + 1.35f, sala.max.x - 1.35f);
        float centroZ = sala.min.z + 1.98f;
        float nivelPiso = sala.max.y;
        if (sala.size.x < 7f || sala.size.z < 6f ||
            centroZ - .42f < sala.min.z || centroZ + .42f > sala.max.z)
        {
            EditorUtility.DisplayDialog("Correcao 18", "As dimensoes do piso nao parecem ser as da sala. Operacao cancelada.", "OK");
            return;
        }

        GameObject grupo17 = EncontrarGrupo17(cena);
        if (!EditorUtility.DisplayDialog("Sausage Run - Correcao 18",
            "Ajustar a regiao da TV DENTRO do mapa?\n\n" +
            "• desativar o grupo 17 criado fora do piso\n" +
            "• usar somente TV/rack/banco JA existentes na Etapa 14\n" +
            "• posicionar o conjunto sobre o Chao_Sala\n" +
            "• recuperar biscoitos que eventualmente ficaram fora do piso\n" +
            "• preservar os outros moveis, rotas, portas e janelas\n\n" +
            "Backup da cena sera criado antes de aplicar.",
            "Corrigir", "Cancelar")) return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaCenas + "/Sala_BACKUP_AntesCorrecao18.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 18", "Falhou ao criar backup. Nada foi modificado.", "OK");
            return;
        }

        try
        {
            // 1) Desliga APENAS os moveis novos da Etapa 17. Nao os apaga.
            if (grupo17 != null && grupo17.activeSelf)
            {
                Undo.RecordObject(grupo17, "Desligar versao 17 fora do mapa");
                grupo17.SetActive(false);
                EditorUtility.SetDirty(grupo17);
            }

            // 2) Reativa apenas as pecas essenciais da TV preexistente da etapa 14.
            Ativar(corpo);
            Ativar(tampo);
            Ativar(suporte);
            Ativar(tela);
            Ativar(banco);

            // 3) A TV realmente apoia no rack: topo do rack=.91; base TV=.91..1.04;
            //    tela comeca em 1.04. Tudo medido a partir do piso.
            Ajustar(corpo,   new Vector3(centroX, nivelPiso + .41f,  centroZ),          new Vector3(2.25f, .82f, .68f));
            Ajustar(tampo,   new Vector3(centroX, nivelPiso + .86f,  centroZ),          new Vector3(2.31f, .10f, .74f));
            Ajustar(suporte, new Vector3(centroX, nivelPiso + .975f, centroZ + .02f),  new Vector3(.30f, .13f, .25f));
            Ajustar(tela,    new Vector3(centroX, nivelPiso + 1.43f, centroZ + .02f),  new Vector3(1.38f, .78f, .10f));
            Ajustar(banco,   new Vector3(centroX - .25f, nivelPiso + .23f, centroZ + 1.28f), new Vector3(.88f, .46f, .56f));

            // 4) Corrige SOMENTE biscoitos cujas coordenadas X/Z estao fora do Chao_Sala.
            int biscoitosRecuperados = RecuperarBiscoitosForaDaSala(cenaRaiz.transform, sala);

            Physics.SyncTransforms();
            GameObject navObj = GameObject.Find("Sala_NavMesh");
            NavMeshSurface nav = navObj != null ? navObj.GetComponent<NavMeshSurface>() : null;
            if (nav != null)
            {
                try { nav.BuildNavMesh(); }
                catch (Exception e) { Debug.LogWarning("Correcao 18: refaca Bake da NavMesh se Maria travar. " + e.Message); }
            }

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Selection.activeTransform = corpo;
            EditorGUIUtility.PingObject(corpo.gameObject);
            EditorUtility.DisplayDialog("Correcao 18 aplicada",
                "O conjunto 17 fora do mapa foi desativado.\n" +
                "A TV e o rack da Etapa 14 foram organizados dentro da sala.\n" +
                "Biscoitos recuperados: " + biscoitosRecuperados + ".\n\n" +
                "Backup: " + backup + "\n\n" +
                "Verifique na Scene e depois no Play antes de continuar.", "OK");
        }
        catch (Exception e)
        {
            Debug.LogError("Correcao 18: " + e);
            EditorUtility.DisplayDialog("Correcao 18", "Erro. Consulte Console e use backup:\n" + backup, "OK");
        }
    }

    private static Transform Pegar(Transform pai, string nome)
    {
        return pai == null ? null : pai.Find(nome);
    }

    private static void Ativar(Transform t)
    {
        if (t.gameObject.activeSelf) return;
        Undo.RecordObject(t.gameObject, "Reativar TV existente");
        t.gameObject.SetActive(true);
        EditorUtility.SetDirty(t.gameObject);
    }

    private static void Ajustar(Transform t, Vector3 pos, Vector3 escala)
    {
        Undo.RecordObject(t, "Mover TV para dentro da sala");
        t.position = pos;
        t.localScale = escala;
        EditorUtility.SetDirty(t);
    }

    private static GameObject EncontrarGrupo17(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == "17_RegiaoTV_Natural") return go;
        return null;
    }

    private static int RecuperarBiscoitosForaDaSala(Transform raiz, Bounds sala)
    {
        Transform fase = raiz.Find("07_Desafio_Biscoitos");
        DesafioBiscoitos desafio = fase == null ? null : fase.GetComponent<DesafioBiscoitos>();
        Transform g14 = raiz.Find("14_SalaDeEstar_Anos2000_RotasNaturais");
        Transform rotas = g14 == null ? null : g14.Find("02_Rotas_Aereas");
        if (desafio == null || desafio.biscoitos == null || rotas == null) return 0;

        string[] grupos =
        {
            null,
            "01_Rota_Sofa_EstanteEsquerda",
            "02_Rota_Aparador_Direito",
            "03_Rota_Estante_Fundo",
            "04_Rota_Parede_TV"
        };
        string[] plataformas =
        {
            null,
            "L_Plataforma_Final",
            "R_Plataforma_Final",
            "B_Plataforma_Final",
            "F_Plataforma_Final"
        };
        int cont = 0;
        for (int i = 1; i < desafio.biscoitos.Length && i < grupos.Length; i++)
        {
            BiscoitoColetavel b = desafio.biscoitos[i];
            if (b == null) continue;
            Vector3 p = b.transform.position;
            bool fora = p.x < sala.min.x + .2f || p.x > sala.max.x - .2f ||
                        p.z < sala.min.z + .2f || p.z > sala.max.z - .2f ||
                        p.y < sala.max.y - .15f;
            if (!fora) continue;

            Transform rota = rotas.Find(grupos[i]);
            Transform plataforma = rota == null ? null : rota.Find(plataformas[i]);
            if (plataforma == null || !plataforma.gameObject.activeInHierarchy) continue;
            Renderer render = plataforma.GetComponent<Renderer>();
            if (render == null) continue;
            Vector3 novo = render.bounds.center;
            novo.y = render.bounds.max.y + .18f;
            Undo.RecordObject(b.transform, "Recuperar biscoito fora do mapa");
            b.transform.position = novo;
            EditorUtility.SetDirty(b.transform);
            cont++;
        }
        return cont;
    }
}
