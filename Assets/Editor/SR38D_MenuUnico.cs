#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Etapa 38D: unico instalador, sem dependencia de outros scripts do projeto.
// Os unicos tipos necessarios na compilacao sao UnityEngine e UnityEditor.
public sealed class SR38D_MenuUnico : EditorWindow
{
    [MenuItem("Sausage Run/38 - Casinha do Scooby (38D)")]
    public static void AbrirNoMenu()
    {
        Abrir();
    }

    [MenuItem("Tools/38D - Casinha do Scooby (alternativo)")]
    public static void AbrirEmTools()
    {
        Abrir();
    }

    [MenuItem("Assets/38D - Diagnosticar casinha", false, 2000)]
    public static void AbrirPelosAssets()
    {
        Abrir();
    }

    private static void Abrir()
    {
        SR38D_MenuUnico janela = GetWindow<SR38D_MenuUnico>("38D - Casinha do Scooby");
        janela.minSize = new Vector2(480f, 440f);
        janela.Detectar();
        janela.Show();
    }

    private Renderer piso;
    private Transform jogador;
    private MonoBehaviour gameManager;
    private Vector3 posicaoProposta;
    private Vector2 coordenadaManual;
    private bool encontrado;
    private bool usarPosicaoManual;
    private Vector2 scroll;

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("38D - CASINHA DO SCOOBY", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Instalador unico. Gera apenas a casinha no corredor, cria o spawn e liga a vitoria ao retorno com a bolinha. Nenhum movel da sala sera reconstruido.", MessageType.Info);
        EditorGUILayout.Space(8);
        piso = (Renderer)EditorGUILayout.ObjectField("Chao_Corredor", piso, typeof(Renderer), true);
        jogador = (Transform)EditorGUILayout.ObjectField("Scooby", jogador, typeof(Transform), true);
        gameManager = (MonoBehaviour)EditorGUILayout.ObjectField("GameManager", gameManager, typeof(MonoBehaviour), true);

        if (GUILayout.Button("DETECTAR REFERENCIAS", GUILayout.Height(32))) Detectar();
        if (GUILayout.Button("DIAGNOSTICAR INSTALACAO", GUILayout.Height(26))) Diagnosticar();

        usarPosicaoManual = EditorGUILayout.ToggleLeft("Definir centro X / Z manualmente", usarPosicaoManual);
        if (usarPosicaoManual) coordenadaManual = EditorGUILayout.Vector2Field("Centro (X / Z)", coordenadaManual);
        else if (encontrado) EditorGUILayout.Vector3Field("Posicao livre encontrada", posicaoProposta);
        else EditorGUILayout.HelpBox("Nenhuma area livre encontrada automaticamente. Voce pode usar a posicao manual, desde que esteja no corredor.", MessageType.Warning);

        bool pronto = piso != null && jogador != null && gameManager != null && (encontrado || usarPosicaoManual);
        using (new EditorGUI.DisabledScope(!pronto))
        {
            if (GUILayout.Button("CRIAR BACKUP E INSTALAR CASINHA + SPAWN + VITORIA", GUILayout.Height(44)))
                Instalar();
        }
        if (!pronto) EditorGUILayout.HelpBox("Preencha as referencias e escolha um ponto valido.", MessageType.Warning);
        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox("Se os comandos 38D nao aparecerem apos instalar os arquivos: abra Window > General > Console, desmarque Collapse e corrija o PRIMEIRO erro vermelho CS....", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static Transform LocalizarPorNome(string nome)
    {
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t != null && t.gameObject.scene.IsValid() && t.name == nome)
                return t;
        return null;
    }

    private void Detectar()
    {
        piso = null;
        Renderer[] todos = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Renderer r in todos)
            if (r != null && r.gameObject.scene.IsValid() && r.name == "Chao_Corredor")
            { piso = r; break; }
        if (piso == null)
            foreach (Renderer r in todos)
                if (r != null && r.gameObject.scene.IsValid() && r.name.Contains("Chao_Corredor"))
                { piso = r; break; }

        jogador = LocalizarPorNome("Scooby");
        gameManager = ComponentePorNome("SausageRunGameManager");
        encontrado = EncontrarPosicao(out posicaoProposta);
        if (encontrado) coordenadaManual = new Vector2(posicaoProposta.x, posicaoProposta.z);
        Repaint();
    }

