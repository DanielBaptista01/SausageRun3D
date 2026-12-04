#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.Scooby;

namespace SausageRun3D.EditorTools
{
    /// <summary>
    /// Corrige a camera atravessando a malha: esconde SOMENTE o corpo original
    /// na camera FPS e usa um focinho/patas de primeira pessoa independentes.
    /// Nao altera FBX, Animator, movement controller ou colisores.
    /// </summary>
    public sealed class ScoobyNaturalFPS43 : EditorWindow
    {
        private const string Base = "Assets/_SausageRun3D";
        private const string Gen = Base + "/FirstPersonScooby";
        private const string Backup = Base + "/Backups";
        private const string HiddenLayerName = "ScoobyFP_CorpoOculto";
        private const string RootName = "Scooby_FPS_Visual";

        private GameObject player;
        private Transform visualRoot;
        private Camera eyeCamera;
        private Transform headBone;
        private bool turnHead = true;
        private string feedback = "";

        [MenuItem("Tools/Sausage Run 3D/Scooby/43 - Primeira pessoa natural (focinho e patinhas)")]
        public static void ShowWindow()
        {
            var window = GetWindow<ScoobyNaturalFPS43>("Scooby | Primeira pessoa natural");
            window.minSize = new Vector2(580, 460);
            window.Detect();
            window.Show();
        }

        private void OnEnable() { Detect(); }

        private void Detect()
        {
            var objects = Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(go => go != null && go.scene.IsValid() && go.scene.isLoaded && !EditorUtility.IsPersistent(go));
            player = objects.FirstOrDefault(go => go.name == "Scooby");
            visualRoot = player != null ? FindChild(player.transform, "Scooby_Visual3D") : null;
            var eye = player != null ? FindChild(player.transform, "Scooby_Visao_Olhos") : null;
            eyeCamera = eye != null ? eye.GetComponent<Camera>() : null;
            headBone = FindHeadBone();
        }

        private static Transform FindChild(Transform parent, string name)
        {
            return parent == null ? null : parent.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);
        }

