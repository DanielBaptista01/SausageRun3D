#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 38: adiciona casinha ao piso real do corredor, transforma-a em spawn
/// e vincula a area interna ao GameManager para substituir a vitoria antiga.
/// Nao recria sala, corredor, moveis, biscoitos ou bolinha.
/// </summary>
public class SausageRunEtapa38_CasinhaScooby : EditorWindow
{
    private Renderer piso;
    private Transform scooby;
    private SausageRunGameManager jogo;
    private Vector3 posicaoSugerida;
    private bool posicaoCalculada;
    private bool usarPosicaoManual;
    private Vector2 posicaoManualXZ;
    private string aviso = "Clique em Detectar e Calcular Posicao.";

    [MenuItem("Sausage Run/38 - Casinha do Scooby: spawn e vitoria")]
    public static void Abrir()
    {
        GetWindow<SausageRunEtapa38_CasinhaScooby>("Etapa 38 - Casinha").minSize = new Vector2(470, 455);
    }

    private void OnEnable()
    {
        Detectar();
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox(
            "CRIA APENAS UMA CASINHA no corredor. Scooby inicia dentro dela. " +
            "Depois dos cinco biscoitos, a bolinha deve ser levada para dentro " +
            "da casinha para vencer. Voltar ao corredor nao vence mais.", MessageType.Info);

        EditorGUILayout.Space(8);
        piso = (Renderer)EditorGUILayout.ObjectField("Piso Chao_Corredor", piso, typeof(Renderer), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        jogo = (SausageRunGameManager)EditorGUILayout.ObjectField("SausageRunGameManager", jogo, typeof(SausageRunGameManager), true);

        if (GUILayout.Button("DETECTAR REFERENCIAS E ESPACO LIVRE", GUILayout.Height(30)))
            Detectar();

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Posicao da casinha", EditorStyles.boldLabel);
        usarPosicaoManual = EditorGUILayout.Toggle("Escolher posicao X/Z manual", usarPosicaoManual);
        if (usarPosicaoManual)
            posicaoManualXZ = EditorGUILayout.Vector2Field("Centro da casinha (X,Z)", posicaoManualXZ);
        else if (posicaoCalculada)
            EditorGUILayout.Vector3Field("Posicao sugerida (mundo)", posicaoSugerida);
        else
            EditorGUILayout.HelpBox("Nenhuma posicao livre foi encontrada. Marque a opcao manual e escolha X/Z dentro do corredor.", MessageType.Warning);

        EditorGUILayout.HelpBox(aviso, MessageType.None);

        if (piso != null && scooby != null && jogo != null && (posicaoCalculada || usarPosicaoManual))
        {
            if (GUILayout.Button("CRIAR BACKUP E INSTALAR CASINHA + SPAWN + VITORIA", GUILayout.Height(45)))
                Instalar();
        }
        else
            EditorGUILayout.HelpBox("Preencha as tres referencias e escolha uma posicao antes de instalar.", MessageType.Warning);

        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "A casinha e um objeto raiz independente chamado 38_CasinhaScooby_Corredor. " +
            "Para muda-la depois, mova/rotacione o objeto raiz: a area de vitoria " +
            "e o spawn acompanham automaticamente. Abertura frontal voltada para a sala (+Z).",
            MessageType.Info);
    }

    private void Detectar()
    {
        piso = ProcurarPiso();
        GameObject scoobyGo = GameObject.Find("Scooby");
        scooby = scoobyGo != null ? scoobyGo.transform : null;
        jogo = UnityEngine.Object.FindFirstObjectByType<SausageRunGameManager>();
        posicaoCalculada = EncontrarPosicao(out posicaoSugerida);
        if (posicaoCalculada)
            posicaoManualXZ = new Vector2(posicaoSugerida.x, posicaoSugerida.z);

        aviso = "Piso: " + (piso != null ? piso.name : "NAO ENCONTRADO") +
                " | Scooby: " + (scooby != null ? "OK" : "NAO ENCONTRADO") +
                " | Gerenciador: " + (jogo != null ? "OK" : "NAO ENCONTRADO") +
                (posicaoCalculada ? " | Area livre encontrada" : " | Nao foi possivel achar area livre automaticamente");
        Repaint();
    }

