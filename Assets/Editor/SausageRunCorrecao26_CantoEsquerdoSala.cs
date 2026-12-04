#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 26:
/// Reformula completamente o canto esquerdo da sala com uma composicao natural de sala de estar,
/// mantendo o canto de tras / direito intacto.
///
/// O script:
/// - Detecta o piso real da sala (Chao_Sala/Piso_Sala) e o teto opcional.
/// - Define uma faixa segura do lado esquerdo da sala.
/// - Desativa objetos baguncados/temporarios que estejam apenas nessa regiao.
/// - Cria uma nova composicao com sofa em L, poltrona, mesa de centro, abajur, planta,
///   estante/livreiro, apoios escalaveis, prateleiras e uma rampa curta.
/// - Nao mexe no canto de tras-direito, onde ficam armario, percurso do biscoito, etc.
/// </summary>
public sealed class SausageRunCorrecao26_CantoEsquerdoSala : EditorWindow
{
    const string Menu = "Sausage Run/26 - Reformular canto esquerdo da sala";
    const string Group = "26_CantoEsquerdoSala";
    const string MaterialFolder = "Assets/_SausageRun3D/Materials";

    Renderer piso;
    Renderer teto;
    bool mostrarPrevia = true;
    bool desativarBaguncaAntiga = true;
    bool registrarEscalaveis = true;
    Vector2 scroll;
    readonly List<Bounds> previa = new List<Bounds>();
    string estado = "Clique em Detectar Objetos da Cena.";

    struct Item
    {
        public string nome;
        public Vector3 centro;
        public Vector3 tamanho;
        public Quaternion rot;
        public Color cor;
        public bool collider;
        public bool escalavel;
        public bool esfera;
        public Item(string nome, Vector3 centro, Vector3 tamanho, Color cor, bool collider = true, bool escalavel = false, bool esfera = false)
        {
            this.nome = nome;
            this.centro = centro;
            this.tamanho = tamanho;
            this.rot = Quaternion.identity;
            this.cor = cor;
            this.collider = collider;
            this.escalavel = escalavel;
            this.esfera = esfera;
        }
        public Bounds bounds
        {
            get
            {
                Matrix4x4 m = Matrix4x4.Rotate(rot);
                Vector3 size = new Vector3(
                    Mathf.Abs(m.m00) * tamanho.x + Mathf.Abs(m.m01) * tamanho.y + Mathf.Abs(m.m02) * tamanho.z,
                    Mathf.Abs(m.m10) * tamanho.x + Mathf.Abs(m.m11) * tamanho.y + Mathf.Abs(m.m12) * tamanho.z,
                    Mathf.Abs(m.m20) * tamanho.x + Mathf.Abs(m.m21) * tamanho.y + Mathf.Abs(m.m22) * tamanho.z);
                return new Bounds(centro, size);
            }
        }
    }

    struct Layout
    {
        public Bounds room;
        public Bounds region;
        public float groundY;
        public float ceilingY;
        public List<Item> items;
        public string info;
    }

    [MenuItem(Menu)]
    public static void Abrir()
    {
        var w = GetWindow<SausageRunCorrecao26_CantoEsquerdoSala>(true, "Correcao 26 - Canto esquerdo da sala", true);
        w.minSize = new Vector2(680, 560);
        w.Detectar();
        w.Show();
    }

    void OnEnable() { SceneView.duringSceneGui += DesenharPrevia; }
    void OnDisable() { SceneView.duringSceneGui -= DesenharPrevia; }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(8);
        EditorGUILayout.LabelField("CORRECAO 26  |  Reformular canto esquerdo da sala", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Esta ferramenta substitui apenas a area do lado esquerdo da sala por uma composicao natural de sala de estar, " +
            "com sofa em L, poltrona, planta, mesa, estante baixa, estante alta, obstaculos baixos, prateleiras e rampa curta para escalada.\n\n" +
            "O canto de tras/direito da sala NAO e alterado.", MessageType.Info);
        GUILayout.Space(6);

        if (GUILayout.Button("DETECTAR OBJETOS DA CENA", GUILayout.Height(28))) Detectar();
        piso = (Renderer)EditorGUILayout.ObjectField("Piso real da sala", piso, typeof(Renderer), true);
        teto = (Renderer)EditorGUILayout.ObjectField("Teto da sala (opcional, recomendado)", teto, typeof(Renderer), true);
        GUILayout.Space(4);
        desativarBaguncaAntiga = EditorGUILayout.ToggleLeft("Desativar objetos baguncados/temporarios da regiao esquerda", desativarBaguncaAntiga);
        registrarEscalaveis = EditorGUILayout.ToggleLeft("Registrar novas pecas escalaveis no ScoobyEscalada, se existir", registrarEscalaveis);
        mostrarPrevia = EditorGUILayout.ToggleLeft("Mostrar contornos de pre-visualizacao na Scene View", mostrarPrevia);
        GUILayout.Space(8);

