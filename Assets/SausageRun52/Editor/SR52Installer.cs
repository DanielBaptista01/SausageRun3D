#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun52;

namespace SausageRun52Editor
{
    /// <summary>
    /// Independent Editor assembly: accessible from Sausage Run, Tools and Assets.
    /// Requires evidence from the actual rig and scene; refuses blind camera offsets.
    /// </summary>
    public sealed class SR52Installer : EditorWindow
    {
        private enum Frontal { AutoDaCamera, XPositivo, XNegativo, ZPositivo, ZNegativo }
        private Transform raiz;
        private Camera olhos;
        private SkinnedMeshRenderer modelo;
        private Transform head;
        private Frontal frente = Frontal.AutoDaCamera;
        private float proporcaoOlhos = .74f;
        private float margemTesta = .025f;
        private bool coberturaParcialAutorizada;
        private bool instalarValidado;
        private bool desligarDuplicadas = true;
        private Vector3 proposta, nariz, direcao;
        private int totalRenderers, semMesh, naoLegiveis;
        private string diagnostico = "Execute DETECTAR para analisar a cena real. Nada sera alterado ate APLICAR.";
        private readonly List<string> conflitos = new List<string>();
        private const string BackupDir = "Assets/SausageRun52/Backups";

        [MenuItem("Sausage Run/52 - Protecao integrada da camera externa", false, 52)]
        public static void Menu() { GetWindow<SR52Installer>("Sausage Run 52"); }
        [MenuItem("Tools/Scooby/52 - Protecao de superficies (alternativo)")]
        public static void MenuTools() { Menu(); }
        [MenuItem("Assets/Sausage Run/52 - Diagnostico de camera")]
        public static void MenuAssets() { Menu(); }

        private void OnEnable() { SceneView.duringSceneGui += DesenharPrevia; }
        private void OnDisable() { SceneView.duringSceneGui -= DesenharPrevia; }

        private static Transform Localizar(string nome)
        {
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid()) return null;
            foreach (GameObject go in cena.GetRootGameObjects())
                foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                    if (t.name == nome) return t;
            return null;
        }

        private static bool Legado(string nome)
        {
            return nome == "ScoobyCabecaLivre40" || nome == "ScoobyEyeViewSettings" ||
                   nome == "ScoobyCamera42Referencia" || nome == "ScoobyCamera43PrimeiraPessoa" ||
                   nome == "Scooby44OcultacaoInterna" || nome == "Scooby45VisaoExterna" ||
                   nome == "Scooby46ApenasFacesExternas" || nome == "Scooby47SomenteMalhaOriginalNaCamera" ||
                   nome == "Scooby49SeguirSuperficieOcular" || nome == "SR51ProtecaoSuperficiesCamera";
        }

