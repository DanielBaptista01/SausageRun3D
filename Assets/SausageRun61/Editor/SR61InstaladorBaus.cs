#if UNITY_EDITOR
using System;
using System.IO;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun61;

/// <summary>
/// Instalador restrito: NAO edita a geometria, fisica ou script de bau original.
/// Configura a visao da borda DIANTEIRA (oposta a tampa) e a rotacao do mouse.
/// </summary>
public sealed class SR61InstaladorBaus : EditorWindow
{
    private Transform scooby;
    private Camera olhos;
    private readonly List<MonoBehaviour> baus = new List<MonoBehaviour>();
    private readonly List<MonoBehaviour> controladores58 = new List<MonoBehaviour>();
    private readonly List<MonoBehaviour> guardas59 = new List<MonoBehaviour>();
    private bool desativarOlhar58 = true;
    private bool sincronizar59 = true;
    private bool capturarMouse = true;
    private bool orientarScooby = true;
    private string relatorio = "Clique DETECTAR para analisar a cena.";
    private Vector2 scroll;

    [MenuItem("Sausage Run/61 - BAUS: frente da entrada e olhar livre", false, 61)]
    private static void Abrir() { GetWindow<SR61InstaladorBaus>("Scooby 61 - Visao dos Baus"); }
    [MenuItem("Tools/Scooby/61 - Frente dos baus e olhar livre", false, 61)]
    private static void Alternativo() { Abrir(); }

    private void OnEnable() { Detectar(); }

