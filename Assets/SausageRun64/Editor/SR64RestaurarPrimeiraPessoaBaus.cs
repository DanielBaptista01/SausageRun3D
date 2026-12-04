#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun61;
using SausageRun59;

/// <summary>
/// SR64: instalacao restrita. Substitui scripts das Etapas 61/59 sem acrescentar
/// mais um comportamento de Camera. Nao altera BauTesouroEsconderijo nem cena fisica.
/// </summary>
public sealed class SR64RestaurarPrimeiraPessoaBaus : EditorWindow
{
    private Camera cameraOlhos;
    private Transform scooby;
    private SR61VisaoBauAberto olhar;
    private SR59BarreiraVisaoExterna guarda59;
    private readonly List<SR61BauOrientacao> baus = new List<SR61BauOrientacao>();
    private readonly List<MonoBehaviour> originais = new List<MonoBehaviour>();
    private string relatorio = "Clique em DETECTAR.";
    private Vector2 scroll;

    [MenuItem("Sausage Run/64 - BAUS: sair em primeira pessoa e olhar lateral curto", false, 64)]
    private static void Abrir() { GetWindow<SR64RestaurarPrimeiraPessoaBaus>("Scooby 64 - Saida segura"); }

    [MenuItem("Tools/Scooby/64 - Restaurar primeira pessoa ao sair dos baus", false, 64)]
    private static void AbrirAlternativo() { Abrir(); }

    private void OnEnable() { Detectar(); }

