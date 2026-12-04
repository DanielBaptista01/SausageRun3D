#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun61;
using SausageRun59;

/// <summary>
/// Etapa 63: repara a leitura de tampa na 61 e impede que a barreira 59
/// interfira com o esconderijo. Não cria câmera/controlador novo.
/// </summary>
public sealed class SR63MouseBauSemConflitos : EditorWindow
{
    private const string PastaBackups = "Assets/SausageRun63/Backups";
    private Transform scooby;
    private Camera cameraOlhos;
    private SR61VisaoBauAberto olhar;
    private SR59BarreiraVisaoExterna barreira;
    private readonly List<SR61BauOrientacao> baus = new List<SR61BauOrientacao>();
    private readonly List<MonoBehaviour> originais = new List<MonoBehaviour>();
    private string diagnostico;
    private Vector2 scroll;

    [MenuItem("Sausage Run/63 - BAUS: liberar olhar horizontal e evitar recuo 59", false, 63)]
    private static void Abrir() { GetWindow<SR63MouseBauSemConflitos>("Scooby 63 - Olhar no bau"); }

    [MenuItem("Tools/Scooby/63 - Mouse no bau sem conflitos", false, 63)]
    private static void AbrirTools() { Abrir(); }

    private void OnEnable() { Detectar(); }

    private static IEnumerable<Transform> CenaTransform(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject root in cena.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) yield return t;
    }

    private static IEnumerable<MonoBehaviour> CenaScripts(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject root in cena.GetRootGameObjects())
            foreach (MonoBehaviour m in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (m) yield return m;
    }

    private void Detectar()
    {
        cameraOlhos = null; olhar = null; barreira = null; scooby = null;
        baus.Clear(); originais.Clear();
        Scene cena = SceneManager.GetActiveScene();
        foreach (Transform t in CenaTransform(cena))
        {
            if (!scooby && t.name == "Scooby") scooby = t;
            if (!cameraOlhos && t.name == "Scooby_Visao_Olhos") cameraOlhos = t.GetComponent<Camera>();
        }
        if (cameraOlhos)
        {
            olhar = cameraOlhos.GetComponent<SR61VisaoBauAberto>();
            barreira = cameraOlhos.GetComponent<SR59BarreiraVisaoExterna>();
        }
        foreach (MonoBehaviour script in CenaScripts(cena))
        {
            if (script is SR61BauOrientacao b) baus.Add(b);
            else if (script.GetType().Name == "BauTesouroEsconderijo") originais.Add(script);
        }
        StringBuilder texto = new StringBuilder();
        texto.AppendLine("Cena: " + cena.path);
        texto.AppendLine("Scooby: " + (scooby ? "OK" : "AUSENTE"));
        texto.AppendLine("Camera: " + (cameraOlhos ? "OK" : "AUSENTE"));
        texto.AppendLine("Olhar 61: " + (olhar ? (olhar.enabled ? "HABILITADO" : "DESABILITADO") : "AUSENTE"));
        texto.AppendLine("Barreira 59: " + (barreira ? (barreira.enabled ? "ATIVA - excecao apenas dentro do bau" : "DESATIVADA") : "AUSENTE"));
        texto.AppendLine("Baus orientados: " + baus.Count + " | Baus originais: " + originais.Count);
        foreach (SR61BauOrientacao b in baus)
            texto.AppendLine(b.name + " | original=" + (b.bauOriginal ? "SIM" : "NAO") +
                " | interior=" + (b.pontoInterior ? "SIM" : "NAO") +
                " | tampa=" + (b.tampaPivo ? "SIM" : "NAO") +
                " | invertido=" + b.inverterFrente);
        diagnostico = texto.ToString(); Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("ETAPA 63 | MOUSE LIVRE NO BAU ABERTO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A correcao anterior so ativava o mouse se identificasse a rotacao da tampa. " +
            "O novo script consulta tambem o estado original, e a Etapa 59 deixa de recuar o Scooby " +
            "durante o esconderijo. Nao modifica a orientacao da entrada, tampa, fisica ou WASD.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR CONTROLE 61, BAUS E BARREIRA 59", GUILayout.Height(34))) Detectar();
        EditorGUILayout.ObjectField("Camera Scooby", cameraOlhos, typeof(Camera), true);
        EditorGUILayout.ObjectField("Controlador 61", olhar, typeof(SR61VisaoBauAberto), true);
        EditorGUILayout.ObjectField("Barreira 59", barreira, typeof(SR59BarreiraVisaoExterna), true);
        bool pronto = !EditorApplication.isPlaying && scooby && cameraOlhos && olhar &&
                      baus.Count > 0 && baus.All(b => b && b.bauOriginal && b.pontoInterior && b.tampaPivo);
        if (!pronto)
            EditorGUILayout.HelpBox("Aplicacao bloqueada: verifique Camera, Scooby, controlador 61 e referencias dos baus.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(!pronto))
            if (GUILayout.Button("2. BACKUP + HABILITAR MOUSE 61 CORRIGIDO", GUILayout.Height(44))) Aplicar();
        EditorGUILayout.HelpBox(
            "Teste no Play Mode: entre no bau, abra a tampa e clique em Game. " +
            "O diagnostico [63 MOUSE] aparece inclusive se a Etapa 61 nao reconheceu a tampa, " +
            "informando aberto61, fonte do estado, delta do mouse, yaw e pitch. " +
            "Se nao aparecer, verifique se 61 esta anexado a Scooby_Visao_Olhos.", MessageType.None);
        if (GUILayout.Button("COPIAR DIAGNOSTICO")) EditorGUIUtility.systemCopyBuffer = diagnostico;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(diagnostico, EditorStyles.textArea, GUILayout.MinHeight(190));
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("63", "Salve a cena antes de aplicar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Etapa 63", "Criar BACKUP e habilitar o componente 61 corrigido? " +
            "Nao serao criados controladores adicionais nem alterada a rotacao dos baus.", "BACKUP E APLICAR", "Cancelar")) return;
        try
        {
            Directory.CreateDirectory(PastaBackups);
            string backup = AssetDatabase.GenerateUniqueAssetPath(PastaBackups + "/" +
                Path.GetFileNameWithoutExtension(cena.path) + "_antes63.unity");
            File.Copy(cena.path, backup);
            AssetDatabase.ImportAsset(backup);
            Undo.RecordObject(olhar, "63 - habilitar diagnostico e leitura de mouse do bau");
            olhar.scooby = scooby;
            olhar.cameraDosOlhos = cameraOlhos;
            olhar.orientarScoobyParaEntrada = true;
            olhar.capturarCursorEnquantoAberto = true;
            olhar.logDiagnostico = true;
            olhar.enabled = true;
            EditorUtility.SetDirty(olhar);
            // Nao alterar configuracoes de frente das instancias, para nao desfazer
            // as calibracoes corretas do usuario na 61/62R.
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Debug.Log("[SR63] Aplicado com backup: " + backup + ". Teste o mouse e verifique [63 MOUSE].");
            EditorUtility.DisplayDialog("Etapa 63", "Configuracao aplicada. Backup: " + backup +
                "\nNao alterei os objetos da cena nem sua orientacao. Teste no Play Mode.", "OK");
            Detectar();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("63 - Falha", e.Message + "\nRestaure o backup se necessario.", "OK");
        }
    }
}
#endif
