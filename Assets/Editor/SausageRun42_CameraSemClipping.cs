#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Posiciona a camera FORA da parte posterior da cabeca do Scooby.
/// A etapa 41 recuava no eixo Z: neste instalador avancamos, em vez de recuar.
/// Nao altera scripts de controle, materiais, modelo, ou objetos do cenario.
/// </summary>
public sealed class SausageRun42_CameraSemClipping : EditorWindow
{
    private Transform scooby;
    private Camera olhos;
    private Transform modelo;
    private Vector3 referenciaAnterior;
    private bool referenciaValida;

    private float alturaNaRaiz = 0.48f;
    private float avancoNaRaiz = 0.57f;
    private float lateralNaRaiz = 0f;
    private float campoDeVisao = 78f;
    private float corteProximo = 0.045f;
    private string mensagem = "";

    [MenuItem("Sausage Run/42 - Corrigir camera DENTRO da cabeca do Scooby", false, 420)]
    [MenuItem("Tools/Sausage Run/42 - Camera sem atravessar o Scooby", false, 420)]
    private static void Abrir()
    {
        SausageRun42_CameraSemClipping janela = GetWindow<SausageRun42_CameraSemClipping>(false, "Scooby - Camera 42", true);
        janela.minSize = new Vector2(480f, 550f);
        janela.Detectar();
        janela.Show();
    }

    private void OnEnable()
    {
        if (scooby == null) Detectar();
    }

