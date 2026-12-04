using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 10: ajusta os percursos pendurados para usar estantes/prateleiras GRUDADAS NA PAREDE
/// e adiciona rampas no meio do trajeto, para subir ou descer entre trechos.
/// Requer as etapas 7, 8 e 9.
/// </summary>
public static class SausageRunPercursosParedeRampas10
{
    private const string Root = "SausageRun_Prototipo";
    private const string Fase = "07_Desafio_Biscoitos";
    private const string NomeGrupo = "10_Percursos_Parede_Rampas";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";
    private const string PastaCenas = "Assets/_SausageRun3D/Scenes";
    private static readonly List<Collider> NovosEscalaveis = new List<Collider>();

    [MenuItem("Sausage Run/10 - Prateleiras na parede e rampas")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 10", "Saia do modo Play antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject raiz = GameObject.Find(Root);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject navObj = GameObject.Find("Sala_NavMesh");
        if (raiz == null || scooby == null || navObj == null || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 10", "Abra e salve a cena Sala antes de continuar.", "OK");
            return;
        }

        Transform fase = raiz.transform.Find(Fase);
        if (fase == null)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 10", "A etapa 7 precisa estar aplicada.", "OK");
            return;
        }

        DesafioBiscoitos desafio = fase.GetComponent<DesafioBiscoitos>();
        ScoobyEscalada escalada = scooby.GetComponent<ScoobyEscalada>();
        ScoobyPendurar pendurar = scooby.GetComponent<ScoobyPendurar>();
        NavMeshSurface nav = navObj.GetComponent<NavMeshSurface>();
        if (desafio == null || desafio.biscoitos == null || desafio.biscoitos.Length != 5 ||
            escalada == null || pendurar == null || nav == null)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 10", "Faltam componentes esperados (DesafioBiscoitos, ScoobyEscalada, ScoobyPendurar, NavMeshSurface).", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run - Etapa 10",
            "Aplicar percursos com prateleiras grudadas na parede e rampas no meio do trajeto?\n\n" +
            "• jantar: cadeira -> mesa -> prateleiras na parede direita -> rampa para baixo -> rampa para cima -> biscoito\n" +
            "• estante: banquinho -> bau -> prateleiras na parede do fundo -> rampa -> plataforma final\n" +
            "• o biscoito do sofa do canto esquerdo continua como esta\n\n" +
            "Um backup da cena sera criado.", "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaCenas + "/Sala_BACKUP_AntesEtapa10.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 10", "Nao foi possivel salvar o backup.", "OK");
            return;
        }

        try
        {
            Transform anterior = fase.Find(NomeGrupo);
            if (anterior != null) Undo.DestroyObjectImmediate(anterior.gameObject);
            DesativarSeExistir(fase, "09_Percursos_Pendurados");

            NovosEscalaveis.Clear();
            Transform grupo = NovoGrupo(NomeGrupo, fase);
            Transform jantar = NovoGrupo("01_Jantar_Parede_Direita", grupo);
            Transform estante = NovoGrupo("02_Estante_Parede_Fundo", grupo);
            Transform deco = NovoGrupo("03_Detalhes", grupo);

            Material madeira = Mat("10_Madeira", new Color(.59f, .40f, .25f));
            Material escuro = Mat("10_Escuro", new Color(.28f, .22f, .17f));
            Material tecido = Mat("10_Tecido", new Color(.30f, .44f, .55f));
            Material prateleiraMat = Mat("10_Prateleira", new Color(.73f, .59f, .38f));
            Material metal = Mat("10_Metal", new Color(.51f, .53f, .57f));
            Material papelao = Mat("10_Papelao", new Color(.70f, .51f, .32f));
            Material livroA = Mat("10_LivroA", new Color(.24f, .52f, .37f));
            Material livroB = Mat("10_LivroB", new Color(.67f, .29f, .25f));
            Material mostarda = Mat("10_Mostarda", new Color(.76f, .60f, .29f));

            CriarPercursoJantar(jantar, deco, madeira, escuro, tecido, prateleiraMat, metal, mostarda);
            CriarPercursoEstante(estante, deco, madeira, escuro, prateleiraMat, papelao, metal, livroA, livroB);

            // Reposicionar biscoitos dos percursos especiais.
            MoverBiscoito(desafio.biscoitos[1], new Vector3(7.35f, 2.02f, 0.98f),
                "cadeira > mesa > prateleiras na parede direita > rampas > biscoito");
            MoverBiscoito(desafio.biscoitos[3], new Vector3(-0.45f, 2.05f, 8.15f),
                "banquinho > bau > prateleiras na parede do fundo > rampa > plataforma final");

            SerializedObject se = new SerializedObject(escalada);
            SerializedProperty extras = se.FindProperty("objetosEscalaveisExtras");
            if (extras == null || !extras.isArray)
                throw new InvalidOperationException("ScoobyEscalada precisa da versao com lista de objetos escalaveis extras.");
            List<Collider> ativos = new List<Collider>();
            for (int i = 0; i < extras.arraySize; i++)
            {
                Collider c = extras.GetArrayElementAtIndex(i).objectReferenceValue as Collider;
                if (c != null && c.enabled && c.gameObject.activeInHierarchy && !ativos.Contains(c)) ativos.Add(c);
            }
            foreach (Collider c in NovosEscalaveis)
                if (c != null && !ativos.Contains(c)) ativos.Add(c);
            extras.arraySize = ativos.Count;
            for (int i = 0; i < ativos.Count; i++) extras.GetArrayElementAtIndex(i).objectReferenceValue = ativos[i];
            se.ApplyModifiedProperties();
            EditorUtility.SetDirty(escalada);

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            try { nav.BuildNavMesh(); } catch (Exception ex) { Debug.LogWarning("Etapa 10: refaca Bake manual. " + ex.Message); }
            EditorSceneManager.SaveScene(cena);

            Selection.activeGameObject = grupo.gameObject;
            EditorGUIUtility.PingObject(grupo.gameObject);
            EditorUtility.DisplayDialog("Etapa 10 aplicada",
                "Agora as prateleiras dos percursos especiais estao grudadas na parede e os caminhos usam rampas no meio do trajeto.\n\n" +
                "Teste principalmente:\n" +
                "• percurso do jantar na parede direita\n" +
                "• percurso da estante na parede do fundo\n" +
                "• transicao entre pendurada e rampas\n\n" +
                "Backup salvo em:\n" + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 10 falhou. Backup: " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Etapa 10", "Veja o Console. O backup foi salvo em:\n" + backup, "OK");
        }
    }

    private static void CriarPercursoJantar(Transform g, Transform deco, Material madeira, Material escuro, Material tecido,
        Material prateleiraMat, Material metal, Material mostarda)
    {
        // Base reconhecivel da area de jantar.
        Cadeira(g, "Cadeira_Acesso", 4.10f, -1.20f, tecido, madeira, true);
        Cubo("Mesa_Tampo", g, 5.35f, 1.00f, -1.10f, 2.25f, 0.13f, 1.30f, madeira, true, true);
        foreach (float dx in new[] { -0.82f, 0.82f })
            foreach (float dz in new[] { -0.42f, 0.42f })
                Cubo("Mesa_Pe", g, 5.35f + dx, 0.46f, -1.10f + dz, 0.12f, 0.92f, 0.12f, escuro);

        // Prateleiras grudadas na parede direita (x alto, pouca profundidade).
        BordaPenduravel[] bordas = new BordaPenduravel[3];
        bordas[0] = PrateleiraParedeDireita(g, "Prateleira_J1", 7.95f, 1.82f, -1.30f, 1.20f, 0.55f, prateleiraMat, false, 1.00f);
        bordas[1] = PrateleiraParedeDireita(g, "Prateleira_J2", 7.95f, 1.90f, -0.10f, 1.15f, 0.55f, prateleiraMat, false, 1.35f);
        bordas[2] = PrateleiraParedeDireita(g, "Prateleira_J3", 7.95f, 1.98f, 1.05f, 1.15f, 0.55f, prateleiraMat, true, 1.60f);
        LigarBordas(bordas, 1.36f);

        // Plataforma curta para descer/subir usando rampas no meio do percurso.
        Cubo("Plataforma_Descida", g, 6.70f, 1.70f, 1.00f, 1.20f, 0.12f, 0.90f, madeira, true, true);
        RampaZ(g, "Rampa_Baixo", 7.25f, 1.84f, 1.02f, 1.10f, 0.18f, 0.80f, -24f, mostarda);
        Cubo("Plataforma_Baixa", g, 6.00f, 1.28f, 1.00f, 1.15f, 0.12f, 0.86f, madeira, true, true);
        RampaZ(g, "Rampa_Cima", 6.55f, 1.42f, 1.02f, 1.10f, 0.18f, 0.80f, 24f, mostarda);
        Cubo("Plataforma_Final_Biscoito", g, 7.35f, 1.94f, 0.98f, 0.95f, 0.12f, 0.85f, escuro, true, true);

        // Detalhes visuais presos a parede para parecer armario/estante de parede.
        Cubo("Painel_Parede_Jantar", deco, 8.55f, 1.58f, -0.05f, 0.08f, 1.60f, 3.10f, escuro, false);
        Cubo("Luminaria_Jantar", deco, 5.40f, 2.60f, -1.10f, 0.22f, 0.35f, 0.22f, metal, false);
    }

    private static void CriarPercursoEstante(Transform g, Transform deco, Material madeira, Material escuro,
        Material prateleiraMat, Material papelao, Material metal, Material livroA, Material livroB)
    {
        // Banquinho e bau como inicio do percurso.
        Cubo("Banquinho", g, -3.10f, 0.25f, 6.05f, 0.82f, 0.50f, 0.82f, madeira, true, true);
        Cubo("Bau", g, -2.20f, 0.52f, 6.80f, 1.05f, 1.04f, 0.92f, papelao, true, true);
        Cubo("Puxador_Bau", g, -2.20f, 0.58f, 6.31f, 0.24f, 0.12f, 0.04f, metal, false);

        // Prateleiras grudadas na parede do fundo (z alto).
        BordaPenduravel[] bordas = new BordaPenduravel[3];
        bordas[0] = PrateleiraParedeFundo(g, "Prateleira_E1", -2.00f, 1.75f, 8.28f, 1.10f, 0.55f, prateleiraMat, false, 1.00f);
        bordas[1] = PrateleiraParedeFundo(g, "Prateleira_E2", -0.85f, 1.84f, 8.28f, 1.10f, 0.55f, prateleiraMat, false, 1.35f);
        bordas[2] = PrateleiraParedeFundo(g, "Prateleira_E3", 0.28f, 1.93f, 8.28f, 1.10f, 0.55f, prateleiraMat, true, 1.60f);
        LigarBordas(bordas, 1.32f);

        // Rampa e plataforma final na mesma parede do fundo.
        Cubo("Plataforma_Saida_Estante", g, 0.28f, 1.99f, 7.35f, 1.00f, 0.12f, 0.80f, madeira, true, true);
        RampaX(g, "Rampa_Estante", -0.35f, 1.85f, 7.72f, 1.25f, 0.18f, 0.80f, -22f, madeira);
        Cubo("Plataforma_Final_Estante", g, -0.45f, 1.99f, 8.15f, 1.05f, 0.12f, 0.78f, escuro, true, true);

        // Visual de livros grudados ao fundo da estante/plataforma.
        for (int i = 0; i < 6; i++)
            Cubo("LivroFundo_" + i, deco, -2.35f + i * 0.45f, 1.55f, 8.49f, 0.12f, 0.20f, 0.08f, i % 2 == 0 ? livroA : livroB, false);
        Cubo("Painel_Parede_Fundo", deco, -0.85f, 1.55f, 8.58f, 3.40f, 1.80f, 0.06f, escuro, false);
    }

    private static BordaPenduravel PrateleiraParedeDireita(Transform parent, string nome, float x, float yTop, float z, float comprimentoZ, float profundidadeX,
        Material material, bool permiteSubir, float alturaOrigem)
    {
        GameObject go = Cubo(nome, parent, x, yTop - 0.07f, z, profundidadeX, 0.14f, comprimentoZ, material, true, false);
        BordaPenduravel b = go.AddComponent<BordaPenduravel>();
        b.permiteSubir = permiteSubir;
        b.alturaMinimaOrigem = alturaOrigem;
        b.distanciaMaxima = 0.72f;
        return b;
    }

    private static BordaPenduravel PrateleiraParedeFundo(Transform parent, string nome, float x, float yTop, float z, float comprimentoX, float profundidadeZ,
        Material material, bool permiteSubir, float alturaOrigem)
    {
        GameObject go = Cubo(nome, parent, x, yTop - 0.07f, z, comprimentoX, 0.14f, profundidadeZ, material, true, false);
        BordaPenduravel b = go.AddComponent<BordaPenduravel>();
        b.permiteSubir = permiteSubir;
        b.alturaMinimaOrigem = alturaOrigem;
        b.distanciaMaxima = 0.72f;
        return b;
    }

    private static void LigarBordas(BordaPenduravel[] bordas, float alcance)
    {
        for (int i = 0; i < bordas.Length; i++)
        {
            ConexaoPendurada c = bordas[i].gameObject.AddComponent<ConexaoPendurada>();
            c.proximaEsquerda = i > 0 ? bordas[i - 1] : null;
            c.proximaDireita = i + 1 < bordas.Length ? bordas[i + 1] : null;
            c.alcanceMaximo = alcance;
            c.diferencaMaximaDeAltura = 0.18f;
        }
    }

    private static void MoverBiscoito(BiscoitoColetavel b, Vector3 pos, string descricao)
    {
        Undo.RecordObject(b.transform, "Mover biscoito etapa 10");
        b.transform.position = pos;
        EditorUtility.SetDirty(b.transform);
        Undo.RecordObject(b, "Atualizar dica biscoito");
        b.nomeDesafio = descricao;
        b.distanciaDeColeta = 0.50f;
        EditorUtility.SetDirty(b);
    }

    private static void Cadeira(Transform parent, string nome, float x, float z, Material tecido, Material madeira, bool escalavel)
    {
        Cubo(nome + "_Assento", parent, x, 0.46f, z, 0.74f, 0.11f, 0.74f, tecido, true, escalavel);
        Cubo(nome + "_Encosto", parent, x - 0.31f, 0.76f, z, 0.11f, 0.60f, 0.74f, madeira);
        foreach (float dx in new[] { -0.26f, 0.26f })
            foreach (float dz in new[] { -0.26f, 0.26f })
                Cubo(nome + "_Pe", parent, x + dx, 0.20f, z + dz, 0.08f, 0.40f, 0.08f, madeira);
    }

    private static GameObject RampaZ(Transform parent, string nome, float x, float y, float z, float sx, float sy, float sz, float anguloZ, Material mat)
    {
        GameObject go = Cubo(nome, parent, x, y, z, sx, sy, sz, mat, true, false);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, anguloZ);
        return go;
    }

    private static GameObject RampaX(Transform parent, string nome, float x, float y, float z, float sx, float sy, float sz, float anguloX, Material mat)
    {
        GameObject go = Cubo(nome, parent, x, y, z, sx, sy, sz, mat, true, false);
        go.transform.localRotation = Quaternion.Euler(anguloX, 0f, 0f);
        return go;
    }

    private static Transform NovoGrupo(string nome, Transform pai)
    {
        GameObject go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar grupo etapa 10");
        return go.transform;
    }

    private static void DesativarSeExistir(Transform pai, string nome)
    {
        Transform t = pai.Find(nome);
        if (t == null || !t.gameObject.activeSelf) return;
        Undo.RecordObject(t.gameObject, "Desativar grupo anterior");
        t.gameObject.SetActive(false);
        EditorUtility.SetDirty(t.gameObject);
    }

    private static GameObject Cubo(string nome, Transform parent, float x, float y, float z, float sx, float sy, float sz, Material material, bool colisao = true, bool escalavel = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localScale = new Vector3(sx, sy, sz);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = material;
        BoxCollider c = go.GetComponent<BoxCollider>();
        c.enabled = colisao;
        if (colisao && escalavel) NovosEscalaveis.Add(c);
        Undo.RegisterCreatedObjectUndo(go, "Criar movel etapa 10");
        return go;
    }

    private static Material Mat(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(PastaMateriais))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D")) AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        }
        string path = PastaMateriais + "/" + nome + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        EditorUtility.SetDirty(m);
        return m;
    }
}
