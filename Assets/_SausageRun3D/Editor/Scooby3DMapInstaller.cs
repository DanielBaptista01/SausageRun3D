#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sausage Run 3D - anexar visual FBX ao player Scooby existente na cena Sala.
/// Nao modifica scripts, Rigidbody, CharacterController, Collider ou Camera do jogador.
/// </summary>
public sealed class Scooby3DMapInstaller : EditorWindow
{
    private const string ExpectedFbx = "Assets/_SausageRun3D/Models/Scooby/Scooby_Unity_Animacoes_v04.fbx";
    private const string ControllerPath = "Assets/_SausageRun3D/Animations/Scooby3D_MapPreview.controller";
    private const string VisualName = "Scooby_Visual3D";

    private static readonly string[] Keys = {
        "CrouchEnter", "CrouchExit", "HangEnter", "HangExit",
        "Idle", "Walk", "Bite", "Jump", "Crouch", "Hang"
    };
    private GameObject fbx;
    private GameObject player;
    private bool hideOldVisuals = true;
    private bool adjustFeetToCollider = false;
    private bool markLoops = true;
    private Vector3 localPosition = Vector3.zero;
    private Vector3 localAngles = Vector3.zero;
    private Vector3 localScale = Vector3.one;

    [MenuItem("Tools/Sausage Run 3D/Scooby/Colocar Scooby 3D no mapa")]
    public static void ShowInstaller()
    {
        var window = GetWindow<Scooby3DMapInstaller>("Scooby | Instalar no mapa");
        window.minSize = new Vector2(480, 470);
        window.Show();
    }

