#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 41. Somente Camera e visual do Scooby. Nao toca em transform do corpo,
/// ScoobyController, CharacterController, colisoes, scripts de jogo nem fase.
/// </summary>
public sealed class SausageRun41_CameraEMateriaisScooby : EditorWindow
{
    private enum Parte { Pelagem, Orelhas, Peitoral, Nariz, Olhos, ManterOriginal }
    private sealed class Slot
    {
        public Renderer renderer;
        public int indice;
        public Material original;
        public Parte parte;
    }

    private Transform scooby;
    private Camera cameraOlhos;
    private Transform modelo;
    private MonoBehaviour controladorWASD;
    private Vector2 scroll;
    private readonly List<Slot> slots = new List<Slot>();
    private bool desativarEyeViewAntigo = true;
    private bool aplicarCamera = true;
    private bool aplicarMateriais = true;
    private bool criarOlhosSeAusentes = true;
    private float recuar = 0.16f;
    private float elevar = 0.00f;
    private float limiteCima = -32f;
    private float limiteBaixo = 76f;
    private Vector3 olhoEsqLocal = new Vector3(-0.068f, 0.445f, 0.472f);
    private Vector3 olhoDirLocal = new Vector3( 0.068f, 0.445f, 0.472f);
    private float diametroOlho = 0.036f;
    private string mensagem = "";

    private const string DirMateriais = "Assets/_SausageRun3D/Materials/Scooby41";
    private const string DirTexturas = "Assets/_SausageRun3D/Textures/Scooby41";
    private const string DirBackup = "Assets/_SausageRun3D/Backups/Etapa41";

    [MenuItem("Sausage Run/41 - Camera vertical e materiais do Scooby (WASD preservado)", false, 410)]
    [MenuItem("Tools/Sausage Run/41 - Camera e materiais (WASD preservado)")]
    private static void Abrir()
    {
        GetWindow<SausageRun41_CameraEMateriaisScooby>(false, "Scooby - Etapa 41", true).Show();
    }

    private void OnEnable() { Detectar(); }

