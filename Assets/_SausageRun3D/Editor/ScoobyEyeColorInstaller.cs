#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.Scooby;

namespace SausageRun3D.EditorTools
{
    public class ScoobyEyeColorInstaller : EditorWindow
    {
        private const string GeneratedRoot = "Assets/_SausageRun3D/Models/Scooby/Generated_EyeColor";
        private const string HiddenLayerName = "Scooby_SemVisaoFPS";
        private GameObject player;
        private GameObject visual;
        private Camera oldCamera;
        private bool tryOriginalTexture = true;
        private Texture2D chosenTexture;
        private bool automaticDetails = true;
        private bool allowReadWriteReimport = true;
        private float fieldOfView = 84f;
        private float downwardAngle = 4f;
        private float yawCorrection;
        private float forwardEyeOffset = 0.06f;
        private float verticalEyeOffset;
        private string info = "";

        [MenuItem("Tools/Sausage Run 3D/Scooby/39 - Corrigir cores e camera dos olhos")]
        public static void Open()
        {
            var window = GetWindow<ScoobyEyeColorInstaller>("Scooby - Cor e Visao");
            window.minSize = new Vector2(485, 560);
            window.AutoDetect();
            window.Show();
        }

        private void OnEnable() { AutoDetect(); }

        private static GameObject FindSceneObject(string objName)
        {
            return Resources.FindObjectsOfTypeAll<GameObject>()
                .FirstOrDefault(go => go != null && go.name == objName &&
                    go.scene.IsValid() && go.scene.isLoaded &&
                    !EditorUtility.IsPersistent(go));
        }

        private void AutoDetect()
        {
            visual = FindSceneObject("Scooby_Visual3D");
            player = FindSceneObject("Scooby");
            if (player == null && visual != null) player = visual.transform.parent != null ? visual.transform.parent.gameObject : null;
            oldCamera = Camera.main;
            if (oldCamera == null)
            {
                oldCamera = Resources.FindObjectsOfTypeAll<Camera>()
                    .FirstOrDefault(c => c != null && c.gameObject.scene.IsValid() &&
                        c.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(c) &&
                        c.GetComponent<ScoobyEyeViewSettings>() == null);
            }
        }

        private void OnGUI()
        {
            GUILayout.Label("Scooby · Pelagem + visao em primeira pessoa", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Mantem Rigidbody, colisores, scripts, Animator e mecanicas. Cria materiais sem sobrescrever o FBX e uma nova camera na altura dos olhos.", MessageType.Info);
            player = (GameObject)EditorGUILayout.ObjectField("Jogador Scooby", player, typeof(GameObject), true);
            visual = (GameObject)EditorGUILayout.ObjectField("Filho Scooby_Visual3D", visual, typeof(GameObject), true);
            oldCamera = (Camera)EditorGUILayout.ObjectField("Camera atual", oldCamera, typeof(Camera), true);
            EditorGUILayout.Space(4);
            tryOriginalTexture = EditorGUILayout.ToggleLeft("Usar textura original, se estiver no projeto", tryOriginalTexture);
            chosenTexture = (Texture2D)EditorGUILayout.ObjectField("Textura Color/Albedo (opcional)", chosenTexture, typeof(Texture2D), false);
            automaticDetails = EditorGUILayout.ToggleLeft("Criar cores por regioes se nao encontrar textura", automaticDetails);
            allowReadWriteReimport = EditorGUILayout.ToggleLeft("Habilitar Read/Write no FBX, se necessario", allowReadWriteReimport);
            EditorGUILayout.Space(4);
            fieldOfView = EditorGUILayout.Slider("Campo de visao (FOV)", fieldOfView, 60, 105);
            downwardAngle = EditorGUILayout.Slider("Olhar levemente para baixo", downwardAngle, -12, 20);
            yawCorrection = EditorGUILayout.Slider("Corrigir direcao horizontal", yawCorrection, -180, 180);
            forwardEyeOffset = EditorGUILayout.Slider("Avancar olhos (m)", forwardEyeOffset, -0.10f, 0.25f);
            verticalEyeOffset = EditorGUILayout.Slider("Altura extra (m)", verticalEyeOffset, -0.16f, 0.16f);
            EditorGUILayout.Space(8);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("APLICAR CORES + CAMERA EM PRIMEIRA PESSOA", GUILayout.Height(44))) Apply();
                EditorGUILayout.Space(5);
                if (GUILayout.Button("RESTABELECER CAMERA E MALHA ANTERIORES", GUILayout.Height(28))) Restore();
            }
            if (GUILayout.Button("Detectar novamente")) AutoDetect();
            EditorGUILayout.Space(10);
            EditorGUILayout.HelpBox("A camera do proprio Scooby oculta o modelo apenas para esta camera, evitando ver o interior da cabeca. Outros observadores continuam vendo o Scooby. A paleta gerada e aproximada se o FBX nao tiver a textura de cor.", MessageType.None);
            if (!string.IsNullOrEmpty(info)) EditorGUILayout.HelpBox(info, MessageType.Info);
            EditorGUILayout.LabelField("Depois: ajuste fino no Inspector de Scooby_Visao_Olhos.", EditorStyles.miniLabel);
        }

