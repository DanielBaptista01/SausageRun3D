#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun61;

/// <summary>
/// Reparacao pontual da etapa 61. Nao cria controlador paralelo nem altera os baus.
/// O runtime SR61VisaoBauAberto e substituido pela versao que mantem a captura do mouse.
/// </summary>
public sealed class SR61ARepararMouseBaus : EditorWindow
{
    private SR61VisaoBauAberto visor;
    private Camera cameraOlhos;
    private bool diagnosticoVisual = true;
    private string relatorio = "Clique em DETECTAR na cena principal.";

    [MenuItem("Sausage Run/61A - REPARAR mouse dentro do bau", false, 62)]
    private static void Abrir() { GetWindow<SR61ARepararMouseBaus>("Scooby 61A - Mouse dos baus"); }

    [MenuItem("Tools/Scooby/61A - REPARAR mouse dentro do bau", false, 62)]
    private static void AbrirAlternativo() { Abrir(); }

    private void OnEnable() { Detectar(); }
    private void OnInspectorUpdate() { if (EditorApplication.isPlaying) Repaint(); }

    private void Detectar()
    {
        visor = null;
        cameraOlhos = null;
        Scene cena = SceneManager.GetActiveScene();
        if (cena.IsValid() && cena.isLoaded)
            foreach (GameObject raiz in cena.GetRootGameObjects())
                foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Scooby_Visao_Olhos") continue;
                    cameraOlhos = t.GetComponent<Camera>();
                    if (cameraOlhos) visor = cameraOlhos.GetComponent<SR61VisaoBauAberto>();
                    if (visor) break;
                }
        relatorio = "Camera Scooby_Visao_Olhos: " + (cameraOlhos ? "encontrada" : "NAO ENCONTRADA") +
            "\nSR61VisaoBauAberto: " + (visor ? "encontrado" : "NAO ENCONTRADO") +
            "\nCena: " + cena.path;
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("61A | REPARAR SOMENTE O MOUSE DENTRO DO BAU", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Substitui o arquivo de runtime SR61VisaoBauAberto da Etapa 61. " +
            "Nao modifica posicao do Scooby, direcao para a entrada, pivo/tampa, luz, esconderijo, WASD ou fisica. " +
            "Com o BAU ABERTO o cursor sera mantido capturado e o delta do mouse sera lido no Update.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR CAMERA E CONTROLE 61", GUILayout.Height(32))) Detectar();
        EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        EditorGUILayout.ObjectField("Componente SR61VisaoBauAberto", visor, typeof(SR61VisaoBauAberto), true);
        EditorGUILayout.SelectableLabel(relatorio, EditorStyles.textArea, GUILayout.Height(65));
        diagnosticoVisual = EditorGUILayout.ToggleLeft("Mostrar pequeno diagnostico de mouse no Play Mode (opcional)", diagnosticoVisual);
        if (!visor)
            EditorGUILayout.HelpBox("Nao encontrei o controlador 61 na camera. Instale a Etapa 61 original antes desta correcao, " +
                "ou abra a cena em que ela ja foi aplicada.", MessageType.Error);

        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || !visor || !cameraOlhos))
            if (GUILayout.Button("2. BACKUP DA CENA + REPARAR CAPTURA DE MOUSE", GUILayout.Height(42))) Aplicar();
        if (EditorApplication.isPlaying && visor)
        {
            EditorGUILayout.Space();
            GUILayout.Label("DIAGNOSTICO DURANTE O PLAY MODE", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Tampa aberta e visao 61 ativa", visor.ModoVisaoAberta ? "SIM" : "NAO");
            EditorGUILayout.LabelField("Baú em uso", visor.BauAtual ? visor.BauAtual.name : "Nenhum detectado");
            EditorGUILayout.LabelField("Foco do Unity", visor.CameraTemFoco ? "SIM" : "NAO (clique em Game)");
            EditorGUILayout.LabelField("Cursor", Cursor.lockState.ToString());
            EditorGUILayout.LabelField("Delta ultimo quadro", visor.UltimoDeltaMouse.ToString("F3"));
            EditorGUILayout.LabelField("Quadros com movimento", visor.QuadrosComMouse.ToString());
            EditorGUILayout.LabelField("Yaw / Pitch", visor.AngulosOlhar.ToString("F2"));
            EditorGUILayout.HelpBox(visor.DiagnosticoMouse, MessageType.Info);
            EditorGUILayout.HelpBox("IMPORTANTE: esta janela rouba o foco quando clicada. Para testar, clique na ABA Game, " +
                "abra o bau e mova o mouse. Depois pause e verifique os contadores aqui.", MessageType.None);
        }
        else EditorGUILayout.HelpBox("Teste: Play > entrar no bau > abrir tampa > clicar dentro da Game View > " +
            "mover o mouse lateral e verticalmente. Ao fechar/sair, o cursor deve voltar ao estado anterior.", MessageType.None);
    }

    private void Aplicar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("61A", "Salve a cena antes de aplicar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("61A - Mouse dentro do bau",
            "Reativar captura do cursor no SR61VisaoBauAberto?\n" +
            "Um backup da cena sera salvo. A direcao e a posicao dos baus permanecem iguais.",
            "BACKUP E APLICAR", "Cancelar")) return;
        try
        {
            const string pasta = "Assets/SausageRun61/Backups/Correcao61A";
            Directory.CreateDirectory(pasta);
            string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
                Path.GetFileNameWithoutExtension(cena.path) + "_antes61A.unity");
            File.Copy(cena.path, backup);
            AssetDatabase.ImportAsset(backup);
            Undo.RecordObject(visor, "61A: habilitar mouse durante bau aberto");
            visor.capturarCursorEnquantoAberto = true;
            visor.logDiagnostico = diagnosticoVisual;
            visor.enabled = true;
            EditorUtility.SetDirty(visor);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Debug.Log("[Scooby61A] Configuracao de captura de mouse aplicada. Backup: " + backup, visor);
            EditorUtility.DisplayDialog("Scooby 61A", "Captura de mouse habilitada. Backup: " + backup +
                "\nEntre em Play Mode e clique na Game View para testar.", "OK");
        }
        catch (Exception e) { Debug.LogException(e); EditorUtility.DisplayDialog("Erro 61A", e.Message, "OK"); }
    }
}
#endif
