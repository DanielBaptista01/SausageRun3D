#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Instalador nao destrutivo da Etapa 40. Nao altera a cena ate clicar em Aplicar.
/// Corrige somente camera(s) do Scooby e materiais de SUA hierarquia visual.
/// </summary>
public sealed class SausageRun40_CameraCoresScooby : EditorWindow
{
    private Transform scooby;
    private Camera cameraOlhos;
    private Transform modelo;
    private float recuarCamera = 0.18f;
    private float reduzirAltura = 0.015f;
    private bool ajustarCores = true;
    private bool desativarOutrasCamerasDoScooby = true;
    private bool manterTexturas = true;
    private bool definirCoresPorNome = true;
    private Vector2 scroll;

    [MenuItem("Sausage Run/40 - Camera livre e cores do Scooby", false, 400)]
    [MenuItem("Tools/Sausage Run/40 - Camera livre e cores do Scooby")]
    private static void Abrir()
    {
        GetWindow<SausageRun40_CameraCoresScooby>(false, "Scooby - Etapa 40", true).Show();
    }

    private void OnEnable() { Detectar(); }

    private void Detectar()
    {
        GameObject go = GameObject.Find("Scooby");
        if (go != null) scooby = go.transform;
        if (scooby == null) return;

        Transform t = BuscarPorNome(scooby, "Scooby_Visual3D");
        if (t == null) t = BuscarPorNome(scooby, "Scooby_Mesh");
        if (t == null) t = BuscarPorNome(scooby, "Scooby_GameRig");
        modelo = t;

        t = BuscarPorNome(scooby, "Scooby_Visao_Olhos");
        if (t == null) t = BuscarPorNome(scooby, "CameraScooby");
        cameraOlhos = t != null ? t.GetComponent<Camera>() : null;
        if (cameraOlhos == null)
        {
            Camera[] cams = scooby.GetComponentsInChildren<Camera>(true);
            foreach (Camera c in cams)
                if (c != null && c.enabled) { cameraOlhos = c; break; }
            if (cameraOlhos == null && cams.Length > 0) cameraOlhos = cams[0];
        }
    }

