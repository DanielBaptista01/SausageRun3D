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
/// Correcao 65D do instalador 65C: o campo alcanceMordida pode existir SOMENTE
/// nos ObjetoMordivel. Nao exigir que ScoobyMordida tambem tenha esse campo.
/// Nao injeta input, nao adiciona componentes runtime, nao toca em fisica nem cameras.
/// </summary>
public sealed class SR65CAjustarAlcanceCena : EditorWindow
{
    private readonly List<MonoBehaviour> componentes = new List<MonoBehaviour>();
    private readonly List<float> valores = new List<float>();
    private float alcanceMaximo = 0.30f;
    private string diagnostico = "Clique em ANALISAR CENA.";
    private Vector2 scroll;
    private string cenaDetectada;
    private int totalMordedoresDetectados;
    private int totalMordiveisDetectados;

    [MenuItem("Sausage Run/65C - MORDIDA: corrigir alcance serializado de cada objeto", false, 655)]
    private static void Abrir()
    {
        GetWindow<SR65CAjustarAlcanceCena>("Scooby 65C - Alcance");
    }

    [MenuItem("Tools/Scooby/65C - Reduzir alcance da mordida na cena", false, 655)]
    private static void AbrirAlternativo() { Abrir(); }

    private static bool TipoPermitido(MonoBehaviour mb)
    {
        if (!mb) return false;
        string tipo = mb.GetType().Name;
        return tipo == "ScoobyMordida" || tipo == "ObjetoMordivel";
    }

    private static bool LerAlcance(MonoBehaviour mb, out float valor)
    {
        valor = 0f;
        if (!TipoPermitido(mb)) return false;
        SerializedObject so = new SerializedObject(mb);
        SerializedProperty p = so.FindProperty("alcanceMordida");
        if (p == null || p.propertyType != SerializedPropertyType.Float) return false;
        valor = p.floatValue;
        return true;
    }

