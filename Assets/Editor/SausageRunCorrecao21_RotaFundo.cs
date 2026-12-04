using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 21 - ajuste cirurgico da parede do fundo da sala da Etapa 14.
/// NAO usa Anchor_RegiaoTV, NAO cria um novo sofa/armario e NAO altera outras rotas.
/// Posiciona pequenos apoios naturais usando os MOVEIS JA EXISTENTES e o Chao_Sala.
/// </summary>
public static class SausageRunCorrecao21_RotaFundo
{
    private const string Menu = "Sausage Run/21 - Integrar sofa e estante DENTRO da sala";
    private const string Cenario = "SausageRun_Prototipo";
    private const string Etapa14 = "14_SalaDeEstar_Anos2000_RotasNaturais";
    private const string NomeNovoGrupo = "21_Apoios_Discretos_ParedeFundo";
    private const string PastaBackup = "Assets/_SausageRun3D/Scenes";

    [MenuItem(Menu)]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 21", "Saia do Play Mode.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject raiz = GameObject.Find(Cenario);
        Transform grupo14 = raiz != null ? raiz.transform.Find(Etapa14) : null;
        Transform piso = raiz != null ? raiz.transform.Find("01_Pisos/Chao_Sala") : null;
        Transform moveis = grupo14 != null ? grupo14.Find("01_Moveis_Base") : null;
        Transform rotas = grupo14 != null ? grupo14.Find("02_Rotas_Aereas/03_Rota_Estante_Fundo") : null;
        Transform poltrona = Peca(moveis, "Poltrona_Fundo_Assento");
        Transform poltronaEncosto = Peca(moveis, "Poltrona_Fundo_Encosto");
        Transform bracoE = Peca(moveis, "Poltrona_Fundo_BracoE");
        Transform bracoD = Peca(moveis, "Poltrona_Fundo_BracoD");
        Transform mesa = Peca(moveis, "MesaLateral_Fundo");
        Transform baixa = Peca(moveis, "Estante_Baixa_Fundo_Tampo");
        Transform armario = Peca(moveis, "Estante_Alta_Fundo_Corpo");
        Transform armarioTampo = Peca(moveis, "Estante_Alta_Fundo_Tampo");
        Transform lateralE = Peca(moveis, "Estante_Alta_Fundo_LadoE");
        Transform lateralD = Peca(moveis, "Estante_Alta_Fundo_LadoD");
        Transform[] prateleirasDoArmario = new Transform[4];
        for (int i = 0; i < prateleirasDoArmario.Length; i++)
            prateleirasDoArmario[i] = Peca(moveis, "Estante_Alta_Fundo_Prat_" + i);
        Transform prateleira1 = Peca(rotas, "B_Shelf1");
        Transform prateleira2 = Peca(rotas, "B_Shelf2");
        Transform plataformaRedundante = Peca(rotas, "B_Plataforma_EstanteAlta");
        Transform rampa = Peca(rotas, "B_Rampa_Final");
        Transform destino = Peca(rotas, "B_Plataforma_Final");
        Transform desafio = raiz != null ? raiz.transform.Find("07_Desafio_Biscoitos") : null;
        DesafioBiscoitos desafioScript = desafio != null ? desafio.GetComponent<DesafioBiscoitos>() : null;
        ScoobyEscalada escalada = GameObject.Find("Scooby") != null
            ? GameObject.Find("Scooby").GetComponent<ScoobyEscalada>() : null;
        Renderer chao = piso != null ? piso.GetComponent<Renderer>() : null;

