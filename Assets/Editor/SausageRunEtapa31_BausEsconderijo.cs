#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>Etapa 31 - instala tres baus com tampa, em lugares seguros no piso da sala.</summary>
public sealed class SausageRunEtapa31_BausEsconderijo : EditorWindow
{
    private const string Menu = "Sausage Run/31 - Baus de tesouro para esconder da Maria";
    private const string Grupo = "31_BausDeEsconderijo";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";

    private Renderer piso;
    private Renderer teto;
    private Transform scooby;
    private MariaAI maria;
    private int quantidade = 3;
    private bool mostrarPrevia = true;
    private readonly List<Vector3> posicoes = new List<Vector3>();
    private string diagnostico = "Clique em Detectar referencias para iniciar.";
    private bool posicoesValidas;
    private Vector2 scroll;

    [MenuItem(Menu)]
    public static void Abrir()
    {
        var janela = GetWindow<SausageRunEtapa31_BausEsconderijo>(true, "Etapa 31 - Baus esconderijo", true);
        janela.minSize = new Vector2(650, 480);
        janela.Detectar();
        janela.Show();
    }

    private void OnEnable() { SceneView.duringSceneGui += DesenharPrevia; }
    private void OnDisable() { SceneView.duringSceneGui -= DesenharPrevia; }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(6);
        EditorGUILayout.LabelField("ETAPA 31 - BAUS DE TESOURO / ESCONDERIJO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Cria baus de madeira com fechadura dourada, tampa animada e interior oco. " +
            "Scooby abre com F, pula dentro com Espaco e fecha com F para se esconder da Maria.\n" +
            "A Maria investiga o ultimo local conhecido e depois volta a patrulhar.\n\n" +
            "O instalador NAO apaga nenhum movel, janela, biscoito nem percurso.", MessageType.Info);
        if (GUILayout.Button("DETECTAR REFERENCIAS DA CENA", GUILayout.Height(28))) Detectar();
        GUILayout.Space(6);
        EditorGUI.BeginChangeCheck();
        piso = (Renderer)EditorGUILayout.ObjectField("Chao_Sala (obrigatorio)", piso, typeof(Renderer), true);
        teto = (Renderer)EditorGUILayout.ObjectField("Teto_Completo_Sala (opcional)", teto, typeof(Renderer), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        maria = (MariaAI)EditorGUILayout.ObjectField("MariaAI", maria, typeof(MariaAI), true);
        quantidade = EditorGUILayout.IntSlider("Quantidade de baus", quantidade, 2, 3);
        mostrarPrevia = EditorGUILayout.ToggleLeft("Pre-visualizar posicoes na Scene View", mostrarPrevia);
        if (EditorGUI.EndChangeCheck()) Recalcular();

        EditorGUILayout.HelpBox(diagnostico, posicoesValidas ? MessageType.Info : MessageType.Warning);
        if (posicoesValidas)
        {
            for (int i = 0; i < posicoes.Count; i++)
            {
                Vector3 p = posicoes[i];
                EditorGUILayout.LabelField("Bau " + (i + 1).ToString("00"),
                    "X " + p.x.ToString("F2") + "  Y " + p.y.ToString("F2") + "  Z " + p.z.ToString("F2"));
            }
        }
        GUI.enabled = posicoesValidas && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("CRIAR BACKUP E INSTALAR BAUS", GUILayout.Height(42))) Aplicar();
        GUI.enabled = true;
        GUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Se nao encontrar espaco livre, o instalador NAO fara modificacoes. " +
            "Voce pode escolher 2 baus, mover moveis manualmente, ou posicionar os baus depois de instalados.\n\n" +
            "Apos instalar, confirme que o Scooby pode entrar e que a Maria volta a patrulhar.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private void Detectar()
    {
        var scene = SceneManager.GetActiveScene();
        var renderers = TodosRenderers(scene).Where(r => r != null && r.gameObject.activeInHierarchy).ToList();
        piso = renderers.FirstOrDefault(r => r.name.Equals("Chao_Sala", StringComparison.OrdinalIgnoreCase));
        teto = renderers.FirstOrDefault(r => r.name.Equals("Teto_Completo_Sala", StringComparison.OrdinalIgnoreCase));
        var s = GameObject.Find("Scooby");
        scooby = s != null ? s.transform : null;
        maria = FindFirstObjectByType<MariaAI>();
        Recalcular();
        Repaint();
    }

    private void Recalcular()
    {
        posicoesValidas = CalcularPosicoes(out string erro);
        diagnostico = posicoesValidas
            ? "LOCALIZACOES VALIDAS: " + posicoes.Count + " baus. Nenhuma estrutura existente sera modificada."
            : erro;
        SceneView.RepaintAll();
    }

