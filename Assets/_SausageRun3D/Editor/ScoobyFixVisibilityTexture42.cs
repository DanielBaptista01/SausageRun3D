#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun3D.EditorTools
{
    /// <summary>
    /// Reparação não destrutiva para o Scooby integrado na cena.
    /// O instalador 39 escondeu a layer do Scooby da sua Camera.cullingMask.
    /// Além disso, o installer 40 não restaurou essa layer nem aplicou textura UV.
    /// </summary>
    public sealed class ScoobyFixVisibilityTexture42 : EditorWindow
    {
        private const string TexturePath = "Assets/_SausageRun3D/Textures/Scooby/T_Scooby_Color_TripoCorrigido.jpg";
        private const string MaterialFolder = "Assets/_SausageRun3D/Materials/Scooby";
        private const string MaterialPath = MaterialFolder + "/M_Scooby_Original_Texturizado_URP.mat";
        private const string BackupFolder = "Assets/_SausageRun3D/Backups";

        private GameObject player;
        private GameObject visualRoot;
        private Camera eyeCamera;
        private Texture2D colorTexture;
        private bool restoreOriginalMesh = true;
        private bool applyCamera = true;
        private bool disableConflictingPlayerCameras = true;
        private bool disableOldEyePositionEnforcer = true;
        private float eyeX = 0f;
        private float eyeY = 0.39f;
        private float eyeZ = -0.38f;
        private float pitch = 9f;
        private float yaw = 0f;
        private float fov = 84f;
        private string report = "";

        [MenuItem("Tools/Sausage Run 3D/Scooby/42 - Restaurar Scooby visivel e texturizado")]
        private static void ShowWindow()
        {
            ScoobyFixVisibilityTexture42 win = GetWindow<ScoobyFixVisibilityTexture42>("Scooby | Camera + Textura");
            win.minSize = new Vector2(590, 550);
            win.Detect();
            win.Show();
        }

        private void OnEnable() { Detect(); }

        private static bool IsSceneObject(GameObject o)
        {
            return o != null && o.scene.IsValid() && o.scene.isLoaded && !EditorUtility.IsPersistent(o);
        }

        private static GameObject FindSceneGO(string name)
        {
            return Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(go => IsSceneObject(go) && go.name == name);
        }

        private void Detect()
        {
            player = FindSceneGO("Scooby");
            visualRoot = player != null ? FindDescendant(player.transform, "Scooby_Visual3D")?.gameObject : FindSceneGO("Scooby_Visual3D");
            var eyeObject = player != null ? FindDescendant(player.transform, "Scooby_Visao_Olhos") : null;
            eyeCamera = eyeObject != null ? eyeObject.GetComponent<Camera>() : null;
            colorTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            if (root == null) return null;
            return root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        }

        private void OnGUI()
        {
            GUILayout.Label("Scooby - reparar invisibilidade e textura original", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "CORRECAO DO BUG: A etapa 39 deixou o modelo em uma camada escondida da camera FPS. " +
                "Esta etapa torna o modelo visivel, aplica a textura UV original (olhos, focinho e peito) " +
                "e impede o script antigo de bloquear a rotacao vertical da camera.", MessageType.Warning);

            player = (GameObject)EditorGUILayout.ObjectField("Jogador (Scooby)", player, typeof(GameObject), true);
            visualRoot = (GameObject)EditorGUILayout.ObjectField("Visual (Scooby_Visual3D)", visualRoot, typeof(GameObject), true);
            eyeCamera = (Camera)EditorGUILayout.ObjectField("Camera (Scooby_Visao_Olhos)", eyeCamera, typeof(Camera), true);
            colorTexture = (Texture2D)EditorGUILayout.ObjectField("Textura original corrigida", colorTexture, typeof(Texture2D), false);

            restoreOriginalMesh = EditorGUILayout.ToggleLeft("Restaurar mesh original do FBX (somente se for correspondencia segura)", restoreOriginalMesh);
            applyCamera = EditorGUILayout.ToggleLeft("Configurar camera de visao do Scooby", applyCamera);
            disableConflictingPlayerCameras = EditorGUILayout.ToggleLeft("Desativar outras cameras filhas do jogador", disableConflictingPlayerCameras);
            disableOldEyePositionEnforcer = EditorGUILayout.ToggleLeft("Liberar rotacao vertical (desativar script antigo que trava a camera)", disableOldEyePositionEnforcer);

            using (new EditorGUI.DisabledScope(!applyCamera))
            {
                EditorGUILayout.Space(4);
                GUILayout.Label("Camera local - ajuste fino depois do teste", EditorStyles.boldLabel);
                eyeX = EditorGUILayout.FloatField("Posicao X", eyeX);
                eyeY = EditorGUILayout.Slider("Altura Y", eyeY, 0.22f, 0.65f);
                eyeZ = EditorGUILayout.Slider("Recuo Z (negativo = mais atras)", eyeZ, -0.80f, 0.15f);
                pitch = EditorGUILayout.Slider("Inclinacao inicial X", pitch, -20f, 35f);
                yaw = EditorGUILayout.Slider("Rotacao Y (corrigir direcao)", yaw, -180f, 180f);
                fov = EditorGUILayout.Slider("Campo de visao (FOV)", fov, 60f, 100f);
            }
            EditorGUILayout.Space(9);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("APLICAR CORRECAO (com backup)", GUILayout.Height(40))) ApplyAll();
            }
            if (GUILayout.Button("Atualizar deteccao")) Detect();
            if (GUILayout.Button("Ver diagnostico sem alterar a cena")) report = Diagnose();
            if (!string.IsNullOrEmpty(report))
            {
                EditorGUILayout.HelpBox(report, MessageType.Info);
                if (GUILayout.Button("Copiar diagnostico")) EditorGUIUtility.systemCopyBuffer = report;
            }
        }

        private string Diagnose()
        {
            var b = new StringBuilder();
            b.AppendLine("Diagnostico Scooby / Cena: " + SceneManager.GetActiveScene().name);
            if (player == null) b.AppendLine("ERRO: jogador Scooby nao encontrado.");
            if (visualRoot == null) b.AppendLine("ERRO: Scooby_Visual3D nao encontrado.");
            if (eyeCamera == null) b.AppendLine("ERRO: Scooby_Visao_Olhos nao encontrada.");
            else
            {
                b.AppendLine("Camera ativa: " + eyeCamera.enabled + ", CullingMask: " + eyeCamera.cullingMask);
                b.AppendLine("Camera local pos: " + eyeCamera.transform.localPosition);
                b.AppendLine("Camera local Euler: " + eyeCamera.transform.localEulerAngles);
            }
            if (visualRoot != null)
            {
                var renderers = visualRoot.GetComponentsInChildren<Renderer>(true);
                b.AppendLine("Renderers: " + renderers.Length);
                foreach (Renderer r in renderers)
                {
                    int bit = 1 << r.gameObject.layer;
                    bool visibleByCamera = eyeCamera != null && (eyeCamera.cullingMask & bit) != 0;
                    b.AppendLine("- " + r.name + ", layer " + r.gameObject.layer + " (" + LayerMask.LayerToName(r.gameObject.layer) + ")" +
                        ", habilitado " + r.enabled + ", Camera desenha camada " + visibleByCamera);
                    if (r is SkinnedMeshRenderer sk) b.AppendLine("  Mesh " + (sk.sharedMesh != null ? sk.sharedMesh.name : "NULA") +
                        ", submeshes " + (sk.sharedMesh != null ? sk.sharedMesh.subMeshCount : 0) + ", materiais " + sk.sharedMaterials.Length);
                }
            }
            b.AppendLine("Textura UV: " + (colorTexture != null ? AssetDatabase.GetAssetPath(colorTexture) : "FALTANDO"));
            return b.ToString();
        }

        private void ApplyAll()
        {
            if (player == null || visualRoot == null || eyeCamera == null)
            {
                EditorUtility.DisplayDialog("Scooby", "O jogador, visual ou camera nao foram encontrados. Escolha os objetos nos campos e tente novamente.", "OK");
                return;
            }
            if (colorTexture == null)
            {
                EditorUtility.DisplayDialog("Scooby", "Textura nao encontrada. Reimporte a pasta Textures/Scooby do ZIP ou indique a Color.jpg correta.", "OK");
                return;
            }
            if (visualRoot.transform != player.transform && !visualRoot.transform.IsChildOf(player.transform))
            {
                EditorUtility.DisplayDialog("Scooby", "O visual selecionado nao e filho do jogador Scooby. Confirme a Hierarchy.", "OK");
                return;
            }
            if (eyeCamera.transform != player.transform && !eyeCamera.transform.IsChildOf(player.transform))
            {
                EditorUtility.DisplayDialog("Scooby", "A camera selecionada nao e filha do jogador Scooby. Confirme a Hierarchy.", "OK");
                return;
            }
            try
            {
                if (!CreateBackup()) return;
                int restoredMeshes = 0;
                int materialCount = 0;
                int rendererCount = 0;
                int layerChanges = 0;
                Material texturedMaterial = CreateOrUpdateTexturedMaterial();

                // A maioria dos materiais/meshes anteriores foi gerada artificialmente.
                // O mapa Color original se aplica ao UV original, sem classificacao heuristica de triangulos.
                SkinnedMeshRenderer[] skinned = visualRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                Mesh preservedOriginal = FindSavedOriginalMesh(eyeCamera.gameObject);
                foreach (SkinnedMeshRenderer sm in skinned)
                {
                    Undo.RecordObject(sm, "Scooby: restaurar mesh e textura");
                    if (restoreOriginalMesh && sm.sharedMesh != null && sm.sharedMesh.name.Contains("Scooby_Cores_Geradas"))
                    {
                        Mesh candidate = preservedOriginal != null && MeshCompatible(sm, preservedOriginal) ? preservedOriginal : FindFBXMesh(sm);
                        if (candidate != null && candidate != sm.sharedMesh)
                        {
                            sm.sharedMesh = candidate;
                            restoredMeshes++;
                        }
                    }
                    int n = sm.sharedMesh == null ? 1 : Mathf.Max(1, sm.sharedMesh.subMeshCount);
                    sm.sharedMaterials = Enumerable.Repeat(texturedMaterial, n).ToArray();
                    sm.enabled = true;
                    sm.forceRenderingOff = false;
                    sm.updateWhenOffscreen = true;
                    EditorUtility.SetDirty(sm);
                    materialCount += n;
                    rendererCount++;
                }
                foreach (Renderer r in visualRoot.GetComponentsInChildren<Renderer>(true))
                {
                    if (r is SkinnedMeshRenderer) continue;
                    Undo.RecordObject(r, "Scooby: reparar visibilidade");
                    r.enabled = true;
                    r.forceRenderingOff = false;
                    if (r.sharedMaterials.Length > 0)
                        r.sharedMaterials = Enumerable.Repeat(texturedMaterial, r.sharedMaterials.Length).ToArray();
                    EditorUtility.SetDirty(r);
                    rendererCount++;
                }

                // Corrige a CAUSA do Scooby invisivel. Muda somente a hierarquia visual.
                foreach (Transform t in visualRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (t.gameObject.layer != 0)
                    {
                        Undo.RecordObject(t.gameObject, "Scooby: layer Default visivel");
                        t.gameObject.layer = 0;
                        layerChanges++;
                    }
                }

                // Reparar culling mask preservando o restante do mapa.
                Undo.RecordObject(eyeCamera, "Scooby: recuperar culling mask");
                eyeCamera.cullingMask |= 1 << 0;
                foreach (var r in visualRoot.GetComponentsInChildren<Renderer>(true))
                    eyeCamera.cullingMask |= 1 << r.gameObject.layer;
                eyeCamera.enabled = true;
                eyeCamera.orthographic = false;
                eyeCamera.nearClipPlane = 0.03f;
                eyeCamera.fieldOfView = fov;
                eyeCamera.gameObject.SetActive(true);
                if (eyeCamera.gameObject.tag != "MainCamera") eyeCamera.gameObject.tag = "MainCamera";

                if (disableConflictingPlayerCameras)
                {
                    foreach (Camera camera in player.GetComponentsInChildren<Camera>(true))
                    {
                        if (camera == eyeCamera) continue;
                        Undo.RecordObject(camera, "Scooby: desativar camera duplicada");
                        camera.enabled = false;
                        AudioListener otherListener = camera.GetComponent<AudioListener>();
                        if (otherListener != null)
                        {
                            Undo.RecordObject(otherListener, "Scooby: evitar audio duplicado");
                            otherListener.enabled = false;
                        }
                        // A MainCamera fica exclusivamente na camera dos olhos dentro do jogador.
                        if (camera.gameObject.tag == "MainCamera") camera.gameObject.tag = "Untagged";
                    }
                }
                AudioListener ear = eyeCamera.GetComponent<AudioListener>();
                if (ear == null) ear = Undo.AddComponent<AudioListener>(eyeCamera.gameObject);
                ear.enabled = true;

                // Scripts da versao antiga sobrescreviam o angulo em LateUpdate,
                // bloqueando o mouse na vertical. Mantemos o ScoobyOlharVertical41.
                if (disableOldEyePositionEnforcer)
                {
                    foreach (MonoBehaviour mb in eyeCamera.GetComponents<MonoBehaviour>())
                    {
                        if (mb == null || mb.GetType().Name != "ScoobyEyeViewSettings") continue;
                        Undo.RecordObject(mb, "Scooby: liberar rotacao vertical");
                        var serialized = new SerializedObject(mb);
                        var keep = serialized.FindProperty("keepApplied");
                        if (keep != null) { keep.boolValue = false; serialized.ApplyModifiedProperties(); }
                        mb.enabled = false;
                        EditorUtility.SetDirty(mb);
                    }
                }
                if (applyCamera)
                {
                    Undo.RecordObject(eyeCamera.transform, "Scooby: posicionar camera sobre o dorso");
                    eyeCamera.transform.localPosition = new Vector3(eyeX, eyeY, eyeZ);
                    eyeCamera.transform.localRotation = Quaternion.Euler(pitch, yaw, 0f);
                }

                EditorUtility.SetDirty(eyeCamera);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                report = Diagnose() + "\nAplicado: " + rendererCount + " renderizadores, " + restoredMeshes +
                    " mesh(es) restaurada(s), " + materialCount + " slots de material texturizado(s), " + layerChanges + " layers corrigidas.";
                Debug.Log("[Scooby FIX 42]\n" + report);
                EditorUtility.DisplayDialog("Scooby corrigido", "Textura UV e visibilidade corrigidas. Agora faca Ctrl+S e teste em Play. Se o modelo aparecer invertido, ajuste Rotacao Y nesta janela e aplique novamente.\n\n" +
                    "Restauracoes de mesh: " + restoredMeshes + "; cameras anteriores preservadas (desativadas).", "OK");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Erro no reparo", "Falha ao aplicar. Seu backup da cena foi preservado. Veja o Console e envie o erro.\n" + ex.Message, "OK");
            }
        }

        private static bool MeshCompatible(SkinnedMeshRenderer r, Mesh candidate)
        {
            if (r.sharedMesh == null || candidate == null) return false;
            if (r.sharedMesh.vertexCount != candidate.vertexCount) return false;
            try
            {
                if (r.sharedMesh.bindposes.Length != candidate.bindposes.Length) return false;
                if (candidate.bindposes.Length == 0 && r.bones.Length > 0) return false;
                return true;
            }
            catch (UnityException)
            {
                // Nao substituir mesh se o FBX impedir a leitura dos bindposes.
                return false;
            }
        }

        private static Mesh FindSavedOriginalMesh(GameObject camera)
        {
            foreach (MonoBehaviour mb in camera.GetComponents<MonoBehaviour>())
            {
                if (mb == null || mb.GetType().Name != "ScoobyEyeViewSettings") continue;
                var so = new SerializedObject(mb);
                var oldMesh = so.FindProperty("originalMesh");
                if (oldMesh != null && oldMesh.objectReferenceValue is Mesh m && m != null)
                    return m;
            }
            return null;
        }

        private static Mesh FindFBXMesh(SkinnedMeshRenderer renderer)
        {
            if (renderer == null || renderer.sharedMesh == null) return null;
            var path = AssetDatabase.GetAssetPath(renderer.sharedMesh);
            // Nunca tenta usar a malha gerada como a fonte.
            if (!string.IsNullOrEmpty(path) && path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                return renderer.sharedMesh;
            foreach (string id in AssetDatabase.FindAssets("t:Model", new[] { "Assets/_SausageRun3D/Models" }))
            {
                var assetPath = AssetDatabase.GUIDToAssetPath(id);
                if (!assetPath.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase) ||
                    assetPath.IndexOf("Scooby", StringComparison.OrdinalIgnoreCase) < 0) continue;
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(assetPath).OfType<Mesh>())
                {
                    if (MeshCompatible(renderer, m) &&
                        m.name.IndexOf("Scooby", StringComparison.OrdinalIgnoreCase) >= 0)
                        return m;
                }
            }
            return null;
        }

        private Material CreateOrUpdateTexturedMaterial()
        {
            EnsureFolder(MaterialFolder);
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (mat == null)
            {
                Shader initial = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (initial == null) throw new InvalidOperationException("Nao existe shader URP/Lit nem Standard no projeto.");
                mat = new Material(initial) { name = "M_Scooby_Original_Texturizado_URP" };
                AssetDatabase.CreateAsset(mat, MaterialPath);
            }
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            mat.shader = shader;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", colorTexture);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", colorTexture);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.18f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static bool CreateBackup()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Salvar", "Salve a cena antes de reparar o Scooby.", "OK");
                return false;
            }
            EnsureFolder(BackupFolder);
            string dst = BackupFolder + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                         "_AntesReparoScooby42_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            if (!EditorSceneManager.SaveScene(scene, dst, true))
            {
                EditorUtility.DisplayDialog("Backup", "Nao consegui salvar uma copia de seguranca da cena.", "OK");
                return false;
            }
            Debug.Log("[Scooby FIX 42] Backup: " + dst);
            return true;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string parent = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                if (!AssetDatabase.IsValidFolder(parent + "/" + parts[i]))
                    AssetDatabase.CreateFolder(parent, parts[i]);
                parent += "/" + parts[i];
            }
        }
    }
}
#endif
