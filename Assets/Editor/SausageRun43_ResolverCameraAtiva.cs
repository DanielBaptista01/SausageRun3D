#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 43: seleciona a CAMERA QUE REALMENTE ESTA RENDERIZANDO,
/// evita sobreposicao de cameras, instala uma ancora de olhos aplicada em runtime.
/// Nao altera qualquer script de WASD, fisica, animacao ou malha 3D.
/// </summary>
public sealed class SausageRun43_ResolverCameraAtiva : EditorWindow
{
    private Transform scooby;
    private Transform visual;
    private Camera cameraPrincipal;
    private readonly List<Camera> camerasScooby = new List<Camera>();
    private Vector3 ancora = new Vector3(0f, .51f, .84f);
    private float fov = 76f;
    private float near = .10f;
    private bool desativarOutrasCameras = true;
    private bool desativarEyeSettingsQueSobrescrevem = true;
    private bool ocultarOrelhasSeparadas = true;
    private bool preservarAgachamento = true;
    private string informacao = "";
    private Vector2 scroll;

    [MenuItem("Sausage Run/43 - CORRIGIR camera ativa e vista do Scooby", false, 430)]
    [MenuItem("Tools/Sausage Run/43 - Corrigir camera duplicada ou dentro da cabeca", false, 430)]
    private static void Abrir()
    {
        SausageRun43_ResolverCameraAtiva janela = GetWindow<SausageRun43_ResolverCameraAtiva>(false, "Scooby - Camera 43", true);
        janela.minSize = new Vector2(530, 595);
        janela.Localizar();
        janela.Show();
    }

