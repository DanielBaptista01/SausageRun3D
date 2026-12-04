#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 65E: reequilibra SOMENTE o campo serializado alcanceMordida de ObjetoMordivel.
/// Nao injeta entrada de mouse/G, nao altera fisica nem scripts de movimento ou camera.
/// Instala por cena com backup e Undo. Compatível com Unity 6.
/// </summary>
public sealed class SR65EAumentarAlcanceMordida : EditorWindow
{
    [Serializable]
    private sealed class Entrada
    {
        public MonoBehaviour componente;
        public float valorAtual;
        public bool bau;
        public string caminho;
    }

    private readonly List<Entrada> entradas = new List<Entrada>();
    private float alcanceBanco = 0.55f;
    private float alcanceBau = 0.75f;
    private string caminhoCena = "";
    private string relatorio = "Clique em ANALISAR CENA para verificar os objetos.";
    private Vector2 rolagem;

    [MenuItem("Sausage Run/65E - MORDIDA: aumentar alcance de baus e bancos", false, 656)]
    private static void Abrir()
    {
        GetWindow<SR65EAumentarAlcanceMordida>("Scooby 65E - Alcance");
    }

    [MenuItem("Tools/Scooby/65E - Alcance ajustavel da mordida", false, 656)]
    private static void AbrirAlternativo() { Abrir(); }

