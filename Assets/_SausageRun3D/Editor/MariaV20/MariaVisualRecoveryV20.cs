#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.MariaIntegration;

namespace SausageRun3D.MariaIntegration.Editor
{
    /// <summary>
    /// V20: reinstala a REPRESENTACAO VISUAL como uma instancia limpa do FBX original,
    /// corrige clipes somente em COPIAS, e mantem a IA/colisores do GameObject Maria.
    /// Primeiro testa visual sem Animator; depois ativa Animator sem curve bindings
    /// no Transform de importacao e sem o Root Lock V18 ou guard V19.
    /// </summary>
    public sealed class MariaVisualRecoveryV20 : EditorWindow
    {
        const string RootFolder = "Assets/_SausageRun3D/MariaV20";
        const string Generated = RootFolder + "/Generated";
        const string Backups = RootFolder + "/SceneBackups";
        const string ControllerPath = Generated + "/Maria3D_Controller_V20.controller";
        const string PrefabPath = Generated + "/Maria_Visual_V20.prefab";
        const string NewName = "Maria_Visual_V20";
        const string OldName = "Maria_Visual_V17";
        const string PreferredFBXFolder = "SausageRun3D.Maria.V17_1.FBXFolder";
        const string MaterialPath = "Assets/_SausageRun3D/MariaV17/Generated/Maria_Material_V17.mat";
        static readonly string[] Actions = {
            "Idle", "Walk", "Run", "Search", "Alert", "Catch", "CrouchEnter",
            "CrouchHold", "CrouchExit", "Jump", "Turn"
        };
        private string selectedFolder = "";
        private Vector2 scroll;
        private string report = "Inicie pelo diagnostico. Nao executar durante Play Mode.";
        private bool hideOldV17InPreview = true;
        private bool autoShowSelected = true;

        [MenuItem("Tools/Sausage Run 3D/Maria/20 - Recuperar visual e animacoes (isolado)")]
        [MenuItem("Sausage Run/Maria/20 - Recuperar visual e animacoes (isolado)")]
        static void Open()
        {
            var w = GetWindow<MariaVisualRecoveryV20>("Maria | Recuperacao V20");
            w.minSize = new Vector2(680, 550);
        }

        void OnEnable()
        {
            selectedFolder = EditorPrefs.GetString(PreferredFBXFolder, "");
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("MARIA V20 | RECONSTRUIR VISUAL SEM CORROMPER O RIG", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Usa o FBX original, cria copias das 11 animacoes e uma instancia visual NOVA. " +
                "Nao reusa o objeto deformado pela V18/V19. Mantem MariaAI, Scooby, NavMesh, colisores e cameras.",
                MessageType.Info);
            string newFolder = EditorGUILayout.TextField("Pasta original dos FBX", selectedFolder);
            if (newFolder != selectedFolder)
            {
                selectedFolder = newFolder;
                EditorPrefs.SetString(PreferredFBXFolder, selectedFolder);
            }
            if (GUILayout.Button("Selecionar pasta dos 12 FBX..."))
                EditorApplication.delayCall += PickFolder;
            hideOldV17InPreview = EditorGUILayout.Toggle("Ocultar visual V17 durante preview", hideOldV17InPreview);
            autoShowSelected = EditorGUILayout.Toggle("Centralizar visual na Scene", autoShowSelected);
            EditorGUILayout.Space(5);
            if (GUILayout.Button("1 - DIAGNOSTICAR MODELO, OSSOS E CURVAS", GUILayout.Height(33)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - GERAR COPIAS SEGURAS DOS 11 CLIPES + PREFAB", GUILayout.Height(36)))
                EditorApplication.delayCall += Prepare;
            if (GUILayout.Button("3 - CRIAR PREVIEW EM PE (ANIMATOR DESLIGADO)", GUILayout.Height(36)))
                EditorApplication.delayCall += Preview;
            if (GUILayout.Button("4 - HABILITAR AS 11 ANIMACOES V20 E TESTAR PLAY", GUILayout.Height(36)))
                EditorApplication.delayCall += EnableAnimations;
            if (GUILayout.Button("5 - REVERTER V20 E REATIVAR V17", GUILayout.Height(31)))
                EditorApplication.delayCall += Revert;
            EditorGUILayout.Space(5);
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("TESTE DE ANIMACOES - SOMENTE DURANTE PLAY", EditorStyles.boldLabel);
                int col = 0;
                EditorGUILayout.BeginHorizontal();
                foreach (string action in Actions)
                {
                    if (col == 4) { EditorGUILayout.EndHorizontal(); EditorGUILayout.BeginHorizontal(); col=0; }
                    if (GUILayout.Button(action)) TestAction(action);
                    col++;
                }
                EditorGUILayout.EndHorizontal();
                if (GUILayout.Button("Retomar locomocao automatica da Maria")) ResumeAutomatic();
            }
            EditorGUILayout.Space(8);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MinHeight(195));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox(
                "Ao finalizar o passo 3, verifique se Maria aparece EM PE antes de clicar 4. " +
                "Se os bindings de ossos nao corresponderem ao FBX, a V20 BLOQUEIA a preparacao " +
                "e relata os caminhos. Ela nao gera novas animacoes ou corrige pesos de pele do Blender.",
                MessageType.Warning);
        }