    private static Renderer ProcurarPiso()
    {
        Renderer alternativa = null;
        foreach (Renderer r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (r.name == "Chao_Corredor") return r;
            if (alternativa == null && r.name.Contains("Chao_Corredor")) alternativa = r;
        }
        return alternativa;
    }

    private bool EncontrarPosicao(out Vector3 posicao)
    {
        posicao = Vector3.zero;
        if (piso == null) return false;
        Bounds pisoB = piso.bounds;
        if (pisoB.size.x < 2.5f || pisoB.size.z < 2.3f) return false;

        float y = pisoB.max.y;
        float z = pisoB.min.z + 1.12f;
        float[] fracoes = { 0.28f, 0.39f, 0.50f, 0.61f, 0.72f, 0.18f, 0.82f };
        float[] recuosZ = { 0f, 0.30f, -0.22f };
        foreach (float dz in recuosZ)
        foreach (float t in fracoes)
        {
            float x = Mathf.Lerp(pisoB.min.x, pisoB.max.x, t);
            Vector3 c = new Vector3(x, y, z + dz);
            if (!CaberaNoPiso(pisoB, c)) continue;
            if (!AreaLivre(c)) continue;
            posicao = c;
            return true;
        }
        return false;
    }

    private bool CaberaNoPiso(Bounds bounds, Vector3 c)
    {
        const float meiaLargura = 0.96f;
        const float meiaProfundidade = 0.94f;
        return c.x - meiaLargura >= bounds.min.x + 0.10f &&
               c.x + meiaLargura <= bounds.max.x - 0.10f &&
               c.z - meiaProfundidade >= bounds.min.z + 0.10f &&
               c.z + meiaProfundidade <= bounds.max.z - 0.10f;
    }

    private bool AreaLivre(Vector3 posicao)
    {
        Bounds volume = new Bounds(posicao + Vector3.up * 0.62f, new Vector3(1.93f, 1.20f, 1.86f));
        foreach (Collider c in UnityEngine.Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (c == null || !c.enabled || c.isTrigger) continue;
            if (scooby != null && (c.transform == scooby || c.transform.IsChildOf(scooby))) continue;
            if (c.GetComponentInParent<CasinhaScoobyObjetivo>() != null) continue;
            if (c.transform == piso.transform) continue;
            // Superficies horizontais abaixo do piso nao obstruem a casinha.
            if (c.bounds.max.y <= posicao.y + 0.10f) continue;
            if (volume.Intersects(c.bounds)) return false;
        }
        return true;
    }

