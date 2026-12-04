#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun53;

namespace SausageRun53Editor
{
    /// <summary>
    /// A non-destructive, gated calibration for the imported +Z Scooby.
    /// Computes the BROW surface from the true skinned mesh, not from the
    /// front-most point of the skull (which previously put the eyes past the nose).
    /// Never changes player movement, rig, materials or original mesh assets.
    /// </summary>
    public sealed class SR53Instalador : EditorWindow
    {
        private Transform scooby;
        private Camera olhos;
        private SkinnedMeshRenderer modelo;
        private Transform head;
        private float fracaoFrontal = .52f;
        private float folgaExtra = .025f;
        private float nearClipAlvo = .025f;
        private Vector3 posicaoRaizPrevia, posicaoHeadPrevia;
        private Quaternion rotacaoRaizPrevia;
        private bool autorizar;
        private bool desativarCameraDuplicada = true;
        private bool previaOk;
        private Vector3 propostaLocal, narizLocal;
        private float distanciaMinima, raioLente;
        private string diagnostico = "Abra a cena do jogo, saia de Play Mode e clique DETECTAR.";
        private readonly List<string> componentesAntigos = new List<string>();
        private readonly List<float> intersecoes = new List<float>();

        [MenuItem("Sausage Run/53 - Camera externa - calibrar e proteger", false, 531)]
        public static void Abrir() { GetWindow<SR53Instalador>("Scooby 53 | Camera externa"); }
        [MenuItem("Tools/Scooby/53 - Camera externa - alternativa")]
        public static void AbrirAlternativo() { Abrir(); }
        [MenuItem("Assets/Sausage Run/53 - Diagnostico da camera")]
        public static void AbrirAssets() { Abrir(); }

        private void OnEnable() { SceneView.duringSceneGui += Marcadores; Detectar(); }
        private void OnDisable() { SceneView.duringSceneGui -= Marcadores; }

        private static Transform Procurar(string nome)
        {
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid()) return null;
            foreach (GameObject raiz in cena.GetRootGameObjects())
                foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                    if (t.name == nome) return t;
            return null;
        }

        private static bool LegadoQueModificaCamera(string nome)
        {
            switch (nome)
            {
                case "ScoobyCabecaLivre40":
                case "ScoobyEyeViewSettings":
                case "ScoobyCamera42Referencia":
                case "ScoobyCamera43PrimeiraPessoa":
                case "Scooby44OcultacaoInterna":
                case "Scooby45VisaoExterna":
                case "Scooby46ApenasFacesExternas":
                case "Scooby47SomenteMalhaOriginalNaCamera":
                case "Scooby49SeguirSuperficieOcular":
                case "SR51ProtecaoSuperficiesCamera":
                case "SR52CameraGuard":
                    return true;
                default: return false;
            }
        }