    private static MonoBehaviour ComponentePorNome(string tipo)
    {
        foreach (MonoBehaviour b in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (b != null && b.gameObject.scene.IsValid() && b.GetType().Name == tipo)
                return b;
        return null;
    }

    private static Type TipoPorNome(string nome)
    {
        foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = a.GetType(nome, false);
            if (t != null) return t;
        }
        return null;
    }

    private void Diagnosticar()
    {
        Detectar();
        Type componente = TipoPorNome("SR38D_CasinhaObjetivo");
        MethodInfo vitoria = gameManager == null ? null : gameManager.GetType().GetMethod(
            "ConcluirPartida", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        string msg = "Piso: " + (piso == null ? "NAO" : piso.name) +
            "\nScooby: " + (jogador == null ? "NAO" : jogador.name) +
            "\nGameManager: " + (gameManager == null ? "NAO" : gameManager.GetType().Name) +
            "\nComponente 38D: " + (componente == null ? "NAO COMPILADO" : "OK") +
            "\nMetodo de vitoria: " + (vitoria == null ? "NAO ENCONTRADO" : "OK") +
            "\nArea livre: " + (encontrado ? "SIM" : "NAO") +
            "\nCena: " + SceneManager.GetActiveScene().path;
        Debug.Log("[38D] " + msg);
        EditorUtility.DisplayDialog("Diagnostico 38D", msg, "OK");
    }

    private bool EncontrarPosicao(out Vector3 resultado)
    {
        resultado = Vector3.zero;
        if (piso == null) return false;
        Bounds p = piso.bounds;
        if (p.size.x < 1.90f || p.size.z < 1.90f) return false;
        float[] fx = { 0.18f, 0.82f, 0.30f, 0.70f, 0.50f, 0.40f, 0.60f };
        float[] fz = { 0.48f, 0.60f, 0.35f, 0.70f, 0.25f };
        foreach (float z in fz)
            foreach (float x in fx)
            {
                Vector3 candidato = new Vector3(Mathf.Lerp(p.min.x, p.max.x, x), p.max.y,
                    Mathf.Lerp(p.min.z, p.max.z, z));
                if (CabeNoPiso(candidato) && AreaLivre(candidato))
                { resultado = candidato; return true; }
            }
        return false;
    }

    private bool CabeNoPiso(Vector3 candidato)
    {
        if (piso == null) return false;
        Bounds b = piso.bounds;
        const float raio = 0.88f;
        return candidato.x - raio > b.min.x && candidato.x + raio < b.max.x &&
               candidato.z - raio > b.min.z && candidato.z + raio < b.max.z;
    }

    private bool AreaLivre(Vector3 pos)
    {
        Bounds volume = new Bounds(pos + Vector3.up * 0.77f, new Vector3(1.65f, 1.45f, 1.65f));
        Collider[] todos = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Collider c in todos)
        {
            if (c == null || !c.enabled || c.isTrigger || !c.gameObject.scene.IsValid()) continue;
            if (piso != null && (c.transform == piso.transform || c.transform.IsChildOf(piso.transform))) continue;
            if (jogador != null && (c.transform == jogador || c.transform.IsChildOf(jogador))) continue;
            if (c.bounds.max.y <= pos.y + 0.04f) continue;
            if (volume.Intersects(c.bounds)) return false;
        }
        return true;
    }

