#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun56;

namespace SausageRun56.Editor
{
    /// <summary>
    /// Stage 56: real-mesh first person. No screenspace geometry, extra meshes,
    /// fake anatomical parts, or edits to gameplay controllers.
    /// </summary>
    public sealed class SR56Instalador : EditorWindow
    {
        private Transform scooby;
        private Transform visual;
        private Transform cabeca;
        private Camera olhos;
        private SkinnedMeshRenderer pele;
        private Mesh fonteOriginal;
        private bool encurtarFocinho = true;
        private bool selecionarNarizNaCena;
        private bool narizMarcado;
        private Vector3 narizMarcadoRaiz;
        private string origemNariz = "Nao identificado";
        private float encurtar = .30f;
        private float clearance = .075f;
        private float offsetZ = -.018f;
        private float offsetX = 0f;
        private bool pronto;
        private Vector3 posOlhosLocal, pontaNarizLocal;
        private string diagnostico = "Selecione a cena real e clique em DETECTAR. Nenhuma alteracao foi feita.";
        private readonly List<string> avisos = new List<string>();

        [MenuItem("Sausage Run/56 - SCOOBY REAL: visao anatomica sem extensoes", false, 560)]
        public static void Abrir() => GetWindow<SR56Instalador>("Scooby 56 - Somente modelo 3D");
        [MenuItem("Tools/Scooby/56 - Scooby modelo real (alternativo)")]
        public static void AbrirTools() => Abrir();
        [MenuItem("Sausage Run/56A - Corrigir bloqueio de eixo do Scooby real", false, 561)]
        public static void Abrir56A() => Abrir();
        [MenuItem("Sausage Run/56B - Selecionar nariz real e corrigir 56A", false, 562)]
        public static void Abrir56B() => Abrir();
        [MenuItem("Tools/Scooby/56B - Nariz real (alternativo)")]
        public static void Abrir56BTools() => Abrir();
        [MenuItem("Assets/Sausage Run/56 - Abrir instalador Scooby real")]
        public static void AbrirAssets() => Abrir();

