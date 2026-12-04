#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 28B: substitui o trecho mordivel antigo por um percurso no CHAO DO CORREDOR.
/// Nao altera sala, perseguicao, bola, biscoitos nem scripts de camera.
/// </summary>
public sealed class SausageRunEtapa28B_CorredorMordida : EditorWindow
{
    const string Menu = "Sausage Run/28B - Corrigir mordida no corredor e salto da janela";
    const string Grupo = "28B_PercursoMordida_Corredor";
    const string GrupoAntigo = "28_PercursoMordida_Janela";
    const string Materials = "Assets/_SausageRun3D/Materials";

    Renderer pisoCorredor;
    Collider peitoril;
    Transform scooby;
    bool removerCaixaExterna = true;
    bool bloquearJanelaAteMontar = true;
    bool desligarEJuntoJanela = true;
    bool mostrarMarcacoes = true;
    bool mostrarPrevia = true;
    Vector2 scroll;

    struct Plano
    {
        public Bounds corredor;
        public Vector3 bancoInicio, bauInicio, bancoAlvo, bauAlvo, janelaCentro;
        public Vector3 dentro, lateral;
        public float bancoH, bauH, alturaPulo;
        public List<GameObject> antigos;
        public GameObject caixaExterna;
    }

    [MenuItem(Menu)]
    public static void Abrir()
    {
        var w = GetWindow<SausageRunEtapa28B_CorredorMordida>(true, "Etapa 28B - Mordida no corredor", true);
        w.minSize = new Vector2(690f, 550f);
        w.Detectar();
        w.Show();
    }