    private static Material CriarMaterial(string nome, Color cor)
    {
        string pasta = "Assets/_SausageRun3D/Materials";
        Directory.CreateDirectory(pasta);
        string caminho = pasta + "/38D_" + nome + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (m != null) return m;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) throw new InvalidOperationException("Shader compativel nao encontrado.");
        m = new Material(shader);
        m.name = "38D_" + nome;
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        AssetDatabase.CreateAsset(m, caminho);
        return m;
    }

    private static void Bloco(Transform raiz, string nome, Vector3 pos, Vector3 tamanho, Material material, float giroZ = 0f)
    {
        GameObject objeto = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(objeto, "Criar casinha 38D");
        objeto.name = nome;
        objeto.transform.SetParent(raiz, false);
        objeto.transform.localPosition = pos;
        objeto.transform.localRotation = Quaternion.Euler(0f, 0f, giroZ);
        objeto.transform.localScale = tamanho;
        objeto.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static void CriarCasinha(Transform raiz)
    {
        Material madeira = CriarMaterial("Madeira", new Color(0.64f, 0.38f, 0.22f));
        Material interior = CriarMaterial("Interior", new Color(0.32f, 0.22f, 0.16f));
        Material telha = CriarMaterial("Telha", new Color(0.59f, 0.19f, 0.15f));
        Material placa = CriarMaterial("Placa", new Color(0.22f, 0.17f, 0.15f));
        Bloco(raiz, "PisoInterno", new Vector3(0f, 0.045f, 0f), new Vector3(1.55f, 0.09f, 1.60f), interior);
        Bloco(raiz, "ParedeTraseira", new Vector3(0f, 0.65f, -0.76f), new Vector3(1.65f, 1.14f, 0.10f), madeira);
        Bloco(raiz, "ParedeEsquerda", new Vector3(-0.77f, 0.65f, 0f), new Vector3(0.10f, 1.14f, 1.60f), madeira);
        Bloco(raiz, "ParedeDireita", new Vector3(0.77f, 0.65f, 0f), new Vector3(0.10f, 1.14f, 1.60f), madeira);
        Bloco(raiz, "FrenteEsquerda", new Vector3(-0.62f, 0.54f, 0.76f), new Vector3(0.40f, 0.92f, 0.10f), madeira);
        Bloco(raiz, "FrenteDireita", new Vector3(0.62f, 0.54f, 0.76f), new Vector3(0.40f, 0.92f, 0.10f), madeira);
        Bloco(raiz, "FrenteSuperior", new Vector3(0f, 1.07f, 0.76f), new Vector3(1.60f, 0.16f, 0.10f), madeira);
        Bloco(raiz, "TetoInclinadoEsquerdo", new Vector3(-0.44f, 1.35f, 0f), new Vector3(1.08f, 0.11f, 1.84f), telha, 23f);
        Bloco(raiz, "TetoInclinadoDireito", new Vector3(0.44f, 1.35f, 0f), new Vector3(1.08f, 0.11f, 1.84f), telha, -23f);
        Bloco(raiz, "PlacaSCOOBY", new Vector3(0f, 1.075f, 0.83f), new Vector3(0.82f, 0.16f, 0.05f), placa);
        GameObject legenda = new GameObject("Texto_SCOOBY");
        Undo.RegisterCreatedObjectUndo(legenda, "Criar nome Scooby");
        legenda.transform.SetParent(raiz, false);
        legenda.transform.localPosition = new Vector3(0f, 1.04f, 0.86f);
        TextMesh texto = legenda.AddComponent<TextMesh>();
        texto.text = "SCOOBY";
        texto.fontSize = 56;
        texto.characterSize = 0.095f;
        texto.anchor = TextAnchor.MiddleCenter;
        texto.alignment = TextAlignment.Center;
        texto.color = new Color(1f, 0.91f, 0.68f);
    }

    private static string FazerBackup(Scene cena)
    {
        if (string.IsNullOrEmpty(cena.path)) return null;
        EditorSceneManager.SaveScene(cena);
        string pasta = "Assets/_SausageRun3D/Backups";
        Directory.CreateDirectory(pasta);
        string nome = Path.GetFileNameWithoutExtension(cena.path) + "_Antes38D_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
        AssetDatabase.Refresh();
        string destino = pasta + "/" + nome;
        if (!AssetDatabase.CopyAsset(cena.path, destino)) return null;
        AssetDatabase.SaveAssets();
        return destino;
    }

    private static void DefinirCampoSeExistir(MonoBehaviour alvo, string nome, object valor)
    {
        if (alvo == null) return;
        FieldInfo f = alvo.GetType().GetField(nome, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (f == null || !f.FieldType.IsInstanceOfType(valor)) return;
        f.SetValue(alvo, valor);
        EditorUtility.SetDirty(alvo);
    }

    private void Instalar()
    {
        if (EditorApplication.isPlaying)
        { EditorUtility.DisplayDialog("38D", "Saia do Play Mode.", "OK"); return; }
        Type componente = TipoPorNome("SR38D_CasinhaObjetivo");
        if (componente == null || !typeof(MonoBehaviour).IsAssignableFrom(componente))
        { EditorUtility.DisplayDialog("38D", "SR38D_CasinhaObjetivo.cs nao compilou. Confira o Console.", "OK"); return; }
        if (gameManager == null || gameManager.GetType().GetMethod("ConcluirPartida", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public) == null)
        { EditorUtility.DisplayDialog("38D", "GameManager sem metodo ConcluirPartida. A vitoria nao pode ser integrada sem conferir o codigo.", "OK"); return; }
        if (piso == null || jogador == null)
        { EditorUtility.DisplayDialog("38D", "Faltam piso do corredor e Scooby.", "OK"); return; }
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("38D", "Salve a cena Sala antes de instalar.", "OK"); return; }
        Transform existente = LocalizarPorNome("38_CasinhaScooby_Corredor");
        if (existente != null)
        {
            Selection.activeTransform = existente;
            EditorGUIUtility.PingObject(existente);
            EditorUtility.DisplayDialog("38D", "A casinha ja existe. Selecionei o objeto; nada foi duplicado.", "OK");
            return;
        }

        Vector3 pos = usarPosicaoManual ? new Vector3(coordenadaManual.x, piso.bounds.max.y, coordenadaManual.y) : posicaoProposta;
        if (!CabeNoPiso(pos))
        { EditorUtility.DisplayDialog("38D", "Esta posicao coloca a casinha fora do corredor. Ajuste X/Z.", "OK"); return; }
        if (!AreaLivre(pos))
        { EditorUtility.DisplayDialog("38D", "Esta posicao colide com outro objeto. Escolha uma area livre no corredor.", "OK"); return; }
        if (!EditorUtility.DisplayDialog("38D", "Criar backup e instalar a casinha na posicao selecionada?", "Instalar", "Cancelar")) return;
        string backup = FazerBackup(cena);
        if (string.IsNullOrEmpty(backup))
        { EditorUtility.DisplayDialog("38D", "Nao consegui criar o backup. A cena nao foi alterada.", "OK"); return; }

        try
        {
            GameObject casa = new GameObject("38_CasinhaScooby_Corredor");
            Undo.RegisterCreatedObjectUndo(casa, "Criar casinha Scooby 38D");
            casa.transform.position = pos;
            CriarCasinha(casa.transform);

            GameObject ponto = new GameObject("Spawn_Scooby");
            Undo.RegisterCreatedObjectUndo(ponto, "Criar spawn da casinha");
            ponto.transform.SetParent(casa.transform, false);
            ponto.transform.localPosition = new Vector3(0f, 0.12f, 0.05f);
            ponto.transform.localRotation = Quaternion.identity;

            Component objetivo = Undo.AddComponent(casa, componente);
            Type classe = objetivo.GetType();
            classe.GetField("pontoSpawn").SetValue(objetivo, ponto.transform);
            classe.GetField("scooby").SetValue(objetivo, jogador);

            Undo.RecordObject(gameManager, "Mudar vitoria para casinha");
            // Evita que o GameManager antigo declare vitoria apenas por voltar ao corredor.
            // Mantemos os scripts originais sem sobrescrever arquivos.
            DefinirCampoSeExistir(gameManager, "zMinimoDoCorredor", 100000f);
            DefinirCampoSeExistir(gameManager, "exigirCasinhaParaVencer", true);

            Undo.RecordObject(jogador, "Definir ponto inicial na casinha");
            CharacterController cc = jogador.GetComponent<CharacterController>();
            bool ativo = cc != null && cc.enabled;
            if (ativo) cc.enabled = false;
            jogador.SetPositionAndRotation(ponto.transform.position, ponto.transform.rotation);
            if (ativo) cc.enabled = true;

            EditorUtility.SetDirty(objetivo);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Selection.activeGameObject = casa;
            EditorGUIUtility.PingObject(casa);
            EditorUtility.DisplayDialog("38D instalado", "Casinha criada no corredor. Scooby iniciara nela. A vitoria exige trazer a bolinha de volta ao interior da casinha.\n\nBackup: " + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("38D - Erro", "Falha ao montar a casinha. Recupere o backup antes de tentar de novo.\n" + ex.Message + "\nBackup: " + backup, "OK");
        }
    }
}
#endif
