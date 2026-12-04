#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using SausageRun54;

namespace SausageRun54Editor
{
    /// <summary>
    /// Cria um VIEWMODEL exclusivo do focinho, usando APENAS triangulos e materiais
    /// extraidos do SkinnedMeshRenderer real do Scooby. O focinho acompanha a Camera,
    /// enquanto o Scooby original permanece intacto nas outras cameras.
    /// </summary>
    public sealed class SR54Instalador : EditorWindow
    {
        private Transform raiz;
        private Camera cameraOlhos;
        private SkinnedMeshRenderer malhaOriginal;
        private Transform ossoHead;
        private float corteFrontal = .48f;
        private float larguraRelativa = .34f;
        private bool ocultarScoobyCompletoNaFP = true;
        private bool previaValida;
        private int triangulosSelecionados;
        private Bounds boundsPrevia;
        private Vector3 origemPrevia;
        private string status = "Abra a cena, saia do Play Mode e clique DETECTAR. Nada e modificado ate APLICAR.";

        [MenuItem("Sausage Run/54 - Focinho ORIGINAL sempre na tela (primeira pessoa)", false, 540)]
        public static void Abrir() => GetWindow<SR54Instalador>("Scooby 54 | Focinho FP");

        [MenuItem("Tools/Scooby/54 - Focinho persistente (alternativo)")]
        public static void AbrirTools() => Abrir();

        [MenuItem("Assets/Sausage Run/54 - Abrir instalador do focinho")]
        public static void AbrirAssets() => Abrir();

        private static Transform Encontrar(string nome)
        {
            Scene c = SceneManager.GetActiveScene();
            if (!c.IsValid()) return null;
            foreach (GameObject g in c.GetRootGameObjects())
                foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
                    if (t.name == nome) return t;
            return null;
        }

        private void OnEnable() { Detectar(); SceneView.duringSceneGui += GizmosPrevia; }
        private void OnDisable() { SceneView.duringSceneGui -= GizmosPrevia; }