    private static Transform Buscar(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name, nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private static MonoBehaviour ProcurarScript(Transform t, string nome)
    {
        if (t == null) return null;
        foreach (MonoBehaviour script in t.GetComponentsInChildren<MonoBehaviour>(true))
            if (script != null && script.GetType().Name == nome) return script;
        return null;
    }

    private void Detectar()
    {
        GameObject go = GameObject.Find("Scooby");
        scooby = go == null ? null : go.transform;
        cameraOlhos = null;
        modelo = null;
        controladorWASD = null;
        slots.Clear();
        if (scooby == null) return;

        Transform visao = Buscar(scooby, "Scooby_Visao_Olhos");
        if (visao == null) visao = Buscar(scooby, "CameraScooby");
        cameraOlhos = visao != null ? visao.GetComponent<Camera>() : null;
        if (cameraOlhos == null)
        {
            Camera[] todas = scooby.GetComponentsInChildren<Camera>(true);
            foreach (Camera c in todas) if (c != null && c.enabled) { cameraOlhos = c; break; }
            if (cameraOlhos == null && todas.Length > 0) cameraOlhos = todas[0];
        }

        modelo = Buscar(scooby, "Scooby_Visual3D");
        if (modelo == null) modelo = Buscar(scooby, "Scooby_GameRig");
        if (modelo == null) modelo = Buscar(scooby, "Scooby_Mesh");
        controladorWASD = ProcurarScript(scooby, "ScoobyController");
        if (modelo != null) LerMateriais();

        // Os olhos sao pre-posicionados perto da cabeca, nunca fora do corpo em Y global.
        if (cameraOlhos != null && scooby != null)
        {
            Vector3 p = scooby.InverseTransformPoint(cameraOlhos.transform.position);
            if (p.z > -2f && p.z < 2f && p.y > -1f && p.y < 2f)
            {
                olhoEsqLocal = new Vector3(-0.068f, p.y + 0.065f, p.z + 0.055f);
                olhoDirLocal = new Vector3( 0.068f, p.y + 0.065f, p.z + 0.055f);
            }
        }
    }

    private void LerMateriais()
    {
        slots.Clear();
        if (modelo == null) return;
        foreach (Renderer r in modelo.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            Material[] materiais = r.sharedMaterials;
            for (int i = 0; i < materiais.Length; i++)
            {
                Material mat = materiais[i];
                if (mat == null) continue;
                slots.Add(new Slot { renderer = r, indice = i,
                    original = mat, parte = AdivinharParte(mat, r) });
            }
        }
    }

    private static Parte AdivinharParte(Material m, Renderer r)
    {
        string s = (m.name + " " + r.name + " " + r.transform.parent?.name).ToLowerInvariant();
        if (Contem(s, "peito", "peitoral", "chest", "white", "branco", "bib")) return Parte.Peitoral;
        if (Contem(s, "olho", "eye", "pupil", "pupila", "iris")) return Parte.Olhos;
        if (Contem(s, "nariz", "nose", "trufa")) return Parte.Nariz;
        if (Contem(s, "orelha", "ear")) return Parte.Orelhas;
        if (Contem(s, "pelo", "fur", "corpo", "body", "skin", "couro", "coat")) return Parte.Pelagem;

        // Material generico com textura nao deve perder os detalhes originais.
        Texture tex = ExtrairTextura(m);
        if (tex != null) return Parte.ManterOriginal;
        // Heuristica conservadora para materiais SEM textura e com uma cor propria.
        // Branco puro (1,1,1) nao e classificado: costuma ser o valor default,
        // inclusive em malhas que usam vertex colors.
        Color c = Color.white;
        if (m.HasProperty("_BaseColor")) c = m.GetColor("_BaseColor");
        else if (m.HasProperty("_Color")) c = m.GetColor("_Color");
        if (c.r < 0.20f && c.g < 0.20f && c.b < 0.20f)
            return Parte.Nariz;
        if (c.r > 0.74f && c.g > 0.69f && c.b > 0.61f && c.r < 0.98f && c.r - c.b < 0.21f)
            return Parte.Peitoral;
        if (c.r > 0.30f && c.g > 0.08f && c.b > 0.035f && c.r > c.g * 1.32f && c.g > c.b * 1.10f)
            return Parte.Pelagem;
        // Slots ambiguos devem ser classificados manualmente antes de aplicar.
        return Parte.ManterOriginal;
    }

    private static bool Contem(string s, params string[] a)
    {
        foreach (string t in a) if (s.Contains(t)) return true;
        return false;
    }

    private static Texture ExtrairTextura(Material m)
    {
        if (m == null) return null;
        Texture t = null;
        if (m.HasProperty("_BaseMap")) t = m.GetTexture("_BaseMap");
        if (t == null && m.HasProperty("_MainTex")) t = m.GetTexture("_MainTex");
        if (t == null) return null;
        // A textura branca implicita de um material nao e uma textura do FBX.
        // So preservamos texturas importadas como assets reais do projeto.
        string path = AssetDatabase.GetAssetPath(t);
        return string.IsNullOrEmpty(path) ? null : t;
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("ETAPA 41 | CORRECAO SEGURA DO SCOOBY", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Apenas camera e materiais do personagem. O WASD permanece com o controlador atual. " +
            "Desativa o antigo EyeView que pode sobrescrever a rotacao vertical da camera. " +
            "Nenhuma alteracao e feita antes de clicar em APLICAR.", MessageType.Info);

        if (GUILayout.Button("DETECTAR SCOOBY, CAMERA E MATERIALS", GUILayout.Height(28))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby (raiz)", scooby, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Camera dos olhos", cameraOlhos, typeof(Camera), true);
        modelo = (Transform)EditorGUILayout.ObjectField("Modelo visual 3D", modelo, typeof(Transform), true);
        controladorWASD = (MonoBehaviour)EditorGUILayout.ObjectField("Controlador WASD (preservado)", controladorWASD, typeof(MonoBehaviour), true);

        EditorGUILayout.Space(6);
        aplicarCamera = EditorGUILayout.ToggleLeft("ATIVAR inclinacao vertical natural", aplicarCamera);
        if (aplicarCamera)
        {
            recuar = EditorGUILayout.Slider("Recuar camera (relativo ao estado antes da 41)", recuar, 0.02f, 0.30f);
            elevar = EditorGUILayout.Slider("Ajustar altura da camera", elevar, -0.12f, 0.12f);
            limiteCima = EditorGUILayout.Slider("Limite olhar para cima (graus)", limiteCima, -65f, -15f);
            limiteBaixo = EditorGUILayout.Slider("Limite olhar para baixo (graus)", limiteBaixo, 45f, 83f);
            desativarEyeViewAntigo = EditorGUILayout.ToggleLeft("Desativar ScoobyEyeViewSettings que bloqueia a inclinacao (recomendado)", desativarEyeViewAntigo);
            EditorGUILayout.HelpBox("O recuo permite ver a parte superior do focinho; ao olhar para baixo, permite observar as patas se elas existirem na malha e estiverem a frente da camera. " +
                "A camera nao fica presa ao eixo Z: o script so gira em X local; o giro horizontal do corpo continua original.", MessageType.None);
        }

        EditorGUILayout.Space(8);
        aplicarMateriais = EditorGUILayout.ToggleLeft("REPARAR materiais do modelo (sem mudar os da fase)", aplicarMateriais);
        if (aplicarMateriais)
        {
            EditorGUILayout.HelpBox("Classifique cada slot conforme a parte real do FBX. Slots 'ManterOriginal' permanecem como estao. " +
                "Se a textura original estiver acessivel, sera preservada; caso contrario sera usada uma textura de fallback fosca. " +
                "A primeira verificacao dos slots pode exigir ajustar manualmente materiais com nomes genericos.", MessageType.Info);
            if (GUILayout.Button("ATUALIZAR LISTA DE MATERIAIS")) LerMateriais();
            EditorGUILayout.LabelField("Materiais encontrados: " + slots.Count, EditorStyles.boldLabel);
            for (int i = 0; i < slots.Count; i++)
            {
                Slot s = slots[i];
                if (s.renderer == null || s.original == null) continue;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(s.renderer.name + " [" + s.indice + "] " + s.original.name, GUILayout.MinWidth(220));
                s.parte = (Parte)EditorGUILayout.EnumPopup(s.parte, GUILayout.Width(142));
                EditorGUILayout.EndHorizontal();
            }
            if (slots.Count == 0)
                EditorGUILayout.HelpBox("Nao foi possivel detectar Renderer no modelo 3D. Escolha Scooby_Visual3D na cena.", MessageType.Warning);
            EditorGUILayout.Space(5);
            criarOlhosSeAusentes = EditorGUILayout.ToggleLeft("Criar olhos 3D se nao houver olhos identificaveis no FBX", criarOlhosSeAusentes);
            if (criarOlhosSeAusentes)
            {
                olhoEsqLocal = EditorGUILayout.Vector3Field("Olho esquerdo (local Scooby)", olhoEsqLocal);
                olhoDirLocal = EditorGUILayout.Vector3Field("Olho direito (local Scooby)", olhoDirLocal);
                diametroOlho = EditorGUILayout.Slider("Diametro aproximado olhos", diametroOlho, 0.014f, 0.07f);
                EditorGUILayout.HelpBox("Se o FBX tiver olhos internos mas invisiveis, primeiro marque os slots desses olhos como Olhos. " +
                    "Para olhos novos, ajuste posicao e escala no Scene View (grupo Scooby41_Olhos) se necessario.", MessageType.None);
            }
        }

        if (!string.IsNullOrEmpty(mensagem)) EditorGUILayout.HelpBox(mensagem, MessageType.Info);
        if (EditorApplication.isPlaying) EditorGUILayout.HelpBox("Saia do Play Mode para aplicar.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || scooby == null ||
                                            (aplicarCamera && cameraOlhos == null) ||
                                            (aplicarMateriais && modelo == null)))
        {
            if (GUILayout.Button("CRIAR BACKUP E APLICAR ETAPA 41", GUILayout.Height(42))) Aplicar();
        }
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying) return;
        if (scooby == null || (aplicarCamera && (cameraOlhos == null || !cameraOlhos.transform.IsChildOf(scooby))) ||
            (aplicarMateriais && (modelo == null || !modelo.IsChildOf(scooby))))
        {
            EditorUtility.DisplayDialog("Etapa 41", "Verifique as referencias do mesmo Scooby.", "OK");
            return;
        }
        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Etapa 41", "Salve a cena antes de aplicar.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Etapa 41", "Criar backup e ajustar SOMENTE a camera/materiais do Scooby? O WASD nao sera alterado.", "APLICAR", "CANCELAR")) return;

