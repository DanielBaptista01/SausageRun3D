using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 13:
/// - adiciona varios percursos aereos limpos e organizados
/// - aumenta a largura das prateleiras penduraveis
/// - sobe os percursos para fora do alcance da Maria
/// - mantem dano de queda e 10 coracoes / cura de 3 por biscoito
/// </summary>
public static class SausageRunEtapa13_PercursosAereos
{
    private const string Cenario = "SausageRun_Prototipo";
    private const string Desafio = "07_Desafio_Biscoitos";
    private const string NomeGrupo = "13_Percursos_Aereos_Largos";
    private const string PastaCenas = "Assets/_SausageRun3D/Scenes";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";
    private static readonly List<Collider> NovosEscalaveis = new List<Collider>();

    [MenuItem("Sausage Run/13 - Mais percursos aereos e prateleiras largas")]
    private static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Etapa 13", "Saia do modo Play antes de aplicar a etapa.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject raiz = GameObject.Find(Cenario);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject navObj = GameObject.Find("Sala_NavMesh");
        Transform desafioRoot = raiz ? raiz.transform.Find(Desafio) : null;
        DesafioBiscoitos desafio = desafioRoot ? desafioRoot.GetComponent<DesafioBiscoitos>() : null;
        ScoobyEscalada escalada = scooby ? scooby.GetComponent<ScoobyEscalada>() : null;
        ScoobyPendurar pendurar = scooby ? scooby.GetComponent<ScoobyPendurar>() : null;
        NavMeshSurface nav = navObj ? navObj.GetComponent<NavMeshSurface>() : null;