        // Valida todas as dependencias ANTES de criar o backup ou de alterar a cena.
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path) || raiz == null ||
            grupo14 == null || !grupo14.gameObject.activeInHierarchy ||
            moveis == null || rotas == null || chao == null || poltrona == null ||
            poltronaEncosto == null || bracoE == null || bracoD == null ||
            mesa == null || baixa == null || armario == null || armarioTampo == null ||
            lateralE == null || lateralD == null ||
            Array.Exists(prateleirasDoArmario, p => p == null) ||
            prateleira1 == null || prateleira2 == null || rampa == null || destino == null ||
            desafioScript == null || desafioScript.biscoitos == null ||
            desafioScript.biscoitos.Length != 5 || desafioScript.biscoitos[3] == null ||
            escalada == null)
        {
            EditorUtility.DisplayDialog("Correcao 21",
                "Nao encontrei todos os objetos da Etapa 14 dentro da cena Sala.\n\n" +
                "Nenhuma alteracao foi feita. Esta ferramenta trabalha na versao 14 recuperada pela Correcao 20.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PastaBackup))
        {
            EditorUtility.DisplayDialog("Correcao 21", "Pasta de backup nao encontrada: " + PastaBackup, "OK");
            return;
        }

        Bounds limite = chao.bounds;
        Renderer poltronaRender = poltrona.GetComponent<Renderer>();
        Renderer mesaRender = mesa.GetComponent<Renderer>();
        Renderer baixaRender = baixa.GetComponent<Renderer>();
        Renderer armarioRender = armario.GetComponent<Renderer>();
        Renderer armarioTopoRender = armarioTampo.GetComponent<Renderer>();
        if (poltronaRender == null || mesaRender == null || baixaRender == null ||
            armarioRender == null || armarioTopoRender == null)
        {
            EditorUtility.DisplayDialog("Correcao 21", "Faltam Renderers nos moveis de referencia. Operacao cancelada.", "OK");
            return;
        }

        Bounds pol = poltronaRender.bounds;
        Bounds mes = mesaRender.bounds;
        Bounds bai = baixaRender.bounds;
        Bounds arm = armarioRender.bounds;
        Bounds topo = armarioTopoRender.bounds;
        if (limite.size.x < 8f || limite.size.z < 8f ||
            !Dentro(limite, pol.center, .35f) || !Dentro(limite, arm.center, .35f) ||
            !Dentro(limite, mes.center, .35f) || !Dentro(limite, bai.center, .35f) ||
            Vector3.Distance(pol.center, arm.center) > 9f)
        {
            EditorUtility.DisplayDialog("Correcao 21",
                "A posicao real do sofa, da estante ou do piso nao corresponde a esta regiao.\n" +
                "Para impedir outra criacao fora do mapa, nenhuma alteracao foi feita.", "OK");
            return;
        }

        // Posicoes de apoios calculadas a partir do sofa e da estante baixa EXISTENTES.
        float nivelPiso = limite.max.y;
        Vector3 centroPufe = new Vector3(pol.center.x, nivelPiso + .19f, pol.min.z - .49f);
        Vector3 centroBau = new Vector3(bai.min.x + .48f, nivelPiso + .35f, bai.min.z - .56f);
        Vector3 escalaPufe = new Vector3(.70f, .38f, .57f);
        Vector3 escalaBau = new Vector3(.76f, .70f, .54f);

        if (!CabeDentro(limite, centroPufe, escalaPufe, .22f) ||
            !CabeDentro(limite, centroBau, escalaBau, .22f))
        {
            EditorUtility.DisplayDialog("Correcao 21",
                "Nao ha espaco dentro dos limites do piso para os apoios.\n" +
                "Nenhuma alteracao foi feita.", "OK");
            return;
        }

        // A plataforma ja existente deve ficar ao lado direito do armario, nao fora da sala.
        float zRota = arm.center.z;
        float larguraFinal = 1.04f;
        float profundidadeFinal = .66f;
        float xFinal = arm.max.x + .57f + larguraFinal * .5f;
        xFinal = Mathf.Min(xFinal, limite.max.x - .28f - larguraFinal * .5f);
        float inicioRampaX = arm.max.x - .03f;
        float fimRampaX = xFinal - larguraFinal * .5f + .03f;
        float intervalo = fimRampaX - inicioRampaX;
        if (intervalo < .42f || intervalo > 1.5f ||
            !CabeDentro(limite, new Vector3(xFinal, nivelPiso + 1f, zRota),
                         new Vector3(larguraFinal, .1f, profundidadeFinal), .24f))
        {
            EditorUtility.DisplayDialog("Correcao 21",
                "A estante esta proxima demais da parede lateral ou nao ha vao para a rampa.\n" +
                "Nenhuma alteracao foi feita.", "OK");
            return;
        }

        float teto = MenorAlturaTeto(cena, xFinal, zRota, topo.max.y);
        // A sala tem teto relativamente baixo. Para Scooby conseguir FICAR DE PE
        // no alto do armario sem atravessar o teto, reduzimos a altura do armario
        // EXISTENTE somente quando preciso. Nao criamos uma estante duplicada.
        bool baixarArmario = teto < float.PositiveInfinity && topo.max.y + .23f > teto - .83f;
        float alturaArmario = baixarArmario ? teto - 1.10f : topo.max.y;
        float alturaPlataforma = alturaArmario + .23f;
        if (alturaArmario < nivelPiso + 1.70f ||
            (teto < float.PositiveInfinity && alturaPlataforma > teto - .78f))
        {
            EditorUtility.DisplayDialog("Correcao 21",
                "O teto esta baixo demais para uma travessia segura nessa estante.\n" +
                "Nenhuma alteracao foi feita.", "OK");
            return;
        }

        Material tecidoAntes = MaterialExistente("14_TecidoAzul");
        Material madeiraAntes = MaterialExistente("14_MadeiraClara");
        Material madeiraEscuraAntes = MaterialExistente("14_MadeiraEscura");
        if (tecidoAntes == null || madeiraAntes == null || madeiraEscuraAntes == null)
        {
            EditorUtility.DisplayDialog("Correcao 21",
                "Materiais da Etapa 14 ausentes. Nenhuma alteracao foi feita.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Correcao 21 - Dentro da sala",
            "Esta alteracao usa o sofa azul, a mesa lateral, a estante baixa e a estante alta " +
            "que JA existem na parede do fundo.\n\n" +
            "• transforma a poltrona azul em sofa compacto\n" +
            "• acrescenta apenas um pufe e um bau de jogos como apoios\n" +
            "• preserva as duas prateleiras penduraveis\n" +
            "• ajusta a altura do armario se o teto impedir a passagem\n" +
            "• encaixa a rampa existente do topo do armario ate a plataforma final\n" +
            "• coloca o biscoito 4 acima da plataforma, sem encostar no teto\n" +
            "• NAO cria outra TV, outro armario ou outra sala\n\n" +
            "Tudo sera limitado ao Chao_Sala. Um backup sera salvo.", "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaBackup + "/Sala_BACKUP_AntesCorrecao21.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 21", "Nao foi possivel criar o backup. Nada foi alterado.", "OK");
            return;
        }

        try
        {
            // As construcoes antigas fora do mapa permanecem desativadas.
            GameObject regiao17 = EncontrarNaCena(cena, "17_RegiaoTV_Natural");
            if (regiao17 != null && regiao17.activeSelf)
                Ativar(regiao17, false);

            // Uma unica poltrona EXISTENTE, agora um sofa azul de dois lugares.
            // Nao criamos um segundo sofa que possa se sobrepor.
            float xSofa = pol.center.x;
            Alterar(poltrona, new Vector3(xSofa, pol.center.y, pol.center.z),
                   new Vector3(1.48f, pol.size.y, pol.size.z));
            Alterar(poltronaEncosto,
                new Vector3(xSofa, poltronaEncosto.position.y, poltronaEncosto.position.z),
                new Vector3(1.48f, poltronaEncosto.localScale.y, poltronaEncosto.localScale.z));
            Alterar(bracoE,
                new Vector3(xSofa - .66f, bracoE.position.y, bracoE.position.z),
                new Vector3(.16f, bracoE.localScale.y, bracoE.localScale.z));
            Alterar(bracoD,
                new Vector3(xSofa + .66f, bracoD.position.y, bracoD.position.z),
                new Vector3(.16f, bracoD.localScale.y, bracoD.localScale.z));

            // Remontagem LOCAL e repetivel de apenas dois apoios domesticos.
            Transform anterior = grupo14.Find(NomeNovoGrupo);
            if (anterior != null) Undo.DestroyObjectImmediate(anterior.gameObject);
            GameObject grupo = new GameObject(NomeNovoGrupo);
            Undo.RegisterCreatedObjectUndo(grupo, "Criar apoios discretos da rota do fundo");
            grupo.transform.SetParent(grupo14, false);

            Material tecido = tecidoAntes;
            Material madeira = madeiraAntes;
            Material madeiraEscura = madeiraEscuraAntes;

            List<Collider> novasEscaladas = new List<Collider>();
            if (LivreDeMoveis(centroPufe, escalaPufe, moveis))
            {
                GameObject pufe = Cubo(grupo.transform, "Pufe_Acesso_Fundo", centroPufe,
                    escalaPufe, tecido);
                novasEscaladas.Add(pufe.GetComponent<Collider>());
            }
            else
            {
                Debug.LogWarning("Correcao 21: pufe dispensado (ja existe um movel ocupando o espaco).");
            }

            if (LivreDeMoveis(centroBau, escalaBau, moveis))
            {
                GameObject bau = Cubo(grupo.transform, "Bau_De_Jogos_Acesso", centroBau,
                    escalaBau, madeira);
                novasEscaladas.Add(bau.GetComponent<Collider>());
                GameObject tampa = Cubo(grupo.transform, "Bau_De_Jogos_Tampa",
                    new Vector3(centroBau.x, centroBau.y + escalaBau.y * .5f + .025f, centroBau.z),
                    new Vector3(escalaBau.x + .025f, .05f, escalaBau.z + .025f), madeiraEscura);
                tampa.GetComponent<Collider>().enabled = false; // O corpo faz a colisao da escalada.
            }
            else
            {
                Debug.LogWarning("Correcao 21: bau dispensado (ja existe um movel ocupando o espaco).");
            }

            if (baixarArmario)
                AjustarAlturaArmarioExistente(armario, armarioTampo, lateralE, lateralD,
                    prateleirasDoArmario, nivelPiso, alturaArmario);

            // Plataforma existente alinhada com o tampo REAL da estante.
            float espessuraFinal = .12f;
            Alterar(destino, new Vector3(xFinal, alturaPlataforma - espessuraFinal * .5f, zRota),
                   new Vector3(larguraFinal, espessuraFinal, profundidadeFinal));

            // Rampa existente ligando as bordas, sem atravessar os moveis.
            Vector3 extremidadeA = new Vector3(inicioRampaX, alturaArmario, zRota);
            Vector3 extremidadeB = new Vector3(fimRampaX, alturaPlataforma, zRota);
            Vector3 diferenca = extremidadeB - extremidadeA;
            float comprimento = diferenca.magnitude + .035f;
            Alterar(rampa, (extremidadeA + extremidadeB) * .5f,
                   new Vector3(comprimento, .08f, .53f));
            Undo.RecordObject(rampa, "Alinhar inclinacao da rampa");
            rampa.rotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(diferenca.y, diferenca.x) * Mathf.Rad2Deg);
            EditorUtility.SetDirty(rampa);

            // A plataforma auxiliar antiga atravessava o topo da estante.
            // O proprio tampo da estante passa a ser a superficie de caminhada.
            if (plataformaRedundante != null && plataformaRedundante.gameObject.activeSelf)
                Ativar(plataformaRedundante.gameObject, false);

            BiscoitoColetavel biscoito = desafioScript.biscoitos[3];
            Undo.RecordObject(biscoito.transform, "Biscoito da estante no fim do percurso");
            biscoito.transform.position = new Vector3(xFinal, alturaPlataforma + .23f, zRota);
            EditorUtility.SetDirty(biscoito.transform);
            Undo.RecordObject(biscoito, "Facilitar coleta do biscoito da estante");
            biscoito.distanciaDeColeta = Mathf.Max(.85f, biscoito.distanciaDeColeta);
            biscoito.amplitudeFlutuacao = Mathf.Min(.07f, biscoito.amplitudeFlutuacao);
            EditorUtility.SetDirty(biscoito);

            RegistrarEscalaveis(escalada, novasEscaladas);
            Physics.SyncTransforms();

            GameObject navObj = GameObject.Find("Sala_NavMesh");
            NavMeshSurface nav = navObj != null ? navObj.GetComponent<NavMeshSurface>() : null;
            if (nav != null)
            {
                try { nav.BuildNavMesh(); }
                catch (Exception ex) { Debug.LogWarning("Correcao 21: refaca o Bake da NavMesh, se necessario: " + ex.Message); }
            }

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Selection.activeGameObject = grupo;
            EditorGUIUtility.PingObject(grupo);
            EditorUtility.DisplayDialog("Correcao 21 concluida",
                "A rota da parede do fundo foi ajustada usando os moveis DENTRO da sala.\n\n" +
                "Pufe, sofa, apoio/baú, estante baixa, prateleiras, estante alta e rampa.\n" +
                "Os demais objetos da sala permanecem como estavam.\n\n" +
                "Backup: " + backup + "\n\n" +
                "Teste os saltos e a coleta no Play Mode antes de continuar.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Correcao 21: " + ex);
            EditorUtility.DisplayDialog("Correcao 21", "Falha. Recupere o backup:\n" + backup +
                "\nConsulte o Console.", "OK");
        }
    }

    private static Transform Peca(Transform pai, string nome) => pai != null ? pai.Find(nome) : null;

    private static bool Dentro(Bounds piso, Vector3 p, float margem) =>
        p.x >= piso.min.x + margem && p.x <= piso.max.x - margem &&
        p.z >= piso.min.z + margem && p.z <= piso.max.z - margem;

    private static bool CabeDentro(Bounds piso, Vector3 centro, Vector3 escala, float margem) =>
        centro.x - escala.x * .5f > piso.min.x + margem &&
        centro.x + escala.x * .5f < piso.max.x - margem &&
        centro.z - escala.z * .5f > piso.min.z + margem &&
        centro.z + escala.z * .5f < piso.max.z - margem;

    private static void AjustarAlturaArmarioExistente(Transform corpo, Transform tampo,
        Transform ladoE, Transform ladoD, Transform[] prateleiras, float piso, float novoTopo)
    {
        // Na geometria da Etapa 14, o tampo tem 0.08m de espessura.
        float alturaCorpo = novoTopo - piso - .08f;
        Vector3 origem = corpo.position;
        Alterar(corpo, new Vector3(origem.x, piso + alturaCorpo * .5f, origem.z),
            new Vector3(corpo.localScale.x, alturaCorpo, corpo.localScale.z));
        Alterar(tampo, new Vector3(tampo.position.x, piso + alturaCorpo + .04f, tampo.position.z),
            tampo.localScale);
        foreach (Transform lado in new[] { ladoE, ladoD })
            Alterar(lado, new Vector3(lado.position.x, piso + alturaCorpo * .5f, lado.position.z),
                new Vector3(lado.localScale.x, alturaCorpo, lado.localScale.z));
        for (int i = 0; i < prateleiras.Length; i++)
        {
            Transform prateleira = prateleiras[i];
            float altura = piso + .34f + i * ((alturaCorpo - .70f) / 3f);
            Alterar(prateleira, new Vector3(prateleira.position.x, altura, prateleira.position.z),
                prateleira.localScale);
        }
    }

    private static void Alterar(Transform obj, Vector3 posMundo, Vector3 escalaLocal)
    {
        Undo.RecordObject(obj, "Ajustar movel da rota do fundo");
        obj.position = posMundo;
        obj.localScale = escalaLocal;
        EditorUtility.SetDirty(obj);
    }

    private static void Ativar(GameObject go, bool ativo)
    {
        Undo.RecordObject(go, "Ajustar visibilidade da rota do fundo");
        go.SetActive(ativo);
        EditorUtility.SetDirty(go);
    }

    private static Material MaterialExistente(string nome) =>
        AssetDatabase.LoadAssetAtPath<Material>("Assets/_SausageRun3D/Materials/" + nome + ".mat");

    private static GameObject Cubo(Transform pai, string nome, Vector3 centro, Vector3 tamanho, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Adicionar apoio domestico");
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.position = centro;
        go.transform.localScale = tamanho;
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    // Confere apenas os moveis da base da Etapa 14, nao o piso nem o ambiente inteiro.
    // Se houver uma sobreposicao com um movel existente, nao acrescenta o apoio.
    private static bool LivreDeMoveis(Vector3 centro, Vector3 tamanho, Transform moveis)
    {
        Bounds candidato = new Bounds(centro, tamanho - new Vector3(.06f, .06f, .06f));
        foreach (Renderer renderer in moveis.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null || !renderer.gameObject.activeInHierarchy) continue;
            if (renderer.name.ToLowerInvariant().Contains("tapete")) continue;
            Bounds b = renderer.bounds;
            if (b.max.y < candidato.min.y || b.min.y > candidato.max.y) continue;
            if (candidato.min.x < b.max.x && candidato.max.x > b.min.x &&
                candidato.min.z < b.max.z && candidato.max.z > b.min.z)
                return false;
        }
        return true;
    }

    private static float MenorAlturaTeto(Scene cena, float x, float z, float acimaDe)
    {
        float menor = float.PositiveInfinity;
        foreach (GameObject raiz in cena.GetRootGameObjects())
        foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(false))
        {
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            string nome = r.name.ToLowerInvariant();
            if (!nome.Contains("teto")) continue;
            Bounds b = r.bounds;
            if (x < b.min.x || x > b.max.x || z < b.min.z || z > b.max.z) continue;
            if (b.min.y > acimaDe + .05f) menor = Mathf.Min(menor, b.min.y);
        }
        return menor;
    }

    private static void RegistrarEscalaveis(ScoobyEscalada script, List<Collider> adicionais)
    {
        SerializedObject so = new SerializedObject(script);
        SerializedProperty lista = so.FindProperty("objetosEscalaveisExtras");
        if (lista == null || !lista.isArray)
        {
            Debug.LogWarning("Correcao 21: versao de ScoobyEscalada sem objetosEscalaveisExtras; " +
                "os novos apoios foram criados, mas talvez precisem ser escalados por salto.");
            return;
        }

        List<Collider> ativos = new List<Collider>();
        for (int i = 0; i < lista.arraySize; i++)
        {
            Collider c = lista.GetArrayElementAtIndex(i).objectReferenceValue as Collider;
            if (c != null && c.enabled && c.gameObject.activeInHierarchy && !ativos.Contains(c))
                ativos.Add(c);
        }
        foreach (Collider c in adicionais)
            if (c != null && !ativos.Contains(c)) ativos.Add(c);

        lista.arraySize = ativos.Count;
        for (int i = 0; i < ativos.Count; i++)
            lista.GetArrayElementAtIndex(i).objectReferenceValue = ativos[i];
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(script);
    }

    private static GameObject EncontrarNaCena(Scene cena, string nome)
    {
        foreach (GameObject go in cena.GetRootGameObjects())
        {
            GameObject achado = BuscaRecursiva(go.transform, nome);
            if (achado != null) return achado;
        }
        return null;
    }

    private static GameObject BuscaRecursiva(Transform t, string nome)
    {
        if (t.name == nome) return t.gameObject;
        foreach (Transform filho in t)
        {
            GameObject g = BuscaRecursiva(filho, nome);
            if (g != null) return g;
        }
        return null;
    }
}