        try
        {
            EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory(DirBackup);
            string backup = DirBackup + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                "_antes41_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            string raizProjeto = Directory.GetParent(Application.dataPath).FullName;
            File.Copy(Path.Combine(raizProjeto, scene.path), Path.Combine(raizProjeto, backup), false);
            AssetDatabase.ImportAsset(backup);

            Undo.IncrementCurrentGroup();
            int grupoUndo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Etapa 41 - Scooby camera vertical e materiais");
            int desativados = 0;
            if (aplicarCamera) desativados = CorrigirCamera();
            int materiaisCorrigidos = aplicarMateriais ? AplicarMateriais() : 0;
            bool olhosCriados = aplicarMateriais && criarOlhosSeAusentes && CriarOlhosAusentes();
            Undo.CollapseUndoOperations(grupoUndo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            mensagem = "Aplicado. Backup: " + backup + "\nEyeView desativados: " + desativados +
                "\nSlots de materiais atualizados: " + materiaisCorrigidos + "\nOlhos de fallback criados: " + olhosCriados;
            Debug.Log("[SausageRun 41] " + mensagem);
            EditorUtility.DisplayDialog("Etapa 41 aplicada", mensagem +
                "\n\nTeste o mouse vertical e WASD no Play Mode. Revise o visual da cabeca no Scene View.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("[Etapa 41] Nao foi possivel aplicar: " + ex);
            EditorUtility.DisplayDialog("Etapa 41 - erro", ex.Message +
                "\nO backup foi criado antes das alteracoes quando possivel. Veja o Console.", "OK");
        }
    }

    private int CorrigirCamera()
    {
        // Nao altera ScoobyController nem a sensibilidade do mouse horizontal.
        ScoobyOlharVertical41 olhar = cameraOlhos.GetComponent<ScoobyOlharVertical41>();
        if (olhar == null)
        {
            olhar = Undo.AddComponent<ScoobyOlharVertical41>(cameraOlhos.gameObject);
            olhar.posicaoBaseNoScooby = scooby.InverseTransformPoint(cameraOlhos.transform.position);
            olhar.baseDeCameraRegistrada = true;
        }
        Undo.RecordObject(olhar, "Etapa 41 - Configurar olhar vertical");
        if (!olhar.baseDeCameraRegistrada)
        {
            olhar.posicaoBaseNoScooby = scooby.InverseTransformPoint(cameraOlhos.transform.position);
            olhar.baseDeCameraRegistrada = true;
        }
        olhar.controladorMovimento = controladorWASD;
        olhar.limiteCima = limiteCima;
        olhar.limiteBaixo = limiteBaixo;
        olhar.enabled = true;

        if (desativarEyeViewAntigo)
        {
            int qtd = 0;
            foreach (MonoBehaviour mb in scooby.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb != null && mb.GetType().Name == "ScoobyEyeViewSettings" && mb.enabled)
                {
                    Undo.RecordObject(mb, "Etapa 41 - Desativar EyeView que sobrepoe camera");
                    mb.enabled = false;
                    qtd++;
                }
            }
            AjustarPosicaoCamera(olhar);
            return qtd;
        }
        AjustarPosicaoCamera(olhar);
        return 0;
    }

