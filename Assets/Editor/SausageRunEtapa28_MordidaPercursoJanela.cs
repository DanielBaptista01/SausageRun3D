#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 28: dois objetos moveis por mordida que precisam ser levados
/// ate a janela para formar o percurso de fuga.
/// E uma etapa localizada: nada da casa e recriado ou movido.
/// </summary>
public sealed class SausageRunEtapa28_MordidaPercursoJanela : EditorWindow
{
    const string Menu = "Sausage Run/28 - Mordida: empurrar, puxar e montar percurso da janela";
    const string GroupName = "28_PercursoMordida_Janela";
    const string Materials = "Assets/_SausageRun3D/Materials";

    Renderer piso;
    Collider peitoril;
    Transform scooby;
    bool retirarCaixaFixa = true;
    bool destacarAlvos = true;
    bool previaAtiva = true;
    string status = "Detecte os objetos reais da cena antes de aplicar.";
    Vector2 scroll;
    Plano planoAtual;

    struct Plano
    {
        public Bounds sala;
        public float chaoY;
        public Vector3 dentro;
        public Vector3 lateral;
        public Vector3 bancoInicial;
        public Vector3 bauInicial;
        public Vector3 bancoDestino;
        public Vector3 bauDestino;
        public GameObject caixaAntiga;
    }

    [MenuItem(Menu)]
    public static void Abrir()
    {
        var w = GetWindow<SausageRunEtapa28_MordidaPercursoJanela>(true, "Etapa 28 - Mordida e janela", true);
        w.minSize = new Vector2(655, 510);
        w.Detectar();
        w.Show();
    }

    void OnEnable() { SceneView.duringSceneGui += MostrarPrevia; }
    void OnDisable() { SceneView.duringSceneGui -= MostrarPrevia; }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(8);
        EditorGUILayout.LabelField("ETAPA 28 | Monte o caminho da janela mordendo os moveis", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Scooby pode morder um banco e um bau, empurra-los ou puxa-los para perto da janela e usar os dois " +
            "para subir ate o peitoril.\n\n" +
            "G = morder/soltar   |   W = empurrar   |   S = puxar   |   A/D = ajustar   |   E = escalar.\n" +
            "A janela, a IA da Maria, os biscoitos e o resto da sala NAO sao modificados.", MessageType.Info);
        GUILayout.Space(4);
        if (GUILayout.Button("DETECTAR PISO, JANELA E SCOOBY", GUILayout.Height(32))) Detectar();
        piso = (Renderer)EditorGUILayout.ObjectField("Piso da sala (Chao_Sala)", piso, typeof(Renderer), true);
        peitoril = (Collider)EditorGUILayout.ObjectField("Peitoril (Frente_Abaixo_Janela)", peitoril, typeof(Collider), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby (jogador)", scooby, typeof(Transform), true);
        GUILayout.Space(5);
        retirarCaixaFixa = EditorGUILayout.ToggleLeft("Desativar somente Caixa_Interna_Janela antiga (recomendado)", retirarCaixaFixa);
        destacarAlvos = EditorGUILayout.ToggleLeft("Mostrar orientacao discreta do desafio no jogo", destacarAlvos);
        previaAtiva = EditorGUILayout.ToggleLeft("Mostrar posicoes iniciais e destinos na Scene View", previaAtiva);
        GUILayout.Space(8);

        bool ok = Calcular(out Plano p, out string erro);
        planoAtual = p;
        status = ok ? "VALIDADO: objetos moveis no piso, janela na borda da sala e destinos livres. " +
                      "Apenas o trecho proximo da janela sera alterado." : erro;
        EditorGUILayout.HelpBox(status, ok ? MessageType.Info : MessageType.Warning);
        if (ok)
        {
            EditorGUILayout.LabelField("Chao Y", p.chaoY.ToString("F2"));
            EditorGUILayout.LabelField("Banco (inicio)", p.bancoInicial.ToString("F2"));
            EditorGUILayout.LabelField("Bau (inicio)", p.bauInicial.ToString("F2"));
            EditorGUILayout.LabelField("Area da janela", peitoril.bounds.center.ToString("F2"));
        }
        GUILayout.Space(8);
        GUI.enabled = ok && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("CRIAR BACKUP E IMPLEMENTAR MORDEDURA + PERCURSO", GUILayout.Height(42))) Aplicar(p);
        GUI.enabled = true;
        GUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Esta etapa usa os colliders reais do piso e da parede abaixo da janela. " +
            "Se algum campo vier errado, arraste o objeto da Hierarchy.\n" +
            "O grupo gerado '" + GroupName + "' pode ser desativado sem afetar o restante da casa. " +
            "Nao sao criados modelos de cao nem alteradas as cinco metas de biscoito.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    void Detectar()
    {
        Scene cena = SceneManager.GetActiveScene();
        List<Renderer> renderers = new List<Renderer>();
        foreach (GameObject root in cena.GetRootGameObjects())
            renderers.AddRange(root.GetComponentsInChildren<Renderer>(true));
        piso = renderers.FirstOrDefault(r => r != null && r.gameObject.activeInHierarchy &&
            (r.name == "Chao_Sala" || r.name == "Piso_Sala"));
        peitoril = null;
        foreach (GameObject root in cena.GetRootGameObjects())
        {
            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            peitoril = cols.FirstOrDefault(c => c != null && c.gameObject.activeInHierarchy &&
                c.name == "Frente_Abaixo_Janela");
            if (peitoril != null) break;
        }
        GameObject jogador = GameObject.Find("Scooby");
        scooby = jogador != null ? jogador.transform : null;
        Repaint();
    }

