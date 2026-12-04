using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 9: cria dois desafios com sequencia real entre moveis:
/// apoio -> salto -> agarrar -> deslizar -> A/D+Espaco -> agarrar nova borda
/// -> subir no ultimo movel -> coletar biscoito.
/// Mantem os 5 biscoitos originais e nao muda a dificuldade da Maria.
/// </summary>
public static class SausageRunPercursosPendurados9
{
    private const string Root = "SausageRun_Prototipo";
    private const string Fase = "07_Desafio_Biscoitos";
    private const string NomeGrupo = "09_Percursos_Pendurados";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";
    private const string PastaCenas = "Assets/_SausageRun3D/Scenes";
    private static readonly List<Collider> NovosEscalaveis = new List<Collider>();

    [MenuItem("Sausage Run/9 - Criar percursos entre moveis pendurado")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 9", "Saia do modo Play antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject raiz = GameObject.Find(Root);
        GameObject jogador = GameObject.Find("Scooby");
        GameObject maria = GameObject.Find("Maria");
        GameObject navObj = GameObject.Find("Sala_NavMesh");
        Transform fase = raiz != null ? raiz.transform.Find(Fase) : null;
        Transform sala6E = fase != null ? fase.Find("06E_Sala_Mais_Desafiadora") : null;
        Transform sala6D = fase != null ? fase.Find("06D_SalaDeEstar_ComDesafios") : null;
        Transform sala = sala6E != null && sala6E.gameObject.activeInHierarchy ? sala6E : sala6D;
        if (sala == null || !sala.gameObject.activeInHierarchy ||
            jogador == null || maria == null || navObj == null || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 9",
                "Abra a cena Sala com a versao 6D ou 6E ativa e as etapas 7 e 8 aplicadas.", "OK");
            return;
        }