    private static Transform BuscarPorNome(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        Transform[] all = raiz.GetComponentsInChildren<Transform>(true);
        foreach (Transform t in all)
            if (t.name.Equals(nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox("ETAPA 40 — Camera com liberdade de cabeca e cores do modelo importado. " +
            "Nao altera arquitetura, obstaculos, fisica ou scripts anteriores.", MessageType.Info);
        if (GUILayout.Button("LOCALIZAR REFERENCIAS NA CENA", GUILayout.Height(30))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Camera dos olhos", cameraOlhos, typeof(Camera), true);
        modelo = (Transform)EditorGUILayout.ObjectField("Modelo visual Blender", modelo, typeof(Transform), true);
        EditorGUILayout.Space(8);

        if (scooby == null || cameraOlhos == null)
            EditorGUILayout.HelpBox("Selecione Scooby e a Camera dos olhos. Sem essas referencias, a instalacao e bloqueada.", MessageType.Error);
        else
        {
            Camera[] cameras = scooby.GetComponentsInChildren<Camera>(true);
            EditorGUILayout.LabelField("Cameras encontradas sob Scooby: " + cameras.Length);
            EditorGUILayout.LabelField("Posicao atual da camera (local): " + cameraOlhos.transform.localPosition);
            if (modelo == null) EditorGUILayout.HelpBox("Modelo nao encontrado: a cor nao podera ser reparada ate selecionar Scooby_Visual3D.", MessageType.Warning);
        }

        EditorGUILayout.LabelField("POSICIONAMENTO DA CAMERA", EditorStyles.boldLabel);
        recuarCamera = EditorGUILayout.Slider("Recuar em relacao ao focinho", recuarCamera, 0.02f, 0.38f);
        reduzirAltura = EditorGUILayout.Slider("Baixar levemente a camera", reduzirAltura, -0.08f, 0.08f);
        desativarOutrasCamerasDoScooby = EditorGUILayout.ToggleLeft("Usar somente esta camera para renderizar o Scooby", desativarOutrasCamerasDoScooby);
        EditorGUILayout.HelpBox("A posicao usa o eixo Z local atual da camera. Para observar o focinho, experimente 0,18 e ajuste no Inspector se necessario. " +
            "A camera pode estar dentro da malha do Blender: nesse caso ajuste primeiro a posicao e o Near Clip.", MessageType.None);
        EditorGUILayout.Space(8);

        EditorGUILayout.LabelField("CORES DO MODELO", EditorStyles.boldLabel);
        ajustarCores = EditorGUILayout.ToggleLeft("Gerar materiais exclusivos do Scooby (recomendado)", ajustarCores);
        manterTexturas = EditorGUILayout.ToggleLeft("Preservar texturas de cor existentes", manterTexturas);
        definirCoresPorNome = EditorGUILayout.ToggleLeft("Aplicar tons de dachshund em materiais com nomes reconhecidos", definirCoresPorNome);
        EditorGUILayout.HelpBox("Se houver texturas do Blender com cores corretas, mantenha 'Preservar texturas'. " +
            "Sem os arquivos FBX/texturas de origem, nao e possivel recuperar automaticamente detalhes que nao estejam no material.", MessageType.None);
        EditorGUILayout.Space(8);

        GUI.enabled = scooby != null && cameraOlhos != null;
        if (GUILayout.Button("CRIAR BACKUP DA CENA E APLICAR ETAPA 40", GUILayout.Height(38))) Aplicar();
        GUI.enabled = true;
        if (GUILayout.Button("SELECIONAR CAMERA", GUILayout.Height(26)) && cameraOlhos != null)
        { Selection.activeGameObject = cameraOlhos.gameObject; EditorGUIUtility.PingObject(cameraOlhos); }
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying)
        { EditorUtility.DisplayDialog("Etapa 40", "Saia do Play Mode antes de aplicar.", "OK"); return; }
        if (scooby == null || cameraOlhos == null || !cameraOlhos.transform.IsChildOf(scooby))
        { EditorUtility.DisplayDialog("Etapa 40", "Camera e Scooby devem pertencer a mesma hierarquia.", "OK"); return; }

        string scenePath = UnityEngine.SceneManagement.SceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(scenePath))
        { EditorUtility.DisplayDialog("Etapa 40", "Salve a cena antes de continuar.", "OK"); return; }
        EditorSceneManager.SaveOpenScenes();
        string pasta = "Assets/_SausageRun3D/Backups/Etapa40";
        Directory.CreateDirectory(pasta);
        string backup = pasta + "/" + Path.GetFileNameWithoutExtension(scenePath) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
        File.Copy(scenePath, backup, false);
        AssetDatabase.ImportAsset(backup);

        Undo.IncrementCurrentGroup();
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Etapa 40 - Camera e cores Scooby");
        Undo.RecordObject(cameraOlhos.transform, "Recuar camera Scooby");
        Undo.RecordObject(cameraOlhos, "Camera Scooby near clip");
        cameraOlhos.transform.localPosition += new Vector3(0f, -reduzirAltura, -recuarCamera);
        cameraOlhos.nearClipPlane = Mathf.Min(cameraOlhos.nearClipPlane, 0.018f);
        cameraOlhos.enabled = true;
        cameraOlhos.tag = "MainCamera";

        if (desativarOutrasCamerasDoScooby)
        {
            foreach (Camera outra in scooby.GetComponentsInChildren<Camera>(true))
            {
                if (outra == cameraOlhos) continue;
                Undo.RecordObject(outra, "Desativar camera duplicada Scooby");
                outra.enabled = false;
                if (outra.CompareTag("MainCamera")) outra.tag = "Untagged";
                AudioListener l = outra.GetComponent<AudioListener>();
                if (l != null) { Undo.RecordObject(l, "Desativar AudioListener duplicado"); l.enabled = false; }
            }
        }
        AudioListener audio = cameraOlhos.GetComponent<AudioListener>();
        if (audio != null) { Undo.RecordObject(audio, "Ativar audio Scooby"); audio.enabled = true; }

        // Desativar controladores antigos de olhar para evitar dois scripts
        // disputando camera e sensibilidade. Nao desativa agachamento nem escalada.
        foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (b == null) continue;
            string tipo = b.GetType().Name;
            if (tipo == "ScoobyEyeViewSettings")
            {
                Undo.RecordObject(b, "Desativar controlador de olhar legado");
                b.enabled = false;
            }
        }

        MonoBehaviour controlador = null;
        foreach (MonoBehaviour b in scooby.GetComponents<MonoBehaviour>())
            if (b != null && b.GetType().Name == "ScoobyController") { controlador = b; break; }
        if (controlador != null)
        {
            SerializedObject so = new SerializedObject(controlador);
            SerializedProperty p = so.FindProperty("sensibilidadeMouse");
            if (p != null && p.propertyType == SerializedPropertyType.Float)
            {
                Undo.RecordObject(controlador, "Evitar rotacao duplicada do ScoobyController");
                p.floatValue = 0f;
                so.ApplyModifiedProperties();
            }
            else
                Debug.LogWarning("Etapa 40: nao foi possivel zerar sensibilidadeMouse. Verifique se outro script gira o Scooby pelo mouse.", controlador);
        }

        ScoobyCabecaLivre40 componente = cameraOlhos.GetComponent<ScoobyCabecaLivre40>();
        if (componente == null) componente = Undo.AddComponent<ScoobyCabecaLivre40>(cameraOlhos.gameObject);
        Undo.RecordObject(componente, "Configurar cabeca Scooby");
        componente.corpoScooby = scooby;

        int m = 0;
        if (ajustarCores && modelo != null)
            m = CorrigirMateriais(modelo);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.Refresh();
        Selection.activeGameObject = cameraOlhos.gameObject;
        EditorUtility.DisplayDialog("Etapa 40 aplicada",
            "Backup: " + backup + "\n" +
            "Camera recuada e controle de olhar instalado.\n" +
            "Materiais exclusivos gerados: " + m + "\n\n" +
            "Teste no Play Mode. Ajuste localPosition se o focinho nao aparecer.", "OK");
    }