        bool ok = CalcularLayout(out Layout layout, out string erro);
        previa.Clear();
        if (ok)
        {
            foreach (var it in layout.items) previa.Add(it.bounds);
            estado = "VALIDADO. " + layout.info;
        }
        else estado = erro;

        EditorGUILayout.HelpBox(estado, ok ? MessageType.Info : MessageType.Warning);

        if (ok)
        {
            EditorGUILayout.LabelField("Regiao alvo", "X: " + layout.region.min.x.ToString("F2") + " .. " + layout.region.max.x.ToString("F2") +
                " | Z: " + layout.region.min.z.ToString("F2") + " .. " + layout.region.max.z.ToString("F2"));
        }

        GUI.enabled = ok && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("APLICAR CORRECAO 26 COM BACKUP", GUILayout.Height(42)))
        {
            Aplicar(layout);
        }
        GUI.enabled = true;

        GUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Dica: esta correcao foi feita para o lado esquerdo da sala. Se seu projeto tiver a sala espelhada, cancele e avise para eu gerar uma versao invertida.\n\n" +
            "O grupo criado chama-se '" + Group + "'. Para reverter visualmente, basta desativar esse grupo e reativar os objetos antigos se desejar.",
            MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    void Detectar()
    {
        Scene scene = SceneManager.GetActiveScene();
        var all = GetRenderers(scene).Where(r => r != null && r.gameObject.activeInHierarchy).ToList();
        piso = FindByName(all, new[] { "Chao_Sala", "Piso_Sala" });
        teto = FindByName(all, new[] { "Teto_Completo_Sala" });
        estado = "Detectado: piso=" + NameOf(piso) + ", teto=" + NameOf(teto) + ".";
        Repaint();
    }

    static string NameOf(Renderer r) { return r == null ? "nao encontrado" : r.name; }

    static Renderer FindByName(List<Renderer> all, string[] names)
    {
        foreach (string name in names)
        {
            var r = all.FirstOrDefault(x => x != null && x.name.Equals(name, StringComparison.OrdinalIgnoreCase));
            if (r != null) return r;
        }
        return null;
    }

    static List<Renderer> GetRenderers(Scene scene)
    {
        var list = new List<Renderer>();
        if (!scene.IsValid()) return list;
        foreach (var root in scene.GetRootGameObjects())
            list.AddRange(root.GetComponentsInChildren<Renderer>(true));
        return list;
    }

    bool CalcularLayout(out Layout layout, out string erro)
    {
        layout = new Layout();
        erro = string.Empty;
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            erro = "Saia do Play Mode antes de aplicar a correção.";
            return false;
        }
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            erro = "Abra e salve a cena Sala antes de continuar.";
            return false;
        }
        if (piso == null)
        {
            erro = "Selecione o piso real da sala (Chao_Sala ou Piso_Sala).";
            return false;
        }
        if (!piso.name.Equals("Chao_Sala", StringComparison.OrdinalIgnoreCase) && !piso.name.Equals("Piso_Sala", StringComparison.OrdinalIgnoreCase))
        {
            erro = "O piso selecionado não é Chao_Sala/Piso_Sala.";
            return false;
        }

        Bounds room = piso.bounds;
        if (room.size.x < 6f || room.size.z < 6f)
        {
            erro = "O objeto selecionado como piso parece pequeno demais para a sala.";
            return false;
        }
        float ground = room.max.y;
        float ceiling = teto != null ? teto.bounds.min.y : ground + 3.2f;
        if (ceiling - ground < 2.4f)
        {
            erro = "A altura livre entre piso e teto parece insuficiente. Selecione Teto_Completo_Sala corretamente.";
            return false;
        }

        // Regiao do lado esquerdo da sala: ocupa cerca de 56% da largura total.
        // Mantemos toda a profundidade util, deixando margens para nao encostar em paredes.
        float leftX = room.min.x + 0.20f;
        float rightX = room.min.x + room.size.x * 0.56f;
        float frontZ = room.min.z + 0.28f;
        float backZ = room.max.z - 0.28f;
        if (rightX - leftX < 3.8f)
        {
            erro = "A faixa esquerda da sala ficou estreita demais para montar a composição.";
            return false;
        }
        Bounds region = new Bounds();
        region.SetMinMax(new Vector3(leftX, ground, frontZ), new Vector3(rightX, ceiling, backZ));

        // Posicoes base.
        float l = region.min.x;
        float r = region.max.x;
        float f = region.min.z;
        float b = region.max.z;

        Color verde = new Color(.27f, .49f, .35f);
        Color branco = new Color(.90f, .89f, .85f);
        Color madeira = new Color(.67f, .52f, .37f);
        Color escuro = new Color(.28f, .22f, .20f);
        Color bege = new Color(.78f, .67f, .54f);
        Color azul = new Color(.28f, .44f, .70f);
        Color verdeSofa = new Color(.22f, .42f, .33f);
        Color tapete = new Color(.48f, .39f, .60f);

        var items = new List<Item>();

        // Tapete principal da area de estar.
        items.Add(Make("Tapete_CantoEsquerdo", new Vector3(l + 1.75f, ground + 0.01f, f + 2.10f), new Vector3(3.70f, 0.02f, 2.40f), tapete, false));

        // Sofa em L, natural e encostado no canto esquerdo/traseiro.
        AddSectionalSofa(items, new Vector3(l + 0.22f, ground, b - 0.28f), verdeSofa, escuro);

        // Poltrona azul no frente-esquerda.
        AddArmchair(items, new Vector3(l + 0.80f, ground, f + 0.95f), azul, escuro);

        // Mesa de centro.
        AddCoffeeTable(items, new Vector3(l + 2.10f, ground, f + 2.00f), madeira, escuro);

        // Mesa lateral pequena.
        AddSideTable(items, new Vector3(l + 1.58f, ground, f + 1.05f), madeira, escuro);

        // Abajur de piso.
        AddFloorLamp(items, new Vector3(l + 2.95f, ground, f + 1.35f), branco, bege);

        // Planta em vaso branco.
        AddPlant(items, new Vector3(l + 0.32f, ground, f + 1.75f), branco, verde, escuro);

        // Livreiro baixo / aparador na parte frontal-esquerda.
        AddLowBookcase(items, new Vector3(l + 3.05f, ground, f + 0.88f), madeira, escuro, bege);

        // Blocos / pufes de escalada, bem organizados.
        items.Add(Make("Pufe_Azul_A", new Vector3(l + 3.10f, ground + 0.24f, f + 2.05f), new Vector3(0.62f, 0.48f, 0.60f), azul, true, true));
        items.Add(Make("Pufe_Bege_B", new Vector3(l + 3.92f, ground + 0.28f, f + 2.35f), new Vector3(0.60f, 0.56f, 0.58f), bege, true, true));
        items.Add(Make("Bloco_Baixo_C", new Vector3(l + 3.62f, ground + 0.42f, f + 1.55f), new Vector3(0.70f, 0.84f, 0.64f), madeira, true, true));

        // Estante alta no meio-esquerda, sem entrar no canto direito da sala.
        AddTallBookcase(items, new Vector3(r - 0.78f, ground, f + 2.55f), 0.92f, 2.05f, 0.46f, madeira, escuro, bege);

        // Banco/apoio para facilitar a subida.
        AddBench(items, new Vector3(r - 1.75f, ground, f + 2.68f), madeira, escuro);

        // Prateleiras e rampa curta acima da estante alta.
        AddWallShelf(items, new Vector3(r - 1.86f, ground + 1.22f, f + 3.10f), new Vector3(1.02f, 0.10f, 0.34f), bege, "Prateleira_Esquerda_1");
        AddWallShelf(items, new Vector3(r - 0.82f, ground + 1.65f, f + 3.58f), new Vector3(0.95f, 0.10f, 0.34f), bege, "Prateleira_Esquerda_2");
        Item rampa = Make("Rampa_Curta_Esquerda", new Vector3(r - 0.30f, ground + 1.86f, f + 3.30f), new Vector3(1.18f, 0.08f, 0.28f), new Color(.77f, .69f, .43f), true, true);
        rampa.rot = Quaternion.Euler(-18f, 0f, 0f);
        items.Add(rampa);

        // Quadro discreto atras do sofa.
        items.Add(Make("Quadro_Creme_Esq", new Vector3(l + 2.15f, ground + 1.62f, b - 0.05f), new Vector3(1.10f, 0.72f, 0.04f), branco, false));

        // Validacao geral.
        foreach (var it in items)
        {
            if (!InsideRoom(it.bounds, room, ground, ceiling))
            {
                erro = "A peça '" + it.nome + "' ultrapassaria os limites da sala. Nada será criado.";
                return false;
            }
            if (!region.Intersects(new Bounds(it.bounds.center, it.bounds.size + new Vector3(0.05f, 0.05f, 0.05f))) && !it.nome.StartsWith("Quadro_"))
            {
                erro = "A peça '" + it.nome + "' saiu da região esquerda definida.";
                return false;
            }
        }

        layout.room = room;
        layout.region = region;
        layout.groundY = ground;
        layout.ceilingY = ceiling;
        layout.items = items;
        layout.info = items.Count + " peças serão criadas apenas no lado esquerdo, preservando o canto traseiro/direito.";
        return true;
    }

    static Item Make(string nome, Vector3 centro, Vector3 tamanho, Color cor, bool collider, bool escalavel = false, bool esfera = false)
    {
        return new Item(nome, centro, tamanho, cor, collider, escalavel, esfera);
    }

    static void AddSectionalSofa(List<Item> items, Vector3 corner, Color tecido, Color detalhe)
    {
        float x = corner.x;
        float z = corner.z;
        float y = corner.y;

        // Assentos.
        items.Add(Make("SofaL_Assento_Frente", new Vector3(x + 1.20f, y + 0.23f, z - 0.48f), new Vector3(2.25f, 0.46f, 0.92f), tecido, true, true));
        items.Add(Make("SofaL_Assento_Lado", new Vector3(x + 0.48f, y + 0.23f, z - 1.28f), new Vector3(0.92f, 0.46f, 1.82f), tecido, true, true));
        // Encostos.
        items.Add(Make("SofaL_Encosto_Frente", new Vector3(x + 1.20f, y + 0.70f, z - 0.12f), new Vector3(2.28f, 0.52f, 0.18f), tecido, true, true));
        items.Add(Make("SofaL_Encosto_Lado", new Vector3(x + 0.12f, y + 0.70f, z - 1.28f), new Vector3(0.18f, 0.52f, 1.84f), tecido, true, true));
        // Braços.
        items.Add(Make("SofaL_Braco_A", new Vector3(x + 2.28f, y + 0.52f, z - 0.48f), new Vector3(0.20f, 0.64f, 0.92f), tecido, true, true));
        items.Add(Make("SofaL_Braco_B", new Vector3(x + 0.48f, y + 0.52f, z - 2.05f), new Vector3(0.92f, 0.64f, 0.20f), tecido, true, true));
        // Base visivel escura.
        items.Add(Make("SofaL_Base_DetalheA", new Vector3(x + 1.20f, y + 0.06f, z - 0.48f), new Vector3(2.28f, 0.12f, 0.88f), detalhe, false));
        items.Add(Make("SofaL_Base_DetalheB", new Vector3(x + 0.48f, y + 0.06f, z - 1.28f), new Vector3(0.88f, 0.12f, 1.78f), detalhe, false));
    }

    static void AddArmchair(List<Item> items, Vector3 pos, Color tecido, Color detalhe)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("Poltrona_Assento", new Vector3(x, y + 0.20f, z), new Vector3(0.95f, 0.40f, 0.85f), tecido, true, true));
        items.Add(Make("Poltrona_Encosto", new Vector3(x, y + 0.64f, z + 0.32f), new Vector3(0.95f, 0.48f, 0.16f), tecido, true, true));
        items.Add(Make("Poltrona_Braco_E", new Vector3(x - 0.38f, y + 0.46f, z), new Vector3(0.18f, 0.50f, 0.82f), tecido, true, true));
        items.Add(Make("Poltrona_Braco_D", new Vector3(x + 0.38f, y + 0.46f, z), new Vector3(0.18f, 0.50f, 0.82f), tecido, true, true));
        items.Add(Make("Poltrona_Pe_E", new Vector3(x - 0.24f, y + 0.04f, z - 0.24f), new Vector3(0.07f, 0.08f, 0.07f), detalhe, false));
        items.Add(Make("Poltrona_Pe_D", new Vector3(x + 0.24f, y + 0.04f, z - 0.24f), new Vector3(0.07f, 0.08f, 0.07f), detalhe, false));
    }

    static void AddCoffeeTable(List<Item> items, Vector3 pos, Color madeira, Color detalhe)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("MesaCentro_Tampo", new Vector3(x, y + 0.40f, z), new Vector3(1.10f, 0.10f, 0.62f), madeira, true, true));
        items.Add(Make("MesaCentro_Pe1", new Vector3(x - 0.44f, y + 0.20f, z - 0.22f), new Vector3(0.08f, 0.40f, 0.08f), detalhe, false));
        items.Add(Make("MesaCentro_Pe2", new Vector3(x + 0.44f, y + 0.20f, z - 0.22f), new Vector3(0.08f, 0.40f, 0.08f), detalhe, false));
        items.Add(Make("MesaCentro_Pe3", new Vector3(x - 0.44f, y + 0.20f, z + 0.22f), new Vector3(0.08f, 0.40f, 0.08f), detalhe, false));
        items.Add(Make("MesaCentro_Pe4", new Vector3(x + 0.44f, y + 0.20f, z + 0.22f), new Vector3(0.08f, 0.40f, 0.08f), detalhe, false));
    }

    static void AddSideTable(List<Item> items, Vector3 pos, Color madeira, Color detalhe)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("MesaLateral_Tampo", new Vector3(x, y + 0.36f, z), new Vector3(0.56f, 0.08f, 0.46f), madeira, true, true));
        items.Add(Make("MesaLateral_PeA", new Vector3(x - 0.18f, y + 0.18f, z), new Vector3(0.07f, 0.36f, 0.07f), detalhe, false));
        items.Add(Make("MesaLateral_PeB", new Vector3(x + 0.18f, y + 0.18f, z), new Vector3(0.07f, 0.36f, 0.07f), detalhe, false));
    }

    static void AddFloorLamp(List<Item> items, Vector3 pos, Color cupula, Color baseColor)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("AbajurPiso_Base", new Vector3(x, y + 0.05f, z), new Vector3(0.26f, 0.10f, 0.26f), baseColor, false));
        items.Add(Make("AbajurPiso_Haste", new Vector3(x, y + 0.78f, z), new Vector3(0.06f, 1.42f, 0.06f), baseColor, false));
        items.Add(Make("AbajurPiso_Cupula", new Vector3(x, y + 1.58f, z), new Vector3(0.42f, 0.28f, 0.42f), cupula, false));
    }

    static void AddPlant(List<Item> items, Vector3 pos, Color vaso, Color folhas, Color tronco)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("Planta26_Vaso", new Vector3(x, y + 0.18f, z), new Vector3(0.34f, 0.36f, 0.34f), vaso, true, true));
        items.Add(Make("Planta26_Tronco", new Vector3(x, y + 0.58f, z), new Vector3(0.10f, 0.42f, 0.10f), tronco, false));
        items.Add(Make("Planta26_Folhagem", new Vector3(x, y + 1.00f, z), new Vector3(0.62f, 0.68f, 0.62f), folhas, false));
    }

    static void AddLowBookcase(List<Item> items, Vector3 pos, Color madeira, Color detalhe, Color livroColor)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("LivreiroBaixo_Corpo", new Vector3(x, y + 0.44f, z), new Vector3(1.02f, 0.88f, 0.34f), madeira, true, true));
        items.Add(Make("LivreiroBaixo_Tampo", new Vector3(x, y + 0.90f, z), new Vector3(1.06f, 0.08f, 0.36f), detalhe, true, true));
        items.Add(Make("LivreiroBaixo_PrateleiraMeio", new Vector3(x, y + 0.48f, z), new Vector3(0.94f, 0.06f, 0.30f), detalhe, false));
        items.Add(Make("LivreiroBaixo_LivroA", new Vector3(x - 0.26f, y + 0.25f, z), new Vector3(0.12f, 0.34f, 0.22f), livroColor, false));
        items.Add(Make("LivreiroBaixo_LivroB", new Vector3(x - 0.08f, y + 0.25f, z), new Vector3(0.12f, 0.34f, 0.22f), new Color(.40f, .44f, .56f), false));
        items.Add(Make("LivreiroBaixo_LivroC", new Vector3(x + 0.10f, y + 0.25f, z), new Vector3(0.12f, 0.34f, 0.22f), new Color(.50f, .35f, .25f), false));
        items.Add(Make("LivreiroBaixo_LivroD", new Vector3(x + 0.28f, y + 0.25f, z), new Vector3(0.12f, 0.34f, 0.22f), new Color(.35f, .55f, .62f), false));
    }

    static void AddTallBookcase(List<Item> items, Vector3 pos, float width, float height, float depth, Color madeira, Color detalhe, Color livroColor)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("EstanteAlta_Corpo", new Vector3(x, y + height * 0.5f, z), new Vector3(width, height, depth), madeira, true, true));
        items.Add(Make("EstanteAlta_Tampo", new Vector3(x, y + height + 0.05f, z), new Vector3(width + 0.06f, 0.10f, depth + 0.02f), detalhe, true, true));
        items.Add(Make("EstanteAlta_Pr1", new Vector3(x, y + 0.55f, z), new Vector3(width - 0.10f, 0.06f, depth - 0.04f), detalhe, false));
        items.Add(Make("EstanteAlta_Pr2", new Vector3(x, y + 1.05f, z), new Vector3(width - 0.10f, 0.06f, depth - 0.04f), detalhe, false));
        items.Add(Make("EstanteAlta_Pr3", new Vector3(x, y + 1.55f, z), new Vector3(width - 0.10f, 0.06f, depth - 0.04f), detalhe, false));
        items.Add(Make("EstanteAlta_LivroA", new Vector3(x - 0.18f, y + 0.29f, z), new Vector3(0.12f, 0.42f, 0.18f), livroColor, false));
        items.Add(Make("EstanteAlta_LivroB", new Vector3(x, y + 0.29f, z), new Vector3(0.12f, 0.42f, 0.18f), new Color(.38f, .43f, .55f), false));
        items.Add(Make("EstanteAlta_LivroC", new Vector3(x + 0.18f, y + 0.29f, z), new Vector3(0.12f, 0.42f, 0.18f), new Color(.70f, .50f, .30f), false));
    }

    static void AddBench(List<Item> items, Vector3 pos, Color madeira, Color detalhe)
    {
        float x = pos.x; float y = pos.y; float z = pos.z;
        items.Add(Make("BancoEscalada_Tampo", new Vector3(x, y + 0.34f, z), new Vector3(1.10f, 0.08f, 0.34f), madeira, true, true));
        items.Add(Make("BancoEscalada_Pe1", new Vector3(x - 0.44f, y + 0.17f, z), new Vector3(0.08f, 0.34f, 0.08f), detalhe, false));
        items.Add(Make("BancoEscalada_Pe2", new Vector3(x + 0.44f, y + 0.17f, z), new Vector3(0.08f, 0.34f, 0.08f), detalhe, false));
    }

    static void AddWallShelf(List<Item> items, Vector3 pos, Vector3 size, Color cor, string nome)
    {
        items.Add(Make(nome, pos, size, cor, true, true));
        items.Add(Make(nome + "_SuporteA", pos + new Vector3(-size.x * 0.24f, -0.12f, 0.06f), new Vector3(0.08f, 0.24f, 0.08f), cor, false));
        items.Add(Make(nome + "_SuporteB", pos + new Vector3(size.x * 0.24f, -0.12f, 0.06f), new Vector3(0.08f, 0.24f, 0.08f), cor, false));
    }

    static bool InsideRoom(Bounds b, Bounds room, float ground, float ceiling)
    {
        return b.min.x >= room.min.x + 0.05f && b.max.x <= room.max.x - 0.05f &&
               b.min.z >= room.min.z + 0.05f && b.max.z <= room.max.z - 0.05f &&
               b.min.y >= ground - 0.05f && b.max.y <= ceiling - 0.05f;
    }

    void DesenharPrevia(SceneView view)
    {
        if (!mostrarPrevia || previa.Count == 0) return;
        Handles.color = new Color(0.2f, 0.9f, 0.55f, 0.85f);
        foreach (var b in previa) Handles.DrawWireCube(b.center, b.size);
    }

    void Aplicar(Layout layout)
    {
        if (!EditorUtility.DisplayDialog(
            "Correcao 26",
            "Aplicar a reformulacao completa do canto esquerdo da sala?\n\n" +
            "- Apenas a regiao esquerda sera alterada\n" +
            "- O canto de tras/direito sera preservado\n" +
            "- Um backup da cena sera salvo antes",
            "Criar backup e aplicar", "Cancelar"))
            return;

        Scene scene = SceneManager.GetActiveScene();
        const string scenesFolder = "Assets/_SausageRun3D/Scenes";
        if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D")) AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
        if (!AssetDatabase.IsValidFolder(scenesFolder)) AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Scenes");
        string backupPath = AssetDatabase.GenerateUniqueAssetPath(scenesFolder + "/Sala_BACKUP_Antes26.unity");
        if (!EditorSceneManager.SaveScene(scene, backupPath, true))
        {
            EditorUtility.DisplayDialog("Correcao 26", "Nao foi possivel criar o backup da cena. Nenhuma alteracao foi feita.", "OK");
            return;
        }

        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 26 - Reformular canto esquerdo");
        try
        {
            Transform antigo = FindTransform(scene, Group);
            if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);

            if (desativarBaguncaAntiga)
                DesativarObjetosNaRegiao(scene, layout.region);

            GameObject root = new GameObject(Group);
            Undo.RegisterCreatedObjectUndo(root, "Criar " + Group);

            Transform anchor = FindTransform(scene, "SausageRun_Prototipo");
            if (anchor != null)
            {
                root.transform.SetParent(anchor, true);
                root.transform.position = Vector3.zero;
                root.transform.rotation = Quaternion.identity;
                Vector3 parentScale = root.transform.parent.lossyScale;
                root.transform.localScale = new Vector3(SafeDiv(1f, parentScale.x), SafeDiv(1f, parentScale.y), SafeDiv(1f, parentScale.z));
            }

            var created = new Dictionary<string, GameObject>();
            foreach (var item in layout.items)
            {
                GameObject go = CreatePiece(root.transform, item);
                created[item.nome] = go;
                if (registrarEscalaveis && item.escalavel)
                    RegisterClimbable(go.GetComponent<Collider>(), scene);
            }

            // Integracao opcional com o sistema de pendurar.
            ConfigureHangable(created, "Prateleira_Esquerda_1");
            ConfigureHangable(created, "Prateleira_Esquerda_2");
            ConnectShelves(created, "Prateleira_Esquerda_1", "Prateleira_Esquerda_2");

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);
            EditorUtility.DisplayDialog(
                "Correcao 26 aplicada",
                "O canto esquerdo da sala foi reformulado com sucesso.\n\n" +
                "Backup salvo em:\n" + backupPath + "\n\n" +
                "Grupo criado: " + Group + "\n" +
                "O canto traseiro/direito da sala foi preservado.",
                "OK");
            Close();
        }
        catch (Exception ex)
        {
            Debug.LogError("Falha na Correcao 26: " + ex);
            Undo.RevertAllDownToGroup(undo);
            EditorUtility.DisplayDialog("Correcao 26", "Falha ao aplicar. As alteracoes foram desfeitas. Consulte o Console.\n\nBackup: " + backupPath, "OK");
        }
    }

    static void DesativarObjetosNaRegiao(Scene scene, Bounds region)
    {
        var renderers = GetRenderers(scene);
        HashSet<GameObject> disabledRoots = new HashSet<GameObject>();
        foreach (var r in renderers)
        {
            if (r == null || !r.gameObject.activeInHierarchy) continue;
            if (!region.Intersects(r.bounds)) continue;
            if (ShouldKeep(r)) continue;

            GameObject target = TopRelevantObject(r.transform).gameObject;
            if (target == null || disabledRoots.Contains(target)) continue;
            disabledRoots.Add(target);
            Undo.RecordObject(target, "Desativar objeto antigo da regiao esquerda");
            target.SetActive(false);
            EditorUtility.SetDirty(target);
        }
    }

    static Transform TopRelevantObject(Transform t)
    {
        Transform current = t;
        while (current.parent != null && current.parent.parent != null)
        {
            string p = current.parent.name.ToLowerInvariant();
            if (p.Contains("sofa") || p.Contains("poltrona") || p.Contains("escrivaninha") || p.Contains("mesa") ||
                p.Contains("correcao") || p.Contains("plataforma") || p.Contains("estante") || p.Contains("bloco") || p.Contains("26_"))
                current = current.parent;
            else break;
        }
        return current;
    }

    static bool ShouldKeep(Renderer r)
    {
        string name = r.name.ToLowerInvariant();
        string path = HierarchyPath(r.transform).ToLowerInvariant();
        if (name.Contains("chao") || name.Contains("piso") || name.Contains("teto") || name.Contains("parede") || name.Contains("wall") || name.Contains("ceiling"))
            return true;
        if (name.Contains("porta") || name.Contains("door") || name.Contains("janela") || name.Contains("window"))
            return true;
        if (path.Contains("26_cantoesquerdosala"))
            return true;
        // Preservar explicitamente o percurso do canto direito.
        if (path.Contains("vitrine_direita") || path.Contains("armario") || path.Contains("biscoito") || path.Contains("rampa") || path.Contains("prateleira") || path.Contains("tv_tela_24"))
            return true;
        return false;
    }

    static string HierarchyPath(Transform t)
    {
        string p = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            p = t.name + "/" + p;
        }
        return p;
    }

    static Transform FindTransform(Scene scene, string name)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Equals(name, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    static float SafeDiv(float a, float b) { return Mathf.Abs(b) < 0.0001f ? 1f : a / b; }

    static GameObject CreatePiece(Transform parent, Item item)
    {
        GameObject go = GameObject.CreatePrimitive(item.esfera ? PrimitiveType.Sphere : PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar " + item.nome);
        go.name = item.nome;
        go.transform.SetParent(parent, true);
        go.transform.position = item.centro;
        go.transform.rotation = item.rot;
        Vector3 ps = parent.lossyScale;
        go.transform.localScale = new Vector3(SafeDiv(item.tamanho.x, ps.x), SafeDiv(item.tamanho.y, ps.y), SafeDiv(item.tamanho.z, ps.z));
        var renderer = go.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = MaterialForColor(item.cor);
        var col = go.GetComponent<Collider>();
        if (col != null) col.enabled = item.collider;
        return go;
    }

    static Material MaterialForColor(Color color)
    {
        if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D")) AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
        if (!AssetDatabase.IsValidFolder(MaterialFolder)) AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        string hex = ColorUtility.ToHtmlStringRGB(color);
        string path = MaterialFolder + "/Cor26_" + hex + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("Nenhum shader Lit/Standard foi encontrado.");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void RegisterClimbable(Collider col, Scene scene)
    {
        if (col == null) return;
        foreach (var root in scene.GetRootGameObjects())
        {
            foreach (var mb in root.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "ScoobyEscalada") continue;
                SerializedObject so = new SerializedObject(mb);
                SerializedProperty list = so.FindProperty("objetosEscalaveisExtras");
                if (list == null || !list.isArray) return;
                bool exists = false;
                for (int i = 0; i < list.arraySize; i++)
                    if (list.GetArrayElementAtIndex(i).objectReferenceValue == col) { exists = true; break; }
                if (exists) return;
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = col;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(mb);
                return;
            }
        }
    }

    static Type FindComponentType(string typeName)
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .Select(a =>
            {
                try { return a.GetTypes().FirstOrDefault(t => t.Name == typeName && typeof(Component).IsAssignableFrom(t)); }
                catch { return null; }
            })
            .FirstOrDefault(t => t != null);
    }

    static void ConfigureHangable(Dictionary<string, GameObject> created, string name)
    {
        if (!created.ContainsKey(name)) return;
        Type t = FindComponentType("BordaPenduravel");
        if (t == null) return;
        var obj = created[name];
        Component comp = obj.GetComponent(t);
        if (comp == null) comp = Undo.AddComponent(obj, t);
        SerializedObject so = new SerializedObject(comp);
        SerializedProperty p = so.FindProperty("permiteSubir"); if (p != null) p.boolValue = true;
        p = so.FindProperty("alturaMinimaOrigem"); if (p != null) p.floatValue = 0.75f;
        p = so.FindProperty("distanciaMaxima"); if (p != null) p.floatValue = 0.90f;
        so.ApplyModifiedProperties();
    }

    static void ConnectShelves(Dictionary<string, GameObject> created, string a, string b)
    {
        if (!created.ContainsKey(a) || !created.ContainsKey(b)) return;
        Type borderType = FindComponentType("BordaPenduravel");
        Type linkType = FindComponentType("ConexaoPendurada");
        if (borderType == null || linkType == null) return;

        Component ba = created[a].GetComponent(borderType);
        Component bb = created[b].GetComponent(borderType);
        if (ba == null || bb == null) return;

        Component la = created[a].GetComponent(linkType);
        Component lb = created[b].GetComponent(linkType);
        if (la == null) la = Undo.AddComponent(created[a], linkType);
        if (lb == null) lb = Undo.AddComponent(created[b], linkType);
        ConfigureLink(la, bb);
        ConfigureLink(lb, ba);
    }

    static void ConfigureLink(Component connection, Component other)
    {
        SerializedObject so = new SerializedObject(connection);
        SerializedProperty p = so.FindProperty("proximaEsquerda"); if (p != null) p.objectReferenceValue = other;
        p = so.FindProperty("proximaDireita"); if (p != null) p.objectReferenceValue = other;
        p = so.FindProperty("alcanceMaximo"); if (p != null) p.floatValue = 1.50f;
        p = so.FindProperty("diferencaMaximaDeAltura"); if (p != null) p.floatValue = 0.45f;
        so.ApplyModifiedProperties();
    }
}
#endif
