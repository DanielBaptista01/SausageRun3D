#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Auditoria e reparo conservador da interface V25.4.
/// A UI de teste do Scooby e o log inferior sao normalmente IMGUI (OnGUI),
/// nao GameObjects de Text: desligar Text na Hierarchy nao resolve.
/// Esta ferramenta injeta um guard no INICIO de OnGUI, mantendo o restante
/// dos scripts intacto. Backups de fontes sao gravados em Library, fora de Assets.
/// </summary>
public class SRGameplayInterfaceFixV254 : EditorWindow
{
    private class Candidate
    {
        public string path;
        public string type;
        public bool attached;
    }

    private readonly List<Candidate> candidates = new List<Candidate>();
    private string report = "Use 1 - DIAGNOSTICAR. Nenhum arquivo e modificado durante o diagnostico.";
    private Vector2 scroll;
    private MonoScript manualTop;
    private MonoScript manualBottom;
    private bool fixTop = true;
    private bool fixBottom = true;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/25.4 - Cursor e limpar paineis de debug")]
    public static void ShowWindow()
    {
        var window = GetWindow<SRGameplayInterfaceFixV254>("Gameplay V25.4");
        window.minSize = new Vector2(570f, 520f);
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | INTERFACE V25.4", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Menu: cursor permanece livre no clique e botões respondem. Diagnostico dos paineis: busca scripts de OnGUI para OCULTAR somente o desenho da interface de testes, sem desabilitar gameplay.", MessageType.Info);
        fixTop = EditorGUILayout.ToggleLeft("Ocultar painel superior esquerdo (teste de animacoes)", fixTop);
        fixBottom = EditorGUILayout.ToggleLeft("Ocultar diagnostico inferior esquerdo", fixBottom);
        manualTop = (MonoScript)EditorGUILayout.ObjectField("Script superior (se nao detectado)", manualTop, typeof(MonoScript), false);
        manualBottom = (MonoScript)EditorGUILayout.ObjectField("Script inferior (se nao detectado)", manualBottom, typeof(MonoScript), false);
        EditorGUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR SEM ALTERAR", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("2 - CRIAR BACKUPS E OCULTAR OS PAINEIS", GUILayout.Height(34))) Apply();
        if (GUILayout.Button("3 - VERIFICAR OS SCRIPTS CORRIGIDOS", GUILayout.Height(34))) Verify();
        if (GUILayout.Button("4 - REVERTER SCRIPTS DE DEBUG (BACKUP)", GUILayout.Height(34))) Restore();
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static string BackupFolder
    {
        get
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/SausageRun3D_V254_Backups"));
        }
    }

    private static string ManifestPath => Path.Combine(BackupFolder, "backup_manifest.txt");

    private static bool HasOnGUI(string text)
    {
        return Regex.IsMatch(text, @"\bvoid\s+OnGUI\s*\(\s*\)\s*\{");
    }

    private static bool HasMonoBehaviourType(string path, string text)
    {
        MonoScript asset = AssetDatabase.LoadAssetAtPath<MonoScript>(path);
        Type type = asset ? asset.GetClass() : null;
        return type != null ? typeof(MonoBehaviour).IsAssignableFrom(type)
                            : text.Contains("MonoBehaviour");
    }

    private static HashSet<string> AttachedScripts()
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Suporte a cenas aditivas: as capturas mostram por vezes duas cenas na Hierarchy.
        for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
        {
            Scene scene = SceneManager.GetSceneAt(sceneIndex);
            if (!scene.IsValid() || !scene.isLoaded) continue;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!mb) continue;
                    MonoScript script = MonoScript.FromMonoBehaviour(mb);
                    if (!script) continue;
                    string path = AssetDatabase.GetAssetPath(script);
                    if (!string.IsNullOrEmpty(path)) result.Add(path);
                }
            }
        }
        return result;
    }

    private static int ScoreTop(string source)
    {
        string low = source.ToLowerInvariant();
        int score = 0;
        if (low.Contains("scooby 3d")) score += 5;
        if (low.Contains("teste de anima")) score += 5;
        if (low.Contains("somente visual")) score += 3;
        if (low.Contains("auto | parado")) score += 4;
        if (low.Contains("morder") && low.Contains("pendurar")) score += 1;
        return score;
    }

    private static int ScoreBottom(string source)
    {
        string low = source.ToLowerInvariant();
        int score = 0;
        if (low.Contains("entradas=ok")) score += 5;
        if (low.Contains("alternancias=")) score += 5;
        if (low.Contains("bloqueio teto") || low.Contains("bloqueio_teto")) score += 4;
        if (low.Contains("clip=")) score += 2;
        if (low.Contains("tampa=")) score += 2;
        if (low.Contains("sr66")) score += 2;
        if (low.Contains("bau=nao")) score += 2;
        return score;
    }

    private List<Candidate> FindCandidates()
    {
        var attached = AttachedScripts();
        var found = new List<Candidate>();
        var paths = Directory.GetFiles("Assets", "*.cs", SearchOption.AllDirectories);
        foreach (string absoluteOrRelative in paths)
        {
            string path = absoluteOrRelative.Replace('\\', '/');
            if (path.Contains("/Editor/") || path.Contains("/InGameV25/")) continue;
            string source;
            try { source = File.ReadAllText(path); }
            catch { continue; }
            if (!HasOnGUI(source) || !HasMonoBehaviourType(path, source)) continue;
            int top = ScoreTop(source);
            int bottom = ScoreBottom(source);
            if (top < 5 && bottom < 5) continue;
            string type = top >= bottom ? "top" : "bottom";
            found.Add(new Candidate { path = path, type = type, attached = attached.Contains(path) });
        }
        return found.OrderByDescending(c => c.attached).ThenBy(c => c.type).ThenBy(c => c.path).ToList();
    }

    private void Diagnose()
    {
        candidates.Clear();
        candidates.AddRange(FindCandidates());
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V25.4 (NAO ALTERA CENA NEM CODIGO)");
        sb.AppendLine("Cena ativa: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Menu V25.4: cursor protegido em LateUpdate; o funcionamento final deve ser testado em Play.");
        sb.AppendLine();
        sb.AppendLine("Possiveis scripts de IMGUI encontrados: " + candidates.Count);
        foreach (Candidate c in candidates)
            sb.AppendLine("- " + (c.type == "top" ? "SUPERIOR" : "INFERIOR") + " | " + (c.attached ? "USADO NA CENA" : "nao encontrado na cena editada") + " | " + c.path);
        if (candidates.Count == 0)
            sb.AppendLine("Nenhum script identificado automaticamente. Selecione um MonoScript especifico no campo manual.");
        sb.AppendLine();
        sb.AppendLine("Se os paineis forem exibidos por outro script, procure 'Scooby 3D | Teste de animacoes' e 'alternancias=' nos arquivos .cs do projeto e selecione-o manualmente.");
        sb.AppendLine("A aplicacao automatica altera APENAS scripts encontrados na cena aberta. Para scripts criados em runtime, selecione o MonoScript manualmente.");
        sb.AppendLine("Backups do codigo-fonte serao gravados em Library/SausageRun3D_V254_Backups.");
        report = sb.ToString();
    }

    private void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Pare o Play Mode antes de modificar scripts.";
            return;
        }
        if (candidates.Count == 0) Diagnose();

        var selected = new List<Candidate>();
        // Conservador: alterar automaticamente apenas scripts realmente presentes
        // na cena aberta; scripts antigos em pastas de backup ficam intactos.
        foreach (Candidate c in candidates)
            if (c.attached && ((c.type == "top" && fixTop) || (c.type == "bottom" && fixBottom))) selected.Add(c);
        if (fixTop && manualTop)
            AddUnique(selected, AssetDatabase.GetAssetPath(manualTop), "top");
        if (fixBottom && manualBottom)
            AddUnique(selected, AssetDatabase.GetAssetPath(manualBottom), "bottom");

        if (selected.Count == 0)
        {
            report = "Nenhum script de depuracao com OnGUI foi identificado. Nao alterei nada. Selecione os scripts manualmente.";
            return;
        }

        StringBuilder choices = new StringBuilder("Os seguintes scripts terao APENAS seu metodo OnGUI protegido por uma condicao. Nao sera desativado o componente nem o gameplay:\n\n");
        foreach (Candidate c in selected) choices.AppendLine("- " + c.type + " | " + c.path);
        choices.AppendLine("\nUma copia original sera salva fora de Assets, em Library/SausageRun3D_V254_Backups. Continuar?");
        if (!EditorUtility.DisplayDialog("V25.4 - Confirmar ocultacao de debug", choices.ToString(), "Aplicar com backup", "Cancelar")) return;

        Directory.CreateDirectory(BackupFolder);
        List<string> updated = new List<string>();
        List<string> skipped = new List<string>();
        foreach (Candidate c in selected)
        {
            string path = c.path;
            if (string.IsNullOrEmpty(path) || !path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            {
                skipped.Add(path + " | arquivo nao encontrado");
                continue;
            }
            string original = File.ReadAllText(path);
            if (original.Contains("SRDebugUIVisibilityV254.Hide"))
            {
                skipped.Add(path + " | ja corrigido");
                continue;
            }
            Match method = Regex.Match(original, @"\bvoid\s+OnGUI\s*\(\s*\)\s*\{");
            if (!method.Success)
            {
                skipped.Add(path + " | nao ha metodo OnGUI direto");
                continue;
            }

            string backupName = AssetDatabase.AssetPathToGUID(path) + ".txt";
            string backup = Path.Combine(BackupFolder, backupName);
            if (!File.Exists(backup))
                File.Copy(path, backup);
            RegisterBackup(path, backupName);
            string flag = c.type == "top" ? "HideAnimationTest" : "HideBottomDiagnostics";
            string guard = "\n        if (global::SausageRun3D.InGameV25.SRDebugUIVisibilityV254." + flag + ") return; // V25.4: ocultar somente o HUD de teste\n";
            string patched = original.Insert(method.Index + method.Length, guard);
            File.WriteAllText(path, patched, new UTF8Encoding(false));
            updated.Add(path);
        }
        report = "V25.4 - RESULTADO\nScripts corrigidos: " + updated.Count + "\n" +
                 string.Join("\n", updated.ToArray()) + "\n\nIgnorados: " + skipped.Count + "\n" +
                 string.Join("\n", skipped.ToArray()) + "\n\n" +
                 "NENHUM SCRIPT DE GAMEPLAY FOI DESATIVADO. Teste no Play. Use o botao 4 para restaurar os scripts originais.";
        if (updated.Count > 0)
        {
            AssetDatabase.Refresh();
            Debug.Log("[Sausage Run V25.4] " + updated.Count + " scripts com OnGUI ocultados. Backups em Library/SausageRun3D_V254_Backups.");
        }
    }

    private static void AddUnique(List<Candidate> list, string path, string type)
    {
        if (string.IsNullOrEmpty(path)) return;
        if (list.Any(c => c.path == path)) return;
        list.Add(new Candidate { path = path, type = type, attached = false });
    }

    private static void RegisterBackup(string path, string backupName)
    {
        List<string> lines = File.Exists(ManifestPath) ? File.ReadAllLines(ManifestPath).ToList() : new List<string>();
        string row = path + "|" + backupName;
        if (!lines.Any(l => l.StartsWith(path + "|", StringComparison.OrdinalIgnoreCase)))
        {
            lines.Add(row);
            File.WriteAllLines(ManifestPath, lines.ToArray());
        }
    }

    private void Verify()
    {
        List<Candidate> found = FindCandidates();
        StringBuilder sb = new StringBuilder("VALIDACAO DE SCRIPTS V25.4\n");
        int patchedCount = 0;
        foreach (Candidate c in found)
        {
            string src = File.ReadAllText(c.path);
            bool patched = src.Contains("SRDebugUIVisibilityV254.Hide");
            if (patched) patchedCount++;
            sb.AppendLine((patched ? "OK: " : "SEM GUARDA: ") + c.path);
        }
        sb.AppendLine("\nTotal de OnGUI protegidos: " + patchedCount);
        sb.AppendLine("A validacao final do cursor/cliques exige Play Mode na Unity.");
        report = sb.ToString();
    }

    private void Restore()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            report = "Pare o Play Mode antes de restaurar codigo.";
            return;
        }
        if (!File.Exists(ManifestPath))
        {
            report = "Nenhum backup de scripts da V25.4 encontrado.";
            return;
        }
        if (!EditorUtility.DisplayDialog("Restaurar V25.4", "Restaurar arquivos .cs originais a partir dos backups em Library?", "Restaurar", "Cancelar")) return;
        int restored = 0;
        foreach (string line in File.ReadAllLines(ManifestPath))
        {
            string[] fields = line.Split('|');
            if (fields.Length != 2) continue;
            string backup = Path.Combine(BackupFolder, fields[1]);
            if (!File.Exists(backup) || !File.Exists(fields[0])) continue;
            File.Copy(backup, fields[0], true);
            restored++;
        }
        report = "Scripts restaurados: " + restored + ". O codigo do menu V25.4 permanece instalado.";
        AssetDatabase.Refresh();
    }
}
#endif