        ScoobyPendurar pendurar = jogador.GetComponent<ScoobyPendurar>();
        ScoobyEscalada escalada = jogador.GetComponent<ScoobyEscalada>();
        NavMeshSurface nav = navObj.GetComponent<NavMeshSurface>();
        DesafioBiscoitos desafio = fase.GetComponent<DesafioBiscoitos>();
        if (pendurar == null || escalada == null || nav == null ||
            desafio == null || desafio.biscoitos == null || desafio.biscoitos.Length != 5 ||
            desafio.biscoitos[1] == null || desafio.biscoitos[3] == null)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 9",
                "Faltam ScoobyPendurar, ScoobyEscalada, NavMeshSurface ou os 5 biscoitos. " +
                "Instale as etapas anteriores e tente novamente.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PastaCenas))
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 9",
                "Pasta de cenas nao encontrada: " + PastaCenas, "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run - Etapa 9",
            "Criar DOIS percursos que exigem pendurar e transferir entre moveis?\n\n" +
            "JANTAR: cadeira > mesa > prateleira A > B > C > biscoito.\n" +
            "ESTANTE: banquinho > bau > prateleira A > B > C > biscoito.\n\n" +
            "A/D para deslizar; segure A ou D e pressione Espaco na ponta para transferir.\n" +
            "Subir com W somente na ultima prateleira.\n\n" +
            "Nenhuma alteracao na Maria; o sofa esquerdo e os outros biscoitos continuam iguais.\n" +
            "Uma copia de seguranca da cena sera criada.", "Criar percursos", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaCenas + "/Sala_BACKUP_AntesEtapa9.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 9", "Nao foi possivel salvar o backup. Operacao cancelada.", "OK");
            return;
        }

        try
        {
            // Repetir o menu nao duplica objetos. Nao toca na coleta nem na grade.
            Transform anterior = fase.Find(NomeGrupo);
            if (anterior != null) Undo.DestroyObjectImmediate(anterior.gameObject);

            // As plataformas antigas do jantar e da estante facilitariam a rota nova.
            // Desativamos apenas esses dois conjuntos de moveis, preservando sofa, rack etc.
            bool e6E = sala == sala6E;
            Transform jantarAntigo = sala.Find(e6E ? "02_Jantar_Desafiador" : "02_Jantar_Cadeiras");
            Transform estanteAntiga = sala.Find(e6E ? "04_Estante_e_Caixas" : "04_Caixas_e_Estante_Escalavel");
            if (jantarAntigo != null) Ativar(jantarAntigo.gameObject, false);
            if (estanteAntiga != null) Ativar(estanteAntiga.gameObject, false);
            Transform detalhesOito = sala.Find("08_Detalhes_Penduradas");
            if (detalhesOito != null) Ativar(detalhesOito.gameObject, false);

            NovosEscalaveis.Clear();
            Transform grupo = NovoGrupo(NomeGrupo, fase);
            Transform jantar = NovoGrupo("01_Jantar_Cadeira_Mesa_Prateleiras", grupo);
            Transform estante = NovoGrupo("02_Estante_Banquinho_Bau_Prateleiras", grupo);
            Transform decoracao = NovoGrupo("03_Detalhes_Domesticos", grupo);

            Material madeira = MaterialCor("9_Madeira", new Color(.55f, .37f, .23f));
            Material nogueira = MaterialCor("9_Nogueira", new Color(.30f, .23f, .17f));
            Material banco = MaterialCor("9_Estofado", new Color(.30f, .44f, .52f));
            Material estanteMat = MaterialCor("9_Prateleiras", new Color(.70f, .56f, .35f));
            Material papelao = MaterialCor("9_Caixa", new Color(.71f, .51f, .31f));
            Material metal = MaterialCor("9_Metal", new Color(.48f, .51f, .55f));
            Material livroA = MaterialCor("9_Livro_Verde", new Color(.22f, .51f, .38f));
            Material livroB = MaterialCor("9_Livro_Vermelho", new Color(.68f, .29f, .27f));
            Material tapete = MaterialCor("9_Tapete", new Color(.53f, .37f, .47f));

            CriarJantar(jantar, decoracao, madeira, nogueira, banco, estanteMat, livroA, livroB, tapete);
            CriarEstante(estante, decoracao, madeira, nogueira, estanteMat, papelao, metal, livroA, livroB);

            // O MESMO biscoito da Etapa 7 muda de local; nao recriamos coletaveis.
            MoverBiscoito(desafio.biscoitos[1], new Vector3(7.76f, 2.35f, .23f),
                "mesa > pendurada entre tres prateleiras do jantar");
            MoverBiscoito(desafio.biscoitos[3], new Vector3(7.67f, 2.19f, 5.34f),
                "banquinho > bau > transferencias entre prateleiras da estante");

            SerializedObject se = new SerializedObject(escalada);
            SerializedProperty extras = se.FindProperty("objetosEscalaveisExtras");
            if (extras == null || !extras.isArray)
                throw new InvalidOperationException("ScoobyEscalada precisa da versao com lista de extras.");
            List<Collider> ativos = new List<Collider>();
            for (int i = 0; i < extras.arraySize; i++)
            {
                Collider c = extras.GetArrayElementAtIndex(i).objectReferenceValue as Collider;
                if (c != null && c.enabled && c.gameObject.activeInHierarchy && !ativos.Contains(c))
                    ativos.Add(c);
            }
            foreach (Collider c in NovosEscalaveis)
                if (c != null && !ativos.Contains(c)) ativos.Add(c);
            extras.arraySize = ativos.Count;
            for (int i = 0; i < ativos.Count; i++)
                extras.GetArrayElementAtIndex(i).objectReferenceValue = ativos[i];
            se.ApplyModifiedProperties();
            EditorUtility.SetDirty(escalada);

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            bool navOk = false;
            try
            {
                nav.BuildNavMesh();
                EditorSceneManager.SaveScene(cena);
                navOk = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Etapa 9: refaca Bake manual de Sala_NavMesh. " + ex.Message);
            }

            Selection.activeGameObject = grupo.gameObject;
            EditorGUIUtility.PingObject(grupo.gameObject);
            EditorUtility.DisplayDialog("Sausage Run - Etapa 9 aplicada",
                "Dois percursos de pendurada foram criados!\n\n" +
                "1. Suba no movel inicial (E).\n" +
                "2. Pule em direcao a primeira prateleira.\n" +
                "3. Deslize com A/D ate o fim.\n" +
                "4. Segure D e pressione Espaco para alcancar a proxima borda.\n" +
                "5. Repita ate a ultima, suba com W e pegue o biscoito.\n\n" +
                (navOk ? "NavMesh refeita.\n" : "Refaca Bake de Sala_NavMesh.\n") +
                "Backup: " + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 9: falha; recupere o backup " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Etapa 9: erro",
                "Confira o Console. Um backup foi salvo em:\n" + backup, "OK");
        }
    }

    private static void CriarJantar(Transform g, Transform deco, Material madeira, Material nogueira,
        Material tecido, Material prateleira, Material livroA, Material livroB, Material tapete)
    {
        // Mesinha e cadeira de jantar reconheciveis. Plataformas extras somente na cadeira.
        Cubo("Tapete_Da_Mesa", g, 5.7f, .01f, -1.48f, 4.9f, .02f, 3f, tapete, false);
        Cubo("Mesa_Jantar_Tampo", g, 5.35f, 1.00f, -1.40f, 2.43f, .13f, 1.42f, madeira);
        foreach (float dx in new[] { -.90f, .90f })
            foreach (float dz in new[] { -.51f, .51f })
                Cubo("Pe_Mesa", g, 5.35f + dx, .465f, -1.40f + dz, .12f, .93f, .12f, nogueira);
        CriarCadeira(g, "Cadeira_Inicial", 3.79f, -1.40f, tecido, madeira, true);
        CriarCadeira(g, "Cadeira_Visita", 6.94f, -1.40f, tecido, madeira, false);
        CriarCadeira(g, "Cadeira_Fundo", 5.25f, -2.56f, tecido, madeira, false);
        // O tampo da mesa tambem pode ser alcancado com E quando se esta na cadeira.
        Transform tampo = g.Find("Mesa_Jantar_Tampo");
        if (tampo != null) NovosEscalaveis.Add(tampo.GetComponent<Collider>());

        // Estante suspensa de loucas/livros acima da mesa, dividida em 3 partes.
        // O jogador NAO consegue usar E nas prateleiras. Deve pendurar e TRANSFERIR.
        float[] xs = { 5.02f, 6.25f, 7.48f };
        float[] alturas = { 1.92f, 1.98f, 2.04f };
        BordaPenduravel[] bordas = new BordaPenduravel[3];
        for (int i = 0; i < 3; i++)
        {
            Transform t = Cubo("Prateleira_Jantar_" + (i + 1), g,
                xs[i], alturas[i] - .07f, -.04f, .94f, .14f, .70f, prateleira).transform;
            bordas[i] = PrepararBorda(t, i == 2, i == 0 ? 1.00f : 1.55f);
            // Estrutura de um armario de parede, sem tapar a borda frontal.
            Cubo("Fundo_Prata_Jantar_" + i, g, xs[i], 1.34f, .46f, .92f, 1.20f, .12f, madeira);
            Cubo("Suporte_Prata_Jantar_" + i, g, xs[i] -.28f, 1.75f, .30f,
                .09f, .30f, .18f, nogueira);
        }
        LigarBordas(bordas, 1.25f);
        // Utensilios cenograficos atras do ponto de subida, nao no meio do caminho.
        for (int i = 0; i < 4; i++)
            Cubo("Livro_Na_Estante_" + i, deco, 6.45f + i * .18f, 2.09f, .21f,
                .12f, .10f, .11f, i % 2 == 0 ? livroA : livroB, false);
    }

    private static void CriarEstante(Transform g, Transform deco, Material madeira, Material nogueira,
        Material prateleira, Material papelao, Material metal, Material livroA, Material livroB)
    {
        // Rota fisica: piso -> banquinho -> bau -> agarrar a primeira prateleira.
        Cubo("Banquinho_Escalavel", g, 3.98f, .24f, 3.38f, .78f, .48f, .82f, madeira, true, true);
        Cubo("Bau_De_Brinquedos", g, 4.72f, .51f, 3.92f, .92f, 1.02f, .90f, papelao, true, true);
        Cubo("Puxador_Bau", g, 4.73f, .50f, 3.42f, .24f, .12f, .04f, metal, false);

        float[] xs = { 5.12f, 6.35f, 7.58f };
        float[] alturas = { 1.72f, 1.78f, 1.84f };
        BordaPenduravel[] bordas = new BordaPenduravel[3];
        for (int i = 0; i < 3; i++)
        {
            Transform t = Cubo("Prateleira_Estante_" + (i + 1), g,
                xs[i], alturas[i] - .07f, 4.93f, .94f, .14f, .84f, prateleira).transform;
            bordas[i] = PrepararBorda(t, i == 2, i == 0 ? .95f : 1.42f);
            Cubo("Lateral_Estante_" + i, g, xs[i] - .43f, .73f, 5.64f,
                .08f, 1.46f, .24f, nogueira);
            Cubo("Fundo_Estante_" + i, g, xs[i], .73f, 5.62f,
                .88f, 1.46f, .12f, madeira);
        }
        LigarBordas(bordas, 1.25f);
        // Livros longe do ponto final de subida: decorativos, mas ainda uma estante.
        for (int i = 0; i < 7; i++)
            Cubo("Livro_No_Fundo_" + i, deco, 5.0f + .40f * i, 1.54f, 5.43f,
                .11f, .13f, .11f, i % 2 == 0 ? livroA : livroB, false);
    }

    private static BordaPenduravel PrepararBorda(Transform t, bool subir, float origemMinima)
    {
        BordaPenduravel borda = t.gameObject.AddComponent<BordaPenduravel>();
        borda.permiteSubir = subir;
        borda.alturaMinimaOrigem = origemMinima;
        borda.distanciaMaxima = .68f;
        return borda;
    }

    private static void LigarBordas(BordaPenduravel[] bordas, float alcance)
    {
        for (int i = 0; i < bordas.Length; i++)
        {
            ConexaoPendurada conexao = bordas[i].gameObject.AddComponent<ConexaoPendurada>();
            conexao.proximaEsquerda = i > 0 ? bordas[i - 1] : null;
            conexao.proximaDireita = i + 1 < bordas.Length ? bordas[i + 1] : null;
            conexao.alcanceMaximo = alcance;
            conexao.diferencaMaximaDeAltura = .15f;
        }
    }

    private static void MoverBiscoito(BiscoitoColetavel biscoito, Vector3 posicao, string descricao)
    {
        Undo.RecordObject(biscoito.transform, "Mover biscoito para percurso pendurado");
        biscoito.transform.position = posicao;
        EditorUtility.SetDirty(biscoito.transform);
        Undo.RecordObject(biscoito, "Atualizar dica do biscoito");
        biscoito.nomeDesafio = descricao;
        biscoito.distanciaDeColeta = .50f;
        EditorUtility.SetDirty(biscoito);
    }

    private static void CriarCadeira(Transform parent, string nome, float x, float z,
        Material tecido, Material madeira, bool escalavel)
    {
        Cubo(nome + "_Assento", parent, x, .46f, z, .74f, .11f, .74f,
            tecido, true, escalavel);
        Cubo(nome + "_Encosto", parent, x - .31f, .76f, z, .11f, .60f, .74f, madeira);
        foreach (float dx in new[] { -.26f, .26f })
            foreach (float dz in new[] { -.26f, .26f })
                Cubo(nome + "_Pe", parent, x + dx, .20f, z + dz,
                    .08f, .40f, .08f, madeira);
    }

    private static Transform NovoGrupo(string nome, Transform parent)
    {
        GameObject go = new GameObject(nome);
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar grupo da etapa 9");
        return go.transform;
    }

    private static void Ativar(GameObject go, bool ativo)
    {
        if (go == null || go.activeSelf == ativo) return;
        Undo.RecordObject(go, "Ocultar antigos atalhos da etapa 9");
        go.SetActive(ativo);
        EditorUtility.SetDirty(go);
    }

    private static GameObject Cubo(string nome, Transform parent, float x, float y, float z,
        float sx, float sy, float sz, Material material, bool colisao = true, bool escalavel = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localScale = new Vector3(sx, sy, sz);
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = material;
        BoxCollider c = go.GetComponent<BoxCollider>();
        c.enabled = colisao;
        if (colisao && escalavel) NovosEscalaveis.Add(c);
        Undo.RegisterCreatedObjectUndo(go, "Criar movel percursos etapa 9");
        return go;
    }

    private static Material MaterialCor(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(PastaMateriais))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D"))
                AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        }
        string caminho = PastaMateriais + "/" + nome + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (m == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, caminho);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        EditorUtility.SetDirty(m);
        return m;
    }
}
