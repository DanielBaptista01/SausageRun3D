using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 6C: refina a Etapa 7 sem recriar os colecionaveis nem trocar os scripts de jogo.
/// Cinco provas separadas por moveis reais da sala; plataformas escalaveis extras.
/// Unity 6 + AI Navigation; executar SOMENTE no Editor, fora do Play.
/// </summary>
public static class SausageRunEtapa6CLayout
{
    private const string Root = "SausageRun_Prototipo";
    private const string Desafios = "07_Desafio_Biscoitos";
    private const string Grupo6C = "06C_Percursos_Obrigatorios";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";
    private const string PastaCenas = "Assets/_SausageRun3D/Scenes";
    private static readonly List<Collider> NovasPlataformas = new List<Collider>();

    [MenuItem("Sausage Run/6C - Refinar percursos dos 5 biscoitos")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Sausage Run 6C", "Pare o Play antes de editar a cena.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject raiz = GameObject.Find(Root);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject maria = GameObject.Find("Maria");
        GameObject navObj = GameObject.Find("Sala_NavMesh");
        if (string.IsNullOrEmpty(cena.path) || raiz == null || scooby == null ||
            maria == null || navObj == null)
        {
            EditorUtility.DisplayDialog("Sausage Run 6C",
                "Abra e salve a cena Sala com Scooby, Maria, Sala_NavMesh e o cenario criado.", "OK");
            return;
        }

        Transform fase7 = raiz.transform.Find(Desafios);
        // Localiza componentes por nome: a ferramenta compila mesmo que a Etapa 7
        // ainda nao tenha sido importada; neste caso mostra um aviso no menu.
        MonoBehaviour missao = fase7 == null ? null : fase7.GetComponent("DesafioBiscoitos") as MonoBehaviour;
        MonoBehaviour escalada = scooby.GetComponent("ScoobyEscalada") as MonoBehaviour;
        MonoBehaviour ia = maria.GetComponent("MariaAI") as MonoBehaviour;
        NavMeshSurface nav = navObj.GetComponent<NavMeshSurface>();
        if (fase7 == null || missao == null || escalada == null || ia == null || nav == null)
        {
            EditorUtility.DisplayDialog("Sausage Run 6C",
                "Execute antes 'Sausage Run > 7 - Criar desafios e 5 biscoitos'.\n" +
                "A 6C exige os biscoitos e o ScoobyEscalada atualizado.", "OK");
            return;
        }
        SerializedObject missaoSO = new SerializedObject(missao);
        SerializedProperty cookies = missaoSO.FindProperty("biscoitos");
        if (cookies == null || !cookies.isArray || cookies.arraySize != 5)
        {
            EditorUtility.DisplayDialog("Sausage Run 6C", "Sao necessarios exatamente cinco biscoitos vinculados ao desafio. Nada foi alterado.", "OK");
            return;
        }
        for (int i = 0; i < 5; i++)
            if (cookies.GetArrayElementAtIndex(i).objectReferenceValue == null)
            {
                EditorUtility.DisplayDialog("Sausage Run 6C", "Um dos 5 biscoitos nao esta atribuido. Nada foi alterado.", "OK");
                return;
            }

        SerializedObject escaladaSO = new SerializedObject(escalada);
        if (escaladaSO.FindProperty("objetosEscalaveisExtras") == null)
        {
            EditorUtility.DisplayDialog("Sausage Run 6C",
                "ScoobyEscalada antigo. Instale o ScoobyEscalada.cs da Etapa 7 e recompile primeiro.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PastaCenas))
        {
            EditorUtility.DisplayDialog("Sausage Run 6C", "Pasta Assets/_SausageRun3D/Scenes nao encontrada.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run 6C — Refinar desafios",
            "Refazer apenas os 5 conjuntos de moveis da Etapa 7?\n\n" +
            "• Sofa: tunel baixo obrigatorio\n" +
            "• Mesa: cadeira > tampo\n" +
            "• Forte: zigue-zague de almofadas\n" +
            "• Estantes: 4 degraus altos em sequencia\n" +
            "• Rack: passagem baixa e desvio pelo baú\n\n" +
            "Preserva os cinco biscoitos, a bolinha, a grade, o teto, " +
            "a janela, Scooby, Maria e os scripts de jogabilidade.\n" +
            "Um backup da cena sera criado antes.", "Aplicar 6C", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaCenas + "/Sala_BACKUP_Antes6C.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Sausage Run 6C", "Nao consegui salvar backup; nada foi alterado.", "OK");
            return;
        }

        try
        {
            // Reexecutavel: a versao 6C anterior e substituida sem duplicar estruturas.
            Transform antigo = fase7.Find(Grupo6C);
            if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);
            DesativarModulosAntigos(fase7);
            NovasPlataformas.Clear();

            Transform novo = Grupo(Grupo6C, fase7);
            Transform sofa = Grupo("01_Tunel_Sofa", novo);
            Transform jantar = Grupo("02_Cadeira_e_Mesa", novo);
            Transform forte = Grupo("03_Labirinto_Almofadas", novo);
            Transform estantes = Grupo("04_Subida_Em_Etapas", novo);
            Transform rack = Grupo("05_Passagem_Secreta_Rack", novo);
            Transform rotas = Grupo("06_Atalhos_de_Fuga", novo);
            Transform marcadores = Grupo("07_Marcadores_de_Testes", novo);

            Material madeira = Material("6C_Madeira", new Color(.51f,.34f,.21f));
            Material madeiraEscura = Material("6C_Madeira_Escura", new Color(.30f,.22f,.18f));
            Material bege = Material("6C_Almofadas_Bege", new Color(.83f,.72f,.59f));
            Material mostarda = Material("6C_Almofadas_Amarelas", new Color(.78f,.55f,.24f));
            Material sofaVerde = Material("6C_Sofa_Verde", new Color(.25f,.47f,.36f));
            Material azul = Material("6C_Estofado_Azul", new Color(.28f,.44f,.60f));
            Material marrom = Material("6C_Caixas_Papelao", new Color(.69f,.46f,.26f));
            Material roxo = Material("6C_Tapete", new Color(.47f,.33f,.44f));
            Material cinza = Material("6C_Metal", new Color(.46f,.49f,.52f));
            Material verde = Material("6C_Planta", new Color(.26f,.45f,.29f));

            ConstruirTunelSofa(sofa, sofaVerde, madeiraEscura, bege, roxo);
            ConstruirMesa(jantar, madeira, madeiraEscura, azul, roxo);
            ConstruirForte(forte, bege, mostarda, madeira, roxo);
            ConstruirEstantes(estantes, madeiraEscura, marrom, madeira, cinza);
            ConstruirRack(rack, madeiraEscura, madeira, azul, bege);
            ConstruirAtalhos(rotas, madeira, azul, roxo, verde);
            CriarMarcadores(marcadores);

            // Mesmos GameObjects de biscoito, mesmas referencias no DesafioBiscoitos.
            // O BiscoitoColetavel registra a posicao inicial no Awake (modo Play).
            Vector3[] locais = {
                new Vector3(-7.40f, 0.52f, -1.35f),
                new Vector3(6.10f, 1.46f, -1.45f),
                new Vector3(-7.50f, 0.55f, 5.06f),
                new Vector3(7.55f, 2.48f, 5.42f),
                new Vector3(0.20f, 0.53f, 7.80f)
            };
            string[] nomes = {
                "tunel do sofa", "cadeira e mesa", "forte em zigue-zague",
                "escada de caixas", "passagem atras do rack"
            };
            for (int i = 0; i < 5; i++)
            {
                Component b = cookies.GetArrayElementAtIndex(i).objectReferenceValue as Component;
                Undo.RecordObject(b.transform, "Etapa 6C: reposicionar biscoito");
                b.transform.position = locais[i];
                SerializedObject biscoitoSO = new SerializedObject(b);
                SerializedProperty nome = biscoitoSO.FindProperty("nomeDesafio");
                SerializedProperty alcance = biscoitoSO.FindProperty("distanciaDeColeta");
                if (nome != null) nome.stringValue = nomes[i];
                if (alcance != null) alcance.floatValue = .62f;
                biscoitoSO.ApplyModifiedProperties();
                EditorUtility.SetDirty(b);
                EditorUtility.SetDirty(b.transform);
            }

            ConfigurarNovasPlataformas(escalada);
            AjustarPatrulha(ia);
            EditorUtility.SetDirty(missao);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            bool bakeOK = false;
            try
            {
                nav.BuildNavMesh();
                EditorSceneManager.SaveScene(cena);
                bakeOK = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("6C: necessario fazer Bake manual em Sala_NavMesh. " + ex.Message);
            }
            Selection.activeGameObject = novo.gameObject;
            EditorGUIUtility.PingObject(novo.gameObject);
            EditorUtility.DisplayDialog("Sausage Run 6C — Criada!",
                "Percursos refeitos com objetos de sala e escaladas em sequencia.\n" +
                "Os biscoitos e a grade da bolinha foram preservados.\n\n" +
                (bakeOK ? "NavMesh atualizada.\n" : "Selecione Sala_NavMesh e faca Bake.\n") +
                "IMPORTANTE: teste os cinco percursos no Play antes de continuar.\n" +
                "Backup: " + backup, "OK");
        }
        catch (Exception erro)
        {
            Debug.LogError("6C falhou. Reabra o backup " + backup + "\n" + erro);
            EditorUtility.DisplayDialog("Sausage Run 6C — Falha",
                "A criacao falhou. Reabra o backup salvo:\n" + backup + "\n\nConfira o Console.", "OK");
        }
    }

    private static void DesativarModulosAntigos(Transform fase7)
    {
        string[] grupos = {
            "01_Sofa_e_Tunel", "02_Mesa_de_Jantar", "03_Forte_de_Almofadas",
            "04_Estantes_e_Caixas", "05_Rack_e_Passagem_Secreta",
            "10_Objetos_Extras_Sala"
        };
        foreach (string nome in grupos)
        {
            Transform t = fase7.Find(nome);
            if (t != null && t.gameObject.activeSelf)
            {
                Undo.RecordObject(t.gameObject, "6C: ocultar moveis da etapa 7");
                t.gameObject.SetActive(false);
                EditorUtility.SetDirty(t.gameObject);
            }
        }
    }

    private static void ConstruirTunelSofa(Transform g, Material tecido, Material madeira,
        Material almofada, Material tapete)
    {
        // Zona fechada [-8.55,-4.35] x [-4.05,-.65].
        // A unica entrada e o vao sob o aparador frontal (altura livre 0.76 m).
        Cubo("Estante_Oeste_Com_Livros", g,-8.55f,1.13f,-2.35f,.30f,2.26f,3.50f,madeira);
        Cubo("Estante_Leste_Com_Livros", g,-4.35f,1.13f,-2.35f,.30f,2.26f,3.50f,madeira);
        Cubo("Sofa_Encosto_Fundo", g,-6.45f,.94f,-.62f,4.25f,1.88f,.34f,tecido);
        Cubo("Sofa_Frontal_Esquerda", g,-7.73f,.82f,-4.07f,1.66f,1.64f,.42f,tecido);
        Cubo("Armario_Frontal_Direita", g,-5.19f,.98f,-4.07f,1.66f,1.96f,.42f,madeira);
        Cubo("Aparador_Passagem_Em_Cima", g,-6.46f,.86f,-4.07f,1.02f,.18f,1.08f,madeira);
        // Vaos entre pes: 0.82 m; Scooby cabe, Maria nao.
        Cubo("Aparador_Pe_Esquerdo", g,-6.95f,.38f,-4.07f,.08f,.76f,.99f,madeira);
        Cubo("Aparador_Pe_Direito", g,-5.97f,.38f,-4.07f,.08f,.76f,.99f,madeira);
        Cubo("Tapete_Interior",g,-6.49f,.010f,-2.3f,3.7f,.02f,2.5f,tapete,false);
        Cubo("Cesto_De_Brinquedos",g,-5.05f,.32f,-1.55f,.62f,.64f,.62f,madeira);
        Cubo("Almofada_Protecao",g,-7.22f,.18f,-2.80f,.60f,.36f,.60f,almofada);
        // O cookie fica bem no fundo, nao na linha reta da entrada.
    }

    private static void ConstruirMesa(Transform g, Material madeira, Material escura,
        Material estofado, Material tapete)
    {
        // Quatro estantes/cadeiras definem acesso por uma abertura oeste.
        Cubo("Estante_Divisa_Norte",g,6.10f,.91f,.35f,5.0f,1.82f,.34f,escura);
        Cubo("Armario_Parede_Leste",g,8.48f,.91f,-1.88f,.34f,1.82f,4.5f,escura);
        Cubo("Sofa_Divisa_Sul",g,6.10f,.86f,-4.08f,5.0f,1.72f,.34f,estofado);
        Cubo("Livreiro_Oeste_Norte",g,3.72f,.91f,-.70f,.34f,1.82f,2.1f,escura);
        Cubo("Livreiro_Oeste_Sul",g,3.72f,.91f,-3.84f,.34f,1.82f,.48f,escura);
        Cubo("Mesa_Jantar_Tampo_Escalavel",g,6.10f,1.05f,-1.45f,2.25f,.14f,1.55f,madeira,true,true);
        foreach (float dx in new[] {-0.93f,0.93f})
            foreach (float dz in new[] {-0.60f,0.60f})
                Cubo("Pe_Mesa_"+dx+"_"+dz,g,6.10f+dx,.49f,-1.45f+dz,.12f,.98f,.12f,escura);
        Cubo("Cadeira_Degrau_Assento",g,4.60f,.25f,-2.45f,.88f,.50f,.80f,estofado,true,true);
        Cubo("Cadeira_Degrau_Encosto",g,4.15f,.66f,-2.45f,.12f,.78f,.8f,escura);
        Cubo("Cadeira_Visita_Assento",g,7.76f,.25f,-.47f,.72f,.50f,.75f,estofado);
        Cubo("Cadeira_Visita_Encosto",g,8.12f,.65f,-.47f,.11f,.80f,.75f,escura);
        Cubo("Tapete_Jantar",g,6.12f,.011f,-1.8f,3.4f,.022f,2.7f,tapete,false);
        // Sequencia: entrar pelo oeste -> cadeira -> tampo -> cookie.
    }

    private static void ConstruirForte(Transform g, Material almofada, Material mostarda,
        Material madeira, Material tapete)
    {
        // Entrada sul largura 1.45m, corredor interno em 3 curvas sem atalhos.
        Cubo("Livreiro_Lateral_Oeste",g,-8.45f,.94f,3.38f,.32f,1.88f,4.35f,madeira);
        Cubo("Livreiro_Lateral_Leste",g,-3.75f,.94f,3.38f,.32f,1.88f,4.35f,madeira);
        Cubo("Sofa_De_Fundo",g,-6.1f,.94f,5.59f,4.70f,1.88f,.34f,almofada);
        Cubo("Sofa_Entrada_Esq",g,-7.84f,.86f,1.19f,1.22f,1.72f,.36f,almofada);
        Cubo("Sofa_Entrada_Dir",g,-4.75f,.86f,1.19f,2.00f,1.72f,.36f,almofada);
        Cubo("Barreira_Almofadas_1",g,-6.85f,.82f,2.35f,3.20f,1.64f,.36f,mostarda);
        Cubo("Barreira_Almofadas_2",g,-5.32f,.82f,3.48f,3.13f,1.64f,.36f,almofada);
        Cubo("Barreira_Almofadas_3",g,-6.85f,.82f,4.53f,3.20f,1.64f,.36f,mostarda);
        Cubo("Tapete_Forte",g,-6.1f,.01f,3.4f,4.10f,.02f,3.75f,tapete,false);
        Cubo("Bichinho_Pelucia",g,-7.95f,.17f,5.08f,.32f,.34f,.32f,almofada,false);
        // Curvas: corredor direito, esquerdo, direito; cookie atras da ultima parede.
    }

    private static void ConstruirEstantes(Transform g, Material escura, Material caixa,
        Material madeira, Material metal)
    {
        // Zona norte direita com uma unica entrada na ponta sul-oeste.
        Cubo("Estante_Lateral_Oeste",g,3.62f,1.13f,4.63f,.32f,2.26f,5.16f,escura);
        Cubo("Estante_Lateral_Leste",g,8.40f,1.13f,4.63f,.32f,2.26f,5.16f,escura);
        Cubo("Estante_Fundo",g,6.01f,1.13f,7.20f,4.78f,2.26f,.32f,escura);
        Cubo("Sofa_Entrada_Parcial",g,6.55f,.91f,2.06f,3.70f,1.82f,.32f,metal);
        Cubo("Caixa_Degrau_01",g,4.27f,.24f,2.66f,.95f,.48f,.95f,caixa,true,true);
        Cubo("Caixa_Degrau_02",g,5.45f,.50f,3.55f,.95f,1.00f,.95f,caixa,true,true);
        Cubo("Caixa_Degrau_03",g,6.65f,.76f,4.50f,.95f,1.52f,.95f,caixa,true,true);
        Cubo("Plataforma_Estante_04",g,7.55f,1.04f,5.42f,.96f,2.08f,.96f,madeira,true,true);
        Cubo("Armario_Organizador_Cenario",g,7.95f,.52f,6.30f,.42f,1.04f,.80f,escura);
        // Cada salto vertical e de cerca de 0.5m. Subir direto no topo e impossivel.
    }

    private static void ConstruirRack(Transform g, Material madeira, Material aparador,
        Material estofado, Material almofada)
    {
        // Sofa/rack + TV: um recinto fechado com passagem baixa no meio da fachada.
        Cubo("Armario_Oeste",g,-2.20f,1.12f,7.18f,.32f,2.24f,2.85f,madeira);
        Cubo("Armario_Leste",g,2.20f,1.12f,7.18f,.32f,2.24f,2.85f,madeira);
        Cubo("Painel_Televisao_Fundo",g,0f,1.12f,8.58f,4.50f,2.24f,.32f,madeira);
        Cubo("Rack_Entrada_Esquerda",g,-1.45f,.90f,5.77f,1.52f,1.8f,.42f,aparador);
        Cubo("Rack_Entrada_Direita",g,1.45f,.90f,5.77f,1.52f,1.8f,.42f,aparador);
        Cubo("Rack_Tunel_Topo",g,0f,.86f,5.77f,1.38f,.18f,1.06f,aparador);
        Cubo("Rack_Coluna_Esq",g,-.65f,.36f,5.77f,.10f,.72f,1.01f,aparador);
        Cubo("Rack_Coluna_Dir",g,.65f,.36f,5.77f,.10f,.72f,1.01f,aparador);
        Cubo("Bau_De_Jogos_Desvio",g,0f,.27f,6.90f,1.08f,.54f,.75f,estofado);
        Cubo("Almofada_Atras_do_Bau",g,-1.32f,.18f,7.16f,.52f,.36f,.54f,almofada);
        Cubo("Televisao",g,0f,1.60f,8.34f,1.85f,.84f,.10f,aparador,false);
        // Entrada baixa; o bau bloqueia a linha reta, exigindo desvio pela lateral.
    }

    private static void ConstruirAtalhos(Transform g, Material madeira,
        Material tecido, Material tapete, Material planta)
    {
        // Obstaculos reais, fora das cinco celas. Proporcionam fugas e cobertura.
        Cubo("Pufe_Fuga_Central",g,-.72f,.25f,-1.65f,.85f,.50f,.85f,tecido,true,true);
        Cubo("Mesa_Centro_Para_Salto",g,.75f,.48f,-.60f,1.50f,.16f,.90f,madeira,true,true);
        Cubo("Banquinho_Fuga",g,1.90f,.27f,.65f,.82f,.54f,.82f,madeira,true,true);
        Cubo("Tapete_Sala",g,0f,.010f,-.95f,3.2f,.02f,3.8f,tapete,false);
        Cubo("Vaso_Proximo_Portas",g,-2.9f,.28f,7.80f,.50f,.56f,.50f,madeira);
        Cubo("Planta_Do_Vaso",g,-2.9f,.86f,7.80f,.65f,.65f,.65f,planta,false);
        // Mantem a frente da janela em x=2.6, z=-5 desimpedida.
    }

    private static void CriarMarcadores(Transform g)
    {
        // Marcadores nao renderizados e sem collider para inspecao pelo Inspector.
        Marcador(g,"Entrada_Sofa",-6.46f,.05f,-4.62f);
        Marcador(g,"Entrada_Mesa",3.30f,.05f,-2.45f);
        Marcador(g,"Entrada_Forte",-6.50f,.05f,.80f);
        Marcador(g,"Entrada_Estantes",4.23f,.05f,1.73f);
        Marcador(g,"Entrada_Rack",0f,.05f,5.20f);
    }

    private static void ConfigurarNovasPlataformas(MonoBehaviour escalada)
    {
        SerializedObject serial = new SerializedObject(escalada);
        SerializedProperty extras = serial.FindProperty("objetosEscalaveisExtras");
        SerializedProperty altura = serial.FindProperty("alturaMaxima");
        SerializedProperty distancia = serial.FindProperty("distanciaMaxima");
        if (extras == null || altura == null || distancia == null)
            throw new InvalidOperationException("O ScoobyEscalada.cs nao e o atualizado da Etapa 7.");

        // Remove colliders de moveis desativados / da antiga 6C; nao perde a janela.
        List<Collider> todas = new List<Collider>();
        for (int i=0;i<extras.arraySize;i++)
        {
            Collider c = extras.GetArrayElementAtIndex(i).objectReferenceValue as Collider;
            if (c != null && c.gameObject.activeInHierarchy && !todas.Contains(c))
                todas.Add(c);
        }
        foreach (Collider c in NovasPlataformas)
            if (c != null && !todas.Contains(c)) todas.Add(c);
        extras.arraySize = todas.Count;
        for (int i=0;i<todas.Count;i++)
            extras.GetArrayElementAtIndex(i).objectReferenceValue = todas[i];

        // Exige etapas intermediarias: mesa e estante altas nao sao escaladas do piso.
        altura.floatValue = .84f;
        distancia.floatValue = 1.05f;
        serial.ApplyModifiedProperties();
        EditorUtility.SetDirty(escalada);
    }

    private static void AjustarPatrulha(MonoBehaviour ia)
    {
        SerializedObject so = new SerializedObject(ia);
        SerializedProperty pontos = so.FindProperty("pontosPatrulha");
        if (pontos == null || !pontos.isArray)
            throw new InvalidOperationException("Nao encontrei pontosPatrulha no componente MariaAI.");
        Vector3[] rota = {
            new Vector3(.80f,0f,-3.65f),
            new Vector3(2.35f,0f,-1.9f),
            new Vector3(-2.35f,0f,-1.8f),
            new Vector3(-2.5f,0f,2.4f),
            new Vector3(2.4f,0f,4.7f),
            new Vector3(-3.0f,0f,6.6f),
            new Vector3(2.95f,0f,6.1f)
        };
        pontos.arraySize = rota.Length;
        for (int i=0;i<rota.Length;i++)
            pontos.GetArrayElementAtIndex(i).vector3Value = rota[i];
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(ia);
    }

    private static Transform Grupo(string nome, Transform pai)
    {
        GameObject g = new GameObject(nome);
        g.transform.SetParent(pai,false);
        Undo.RegisterCreatedObjectUndo(g,"Etapa 6C criar grupo");
        return g.transform;
    }

    private static void Marcador(Transform pai,string nome,float x,float y,float z)
    {
        GameObject g = new GameObject(nome);
        g.transform.SetParent(pai,false);
        g.transform.localPosition = new Vector3(x,y,z);
        Undo.RegisterCreatedObjectUndo(g,"Etapa 6C criar marcador");
    }

    private static GameObject Cubo(string nome,Transform pai,float x,float y,float z,
        float largura,float altura,float profundidade,Material material,
        bool colidir=true,bool escalavel=false)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = nome;
        g.transform.SetParent(pai,false);
        g.transform.localPosition = new Vector3(x,y,z);
        g.transform.localScale = new Vector3(largura,altura,profundidade);
        g.GetComponent<Renderer>().sharedMaterial = material;
        BoxCollider c = g.GetComponent<BoxCollider>();
        c.enabled = colidir;
        if (escalavel && colidir) NovasPlataformas.Add(c);
        Undo.RegisterCreatedObjectUndo(g,"Etapa 6C: criar movel");
        return g;
    }

    private static Material Material(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(PastaMateriais))
            AssetDatabase.CreateFolder("Assets/_SausageRun3D","Materials");
        string caminho = PastaMateriais+"/"+nome+".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            mat.name = nome;
            AssetDatabase.CreateAsset(mat,caminho);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor",cor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color",cor);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