    private static List<Renderer> TodosRenderers(Scene scene)
    {
        var resultado = new List<Renderer>();
        if (!scene.IsValid()) return resultado;
        foreach (GameObject g in scene.GetRootGameObjects())
            resultado.AddRange(g.GetComponentsInChildren<Renderer>(true));
        return resultado;
    }

    private bool CalcularPosicoes(out string erro)
    {
        posicoes.Clear();
        erro = "";
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        { erro = "Abra e salve a cena Sala antes de instalar."; return false; }
        if (piso == null || !piso.name.Equals("Chao_Sala", StringComparison.OrdinalIgnoreCase))
        { erro = "Selecione o piso real Chao_Sala (nunca o teto)."; return false; }
        if (scooby == null || maria == null)
        { erro = "Nao encontrei Scooby e/ou MariaAI. Selecione os objetos corretos."; return false; }
        Bounds room = piso.bounds;
        if (room.size.x < 6f || room.size.z < 6f)
        { erro = "O piso escolhido e pequeno demais para ser a sala."; return false; }
        float ground = room.max.y;
        float ceiling = teto != null ? teto.bounds.min.y : ground + 3.2f;
        if (ceiling - ground < 1.8f)
        { erro = "Altura insuficiente. Verifique o teto e o piso selecionados."; return false; }

        var ocupantes = TodosRenderers(scene).Where(r => r != null && r.gameObject.activeInHierarchy)
            .Where(r => !IgnorarRenderer(r, ground)).ToList();

        // Preferir areas perifericas, longe do caminho central e da janela da frente.
        Vector2[] alvos =
        {
            new Vector2(.15f, .74f), new Vector2(.84f, .76f), new Vector2(.48f, .76f),
            new Vector2(.18f, .38f), new Vector2(.82f, .41f), new Vector2(.50f, .53f)
        };

        foreach (Vector2 alvo in alvos)
        {
            if (posicoes.Count == quantidade) break;
            Vector3 desejado = new Vector3(Mathf.Lerp(room.min.x, room.max.x, alvo.x), ground,
                Mathf.Lerp(room.min.z, room.max.z, alvo.y));
            Vector3 melhor = Vector3.zero;
            float melhorNota = float.PositiveInfinity;
            bool achou = false;

            for (int xi = 0; xi <= 17; xi++)
            {
                for (int zi = 0; zi <= 17; zi++)
                {
                    float fx = .10f + .80f * xi / 17f;
                    float fz = .16f + .68f * zi / 17f;
                    Vector3 p = new Vector3(Mathf.Lerp(room.min.x, room.max.x, fx), ground,
                        Mathf.Lerp(room.min.z, room.max.z, fz));
                    if (!Livre(p, room, ground, ocupantes, posicoes)) continue;
                    float nota = (p - desejado).sqrMagnitude;
                    if (nota < melhorNota) { melhorNota = nota; melhor = p; achou = true; }
                }
            }
            if (achou) posicoes.Add(melhor);
        }
        if (posicoes.Count < quantidade)
        { erro = "So encontrei " + posicoes.Count + " locais livres para " + quantidade +
                 " baus. Diminua a quantidade ou libere espaco no piso da sala."; posicoes.Clear(); return false; }
        return true;
    }

    private static bool IgnorarRenderer(Renderer renderer, float ground)
    {
        string n = renderer.name.ToLowerInvariant();
        if (n.Contains("chao") || n.Contains("piso") || n.Contains("teto") || n.Contains("ceiling") ||
            n.Contains("parede") || n.Contains("muro") || n.Contains("wall") || n.Contains("window") || n.Contains("janela") ||
            n.Contains("porta") || n.Contains("corredor") || n.Contains("tapete") || n.Contains("carpete")) return true;
        if (renderer.transform.parent != null && RendererPertenceAoGrupo(renderer.transform, Grupo)) return true;
        if (renderer.bounds.min.y > ground + 1.5f || renderer.bounds.max.y < ground + .08f) return true;
        return false;
    }

    private static bool RendererPertenceAoGrupo(Transform t, string grupo)
    {
        while (t != null)
        {
            if (t.name == grupo) return true;
            t = t.parent;
        }
        return false;
    }

    private static bool Livre(Vector3 p, Bounds pisoBounds, float ground, List<Renderer> ocupantes, List<Vector3> escolhidos)
    {
        const float margem = .90f;
        if (p.x - margem < pisoBounds.min.x || p.x + margem > pisoBounds.max.x ||
            p.z - margem < pisoBounds.min.z || p.z + margem > pisoBounds.max.z) return false;

        // Reservar bau, tampa aberta e espaco frontal de interacao.
        Bounds volume = new Bounds(p + Vector3.up * .48f, new Vector3(1.90f, .96f, 1.80f));
        foreach (Renderer r in ocupantes)
        {
            if (r.bounds.Intersects(volume)) return false;
        }
        foreach (Vector3 escolhido in escolhidos)
        {
            Vector3 a = p; Vector3 b = escolhido; a.y = b.y = 0f;
            if (Vector3.Distance(a, b) < 3.0f) return false;
        }
        return true;
    }