    private static Transform EncontrarPorNome(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name, nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private static MonoBehaviour EncontrarControlador(Transform raiz)
    {
        if (raiz == null) return null;
        foreach (MonoBehaviour b in raiz.GetComponents<MonoBehaviour>())
            if (b != null && b.GetType().Name == "ScoobyController") return b;
        return null;
    }

    private void OnEnable()
    {
        if (scooby == null) Localizar();
    }

    private void Localizar()
    {
        camerasScooby.Clear();
        GameObject go = GameObject.Find("Scooby");
        if (go == null)
        {
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name == "Scooby" && t.gameObject.scene.IsValid()) { go = t.gameObject; break; }
        }
        scooby = go != null ? go.transform : null;
        cameraPrincipal = null;
        visual = null;
        if (scooby == null) { informacao = "Scooby nao encontrado na cena ativa."; return; }
        visual = EncontrarPorNome(scooby, "Scooby_Visual3D");
        if (visual == null) visual = EncontrarPorNome(scooby, "Scooby_GameRig");

        camerasScooby.AddRange(scooby.GetComponentsInChildren<Camera>(true));
        // Preferir camera renderizando ativamente com tag MainCamera; nao escolher apenas por nome.
        foreach (Camera c in camerasScooby)
            if (c != null && c.enabled && c.gameObject.activeInHierarchy && c.CompareTag("MainCamera"))
            { cameraPrincipal = c; break; }
        if (cameraPrincipal == null)
            foreach (Camera c in camerasScooby)
                if (c != null && c.enabled && c.gameObject.activeInHierarchy)
                { cameraPrincipal = c; break; }
        if (cameraPrincipal == null)
        {
            Transform t = EncontrarPorNome(scooby, "Scooby_Visao_Olhos");
            if (t != null) cameraPrincipal = t.GetComponent<Camera>();
        }
        if (cameraPrincipal == null && camerasScooby.Count > 0) cameraPrincipal = camerasScooby[0];
        if (cameraPrincipal == null) { informacao = "Nenhuma Camera sob Scooby."; return; }

        ScoobyCamera43PrimeiraPessoa atual = cameraPrincipal.GetComponent<ScoobyCamera43PrimeiraPessoa>();
        if (atual != null)
        {
            ancora = atual.olhosNaRaiz;
            preservarAgachamento = atual.preservarOscilacaoEAgachamento;
            ocultarOrelhasSeparadas = atual.ocultarOrelhasApenasNestaCamera;
        }
        else
        {
            Vector3 posAnterior = scooby.InverseTransformPoint(cameraPrincipal.transform.position);
            // Correcao 42 colocava z=.57, ainda perto das orelhas. Nao acumular deslocamentos.
            ancora = new Vector3(0f, Mathf.Clamp(posAnterior.y + .025f, .42f, .64f),
                Mathf.Max(.78f, Mathf.Min(1.05f, posAnterior.z + .24f)));
            Transform olhos = EncontrarPorNome(scooby, "Scooby41_Olhos");
            if (olhos != null)
            {
                Transform e = EncontrarPorNome(olhos, "Olho_Esquerdo");
                Transform d = EncontrarPorNome(olhos, "Olho_Direito");
                if (e != null && d != null)
                {
                    Vector3 centro = scooby.InverseTransformPoint((e.position + d.position) * .5f);
                    ancora.y = Mathf.Clamp(centro.y + .045f, .42f, .69f);
                    ancora.z = Mathf.Max(ancora.z, centro.z + .23f);
                }
            }
        }
        fov = cameraPrincipal.fieldOfView;
        near = Mathf.Clamp(cameraPrincipal.nearClipPlane, .08f, .18f);
        int ativas = 0;
        foreach (Camera c in camerasScooby)
            if (c != null && c.enabled && c.gameObject.activeInHierarchy) ativas++;
        informacao = "Encontradas " + camerasScooby.Count + " cameras sob Scooby, " + ativas + " ativas. " +
            "Camera proposta: " + cameraPrincipal.name + ". Verifique a lista antes de aplicar.";
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("CORRECAO 43 | CAMERA QUE APARECE NO GAME", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("O video mostra CameraScooby + Scooby_Visao_Olhos na mesma hierarquia. " +
            "A etapa 42 alterava uma camera pelo nome, sem confirmar qual gerava a imagem. " +
            "Esta etapa escolhe a camera correta e fixa seu ponto de visao DURANTE o Play Mode. " +
            "Nao altera WASD, o modelo ou o angulo do mouse.", MessageType.Info);
        if (GUILayout.Button("1. LOCALIZAR CAMERAS ATIVAS", GUILayout.Height(29))) Localizar();
        if (!string.IsNullOrEmpty(informacao)) EditorGUILayout.HelpBox(informacao, MessageType.None);

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("Scooby raiz", scooby, typeof(Transform), true);
            EditorGUILayout.ObjectField("Scooby visual", visual, typeof(Transform), true);
        }
        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("CAMERAS EXISTENTES - escolha a que deveria gerar o Game", EditorStyles.boldLabel);
        foreach (Camera c in camerasScooby)
        {
            if (c == null) continue;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(c.name + (c.enabled && c.gameObject.activeInHierarchy ? "  [ATIVA]" : "  [inativa]"), GUILayout.MinWidth(230));
            if (c == cameraPrincipal) GUILayout.Label("SELECIONADA", EditorStyles.boldLabel, GUILayout.Width(104));
            else if (GUILayout.Button("USAR ESTA", GUILayout.Width(104)))
            {
                cameraPrincipal = c;
                Vector3 p = scooby.InverseTransformPoint(c.transform.position);
                ancora = new Vector3(0f, Mathf.Clamp(p.y + .02f,.4f,.7f), Mathf.Max(.78f,p.z+.2f));
                fov = c.fieldOfView;
                near = .1f;
            }
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("POSICAO EM RELACAO AO SCOOBY (SEM MOVER O PERSONAGEM)", EditorStyles.boldLabel);
        ancora.x = EditorGUILayout.Slider("X - centro do rosto", ancora.x, -.13f, .13f);
        ancora.y = EditorGUILayout.Slider("Y - altura dos olhos", ancora.y, .35f, .80f);
        ancora.z = EditorGUILayout.Slider("Z - para frente", ancora.z, .40f, 1.40f);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+0,05 Z", GUILayout.Height(25))) ancora.z = Mathf.Min(1.4f,ancora.z+.05f);
        if (GUILayout.Button("-0,05 Z", GUILayout.Height(25))) ancora.z = Mathf.Max(.4f,ancora.z-.05f);
        if (GUILayout.Button("+0,03 Y", GUILayout.Height(25))) ancora.y = Mathf.Min(.8f,ancora.y+.03f);
        if (GUILayout.Button("-0,03 Y", GUILayout.Height(25))) ancora.y = Mathf.Max(.35f,ancora.y-.03f);
        EditorGUILayout.EndHorizontal();
        fov = EditorGUILayout.Slider("Campo de visao", fov, 68f, 90f);
        near = EditorGUILayout.Slider("Near Clip", near, .07f, .20f);
        desativarOutrasCameras = EditorGUILayout.ToggleLeft("Desativar outras cameras ativas SOB SCOOBY", desativarOutrasCameras);
        desativarEyeSettingsQueSobrescrevem = EditorGUILayout.ToggleLeft("Desativar EyeViewSettings se estiver sobrescrevendo posicao", desativarEyeSettingsQueSobrescrevem);
        preservarAgachamento = EditorGUILayout.ToggleLeft("Preservar agachamento e leve oscilacao de passos", preservarAgachamento);
        ocultarOrelhasSeparadas = EditorGUILayout.ToggleLeft("Ocultar apenas malhas de orelhas separadas nesta camera", ocultarOrelhasSeparadas);

        int qtdRender = visual != null ? visual.GetComponentsInChildren<Renderer>(true).Length : 0;
        EditorGUILayout.HelpBox("O modelo tem " + qtdRender + " Renderers visuais detectados. " +
            (qtdRender <= 1 ? "Se as orelhas e a cabeca forem UM UNICO mesh do FBX, nao e possivel oculta-las individualmente por camera. " : "Orelhas em malhas separadas podem ser ocultadas apenas nesta camera. ") +
            "Use o teste no Play Mode para refinar o ponto de visao. Focinho visivel depende da geometria do FBX.", MessageType.Warning);

        using (new EditorGUI.DisabledScope(cameraPrincipal == null || scooby == null || EditorApplication.isPlaying))
        {
            if (GUILayout.Button("2. BACKUP E INSTALAR CORRECAO 43", GUILayout.Height(38))) Aplicar();
            if (GUILayout.Button("AJUSTAR NOVAMENTE (SEM NOVO BACKUP)", GUILayout.Height(26))) AplicarSemBackup();
            if (GUILayout.Button("VER PELO ANGULO DA CAMERA NO SCENE VIEW", GUILayout.Height(27))) VerPelaCamera();
            if (GUILayout.Button("DESINSTALAR 43 E RESTAURAR POSICAO ANTERIOR", GUILayout.Height(26))) Restaurar();
        }
        EditorGUILayout.HelpBox("IMPORTANTE: os valores sao gravados na camera selecionada. Em Play Mode, " +
            "o componente ScoobyCamera43PrimeiraPessoa reaplica a posicao APOS os scripts antigos. " +
            "Ele nao altera rotacao ou WASD. Pare o Play Mode antes de instalar.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private bool PrepararBackup()
    {
        Scene cena = scooby.gameObject.scene;
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("Correcao 43", "Salve a cena .unity antes de aplicar.", "OK"); return false; }
        if (!EditorSceneManager.SaveScene(cena)) return false;
        const string pasta = "Assets/_SausageRun3D/Backups/Etapa43";
        Directory.CreateDirectory(pasta);
        string backup = pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes43_" + DateTime.Now.ToString("yyyyMMdd_HHmmssfff") + ".unity";
        if (!AssetDatabase.CopyAsset(cena.path, backup))
        { EditorUtility.DisplayDialog("Correcao 43", "Falha ao criar backup. Nada foi alterado.", "OK"); return false; }
        Debug.Log("[Sausage Run 43] Backup criado: " + backup);
        return true;
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying || scooby == null || cameraPrincipal == null) return;
        if (!PrepararBackup()) return;
        AplicarSemBackup();
    }

    private void AplicarSemBackup()
    {
        if (EditorApplication.isPlaying || scooby == null || cameraPrincipal == null) return;
        if (!EditorUtility.DisplayDialog("Correcao 43", "Aplicar somente na camera do Scooby? " +
            "Camera selecionada: " + cameraPrincipal.name + ". Nao altera WASD, personagens, objetos nem materiais.", "APLICAR", "CANCELAR")) return;

        ScoobyCamera43PrimeiraPessoa corr = cameraPrincipal.GetComponent<ScoobyCamera43PrimeiraPessoa>();
        if (corr == null) corr = Undo.AddComponent<ScoobyCamera43PrimeiraPessoa>(cameraPrincipal.gameObject);
        Undo.RecordObject(corr, "Configurar camera 43");
        Undo.RecordObject(cameraPrincipal.transform, "Reposicionar camera 43");
        Undo.RecordObject(cameraPrincipal, "Ajustar clip camera 43");

        // Guardar valores originais APENAS na primeira instalacao, antes de mudar as cameras.
        if (!corr.instalacaoRegistrada)
        {
            corr.instalacaoRegistrada = true;
            corr.posicaoAnteriorRaiz = scooby.InverseTransformPoint(cameraPrincipal.transform.position);
            corr.fovAnterior = cameraPrincipal.fieldOfView;
            corr.nearAnterior = cameraPrincipal.nearClipPlane;
            corr.camerasConhecidas = camerasScooby.ToArray();
            corr.estadosOriginais = new bool[camerasScooby.Count];
            List<AudioListener> ouvintes = new List<AudioListener>();
            List<bool> estadosAudio = new List<bool>();
            for (int i = 0; i < camerasScooby.Count; i++)
            {
                Camera c = camerasScooby[i];
                corr.estadosOriginais[i] = c != null && c.enabled;
                if (c != null)
                {
                    AudioListener a = c.GetComponent<AudioListener>();
                    if (a != null) { ouvintes.Add(a); estadosAudio.Add(a.enabled); }
                }
            }
            corr.audioConhecidos = ouvintes.ToArray();
            corr.estadosAudioOriginais = estadosAudio.ToArray();
            foreach (MonoBehaviour b in cameraPrincipal.GetComponents<MonoBehaviour>())
                if (b != null && b.GetType().Name == "ScoobyEyeViewSettings")
                { corr.eyeSettingsAntigo = b; corr.eyeSettingsEraAtivo = b.enabled; break; }
        }
        if (!corr.enabled) corr.enabled = true;
        corr.scoobyRaiz = scooby;
        corr.scoobyVisual = visual;
        corr.controladorMovimento = EncontrarControlador(scooby);
        // Sincroniza o campo de PITCH do controlador com a camera que de fato renderiza.
        // Nao altera movimento, WASD, sensibilidade ou rotacao Y do Scooby.
        if (corr.controladorMovimento != null)
        {
            SerializedObject controladorSerializado = new SerializedObject(corr.controladorMovimento);
            SerializedProperty refCam = controladorSerializado.FindProperty("cameraScooby");
            if (refCam != null)
            {
                if (!corr.referenciaControladorRegistrada)
                {
                    corr.referenciaCameraControladorAnterior = refCam.objectReferenceValue as Camera;
                    corr.referenciaControladorRegistrada = true;
                }
                if (refCam.objectReferenceValue != cameraPrincipal)
                {
                    Undo.RecordObject(corr.controladorMovimento, "Apontar pitch para camera ativa");
                    refCam.objectReferenceValue = cameraPrincipal;
                    controladorSerializado.ApplyModifiedProperties();
                    EditorUtility.SetDirty(corr.controladorMovimento);
                }
            }
        }
        corr.olhosNaRaiz = ancora;
        corr.fixarPosicaoNoFinalDoFrame = true;
        corr.preservarOscilacaoEAgachamento = preservarAgachamento;
        corr.ocultarOrelhasApenasNestaCamera = ocultarOrelhasSeparadas;

        cameraPrincipal.transform.position = scooby.TransformPoint(ancora);
        cameraPrincipal.fieldOfView = fov;
        cameraPrincipal.nearClipPlane = near;
        cameraPrincipal.enabled = true;

        if (desativarOutrasCameras)
        {
            foreach (Camera c in camerasScooby)
            {
                if (c == null || c == cameraPrincipal || !c.enabled) continue;
                Undo.RecordObject(c, "Desativar camera FP duplicada");
                c.enabled = false;
                AudioListener listener = c.GetComponent<AudioListener>();
                if (listener != null && listener.enabled && cameraPrincipal.GetComponent<AudioListener>() != null)
                { Undo.RecordObject(listener,"Desativar audio duplicado"); listener.enabled = false; }
                EditorUtility.SetDirty(c);
            }
        }

        if (desativarEyeSettingsQueSobrescrevem)
        {
            foreach (MonoBehaviour script in cameraPrincipal.GetComponents<MonoBehaviour>())
                if (script != null && script.GetType().Name == "ScoobyEyeViewSettings" && script.enabled)
                { Undo.RecordObject(script,"Desativar posicionador antigo"); script.enabled = false; EditorUtility.SetDirty(script); }
        }
        EditorUtility.SetDirty(corr);
        EditorUtility.SetDirty(cameraPrincipal);
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        Selection.activeGameObject = cameraPrincipal.gameObject;
        EditorUtility.DisplayDialog("Correcao 43", "Instalada em: " + cameraPrincipal.name +
            "\n\nA camera sera posicionada depois dos scripts antigos em Play Mode. " +
            "Teste olhando para frente, baixo e cima. O WASD nao foi modificado.", "OK");
        Repaint();
    }

    private void VerPelaCamera()
    {
        if (cameraPrincipal == null) return;
        Selection.activeGameObject = cameraPrincipal.gameObject;
        SceneView cena = SceneView.lastActiveSceneView;
        if (cena != null) { cena.AlignViewToObject(cameraPrincipal.transform); cena.Repaint(); }
    }

    private void Restaurar()
    {
        if (cameraPrincipal == null) return;
        if (!EditorUtility.DisplayDialog("Remover 43", "Remover apenas a ancora 43 e reativar as cameras " +
            "do Scooby? A posicao anterior exata deve ser restaurada pelo backup da cena, se necessario.", "REMOVER 43", "CANCELAR")) return;
        ScoobyCamera43PrimeiraPessoa corr = cameraPrincipal.GetComponent<ScoobyCamera43PrimeiraPessoa>();
        if (corr == null || !corr.instalacaoRegistrada)
        {
            informacao = "Nao ha ajustes 43 registrados. Use o backup para restaurar a cena.";
            return;
        }
        Undo.RecordObject(cameraPrincipal.transform, "Restaurar camera antes da 43");
        Undo.RecordObject(cameraPrincipal, "Restaurar FOV e clip");
        cameraPrincipal.transform.position = scooby.TransformPoint(corr.posicaoAnteriorRaiz);
        cameraPrincipal.fieldOfView = corr.fovAnterior;
        cameraPrincipal.nearClipPlane = corr.nearAnterior;
        if (corr.camerasConhecidas != null && corr.estadosOriginais != null)
        {
            int n = Mathf.Min(corr.camerasConhecidas.Length, corr.estadosOriginais.Length);
            for (int i = 0; i < n; i++)
            {
                Camera c = corr.camerasConhecidas[i];
                if (c == null) continue;
                Undo.RecordObject(c, "Restaurar estado de camera");
                c.enabled = corr.estadosOriginais[i];
                EditorUtility.SetDirty(c);
            }
        }
        if (corr.audioConhecidos != null && corr.estadosAudioOriginais != null)
        {
            int n = Mathf.Min(corr.audioConhecidos.Length, corr.estadosAudioOriginais.Length);
            for (int i = 0; i < n; i++)
            {
                AudioListener a = corr.audioConhecidos[i];
                if (a == null) continue;
                Undo.RecordObject(a, "Restaurar ouvinte de audio");
                a.enabled = corr.estadosAudioOriginais[i];
            }
        }
        if (corr.eyeSettingsAntigo != null)
        { Undo.RecordObject(corr.eyeSettingsAntigo, "Restaurar EyeView"); corr.eyeSettingsAntigo.enabled = corr.eyeSettingsEraAtivo; }
        if (corr.referenciaControladorRegistrada && corr.controladorMovimento != null)
        {
            SerializedObject controle = new SerializedObject(corr.controladorMovimento);
            SerializedProperty refCam = controle.FindProperty("cameraScooby");
            if (refCam != null)
            {
                Undo.RecordObject(corr.controladorMovimento, "Restaurar camera do controle");
                refCam.objectReferenceValue = corr.referenciaCameraControladorAnterior;
                controle.ApplyModifiedProperties();
                EditorUtility.SetDirty(corr.controladorMovimento);
            }
        }
        Undo.DestroyObjectImmediate(corr);
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        informacao = "Componente 43 removido, posicao e estados originais das cameras restaurados.";
    }
}
#endif