    static GameObject BuscarPorNome(Scene cena, string nome)
    {
        foreach (GameObject root in cena.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t.gameObject;
        return null;
    }

    bool Calcular(out Plano plano, out string erro)
    {
        plano = new Plano(); erro = string.Empty;
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { erro = "Abra a cena Sala e salve-a antes de aplicar."; return false; }
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { erro = "Saia do Play Mode antes de aplicar."; return false; }
        if (piso == null || peitoril == null || scooby == null)
        { erro = "Selecione Chao_Sala, Frente_Abaixo_Janela e Scooby."; return false; }
        if (piso.gameObject.scene != cena || peitoril.gameObject.scene != cena || scooby.gameObject.scene != cena)
        { erro = "Selecione objetos da cena Sala que esta aberta."; return false; }
        if (piso.name != "Chao_Sala" && piso.name != "Piso_Sala")
        { erro = "BLOQUEADO: o objeto selecionado como piso nao e Chao_Sala/Piso_Sala. Teto nao serve."; return false; }
        if (peitoril.name != "Frente_Abaixo_Janela")
        { erro = "BLOQUEADO: selecione o collider Frente_Abaixo_Janela, nao a parede acima da janela."; return false; }
        if (scooby.name != "Scooby" || scooby.GetComponent<CharacterController>() == null)
        { erro = "Selecione o Scooby que possui CharacterController."; return false; }

        Bounds r = piso.bounds;
        float y = r.max.y;
        Bounds sill = peitoril.bounds;
        if (r.size.x < 6f || r.size.z < 6f || r.size.y > 1f)
        { erro = "O Chao_Sala nao parece um piso horizontal suficientemente grande."; return false; }
        if (sill.max.y - y < 0.50f || sill.max.y - y > 1.8f)
        { erro = "A altura do peitoril nao e compativel com uma janela de escalada."; return false; }

        // A janela deve estar encostada em uma das quatro paredes do piso.
        float[] d = { Mathf.Abs(sill.center.z - r.min.z), Mathf.Abs(sill.center.z - r.max.z),
                      Mathf.Abs(sill.center.x - r.min.x), Mathf.Abs(sill.center.x - r.max.x) };
        int lado = 0;
        for (int i = 1; i < d.Length; i++) if (d[i] < d[lado]) lado = i;
        if (d[lado] > 1.9f)
        { erro = "Nao consegui localizar a janela na borda do piso. Verifique a selecao."; return false; }
        Vector3 dentro = lado == 0 ? Vector3.forward : lado == 1 ? Vector3.back :
                         lado == 2 ? Vector3.right : Vector3.left;
        Vector3 lateral = (lado <= 1) ? Vector3.right : Vector3.forward;
        Vector3 centro = sill.center;
        centro.y = y;
        // Destinos no lado de DENTRO da sala. Os dois degraus nao se sobrepoem.
        Vector3 alvoBanco = centro - lateral * .56f + dentro * 1.23f;
        Vector3 alvoBau = centro + lateral * .29f + dentro * .67f;
        alvoBanco.y = y + .17f;
        alvoBau.y = y + .39f;
        Vector3 inicioBanco = Vector3.zero, inicioBau = Vector3.zero;

        GameObject caixaAntiga = BuscarPorNome(cena, "Caixa_Interna_Janela");
        GameObject grupoAntigo = BuscarPorNome(cena, GroupName);
        var ignorados = new HashSet<Collider>();
        if (retirarCaixaFixa && caixaAntiga != null)
            foreach (Collider c in caixaAntiga.GetComponentsInChildren<Collider>(true)) ignorados.Add(c);
        if (grupoAntigo != null)
            foreach (Collider c in grupoAntigo.GetComponentsInChildren<Collider>(true)) ignorados.Add(c);

        if (!EspacoLivre(r, y, alvoBanco, new Vector3(.68f, .34f, .56f), ignorados) ||
            !EspacoLivre(r, y, alvoBau, new Vector3(.77f, .78f, .72f), ignorados))
        {
            erro = "Os destinos propostos do banco e do bau estao ocupados. " +
                   "Libere o espaco junto da janela; nenhum objeto sera criado sobre outros.";
            return false;
        }

        // Candidatos de inicio, longe da janela para que o jogador precise arrasta-los.
        // Procura automaticamente posicoes livres proximas, sem invadir o resto da casa.
        if (!AcharInicio(r, y, centro, dentro, lateral, new Vector3(.68f, .34f, .56f),
            new[] { 1.65f, -1.65f, 2.0f, -2.0f, 1.25f, -1.25f },
            new[] { 2.35f, 2.85f, 3.3f, 1.9f }, ignorados, out inicioBanco))
        {
            erro = "Nao ha espaco livre para iniciar o banco perto da janela. " +
                   "A cena foi preservada.";
            return false;
        }
        inicioBanco.y = y + .17f;
        if (!AcharInicio(r, y, centro, dentro, lateral, new Vector3(.77f, .78f, .72f),
            new[] { -1.70f, 1.70f, -2.1f, 2.1f, -.95f, .95f },
            new[] { 3.05f, 2.55f, 3.55f, 2.05f }, ignorados, out inicioBau))
        {
            erro = "Nao ha espaco livre para iniciar o bau perto da janela. " +
                   "A cena foi preservada.";
            return false;
        }
        inicioBau.y = y + .39f;
        if (Vector3.Distance(inicioBanco, inicioBau) < 1.2f)
        {
            bool encontrou = false;
            for (int i = 0; i < 4; i++)
            {
                Vector3 alt = inicioBau + lateral * ((i % 2 == 0 ? 1f : -1f) * (1f + i * .4f));
                if (EspacoLivre(r, y, alt, new Vector3(.77f, .78f, .72f), ignorados) &&
                    Vector3.Distance(alt, inicioBanco) >= 1.2f)
                { inicioBau = alt; encontrou = true; break; }
            }
            if (!encontrou)
            { erro = "Nao ha duas posicoes de inicio separadas para os moveis."; return false; }
        }

        plano.sala = r;
        plano.chaoY = y;
        plano.dentro = dentro;
        plano.lateral = lateral;
        plano.bancoInicial = inicioBanco;
        plano.bauInicial = inicioBau;
        plano.bancoDestino = alvoBanco;
        plano.bauDestino = alvoBau;
        plano.caixaAntiga = caixaAntiga;
        return true;
    }

    static bool AcharInicio(Bounds piso, float ground, Vector3 janela, Vector3 dentro,
        Vector3 lateral, Vector3 tamanho, float[] lados, float[] distancias,
        HashSet<Collider> ignorados, out Vector3 resultado)
    {
        foreach (float distancia in distancias)
        foreach (float desvio in lados)
        {
            Vector3 p = janela + dentro * distancia + lateral * desvio;
            p.y = ground + tamanho.y * .5f;
            if (EspacoLivre(piso, ground, p, tamanho, ignorados))
            { resultado = p; return true; }
        }
        resultado = Vector3.zero;
        return false;
    }

    static bool EspacoLivre(Bounds piso, float ground, Vector3 p, Vector3 tam,
        HashSet<Collider> ignorados)
    {
        Bounds b = new Bounds(p, tam);
        if (b.min.x < piso.min.x + .17f || b.max.x > piso.max.x - .17f ||
            b.min.z < piso.min.z + .17f || b.max.z > piso.max.z - .17f ||
            b.min.y < ground - .02f) return false;
        Physics.SyncTransforms();
        Collider[] hits = Physics.OverlapBox(p, tam * .47f, Quaternion.identity,
            ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            if (c == null || !c.enabled || ignorados.Contains(c)) continue;
            if (c.name == "Chao_Sala" || c.name == "Piso_Sala") continue;
            if (c.name == "Scooby" || c.name == "Maria" ||
                c.transform.root.name == "Scooby" || c.transform.root.name == "Maria") continue;
            return false;
        }
        return true;
    }

    void MostrarPrevia(SceneView s)
    {
        if (!previaAtiva || !Calcular(out Plano p, out string erro)) return;
        Handles.color = new Color(.2f, .85f, .95f, .85f);
        Handles.DrawWireCube(p.bancoInicial, new Vector3(.68f, .34f, .56f));
        Handles.DrawWireCube(p.bauInicial, new Vector3(.77f, .78f, .72f));
        Handles.color = new Color(.4f, .95f, .3f, .8f);
        Handles.DrawWireCube(p.bancoDestino, new Vector3(.68f, .34f, .56f));
        Handles.DrawWireCube(p.bauDestino, new Vector3(.77f, .78f, .72f));
        Handles.color = Color.yellow;
        Handles.DrawDottedLine(p.bancoInicial, p.bancoDestino, 3f);
        Handles.DrawDottedLine(p.bauInicial, p.bauDestino, 3f);
    }

    void Aplicar(Plano p)
    {
        if (!Calcular(out p, out string erro))
        { EditorUtility.DisplayDialog("Etapa 28", erro, "OK"); return; }
        if (!EditorUtility.DisplayDialog("Etapa 28 - Mordida e percurso",
            "Criar dois moveis que Scooby podera morder e mover para subir na janela?\n\n" +
            "- Preserva pisos, paredes, teto, Maria e os biscoitos\n" +
            "- Mantem a caixa externa original para entrar no comodo\n" +
            (retirarCaixaFixa ? "- Desativa somente Caixa_Interna_Janela (substituida pelo desafio)\n" : "- Mantem a caixa interna antiga\n") +
            "- Cria um backup da cena antes de aplicar\n\n" +
            "O codigo de movimento e camera do Scooby NAO sera substituido.",
            "Criar backup e aplicar", "Cancelar")) return;

        Scene cena = SceneManager.GetActiveScene();
        EnsureFolder("Assets/_SausageRun3D");
        EnsureFolder("Assets/_SausageRun3D/Scenes");
        string backup = AssetDatabase.GenerateUniqueAssetPath("Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes28.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        { EditorUtility.DisplayDialog("Etapa 28", "Nao foi possivel criar backup; nada foi alterado.", "OK"); return; }

        int g = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 28: mordida e percurso da janela");
        try
        {
            GameObject antigo = BuscarPorNome(cena, GroupName);
            if (antigo != null) Undo.DestroyObjectImmediate(antigo);
            if (retirarCaixaFixa && p.caixaAntiga != null && p.caixaAntiga.activeSelf)
            {
                Undo.RecordObject(p.caixaAntiga, "Desativar caixa fixa antiga da janela");
                p.caixaAntiga.SetActive(false);
                EditorUtility.SetDirty(p.caixaAntiga);
            }

            GameObject grupo = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(grupo, "Criar percurso da janela");
            grupo.transform.position = peitoril.bounds.center;

            GameObject banco = CriarObjeto(grupo.transform, "Banco_Baixo_Mordivel", p.bancoInicial,
                new Vector3(.68f, .34f, .56f), new Color(.63f, .45f, .30f),
                "banco baixo", p.sala, .42f);
            GameObject bau = CriarObjeto(grupo.transform, "Bau_Brinquedos_Mordivel", p.bauInicial,
                new Vector3(.77f, .78f, .72f), new Color(.54f, .37f, .24f),
                "bau de brinquedos", p.sala, .42f);

            Adorno(banco.transform, "Banco_Almofada", new Vector3(0f, .155f, 0f),
                new Vector3(.64f, .07f, .52f), new Color(.32f, .50f, .73f));
            Adorno(bau.transform, "Bau_Tampa", new Vector3(0f, .385f, 0f),
                new Vector3(.79f, .06f, .75f), new Color(.28f, .20f, .15f));
            Adorno(bau.transform, "Bau_Fechadura", new Vector3(0f, .18f, -.365f),
                new Vector3(.12f, .12f, .035f), new Color(.82f, .72f, .42f));

            if (scooby.GetComponent<ScoobyMordida>() == null)
                Undo.AddComponent<ScoobyMordida>(scooby.gameObject);

            var desafio = Undo.AddComponent<PercursoJanelaMordida>(grupo);
            desafio.scooby = scooby;
            desafio.banco = banco.GetComponent<ObjetoMordivel>();
            desafio.bau = bau.GetComponent<ObjetoMordivel>();
            desafio.destinoBanco = p.bancoDestino;
            desafio.destinoBau = p.bauDestino;
            desafio.mostrarOrientacao = destacarAlvos;

            RegistrarEscalada(scooby, banco.GetComponent<Collider>(), bau.GetComponent<Collider>());
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Undo.CollapseUndoOperations(g);
            Selection.activeGameObject = grupo;
            EditorGUIUtility.PingObject(grupo);
            EditorUtility.DisplayDialog("Etapa 28 instalada",
                "Pronto! Scooby pode morder os moveis com G e aproximar banco + bau da janela.\n\n" +
                "Controles:\nG = morder/soltar\nW = empurrar\nS = puxar\nA/D = ajustar\nE = escalar\n\n" +
                "Backup: " + backup + "\n\n" +
                "Teste a movimentacao e a saida pela janela no Play Mode.", "OK");
            Close();
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 28 nao aplicada: " + ex);
            Undo.RevertAllDownToGroup(g);
            EditorUtility.DisplayDialog("Etapa 28 - erro",
                "Ocorreu um erro. As alteracoes foram revertidas.\nBackup: " + backup +
                "\nConsulte o Console para detalhes.", "OK");
        }
    }

    static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;
        string parent = folder.Substring(0, folder.LastIndexOf('/'));
        string name = folder.Substring(folder.LastIndexOf('/') + 1);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static Material Mat(Color cor)
    {
        EnsureFolder(Materials);
        string arq = Materials + "/Etapa28_" + ColorUtility.ToHtmlStringRGB(cor) + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(arq);
        if (mat == null)
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s == null) s = Shader.Find("Standard");
            if (s == null) throw new InvalidOperationException("Shader Lit/Standard nao encontrado.");
            mat = new Material(s);
            AssetDatabase.CreateAsset(mat, arq);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", cor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", cor);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static GameObject CriarObjeto(Transform grupo, string nome, Vector3 pos, Vector3 tam,
        Color cor, string exibicao, Bounds sala, float margem)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar " + nome);
        go.name = nome;
        go.transform.SetParent(grupo, true);
        go.transform.position = pos;
        go.transform.localScale = tam;
        var render = go.GetComponent<Renderer>();
        if (render != null) render.sharedMaterial = Mat(cor);
        Rigidbody rb = Undo.AddComponent<Rigidbody>(go);
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.interpolation = RigidbodyInterpolation.None;
        rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        ObjetoMordivel mov = Undo.AddComponent<ObjetoMordivel>(go);
        mov.nomeExibicao = exibicao;
        mov.limiteMinXZ = new Vector2(sala.min.x + margem, sala.min.z + margem);
        mov.limiteMaxXZ = new Vector2(sala.max.x - margem, sala.max.z - margem);
        mov.velocidadeMaxima = 4.4f;
        mov.alcanceMordida = 1.30f;
        return go;
    }