    private void DesenharPrevia(SceneView view)
    {
        if (!mostrarPrevia || posicoes.Count == 0) return;
        for (int i = 0; i < posicoes.Count; i++)
        {
            Handles.color = new Color(.15f, .83f, .62f, .90f);
            Handles.DrawWireCube(posicoes[i] + Vector3.up * .43f, new Vector3(1.50f, .86f, 1.05f));
            Handles.Label(posicoes[i] + Vector3.up * 1.2f, "Bau de esconderijo " + (i + 1));
        }
    }

    private void Aplicar()
    {
        if (!CalcularPosicoes(out string erro))
        { EditorUtility.DisplayDialog("Etapa 31", erro, "OK"); return; }
        if (!EditorUtility.DisplayDialog("Etapa 31 - Baus de esconderijo",
            "Criar " + quantidade + " baus no piso Chao_Sala, sem alterar moveis existentes?\n" +
            "Os baus terao tampa animada e esconderijo contra Maria.\n\n" +
            "Uma copia da cena sera salva antes de instalar.", "Aplicar", "Cancelar")) return;

        Scene scene = SceneManager.GetActiveScene();
        GarantirPasta("Assets/_SausageRun3D");
        GarantirPasta("Assets/_SausageRun3D/Scenes");
        string backup = AssetDatabase.GenerateUniqueAssetPath("Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes31.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        { EditorUtility.DisplayDialog("Etapa 31", "Falha ao criar backup. Nada foi alterado.", "OK"); return; }

        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 31 - Baus esconderijo");
        try
        {
            Transform antigo = AcharTransform(scene, Grupo);
            if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);
            GameObject grupo = new GameObject(Grupo);
            Undo.RegisterCreatedObjectUndo(grupo, "Criar baus esconderijo");
            for (int i = 0; i < posicoes.Count; i++)
                CriarBau(grupo.transform, posicoes[i], piso.bounds.center, i + 1);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(grupoUndo);
            Selection.activeGameObject = grupo;
            EditorGUIUtility.PingObject(grupo);
            EditorUtility.DisplayDialog("Etapa 31 aplicada",
                "Criados " + posicoes.Count + " baus de esconderijo na sala!\n\n" +
                "F abrir/fechar | Espaco entrar/sair.\n\n" +
                "Backup: " + backup + "\n\n" +
                "Teste a IA da Maria em Play Mode.", "OK");
            Close();
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 31 falhou: " + ex);
            Undo.RevertAllDownToGroup(grupoUndo);
            EditorUtility.DisplayDialog("Etapa 31", "Nao foi possivel instalar. Alteracoes revertidas.\n" + backup, "OK");
        }
    }