        static string ProjectRoot { get { return Directory.GetParent(Application.dataPath).FullName.Replace('\\','/'); } }

        void PickFolder()
        {
            string folder = EditorUtility.OpenFolderPanel("Pasta contendo Maria_Modelo3D.fbx", Application.dataPath, "");
            if (string.IsNullOrEmpty(folder)) return;
            folder = Path.GetFullPath(folder).Replace('\\','/');
            string root = ProjectRoot.TrimEnd('/');
            if (!folder.StartsWith(root + "/Assets/", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Maria V20", "Escolha uma pasta dentro de Assets do projeto atual.", "OK");
                return;
            }
            selectedFolder = folder.Substring(root.Length + 1).TrimEnd('/');
            EditorPrefs.SetString(PreferredFBXFolder, selectedFolder);
            report = "Pasta: " + selectedFolder + "\nExecute o diagnostico.";
            Repaint();
        }

        static string Absolute(string assetPath)
        {
            return Path.Combine(ProjectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\','/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        sealed class Input
        {
            public string folder;
            public string model;
            public string controller;
            public string material;
            public Dictionary<string, AnimationClip> clips = new Dictionary<string, AnimationClip>();
            public GameObject originalModel;
            public GameObject maria;
            public GameObject oldVisual;
            public List<string> errors = new List<string>();
            public List<string> warnings = new List<string>();
            public HashSet<string> bonePaths = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> forbiddenPaths = new HashSet<string>(StringComparer.Ordinal);
            public HashSet<string> validPaths = new HashSet<string>(StringComparer.Ordinal);
            public List<string> bindingsReport = new List<string>();
        }

        static void FindNamed(Transform node, string name, List<GameObject> found)
        {
            if (node.name == name) found.Add(node.gameObject);
            foreach (Transform child in node) FindNamed(child, name, found);
        }

        static bool HasAI(GameObject go)
        {
            return go.GetComponents<MonoBehaviour>().Any(b => b != null && b.GetType().Name == "MariaAI");
        }

        string ResolveFolder(List<string> errors)
        {
            string folder = (selectedFolder ?? "").Trim().Trim('"').Replace('\\','/').TrimEnd('/');
            if (folder.Length > 0)
            {
                if (!folder.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
                    errors.Add("Pasta deve comecar com Assets/ : " + folder);
                else if (!Directory.Exists(Absolute(folder)))
                    errors.Add("Pasta nao existe: " + folder);
                return folder;
            }
            string[] candidates = {"Assets/_SausageRun3D/Models/Maria", "Assets/Assets/_SausageRun3D/Models/Maria"};
            var existing = candidates.Where(p => File.Exists(Absolute(p + "/Maria_Modelo3D.fbx"))).ToArray();
            if (existing.Length == 1) return existing[0];
            errors.Add(existing.Length == 0 ? "Selecione a pasta dos 12 FBX." : "Existem duas pastas. Selecione a principal.");
            return null;
        }

        static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine machine)
        {
            foreach (ChildAnimatorState state in machine.states) yield return state.state;
            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                foreach (AnimatorState state in AllStates(child.stateMachine)) yield return state;
        }

        static bool IsTransform(EditorCurveBinding b)
        {
            return b.type == typeof(Transform);
        }

        // Nao remove Root bone animado: apenas o GameObject raiz e o Transform
        // pertencente ao Renderer, que NAO sao articulacoes.
        static bool IsImportCurve(Input input, EditorCurveBinding b)
        {
            return IsTransform(b) && input.forbiddenPaths.Contains(b.path) && !input.bonePaths.Contains(b.path);
        }

        static bool IsFinite(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
                   !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
        }

        Input Inspect()
        {
            var i = new Input();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                i.errors.Add("Saia do Play Mode antes de usar a ferramenta.");
                return i;
            }
            i.folder = ResolveFolder(i.errors);
            if (string.IsNullOrEmpty(i.folder)) return i;
            i.model = i.folder + "/Maria_Modelo3D.fbx";
            if (!File.Exists(Absolute(i.model))) i.errors.Add("Modelo ausente em " + i.model);
            else
            {
                var importer = AssetImporter.GetAtPath(i.model) as ModelImporter;
                if (!importer) i.errors.Add("Modelo presente, mas ainda nao importado pela Unity: " + i.model);
                i.originalModel = AssetDatabase.LoadAssetAtPath<GameObject>(i.model);
                if (!i.originalModel) i.errors.Add("Prefab importado nao pode ser lido: " + i.model);
            }
            foreach (string action in Actions)
            {
                string p = i.folder + "/Maria_Anim_" + action + ".fbx";
                if (!File.Exists(Absolute(p))) { i.errors.Add("Animacao ausente: " + p); continue; }
                AnimationClip[] imported = AssetDatabase.LoadAllAssetsAtPath(p).OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)).ToArray();
                if (imported.Length != 1) i.errors.Add("Esperado 1 clipe em " + p + ", encontrados " + imported.Length);
                else i.clips[action] = imported[0];
            }
            var ctrl = AssetDatabase.FindAssets("t:AnimatorController")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => Path.GetFileNameWithoutExtension(p) == "Maria3D_Controller_V17")
                .ToArray();
            if (ctrl.Length != 1) i.errors.Add("Controller original V17 ausente ou duplicado (" + ctrl.Length + ").");
            else i.controller = ctrl[0];
            i.material = MaterialPath;
            if (!AssetDatabase.LoadAssetAtPath<Material>(i.material))
            {
                string[] mats = AssetDatabase.FindAssets("Maria_Material_V17 t:Material")
                    .Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray();
                if (mats.Length == 1) i.material = mats[0];
                else i.errors.Add("Material da Maria V17 nao encontrado de forma unica.");
            }

            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
                i.errors.Add("Abra e salve uma cena da Maria (corrigir_maria). ");
            else
            {
                var found = new List<GameObject>();
                foreach (var go in scene.GetRootGameObjects()) FindNamed(go.transform,"Maria",found);
                var ai = found.Where(HasAI).ToArray();
                if (ai.Length != 1) i.errors.Add("Esperada Maria unica com componente MariaAI, encontradas " + ai.Length);
                else
                {
                    i.maria = ai[0];
                    Transform old = i.maria.transform.Find(OldName);
                    i.oldVisual = old ? old.gameObject : null;
                }
            }
            if (!i.originalModel) return i;
            SkinnedMeshRenderer[] renderers = i.originalModel.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length != 1) i.errors.Add("Modelo original precisa ter exatamente 1 SkinnedMeshRenderer. Encontrados: " + renderers.Length);
            foreach (SkinnedMeshRenderer r in renderers)
            {
                if (!r.sharedMesh || r.bones == null || r.bones.Length == 0 || !r.rootBone)
                {
                    i.errors.Add("FBX original sem malha ou ossos validos: " + r.name);
                    continue;
                }
                if (r.sharedMesh.uv == null || r.sharedMesh.uv.Length == 0)
                    i.errors.Add("FBX original sem coordenadas UV.");
                if (!IsFinite(r.sharedMesh.bounds.center) || !IsFinite(r.sharedMesh.bounds.size))
                    i.errors.Add("Bounds da malha original nao sao finitos.");
                i.forbiddenPaths.Add(AnimationUtility.CalculateTransformPath(r.transform, i.originalModel.transform));
                foreach (Transform bone in r.bones)
                    if (bone) i.bonePaths.Add(AnimationUtility.CalculateTransformPath(bone, i.originalModel.transform));
            }
            // Transformacoes ancestrais que somente fazem a conversao de eixos/unidades
            // nao podem ser animadas. Preservar cada transform dos ossos reais.
            var boneSet = new HashSet<Transform>();
            foreach (SkinnedMeshRenderer r in renderers)
                foreach (Transform bone in r.bones) if (bone) boneSet.Add(bone);
            foreach (SkinnedMeshRenderer r in renderers)
            {
                for (Transform t = r.transform.parent; t != null && t != i.originalModel.transform; t=t.parent)
                    if (!boneSet.Contains(t)) i.forbiddenPaths.Add(AnimationUtility.CalculateTransformPath(t,i.originalModel.transform));
                foreach (Transform bone in r.bones)
                    for (Transform t = bone ? bone.parent : null; t != null && t != i.originalModel.transform; t=t.parent)
                        if (!boneSet.Contains(t)) i.forbiddenPaths.Add(AnimationUtility.CalculateTransformPath(t,i.originalModel.transform));
            }
            i.forbiddenPaths.Add("");
            foreach (Transform t in i.originalModel.GetComponentsInChildren<Transform>(true))
                i.validPaths.Add(AnimationUtility.CalculateTransformPath(t,i.originalModel.transform));
            foreach (var pair in i.clips)
            {
                var bindings = AnimationUtility.GetCurveBindings(pair.Value);
                int bone = bindings.Count(b => IsTransform(b) && i.bonePaths.Contains(b.path));
                int import = bindings.Count(b => IsImportCurve(i,b));
                var unmatched = bindings.Where(b => IsTransform(b) && !i.validPaths.Contains(b.path)).ToArray();
                i.bindingsReport.Add(pair.Key + ": " + bindings.Length + " curvas; " +
                    bone + " curvas de osso; " + import + " curvas do objeto de importacao; " +
                    unmatched.Length + " caminhos sem destino");
                if (bone < 3) i.errors.Add("O clipe " + pair.Key + " nao tem curvas suficientes nos ossos do modelo (" + bone + ").");
                if (unmatched.Length > 0)
                {
                    string example = string.Join(", ", unmatched.Select(b => b.path).Distinct().Take(4).ToArray());
                    i.errors.Add("O clipe " + pair.Key + " anima caminhos que nao existem no modelo: " + example);
                }
            }
            return i;
        }

        void Log(string title, Input i)
        {
            var sb = new StringBuilder();
            sb.AppendLine(title).AppendLine("Unity: " + Application.unityVersion);
            sb.AppendLine("Pasta: " + (i.folder ?? "nao detectada"));
            sb.AppendLine("Modelo: " + (i.model ?? "nao detectado"));
            sb.AppendLine("Clipes de origem: " + i.clips.Count + "/11");
            sb.AppendLine("Ossos encontrados: " + i.bonePaths.Count);
            sb.AppendLine("Curvas do modelo raiz/renderer: " + string.Join(" | ", i.forbiddenPaths.ToArray()));
            if (i.originalModel)
            {
                var r = i.originalModel.GetComponentInChildren<SkinnedMeshRenderer>(true);
                if (r)
                {
                    sb.AppendLine("Malha: " + r.name + " | import rot " + r.transform.localEulerAngles +
                        " | scale " + r.transform.localScale);
                    sb.AppendLine("Bounds da malha: " + (r.sharedMesh ? r.sharedMesh.bounds.ToString() : "sem mesh"));
                }
            }
            sb.AppendLine("AI existente: " + (i.maria ? "sim" : "nao"));
            foreach (string line in i.bindingsReport) sb.AppendLine("  " + line);
            foreach (string w in i.warnings) sb.AppendLine("AVISO: " + w);
            foreach (string e in i.errors) sb.AppendLine("BLOQUEIO: " + e);
            if (i.errors.Count == 0) sb.AppendLine("ARQUIVOS E CAMINHOS DO RIG: OK (validacao estatica)");
            report = sb.ToString();
            Debug.Log("[Maria V20] " + report);
            Repaint();
        }

        void Diagnose()
        {
            // Reimportacoes nao sao disparadas no OnGUI.
            Input i = Inspect();
            Log("DIAGNOSTICO SEM ALTERACOES",i);
        }

        static AnimatorController CopyController(Input i, Dictionary<string,AnimationClip> copies)
        {
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath))
                throw new Exception("Controller V20 existente. Para evitar sobrescrever manualmente, renomeie ou mova o arquivo V20 antes de regenerar.");
            if (!AssetDatabase.CopyAsset(i.controller, ControllerPath))
                throw new Exception("Nao foi possivel copiar o Controller original V17.");
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (!controller) throw new Exception("Controller V20 nao carregou.");
            int replaced = 0;
            foreach (AnimatorState state in controller.layers.SelectMany(l => AllStates(l.stateMachine)))
            {
                AnimationClip clip;
                if (copies.TryGetValue(state.name, out clip))
                {
                    state.motion = clip;
                    EditorUtility.SetDirty(state);
                    replaced++;
                }
            }
            if (replaced != Actions.Length)
                throw new Exception("Controller V17 nao possui todos os 11 estados esperados (achei " + replaced + ").");
            EditorUtility.SetDirty(controller);
            return controller;
        }

        void Prepare()
        {
            Input i = Inspect();
            if (i.errors.Count > 0) { Log("PREPARACAO BLOQUEADA",i); return; }
            if (!EditorUtility.DisplayDialog("Maria V20 - animacoes em copias",
                "Criar 11 .anim V20 a partir dos FBX originais e copiar o Controller V17? " +
                "Somente curvas do objeto de importacao/Renderer serao removidas. Curvas de ossos serao preservadas.\n\n" +
                "A cena NAO sera alterada nesta etapa.", "Criar recursos", "Cancelar")) return;
            try
            {
                EnsureFolder(Generated);
                EnsureFolder(Backups);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) ||
                    AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath))
                    throw new Exception("Recursos V20 ja existem. Nao sobrescrevo configuracoes anteriores. Apague/renomeie a pasta Generated V20 manualmente se desejar refazer.");
                var copies = new Dictionary<string,AnimationClip>();
                var summary = new List<string>();
                foreach (string action in Actions)
                {
                    AnimationClip source = i.clips[action];
                    AnimationClip copy = Instantiate(source);
                    copy.name = "Maria_" + action + "_V20";
                    copy.hideFlags = HideFlags.None;
                    int count = 0;
                    foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(copy))
                    {
                        if (!IsImportCurve(i,b)) continue;
                        AnimationUtility.SetEditorCurve(copy,b,null);
                        count++;
                    }
                    AssetDatabase.CreateAsset(copy, Generated + "/" + copy.name + ".anim");
                    copies.Add(action,copy);
                    summary.Add(action + ": removidas " + count + " curvas importacao; " +
                        AnimationUtility.GetCurveBindings(copy).Length + " curvas preservadas");
                }
                AnimatorController controller = CopyController(i,copies);
                Material mat = AssetDatabase.LoadAssetAtPath<Material>(i.material);
                GameObject temp = new GameObject(NewName);
                try
                {
                    GameObject inner = PrefabUtility.InstantiatePrefab(i.originalModel) as GameObject;
                    if (!inner) throw new Exception("Falha ao instanciar FBX de origem.");
                    inner.transform.SetParent(temp.transform,false);
                    // PRESERVAR os transforms importados de todos os objetos.
                    Animator animator = inner.GetComponent<Animator>();
                    if (!animator) animator = inner.AddComponent<Animator>();
                    animator.runtimeAnimatorController = controller;
                    Avatar importedAvatar = AssetDatabase.LoadAllAssetsAtPath(i.model).OfType<Avatar>().FirstOrDefault();
                    if (importedAvatar && importedAvatar.isValid) animator.avatar = importedAvatar;
                    else if (!animator.avatar || !animator.avatar.isValid)
                        throw new Exception("O FBX original nao possui Avatar valido. Configure o Rig Generic primeiro.");
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    var renderers = inner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    if (renderers.Length != 1) throw new Exception("Prefab V20 sem renderer valido.");
                    var r = renderers[0];
                    Material[] ms = r.sharedMaterials;
                    if (ms.Length != 1) throw new Exception("O FBX espera 1 slot de material, mas ha " + ms.Length);
                    ms[0] = mat;
                    r.sharedMaterials = ms;
                    r.updateWhenOffscreen = true; // previne culling incorreto do skinning
                    r.enabled = true;
                    var health = temp.AddComponent<MariaVisualHealthV20>();
                    health.SetReferences(r, animator);
                    GameObject prefab = PrefabUtility.SaveAsPrefabAsset(temp,PrefabPath);
                    if (!prefab) throw new Exception("Nao foi possivel criar Prefab V20.");
                }
                finally { DestroyImmediate(temp); }
                AssetDatabase.SaveAssets();
                report = "PREPARACAO V20 CONCLUIDA. Cena nao alterada.\n" +
                    "Modelo de origem: " + i.model + "\nController: " + ControllerPath +
                    "\nPrefab: " + PrefabPath + "\n" + string.Join("\n",summary.ToArray()) +
                    "\nPROXIMO: passo 3, visualizar SEM Animator e verificar a pose de referencia.";
                Debug.Log("[Maria V20] " + report);
            }
            catch (Exception ex)
            {
                report = "FALHA V20: " + ex.Message + "\nNenhuma alteracao foi feita na cena.\n" +
                    "Caso tenha gerado recursos incompletos, remova a pasta Generated V20 apos fazer backup.\n" + ex;
                Debug.LogError("[Maria V20] " + ex);
            }
            Repaint();
        }

        static string BackupScene(Scene scene)
        {
            EnsureFolder(Backups);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Falha ao salvar cena antes do backup.");
            string backup = AssetDatabase.GenerateUniqueAssetPath(Backups + "/" +
                Path.GetFileNameWithoutExtension(scene.path) + "_ANTES_V20.unity");
            if (!AssetDatabase.CopyAsset(scene.path,backup)) throw new Exception("Falha no backup da cena.");
            AssetDatabase.SaveAssets();
            return backup;
        }

        void Focus(GameObject go)
        {
            if (!autoShowSelected || !go) return;
            Selection.activeGameObject = go;
            EditorGUIUtility.PingObject(go);
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null) view.FrameSelected();
        }

        void Preview()
        {
            Input i = Inspect();
            if (i.errors.Count > 0) { Log("PREVIEW BLOQUEADO",i); return; }
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!prefab) { report = "Clique no passo 2: o prefab V20 ainda nao foi gerado."; Repaint(); return; }
            if (i.maria.transform.Find(NewName)) { report = "Preview V20 ja existe. Nao criarei segunda instancia."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Maria V20 - visualizacão segura",
                "Fazer backup da cena e adicionar V20 como filho de Maria, com Animator DESLIGADO? " +
                "O visual antigo V17 pode ser ocultado, mas sera mantido para reversao.\n\n" +
                "Nenhuma IA, collider, Scooby ou camera sera alterada.", "Criar preview", "Cancelar")) return;
            int undo = Undo.GetCurrentGroup();
            Undo.IncrementCurrentGroup();
            try
            {
                string backup = BackupScene(i.maria.scene);
                var clone = PrefabUtility.InstantiatePrefab(prefab, i.maria.scene) as GameObject;
                if (!clone) throw new Exception("Nao foi possivel instanciar o prefab V20.");
                Undo.RegisterCreatedObjectUndo(clone,"Maria V20 Preview");
                Undo.SetTransformParent(clone.transform,i.maria.transform,"Anexar visual V20");
                clone.name = NewName;
                clone.transform.localPosition = Vector3.zero;
                clone.transform.localRotation = Quaternion.identity;
                clone.transform.localScale = Vector3.one;
                Animator animator = clone.GetComponentInChildren<Animator>(true);
                if (!animator) throw new Exception("Prefab V20 sem Animator.");
                Undo.RecordObject(animator,"Desativar Animator para verificar modelo");
                animator.enabled = false;
                foreach (SkinnedMeshRenderer r in clone.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    Undo.RecordObject(r,"Verificar renderizacao V20");
                    r.updateWhenOffscreen = true;
                    r.enabled = true;
                }
                if (i.oldVisual && hideOldV17InPreview)
                {
                    Undo.RecordObject(i.oldVisual,"Ocultar somente visual V17");
                    i.oldVisual.SetActive(false);
                }
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                EditorSceneManager.MarkSceneDirty(i.maria.scene);
                EditorSceneManager.SaveScene(i.maria.scene);
                report = "PREVIEW ADICIONADO COM ANIMATOR OFF.\nBackup: " + backup +
                    "\nVeja Maria_Visual_V20 na Scene: o modelo deve estar em pe, escala natural e textura correta.\n" +
                    "Se estiver em pe, execute PASSO 4. Se nao estiver, use PASSO 5 para reverter.\n" +
                    "O visual V17 foi preservado: " + (i.oldVisual != null);
                SkinnedMeshRenderer targetMesh = clone.GetComponentInChildren<SkinnedMeshRenderer>(true);
                Focus(targetMesh ? targetMesh.gameObject : clone);
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(undo);
                report = "ERRO NO PREVIEW: " + ex;
                Debug.LogError("[Maria V20] " + ex);
            }
            Repaint();
        }

        private static Animator LiveAnimator(out GameObject maria)
        {
            maria = null;
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return null;
            var found = new List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects()) FindNamed(root.transform,"Maria",found);
            maria = found.FirstOrDefault(HasAI);
            if (!maria) return null;
            Transform visual = maria.transform.Find(NewName);
            return visual ? visual.GetComponentInChildren<Animator>(true) : null;
        }

        private static void SetManualDebugSpeed(GameObject maria, float speed)
        {
            foreach (MonoBehaviour script in maria.GetComponents<MonoBehaviour>())
            {
                if (!script || script.GetType().Name != "MariaAnimationBridgeV17") continue;
                var method = script.GetType().GetMethod("SetManualSpeed");
                if (method != null) method.Invoke(script,new object[] {speed});
            }
        }

        private void TestAction(string name)
        {
            GameObject maria;
            Animator animator = LiveAnimator(out maria);
            if (!animator || !animator.enabled)
            {
                report = "Animator V20 nao encontrado ou desligado em Play. Execute passo 4.";
                Repaint(); return;
            }
            float speed = name == "Run" ? 2.5f : name == "Walk" ? 0.8f : 0f;
            SetManualDebugSpeed(maria,speed);
            animator.SetFloat("Speed",speed);
            animator.Play(name,0,0f);
            animator.Update(0f);
            report = "TESTE MANUAL: " + name +
                "\nTeste visual no Game/Scene. Para retornar a IA, clique Retomar locomocao automatica.";
            Repaint();
        }

        private void ResumeAutomatic()
        {
            GameObject maria;
            Animator animator = LiveAnimator(out maria);
            if (!animator || !maria) return;
            foreach (MonoBehaviour script in maria.GetComponents<MonoBehaviour>())
            {
                if (!script || script.GetType().Name != "MariaAnimationBridgeV17") continue;
                var method = script.GetType().GetMethod("UseAutomaticSpeed");
                if (method != null) method.Invoke(script,null);
            }
            animator.Play("Idle",0,0f);
            report = "Retomada a velocidade automatica controlada pela MariaAI.";
            Repaint();
        }

        static void SetBridge(GameObject maria, Animator animator)
        {
            foreach (MonoBehaviour script in maria.GetComponents<MonoBehaviour>())
            {
                if (!script || script.GetType().Name != "MariaAnimationBridgeV17") continue;
                SerializedObject so = new SerializedObject(script);
                var property = so.FindProperty("visualAnimator");
                if (property != null && property.propertyType == SerializedPropertyType.ObjectReference)
                {
                    Undo.RecordObject(script,"Reconfigurar ponte de animacao Maria");
                    property.objectReferenceValue = animator;
                    so.ApplyModifiedProperties();
                }
            }
        }

        void EnableAnimations()
        {
            Input i = Inspect();
            if (i.errors.Count > 0) { Log("ATIVACAO BLOQUEADA",i); return; }
            Transform t = i.maria.transform.Find(NewName);
            if (!t) { report = "Falta preview V20. Execute passo 3 antes."; Repaint(); return; }
            Animator animator = t.GetComponentInChildren<Animator>(true);
            if (!animator) { report = "Nao existe Animator no visual V20."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Maria V20 - ativar animacoes",
                "Voce ja verificou que Maria V20 aparece em pe na Scene com Animator DESLIGADO?\n\n" +
                "Farei outro backup da cena, ativarei o Animator V20 e apontarei a ponte de animacao ao novo rig. " +
                "A V17 continuara preservada e inativa.", "Sim, ativar", "Cancelar")) return;
            try
            {
                string backup = BackupScene(i.maria.scene);
                if (i.oldVisual)
                {
                    Undo.RecordObject(i.oldVisual,"Manter V17 desligado");
                    i.oldVisual.SetActive(false);
                }
                Undo.RecordObject(animator,"Ativar Animator V20");
                animator.enabled = true;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                SetBridge(i.maria,animator);
                EditorSceneManager.MarkSceneDirty(i.maria.scene);
                EditorSceneManager.SaveScene(i.maria.scene);
                report = "ANIMACOES V20 ATIVADAS. Backup: " + backup +
                    "\nCtrl+S, depois Play. Teste Idle, Walk, Run, Search, Alert e Crouch.\n" +
                    "As acoes especiais dependem dos eventos MariaAI ja existentes; V20 nao altera a IA.\n" +
                    "Se V20 nao aparecer ou deformar, use 5 - REVERTER (fora do Play).";
                Focus(t.gameObject);
            }
            catch (Exception ex)
            {
                report = "ERRO AO ATIVAR: " + ex;
                Debug.LogError("[Maria V20] " + ex);
            }
            Repaint();
        }

        void Revert()
        {
            Input i = Inspect();
            if (!i.maria) { Log("REVERSAO BLOQUEADA - MariaAI ausente",i); return; }
            Transform t = i.maria.transform.Find(NewName);
            if (!t && (i.oldVisual == null || i.oldVisual.activeSelf))
            {
                report = "Nao ha V20 para remover nem visual V17 oculto."; Repaint(); return;
            }
            if (!EditorUtility.DisplayDialog("Maria V20 - reverter",
                "Salvar backup e remover SOMENTE a instancia de visual V20 da cena, reativando V17? " +
                "Recursos V20 no Project permanecem intactos.","Fazer backup e reverter","Cancelar")) return;
            try
            {
                string backup = BackupScene(i.maria.scene);
                if (i.oldVisual)
                {
                    Undo.RecordObject(i.oldVisual,"Reativar visual V17");
                    i.oldVisual.SetActive(true);
                    SetBridge(i.maria,i.oldVisual.GetComponentInChildren<Animator>(true));
                }
                if (t) Undo.DestroyObjectImmediate(t.gameObject);
                EditorSceneManager.MarkSceneDirty(i.maria.scene);
                EditorSceneManager.SaveScene(i.maria.scene);
                report = "V20 REVERTIDA.\nBackup: " + backup +
                    "\nV17 reativada se existente. Recursos V20 sao preservados no Project.";
            }
            catch (Exception ex)
            {
                report = "ERRO AO REVERTER: " + ex;
                Debug.LogError("[Maria V20] " + ex);
            }
            Repaint();
        }
    }
}
#endif