    private void Instalar()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Etapa 38", "Saia do Play Mode antes de continuar.", "OK");
            return;
        }
        if (piso == null || scooby == null || jogo == null) return;

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Etapa 38", "Salve a cena Sala antes de instalar a casinha.", "OK");
            return;
        }

        CasinhaScoobyObjetivo anterior = UnityEngine.Object.FindFirstObjectByType<CasinhaScoobyObjetivo>(FindObjectsInactive.Include);
        if (anterior != null)
        {
            Selection.activeGameObject = anterior.gameObject;
            EditorGUIUtility.PingObject(anterior.gameObject);
            EditorUtility.DisplayDialog("Etapa 38", "Ja existe uma casinha nesta cena. Selecione-a na Hierarchy para mover ou girar; nao criei uma copia.", "OK");
            return;
        }

        Vector3 pos = usarPosicaoManual
            ? new Vector3(posicaoManualXZ.x, piso.bounds.max.y, posicaoManualXZ.y)
            : posicaoSugerida;
        if (!CaberaNoPiso(piso.bounds, pos))
        {
            EditorUtility.DisplayDialog("Etapa 38", "A posicao escolhida nao cabe sobre Chao_Corredor. Escolha outra.", "OK");
            return;
        }
        if (!AreaLivre(pos))
        {
            if (!EditorUtility.DisplayDialog("Etapa 38", "Existem colliders de outros objetos na posicao escolhida. Deseja tentar mesmo assim?", "Instalar mesmo assim", "Cancelar"))
                return;
        }

        string backup = CriarBackupDaCena(cena);
        if (string.IsNullOrEmpty(backup)) return;

        try
        {
            GameObject casa = new GameObject("38_CasinhaScooby_Corredor");
            Undo.RegisterCreatedObjectUndo(casa, "Adicionar casinha do Scooby");
            casa.transform.position = pos;
            casa.transform.rotation = Quaternion.identity;
            MontarCasinha(casa.transform);

            Transform spawn = new GameObject("Spawn_Scooby").transform;
            Undo.RegisterCreatedObjectUndo(spawn.gameObject, "Criar spawn da casinha");
            spawn.SetParent(casa.transform, false);
            spawn.localPosition = new Vector3(0f, 0.10f, -0.29f);
            spawn.localRotation = Quaternion.identity;

            CasinhaScoobyObjetivo objetivo = Undo.AddComponent<CasinhaScoobyObjetivo>(casa);
            objetivo.scooby = scooby;
            objetivo.pontoSpawn = spawn;
            objetivo.jogo = jogo;
            objetivo.reposicionarScoobyNoInicio = true;

            Undo.RecordObject(jogo, "Vitoria apenas na casinha");
            jogo.casinhaScooby = objetivo;
            jogo.exigirCasinhaParaVencer = true;
            EditorUtility.SetDirty(jogo);

            Undo.RecordObject(scooby, "Spawn Scooby dentro da casinha");
            CharacterController cc = scooby.GetComponent<CharacterController>();
            if (cc != null) Undo.RecordObject(cc, "Ajustar spawn Scooby");
            bool ccAtivo = cc != null && cc.enabled;
            if (ccAtivo) cc.enabled = false;
            scooby.SetPositionAndRotation(spawn.position, spawn.rotation);
            if (ccAtivo) cc.enabled = true;
            EditorUtility.SetDirty(scooby);

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Selection.activeGameObject = casa;
            EditorGUIUtility.PingObject(casa);

            if (SceneView.lastActiveSceneView != null)
                SceneView.lastActiveSceneView.FrameSelected();

            EditorUtility.DisplayDialog("Etapa 38 instalada",
                "Casinha criada em Chao_Corredor.\n" +
                "Scooby agora inicia dentro dela.\n" +
                "Para vencer: cinco biscoitos > pegar a bolinha > voltar e entrar na casinha.\n\n" +
                "Backup da cena: " + backup + "\n" +
                "Nenhum movel da sala foi alterado.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Erro Etapa 38", "Erro ao instalar: " + ex.Message + "\nBackup disponivel: " + backup, "OK");
        }
    }

    private static string CriarBackupDaCena(Scene cena)
    {
        try
        {
            EditorSceneManager.SaveScene(cena);
            const string pasta = "Assets/_SausageRun3D/Backups";
            Directory.CreateDirectory(pasta);
            string nome = Path.GetFileNameWithoutExtension(cena.path);
            string destino = pasta + "/" + nome + "_Antes_Etapa38_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            if (!AssetDatabase.CopyAsset(cena.path, destino)) throw new IOException("Nao foi possivel criar backup da cena.");
            AssetDatabase.Refresh();
            return destino;
        }
        catch (Exception ex)
        {
            EditorUtility.DisplayDialog("Etapa 38", "Nao foi possivel criar o backup: " + ex.Message + ". A cena nao foi modificada.", "OK");
            return null;
        }
    }

    private static void MontarCasinha(Transform raiz)
    {
        Material madeira = Material("38_Casinha_Madeira", new Color(0.72f, 0.45f, 0.25f));
        Material interior = Material("38_Casinha_Interior", new Color(0.42f, 0.27f, 0.20f));
        Material telhado = Material("38_Casinha_Telhado", new Color(0.64f, 0.19f, 0.14f));
        Material trim = Material("38_Casinha_Acabamento", new Color(0.92f, 0.75f, 0.47f));
        Material placa = Material("38_Casinha_Placa", new Color(0.34f, 0.23f, 0.16f));

        Cubo(raiz, "Piso_Interno", new Vector3(0f, 0.045f, 0f), new Vector3(1.82f, 0.09f, 1.76f), interior);
        Cubo(raiz, "Parede_Fundo", new Vector3(0f, 0.58f, -0.82f), new Vector3(1.82f, 1.09f, 0.12f), madeira);
        Cubo(raiz, "Parede_Esquerda", new Vector3(-0.86f, 0.58f, 0f), new Vector3(0.12f, 1.09f, 1.76f), madeira);
        Cubo(raiz, "Parede_Direita", new Vector3(0.86f, 0.58f, 0f), new Vector3(0.12f, 1.09f, 1.76f), madeira);
        Cubo(raiz, "Frente_Esquerda", new Vector3(-0.655f, 0.45f, 0.82f), new Vector3(0.41f, 0.83f, 0.12f), madeira);
        Cubo(raiz, "Frente_Direita", new Vector3(0.655f, 0.45f, 0.82f), new Vector3(0.41f, 0.83f, 0.12f), madeira);
        Cubo(raiz, "Frente_Acima_Da_Entrada", new Vector3(0f, 0.995f, 0.82f), new Vector3(1.8f, 0.22f, 0.12f), madeira);

        // Abertura frontal real: x entre -0.45 e +0.45, de y=0.09 a 0.86.
        // Inclinar os dois paineis cria um teto de casinha de cachorro, sem bloquear a entrada.
        Cubo(raiz, "Telhado_Esquerdo", new Vector3(-0.47f, 1.235f, 0f),
             new Vector3(1.11f, 0.12f, 2.04f), telhado, new Vector3(0f, 0f, 19.0f));
        Cubo(raiz, "Telhado_Direito", new Vector3(0.47f, 1.235f, 0f),
             new Vector3(1.11f, 0.12f, 2.04f), telhado, new Vector3(0f, 0f, -19.0f));

        Cubo(raiz, "Placa_Nome", new Vector3(0f, 1.035f, 0.917f),
             new Vector3(0.70f, 0.18f, 0.055f), placa, Vector3.zero, false);
        GameObject texto = new GameObject("Nome_SCOOBY");
        Undo.RegisterCreatedObjectUndo(texto, "Nome na casinha");
        texto.transform.SetParent(raiz, false);
        texto.transform.localPosition = new Vector3(0f, 0.988f, 0.948f);
        TextMesh mesh = texto.AddComponent<TextMesh>();
        mesh.text = "SCOOBY";
        mesh.fontSize = 80;
        mesh.characterSize = 0.10f;
        mesh.anchor = TextAnchor.MiddleCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = new Color(1f, 0.89f, 0.65f);

        // Osso decorativo no topo, sem collider; nao interfere no percurso.
        Cubo(raiz, "Osso_Central", new Vector3(0f, 1.55f, 0.02f), new Vector3(0.26f, 0.05f, 0.08f), trim, Vector3.zero, false);
        Esfera(raiz, "Osso_Ponta_1", new Vector3(-0.14f, 1.55f, -0.02f), trim);
        Esfera(raiz, "Osso_Ponta_2", new Vector3(-0.14f, 1.55f, 0.06f), trim);
        Esfera(raiz, "Osso_Ponta_3", new Vector3(0.14f, 1.55f, -0.02f), trim);
        Esfera(raiz, "Osso_Ponta_4", new Vector3(0.14f, 1.55f, 0.06f), trim);
    }

    private static void Cubo(Transform pai, string nome, Vector3 pos, Vector3 escala, Material mat,
        Vector3? rotacao = null, bool colisao = true)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        Undo.RegisterCreatedObjectUndo(go, "Criar pecas da casinha");
        go.transform.SetParent(pai, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(rotacao ?? Vector3.zero);
        go.transform.localScale = escala;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        if (!colisao) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static void Esfera(Transform pai, string nome, Vector3 pos, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = nome;
        Undo.RegisterCreatedObjectUndo(go, "Decoracao casinha");
        go.transform.SetParent(pai, false);
        go.transform.localPosition = pos;
        go.transform.localScale = new Vector3(0.09f, 0.09f, 0.09f);
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
    }

    private static Material Material(string nome, Color cor)
    {
        const string pasta = "Assets/_SausageRun3D/Materials";
        Directory.CreateDirectory(pasta);
        string caminho = pasta + "/" + nome + ".mat";
        Material existe = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (existe != null) return existe;

        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Unlit/Color");
        Material mat = new Material(shader) { name = nome, color = cor };
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", cor);
        AssetDatabase.CreateAsset(mat, caminho);
        return mat;
    }
}
#endif