        private void Apply()
        {
            if (player == null || visual == null)
            {
                EditorUtility.DisplayDialog("Scooby", "Selecione o Scooby original e seu filho Scooby_Visual3D.", "OK");
                return;
            }
            if (!visual.transform.IsChildOf(player.transform))
            {
                EditorUtility.DisplayDialog("Scooby", "Scooby_Visual3D precisa ser filho do jogador Scooby.", "OK");
                return;
            }
            SkinnedMeshRenderer renderer = visual.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (renderer == null || renderer.sharedMesh == null)
            {
                EditorUtility.DisplayDialog("Scooby", "Nao encontrei Skinned Mesh Renderer / Mesh na hierarquia do Scooby_Visual3D.", "OK");
                return;
            }
            if (player.GetComponentInChildren<ScoobyEyeViewSettings>(true) != null)
            {
                EditorUtility.DisplayDialog("Ja instalado", "A visao do Scooby ja existe. Use RESTABELECER antes de aplicar novamente ou ajuste Scooby_Visao_Olhos no Inspector.", "OK");
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Scooby", "Saia do Play Mode antes de instalar.", "OK");
                return;
            }
            int hiddenLayer = GetOrCreateHiddenLayer();
            if (hiddenLayer < 0)
            {
                EditorUtility.DisplayDialog("Scooby", "Sem layer livre entre 8 e 31. Libere uma camada de usuario para ocultar o rosto na visao FPS.", "OK");
                return;
            }
            if (!BackupActiveScene()) return;

            try
            {
                MakeFolder(GeneratedRoot);
                GameObject[] hierarchy = visual.GetComponentsInChildren<Transform>(true).Select(t => t.gameObject).ToArray();
                int[] formerLayers = hierarchy.Select(go => go.layer).ToArray();
                Mesh originalMesh = renderer.sharedMesh;
                Material[] formerMaterials = renderer.sharedMaterials;
                if (automaticDetails && allowReadWriteReimport && !originalMesh.isReadable)
                {
                    string originalPath = AssetDatabase.GetAssetPath(originalMesh);
                    ModelImporter modelImporter = AssetImporter.GetAtPath(originalPath) as ModelImporter;
                    if (modelImporter != null)
                    {
                        modelImporter.isReadable = true;
                        modelImporter.SaveAndReimport();
                        // Reimportacao preserva o prefab FBX e suas Actions; atualiza a referencia.
                        if (renderer != null && renderer.sharedMesh != null) originalMesh = renderer.sharedMesh;
                    }
                }
                Undo.RecordObject(renderer, "Scooby materiais antigos");
                string paintingMode = ApplyPalette(renderer);

                // Guardar o estado antes de desligar a camera antiga.
                Camera prior = oldCamera;
                bool cameraWasOn = prior != null && prior.enabled;
                AudioListener priorListener = prior != null ? prior.GetComponent<AudioListener>() : null;
                bool listenerWasOn = priorListener != null && priorListener.enabled;

                var cameraGO = new GameObject("Scooby_Visao_Olhos");
                Undo.RegisterCreatedObjectUndo(cameraGO, "Criar camera dos olhos do Scooby");
                cameraGO.transform.SetParent(player.transform, false);
                var newCamera = cameraGO.AddComponent<Camera>();
                if (prior != null) newCamera.CopyFrom(prior);
                newCamera.enabled = true;
                newCamera.orthographic = false;
                newCamera.fieldOfView = fieldOfView;
                newCamera.nearClipPlane = 0.03f;
                newCamera.cullingMask = (prior != null ? prior.cullingMask : ~0) & ~(1 << hiddenLayer);
                cameraGO.tag = "MainCamera";

                Vector3 eye, forward;
                CalculateEye(renderer, player.transform, out eye, out forward);
                eye += forward * forwardEyeOffset + Vector3.up * verticalEyeOffset;
                cameraGO.transform.position = eye;
                cameraGO.transform.rotation = Quaternion.LookRotation(forward, Vector3.up) *
                    Quaternion.Euler(downwardAngle, yawCorrection, 0);

                var settings = cameraGO.AddComponent<ScoobyEyeViewSettings>();
                settings.localEyePosition = cameraGO.transform.localPosition;
                settings.localEyeEuler = cameraGO.transform.localEulerAngles;
                settings.fieldOfView = fieldOfView;
                settings.nearClip = 0.03f;
                settings.previousCamera = prior;
                settings.previousCameraEnabled = cameraWasOn;
                settings.previousListener = priorListener;
                settings.previousListenerEnabled = listenerWasOn;
                settings.scoobyRenderer = renderer;
                settings.originalMesh = originalMesh;
                settings.originalMaterials = formerMaterials;
                settings.affectedObjects = hierarchy;
                settings.previousLayers = formerLayers;

                foreach (var item in hierarchy)
                {
                    Undo.RecordObject(item, "Ocultar Scooby somente da camera FPS");
                    item.layer = hiddenLayer;
                    EditorUtility.SetDirty(item);
                }
                if (prior != null)
                {
                    Undo.RecordObject(prior, "Desativar camera externa");
                    prior.enabled = false;
                    EditorUtility.SetDirty(prior);
                }
                if (priorListener != null)
                {
                    Undo.RecordObject(priorListener, "Desativar AudioListener antigo");
                    priorListener.enabled = false;
                }
                if (priorListener != null || UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).All(l => !l.enabled))
                    cameraGO.AddComponent<AudioListener>();

                // Canvases em Screen Space - Camera devem acompanhar a nova camera.
                foreach (var canvas in Resources.FindObjectsOfTypeAll<Canvas>())
                {
                    if (canvas == null || canvas.gameObject.scene != player.scene) continue;
                    if (canvas.renderMode != RenderMode.ScreenSpaceCamera || canvas.worldCamera != prior) continue;
                    Undo.RecordObject(canvas, "Trocar camera do Canvas");
                    canvas.worldCamera = newCamera;
                }

                EditorUtility.SetDirty(settings);
                EditorUtility.SetDirty(renderer);
                EditorSceneManager.MarkSceneDirty(player.scene);
                AssetDatabase.SaveAssets();
                Selection.activeGameObject = cameraGO;
                info = "Instalado! " + paintingMode + ". Camera em Scooby_Visao_Olhos; ajuste Y / rotacao ali se necessario. CENA AINDA PRECISA SER SALVA (Ctrl+S).";
                Debug.Log("[Scooby] " + info);
                EditorUtility.DisplayDialog("Scooby instalado", "Cores e visao dos olhos aplicadas. Salve a cena (Ctrl+S) e teste com Play.\n\n" + paintingMode, "OK");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Erro Scooby", "Erro ao aplicar. Use Ctrl+Z / backup da cena e envie a mensagem do Console.\n" + ex.Message, "OK");
            }
        }

        private void Restore()
        {
            if (player == null) AutoDetect();
            if (player == null) return;
            var settings = player.GetComponentInChildren<ScoobyEyeViewSettings>(true);
            if (settings == null)
            {
                info = "Nenhuma instalacao desta ferramenta encontrada no jogador.";
                return;
            }
            if (settings.scoobyRenderer != null)
            {
                Undo.RecordObject(settings.scoobyRenderer, "Restaurar malha Scooby");
                if (settings.originalMesh != null) settings.scoobyRenderer.sharedMesh = settings.originalMesh;
                if (settings.originalMaterials != null) settings.scoobyRenderer.sharedMaterials = settings.originalMaterials;
            }
            if (settings.affectedObjects != null && settings.previousLayers != null)
            {
                int total = Mathf.Min(settings.affectedObjects.Length, settings.previousLayers.Length);
                for (int i = 0; i < total; i++)
                {
                    if (settings.affectedObjects[i] == null) continue;
                    Undo.RecordObject(settings.affectedObjects[i], "Restaurar layer Scooby");
                    settings.affectedObjects[i].layer = settings.previousLayers[i];
                }
            }
            if (settings.previousCamera != null) settings.previousCamera.enabled = settings.previousCameraEnabled;
            if (settings.previousListener != null) settings.previousListener.enabled = settings.previousListenerEnabled;
            Camera newCam = settings.GetComponent<Camera>();
            foreach (var c in Resources.FindObjectsOfTypeAll<Canvas>())
            {
                if (c != null && c.gameObject.scene == player.scene && c.worldCamera == newCam)
                    c.worldCamera = settings.previousCamera;
            }
            Undo.DestroyObjectImmediate(settings.gameObject);
            EditorSceneManager.MarkSceneDirty(player.scene);
            info = "Camera externa, mesh, materiais e layers restaurados. Salve com Ctrl+S.";
        }

        private static bool BackupActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Salvar cena", "Salve a cena atual antes de instalar o Scooby.", "OK");
                return false;
            }
            MakeFolder("Assets/_SausageRun3D/Backups");
            string name = Path.GetFileNameWithoutExtension(scene.path);
            string dst = "Assets/_SausageRun3D/Backups/" + name + "_AntesOlhosCor_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            if (!EditorSceneManager.SaveScene(scene, dst, true))
            {
                EditorUtility.DisplayDialog("Backup", "Nao foi possivel salvar copia de seguranca da cena.", "OK");
                return false;
            }
            Debug.Log("[Scooby] Backup criado em " + dst);
            return true;
        }

        private static void MakeFolder(string path)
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

        private static int GetOrCreateHiddenLayer()
        {
            int existing = LayerMask.NameToLayer(HiddenLayerName);
            if (existing >= 0) return existing;
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return -1;
            var manager = new SerializedObject(assets[0]);
            var layers = manager.FindProperty("layers");
            if (layers == null) return -1;
            for (int i = 8; i < 32; i++)
            {
                var el = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(el.stringValue)) continue;
                el.stringValue = HiddenLayerName;
                manager.ApplyModifiedProperties();
                AssetDatabase.SaveAssets();
                return i;
            }
            return -1;
        }

        private static Transform FindBone(SkinnedMeshRenderer renderer, params string[] tokens)
        {
            Transform[] bones = renderer.bones ?? Array.Empty<Transform>();
            foreach (string token in tokens)
            {
                Transform exact = bones.FirstOrDefault(b => b != null && b.name.Equals(token, StringComparison.OrdinalIgnoreCase));
                if (exact != null) return exact;
            }
            foreach (string token in tokens)
            {
                Transform part = bones.FirstOrDefault(b => b != null && b.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
                if (part != null) return part;
            }
            return null;
        }

        private static void CalculateEye(SkinnedMeshRenderer renderer, Transform player, out Vector3 eye, out Vector3 forward)
        {
            Transform head = FindBone(renderer, "head", "cranium", "neck");
            Transform hip = FindBone(renderer, "pelvis", "hips", "spine.003", "spine.002", "tail.001");
            Vector3 axis = head != null && hip != null ? head.position - hip.position : player.forward;
            axis.y = 0f;
            forward = axis.sqrMagnitude > 0.00001f ? axis.normalized : player.forward;
            forward.y = 0f;
            forward.Normalize();
            Bounds bounds = renderer.bounds;
            float height = Mathf.Max(0.2f, bounds.size.y);
            if (head != null)
            {
                eye = head.position + Vector3.up * (height * 0.035f);
                eye.y = Mathf.Clamp(eye.y, bounds.min.y + height * 0.52f, bounds.max.y - height * 0.055f);
            }
            else
            {
                eye = bounds.center + Vector3.up * (height * 0.30f) + forward * (Mathf.Max(bounds.size.x, bounds.size.z) * 0.33f);
            }
        }

        private string ApplyPalette(SkinnedMeshRenderer renderer)
        {
            Texture2D original = chosenTexture != null ? chosenTexture : (tryOriginalTexture ? FindScoobyTexture(renderer) : null);
            if (original != null)
            {
                Material material = CreateMaterial("Scooby_TexturaOriginal", new Color(1, 1, 1, 1), original);
                renderer.sharedMaterials = Enumerable.Repeat(material, Math.Max(1, renderer.sharedMesh.subMeshCount)).ToArray();
                return "Textura original aplicada (" + original.name + ")";
            }

            if (!automaticDetails)
            {
                renderer.sharedMaterials = new[] { CreateMaterial("Scooby_Caramelo", new Color32(185, 99, 53, 255), null) };
                return "Material caramelo aplicado (sem textura original)";
            }
            Mesh src = renderer.sharedMesh;
            if (!src.isReadable)
            {
                // FBX pode vir com Read/Write desativado. Nao alterar import settings sem consentimento.
                renderer.sharedMaterials = Enumerable.Repeat(CreateMaterial("Scooby_Caramelo", new Color32(185, 99, 53, 255), null), Math.Max(1, src.subMeshCount)).ToArray();
                return "Caramelo aplicado; para olhos/peito/orelhas, marque Read/Write Enabled no FBX e rode novamente";
            }

            var paint = new Material[]
            {
                CreateMaterial("Scooby_01_Pelagem_Caramelo", new Color32(185, 99, 53, 255), null),
                CreateMaterial("Scooby_02_Orelhas_Castanhas", new Color32(126, 60, 37, 255), null),
                CreateMaterial("Scooby_03_Peito_Creme", new Color32(232, 220, 201, 255), null),
                CreateMaterial("Scooby_04_Nariz_Preto", new Color32(35, 32, 29, 255), null),
                CreateMaterial("Scooby_05_Olhos_Escuros", new Color32(26, 24, 22, 255), null)
            };
            var originalTris = src.triangles;
            Vector3[] verts = src.vertices;
            Vector3[] localVerts = verts;
            Mesh baked = new Mesh();
            try
            {
                renderer.BakeMesh(baked);
                if (baked.vertexCount == verts.Length) localVerts = baked.vertices;
            }
            catch (Exception ex) { Debug.LogWarning("[Scooby] Usando vertices originais: " + ex.Message); }
            Vector3[] world = localVerts.Select(v => renderer.transform.TransformPoint(v)).ToArray();
            DestroyImmediate(baked);

            Transform head = FindBone(renderer, "head", "cranium", "neck");
            Transform hip = FindBone(renderer, "pelvis", "hips", "spine.003", "spine.002", "tail.001");
            Vector3 axis = head != null && hip != null ? head.position - hip.position : renderer.transform.forward;
            axis.y = 0f;
            if (axis.sqrMagnitude < 0.000001f) axis = Vector3.forward;
            axis.Normalize();
            Vector3 side = Vector3.Cross(Vector3.up, axis).normalized;
            float minX = float.PositiveInfinity, maxX = float.NegativeInfinity;
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            float minSide = float.PositiveInfinity, maxSide = float.NegativeInfinity;
            foreach (Vector3 v in world)
            {
                float x = Vector3.Dot(v, axis), s = Vector3.Dot(v, side);
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, v.y); maxY = Mathf.Max(maxY, v.y);
                minSide = Mathf.Min(minSide, s); maxSide = Mathf.Max(maxSide, s);
            }
            float longSpan = Mathf.Max(0.00001f, maxX - minX);
            float heightSpan = Mathf.Max(0.00001f, maxY - minY);
            float centerSide = (minSide + maxSide) * 0.5f;
            float halfSide = Mathf.Max(0.00001f, (maxSide - minSide) * 0.5f);

            int[] parent = new int[verts.Length];
            for (int i = 0; i < parent.Length; i++) parent[i] = i;
            for (int i = 0; i < originalTris.Length; i += 3)
            {
                Union(parent, originalTris[i], originalTris[i + 1]);
                Union(parent, originalTris[i], originalTris[i + 2]);
            }
            var componentCount = new Dictionary<int, int>();
            for (int i = 0; i < originalTris.Length; i += 3)
            {
                int root = Root(parent, originalTris[i]);
                componentCount[root] = componentCount.TryGetValue(root, out int count) ? count + 1 : 1;
            }
            int maxComponentSize = componentCount.Count > 0 ? componentCount.Values.Max() : 0;
            var grouped = new List<int>[paint.Length];
            for (int i = 0; i < grouped.Length; i++) grouped[i] = new List<int>();
            for (int i = 0; i < originalTris.Length; i += 3)
            {
                int a = originalTris[i], b = originalTris[i + 1], c = originalTris[i + 2];
                Vector3 center = (world[a] + world[b] + world[c]) / 3f;
                float longitudinal = Mathf.Clamp01((Vector3.Dot(center, axis) - minX) / longSpan);
                float vertical = Mathf.Clamp01((center.y - minY) / heightSpan);
                float sideways = Mathf.Abs((Vector3.Dot(center, side) - centerSide) / halfSide);
                int size = componentCount[Root(parent, a)];
                bool island = size < maxComponentSize * 0.20f;

                int group = 0;
                if (longitudinal > 0.967f && vertical > 0.53f && vertical < 0.86f) group = 3; // ponta do focinho
                else if (island && longitudinal > 0.83f && vertical > 0.72f && size < maxComponentSize * 0.025f) group = 4; // olhos separados
                else if (island && longitudinal > 0.76f && vertical > 0.50f && sideways > 0.42f) group = 1; // orelhas soltas
                else if (longitudinal > 0.68f && longitudinal < 0.87f && vertical > 0.29f && vertical < 0.60f) group = 2; // mancha do peito
                grouped[group].Add(a); grouped[group].Add(b); grouped[group].Add(c);
            }
            Mesh generatedMesh = Instantiate(src);
            generatedMesh.name = "Scooby_Cores_Geradas_v1";
            generatedMesh.subMeshCount = paint.Length;
            for (int i = 0; i < grouped.Length; i++) generatedMesh.SetTriangles(grouped[i].ToArray(), i, false);
            generatedMesh.RecalculateBounds();
            string path = GeneratedRoot + "/Scooby_Cores_Geradas_v1.asset";
            AssetDatabase.CreateAsset(generatedMesh, AssetDatabase.GenerateUniqueAssetPath(path));
            renderer.sharedMesh = generatedMesh;
            renderer.sharedMaterials = paint;
            return "Pelagem caramelo, peito claro, orelhas castanhas e detalhes escuros gerados por regioes (aproximados)";
        }

        private static int Root(int[] parent, int x)
        {
            int p = x;
            while (parent[p] != p) p = parent[p];
            while (parent[x] != x) { int next = parent[x]; parent[x] = p; x = next; }
            return p;
        }
        private static void Union(int[] parent, int a, int b)
        {
            int x = Root(parent, a), y = Root(parent, b);
            if (x != y) parent[y] = x;
        }

        private static Material CreateMaterial(string name, Color color, Texture image)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (shader == null) throw new InvalidOperationException("Nao encontrei shader URP/Lit ou Standard.");
            Material mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (image != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", image);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", image);
            }
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.27f);
            string path = AssetDatabase.GenerateUniqueAssetPath(GeneratedRoot + "/" + name + ".mat");
            AssetDatabase.CreateAsset(mat, path);
            return mat;
        }

        private static Texture2D FindScoobyTexture(SkinnedMeshRenderer renderer)
        {
            foreach (Material mat in renderer.sharedMaterials)
            {
                if (mat == null) continue;
                Texture texture = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                if (texture == null && mat.HasProperty("_MainTex")) texture = mat.GetTexture("_MainTex");
                Texture2D tex2D = texture as Texture2D;
                string imagePath = tex2D != null ? AssetDatabase.GetAssetPath(tex2D) : "";
                if (tex2D != null && imagePath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) return tex2D;
            }
            string[] textureIds = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_SausageRun3D/Models/Scooby" });
            foreach (string id in textureIds)
            {
                string path = AssetDatabase.GUIDToAssetPath(id).ToLowerInvariant();
                string name = Path.GetFileNameWithoutExtension(path);
                if (name == "color" || name.Contains("albedo") || name.Contains("basecolor") || name.Contains("diffuse") || name.Contains("scooby_color"))
                    return AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(id));
            }
            return null;
        }
    }
}
#endif