    private static IEnumerable<Transform> Hierarquia(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true)) yield return t;
    }
    private static IEnumerable<MonoBehaviour> Scripts(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (MonoBehaviour m in raiz.GetComponentsInChildren<MonoBehaviour>(true)) if (m) yield return m;
    }
    private static Transform Referencia(MonoBehaviour comp, string campo)
    {
        SerializedProperty p = new SerializedObject(comp).FindProperty(campo);
        return p != null && p.propertyType == SerializedPropertyType.ObjectReference
            ? p.objectReferenceValue as Transform : null;
    }
    private static string Caminho(Transform t)
    {
        if (!t) return "(nulo)";
        var partes = new List<string>();
        while (t) { partes.Add(t.name); t = t.parent; }
        partes.Reverse();
        return string.Join("/", partes.ToArray());
    }

    private void Detectar()
    {
        baus.Clear(); controladores58.Clear(); guardas59.Clear();
        Scene cena = SceneManager.GetActiveScene();
        scooby = null; olhos = null;
        foreach (Transform t in Hierarquia(cena))
        {
            if (!scooby && t.name == "Scooby") scooby = t;
            if (!olhos && t.name == "Scooby_Visao_Olhos") olhos = t.GetComponent<Camera>();
        }
        foreach (MonoBehaviour m in Scripts(cena))
        {
            switch (m.GetType().Name)
            {
                case "BauTesouroEsconderijo": baus.Add(m); break;
                case "SR58OlharBau": controladores58.Add(m); break;
                case "SR59BarreiraVisaoExterna": guardas59.Add(m); break;
            }
        }
        var sb = new StringBuilder();
        sb.AppendLine("CENA: " + cena.path);
        sb.AppendLine("Scooby " + (scooby ? "OK" : "FALTA") + ", Scooby_Visao_Olhos " + (olhos ? "OK" : "FALTA"));
        sb.AppendLine("Baus: " + baus.Count + ", SR58OlharBau: " + controladores58.Count + ", Barreira59: " + guardas59.Count);
        foreach (MonoBehaviour b in baus)
        {
            Transform dentro = Referencia(b, "pontoInterior");
            Transform saida = Referencia(b, "pontoSaida");
            Transform pivo = Referencia(b, "tampaPivo");
            sb.AppendLine("BAU: " + Caminho(b.transform) + " | Interior=" + (dentro ? "OK" : "FALTA") +
                " | Saida=" + (saida ? "OK" : "FALTA") + " | Tampa=" + (pivo ? "OK" : "FALTA"));
        }
        relatorio = sb.ToString();
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("ETAPA 61 | BAU: FRENTE OPOSTA A DOBRADICA", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Quando abrir a tampa, a camera ira ate a borda DIANTEIRA do bau, " +
            "olhando para a entrada (lado da fechadura). Mouse gira a cabeca. " +
            "A tela escura com tampa FECHADA e as mecanicas da Maria continuam no BauTesouroEsconderijo original. " +
            "Nao ha reposicionamento global do mapa nem modificacao da tampa.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR BAUS / CAMERA / CONTROLES", GUILayout.Height(32))) Detectar();
        EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
        desativarOlhar58 = EditorGUILayout.ToggleLeft("Desativar SR58OlharBau para eliminar dupla rotacao", desativarOlhar58);
        sincronizar59 = EditorGUILayout.ToggleLeft("Registrar pontos interiores nos guardas da Etapa 59", sincronizar59);
        orientarScooby = EditorGUILayout.ToggleLeft("Orientar o CORPO do Scooby para a entrada enquanto escondido", orientarScooby);
        capturarMouse = EditorGUILayout.ToggleLeft("Capturar mouse quando o bau estiver aberto (restaurar ao sair)", capturarMouse);
        if (EditorApplication.isPlaying)
            EditorGUILayout.HelpBox("Saia do Play Mode antes de instalar. Depois use o Play Mode para testar os quatro baus.", MessageType.Warning);
        bool incompletos = false;
        foreach (MonoBehaviour b in baus)
            incompletos |= !Referencia(b, "pontoInterior") || !Referencia(b, "tampaPivo") || !Referencia(b, "pontoSaida");
        if (incompletos)
            EditorGUILayout.HelpBox("Ao menos um baú nao possui pontoInterior, pontoSaida ou tampaPivo. Corrija suas referencias antes de aplicar.", MessageType.Error);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || !scooby || !olhos || baus.Count == 0 || incompletos))
            if (GUILayout.Button("2. FAZER BACKUP E INSTALAR ORIENTACAO DE TODOS OS BAUS", GUILayout.Height(44))) Aplicar();
        EditorGUILayout.Space(6);
        if (GUILayout.Button("3. SELECIONAR BAUS / MOSTRAR SETAS VERDES DA ENTRADA"))
        {
            var selecionados = new List<UnityEngine.Object>();
            foreach (MonoBehaviour b in baus) if (b) selecionados.Add(b.gameObject);
            Selection.objects = selecionados.ToArray();
            SceneView.RepaintAll();
        }
        EditorGUILayout.HelpBox("Depois de instalar, selecione cada BAU na Scene View: a seta VERDE deve apontar para a fechadura/entrada " +
            "(oposta a tampa). Se apontar para o lado contrario, marque 'Inverter Frente' no componente SR61 Bau Orientacao daquele bau. " +
            "Os pontos sao LOCAIS e continuam seguindo o objeto se ele for girado ou redimensionado.", MessageType.None);
        if (GUILayout.Button("COPIAR RELATORIO")) GUIUtility.systemCopyBuffer = relatorio;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(relatorio, EditorStyles.textArea, GUILayout.MinHeight(155));
        EditorGUILayout.EndScrollView();
    }

    private static void SincronizarGuarda59(MonoBehaviour guarda, List<MonoBehaviour> baus)
    {
        SerializedObject so = new SerializedObject(guarda);
        SerializedProperty pontos = so.FindProperty("pontosInterioresBaus");
        if (pontos == null || !pontos.isArray) return;
        var lista = new List<Transform>();
        for (int i = 0; i < pontos.arraySize; i++)
        {
            SerializedProperty p = pontos.GetArrayElementAtIndex(i);
            Transform t = p.objectReferenceValue as Transform;
            if (t && !lista.Contains(t)) lista.Add(t);
        }
        foreach (MonoBehaviour b in baus)
        {
            Transform t = Referencia(b, "pontoInterior");
            if (t && !lista.Contains(t)) lista.Add(t);
        }
        Undo.RecordObject(guarda, "61: sincronizar pontos interiores com 59");
        pontos.arraySize = lista.Count;
        for (int i = 0; i < lista.Count; i++) pontos.GetArrayElementAtIndex(i).objectReferenceValue = lista[i];
        so.ApplyModifiedProperties();
    }

    private void Aplicar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("Etapa 61", "Salve a cena antes de instalar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Etapa 61 - BAUS", "Sera criado um backup da cena e instaladas referencias " +
            "a cada bau existente. A mecanica ORIGINAL nao sera removida. " +
            "Os ajustes de camera funcionam somente quando Scooby esta escondido e a tampa esta aberta.",
            "CRIAR BACKUP E INSTALAR", "Cancelar")) return;
        try
        {
            const string pasta = "Assets/SausageRun61/Backups";
            Directory.CreateDirectory(pasta);
            string destino = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes61.unity");
            File.Copy(cena.path, destino);
            AssetDatabase.ImportAsset(destino);
            Undo.IncrementCurrentGroup();
            int grupo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("SR61 Baus - orientacao para entrada, mouse livre");
            int criados = 0;
            foreach (MonoBehaviour b in baus)
            {
                SR61BauOrientacao configuracao = b.GetComponent<SR61BauOrientacao>();
                if (!configuracao) { configuracao = Undo.AddComponent<SR61BauOrientacao>(b.gameObject); criados++; }
                Undo.RecordObject(configuracao, "61: configuracao do bau real");
                configuracao.bauOriginal = b;
                configuracao.pontoInterior = Referencia(b, "pontoInterior");
                configuracao.pontoSaida = Referencia(b, "pontoSaida");
                configuracao.tampaPivo = Referencia(b, "tampaPivo");
                EditorUtility.SetDirty(configuracao);
            }
            SR61VisaoBauAberto vista = olhos.GetComponent<SR61VisaoBauAberto>();
            if (!vista) vista = Undo.AddComponent<SR61VisaoBauAberto>(olhos.gameObject);
            Undo.RecordObject(vista, "61: ativar modo olhar do bau");
            vista.scooby = scooby;
            vista.cameraDosOlhos = olhos;
            vista.capturarCursorEnquantoAberto = capturarMouse;
            vista.orientarScoobyParaEntrada = orientarScooby;
            vista.enabled = true;
            EditorUtility.SetDirty(vista);
            int desativados = 0;
            if (desativarOlhar58)
                foreach (MonoBehaviour c in controladores58)
                {
                    if (!c || !c.enabled) continue;
                    Undo.RecordObject(c, "61: desligar camera paralela 58");
                    c.enabled = false;
                    EditorUtility.SetDirty(c);
                    desativados++;
                }
            if (sincronizar59) foreach (MonoBehaviour g in guardas59) if (g) SincronizarGuarda59(g, baus);
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            string resumo = "Instalacao concluida na cena (pendente teste em Play Mode). " +
                "Baus configurados: " + baus.Count + " | novos componentes: " + criados +
                " | conflito58 desativado: " + desativados + "\nBackup: " + destino +
                "\nSelecione cada bau para confirmar a seta VERDE para a fechadura (nao para a dobradica).";
            Debug.Log("[SR61] " + resumo);
            EditorUtility.DisplayDialog("Sausage Run 61", resumo, "OK");
            Detectar();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Falha SR61", e.Message + "\nA cena pode ser revertida pelo backup.", "OK");
        }
    }
}
#endif
