#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.MariaV21;

namespace SausageRun3D.EditorTools
{
    /// <summary>
    /// V21: rebuilds animation binding paths to the ACTUAL prefab skeleton, while
    /// keeping the FBX's mesh and armature conversion transforms untouched.
    /// All changes occur in NEW .anim / .controller / prefab assets.
    /// </summary>
    public sealed class MariaV21RebindTool : EditorWindow
    {
        private const string FolderPrefs = "SausageRun.MariaV21.FBXFolder";
        private const string Output = "Assets/_SausageRun3D/MariaV21";
        private const string Generated = Output + "/Generated";
        private const string BackupFolder = Output + "/SceneBackups";
        private const string NewName = "Maria_Visual_V21";
        private const string OldName = "Maria_Visual_V17";
        private const string RigName = "Maria_Rig_Estavel_V4_1";
        private const string ControllerPath = Generated + "/Maria_Controller_V21.controller";
        private const string PrefabPath = Generated + "/Maria_Visual_V21.prefab";
        private static readonly string[] Actions = {"Idle", "Walk", "Run", "Search", "Alert", "Catch", "CrouchEnter", "CrouchHold", "CrouchExit", "Jump", "Turn"};
        private string sourceFolder;
        private string report = "Selecione a pasta com os 12 FBX e clique Diagnosticar.";
        private Vector2 scroll;
        private bool readyToEnable;
        private bool hideV17 = true;
        private int testIndex;

