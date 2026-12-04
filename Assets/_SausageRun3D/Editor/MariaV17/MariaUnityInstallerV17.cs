#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.MariaIntegration;

namespace SausageRun3D.MariaIntegration.Editor
{
    /// <summary>
    /// Instalador NAO destrutivo da aparencia e animacoes da Maria.
    /// Nao depende de tipos internos (MariaAI, ScoobyController, etc.) e nunca altera camera,
    /// fisica, IA, colliders ou scripts preexistentes no personagem.
    /// </summary>
    public sealed class MariaUnityInstallerV17 : EditorWindow
    {
        private const string OutputRoot = "Assets/_SausageRun3D/MariaV17";
        private const string Generated = OutputRoot + "/Generated";
        private const string Backups = OutputRoot + "/SceneBackups";
        private const string PackageTextureFolder = OutputRoot + "/Textures";
        private const string ColorFile = "Maria_character-3dModel-Bom_basecolor.jpg";
        private const string NormalFile = "Maria_character-3dModel-Bom_normal.png";
        private const string MaterialPath = Generated + "/Maria_Material_V17.mat";
        private const string ControllerPath = Generated + "/Maria3D_Controller_V17.controller";
        private const string PrefabPath = Generated + "/Maria_Visual_V17.prefab";
        private const string VisualName = "Maria_Visual_V17";
        private const string MaterialName = "Maria_Material_Matte";
        private const string FBXFolderPreference = "SausageRun3D.Maria.V17_1.FBXFolder";
        // Caminho manual opcional: permite usar Assets/Assets/... sem deslocar o FBX.
        private string modelFolderOverride = "";

        private void OnEnable()
        {
            modelFolderOverride = EditorPrefs.GetString(FBXFolderPreference, "");
        }