    private void CriarBau(Transform parent, Vector3 posicao, Vector3 centroSala, int numero)
    {
        GameObject bau = new GameObject("BauTesouro_Esconderijo_" + numero.ToString("00"));
        Undo.RegisterCreatedObjectUndo(bau, "Criar bau de tesouro");
        bau.transform.SetParent(parent, false);
        bau.transform.position = posicao;
        Vector3 paraCentro = centroSala - posicao; paraCentro.y = 0f;
        if (paraCentro.sqrMagnitude < .01f) paraCentro = Vector3.back;
        // A frente do bau e -Z; a tampa abre para tras, perto da parede.
        bau.transform.rotation = Quaternion.LookRotation(-paraCentro.normalized, Vector3.up);

        Color madeira = new Color(.37f, .20f, .10f);
        Color tabua = new Color(.53f, .29f, .14f);
        Color metal = new Color(.68f, .52f, .20f);
        Color interior = new Color(.15f, .08f, .045f);
        Material mMadeira = Mat(madeira);
        Material mTabua = Mat(tabua);
        Material mMetal = Mat(metal);
        Material mInterior = Mat(interior);

        // Caixa oca com tampa. Interior largo o bastante para o Scooby.
        Cubo(bau.transform, "Fundo_Bau", new Vector3(0f, .065f, 0f), new Vector3(1.40f, .13f, .90f), mInterior);
        Cubo(bau.transform, "Parede_Frente", new Vector3(0f, .39f, -.415f), new Vector3(1.40f, .64f, .075f), mMadeira);
        Cubo(bau.transform, "Parede_Tras", new Vector3(0f, .39f, .415f), new Vector3(1.40f, .64f, .075f), mMadeira);
        Cubo(bau.transform, "Parede_Esquerda", new Vector3(-.66f, .39f, 0f), new Vector3(.08f, .64f, .84f), mMadeira);
        Cubo(bau.transform, "Parede_Direita", new Vector3(.66f, .39f, 0f), new Vector3(.08f, .64f, .84f), mMadeira);
        Cubo(bau.transform, "Friso_Inferior", new Vector3(0f, .15f, -.456f), new Vector3(1.48f, .07f, .055f), mMetal);
        Cubo(bau.transform, "Friso_Superior", new Vector3(0f, .66f, -.456f), new Vector3(1.48f, .07f, .055f), mMetal);
        Cubo(bau.transform, "Fivela_ParteBaixa", new Vector3(0f, .38f, -.462f), new Vector3(.16f, .23f, .06f), mMetal);
        Cubo(bau.transform, "Fechadura", new Vector3(0f, .45f, -.502f), new Vector3(.07f, .07f, .03f), mInterior, false);
        Cubo(bau.transform, "Cinta_Esquerda", new Vector3(-.48f, .40f, -.461f), new Vector3(.085f, .50f, .055f), mMetal, false);
        Cubo(bau.transform, "Cinta_Direita", new Vector3(.48f, .40f, -.461f), new Vector3(.085f, .50f, .055f), mMetal, false);

        Transform tampaPivo = Empty(bau.transform, "Tampa_Pivo_Dobradiça", new Vector3(0f, .73f, .43f));
        GameObject chapa = Cubo(tampaPivo, "Tampa_Madeira", new Vector3(0f, 0f, -.43f), new Vector3(1.48f, .14f, .94f), mTabua);
        Cubo(tampaPivo, "Tampa_Borda_Dourada", new Vector3(0f, .09f, -.43f), new Vector3(1.52f, .05f, .96f), mMetal, false);
        Cubo(tampaPivo, "Tampa_Cinta_1", new Vector3(-.50f, .12f, -.43f), new Vector3(.10f, .055f, .96f), mMetal, false);
        Cubo(tampaPivo, "Tampa_Cinta_2", new Vector3(.50f, .12f, -.43f), new Vector3(.10f, .055f, .96f), mMetal, false);
        Cubo(tampaPivo, "Tampa_Fecho", new Vector3(0f, .01f, -.90f), new Vector3(.18f, .24f, .08f), mMetal, false);

        Transform interiorPoint = Empty(bau.transform, "Scooby_Dentro", new Vector3(0f, .035f, 0f));
        Transform saidaPoint = Empty(bau.transform, "Scooby_Saida", new Vector3(0f, .045f, -1.18f));

        // Faz a Maria contornar os baus mesmo com NavMesh previamente pronta.
        NavMeshObstacle obstacle = Undo.AddComponent<NavMeshObstacle>(bau);
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = new Vector3(0f, .38f, 0f);
        obstacle.size = new Vector3(1.48f, .78f, 1.00f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;

        BauTesouroEsconderijo componente = Undo.AddComponent<BauTesouroEsconderijo>(bau);
        componente.scooby = scooby;
        componente.maria = maria;
        componente.tampaPivo = tampaPivo;
        componente.pontoInterior = interiorPoint;
        componente.pontoSaida = saidaPoint;
        componente.collidersTampa = new Collider[] { chapa.GetComponent<Collider>() };
        EditorUtility.SetDirty(componente);
    }

    private static Transform Empty(Transform parent, string name, Vector3 pos)
    {
        var g = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(g, "Criar " + name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = pos;
        return g.transform;
    }

    private static GameObject Cubo(Transform parent, string name, Vector3 pos, Vector3 tamanho, Material mat, bool collider = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar " + name);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = tamanho;
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        var c = go.GetComponent<Collider>();
        if (c != null) c.enabled = collider;
        return go;
    }

    private static Material Mat(Color c)
    {
        GarantirPasta("Assets/_SausageRun3D");
        GarantirPasta(PastaMateriais);
        string path = PastaMateriais + "/Bau31_" + ColorUtility.ToHtmlStringRGB(c) + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Standard");
            if (sh == null) throw new InvalidOperationException("Shader Lit/Standard indisponivel.");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Transform AcharTransform(Scene scene, string nome)
    {
        foreach (GameObject g in scene.GetRootGameObjects())
            foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t;
        return null;
    }

    private static void GarantirPasta(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string pai = path.Substring(0, path.LastIndexOf('/'));
        string nome = path.Substring(path.LastIndexOf('/') + 1);
        if (!AssetDatabase.IsValidFolder(pai)) GarantirPasta(pai);
        AssetDatabase.CreateFolder(pai, nome);
    }
}
#endif
