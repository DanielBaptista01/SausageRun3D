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

/// <summary>
/// Desfaz a alteracao de estado causada pela 62. Recupera o MESMO controlador
/// frontal da 61 em vez de instalar um terceiro controlador de mouse.
/// Nao altera BauTesouroEsconderijo, meshes, tampa, escala ou a Etapa 59.
/// </summary>
public sealed class SR62RDesfazer62 : EditorWindow
{
    private const string PastaBackup = "Assets/SausageRun62R/Backups";
    private Camera olhos;
    private Transform scooby;
    private SR61VisaoBauAberto olhar61;
    private readonly List<MonoBehaviour> originais = new List<MonoBehaviour>();
    private readonly List<SR61BauOrientacao> referencias = new List<SR61BauOrientacao>();
    private readonly List<MonoBehaviour> conflito58 = new List<MonoBehaviour>();
    private readonly List<MonoBehaviour> barreiras59 = new List<MonoBehaviour>();
    private string diagnostico = "Clique em DETECTAR para inspecionar os baus.";
    private Vector2 scroll;

    [MenuItem("Sausage Run/62R - DESFAZER 62 e RECUPERAR entrada do bau", false, 62)]
    private static void Abrir() { GetWindow<SR62RDesfazer62>("Scooby 62R - Desfazer 62"); }

    [MenuItem("Tools/Scooby/62R - Desfazer 62 e recuperar orientacao", false, 62)]
    private static void AbrirTools() { Abrir(); }

    private void OnEnable() { Detectar(); }