    void OnEnable() { SceneView.duringSceneGui += DesenharPrevia; }
    void OnDisable() { SceneView.duringSceneGui -= DesenharPrevia; }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(9f);
        EditorGUILayout.LabelField("ETAPA 28B | Mordida, percurso movel e salto menor", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Corrige o G (morder) e coloca os dois degraus no CORREDOR, proximo da janela.\n" +
            "O desafio e: levar um banco e um bau aos locais marcados, saltar no banco, " +
            "saltar no bau e cruzar a janela.\n\n" +
            "G: morder/soltar  |  WASD: empurrar/puxar/ajustar  |  Espaco: pular.\n" +
            "A escalada automatica com E fica desativada na area da janela.", MessageType.Info);
        if (GUILayout.Button("DETECTAR PISO DO CORREDOR, JANELA E SCOOBY", GUILayout.Height(30f))) Detectar();
        pisoCorredor = (Renderer)EditorGUILayout.ObjectField("Piso: Chao_Corredor", pisoCorredor, typeof(Renderer), true);
        peitoril = (Collider)EditorGUILayout.ObjectField("Parede abaixo: Frente_Abaixo_Janela", peitoril, typeof(Collider), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Jogador: Scooby", scooby, typeof(Transform), true);
        GUILayout.Space(8f);
        removerCaixaExterna = EditorGUILayout.ToggleLeft("Desativar a caixa externa fixa antiga (impedir atalho)", removerCaixaExterna);
        bloquearJanelaAteMontar = EditorGUILayout.ToggleLeft("Exigir os dois moveis posicionados para liberar a abertura", bloquearJanelaAteMontar);
        desligarEJuntoJanela = EditorGUILayout.ToggleLeft("Desativar escalada automatica E apenas perto da janela", desligarEJuntoJanela);
        mostrarMarcacoes = EditorGUILayout.ToggleLeft("Mostrar duas marcas discretas no piso para montar o percurso", mostrarMarcacoes);
        mostrarPrevia = EditorGUILayout.ToggleLeft("Pre-visualizar posicoes na Scene View", mostrarPrevia);
        GUILayout.Space(6f);

        bool ok = Planejar(out Plano p, out string erro);
        EditorGUILayout.HelpBox(ok ? "VALIDADO: os dois moveis cabem no piso do corredor, o peitoril esta na borda correta e " +
            "o salto pode ser reduzido para " + p.alturaPulo.ToString("F2") + " m. Nenhum movel sera criado na sala." : erro,
            ok ? MessageType.Info : MessageType.Warning);
        if (ok)
        {
            EditorGUILayout.LabelField("Inicio do banco", p.bancoInicio.ToString("F2"));
            EditorGUILayout.LabelField("Inicio do bau", p.bauInicio.ToString("F2"));
            EditorGUILayout.LabelField("Destino do banco", p.bancoAlvo.ToString("F2"));
            EditorGUILayout.LabelField("Destino do bau", p.bauAlvo.ToString("F2"));
            EditorGUILayout.LabelField("Alturas", "Banco " + p.bancoH.ToString("F2") + " m; bau " + p.bauH.ToString("F2") + " m");
        }
        GUILayout.Space(5f);
        GUI.enabled = ok && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("CRIAR BACKUP E APLICAR ETAPA 28B", GUILayout.Height(42f))) Aplicar(p);
        GUI.enabled = true;
        GUILayout.Space(9f);
        EditorGUILayout.HelpBox(
            "Esta ferramenta remove apenas o grupo de moveis da Etapa 28 e instala a nova versao no piso do corredor. " +
            "O resto da cena (incluindo caixotes, sofás, Maria, biscoitos e bola) e preservado.\n" +
            "O salto com Espaco continua disponivel, mas com altura menor. E continua funcionando nas outras areas da fase.",
            MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    void Detectar()
    {
        Scene scene = SceneManager.GetActiveScene();
        var renderers = TodosRenderers(scene);
        pisoCorredor = renderers.FirstOrDefault(r => r != null && r.gameObject.activeInHierarchy &&
            (r.name.Equals("Chao_Corredor", StringComparison.OrdinalIgnoreCase) ||
             r.name.Equals("Piso_Corredor", StringComparison.OrdinalIgnoreCase)));
        peitoril = TodosColliders(scene).FirstOrDefault(c => c != null && c.gameObject.activeInHierarchy &&
            c.name.Equals("Frente_Abaixo_Janela", StringComparison.OrdinalIgnoreCase));
        Transform jogador = Buscar(scene, "Scooby");
        scooby = jogador != null && jogador.GetComponent<CharacterController>() != null ? jogador : null;
        Repaint();
    }

    static Transform Buscar(Scene cena, string nome)
    {
        foreach (GameObject go in cena.GetRootGameObjects())
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.name.Equals(nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    static List<Renderer> TodosRenderers(Scene cena)
    {
        var lista = new List<Renderer>();
        if (!cena.IsValid()) return lista;
        foreach (GameObject go in cena.GetRootGameObjects()) lista.AddRange(go.GetComponentsInChildren<Renderer>(true));
        return lista;
    }

    static List<Collider> TodosColliders(Scene cena)
    {
        var lista = new List<Collider>();
        if (!cena.IsValid()) return lista;
        foreach (GameObject go in cena.GetRootGameObjects()) lista.AddRange(go.GetComponentsInChildren<Collider>(true));
        return lista;
    }

    bool Planejar(out Plano p, out string erro)
    {
        p = new Plano { antigos = new List<GameObject>() };
        erro = string.Empty;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        { erro = "Abra e salve a cena Sala antes de aplicar."; return false; }
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { erro = "Saia do Play Mode antes de aplicar."; return false; }
        if (pisoCorredor == null || peitoril == null || scooby == null)
        { erro = "Preencha Chao_Corredor, Frente_Abaixo_Janela e Scooby."; return false; }
        if (pisoCorredor.gameObject.scene != scene || peitoril.gameObject.scene != scene || scooby.gameObject.scene != scene)
        { erro = "As referencias precisam pertencer a cena aberta."; return false; }
        if (pisoCorredor.name != "Chao_Corredor" && pisoCorredor.name != "Piso_Corredor")
        { erro = "PISO ERRADO: selecione Chao_Corredor, nao Chao_Sala nem Teto."; return false; }
        if (peitoril.name != "Frente_Abaixo_Janela")
        { erro = "Selecione o collider Frente_Abaixo_Janela."; return false; }
        if (scooby.name != "Scooby" || scooby.GetComponent<CharacterController>() == null)
        { erro = "Selecione o Scooby com CharacterController."; return false; }
        ScoobyController controle = scooby.GetComponent<ScoobyController>();
        if (controle == null)
        { erro = "Scooby nao possui ScoobyController."; return false; }
        // Se o campo foi renomeado no jogo do usuario, cancelar sem modificar a cena.
        SerializedProperty propAltura = new SerializedObject(controle).FindProperty("alturaPulo");
        if (propAltura == null || propAltura.propertyType != SerializedPropertyType.Float)
        { erro = "Nao encontrei o campo alturaPulo no ScoobyController. Nao alterarei a cena."; return false; }

        Bounds corredor = pisoCorredor.bounds;
        Bounds janela = peitoril.bounds;
        float pisoY = corredor.max.y;
        float alturaJanela = janela.max.y - pisoY;
        if (corredor.size.y > .80f || corredor.size.x < 3f || corredor.size.z < 2f)
        { erro = "O Chao_Corredor nao parece um piso horizontal."; return false; }
        if (alturaJanela < .67f || alturaJanela > 1.15f)
        { erro = "Peitoril muito baixo/alto para dois degraus e salto menor (0,67 a 1,15 m)."; return false; }

        // Escolhe o lado do piso do corredor mais proximo da janela.
        float[] distancias = {
            Mathf.Abs(janela.center.x - corredor.min.x), Mathf.Abs(janela.center.x - corredor.max.x),
            Mathf.Abs(janela.center.z - corredor.min.z), Mathf.Abs(janela.center.z - corredor.max.z)
        };
        int lado = 0;
        for (int i = 1; i < distancias.Length; i++) if (distancias[i] < distancias[lado]) lado = i;
        if (distancias[lado] > 1.15f)
        { erro = "A janela nao esta encostada em uma borda do Chao_Corredor."; return false; }
        Vector3 dentro = lado == 0 ? Vector3.right : lado == 1 ? Vector3.left :
                         lado == 2 ? Vector3.forward : Vector3.back;
        Vector3 lateral = (lado < 2) ? Vector3.forward : Vector3.right;
        Vector3 centro = janela.center;
        centro.y = pisoY;

        float bancoH = Mathf.Clamp(alturaJanela * .34f, .25f, .40f);
        float bauH = Mathf.Clamp(alturaJanela * .69f, .49f, .79f);
        const float pulo = .35f;
        if (bauH - bancoH > pulo - .025f || alturaJanela - bauH > pulo - .025f)
        { erro = "A altura da janela exige mais de dois degraus para o salto reduzido."; return false; }

        p.caixaExterna = Buscar(scene, "Caixa_Externa_Janela")?.gameObject;
        foreach (Transform old in FindAll(scene, GrupoAntigo).Concat(FindAll(scene, Grupo)))
            if (old != null && !p.antigos.Contains(old.gameObject)) p.antigos.Add(old.gameObject);
        var ignore = new HashSet<Collider>();
        foreach (GameObject old in p.antigos)
            foreach (Collider c in old.GetComponentsInChildren<Collider>(true)) ignore.Add(c);
        if (removerCaixaExterna && p.caixaExterna != null)
            foreach (Collider c in p.caixaExterna.GetComponentsInChildren<Collider>(true)) ignore.Add(c);

        Vector3 bancoAlvo = centro + dentro * 1.05f - lateral * .67f;
        Vector3 bauAlvo = centro + dentro * .56f + lateral * .26f;
        bancoAlvo.y = pisoY + bancoH * .5f;
        bauAlvo.y = pisoY + bauH * .5f;
        Vector3 tamBanco = new Vector3(.70f, bancoH, .64f);
        Vector3 tamBau = new Vector3(.70f, bauH, .70f);
        if (!Livre(corredor, pisoY, bancoAlvo, tamBanco, ignore) ||
            !Livre(corredor, pisoY, bauAlvo, tamBau, ignore))
        { erro = "Destino do banco ou bau ocupado na frente da janela. Nao vou sobrepor objetos."; return false; }

        Vector3 bancoInicio, bauInicio;
        if (!EncontrarInicio(corredor, pisoY, centro, dentro, lateral, tamBanco, ignore,
            new[] { -1.4f, -2.1f, 1.4f, 2.1f, 0f }, new[] { 2.25f, 2.7f, 1.75f }, out bancoInicio))
        { erro = "Nao encontrei espaco livre para o banco no corredor."; return false; }
        if (!EncontrarInicio(corredor, pisoY, centro, dentro, lateral, tamBau, ignore,
            new[] { 1.45f, 2.1f, -1.45f, -2.1f, .25f }, new[] { 2.75f, 2.35f, 3.1f }, out bauInicio))
        { erro = "Nao encontrei espaco livre para o bau no corredor."; return false; }
        if (Vector3.Distance(bancoInicio, bauInicio) < 1.25f)
        { erro = "Banco e bau iniciariam sobrepostos. Liberte a regiao proxima da janela."; return false; }
        if (Vector3.Distance(bancoInicio, bancoAlvo) < .75f || Vector3.Distance(bauInicio, bauAlvo) < .75f)
        { erro = "Os moveis iniciariam muito perto do destino, sem desafio de arrastar."; return false; }

        p.corredor = corredor;
        p.bancoInicio = bancoInicio;
        p.bauInicio = bauInicio;
        p.bancoAlvo = bancoAlvo;
        p.bauAlvo = bauAlvo;
        p.dentro = dentro;
        p.lateral = lateral;
        p.janelaCentro = centro;
        p.bancoH = bancoH;
        p.bauH = bauH;
        p.alturaPulo = pulo;
        return true;
    }

    static IEnumerable<Transform> FindAll(Scene scene, string nome)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) yield return t;
    }

    static bool EncontrarInicio(Bounds piso, float pisoY, Vector3 janela, Vector3 dentro,
        Vector3 lateral, Vector3 tamanho, HashSet<Collider> ignorados,
        float[] desvios, float[] profundidades, out Vector3 resultado)
    {
        foreach (float z in profundidades)
        foreach (float x in desvios)
        {
            Vector3 p = janela + dentro * z + lateral * x;
            p.y = pisoY + tamanho.y * .5f;
            if (Livre(piso, pisoY, p, tamanho, ignorados))
            { resultado = p; return true; }
        }
        resultado = Vector3.zero;
        return false;
    }

    static bool Livre(Bounds piso, float pisoY, Vector3 ponto, Vector3 tamanho, HashSet<Collider> ignorados)
    {
        Bounds vol = new Bounds(ponto, tamanho);
        if (vol.min.x < piso.min.x + .14f || vol.max.x > piso.max.x - .14f ||
            vol.min.z < piso.min.z + .14f || vol.max.z > piso.max.z - .14f ||
            vol.min.y < pisoY - .03f) return false;
        Physics.SyncTransforms();
        Collider[] hits = Physics.OverlapBox(ponto, tamanho * .47f,
            Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider c in hits)
        {
            if (c == null || !c.enabled || ignorados.Contains(c)) continue;
            if (c.gameObject.name == "Chao_Corredor" || c.gameObject.name == "Piso_Corredor") continue;
            if ((c.name == "Scooby" || c.name == "Maria") ||
                (c.transform.root.name == "Scooby" || c.transform.root.name == "Maria")) continue;
            if (c.bounds.max.y <= pisoY + .04f) continue;
            return false;
        }
        return true;
    }

    void DesenharPrevia(SceneView view)
    {
        if (!mostrarPrevia || !Planejar(out Plano p, out string _)) return;
        Handles.color = new Color(.2f, .85f, 1f, .9f);
        Handles.DrawWireCube(p.bancoInicio, new Vector3(.70f, p.bancoH, .64f));
        Handles.DrawWireCube(p.bauInicio, new Vector3(.70f, p.bauH, .70f));
        Handles.color = new Color(.3f, 1f, .35f, .85f);
        Handles.DrawWireCube(p.bancoAlvo, new Vector3(.70f, p.bancoH, .64f));
        Handles.color = new Color(1f, .8f, .25f, .85f);
        Handles.DrawWireCube(p.bauAlvo, new Vector3(.70f, p.bauH, .70f));
        Handles.color = Color.yellow;
        Handles.DrawDottedLine(p.bancoInicio, p.bancoAlvo, 4f);
        Handles.DrawDottedLine(p.bauInicio, p.bauAlvo, 4f);
    }

    void Aplicar(Plano p)
    {
        if (!Planejar(out p, out string erro))
        { EditorUtility.DisplayDialog("Etapa 28B", erro, "OK"); return; }
        if (!EditorUtility.DisplayDialog("Etapa 28B - Corredor",
            "Instalar dois moveis mordiveis no Chao_Corredor, reduzindo o salto para " +
            p.alturaPulo.ToString("F2") + " m?\n\n" +
            "- Desativa grupo antigo da Etapa 28 (apenas os objetos daquele grupo)\n" +
            (removerCaixaExterna ? "- Desativa Caixa_Externa_Janela fixa\n" : "- Preserva Caixa_Externa_Janela\n") +
            (bloquearJanelaAteMontar ? "- Exige banco e bau posicionados para liberar a janela\n" : "- Apenas desafio fisico, sem bloqueio extra\n") +
            "- E para escalada automatica desativado perto da janela\n" +
            "- Cria backup antes de modificar a cena", "Aplicar com backup", "Cancelar")) return;

        Scene cena = SceneManager.GetActiveScene();
        EnsureFolder("Assets/_SausageRun3D/Scenes");
        string backup = AssetDatabase.GenerateUniqueAssetPath("Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes28B.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        { EditorUtility.DisplayDialog("Etapa 28B", "Nao foi possivel criar backup. Nada foi alterado.", "OK"); return; }

        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Etapa 28B - Mordida no corredor e salto reduzido");
        try
        {
            foreach (GameObject antigo in p.antigos) if (antigo != null) Undo.DestroyObjectImmediate(antigo);
            if (removerCaixaExterna && p.caixaExterna != null && p.caixaExterna.activeSelf)
            {
                Undo.RecordObject(p.caixaExterna, "Desativar atalho fixo da janela");
                p.caixaExterna.SetActive(false);
            }

            GameObject grupo = new GameObject(Grupo);
            Undo.RegisterCreatedObjectUndo(grupo, "Criar percurso mordivel no corredor");
            grupo.transform.position = Vector3.zero;

            GameObject banco = CriarMovel(grupo.transform, "Banco_Baixo_Mordivel_Corredor", p.bancoInicio,
                new Vector3(.70f, p.bancoH, .64f), "banco baixo", p.corredor, pisoCorredor,
                new Color(.62f, .44f, .28f));
            GameObject bau = CriarMovel(grupo.transform, "Bau_Brinquedos_Mordivel_Corredor", p.bauInicio,
                new Vector3(.70f, p.bauH, .70f), "bau de brinquedos", p.corredor, pisoCorredor,
                new Color(.52f, .37f, .25f));
            Adorno(banco.transform, "Banco_Almofada_Azul", new Vector3(0f, p.bancoH * .5f + .025f, 0f),
                new Vector3(.66f, .055f, .59f), new Color(.30f, .47f, .68f));
            Adorno(bau.transform, "Bau_Tampa", new Vector3(0f, p.bauH * .5f + .025f, 0f),
                new Vector3(.73f, .055f, .73f), new Color(.28f, .20f, .15f));
            Adorno(bau.transform, "Bau_Fechadura", new Vector3(0f, .05f, -.35f),
                new Vector3(.10f, .10f, .035f), new Color(.85f, .72f, .39f));

            if (mostrarMarcacoes)
            {
                Marcador(grupo.transform, "Destino_Banco_Azul", p.bancoAlvo, .72f, .66f,
                    new Color(.16f, .56f, .82f));
                Marcador(grupo.transform, "Destino_Bau_Amarelo", p.bauAlvo, .72f, .72f,
                    new Color(.94f, .69f, .18f));
            }

            GameObject bloqueador = new GameObject("Bloqueio_Logico_Janela");
            Undo.RegisterCreatedObjectUndo(bloqueador, "Criar bloqueio de desafio da janela");
            bloqueador.transform.SetParent(grupo.transform, true);
            bloqueador.transform.position = new Vector3(peitoril.bounds.center.x,
                peitoril.bounds.max.y + .53f, peitoril.bounds.center.z);
            BoxCollider colBloqueio = Undo.AddComponent<BoxCollider>(bloqueador);
            float largura = p.dentro.z != 0 ? peitoril.bounds.size.x : peitoril.bounds.size.z;
            colBloqueio.size = p.dentro.z != 0
                ? new Vector3(Mathf.Max(.6f, largura - .12f), 1.06f, .16f)
                : new Vector3(.16f, 1.06f, Mathf.Max(.6f, largura - .12f));
            colBloqueio.isTrigger = false;
            colBloqueio.enabled = bloquearJanelaAteMontar;

            var partida = Undo.AddComponent<PercursoJanelaMordida>(grupo);
            partida.scooby = scooby;
            partida.banco = banco.GetComponent<ObjetoMordivel>();
            partida.bau = bau.GetComponent<ObjetoMordivel>();
            partida.destinoBanco = p.bancoAlvo;
            partida.destinoBau = p.bauAlvo;
            partida.centroJanela = p.janelaCentro;
            partida.bloqueioJanela = colBloqueio;
            partida.bloquearAberturaAteMontar = bloquearJanelaAteMontar;
            partida.desativarTeclaEProximoJanela = desligarEJuntoJanela;
            partida.mostrarOrientacao = true;
            partida.tolerancia = .48f;

            ScoobyMordida mordida = scooby.GetComponent<ScoobyMordida>();
            if (mordida == null) mordida = Undo.AddComponent<ScoobyMordida>(scooby.gameObject);
            Undo.RecordObject(mordida, "Aumentar alcance da mordida");
            mordida.distanciaMaxima = 1.70f;
            mordida.alinhamentoMinimo = -.15f;
            mordida.distanciaSoltar = 2.20f;
            mordida.mostrarAjuda = true;
            EditorUtility.SetDirty(mordida);

            ScoobyController controller = scooby.GetComponent<ScoobyController>();
            var so = new SerializedObject(controller);
            SerializedProperty altura = so.FindProperty("alturaPulo");
            altura.floatValue = p.alturaPulo;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(controller);

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = grupo;
            EditorGUIUtility.PingObject(grupo);
            EditorUtility.DisplayDialog("Etapa 28B aplicada",
                "Banco e bau mordiveis agora estao no CHAO DO CORREDOR, na janela correta.\n\n" +
                "G morder/soltar, WASD mover, Espaco pular.\n" +
                "E nao sobe automaticamente proximo da janela.\n" +
                "Salto: " + p.alturaPulo.ToString("F2") + " m\n\n" +
                "Backup: " + backup + "\n\n" +
                "Teste no Play Mode e confirme se ambos chegam aos marcadores.", "OK");
            Close();
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 28B nao aplicada: " + ex);
            Undo.RevertAllDownToGroup(undoGroup);
            EditorUtility.DisplayDialog("Etapa 28B", "Falha na instalacao. Mudancas desfeitas.\nBackup: " + backup + "\nVeja o Console.", "OK");
        }
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int index = path.LastIndexOf('/');
        string parent = path.Substring(0, index);
        if (!AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(index + 1));
    }

    static Material Mat(Color cor)
    {
        EnsureFolder(Materials);
        string path = Materials + "/Etapa28B_" + ColorUtility.ToHtmlStringRGB(cor) + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("Shader Lit nao encontrado.");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject CriarMovel(Transform pai, string nome, Vector3 pos, Vector3 tam,
        string descricao, Bounds corredor, Renderer piso, Color cor)
    {
        GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(obj, "Criar " + nome);
        obj.name = nome;
        obj.transform.SetParent(pai, true);
        obj.transform.position = pos;
        obj.transform.localScale = tam;
        Renderer r = obj.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = Mat(cor);
        Rigidbody rb = Undo.AddComponent<Rigidbody>(obj);
        rb.isKinematic = true;
        rb.useGravity = false;
        rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        ObjetoMordivel mov = Undo.AddComponent<ObjetoMordivel>(obj);
        mov.nomeExibicao = descricao;
        mov.pisoPermitido = piso;
        mov.limiteMinXZ = new Vector2(corredor.min.x + .35f, corredor.min.z + .35f);
        mov.limiteMaxXZ = new Vector2(corredor.max.x - .35f, corredor.max.z - .35f);
        mov.velocidadeMaxima = 4f;
        mov.alcanceMordida = 1.70f;
        return obj;
    }

    static void Adorno(Transform pai, string nome, Vector3 offset, Vector3 tam, Color cor)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar detalhe do movel");
        go.name = nome;
        go.transform.SetParent(pai, true);
        go.transform.position = pai.position + offset;
        go.transform.localScale = new Vector3(tam.x / pai.lossyScale.x,
            tam.y / pai.lossyScale.y, tam.z / pai.lossyScale.z);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = Mat(cor);
        Collider c = go.GetComponent<Collider>();
        if (c != null) Undo.DestroyObjectImmediate(c);
    }

    static void Marcador(Transform pai, string nome, Vector3 destino, float x, float z, Color cor)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar indicador do desafio");
        go.name = nome;
        go.transform.SetParent(pai, true);
        go.transform.position = new Vector3(destino.x, destino.y - (nome.Contains("Banco") ? .14f : .29f) + .009f, destino.z);
        go.transform.localScale = new Vector3(x, .018f, z);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = Mat(cor);
        Collider c = go.GetComponent<Collider>();
        if (c != null) Undo.DestroyObjectImmediate(c);
    }
}
#endif
