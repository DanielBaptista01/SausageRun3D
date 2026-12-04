#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun52Editor
{
    /// <summary>
    /// Recupera somente o transform e camera original da cena salva antes da Etapa 52.
    /// Nao restaura a cena inteira; nao altera o Scooby, gameplay ou level.
    /// </summary>
    public sealed class SR52BRecuperarCamera : EditorWindow
    {
        private SceneAsset cenaAntes52;
        private Transform scooby;
        private Camera cameraAtual;
        private Vector3 posicaoNaRaiz;
        private Quaternion rotacaoNaRaiz;
        private float fov, near, far;
        private int mask;
        private bool previa;
        private string mensagem = "A Etapa 52 antiga gravou a camera longe do Scooby. Use o backup antes52 para restaurar somente a camera.";

        [MenuItem("Sausage Run/52B - RECUPERAR camera e escala do Scooby", false, 520)]
        public static void Abrir() { GetWindow<SR52BRecuperarCamera>("SR52B - Recuperar camera"); }
        [MenuItem("Tools/Scooby/52B - Recuperar camera e escala")]
        public static void AbrirTools() { Abrir(); }

        private static Transform Achar(Scene cena, string nome)
        {
            if (!cena.IsValid() || !cena.isLoaded) return null;
            foreach (GameObject root in cena.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == nome) return t;
            return null;
        }

        private void OnEnable() { Detectar(); SceneView.duringSceneGui += Desenhar; }
        private void OnDisable() { SceneView.duringSceneGui -= Desenhar; }

        private void Detectar()
        {
            previa = false;
            Scene cena = SceneManager.GetActiveScene();
            scooby = Achar(cena, "Scooby");
            Transform olhos = Achar(cena, "Scooby_Visao_Olhos");
            cameraAtual = olhos != null ? olhos.GetComponent<Camera>() : null;
            cenaAntes52 = null;
            string[] ids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/SausageRun52/Backups" });
            DateTime newest = DateTime.MinValue;
            foreach (string id in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (!path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) ||
                    path.IndexOf("antes52", StringComparison.OrdinalIgnoreCase) < 0) continue;
                if (!File.Exists(path)) continue;
                DateTime when = File.GetLastWriteTimeUtc(path);
                if (when > newest) { newest = when; cenaAntes52 = AssetDatabase.LoadAssetAtPath<SceneAsset>(path); }
            }
            mensagem = "Scooby=" + (scooby ? "OK" : "NAO ENCONTRADO") +
                       " | Camera=" + (cameraAtual ? "OK" : "NAO ENCONTRADA") +
                       "\nBackup anterior a 52: " + (cenaAntes52 ? AssetDatabase.GetAssetPath(cenaAntes52) : "AUSENTE") +
                       "\nNao alterei a cena. Confira o arquivo do backup antes de prosseguir.";
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("CORRECAO 52B | CAMERA FORA DO MAPA", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("A antiga Etapa 52 aplicou a escala do SkinnedMeshRenderer duas vezes. " +
                "Esta ferramenta restaura APENAS a camera a partir do backup anterior a Etapa 52, " +
                "e desativa o protetor anterior para ele nao deslocar novamente a lente. " +
                "Os scripts da Etapa 52 corrigidos neste ZIP usarao BakeMesh(true).", MessageType.Warning);
            if (GUILayout.Button("1. DETECTAR BACKUP E CAMERA", GUILayout.Height(30))) Detectar();
            scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
            cameraAtual = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraAtual, typeof(Camera), true);
            SceneAsset fonte = (SceneAsset)EditorGUILayout.ObjectField("CENA antes52 (backup)", cenaAntes52, typeof(SceneAsset), false);
            if (fonte != cenaAntes52) { cenaAntes52 = fonte; previa = false; }
            using (new EditorGUI.DisabledScope(!scooby || !cameraAtual || !cenaAntes52 || EditorApplication.isPlaying))
                if (GUILayout.Button("2. EXTRAIR POSICAO DA CAMERA ORIGINAL (SEM ALTERAR)", GUILayout.Height(36))) LerBackup();
            if (previa)
            {
                EditorGUILayout.LabelField("Posicao local restaurada: " + posicaoNaRaiz.ToString("F4"));
                EditorGUILayout.LabelField("Rotacao local: " + rotacaoNaRaiz.eulerAngles.ToString("F2"));
                if (GUILayout.Button("VER POSICAO RESTAURADA NO SCENE VIEW"))
                {
                    SceneView sv = SceneView.lastActiveSceneView;
                    if (sv != null) sv.LookAt(scooby.TransformPoint(posicaoNaRaiz), scooby.rotation * rotacaoNaRaiz, .35f);
                    SceneView.RepaintAll();
                }
            }
            using (new EditorGUI.DisabledScope(!previa || EditorApplication.isPlaying))
                if (GUILayout.Button("3. SALVAR BACKUP E RESTAURAR SOMENTE A CAMERA", GUILayout.Height(42))) Restaurar();
            EditorGUILayout.HelpBox(mensagem, previa ? MessageType.Info : MessageType.Warning);
            EditorGUILayout.HelpBox("Depois da recuperacao, teste o Game View. A Etapa 52 corrigida pode ser aplicada " +
                "novamente APENAS depois de recalcular a previa e conferir que as coordenadas dos olhos " +
                "estao proximas da cabeca (valores compativeis com o tamanho real do Scooby).", MessageType.None);
        }

        private void Desenhar(SceneView sv)
        {
            if (!previa || scooby == null) return;
            Vector3 p = scooby.TransformPoint(posicaoNaRaiz);
            Handles.color = Color.green;
            Handles.SphereHandleCap(0, p, Quaternion.identity, HandleUtility.GetHandleSize(p) * .15f, EventType.Repaint);
            Handles.DrawLine(p, p + (scooby.rotation * rotacaoNaRaiz) * Vector3.forward * .3f);
            Handles.Label(p + Vector3.up * .06f, "52B: CAMERA ANTES DA ETAPA 52");
        }

        private void LerBackup()
        {
            previa = false;
            string path = AssetDatabase.GetAssetPath(cenaAntes52);
            if (String.IsNullOrEmpty(path) || !File.Exists(path) || path == SceneManager.GetActiveScene().path)
            { mensagem = "Backup invalido; nenhuma alteracao."; return; }
            Scene copia = default(Scene);
            try
            {
                copia = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                Transform raizFonte = Achar(copia, "Scooby");
                Transform cameraFonte = Achar(copia, "Scooby_Visao_Olhos");
                if (!raizFonte || !cameraFonte || !cameraFonte.GetComponent<Camera>())
                    throw new InvalidOperationException("Backup nao contem a camera de olhos associada ao Scooby.");
                Camera c = cameraFonte.GetComponent<Camera>();
                posicaoNaRaiz = raizFonte.InverseTransformPoint(cameraFonte.position);
                rotacaoNaRaiz = Quaternion.Inverse(raizFonte.rotation) * cameraFonte.rotation;
                fov = c.fieldOfView;
                near = c.nearClipPlane;
                far = c.farClipPlane;
                mask = c.cullingMask;
                float d = posicaoNaRaiz.magnitude;
                if (float.IsNaN(d) || float.IsInfinity(d) || d > 3f || d < .01f || fov < 15f || fov > 165f)
                    throw new InvalidOperationException("Posicao da camera ja parece insegura no backup (dist=" + d.ToString("F3") +
                        "). Selecione backup anterior ou envie a Hierarchy da camera.");
                previa = true;
                mensagem = "PREVIA lida do backup: camera a " + d.ToString("F3") +
                    " unidades da raiz Scooby. Nenhuma alteracao na cena atual. " +
                    "Confira o marcador verde no Scene View.";
                SceneView.RepaintAll();
            }
            catch (Exception ex) { mensagem = "LEITURA BLOQUEADA: " + ex.Message; Debug.LogWarning("[SR52B] " + mensagem); }
            finally
            {
                if (copia.IsValid() && copia.isLoaded) EditorSceneManager.CloseScene(copia, true);
                Repaint();
            }
        }

        private void Restaurar()
        {
            if (!previa || !scooby || !cameraAtual || EditorApplication.isPlaying) return;
            Scene cena = SceneManager.GetActiveScene();
            if (!cena.IsValid() || String.IsNullOrEmpty(cena.path))
            { EditorUtility.DisplayDialog("52B", "Salve sua cena antes de restaurar.", "OK"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EditorUtility.DisplayDialog("SR52B - Recuperar camera", "Criar backup da cena atual e restaurar " +
                "somente Scooby_Visao_Olhos da cena anterior a Etapa 52? Scooby, paredes, moveis e controles nao serao alterados.",
                "FAZER BACKUP E RESTAURAR", "Cancelar")) return;
            try
            {
                const string dir = "Assets/SausageRun52/Backups52B";
                Directory.CreateDirectory(dir);
                string bak = AssetDatabase.GenerateUniqueAssetPath(dir + "/" +
                    Path.GetFileNameWithoutExtension(cena.path) + "_antes52B.unity");
                File.Copy(cena.path, bak);
                AssetDatabase.ImportAsset(bak);
                Undo.IncrementCurrentGroup();
                int grupo = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("SR52B - Recuperar camera Scooby");
                foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (b == null || !b.enabled) continue;
                    string tipo = b.GetType().Name;
                    if (tipo == "Scooby49SeguirSuperficieOcular" || tipo == "ScoobyCamera43PrimeiraPessoa" ||
                        tipo == "Scooby47SomenteMalhaOriginalNaCamera")
                    { Undo.RecordObject(b, "52B: desligar antigo controlador"); b.enabled = false; }
                }
                foreach (MonoBehaviour b in cameraAtual.GetComponents<MonoBehaviour>())
                {
                    if (b == null || !b.enabled) continue;
                    if (b.GetType().Name == "SR52CameraGuard")
                    { Undo.RecordObject(b, "52B: desligar guard antigo"); b.enabled = false; }
                }
                Undo.SetTransformParent(cameraAtual.transform, scooby, "52B: parent camera Scooby");
                Undo.RecordObject(cameraAtual.transform, "52B: posicao e rotacao original");
                cameraAtual.transform.localPosition = posicaoNaRaiz;
                cameraAtual.transform.localRotation = rotacaoNaRaiz;
                cameraAtual.transform.localScale = Vector3.one;
                Undo.RecordObject(cameraAtual, "52B: renderizacao original");
                cameraAtual.fieldOfView = fov;
                cameraAtual.nearClipPlane = near;
                cameraAtual.farClipPlane = far;
                cameraAtual.cullingMask = mask | 1;
                cameraAtual.enabled = true;
                Undo.CollapseUndoOperations(grupo);
                EditorSceneManager.MarkSceneDirty(cena);
                EditorSceneManager.SaveScene(cena);
                mensagem = "CAMERA RESTAURADA. Cena de seguranca: " + bak +
                    "\nA protecao SR52 foi desativada ate recalibrar. Confirme o Game View no Play Mode.";
                Debug.Log("[SR52B] " + mensagem, cameraAtual);
                EditorUtility.DisplayDialog("SR52B", mensagem, "OK");
                previa = false;
            }
            catch (Exception ex)
            { Debug.LogException(ex); mensagem = "FALHA: " + ex.Message + ". Restaure o backup se necessario."; }
        }
    }
}
#endif