        private void OnEnable() { SceneView.duringSceneGui += DesenharPrevia; Detectar(); }
        private void OnDisable() { SceneView.duringSceneGui -= DesenharPrevia; }
        private static Transform Achar(string nome)
        {
            Scene s = SceneManager.GetActiveScene();
            if (!s.IsValid() || !s.isLoaded) return null;
            foreach (GameObject r in s.GetRootGameObjects())
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == nome) return t;
            return null;
        }
        private void Detectar()
        {
            pronto = false; avisos.Clear(); selecionarNarizNaCena = false;
            scooby = Achar("Scooby");
            visual = Achar("Scooby_Visual3D");
            Transform ct = Achar("Scooby_Visao_Olhos");
            olhos = ct ? ct.GetComponent<Camera>() : null;
            pele = null; cabeca = null; fonteOriginal = null;
            if (visual)
            {
                foreach (SkinnedMeshRenderer s in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.sharedMesh && (!pele || s.sharedMesh.vertexCount > pele.sharedMesh.vertexCount)) pele = s;
            }
            if (!pele && scooby)
                foreach (SkinnedMeshRenderer s in scooby.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.sharedMesh && (!pele || s.sharedMesh.vertexCount > pele.sharedMesh.vertexCount)) pele = s;
            if (pele)
            {
                fonteOriginal = pele.sharedMesh;
                foreach (MonoBehaviour m in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (m == null || m.GetType().Name != "Scooby47SomenteMalhaOriginalNaCamera") continue;
                    SerializedProperty p = new SerializedObject(m).FindProperty("malhaCompleta");
                    if (p != null && p.objectReferenceValue is Mesh mesh) fonteOriginal = mesh;
                }
                foreach (Transform bone in pele.bones)
                    if (bone && (bone.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                                 bone.name.Equals("cabeca", StringComparison.OrdinalIgnoreCase) ||
                                 bone.name.Equals("cabeça", StringComparison.OrdinalIgnoreCase)))
                    { cabeca = bone; break; }
            }
            if (pele && fonteOriginal && fonteOriginal.name.StartsWith("Scooby56_", StringComparison.Ordinal))
                avisos.Add("Uma variante 56 ja esta ativa. Para reaplicar, selecione no campo Fonte o Mesh ORIGINAL do FBX.");
            int visualTotal = 0, visualSemCollider = 0;
            List<string> renderizadoresSemCollider = new List<string>();
            foreach (Transform t in Todos())
            {
                Renderer r = t.GetComponent<Renderer>();
                if (!r || (scooby && t.IsChildOf(scooby))) continue;
                visualTotal++;
                if (!t.GetComponent<Collider>() && !t.GetComponentInParent<Collider>() &&
                    !t.GetComponentInChildren<Collider>(true))
                {
                    visualSemCollider++;
                    if (renderizadoresSemCollider.Count < 10) renderizadoresSemCollider.Add(t.name);
                }
            }
            if (visualSemCollider > 0)
                avisos.Add(visualSemCollider + " dos " + visualTotal + " renderizadores do mapa nao possuem Collider detectavel. " +
                    "Verifique individualmente: " + string.Join(", ", renderizadoresSemCollider.ToArray()) +
                    ". Nao adiciono Colliders automaticamente para preservar a fisica.");
            diagnostico = "Scooby=" + (scooby ? "OK" : "FALTA") + ", Camera=" + (olhos ? "OK" : "FALTA") +
                ", Mesh=" + (pele ? pele.name : "FALTA") + ", Head=" + (cabeca ? cabeca.name : "FALTA") +
                ". Frente +Z confirmada. 56B: ponta do nariz por superficie do mesh; permite marcar manualmente.";
            Repaint();
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("ETAPA 56 | APENAS O SCOOBY 3D ORIGINAL", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("DESATIVA 54/55 (HUD, focinho/orelhas falsos); usa Scooby_Mesh real e o osso Head. " +
                "A camera segue a cabeca; nenhum elemento anatomico e desenhado na tela ou adicionado ao modelo. " +
                "Opcionalmente ENCURTA a geometria do focinho no proprio Mesh, com original preservado.", MessageType.Info);
            if (GUILayout.Button("1. DETECTAR MODELO REAL / CAMERA / RIG", GUILayout.Height(32))) Detectar();
            scooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
            visual = (Transform)EditorGUILayout.ObjectField("Scooby_Visual3D", visual, typeof(Transform), true);
            olhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
            pele = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh (Skinned)", pele, typeof(SkinnedMeshRenderer), true);
            cabeca = (Transform)EditorGUILayout.ObjectField("Osso Head original", cabeca, typeof(Transform), true);
            Mesh fonteNova = (Mesh)EditorGUILayout.ObjectField("Mesh ORIGINAL do FBX", fonteOriginal, typeof(Mesh), false);
            if (fonteOriginal != fonteNova) { fonteOriginal = fonteNova; pronto = false; narizMarcado = false; }
            EditorGUI.BeginChangeCheck();
            encurtarFocinho = EditorGUILayout.ToggleLeft("Encurtar focinho na propria geometria 3D (SEM EXTENSOES)", encurtarFocinho);
            if (encurtarFocinho) encurtar = EditorGUILayout.Slider("Encurtamento proporcional", encurtar, .05f, .30f);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Ponta do focinho na MALHA ORIGINAL", EditorStyles.boldLabel);
            if (GUILayout.Button(selecionarNarizNaCena ? "CANCELAR SELECAO NO SCENE VIEW" :
                "MARCAR PONTA REAL DO NARIZ NO SCENE VIEW"))
            { selecionarNarizNaCena = !selecionarNarizNaCena; pronto = false; SceneView.RepaintAll(); }
            if (narizMarcado)
            {
                EditorGUILayout.LabelField("Nariz marcado (+Z local): " + narizMarcadoRaiz.ToString("F4"));
                if (GUILayout.Button("LIMPAR MARCACAO / VOLTAR AO AUTOMATICO"))
                { narizMarcado = false; pronto = false; }
            }
            clearance = EditorGUILayout.Slider("Folga fisica acima da testa (m)", clearance, .05f, .16f);
            offsetZ = EditorGUILayout.Slider("Posicao do olho em relacao ao Head (+Z)", offsetZ, -.12f, .075f);
            offsetX = EditorGUILayout.Slider("Deslocamento lateral (m)", offsetX, -.04f, .04f);
            if (EditorGUI.EndChangeCheck()) pronto = false;
            EditorGUILayout.HelpBox("REVISAO 56B: identifica o nariz pela superficie real da malha, " +
                "sem depender da posicao do pivot Head nem exigir 60% de peso nesse osso. " +
                "Se a identificacao automatica for ambigua, marque diretamente no Scene View o nariz PRETO. " +
                "Nenhuma geometria anatomica sera criada. " +
                "O modelo original completo sera renderizado em FP. Verifique gizmos no Scene View ANTES de aplicar.", MessageType.None);
            using (new EditorGUI.DisabledScope(!scooby || !pele || !cabeca || !olhos || !fonteOriginal || EditorApplication.isPlaying))
                if (GUILayout.Button("2. CALCULAR CAMERA NOS OLHOS REAIS (PREVIA)", GUILayout.Height(36))) CalcularPrevia();
            if (pronto)
            {
                EditorGUILayout.LabelField("Olhos (Scooby local): " + posOlhosLocal.ToString("F4"));
                EditorGUILayout.LabelField("Nariz real estimado: " + pontaNarizLocal.ToString("F4"));
                if (GUILayout.Button("VER PREVIA NO SCENE VIEW (SEM MODIFICAR CAMERA)"))
                {
                    SceneView sv = SceneView.lastActiveSceneView;
                    if (sv != null) sv.LookAt(scooby.TransformPoint(posOlhosLocal), scooby.rotation, .2f);
                }
            }
            using (new EditorGUI.DisabledScope(!pronto || EditorApplication.isPlaying))
                if (GUILayout.Button("3. BACKUP + INSTALAR PRIMEIRA PESSOA DO MESH REAL", GUILayout.Height(48))) Instalar();
            EditorGUILayout.HelpBox(diagnostico, pronto ? MessageType.Info : MessageType.Warning);
            foreach (string a in avisos) EditorGUILayout.HelpBox(a, MessageType.Warning);
        }

        private static bool Peso(BoneWeight w, int indice)
        {
            return (w.boneIndex0 == indice && w.weight0 > .12f) ||
                   (w.boneIndex1 == indice && w.weight1 > .12f) ||
                   (w.boneIndex2 == indice && w.weight2 > .12f) ||
                   (w.boneIndex3 == indice && w.weight3 > .12f);
        }
        private int[] ObterIndicesCabeca(Mesh mesh)
        {
            int id = Array.IndexOf(pele.bones, cabeca);
            BoneWeight[] w = mesh.boneWeights;
            if (id < 0 || w.Length != mesh.vertexCount) throw new Exception("Nao ha pesos do osso Head correspondentes ao Mesh ORIGINAL.");
            List<int> lista = new List<int>(512);
            for (int i = 0; i < w.Length; i++) if (Peso(w[i], id)) lista.Add(i);
            if (lista.Count < 50) throw new Exception("Pesos do Head insuficientes. Nao sera alterada a malha sem identificar a cabeca.");
            return lista.ToArray();
        }

        // This is a correct (double-sided) ray / triangle intersection in
        // Scooby-root coordinates; it does not depend on gameplay colliders.
        private static bool RayTri(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float dist)
        {
            dist = 0f;
            Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(d, ac);
            float determinant = Vector3.Dot(ab, p);
            if (Mathf.Abs(determinant) < 1e-8f) return false;
            float inv = 1f / determinant;
            Vector3 t = o - a;
            float u = Vector3.Dot(t, p) * inv;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(t, ab);
            float v = Vector3.Dot(d, q) * inv;
            float x = Vector3.Dot(ac, q) * inv;
            if (v < 0f || u + v > 1f || x < 0f) return false;
            dist = x;
            return true;
        }

        private void CalcularPrevia()
        {
            pronto = false;
            if (!pele || !scooby || !cabeca || !olhos || !fonteOriginal) return;
            Mesh bake = new Mesh { name = "SR56_SomenteCalculo" };
            Mesh temporario = null;
            Mesh renderOriginal = pele.sharedMesh;
            try
            {
                if (!fonteOriginal.isReadable)
                    throw new Exception("Mesh do FBX nao pode ser lido. Ative Read/Write no Model Import Settings.");
                int[] h = ObterIndicesCabeca(fonteOriginal);
                // Calculate preview with the REAL MESH variant, not the old
                // long nose. Temporarily assign a short-nose copy, then
                // ALWAYS restore the exact renderer reference in finally.
                if (encurtarFocinho)
                {
                    temporario = CriarMeshFocinhoCurto();
                    pele.sharedMesh = temporario;
                }
                else if (pele.sharedMesh != fonteOriginal)
                    pele.sharedMesh = fonteOriginal;
                // Bake(true) removes renderer-scale from snapshot vertices.
                // Convert to Scooby root with renderer Transform exactly ONCE.
                pele.BakeMesh(bake, true);
                Vector3[] vv = bake.vertices;
                if (vv.Length != fonteOriginal.vertexCount)
                    throw new Exception("O Mesh renderizado nao corresponde ao Mesh ORIGINAL selecionado. Restaure o mesh primeiro.");
                Vector3[] p = new Vector3[vv.Length];
                Matrix4x4 toRoot = scooby.worldToLocalMatrix * pele.transform.localToWorldMatrix;
                for (int i = 0; i < vv.Length; i++) p[i] = toRoot.MultiplyPoint3x4(vv[i]);
                Bounds bHead = new Bounds(p[h[0]], Vector3.zero);
                foreach (int i in h) bHead.Encapsulate(p[i]);
                if (bHead.size.y <= .025f || bHead.size.z <= .025f)
                    throw new Exception("Geometria da cabeca tem escala ou eixo incompativel: " + bHead.size);
                Vector3 bonePos = scooby.InverseTransformPoint(cabeca.position);
                // head location (not the overall body's bounds) supplies the
                // longitudinal eye coordinate. The front is +Z, user-confirmed.
                float z = Mathf.Clamp(bonePos.z + offsetZ,
                    bHead.min.z + .22f * bHead.size.z,
                    bHead.max.z - .19f * bHead.size.z);
                float x = Mathf.Clamp(bonePos.x + offsetX, bHead.min.x + .25f * bHead.size.x, bHead.max.x - .25f * bHead.size.x);
                Vector3 above = new Vector3(x, bHead.max.y + bHead.size.y + .1f, z);
                float best = float.PositiveInfinity;
                int[] triangles = bake.triangles;
                HashSet<int> headIndices = new HashSet<int>(h);
                for (int i = 0; i + 2 < triangles.Length; i += 3)
                {
                    // Two head vertices ensure the ray does not land on torso,
                    // paw or a distant ear/bone geometry from the same mesh.
                    int c = 0;
                    if (headIndices.Contains(triangles[i])) c++;
                    if (headIndices.Contains(triangles[i + 1])) c++;
                    if (headIndices.Contains(triangles[i + 2])) c++;
                    if (c < 2) continue;
                    if (RayTri(above, Vector3.down, p[triangles[i]], p[triangles[i + 1]], p[triangles[i + 2]], out float dist))
                        best = Mathf.Min(best, dist);
                }
                if (float.IsInfinity(best)) throw new Exception("Nao localizei superficie externa da testa no ponto selecionado. Ajuste posicao Z.");
                float topo = above.y - best;
                Vector3 candidate = new Vector3(x, topo + clearance, z);
                pontaNarizLocal = EncontrarPonta(p, bake.triangles, h, out origemNariz);
                if (candidate.z >= pontaNarizLocal.z - .018f)
                    throw new Exception("Olhos ficaram adiante da ponta real do nariz. Ajuste Z/rig; nao force a aplicacao.");
                float raioNear = Mathf.Min(olhos.nearClipPlane, .025f);
                float radius = Mathf.Max(.025f, raioNear *
                    Mathf.Sqrt(1f + Mathf.Pow(Mathf.Tan(olhos.fieldOfView * .5f * Mathf.Deg2Rad), 2f) *
                    (1f + olhos.aspect * olhos.aspect)) + .012f);
                if (clearance < radius)
                    throw new Exception("Folga insuficiente para o Near Clip e FOV. Folga requerida: " + radius.ToString("F3") + "m");
                if (Vector3.Dot(olhos.transform.forward, scooby.forward) < .4f)
                    avisos.Add("A rotacao atual da camera difere da frente +Z. O instalador vai alinha-la a raiz Scooby.");
                posOlhosLocal = candidate;
                pronto = true;
                diagnostico = "PREVIA 56B (nariz: " + origemNariz + "): " + h.Length + " vertices da cabeca, topo de pele Y=" + topo.ToString("F4") +
                    ", olho=" + candidate.ToString("F4") + ", nariz=" + pontaNarizLocal.ToString("F4") +
                    ". Eixo +Z; o marcador verde deve ficar ACIMA da testa e atras do nariz. " +
                    "Nenhuma alteracao foi feita na cena.";
                SceneView.RepaintAll();
            }
            catch (Exception e)
            {
                diagnostico = "BLOQUEADO: " + e.Message;
                Debug.LogWarning("[Scooby 56] " + diagnostico);
            }
            finally
            {
                if (pele) pele.sharedMesh = renderOriginal;
                DestroyImmediate(bake);
                if (temporario) DestroyImmediate(temporario);
                Repaint();
            }
        }

        private void DesenharPrevia(SceneView sv)
        {
            if (scooby == null) return;
            if (selecionarNarizNaCena && pele != null && fonteOriginal != null)
            {
                Handles.BeginGUI();
                GUI.Label(new Rect(12, 8, 620, 28),
                    "56B: APROXIME a cabeca e CLIQUE sobre o nariz PRETO do modelo REAL (Esc para sair)", EditorStyles.whiteBoldLabel);
                Handles.EndGUI();
                Event ev = Event.current;
                if (ev.type == EventType.Layout)
                    HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
                if (ev.type == EventType.KeyDown && ev.keyCode == KeyCode.Escape)
                { selecionarNarizNaCena = false; ev.Use(); Repaint(); return; }
                if (ev.type == EventType.MouseDown && ev.button == 0 && !ev.alt)
                {
                    if (SelecionarNarizNaMalha(HandleUtility.GUIPointToWorldRay(ev.mousePosition), out Vector3 ponto, out string problema))
                    {
                        narizMarcadoRaiz = scooby.InverseTransformPoint(ponto);
                        narizMarcado = true;
                        pronto = false;
                        selecionarNarizNaCena = false;
                        diagnostico = "PONTA DO NARIZ MARCADA no mesh real: " + narizMarcadoRaiz.ToString("F4") +
                            ". Execute CALCULAR CAMERA NOS OLHOS REAIS. Ainda nao modifiquei a cena.";
                    }
                    else diagnostico = "Nao foi possivel selecionar o nariz: " + problema;
                    ev.Use(); Repaint(); SceneView.RepaintAll(); return;
                }
            }
            if (narizMarcado)
            {
                Handles.color = Color.magenta;
                Vector3 tip = scooby.TransformPoint(narizMarcadoRaiz);
                Handles.SphereHandleCap(0, tip, Quaternion.identity, HandleUtility.GetHandleSize(tip) * .12f, EventType.Repaint);
                Handles.Label(tip + Vector3.up * .04f, "56B: ponta do nariz CONFIRMADA");
            }
            if (!pronto) return;
            Vector3 eye = scooby.TransformPoint(posOlhosLocal);
            Vector3 nose = scooby.TransformPoint(pontaNarizLocal);
            Handles.color = Color.green;
            Handles.SphereHandleCap(0, eye, Quaternion.identity, HandleUtility.GetHandleSize(eye) * .12f, EventType.Repaint);
            Handles.DrawLine(eye, eye + scooby.forward * .20f);
            Handles.Label(eye + scooby.up * .03f, "56B: LENTE / SEM EXTENSOES");
            Handles.color = Color.yellow;
            Handles.SphereHandleCap(0, nose, Quaternion.identity, HandleUtility.GetHandleSize(nose) * .10f, EventType.Repaint);
            Handles.Label(nose, "Nariz real: " + origemNariz);
        }

        private bool SelecionarNarizNaMalha(Ray raio, out Vector3 hitMundo, out string erro)
        {
            hitMundo = Vector3.zero;
            erro = "raio nao atingiu a malha da cabeca";
            if (!pele || !fonteOriginal || !scooby || !cabeca) return false;
            Mesh snap = new Mesh { name = "SR56B_SelecionarNariz_Temp" };
            Mesh anterior = pele.sharedMesh;
            try
            {
                if (anterior != fonteOriginal) pele.sharedMesh = fonteOriginal;
                pele.BakeMesh(snap, true);
                Vector3[] baked = snap.vertices;
                Vector3[] verts = new Vector3[baked.Length];
                for (int i = 0; i < verts.Length; i++) verts[i] = pele.transform.TransformPoint(baked[i]);
                int[] h = ObterIndicesCabeca(fonteOriginal);
                HashSet<int> headSet = new HashSet<int>(h);
                Bounds hb = new Bounds(scooby.InverseTransformPoint(verts[h[0]]), Vector3.zero);
                foreach (int i in h) hb.Encapsulate(scooby.InverseTransformPoint(verts[i]));
                int[] tris = snap.triangles;
                float nearest = float.PositiveInfinity;
                bool bateu = false;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    if ((!headSet.Contains(tris[i]) ? 1 : 0) +
                        (!headSet.Contains(tris[i + 1]) ? 1 : 0) +
                        (!headSet.Contains(tris[i + 2]) ? 1 : 0) > 1) continue;
                    if (!RayTri(raio.origin, raio.direction, verts[tris[i]], verts[tris[i + 1]], verts[tris[i + 2]], out float d) || d >= nearest) continue;
                    Vector3 ponto = raio.GetPoint(d);
                    Vector3 lp = scooby.InverseTransformPoint(ponto);
                    if (lp.z < hb.min.z + hb.size.z * .45f) continue;
                    if (Mathf.Abs(lp.x - hb.center.x) > hb.size.x * .33f) continue;
                    if (lp.y < hb.min.y + hb.size.y * .12f || lp.y > hb.max.y - hb.size.y * .13f) continue;
                    nearest = d; hitMundo = ponto; bateu = true;
                }
                if (bateu) erro = "";
                else erro = "A ponta clicada nao esta na regiao CENTRAL/FRONTAL influenciada pelo osso Head.";
                return bateu;
            }
            catch (Exception e) { erro = e.Message; return false; }
            finally
            {
                if (pele && pele.sharedMesh != anterior) pele.sharedMesh = anterior;
                DestroyImmediate(snap);
            }
        }