    private static Transform Procurar(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        Transform[] todas = raiz.GetComponentsInChildren<Transform>(true);
        foreach (Transform t in todas)
            if (string.Equals(t.name, nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private static Transform ProcurarScooby()
    {
        GameObject encontrado = GameObject.Find("Scooby");
        if (encontrado != null) return encontrado.transform;
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (string.Equals(t.name, "Scooby", StringComparison.OrdinalIgnoreCase) && t.gameObject.scene.IsValid())
                return t;
        }
        return null;
    }

    private void Detectar()
    {
        scooby = ProcurarScooby();
        olhos = null;
        modelo = null;
        referenciaValida = false;
        mensagem = "";
        if (scooby == null) { mensagem = "Nao foi encontrado o objeto Scooby na cena ativa."; return; }

        Transform cam = Procurar(scooby, "Scooby_Visao_Olhos");
        if (cam != null) olhos = cam.GetComponent<Camera>();
        if (olhos == null)
        {
            foreach (Camera c in scooby.GetComponentsInChildren<Camera>(true))
                if (c != null && c.CompareTag("MainCamera")) { olhos = c; break; }
        }
        if (olhos == null)
        {
            foreach (Camera c in scooby.GetComponentsInChildren<Camera>(true))
                if (c != null && c.enabled) { olhos = c; break; }
        }
        if (olhos == null) { mensagem = "Scooby existe, mas nenhuma camera foi localizada dentro dele."; return; }
        modelo = Procurar(scooby, "Scooby_Visual3D");
        if (modelo == null) modelo = Procurar(scooby, "Scooby_GameRig");

        ScoobyCamera42Referencia marcador = olhos.GetComponent<ScoobyCamera42Referencia>();
        Vector3 posAtual = scooby.InverseTransformPoint(olhos.transform.position);
        if (marcador != null && marcador.configurado)
        {
            referenciaAnterior = marcador.posicaoAnteriorNaRaiz;
            referenciaValida = true;
            lateralNaRaiz = marcador.posicaoAtualNaRaiz.x;
            alturaNaRaiz = marcador.posicaoAtualNaRaiz.y;
            avancoNaRaiz = marcador.posicaoAtualNaRaiz.z;
            campoDeVisao = olhos.fieldOfView;
            corteProximo = olhos.nearClipPlane;
            mensagem = "Correcao 42 ja configurada. Os ajustes serao aplicados sem acumular deslocamentos.";
            return;
        }

        // Recupera o ponto salvo pela Etapa 41, antes de seu recuo negativo.
        Vector3 base41 = posAtual;
        bool achouBase41 = false;
        foreach (MonoBehaviour b in olhos.GetComponents<MonoBehaviour>())
        {
            if (b == null || b.GetType().Name != "ScoobyOlharVertical41") continue;
            SerializedObject serial = new SerializedObject(b);
            SerializedProperty existe = serial.FindProperty("baseDeCameraRegistrada");
            SerializedProperty pos = serial.FindProperty("posicaoBaseNoScooby");
            if (existe != null && existe.boolValue && pos != null)
            {
                base41 = pos.vector3Value;
                achouBase41 = true;
                break;
            }
        }

        referenciaAnterior = posAtual;
        referenciaValida = true;
        // Avancar na direcao do focinho (+Z); recuar (-Z) foi o bug da Etapa 41.
        alturaNaRaiz = Mathf.Clamp((achouBase41 ? base41.y : posAtual.y) + 0.085f, 0.32f, 0.78f);
        avancoNaRaiz = Mathf.Clamp((achouBase41 ? base41.z + 0.17f : posAtual.z + 0.28f), 0.40f, 0.95f);
        lateralNaRaiz = 0f;
        campoDeVisao = 78f;
        corteProximo = 0.045f;
        mensagem = achouBase41
            ? "Ponto original da Etapa 41 encontrado. Posicao sugerida: a frente e ligeiramente acima, sem recuar para dentro da cabeca."
            : "Referencia da Etapa 41 nao encontrada. Use a vista da camera para refinar a altura e o avanco se necessario.";
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("CORRECAO 42 | VISUALIZACAO NATURAL DO SCOOBY", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "O recuo da Etapa 41 colocou a camera entre as superficies internas da cabeca. " +
            "Esta ferramenta AVANCA o ponto de visao em +Z e ELEVA levemente a camera. " +
            "Nao altera WASD, mouse, rotacao vertical, o FBX, materiais ou objetos da fase.",
            MessageType.Info);

        if (GUILayout.Button("DETECTAR SCOOBY E CAMERA", GUILayout.Height(29))) Detectar();
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.ObjectField("Scooby (raiz)", scooby, typeof(Transform), true);
            EditorGUILayout.ObjectField("Camera atual", olhos, typeof(Camera), true);
            EditorGUILayout.ObjectField("Modelo visual", modelo, typeof(Transform), true);
        }

        if (!string.IsNullOrEmpty(mensagem)) EditorGUILayout.HelpBox(mensagem, MessageType.None);
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("POSICAO DA CAMERA - COORDENADAS DA RAIZ SCOOBY", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "X = 0 centraliza entre os olhos. Y e a altura dos olhos. Z POSITIVO avanca em " +
            "direcao ao focinho. Se ainda aparecer o interior da cabeca, aumente Z " +
            "em pequenos passos; se o focinho sumir, reduza Z.", MessageType.None);

        lateralNaRaiz = EditorGUILayout.Slider("Lateral X", lateralNaRaiz, -0.15f, 0.15f);
        alturaNaRaiz = EditorGUILayout.Slider("Altura Y (olhos)", alturaNaRaiz, 0.30f, 0.82f);
        avancoNaRaiz = EditorGUILayout.Slider("Avanco Z (nariz)", avancoNaRaiz, 0.38f, 1.05f);
        campoDeVisao = EditorGUILayout.Slider("FOV (menos distorcao)", campoDeVisao, 68f, 90f);
        corteProximo = EditorGUILayout.Slider("Near Clip", corteProximo, 0.025f, 0.10f);

        EditorGUILayout.Space(5);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("+ 0,03 para FRENTE", GUILayout.Height(26))) avancoNaRaiz = Mathf.Min(avancoNaRaiz + .03f, 1.05f);
        if (GUILayout.Button("- 0,03 para TRAS", GUILayout.Height(26))) avancoNaRaiz = Mathf.Max(avancoNaRaiz - .03f, .38f);
        if (GUILayout.Button("+ 0,03 de ALTURA", GUILayout.Height(26))) alturaNaRaiz = Mathf.Min(alturaNaRaiz + .03f, .82f);
        EditorGUILayout.EndHorizontal();

        using (new EditorGUI.DisabledScope(scooby == null || olhos == null || EditorApplication.isPlaying))
        {
            EditorGUILayout.Space(7);
            if (GUILayout.Button("CRIAR BACKUP E APLICAR POSICAO SEGURA", GUILayout.Height(36)))
                Aplicar(true);
            if (GUILayout.Button("AJUSTAR POSICAO NOVAMENTE (UNDO disponivel)", GUILayout.Height(30)))
                Aplicar(false);
            if (GUILayout.Button("VER EXATAMENTE O ANGULO NO SCENE VIEW", GUILayout.Height(30)))
                VerPelaCamera();
            if (GUILayout.Button("RESTAURAR CAMERA ANTERIOR A ETAPA 42", GUILayout.Height(26)))
                Restaurar();
        }

        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "TESTE NO PLAY MODE: olhe para frente, depois para baixo e para cima. " +
            "Nao deve haver paredes de pelo nas bordas. O focinho deve aparecer na " +
            "parte inferior quando a inclinacao permitir, sem atravessar a malha. " +
            "Se o focinho nao ficar visivel, a posicao exata depende do FBX e " +
            "pode exigir calibracao destes dois sliders de altura e avanco. " +
            "Nao execute novamente a Etapa 41, pois ela recua a camera outra vez.",
            MessageType.Warning);
    }

    private bool PrepararCena(bool criarBackup)
    {
        if (scooby == null || olhos == null)
        {
            EditorUtility.DisplayDialog("Correcao 42", "Clique em DETECTAR antes de aplicar.", "OK");
            return false;
        }
        Scene cena = scooby.gameObject.scene;
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 42", "Salve a cena .unity antes de aplicar.", "OK");
            return false;
        }

        if (criarBackup)
        {
            if (!EditorSceneManager.SaveScene(cena)) return false;
            const string dir = "Assets/_SausageRun3D/Backups/Etapa42";
            Directory.CreateDirectory(dir);
            string baseNome = Path.GetFileNameWithoutExtension(cena.path);
            string destino = dir + "/" + baseNome + "_antes42_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            if (!AssetDatabase.CopyAsset(cena.path, destino))
            {
                EditorUtility.DisplayDialog("Correcao 42", "Nao foi possivel criar o backup. Operacao cancelada.", "OK");
                return false;
            }
            Debug.Log("[Correcao 42] Backup da cena: " + destino);
        }
        return true;
    }

    private void Aplicar(bool criarBackup)
    {
        if (!PrepararCena(criarBackup)) return;
        if (criarBackup && !EditorUtility.DisplayDialog(
            "Correcao 42", "Aplicar somente posicao, FOV e Near Clip da camera Scooby_Visao_Olhos? Nao alterara o WASD.",
            "APLICAR", "CANCELAR")) return;

        ScoobyCamera42Referencia marcador = olhos.GetComponent<ScoobyCamera42Referencia>();
        if (marcador == null) marcador = Undo.AddComponent<ScoobyCamera42Referencia>(olhos.gameObject);
        Undo.RecordObject(marcador, "Etapa 42 - referencia da camera");
        Undo.RecordObject(olhos.transform, "Etapa 42 - posicao da camera");
        Undo.RecordObject(olhos, "Etapa 42 - lente da camera");

        if (!marcador.configurado)
        {
            marcador.posicaoAnteriorNaRaiz = scooby.InverseTransformPoint(olhos.transform.position);
            marcador.nearAnterior = olhos.nearClipPlane;
            marcador.fovAnterior = olhos.fieldOfView;
            marcador.configurado = true;
        }

        Vector3 novaPos = new Vector3(lateralNaRaiz, alturaNaRaiz, avancoNaRaiz);
        // Em coordenadas da raiz, nao em local de um osso animado.
        olhos.transform.position = scooby.TransformPoint(novaPos);
        olhos.nearClipPlane = corteProximo;
        olhos.fieldOfView = campoDeVisao;
        marcador.posicaoAtualNaRaiz = novaPos;
        EditorUtility.SetDirty(marcador);
        EditorUtility.SetDirty(olhos);

        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        Selection.activeGameObject = olhos.gameObject;
        SceneView.RepaintAll();
        mensagem = "Camera ajustada para X=" + novaPos.x.ToString("F3") +
            " Y=" + novaPos.y.ToString("F3") + " Z=" + novaPos.z.ToString("F3") +
            ". Use a vista da camera para validar o focinho antes do Play Mode.";
        Repaint();
    }

    private void VerPelaCamera()
    {
        if (olhos == null) return;
        Selection.activeGameObject = olhos.gameObject;
        SceneView vista = SceneView.lastActiveSceneView;
        if (vista != null)
        {
            vista.AlignViewToObject(olhos.transform);
            vista.Repaint();
        }
    }

    private void Restaurar()
    {
        if (!PrepararCena(false)) return;
        ScoobyCamera42Referencia m = olhos.GetComponent<ScoobyCamera42Referencia>();
        if (m == null || !m.configurado)
        {
            EditorUtility.DisplayDialog("Correcao 42", "Nenhuma posicao anterior foi registrada nesta camera.", "OK");
            return;
        }
        Undo.RecordObject(olhos.transform, "Restaurar camera antes da Etapa 42");
        Undo.RecordObject(olhos, "Restaurar lente antes da Etapa 42");
        Undo.RecordObject(m, "Restaurar marcador Etapa 42");
        olhos.transform.position = scooby.TransformPoint(m.posicaoAnteriorNaRaiz);
        olhos.nearClipPlane = m.nearAnterior;
        olhos.fieldOfView = m.fovAnterior;
        m.posicaoAtualNaRaiz = m.posicaoAnteriorNaRaiz;
        m.configurado = false;
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        Detectar();
        mensagem = "Camera restaurada aos valores anteriores a Etapa 42.";
    }
}
#endif