        private void Detectar()
        {
            previaValida = false;
            raiz = Encontrar("Scooby");
            Transform t = Encontrar("Scooby_Visao_Olhos");
            cameraOlhos = t ? t.GetComponent<Camera>() : null;
            malhaOriginal = null; ossoHead = null;
            if (raiz)
            {
                foreach (SkinnedMeshRenderer m in raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (m.sharedMesh != null && (malhaOriginal == null || m.sharedMesh.vertexCount > malhaOriginal.sharedMesh.vertexCount))
                        malhaOriginal = m;
                if (malhaOriginal)
                    foreach (Transform b in malhaOriginal.bones)
                        if (b && (b.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                                  b.name.Equals("cabeca", StringComparison.OrdinalIgnoreCase) ||
                                  b.name.Equals("cabeça", StringComparison.OrdinalIgnoreCase)))
                        { ossoHead = b; break; }
            }
            status = "Scooby: " + (raiz ? "OK" : "NAO ENCONTRADO") +
                " | Olhos: " + (cameraOlhos ? "OK" : "NAO ENCONTRADO") +
                " | Mesh: " + (malhaOriginal ? malhaOriginal.sharedMesh.name : "NAO ENCONTRADO") +
                " | Head: " + (ossoHead ? "OK" : "NAO ENCONTRADO") +
                ".\nO focinho do personagem esta em +Z LOCAL conforme as imagens. Sem alteracoes ainda.";
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("ETAPA 54 | FOCINHO VISIVEL EM TODO ANGULO", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("O focinho fisico deixa de depender do angulo da camera. " +
                "O instalador extrai sua geometria REAL do modelo original, cria um unico viewmodel " +
                "em frente a Scooby_Visao_Olhos e mostra-o em primeiro plano. " +
                "Nao cria formas primitivas nem modifica WASD, fisica, rig, modelo original ou camera.", MessageType.Info);
            if (GUILayout.Button("1. DETECTAR SCOOBY / CAMERA / MALHA ORIGINAL", GUILayout.Height(32))) Detectar();
            Transform novaRaiz = (Transform)EditorGUILayout.ObjectField("Scooby raiz", raiz, typeof(Transform), true);
            Camera novaCam = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
            SkinnedMeshRenderer novoMesh = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("SkinnedMeshRenderer Scooby", malhaOriginal, typeof(SkinnedMeshRenderer), true);
            Transform novoHead = (Transform)EditorGUILayout.ObjectField("Osso Head", ossoHead, typeof(Transform), true);
            if (novaRaiz != raiz || novaCam != cameraOlhos || novoMesh != malhaOriginal || novoHead != ossoHead)
            { raiz = novaRaiz; cameraOlhos = novaCam; malhaOriginal = novoMesh; ossoHead = novoHead; previaValida = false; }
            EditorGUILayout.LabelField("Frente do Scooby (eixo local): +Z");
            float a = EditorGUILayout.Slider("Inicio do focinho (posterior -> nariz)", corteFrontal, .28f, .72f);
            float b = EditorGUILayout.Slider("Largura da area central do focinho", larguraRelativa, .22f, .48f);
            if (!Mathf.Approximately(a, corteFrontal) || !Mathf.Approximately(b, larguraRelativa))
            { corteFrontal = a; larguraRelativa = b; previaValida = false; }
            ocultarScoobyCompletoNaFP = EditorGUILayout.ToggleLeft("Nao renderizar a malha completa na CAMERA FP (evitar interior/duplicacao)", ocultarScoobyCompletoNaFP);
            using (new EditorGUI.DisabledScope(!raiz || !cameraOlhos || !malhaOriginal || !ossoHead || EditorApplication.isPlaying))
                if (GUILayout.Button("2. EXTRAIR FOCINHO REAL E VALIDAR GEOMETRIA", GUILayout.Height(38))) Previsualizar();
            if (previaValida)
            {
                EditorGUILayout.LabelField("Triangulos do focinho: " + triangulosSelecionados);
                EditorGUILayout.LabelField("Dimensoes da malha: " + boundsPrevia.size.ToString("F3"));
                EditorGUILayout.HelpBox("O objeto Viewmodel, depois de aplicado, permite ajustar distancia/altura/tamanho " +
                    "pelo Inspector. O algoritmo usa a pose atual da malha para a extracao; nao e outro cachorro.", MessageType.Info);
            }
            using (new EditorGUI.DisabledScope(!previaValida || EditorApplication.isPlaying || !ocultarScoobyCompletoNaFP))
                if (GUILayout.Button("3. FAZER BACKUP E INSTALAR FOCINHO PERSISTENTE", GUILayout.Height(45))) Aplicar();
            EditorGUILayout.HelpBox(status, previaValida ? MessageType.Info : MessageType.Warning);
            EditorGUILayout.HelpBox("Esta etapa prioriza o focinho sempre visivel. A exibicao simultanea de patas e peitoral " +
                "em primeira pessoa continua exigindo uma representacao separada, nao corrigida por este instalador. " +
                "Nao use o modo FP para ocultar baus com tampa fechada sem configurar a camera especial.", MessageType.None);
        }

        private void GizmosPrevia(SceneView sv)
        {
            if (!previaValida || !raiz) return;
            Handles.color = Color.yellow;
            Vector3 origem = raiz.TransformPoint(origemPrevia);
            Handles.SphereHandleCap(0, origem, Quaternion.identity, HandleUtility.GetHandleSize(origem) * .10f, EventType.Repaint);
            Handles.Label(origem, "54 | REGIAO DO FOCINHO REAL");
        }

        private static bool PesoOsso(BoneWeight b, int i)
        {
            return (b.boneIndex0 == i && b.weight0 > .03f) || (b.boneIndex1 == i && b.weight1 > .03f) ||
                   (b.boneIndex2 == i && b.weight2 > .03f) || (b.boneIndex3 == i && b.weight3 > .03f);
        }

        private sealed class Extracao
        {
            public Mesh mesh;
            public int triangulos;
            public Vector3 pivot;
        }

        private Extracao Extrair()
        {
            if (!raiz || !malhaOriginal || !malhaOriginal.sharedMesh || !ossoHead)
                throw new InvalidOperationException("Referencias Scooby/camera/malha/Head incompletas.");
            if (!malhaOriginal.sharedMesh.isReadable)
                throw new InvalidOperationException("Ative Read/Write no FBX do Scooby para extrair geometria e pesos.");
            Mesh fonte = malhaOriginal.sharedMesh;
            if (fonte.name.IndexOf("SR47", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidOperationException("Malha recortada da Etapa 47 detectada. Restaure o FBX original primeiro.");
            int idxHead = Array.IndexOf(malhaOriginal.bones, ossoHead);
            if (idxHead < 0) throw new InvalidOperationException("Osso Head nao pertence a malha selecionada.");
            Mesh baked = new Mesh { name = "SR54_TEMP_Bake" };
            try
            {
                // True compensates renderer scale; world TransformPoint is applied ONCE.
                malhaOriginal.BakeMesh(baked, true);
                Vector3[] raw = baked.vertices;
                BoneWeight[] weights = fonte.boneWeights;
                if (weights.Length != raw.Length || raw.Length < 100)
                    throw new InvalidOperationException("Malha sem pesos ou topologia inesperada.");
                Vector3[] pts = new Vector3[raw.Length];
                Vector3[] nrm = baked.normals;
                Vector2[] uv = baked.uv;
                Color[] colors = baked.colors;
                var cabeca = new List<Vector3>();
                for (int i = 0; i < raw.Length; i++)
                {
                    pts[i] = raiz.InverseTransformPoint(malhaOriginal.transform.TransformPoint(raw[i]));
                    if (PesoOsso(weights[i], idxHead)) cabeca.Add(pts[i]);
                }
                if (cabeca.Count < 50) throw new InvalidOperationException("O osso Head nao possui vertices suficientes para a regiao do focinho.");
                Bounds hb = new Bounds(cabeca[0], Vector3.zero);
                foreach (Vector3 p in cabeca) hb.Encapsulate(p);
                if (hb.size.z < .015f || hb.size.x < .015f)
                    throw new InvalidOperationException("Bounds da cabeca invalidos. Confira o eixo +Z e a escala importada.");
                float centroX = hb.center.x;
                float limiteX = Mathf.Max(.018f, hb.size.x * larguraRelativa);
                float alturaMin = hb.min.y - hb.size.y * .11f;
                float alturaMax = hb.max.y + hb.size.y * .03f;
                float ponta = float.NegativeInfinity;
                foreach (Vector3 p in pts)
                    if (Mathf.Abs(p.x - centroX) <= limiteX && p.y >= alturaMin && p.y <= alturaMax && p.z >= hb.center.z)
                        ponta = Mathf.Max(ponta, p.z);
                if (float.IsNegativeInfinity(ponta)) throw new InvalidOperationException("Nao foi possivel identificar a ponta do focinho no +Z.");
                float corteZ = Mathf.Lerp(hb.center.z, ponta, corteFrontal);
                var map = new Dictionary<int, int>();
                var verts = new List<Vector3>();
                var normals = new List<Vector3>();
                var uvs = new List<Vector2>();
                var cols = new List<Color>();
                var trianglesBySubmesh = new List<int[]>();
                int triCount = 0;
                Bounds selected = new Bounds(); bool first = true;
                for (int sub = 0; sub < baked.subMeshCount; sub++)
                {
                    int[] sourceTriangles = baked.GetTriangles(sub);
                    var filtered = new List<int>();
                    for (int t = 0; t + 2 < sourceTriangles.Length; t += 3)
                    {
                        int i0 = sourceTriangles[t], i1 = sourceTriangles[t+1], i2 = sourceTriangles[t+2];
                        Vector3 a = pts[i0], b = pts[i1], c = pts[i2];
                        Vector3 centroid = (a + b + c) / 3f;
                        if (centroid.z < corteZ || Mathf.Abs(centroid.x - centroX) > limiteX ||
                            centroid.y < alturaMin || centroid.y > alturaMax) continue;
                        // Reject giant triangles that stretch far behind the nose.
                        if (Mathf.Min(a.z, Mathf.Min(b.z, c.z)) < corteZ - hb.size.z * .18f) continue;
                        foreach (int sourceIndex in new[] { i0, i1, i2 })
                        {
                            int dst;
                            if (!map.TryGetValue(sourceIndex, out dst))
                            {
                                dst = verts.Count; map.Add(sourceIndex, dst);
                                verts.Add(pts[sourceIndex]);
                                Vector3 n = nrm.Length == pts.Length ? nrm[sourceIndex] : Vector3.up;
                                normals.Add(raiz.InverseTransformDirection(malhaOriginal.transform.TransformDirection(n)).normalized);
                                uvs.Add(uv.Length == pts.Length ? uv[sourceIndex] : Vector2.zero);
                                cols.Add(colors.Length == pts.Length ? colors[sourceIndex] : Color.white);
                                if (first) { selected = new Bounds(pts[sourceIndex], Vector3.zero); first = false; }
                                else selected.Encapsulate(pts[sourceIndex]);
                            }
                            filtered.Add(dst);
                        }
                        triCount++;
                    }
                    trianglesBySubmesh.Add(filtered.ToArray());
                }
                if (triCount < 35)
                    throw new InvalidOperationException("A selecao do focinho possui somente " + triCount +
                        " triangulos. Ajuste o corte frontal/largura. Nenhuma alteracao feita.");
                if (triCount > fonte.triangles.Length / 3 * .25f)
                    throw new InvalidOperationException("A selecao inclui muito mais que o focinho (" + triCount +
                        " triangulos). Reduza largura ou avance o corte.");
                if (selected.size.z < .01f || selected.size.x < .01f)
                    throw new InvalidOperationException("A selecao tem espessura insuficiente para representar o focinho.");

                // Center the visible snout geometry. No polygon is invented or stretched.
                Vector3 pivot = new Vector3(selected.center.x, selected.center.y, selected.min.z + selected.size.z * .45f);
                for (int i = 0; i < verts.Count; i++) verts[i] -= pivot;
                Mesh resultado = new Mesh { name = "Scooby54_FocinhoOriginal_FP" };
                resultado.indexFormat = verts.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
                resultado.SetVertices(verts);
                resultado.SetNormals(normals);
                resultado.SetUVs(0, uvs);
                resultado.SetColors(cols);
                resultado.subMeshCount = trianglesBySubmesh.Count;
                for (int s = 0; s < trianglesBySubmesh.Count; s++)
                    resultado.SetTriangles(trianglesBySubmesh[s], s, false);
                resultado.RecalculateBounds();
                // No RecalculateNormals: retain source model's normals and facet shading.
                return new Extracao { mesh = resultado, triangulos = triCount, pivot = pivot };
            }
            finally { DestroyImmediate(baked); }
        }

        private void Previsualizar()
        {
            previaValida = false;
            Mesh test = null;
            try
            {
                Extracao e = Extrair(); test = e.mesh;
                triangulosSelecionados = e.triangulos;
                boundsPrevia = e.mesh.bounds;
                origemPrevia = e.pivot;
                previaValida = true;
                status = "PREVIA: " + triangulosSelecionados + " triangulos ORIGINAIS do FBX (" + test.vertexCount +
                    " vertices). Posicao +Z. Nao foram geradas formas artificiais. " +
                    "Confira a regiao selecionada e aplique com backup para testar a imagem na camera.";
                SceneView.RepaintAll();
            }
            catch (Exception ex) { status = "BLOQUEADO: " + ex.Message; }
            finally { if (test != null) DestroyImmediate(test); Repaint(); }
        }

        private static int Layer(string nome)
        {
            int layer = LayerMask.NameToLayer(nome);
            if (layer >= 0) return layer;
            UnityEngine.Object tags = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0];
            SerializedObject serialized = new SerializedObject(tags);
            SerializedProperty layers = serialized.FindProperty("layers");
            if (layers == null) throw new Exception("Nao encontrei TagManager.layers.");
            for (int i = 8; i < 32; i++)
            {
                SerializedProperty entry = layers.GetArrayElementAtIndex(i);
                if (!string.IsNullOrEmpty(entry.stringValue)) continue;
                entry.stringValue = nome;
                serialized.ApplyModifiedProperties();
                return i;
            }
            throw new Exception("Nao ha layers de usuario disponiveis. Libere uma layer 8..31.");
        }

        private static Material MaterialFP(Material fonte, Shader shader)
        {
            Material m = new Material(shader) { name = "SR54_" + (fonte ? fonte.name : "Default") };
            Color cor = Color.white;
            Texture textura = null;
            if (fonte)
            {
                if (fonte.HasProperty("_BaseColor")) cor = fonte.GetColor("_BaseColor");
                else if (fonte.HasProperty("_Color")) cor = fonte.GetColor("_Color");
                if (fonte.HasProperty("_BaseMap")) textura = fonte.GetTexture("_BaseMap");
                if (textura == null && fonte.HasProperty("_MainTex")) textura = fonte.GetTexture("_MainTex");
            }
            m.SetColor("_BaseColor", cor);
            if (textura != null) m.SetTexture("_BaseMap", textura);
            m.renderQueue = 4000;
            return m;
        }

        private void Aplicar()
        {
            if (!previaValida || EditorApplication.isPlaying || !cameraOlhos || !raiz || !malhaOriginal) return;
            Scene scene = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(scene.path))
            { EditorUtility.DisplayDialog("Scooby 54", "Salve a cena antes de aplicar.", "OK"); return; }
            if (malhaOriginal.GetComponent<Collider>() != null || malhaOriginal.GetComponent<Rigidbody>() != null)
            {
                EditorUtility.DisplayDialog("Scooby 54", "A malha Scooby_Mesh possui Collider/Rigidbody no mesmo GameObject. " +
                    "Nao e seguro trocar sua layer. Separe a parte visual da fisica e execute novamente.", "OK");
                return;
            }
            Shader shader = Shader.Find("SausageRun54/FocinhoSempreVisivel");
            if (shader == null)
            { EditorUtility.DisplayDialog("Scooby 54", "Shader SR54FocinhoSempreVisivel nao compilado. Confira o Console.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("Scooby 54", "Aplicar viewmodel REAL do focinho sob Scooby_Visao_Olhos?\n\n" +
                "A malha COMPLETA continuara no mundo. Somente a camera FP deixara de renderiza-la para evitar interior/duplicacao. " +
                "WASD, gravidade, camera, rig, fisica e cenario NAO serao alterados.", "BACKUP E APLICAR", "Cancelar")) return;
            Mesh mesh = null;
            try
            {
                Extracao e = Extrair(); mesh = e.mesh;
                const string gerados = "Assets/SausageRun54/Generated";
                const string backups = "Assets/SausageRun54/Backups";
                Directory.CreateDirectory(gerados);
                Directory.CreateDirectory(backups);
                string bkp = AssetDatabase.GenerateUniqueAssetPath(backups + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_AntesEtapa54.unity");
                if (!AssetDatabase.CopyAsset(scene.path, bkp)) throw new Exception("Backup nao foi criado. Nenhuma modificacao efetuada.");
                Undo.IncrementCurrentGroup();
                int grupo = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Etapa54 - Focinho ORIGINAL na primeira pessoa");
                int worldLayer = Layer("ScoobyWorld54");
                int viewLayer = Layer("ScoobyFP54");
                string meshAsset = AssetDatabase.GenerateUniqueAssetPath(gerados + "/ScoobyFocinhoFP.asset");
                AssetDatabase.CreateAsset(mesh, meshAsset);
                mesh = null; // AssetDatabase owns the mesh.
                var mats = new Material[malhaOriginal.sharedMesh.subMeshCount];
                Material[] sourceMats = malhaOriginal.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    Material mat = MaterialFP(i < sourceMats.Length ? sourceMats[i] : null, shader);
                    string path = AssetDatabase.GenerateUniqueAssetPath(gerados + "/Scooby54Material_" + i + ".mat");
                    AssetDatabase.CreateAsset(mat, path);
                    mats[i] = mat;
                }
                Transform antigo = cameraOlhos.transform.Find("SR54_Focinho_Original_FP");
                if (antigo) Undo.DestroyObjectImmediate(antigo.gameObject);
                GameObject nariz = new GameObject("SR54_Focinho_Original_FP");
                Undo.RegisterCreatedObjectUndo(nariz, "Criar focinho real em primeira pessoa");
                Undo.SetTransformParent(nariz.transform, cameraOlhos.transform, "Focinho acompanha olhos");
                nariz.layer = viewLayer;
                var filtro = Undo.AddComponent<MeshFilter>(nariz);
                filtro.sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshAsset);
                var render = Undo.AddComponent<MeshRenderer>(nariz);
                render.sharedMaterials = mats;
                render.shadowCastingMode = ShadowCastingMode.Off;
                render.receiveShadows = false;
                var controller = cameraOlhos.GetComponent<SR54FocinhoPersistente>();
                if (!controller) controller = Undo.AddComponent<SR54FocinhoPersistente>(cameraOlhos.gameObject);
                Undo.RecordObject(controller, "Configurar viewmodel FP54");
                controller.cameraOlhos = cameraOlhos;
                controller.focinhoVisual = nariz.transform;
                controller.visual = render;
                controller.scooby = raiz;
                // Original Scooby remains unchanged except for its visual layer.
                Undo.RecordObject(malhaOriginal.gameObject, "Renderizar Scooby inteiro somente nas cameras do mundo");
                malhaOriginal.gameObject.layer = worldLayer;
                PrefabUtility.RecordPrefabInstancePropertyModifications(malhaOriginal.gameObject);
                // Remove the exact artificial FP object from stage 45 if it remains
                // in the hierarchy. Do not delete it or affect any other object.
                Transform legado45 = Encontrar("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
                if (legado45 && legado45.gameObject.activeSelf)
                {
                    Undo.RecordObject(legado45.gameObject, "54: desativar focinho artificial da etapa 45");
                    legado45.gameObject.SetActive(false);
                }
                foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                {
                    if (c == null || !c.gameObject.scene.IsValid()) continue;
                    Undo.RecordObject(c, "54: mascara para focinho FP");
                    if (c == cameraOlhos) c.cullingMask = (c.cullingMask | (1 << viewLayer)) & ~(1 << worldLayer);
                    else c.cullingMask = (c.cullingMask | (1 << worldLayer)) & ~(1 << viewLayer);
                }
                Undo.CollapseUndoOperations(grupo);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                status = "INSTALADO. Backup da cena: " + bkp + ".\nO focinho real segue o eixo da CAMERA, inclusive olhar acima/abaixo/laterais. " +
                    "Ajuste tamanho/altura/distancia em Scooby_Visao_Olhos > SR54 Focinho Persistente. " +
                    "Teste no Play Mode; nao garante que o recorte do focinho ficou perfeito sem validar visualmente.";
                Debug.Log("[Scooby54] " + status, cameraOlhos);
                EditorUtility.DisplayDialog("Scooby 54", status, "OK");
                Detectar();
            }
            catch (Exception ex)
            {
                if (mesh != null) DestroyImmediate(mesh);
                status = "Falha durante aplicacao: " + ex.Message + ". Consulte o Console e o backup.";
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Scooby 54", status, "OK");
            }
        }
    }
}
#endif
