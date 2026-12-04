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
    /// Reparo para a Etapa 52B. A 52B DESLIGA SR52CameraGuard de proposito.
    /// Este instalador recalibra a lente para fora da malha original do Scooby,
    /// diagnostica a pose atual e reativa o guard somente se for seguro.
    /// Nao modifica camera.rotation, input, Rigidbody, Colliders ou objetos da fase.
    /// </summary>
    public sealed class SR52C_ReativarProtecao : EditorWindow
    {
        private enum Frontal { XPositivo, XNegativo, ZPositivo, ZNegativo }
        private Transform scooby;
        private Camera olhos;
        private SkinnedMeshRenderer meshScooby;
        private Transform head;
        private SR52CameraGuard guard;
        private Transform ancora;
        private Frontal direcao = Frontal.ZPositivo;
        private float fracaoVertical = .79f;
        private bool previa;
        private Vector3 posicaoMundo, narizMundo;
        private float raioLente, folga;
        private string resultado = "Clique DETECTAR. Nao altera nada antes de APLICAR.";
        private int conflitos;

        [MenuItem("Sausage Run/52C - Corrigir camera interna e REATIVAR protecao", false, 521)]
        public static void Abrir() { GetWindow<SR52C_ReativarProtecao>("Scooby 52C - Protecao"); }
        [MenuItem("Tools/Scooby/52C - Reativar protecao apos 52B")]
        public static void AbrirTools() { Abrir(); }

        private void OnEnable() { SceneView.duringSceneGui += Marcadores; Detectar(); }
        private void OnDisable() { SceneView.duringSceneGui -= Marcadores; }

        private static Transform Buscar(string nome)
        {
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid()) return null;
            foreach (GameObject r in cena.GetRootGameObjects())
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == nome) return t;
            return null;
        }

        private Vector3 EixoLocal()
        {
            switch (direcao)
            {
                case Frontal.XPositivo: return Vector3.right;
                case Frontal.XNegativo: return Vector3.left;
                case Frontal.ZNegativo: return Vector3.back;
                default: return Vector3.forward;
            }
        }

        private static bool Conflito(string nome)
        {
            return nome == "Scooby49SeguirSuperficieOcular" ||
                   nome == "ScoobyCamera43PrimeiraPessoa" ||
                   nome == "ScoobyCamera42Referencia" || nome == "ScoobyCabecaLivre40" ||
                   nome == "Scooby44OcultacaoInterna" || nome == "Scooby45VisaoExterna" ||
                   nome == "Scooby46ApenasFacesExternas" ||
                   nome == "Scooby47SomenteMalhaOriginalNaCamera" ||
                   nome == "SR51ProtecaoSuperficiesCamera";
        }

        private void Detectar()
        {
            previa = false;
            scooby = Buscar("Scooby");
            Transform tCam = Buscar("Scooby_Visao_Olhos");
            olhos = tCam != null ? tCam.GetComponent<Camera>() : null;
            guard = olhos != null ? olhos.GetComponent<SR52CameraGuard>() : null;
            meshScooby = null;
            head = null;
            ancora = null;
            conflitos = 0;
            if (scooby != null)
            {
                foreach (SkinnedMeshRenderer r in scooby.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (r.sharedMesh != null && (meshScooby == null || r.sharedMesh.vertexCount > meshScooby.sharedMesh.vertexCount))
                        meshScooby = r;
                if (meshScooby != null)
                    foreach (Transform b in meshScooby.bones)
                        if (b != null && (b.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                                          b.name.Equals("cabeca", StringComparison.OrdinalIgnoreCase) ||
                                          b.name.Equals("cabeça", StringComparison.OrdinalIgnoreCase) ||
                                          b.name.EndsWith("_head", StringComparison.OrdinalIgnoreCase)))
                        { head = b; break; }
                foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                    if (b != null && b.enabled && Conflito(b.GetType().Name)) conflitos++;
            }
            if (head != null) ancora = head.Find("SR52_OlhosExternos");
            resultado = "Scooby=" + (scooby ? "OK" : "AUSENTE") +
                        " | Camera=" + (olhos ? "OK" : "AUSENTE") +
                        " | Mesh=" + (meshScooby ? meshScooby.sharedMesh.name : "AUSENTE") +
                        " | Head=" + (head ? head.name : "AUSENTE") +
                        "\nSR52CameraGuard: " + (guard == null ? "NAO INSTALADO" : (guard.enabled ? "ATIVO" : "DESATIVADO PELA 52B")) +
                        " | Conflitos de camera ativos: " + conflitos +
                        "\nNada foi alterado. A 52B restaura a camera mas deixa o guard desligado.";
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("CORRECAO 52C | FOCINHO REAL E GUARDA REATIVADO", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("A Correção 52B DESATIVA SR52CameraGuard; por isso a protecao nao foi aplicada. " +
                "Esta ferramenta cria uma NOVA previa geometrica da superficie frontal REAL da cabeca, " +
                "recusa uma lente dentro da malha e so entao reativa a protecao de objetos.", MessageType.Info);
            if (GUILayout.Button("1. DETECTAR SCOOBY, CAMERA E COMPONENTES", GUILayout.Height(32))) Detectar();
            scooby = (Transform)EditorGUILayout.ObjectField("Scooby raiz", scooby, typeof(Transform), true);
            olhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
            meshScooby = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh", meshScooby, typeof(SkinnedMeshRenderer), true);
            head = (Transform)EditorGUILayout.ObjectField("Osso Head", head, typeof(Transform), true);
            Frontal novoEixo = (Frontal)EditorGUILayout.EnumPopup("Sentido do FOCINHO no Scooby", direcao);
            if (direcao != novoEixo) { direcao = novoEixo; previa = false; }
            float fracao = EditorGUILayout.Slider("Altura relativa dos olhos", fracaoVertical, .66f, .88f);
            if (!Mathf.Approximately(fracao, fracaoVertical)) { fracaoVertical = fracao; previa = false; }
            EditorGUILayout.HelpBox("O Blender base tinha frente em -X, MAS o prefab importado pode " +
                "estar rotacionado. Confirme no Scene View antes de escolher o eixo acima.", MessageType.None);
            using (new EditorGUI.DisabledScope(scooby == null || olhos == null || meshScooby == null || head == null || EditorApplication.isPlaying))
                if (GUILayout.Button("2. CALCULAR PREVIA SEM MODIFICAR O JOGO", GUILayout.Height(34))) Calcular();
            if (previa)
            {
                EditorGUILayout.LabelField("Lente mundo", posicaoMundo.ToString("F4"));
                EditorGUILayout.LabelField("Nariz mundo", narizMundo.ToString("F4"));
                EditorGUILayout.LabelField("Raio da lente", raioLente.ToString("F3") + " | Folga " + folga.ToString("F3"));
                if (GUILayout.Button("FOCAR PREVIA NA SCENE VIEW"))
                {
                    SceneView sv = SceneView.lastActiveSceneView;
                    if (sv != null) sv.LookAt(posicaoMundo, Quaternion.LookRotation(scooby.TransformDirection(EixoLocal()), scooby.up), .35f);
                }
            }
            using (new EditorGUI.DisabledScope(!previa || EditorApplication.isPlaying))
                if (GUILayout.Button("3. BACKUP + APLICAR POSICAO SEGURA + ATIVAR GUARD", GUILayout.Height(44))) Aplicar();
            EditorGUILayout.HelpBox(resultado, previa ? MessageType.Info : MessageType.Warning);
            EditorGUILayout.HelpBox("Nao corrija materiais com transparencia ou meshes abertos por esta ferramenta. " +
                "Uma prova de resultado exige testes em Play Mode; se o bloqueio falhar, verifique o Console [SR52] e o campo 'ObjetosSemProtecao'.", MessageType.None);
        }

        private void Marcadores(SceneView sv)
        {
            if (!previa || scooby == null) return;
            Handles.color = Color.green;
            Handles.SphereHandleCap(0, posicaoMundo, Quaternion.identity, HandleUtility.GetHandleSize(posicaoMundo) * .1f, EventType.Repaint);
            Handles.Label(posicaoMundo, "52C - LENTE (externa)");
            Handles.color = Color.yellow;
            Handles.SphereHandleCap(0, narizMundo, Quaternion.identity, HandleUtility.GetHandleSize(narizMundo) * .075f, EventType.Repaint);
            Handles.Label(narizMundo, "Nariz original");
            Handles.DrawDottedLine(posicaoMundo, narizMundo, 4f);
        }

        private static bool RayTri(Vector3 orig, Vector3 dir, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0;
            Vector3 e1 = b - a, e2 = c - a;
            Vector3 p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-8f) return false;
            float inv = 1f / det;
            Vector3 q = orig - a;
            float u = Vector3.Dot(q, p) * inv;
            if (u < 0 || u > 1) return false;
            Vector3 r = Vector3.Cross(q, e1);
            float v = Vector3.Dot(dir, r) * inv;
            if (v < 0 || u + v > 1) return false;
            t = Vector3.Dot(e2, r) * inv;
            return t > 1e-6f;
        }

        private static bool Influencia(BoneWeight w, int idx)
        {
            return (w.boneIndex0 == idx && w.weight0 >= .20f) ||
                   (w.boneIndex1 == idx && w.weight1 >= .20f) ||
                   (w.boneIndex2 == idx && w.weight2 >= .20f) ||
                   (w.boneIndex3 == idx && w.weight3 >= .20f);
        }

        private static Vector3 PontoMaisProximoTriangulo(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, ap = p - a;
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
            float den = 1f / (va + vb + vc);
            return a + (vb * den) * ab + (vc * den) * ac;
        }

        private static bool CameraDentroDoScooby(Vector3 p, Vector3[] vertices, int[] tris)
        {
            Vector3 d1 = new Vector3(.411f, .613f, .677f).normalized;
            Vector3 d2 = new Vector3(-.571f, .499f, .651f).normalized;
            int c1 = 0, c2 = 0;
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                Vector3 a = vertices[tris[i]], b = vertices[tris[i + 1]], c = vertices[tris[i + 2]];
                float dist;
                if (RayTri(p, d1, a, b, c, out dist)) c1++;
                if (RayTri(p, d2, a, b, c, out dist)) c2++;
            }
            return c1 % 2 == 1 && c2 % 2 == 1;
        }

        private void Calcular()
        {
            previa = false;
            Mesh baked = new Mesh { name = "SR52C_Temporario" };
            try
            {
                if (scooby == null || olhos == null || meshScooby == null || head == null)
                    throw new Exception("Selecione Scooby, camera, mesh e osso Head.");
                if (meshScooby.sharedMesh == null || !meshScooby.sharedMesh.isReadable)
                    throw new Exception("Ative Read/Write na configuracao do FBX do Scooby e clique Apply.");
                meshScooby.BakeMesh(baked, true);
                Vector3[] vertices = baked.vertices;
                int[] tris = baked.triangles;
                BoneWeight[] weights = meshScooby.sharedMesh.boneWeights;
                int boneIndex = Array.IndexOf(meshScooby.bones, head);
                if (boneIndex < 0 || weights.Length != vertices.Length)
                    throw new Exception("O rig Head nao corresponde aos pesos da malha. Calibracao bloqueada.");
                Vector3[] world = new Vector3[vertices.Length];
                List<Vector3> face = new List<Vector3>();
                for (int i = 0; i < vertices.Length; i++)
                {
                    world[i] = meshScooby.transform.TransformPoint(vertices[i]);
                    if (Influencia(weights[i], boneIndex)) face.Add(world[i]);
                }
                if (face.Count < 60) throw new Exception("Poucos vertices do osso Head; recusei usar o corpo inteiro como rosto.");
                Bounds b = new Bounds(face[0], Vector3.zero);
                foreach (Vector3 p in face) b.Encapsulate(p);
                Vector3 f = scooby.TransformDirection(EixoLocal()).normalized;
                // A orientacao atual da camera NAO deve ser reescrita; so aceite
                // um eixo compativel com a direcao frontal que ela ja utiliza.
                Vector3 planoOlhar = Vector3.ProjectOnPlane(olhos.transform.forward, scooby.up);
                if (planoOlhar.sqrMagnitude < .025f || Vector3.Dot(planoOlhar.normalized, f) < .65f)
                    throw new Exception("A orientacao atual da camera discorda do sentido frontal escolhido. Confira os eixos, sem alterar WASD.");
                Vector3 center = head.position;
                center.y = Mathf.Lerp(b.min.y, b.max.y, fracaoVertical);
                float maxFace = float.NegativeInfinity;
                float narizFrente = float.NegativeInfinity;
                narizMundo = center;
                foreach (Vector3 pt in face)
                {
                    maxFace = Mathf.Max(maxFace, Vector3.Dot(pt, f));
                    float relativeHeight = (pt.y - b.min.y) / Mathf.Max(.001f, b.size.y);
                    if (relativeHeight >= .20f && relativeHeight <= .75f && Vector3.Dot(pt, f) > narizFrente)
                    { narizFrente = Vector3.Dot(pt, f); narizMundo = pt; }
                }
                float originF = maxFace + Mathf.Max(.4f, b.size.magnitude);
                Vector3 rayOrigin = center + f * (originF - Vector3.Dot(center, f));
                float maisPerto = float.PositiveInfinity;
                Vector3 faceHit = Vector3.zero;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int a = tris[i], ib = tris[i + 1], c = tris[i + 2];
                    if (!Influencia(weights[a], boneIndex) || !Influencia(weights[ib], boneIndex) ||
                        !Influencia(weights[c], boneIndex)) continue;
                    float dist;
                    if (RayTri(rayOrigin, -f, world[a], world[ib], world[c], out dist) && dist < maisPerto)
                    { maisPerto = dist; faceHit = rayOrigin - f * dist; }
                }
                if (float.IsInfinity(maisPerto)) throw new Exception("Rosto nao encontrado na altura selecionada. Ajuste o controle e tente de novo.");
                float tan = Mathf.Tan(olhos.fieldOfView * Mathf.Deg2Rad * .5f);
                raioLente = Mathf.Max(.025f, olhos.nearClipPlane * Mathf.Sqrt(1 + tan * tan * (1 + olhos.aspect * olhos.aspect)));
                folga = Mathf.Max(.012f, raioLente * .22f);
                Vector3 candidate = faceHit + f * (raioLente + folga);
                float alcanceNariz = narizFrente - Vector3.Dot(candidate, f);
                if (alcanceNariz <= Mathf.Max(.012f, raioLente * .4f))
                    throw new Exception("O ponto dos olhos ficou a frente do nariz. Nao e seguro instalar nesta orientacao/altura.");
                if (Vector3.Distance(candidate, head.position) > Mathf.Max(.3f, meshScooby.bounds.size.magnitude * .40f))
                    throw new Exception("Lente longe demais do osso Head; verifique escala do modelo e eixos.");
                // A camera deve estar fora da superficie VISUAL. Testamos todo
                // o modelo e a distancia minima ao TRIANGULO, nao so seus bounds.
                float minDist2 = float.PositiveInfinity;
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    Vector3 perto = PontoMaisProximoTriangulo(candidate, world[tris[i]], world[tris[i + 1]], world[tris[i + 2]]);
                    minDist2 = Mathf.Min(minDist2, (candidate - perto).sqrMagnitude);
                }
                if (Mathf.Sqrt(minDist2) < raioLente * .9f)
                    throw new Exception("Frustum da camera muito proximo da malha (" + Mathf.Sqrt(minDist2).ToString("F3") +
                                        "m). Recalibre a altura ou FOV para evitar cortes.");
                if (CameraDentroDoScooby(candidate, world, tris))
                    throw new Exception("Lente ainda DENTRO do modelo: verificacao volumetrica falhou. Aplicacao bloqueada.");
                posicaoMundo = candidate;
                previa = true;
                resultado = "PREVIA VALIDA na pose atual: " + face.Count + " vertices associados ao Head. " +
                    "Distancia do ponto ate a malha=" + Mathf.Sqrt(minDist2).ToString("F3") + "m. " +
                    "Nariz a frente por " + alcanceNariz.ToString("F3") + "m. " +
                    "Apenas pressione APLICAR depois de conferir os marcadores no Scene View.";
                SceneView.RepaintAll();
            }
            catch (Exception ex)
            {
                resultado = "APLICACAO BLOQUEADA: " + ex.Message;
                Debug.LogWarning("[SR52C] " + resultado);
            }
            finally { DestroyImmediate(baked); Repaint(); }
        }

        private void Aplicar()
        {
            if (!previa || EditorApplication.isPlaying || scooby == null || olhos == null || head == null || meshScooby == null) return;
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid() || String.IsNullOrEmpty(cena.path))
            { EditorUtility.DisplayDialog("SR52C", "Salve a cena antes de aplicar.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("SR52C - Confirmar", "A etapa 52B DESATIVOU o guard. " +
                "Recolocar a lente na posicao EXTERNA verificada e reativar SR52CameraGuard?" +
                "\n\nO jogo, as fisicas e o WASD nao serao modificados. Um backup sera criado.", "BACKUP E APLICAR", "Cancelar")) return;
            try
            {
                string pasta = "Assets/SausageRun52/Backups52C";
                Directory.CreateDirectory(pasta);
                string caminho = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes52C.unity");
                File.Copy(cena.path, caminho);
                AssetDatabase.ImportAsset(caminho);
                Undo.IncrementCurrentGroup();
                int group = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("SR52C - Olhos reais e protecao reativada");
                foreach (MonoBehaviour componente in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                    if (componente != null && componente.enabled && Conflito(componente.GetType().Name))
                    { Undo.RecordObject(componente, "SR52C: desligar controle antigo"); componente.enabled = false; }
                Transform novaAncora = head.Find("SR52_OlhosExternos");
                if (novaAncora == null)
                {
                    GameObject go = new GameObject("SR52_OlhosExternos");
                    Undo.RegisterCreatedObjectUndo(go, "SR52C: ancoragem sem geometria");
                    Undo.SetTransformParent(go.transform, head, "SR52C: ancorar aos olhos");
                    novaAncora = go.transform;
                }
                Undo.RecordObject(novaAncora, "SR52C: atualizar ponto ocular real");
                novaAncora.position = posicaoMundo;
                novaAncora.rotation = scooby.rotation;
                novaAncora.localScale = Vector3.one;
                Undo.SetTransformParent(olhos.transform, scooby, "SR52C: preservar eixos de rotacao/WASD");
                Undo.RecordObject(olhos.transform, "SR52C: posicao externa segura");
                olhos.transform.position = posicaoMundo;
                // Proposital: NAO ALTERAR olhos.transform.rotation.
                SR52CameraGuard g = olhos.GetComponent<SR52CameraGuard>();
                if (g == null) g = Undo.AddComponent<SR52CameraGuard>(olhos.gameObject);
                Undo.RecordObject(g, "SR52C: reativar guard de camera");
                g.scooby = scooby;
                g.olhoNoOssoCabeca = novaAncora;
                g.modeloScooby = meshScooby;
                g.ocultarCenaSeLenteInvalida = true;
                g.logarProblemas = true;
                g.mostrarIndicadorNoJogo = true;
                g.cameraEspecialAtiva = false;
                g.enabled = true;
                Undo.RecordObject(olhos, "SR52C: ativar camera");
                olhos.enabled = true;
                olhos.cullingMask |= 1;
                Undo.CollapseUndoOperations(group);
                EditorSceneManager.MarkSceneDirty(cena);
                EditorSceneManager.SaveScene(cena);
                AssetDatabase.SaveAssets();
                resultado = "PROTECAO REATIVADA. Backup: " + caminho +
                    ". Execute o Play Mode e confira o indicador SR52 no canto. " +
                    "Se a lente ficar insegura, a imagem escurece e o Console explica por que. " +
                    "Ainda e preciso validar todas as animacoes e os objetos abertos.";
                EditorUtility.DisplayDialog("SR52C", resultado, "OK");
                Debug.Log("[SR52C] " + resultado, olhos);
                previa = false;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                resultado = "FALHA NA APLICACAO: " + e.Message + ". Restaure o backup se necessario.";
                EditorUtility.DisplayDialog("SR52C", resultado, "OK");
            }
        }
    }
}
#endif
