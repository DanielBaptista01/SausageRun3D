using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 38C: instalacao segura da casinha com backup.
/// E independente dos tipos GameManager/Casinha no momento da compilacao;
/// as referencias de gameplay sao validadas em tempo de instalacao.
/// </summary>
public sealed class SausageRun38C_Instalador : EditorWindow
{
    private Renderer chaoCorredor;
    private Transform scooby;
    private MonoBehaviour gerenciador;
    private Vector3 posicao;
    private bool encontrada;
    private bool manual;
    private Vector2 posicaoXZ;
    private Vector2 scroll;
    private string mensagem = "Clique em DETECTAR REFERENCIAS.";

    public static void Abrir(bool diagnostico = false)
    {
        var janela = GetWindow<SausageRun38C_Instalador>("Etapa 38C - Casinha");
        janela.minSize = new Vector2(510f, 480f);
        janela.Show();
        if (diagnostico) janela.Diagnosticar(true);
    }

    private void OnEnable()
    {
        Detectar();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("ETAPA 38C - CASINHA DO SCOOBY", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Casinha no Chao_Corredor: spawn do Scooby e vitoria apenas quando voltar com a bolinha para DENTRO da casinha. Nao altera sala, obstaculos ou biscoitos.", MessageType.Info);

        EditorGUILayout.Space(6);
        chaoCorredor = (Renderer)EditorGUILayout.ObjectField("Chao_Corredor", chaoCorredor, typeof(Renderer), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        gerenciador = (MonoBehaviour)EditorGUILayout.ObjectField("SausageRunGameManager", gerenciador, typeof(MonoBehaviour), true);

        if (GUILayout.Button("DETECTAR REFERENCIAS", GUILayout.Height(28))) Detectar();
        if (GUILayout.Button("DIAGNOSTICAR ETAPA 38", GUILayout.Height(25))) Diagnosticar(true);
        EditorGUILayout.Space(8);

        manual = EditorGUILayout.ToggleLeft("Escolher manualmente o centro X/Z da casinha", manual);
        if (manual)
            posicaoXZ = EditorGUILayout.Vector2Field("Centro (X, Z)", posicaoXZ);
        else if (encontrada)
            EditorGUILayout.Vector3Field("Posicao sugerida", posicao);
        else
            EditorGUILayout.HelpBox("Nao encontrei espaco livre. Ative a posicao manual ou mova obstaculos antes de instalar.", MessageType.Warning);

        EditorGUILayout.HelpBox(mensagem, MessageType.None);

        bool pronto = chaoCorredor != null && scooby != null && gerenciador != null && (manual || encontrada);
        using (new EditorGUI.DisabledScope(!pronto))
        {
            if (GUILayout.Button("CRIAR BACKUP E APLICAR ETAPA 38", GUILayout.Height(42))) Aplicar();
        }

        if (!pronto)
            EditorGUILayout.HelpBox("Selecione o piso, Scooby, o GameManager e uma posicao valida.", MessageType.Warning);

        EditorGUILayout.Space(10);
        EditorGUILayout.HelpBox("Depois de instalar, mova apenas o objeto raiz '38_CasinhaScooby_Corredor'. O ponto de spawn e a area de vitoria acompanham a casinha.", MessageType.Info);
        EditorGUILayout.EndScrollView();
    }

    private void Detectar()
    {
        chaoCorredor = null;
        Renderer[] renderers = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Renderer r in renderers)
            if (r != null && r.name == "Chao_Corredor" && r.gameObject.scene.IsValid())
            { chaoCorredor = r; break; }
        if (chaoCorredor == null)
            foreach (Renderer r in renderers)
                if (r != null && r.name.Contains("Chao_Corredor") && r.gameObject.scene.IsValid())
                { chaoCorredor = r; break; }

        GameObject g = GameObject.Find("Scooby");
        scooby = g != null ? g.transform : null;
        gerenciador = ProcurarComponente("SausageRunGameManager");
        encontrada = CalcularPosicao(out posicao);
        if (encontrada) posicaoXZ = new Vector2(posicao.x, posicao.z);
        mensagem = "Piso: " + (chaoCorredor != null ? chaoCorredor.name : "AUSENTE") +
                   " | Scooby: " + (scooby != null ? "OK" : "AUSENTE") +
                   " | GameManager: " + (gerenciador != null ? "OK" : "AUSENTE") +
                   " | Area livre: " + (encontrada ? "SIM" : "NAO");
        Repaint();
    }

    private static MonoBehaviour ProcurarComponente(string nomeTipo)
    {
        MonoBehaviour[] componentes = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (MonoBehaviour c in componentes)
            if (c != null && c.GetType().Name == nomeTipo && c.gameObject.scene.IsValid()) return c;
        return null;
    }

    private static Type LocalizarTipo(string nome)
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t = assembly.GetType(nome, false);
            if (t != null) return t;
        }
        return null;
    }

    private static FieldInfo Campo(Type tipo, string nome)
    {
        return tipo.GetField(nome, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }

    private bool ConferirIntegracao(out string erro)
    {
        erro = null;
        if (gerenciador == null || gerenciador.GetType().Name != "SausageRunGameManager")
        { erro = "GameManager invalido. Selecione o componente SausageRunGameManager na cena."; return false; }
        Type casinha = LocalizarTipo("CasinhaScoobyObjetivo");
        if (casinha == null || !typeof(MonoBehaviour).IsAssignableFrom(casinha))
        { erro = "CasinhaScoobyObjetivo.cs nao foi compilado. Verifique o Console e o arquivo Assets/_SausageRun3D/Scripts/Game/CasinhaScoobyObjetivo.cs."; return false; }
        Type tipo = gerenciador.GetType();
        FieldInfo fExigir = Campo(tipo, "exigirCasinhaParaVencer");
        FieldInfo fCasinha = Campo(tipo, "casinhaScooby");
        if (fExigir == null || fExigir.FieldType != typeof(bool) || fCasinha == null || !fCasinha.FieldType.IsAssignableFrom(casinha))
        { erro = "SausageRunGameManager nao possui os campos da Etapa 38. Substitua a versao antiga pela que acompanha o ZIP (faca backup antes)."; return false; }
        if (tipo.GetMethod("TentarVencerNaCasinha", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) == null)
        { erro = "SausageRunGameManager nao possui TentarVencerNaCasinha. Instale o script da Etapa 38 incluido no ZIP."; return false; }
        return true;
    }

    private void Diagnosticar(bool popup)
    {
        string erro;
        bool ok = ConferirIntegracao(out erro);
        string texto = "Editor: carregado.\n" +
            "Piso: " + (chaoCorredor != null ? chaoCorredor.name : "NAO DETECTADO") + "\n" +
            "Scooby: " + (scooby != null ? "OK" : "NAO DETECTADO") + "\n" +
            "GameManager: " + (gerenciador != null ? gerenciador.GetType().Name : "NAO DETECTADO") + "\n" +
            "Integracao: " + (ok ? "OK" : "FALHOU - " + erro) + "\n" +
            "Posicao automatica: " + (encontrada ? "OK" : "sem espaco livre") + "\n" +
            "Cena: " + SceneManager.GetActiveScene().path;
        Debug.Log("[Etapa 38C] " + texto);
        mensagem = texto;
        if (popup) EditorUtility.DisplayDialog("Diagnostico Etapa 38C", texto, "OK");
        Repaint();
    }

    private bool CalcularPosicao(out Vector3 resultado)
    {
        resultado = Vector3.zero;
        if (chaoCorredor == null) return false;
        Bounds b = chaoCorredor.bounds;
        if (b.size.x < 2.15f || b.size.z < 2.13f) return false;
        float[] fx = { 0.50f, 0.30f, 0.70f, 0.40f, 0.60f, 0.20f, 0.80f };
        float[] fz = { 0.28f, 0.40f, 0.55f, 0.70f };
        foreach (float z in fz)
        foreach (float x in fx)
        {
            Vector3 p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, x), b.max.y, Mathf.Lerp(b.min.z, b.max.z, z));
            if (DentroDoPiso(b, p) && AreaLivre(p)) { resultado = p; return true; }
        }
        return false;
    }

    private static bool DentroDoPiso(Bounds b, Vector3 p)
    {
        return p.x - 0.99f > b.min.x + 0.04f && p.x + 0.99f < b.max.x - 0.04f &&
               p.z - 0.99f > b.min.z + 0.04f && p.z + 0.99f < b.max.z - 0.04f;
    }

    private bool AreaLivre(Vector3 p)
    {
        Bounds regiao = new Bounds(p + Vector3.up * 0.73f, new Vector3(1.94f, 1.43f, 1.94f));
        Collider[] colliders = UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (Collider c in colliders)
        {
            if (c == null || !c.enabled || c.isTrigger || !c.gameObject.scene.IsValid()) continue;
            if (chaoCorredor != null && (c.transform == chaoCorredor.transform || c.transform.IsChildOf(chaoCorredor.transform))) continue;
            if (scooby != null && (c.transform == scooby || c.transform.IsChildOf(scooby))) continue;
            if (c.transform.root.name == "38_CasinhaScooby_Corredor") continue;
            if (c.bounds.max.y <= p.y + 0.06f) continue;
            if (regiao.Intersects(c.bounds)) return false;
        }
        return true;
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying)
        { EditorUtility.DisplayDialog("Etapa 38C", "Saia do Play Mode antes de aplicar.", "OK"); return; }
        string erro;
        if (!ConferirIntegracao(out erro))
        { EditorUtility.DisplayDialog("Etapa 38C - integracao", erro, "OK"); return; }
        if (chaoCorredor == null || scooby == null)
        { EditorUtility.DisplayDialog("Etapa 38C", "Nao foi possivel encontrar piso ou Scooby.", "OK"); return; }
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("Etapa 38C", "Salve sua cena antes de instalar.", "OK"); return; }
        GameObject anterior = GameObject.Find("38_CasinhaScooby_Corredor");
        if (anterior != null)
        {
            Selection.activeGameObject = anterior;
            EditorGUIUtility.PingObject(anterior);
            EditorUtility.DisplayDialog("Etapa 38C", "A casinha ja existe. Ela foi selecionada; nenhum objeto duplicado foi criado.", "OK");
            return;
        }
        Vector3 destino = manual ? new Vector3(posicaoXZ.x, chaoCorredor.bounds.max.y, posicaoXZ.y) : posicao;
        if (!DentroDoPiso(chaoCorredor.bounds, destino))
        { EditorUtility.DisplayDialog("Etapa 38C", "A casinha ficaria fora de Chao_Corredor. Ajuste X/Z.", "OK"); return; }
        if (!AreaLivre(destino) && !EditorUtility.DisplayDialog("Etapa 38C", "Ha colisoes com outros objetos nesta posicao. Deseja continuar assim mesmo?", "Continuar", "Cancelar")) return;
        if (!EditorUtility.DisplayDialog("Etapa 38C", "Sera criado um BACKUP antes de alterar a cena. Instalar casinha, spawn e objetivo de vitoria?", "Instalar", "Cancelar")) return;

        string backup = BackupCena(cena);
        if (string.IsNullOrEmpty(backup)) return;
        try
        {
            GameObject casa = new GameObject("38_CasinhaScooby_Corredor");
            Undo.RegisterCreatedObjectUndo(casa, "Criar casinha do Scooby");
            casa.transform.position = destino;
            CriarModelo(casa.transform);

            GameObject spawn = new GameObject("Spawn_Scooby");
            Undo.RegisterCreatedObjectUndo(spawn, "Criar spawn Scooby");
            spawn.transform.SetParent(casa.transform, false);
            spawn.transform.localPosition = new Vector3(0f, 0.10f, -0.30f);
            spawn.transform.localRotation = Quaternion.identity;

            Type tipoObjetivo = LocalizarTipo("CasinhaScoobyObjetivo");
            Component objetivo = Undo.AddComponent(casa, tipoObjetivo);
            DefinirCampo(objetivo, "scooby", scooby);
            DefinirCampo(objetivo, "pontoSpawn", spawn.transform);
            DefinirCampo(objetivo, "jogo", gerenciador);
            DefinirCampo(objetivo, "reposicionarScoobyNoInicio", true);

            Undo.RecordObject(gerenciador, "Atualizar vitoria para casinha");
            DefinirCampo(gerenciador, "exigirCasinhaParaVencer", true);
            DefinirCampo(gerenciador, "casinhaScooby", objetivo);
            EditorUtility.SetDirty(gerenciador);

            Undo.RecordObject(scooby, "Atualizar spawn Scooby");
            CharacterController cc = scooby.GetComponent<CharacterController>();
            bool ativo = cc != null && cc.enabled;
            if (ativo) cc.enabled = false;
            scooby.SetPositionAndRotation(spawn.transform.position, spawn.transform.rotation);
            if (ativo) cc.enabled = true;
            EditorUtility.SetDirty(scooby);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Selection.activeGameObject = casa;
            EditorGUIUtility.PingObject(casa);
            EditorUtility.DisplayDialog("Etapa 38C instalada", "Casinha criada no corredor; Scooby inicia dentro dela. Vitoria: coletar 5 biscoitos, pegar bolinha e entrar na casinha.\n\nBackup: " + backup, "OK");
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Erro na Etapa 38C", "Nao foi possivel concluir. Confira o Console e recupere o backup se necessario.\n" + e.Message + "\n\nBackup: " + backup, "OK");
        }
    }

    private static void DefinirCampo(Component componente, string nome, object valor)
    {
        FieldInfo campo = Campo(componente.GetType(), nome);
        if (campo == null) throw new MissingFieldException(componente.GetType().Name, nome);
        campo.SetValue(componente, valor);
        EditorUtility.SetDirty(componente);
    }

    private static string BackupCena(Scene cena)
    {
        try
        {
            EditorSceneManager.SaveScene(cena);
            string pasta = "Assets/_SausageRun3D/Backups";
            Directory.CreateDirectory(pasta);
            string destino = pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_Antes_Etapa38C_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            AssetDatabase.Refresh();
            if (!AssetDatabase.CopyAsset(cena.path, destino)) throw new IOException("Falha ao copiar a cena.");
            AssetDatabase.SaveAssets();
            return destino;
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog("Etapa 38C", "Erro ao gerar backup; nada foi modificado.\n" + ex.Message, "OK");
            return null;
        }
    }

    private static void CriarModelo(Transform raiz)
    {
        Material madeira = Material("38C_Madeira", new Color(0.69f, 0.43f, 0.24f));
        Material escuro = Material("38C_Interior", new Color(0.39f, 0.27f, 0.21f));
        Material telha = Material("38C_Telhado", new Color(0.57f, 0.19f, 0.14f));
        Material detalhe = Material("38C_Detalhes", new Color(0.87f, 0.72f, 0.43f));
        Material placa = Material("38C_Placa", new Color(0.28f, 0.20f, 0.16f));
        Cubo(raiz, "Piso_Interno", new Vector3(0f, 0.04f, 0f), new Vector3(1.85f, 0.08f, 1.77f), escuro);
        Cubo(raiz, "Parede_Fundo", new Vector3(0f, 0.57f, -0.83f), new Vector3(1.85f, 1.08f, 0.12f), madeira);
        Cubo(raiz, "Parede_Esquerda", new Vector3(-0.85f, 0.57f, 0f), new Vector3(0.12f, 1.08f, 1.77f), madeira);
        Cubo(raiz, "Parede_Direita", new Vector3(0.85f, 0.57f, 0f), new Vector3(0.12f, 1.08f, 1.77f), madeira);
        Cubo(raiz, "Frente_Esquerda", new Vector3(-0.66f, 0.44f, 0.83f), new Vector3(0.39f, 0.82f, 0.12f), madeira);
        Cubo(raiz, "Frente_Direita", new Vector3(0.66f, 0.44f, 0.83f), new Vector3(0.39f, 0.82f, 0.12f), madeira);
        Cubo(raiz, "Frente_Acima_Entrada", new Vector3(0f, 0.99f, 0.83f), new Vector3(1.82f, 0.19f, 0.12f), madeira);
        Cubo(raiz, "Telhado_Esquerdo", new Vector3(-0.46f, 1.26f, 0f), new Vector3(1.10f, 0.12f, 2.04f), telha, 19f);
        Cubo(raiz, "Telhado_Direito", new Vector3(0.46f, 1.26f, 0f), new Vector3(1.10f, 0.12f, 2.04f), telha, -19f);
        Cubo(raiz, "Placa_Scooby", new Vector3(0f, 1.035f, 0.922f), new Vector3(0.78f, 0.19f, 0.05f), placa, 0f, false);
        GameObject texto = new GameObject("Nome_SCOOBY");
        Undo.RegisterCreatedObjectUndo(texto, "Nome Scooby");
        texto.transform.SetParent(raiz, false);
        texto.transform.localPosition = new Vector3(0f, 0.994f, 0.956f);
        TextMesh t = texto.AddComponent<TextMesh>();
        t.text = "SCOOBY";
        t.fontSize = 80;
        t.characterSize = 0.10f;
        t.anchor = TextAnchor.MiddleCenter;
        t.alignment = TextAlignment.Center;
        t.color = new Color(1f, 0.90f, 0.66f);
        Cubo(raiz, "Osso_Decorativo", new Vector3(0f, 1.55f, 0f), new Vector3(0.24f, 0.07f, 0.08f), detalhe, 0f, false);
    }

    private static void Cubo(Transform pai, string nome, Vector3 pos, Vector3 escala, Material mat, float rotZ = 0f, bool colisao = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        Undo.RegisterCreatedObjectUndo(go, "Criar modelo da casinha");
        go.transform.SetParent(pai, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
        go.transform.localScale = escala;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!colisao) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static Material Material(string nome, Color cor)
    {
        string pasta = "Assets/_SausageRun3D/Materials";
        Directory.CreateDirectory(pasta);
        string caminho = pasta + "/" + nome + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (m != null) return m;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        if (shader == null) throw new InvalidOperationException("Nao foi encontrado shader compativel com os materiais da casinha.");
        m = new Material(shader) { name = nome };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        AssetDatabase.CreateAsset(m, caminho);
        return m;
    }
}
