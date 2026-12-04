#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Safe, editor-only recovery tool for stage 51. Compiles in its OWN assembly
/// and never directly references game/runtime scripts. Does not touch scenes.
/// </summary>
public sealed class SausageRun51ResgateMenu : EditorWindow
{
    private const string Folder = "Assets/SausageRun51Resgate";
    private const string EditorPath = "Assets/Editor/SausageRun51SuperficiesExternas.cs";
    private const string RuntimePath = "Assets/_SausageRun3D/Scripts/Player/SR51ProtecaoSuperficiesCamera.cs";
    private const string EditorSource = Folder + "/InstallSource/SausageRun51SuperficiesExternas.cs.txt";
    private const string RuntimeSource = Folder + "/InstallSource/SR51ProtecaoSuperficiesCamera.cs.txt";
    private const string BackupFolder = "Assets/_SausageRun3D/Backups/Etapa51Resgate";

    private readonly List<string> editorMatches = new List<string>();
    private readonly List<string> runtimeMatches = new List<string>();
    private string diagnostico = "Clique em DIAGNOSTICAR para verificar a instalacao.";
    private bool substituirModificados;
    private bool desabilitarDuplicados = true;
    private bool encontrado;

    [MenuItem("Sausage Run/51R - RESGATAR instalador da Etapa 51", false, 52)]
    public static void AbrirMenuPrincipal() { GetWindow<SausageRun51ResgateMenu>("Resgate 51 - Menu"); }

    [MenuItem("Tools/Scooby/51R - Resgatar menu da Etapa 51", false, 52)]
    public static void AbrirMenuTools() { AbrirMenuPrincipal(); }

    [MenuItem("Assets/Sausage Run/51R - Diagnosticar instalacao", false, 52)]
    public static void AbrirMenuAssets() { AbrirMenuPrincipal(); }

    private static string Abs(string assetPath)
    {
        string root = Path.GetDirectoryName(Application.dataPath);
        return Path.GetFullPath(Path.Combine(root, assetPath.Replace('/', Path.DirectorySeparatorChar)));
    }

    private static string AsAssetPath(string absolute)
    {
        string a = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar);
        string p = Path.GetFullPath(absolute);
        if (!p.StartsWith(a + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return "";
        return "Assets/" + p.Substring(a.Length + 1).Replace('\\', '/');
    }

    private static List<string> EncontrarTodos(string filename)
    {
        var result = new List<string>();
        if (!Directory.Exists(Application.dataPath)) return result;
        foreach (string file in Directory.GetFiles(Application.dataPath, filename, SearchOption.AllDirectories))
        {
            string assetPath = AsAssetPath(file);
            if (!string.IsNullOrEmpty(assetPath)) result.Add(assetPath);
        }
        result.Sort(StringComparer.OrdinalIgnoreCase);
        return result;
    }

    private static bool MesmoConteudo(string a, string b)
    {
        if (!File.Exists(a) || !File.Exists(b)) return false;
        return File.ReadAllText(a) == File.ReadAllText(b);
    }

    private static Type BuscarJanelaOriginal()
    {
        foreach (Type type in TypeCache.GetTypesDerivedFrom<EditorWindow>())
            if (type.Name == "SausageRun51SuperficiesExternas") return type;
        return null;
    }

    private void OnEnable() { Diagnosticar(); }

    private void Diagnosticar()
    {
        editorMatches.Clear(); runtimeMatches.Clear();
        editorMatches.AddRange(EncontrarTodos("SausageRun51SuperficiesExternas.cs"));
        runtimeMatches.AddRange(EncontrarTodos("SR51ProtecaoSuperficiesCamera.cs"));
        encontrado = BuscarJanelaOriginal() != null;
        bool rootOk = File.Exists(Abs(EditorPath)) && File.Exists(Abs(RuntimePath));
        bool fontesOk = File.Exists(Abs(EditorSource)) && File.Exists(Abs(RuntimeSource));
        diagnostico = "Arquivos originais na pasta esperada: " + (rootOk ? "SIM" : "NAO") +
            "\nScripts da Etapa 51 encontrados: Editor=" + editorMatches.Count +
            ", Runtime=" + runtimeMatches.Count +
            "\nJanela original compilada: " + (encontrado ? "SIM" : "NAO") +
            "\nArquivos de recuperacao presentes: " + (fontesOk ? "SIM" : "NAO") +
            "\nUnity compilando: " + (EditorApplication.isCompiling ? "SIM" : "NAO") +
            "\nSe a janela original nao compila, veja o primeiro erro vermelho no Console.";
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 51R | RESGATE DO MENU DA ETAPA 51", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Esta ferramenta NAO modifica a cena nem a camera. " +
            "Ela reinstala os dois scripts originais da Etapa 51 nos locais certos e identifica duplicatas. " +
            "Foi isolada em um Assembly Definition de Editor para nao depender diretamente dos scripts do jogo.", MessageType.Info);

        if (GUILayout.Button("1. DIAGNOSTICAR INSTALACAO", GUILayout.Height(30))) Diagnosticar();
        EditorGUILayout.HelpBox(diagnostico, encontrado ? MessageType.Info : MessageType.Warning);
        if (editorMatches.Count > 0)
        {
            EditorGUILayout.LabelField("Arquivos Editor encontrados:", EditorStyles.boldLabel);
            foreach (string s in editorMatches) EditorGUILayout.SelectableLabel(s, GUILayout.Height(19));
        }
        if (runtimeMatches.Count > 0)
        {
            EditorGUILayout.LabelField("Arquivos Runtime encontrados:", EditorStyles.boldLabel);
            foreach (string s in runtimeMatches) EditorGUILayout.SelectableLabel(s, GUILayout.Height(19));
        }
        if (GUILayout.Button("2. ABRIR INSTALADOR DA ETAPA 51", GUILayout.Height(33))) AbrirInstalador();

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("Recuperacao dos scripts", EditorStyles.boldLabel);
        substituirModificados = EditorGUILayout.ToggleLeft("Substituir scripts existentes que tenham sido modificados (cria backup)", substituirModificados);
        desabilitarDuplicados = EditorGUILayout.ToggleLeft("Isolar copias extras dos scripts 51 para evitar tipos duplicados", desabilitarDuplicados);
        if (GUILayout.Button("3. REPARAR / REINSTALAR ARQUIVOS DA ETAPA 51", GUILayout.Height(39))) Reparar();
        if (GUILayout.Button("ABRIR CONSOLE DA UNITY")) EditorApplication.ExecuteMenuItem("Window/General/Console");
        if (GUILayout.Button("COPIAR RELATORIO")) GUIUtility.systemCopyBuffer = diagnostico;
        EditorGUILayout.HelpBox("Se NEM este menu 51R aparecer apos importar, verifique " +
            "Window > General > Console. Um erro de compilacao no projeto pode impedir novos menus, " +
            "e o arquivo .unity sozinho nao informa quais erros existem.", MessageType.None);
    }