        private void Detectar()
        {
            instalarValidado = false;
            raiz = Localizar("Scooby");
            Transform cam = Localizar("Scooby_Visao_Olhos");
            olhos = cam ? cam.GetComponent<Camera>() : null;
            modelo = null;
            head = null;
            conflitos.Clear();
            if (raiz != null)
            {
                foreach (SkinnedMeshRenderer r in raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.sharedMesh != null && (modelo == null || r.sharedMesh.vertexCount > modelo.sharedMesh.vertexCount)) modelo = r;
                if (modelo != null)
                    foreach (Transform b in modelo.bones)
                        if (b != null && (b.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                            b.name.Equals("cabeca", StringComparison.OrdinalIgnoreCase) ||
                            b.name.Equals("cabeça", StringComparison.OrdinalIgnoreCase) ||
                            b.name.EndsWith("_head", StringComparison.OrdinalIgnoreCase)))
                        { head = b; break; }
                foreach (MonoBehaviour m in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                    if (m != null && (Legado(m.GetType().Name) || m.GetType().Name == "ScoobyOlharVertical41"))
                        conflitos.Add((m.enabled ? "ATIVO " : "inativo ") + m.GetType().Name + " em " + m.name);
            }
            AuditoriaDeCobertura();
            diagnostico = "Scooby=" + (raiz ? "OK" : "AUSENTE") + " | Camera=" + (olhos ? "OK" : "AUSENTE") +
                         " | Mesh=" + (modelo ? modelo.name : "AUSENTE") + " | Head=" + (head ? head.name : "AUSENTE") +
                         "\nMeshRenderers=" + totalRenderers + " | sem MeshFilter=" + semMesh +
                         " | meshes nao legiveis=" + naoLegiveis +
                         "\nAtencao: todos os objetos precisam ter geometria valida e Read/Write habilitado para cobertura estrita.";
            Repaint();
        }

        private void AuditoriaDeCobertura()
        {
            totalRenderers = semMesh = naoLegiveis = 0;
            foreach (MeshRenderer r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (raiz != null && r.transform.IsChildOf(raiz)) continue;
                if (raiz != null && Vector3.Distance(r.bounds.ClosestPoint(raiz.position), raiz.position) > 20f) continue;
                totalRenderers++;
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (f == null || f.sharedMesh == null) semMesh++;
                else if (!f.sharedMesh.isReadable) naoLegiveis++;
            }
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("ETAPA 52 — PROTECAO EXTERNA INTEGRADA", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Protege a lente contra paredes, moveis, modelos e o Scooby animado usando uma " +
                "PhysicsScene PRIVADA, sem mudar a fisica do jogo. Desativa as cameras conflitantes 40-51; " +
                "preserva o controle vertical 41 e WASD. A instalacao exige PREVIA ocular segura e faz backup.", MessageType.Info);
            if (GUILayout.Button("1. DETECTAR SCOOBY, CAMERA, MESH E SCRIPTS", GUILayout.Height(30))) Detectar();
            raiz = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", raiz, typeof(Transform), true);
            olhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
            modelo = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh", modelo, typeof(SkinnedMeshRenderer), true);
            head = (Transform)EditorGUILayout.ObjectField("Osso Head", head, typeof(Transform), true);
            Frontal novo = (Frontal)EditorGUILayout.EnumPopup("Sentido frontal NO SCOOBY", frente);
            if (frente != novo) { frente = novo; instalarValidado = false; }
            float nivel = EditorGUILayout.Slider("Altura dos olhos na cabeca", proporcaoOlhos, .60f, .88f);
            if (!Mathf.Approximately(nivel, proporcaoOlhos)) { proporcaoOlhos = nivel; instalarValidado = false; }
            float novaMargem = EditorGUILayout.Slider("Distancia externa da pele", margemTesta, .015f, .080f);
            if (!Mathf.Approximately(novaMargem, margemTesta)) { margemTesta = novaMargem; instalarValidado = false; }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Cobertura dos modelos do mapa", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Renderers analisados: " + totalRenderers);
            EditorGUILayout.LabelField("Sem mesh de protecao: " + semMesh + " | Mesh nao legivel: " + naoLegiveis);
            coberturaParcialAutorizada = EditorGUILayout.ToggleLeft("ACEITO instalar sem cobertura completa dos modelos listados", coberturaParcialAutorizada);
            desligarDuplicadas = EditorGUILayout.ToggleLeft("Desativar componentes Camera duplicados (CameraScooby/Main Camera)", desligarDuplicadas);
            using (new EditorGUI.DisabledScope(raiz == null || olhos == null || modelo == null || head == null || EditorApplication.isPlaying))
                if (GUILayout.Button("2. CALCULAR OLHOS REAIS E MOSTRAR PREVIA", GUILayout.Height(36))) CalcularOlhos();
            if (instalarValidado)
            {
                EditorGUILayout.LabelField("Posicao local estimada: " + proposta.ToString("F4"));
                EditorGUILayout.LabelField("Ponta real do nariz: " + nariz.ToString("F4"));
                if (GUILayout.Button("ENQUADRAR PREVIA NA SCENE VIEW"))
                {
                    SceneView sv = SceneView.lastActiveSceneView;
                    if (sv != null) sv.LookAt(raiz.TransformPoint(proposta), Quaternion.LookRotation(raiz.TransformDirection(direcao), raiz.up), .35f);
                }
            }
            bool cobertura = semMesh == 0 && naoLegiveis == 0;
            using (new EditorGUI.DisabledScope(!instalarValidado || EditorApplication.isPlaying || (!cobertura && !coberturaParcialAutorizada)))
                if (GUILayout.Button("3. BACKUP E APLICAR ETAPA 52", GUILayout.Height(44))) Aplicar();
            EditorGUILayout.HelpBox(diagnostico, instalarValidado ? MessageType.Info : MessageType.Warning);
            if (conflitos.Count > 0)
            {
                EditorGUILayout.LabelField("Componentes encontrados:", EditorStyles.boldLabel);
                foreach (string c in conflitos) EditorGUILayout.LabelField(" • " + c, EditorStyles.miniLabel);
            }
            EditorGUILayout.HelpBox("A ferramenta nao corrige meshes abertos, materiais com Cull Off ou modelos invertidos: " +
                "eles exigem reparo dos assets. Sem Play Mode no projeto original, nenhum teste final foi aprovado.", MessageType.None);
        }