    private void OnEnable()
    {
        fbx = AssetDatabase.LoadAssetAtPath<GameObject>(ExpectedFbx);
        if (fbx == null)
        {
            string[] guids = AssetDatabase.FindAssets("Scooby_Unity_Animacoes_v04 t:Model");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;
                fbx = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (fbx != null) break;
            }
        }
        player = LocatePlayer();
    }

    private static GameObject LocatePlayer()
    {
        Scene activeScene = SceneManager.GetActiveScene();
        GameObject fallback = null;
        GameObject[] all = UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (GameObject go in all)
        {
            if (go.name != "Scooby" || !go.scene.IsValid() || !go.scene.isLoaded) continue;
            if (go.transform.parent != null) continue;
            if (go.scene == activeScene) return go;
            if (fallback == null) fallback = go;
        }
        return fallback;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Sausage Run 3D | Inserir Scooby no mapa", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Este instalador adiciona o FBX animado como FILHO do Scooby que ja existe na Hierarchy. Mantem scripts, fisica, camera, baus e Maria. Funciona na cena aberta, fora do Play Mode.", MessageType.Info);
        fbx = (GameObject)EditorGUILayout.ObjectField("Modelo FBX animado", fbx, typeof(GameObject), false);
        player = (GameObject)EditorGUILayout.ObjectField("Scooby (jogador na cena)", player, typeof(GameObject), true);
        if (GUILayout.Button("Detectar Scooby e FBX novamente")) OnEnable();
        EditorGUILayout.Space(7);
        hideOldVisuals = EditorGUILayout.ToggleLeft("Ocultar a geometria antiga do Scooby (reversivel via Undo)", hideOldVisuals);
        adjustFeetToCollider = EditorGUILayout.ToggleLeft("Ajustar patas a base do Collider do jogador", adjustFeetToCollider);
        markLoops = EditorGUILayout.ToggleLeft("Ativar loop para Idle, Walk, Crouch e Hang no FBX", markLoops);
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Ajustes iniciais do visual (nao mudam o jogador)", EditorStyles.boldLabel);
        localPosition = EditorGUILayout.Vector3Field("Posicao local", localPosition);
        localAngles = EditorGUILayout.Vector3Field("Rotacao local", localAngles);
        localScale = EditorGUILayout.Vector3Field("Escala local", localScale);
        EditorGUILayout.Space(8);
        EditorGUI.BeginDisabledGroup(EditorApplication.isPlaying);
        if (GUILayout.Button("INSTALAR SCOOBY 3D NO JOGADOR", GUILayout.Height(44))) Install();
        EditorGUI.EndDisabledGroup();
        EditorGUILayout.HelpBox("Ao terminar, o modelo aparece como Scooby > Scooby_Visual3D. Pressione Ctrl+S e depois Play. O Animator do filho apenas testa os clipes; mecanicas reais continuam nos scripts atuais.", MessageType.None);
    }

    private static string FindKey(string clipName)
    {
        foreach (string key in Keys)
            if (clipName.IndexOf("Scooby_" + key, StringComparison.OrdinalIgnoreCase) >= 0)
                return key;
        return null;
    }

    private static Dictionary<string, AnimationClip> ReadClips(string path)
    {
        var clips = new Dictionary<string, AnimationClip>();
        foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(path))
        {
            AnimationClip clip = obj as AnimationClip;
            if (clip == null || clip.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) continue;
            string key = FindKey(clip.name);
            if (key != null && !clips.ContainsKey(key)) clips[key] = clip;
        }
        return clips;
    }

    private static void CreateFolders(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static AnimatorController PrepareController(Dictionary<string, AnimationClip> clips)
    {
        CreateFolders("Assets/_SausageRun3D/Animations");
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
            controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        if (controller == null) throw new InvalidOperationException("Nao foi possivel criar o Animator Controller.");
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idle = null;
        foreach (string key in new[] { "Idle", "Walk", "Bite", "Jump", "Crouch", "Hang", "CrouchEnter", "CrouchExit", "HangEnter", "HangExit" })
        {
            AnimationClip clip;
            if (!clips.TryGetValue(key, out clip)) continue;
            AnimatorState state = null;
            foreach (ChildAnimatorState existing in machine.states)
            {
                if (existing.state.name == key) { state = existing.state; break; }
            }
            if (state == null) state = machine.AddState(key);
            state.motion = clip;
            if (key == "Idle") idle = state;
        }
        if (idle != null) machine.defaultState = idle;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static Collider PickPlayerCollider(GameObject root)
    {
        Collider own = root.GetComponent<Collider>();
        if (own != null && own.enabled && !own.isTrigger) return own;
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
        {
            if (c.enabled && !c.isTrigger) return c;
        }
        return null;
    }

    private static int HideOriginalVisuals(GameObject root, GameObject newVisual)
    {
        int changed = 0;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == newVisual.transform || renderer.transform.IsChildOf(newVisual.transform)) continue;
            if (!(renderer is MeshRenderer) && !(renderer is SkinnedMeshRenderer) && !(renderer is SpriteRenderer)) continue;
            if (!renderer.enabled) continue;
            Undo.RecordObject(renderer, "Ocultar visual antigo do Scooby");
            renderer.enabled = false;
            changed++;
        }
        return changed;
    }

    private void Install()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Scooby", "Pare o Play Mode antes de instalar.", "OK");
            return;
        }
        if (fbx == null || player == null)
        {
            EditorUtility.DisplayDialog("Scooby", "Informe o FBX animado e o objeto Scooby da Hierarchy.", "OK");
            return;
        }
        string path = AssetDatabase.GetAssetPath(fbx);
        if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) || !player.scene.IsValid() || !player.scene.isLoaded)
        {
            EditorUtility.DisplayDialog("Scooby", "O primeiro campo deve ser um FBX do Project; o segundo deve ser o jogador existente na cena.", "OK");
            return;
        }
        Transform existing = player.transform.Find(VisualName);
        if (existing != null)
        {
            EditorUtility.DisplayDialog("Scooby ja instalado", "Ja existe Scooby_Visual3D neste jogador. Nao vou criar duplicata. Se quiser refazer, exclua apenas esse filho da Hierarchy e execute novamente.", "OK");
            Selection.activeGameObject = existing.gameObject;
            return;
        }
        if (localScale.x <= 0f || localScale.y <= 0f || localScale.z <= 0f)
        {
            EditorUtility.DisplayDialog("Escala invalida", "Use uma escala local maior que zero nos tres eixos.", "OK");
            return;
        }
        string summary = "Cena: " + player.scene.name + "\nJogador: " + player.name + "\nModelo: " + fbx.name +
            "\n\nOs scripts e colliders existentes nao serao removidos. " +
            (hideOldVisuals ? "Os renderizadores antigos do jogador serao DESATIVADOS (Undo permite reverter)." : "Os visuais antigos permanecerao visiveis.");
        if (!EditorUtility.DisplayDialog("Confirmar instalacao", summary, "Instalar", "Cancelar")) return;

        try
        {
            ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null || importer.animationType != ModelImporterAnimationType.Generic)
            {
                EditorUtility.DisplayDialog("Rig Generic necessario", "No FBX, selecione Rig > Animation Type: Generic, Apply, e depois execute o instalador.", "OK");
                return;
            }
            if (markLoops)
            {
                ModelImporterClipAnimation[] settings = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
                bool modified = false;
                for (int i = 0; i < settings.Length; i++)
                {
                    string key = FindKey(settings[i].name);
                    if (key == null) continue;
                    bool shouldLoop = key == "Idle" || key == "Walk" || key == "Crouch" || key == "Hang";
                    if (settings[i].loopTime == shouldLoop) continue;
                    settings[i].loopTime = shouldLoop;
                    modified = true;
                }
                if (modified)
                {
                    importer.clipAnimations = settings;
                    importer.SaveAndReimport();
                }
            }

            Dictionary<string, AnimationClip> clips = ReadClips(path);
            if (!clips.ContainsKey("Idle") || !clips.ContainsKey("Walk"))
            {
                EditorUtility.DisplayDialog("Clipes ausentes", "Nao encontrei Scooby_Idle e Scooby_Walk no FBX. Confira Animation > Import Animation e exporte as Actions no Blender.", "OK");
                return;
            }
            AnimatorController controller = PrepareController(clips);
            Collider playerCollider = adjustFeetToCollider ? PickPlayerCollider(player) : null;
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject visual = PrefabUtility.InstantiatePrefab(asset, player.scene) as GameObject;
            if (visual == null) throw new InvalidOperationException("Falha ao instanciar o FBX.");
            Undo.RegisterCreatedObjectUndo(visual, "Adicionar Scooby 3D ao mapa");
            Undo.SetTransformParent(visual.transform, player.transform, "Anexar Scooby visual ao jogador");
            visual.name = VisualName;
            visual.transform.localPosition = localPosition;
            visual.transform.localRotation = Quaternion.Euler(localAngles);
            visual.transform.localScale = localScale;

            // O FBX e APENAS VISUAL: nenhum collider importado pode afetar gameplay.
            foreach (Collider c in visual.GetComponentsInChildren<Collider>(true))
            {
                Undo.RecordObject(c, "Desativar colisao do modelo visual");
                c.enabled = false;
            }
            foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true))
            {
                Undo.RecordObject(body, "Evitar fisica dupla do modelo visual");
                body.isKinematic = true;
                body.useGravity = false;
            }
            if (playerCollider != null)
            {
                Renderer[] visuals = visual.GetComponentsInChildren<Renderer>(true);
                if (visuals.Length > 0)
                {
                    float lowest = float.PositiveInfinity;
                    foreach (Renderer r in visuals) if (r.enabled) lowest = Mathf.Min(lowest, r.bounds.min.y);
                    if (!float.IsInfinity(lowest))
                        visual.transform.position += Vector3.up * (playerCollider.bounds.min.y - lowest);
                }
            }
            int hiddenCount = hideOldVisuals ? HideOriginalVisuals(player, visual) : 0;
            Animator animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = Undo.AddComponent<Animator>(visual);
            Undo.RecordObject(animator, "Definir Animator visual do Scooby");
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            Scooby3DMapPreview preview = visual.GetComponent<Scooby3DMapPreview>();
            if (preview == null) preview = Undo.AddComponent<Scooby3DMapPreview>(visual);
            preview.animator = animator;
            preview.playerReference = player.transform;
            preview.hasIdle = clips.ContainsKey("Idle");
            preview.hasWalk = clips.ContainsKey("Walk");
            preview.hasBite = clips.ContainsKey("Bite");
            preview.hasJump = clips.ContainsKey("Jump");
            preview.hasCrouch = clips.ContainsKey("Crouch");
            preview.hasHang = clips.ContainsKey("Hang");
            preview.hasCrouchEnter = clips.ContainsKey("CrouchEnter");
            preview.hasCrouchExit = clips.ContainsKey("CrouchExit");
            preview.hasHangEnter = clips.ContainsKey("HangEnter");
            preview.hasHangExit = clips.ContainsKey("HangExit");
            preview.biteTime = clips.ContainsKey("Bite") ? clips["Bite"].length : .5f;
            preview.jumpTime = clips.ContainsKey("Jump") ? clips["Jump"].length : .8f;
            preview.crouchEnterTime = clips.ContainsKey("CrouchEnter") ? clips["CrouchEnter"].length : .35f;
            preview.crouchExitTime = clips.ContainsKey("CrouchExit") ? clips["CrouchExit"].length : .35f;
            preview.hangEnterTime = clips.ContainsKey("HangEnter") ? clips["HangEnter"].length : .5f;
            preview.hangExitTime = clips.ContainsKey("HangExit") ? clips["HangExit"].length : .5f;
            EditorUtility.SetDirty(preview);
            EditorSceneManager.MarkSceneDirty(player.scene);
            Selection.activeGameObject = visual;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
            Debug.Log("[Scooby] Visual 3D instalado sob " + player.name + ". Clipes=" + clips.Count + ", renderizadores antigos ocultados=" + hiddenCount + ". Salve a cena com Ctrl+S.", visual);
            EditorUtility.DisplayDialog("Scooby instalado na cena", "Concluido!\n\nHierarchy: Scooby > Scooby_Visual3D\nAnimacoes reconhecidas: " + clips.Count + "\nRenderizadores antigos ocultados: " + hiddenCount + "\n\nPressione Ctrl+S e depois Play. Os botoes de teste aparecem no canto superior esquerdo da janela Game.\n\nSe a camera estiver dentro do rosto do personagem, isso sera ajustado separadamente.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Falha na instalacao", "Erro: " + ex.Message + "\nVerifique o Console da Unity. Nao altere os scripts do jogador.", "OK");
        }
    }
}
#endif