    private void Analisar()
    {
        componentes.Clear();
        valores.Clear();
        Scene cena = SceneManager.GetActiveScene();
        cenaDetectada = cena.path;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("CENA: " + cena.path);
        int mordedor = 0, mordiveis = 0, semCampo = 0;
        foreach (GameObject raiz in cena.GetRootGameObjects())
        {
            foreach (MonoBehaviour mb in raiz.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!TipoPermitido(mb)) continue;
                if (mb.GetType().Name == "ScoobyMordida") mordedor++; else mordiveis++;
                if (LerAlcance(mb, out float valor))
                {
                    componentes.Add(mb);
                    valores.Add(valor);
                    sb.AppendLine("[ALCANCE] " + mb.GetType().Name + " | " + Caminho(mb.transform) +
                        " | atual=" + valor.ToString("F3") + " | proposto=maximo " + alcanceMaximo.ToString("F3"));
                }
                else
                {
                    semCampo++;
                    sb.AppendLine("[SEM CAMPO] " + mb.GetType().Name + " | " + Caminho(mb.transform));
                }
            }
        }
        totalMordedoresDetectados = mordedor;
        totalMordiveisDetectados = mordiveis;
        sb.AppendLine("Detectados: ScoobyMordida=" + mordedor +
            ", ObjetoMordivel=" + mordiveis + ", editaveis=" + componentes.Count + ", sem alcanceMordida=" + semCampo);
        sb.AppendLine("ALERTA: isto altera valores do Inspector, NAO muda a rotina C# que valida a tecla G.");
        if (mordedor > 0 && semCampo > 0)
            sb.AppendLine("INFO 65D: ScoobyMordida pode nao ter alcanceMordida. Isso NAO bloqueia a edicao dos ObjetoMordivel.");
        if (mordedor == 0 || mordiveis == 0)
            sb.AppendLine("ATENCAO: faltam componentes. Nao aplicar ate a cena correta estar carregada.");
        diagnostico = sb.ToString();
        Repaint();
    }

    private static string Caminho(Transform t)
    {
        string caminho = t.name;
        while (t.parent) { t = t.parent; caminho = t.name + "/" + caminho; }
        return caminho;
    }

    private void OnGUI()
    {
        GUILayout.Label("65C | Reduzir alcance real configurado na cena", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Ajusta SOMENTE o campo float 'alcanceMordida' que realmente existe nos componentes ScoobyMordida e ObjetoMordivel. " +
            "Nao instala controladores, nao muda WASD/camera/baus, nao altera scripts C#. " +
            "Se o codigo original de G ignorar esse campo, sera preciso editar ScoobyMordida.cs.",
            MessageType.Info);
        alcanceMaximo = EditorGUILayout.Slider("Alcance maximo (unidades Unity)", alcanceMaximo, 0.16f, 0.60f);
        if (GUILayout.Button("1. ANALISAR CENA E VALORES", GUILayout.Height(32))) Analisar();
        EditorGUILayout.HelpBox("Proposta inicial: 0,30. Componentes que ja tenham alcance menor que esse valor sao preservados. " +
            "Nenhum objeto e movido, escalado ou reconfigurado.", MessageType.None);
        bool cenaIgual = SceneManager.GetActiveScene().path == cenaDetectada;
        // 65D: a classe ScoobyMordida nao contem o campo alcanceMordida
        // nesta versao do projeto. Exigir esse campo a mantinha bloqueada para sempre.
        // So a presenca dos ObjetoMordivel com campo valido habilita o ajuste.
        bool haAlcancesEditaveis = componentes.Exists(m => m && m.GetType().Name == "ObjetoMordivel");
        bool pronto = cenaIgual && !EditorApplication.isPlaying && !EditorApplication.isCompiling &&
                      haAlcancesEditaveis && totalMordedoresDetectados > 0 &&
                      totalMordiveisDetectados > 0 && !string.IsNullOrEmpty(cenaDetectada);
        if (totalMordedoresDetectados > 0 && haAlcancesEditaveis)
            EditorGUILayout.HelpBox("65D: o script ScoobyMordida nao possui alcanceMordida, mas os componentes " +
                "ObjetoMordivel podem ser ajustados. Esta operacao corrige APENAS os valores de alcance " +
                "dos objetos. A rotina C# da tecla G ainda precisa ser testada.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(!pronto))
        {
            if (GUILayout.Button("2. BACKUP + LIMITAR ALCANCE NOS COMPONENTES", GUILayout.Height(43))) Aplicar();
        }
        if (GUILayout.Button("COPIAR RELATORIO")) EditorGUIUtility.systemCopyBuffer = diagnostico;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(diagnostico, EditorStyles.textArea, GUILayout.MinHeight(195));
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path) || cena.path != cenaDetectada)
        {
            EditorUtility.DisplayDialog("65C", "Salve e analise novamente a cena ativa antes de aplicar.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Sausage Run 65C",
            "Criar copia da cena e reduzir somente alcanceMordida para NO MAXIMO " + alcanceMaximo.ToString("F2") +
            " nas instancias da cena? Nao altera codigo C# nem a mecanica de G diretamente.",
            "BACKUP E AJUSTAR", "Cancelar")) return;

        const string pasta = "Assets/SausageRun65C/Backups";
        Directory.CreateDirectory(pasta);
        string copia = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
            Path.GetFileNameWithoutExtension(cena.path) + "_antes65C.unity");
        if (!AssetDatabase.CopyAsset(cena.path, copia))
        {
            EditorUtility.DisplayDialog("65C", "Falha ao salvar backup. Nada foi alterado.", "OK");
            return;
        }
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("65C - Limitar alcance da mordida");
        int alterados = 0, menores = 0, semCampo = 0;
        try
        {
            foreach (MonoBehaviour mb in componentes)
            {
                if (!mb || !TipoPermitido(mb)) continue;
                SerializedObject so = new SerializedObject(mb);
                so.Update();
                SerializedProperty p = so.FindProperty("alcanceMordida");
                if (p == null || p.propertyType != SerializedPropertyType.Float)
                {
                    semCampo++;
                    continue;
                }
                if (p.floatValue <= alcanceMaximo)
                {
                    menores++;
                    continue;
                }
                Undo.RecordObject(mb, "65C - alcanceMordida reduzido");
                p.floatValue = alcanceMaximo;
                so.ApplyModifiedProperties();
                PrefabUtility.RecordPrefabInstancePropertyModifications(mb);
                EditorUtility.SetDirty(mb);
                alterados++;
            }
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(cena);
            if (!EditorSceneManager.SaveScene(cena)) throw new IOException("SaveScene falhou");
            Debug.Log("[65C] Alcances reduzidos: " + alterados + ", ja menores: " + menores +
                ", sem campo: " + semCampo + ". Backup: " + copia);
            EditorUtility.DisplayDialog("65C - Valores ajustados",
                "Atualizados: " + alterados + " componentes. Backup: " + copia +
                "\n\nIMPORTANTE: teste G perto/longe/por cima/atraves de parede. Se G continuar permitido longe, " +
                "o script ScoobyMordida.cs precisa ser corrigido diretamente.", "OK");
            Analisar();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("65C - Erro", "Alteracao nao concluida. Restaure backup se necessario: " + copia, "OK");
        }
    }
}
#endif