    private static IEnumerable<Transform> TransformsDaCena(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true)) yield return t;
    }
    private static IEnumerable<MonoBehaviour> ScriptsDaCena(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (MonoBehaviour m in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                if (m) yield return m;
    }
    private static Transform CampoTransform(MonoBehaviour m, string nome)
    {
        SerializedProperty p = new SerializedObject(m).FindProperty(nome);
        return p != null && p.propertyType == SerializedPropertyType.ObjectReference
            ? p.objectReferenceValue as Transform : null;
    }
    private static string Caminho(Transform t)
    {
        if (!t) return "NULL";
        var nomes = new List<string>();
        while (t) { nomes.Add(t.name); t = t.parent; }
        nomes.Reverse();
        return string.Join("/", nomes.ToArray());
    }

    private void Detectar()
    {
        olhos = null; scooby = null; olhar61 = null;
        originais.Clear(); referencias.Clear(); conflito58.Clear(); barreiras59.Clear();
        Scene cena = SceneManager.GetActiveScene();
        foreach (Transform t in TransformsDaCena(cena))
        {
            if (!scooby && t.name == "Scooby") scooby = t;
            if (!olhos && t.name == "Scooby_Visao_Olhos") olhos = t.GetComponent<Camera>();
        }
        if (olhos) olhar61 = olhos.GetComponent<SR61VisaoBauAberto>();
        foreach (MonoBehaviour m in ScriptsDaCena(cena))
        {
            string tipo = m.GetType().Name;
            if (tipo == "BauTesouroEsconderijo") originais.Add(m);
            else if (m is SR61BauOrientacao) referencias.Add((SR61BauOrientacao)m);
            else if (tipo == "SR58OlharBau") conflito58.Add(m);
            else if (tipo == "SR59BarreiraVisaoExterna") barreiras59.Add(m);
        }
        var sb = new StringBuilder();
        sb.AppendLine("Cena: " + cena.path);
        sb.AppendLine("Camera dos olhos: " + (olhos ? "OK" : "FALTA") + " | Scooby: " + (scooby ? "OK" : "FALTA"));
        sb.AppendLine("Visao 61: " + (olhar61 ? (olhar61.enabled ? "ATIVA" : "DESATIVADA PELA 62") : "NAO INSTALADA"));
        sb.AppendLine("Baus originais: " + originais.Count + " | Referencias 61: " + referencias.Count);
        sb.AppendLine("Conflitos 58 ativos: " + conflito58.Count(b => b && b.enabled));
        sb.AppendLine("Barreiras 59 (PRESERVAR): " + barreiras59.Count);
        foreach (MonoBehaviour b in originais)
        {
            SR61BauOrientacao r = b.GetComponent<SR61BauOrientacao>();
            sb.AppendLine("BAU " + Caminho(b.transform) + " | original=" + b.enabled +
                " | entrada=" + (r ? (r.inverterFrente ? "invertida na 61" : "normal na 61") : "FALTA 61") +
                " | interior=" + (CampoTransform(b, "pontoInterior") ? "OK" : "FALTA") +
                " | saida=" + (CampoTransform(b, "pontoSaida") ? "OK" : "FALTA") +
                " | tampa=" + (CampoTransform(b, "tampaPivo") ? "OK" : "FALTA"));
        }
        diagnostico = sb.ToString();
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("62R | DESFAZER A CORRECAO 62", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A Etapa 62 DESATIVOU a visao 61 que mantinha a camera orientada para a ENTRADA. " +
            "Esta ferramenta reativa o MESMO componente 61 (arquivo substituido pela versao com mouse corrigido), " +
            "desliga o 58 e conserva a barreira 59. Nao reverte a cena inteira.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR CAMERA / BAUS / ETAPA 62", GUILayout.Height(34))) Detectar();
        EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
        EditorGUILayout.ObjectField("Componente frontal da 61", olhar61, typeof(SR61VisaoBauAberto), true);
        EditorGUILayout.LabelField("Baus originais", originais.Count.ToString());
        EditorGUILayout.HelpBox("O menu 62 permanece desativado por um arquivo de compatibilidade. Nao mova ou apague o arquivo .cs enquanto a Unity compila.", MessageType.None);
        bool pronto = !EditorApplication.isPlaying && olhos && scooby && olhar61 && originais.Count > 0 &&
                      originais.All(b => b && b.GetComponent<SR61BauOrientacao>() &&
                          CampoTransform(b, "pontoInterior") && CampoTransform(b, "tampaPivo"));
        if (!pronto)
            EditorGUILayout.HelpBox("Instalacao bloqueada: camera, Scooby, componente 61, baus e referencias sao obrigatorios. " +
                "Nao sera criada uma camera substituta.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(!pronto))
            if (GUILayout.Button("2. BACKUP + DESFAZER 62 + REATIVAR ENTRADA DA 61", GUILayout.Height(46))) Aplicar();
        EditorGUILayout.HelpBox("No Play Mode abra o bau e mova o mouse. O diagnostico [62R MOUSE] " +
            "mostrara a fonte da entrada e os angulos. Se o delta variar mas a imagem continuar parada, " +
            "o script ORIGINAL BauTesouroEsconderijo ou outro script esta disputando a camera.", MessageType.None);
        if (GUILayout.Button("COPIAR DIAGNOSTICO")) EditorGUIUtility.systemCopyBuffer = diagnostico;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(diagnostico, EditorStyles.textArea, GUILayout.MinHeight(200));
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (EditorApplication.isPlaying || !cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("62R", "Saia do Play Mode e SALVE a cena.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("62R | Remover alteracao da 62",
            "Esta ferramenta reabilitara a visao frontal da 61, desativada pela 62. " +
            "O script BauTesouroEsconderijo e os baus permanecerao intactos. " +
            "Criara um backup da cena antes de qualquer alteracao.",
            "FAZER BACKUP E DESFAZER 62", "Cancelar")) return;
        try
        {
            Directory.CreateDirectory(PastaBackup);
            string backup = AssetDatabase.GenerateUniqueAssetPath(PastaBackup + "/" +
                Path.GetFileNameWithoutExtension(cena.path) + "_antes62R.unity");
            File.Copy(cena.path, backup);
            AssetDatabase.ImportAsset(backup);
            Undo.IncrementCurrentGroup();
            int grupo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("62R - desfazer 62; manter visao frontal da 61");
            Undo.RecordObject(olhar61, "62R: restaurar controle frontal 61");
            olhar61.enabled = true;
            olhar61.scooby = scooby;
            olhar61.cameraDosOlhos = olhos;
            olhar61.orientarScoobyParaEntrada = true;
            olhar61.capturarCursorEnquantoAberto = true;
            olhar61.logDiagnostico = true;
            EditorUtility.SetDirty(olhar61);
            int reparados = 0, desativados58 = 0;
            foreach (MonoBehaviour b in originais)
            {
                SR61BauOrientacao config = b.GetComponent<SR61BauOrientacao>();
                if (!config) continue;
                Undo.RecordObject(config, "62R: restaurar referencias do bau");
                if (!config.bauOriginal) config.bauOriginal = b;
                if (!config.pontoInterior) config.pontoInterior = CampoTransform(b, "pontoInterior");
                if (!config.pontoSaida) config.pontoSaida = CampoTransform(b, "pontoSaida");
                if (!config.tampaPivo) config.tampaPivo = CampoTransform(b, "tampaPivo");
                // NAO alterar inverterFrente, os offsets ou a geometria.
                if (!config.enabled) config.enabled = true;
                if (!b.enabled) { Undo.RecordObject(b, "62R: manter bau original ligado"); b.enabled = true; }
                EditorUtility.SetDirty(config);
                reparados++;
            }
            foreach (MonoBehaviour m in conflito58)
                if (m && m.enabled) { Undo.RecordObject(m, "62R: evitar controle duplo 58"); m.enabled = false; desativados58++; }
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            string mensagem = "62 desfeita nos componentes da cena. Camera frontal 61 ATIVA. " +
                "Baus com referencias preservadas: " + reparados + " | 58 desativados: " + desativados58 +
                "\nBackup: " + backup + "\nA barreira 59 e as tampas nao foram modificadas.";
            diagnostico = mensagem;
            Debug.Log("[62R] " + mensagem);
            EditorUtility.DisplayDialog("62R", mensagem, "OK");
            Detectar();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("62R - Erro", ex.Message + "\nRestaure o backup, se necessario.", "OK");
        }
    }


}
#endif
