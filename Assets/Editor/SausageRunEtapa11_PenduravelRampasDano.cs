using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 11:
/// - corrige o percurso para usar prateleiras realmente penduraveis
/// - adiciona rampas ENTRE trechos, obrigando o jogador a alternar entre pendurada e deslocamento
/// - adiciona vida com dano de queda e cura por biscoito
/// </summary>
public static class SausageRunEtapa11_PenduravelRampasDano
{
    private const string Root = "SausageRun_Prototipo";
    private const string Fase = "07_Desafio_Biscoitos";
    private const string NomeGrupo = "11_Percursos_Penduraveis_Rampas_Dano";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";
    private const string PastaCenas = "Assets/_SausageRun3D/Scenes";
    private static readonly List<Collider> NovosEscalaveis = new List<Collider>();

    [MenuItem("Sausage Run/11 - Prateleiras penduraveis, rampas e dano de queda")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 11", "Saia do modo Play antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject raiz = GameObject.Find(Root);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject navObj = GameObject.Find("Sala_NavMesh");
        if (raiz == null || scooby == null || navObj == null || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 11", "Abra a cena Sala salva e com as etapas anteriores aplicadas.", "OK");
            return;
        }

        Transform fase = raiz.transform.Find(Fase);
        if (fase == null)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 11", "A etapa 7 (biscoitos) precisa estar aplicada.", "OK");
            return;
        }