        private static bool RayTri(Vector3 orig, Vector3 dir, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0;
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-8f) return false;
            float inv = 1f / det;
            Vector3 q = orig - a;
            float u = Vector3.Dot(q, p) * inv;
            if (u < 0 || u > 1) return false;
            Vector3 r = Vector3.Cross(q, e1);
            float v = Vector3.Dot(dir, r) * inv;
            if (v < 0 || u + v > 1) return false;
            float d = Vector3.Dot(e2, r) * inv;
            if (d <= 0) return false;
            t = d;
            return true;
        }

        private static bool InfluenciaDoOsso(BoneWeight b, int indice)
        {
            return (b.boneIndex0 == indice && b.weight0 >= .24f) ||
                   (b.boneIndex1 == indice && b.weight1 >= .24f) ||
                   (b.boneIndex2 == indice && b.weight2 >= .24f) ||
                   (b.boneIndex3 == indice && b.weight3 >= .24f);
        }

        private Vector3 FrenteCalculada()
        {
            switch (frente)
            {
                case Frontal.XPositivo: return Vector3.right;
                case Frontal.XNegativo: return Vector3.left;
                case Frontal.ZPositivo: return Vector3.forward;
                case Frontal.ZNegativo: return Vector3.back;
                default:
                    Vector3 dir = Vector3.ProjectOnPlane(olhos.transform.forward, raiz.up);
                    if (dir.sqrMagnitude < .05f) throw new Exception("Centralize a vista antes da calibracao, pois a camera esta mirando quase verticalmente.");
                    dir = raiz.InverseTransformDirection(dir.normalized);
                    return Mathf.Abs(dir.x) > Mathf.Abs(dir.z) ? (dir.x > 0 ? Vector3.right : Vector3.left) :
                        (dir.z > 0 ? Vector3.forward : Vector3.back);
            }
        }

        private void CalcularOlhos()
        {
            instalarValidado = false;
            Mesh baked = new Mesh();
            try
            {
                if (modelo.sharedMesh == null || !modelo.sharedMesh.isReadable)
                    throw new Exception("Habilite Read/Write no FBX original do Scooby e clique Apply.");
                modelo.BakeMesh(baked, true); // Unity 6.6: vertices sem escala duplicada
                Vector3[] v = baked.vertices;
                BoneWeight[] pesos = modelo.sharedMesh.boneWeights;
                int idxHead = Array.IndexOf(modelo.bones, head);
                if (idxHead < 0 || v.Length != pesos.Length) throw new Exception("A malha nao possui pesos do osso Head correspondentes aos vertices.");
                Vector3[] locais = new Vector3[v.Length];
                bool[] ehHead = new bool[v.Length];
                List<Vector3> face = new List<Vector3>();
                Bounds global = new Bounds();
                for (int i = 0; i < v.Length; i++)
                {
                    locais[i] = raiz.InverseTransformPoint(modelo.transform.TransformPoint(v[i]));
                    if (i == 0) global = new Bounds(locais[i], Vector3.zero); else global.Encapsulate(locais[i]);
                    ehHead[i] = InfluenciaDoOsso(pesos[i], idxHead);
                    if (ehHead[i]) face.Add(locais[i]);
                }
                if (face.Count < 35) throw new Exception("Poucos vertices da cabeca vinculados a Head: " + face.Count);
                // Validacao de escala: o volume real do SkinnedMeshRenderer
                // deve ser compativel com a malha do BakeMesh(true) em WORLD SPACE.
                float diagonalReal = modelo.bounds.size.magnitude;
                float diagonalBake = Vector3.Distance(raiz.TransformPoint(global.min), raiz.TransformPoint(global.max));
                if (diagonalReal > .0001f && (diagonalBake > diagonalReal * 2.5f || diagonalBake < diagonalReal / 2.5f))
                    throw new Exception("ESCALA INCONSISTENTE: Bake=" + diagonalBake.ToString("F3") +
                        " e Renderer=" + diagonalReal.ToString("F3") +
                        ". Verifique o Scale do Scooby e o FBX antes de instalar.");
                Bounds b = new Bounds(face[0], Vector3.zero);
                foreach (Vector3 p in face) b.Encapsulate(p);
                direcao = FrenteCalculada();
                Vector3 centro = raiz.InverseTransformPoint(head.position);
                centro.y = Mathf.Lerp(b.min.y, b.max.y, proporcaoOlhos);
                float maxF = float.NegativeInfinity;
                foreach (Vector3 p in face) maxF = Mathf.Max(maxF, Vector3.Dot(p, direcao));
                float origF = maxF + Mathf.Max(.5f, global.size.magnitude);
                Vector3 origem = centro + direcao * (origF - Vector3.Dot(centro, direcao));
                Vector3 raio = -direcao;
                float menor = float.PositiveInfinity;
                Vector3 hit = Vector3.zero;
                for (int sub = 0; sub < baked.subMeshCount; sub++)
                {
                    int[] tris = baked.GetTriangles(sub);
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        int a = tris[i], bb = tris[i + 1], c = tris[i + 2];
                        if (!ehHead[a] || !ehHead[bb] || !ehHead[c]) continue;
                        if (RayTri(origem, raio, locais[a], locais[bb], locais[c], out float dist) && dist < menor)
                        { menor = dist; hit = origem + raio * dist; }
                    }
                }
                if (float.IsInfinity(menor)) throw new Exception("Nao foi possivel encontrar superficie frontal dos olhos. Ajuste altura/direcao.");
                // Nose must be ahead of lens, but the eye must remain outside skin.
                float narizFrente = float.NegativeInfinity;
                foreach (Vector3 p in face)
                {
                    float y = (p.y - b.min.y) / Mathf.Max(.001f, b.size.y);
                    float pro = Vector3.Dot(p, direcao);
                    if (y >= .2f && y <= .73f && pro > narizFrente) { narizFrente = pro; nariz = p; }
                }
                // The lens must sit OUTSIDE its entire near-plane safety sphere,
                // not merely a few millimeters past the face surface.
                float tang = Mathf.Tan(olhos.fieldOfView * Mathf.Deg2Rad * 0.5f);
                float rFrustum = Mathf.Max(.03f, olhos.nearClipPlane *
                    Mathf.Sqrt(1f + tang * tang * (1f + olhos.aspect * olhos.aspect)) + .015f);
                float afastamentoSeguro = Mathf.Max(margemTesta, rFrustum + .012f);
                proposta = hit + direcao * afastamentoSeguro;
                if (narizFrente - Vector3.Dot(proposta, direcao) < .012f)
                    throw new Exception("Camera foi calculada a frente ou muito perto da ponta do nariz; a calibracao foi bloqueada.");
                // Bloqueio de posicoes absurdas como a antiga (0, 43, 39),
                // causada por BakeMesh(false) + TransformPoint com escala 100x.
                float olhoAoHead = Vector3.Distance(raiz.TransformPoint(proposta), head.position);
                float limiteAnatomico = Mathf.Max(.35f, diagonalReal * .70f);
                if (olhoAoHead > limiteAnatomico)
                    throw new Exception("CAMERA MUITO LONGE DA CABECA: " + olhoAoHead.ToString("F3") +
                        " m; limite " + limiteAnatomico.ToString("F3") +
                        " m. Instalacao BLOQUEADA para evitar camera fora do mapa.");
                Vector3 frenteCamera = Vector3.ProjectOnPlane(olhos.transform.forward, raiz.up);
                if (frenteCamera.sqrMagnitude < .05f ||
                    Vector3.Dot(frenteCamera.normalized, raiz.TransformDirection(direcao)) < .65f)
                    throw new Exception("Eixo frontal e camera discordam. Confira a orientacao da malha; nao altere WASD.");
                instalarValidado = true;
                diagnostico = "PREVIA: " + face.Count + " vertices do osso Head; lente afastada " +
                              afastamentoSeguro.ToString("F3") + " unidades da superficie frontal. " +
                              "Verifique no Scene View que o marcador verde esta diante do rosto e atras do nariz. " +
                              "A previa so foi calculada para a pose atual; ainda nao valida animacoes.";
                SceneView.RepaintAll();
            }
            catch (Exception ex)
            { diagnostico = "INSTALACAO BLOQUEADA: " + ex.Message; Debug.LogWarning("[SR52] " + diagnostico); }
            finally { DestroyImmediate(baked); Repaint(); }
        }

        private void DesenharPrevia(SceneView sv)
        {
            if (!instalarValidado || raiz == null) return;
            Vector3 p = raiz.TransformPoint(proposta);
            Handles.color = Color.green;
            Handles.SphereHandleCap(0, p, Quaternion.identity, HandleUtility.GetHandleSize(p) * .12f, EventType.Repaint);
            Handles.Label(p + Vector3.up * .04f, "52 — LENTE EXTERIOR");
            Handles.color = Color.yellow;
            Vector3 n = raiz.TransformPoint(nariz);
            Handles.SphereHandleCap(0, n, Quaternion.identity, HandleUtility.GetHandleSize(n) * .085f, EventType.Repaint);
            Handles.Label(n, "Nariz real");
            Handles.DrawDottedLine(p, n, 5f);
        }

        private void Aplicar()
        {
            if (!instalarValidado || raiz == null || olhos == null || head == null || modelo == null || EditorApplication.isPlaying) return;
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid() || string.IsNullOrEmpty(cena.path)) { EditorUtility.DisplayDialog("Etapa 52", "Salve sua cena primeiro.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("Etapa 52 — CONFIRMACAO",
                "O instalador fara backup e alterara somente a configuracao visual de camera.\n" +
                "Desativara scripts conflitantes 40-51, mas PRESERVARA ScoobyOlharVertical41, WASD e fisica.\n" +
                "A malha ORIGINAL nao sera recortada.\n\nContinuar?", "BACKUP + INSTALAR", "Cancelar")) return;
            try
            {
                Directory.CreateDirectory(BackupDir);
                string backup = AssetDatabase.GenerateUniqueAssetPath(BackupDir + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes52.unity");
                File.Copy(cena.path, backup);
                AssetDatabase.ImportAsset(backup);
                Undo.IncrementCurrentGroup();
                int grupo = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("SR52 restaurar malha e proteger camera externa");
                int desativados = 0;
                foreach (MonoBehaviour m in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (m == null || !Legado(m.GetType().Name)) continue;
                    if (m.GetType().Name == "Scooby47SomenteMalhaOriginalNaCamera")
                    {
                        SerializedProperty campo = new SerializedObject(m).FindProperty("malhaCompleta");
                        Mesh inteira = campo != null ? campo.objectReferenceValue as Mesh : null;
                        if (inteira != null && modelo.sharedMesh != inteira)
                        { Undo.RecordObject(modelo, "Restaurar a malha completa"); modelo.sharedMesh = inteira; }
                    }
                    if (m.enabled) { Undo.RecordObject(m, "Desligar conflito visual"); m.enabled = false; desativados++; }
                }
                Transform fake = Localizar("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
                if (fake != null && fake != raiz) Undo.DestroyObjectImmediate(fake.gameObject);
                Undo.RecordObject(modelo, "Renderizar mesh Scooby original");
                modelo.enabled = true;
                modelo.forceRenderingOff = false;

                Transform anchor = head.Find("SR52_OlhosExternos");
                if (anchor == null)
                {
                    GameObject vazio = new GameObject("SR52_OlhosExternos");
                    Undo.RegisterCreatedObjectUndo(vazio, "Ponto anatomico sem Mesh");
                    Undo.SetTransformParent(vazio.transform, head, "Olhos seguem osso Head");
                    anchor = vazio.transform;
                }
                Undo.RecordObject(anchor, "Calibracao ocular real");
                anchor.position = raiz.TransformPoint(proposta);
                anchor.rotation = raiz.rotation;
                // Inspecao final antes de gravar uma transformacao na cena.
                if (Vector3.Distance(anchor.position, head.position) > Mathf.Max(.35f, modelo.bounds.size.magnitude * .70f))
                    throw new Exception("Ancora ocular fora da regiao da cabeca. A etapa foi interrompida: use Undo ou o backup.");
                anchor.localScale = Vector3.one;
                Undo.SetTransformParent(olhos.transform, raiz, "Camera segue raiz para preservar pitch 41 e WASD");
                Undo.RecordObject(olhos.transform, "Posicionar camera na superficie externa");
                olhos.transform.position = anchor.position;
                // No rotation assignments. Existing control 41 maintains pitch.
                Undo.RecordObject(olhos, "Ativar renderizacao da camera FP");
                olhos.cullingMask |= (1 << 0);
                foreach (Renderer r in raiz.GetComponentsInChildren<Renderer>(true))
                    olhos.cullingMask |= (1 << r.gameObject.layer);
                olhos.enabled = true;
                SR52CameraGuard guard = olhos.GetComponent<SR52CameraGuard>();
                if (guard == null) guard = Undo.AddComponent<SR52CameraGuard>(olhos.gameObject);
                Undo.RecordObject(guard, "Proteger lente contra todos os objetos disponiveis");
                guard.scooby = raiz;
                guard.olhoNoOssoCabeca = anchor;
                guard.modeloScooby = modelo;
                guard.permitirCameraEspecialPorDistancia = true;
                guard.enabled = true;

                if (desligarDuplicadas)
                    foreach (GameObject root in cena.GetRootGameObjects())
                        foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
                        {
                            if (c == null || c == olhos || !c.enabled) continue;
                            if (c.name != "CameraScooby" && c.name != "Main Camera") continue;
                            Undo.RecordObject(c, "Desativar camera antiga duplicada"); c.enabled = false;
                            AudioListener old = c.GetComponent<AudioListener>();
                            if (old != null && old.enabled) { Undo.RecordObject(old, "Audio unico"); old.enabled = false; }
                        }
                AudioListener audio = olhos.GetComponent<AudioListener>();
                if (audio != null && !audio.enabled) { Undo.RecordObject(audio, "Audio da camera de olhos"); audio.enabled = true; }
                Undo.CollapseUndoOperations(grupo);
                EditorSceneManager.MarkSceneDirty(cena);
                EditorSceneManager.SaveScene(cena);
                AssetDatabase.SaveAssets();
                diagnostico = "ETAPA 52 INSTALADA (NAO TESTADA EM PLAY MODE). Scripts antigos desligados: " + desativados +
                              "\nBackup: " + backup + "\nCobertura auditada: " + totalRenderers +
                              " objetos, " + (semMesh + naoLegiveis) + " sem garantia de protecao.";
                Debug.Log("[SR52] " + diagnostico, olhos);
                EditorUtility.DisplayDialog("Etapa 52", diagnostico + "\nTeste no Play Mode todos os angulos!", "OK");
                instalarValidado = false;
            }
            catch (Exception e)
            { Debug.LogException(e); EditorUtility.DisplayDialog("Falha Etapa 52", e.Message + "\nRestaurar o backup antes de retentar.", "OK"); }
        }
    }
}
#endif
