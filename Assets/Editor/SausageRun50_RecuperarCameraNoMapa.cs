#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 50: restaura APENAS a camera do Scooby a partir do backup imediatamente
/// anterior a Etapa 49. Nao altera personagens, fisica, meshes, animacoes ou fase.
/// Se a copia anterior nao estiver disponivel, NAO inventa coordenadas.
/// </summary>
public sealed class SausageRun50_RecuperarCameraNoMapa : EditorWindow
{
    private SceneAsset backup49;
    private Transform scooby;
    private Camera cameraOlhos;
    private bool incluirLayerDefault = true;
    private bool desligarCameraDuplicada = true;
    private bool previewValida;
    private Vector3 posicaoLocalSalva;
    private Quaternion rotacaoLocalSalva;
    private float fovSalvo, nearSalvo, farSalvo;
    private int maskSalva;
    private string diagnostico = "Etapa 50: selecione o backup anterior a 49 e faca a analise.";

    [MenuItem("Sausage Run/50 - RECUPERAR camera do Scooby dentro do mapa")]
    private static void Abrir() => GetWindow<SausageRun50_RecuperarCameraNoMapa>("Scooby 50 - Recuperar camera");

    [MenuItem("Tools/Scooby/50 - Recuperar camera (alternativo)")]
    private static void AbrirTools() => Abrir();

    private static Transform Achar(Scene cena, string nome)
    {
        if (!cena.IsValid() || !cena.isLoaded) return null;
        foreach (GameObject go in cena.GetRootGameObjects())
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t;
        return null;
    }

    private static Camera AcharCamera(Scene cena, string nome)
    {
        Transform t = Achar(cena, nome);
        return t != null ? t.GetComponent<Camera>() : null;
    }

    private void OnEnable()
    {
        Detectar();
        SceneView.duringSceneGui += DesenharPrevia;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= DesenharPrevia;
    }