    private static IEnumerable<Transform> TodosTransforms(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true)) yield return t;
    }

    private void Detectar()
    {
        cameraOlhos = null; scooby = null; olhar = null; guarda59 = null;
        baus.Clear(); originais.Clear();
        Scene cena = SceneManager.GetActiveScene();
        foreach (Transform t in TodosTransforms(cena))
        {
            if (t.name == "Scooby" && !scooby) scooby = t;
            if (t.name == "Scooby_Visao_Olhos" && !cameraOlhos) cameraOlhos = t.GetComponent<Camera>();
        }
        if (cameraOlhos)
        {
            olhar = cameraOlhos.GetComponent<SR61VisaoBauAberto>();
            guarda59 = cameraOlhos.GetComponent<SR59BarreiraVisaoExterna>();
        }
        foreach (Transform t in TodosTransforms(cena))
            foreach (MonoBehaviour m in t.GetComponents<MonoBehaviour>())
            {
                if (!m) continue;
                SR61BauOrientacao b = m as SR61BauOrientacao;
                if (b) baus.Add(b);
                else if (m.GetType().Name == "BauTesouroEsconderijo") originais.Add(m);
            }
        var sb = new StringBuilder();
        sb.AppendLine("Cena: " + cena.path);
        sb.AppendLine("Scooby: " + (scooby ? "OK" : "FALTA"));
        sb.AppendLine("Camera dos olhos: " + (cameraOlhos ? "OK" : "FALTA"));
        sb.AppendLine("Camera filha do Scooby: " + (cameraOlhos && scooby && cameraOlhos.transform.IsChildOf(scooby)));
        sb.AppendLine("Controle SR61: " + (olhar ? "OK" : "FALTA"));
        sb.AppendLine("Protecao SR59: " + (guarda59 ? "OK" : "FALTA"));
        sb.AppendLine("Baus 61: " + baus.Count + " | Baus originais: " + originais.Count);
        if (cameraOlhos && scooby)
        {
            sb.AppendLine("Distancia camera / raiz Scooby: " + Vector3.Distance(cameraOlhos.transform.position, scooby.position).ToString("F3") + " m");
            sb.AppendLine("Camera FP ativa no Editor: " + cameraOlhos.enabled);
        }
        foreach (SR61BauOrientacao b in baus)
            sb.AppendLine("BAU " + b.name + " | original=" + (b.bauOriginal ? "OK" : "FALTA") +
                " | interior=" + (b.pontoInterior ? "OK" : "FALTA") +
                " | tampa=" + (b.tampaPivo ? "OK" : "FALTA") +
                " | saida=" + (b.pontoSaida ? "OK" : "FALTA") +
                " | frente invertida=" + b.inverterFrente +
                " | recuo=" + b.recuoDaBorda.ToString("F2"));
        relatorio = sb.ToString(); Repaint();
    }

    private bool PodeInstalar()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling) return false;
        if (!cameraOlhos || !scooby || !olhar || !guarda59 ||
            !cameraOlhos.transform.IsChildOf(scooby) ||
            Vector3.Distance(cameraOlhos.transform.position, scooby.position) > 3.5f ||
            baus.Count == 0 || baus.Count != originais.Count) return false;
        foreach (SR61BauOrientacao b in baus)
            if (!b || !b.bauOriginal || !b.pontoInterior || !b.pontoSaida || !b.tampaPivo) return false;
        return true;
    }

    private void OnGUI()
    {
        GUILayout.Label("ETAPA 64 | SAIDA SEGURA DO BAU + OLHAR LATERAL CURTO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Corrige o defeito de a camera permanecer na borda do bau apos sair. " +
            "Ao sair, devolve o Transform LOCAL da camera ao modo primeira pessoa anterior, " +
            "restaura quais cameras estavam ativas e suspende temporariamente o SR59. " +
            "A tampa aberta permite somente olhar para esquerda/direita com limite de 25 graus; " +
            "a lente recua um pouco dentro de cada bau. Nao teleporta o Scooby.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR SCOOBY, BAUS E CAMERA", GUILayout.Height(33))) Detectar();
        EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        EditorGUILayout.ObjectField("Controlador 61", olhar, typeof(SR61VisaoBauAberto), true);
        EditorGUILayout.ObjectField("Barreira 59", guarda59, typeof(SR59BarreiraVisaoExterna), true);
        EditorGUILayout.HelpBox("Antes de aplicar: deixe a camera Scooby_Visao_Olhos na posicao correta de PRIMEIRA PESSOA na cena (fora do Play Mode). A Etapa 64 grava essa referencia para restaurar apos cada saida.", MessageType.Warning);
        if (!PodeInstalar())
            EditorGUILayout.HelpBox("Instalacao bloqueada: faltam referencias ou a camera esta longe do Scooby. Confira o relatorio. Nao aplicar posicoes arbitrarias.", MessageType.Error);
        using (new EditorGUI.DisabledScope(!PodeInstalar()))
            if (GUILayout.Button("2. BACKUP DA CENA + RESTAURAR FP AO SAIR + LIMITAR OLHAR", GUILayout.Height(45))) Aplicar();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("TESTE: entrar, abrir, olhar ate ~25 graus para esquerda/direita, sair; confirmar FP imediatamente. Repetir 3 vezes no mesmo bau e em todos os baus; olhar aberto deve mostrar a entrada, nao o lado da dobradica.", MessageType.None);
        if (GUILayout.Button("COPIAR DIAGNOSTICO")) EditorGUIUtility.systemCopyBuffer = relatorio;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(relatorio, EditorStyles.textArea, GUILayout.MinHeight(220));
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        if (!PodeInstalar()) { Debug.LogError("[SR64] Referencias invalidas."); return; }
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("64", "Salve a cena .unity antes de instalar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("ETAPA 64", "Backup da cena, captura da posicao FP atual e correcao dos 4 baus. " +
            "A orientacao da entrada nao sera invertida. Confirmar?", "FAZER BACKUP E APLICAR", "Cancelar")) return;
        const string pasta = "Assets/SausageRun64/Backups";
        if (!Directory.Exists(pasta)) Directory.CreateDirectory(pasta);
        string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
            Path.GetFileNameWithoutExtension(cena.path) + "_antes64.unity");
        if (!AssetDatabase.CopyAsset(cena.path, backup))
        { EditorUtility.DisplayDialog("64", "Nao consegui salvar backup; nenhuma alteracao aplicada.", "OK"); return; }
        try
        {
            Undo.IncrementCurrentGroup();
            int grupo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("SR64 - Restaurar FP depois dos baus");
            Undo.RecordObject(olhar, "SR64: camera FP e limites do bau");
            olhar.scooby = scooby;
            olhar.cameraDosOlhos = cameraOlhos;
            olhar.limiteHorizontal = 25f;
            olhar.limiteVertical = 0f;
            olhar.intervaloProtecaoDeSaida = .45f;
            olhar.restaurarPrimeiraPessoaAoSair = true;
            olhar.orientarScoobyParaEntrada = true;
            olhar.capturarCursorEnquantoAberto = true;
            olhar.logDiagnostico = true;
            if (!olhar.RegistrarPosePrimeiraPessoaDaCena())
                throw new InvalidOperationException("Nao foi possivel gravar a pose FP. Verifique camera, parentesco e Play Mode.");
            olhar.enabled = true;
            EditorUtility.SetDirty(olhar);
            foreach (SR61BauOrientacao b in baus)
            {
                Undo.RecordObject(b, "SR64: recuar a lente um pouco na borda frontal do bau");
                // Aumenta somente o recuo da borda; nao muda a orientacao, a escala ou geometria.
                b.recuoDaBorda = Mathf.Clamp(Mathf.Max(b.recuoDaBorda + .06f, .15f), .025f, .24f);
                EditorUtility.SetDirty(b);
            }
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(cena);
            if (!EditorSceneManager.SaveScene(cena)) throw new IOException("Nao foi possivel salvar a cena.");
            Debug.Log("[SR64] Instalado. Backup: " + backup + ". Recuo nos baus +0.06m (limitado); yaw +-25, pitch 0; camera FP restaurada apos sair.");
            EditorUtility.DisplayDialog("64 - Instalado para teste", "Backup: " + backup +
                "\nNao alterei BauTesouroEsconderijo, fisica, WASD, tampas ou posicoes dos baus. " +
                "Teste entrada e saida repetidas antes de usar a cena principal.", "OK");
            Detectar();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("64 - falha", "Instalacao nao foi concluida. Restaure o backup: " + backup +
                "\n" + ex.Message, "OK");
        }
    }
}
#endif