        [MenuItem("Tools/Sausage Run 3D/Maria/21 - Corrigir curvas e recuperar Maria")]
        public static void Open() { GetWindow<MariaV21RebindTool>("Maria | Rebind V21").minSize = new Vector2(635, 620); }
        [MenuItem("Sausage Run/Maria/21 - Corrigir curvas e recuperar Maria")]
        public static void OpenAlt() { Open(); }
        private void OnEnable()
        {
            sourceFolder = EditorPrefs.GetString(FolderPrefs,"Assets/_SausageRun3D/Models/Maria");
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("MARIA V21 | RECUPERAR ANIMACOES SEM DEFORMAR", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Modelo FBX ORIGINAL e 11 FBX de animacao. Preserva os 24 ossos; remapeia caminhos para a hierarquia real e remove APENAS curvas do objeto importador que causam escala 100 / rotacao -90 no objeto errado. Nao altera a MariaAI.", MessageType.Info);
            string next = EditorGUILayout.TextField("Pasta dos 12 FBX",sourceFolder ?? "");
            if (next != sourceFolder) { sourceFolder = next; EditorPrefs.SetString(FolderPrefs,sourceFolder); }
            if (GUILayout.Button("SELECIONAR PASTA...")) EditorApplication.delayCall += PickFolder;
            hideV17 = EditorGUILayout.Toggle("Ocultar somente o visual antigo V17", hideV17);
            EditorGUILayout.Space(6);
            if (GUILayout.Button("1 - DIAGNOSTICAR OS 11 CLIPES E CAMINHOS", GUILayout.Height(37))) EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - GERAR 11 COPIAS CORRIGIDAS E PREFAB V21", GUILayout.Height(37))) EditorApplication.delayCall += Generate;
            if (GUILayout.Button("3 - BACKUP DA CENA E CRIAR PREVIEW V21 SEM ANIMATOR", GUILayout.Height(37))) EditorApplication.delayCall += Preview;
            readyToEnable = EditorGUILayout.ToggleLeft("CONFIRMO que a Maria V21 aparece EM PE na Scene (sem Animator)",readyToEnable);
            if (GUILayout.Button("4 - ATIVAR ANIMATOR V21 (APOS CONFIRMAR)",GUILayout.Height(37))) EditorApplication.delayCall += Activate;
            if (GUILayout.Button("5 - REVERTER V21 E REATIVAR VISUAL V17",GUILayout.Height(30))) EditorApplication.delayCall += Revert;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("Teste em Play (estados do V21)",EditorStyles.boldLabel);
            testIndex = EditorGUILayout.Popup("Animacao",testIndex,Actions);
            using (new EditorGUI.DisabledScope(!EditorApplication.isPlaying))
            {
                if (GUILayout.Button("TESTAR ESTADO SELECIONADO", GUILayout.Height(28))) TestState();
                if (GUILayout.Button("RETOMAR IDLE / LOCOMOCAO AUTOMATICA",GUILayout.Height(25))) Resume();
            }
            EditorGUILayout.LabelField("Relatorio",EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll,GUILayout.MinHeight(190));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("Validacao obrigatoria: testar visibilidade com Animator OFF (passo 3) e depois Idle com Animator ON (passo 4). Sem alterar FBX, .meta, rig original, fisica, Scooby ou camera.",MessageType.Warning);
        }

        private static string Absolute(string path)
        {
            return Path.GetFullPath(Path.Combine(Directory.GetParent(Application.dataPath).FullName,
                (path ?? "").Replace('/', Path.DirectorySeparatorChar))).Replace('\\','/');
        }
        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder).Replace('\\','/');
            if (string.IsNullOrEmpty(parent) || !parent.StartsWith("Assets",StringComparison.Ordinal))
                throw new InvalidOperationException("Pasta de saida invalida: " + folder);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent,Path.GetFileName(folder));
        }
        private void PickFolder()
        {
            string current = Directory.Exists(Absolute(sourceFolder)) ? Absolute(sourceFolder) : Application.dataPath;
            string chosen = EditorUtility.OpenFolderPanel("Pasta dos 12 FBX da Maria",current,"");
            if (string.IsNullOrEmpty(chosen)) return;
            string project = Directory.GetParent(Application.dataPath).FullName.Replace('\\','/').TrimEnd('/');
            string norm = Path.GetFullPath(chosen).Replace('\\','/').TrimEnd('/');
            if (!norm.StartsWith(project + "/Assets/",StringComparison.OrdinalIgnoreCase))
            { EditorUtility.DisplayDialog("V21","Selecione uma pasta DENTRO do Assets deste projeto.","OK"); return; }
            sourceFolder = norm.Substring(project.Length + 1);
            EditorPrefs.SetString(FolderPrefs,sourceFolder);
            report = "Pasta selecionada: " + sourceFolder + "\nExecute Diagnosticar.";
            Repaint();
        }
        private sealed class Data
        {
            public string modelPath;
            public GameObject model;
            public Transform rig;
            public readonly Dictionary<string,AnimationClip> source = new Dictionary<string,AnimationClip>();
            public readonly Dictionary<string,string> bones = new Dictionary<string,string>(StringComparer.Ordinal);
            public readonly HashSet<string> validPaths = new HashSet<string>(StringComparer.Ordinal);
            public readonly Dictionary<string,List<CurvePlan>> plans = new Dictionary<string,List<CurvePlan>>();
            public readonly List<string> errors = new List<string>();
            public readonly List<string> notes = new List<string>();
        }
        private sealed class CurvePlan
        {
            public EditorCurveBinding from;
            public EditorCurveBinding to;
            public bool skip;
            public AnimationCurve curve;
        }
        private static bool IsImportNode(string path)
        {
            return string.IsNullOrEmpty(path) ||
                   string.Equals(path,RigName,StringComparison.Ordinal) ||
                   path.EndsWith("/"+RigName,StringComparison.Ordinal);
        }
        private static string LastName(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string[] parts = path.Split('/');
            return parts[parts.Length-1];
        }
        private Data Inspect(bool needClips)
        {
            var d = new Data();
            if (EditorApplication.isPlayingOrWillChangePlaymode) { d.errors.Add("PARE o Play Mode para analisar/modificar assets."); return d; }
            string folder = (sourceFolder ?? "").Trim().Trim('"').Replace('\\','/').TrimEnd('/');
            if (!folder.StartsWith("Assets/",StringComparison.OrdinalIgnoreCase) || !Directory.Exists(Absolute(folder)))
            { d.errors.Add("Pasta FBX invalida/inexistente: " + folder); return d; }
            d.modelPath = folder + "/Maria_Modelo3D.fbx";
            if (!File.Exists(Absolute(d.modelPath))) { d.errors.Add("Falta o modelo " + d.modelPath); return d; }
            d.model = AssetDatabase.LoadAssetAtPath<GameObject>(d.modelPath);
            if (!d.model) { d.errors.Add("Unity nao importou o prefab modelo. Assets > Refresh e tente de novo."); return d; }
            var renderers = d.model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (renderers.Length != 1 || !renderers[0].sharedMesh)
            { d.errors.Add("O FBX deve conter 1 SkinnedMeshRenderer com malha. Encontrados: " + renderers.Length); return d; }
            if (renderers[0].sharedMesh.vertexCount < 100)
                d.errors.Add("Malha do modelo possui vertices insuficientes.");
            d.rig = d.model.GetComponentsInChildren<Transform>(true).FirstOrDefault(x=>x.name==RigName);
            if (!d.rig) { d.errors.Add("Nao encontrei o objeto raiz do rig: " + RigName); return d; }
            Transform[] skeleton = d.rig.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in skeleton)
            {
                if (t == d.rig) continue;
                string path = AnimationUtility.CalculateTransformPath(t,d.model.transform);
                if (d.bones.ContainsKey(t.name)) d.errors.Add("Nome de osso duplicado: " + t.name);
                else d.bones[t.name] = path;
            }
            if (d.bones.Count != 24) d.errors.Add("Esperados 24 ossos no FBX, encontrados " + d.bones.Count);
            foreach (Transform t in d.model.GetComponentsInChildren<Transform>(true))
                d.validPaths.Add(AnimationUtility.CalculateTransformPath(t,d.model.transform));
            d.notes.Add("Modelo: " + d.modelPath);
            d.notes.Add("Ossos do rig: " + d.bones.Count + "; malha: " + renderers[0].sharedMesh.vertexCount + " vertices");
            d.notes.Add("Rig importador: RotX=" + Mathf.DeltaAngle(0f,d.rig.localEulerAngles.x).ToString("F2") + "; escala=" + d.rig.localScale);
            d.notes.Add("Caminho do osso Root: " + (d.bones.ContainsKey("Root") ? d.bones["Root"] : "AUSENTE"));
            if (!needClips) return d;
            foreach (string action in Actions)
            {
                string path = folder + "/Maria_Anim_" + action + ".fbx";
                if (!File.Exists(Absolute(path))) { d.errors.Add("FBX nao encontrado: " + path); continue; }
                AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                    .Where(x=>!x.name.StartsWith("__preview__",StringComparison.OrdinalIgnoreCase)).ToArray();
                if (clips.Length != 1) { d.errors.Add("FBX " + action + ": esperava 1 clip; encontrei " + clips.Length); continue; }
                var source = clips[0];
                d.source[action] = source;
                var plan = new List<CurvePlan>();
                int bone=0, root=0, missing=0;
                var destinationProperties = new HashSet<string>(StringComparer.Ordinal);
                foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(source))
                {
                    var item = new CurvePlan(); item.from = b; item.to = b;
                    if (b.type == typeof(Transform))
                    {
                        if (IsImportNode(b.path))
                        {
                            // Somente descartar o importador se sua curva for estatica.
                            // Se houver movimento REAL no importador, bloqueamos: nunca perder root motion silenciosamente.
                            var sourceCurve = AnimationUtility.GetEditorCurve(source,b);
                            if (sourceCurve == null || sourceCurve.length == 0)
                                d.errors.Add(action + ": curva do importador vazia: " + b.propertyName);
                            else
                            {
                                float minValue = sourceCurve.keys.Min(k=>k.value);
                                float maxValue = sourceCurve.keys.Max(k=>k.value);
                                if (maxValue-minValue > 0.01f)
                                    d.errors.Add(action + ": curva NAO ESTATICA do objeto importador: " + b.propertyName +
                                        " (amplitude " + (maxValue-minValue).ToString("F3") + "). Bloqueado para evitar perda de movimento.");
                            }
                            item.skip = true;
                            root++;
                        }
                        else
                        {
                            string last = LastName(b.path);
                            string mapped;
                            if (d.bones.TryGetValue(last,out mapped))
                            {
                                item.to.path = mapped;
                                bone++;
                            }
                            else
                            {
                                missing++;
                                if (missing <= 3) d.errors.Add(action + ": caminho de curva sem osso: [" + b.path + "] " + b.propertyName);
                            }
                        }
                    }
                    else if (!d.validPaths.Contains(b.path))
                    {
                        missing++;
                        if (missing <= 3) d.errors.Add(action + ": propriedade externa sem alvo: ["+b.path+"] "+b.propertyName);
                    }
                    if (!item.skip && (b.type != typeof(Transform) || d.bones.ContainsKey(LastName(b.path))))
                    {
                        string signature = item.to.path + "|" + item.to.type.FullName + "|" + item.to.propertyName;
                        if (!destinationProperties.Add(signature)) { missing++; d.errors.Add(action + ": colisao de caminhos de animacao " + signature); }
                    }
                    plan.Add(item);
                }
                int objectReferences = AnimationUtility.GetObjectReferenceCurveBindings(source).Length;
                if (objectReferences != 0) d.errors.Add(action + ": clip possui " + objectReferences + " curvas de referencia nao suportadas pela correcao segura.");
                if (bone < 100) d.errors.Add(action + ": somente " + bone + " curvas de ossos foram reconhecidas (esperado >=100).");
                if (missing > 3) d.errors.Add(action + ": mais " + (missing-3) + " curvas sem destino, instalacao bloqueada.");
                d.plans[action] = plan;
                d.notes.Add(action + ": " + bone + " curvas de ossos validas; " + root + " curvas do importador ignoradas; " + missing + " problemas");
            }
            d.notes.Add("FBX de animacao: " + d.source.Count + "/11");
            if (d.source.Count != Actions.Length) d.errors.Add("Nao foi possivel carregar todas as 11 animacoes.");
            return d;
        }
        private void Log(string title, Data d)
        {
            var sb = new StringBuilder(); sb.AppendLine(title);
            foreach (string n in d.notes) sb.AppendLine(n);
            foreach (string n in d.errors) sb.AppendLine("ERRO: " + n);
            sb.AppendLine(d.errors.Count == 0 ? "APROVADO: pronto para a proxima etapa." : "BLOQUEADO: nada foi aplicado.");
            report = sb.ToString(); Debug.Log("[Maria V21] " + report); Repaint();
        }
        private void Diagnose() { Log("DIAGNOSTICO V21: caminhos de animacao",Inspect(true)); }
        private static GameObject FindMaria()
        {
            Scene scene = SceneManager.GetActiveScene();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name=="Maria" && t.GetComponents<MonoBehaviour>().Any(b=>b && b.GetType().Name=="MariaAI"))
                        return t.gameObject;
            }
            return null;
        }
        private static string ClipPath(string name) { return Generated + "/Maria_Anim_" + name + "_V21.anim"; }
        private static void MakeTransition(AnimatorState from, AnimatorState to, string name, AnimatorConditionMode mode, float threshold)
        {
            var tr = from.AddTransition(to);
            tr.hasExitTime = false;
            tr.duration = 0.14f;
            tr.AddCondition(mode,threshold,name);
        }
        private static AnimatorController MakeController(Dictionary<string,AnimationClip> clips)
        {
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Speed",AnimatorControllerParameterType.Float);
            var sm = c.layers[0].stateMachine;
            var states = new Dictionary<string,AnimatorState>();
            foreach (string name in Actions)
            {
                var state = sm.AddState(name);
                state.motion = clips[name];
                states.Add(name,state);
            }
            sm.defaultState = states["Idle"];
            MakeTransition(states["Idle"], states["Walk"], "Speed", AnimatorConditionMode.Greater, 0.10f);
            MakeTransition(states["Walk"], states["Idle"], "Speed", AnimatorConditionMode.Less, 0.08f);
            MakeTransition(states["Walk"], states["Run"], "Speed", AnimatorConditionMode.Greater, 1.5f);
            MakeTransition(states["Run"], states["Walk"], "Speed", AnimatorConditionMode.Less, 1.35f);
            MakeTransition(states["Idle"], states["Run"], "Speed", AnimatorConditionMode.Greater, 1.5f);
            MakeTransition(states["Run"], states["Idle"], "Speed", AnimatorConditionMode.Less, 0.08f);
            EditorUtility.SetDirty(c);
            return c;
        }
        private void Generate()
        {
            Data d = Inspect(true);
            if (d.errors.Count>0) { Log("GERACAO BLOQUEADA",d);return; }
            if (!EditorUtility.DisplayDialog("Maria V21", "Criar 11 copias .anim com caminhos retargetados para os 24 ossos, novo Animator e prefab? Nao modificar nenhum FBX original.","Criar copias","Cancelar")) return;
            try
            {
                EnsureFolder(Generated);
                if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) || AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath))
                    throw new InvalidOperationException("V21 ja foi gerada. Nao sobrescrevo assets existentes. Reabra o prefab ou mova a pasta Generated para um backup antes de regenerar.");
                foreach (string name in Actions)
                    if (AssetDatabase.LoadAssetAtPath<AnimationClip>(ClipPath(name)))
                        throw new InvalidOperationException("Clip V21 ja existe: " + ClipPath(name));
                var generated = new Dictionary<string,AnimationClip>();
                foreach (string action in Actions)
                {
                    AnimationClip clone = UnityEngine.Object.Instantiate(d.source[action]);
                    clone.name = "Maria_Anim_" + action + "_V21";
                    clone.hideFlags = HideFlags.None;
                    var sampled = new List<CurvePlan>();
                    foreach (CurvePlan p in d.plans[action])
                    {
                        p.curve = AnimationUtility.GetEditorCurve(clone,p.from);
                        if (p.curve == null) throw new InvalidOperationException("Curva nula " + action + " " + p.from.path);
                        sampled.Add(p);
                    }
                    foreach (CurvePlan p in sampled)
                        AnimationUtility.SetEditorCurve(clone,p.from,null);
                    foreach (CurvePlan p in sampled)
                        if (!p.skip) AnimationUtility.SetEditorCurve(clone,p.to,p.curve);
                    var finalBindings = AnimationUtility.GetCurveBindings(clone);
                    int validBones = finalBindings.Count(b=>b.type==typeof(Transform) &&
                        d.bones.Values.Contains(b.path));
                    if (validBones < 100 || finalBindings.Any(b=>b.type==typeof(Transform) &&
                        IsImportNode(b.path)))
                        throw new InvalidOperationException(action+": falha no teste das curvas corrigidas (" +
                            validBones + " canais de ossos). Nada sera instalado na cena.");
                    AssetDatabase.CreateAsset(clone,ClipPath(action));
                    generated.Add(action,clone);
                }
                AnimatorController controller = MakeController(generated);
                GameObject wrapper = new GameObject(NewName);
                try
                {
                    GameObject inner = PrefabUtility.InstantiatePrefab(d.model) as GameObject;
                    if (!inner) throw new InvalidOperationException("Nao consegui instanciar o FBX original.");
                    inner.transform.SetParent(wrapper.transform,false);
                    inner.transform.localPosition = Vector3.zero;
                    inner.transform.localRotation = Quaternion.identity;
                    inner.transform.localScale = Vector3.one;
                    Animator animator = inner.GetComponent<Animator>();
                    if (!animator) animator = inner.AddComponent<Animator>();
                    animator.runtimeAnimatorController = controller;
                    Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(d.modelPath).OfType<Avatar>().FirstOrDefault(a=>a && a.isValid);
                    if (!avatar) throw new InvalidOperationException("Avatar Generic do FBX nao e valido.");
                    animator.avatar = avatar;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    animator.enabled = false; // Preview primeiro sem animacao.
                    var skinned = inner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                    foreach (SkinnedMeshRenderer r in skinned) { r.enabled = true; r.updateWhenOffscreen = true; }
                    // Material original eh mantido: mesma instancia do FBX aprovado na cena isolada.
                    wrapper.AddComponent<MariaV21AnimationDriver>();
                    if (!PrefabUtility.SaveAsPrefabAsset(wrapper,PrefabPath))
                        throw new InvalidOperationException("Nao consegui salvar prefab V21.");
                }
                finally { UnityEngine.Object.DestroyImmediate(wrapper); }
                AssetDatabase.SaveAssets();
                report = "V21 CRIADA: 11 .anim remapeadas, Controller, prefab. Originais intactos.\n" +
                         "Execute passo 3 na cena corrigir_maria para visualizar SEM Animator.\n" +
                         string.Join("\n",d.notes.ToArray());
                Debug.Log("[Maria V21] " + report);
            }
            catch(Exception ex) { report = "ERRO V21: " + ex.Message + "\nOs originais nao foram modificados. Se a geracao parou pela metade, mova a pasta Generated antes de tentar novamente."; Debug.LogError(ex); }
            Repaint();
        }
        private static string BackupScene(Scene scene)
        {
            EnsureFolder(BackupFolder);
            if (string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Salve a cena em um arquivo .unity antes de prosseguir.");
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Nao foi possivel salvar a cena.");
            string dst = AssetDatabase.GenerateUniqueAssetPath(BackupFolder + "/" +
                Path.GetFileNameWithoutExtension(scene.path) + "_ANTES_V21.unity");
            if (!AssetDatabase.CopyAsset(scene.path,dst)) throw new InvalidOperationException("Nao foi possivel copiar a cena para backup.");
            return dst;
        }
        private void Preview()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Saia do Play Mode.";Repaint();return; }
            GameObject maria = FindMaria();
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (!maria) { report = "Abra corrigir_maria e confira a Maria com MariaAI.";Repaint();return; }
            if (!prefab) { report = "Primeiro execute passo 2 (gerar prefab).";Repaint();return; }
            if (maria.transform.Find(NewName)) { report = "Maria_Visual_V21 ja foi criada. Nao duplicarei.";Repaint();return; }
            if (!EditorUtility.DisplayDialog("Maria V21", "Salvar backup da cena e adicionar V21 com Animator DESATIVADO? A IA, colisores e FBX originais nao serao alterados.","Criar preview","Cancelar")) return;
            try
            {
                string backup = BackupScene(maria.scene);
                GameObject visual = PrefabUtility.InstantiatePrefab(prefab,maria.scene) as GameObject;
                if (!visual) throw new InvalidOperationException("Nao consegui instanciar o novo prefab.");
                Undo.RegisterCreatedObjectUndo(visual,"Criar visual V21 da Maria");
                Undo.SetTransformParent(visual.transform,maria.transform,"Anexar visual V21");
                visual.name = NewName;
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;
                visual.transform.localScale = Vector3.one;
                var animator = visual.GetComponentInChildren<Animator>(true);
                if (!animator) throw new InvalidOperationException("Prefab V21 sem Animator.");
                animator.enabled = false;
                var driver = visual.GetComponent<MariaV21AnimationDriver>();
                if (driver) driver.SetReferences(animator,maria.transform);
                var old = maria.transform.Find(OldName);
                if (old && hideV17)
                { Undo.RecordObject(old.gameObject,"Ocultar visual V17"); old.gameObject.SetActive(false); }
                Selection.activeGameObject=visual;
                EditorSceneManager.MarkSceneDirty(maria.scene);
                report = "PREVIEW V21 CRIADO (ANIMATOR DESATIVADO).\nBackup: " + backup +
                    "\nSelecione Maria_Visual_V21 e pressione F na Scene.\n" +
                    "Verifique cor, posicao e se esta EM PE antes do passo 4.";
                Debug.Log("[Maria V21] " + report);
            }
            catch(Exception ex) {report="ERRO PREVIEW V21: "+ex.Message;Debug.LogError(ex);}
            Repaint();
        }
        private void Activate()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) {report="Saia do Play Mode antes de ativar Animator.";Repaint();return;}
            if (!readyToEnable) { report="Marque a caixa de confirmacao SOMENTE depois de verificar Maria em pe no passo 3.";Repaint();return; }
            GameObject maria = FindMaria();
            if (!maria || !maria.transform.Find(NewName)) {report="Visual V21 nao existe nesta cena.";Repaint();return;}
            GameObject visual = maria.transform.Find(NewName).gameObject;
            Animator animator = visual.GetComponentInChildren<Animator>(true);
            if (!animator) {report="Prefab V21 sem Animator.";Repaint();return;}
            Undo.RecordObject(animator,"Habilitar Animator V21");
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            animator.Update(0f);
            EditorSceneManager.MarkSceneDirty(maria.scene);
            report = "Animator V21 ATIVADO. Aperte PLAY e verifique Idle em pe, depois Walk e Run.\n" +
                     "Use os controles de teste V21 no Play para Search/Alert/etc.\n" +
                     "Acoes especiais precisam ser chamadas pela IA usando MariaV21AnimationDriver.";
            Repaint();
        }
        private void Revert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) {report="Pare o Play Mode antes de reverter.";Repaint();return;}
            GameObject maria = FindMaria();
            if (!maria) {report="MariaAI nao encontrada na cena.";Repaint();return;}
            if (!EditorUtility.DisplayDialog("Reverter V21", "Desfazer somente a instancia Maria_Visual_V21 e reativar V17? Os assets V21 e o backup permanecem salvos.","Reverter visual","Cancelar")) return;
            var newVisual = maria.transform.Find(NewName);
            if (newVisual) Undo.DestroyObjectImmediate(newVisual.gameObject);
            var old = maria.transform.Find(OldName);
            if (old) {Undo.RecordObject(old.gameObject,"Reativar V17");old.gameObject.SetActive(true);}
            EditorSceneManager.MarkSceneDirty(maria.scene);
            readyToEnable=false;
            report = "Visual V21 removido da cena. V17 reativado. FBX e backups preservados.";
            Repaint();
        }
        private MariaV21AnimationDriver LiveDriver()
        {
            GameObject maria = FindMaria();
            if (!maria) return null;
            Transform visual = maria.transform.Find(NewName);
            return visual ? visual.GetComponent<MariaV21AnimationDriver>() : null;
        }
        private void TestState()
        {
            var driver = LiveDriver();
            if (!driver) {report = "Driver V21 nao encontrado. A cena possui V21?";Repaint();return;}
            string state = Actions[testIndex];
            if (state=="Walk") driver.UseManualSpeed(0.7f);
            else if (state=="Run") driver.UseManualSpeed(2.2f);
            else {driver.UseManualSpeed(0f); driver.PlayAction(state);}
            report = "TESTANDO " + state + " no Play.\nInspecione os movimentos e a anatomia no Game/Scene.";
            Repaint();
        }
        private void Resume()
        {
            var driver=LiveDriver();
            if (!driver) {report="Driver V21 nao encontrado.";Repaint();return;}
            driver.UseAutomaticSpeed(); driver.ReturnToLocomotion();
            report="Locomocao visual automatica retomada.";
            Repaint();
        }
    }
}
#endif