        private void SelectFBXFolder()
        {
            string start = Application.dataPath;
            if (!string.IsNullOrEmpty(modelFolderOverride))
            {
                string maybe = ToAbsoluteAssetPath(modelFolderOverride);
                if (Directory.Exists(maybe)) start = maybe;
            }
            string selected = EditorUtility.OpenFolderPanel("Escolher pasta dos FBX da Maria", start, "");
            if (string.IsNullOrEmpty(selected)) return;
            string root = Path.GetFullPath(Directory.GetParent(Application.dataPath).FullName).Replace('\\', '/').TrimEnd('/');
            string normalized = Path.GetFullPath(selected).Replace('\\', '/').TrimEnd('/');
            if (!normalized.StartsWith(root + "/Assets/", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Maria V17.1", "Selecione uma pasta DENTRO de Assets do projeto Unity atual.", "OK");
                return;
            }
            modelFolderOverride = normalized.Substring(root.Length + 1);
            EditorPrefs.SetString(FBXFolderPreference, modelFolderOverride);
            diagnostic = "Pasta selecionada: " + modelFolderOverride + "\nClique novamente em 1 - DIAGNOSTICAR.";
            Repaint();
        }

        private static string ToAbsoluteAssetPath(string path)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static string CanonicalFolder(string value)
        {
            value = (value ?? "").Trim().Trim('"').Replace('\\', '/').TrimEnd('/');
            if (string.IsNullOrEmpty(value)) return "";
            string root = Path.GetFullPath(Directory.GetParent(Application.dataPath).FullName).Replace('\\', '/').TrimEnd('/');
            if (Path.IsPathRooted(value) && value.StartsWith(root + "/", StringComparison.OrdinalIgnoreCase))
                value = value.Substring(root.Length + 1);
            if (!value.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) return "";
            return value;
        }

        private static readonly string[] Actions =
        {
            "Idle", "Walk", "Run", "Search", "Alert", "Catch", "CrouchEnter",
            "CrouchHold", "CrouchExit", "Jump", "Turn"
        };
        private static readonly HashSet<string> LoopActions = new HashSet<string>(StringComparer.Ordinal)
        {
            "Idle", "Walk", "Run", "Search", "CrouchHold"
        };
        private string diagnostic = "Clique em Diagnosticar para verificar os recursos e a cena.";
        private Vector2 scroll;
        private bool useNormalMap = false;
        private bool strictScene = true;
        private bool showDetails = true;
        private Vector3 visualOffset = Vector3.zero;
        private Vector3 visualEuler = Vector3.zero;
        private float visualScale = 1f;

        private sealed class Scan
        {
            public string modelPath;
            public string colorPath;
            public string normalPath;
            public Dictionary<string, string> animationPaths = new Dictionary<string, string>();
            public GameObject mariaRoot;
            public Scene scene;
            public List<string> errors = new List<string>();
            public List<string> notes = new List<string>();
            public bool Ok { get { return errors.Count == 0; } }
        }

        [MenuItem("Tools/Sausage Run 3D/Maria/Instalador Seguro V17.1")]
        [MenuItem("Sausage Run/Maria/Instalador Seguro V17.1")]
        private static void Open()
        {
            GetWindow<MariaUnityInstallerV17>("Maria 3D | Instalador V17.1").minSize = new Vector2(560, 510);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("MARIA 3D — IMPORTACAO SEGURA V17.1", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Unity 6.6. Corrige textura cinza, configura Avatar Generic e 11 clipes FBX, " +
                "cria Animator + prefab e integra SOMENTE o visual a MariaAI existente. " +
                "Scooby, cameras, fisica e IA permanecem intactos.", MessageType.Info);
            EditorGUILayout.Space(5);
            EditorGUILayout.LabelField("Localizar FBX da Maria", EditorStyles.boldLabel);
            string typedFolder = EditorGUILayout.TextField("Pasta dos FBX", modelFolderOverride ?? "");
            if (typedFolder != modelFolderOverride)
            {
                modelFolderOverride = typedFolder;
                EditorPrefs.SetString(FBXFolderPreference, modelFolderOverride);
            }
            if (GUILayout.Button("LOCALIZAR PASTA DOS FBX...", GUILayout.Height(27)))
                EditorApplication.delayCall += SelectFBXFolder;
            EditorGUILayout.HelpBox("Selecione a pasta que contem Maria_Modelo3D.fbx e Maria_Anim_*.fbx. " +
                "Aceita Assets/Assets/_SausageRun3D/Models/Maria sem mover nenhum arquivo.", MessageType.None);
            useNormalMap = EditorGUILayout.Toggle("Aplicar mapa normal (opcional)", useNormalMap);
            strictScene = EditorGUILayout.Toggle("Exigir MariaAI na cena", strictScene);
            EditorGUILayout.Space(4);
            EditorGUILayout.LabelField("Ajuste local do visual (nao altera IA ou collider)", EditorStyles.boldLabel);
            visualOffset = EditorGUILayout.Vector3Field("Deslocamento local", visualOffset);
            visualEuler = EditorGUILayout.Vector3Field("Rotacao local", visualEuler);
            visualScale = EditorGUILayout.FloatField("Escala local", visualScale);
            if (visualScale <= 0.0001f) visualScale = 1f;
            EditorGUILayout.Space(8);

            if (GUILayout.Button("1 — DIAGNOSTICAR (sem alterar nada)", GUILayout.Height(31)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 — PREPARAR MATERIAIS + RIG + ANIMATOR + PREFAB", GUILayout.Height(34)))
                EditorApplication.delayCall += PrepareAssets;
            if (GUILayout.Button("3 — FAZER BACKUP E INSTALAR NA MARIA EXISTENTE", GUILayout.Height(38)))
                EditorApplication.delayCall += InstallInScene;
            if (GUILayout.Button("4 — VALIDAR INSTALACAO", GUILayout.Height(29)))
                EditorApplication.delayCall += ValidateInstallation;

            EditorGUILayout.Space(7);
            showDetails = EditorGUILayout.Foldout(showDetails, "Relatorio", true);
            if (showDetails)
            {
                scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MinHeight(165));
                EditorGUILayout.TextArea(diagnostic, GUILayout.ExpandHeight(true));
                EditorGUILayout.EndScrollView();
            }
            EditorGUILayout.HelpBox(
                "Nunca substitui a cena original nem o objeto Maria. Os FBX e as texturas " +
                "originais sao preservados. 'Search' e 'Alert' so serao V14/V15 se esses " +
                "clipes estiverem realmente no FBX importado.", MessageType.Warning);
        }

        private static void EnsureFolder(string path)
        {
            path = path.Replace('\\', '/');
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (string.IsNullOrEmpty(parent)) throw new Exception("Pasta invalida: " + path);
            EnsureFolder(parent);
            string error = AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
            if (string.IsNullOrEmpty(error) && !AssetDatabase.IsValidFolder(path))
                throw new Exception("Nao consegui criar pasta " + path);
        }

        private static List<string> AssetPathsWithName(string filename)
        {
            // Pesquisa Unity + localizacao direta no disco, pois alguns arquivos FBX
            // podem nao aparecer imediatamente em FindAssets apos copiar pastas.
            string query = Path.GetFileNameWithoutExtension(filename);
            List<string> matches = AssetDatabase.FindAssets(query)
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith("/" + filename, StringComparison.OrdinalIgnoreCase))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            foreach (string folder in new[] {
                "Assets/_SausageRun3D/Models/Maria",
                "Assets/Assets/_SausageRun3D/Models/Maria"
            })
            {
                string candidate = folder + "/" + filename;
                if (File.Exists(ToAbsoluteAssetPath(candidate)) &&
                    !matches.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                    matches.Add(candidate);
            }
            // Busca fallback SOMENTE se o banco do Unity e os caminhos conhecidos falharam.
            if (matches.Count == 0)
            {
                try
                {
                    foreach (string absolute in Directory.EnumerateFiles(Application.dataPath, filename,
                        SearchOption.AllDirectories))
                    {
                        string relative = "Assets/" + absolute.Substring(Application.dataPath.Length)
                            .TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Replace('\\', '/');
                        if (!matches.Contains(relative, StringComparer.OrdinalIgnoreCase)) matches.Add(relative);
                    }
                }
                catch (IOException) { /* Relatorio tratara a ausencia. */ }
                catch (UnauthorizedAccessException) { /* Relatorio tratara a ausencia. */ }
            }
            return matches.OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }

        private static string ChooseInFolder(string filename, string folder, List<string> errors,
            bool folderIsManual = false)
        {
            if (!string.IsNullOrEmpty(folder))
            {
                string candidate = folder.TrimEnd('/') + "/" + filename;
                if (File.Exists(ToAbsoluteAssetPath(candidate)))
                {
                    if (AssetImporter.GetAtPath(candidate) is ModelImporter)
                        return candidate;
                    errors.Add("Arquivo encontrado no disco, mas ainda sem ModelImporter: " + candidate +
                        ". Aguarde a importacao Unity ou use Assets > Refresh.");
                    return null;
                }
                if (folderIsManual)
                {
                    errors.Add("Nao existe nesta pasta: " + candidate);
                    return null;
                }
            }
            List<string> matches = AssetPathsWithName(filename);
            if (matches.Count == 1)
            {
                if (AssetImporter.GetAtPath(matches[0]) is ModelImporter) return matches[0];
                errors.Add("FBX presente em disco, mas o Unity nao concluiu a importacao: " + matches[0]);
                return null;
            }
            if (matches.Count == 0) errors.Add("Nao encontrado: " + filename +
                ". Selecione manualmente a pasta que contem os 12 FBX.");
            else errors.Add("Arquivos duplicados de " + filename + ": " +
                string.Join(" | ", matches) + ". Escolha a pasta manualmente.");
            return null;
        }

        private static bool HasMariaAI(GameObject candidate)
        {
            foreach (MonoBehaviour script in candidate.GetComponents<MonoBehaviour>())
                if (script != null && script.GetType().Name == "MariaAI") return true;
            return false;
        }

        private static void FindMariaRecursive(Transform node, List<GameObject> found)
        {
            if (node.name == "Maria") found.Add(node.gameObject);
            for (int i = 0; i < node.childCount; ++i) FindMariaRecursive(node.GetChild(i), found);
        }

        private Scan Inspect(bool needScene)
        {
            Scan s = new Scan();
            // Usa a pasta selecionada manualmente; sem selecao usa a descoberta automatica.
            string manualFolder = CanonicalFolder(modelFolderOverride);
            if (!string.IsNullOrEmpty(modelFolderOverride) && string.IsNullOrEmpty(manualFolder))
                s.errors.Add("Pasta dos FBX invalida: use um caminho dentro de Assets/...");
            s.modelPath = ChooseInFolder("Maria_Modelo3D.fbx", manualFolder, s.errors,
                !string.IsNullOrEmpty(manualFolder));
            string modelFolder = !string.IsNullOrEmpty(s.modelPath)
                ? Path.GetDirectoryName(s.modelPath).Replace('\\', '/') : manualFolder;
            foreach (string action in Actions)
            {
                string path = ChooseInFolder("Maria_Anim_" + action + ".fbx", modelFolder, s.errors,
                    !string.IsNullOrEmpty(manualFolder));
                if (!string.IsNullOrEmpty(path)) s.animationPaths[action] = path;
            }
            s.notes.Add("Pasta dos FBX: " + (modelFolder ?? "NAO IDENTIFICADA"));

            // Priorizar texturas que ja estao ao lado do FBX; fallback ao pacote V17.
            string localColor = modelFolder == null ? null : modelFolder + "/Textures/" + ColorFile;
            string localNormal = modelFolder == null ? null : modelFolder + "/Textures/" + NormalFile;
            s.colorPath = localColor != null && AssetDatabase.LoadAssetAtPath<Texture2D>(localColor) != null
                ? localColor : PackageTextureFolder + "/" + ColorFile;
            s.normalPath = localNormal != null && AssetDatabase.LoadAssetAtPath<Texture2D>(localNormal) != null
                ? localNormal : PackageTextureFolder + "/" + NormalFile;
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(s.colorPath) == null)
                s.errors.Add("Textura Base Color nao encontrada em " + s.colorPath);
            if (useNormalMap && AssetDatabase.LoadAssetAtPath<Texture2D>(s.normalPath) == null)
                s.errors.Add("Mapa normal nao encontrado em " + s.normalPath);
            if (needScene)
            {
                s.scene = SceneManager.GetActiveScene();
                if (!s.scene.IsValid() || !s.scene.isLoaded || string.IsNullOrEmpty(s.scene.path))
                    s.errors.Add("Abra e SALVE a cena de trabalho da Maria antes de instalar.");
                else
                {
                    var candidates = new List<GameObject>();
                    foreach (GameObject go in s.scene.GetRootGameObjects())
                        FindMariaRecursive(go.transform, candidates);
                    if (candidates.Count == 0) s.errors.Add("A cena nao possui um GameObject chamado exatamente Maria.");
                    else
                    {
                        List<GameObject> aiCandidates = candidates.Where(HasMariaAI).ToList();
                        if (aiCandidates.Count == 1) s.mariaRoot = aiCandidates[0];
                        else if (aiCandidates.Count > 1) s.errors.Add("Mais de uma Maria com MariaAI na cena. Remova duplicatas antes.");
                        else if (strictScene) s.errors.Add("Maria existe, mas nao possui componente MariaAI. Integracao bloqueada para proteger a cena.");
                        else if (candidates.Count == 1) { s.mariaRoot = candidates[0]; s.notes.Add("AVISO: Maria sem MariaAI; integracao apenas visual."); }
                        else s.errors.Add("Mais de uma Maria na cena. Escolha uma cena sem duplicatas.");
                    }
                }
            }
            s.notes.Add("Modelo: " + (s.modelPath ?? "NAO ENCONTRADO"));
            s.notes.Add("Textura: " + s.colorPath);
            s.notes.Add("FBX de animacoes: " + s.animationPaths.Count + "/11");
            if (needScene) s.notes.Add("Maria existente: " + (s.mariaRoot ? s.mariaRoot.name : "NAO ENCONTRADA"));
            return s;
        }

        private void WriteReport(string title, Scan s, IEnumerable<string> more = null)
        {
            var lines = new List<string> { title, "Unity: " + Application.unityVersion, "" };
            lines.AddRange(s.notes);
            if (more != null) lines.AddRange(more);
            if (s.errors.Count > 0)
            {
                lines.Add(""); lines.Add("ERROS — CORRIGIR ANTES DE CONTINUAR:");
                lines.AddRange(s.errors);
            }
            else lines.Add("\nDiagnostico de arquivos: OK.");
            diagnostic = string.Join("\n", lines.ToArray());
            Repaint();
            Debug.Log("[Maria V17] " + diagnostic);
        }

        private void Diagnose()
        {
            // Descoberta somente apos a interacao; nunca durante OnGUI.
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            Scan s = Inspect(true);
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(s.modelPath))
            {
                var importer = AssetImporter.GetAtPath(s.modelPath) as ModelImporter;
                lines.Add("Modelo: " + (importer ? importer.animationType.ToString() : "Importador desconhecido"));
            }
            if (s.mariaRoot != null)
            {
                Transform previous = s.mariaRoot.transform.Find(VisualName);
                lines.Add("Visual V17 na cena: " + (previous ? "JA PRESENTE — nao duplicar" : "ainda nao instalado"));
                lines.Add("AI existente: " + (HasMariaAI(s.mariaRoot) ? "SIM" : "NAO"));
            }
            WriteReport("DIAGNOSTICO SEM ALTERACOES", s, lines);
        }

