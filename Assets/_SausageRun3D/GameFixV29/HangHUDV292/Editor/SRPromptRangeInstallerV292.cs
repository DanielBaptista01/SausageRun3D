#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.GameFixV29;
using SausageRun3D.InGameV27;
using SausageRun3D.GrabElevationV277;
using SausageRun3D.GrabSideV275;
using SausageRun3D.VisualOnlyV273;

public sealed class SRPromptRangeInstallerV292 : EditorWindow
{
    private const string BackupDirectory = "Assets/_SausageRun3D/GameFixV29/HangHUDV292/SceneBackups";
    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private SRHangHintV291 hangView;
    private MonoBehaviour hangController;
    private MonoBehaviour v29Feedback;
    private MonoBehaviour grabController;
    private SRHUDV27 hud;
    private Transform scooby;
    private string hangAvailabilityMember = "";
    private string hangRangeMember = "";
    private string grabAvailabilityMember = "";
    private string grabRangeMember = "";
    private float grabVisualRange = 1.25f;
    private float hangGeometryRange = 1.1f;
    private bool allowGeometryFallback = false;
    private bool requireExactGrabState = false;
    private Vector2 scroll;
    private string report = "Selecione a cena JOGAVEL e execute 1 - DIAGNOSTICAR.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/29.2 - Ranges reais + controles na horizontal")]
    public static void Open() { GetWindow<SRPromptRangeInstallerV292>("HUD Ranges V29.2"); }

    private void OnGUI()
    {
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | RANGES + PENDURAR V29.2", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Apenas visual: os prompts devem refletir a disponibilidade real. Sem estado do gameplay, 'Pendurar' fica oculto por seguranca. A/D, W e S aparecem lado a lado.", MessageType.Info);
        hangView = (SRHangHintV291)EditorGUILayout.ObjectField("HUD pendurar (opcional)", hangView, typeof(SRHangHintV291), true);
        hangController = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyPendurar", hangController, typeof(MonoBehaviour), true);
        v29Feedback = (MonoBehaviour)EditorGUILayout.ObjectField("Gameplay V29", v29Feedback, typeof(MonoBehaviour), true);
        hud = (SRHUDV27)EditorGUILayout.ObjectField("HUD V27", hud, typeof(SRHUDV27), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("Pendurar - disponibilidade real", EditorStyles.boldLabel);
        hangAvailabilityMember = EditorGUILayout.TextField("Bool pode pendurar", hangAvailabilityMember);
        hangRangeMember = EditorGUILayout.TextField("Campo alcance real (opcional)", hangRangeMember);
        hangGeometryRange = EditorGUILayout.Slider("Alcance 3D estimado (m)", hangGeometryRange, .25f, 3f);
        allowGeometryFallback = EditorGUILayout.ToggleLeft("Permitir fallback de distancia por marcador (NAO e evento exato)", allowGeometryFallback);
        EditorGUILayout.HelpBox("Recomendado: use o bool ou callback do ScoobyPendurar. Se nao existir, mantenha o fallback desativado ate conectar a condicao real. Nunca aumente o raio apenas para fazer o aviso aparecer.", MessageType.Warning);
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Agarrar - distancia fisica 3D", EditorStyles.boldLabel);
        grabVisualRange = EditorGUILayout.Slider("Raio maximo do aviso (m)", grabVisualRange, .25f, 3f);
        grabController = (MonoBehaviour)EditorGUILayout.ObjectField("Handler REAL de agarrar (opcional)", grabController, typeof(MonoBehaviour), true);
        grabAvailabilityMember = EditorGUILayout.TextField("Bool pode agarrar (opcional)", grabAvailabilityMember);
        grabRangeMember = EditorGUILayout.TextField("Campo alcance real (opcional)", grabRangeMember);
        requireExactGrabState = EditorGUILayout.ToggleLeft("Exigir bool do handler para TODOS os avisos G - Agarrar", requireExactGrabState);
        EditorGUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR RANGES E FONTES", GUILayout.Height(33))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + APLICAR AJUSTES VISUAIS V29.2", GUILayout.Height(37))) Install();
        if (GUILayout.Button("3 - VALIDAR V29.2", GUILayout.Height(33))) Validate();
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (var root in scene.GetRootGameObjects())
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                if (child) yield return child.gameObject;
    }

    private static MonoBehaviour FindType(string name)
    {
        foreach (var go in SceneObjects())
            foreach (var c in go.GetComponents<MonoBehaviour>())
                if (c && c.GetType().Name == name) return c;
        return null;
    }

    private static T FindComponent<T>() where T : Component
    {
        foreach (var go in SceneObjects())
        {
            T component = go.GetComponent<T>();
            if (component) return component;
        }
        return null;
    }

    private static List<SRHUDPromptSourceV27> FindGrabSources()
    {
        var result = new List<SRHUDPromptSourceV27>();
        foreach (var go in SceneObjects())
            foreach (var p in go.GetComponents<SRHUDPromptSourceV27>())
            {
                if (!p) continue;
                string label = (p.actionLabel ?? "").ToLowerInvariant();
                if (label.Contains("agarrar") || label.Contains("arrastar") || label.Contains("puxar móvel") || label.Contains("puxar movel"))
                    result.Add(p);
            }
        return result;
    }

    private static List<Transform> FindLedges()
    {
        var result = new List<Transform>();
        foreach (var go in SceneObjects())
        {
            foreach (var b in go.GetComponents<MonoBehaviour>())
            {
                if (b && b.GetType().Name == "BordaPenduravel")
                { result.Add(go.transform); break; }
            }
        }
        return result;
    }

    private static string DescribeMembers(MonoBehaviour script, bool boolOnly)
    {
        if (!script) return "nenhum componente selecionado";
        var sb = new StringBuilder();
        foreach (FieldInfo field in script.GetType().GetFields(Flags))
        {
            if (boolOnly ? field.FieldType == typeof(bool) : IsNumeric(field.FieldType))
                sb.AppendLine(" - " + field.Name + " (campo)");
        }
        foreach (PropertyInfo prop in script.GetType().GetProperties(Flags))
        {
            if (!prop.CanRead || prop.GetIndexParameters().Length != 0) continue;
            if (boolOnly ? prop.PropertyType == typeof(bool) : IsNumeric(prop.PropertyType))
                sb.AppendLine(" - " + prop.Name + " (propriedade)");
        }
        return sb.Length == 0 ? "nenhum" : sb.ToString();
    }

    private static bool IsNumeric(Type type)
    {
        return type == typeof(float) || type == typeof(int) || type == typeof(double);
    }

    private static string GetName(UnityEngine.Object target) { return target ? target.name : "NAO ENCONTRADO"; }

    private void Resolve()
    {
        if (!hangView) hangView = FindComponent<SRHangHintV291>();
        if (!hangController) hangController = FindType("ScoobyPendurar");
        if (!v29Feedback) v29Feedback = FindType("SRGameplayFeedbackV29");
        if (!hud) hud = FindComponent<SRHUDV27>();
        if (!scooby)
            foreach (var go in SceneObjects())
                if (go.name == "Scooby") { scooby = go.transform; break; }
    }

    private void Diagnose()
    {
        Resolve();
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V29.2 - SEM ALTERAR A CENA");
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Scooby: " + GetName(scooby));
        sb.AppendLine("ScoobyPendurar: " + GetName(hangController));
        sb.AppendLine("Gameplay V29: " + GetName(v29Feedback));
        sb.AppendLine("HUD V27: " + GetName(hud));
        sb.AppendLine("HUD pendurar: " + GetName(hangView));
        sb.AppendLine("BordaPenduravel: " + FindLedges().Count);
        sb.AppendLine("Avisos G - Agarrar: " + FindGrabSources().Count);
        sb.AppendLine("Relays Canvas OnGUI: " + FindComponentsInScene<SRCanvasGuiBridgeV273>().Count);
        sb.AppendLine("\nBOOLS no ScoobyPendurar (busque 'podePendurar', 'canHang' etc):");
        sb.AppendLine(DescribeMembers(hangController, true));
        sb.AppendLine("CAMPOS NUMERICOS no ScoobyPendurar (alcance):");
        sb.AppendLine(DescribeMembers(hangController, false));
        sb.AppendLine("\nHandler G selecionado: " + GetName(grabController));
        if (grabController)
        {
            sb.AppendLine("BOOLS de agarrar:\n" + DescribeMembers(grabController, true));
            sb.AppendLine("Alcances do handler:\n" + DescribeMembers(grabController, false));
        }
        sb.AppendLine("\nA V29 pode mostrar Q por marcadores; a V29.2 retira somente esse aviso antigo e passa a exigir a condicao propria.");
        sb.AppendLine("Nao e possivel deduzir o range EXATO de callbacks privados sem acessar ScoobyPendurar/handler G. Se nao houver bool, conecte ReportHangAvailability(true/false) no momento permitido.");
        report = sb.ToString();
        Repaint();
    }

    private static List<T> FindComponentsInScene<T>() where T : Component
    {
        var result = new List<T>();
        foreach (var go in SceneObjects())
            result.AddRange(go.GetComponents<T>());
        return result;
    }

    private bool CanEdit(out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de modificar a cena."; return false; }
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Abra e SALVE a cena jogavel antes de instalar."; return false; }
        Resolve();
        if (!hangController || !v29Feedback || !hud || !scooby)
        { report = "Instalacao cancelada: Scooby + ScoobyPendurar + V29 + HUD V27 devem existir nesta cena."; return false; }
        return true;
    }

    private static string Backup(Scene scene)
    {
        Directory.CreateDirectory(BackupDirectory);
        string baseName = Path.GetFileNameWithoutExtension(scene.path) + "_ANTES_V292_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path = BackupDirectory + "/" + baseName + ".unity";
        int counter = 1;
        while (File.Exists(path)) path = BackupDirectory + "/" + baseName + "_" + (counter++) + ".unity";
        File.Copy(scene.path, path);
        AssetDatabase.ImportAsset(path);
        return path;
    }

    private void Install()
    {
        Scene scene;
        if (!CanEdit(out scene)) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = Backup(scene);
        if (!hangView)
        {
            GameObject go = new GameObject("SR_HangHelp_V29_1");
            Undo.RegisterCreatedObjectUndo(go, "Criar HUD pendurar V29.2");
            SceneManager.MoveGameObjectToScene(go, scene);
            hangView = Undo.AddComponent<SRHangHintV291>(go);
        }
        Undo.RecordObject(hangView, "Range exato HUD pendurar V29.2");
        hangView.gameplayFeedbackV29 = v29Feedback;
        hangView.hangController = hangController;
        hangView.hudV27 = hud;
        if (!hangView.scoobyAnimator) hangView.scoobyAnimator = scooby.GetComponentInChildren<Animator>(true);
        hangView.canHangMember = (hangAvailabilityMember ?? "").Trim();
        hangView.realHangRangeMember = (hangRangeMember ?? "").Trim();
        hangView.requireActualCanHang = true;
        hangView.allowGeometryFallback = allowGeometryFallback;
        hangView.geometryRange = hangGeometryRange;
        hangView.ledgeMarkers = FindLedges();
        EditorUtility.SetDirty(hangView);

        int updated = 0;
        int withoutSurface = 0;
        foreach (var prompt in FindGrabSources())
        {
            Undo.RecordObject(prompt, "Limitar range agarrar V29.2");
            prompt.range = Mathf.Min(prompt.range, grabVisualRange); // nunca amplia o alcance existente
            if (grabController) prompt.grabLogic = grabController;
            if (!string.IsNullOrEmpty(grabAvailabilityMember)) prompt.grabEligibilityMember = grabAvailabilityMember.Trim();
            if (!string.IsNullOrEmpty(grabRangeMember)) prompt.grabRangeMember = grabRangeMember.Trim();
            if (requireExactGrabState) prompt.requireExactGrabEligibility = true;
            if (!prompt.grabTarget)
            {
                var localTarget = prompt.GetComponentInParent<SRDraggableSurfaceV275>();
                if (localTarget) prompt.grabTarget = localTarget;
            }
            if (!prompt.grabTarget) withoutSurface++;
            EditorUtility.SetDirty(prompt);
            updated++;
        }
        int bridges = 0;
        foreach (var relay in FindComponentsInScene<SRCanvasGuiBridgeV273>())
        {
            Undo.RecordObject(relay, "Alcance de aviso OnGUI migrado V29.2");
            relay.grabPromptRange = grabVisualRange;
            EditorUtility.SetDirty(relay);
            bridges++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        string line = "";
        if (string.IsNullOrEmpty(hangAvailabilityMember) && !allowGeometryFallback)
            line = "\nATENCAO: sem bool exato reconhecido em runtime, Q fica oculto; vincule o campo/callback real.";
        report = "V29.2 CONFIGURADA NA CENA: " + scene.name +
                 "\nBackup: " + backup +
                 "\nAvisos G - Agarrar atualizados: " + updated +
                 "\nSem alvo de movel direto: " + withoutSurface +
                 "\nRelays OnGUI tratados: " + bridges +
                 "\nTeclas enquanto pendurado: A/D | W | S (lado a lado)." + line +
                 "\nNenhum comando de entrada ou Rigidbody foi alterado.";
    }

    private void Validate()
    {
        Resolve();
        var sb = new StringBuilder();
        sb.AppendLine("VALIDACAO HUD V29.2 - " + SceneManager.GetActiveScene().name);
        sb.AppendLine("HUD pendurar: " + GetName(hangView));
        if (hangView)
        {
            sb.AppendLine("Estado real do pendurar: " + (string.IsNullOrEmpty(hangView.canHangMember) ? "autodeteccao de bool" : hangView.canHangMember));
            sb.AppendLine("Fallback por proximidade: " + hangView.allowGeometryFallback);
            if (EditorApplication.isPlaying)
            {
                sb.AppendLine("Scooby pendurado: " + hangView.isHanging);
                sb.AppendLine("Aviso Espaco+Q visivel: " + hangView.promptVisible);
                sb.AppendLine("Fonte disponibilidade: " + hangView.eligibilitySource);
                sb.AppendLine("Fonte estado pendurado: " + hangView.detectionSource);
                sb.AppendLine("Distancia menor aos marcadores: " + hangView.closestLedgeDistance.ToString("F2") + "m");
            }
        }
        sb.AppendLine("Componentes de aviso G: " + FindGrabSources().Count);
        foreach (var source in FindGrabSources())
        {
            sb.AppendLine(" - " + source.name + " | max " + source.range.ToString("F2") +
                          "m | movel: " + GetName(source.grabTarget) +
                          " | handler: " + GetName(source.grabLogic));
        }
        sb.AppendLine("Quando disponivel: [ESPACO + Q] Pendurar. Enquanto pendurado: [A/D] Mover | [W] Subir | [S] Descer.");
        sb.AppendLine("O teste definitivo exige pressionar as teclas no Play e confirmar o range contra a logica ORIGINAL.");
        report = sb.ToString();
    }
}
#endif