        private void Detectar()
        {
            previaOk = false;
            autorizar = false;
            scooby = Procurar("Scooby");
            Transform cameraT = Procurar("Scooby_Visao_Olhos");
            olhos = cameraT != null ? cameraT.GetComponent<Camera>() : null;
            modelo = null; head = null;
            componentesAntigos.Clear();
            if (scooby != null)
            {
                foreach (SkinnedMeshRenderer s in scooby.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (s.sharedMesh != null && (modelo == null || s.sharedMesh.vertexCount > modelo.sharedMesh.vertexCount))
                        modelo = s;
                if (modelo != null)
                    foreach (Transform b in modelo.bones)
                        if (b && (b.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                                  b.name.Equals("cabeca", StringComparison.OrdinalIgnoreCase) ||
                                  b.name.Equals("cabeça", StringComparison.OrdinalIgnoreCase) ||
                                  b.name.EndsWith("_head", StringComparison.OrdinalIgnoreCase)))
                        { head = b; break; }
                foreach (MonoBehaviour m in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                    if (m && (LegadoQueModificaCamera(m.GetType().Name) || m.GetType().Name == "ScoobyOlharVertical41"))
                        componentesAntigos.Add((m.enabled ? "ATIVO: " : "inativo: ") + m.GetType().Name + " | " + m.name);
            }
            diagnostico = "Scooby=" + (scooby ? "OK" : "AUSENTE") +
                          "  Camera=" + (olhos ? "OK" : "AUSENTE") +
                          "  Skinned Mesh=" + (modelo ? modelo.sharedMesh.name : "AUSENTE") +
                          "  Head=" + (head ? head.name : "AUSENTE") +
                          "\nEixo frontal confirmado pela captura: +Z local do Scooby. " +
                          "Nenhuma alteracao feita ate APLICAR.";
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("ETAPA 53 | SOMENTE SUPERFICIES EXTERNAS", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Corrige o calculo dos olhos que falhou em 52C. Usa +Z confirmado, " +
                "uma amostra da TESTA EXTERNA vista DE CIMA, o rig Head e o mesh completo. " +
                "No Play Mode um sistema isolado protege a lente de aproximacoes. " +
                "WASD, rotacao do mouse, fisica e cenario nao sao modificados.", MessageType.Info);
            if (GUILayout.Button("1. DETECTAR SCOOBY / OLHOS / HEAD / CONFLITOS", GUILayout.Height(31))) Detectar();
            Transform nr = (Transform)EditorGUILayout.ObjectField("Scooby (raiz)", scooby, typeof(Transform), true);
            Camera nc = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
            SkinnedMeshRenderer nm = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh ORIGINAL", modelo, typeof(SkinnedMeshRenderer), true);
            Transform nh = (Transform)EditorGUILayout.ObjectField("Head", head, typeof(Transform), true);
            if (nr != scooby || nc != olhos || nm != modelo || nh != head)
            { previaOk = false; autorizar = false; scooby = nr; olhos = nc; modelo = nm; head = nh; }
            EditorGUILayout.LabelField("Sentido do focinho: +Z LOCAL (confirmado)");
            float f = EditorGUILayout.Slider("Ponto na testa (tras/frente)", fracaoFrontal, .30f, .80f);
            float c = EditorGUILayout.Slider("Folga adicional da pele", folgaExtra, .012f, .075f);
            float nearNovo = EditorGUILayout.Slider("Near Clip (com guard geometrico)", nearClipAlvo, .012f, .05f);
            if (!Mathf.Approximately(f, fracaoFrontal) || !Mathf.Approximately(c, folgaExtra) ||
                !Mathf.Approximately(nearNovo, nearClipAlvo))
            { fracaoFrontal = f; folgaExtra = c; nearClipAlvo = nearNovo; previaOk = false; autorizar = false; }
            desativarCameraDuplicada = EditorGUILayout.ToggleLeft("Desativar CameraScooby/Main Camera duplicadas", desativarCameraDuplicada);
            using (new EditorGUI.DisabledScope(!scooby || !olhos || !modelo || !head || EditorApplication.isPlaying))
                if (GUILayout.Button("2. CALCULAR POSICAO EXTERNA E TESTAR MALHA", GUILayout.Height(38))) Calcular();
            if (previaOk)
            {
                EditorGUILayout.LabelField("Olhos (Scooby local): " + propostaLocal.ToString("F4"));
                EditorGUILayout.LabelField("Nariz (estimado): " + narizLocal.ToString("F4"));
                EditorGUILayout.LabelField("Distancia da malha: " + distanciaMinima.ToString("F4") +
                                           " | Raio da lente: " + raioLente.ToString("F4"));
                if (GUILayout.Button("ENQUADRAR OLHOS NO SCENE VIEW"))
                {
                    SceneView sv = SceneView.lastActiveSceneView;
                    if (sv != null) sv.LookAt(scooby.TransformPoint(propostaLocal), scooby.rotation, .25f);
                }
                autorizar = EditorGUILayout.ToggleLeft("CONFIRMO: esfera verde fora da testa e atras do focinho", autorizar);
            }
            using (new EditorGUI.DisabledScope(!previaOk || !autorizar || EditorApplication.isPlaying))
                if (GUILayout.Button("3. BACKUP E APLICAR ETAPA 53", GUILayout.Height(45))) Aplicar();
            EditorGUILayout.HelpBox(diagnostico, previaOk ? MessageType.Info : MessageType.Warning);
            if (componentesAntigos.Count > 0)
            {
                EditorGUILayout.LabelField("Componentes de camera identificados:");
                foreach (string nome in componentesAntigos) EditorGUILayout.LabelField("   " + nome, EditorStyles.miniLabel);
            }
            EditorGUILayout.HelpBox("Esta ferramenta nao fecha meshes abertos nem conserta UV, normals, " +
                "materiais com Cull Off ou animacoes defeituosas. Em situacoes inseguras, o guard bloqueia a imagem " +
                "em vez de renderizar por dentro. Compilacao e validacao no Unity sao obrigatorias.", MessageType.None);
        }

        private void Marcadores(SceneView sv)
        {
            if (!previaOk || !scooby) return;
            Vector3 eye = scooby.TransformPoint(propostaLocal);
            Vector3 nose = scooby.TransformPoint(narizLocal);
            Handles.color = Color.green;
            Handles.SphereHandleCap(0, eye, Quaternion.identity, HandleUtility.GetHandleSize(eye) * .13f, EventType.Repaint);
            Handles.DrawLine(eye, eye + scooby.forward * .25f);
            Handles.Label(eye + Vector3.up * .035f, "53: LENTE ACIMA DA TESTA");
            Handles.color = Color.yellow;
            Handles.SphereHandleCap(0, nose, Quaternion.identity, HandleUtility.GetHandleSize(nose) * .08f, EventType.Repaint);
            Handles.Label(nose, "53: FOCINHO ORIGINAL (ESTIMADO)");
        }

        private static bool RayTri(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0;
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-8f) return false;
            float inv = 1f / det;
            Vector3 s = o - a;
            float u = Vector3.Dot(s, h) * inv;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, q) * inv;
            if (v < 0f || u + v > 1f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > .00001f;
        }

        private static bool PesoDaCabeca(BoneWeight w, int idx)
        {
            return (w.boneIndex0 == idx && w.weight0 > .12f) ||
                   (w.boneIndex1 == idx && w.weight1 > .12f) ||
                   (w.boneIndex2 == idx && w.weight2 > .12f) ||
                   (w.boneIndex3 == idx && w.weight3 > .12f);
        }

        private static Vector3 PontoTri(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
            if (Vector3.Cross(ab, ac).sqrMagnitude < 1e-12f) return a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0 && d2 <= 0) return a;
            Vector3 bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0 && d4 <= d3) return b;
            float vc = d1 * d4 - d3 * d2;
            if (vc <= 0 && d1 >= 0 && d3 <= 0) return a + (d1 / (d1 - d3)) * ab;
            Vector3 cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0 && d5 <= d6) return c;
            float vb = d5 * d2 - d1 * d6;
            if (vb <= 0 && d2 >= 0 && d6 <= 0) return a + (d2 / (d2 - d6)) * ac;
            float va = d3 * d6 - d5 * d4;
            if (va <= 0 && (d4 - d3) >= 0 && (d5 - d6) >= 0)
                return b + ((d4 - d3) / ((d4 - d3) + (d5 - d6))) * (c - b);
            float inv = 1f / (va + vb + vc);
            return a + vb * inv * ab + vc * inv * ac;
        }

        private void Calcular()
        {
            previaOk = false; autorizar = false;
            if (!modelo || !modelo.sharedMesh || !head || !scooby || !olhos) return;
            Mesh baked = new Mesh { name = "SR53_Preview_TEMP" };
            try
            {
                if (!modelo.sharedMesh.isReadable)
                    throw new Exception("Habilite Read/Write no FBX do Scooby. A previa necessita dos pesos do Head.");
                int idxHead = Array.IndexOf(modelo.bones, head);
                if (idxHead < 0) throw new Exception("O osso Head nao esta no array de bones da malha. Nao aplicarei valores inventados.");
                modelo.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                int[] triangulos = baked.triangles;
                BoneWeight[] pesos = modelo.sharedMesh.boneWeights;
                if (vertices.Length < 50 || pesos.Length != vertices.Length)
                    throw new Exception("A malha nao corresponde aos pesos do rig (topologia inconsistente).");
                // BakeMesh(true) returns vertices with transform scale compensated;
                // TransformPoint applies renderer scale ONCE, avoiding old 43m error.
                Vector3[] local = new Vector3[vertices.Length];
                List<Vector3> pontosCabeca = new List<Vector3>();
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 mundo = modelo.transform.TransformPoint(vertices[i]);
                    local[i] = scooby.InverseTransformPoint(mundo);
                    if (PesoDaCabeca(pesos[i], idxHead)) pontosCabeca.Add(local[i]);
                }
                if (pontosCabeca.Count < 80) throw new Exception("Poucos vertices vinculados ao osso Head. Necessario revisar rig.");
                Bounds b = new Bounds(pontosCabeca[0], Vector3.zero);
                foreach (Vector3 p in pontosCabeca) b.Encapsulate(p);
                Vector3 headLocal = scooby.InverseTransformPoint(head.position);
                float x = Mathf.Clamp(headLocal.x, b.min.x + b.size.x * .15f, b.max.x - b.size.x * .15f);
                float yMax = b.max.y;
                float zMin = b.min.z, zMax = b.max.z;
                float profundidade = Mathf.Max(.03f, zMax - zMin);
                float tan = Mathf.Tan(olhos.fieldOfView * Mathf.Deg2Rad * .5f);
                raioLente = Mathf.Max(.015f, nearClipAlvo *
                    Mathf.Sqrt(1 + tan * tan * (1 + olhos.aspect * olhos.aspect)) + folgaExtra);
                // Nose estimates are intentionally independent of the camera ray.
                // For a +Z dog, the nose is among head-weighted frontal vertices,
                // roughly in the lower/middle face, not the ears/head crest.
                float maiorNariz = float.NegativeInfinity;
                narizLocal = new Vector3(x, b.center.y, b.max.z);
                foreach (Vector3 p in pontosCabeca)
                {
                    float fy = (p.y - b.min.y) / Mathf.Max(.0001f, b.size.y);
                    if (fy < .24f || fy > .76f) continue;
                    if (Mathf.Abs(p.x - x) > b.size.x * .33f) continue;
                    if (p.z > maiorNariz) { maiorNariz = p.z; narizLocal = p; }
                }
                if (float.IsNegativeInfinity(maiorNariz))
                    throw new Exception("Nao identifiquei a ponta do focinho dentro da regiao frontal da malha.");
                float[] desvios = { 0f, -.075f, .075f, -.15f, .15f, -.24f, .24f };
                float melhor = float.PositiveInfinity;
                Vector3 pontoEscolhido = Vector3.zero;
                float distEscolhida = 0f;
                float alturaAcima = Mathf.Max(.3f, b.size.y + .15f);
                // Search top surface FROM ABOVE rather than hitting the front
                // of the nose and pushing the camera beyond the muzzle.
                foreach (float df in desvios)
                {
                    float f = Mathf.Clamp01(fracaoFrontal + df);
                    float z = Mathf.Lerp(zMin, zMax, f);
                    Vector3 origem = new Vector3(x, yMax + alturaAcima, z);
                    float tTop = float.PositiveInfinity;
                    Vector3 superficie = Vector3.zero;
                    for (int i = 0; i + 2 < triangulos.Length; i += 3)
                    {
                        int ia = triangulos[i], ib = triangulos[i + 1], ic = triangulos[i + 2];
                        if (!PesoDaCabeca(pesos[ia], idxHead) && !PesoDaCabeca(pesos[ib], idxHead) &&
                            !PesoDaCabeca(pesos[ic], idxHead)) continue;
                        float t;
                        if (RayTri(origem, Vector3.down, local[ia], local[ib], local[ic], out t) && t < tTop)
                        { tTop = t; superficie = origem + Vector3.down * t; }
                    }
                    if (float.IsInfinity(tTop)) continue;
                    Vector3 candidato = superficie + Vector3.up * (raioLente + folgaExtra);
                    if (candidato.z + raioLente * 1.25f >= maiorNariz) continue;
                    float menorDistancia2 = float.PositiveInfinity;
                    for (int i = 0; i + 2 < triangulos.Length; i += 3)
                    {
                        Vector3 prox = PontoTri(candidato, local[triangulos[i]], local[triangulos[i + 1]], local[triangulos[i + 2]]);
                        menorDistancia2 = Mathf.Min(menorDistancia2, (candidato - prox).sqrMagnitude);
                    }
                    float dist = Mathf.Sqrt(menorDistancia2);
                    if (dist < raioLente * .97f) continue;
                    // Prefer the first viable eye point near the selected brow.
                    float pontuacao = Mathf.Abs(df) * 2f + Mathf.Abs(candidato.z - headLocal.z) * .15f;
                    if (pontuacao < melhor)
                    { melhor = pontuacao; pontoEscolhido = candidato; distEscolhida = dist; }
                }
                if (float.IsInfinity(melhor))
                    throw new Exception("Nenhuma posicao segura sobre a TESTA foi encontrada. " +
                                        "Nao forcarei a camera dentro da malha. Ajuste o ponto na testa ou revise o rig.");
                if (Vector3.Distance(pontoEscolhido, headLocal) > Mathf.Max(.4f, b.size.magnitude * 1.3f))
                    throw new Exception("Ponto calculado muito distante do osso Head. Possivel escala incorreta.");
                Vector3 fwd = Vector3.ProjectOnPlane(olhos.transform.forward, scooby.up);
                if (fwd.sqrMagnitude > .0001f && Vector3.Dot(fwd.normalized, scooby.forward) < .60f)
                    throw new Exception("Camera atual nao aponta para +Z do Scooby. Centralize a orientacao sem alterar WASD.");
                propostaLocal = pontoEscolhido;
                posicaoRaizPrevia = scooby.position;
                posicaoHeadPrevia = head.position;
                rotacaoRaizPrevia = scooby.rotation;
                distanciaMinima = distEscolhida;
                previaOk = true;
                diagnostico = "PREVIA VALIDA NA POSE DO EDITOR. " + pontosCabeca.Count +
                    " vertices pertencentes a Head. Distancia minima ao mesh: " + distEscolhida.ToString("F4") +
                    ". Nariz a frente da lente: " + (maiorNariz - propostaLocal.z).ToString("F4") +
                    ". Confira os marcadores antes de aplicar. Nao valida animacoes automaticamente.";
                SceneView.RepaintAll();
            }
            catch (Exception ex)
            {
                diagnostico = "INSTALACAO BLOQUEADA: " + ex.Message;
                Debug.LogWarning("[SR53] " + diagnostico);
            }
            finally { DestroyImmediate(baked); Repaint(); }
        }

        private static void RestaurarRenderizacaoAnterior(MonoBehaviour m)
        {
            if (m == null || m.GetType().Name != "Scooby45VisaoExterna") return;
            SerializedObject so = new SerializedObject(m);
            SerializedProperty objs = so.FindProperty("objetosOriginais");
            SerializedProperty layers = so.FindProperty("camadasOriginais");
            if (objs != null && layers != null && objs.isArray && layers.isArray)
                for (int i = 0; i < Mathf.Min(objs.arraySize, layers.arraySize); i++)
                {
                    GameObject go = objs.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                    if (!go) continue;
                    Undo.RecordObject(go, "Restaurar camada original (45)");
                    go.layer = layers.GetArrayElementAtIndex(i).intValue;
                }
            SerializedProperty cameras = so.FindProperty("camerasAnteriores");
            SerializedProperty masks = so.FindProperty("mascarasAnteriores");
            if (cameras != null && masks != null && cameras.isArray && masks.isArray)
                for (int i = 0; i < Mathf.Min(cameras.arraySize, masks.arraySize); i++)
                {
                    Camera c = cameras.GetArrayElementAtIndex(i).objectReferenceValue as Camera;
                    if (!c) continue;
                    Undo.RecordObject(c, "Restaurar mascara anterior da camera 45");
                    c.cullingMask = masks.GetArrayElementAtIndex(i).intValue;
                }
        }

        private void Aplicar()
        {
            if (!previaOk || !autorizar || EditorApplication.isPlaying || !scooby || !olhos || !head || !modelo) return;
            if ((scooby.position - posicaoRaizPrevia).sqrMagnitude > .000001f ||
                (head.position - posicaoHeadPrevia).sqrMagnitude > .000001f ||
                Quaternion.Angle(scooby.rotation, rotacaoRaizPrevia) > .1f)
            {
                previaOk = false; autorizar = false;
                EditorUtility.DisplayDialog("Scooby 53", "A pose/posicao do Scooby mudou desde a previa. Calcule novamente antes de instalar.", "OK");
                return;
            }
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid() || String.IsNullOrEmpty(cena.path))
            { EditorUtility.DisplayDialog("Scooby 53", "Salve a cena antes de aplicar.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("Scooby 53 - INSTALAR",
                "Fazer BACKUP e aplicar calibracao ocular externa, desativando scripts antigos da camera?\n" +
                "O modelo, colisores, WASD, fisica, animações e o cenario nao serao modificados.\n\n" +
                "Ponto: " + propostaLocal.ToString("F4"), "FAZER BACKUP E APLICAR", "Cancelar")) return;
            try
            {
                string pasta = "Assets/SausageRun53/Backups";
                Directory.CreateDirectory(pasta);
                string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes53.unity");
                File.Copy(cena.path, backup);
                AssetDatabase.ImportAsset(backup);
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("SR53 - Camera externa protegida");
                int desligados = 0;
                foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!b || !LegadoQueModificaCamera(b.GetType().Name)) continue;
                    RestaurarRenderizacaoAnterior(b);
                    if (b.GetType().Name == "Scooby47SomenteMalhaOriginalNaCamera")
                    {
                        SerializedProperty prop = new SerializedObject(b).FindProperty("malhaCompleta");
                        Mesh original = prop != null ? prop.objectReferenceValue as Mesh : null;
                        if (original && modelo.sharedMesh != original)
                        { Undo.RecordObject(modelo, "Restaurar a malha INTEIRA da etapa 47"); modelo.sharedMesh = original; }
                    }
                    if (b.enabled)
                    { Undo.RecordObject(b, "Desativar camera/recorte antigo"); b.enabled = false; desligados++; }
                }
                Transform artificial = Procurar("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
                if (artificial && artificial != scooby) Undo.DestroyObjectImmediate(artificial.gameObject);
                Undo.RecordObject(modelo, "Restaurar renderizacao integral Scooby");
                modelo.enabled = true;
                modelo.forceRenderingOff = false;
                Undo.RecordObject(olhos, "Restaurar camada original no campo de visao");
                olhos.enabled = true;
                olhos.nearClipPlane = nearClipAlvo;
                olhos.cullingMask |= (1 << modelo.gameObject.layer);
                Transform anc = head.Find("SR53_AncoragemExternaOlhos");
                if (!anc)
                {
                    GameObject go = new GameObject("SR53_AncoragemExternaOlhos");
                    Undo.RegisterCreatedObjectUndo(go, "Criar ancora VAZIA dos olhos");
                    Undo.SetTransformParent(go.transform, head, "Ancorar ao Head animado");
                    anc = go.transform;
                }
                Undo.RecordObject(anc, "Calibrar ponto do olho externo");
                anc.position = scooby.TransformPoint(propostaLocal);
                anc.rotation = scooby.rotation;
                anc.localScale = Vector3.one;
                // Root parent retains existing local pitch semantics (stage 41).
                Undo.SetTransformParent(olhos.transform, scooby, "Preservar controles de pitch");
                Undo.RecordObject(olhos.transform, "Posicao da camera dentro da sala");
                olhos.transform.position = anc.position;
                // Rotation unchanged to preserve WASD and mouse.
                SR53CameraExteriorGuard guard = olhos.GetComponent<SR53CameraExteriorGuard>();
                if (!guard) guard = Undo.AddComponent<SR53CameraExteriorGuard>(olhos.gameObject);
                Undo.RecordObject(guard, "Configurar protecao SR53");
                guard.raizScooby = scooby;
                guard.ancoraOlhos = anc;
                guard.malhaScooby = modelo;
                guard.protegerCenario = true;
                guard.protegerScooby = true;
                guard.ocultarVisaoInsegura = true;
                guard.mostrarDiagnostico = true; // QA: can be switched off after tests.
                guard.detectarCameraEspecial = false; // Explicit chest opt-in avoids bypassing security.
                guard.enabled = true;
                if (desativarCameraDuplicada)
                {
                    foreach (Camera c in FindObjectsByType<Camera>(FindObjectsSortMode.None))
                    {
                        if (c == olhos || !c.enabled || (c.name != "CameraScooby" && c.name != "Main Camera")) continue;
                        Undo.RecordObject(c, "Desativar Camera duplicada");
                        c.enabled = false;
                    }
                }
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(cena);
                EditorSceneManager.SaveScene(cena);
                AssetDatabase.SaveAssets();
                diagnostico = "ETAPA 53 APLICADA NA CENA. Backup: " + backup +
                    ". Scripts antigos desativados: " + desligados +
                    ". Teste em Play Mode: frente, baixo, cima, paredes, moveis, baus e movimento. " +
                    "Ainda nao significa que os testes passaram.";
                Debug.Log("[SR53] " + diagnostico, olhos);
                EditorUtility.DisplayDialog("Scooby 53", diagnostico, "OK");
                previaOk = false;
            }
            catch (Exception ex)
            {
                diagnostico = "FALHA NA INSTALACAO: " + ex.Message + ". Restaure o backup se necessario.";
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Scooby 53", diagnostico, "OK");
            }
        }
    }
}
#endif