    private int CorrigirMateriais(Transform raiz)
    {
        string dir = "Assets/_SausageRun3D/Materials/Scooby40";
        Directory.CreateDirectory(dir);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) { Debug.LogWarning("Etapa 40: shader Lit indisponivel."); return 0; }

        int gerados = 0;
        var mapa = new Dictionary<Material, Material>();
        Renderer[] renders = raiz.GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in renders)
        {
            if (r == null) continue;
            Material[] originals = r.sharedMaterials;
            Material[] novos = (Material[])originals.Clone();
            bool alterou = false;
            for (int i = 0; i < originals.Length; i++)
            {
                Material origem = originals[i];
                if (origem == null) continue;
                Material novo;
                if (!mapa.TryGetValue(origem, out novo))
                {
                    string path = AssetDatabase.GenerateUniqueAssetPath(dir + "/Scooby40_" + Sanitizar(origem.name) + ".mat");
                    novo = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                    Texture tex = null;
                    if (origem.HasProperty("_BaseMap")) tex = origem.GetTexture("_BaseMap");
                    if (tex == null && origem.HasProperty("_MainTex")) tex = origem.GetTexture("_MainTex");
                    if (manterTexturas && tex != null)
                    {
                        if (novo.HasProperty("_BaseMap")) novo.SetTexture("_BaseMap", tex);
                        if (novo.HasProperty("_MainTex")) novo.SetTexture("_MainTex", tex);
                    }
                    Color cor = Color.white;
                    if (origem.HasProperty("_BaseColor")) cor = origem.GetColor("_BaseColor");
                    else if (origem.HasProperty("_Color")) cor = origem.GetColor("_Color");
                    if (definirCoresPorNome && (!manterTexturas || tex == null))
                        cor = CorPeloNome(origem.name + " " + r.name, cor);
                    if (novo.HasProperty("_BaseColor")) novo.SetColor("_BaseColor", cor);
                    if (novo.HasProperty("_Color")) novo.SetColor("_Color", cor);
                    if (novo.HasProperty("_Smoothness")) novo.SetFloat("_Smoothness", 0.28f);
                    if (novo.HasProperty("_Metallic")) novo.SetFloat("_Metallic", 0f);
                    AssetDatabase.CreateAsset(novo, path);
                    mapa.Add(origem, novo);
                    gerados++;
                }
                novos[i] = novo;
                alterou = true;
            }
            if (alterou)
            {
                Undo.RecordObject(r, "Aplicar material exclusivo Scooby");
                r.sharedMaterials = novos;
                EditorUtility.SetDirty(r);
            }
        }
        AssetDatabase.SaveAssets();
        return gerados;
    }

    private static string Sanitizar(string nome)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) nome = nome.Replace(c, '_');
        return nome.Replace(' ', '_').Replace('/', '_');
    }

    private static Color CorPeloNome(string nome, Color corOriginal)
    {
        nome = nome.ToLowerInvariant();
        if (nome.Contains("olho") || nome.Contains("eye") || nome.Contains("pupila"))
            return new Color(0.045f, 0.033f, 0.028f);
        if (nome.Contains("nariz") || nome.Contains("nose") || nome.Contains("focinho_preto"))
            return new Color(0.07f, 0.055f, 0.05f);
        if (nome.Contains("peito") || nome.Contains("chest") || nome.Contains("branco") || nome.Contains("white"))
            return new Color(0.90f, 0.85f, 0.78f);
        if (nome.Contains("lingua") || nome.Contains("tongue"))
            return new Color(0.72f, 0.28f, 0.30f);
        if (nome.Contains("orelha") || nome.Contains("ear"))
            return new Color(0.42f, 0.18f, 0.11f);
        if (nome.Contains("pata") || nome.Contains("paw"))
            return new Color(0.50f, 0.25f, 0.15f);
        if (nome.Contains("pelo") || nome.Contains("corpo") || nome.Contains("body") || nome.Contains("fur"))
            return new Color(0.60f, 0.29f, 0.17f);
        return corOriginal;
    }
}
#endif