        DesafioBiscoitos desafio = fase.GetComponent<DesafioBiscoitos>();
        ScoobyEscalada escalada = scooby.GetComponent<ScoobyEscalada>();
        ScoobyPendurar pendurar = scooby.GetComponent<ScoobyPendurar>();
        NavMeshSurface nav = navObj.GetComponent<NavMeshSurface>();
        if (desafio == null || desafio.biscoitos == null || desafio.biscoitos.Length != 5 ||
            escalada == null || pendurar == null || nav == null)
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 11", "Faltam referencias esperadas (DesafioBiscoitos, ScoobyEscalada, ScoobyPendurar, NavMeshSurface).", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run - Etapa 11",
            "Aplicar os percursos corrigidos?\n\n" +
            "Agora as prateleiras voltam a ser PENDURAVEIS, com rampas no meio do trajeto.\n" +
            "Tambem sera adicionado dano de queda com 10 coracoes e cura de 3 coracoes por biscoito.\n\n" +
            "Um backup da cena sera criado.", "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaCenas + "/Sala_BACKUP_AntesEtapa11.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Sausage Run - Etapa 11", "Nao foi possivel salvar o backup.", "OK");
            return;
        }

        try
        {
            ScoobyVida vida = scooby.GetComponent<ScoobyVida>();
            if (vida == null)
            {
                vida = Undo.AddComponent<ScoobyVida>(scooby);
                vida.coracoesMaximos = 10;
                vida.curaPorBiscoito = 3;
                vida.alturaMinimaParaDano = 1.8f;
                vida.metrosPorCoracaoExtra = 0.8f;
            }
            EditorUtility.SetDirty(vida);

            desafio.vidaScooby = vida;
            EditorUtility.SetDirty(desafio);

            DesativarSeExistir(fase, "09_Percursos_Pendurados");
            DesativarSeExistir(fase, "10_Percursos_Parede_Rampas");
            Transform antigo = fase.Find(NomeGrupo);
            if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);

            NovosEscalaveis.Clear();
            Transform grupo = NovoGrupo(NomeGrupo, fase);
            Transform jantar = NovoGrupo("01_Jantar_Penduravel_Com_Rampas", grupo);
            Transform estante = NovoGrupo("02_Estante_Penduravel_Com_Rampas", grupo);
            Transform detalhes = NovoGrupo("03_Detalhes_Visuais", grupo);

            Material madeira = Mat("11_Madeira", new Color(.58f, .39f, .24f));
            Material escuro = Mat("11_Escuro", new Color(.29f, .22f, .17f));
            Material tecido = Mat("11_Tecido", new Color(.26f, .48f, .65f));
            Material prateleira = Mat("11_Prateleira", new Color(.74f, .59f, .35f));
            Material mostarda = Mat("11_Mostarda", new Color(.78f, .62f, .28f));
            Material papelao = Mat("11_Papelao", new Color(.71f, .51f, .31f));
            Material metal = Mat("11_Metal", new Color(.49f, .52f, .57f));
            Material livroA = Mat("11_LivroA", new Color(.23f, .51f, .36f));
            Material livroB = Mat("11_LivroB", new Color(.65f, .28f, .24f));

            ConstruirJantar(jantar, detalhes, madeira, escuro, tecido, prateleira, mostarda);
            ConstruirEstante(estante, detalhes, madeira, escuro, prateleira, papelao, metal, livroA, livroB, mostarda);

            // Reposiciona 2 dos biscoitos para os percursos especiais. Os outros permanecem como estao.
            MoverBiscoito(desafio.biscoitos[1], new Vector3(7.38f, 2.16f, 2.18f),
                "mesa > prateleira A > prateleira B > rampa descendo > prateleira C > rampa subindo > prateleira D > biscoito");
            MoverBiscoito(desafio.biscoitos[3], new Vector3(2.18f, 2.17f, 7.38f),
                "bau > prateleira A > prateleira B > rampa descendo > prateleira C > rampa subindo > prateleira D > biscoito");

            // Atualiza lista de moveis escalaveis extras.
            SerializedObject se = new SerializedObject(escalada);
            SerializedProperty extras = se.FindProperty("objetosEscalaveisExtras");
            if (extras != null && extras.isArray)
            {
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
            }
            EditorUtility.SetDirty(escalada);

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            try { nav.BuildNavMesh(); } catch (Exception ex) { Debug.LogWarning("Etapa 11: refaca Bake manual se necessario. " + ex.Message); }
            EditorSceneManager.SaveScene(cena);

            Selection.activeGameObject = grupo.gameObject;
            EditorGUIUtility.PingObject(grupo.gameObject);
            EditorUtility.DisplayDialog("Etapa 11 aplicada",
                "Percursos corrigidos!\n\n" +
                "JANTAR: cadeira > mesa > pendurar em 2 prateleiras > subir > rampa descendo > pendurar em outra prateleira > subir > rampa subindo > pendurar na ultima > biscoito.\n\n" +
                "ESTANTE: banquinho > bau > mesmo principio.\n\n" +
                "Tambem foi adicionada vida com dano de queda.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 11 falhou. Backup: " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Etapa 11", "Veja o Console. O backup foi salvo em:\n" + backup, "OK");
        }
    }

    private static void ConstruirJantar(Transform g, Transform deco, Material madeira, Material escuro, Material tecido,
        Material prateleira, Material mostarda)
    {
        // Inicio do percurso.
        Cadeira(g, "Cadeira_Acesso", 4.10f, -1.05f, tecido, madeira, true);
        Cubo("Mesa_Tampo", g, 5.35f, 1.00f, -1.05f, 2.25f, 0.13f, 1.30f, madeira, true, true);
        foreach (float dx in new[] { -0.82f, 0.82f })
            foreach (float dz in new[] { -0.42f, 0.42f })
                Cubo("Mesa_Pe", g, 5.35f + dx, 0.46f, -1.05f + dz, 0.12f, 0.92f, 0.12f, escuro);

        // Parede direita: duas prateleiras penduraveis, depois rampa, depois mais duas prateleiras.
        BordaPenduravel j1 = PrateleiraParedeDireita(g, "J1", 7.95f, 1.86f, -1.28f, 1.00f, 0.42f, prateleira, false, 0.95f);
        BordaPenduravel j2 = PrateleiraParedeDireita(g, "J2", 7.95f, 1.95f, -0.12f, 1.00f, 0.42f, prateleira, true, 1.25f);
        Conectar(j1, null, j2, 1.30f);
        Conectar(j2, j1, null, 1.30f);

        Cubo("Plataforma_J2", g, 7.20f, 1.98f, -0.12f, 0.82f, 0.12f, 0.76f, madeira, true, true);
        RampaAoLongoX(g, "Rampa_Descida_J", 6.55f, 1.73f, 0.35f, 1.25f, 0.12f, 0.80f, 23f, mostarda);
        Cubo("Plataforma_Baixa_J", g, 5.88f, 1.36f, 0.88f, 0.95f, 0.12f, 0.84f, madeira, true, true);

        BordaPenduravel j3 = PrateleiraParedeDireita(g, "J3", 7.95f, 1.63f, 1.02f, 0.98f, 0.42f, prateleira, true, 1.15f);
        BordaPenduravel j4 = PrateleiraParedeDireita(g, "J4", 7.95f, 2.12f, 2.18f, 1.02f, 0.42f, prateleira, true, 1.55f);
        Conectar(j3, null, j4, 1.34f);
        Conectar(j4, j3, null, 1.34f);

        Cubo("Plataforma_J3", g, 7.20f, 1.66f, 1.02f, 0.84f, 0.12f, 0.76f, madeira, true, true);
        Rampa_Subida_J(g, "Rampa_Subida_J", 6.65f, 1.86f, 1.60f, 1.20f, 0.12f, 0.80f, -25f, mostarda);
        Cubo("Plataforma_Alta_J", g, 7.18f, 2.05f, 2.18f, 0.92f, 0.12f, 0.78f, madeira, true, true);
        Cubo("Base_Biscoito_J", g, 7.38f, 2.08f, 2.18f, 0.62f, 0.06f, 0.50f, escuro, true, false);

        Cubo("Painel_Parede_Direita", deco, 8.58f, 1.65f, 0.45f, 0.08f, 2.10f, 5.10f, escuro, false);
    }

    private static void ConstruirEstante(Transform g, Transform deco, Material madeira, Material escuro, Material prateleira,
        Material papelao, Material metal, Material livroA, Material livroB, Material mostarda)
    {
        Cubo("Banquinho", g, -3.08f, 0.25f, 6.00f, 0.82f, 0.50f, 0.82f, madeira, true, true);
        Cubo("Bau", g, -2.18f, 0.52f, 6.76f, 1.05f, 1.04f, 0.92f, papelao, true, true);
        Cubo("Puxador_Bau", g, -2.18f, 0.58f, 6.28f, 0.24f, 0.12f, 0.04f, metal, false);

        BordaPenduravel e1 = PrateleiraParedeFundo(g, "E1", -2.10f, 1.78f, 8.25f, 1.00f, 0.42f, prateleira, false, 1.00f);
        BordaPenduravel e2 = PrateleiraParedeFundo(g, "E2", -0.92f, 1.88f, 8.25f, 1.00f, 0.42f, prateleira, true, 1.28f);
        Conectar(e1, null, e2, 1.32f);
        Conectar(e2, e1, null, 1.32f);

        Cubo("Plataforma_E2", g, -0.92f, 1.91f, 7.52f, 0.78f, 0.12f, 0.82f, madeira, true, true);
        RampaAoLongoZ(g, "Rampa_Descida_E", 0.05f, 1.66f, 7.05f, 0.84f, 0.12f, 1.25f, -23f, mostarda);
        Cubo("Plataforma_Baixa_E", g, 0.75f, 1.30f, 6.55f, 0.84f, 0.12f, 0.95f, madeira, true, true);

        BordaPenduravel e3 = PrateleiraParedeFundo(g, "E3", 1.02f, 1.62f, 8.25f, 0.98f, 0.42f, prateleira, true, 1.10f);
        BordaPenduravel e4 = PrateleiraParedeFundo(g, "E4", 2.18f, 2.12f, 8.25f, 1.00f, 0.42f, prateleira, true, 1.55f);
        Conectar(e3, null, e4, 1.34f);
        Conectar(e4, e3, null, 1.34f);

        Cubo("Plataforma_E3", g, 1.02f, 1.65f, 7.52f, 0.78f, 0.12f, 0.82f, madeira, true, true);
        Rampa_Subida_E(g, "Rampa_Subida_E", 1.58f, 1.86f, 7.00f, 0.84f, 0.12f, 1.20f, 24f, mostarda);
        Cubo("Plataforma_Alta_E", g, 2.18f, 2.05f, 7.50f, 0.82f, 0.12f, 0.80f, madeira, true, true);
        Cubo("Base_Biscoito_E", g, 2.18f, 2.08f, 7.38f, 0.62f, 0.06f, 0.48f, escuro, true, false);

        Cubo("Painel_Parede_Fundo", deco, 0.05f, 1.65f, 8.58f, 5.20f, 2.10f, 0.08f, escuro, false);
        for (int i = 0; i < 6; i++)
            Cubo("Livro_Fundo_" + i, deco, -1.90f + i * 0.45f, 1.52f, 8.49f, 0.12f, 0.20f, 0.08f,
                i % 2 == 0 ? livroA : livroB, false);
    }

    private static BordaPenduravel PrateleiraParedeDireita(Transform parent, string nome, float x, float yTop, float z,
        float comprimentoZ, float profundidadeX, Material material, bool permiteSubir, float alturaOrigem)
    {
        GameObject go = Cubo(nome, parent, x, yTop - 0.07f, z, profundidadeX, 0.14f, comprimentoZ, material, true, false);
        BordaPenduravel b = go.AddComponent<BordaPenduravel>();
        b.permiteSubir = permiteSubir;
        b.alturaMinimaOrigem = alturaOrigem;
        b.distanciaMaxima = 0.72f;
        return b;
    }

    private static BordaPenduravel PrateleiraParedeFundo(Transform parent, string nome, float x, float yTop, float z,
        float comprimentoX, float profundidadeZ, Material material, bool permiteSubir, float alturaOrigem)
    {
        GameObject go = Cubo(nome, parent, x, yTop - 0.07f, z, comprimentoX, 0.14f, profundidadeZ, material, true, false);
        BordaPenduravel b = go.AddComponent<BordaPenduravel>();
        b.permiteSubir = permiteSubir;
        b.alturaMinimaOrigem = alturaOrigem;
        b.distanciaMaxima = 0.72f;
        return b;
    }

    private static void Conectar(BordaPenduravel atual, BordaPenduravel esquerda, BordaPenduravel direita, float alcance)
    {
        ConexaoPendurada c = atual.gameObject.AddComponent<ConexaoPendurada>();
        c.proximaEsquerda = esquerda;
        c.proximaDireita = direita;
        c.alcanceMaximo = alcance;
        c.diferencaMaximaDeAltura = 0.20f;
    }

    private static void MoverBiscoito(BiscoitoColetavel b, Vector3 pos, string descricao)
    {
        Undo.RecordObject(b.transform, "Mover biscoito etapa 11");
        b.transform.position = pos;
        EditorUtility.SetDirty(b.transform);
        Undo.RecordObject(b, "Atualizar dica do biscoito");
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

    private static GameObject RampaAoLongoX(Transform parent, string nome, float x, float y, float z,
        float sx, float sy, float sz, float anguloZ, Material mat)
    {
        GameObject go = Cubo(nome, parent, x, y, z, sx, sy, sz, mat, true, false);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, anguloZ);
        return go;
    }

    private static GameObject Rampa_Subida_J(Transform parent, string nome, float x, float y, float z,
        float sx, float sy, float sz, float anguloZ, Material mat)
    {
        GameObject go = Cubo(nome, parent, x, y, z, sx, sy, sz, mat, true, false);
        go.transform.localRotation = Quaternion.Euler(0f, 0f, anguloZ);
        return go;
    }

    private static GameObject RampaAoLongoZ(Transform parent, string nome, float x, float y, float z,
        float sx, float sy, float sz, float anguloX, Material mat)
    {
        GameObject go = Cubo(nome, parent, x, y, z, sx, sy, sz, mat, true, false);
        go.transform.localRotation = Quaternion.Euler(anguloX, 0f, 0f);
        return go;
    }

    private static GameObject Rampa_Subida_E(Transform parent, string nome, float x, float y, float z,
        float sx, float sy, float sz, float anguloX, Material mat)
    {
        GameObject go = Cubo(nome, parent, x, y, z, sx, sy, sz, mat, true, false);
        go.transform.localRotation = Quaternion.Euler(anguloX, 0f, 0f);
        return go;
    }

    private static void DesativarSeExistir(Transform pai, string nome)
    {
        Transform t = pai.Find(nome);
        if (t == null || !t.gameObject.activeSelf) return;
        Undo.RecordObject(t.gameObject, "Desativar grupo anterior");
        t.gameObject.SetActive(false);
        EditorUtility.SetDirty(t.gameObject);
    }

    private static Transform NovoGrupo(string nome, Transform pai)
    {
        GameObject go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar grupo etapa 11");
        return go.transform;
    }

    private static GameObject Cubo(string nome, Transform parent, float x, float y, float z,
        float sx, float sy, float sz, Material mat, bool colisao = true, bool escalavel = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localScale = new Vector3(sx, sy, sz);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        BoxCollider c = go.GetComponent<BoxCollider>();
        c.enabled = colisao;
        if (colisao && escalavel) NovosEscalaveis.Add(c);
        Undo.RegisterCreatedObjectUndo(go, "Criar movel etapa 11");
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