        private static bool ControladorAntigo(string name)
        {
            return name == "SR55OcultarCorpoApenasOlhos" || name == "SR55VisaoEsboco" ||
                   name == "SR54FocinhoPersistente" || name == "SR53CameraExteriorGuard" ||
                   name == "SR52CameraGuard" || name == "SR51CameraGuard" ||
                   name == "Scooby49SeguirSuperficieOcular" || name == "ScoobyCamera43PrimeiraPessoa" ||
                   name == "ScoobyCamera42Referencia" || name == "ScoobyCabecaLivre40" ||
                   name == "Scooby44OcultacaoInterna" || name == "Scooby45VisaoExterna" ||
                   name == "Scooby46ApenasFacesExternas" || name == "Scooby47SomenteMalhaOriginalNaCamera" ||
                   name == "ScoobyEyeViewSettings";
        }
        private static IEnumerable<Transform> Todos()
        {
            Scene s = SceneManager.GetActiveScene();
            foreach (GameObject r in s.GetRootGameObjects())
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true)) yield return t;
        }

        // Stage 56A: derive the direction and scale of the snout from the
        // ACTUAL skinned pose, rather than comparing a bind-pose pivot against
        // a fixed +Z distance. A head's bind-pose orientation may be different
        // from the character's current orientation after FBX import.
        private static float PesoDominante(BoneWeight w, int index)
        {
            float p = 0f;
            if (w.boneIndex0 == index) p += w.weight0;
            if (w.boneIndex1 == index) p += w.weight1;
            if (w.boneIndex2 == index) p += w.weight2;
            if (w.boneIndex3 == index) p += w.weight3;
            return p;
        }

        // Linear part of standard Unity linear-blend skinning, used only for
        // predicting the direction of a small vertex change in model space.
        private static Vector3 DeslocamentoSkinned(BoneWeight w, Matrix4x4[] skin, Vector3 localDelta)
        {
            Vector3 r = Vector3.zero;
            if (w.weight0 > 0f && w.boneIndex0 < skin.Length) r += skin[w.boneIndex0].MultiplyVector(localDelta) * w.weight0;
            if (w.weight1 > 0f && w.boneIndex1 < skin.Length) r += skin[w.boneIndex1].MultiplyVector(localDelta) * w.weight1;
            if (w.weight2 > 0f && w.boneIndex2 < skin.Length) r += skin[w.boneIndex2].MultiplyVector(localDelta) * w.weight2;
            if (w.weight3 > 0f && w.boneIndex3 < skin.Length) r += skin[w.boneIndex3].MultiplyVector(localDelta) * w.weight3;
            return r;
        }

        private static float FaixaSuave(float valor, float inicio, float fim)
        {
            float t = Mathf.Clamp01((valor - inicio) / Mathf.Max(.00001f, fim - inicio));
            return t * t * (3f - 2f * t);
        }

        private static Vector3 InverterDeslocamento(BoneWeight w, Matrix4x4[] skins, Vector3 desejadoMundo)
        {
            // Resolve o deslocamento do vertice original usando a matriz de
            // skinning ponderada. Evita assumir que apenas Head controla o nariz.
            Vector3 c0 = DeslocamentoSkinned(w, skins, Vector3.right);
            Vector3 c1 = DeslocamentoSkinned(w, skins, Vector3.up);
            Vector3 c2 = DeslocamentoSkinned(w, skins, Vector3.forward);
            float det = Vector3.Dot(c0, Vector3.Cross(c1, c2));
            if (Mathf.Abs(det) < 1e-8f) return Vector3.zero;
            return new Vector3(
                Vector3.Dot(desejadoMundo, Vector3.Cross(c1, c2)),
                Vector3.Dot(desejadoMundo, Vector3.Cross(c2, c0)),
                Vector3.Dot(desejadoMundo, Vector3.Cross(c0, c1))) / det;
        }

        private Vector3 EncontrarPonta(Vector3[] p, int[] triangles, int[] headIndices, out string metodo)
        {
            Bounds hb = new Bounds(p[headIndices[0]], Vector3.zero);
            HashSet<int> hs = new HashSet<int>(headIndices);
            foreach (int i in headIndices) hb.Encapsulate(p[i]);
            if (narizMarcado)
            {
                Vector3 marcado = narizMarcadoRaiz;
                if (marcado.z < hb.min.z + hb.size.z * .45f ||
                    Mathf.Abs(marcado.x - hb.center.x) > hb.size.x * .33f ||
                    marcado.y < hb.min.y + hb.size.y * .12f || marcado.y > hb.max.y - hb.size.y * .13f)
                    throw new Exception("Ponto manual do nariz fora da regiao frontal central. Marque de novo sobre o nariz PRETO.");
                // Reproject the manually chosen X/Y onto the CURRENT baked
                // mesh. This also works when previewing the shortened variant:
                // the marker does not erroneously retain the old nose length.
                Vector3 origin = new Vector3(marcado.x, marcado.y, hb.max.z + hb.size.z * .6f);
                float menorDist = float.PositiveInfinity;
                Vector3 superficie = Vector3.zero;
                bool encontrou = false;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    if ((hs.Contains(triangles[t]) ? 1 : 0) +
                        (hs.Contains(triangles[t + 1]) ? 1 : 0) +
                        (hs.Contains(triangles[t + 2]) ? 1 : 0) < 2) continue;
                    if (RayTri(origin, Vector3.back,
                        p[triangles[t]], p[triangles[t + 1]], p[triangles[t + 2]], out float d) && d < menorDist)
                    {
                        menorDist = d;
                        superficie = origin + Vector3.back * d;
                        encontrou = true;
                    }
                }
                if (!encontrou || superficie.z < hb.min.z + hb.size.z * .48f)
                    throw new Exception("O ponto escolhido nao encontra mais a superficie nasal. Marque novamente o nariz PRETO.");
                metodo = "manual sobre a malha (reprojetado apos deformacao)";
                return superficie;
            }
            // Amostras de raios FRONTAIS na cabeca, sempre +Z da raiz Scooby.
            // Nao mede a posicao do pivot Head nem exige peso > 60%.
            float maiorZ = float.NegativeInfinity;
            Vector3 melhor = Vector3.zero;
            for (int ix = -2; ix <= 2; ix++)
                for (int iy = 0; iy < 7; iy++)
                {
                    float x = hb.center.x + (ix / 2f) * hb.size.x * .105f;
                    float y = hb.min.y + hb.size.y * (.25f + iy * .064f);
                    Vector3 o = new Vector3(x, y, hb.max.z + hb.size.z * .50f);
                    for (int t = 0; t + 2 < triangles.Length; t += 3)
                    {
                        if ((hs.Contains(triangles[t]) ? 1 : 0) +
                            (hs.Contains(triangles[t + 1]) ? 1 : 0) +
                            (hs.Contains(triangles[t + 2]) ? 1 : 0) < 2) continue;
                        if (!RayTri(o, Vector3.back, p[triangles[t]], p[triangles[t + 1]], p[triangles[t + 2]], out float d)) continue;
                        Vector3 pt = o + Vector3.back * d;
                        if (pt.z > maiorZ) { maiorZ = pt.z; melhor = pt; }
                    }
                }
            if (float.IsNegativeInfinity(maiorZ) || maiorZ < hb.min.z + hb.size.z * .56f)
                throw new Exception("Nao identifiquei com certeza a ponta do nariz na superficie +Z. " +
                    "Use MARCAR PONTA REAL DO NARIZ e clique no nariz preto no Scene View. Nenhuma deformacao aplicada.");
            metodo = "raios sobre superficies centrais da cabeca";
            return melhor;
        }

        private Mesh CriarMeshFocinhoCurto()
        {
            if (!fonteOriginal || !fonteOriginal.isReadable)
                throw new Exception("Malha FBX sem Read/Write. Nao pode editar vertices com seguranca.");
            Mesh novo = Instantiate(fonteOriginal);
            novo.name = "Scooby56_MeshReal_FocinhoProporcional";
            if (!encurtarFocinho) return novo;
            Mesh snapshot = null;
            Mesh anterior = null;
            try
            {
                if (fonteOriginal.blendShapeCount != 0)
                    throw new Exception("BlendShapes exigem edicao no Blender. Operacao cancelada.");
                BoneWeight[] weights = fonteOriginal.boneWeights;
                Matrix4x4[] binds = fonteOriginal.bindposes;
                Transform[] bones = pele.bones;
                int headId = Array.IndexOf(bones, cabeca);
                if (headId < 0 || weights.Length != fonteOriginal.vertexCount ||
                    binds.Length != bones.Length)
                    throw new Exception("Bones/Weights/Bindposes nao correspondem ao Mesh. Nada sera deformado.");
                anterior = pele.sharedMesh;
                snapshot = new Mesh { name = "SR56B_Snapshot_Temporario" };
                try { pele.sharedMesh = fonteOriginal; pele.BakeMesh(snapshot, true); }
                finally { pele.sharedMesh = anterior; }
                Vector3[] verts = snapshot.vertices;
                if (verts.Length != fonteOriginal.vertexCount)
                    throw new Exception("BakeMesh retornou vertices com indices diferentes. Nada sera deformado.");
                Matrix4x4 toRoot = scooby.worldToLocalMatrix * pele.transform.localToWorldMatrix;
                Vector3[] p = new Vector3[verts.Length];
                for (int i = 0; i < p.Length; i++) p[i] = toRoot.MultiplyPoint3x4(verts[i]);
                int[] h = ObterIndicesCabeca(fonteOriginal);
                Bounds hb = new Bounds(p[h[0]], Vector3.zero);
                foreach (int i in h) hb.Encapsulate(p[i]);
                if (hb.size.z < .015f || hb.size.x < .015f || hb.size.y < .015f)
                    throw new Exception("A cabeca nao tem dimensoes confiaveis. Confira escala/FBX.");
                Vector3 nariz = EncontrarPonta(p, snapshot.triangles, h, out string metodo);
                float startZ = nariz.z - hb.size.z * .42f;
                if (startZ < hb.min.z + hb.size.z * .30f)
                    throw new Exception("Nariz nao esta suficientemente a frente do cranio (+Z). Nada sera deformado.");
                float maxMove = hb.size.z * .12f;
                float radiusX = hb.size.x * .30f;
                float radiusY = hb.size.y * .29f;
                Matrix4x4[] skins = new Matrix4x4[bones.Length];
                for (int i = 0; i < bones.Length; i++)
                {
                    if (!bones[i]) throw new Exception("Bone ausente: " + i);
                    skins[i] = bones[i].localToWorldMatrix * binds[i];
                }
                Vector3[] original = fonteOriginal.vertices;
                Vector3[] edited = (Vector3[]) original.Clone();
                int total = 0;
                float maiorDeslocamento = 0f;
                // Faixa somente central, imediatamente atras da ponta do focinho
                // REAL. O fade chega a zero antes de orelhas/testa/pescoco.
                for (int i = 0; i < p.Length; i++)
                {
                    if (PesoDominante(weights[i], headId) < .13f) continue;
                    Vector3 v = p[i];
                    if (v.z <= startZ || v.z > nariz.z + hb.size.z * .06f) continue;
                    float lateral = Mathf.Abs(v.x - nariz.x) / radiusX;
                    float vertical = Mathf.Abs(v.y - nariz.y) / radiusY;
                    if (lateral >= 1f || vertical >= 1f) continue;
                    float progress = Mathf.InverseLerp(startZ, nariz.z, v.z);
                    float fade = (1f - FaixaSuave(Mathf.Max(lateral, vertical), .40f, 1f)) *
                                 FaixaSuave(progress, 0f, .9f);
                    float intended = Mathf.Min(maxMove, (v.z - startZ) * encurtar * fade);
                    if (intended < .000005f) continue;
                    Vector3 worldDelta = scooby.TransformVector(Vector3.back * intended);
                    Vector3 meshDelta = InverterDeslocamento(weights[i], skins, worldDelta);
                    Vector3 worldCheck = DeslocamentoSkinned(weights[i], skins, meshDelta);
                    if (meshDelta.sqrMagnitude < 1e-12f ||
                        (worldCheck - worldDelta).magnitude > Mathf.Max(.00001f, intended * .03f)) continue;
                    edited[i] += meshDelta;
                    maiorDeslocamento = Mathf.Max(maiorDeslocamento, intended);
                    total++;
                }
                if (total < 8 || maiorDeslocamento < .0001f)
                    throw new Exception("A malha nao possui vertices suficientes com pesos confiaveis na regiao " +
                        "frontal do nariz (" + total + "). Nada sera alterado. Confira o FBX original.");
                int[] triangles = fonteOriginal.triangles;
                for (int t = 0; t + 2 < triangles.Length; t += 3)
                {
                    int ia = triangles[t], ib = triangles[t + 1], ic = triangles[t + 2];
                    Vector3 before = Vector3.Cross(original[ib] - original[ia], original[ic] - original[ia]);
                    if (before.sqrMagnitude < 1e-11f) continue;
                    Vector3 after = Vector3.Cross(edited[ib] - edited[ia], edited[ic] - edited[ia]);
                    if (after.sqrMagnitude < before.sqrMagnitude * .15f || Vector3.Dot(before, after) <= 0f)
                        throw new Exception("Encurtamento inverteria/degeneraria triangulo " + (t/3) +
                            ". Reduza a intensidade ou edite a malha no Blender.");
                }
                novo.vertices = edited;
                novo.RecalculateBounds();
                novo.RecalculateNormals();
                if (novo.uv != null && novo.uv.Length == novo.vertexCount) novo.RecalculateTangents();
                Debug.Log("[Scooby 56B] Nariz " + metodo + ", " + total +
                    " vertices alterados; deslocamento max=" + maiorDeslocamento.ToString("F5") +
                    " (na pose atual). Nenhuma malha artificial criada.", pele);
                return novo;
            }
            catch { DestroyImmediate(novo); throw; }
            finally
            {
                if (pele && anterior != null && pele.sharedMesh != anterior) pele.sharedMesh = anterior;
                if (snapshot != null) DestroyImmediate(snapshot);
            }
        }

        private void Instalar()
        {
            if (!pronto || EditorApplication.isPlaying || !scooby || !cabeca || !olhos || !pele || !fonteOriginal) return;
            Scene scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
            { EditorUtility.DisplayDialog("Scooby 56", "Salve a cena ANTES de instalar.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("ETAPA 56 - MODELO 3D REAL",
                "Esta etapa desativa HUD/orelha/focinho artificial 54/55; usa SOMENTE o SkinnedMeshRenderer original. " +
                "Ajusta a camera sobre a pele e permite encurtar vertices reais do focinho em uma COPIA do mesh. " +
                "Nao modifica FBX original, collider, WASD, velocidade ou mecanicas.\n\n" +
                "Olhos: " + posOlhosLocal.ToString("F3") + "\nAplicar com BACKUP?", "BACKUP E APLICAR", "Cancelar")) return;
            string backup = "";
            try
            {
                const string backupDir = "Assets/SausageRun56/Backups";
                Directory.CreateDirectory(backupDir);
                backup = AssetDatabase.GenerateUniqueAssetPath(backupDir + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_antes56.unity");
                File.Copy(scene.path, backup);
                AssetDatabase.ImportAsset(backup);
                // Build and save the 3D mesh asset BEFORE modifying scene components.
                Mesh mesh = CriarMeshFocinhoCurto();
                if (encurtarFocinho)
                {
                    const string assetDir = "Assets/SausageRun56/Generated";
                    Directory.CreateDirectory(assetDir);
                    string assetPath = AssetDatabase.GenerateUniqueAssetPath(assetDir + "/Scooby56_MeshReal_FocinhoProporcional.asset");
                    AssetDatabase.CreateAsset(mesh, assetPath);
                }
                else { DestroyImmediate(mesh); mesh = fonteOriginal; }

                Undo.IncrementCurrentGroup();
                int grupo = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("56 - Scooby real (sem overlays ou extensoes)");
                if (pele.sharedMesh != mesh) { Undo.RecordObject(pele, "Restaurar Mesh real Scooby"); pele.sharedMesh = mesh; }
                Undo.RecordObject(pele, "Ativar modelo original Scooby FP");
                pele.enabled = true;
                pele.forceRenderingOff = false;
                // Explicitly disable 55 screen graphics instead of relying on
                // canvas order; keep the object for simple reversible backup.
                Transform oldCanvas = Achar("SR55_TelaOlhos_Scooby");
                if (oldCanvas && oldCanvas.gameObject.activeSelf)
                { Undo.RecordObject(oldCanvas.gameObject, "Ocultar HUD anatomico falso 55"); oldCanvas.gameObject.SetActive(false); }
                Transform oldNose = Achar("SR54_Focinho_Original_FP");
                if (oldNose && oldNose.gameObject.activeSelf)
                { Undo.RecordObject(oldNose.gameObject, "Ocultar focinho postico 54"); oldNose.gameObject.SetActive(false); }
                int removed = 0;
                foreach (Transform t in Todos())
                    foreach (MonoBehaviour b in t.GetComponents<MonoBehaviour>())
                    {
                        if (b == null || !b.enabled || !ControladorAntigo(b.GetType().Name)) continue;
                        Undo.RecordObject(b, "56: retirar componentes visuais concorrentes");
                        b.enabled = false;
                        removed++;
                    }
                Transform anchor = cabeca.Find("SR56_Olhos_Originais");
                if (!anchor)
                {
                    GameObject g = new GameObject("SR56_Olhos_Originais");
                    Undo.RegisterCreatedObjectUndo(g, "56: ponto ocular vazio");
                    Undo.SetTransformParent(g.transform, cabeca, "56: referencia segue osso Head");
                    anchor = g.transform;
                }
                Undo.RecordObject(anchor, "56: ancora sobre superficie real da cabeca");
                anchor.position = scooby.TransformPoint(posOlhosLocal);
                anchor.rotation = scooby.rotation;
                anchor.localScale = Vector3.one;
                Undo.SetTransformParent(olhos.transform, scooby, "56: camera volta a raiz, nao entra no rig");
                Undo.RecordObject(olhos.transform, "56: camera proxima aos olhos fisicos");
                olhos.transform.position = anchor.position;
                olhos.transform.rotation = scooby.rotation;
                olhos.transform.localScale = Vector3.one;
                Undo.RecordObject(olhos, "56: renderizar Scooby e cena");
                olhos.cullingMask |= 1 << pele.gameObject.layer;
                olhos.nearClipPlane = Mathf.Min(olhos.nearClipPlane, .025f);
                olhos.cullingMask |= 1 << 0; // scenery default
                olhos.enabled = true;

                SR56VisaoAnatomicaReal rt = olhos.GetComponent<SR56VisaoAnatomicaReal>();
                if (!rt) rt = Undo.AddComponent<SR56VisaoAnatomicaReal>(olhos.gameObject);
                Undo.RecordObject(rt, "56: olhar da cabeca do Scooby real");
                rt.raizScooby = scooby;
                rt.ossoCabeca = cabeca;
                rt.referenciaOlhos = anchor;
                rt.modeloOriginal = pele;
                rt.cameraOlhos = olhos;
                rt.enabled = true;
                SR56ProtecaoProximidade guard = olhos.GetComponent<SR56ProtecaoProximidade>();
                if (!guard) guard = Undo.AddComponent<SR56ProtecaoProximidade>(olhos.gameObject);
                Undo.RecordObject(guard, "56: proteger colisoes da lente");
                guard.cameraOlhos = olhos;
                guard.raizScooby = scooby;
                guard.visao = rt;
                guard.malhaScooby = pele;
                guard.enabled = true;
                Camera antiga = null;
                Transform camAntiga = Achar("CameraScooby");
                if (camAntiga) antiga = camAntiga.GetComponent<Camera>();
                if (antiga && antiga != olhos && antiga.enabled)
                { Undo.RecordObject(antiga, "56: evitar cameras duplicadas"); antiga.enabled = false; }
                Undo.CollapseUndoOperations(grupo);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();
                diagnostico = "APLICADO E SALVO. Backup: " + backup + ". Desativados " + removed +
                    " scripts concorrentes. Orelhas/focinho/patas agora sao do unico Mesh real. " +
                    "A animacao e a camera ainda precisam de testes no Play Mode; nenhuma garantia nao testada.";
                Debug.Log("[Scooby 56] " + diagnostico, olhos);
                EditorUtility.DisplayDialog("Scooby 56", diagnostico, "OK");
                Detectar();
            }
            catch (Exception e)
            {
                diagnostico = "FALHA na instalacao: " + e.Message + "\nBackup anterior: " + backup;
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Scooby 56", diagnostico, "OK");
            }
        }
    }
}
#endif
