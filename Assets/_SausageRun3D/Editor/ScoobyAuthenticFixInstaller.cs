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
    public sealed class ScoobyAuthenticFixInstaller : EditorWindow
    {
        private const string MaterialFolder = "Assets/_SausageRun3D/Materials/ScoobyAuthentic";
        private const string BackupFolder = "Assets/_SausageRun3D/Backups";

        private GameObject player;
        private GameObject visualRoot;
        private GameObject eyesObject;
        private Camera sourceCamera;
        private bool generateFirstPersonCamera = true;
        private float cameraBackOffset = 0.08f;
        private float cameraUpOffset = 0.02f;
        private float cameraLookDown = 9f;
        private float fieldOfView = 84f;
        private float nearClip = 0.03f;
        private string info;

        private static readonly Color BodyColor = new Color32(146, 83, 49, 255);
        private static readonly Color EarColor = new Color32(126, 72, 47, 255);
        private static readonly Color ChestColor = new Color32(232, 223, 206, 255);
        private static readonly Color NoseColor = new Color32(24, 24, 26, 255);
        private static readonly Color EyeColor = new Color32(34, 28, 23, 255);

        [MenuItem("Tools/Sausage Run 3D/Scooby/40 - Corrigir visual autentico + camera FPS")]
        public static void Open()
        {
            var win = GetWindow<ScoobyAuthenticFixInstaller>("Scooby - Correcoes finais");
            win.minSize = new Vector2(520, 500);
            win.AutoDetect();
            win.Show();
        }

        private void OnEnable() => AutoDetect();

        private void AutoDetect()
        {
            player = FindSceneObject("Scooby");
            visualRoot = FindSceneObject("Scooby_Visual3D");
            if (visualRoot == null && player != null)
                visualRoot = player.transform.Find("Scooby_Visual3D")?.gameObject;
            eyesObject = FindSceneObject("Scooby41_Olhos") ?? FindSceneObject("Scooby_Olhos") ?? FindByPartialName(player, "olho");
            sourceCamera = Camera.main;
            if (sourceCamera == null)
            {
                sourceCamera = Resources.FindObjectsOfTypeAll<Camera>().FirstOrDefault(c =>
                    c != null && c.gameObject.scene.IsValid() && c.gameObject.scene.isLoaded && !EditorUtility.IsPersistent(c) &&
                    c.name != "Scooby_Visao_Olhos");
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Scooby | Correcoes finais de visual e camera", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Aplica materiais autenticados (pelagem, orelhas, peitoral, nariz e olhos) e cria/ajusta uma camera de visao do Scooby mais recuada, para mostrar focinho/nariz e permitir ver as patas ao olhar para baixo.", MessageType.Info);

            player = (GameObject)EditorGUILayout.ObjectField("Jogador Scooby", player, typeof(GameObject), true);
            visualRoot = (GameObject)EditorGUILayout.ObjectField("Scooby_Visual3D", visualRoot, typeof(GameObject), true);
            eyesObject = (GameObject)EditorGUILayout.ObjectField("Objeto extra de olhos (opcional)", eyesObject, typeof(GameObject), true);
            sourceCamera = (Camera)EditorGUILayout.ObjectField("Camera atual (opcional)", sourceCamera, typeof(Camera), true);

            EditorGUILayout.Space(8);
            generateFirstPersonCamera = EditorGUILayout.ToggleLeft("Criar / ajustar camera FPS do Scooby", generateFirstPersonCamera);
            using (new EditorGUI.DisabledScope(!generateFirstPersonCamera))
            {
                cameraBackOffset = EditorGUILayout.Slider("Recuo da camera (m)", cameraBackOffset, 0.01f, 0.20f);
                cameraUpOffset = EditorGUILayout.Slider("Altura extra (m)", cameraUpOffset, -0.03f, 0.10f);
                cameraLookDown = EditorGUILayout.Slider("Inclinar para baixo (graus)", cameraLookDown, 0f, 30f);
                fieldOfView = EditorGUILayout.Slider("Field of View", fieldOfView, 60f, 100f);
                nearClip = EditorGUILayout.Slider("Near Clip", nearClip, 0.01f, 0.10f);
            }

            EditorGUILayout.Space(10);
            if (GUILayout.Button("APLICAR TODAS AS CORRECOES", GUILayout.Height(44)))
                ApplyAll();
            if (GUILayout.Button("Detectar novamente"))
                AutoDetect();

            if (!string.IsNullOrEmpty(info))
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.HelpBox(info, MessageType.Info);
            }
        }

        private void ApplyAll()
        {
            if (EditorApplication.isPlaying)
            {
                EditorUtility.DisplayDialog("Scooby", "Saia do Play Mode antes de aplicar as correcoes.", "OK");
                return;
            }
            if (player == null || visualRoot == null)
            {
                EditorUtility.DisplayDialog("Scooby", "Nao encontrei automaticamente o objeto Scooby e/ou Scooby_Visual3D. Preencha os campos e tente novamente.", "OK");
                return;
            }
            if (!BackupActiveScene()) return;

            EnsureFolders(MaterialFolder);
            var createdMaterials = CreateAuthenticMaterials();
            int renderersChanged = ApplyMaterials(createdMaterials);
            int eyesChanged = ApplyEyeObjects(createdMaterials.eye);
            string cameraSummary = generateFirstPersonCamera ? SetupScoobyCamera() : "Camera mantida como esta.";

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            info = $"Renderizadores atualizados: {renderersChanged}. Objetos de olhos corrigidos: {eyesChanged}. {cameraSummary} Salve a cena com Ctrl+S.";
            EditorUtility.DisplayDialog("Scooby", info, "OK");
        }

        private (Material body, Material ears, Material chest, Material nose, Material eye) CreateAuthenticMaterials()
        {
            Material body = CreateOrUpdateMaterial("Scooby_Mesh_0_Pelagem", BodyColor, 0.18f);
            Material ears = CreateOrUpdateMaterial("Scooby_Mesh_1_Orelhas", EarColor, 0.20f);
            Material chest = CreateOrUpdateMaterial("Scooby_Mesh_2_Peitoral", ChestColor, 0.28f);
            Material nose = CreateOrUpdateMaterial("Scooby_Mesh_3_Nariz", NoseColor, 0.10f);
            Material eye = CreateOrUpdateMaterial("Scooby_Mesh_4_Olhos", EyeColor, 0.18f);
            return (body, ears, chest, nose, eye);
        }

        private Material CreateOrUpdateMaterial(string name, Color color, float smoothness)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private int ApplyMaterials((Material body, Material ears, Material chest, Material nose, Material eye) mats)
        {
            int changed = 0;
            foreach (Renderer renderer in visualRoot.GetComponentsInChildren<Renderer>(true))
            {
                Material[] arr = renderer.sharedMaterials;
                if (arr == null || arr.Length == 0) continue;
                bool localChanged = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    string key = ((arr[i] != null ? arr[i].name : string.Empty) + " " + renderer.name).ToLowerInvariant();
                    Material target = PickMaterialForSlot(key, i, arr.Length, mats);
                    if (target != null && arr[i] != target)
                    {
                        arr[i] = target;
                        localChanged = true;
                    }
                }
                if (localChanged)
                {
                    Undo.RecordObject(renderer, "Aplicar materiais Scooby");
                    renderer.sharedMaterials = arr;
                    renderer.enabled = true;
                    if (renderer is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
                    EditorUtility.SetDirty(renderer);
                    changed++;
                }
            }
            return changed;
        }

        private int ApplyEyeObjects(Material eyeMaterial)
        {
            int changed = 0;
            if (eyesObject == null) return changed;
            foreach (Renderer r in eyesObject.GetComponentsInChildren<Renderer>(true))
            {
                Undo.RecordObject(r, "Corrigir olhos do Scooby");
                r.enabled = true;
                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) mats = new[] { eyeMaterial };
                else for (int i = 0; i < mats.Length; i++) mats[i] = eyeMaterial;
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
                changed++;
            }
            return changed;
        }

        private string SetupScoobyCamera()
        {
            var cameraGO = player.transform.Find("Scooby_Visao_Olhos")?.gameObject;
            bool created = false;
            if (cameraGO == null)
            {
                cameraGO = new GameObject("Scooby_Visao_Olhos");
                Undo.RegisterCreatedObjectUndo(cameraGO, "Criar Scooby_Visao_Olhos");
                cameraGO.transform.SetParent(player.transform, false);
                created = true;
            }

            var cameraComponent = cameraGO.GetComponent<Camera>() ?? cameraGO.AddComponent<Camera>();
            if (sourceCamera != null) cameraComponent.CopyFrom(sourceCamera);
            cameraComponent.orthographic = false;
            cameraComponent.fieldOfView = fieldOfView;
            cameraComponent.nearClipPlane = nearClip;
            cameraComponent.enabled = true;
            cameraGO.tag = "MainCamera";

            var listener = cameraGO.GetComponent<AudioListener>() ?? cameraGO.AddComponent<AudioListener>();
            listener.enabled = true;

            Transform head = FindBoneLike(visualRoot.transform, new[] { "head", "cabeca", "cabeça", "neck", "pescoco", "pescoço" });
            Transform nose = FindBoneLike(visualRoot.transform, new[] { "nose", "nariz", "snout", "muzzle", "focinho" });
            Transform neck = FindBoneLike(visualRoot.transform, new[] { "neck", "pescoco", "pescoço", "spine", "spine.006", "spine.007" });
            SkinnedMeshRenderer smr = visualRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);

            Vector3 eyePosition;
            Quaternion eyeRotation;
            ComputeEyePose(player.transform, smr, head, neck, nose, out eyePosition, out eyeRotation);

            Vector3 forward = eyeRotation * Vector3.forward;
            Vector3 up = Vector3.up;
            Vector3 right = Vector3.Cross(up, forward).normalized;
            if (right.sqrMagnitude < 0.0001f) right = player.transform.right;
            forward = (-right).sqrMagnitude > 0f ? forward : player.transform.forward;

            eyePosition -= forward.normalized * cameraBackOffset;
            eyePosition += up * cameraUpOffset;
            Vector3 lookDirection = Quaternion.AngleAxis(cameraLookDown, right) * forward.normalized;
            eyeRotation = Quaternion.LookRotation(lookDirection.normalized, up);

            Undo.RecordObject(cameraGO.transform, "Ajustar camera do Scooby");
            cameraGO.transform.position = eyePosition;
            cameraGO.transform.rotation = eyeRotation;

            // Desativar outras cameras filhas do Scooby, evitando conflito.
            foreach (Camera other in player.GetComponentsInChildren<Camera>(true))
            {
                if (other == cameraComponent) continue;
                Undo.RecordObject(other, "Desativar camera antiga");
                other.enabled = false;
                AudioListener otherListener = other.GetComponent<AudioListener>();
                if (otherListener != null) otherListener.enabled = false;
            }

            var settings = cameraGO.GetComponent<ScoobyEyeViewSettings>() ?? cameraGO.AddComponent<ScoobyEyeViewSettings>();
            settings.localEyePosition = player.transform.InverseTransformPoint(eyePosition);
            settings.localEyeEuler = (Quaternion.Inverse(player.transform.rotation) * eyeRotation).eulerAngles;
            settings.fieldOfView = fieldOfView;
            settings.nearClip = nearClip;
            settings.keepApplied = true;
            settings.ApplyView();
            EditorUtility.SetDirty(settings);

            Selection.activeGameObject = cameraGO;
            return created ? "Camera Scooby_Visao_Olhos criada e ajustada." : "Camera Scooby_Visao_Olhos atualizada.";
        }

        private void ComputeEyePose(Transform playerRoot, SkinnedMeshRenderer smr, Transform head, Transform neck, Transform nose, out Vector3 eyePosition, out Quaternion eyeRotation)
        {
            Bounds bounds = smr != null ? smr.bounds : new Bounds(playerRoot.position, Vector3.one * 0.4f);
            Vector3 up = Vector3.up;
            Vector3 fallbackForward = playerRoot.forward.sqrMagnitude > 0.001f ? playerRoot.forward : Vector3.forward;
            Vector3 forward = fallbackForward;

            if (head != null && nose != null)
            {
                Vector3 dir = (nose.position - head.position);
                if (dir.sqrMagnitude > 0.00001f) forward = dir.normalized;
            }
            else if (neck != null && head != null)
            {
                Vector3 dir = (head.position - neck.position);
                if (dir.sqrMagnitude > 0.00001f) forward = dir.normalized;
            }
            else if (smr != null)
            {
                forward = bounds.extents.x >= bounds.extents.z ? playerRoot.right : playerRoot.forward;
            }

            Vector3 headPos = head != null ? head.position : bounds.center + Vector3.up * (bounds.extents.y * 0.30f);
            if (nose != null)
            {
                headPos = Vector3.Lerp(headPos, nose.position, 0.55f);
            }
            else
            {
                headPos += forward * (Mathf.Max(bounds.extents.x, bounds.extents.z) * 0.18f);
            }

            eyePosition = headPos;
            eyeRotation = Quaternion.LookRotation(forward.normalized, up);
        }

        private Material PickMaterialForSlot(string key, int index, int count, (Material body, Material ears, Material chest, Material nose, Material eye) mats)
        {
            if (key.Contains("olho") || key.Contains("eye")) return mats.eye;
            if (key.Contains("nariz") || key.Contains("nose")) return mats.nose;
            if (key.Contains("peitoral") || key.Contains("peito") || key.Contains("chest") || key.Contains("belly")) return mats.chest;
            if (key.Contains("orelha") || key.Contains("ear")) return mats.ears;

            if (count >= 5)
            {
                if (index == 0) return mats.body;
                if (index == 1) return mats.ears;
                if (index == 2) return mats.chest;
                if (index == 3) return mats.nose;
                if (index == 4) return mats.eye;
            }
            return mats.body;
        }

        private static bool BackupActiveScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Scooby", "Salve a cena antes de aplicar as correcoes.", "OK");
                return false;
            }
            EnsureFolders(BackupFolder);
            string backupName = Path.GetFileNameWithoutExtension(scene.path) + "_AntesScoobyFinal_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            string backupPath = BackupFolder + "/" + backupName;
            EditorSceneManager.SaveScene(scene, backupPath, true);
            AssetDatabase.Refresh();
            return true;
        }

        private static void EnsureFolders(string path)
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

        private static GameObject FindSceneObject(string exactName)
        {
            return Resources.FindObjectsOfTypeAll<GameObject>().FirstOrDefault(go =>
                go != null && go.name == exactName && go.scene.IsValid() && go.scene.isLoaded && !EditorUtility.IsPersistent(go));
        }

        private static GameObject FindByPartialName(GameObject root, string token)
        {
            if (root == null) return null;
            return root.GetComponentsInChildren<Transform>(true)
                .Select(t => t.gameObject)
                .FirstOrDefault(go => go.name.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private static Transform FindBoneLike(Transform root, string[] tokens)
        {
            if (root == null) return null;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string lower = t.name.ToLowerInvariant();
                foreach (string token in tokens)
                {
                    if (lower.Contains(token.ToLowerInvariant())) return t;
                }
            }
            return null;
        }
    }
}
#endif