    private void Detectar()
    {
        previewValida = false;
        Scene atual = SceneManager.GetActiveScene();
        scooby = Achar(atual, "Scooby");
        cameraOlhos = AcharCamera(atual, "Scooby_Visao_Olhos");
        if (backup49 == null)
        {
            string[] ids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_SausageRun3D/Backups/Etapa49" });
            // Nao escolher backup da Etapa 50 como fonte, nem outra etapa antiga.
            Array.Sort(ids, (a, b) => String.CompareOrdinal(AssetDatabase.GUIDToAssetPath(b), AssetDatabase.GUIDToAssetPath(a)));
            foreach (string id in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (!path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) continue;
                if (path.IndexOf("antes49", StringComparison.OrdinalIgnoreCase) < 0) continue;
                backup49 = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                if (backup49 != null) break;
            }
        }
        diagnostico = "Cena atual: " + atual.path + "\nScooby: " + (scooby ? "OK" : "NAO ACHOU") +
                      " | Scooby_Visao_Olhos: " + (cameraOlhos ? "OK" : "NAO ACHOU") +
                      "\nBackup 49: " + (backup49 ? AssetDatabase.GetAssetPath(backup49) : "NAO ACHOU") +
                      "\nA camera da etapa 49 segue o osso Head via LateUpdate. Esta ferramenta retira esse vinculo e restaura a posicao de antes da Etapa 49.";
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 50 | CAMERA DE VOLTA AO CORREDOR", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("O video mostra o Scooby dentro da fase, mas a Game View mostra apenas o ceu. " +
            "Recuperaremos APENAS a camera do backup anterior a Etapa 49: posicao, orientacao, FOV, near/far e mascara. " +
            "Sem reposicionar o Scooby ou alterar WASD/fisica.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR SCOOBY / CAMERA / BACKUP 49", GUILayout.Height(32))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby - raiz real", scooby, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        SceneAsset anterior = (SceneAsset)EditorGUILayout.ObjectField("Cena antes da 49 (backup)", backup49, typeof(SceneAsset), false);
        if (backup49 != anterior) { backup49 = anterior; previewValida = false; }
        incluirLayerDefault = EditorGUILayout.ToggleLeft("Garantir que a camera renderize a camada Default (paredes/piso)", incluirLayerDefault);
        desligarCameraDuplicada = EditorGUILayout.ToggleLeft("Desativar CameraScooby/Main Camera duplicadas, se estiverem ativas", desligarCameraDuplicada);
        using (new EditorGUI.DisabledScope(scooby == null || cameraOlhos == null || backup49 == null || EditorApplication.isPlaying))
            if (GUILayout.Button("2. LER O BACKUP E MOSTRAR PREVIA (SEM MODIFICAR)", GUILayout.Height(38))) LerPrevia();
        if (previewValida)
        {
            EditorGUILayout.LabelField("Camera relativa a Scooby: " + posicaoLocalSalva.ToString("F4"));
            EditorGUILayout.LabelField("Rotacao relativa: " + rotacaoLocalSalva.eulerAngles.ToString("F2"));
            EditorGUILayout.LabelField("FOV: " + fovSalvo.ToString("F1") + " | Near: " + nearSalvo.ToString("F3") + " | Mask: " + maskSalva);
            if (GUILayout.Button("ENQUADRAR PREVIA NO SCENE VIEW"))
            {
                SceneView sv = SceneView.lastActiveSceneView;
                if (sv != null) sv.LookAt(scooby.TransformPoint(posicaoLocalSalva), scooby.rotation * rotacaoLocalSalva, 0.5f);
            }
        }
        using (new EditorGUI.DisabledScope(!previewValida || EditorApplication.isPlaying))
            if (GUILayout.Button("3. FAZER BACKUP DA CENA E RECUPERAR SOMENTE A CAMERA", GUILayout.Height(43))) Aplicar();
        EditorGUILayout.HelpBox(diagnostico, previewValida ? MessageType.Info : MessageType.Warning);
        EditorGUILayout.HelpBox("Se nao houver backup da Etapa 49, a ferramenta NAO altera a cena. " +
            "Nao execute as etapas 43, 47, 48 ou 49 novamente depois da recuperacao.", MessageType.None);
    }

    private void DesenharPrevia(SceneView sv)
    {
        if (!previewValida || !scooby) return;
        Vector3 p = scooby.TransformPoint(posicaoLocalSalva);
        Vector3 f = (scooby.rotation * rotacaoLocalSalva) * Vector3.forward;
        Handles.color = Color.green;
        Handles.SphereHandleCap(0, p, Quaternion.identity, HandleUtility.GetHandleSize(p) * .14f, EventType.Repaint);
        Handles.DrawLine(p, p + f * .35f);
        Handles.Label(p + Vector3.up * .08f, "50 - CAMARA ANTES DA 49");
    }

    private void LerPrevia()
    {
        previewValida = false;
        if (EditorApplication.isPlaying) return;
        string path = AssetDatabase.GetAssetPath(backup49);
        Scene atual = SceneManager.GetActiveScene();
        if (String.IsNullOrWhiteSpace(path) || !File.Exists(path) || path == atual.path)
        { diagnostico = "Backup invalido, ausente ou igual a cena atual. Nenhuma alteracao."; return; }
        Scene backupAberta = default(Scene);
        try
        {
            backupAberta = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            Transform raizOrigem = Achar(backupAberta, "Scooby");
            Camera cameraOrigem = AcharCamera(backupAberta, "Scooby_Visao_Olhos");
            if (raizOrigem == null || cameraOrigem == null)
                throw new InvalidOperationException("O backup nao contem Scooby e Scooby_Visao_Olhos. Escolha o backup correto.");
            posicaoLocalSalva = raizOrigem.InverseTransformPoint(cameraOrigem.transform.position);
            rotacaoLocalSalva = Quaternion.Inverse(raizOrigem.rotation) * cameraOrigem.transform.rotation;
            fovSalvo = cameraOrigem.fieldOfView;
            nearSalvo = cameraOrigem.nearClipPlane;
            farSalvo = cameraOrigem.farClipPlane;
            maskSalva = cameraOrigem.cullingMask;
            float d = posicaoLocalSalva.magnitude;
            if (float.IsNaN(d) || float.IsInfinity(d) || d > 4.0f || float.IsNaN(fovSalvo) || float.IsInfinity(fovSalvo) || fovSalvo < 10f || fovSalvo > 175f)
                throw new InvalidOperationException("Camera do backup esta distante demais da raiz ou possui FOV invalido. Nao aplicarei posicao insegura: " + posicaoLocalSalva);
            previewValida = true;
            diagnostico = "PREVIA OBTIDA DA CENA ANTES DA 49. Distancia ao Scooby: " + d.ToString("F3") +
                          " unidade(s).\nPosicao e orientacao calculadas RELATIVAMENTE a raiz do Scooby. " +
                          "A cena atual nao foi alterada. Confira a esfera verde no Scene View.";
            SceneView.RepaintAll();
        }
        catch (Exception ex) { diagnostico = "LEITURA BLOQUEADA: " + ex.Message; Debug.LogWarning("[Scooby50] " + diagnostico); }
        finally
        {
            if (backupAberta.IsValid() && backupAberta.isLoaded)
                EditorSceneManager.CloseScene(backupAberta, true);
            Repaint();
        }
    }

    private static bool ControladorDePosicaoConflitante(string name)
    {
        return name == "Scooby49SeguirSuperficieOcular" ||
               name == "ScoobyCamera43PrimeiraPessoa" ||
               name == "ScoobyCamera42Referencia" ||
               name == "ScoobyCabecaLivre40" ||
               name == "Scooby44OcultacaoInterna" ||
               name == "Scooby45VisaoExterna" ||
               name == "Scooby46ApenasFacesExternas" ||
               name == "Scooby47SomenteMalhaOriginalNaCamera";
    }

    private void Aplicar()
    {
        if (!previewValida || EditorApplication.isPlaying || scooby == null || cameraOlhos == null) return;
        Scene atual = SceneManager.GetActiveScene();
        if (String.IsNullOrEmpty(atual.path))
        { EditorUtility.DisplayDialog("Scooby 50", "Salve a cena antes da instalacao.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Scooby 50 - RECUPERAR", "Apenas a camera sera recuperada de antes da Etapa 49. " +
            "O Scooby e a fase NAO serao movidos. Um backup adicional da cena atual sera criado.\n\n" +
            "Prosseguir?", "FAZER BACKUP E RECUPERAR", "Cancelar")) return;
        try
        {
            const string pasta = "Assets/_SausageRun3D/Backups/Etapa50";
            Directory.CreateDirectory(pasta);
            string destino = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(atual.path) + "_antes50.unity");
            File.Copy(atual.path, destino);
            AssetDatabase.ImportAsset(destino);
            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Scooby50 - Camera dentro do mapa sem alteracoes na fase");
            int desligados = 0;
            foreach (MonoBehaviour mb in scooby.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || !mb.enabled || !ControladorDePosicaoConflitante(mb.GetType().Name)) continue;
                Undo.RecordObject(mb, "50: Desativar controlador de camera conflitante");
                mb.enabled = false;
                desligados++;
            }
            Undo.SetTransformParent(cameraOlhos.transform, scooby, "50: Reassociar camera a raiz Scooby");
            Undo.RecordObject(cameraOlhos.transform, "50: Recuperar posicao/rotacao camera anterior 49");
            cameraOlhos.transform.localPosition = posicaoLocalSalva;
            cameraOlhos.transform.localRotation = rotacaoLocalSalva;
            cameraOlhos.transform.localScale = Vector3.one;
            Undo.RecordObject(cameraOlhos, "50: Restaurar mascara/fov/near da camera");
            cameraOlhos.fieldOfView = fovSalvo;
            cameraOlhos.nearClipPlane = nearSalvo;
            cameraOlhos.farClipPlane = farSalvo;
            cameraOlhos.cullingMask = maskSalva | (incluirLayerDefault ? 1 << 0 : 0);
            cameraOlhos.enabled = true;
            // Nao modificar controllers do jogador, captura, agachamento nem animações.
            if (desligarCameraDuplicada)
            {
                Camera[] cams = AcharTodasCameras(atual);
                foreach (Camera c in cams)
                {
                    if (c == null || c == cameraOlhos || !c.enabled) continue;
                    if (c.name != "CameraScooby" && c.name != "Main Camera") continue;
                    Undo.RecordObject(c, "50: Desativar segunda camera da cena");
                    c.enabled = false;
                    AudioListener listener = c.GetComponent<AudioListener>();
                    if (listener != null && listener.enabled)
                    { Undo.RecordObject(listener, "50: Desligar audio duplicado"); listener.enabled = false; }
                }
            }
            AudioListener principal = cameraOlhos.GetComponent<AudioListener>();
            if (principal != null && !principal.enabled)
            { Undo.RecordObject(principal, "50: Habilitar audio da camera de olhos"); principal.enabled = true; }
            Undo.CollapseUndoOperations(undo);
            EditorSceneManager.MarkSceneDirty(atual);
            EditorSceneManager.SaveScene(atual);
            diagnostico = "APLICADO: camara restaurada do backup anterior 49. " + desligados +
                          " controlador(es) conflitante(s) desativado(s).\nBackup desta instalacao: " + destino +
                          "\nTeste em Play Mode. Isto recupera a camera do mapa; NAO afirma corrigir o clipping anatomico.";
            Debug.Log("[Scooby50] " + diagnostico, cameraOlhos);
            EditorUtility.DisplayDialog("Scooby 50", diagnostico, "OK");
            previewValida = false;
        }
        catch (Exception e)
        {
            diagnostico = "Falha: " + e.Message + ". Consulte o Console; nenhuma garantia de mudanca completa.";
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Scooby 50", diagnostico, "OK");
        }
        Repaint();
    }

    private static Camera[] AcharTodasCameras(Scene cena)
    {
        System.Collections.Generic.List<Camera> lista = new System.Collections.Generic.List<Camera>();
        if (cena.IsValid())
            foreach (GameObject raiz in cena.GetRootGameObjects())
                lista.AddRange(raiz.GetComponentsInChildren<Camera>(true));
        return lista.ToArray();
    }
}
#endif
