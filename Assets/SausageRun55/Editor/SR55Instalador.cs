#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SausageRun55.Editor
{
    /// <summary>
    /// Instalador unico da perspectiva que corresponde aos DOIS desenhos do usuario.
    /// Nao altera nem edita a malha original: substitui o focinho longo apenas na FP.
    /// </summary>
    public sealed class SR55Instalador : EditorWindow
    {
        private Transform raiz;
        private Camera cameraOlhos;
        private Transform visual3D;
        private SkinnedMeshRenderer malha;
        private bool conservarProtetorCenario = true;
        private bool desativarControladoresDeRecorte = true;
        private string diagnostico = "Pressione DETECTAR. A cena sera modificada apenas apos backup e confirmacao.";
        private bool detectado;
        private SR55VisaoEsboco desenhoInstalado;

        [MenuItem("Sausage Run/55 - Visao do Scooby IGUAL aos 2 esbocos", false, 550)]
        public static void Abrir() => GetWindow<SR55Instalador>("Scooby 55 - Visao dos esbocos");

        [MenuItem("Tools/Scooby/55 - Visao 1a pessoa igual ao esboco")]
        public static void AbrirTools() => Abrir();

        [MenuItem("Assets/Sausage Run/55 - Abrir instalador (alternativo)")]
        public static void AbrirAssets() => Abrir();

        private static Transform Buscar(string nome)
        {
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid()) return null;
            foreach (GameObject r in cena.GetRootGameObjects())
                foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == nome) return t;
            return null;
        }

        private void OnEnable() { Detectar(); }

        private void Detectar()
        {
            detectado = false;
            raiz = Buscar("Scooby");
            Transform ct = Buscar("Scooby_Visao_Olhos");
            cameraOlhos = ct ? ct.GetComponent<Camera>() : null;
            visual3D = Buscar("Scooby_Visual3D");
            malha = null;
            if (visual3D != null)
            {
                foreach (SkinnedMeshRenderer sk in visual3D.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (sk.sharedMesh != null && (malha == null || sk.sharedMesh.vertexCount > malha.sharedMesh.vertexCount)) malha = sk;
            }
            if (visual3D == null && raiz != null)
            {
                foreach (SkinnedMeshRenderer sk in raiz.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (sk.sharedMesh != null && (malha == null || sk.sharedMesh.vertexCount > malha.sharedMesh.vertexCount)) malha = sk;
                if (malha != null) visual3D = malha.transform;
            }
            detectado = raiz != null && cameraOlhos != null && visual3D != null && malha != null;
            Transform palco = Buscar("SR55_Esboco_3DparaFP");
            desenhoInstalado = palco ? palco.GetComponent<SR55VisaoEsboco>() : null;
            diagnostico = "Scooby=" + (raiz ? "OK" : "AUSENTE") +
                " | Scooby_Visao_Olhos=" + (cameraOlhos ? "OK" : "AUSENTE") +
                " | Scooby_Visual3D=" + (visual3D ? "OK" : "AUSENTE") +
                " | SkinnedMeshRenderer=" + (malha ? malha.name : "AUSENTE") +
                "\nNenhum objeto foi modificado.";
            Repaint();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("ETAPA 55 | VISÃO DO SCOOBY CONFORME OS 2 ESBOÇOS", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Imagem 1: orelhas perifericas e focinho CURTO com nariz, sempre visiveis. " +
                "Imagem 2: mesmas orelhas e focinho mais baixo/curto, patinhas ao olhar para baixo. " +
                "A visualizacao usa uma tela opaca em primeiro plano, independente da malha 3D e da rotacao do mouse. " +
                "O modelo original continua no mundo e nas outras cameras.", MessageType.Info);
            if (GUILayout.Button("1. DETECTAR CAMERA E SCOOBY", GUILayout.Height(34))) Detectar();
            raiz = (Transform)EditorGUILayout.ObjectField("Scooby raiz", raiz, typeof(Transform), true);
            cameraOlhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
            visual3D = (Transform)EditorGUILayout.ObjectField("Scooby_Visual3D (modelo mundo)", visual3D, typeof(Transform), true);
            malha = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh", malha, typeof(SkinnedMeshRenderer), true);
            conservarProtetorCenario = EditorGUILayout.ToggleLeft("Preservar protecao do cenario SR53, caso esteja funcionando", conservarProtetorCenario);
            desativarControladoresDeRecorte = EditorGUILayout.ToggleLeft("Desativar recortes do Scooby e antigo focinho longo 54", desativarControladoresDeRecorte);
            EditorGUILayout.HelpBox("NAO modifica rig, vertices, escala do modelo externo, Rigidbody, Colliders, WASD ou cena de jogo. " +
                "Nao substitui a protecao de paredes com geometria aberta. Veja as limitacoes no LEIA_PRIMEIRO.", MessageType.None);
            using (new EditorGUI.DisabledScope(!detectado || EditorApplication.isPlaying))
                if (GUILayout.Button("2. CRIAR BACKUP E APLICAR VISÃO DOS ESBOÇOS", GUILayout.Height(45))) Aplicar();
            if (desenhoInstalado != null && !EditorApplication.isPlaying)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("PREVIA DA TELA INSTALADA", EditorStyles.boldLabel);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button("Ver IMAGEM 1 - Frente/Cima", GUILayout.Height(29))) desenhoInstalado.DefinirPreviaEditor(false);
                if (GUILayout.Button("Ver IMAGEM 2 - Olhar para baixo", GUILayout.Height(29))) desenhoInstalado.DefinirPreviaEditor(true);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.HelpBox(diagnostico, detectado ? MessageType.Info : MessageType.Warning);
        }

        private static bool ScriptDeRecorteOuPosicao(string nome)
        {
            return nome == "Scooby45VisaoExterna" || nome == "Scooby44OcultacaoInterna" ||
                   nome == "Scooby47SomenteMalhaOriginalNaCamera" || nome == "Scooby46ApenasFacesExternas" ||
                   nome == "SR54FocinhoPersistente" || nome == "ScoobyEyeViewSettings" ||
                   nome == "ScoobyCamera43PrimeiraPessoa" || nome == "Scooby49SeguirSuperficieOcular";
        }

        private static Color CorOriginal(SkinnedMeshRenderer sk, Color fallback)
        {
            if (sk == null) return fallback;
            Material[] mats = sk.sharedMaterials;
            foreach (Material m in mats)
            {
                if (m == null) continue;
                string name = m.name.ToLowerInvariant();
                if (name.Contains("peito") || name.Contains("olho") || name.Contains("nariz") || name.Contains("white")) continue;
                if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
                if (m.HasProperty("_Color")) return m.GetColor("_Color");
            }
            return fallback;
        }

        private void Aplicar()
        {
            if (EditorApplication.isPlaying || !raiz || !cameraOlhos || !visual3D || !malha) return;
            Scene atual = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(atual.path))
            { EditorUtility.DisplayDialog("Scooby 55", "Salve a cena antes de aplicar.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("Scooby 55 — Confirmar", "Aplicar o HUD anatomico igual aos dois esbocos?\n\n" +
                "A malha original NAO sera cortada nem escalada. So sua renderizacao na CAMERA DOS OLHOS sera ocultada. " +
                "As outras cameras continuarao vendo o Scooby inteiro. Uma copia da cena sera criada ANTES das alteracoes.\n\n" +
                "NOVA SILHUETA: focinho curto + orelhas nos cantos + patas quando olha para baixo.", "BACKUP E APLICAR", "Cancelar")) return;
            try
            {
                string pasta = "Assets/SausageRun55/Backups";
                Directory.CreateDirectory(pasta);
                string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(atual.path) + "_antes55.unity");
                File.Copy(atual.path, backup);
                AssetDatabase.ImportAsset(backup);
                Undo.IncrementCurrentGroup();
                int undo = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Scooby 55 - visao igual ao esboco");

                Transform camada = Buscar("SR55_TelaOlhos_Scooby");
                GameObject canvasGo;
                if (camada == null)
                {
                    canvasGo = new GameObject("SR55_TelaOlhos_Scooby", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                    Undo.RegisterCreatedObjectUndo(canvasGo, "Criar tela de primeira pessoa Scooby");
                }
                else canvasGo = camada.gameObject;
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                if (canvas == null) canvas = Undo.AddComponent<Canvas>(canvasGo);
                Undo.RecordObject(canvas, "Configurar canvas de visao Scooby");
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = -25; // HUD existente fica por cima.
                canvas.overrideSorting = true;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                if (scaler == null) scaler = Undo.AddComponent<CanvasScaler>(canvasGo);
                Undo.RecordObject(scaler, "Canvas independente de resolucao");
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1280, 720);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
                scaler.matchWidthOrHeight = 0.5f;

                Transform silhuetas = canvasGo.transform.Find("SR55_Esboco_3DparaFP");
                GameObject gui;
                if (silhuetas == null)
                {
                    gui = new GameObject("SR55_Esboco_3DparaFP", typeof(RectTransform), typeof(CanvasRenderer));
                    Undo.RegisterCreatedObjectUndo(gui, "Criar silhueta do Scooby");
                    Undo.SetTransformParent(gui.transform, canvasGo.transform, "Vincular silhuetas ao canvas");
                }
                else gui = silhuetas.gameObject;
                RectTransform rt = gui.GetComponent<RectTransform>();
                Undo.RecordObject(rt, "Silhueta ocupa a tela inteira");
                rt.anchorMin = Vector2.zero;
                rt.anchorMax = Vector2.one;
                rt.pivot = new Vector2(.5f, .5f);
                rt.offsetMin = Vector2.zero;
                rt.offsetMax = Vector2.zero;
                rt.localPosition = Vector3.zero;
                rt.localScale = Vector3.one;
                SR55VisaoEsboco desenho = gui.GetComponent<SR55VisaoEsboco>();
                if (desenho == null) desenho = Undo.AddComponent<SR55VisaoEsboco>(gui);
                Undo.RecordObject(desenho, "Instalar visao do esboco");
                desenho.cameraOlhos = cameraOlhos;
                desenho.raizScooby = raiz;
                desenho.tela = canvas;
                desenho.raycastTarget = false;
                // Cor sugestiva: mantemos por padrao a cor marrom-avermelhada fiel aos esbocos.
                // Usuario pode ajustar no Inspector; nao substituir por cor de olho/peito.
                desenho.SetAllDirty();

                SR55OcultarCorpoApenasOlhos ocultar = cameraOlhos.GetComponent<SR55OcultarCorpoApenasOlhos>();
                if (ocultar == null) ocultar = Undo.AddComponent<SR55OcultarCorpoApenasOlhos>(cameraOlhos.gameObject);
                Undo.RecordObject(ocultar, "Corpo do Scooby invisivel apenas na renderizacao FP");
                ocultar.cameraOlhos = cameraOlhos;
                ocultar.scoobyVisual3D = visual3D;
                ocultar.ocultarCorpoNaPrimeiraPessoa = true;
                ocultar.enabled = true;
                ocultar.Localizar();

                int legados = 0;
                // Se a etapa 47 havia substituido o mesh por uma copia recortada,
                // recupere a malha completa ANTES de desligar seu controlador.
                foreach (MonoBehaviour s in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (s == null || s.GetType().Name != "Scooby47SomenteMalhaOriginalNaCamera") continue;
                    var so = new SerializedObject(s);
                    SerializedProperty prop = so.FindProperty("malhaCompleta");
                    Mesh completa = prop != null ? prop.objectReferenceValue as Mesh : null;
                    if (completa != null && malha.sharedMesh != completa)
                    {
                        Undo.RecordObject(malha, "Restaurar Scooby sem recortes da Etapa 47");
                        malha.sharedMesh = completa;
                    }
                }
                if (desativarControladoresDeRecorte)
                {
                    foreach (MonoBehaviour script in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                    {
                        if (script == null || !script.enabled || !ScriptDeRecorteOuPosicao(script.GetType().Name)) continue;
                        Undo.RecordObject(script, "Desligar renderizacao antiga e conflitiva");
                        script.enabled = false;
                        legados++;
                    }
                }
                Transform noseOld = cameraOlhos.transform.Find("SR54_Focinho_Original_FP");
                if (noseOld == null) noseOld = Buscar("SR54_Focinho_Original_FP");
                if (noseOld != null && noseOld.gameObject.activeSelf)
                {
                    Undo.RecordObject(noseOld.gameObject, "Ocultar focinho longo 54 da primeira pessoa");
                    noseOld.gameObject.SetActive(false);
                }
                // Uma protecao de cenario antiga PODE continuar funcionando, mas
                // ela nao deve reintroduzir recortes do proprio Scooby.
                if (conservarProtetorCenario)
                {
                    foreach (MonoBehaviour b in cameraOlhos.GetComponents<MonoBehaviour>())
                    {
                        if (b == null || b.GetType().Name != "SR53CameraExteriorGuard") continue;
                        var so = new SerializedObject(b);
                        SerializedProperty prop = so.FindProperty("protegerScooby");
                        if (prop != null)
                        {
                            prop.boolValue = false;
                            so.ApplyModifiedProperties();
                        }
                    }
                }
                Undo.CollapseUndoOperations(undo);
                EditorSceneManager.MarkSceneDirty(atual);
                EditorSceneManager.SaveScene(atual);
                AssetDatabase.SaveAssets();
                diagnostico = "Instalada visao do esboco. Desligados " + legados +
                              " componentes antigos; malha original INTACTA. Backup: " + backup +
                              "\nAtive Play Mode para testar frente/cima/baixo, HUD, baus, WASD e cameras alternativas.";
                Debug.Log("[Scooby 55] " + diagnostico, canvasGo);
                EditorUtility.DisplayDialog("Scooby 55", diagnostico, "OK");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Scooby 55", "Erro de instalacao: " + e.Message + "\nConfira o Console e o backup da cena.", "OK");
            }
            Detectar();
        }
    }
}
#endif
