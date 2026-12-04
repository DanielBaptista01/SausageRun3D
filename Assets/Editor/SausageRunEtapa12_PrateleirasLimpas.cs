using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 12: arquitetura minimalista conforme esboco do usuario.
/// Em cada parede: prateleira inicial isolada -> vao para pendurar e transferir
/// -> segunda prateleira -> UMA rampa encaixada entre bordas -> terceira
/// prateleira mais alta -> descida livre para prateleira baixa do biscoito.
/// Nao cria paineis, paredes de labirinto, rampas cruzadas ou suportes volumosos.
/// </summary>
public static class SausageRunEtapa12_PrateleirasLimpas
{
    private const string Cenario = "SausageRun_Prototipo";
    private const string Desafio = "07_Desafio_Biscoitos";
    private const string Nome = "12_Prateleiras_Limpas_Conforme_Esboco";
    private const string Pasta = "Assets/_SausageRun3D/Scenes";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";
    private static readonly List<Collider> NovosEscalaveis = new List<Collider>();

    [MenuItem("Sausage Run/12 - Prateleiras organizadas conforme esboco")]
    private static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Etapa 12", "Saia do modo Play antes de alterar a sala.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject raiz = GameObject.Find(Cenario);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject navGo = GameObject.Find("Sala_NavMesh");
        Transform desafioRoot = raiz ? raiz.transform.Find(Desafio) : null;
        DesafioBiscoitos desafio = desafioRoot ? desafioRoot.GetComponent<DesafioBiscoitos>() : null;
        ScoobyEscalada escalada = scooby ? scooby.GetComponent<ScoobyEscalada>() : null;
        ScoobyPendurar pendurar = scooby ? scooby.GetComponent<ScoobyPendurar>() : null;