        if (string.IsNullOrEmpty(cena.path) || desafio == null || desafio.biscoitos == null || desafio.biscoitos.Length != 5 ||
            escalada == null || pendurar == null || nav == null)
        {
            EditorUtility.DisplayDialog("Etapa 13", "Abra a cena Sala com as etapas anteriores ja aplicadas.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run - Etapa 13",
            "Aplicar varios percursos aereos com prateleiras mais largas e mais altas?\n\n" +
            "• quatro percursos aereos, um em cada parede principal\n" +
            "• alturas pensadas para ficar fora do alcance da Maria\n" +
            "• quedas continuam perigosas, reforcando o dano de queda\n" +
            "• um percurso aereo extra central sem biscoito, apenas para movimentacao/hide\n\n" +
            "Um backup da cena sera criado.", "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaCenas + "/Sala_BACKUP_AntesEtapa13.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Etapa 13", "Nao foi possivel criar o backup.", "OK");
            return;
        }

        try
        {
            ScoobyVida vida = scooby.GetComponent<ScoobyVida>();
            if (vida == null)
                vida = Undo.AddComponent<ScoobyVida>(scooby);

            vida.coracoesMaximos = 10;
            vida.curaPorBiscoito = 3;
            vida.alturaMinimaParaDano = 1.8f;
            vida.metrosPorCoracaoExtra = 0.75f;
            vida.danoMinimoAoUltrapassarLimite = 1;
            vida.mostrarHUD = true;
            EditorUtility.SetDirty(vida);

            desafio.vidaScooby = vida;
            EditorUtility.SetDirty(desafio);

            DesativarSeExistir(desafioRoot, "09_Percursos_Pendurados");
            DesativarSeExistir(desafioRoot, "10_Percursos_Parede_Rampas");
            DesativarSeExistir(desafioRoot, "11_Percursos_Penduraveis_Rampas_Dano");
            DesativarSeExistir(desafioRoot, "12_Prateleiras_Limpas_Conforme_Esboco");
            Transform antigo = desafioRoot.Find(NomeGrupo);
            if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);

            NovosEscalaveis.Clear();
            Transform grupo = NovoGrupo(NomeGrupo, desafioRoot);
            Transform paredeDireita = NovoGrupo("01_Parede_Direita_Jantar", grupo);
            Transform paredeFundo = NovoGrupo("02_Parede_Fundo_Estante", grupo);
            Transform paredeEsquerda = NovoGrupo("03_Parede_Esquerda_Sofa", grupo);
            Transform paredeFrontal = NovoGrupo("04_Parede_Frontal_TV", grupo);
            Transform ponteCentral = NovoGrupo("05_Ponte_Aerea_Central", grupo);

            Material madeiraClara = CriarMaterial("13_Madeira_Clara", new Color(.76f, .60f, .39f));
            Material madeiraEscura = CriarMaterial("13_Madeira_Escura", new Color(.42f, .31f, .22f));
            Material azul = CriarMaterial("13_Tecido_Azul", new Color(.34f, .51f, .63f));
            Material verde = CriarMaterial("13_Tecido_Verde", new Color(.34f, .50f, .37f));
            Material cinza = CriarMaterial("13_Cinza", new Color(.63f, .63f, .63f));
            Material mostarda = CriarMaterial("13_Mostarda", new Color(.80f, .65f, .30f));

            // 1) Parede direita - jantar.
            CriarBaseAcesso(paredeDireita, "Buffet_Direita", 6.95f, 0.55f, -3.25f, 1.45f, 1.10f, 0.85f, madeiraEscura, true);
            CriarPercursoLongitudinalParede(
                paredeDireita, paredeDireita, true, 8.48f,
                -3.25f, -0.85f, 1.55f, 2.18f, 2.28f,
                0.85f, 1.35f, 2.05f, 2.85f, 2.62f,
                "Direita", madeiraClara, mostarda, true,
                out Vector3 finalDireita);

            // 2) Parede do fundo - estante.
            CriarBaseAcesso(paredeFundo, "Armario_Fundo", -7.15f, 0.62f, 7.15f, 1.25f, 1.24f, 1.00f, madeiraEscura, true);
            CriarPercursoLongitudinalParede(
                paredeFundo, paredeFundo, false, 8.48f,
                -7.25f, -4.65f, 1.60f, 2.18f, 2.28f,
                -3.05f, -1.85f, -0.95f, 2.88f, 2.60f,
                "Fundo", madeiraClara, mostarda, false,
                out Vector3 finalFundo);

            // 3) Parede esquerda - sofa.
            CriarBaseAcesso(paredeEsquerda, "Sofa_Esquerda_Base", -6.95f, 0.48f, 1.20f, 1.80f, 0.96f, 0.90f, verde, true);
            CriarPercursoLongitudinalParede(
                paredeEsquerda, paredeEsquerda, true, -8.48f,
                1.20f, 3.60f, 1.55f, 2.16f, 2.26f,
                4.45f, 5.20f, 6.10f, 2.82f, 2.58f,
                "Esquerda", madeiraClara, mostarda, true,
                out Vector3 finalEsquerda,
                invertidoParede:true);

            // 4) Parede frontal - TV / janela interna.
            CriarBaseAcesso(paredeFrontal, "Rack_Frontal", -1.20f, 0.56f, -3.25f, 1.60f, 1.12f, 0.85f, cinza, true);
            CriarPercursoLongitudinalParede(
                paredeFrontal, paredeFrontal, false, -3.25f,
                -2.10f, 0.35f, 1.55f, 2.18f, 2.28f,
                1.15f, 2.00f, 2.95f, 2.84f, 2.62f,
                "Frontal", madeiraClara, mostarda, false,
                out Vector3 finalFrontal,
                invertidoParede:true);

            // 5) Ponte aerea central - sem biscoito, so para percurso extra e fuga.
            CriarBaseAcesso(ponteCentral, "Caixa_Central_Alta", 0.90f, 0.58f, 2.10f, 1.05f, 1.16f, 1.05f, madeiraEscura, true);
            CriarPrateleira(ponteCentral, "Ponte_C1", new Vector3(1.80f, 2.13f, 2.10f), new Vector3(1.55f, 0.12f, 0.46f), madeiraClara, false, 0.75f, out BordaPenduravel pc1);
            CriarPrateleira(ponteCentral, "Ponte_C2", new Vector3(3.95f, 2.23f, 2.10f), new Vector3(1.55f, 0.12f, 0.46f), madeiraClara, true, 1.10f, out BordaPenduravel pc2);
            ConectarPar(pc1, pc2, true, false);
            Cubo("Ponte_C_Plataforma", ponteCentral, 5.95f, 2.25f, 2.10f, 1.55f, 0.12f, 0.60f, madeiraClara, true, true);
            CriarRampaXZ(ponteCentral, "Ponte_C_Rampa", new Vector3(4.90f, 2.50f, 2.10f), new Vector3(1.35f, 0.10f, 0.60f), 22f, true, mostarda);

            // Mantem o biscoito do sofa como estava (indice 0). Reposiciona os outros quatro para os percursos aereos.
            AtualizarBiscoito(desafio.biscoitos[1], finalDireita, "percurso aereo da parede direita");
            AtualizarBiscoito(desafio.biscoitos[2], finalFundo, "percurso aereo da parede do fundo");
            AtualizarBiscoito(desafio.biscoitos[3], finalEsquerda, "percurso aereo da parede esquerda");
            AtualizarBiscoito(desafio.biscoitos[4], finalFrontal, "percurso aereo da parede frontal");

            // Atualiza lista de objetos escalaveis extras para iniciar os percursos e usar plataformas.
            SerializedObject so = new SerializedObject(escalada);
            SerializedProperty extras = so.FindProperty("objetosEscalaveisExtras");
            if (extras == null || !extras.isArray)
                throw new InvalidOperationException("ScoobyEscalada precisa da lista objetosEscalaveisExtras.");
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
            for (int i = 0; i < ativos.Count; i++) extras.GetArrayElementAtIndex(i).objectReferenceValue = ativos[i];
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(escalada);

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            try { nav.BuildNavMesh(); } catch (Exception ex) { Debug.LogWarning("Etapa 13: refaca o Bake manualmente se necessario. " + ex.Message); }
            EditorSceneManager.SaveScene(cena);

            Selection.activeGameObject = grupo.gameObject;
            EditorGUIUtility.PingObject(grupo.gameObject);
            EditorUtility.DisplayDialog("Etapa 13 aplicada",
                "Foram criados varios percursos aereos com prateleiras largas e mais altas.\n\n" +
                "• 4 percursos principais com biscoitos\n" +
                "• 1 ponte aerea central extra\n" +
                "• alturas planejadas para ficar acima do alcance da Maria\n" +
                "• quedas continuam perigosas para reforcar o dano de queda\n\n" +
                "Backup salvo em:\n" + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 13 falhou. Backup em " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Etapa 13", "Ocorreu um erro. Veja o Console. Backup salvo em:\n" + backup, "OK");
        }
    }

    /// <summary>
    /// Cria um percurso linear limpo ao longo de uma parede.
    /// shelf1 e shelf2 sao penduraveis e largos; shelf2 permite subir.
    /// Depois ha uma rampa organizada, seguida de uma prateleira/plataforma alta,
    /// mais um salto para outro trecho penduravel e plataforma final do biscoito.
    /// </summary>
    private static void CriarPercursoLongitudinalParede(
        Transform parent,
        Transform escalaveisRoot,
        bool aoLongoZ,
        float coordParede,
        float p1, float p2, float larguraPrateleira,
        float top1, float top2,
        float inicioRampa, float fimRampa, float p4, float top4, float topFinal,
        string prefixo,
        Material madeira,
        Material rampaMat,
        bool paredeDireita,
        out Vector3 posBiscoito,
        bool invertidoParede = false)
    {
        // Prateleiras largas: 1.55~1.60 de comprimento.
        Vector3 centro1 = aoLongoZ ? new Vector3(coordParede, top1, p1) : new Vector3(p1, top1, coordParede);
        Vector3 centro2 = aoLongoZ ? new Vector3(coordParede, top2, p2) : new Vector3(p2, top2, coordParede);
        Vector3 escalaPrateleira = aoLongoZ ? new Vector3(0.46f, 0.12f, larguraPrateleira) : new Vector3(larguraPrateleira, 0.12f, 0.46f);

        CriarPrateleira(parent, prefixo + "_P1", centro1, escalaPrateleira, madeira, false, 0.85f, out BordaPenduravel bp1);
        CriarPrateleira(parent, prefixo + "_P2", centro2, escalaPrateleira, madeira, true, 1.10f, out BordaPenduravel bp2);
        ConectarPar(bp1, bp2, paredeDireita, aoLongoZ, invertidoParede);

        // Plataforma de saida da P2.
        Vector3 plat2 = aoLongoZ
            ? new Vector3(coordParede + (coordParede > 0 ? -0.70f : 0.70f), top2 + 0.02f, p2)
            : new Vector3(p2, top2 + 0.02f, coordParede + (coordParede > 0 ? -0.70f : 0.70f));
        Vector3 escalaPlataforma = aoLongoZ ? new Vector3(0.90f, 0.12f, 0.72f) : new Vector3(0.72f, 0.12f, 0.90f);
        Cubo(prefixo + "_Plataforma2", parent, plat2.x, plat2.y - 0.06f, plat2.z, escalaPlataforma.x, escalaPlataforma.y, escalaPlataforma.z, madeira, true, true);

        // Rampa limpa, entre a saida da plataforma2 e a plataforma alta 1.
        float top3 = top4 - 0.20f;
        Vector3 centroRampa;
        Vector3 escalaRampa;
        float angulo = 22f;
        if (aoLongoZ)
        {
            centroRampa = new Vector3(coordParede + (coordParede > 0 ? -0.70f : 0.70f), (top2 + top3) * 0.5f, (inicioRampa + fimRampa) * 0.5f);
            escalaRampa = new Vector3(0.86f, 0.10f, Mathf.Abs(fimRampa - inicioRampa));
            CriarRampaXZ(parent, prefixo + "_Rampa", centroRampa, escalaRampa, (fimRampa >= inicioRampa ? -angulo : angulo), false, rampaMat);
        }
        else
        {
            centroRampa = new Vector3((inicioRampa + fimRampa) * 0.5f, (top2 + top3) * 0.5f, coordParede + (coordParede > 0 ? -0.70f : 0.70f));
            escalaRampa = new Vector3(Mathf.Abs(fimRampa - inicioRampa), 0.10f, 0.86f);
            CriarRampaXZ(parent, prefixo + "_Rampa", centroRampa, escalaRampa, (fimRampa >= inicioRampa ? 22f : -22f), true, rampaMat);
        }

        // Plataforma alta apos a rampa.
        Vector3 platAlta = aoLongoZ
            ? new Vector3(coordParede + (coordParede > 0 ? -0.70f : 0.70f), top3, fimRampa)
            : new Vector3(fimRampa, top3, coordParede + (coordParede > 0 ? -0.70f : 0.70f));
        Cubo(prefixo + "_PlataformaAlta", parent, platAlta.x, platAlta.y - 0.06f, platAlta.z,
            escalaPlataforma.x, escalaPlataforma.y, escalaPlataforma.z, madeira, true, true);

        // Trecho penduravel extra mais alto.
        Vector3 centro4 = aoLongoZ ? new Vector3(coordParede, top4, p4) : new Vector3(p4, top4, coordParede);
        CriarPrateleira(parent, prefixo + "_P4", centro4, escalaPrateleira, madeira, true, 1.60f, out BordaPenduravel bp4);
        // Ligacao unica da plataforma alta para o trecho P4 via salto, nao conexao automatica.
        // Mantemos P4 isolada para o jogador precisar saltar/agarrar.

        // Plataforma final do biscoito um pouco abaixo, ainda bem alta para a Maria nao alcancar.
        float finalPos = p4 + (p4 >= (aoLongoZ ? fimRampa : fimRampa) ? 1.55f : -1.55f);
        Vector3 platFinal = aoLongoZ
            ? new Vector3(coordParede, topFinal, finalPos)
            : new Vector3(finalPos, topFinal, coordParede);
        Vector3 escalaFinal = aoLongoZ ? new Vector3(0.58f, 0.12f, 1.18f) : new Vector3(1.18f, 0.12f, 0.58f);
        Cubo(prefixo + "_PlataformaFinal", parent, platFinal.x, platFinal.y - 0.06f, platFinal.z,
            escalaFinal.x, escalaFinal.y, escalaFinal.z, madeira, true, true);

        posBiscoito = new Vector3(platFinal.x, topFinal + 0.10f, platFinal.z);
    }

    private static void CriarBaseAcesso(Transform parent, string nome, float x, float y, float z, float sx, float sy, float sz, Material mat, bool escalavel)
    {
        Cubo(nome, parent, x, y, z, sx, sy, sz, mat, true, escalavel);
    }

    private static void CriarPrateleira(Transform parent, string nome, Vector3 centroTopo, Vector3 escala, Material material,
        bool permiteSubir, float alturaOrigem, out BordaPenduravel borda)
    {
        GameObject go = Cubo(nome, parent,
            centroTopo.x, centroTopo.y - escala.y * 0.5f, centroTopo.z,
            escala.x, escala.y, escala.z, material);
        borda = go.AddComponent<BordaPenduravel>();
        borda.permiteSubir = permiteSubir;
        borda.alturaMinimaOrigem = alturaOrigem;
        borda.distanciaMaxima = 0.72f;
    }

    private static void ConectarPar(BordaPenduravel a, BordaPenduravel b, bool paredeDireita, bool aoLongoZ, bool invertidoParede = false)
    {
        ConexaoPendurada ca = a.gameObject.AddComponent<ConexaoPendurada>();
        ConexaoPendurada cb = b.gameObject.AddComponent<ConexaoPendurada>();

        // parede direita: olhando para X+, A segue para Z+.
        // parede esquerda: olhando para X-, D segue para Z+.
        // parede do fundo: olhando para Z+, D segue para X+.
        // parede frontal: olhando para Z-, A segue para X+.
        if (aoLongoZ)
        {
            bool usaEsquerdaNoPrimeiro = !invertidoParede; // direita=true / esquerda=false por causa da inversao do olhar.
            if (usaEsquerdaNoPrimeiro)
            {
                ca.proximaEsquerda = b;
                cb.proximaDireita = a;
            }
            else
            {
                ca.proximaDireita = b;
                cb.proximaEsquerda = a;
            }
        }
        else
        {
            bool usaDireitaNoPrimeiro = !invertidoParede; // fundo=true / frontal=false por causa da inversao do olhar.
            if (usaDireitaNoPrimeiro)
            {
                ca.proximaDireita = b;
                cb.proximaEsquerda = a;
            }
            else
            {
                ca.proximaEsquerda = b;
                cb.proximaDireita = a;
            }
        }

        ca.alcanceMaximo = 1.45f;
        cb.alcanceMaximo = 1.45f;
        ca.diferencaMaximaDeAltura = 0.14f;
        cb.diferencaMaximaDeAltura = 0.14f;
    }

    private static void CriarRampaXZ(Transform parent, string nome, Vector3 centro, Vector3 escala, float angulo, bool giraEmZ, Material mat)
    {
        GameObject go = Cubo(nome, parent, centro.x, centro.y, centro.z, escala.x, escala.y, escala.z, mat, true, false);
        go.transform.localRotation = giraEmZ ? Quaternion.Euler(0f, 0f, angulo) : Quaternion.Euler(angulo, 0f, 0f);
    }

    private static void AtualizarBiscoito(BiscoitoColetavel b, Vector3 pos, string descricao)
    {
        if (b == null) return;
        Undo.RecordObject(b.transform, "Mover biscoito etapa 13");
        b.transform.position = pos;
        Undo.RecordObject(b, "Atualizar biscoito etapa 13");
        b.nomeDesafio = descricao;
        b.distanciaDeColeta = 0.55f;
        EditorUtility.SetDirty(b.transform);
        EditorUtility.SetDirty(b);
    }

    private static void DesativarSeExistir(Transform parent, string nome)
    {
        Transform t = parent.Find(nome);
        if (t == null || !t.gameObject.activeSelf) return;
        Undo.RecordObject(t.gameObject, "Desativar grupo antigo");
        t.gameObject.SetActive(false);
        EditorUtility.SetDirty(t.gameObject);
    }

    private static Transform NovoGrupo(string nome, Transform pai)
    {
        GameObject go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar grupo etapa 13");
        return go.transform;
    }

    private static GameObject Cubo(string nome, Transform parent, float x, float y, float z, float sx, float sy, float sz,
        Material material, bool colidir = true, bool escalavel = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localScale = new Vector3(sx, sy, sz);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = material;
        BoxCollider c = go.GetComponent<BoxCollider>();
        c.enabled = colidir;
        if (colidir && escalavel) NovosEscalaveis.Add(c);
        Undo.RegisterCreatedObjectUndo(go, "Criar objeto etapa 13");
        return go;
    }

    private static Material CriarMaterial(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(PastaMateriais))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D"))
                AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        }

        string path = PastaMateriais + "/" + nome + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (s == null) s = Shader.Find("Standard");
            m = new Material(s);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        EditorUtility.SetDirty(m);
        return m;
    }
}