    private void AjustarPosicaoCamera(ScoobyOlharVertical41 olhar)
    {
        Undo.RecordObject(cameraOlhos.transform, "Etapa 41 - Recuar camera Scooby");
        Undo.RecordObject(cameraOlhos, "Etapa 41 - Near Clip");
        Vector3 p = olhar.posicaoBaseNoScooby + new Vector3(0f, elevar, -recuar);
        cameraOlhos.transform.position = scooby.TransformPoint(p);
        cameraOlhos.nearClipPlane = 0.015f;
        cameraOlhos.enabled = true;
        EditorUtility.SetDirty(cameraOlhos);
    }

    private int AplicarMateriais()
    {
        Directory.CreateDirectory(DirMateriais);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        if (shader == null) throw new Exception("Shader URP Lit/Standard nao encontrado. Nada de material foi alterado.");
        int count = 0;
        Dictionary<Renderer, Material[]> novos = new Dictionary<Renderer, Material[]>();
        foreach (Slot s in slots)
        {
            if (s.renderer == null || s.original == null || s.parte == Parte.ManterOriginal) continue;
            Material[] mats;
            if (!novos.TryGetValue(s.renderer, out mats))
            {
                mats = (Material[])s.renderer.sharedMaterials.Clone();
                novos[s.renderer] = mats;
            }
            string arquivo = Sanitizar(s.renderer.name + "_" + s.indice + "_" + s.parte) + ".mat";
            string path = DirMateriais + "/" + arquivo;
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool novoMaterial = mat == null;
            if (novoMaterial) mat = new Material(shader);
            else { Undo.RecordObject(mat, "Etapa 41 - material Scooby"); mat.shader = shader; }
            mat.name = "Scooby41_" + s.parte + "_" + s.renderer.name + "_" + s.indice;

            Texture t = ExtrairTextura(s.original);
            if (t == null)
            {
                string texturePath = DirTexturas + "/Scooby41_" + s.parte + ".png";
                t = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            }
            if (t != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", t);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", t);
            }
            Color cor = CorParte(s.parte);
            // Se ja houver textura artistica, mantenha branca a cor multiplicativa.
            if (t != null) cor = Color.white;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", cor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", cor);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", s.parte == Parte.Olhos ? 0.48f : 0.18f);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
            mat.renderQueue = -1;
            if (novoMaterial) AssetDatabase.CreateAsset(mat, path);
            else EditorUtility.SetDirty(mat);
            mats[s.indice] = mat;
            count++;
        }
        foreach (KeyValuePair<Renderer, Material[]> par in novos)
        {
            Undo.RecordObject(par.Key, "Etapa 41 - materiais somente Scooby");
            par.Key.sharedMaterials = par.Value;
            EditorUtility.SetDirty(par.Key);
        }
        return count;
    }

    private bool CriarOlhosAusentes()
    {
        // Uma malha com olhos proprios deve ser reparada com as categorias dos slots, nao duplicada.
        foreach (Renderer r in modelo.GetComponentsInChildren<Renderer>(true))
        {
            string n = (r.name + " " + r.transform.parent?.name).ToLowerInvariant();
            if (Contem(n, "olho", "eye", "pupil", "pupila", "iris")) return false;
        }
        if (Buscar(scooby, "Scooby41_Olhos") != null) return false;

        GameObject grupo = new GameObject("Scooby41_Olhos");
        Undo.RegisterCreatedObjectUndo(grupo, "Etapa 41 - olhos Scooby");
        grupo.transform.SetParent(scooby, false);
        grupo.transform.localPosition = Vector3.zero;
        grupo.transform.localRotation = Quaternion.identity;
        grupo.transform.localScale = Vector3.one;
        CriarOlho(grupo.transform, "Olho_Esquerdo", olhoEsqLocal, diametroOlho);
        CriarOlho(grupo.transform, "Olho_Direito", olhoDirLocal, diametroOlho);
        return true;
    }

    private void CriarOlho(Transform grupo, string nome, Vector3 pos, float diametro)
    {
        GameObject olho = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Undo.RegisterCreatedObjectUndo(olho, "Etapa 41 - globo ocular Scooby");
        olho.name = nome;
        olho.transform.SetParent(grupo, false);
        olho.transform.localPosition = pos;
        olho.transform.localScale = new Vector3(diametro, diametro * 1.07f, diametro * 0.72f);
        Collider c = olho.GetComponent<Collider>();
        if (c != null) Undo.DestroyObjectImmediate(c); // sem collider que atrapalhe a fase
        Material preto = GerarMaterialOlho();
        olho.GetComponent<Renderer>().sharedMaterial = preto;

        GameObject brilho = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Undo.RegisterCreatedObjectUndo(brilho, "Etapa 41 - brilho ocular Scooby");
        brilho.name = "Reflexo_" + nome;
        brilho.transform.SetParent(olho.transform, false);
        brilho.transform.localPosition = new Vector3(-0.18f, 0.21f, 0.48f);
        brilho.transform.localScale = new Vector3(0.22f, 0.20f, 0.15f);
        Collider cb = brilho.GetComponent<Collider>();
        if (cb != null) Undo.DestroyObjectImmediate(cb);
        brilho.GetComponent<Renderer>().sharedMaterial = GerarMaterialReflexo();
    }

    private static Material GerarMaterialOlho()
    {
        return ObterOuCriarMaterial("Scooby41_Preto_Olhos.mat", new Color(0.055f, 0.037f, 0.032f), 0.42f);
    }

    private static Material GerarMaterialReflexo()
    {
        return ObterOuCriarMaterial("Scooby41_Reflexo_Olhos.mat", new Color(0.98f, 0.96f, 0.89f), 0.60f);
    }

    private static Material ObterOuCriarMaterial(string arquivo, Color cor, float smooth)
    {
        Directory.CreateDirectory(DirMateriais);
        string caminho = DirMateriais + "/" + arquivo;
        Material m = AssetDatabase.LoadAssetAtPath<Material>(caminho);
        if (m != null) return m;
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        m = new Material(sh) { name = Path.GetFileNameWithoutExtension(arquivo) };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        AssetDatabase.CreateAsset(m, caminho);
        return m;
    }

    private static Color CorParte(Parte p)
    {
        switch (p)
        {
            case Parte.Pelagem: return new Color(0.61f, 0.30f, 0.17f);
            case Parte.Orelhas: return new Color(0.40f, 0.18f, 0.12f);
            case Parte.Peitoral: return new Color(0.91f, 0.875f, 0.815f);
            case Parte.Nariz: return new Color(0.12f, 0.095f, 0.09f);
            case Parte.Olhos: return new Color(0.085f, 0.060f, 0.05f);
            default: return Color.white;
        }
    }

    private static string Sanitizar(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return s.Replace('/', '_').Replace(' ', '_').Replace('\\', '_').Replace(':', '_');
    }
}
#endif
