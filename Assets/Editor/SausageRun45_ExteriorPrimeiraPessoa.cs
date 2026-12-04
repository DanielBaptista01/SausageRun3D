#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 45: elimina o interior do modelo apenas na camera FP usando cullingMask.
/// Nenhum mesh, material, posicao de camera, WASD ou objeto de cenario e alterado.
/// A vista FP e feita por um focinho externo separado com patas visiveis ao olhar para baixo.
/// </summary>
public sealed class SausageRun45_ExteriorPrimeiraPessoa : EditorWindow
{
    private const string CamadaCorpoNome = "Scooby45_CorpoCompleto";
    private const string CamadaVistaNome = "Scooby45_ExteriorFP";
    private Transform scooby;
    private Transform visual;
    private Camera cameraAlvo;
    private Vector2 scroll;
    private string status = "";
    private readonly List<Camera> camerasScooby = new List<Camera>();
    private readonly List<Renderer> renderers = new List<Renderer>();
    private readonly List<GameObject> componentesFisicosCompartilhados = new List<GameObject>();

    [MenuItem("Sausage Run/45 - Visao EXTERNA Scooby: focinho sem interior", false, 450)]
    [MenuItem("Tools/Sausage Run/45 - Exterior FP Scooby", false, 450)]
    public static void Abrir()
    {
        SausageRun45_ExteriorPrimeiraPessoa w = GetWindow<SausageRun45_ExteriorPrimeiraPessoa>(
            false, "Scooby 45 - Exterior FP", true);
        w.minSize = new Vector2(570, 540);
        w.Localizar();
        w.Show();
    }

