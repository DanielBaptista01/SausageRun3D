#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun61;

/// <summary>Configura o controlador EXISTENTE da Etapa 61. Nao cria camaras paralelas.</summary>
public sealed class SR61BRepararMouseBaus : EditorWindow
{
    private SR61VisaoBauAberto visor;
    private Camera cameraOlhos;
    private string relatorio = "Abra a cena do jogo e clique DETECTAR.";

    [MenuItem("Sausage Run/61B - CORRIGIR mouse dentro do BAU aberto", false, 63)]
    private static void Abrir() { GetWindow<SR61BRepararMouseBaus>("Scooby 61B - Mouse bau"); }

    [MenuItem("Tools/Scooby/61B - CORRIGIR mouse do bau aberto", false, 63)]
    private static void AbrirTools() { Abrir(); }

    private void OnEnable() { Detectar(); }
    private void OnInspectorUpdate() { if (EditorApplication.isPlaying) Repaint(); }

    private void Detectar()
    {
        visor = null;
        cameraOlhos = null;
        Scene cena = SceneManager.GetActiveScene();
        if (cena.IsValid() && cena.isLoaded)
        foreach (GameObject raiz in cena.GetRootGameObjects())
        foreach (Camera cam in raiz.GetComponentsInChildren<Camera>(true))
        {
            if (cam.name != "Scooby_Visao_Olhos") continue;
            cameraOlhos = cam;
            visor = cam.GetComponent<SR61VisaoBauAberto>();
            break;
        }
        relatorio = "Camera: " + (cameraOlhos ? "OK" : "NAO ENCONTRADA") +
                    " | SR61VisaoBauAberto: " + (visor ? "OK" : "NAO ENCONTRADO") +
                    "\nCena: " + cena.path +
                    "\nEntrada: InputAction independente quando ENABLE_INPUT_SYSTEM estiver ativo.";
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("CORRECAO 61B | OLHAR LIVRE NO BAU ABERTO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Substitui o controlador 61/61A pelo mesmo componente corrigido, com uma InputAction " +
            "independente <Mouse>/delta. Nao altera posicao, orientacao, tampa, esconderijo, Maria ou WASD. " +
            "A captura do mouse so funciona quando a aba Game tem foco.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR CAMERA E CONTROLADOR", GUILayout.Height(32))) Detectar();
        EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        EditorGUILayout.ObjectField("SR61VisaoBauAberto", visor, typeof(SR61VisaoBauAberto), true);
        EditorGUILayout.HelpBox(relatorio, visor ? MessageType.None : MessageType.Warning);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || !visor))
        if (GUILayout.Button("2. BACKUP E ATIVAR CAPTURA INDEPENDENTE", GUILayout.Height(40))) Aplicar();

        if (EditorApplication.isPlaying && visor)
        {
            GUILayout.Space(12);
            GUILayout.Label("DIAGNOSTICO NO PLAY MODE", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Baú ativo", visor.BauAtual ? visor.BauAtual.name : "Nao detectado");
            EditorGUILayout.LabelField("Tampa aberta", visor.ModoVisaoAberta ? "SIM" : "NAO");
            EditorGUILayout.LabelField("Game com foco", visor.CameraTemFoco ? "SIM" : "NAO");
            EditorGUILayout.LabelField("Cursor", Cursor.lockState.ToString());
            EditorGUILayout.LabelField("InputAction", visor.StatusAcao);
            EditorGUILayout.LabelField("Fonte de movimento", visor.FonteMouse);
            EditorGUILayout.LabelField("Amostras recebidas", visor.QuadrosComMouse.ToString());
            EditorGUILayout.LabelField("Ultimo delta (graus)", visor.UltimoDeltaMouse.ToString("F3"));
            EditorGUILayout.LabelField("Yaw/Pitch", visor.AngulosOlhar.ToString("F1"));
            EditorGUILayout.HelpBox(visor.DiagnosticoMouse, MessageType.Info);
            if (GUILayout.Button("Copiar diagnostico"))
                EditorGUIUtility.systemCopyBuffer = "SR61B | aberto=" + visor.ModoVisaoAberta +
                    " foco=" + visor.CameraTemFoco + " cursor=" + Cursor.lockState +
                    " acao=" + visor.StatusAcao + " fonte=" + visor.FonteMouse +
                    " amostras=" + visor.QuadrosComMouse + " delta=" + visor.UltimoDeltaMouse +
                    " yaw/pitch=" + visor.AngulosOlhar + " | " + visor.DiagnosticoMouse;
        }
        EditorGUILayout.HelpBox("TESTE: entre no bau > abra a tampa > clique NA ABA Game > mova o mouse. " +
            "Veja o rodape [61B MOUSE]. Se 'amostras' continuar 0, a Unity nao esta entregando delta a esta camera. " +
            "A tela da janela do instalador NAO deve estar em foco durante o teste.", MessageType.None);
    }

    private void Aplicar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("61B", "Salve a cena antes de aplicar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Scooby 61B", "Habilitar InputAction independente de mouse? " +
            "O backup sera salvo antes e a geometria/posicao do bau nao sera alterada.", "BACKUP E REPARAR", "Cancelar")) return;
        try
        {
            const string pasta = "Assets/SausageRun61/Backups/Correcao61B";
            Directory.CreateDirectory(pasta);
            string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
                Path.GetFileNameWithoutExtension(cena.path) + "_antes61B.unity");
            File.Copy(cena.path, backup);
            AssetDatabase.ImportAsset(backup);
            Undo.RecordObject(visor, "SR61B - entrada de mouse independente");
            visor.enabled = true;
            visor.capturarCursorEnquantoAberto = true;
            visor.logDiagnostico = true;
            EditorUtility.SetDirty(visor);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            EditorUtility.DisplayDialog("61B", "Reparo configurado. Backup: " + backup +
                "\nAgora teste em Play Mode e clique na ABA Game.", "OK");
        }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Erro 61B", e.Message, "OK"); }
    }
}
#endif