        if (string.IsNullOrEmpty(cena.path) || desafio == null ||
            desafio.biscoitos == null || desafio.biscoitos.Length != 5 ||
            desafio.biscoitos[1] == null || desafio.biscoitos[3] == null ||
            escalada == null || pendurar == null || navGo == null ||
            navGo.GetComponent<NavMeshSurface>() == null ||
            !AssetDatabase.IsValidFolder(Pasta))
        {
            EditorUtility.DisplayDialog("Etapa 12", "A cena Sala precisa ter as Etapas 7, 8 e 11 aplicadas, com 5 biscoitos, ScoobyEscalada e ScoobyPendurar.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run — Etapa 12",
            "Substituir somente os percursos das etapas 9, 10 e 11 por dois percursos limpos, encostados nas paredes?\n\n" +
            "Prateleira isolada → vao pendurado → prateleira → rampa inclinada → " +
            "prateleira alta → queda controlada → biscoito.\n\n" +
            "O sofá e os outros tres biscoitos permanecem inalterados. " +
            "Um backup da cena sera criado.", "Aplicar", "Cancelar")) return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(Pasta + "/Sala_BACKUP_AntesEtapa12.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Etapa 12", "Falha ao criar backup; nada foi alterado.", "OK");
            return;
        }

        try
        {
            DesativarSeExistir(desafioRoot, "09_Percursos_Pendurados");
            DesativarSeExistir(desafioRoot, "10_Percursos_Parede_Rampas");
            DesativarSeExistir(desafioRoot, "11_Percursos_Penduraveis_Rampas_Dano");
            Transform anterior = desafioRoot.Find(Nome);
            if (anterior != null) Undo.DestroyObjectImmediate(anterior.gameObject);

            NovosEscalaveis.Clear();
            Transform grupo = NovoGrupo(Nome, desafioRoot);
            Transform direita = NovoGrupo("01_Parede_Direita_Jantar", grupo);
            Transform fundo = NovoGrupo("02_Parede_Fundo_Estante", grupo);

            Material carvalho = CriarMaterial("12_Carvalho_Natural", new Color(.72f, .55f, .36f));
            Material suporte = CriarMaterial("12_Madeira_Suporte", new Color(.43f, .32f, .23f));
            Material estofado = CriarMaterial("12_Estofado_Banquinho", new Color(.37f, .49f, .53f));

            ConstruirDireita(direita, carvalho, suporte, estofado);
            ConstruirFundo(fundo, carvalho, suporte, estofado);

            // Mantem os mesmos coletaveis da Etapa 7; nenhum biscuit duplicado.
            AtualizarBiscoito(desafio.biscoitos[1], new Vector3(8.52f, 1.27f, 2.13f),
                "parede direita: prateleira, travessia pendurado, rampa e descida");
            AtualizarBiscoito(desafio.biscoitos[3], new Vector3(-2.85f, 1.27f, 8.52f),
                "parede do fundo: prateleira, travessia pendurado, rampa e descida");

            SerializedObject so = new SerializedObject(escalada);
            SerializedProperty extras = so.FindProperty("objetosEscalaveisExtras");
            if (extras == null || !extras.isArray)
                throw new InvalidOperationException("ScoobyEscalada precisa ter a lista objetosEscalaveisExtras.");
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
            so.ApplyModifiedProperties();

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            bool bake = true;
            try { navGo.GetComponent<NavMeshSurface>().BuildNavMesh(); }
            catch (Exception erro)
            {
                bake = false;
                Debug.LogWarning("Etapa 12: necessario fazer Bake manual. " + erro.Message);
            }
            EditorSceneManager.SaveScene(cena);

            Selection.activeGameObject = grupo.gameObject;
            EditorGUIUtility.PingObject(grupo.gameObject);
            EditorUtility.DisplayDialog("Etapa 12 aplicada",
                "Dois percursos sem sobreposicoes foram criados.\n\n" +
                "As prateleiras sao individuais; cada parede tem so uma rampa apoiada entre a prateleira 2 e a 3.\n" +
                "A prateleira do biscoito esta mais baixa, depois de uma pequena lacuna.\n\n" +
                (bake ? "NavMesh reconstruida.\n" : "Faca Bake em Sala_NavMesh.\n") +
                "Backup em: " + backup, "OK");
        }
        catch (Exception erro)
        {
            Debug.LogError("Etapa 12: erro. Backup: " + backup + "\n" + erro);
            EditorUtility.DisplayDialog("Etapa 12", "Erro ao aplicar. Veja o Console; backup salvo em:\n" + backup, "OK");
        }
    }

    private static void ConstruirDireita(Transform g, Material madeira, Material escuro, Material tecido)
    {
        // Parede lateral direita em X=9; face interna X=8.90.
        // As superficies tocarao a parede, sem atravessa-la.
        // Percurso avanca em Z positivo; Scooby olhando para X+ usa A para ir para Z+.
        const float x = 8.52f;
        // Um banquinho faz sentido na sala; ele serve apenas para iniciar o percurso.
        Cubo("Banquinho_De_Acesso", g, 7.24f, .23f, -3.0f,
            .80f, .46f, .78f, tecido, true, true);
        Prateleira(g, "Prateleira_01_Isolada", new Vector3(x, 1.26f, -3.00f),
            new Vector3(.76f, .12f, 1.10f), madeira, false, .35f, out BordaPenduravel p1);
        Prateleira(g, "Prateleira_02", new Vector3(x, 1.30f, -1.40f),
            new Vector3(.76f, .12f, 1.00f), madeira, true, .60f, out BordaPenduravel p2);
        Vincular(p1, p2, true);
        // Uma unica rampa entre o fim da prateleira 2 (Z=-.90)
        // e o comeco da prateleira 3 (Z=.40).
        RampaEntre(g, "Rampa_Unica_Subida", x, .76f,
            -.90f, 1.30f, .40f, 1.80f, true, madeira);
        Prateleira(g, "Prateleira_03_Alta", new Vector3(x, 1.80f, .95f),
            new Vector3(.76f, .12f, 1.10f), madeira, true, 1.05f, out _);
        // Prateleira final MAIS BAIXA. Sem intersecao espacial.
        Cubo("Prateleira_04_Biscoito", g, x, 1.01f, 2.13f,
            .76f, .12f, .90f, madeira);
    }

    private static void ConstruirFundo(Transform g, Material madeira, Material escuro, Material tecido)
    {
        // Parede do fundo em Z=9; face interna Z=8.90.
        // Percurso avanca em X positivo; Scooby olhando para Z+ usa D.
        const float z = 8.52f;
        Cubo("Pufe_De_Acesso", g, -7.30f, .24f, 7.12f,
            .78f, .48f, .78f, tecido, true, true);
        Prateleira(g, "Prateleira_01_Isolada", new Vector3(-7.75f, 1.26f, z),
            new Vector3(.90f, .12f, .76f), madeira, false, .35f, out BordaPenduravel p1);
        Prateleira(g, "Prateleira_02", new Vector3(-6.25f, 1.30f, z),
            new Vector3(1.00f, .12f, .76f), madeira, true, .60f, out BordaPenduravel p2);
        Vincular(p1, p2, false);
        // Rampa apoiada nas bordas, sem invadir o tampo das prateleiras.
        RampaEntre(g, "Rampa_Unica_Subida", z, .76f,
            -5.75f, 1.30f, -4.525f, 1.80f, false, madeira);
        Prateleira(g, "Prateleira_03_Alta", new Vector3(-3.95f, 1.80f, z),
            new Vector3(1.15f, .12f, .76f), madeira, true, 1.05f, out _);
        Cubo("Prateleira_04_Biscoito", g, -2.85f, 1.01f, z,
            .80f, .12f, .76f, madeira);
    }

    private static void Vincular(BordaPenduravel primeira, BordaPenduravel segunda, bool paredeDireita)
    {
        ConexaoPendurada a = primeira.gameObject.AddComponent<ConexaoPendurada>();
        ConexaoPendurada b = segunda.gameObject.AddComponent<ConexaoPendurada>();
        // Na parede direita, olhando para X+, a tecla A desloca em Z+.
        // Na parede do fundo, olhando para Z+, a tecla D desloca em X+.
        if (paredeDireita)
        {
            a.proximaEsquerda = segunda;
            b.proximaDireita = primeira;
        }
        else
        {
            a.proximaDireita = segunda;
            b.proximaEsquerda = primeira;
        }
        a.alcanceMaximo = 1.35f;
        b.alcanceMaximo = 1.35f;
        a.diferencaMaximaDeAltura = .12f;
        b.diferencaMaximaDeAltura = .12f;
    }

    private static void Prateleira(Transform pai, string nome, Vector3 centroTopo,
        Vector3 escala, Material material, bool permiteSubir, float alturaOrigem, out BordaPenduravel borda)
    {
        GameObject go = Cubo(nome, pai,
            centroTopo.x, centroTopo.y - escala.y * .5f, centroTopo.z,
            escala.x, escala.y, escala.z, material);
        borda = go.AddComponent<BordaPenduravel>();
        borda.permiteSubir = permiteSubir;
        borda.alturaMinimaOrigem = alturaOrigem;
        borda.distanciaMaxima = .72f;
    }

    private static void RampaEntre(Transform pai, string nome, float eixoFixo, float profundidade,
        float inicio, float yInicial, float fim, float yFinal, bool aoLongoZ, Material mat)
    {
        const float espessura = .09f;
        // Pequena folga tecnica nas duas pontas: a rampa ENCOSTA visualmente
        // nas prateleiras, mas seu collider nao invade nenhum dos dois tampos.
        const float folga = .035f;
        float comprimentoOriginal = fim - inicio;
        float inclinacaoOriginal = (yFinal - yInicial) / comprimentoOriginal;
        inicio += folga;
        fim -= folga;
        yInicial += inclinacaoOriginal * folga;
        yFinal -= inclinacaoOriginal * folga;
        float dx = fim - inicio;
        float dy = yFinal - yInicial;
        float comprimento = Mathf.Sqrt(dx * dx + dy * dy);
        float angulo = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
        float yCentro = (yInicial + yFinal) * .5f - espessura / (2f * Mathf.Cos(angulo * Mathf.Deg2Rad));
        GameObject rampa;
        if (aoLongoZ)
        {
            rampa = Cubo(nome, pai, eixoFixo, yCentro, (inicio + fim) * .5f,
                profundidade, espessura, comprimento, mat);
            rampa.transform.localRotation = Quaternion.Euler(-angulo, 0f, 0f);
        }
        else
        {
            rampa = Cubo(nome, pai, (inicio + fim) * .5f, yCentro, eixoFixo,
                comprimento, espessura, profundidade, mat);
            rampa.transform.localRotation = Quaternion.Euler(0f, 0f, angulo);
        }
    }

    private static void AtualizarBiscoito(BiscoitoColetavel biscoito, Vector3 pos, string descricao)
    {
        Undo.RecordObject(biscoito.transform, "Mover biscoito Etapa 12");
        biscoito.transform.position = pos;
        Undo.RecordObject(biscoito, "Atualizar dica Etapa 12");
        biscoito.nomeDesafio = descricao;
        biscoito.distanciaDeColeta = .55f;
        EditorUtility.SetDirty(biscoito.transform);
        EditorUtility.SetDirty(biscoito);
    }

    private static void DesativarSeExistir(Transform pai, string nome)
    {
        Transform t = pai.Find(nome);
        if (t == null || !t.gameObject.activeSelf) return;
        Undo.RecordObject(t.gameObject, "Desativar percurso antigo");
        t.gameObject.SetActive(false);
        EditorUtility.SetDirty(t.gameObject);
    }

    private static Transform NovoGrupo(string nome, Transform pai)
    {
        GameObject o = new GameObject(nome);
        o.transform.SetParent(pai, false);
        Undo.RegisterCreatedObjectUndo(o, "Criar grupo Etapa 12");
        return o.transform;
    }

    private static GameObject Cubo(string nome, Transform pai, float x, float y, float z,
        float sx, float sy, float sz, Material material, bool colidir = true, bool escalavel = false)
    {
        GameObject o = GameObject.CreatePrimitive(PrimitiveType.Cube);
        o.name = nome;
        o.transform.SetParent(pai, false);
        o.transform.localPosition = new Vector3(x,y,z);
        o.transform.localScale = new Vector3(sx,sy,sz);
        o.GetComponent<Renderer>().sharedMaterial = material;
        o.GetComponent<BoxCollider>().enabled = colidir;
        if (colidir && escalavel) NovosEscalaveis.Add(o.GetComponent<Collider>());
        Undo.RegisterCreatedObjectUndo(o, "Criar prateleira Etapa 12");
        return o;
    }

    private static Material CriarMaterial(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(PastaMateriais))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D"))
                AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        }
        string caminho = PastaMateriais + "/" + nome + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, caminho);
        }
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", cor);
        if (material.HasProperty("_Color")) material.SetColor("_Color", cor);
        EditorUtility.SetDirty(material);
        return material;
    }
}