    private static Transform Encontrar(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name, nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private void Localizar()
    {
        camerasScooby.Clear();
        renderers.Clear();
        componentesFisicosCompartilhados.Clear();
        scooby = null;
        visual = null;
        cameraAlvo = null;

        GameObject go = GameObject.Find("Scooby");
        if (go == null)
        {
            // Busca tambem objetos inativos (porem nunca retorna um Prefab asset).
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(
                FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t != null && t.gameObject.scene.IsValid() && t.name == "Scooby")
                { go = t.gameObject; break; }
        }
        if (go == null)
        {
            status = "Objeto Scooby nao encontrado na cena aberta.";
            return;
        }
        scooby = go.transform;
        visual = Encontrar(scooby, "Scooby_Visual3D");
        if (visual == null) visual = Encontrar(scooby, "Scooby_GameRig");
        if (visual == null) visual = Encontrar(scooby, "Scooby_Mesh");
        foreach (Camera cam in scooby.GetComponentsInChildren<Camera>(true))
        {
            if (cam == null) continue;
            camerasScooby.Add(cam);
        }
        foreach (Camera cam in camerasScooby)
            if (cam.isActiveAndEnabled && cam.CompareTag("MainCamera"))
            { cameraAlvo = cam; break; }
        if (cameraAlvo == null)
            foreach (Camera cam in camerasScooby)
                if (cam.isActiveAndEnabled) { cameraAlvo = cam; break; }
        if (cameraAlvo == null && camerasScooby.Count > 0) cameraAlvo = camerasScooby[0];
        AtualizarMalhas();
        status = "Scooby=" + scooby.name + " | visual=" +
                 (visual != null ? visual.name : "AUSENTE") + " | malhas=" + renderers.Count +
                 " | cameras=" + camerasScooby.Count + ".";
    }

    private void AtualizarMalhas()
    {
        renderers.Clear();
        componentesFisicosCompartilhados.Clear();
        if (visual == null) return;
        HashSet<GameObject> ja = new HashSet<GameObject>();
        foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            if (cameraAlvo != null && r.transform.IsChildOf(cameraAlvo.transform)) continue;
            renderers.Add(r);
            if (!ja.Add(r.gameObject)) continue;
            // Nunca alteramos camadas de colliders/rigidbodies sem consentimento;
            // a ferramenta informa quais GameObjects precisam ser separados.
            if (r.GetComponent<Collider>() != null || r.GetComponent<Rigidbody>() != null ||
                r.GetComponent<CharacterController>() != null)
                componentesFisicosCompartilhados.Add(r.gameObject);
        }
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("ETAPA 45 | SOMENTE SUPERFICIES EXTERNAS NA PRIMEIRA PESSOA", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A camera nao renderizara NENHUMA face do modelo 3D completo. " +
            "Isso impede, em qualquer angulo, visualizar o interior da cabeca, orelhas e corpo. " +
            "Um focinho externo e patas sem superfícies internas serao gerados so no Play Mode. " +
            "O Scooby original continuara visivel no Scene View e nas outras cameras. " +
            "Nao altera camera, WASD ou a fisica.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR SCOOBY, MODELO E CAMERAS", GUILayout.Height(32))) Localizar();
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);

        scooby = (Transform)EditorGUILayout.ObjectField("Scooby (raiz)", scooby, typeof(Transform), true);
        visual = (Transform)EditorGUILayout.ObjectField("Scooby_Visual3D", visual, typeof(Transform), true);
        cameraAlvo = (Camera)EditorGUILayout.ObjectField("Camera realmente usada", cameraAlvo, typeof(Camera), true);
        if (camerasScooby.Count > 0)
        {
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Cameras abaixo do Scooby:", EditorStyles.boldLabel);
            foreach (Camera c in camerasScooby)
            {
                if (c == null) continue;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(c.name + (c.isActiveAndEnabled ? " [ATIVA]" : " [inativa]"),
                    GUILayout.MinWidth(350));
                if (c == cameraAlvo) EditorGUILayout.LabelField("ESCOLHIDA", GUILayout.Width(86));
                else if (GUILayout.Button("USAR", GUILayout.Width(86))) cameraAlvo = c;
                EditorGUILayout.EndHorizontal();
            }
        }

        AtualizarMalhas();
        if (componentesFisicosCompartilhados.Count > 0)
        {
            EditorGUILayout.HelpBox(
                componentesFisicosCompartilhados.Count +
                " objeto(s) possuem malha e Collider/Rigidbody no mesmo GameObject. " +
                "Por seguranca, NAO mudaremos a layer deles: serao ocultos apenas durante " +
                "a renderizacao da camera FP, sem alterar a fisica.", MessageType.Warning);
            foreach (GameObject g in componentesFisicosCompartilhados)
                if (g != null && GUILayout.Button("SELECIONAR: " + g.name)) Selection.activeObject = g;
        }
        EditorGUILayout.HelpBox("A vista FP mostrara um focinho/proxy anatomico simplificado. " +
            "Para reproduzir EXATAMENTE o focinho do seu FBX, sera preciso fornecer as malhas " +
            "separadas de nariz/focinho e patas. Este pacote impede a visao interna de forma estavel, " +
            "mesmo se o modelo inteiro for uma unica malha.", MessageType.Warning);

        int camadaCorpo = LayerMask.NameToLayer(CamadaCorpoNome);
        int camadaVista = LayerMask.NameToLayer(CamadaVistaNome);
        EditorGUILayout.LabelField("Camadas:", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Corpo completo: " + (camadaCorpo >= 0 ? camadaCorpo.ToString() : "sera criada"));
        EditorGUILayout.LabelField("Focinho externo FP: " + (camadaVista >= 0 ? camadaVista.ToString() : "sera criada"));

        bool valido = scooby != null && visual != null && cameraAlvo != null &&
                      renderers.Count > 0 && cameraAlvo.transform.IsChildOf(scooby) &&
                      visual.IsChildOf(scooby) && !EditorApplication.isPlaying;
        Scooby45VisaoExterna existente = cameraAlvo != null
            ? cameraAlvo.GetComponent<Scooby45VisaoExterna>() : null;
        using (new EditorGUI.DisabledScope(!valido || existente != null))
            if (GUILayout.Button("2. CRIAR BACKUP E APLICAR CORRECAO 45", GUILayout.Height(44))) Instalar();
        using (new EditorGUI.DisabledScope(!valido || existente == null))
            if (GUILayout.Button("RESTAURAR ANTES DA ETAPA 45", GUILayout.Height(34))) Restaurar(existente);
        if (existente != null)
            EditorGUILayout.HelpBox("Correcao 45 instalada. No Play Mode ajuste 'Posicao Focinho' " +
                "e 'Posicao Patas' no componente Scooby45VisaoExterna. " +
                "Para salvar as mudancas, ajuste fora do Play Mode.", MessageType.Info);
        if (EditorApplication.isPlaying)
            EditorGUILayout.HelpBox("Saia do Play Mode antes de instalar ou restaurar.", MessageType.Warning);
        EditorGUILayout.EndScrollView();
    }

    private static bool FazerBackup(Transform root)
    {
        Scene cena = root.gameObject.scene;
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Scooby 45", "Salve a cena .unity antes de aplicar.", "OK");
            return false;
        }
        if (!EditorSceneManager.SaveScene(cena)) return false;
        const string dir = "Assets/_SausageRun3D/Backups/Etapa45";
        Directory.CreateDirectory(dir);
        string timestamp = DateTime.Now.ToString("yyyyMMdd_HHmmssfff");
        string copia = dir + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes45_" + timestamp + ".unity";
        if (!AssetDatabase.CopyAsset(cena.path, copia))
        {
            EditorUtility.DisplayDialog("Scooby 45", "Falha ao criar backup da cena; nada foi alterado.", "OK");
            return false;
        }
        string tagPath = "ProjectSettings/TagManager.asset";
        if (File.Exists(tagPath))
        {
            try { File.Copy(tagPath, dir + "/TagManager_antes45_" + timestamp + ".backup", true); }
            catch (Exception e) { Debug.LogWarning("[Scooby 45] Backup adicional de layers: " + e.Message); }
        }
        Debug.Log("[Scooby 45] Backup: " + copia);
        return true;
    }

    private static int CriarOuLocalizarCamada(string nome)
    {
        int ja = LayerMask.NameToLayer(nome);
        if (ja >= 8) return ja;
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return -1;
        SerializedObject so = new SerializedObject(assets[0]);
        SerializedProperty prop = so.FindProperty("layers");
        if (prop == null) return -1;
        for (int i = 8; i < prop.arraySize && i < 31; i++)
        {
            SerializedProperty item = prop.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(item.stringValue))
            {
                item.stringValue = nome;
                so.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                return i;
            }
        }
        return -1;
    }

    private void Instalar()
    {
        AtualizarMalhas();
        if (scooby == null || visual == null || cameraAlvo == null || renderers.Count == 0) return;
        if (!EditorUtility.DisplayDialog("Scooby 45",
            "Separar visual da primeira pessoa por CAMADAS?\n\n" +
            "1. Corpo inteiro permanece intacto para outras cameras.\n" +
            "2. A camera do jogador jamais desenha o interior do Scooby.\n" +
            "3. Focinho/patas externos serao desenhados na primeira pessoa.\n" +
            "4. Posicao, rotacao e WASD nao serao alterados.\n\n" +
            "Sera criado backup antes de modificar a cena.",
            "CRIAR BACKUP E INSTALAR", "CANCELAR")) return;
        if (!FazerBackup(scooby)) return;
        int corpoLayer = CriarOuLocalizarCamada(CamadaCorpoNome);
        int vistaLayer = CriarOuLocalizarCamada(CamadaVistaNome);
        if (corpoLayer < 0 || vistaLayer < 0 || corpoLayer == vistaLayer)
        {
            EditorUtility.DisplayDialog("Scooby 45", "Nao existem duas camadas livres em Tags and Layers. " +
                "A cena nao foi modificada.", "OK");
            return;
        }
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Scooby 45 - Visao externa primeira pessoa");
        Scooby45VisaoExterna c = Undo.AddComponent<Scooby45VisaoExterna>(cameraAlvo.gameObject);
        Undo.RecordObject(c, "Registrar referencia da vista externa");
        c.scoobyRaiz = scooby;
        c.modeloCompleto = visual;
        c.camadaCorpo = corpoLayer;
        c.camadaFocinho = vistaLayer;

        foreach (MonoBehaviour componente in scooby.GetComponentsInChildren<MonoBehaviour>(true))
            if (componente != null && componente.GetType().Name == "ScoobyController")
            { c.controladorMovimento = componente; break; }

        var objetos = new List<GameObject>();
        var camadas = new List<int>();
        var renderersFisicos = new List<Renderer>();
        HashSet<GameObject> GOcomFisica = new HashSet<GameObject>(componentesFisicosCompartilhados);
        var layersAnteriores = new HashSet<int>();
        var unicos = new HashSet<GameObject>();
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            GameObject go = r.gameObject;
            if (GOcomFisica.Contains(go))
            {
                renderersFisicos.Add(r);
                layersAnteriores.Add(go.layer);
                continue;
            }
            if (!unicos.Add(go)) continue;
            objetos.Add(go);
            camadas.Add(go.layer);
            layersAnteriores.Add(go.layer);
            Undo.RecordObject(go, "Separar malha do Scooby para primeira pessoa");
            go.layer = corpoLayer;
            EditorUtility.SetDirty(go);
        }
        c.objetosOriginais = objetos.ToArray();
        c.camadasOriginais = camadas.ToArray();
        c.malhasComFisicaCompartilhada = renderersFisicos.ToArray();

        c.camerasDoScooby = camerasScooby.ToArray();
        Camera[] todas = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include,
            FindObjectsSortMode.None);
        var camList = new List<Camera>();
        var maskList = new List<int>();
        foreach (Camera cam in todas)
        {
            if (cam == null || cam.gameObject.scene != scooby.gameObject.scene) continue;
            camList.Add(cam); maskList.Add(cam.cullingMask);
            Undo.RecordObject(cam, "Mascaras camera Scooby 45");
            bool cameraDoScooby = cam.transform.IsChildOf(scooby);
            int bitCorpo = 1 << corpoLayer;
            int bitVista = 1 << vistaLayer;
            int mask = cam.cullingMask & ~bitVista;
            if (cameraDoScooby) mask &= ~bitCorpo;
            else
            {
                foreach (int camadaAnterior in layersAnteriores)
                    if ((cam.cullingMask & (1 << camadaAnterior)) != 0)
                    { mask |= bitCorpo; break; }
            }
            if (cam == cameraAlvo) mask |= bitVista;
            cam.cullingMask = mask;
            EditorUtility.SetDirty(cam);
        }
        c.camerasAnteriores = camList.ToArray();
        c.mascarasAnteriores = maskList.ToArray();

        var scriptList = new List<MonoBehaviour>();
        var stateList = new List<bool>();
        foreach (MonoBehaviour m in scooby.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (m == null || m == c) continue;
            string nomeTipo = m.GetType().Name;
            if (nomeTipo != "Scooby44OcultacaoInterna" &&
                nomeTipo != "ScoobyCamera43PrimeiraPessoa" &&
                nomeTipo != "ScoobyCabecaLivre40") continue;
            scriptList.Add(m);
            stateList.Add(m.enabled);
            Undo.RecordObject(m, "Desativar controle antigo conflitante");
            m.enabled = false;
            EditorUtility.SetDirty(m);
        }
        c.componentesAntigos = scriptList.ToArray();
        c.estadosAntigos = stateList.ToArray();
        c.enabled = true;
        EditorUtility.SetDirty(c);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        Selection.activeObject = cameraAlvo.gameObject;
        EditorUtility.DisplayDialog("Scooby 45",
            "Configurado. A malha completa nao sera desenhada na camera do Scooby. " +
            "O focinho/patas externos aparecem SOMENTE ao entrar em Play Mode.\n\n" +
            "Nenhuma camera ou transform de personagem foi movida. " +
            "Caso o focinho esteja muito baixo/alto, edite o componente Scooby45VisaoExterna.", "OK");
    }

    private void Restaurar(Scooby45VisaoExterna c)
    {
        if (c == null || EditorApplication.isPlaying) return;
        if (!EditorUtility.DisplayDialog("Scooby 45", "Restaurar exatamente as layers, " +
            "culling masks e estados de scripts de antes da Etapa 45?", "RESTAURAR", "CANCELAR")) return;
        if (!FazerBackup(scooby)) return;
        if (c.objetosOriginais != null && c.camadasOriginais != null)
        {
            for (int i = 0; i < c.objetosOriginais.Length && i < c.camadasOriginais.Length; i++)
            {
                GameObject go = c.objetosOriginais[i];
                if (go == null) continue;
                Undo.RecordObject(go, "Restaurar layer original do Scooby");
                go.layer = c.camadasOriginais[i];
                EditorUtility.SetDirty(go);
            }
        }
        if (c.camerasAnteriores != null && c.mascarasAnteriores != null)
        {
            for (int i = 0; i < c.camerasAnteriores.Length && i < c.mascarasAnteriores.Length; i++)
            {
                Camera cam = c.camerasAnteriores[i];
                if (cam == null) continue;
                Undo.RecordObject(cam, "Restaurar mascara original da camera");
                cam.cullingMask = c.mascarasAnteriores[i];
                EditorUtility.SetDirty(cam);
            }
        }
        if (c.componentesAntigos != null && c.estadosAntigos != null)
        {
            for (int i = 0; i < c.componentesAntigos.Length && i < c.estadosAntigos.Length; i++)
            {
                MonoBehaviour m = c.componentesAntigos[i];
                if (m == null) continue;
                Undo.RecordObject(m, "Restaurar script anterior");
                m.enabled = c.estadosAntigos[i];
                EditorUtility.SetDirty(m);
            }
        }
        Undo.DestroyObjectImmediate(c);
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        EditorUtility.DisplayDialog("Scooby 45", "Camadas, cameras e scripts restaurados. " +
            "As duas novas layers vazias permanecem cadastradas, mas nao sao mais usadas.", "OK");
    }
}
#endif