    static void Adorno(Transform parent, string nome, Vector3 deslocamento, Vector3 dimensoes, Color cor)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(obj, "Criar detalhe do movel");
        obj.name = nome;
        // Conserva tamanho e posicao MUNDIAIS, independentemente do scale do pai.
        obj.transform.SetParent(parent, true);
        obj.transform.position = parent.position + deslocamento;
        obj.transform.rotation = parent.rotation;
        Vector3 sc = parent.lossyScale;
        obj.transform.localScale = new Vector3(dimensoes.x / Mathf.Max(.001f, sc.x),
            dimensoes.y / Mathf.Max(.001f, sc.y), dimensoes.z / Mathf.Max(.001f, sc.z));
        Renderer r = obj.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = Mat(cor);
        Collider c = obj.GetComponent<Collider>();
        if (c != null) Undo.DestroyObjectImmediate(c);
    }

    static void RegistrarEscalada(Transform jogador, Collider banco, Collider bau)
    {
        Component esc = jogador.GetComponent("ScoobyEscalada");
        if (esc == null)
        {
            Debug.LogWarning("Etapa 28: ScoobyEscalada nao encontrado. Os moveis funcionam, mas E para escalar exige o script existente.");
            return;
        }
        var so = new SerializedObject(esc);
        SerializedProperty extra = so.FindProperty("objetosEscalaveisExtras");
        if (extra == null || !extra.isArray)
        {
            Debug.LogWarning("Etapa 28: ScoobyEscalada nao possui lista 'objetosEscalaveisExtras'. Acrescente banco e bau manualmente no Inspector.");
            return;
        }
        foreach (Collider c in new[] { banco, bau })
        {
            bool existe = false;
            for (int i = 0; i < extra.arraySize; i++)
                if (extra.GetArrayElementAtIndex(i).objectReferenceValue == c)
                { existe = true; break; }
            if (existe) continue;
            extra.arraySize++;
            extra.GetArrayElementAtIndex(extra.arraySize - 1).objectReferenceValue = c;
        }
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(esc);
    }
}
#endif