    private static string CaminhoHierarquia(Transform t)
    {
        string caminho = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            caminho = t.name + "/" + caminho;
        }
        return caminho;
    }

    private static bool EhBauDeBrinquedos(string caminho)
    {
        return caminho.IndexOf("Bau_Brinquedos", StringComparison.OrdinalIgnoreCase) >= 0 ||
               caminho.IndexOf("Baú_Brinquedos", StringComparison.OrdinalIgnoreCase) >= 0 ||
               caminho.IndexOf("Bau_Brinquedo", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private float Proposta(Entrada e) { return e.bau ? alcanceBau : alcanceBanco; }

    private void Analisar()
    {
        entradas.Clear();
        Scene cena = SceneManager.GetActiveScene();
        caminhoCena = cena.path;
        StringBuilder texto = new StringBuilder();
        texto.AppendLine("CENA: " + (string.IsNullOrEmpty(caminhoCena) ? "NAO SALVA" : caminhoCena));
        int baus = 0, bancos = 0, semCampo = 0;
        foreach (GameObject raiz in cena.GetRootGameObjects())
        {
            foreach (MonoBehaviour mb in raiz.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "ObjetoMordivel") continue;
                SerializedObject so = new SerializedObject(mb);
                SerializedProperty p = so.FindProperty("alcanceMordida");
                string caminho = CaminhoHierarquia(mb.transform);
                if (p == null || p.propertyType != SerializedPropertyType.Float)
                {
                    semCampo++;
                    texto.AppendLine("[IGNORADO - sem campo] " + caminho);
                    continue;
                }
                bool bau = EhBauDeBrinquedos(caminho);
                // Os objetos desconhecidos ficam fora da lista para evitar mudar outras mecânicas.
                if (!bau && caminho.IndexOf("Banco_Baixo_Mordivel", StringComparison.OrdinalIgnoreCase) < 0)
                {
                    texto.AppendLine("[NAO MODIFICAR - tipo desconhecido] " + caminho);
                    continue;
                }
                entradas.Add(new Entrada { componente = mb, caminho = caminho, valorAtual = p.floatValue, bau = bau });
                if (bau) baus++; else bancos++;
            }
        }
        texto.AppendLine("Encontrados: " + baus + " bau(s) de brinquedos, " + bancos + " banco(s). Sem campo=" + semCampo);
        texto.AppendLine("Alcance proposto: baus=" + alcanceBau.ToString("F2") + ", bancos=" + alcanceBanco.ToString("F2"));
        foreach (Entrada e in entradas)
            texto.AppendLine((e.bau ? "[BAU] " : "[BANCO] ") + e.caminho +
                " | atual=" + e.valorAtual.ToString("F3") + " -> proposta=" + Proposta(e).ToString("F3"));
        texto.AppendLine("Nao altera G, arrasto, Collider, camera, baus de esconderijo ou WASD.");
        if (baus == 0) texto.AppendLine("ATENCAO: nenhum Bau_Brinquedos reconhecido; operacao bloqueada.");
        relatorio = texto.ToString();
        Repaint();
    }

    private bool PodeAplicar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling ||
            !cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path) ||
            cena.path != caminhoCena || entradas.Count == 0) return false;
        bool temBau = false;
        foreach (Entrada e in entradas)
        {
            if (!e.componente) return false;
            if (e.bau) temBau = true;
        }
        return temBau;
    }

    private void OnGUI()
    {
        GUILayout.Label("ETAPA 65E | RECUPERAR MORDIDA PROXIMA DO BAU", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A Etapa 65D limitou o alcance a 0,30; no video, Scooby precisa encostar muito no bau. " +
            "Esta etapa configura valores moderados diferentes para Bau_Brinquedos e Banco_Baixo_Mordivel. " +
            "Aplica os valores EXATOS, inclusive quando o Inspector estiver em 0,30. " +
            "Nao executa nenhuma etapa antiga.", MessageType.Info);
        alcanceBau = EditorGUILayout.Slider("Bau de brinquedos", alcanceBau, .35f, 1.10f);
        alcanceBanco = EditorGUILayout.Slider("Banco mordivel", alcanceBanco, .30f, .95f);
        if (GUILayout.Button("1. ANALISAR CENA E ALCANCES", GUILayout.Height(36))) Analisar();
        EditorGUILayout.HelpBox(
            "Sugestao inicial: bau 0,75 e banco 0,55 unidades. Se mudar os controles, execute ANALISAR outra vez. " +
            "Nao execute novamente 65C/65D depois, pois elas podem limitar os valores a 0,30.",
            MessageType.None);
        using (new EditorGUI.DisabledScope(!PodeAplicar()))
            if (GUILayout.Button("2. BACKUP + AUMENTAR ALCANCE DOS OBJETOS", GUILayout.Height(44))) Aplicar();
        if (!PodeAplicar())
            EditorGUILayout.HelpBox("Selecione e salve a cena com os objetos de brinquedos, saia do Play Mode e clique em ANALISAR.", MessageType.Warning);
        if (GUILayout.Button("COPIAR DIAGNOSTICO")) EditorGUIUtility.systemCopyBuffer = relatorio;
        rolagem = EditorGUILayout.BeginScrollView(rolagem);
        EditorGUILayout.SelectableLabel(relatorio, EditorStyles.textArea, GUILayout.MinHeight(220));
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        if (!PodeAplicar()) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene cena = SceneManager.GetActiveScene();
        if (!EditorUtility.DisplayDialog("Sausage Run 65E",
            "Aplicar exatamente " + alcanceBau.ToString("F2") + " nos baus de brinquedos e " +
            alcanceBanco.ToString("F2") + " nos bancos mordiveis desta cena? Sera criado um backup antes.",
            "FAZER BACKUP E APLICAR", "Cancelar")) return;
        const string pasta = "Assets/SausageRun65E/Backups";
        Directory.CreateDirectory(pasta);
        AssetDatabase.Refresh();
        string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
            Path.GetFileNameWithoutExtension(cena.path) + "_antes65E.unity");
        if (!AssetDatabase.CopyAsset(cena.path, backup))
        {
            EditorUtility.DisplayDialog("65E", "Nao consegui criar o backup. Nada foi modificado.", "OK");
            return;
        }
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("65E - Recuperar alcance da mordida");
        int alterados = 0;
        try
        {
            foreach (Entrada e in entradas)
            {
                MonoBehaviour mb = e.componente;
                if (!mb || mb.GetType().Name != "ObjetoMordivel") continue;
                float novo = Proposta(e);
                SerializedObject so = new SerializedObject(mb);
                so.Update();
                SerializedProperty p = so.FindProperty("alcanceMordida");
                if (p == null || p.propertyType != SerializedPropertyType.Float) continue;
                if (Mathf.Approximately(p.floatValue, novo)) continue;
                Undo.RecordObject(mb, "65E - Atualizar alcanceMordida");
                p.floatValue = novo;
                so.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
                EditorUtility.SetDirty(mb);
                alterados++;
            }
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(cena);
            if (!EditorSceneManager.SaveScene(cena)) throw new IOException("Nao foi possivel salvar a cena.");
            Debug.Log("[65E] Alcances atualizados: " + alterados + ". Backup: " + backup);
            EditorUtility.DisplayDialog("65E - Configuracao aplicada",
                "Objetos ajustados: " + alterados + ".\nBackup da cena: " + backup +
                "\nTeste G perto, longe e em cima de cada objeto. " +
                "Se o comportamento nao mudar, a rotina original ScoobyMordida precisa de revisao.", "OK");
            Analisar();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("65E - Falha", "Confira o backup " + backup +
                ". A cena pode ter sido modificada parcialmente. " + ex.Message, "OK");
        }
    }
}
#endif