        private Transform FindHeadBone()
        {
            if (visualRoot == null) return null;
            var skinned = visualRoot.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skinned != null && skinned.bones != null)
            {
                Transform bone = skinned.bones.FirstOrDefault(t => t != null && string.Equals(t.name, "head", StringComparison.OrdinalIgnoreCase));
                if (bone != null) return bone;
                bone = skinned.bones.FirstOrDefault(t => t != null &&
                    (t.name.ToLowerInvariant().StartsWith("head.") || t.name.ToLowerInvariant().Contains("cabeca")));
                if (bone != null) return bone;
            }
            return visualRoot.GetComponentsInChildren<Transform>(true).FirstOrDefault(t =>
                t.name.Equals("head", StringComparison.OrdinalIgnoreCase));
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Etapa 43 - Visao natural do Scooby", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Evita enxergar o INTERIOR do corpo. O modelo animado continua na cena, mas fica invisivel apenas para a camera FPS. Um focinho e duas patas estilizadas, nas cores do Scooby, ficam no primeiro plano. Preserva WASD e o script ScoobyOlharVertical41.", MessageType.Info);
            player = (GameObject)EditorGUILayout.ObjectField("Jogador (Scooby)", player, typeof(GameObject), true);
            visualRoot = (Transform)EditorGUILayout.ObjectField("Scooby_Visual3D", visualRoot, typeof(Transform), true);
            eyeCamera = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", eyeCamera, typeof(Camera), true);
            headBone = (Transform)EditorGUILayout.ObjectField("Osso head (opcional)", headBone, typeof(Transform), true);
            turnHead = EditorGUILayout.ToggleLeft("Inclinar cabeca real junto com camera (se houver osso head)", turnHead);
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("A posicao e rotacao atuais da camera serao preservadas. O instalador nao mexe no ScoobyController, no Animator nem nas animacoes. Ajustes visuais posteriores aparecem no componente Scooby First Person Natural.", MessageType.None);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("43 - APLICAR CAMERA NATURAL (com backup)", GUILayout.Height(44))) ApplyFix();
                if (GUILayout.Button("43 - RESTAURAR VISUAL E CULLING MASK")) Restore();
            }
            if (GUILayout.Button("Detectar objetos novamente")) Detect();
            if (!string.IsNullOrEmpty(feedback)) EditorGUILayout.HelpBox(feedback, MessageType.Info);
        }

        private bool CheckReferences()
        {
            if (player == null || visualRoot == null || eyeCamera == null)
            {
                EditorUtility.DisplayDialog("Scooby 43", "Selecione Scooby, Scooby_Visual3D e Scooby_Visao_Olhos.", "OK");
                return false;
            }
            if (!visualRoot.IsChildOf(player.transform) || !eyeCamera.transform.IsChildOf(player.transform))
            {
                EditorUtility.DisplayDialog("Scooby 43", "Visual e camera devem ser filhos do mesmo objeto Scooby.", "OK");
                return false;
            }
            if (!SceneManager.GetActiveScene().IsValid() || string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
            {
                EditorUtility.DisplayDialog("Scooby 43", "Salve a cena antes de aplicar.", "OK");
                return false;
            }
            return true;
        }

        private bool MakeBackup()
        {
            MakeFolder(Backup);
            Scene scene = SceneManager.GetActiveScene();
            string file = Path.GetFileNameWithoutExtension(scene.path) + "_Antes_Scooby43_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            return EditorSceneManager.SaveScene(scene, Backup + "/" + file, true);
        }

        private void ApplyFix()
        {
            if (!CheckReferences()) return;
            int layer = EnsureLayer(HiddenLayerName);
            if (layer < 8)
            {
                EditorUtility.DisplayDialog("Scooby 43", "Nao foi possivel reservar uma camada de renderizacao. Nenhuma alteracao foi aplicada.", "OK");
                return;
            }
            if (!MakeBackup())
            {
                EditorUtility.DisplayDialog("Scooby 43", "Nao foi possivel criar backup. Nenhuma alteracao foi aplicada.", "OK");
                return;
            }

            try
            {
                MakeFolder(Gen);
                var mainMat = GetOrMakeMaterial("M_Scooby_FPS_Pelagem", new Color(0.58f, 0.31f, 0.18f, 1f));
                var shadowMat = GetOrMakeMaterial("M_Scooby_FPS_Focinho", new Color(0.48f, 0.245f, 0.15f, 1f));
                var noseMat = GetOrMakeMaterial("M_Scooby_FPS_Nariz", new Color(0.075f, 0.07f, 0.07f, 1f));
                Mesh sphere = GetOrMakeSphere();

                var natural = eyeCamera.GetComponent<ScoobyFirstPersonNatural>();
                if (natural == null) natural = Undo.AddComponent<ScoobyFirstPersonNatural>(eyeCamera.gameObject);
                Undo.RecordObject(natural, "Configurar Scooby primeira pessoa");
                if (!natural.backupCaptured)
                {
                    var trans = visualRoot.GetComponentsInChildren<Transform>(true);
                    natural.originalLayerObjects = trans.Select(t => t.gameObject).ToArray();
                    natural.originalLayers = trans.Select(t => t.gameObject.layer).ToArray();
                    natural.originalCullingMask = eyeCamera.cullingMask;
                    natural.backupCaptured = true;
                    var old = eyeCamera.GetComponents<MonoBehaviour>().FirstOrDefault(b => b != null && b.GetType().Name == "ScoobyEyeViewSettings");
                    if (old != null)
                    {
                        natural.eyeViewSettingsComponent = old;
                        natural.eyeViewSettingsEnabled = old.enabled;
                    }
                }
                // Corpo e pele originais ficam presentes para Scene View e outras cameras.
                foreach (Transform t in visualRoot.GetComponentsInChildren<Transform>(true))
                {
                    Undo.RecordObject(t.gameObject, "Esconder corpo apenas na camera FPS");
                    t.gameObject.layer = layer;
                }
                Undo.RecordObject(eyeCamera, "Camera: nao mostrar dentro da malha");
                eyeCamera.cullingMask |= 1 << 0; // Default continua visivel (mapa + partes FPS).
                eyeCamera.cullingMask &= ~(1 << layer);
                eyeCamera.enabled = true;
                eyeCamera.nearClipPlane = Mathf.Clamp(eyeCamera.nearClipPlane, 0.02f, 0.05f);

                // O script antigo nao pode repor a rotacao apos o olhar vertical.
                if (natural.eyeViewSettingsComponent != null)
                {
                    Undo.RecordObject(natural.eyeViewSettingsComponent, "Liberar olhar vertical");
                    natural.eyeViewSettingsComponent.enabled = false;
                }

                Transform oldOverlay = eyeCamera.transform.Find(RootName);
                if (oldOverlay != null) Undo.DestroyObjectImmediate(oldOverlay.gameObject);
                GameObject overlay = NewChild(RootName, eyeCamera.transform);
                Transform snout = NewChild("Focinho_Visao", overlay.transform).transform;
                Transform paws = NewChild("Patas_Dianteiras_Visao", overlay.transform).transform;

                // Focinho: volumes simples e foscos; mantem a leitura de nariz do Scooby.
                AddPart("Ponte_Focinho", snout, sphere, mainMat,
                    new Vector3(0f, -0.46f, 0.49f), new Vector3(0.20f, 0.16f, 0.37f), new Vector3(-14f, 0f, 0f));
                AddPart("Ponta_Focinho", snout, sphere, shadowMat,
                    new Vector3(0f, -0.355f, 0.66f), new Vector3(0.16f, 0.115f, 0.18f), Vector3.zero);
                AddPart("Nariz_Preto", snout, sphere, noseMat,
                    new Vector3(0f, -0.30f, 0.75f), new Vector3(0.135f, 0.085f, 0.12f), Vector3.zero);

                AddPaw(paws, sphere, mainMat, -1f);
                AddPaw(paws, sphere, mainMat, 1f);

                natural.playerRoot = player.transform;
                natural.headBone = headBone;
                natural.snoutView = snout;
                natural.pawsView = paws;
                natural.rotateHeadBone = turnHead && headBone != null;
                natural.neutralPitch = Mathf.DeltaAngle(0f, eyeCamera.transform.localEulerAngles.x);
                EditorUtility.SetDirty(natural);
                EditorUtility.SetDirty(eyeCamera);
                EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
                AssetDatabase.SaveAssets();
                feedback = "Etapa 43 aplicada! A camera original NAO foi movida. Corpo oculto somente em Scooby_Visao_Olhos; nariz visivel sempre; patinhas progressivas ao olhar para baixo. " +
                    (headBone != null && turnHead ? "Cabeca ligada ao olhar por osso head." : "Nao encontrei osso head; nariz acompanha camera, mas cabeca externa nao sera inclinada automaticamente.") +
                    " Salve a cena (Ctrl+S) e teste em Play.";
                Debug.Log("[Scooby 43] " + feedback);
                EditorUtility.DisplayDialog("Scooby 43", feedback, "OK");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Scooby 43", "Ocorreu erro; o backup da cena permanece em " + Backup + ". Consulte o Console: " + e.Message, "OK");
            }
        }

        private void Restore()
        {
            if (!CheckReferences()) return;
            var natural = eyeCamera.GetComponent<ScoobyFirstPersonNatural>();
            if (natural == null || !natural.backupCaptured)
            {
                EditorUtility.DisplayDialog("Scooby 43", "Nao ha registro da etapa 43 nessa camera. Para restaurar uma versao anterior, abra o backup da cena.", "OK");
                return;
            }
            if (!MakeBackup()) return;
            for (int i = 0; i < natural.originalLayerObjects.Length && i < natural.originalLayers.Length; i++)
            {
                if (natural.originalLayerObjects[i] == null) continue;
                Undo.RecordObject(natural.originalLayerObjects[i], "Restaurar camada do Scooby");
                natural.originalLayerObjects[i].layer = natural.originalLayers[i];
            }
            Undo.RecordObject(eyeCamera, "Restaurar camera FPS");
            eyeCamera.cullingMask = natural.originalCullingMask;
            if (natural.eyeViewSettingsComponent != null)
            {
                Undo.RecordObject(natural.eyeViewSettingsComponent, "Restaurar script de camera");
                natural.eyeViewSettingsComponent.enabled = natural.eyeViewSettingsEnabled;
            }
            Undo.DestroyObjectImmediate(natural);
            Transform overlay = eyeCamera.transform.Find(RootName);
            if (overlay != null) Undo.DestroyObjectImmediate(overlay.gameObject);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            feedback = "Restaurada a visibilidade original. Ctrl+S para salvar.";
            EditorUtility.DisplayDialog("Scooby 43", feedback, "OK");
        }

        private static void AddPaw(Transform root, Mesh sphere, Material material, float side)
        {
            Transform pivot = NewChild(side < 0 ? "Pata_Dianteira_Esquerda" : "Pata_Dianteira_Direita", root).transform;
            pivot.localPosition = new Vector3(side * 0.36f, -0.33f, 0.66f);
            AddPart("Antebraco", pivot, sphere, material, new Vector3(0f, -0.18f, -0.09f),
                new Vector3(0.09f, 0.28f, 0.11f), new Vector3(13f, 0f, side * 8f));
            AddPart("Patinha", pivot, sphere, material, new Vector3(0f, -0.03f, 0.07f),
                new Vector3(0.14f, 0.095f, 0.17f), Vector3.zero);
            for (int i = -1; i <= 1; i++)
                AddPart("Dedinho_" + (i + 2), pivot, sphere, material,
                    new Vector3(i * 0.07f, -0.035f, 0.18f), new Vector3(0.049f, 0.06f, 0.07f), Vector3.zero);
        }

        private static GameObject NewChild(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Scooby 43: criar visual FPS");
            go.transform.SetParent(parent, false);
            go.layer = 0;
            return go;
        }

        private static void AddPart(string name, Transform parent, Mesh mesh, Material mat,
            Vector3 position, Vector3 size, Vector3 euler)
        {
            GameObject go = NewChild(name, parent);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = size;
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private static Material GetOrMakeMaterial(string name, Color color)
        {
            string path = Gen + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                if (shader == null) throw new InvalidOperationException("Shader URP/Lit ou Standard nao encontrado.");
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.17f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Mesh GetOrMakeSphere()
        {
            const string path = Gen + "/Scooby_FPS_EllipsoidLowPoly.asset";
            Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh != null) return mesh;
            mesh = CreateSphere(12, 8);
            mesh.name = "Scooby_FPS_EllipsoidLowPoly";
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        private static Mesh CreateSphere(int slices, int stacks)
        {
            int nv = (slices + 1) * (stacks + 1);
            Vector3[] verts = new Vector3[nv];
            Vector2[] uv = new Vector2[nv];
            int[] indices = new int[slices * stacks * 6];
            int k = 0;
            for (int j = 0; j <= stacks; j++)
            {
                float v = (float)j / stacks;
                float phi = Mathf.PI * v;
                for (int i = 0; i <= slices; i++)
                {
                    float u = (float)i / slices;
                    float theta = u * 2f * Mathf.PI;
                    float sn = Mathf.Sin(phi);
                    verts[j * (slices + 1) + i] = new Vector3(sn * Mathf.Cos(theta), Mathf.Cos(phi), sn * Mathf.Sin(theta));
                    uv[j * (slices + 1) + i] = new Vector2(u, v);
                    if (i >= slices || j >= stacks) continue;
                    int a = j * (slices + 1) + i;
                    int b = a + slices + 1;
                    indices[k++] = a; indices[k++] = a + 1; indices[k++] = b;
                    indices[k++] = a + 1; indices[k++] = b + 1; indices[k++] = b;
                }
            }
            Mesh mesh = new Mesh();
            mesh.vertices = verts;
            mesh.uv = uv;
            mesh.triangles = indices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static int EnsureLayer(string name)
        {
            int existing = LayerMask.NameToLayer(name);
            if (existing >= 8) return existing;
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
            if (assets == null || assets.Length == 0) return -1;
            SerializedObject serialized = new SerializedObject(assets[0]);
            SerializedProperty layers = serialized.FindProperty("layers");
            if (layers == null) return -1;
            for (int i = 8; i < 32; i++)
            {
                SerializedProperty element = layers.GetArrayElementAtIndex(i);
                if (element != null && string.IsNullOrEmpty(element.stringValue))
                {
                    element.stringValue = name;
                    serialized.ApplyModifiedProperties();
                    AssetDatabase.SaveAssets();
                    return i;
                }
            }
            return -1;
        }

        private static void MakeFolder(string path)
        {
            var segments = path.Split('/');
            string parent = segments[0];
            for (int i = 1; i < segments.Length; i++)
            {
                string next = parent + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(parent, segments[i]);
                parent = next;
            }
        }
    }
}
#endif