        private static Material CreateOrUpdateMaterial(Scan s, bool includeNormal)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new Exception("Shader URP/Lit ausente. Verifique se o projeto usa URP antes de aplicar.");
            Texture2D color = AssetDatabase.LoadAssetAtPath<Texture2D>(s.colorPath);
            if (color == null) throw new Exception("Base Color nao encontrada.");
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                mat = new Material(shader);
                mat.name = "Maria_Material_V17";
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            else mat.shader = shader;
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", color);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", 0.14f);
            if (includeNormal)
            {
                TextureImporter importer = AssetImporter.GetAtPath(s.normalPath) as TextureImporter;
                if (importer != null && importer.textureType != TextureImporterType.NormalMap)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.SaveAndReimport();
                }
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(s.normalPath));
                mat.SetFloat("_BumpScale", 0.25f);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static string BackupImporterMetaFiles(Scan s)
        {
            // Os ModelImporters gravam as configuracoes nos arquivos .meta. Copiar ANTES de reimportar.
            string folder = OutputRoot + "/ImporterBackups/antes_V17_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            EnsureFolder(folder);
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            var originals = new List<string> { s.modelPath };
            originals.AddRange(s.animationPaths.Values);
            foreach (string asset in originals)
            {
                string metaRelative = asset + ".meta";
                string metaAbsolute = Path.Combine(projectRoot, metaRelative.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(metaAbsolute))
                    throw new Exception(".meta ausente em " + metaRelative + ". Feche a importacao antes de prosseguir.");
                string basename = Path.GetFileName(asset);
                string targetRelative = folder + "/" + basename + ".meta_backup.txt";
                string targetAbsolute = Path.Combine(projectRoot, targetRelative.Replace('/', Path.DirectorySeparatorChar));
                File.Copy(metaAbsolute, targetAbsolute, false);
            }
            AssetDatabase.Refresh();
            return folder;
        }

        private static Avatar ConfigureModel(Scan s, Material mat)
        {
            ModelImporter importer = AssetImporter.GetAtPath(s.modelPath) as ModelImporter;
            if (!importer) throw new Exception("FBX principal nao usa ModelImporter.");
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            // Este FBX tem apenas 1 material, segundo o Inspector enviado.
            // Nao remapear indiscriminadamente multiplos materiais distintos.
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(s.modelPath);
            List<string> materialNames = new List<string>();
            if (model != null)
                foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                    foreach (Material source in r.sharedMaterials)
                        if (source != null && !materialNames.Contains(source.name)) materialNames.Add(source.name);
            if (materialNames.Count > 1 && !materialNames.All(n => n == mat.name || n == MaterialName))
                throw new Exception("FBX com multiplos materiais distintos (" + string.Join(", ", materialNames) +"). Revise antes de substituir.");
            importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), MaterialName), mat);
            foreach (string sourceName in materialNames)
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), sourceName), mat);
            importer.SaveAndReimport();
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(s.modelPath).OfType<Avatar>().FirstOrDefault();
            if (!avatar || !avatar.isValid)
                throw new Exception("Avatar Generic nao foi criado ou esta invalido. Confira Root node no Rig do FBX.");
            return avatar;
        }

        private static Dictionary<string, AnimationClip> ConfigureAnimationFBXs(Scan s, Avatar avatar)
        {
            var clips = new Dictionary<string, AnimationClip>(StringComparer.Ordinal);
            foreach (string action in Actions)
            {
                string path = s.animationPaths[action];
                ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (!importer) throw new Exception("Importador invalido: " + path);
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                importer.sourceAvatar = avatar;
                importer.importAnimation = true;
                ModelImporterClipAnimation[] sourceClips = importer.clipAnimations;
                if (sourceClips == null || sourceClips.Length == 0) sourceClips = importer.defaultClipAnimations;
                if (sourceClips == null || sourceClips.Length == 0)
                    throw new Exception("FBX sem clipe: " + path + ". Verifique a exportacao no Blender.");
                if (sourceClips.Length != 1)
                    throw new Exception("Esperado 1 clipe por FBX em " + path + ", encontrei " + sourceClips.Length);
                sourceClips[0].name = "Maria_" + action;
                sourceClips[0].loopTime = LoopActions.Contains(action);
                sourceClips[0].loopPose = action == "Idle" || action == "Walk" || action == "Run";
                importer.clipAnimations = sourceClips;
                importer.SaveAndReimport();
                List<AnimationClip> imported = AssetDatabase.LoadAllAssetsAtPath(path)
                    .OfType<AnimationClip>()
                    .Where(c => !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                    .ToList();
                AnimationClip selected = imported.FirstOrDefault(c => c.name == "Maria_" + action);
                if (!selected && imported.Count == 1) selected = imported[0];
                if (!selected)
                    throw new Exception("Clip nao identificavel apos importar: " + action + " (" + path + ")");
                if (selected.length <= 0.01f)
                    throw new Exception("Clip de duracao invalida: " + action);
                clips.Add(action, selected);
            }
            return clips;
        }

        private static AnimatorStateTransition Link(AnimatorState from, AnimatorState to,
            AnimatorConditionMode condition, float threshold, string parameter)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = false;
            transition.duration = 0.14f;
            transition.AddCondition(condition, threshold, parameter);
            return transition;
        }

        private static void Finished(AnimatorState from, AnimatorState to)
        {
            var transition = from.AddTransition(to);
            transition.hasExitTime = true;
            transition.exitTime = 0.95f;
            transition.duration = 0.12f;
        }

        private static void Trigger(AnimatorStateMachine machine, AnimatorState to, string name)
        {
            var transition = machine.AddAnyStateTransition(to);
            transition.canTransitionToSelf = false;
            transition.hasExitTime = false;
            transition.duration = 0.10f;
            transition.AddCondition(AnimatorConditionMode.If, 0f, name);
        }

        private static AnimatorController MakeController(Dictionary<string, AnimationClip> clips)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller != null)
            {
                // Nao reescrever controlador existente com possiveis alteracoes manuais.
                var existing = controller.layers[0].stateMachine.states
                    .Select(x => x.state.name).ToArray();
                if (Actions.All(action => existing.Contains(action))) return controller;
                throw new Exception("Controller V17 ja existe mas esta incompleto. Faca backup e renomeie-o para gerar novamente.");
            }
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            string[] triggers = { "Search", "StopSearch", "Alert", "Catch", "Jump", "Turn", "Crouch", "Stand" };
            foreach (string name in triggers) controller.AddParameter(name, AnimatorControllerParameterType.Trigger);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            var states = new Dictionary<string, AnimatorState>();
            foreach (string action in Actions)
            {
                AnimatorState state = machine.AddState(action);
                state.motion = clips[action];
                states[action] = state;
            }
            machine.defaultState = states["Idle"];
            Link(states["Idle"], states["Walk"], AnimatorConditionMode.Greater, 0.10f, "Speed");
            Link(states["Walk"], states["Idle"], AnimatorConditionMode.Less, 0.07f, "Speed");
            Link(states["Walk"], states["Run"], AnimatorConditionMode.Greater, 1.70f, "Speed");
            Link(states["Run"], states["Walk"], AnimatorConditionMode.Less, 1.50f, "Speed");
            Link(states["Idle"], states["Run"], AnimatorConditionMode.Greater, 1.70f, "Speed");
            foreach (string name in new [] { "Search", "Alert", "Catch", "Jump", "Turn" })
                Trigger(machine, states[name], name);
            Trigger(machine, states["CrouchEnter"], "Crouch");
            // Search e loop ate StopSearch (nao retornar sozinho).
            Link(states["Search"], states["Idle"], AnimatorConditionMode.If, 0, "StopSearch");
            foreach (string name in new[] { "Alert", "Catch", "Jump", "Turn" })
                Finished(states[name], states["Idle"]);
            Finished(states["CrouchEnter"], states["CrouchHold"]);
            Link(states["CrouchHold"], states["CrouchExit"], AnimatorConditionMode.If, 0, "Stand");
            Finished(states["CrouchExit"], states["Idle"]);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static GameObject MakeVisualPrefab(Scan s, Material material, AnimatorController controller)
        {
            GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (existing) return existing;
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(s.modelPath);
            if (!source) throw new Exception("O FBX principal nao gerou um prefab importado.");
            GameObject temp = null;
            try
            {
                temp = PrefabUtility.InstantiatePrefab(source) as GameObject;
                if (!temp) throw new Exception("Nao foi possivel instanciar o FBX principal.");
                temp.name = VisualName;
                SkinnedMeshRenderer[] skinned = temp.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                if (skinned.Length == 0)
                    throw new Exception("FBX sem SkinnedMeshRenderer. Verifique rig e peso da malha no Blender.");
                foreach (SkinnedMeshRenderer renderer in skinned)
                {
                    if (!renderer.sharedMesh || renderer.bones.Length == 0)
                        throw new Exception("Malha nao esta vinculada aos ossos: " + renderer.name);
                    if (renderer.sharedMesh.uv == null || renderer.sharedMesh.uv.Length == 0)
                        throw new Exception("Malha sem UV. Nao e seguro aplicar esta textura.");
                }
                foreach (Renderer renderer in temp.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] slots = renderer.sharedMaterials;
                    if (slots.Length > 1)
                        throw new Exception("O modelo possui mais de um slot de material em " + renderer.name + ". Revise antes de substituir.");
                    if (slots.Length == 1) renderer.sharedMaterials = new [] { material };
                }
                Animator animator = temp.GetComponent<Animator>();
                if (!animator) animator = temp.GetComponentInChildren<Animator>(true);
                if (!animator) animator = temp.AddComponent<Animator>();
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var prefab = PrefabUtility.SaveAsPrefabAsset(temp, PrefabPath);
                if (!prefab) throw new Exception("Unity nao conseguiu salvar o prefab Maria_Visual_V17.");
                return prefab;
            }
            finally
            {
                if (temp) DestroyImmediate(temp);
            }
        }

        private static void EnsureGeneratedFolders()
        {
            EnsureFolder(Generated);
            EnsureFolder(Backups);
        }

        private bool AssetsReady(out Scan s)
        {
            s = Inspect(false);
            if (!s.Ok)
            {
                WriteReport("PREPARACAO BLOQUEADA — FALTAM ARQUIVOS", s);
                EditorUtility.DisplayDialog("Maria V17", "Arquivos ausentes/duplicados. Veja o relatorio no instalador.", "OK");
                return false;
            }
            return true;
        }

        private void PrepareAssets()
        {
            Scan s;
            if (!AssetsReady(out s)) return;
            try
            {
                EnsureGeneratedFolders();
                string importerBackup = BackupImporterMetaFiles(s);
                EditorUtility.DisplayProgressBar("Maria V17", "Criando material original e verificando Avatar", 0.10f);
                Material material = CreateOrUpdateMaterial(s, useNormalMap);
                Avatar avatar = ConfigureModel(s, material);
                EditorUtility.DisplayProgressBar("Maria V17", "Importando 11 animacoes com Avatar compartilhado", 0.32f);
                Dictionary<string, AnimationClip> clips = ConfigureAnimationFBXs(s, avatar);
                EditorUtility.DisplayProgressBar("Maria V17", "Criando Animator Controller e prefab", 0.76f);
                AnimatorController controller = MakeController(clips);
                GameObject visual = MakeVisualPrefab(s, material, controller);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                WriteReport("RECURSOS PREPARADOS COM SUCESSO", s, new []
                {
                    "Backup dos importadores: " + importerBackup,
                    "Material: " + AssetDatabase.GetAssetPath(material),
                    "Avatar: " + avatar.name,
                    "Controller: " + AssetDatabase.GetAssetPath(controller),
                    "Prefab: " + AssetDatabase.GetAssetPath(visual),
                    "Clipes reais: " + string.Join(", ", clips.Keys),
                    "A proxima etapa eh 3: INTEGRAR NA CENA."
                });
            }
            catch (Exception ex)
            {
                diagnostic = "ERRO AO PREPARAR RECURSOS (sem alterar cena):\n" + ex;
                Debug.LogError("[Maria V17] " + ex);
                EditorUtility.DisplayDialog("Maria V17 - Preparacao interrompida", ex.Message, "OK");
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        private void InstallInScene()
        {
            Scan s = Inspect(true);
            if (!s.Ok) { WriteReport("INSTALACAO BLOQUEADA", s); return; }
            GameObject visualPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!visualPrefab)
            {
                diagnostic = "Falta prefab gerado. Clique primeiro em 2 - PREPARAR RECURSOS.";
                return;
            }
            if (s.mariaRoot.transform.Find(VisualName))
            {
                diagnostic = "Maria_Visual_V17 ja existe nesta Maria. Nao vou criar duplicata. Use 4 para validar.";
                return;
            }
            string question = "O instalador fara uma COPIA da cena e depois adicionara apenas um visual 3D como filho da Maria existente.\n\n" +
                              "Nenhum componente MariaAI, camera, Scooby, colisor ou script atual sera removido. Continuar?";
            if (!EditorUtility.DisplayDialog("Maria V17 — Backup obrigatorio", question, "Criar backup e instalar", "Cancelar")) return;
            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            try
            {
                EnsureGeneratedFolders();
                if (!EditorSceneManager.SaveScene(s.scene)) throw new Exception("Nao consegui salvar a cena antes do backup.");
                string backupPath = AssetDatabase.GenerateUniqueAssetPath(
                    Backups + "/" + Path.GetFileNameWithoutExtension(s.scene.path) + "_ANTES_MARIA_V17.unity");
                if (!AssetDatabase.CopyAsset(s.scene.path, backupPath))
                    throw new Exception("Falha no backup da cena; nada foi alterado.");
                AssetDatabase.SaveAssets();
                GameObject visual = PrefabUtility.InstantiatePrefab(visualPrefab, s.scene) as GameObject;
                if (!visual) throw new Exception("Falha ao instanciar Maria_Visual_V17.");
                Undo.RegisterCreatedObjectUndo(visual, "Adicionar Maria 3D V17");
                Undo.SetTransformParent(visual.transform, s.mariaRoot.transform, "Anexar visual a MariaAI");
                visual.name = VisualName;
                visual.transform.localPosition = visualOffset;
                visual.transform.localRotation = Quaternion.Euler(visualEuler);
                visual.transform.localScale = Vector3.one * visualScale;
                Animator animator = visual.GetComponent<Animator>();
                if (!animator) animator = visual.GetComponentInChildren<Animator>(true);
                if (!animator) throw new Exception("Prefab da Maria nao possui Animator.");
                animator.applyRootMotion = false;
                MariaAnimationBridgeV17 bridge = s.mariaRoot.GetComponent<MariaAnimationBridgeV17>();
                if (!bridge) bridge = Undo.AddComponent<MariaAnimationBridgeV17>(s.mariaRoot);
                Undo.RecordObject(bridge, "Associar Animator visual da Maria");
                bridge.visualAnimator = animator;
                bridge.movementReference = s.mariaRoot.transform;
                bridge.automaticLocomotion = true;
                EditorUtility.SetDirty(bridge);
                EditorSceneManager.MarkSceneDirty(s.scene);
                EditorSceneManager.SaveScene(s.scene);
                Undo.CollapseUndoOperations(undoGroup);
                WriteReport("MARIA V17 INSTALADA NA CENA COM BACKUP", s, new[]
                {
                    "Backup da cena: " + backupPath,
                    "Maria original: " + s.mariaRoot.name,
                    "Novo filho: " + visual.name,
                    "Animator: " + animator.name,
                    "IA, cameras, Scooby e colisor: preservados.",
                    "IMPORTANTE: confira se existe marcador ou visual antigo sobreposto.",
                    "Para executar acoes especiais a IA deve chamar os metodos da ponte MariaAnimationBridgeV17.",
                    "Clique 4 para validar."
                });
                Selection.activeGameObject = visual;
                EditorGUIUtility.PingObject(visual);
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(undoGroup);
                diagnostic = "FALHA - alteracoes na cena revertidas via Undo:\n" + ex;
                Debug.LogError("[Maria V17] " + ex);
                EditorUtility.DisplayDialog("Maria V17 - Instalacao interrompida", ex.Message, "OK");
            }
        }

        private void ValidateInstallation()
        {
            Scan s = Inspect(true);
            var lines = new List<string>();
            if (s.mariaRoot)
            {
                Transform visual = s.mariaRoot.transform.Find(VisualName);
                if (!visual) s.errors.Add("Visual V17 nao esta na Maria original.");
                else
                {
                    Animator animator = visual.GetComponent<Animator>() ?? visual.GetComponentInChildren<Animator>(true);
                    if (!animator || !animator.runtimeAnimatorController)
                        s.errors.Add("Animator/Controller nao encontrado no visual.");
                    else
                    {
                        lines.Add("Animator: " + animator.runtimeAnimatorController.name);
                        lines.Add("Apply Root Motion: " + animator.applyRootMotion + " (esperado False)");
                        if (animator.applyRootMotion) s.errors.Add("Apply Root Motion esta ativo e pode interferir na IA.");
                    }
                    SkinnedMeshRenderer[] renderers = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    lines.Add("SkinnedMeshRenderers: " + renderers.Length);
                    if (renderers.Length == 0) s.errors.Add("Visual sem malha skinada.");
                    foreach (SkinnedMeshRenderer renderer in renderers)
                    {
                        if (!renderer.sharedMesh || renderer.bones.Length == 0)
                            s.errors.Add("Skinning invalido em " + renderer.name);
                        if (renderer.sharedMaterials.Length != 1 || renderer.sharedMaterials[0] == null)
                            s.errors.Add("Material ausente/ambiguo em " + renderer.name);
                        else
                        {
                            Material m = renderer.sharedMaterials[0];
                            lines.Add("Material " + renderer.name + ": " + m.name);
                            if (m.shader == null || m.shader.name != "Universal Render Pipeline/Lit")
                                s.errors.Add("Material nao usa shader URP/Lit: " + m.name);
                            if (!m.HasProperty("_BaseMap") || m.GetTexture("_BaseMap") == null)
                                s.errors.Add("BaseMap nao atribuida em " + renderer.name);
                        }
                    }
                }
                var bridge = s.mariaRoot.GetComponent<MariaAnimationBridgeV17>();
                if (!bridge || !bridge.visualAnimator)
                    s.errors.Add("Ponte de animacao V17 nao configurada.");
                else lines.Add("Ponte de velocidade: " + (bridge.automaticLocomotion ? "ativa" : "manual"));
                lines.Add("MariaAI original: " + (HasMariaAI(s.mariaRoot) ? "preservada" : "nao identificada"));
            }
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller)
            {
                var states = controller.layers[0].stateMachine.states.Select(x => x.state.name).ToArray();
                foreach (string name in Actions)
                    if (!states.Contains(name)) s.errors.Add("Estado de animacao ausente: " + name);
                lines.Add("Estados de animacao: " + states.Length + "/11 esperados");
            }
            else s.errors.Add("AnimatorController V17 nao foi gerado.");
            WriteReport(s.Ok ? "VALIDACAO DA INSTALACAO — CHECKS ESTATICOS OK" : "VALIDACAO COM PENDENCIAS", s, lines);
            if (s.Ok)
                EditorUtility.DisplayDialog("Maria V17", "Checagem estatica aprovada. Ainda precisa testar textura e animacoes no Play Mode e verificar se a MariaAI aciona os eventos especiais.", "Entendi");
        }
    }
}
#endif