    private void AbrirInstalador()
    {
        Type original = BuscarJanelaOriginal();
        if (original == null)
        {
            EditorUtility.DisplayDialog("Etapa 51 nao compilada",
                "A janela original SausageRun51SuperficiesExternas nao esta carregada. " +
                "Clique REPARAR, aguarde a Unity compilar e veja os erros vermelhos no Console, se persistirem.", "OK");
            return;
        }
        EditorWindow win = GetWindow(original);
        win.Show(); win.Focus();
    }

    private static string NovoBackup(string origem)
    {
        string backupDirectory = Abs(BackupFolder);
        Directory.CreateDirectory(backupDirectory);
        string stem = origem.Replace('\\', '_').Replace('/', '_').Replace(':', '_');
        return Path.Combine(backupDirectory, DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" + stem + ".disabled.txt");
    }

    private static void IsolarDuplicatas(List<string> all, string canonical, List<string> relatorio)
    {
        foreach (string path in all)
        {
            if (string.Equals(path, canonical, StringComparison.OrdinalIgnoreCase)) continue;
            string old = Abs(path);
            if (!File.Exists(old)) continue;
            string backup = NovoBackup(path);
            // Move to a non-compiling .txt file and retain the original .meta alongside it.
            File.Move(old, backup);
            string meta = old + ".meta";
            if (File.Exists(meta)) File.Move(meta, backup + ".meta");
            relatorio.Add("Copia duplicada isolada: " + path + " -> " + AsAssetPath(backup));
        }
    }

    private static void CopiarFonte(string source, string target, bool substituir, List<string> relatorio)
    {
        string from = Abs(source);
        string to = Abs(target);
        if (!File.Exists(from)) throw new IOException("Arquivo original .cs.txt ausente: " + source);
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        if (File.Exists(to))
        {
            if (MesmoConteudo(from, to))
            { relatorio.Add("Ja correto: " + target); return; }
            if (!substituir)
            { relatorio.Add("PRESERVADO (modificado): " + target + ". Marque substituicao somente apos revisar."); return; }
            string backup = NovoBackup(target);
            File.Copy(to, backup);
            relatorio.Add("Backup de versao anterior: " + AsAssetPath(backup));
        }
        File.Copy(from, to, true);
        relatorio.Add("Restaurado: " + target);
    }

    private void Reparar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
        { EditorUtility.DisplayDialog("Unity ocupada", "Saia do Play Mode e aguarde a compilacao antes de reparar.", "OK"); return; }
        Diagnosticar();
        bool temDuplicados = editorMatches.Count > 1 || runtimeMatches.Count > 1;
        if (temDuplicados && !desabilitarDuplicados)
        {
            EditorUtility.DisplayDialog("Duplicatas detectadas",
                "Foram encontradas copias extras dos scripts da Etapa 51. Marque a opcao de isolar duplicatas antes de reparar.", "OK");
            return;
        }
        string confirm = "A ferramenta criara ou restaurara SOMENTE os scripts de Etapa 51: " +
            "\n" + EditorPath + "\n" + RuntimePath +
            "\n\nNao altera a cena, o Scooby, a camera nem scripts de outras etapas. " +
            "Copias duplicadas (caso encontradas) serao guardadas como texto na pasta de backup.";
        if (!EditorUtility.DisplayDialog("Etapa 51R - Confirmar reparo", confirm, "REPARAR", "Cancelar")) return;
        var changes = new List<string>();
        try
        {
            if (desabilitarDuplicados)
            {
                IsolarDuplicatas(editorMatches, EditorPath, changes);
                IsolarDuplicatas(runtimeMatches, RuntimePath, changes);
            }
            CopiarFonte(EditorSource, EditorPath, substituirModificados, changes);
            CopiarFonte(RuntimeSource, RuntimePath, substituirModificados, changes);
            diagnostico = string.Join("\n", changes.ToArray()) + "\nUnity atualizara os scripts. Depois verifique o Console.";
            Debug.Log("[Scooby 51R] " + diagnostico);
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
            EditorUtility.DisplayDialog("Reparo solicitado", diagnostico, "OK");
            Diagnosticar();
        }
        catch (Exception e)
        {
            diagnostico = "Erro de arquivo no reparo: " + e.Message;
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Erro Etapa 51R", diagnostico, "OK");
        }
    }
}
#endif
