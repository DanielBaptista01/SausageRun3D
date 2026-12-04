#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.GrabSideV275;
using SausageRun3D.GrabSideV276;

public sealed class SRGrabTopBarrierInstallerV276 : EditorWindow
{
    private Transform scooby;
    private Transform manualFurniture;
    private bool includePromptTargets = true;
    private bool includeMordivelTargets = true;
    private bool includePreviousMarkers = true;
    private Vector2 scroll;
    private string report = "Abra a cena jogavel e execute o diagnostico. V27.6 bloqueia o deslocamento real do movel enquanto Scooby estiver apoiado sobre ele.";
    private const string BackupFolder = "Assets/_SausageRun3D/InGameV27/GrabSideV276/SceneBackups";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/27.6 - Impedir arrastar moveis sob Scooby")]
    private static void Open() { GetWindow<SRGrabTopBarrierInstallerV276>("Agarrar V27.6"); }

    private void OnGUI()
    {
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | BLOQUEIO FISICO V27.6", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Impossibilita deslocar moveis arrastaveis enquanto Scooby estiver SOBRE eles, inclusive quando o script antigo tenta mover o transform diretamente. Nao desliga o componente de agarrar, camera, IA ou controles.", MessageType.Info);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby (raiz)", scooby, typeof(Transform), true);
        includePreviousMarkers = EditorGUILayout.ToggleLeft("Proteger os moveis marcados na V27.5", includePreviousMarkers);
        includeMordivelTargets = EditorGUILayout.ToggleLeft("Localizar automaticamente objetos ObjetoMordivel", includeMordivelTargets);
        includePromptTargets = EditorGUILayout.ToggleLeft("Localizar objetos com prompt Agarrar / Arrastar", includePromptTargets);
        manualFurniture = (Transform)EditorGUILayout.ObjectField("Movel especifico (opcional)", manualFurniture, typeof(Transform), true);
        EditorGUILayout.Space(7);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA E ALVOS", GUILayout.Height(32))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR TRAVA FISICA V27.6", GUILayout.Height(34))) Install();
        if (GUILayout.Button("3 - VALIDAR APOIO E TRAVA EM PLAY", GUILayout.Height(32))) ValidatePlay();
        if (GUILayout.Button("4 - REVERTER SOMENTE V27.6", GUILayout.Height(30))) Revert();
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static List<T> SceneComponents<T>(Scene scene) where T : Component
    {
        List<T> items = new List<T>();
        if (!scene.IsValid() || !scene.isLoaded) return items;
        foreach (GameObject root in scene.GetRootGameObjects())
            items.AddRange(root.GetComponentsInChildren<T>(true));
        return items;
    }

    private static Transform FindScooby(Scene scene)
    {
        foreach (Transform t in SceneComponents<Transform>(scene))
            if (t && t.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private bool ValidScene(out Scene scene)
    {
        scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        { report = "Abra uma cena valida antes de continuar."; return false; }
        if (!scooby) scooby = FindScooby(scene);
        return true;
    }

    private HashSet<Transform> Candidates(Scene scene, out int skipped)
    {
        HashSet<Transform> targets = new HashSet<Transform>();
        skipped = 0;
        if (includePreviousMarkers)
        {
            foreach (SRDraggableSurfaceV275 m in SceneComponents<SRDraggableSurfaceV275>(scene))
                if (m && IsSafeTarget(m.transform)) targets.Add(m.transform);
                else skipped++;
        }
        if (includeMordivelTargets)
        {
            foreach (MonoBehaviour c in SceneComponents<MonoBehaviour>(scene))
            {
                if (!c || c.GetType().Name != "ObjetoMordivel") continue;
                Transform target = c.transform;
                if (IsSafeTarget(target)) targets.Add(target);
                else skipped++;
            }
        }
        if (includePromptTargets)
        {
            foreach (MonoBehaviour c in SceneComponents<MonoBehaviour>(scene))
            {
                if (!c || c.GetType().Name != "SRHUDPromptSourceV27") continue;
                string action = ReadActionLabel(c);
                if (!IsGrabAction(action)) continue;
                Transform target = FindMovableRoot(c.transform);
                if (IsSafeTarget(target)) targets.Add(target);
                else skipped++;
            }
        }
        if (manualFurniture)
        {
            Transform selectedRoot = FindMovableRoot(manualFurniture);
            if (IsSafeTarget(selectedRoot)) targets.Add(selectedRoot);
            else skipped++;
        }
        return targets;
    }

    private static bool IsGrabAction(string action)
    {
        string s = (action ?? "").ToLowerInvariant();
        return s.Contains("agarrar") || s.Contains("arrastar") || s.Contains("puxar movel") || s.Contains("puxar móvel");
    }

    private static string ReadActionLabel(MonoBehaviour c)
    {
        var field = c.GetType().GetField("actionLabel");
        if (field == null || field.FieldType != typeof(string)) return "";
        try { return field.GetValue(c) as string ?? ""; } catch { return ""; }
    }

    private static Transform FindMovableRoot(Transform start)
    {
        if (!start) return null;
        for (Transform t = start; t; t = t.parent)
        {
            if (t.GetComponent<SRDraggableSurfaceV275>()) return t;
            foreach (MonoBehaviour c in t.GetComponents<MonoBehaviour>())
                if (c && c.GetType().Name == "ObjetoMordivel") return t;
        }
        Rigidbody rb = start.GetComponentInParent<Rigidbody>();
        if (rb) return rb.transform;
        return start;
    }

    private bool IsSafeTarget(Transform t)
    {
        if (!t || (scooby && (t == scooby || t.IsChildOf(scooby) || scooby.IsChildOf(t))))
            return false;
        Collider[] colliders = t.GetComponentsInChildren<Collider>(true);
        if (colliders.Length == 0 || colliders.Length > 80) return false;
        Bounds combined = new Bounds();
        bool any = false;
        foreach (Collider c in colliders)
        {
            if (!c || c.isTrigger || !c.enabled) continue;
            if (!any) { combined = c.bounds; any = true; }
            else combined.Encapsulate(c.bounds);
        }
        // Evita marcar a casa inteira por engano. Alvos grandes podem ser
        // investigados no Inspector, mas nao sao modificados automaticamente.
        return any && combined.size.x <= 7f && combined.size.y <= 6f && combined.size.z <= 7f;
    }

    private void Diagnose()
    {
        Scene scene;
        if (!ValidScene(out scene)) return;
        int skipped;
        var targets = Candidates(scene, out skipped);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V27.6 (SEM ALTERAR CENA)");
        sb.AppendLine("Cena: " + scene.name);
        sb.AppendLine("Scooby: " + (scooby ? PathOf(scooby) : "NAO ENCONTRADO"));
        sb.AppendLine("Moveis elegiveis: " + targets.Count);
        sb.AppendLine("Alvos ignorados (sem colisor ou grande demais): " + skipped);
        int protectedCount = 0;
        foreach (Transform t in targets)
        {
            var barrier = t.GetComponent<SRGrabTopBarrierV276>();
            if (barrier) protectedCount++;
            sb.AppendLine(" - " + PathOf(t) + " | V27.6: " + (barrier ? "INSTALADA" : "PENDENTE"));
        }
        sb.AppendLine("Protegidos: " + protectedCount + "/" + targets.Count);
        sb.AppendLine("\nOBS: o angulo da CAMERA nao indica apoio; usamos os pes e os colisores do Scooby.");
        sb.AppendLine("Se o movel das capturas nao aparece, selecione-o na Hierarchy e arraste-o ao campo 'Movel especifico'.");
        report = sb.ToString();
        Repaint();
    }

    private static string PathOf(Transform t)
    {
        if (!t) return "nenhum";
        string s = t.name;
        while (t.parent) { t = t.parent; s = t.name + "/" + s; }
        return s;
    }

    private static string BackupScene(Scene scene)
    {
        Directory.CreateDirectory(BackupFolder);
        string dest = BackupFolder + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                      "_ANTES_V276_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
        File.Copy(scene.path, dest, false);
        return dest;
    }

    private void Install()
    {
        Scene scene;
        if (!ValidScene(out scene)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode para instalar."; return; }
        if (!scooby) { report = "Selecione a raiz do Scooby para proteger os moveis corretos."; return; }
        if (string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Salve a cena jogavel primeiro. Nao alterei nada."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        int ignored;
        var targets = Candidates(scene, out ignored);
        if (targets.Count == 0)
        {
            report = "Nenhum movel elegivel. Use o campo 'Movel especifico' com o objeto exato da Hierarchy, nao com a cena toda.";
            return;
        }
        string backup;
        try { backup = BackupScene(scene); }
        catch (Exception ex) { report = "Backup falhou; instalacao cancelada: " + ex.Message; return; }

        int installed = 0, updated = 0;
        foreach (Transform t in targets)
        {
            if (!t) continue;
            SRDraggableSurfaceV275 m = t.GetComponent<SRDraggableSurfaceV275>();
            if (!m) m = Undo.AddComponent<SRDraggableSurfaceV275>(t.gameObject);
            m.RefreshColliders();
            SRGrabTopBarrierV276 barrier = t.GetComponent<SRGrabTopBarrierV276>();
            if (!barrier) { barrier = Undo.AddComponent<SRGrabTopBarrierV276>(t.gameObject); installed++; }
            else { Undo.RecordObject(barrier, "Atualizar V27.6"); updated++; }
            barrier.surface = m;
            barrier.scooby = scooby;
            barrier.preventMovementWhileSupported = true;
            EditorUtility.SetDirty(barrier);
            SRGrabTopBarrierLateV276 late = t.GetComponent<SRGrabTopBarrierLateV276>();
            if (!late) late = Undo.AddComponent<SRGrabTopBarrierLateV276>(t.gameObject);
            late.barrier = barrier;
            EditorUtility.SetDirty(late);
            EditorUtility.SetDirty(m);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.Refresh();
        report = "TRAVA FISICA V27.6 INSTALADA\n" +
                 "Cena: " + scene.name + "\nBackup: " + backup +
                 "\nMoveis novos protegidos: " + installed +
                 "\nMoveis ja protegidos/atualizados: " + updated +
                 "\nAlvos ignorados: " + ignored +
                 "\n\nAgora teste: 1) ao lado = pode arrastar; 2) EM CIMA = nao movimenta; 3) sair de cima = pode arrastar novamente.\n" +
                 "A etapa 3 permite verificar suporte e bloqueio reais em Play.";
    }

    private void ValidatePlay()
    {
        if (!EditorApplication.isPlaying)
        { report = "Entre em Play para diagnosticar o apoio e o bloqueio real."; return; }
        Scene scene;
        if (!ValidScene(out scene)) return;
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("VALIDACAO EM PLAY V27.6");
        sb.AppendLine("Scooby: " + (scooby ? PathOf(scooby) : "NAO ENCONTRADO"));
        Vector3 feet; float feetY, radius;
        bool hasFeet = SRGrabTopGeometryV276.TryFindFeet(scooby, out feet, out feetY, out radius);
        sb.AppendLine("Pes Scooby Y: " + (hasFeet ? feetY.ToString("F3") : "NAO DETECTADO"));
        int cnt = 0, onTop = 0, locked = 0;
        foreach (SRGrabTopBarrierV276 b in SceneComponents<SRGrabTopBarrierV276>(scene))
        {
            if (!b || !b.isActiveAndEnabled || !b.surface) continue;
            cnt++;
            bool standing = scooby && SRGrabTopGeometryV276.IsStandingOn(scooby, b.surface);
            if (standing) onTop++;
            if (b.IsPhysicallyLocked) locked++;
            if (standing || b.IsPhysicallyLocked || cnt <= 3)
                sb.AppendLine(" - " + b.name + ": topo=" + (standing ? "SIM" : "nao") +
                    ", trava=" + (b.IsPhysicallyLocked ? "ATIVA" : "inativa") +
                    ", movimentos bloqueados=" + b.BlockedMovementFrames +
                    ", Y topo colisor=" + SRGrabTopGeometryV276.GetHighestColliderTop(b.surface).ToString("F3"));
        }
        sb.AppendLine("Moveis protegidos: " + cnt);
        sb.AppendLine("Scooby sobre: " + onTop + " | Moveis travados: " + locked);
        sb.AppendLine("\nSe voce estiver visualmente em cima de um movel e topo=0, o componente foi instalado no objeto ERRADO ou os colliders nao representam o topo. Selecione o objeto exato em 'Movel especifico' e reinstale.");
        report = sb.ToString();
    }

    private void Revert()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play Mode antes de reverter."; return; }
        Scene scene;
        if (!ValidScene(out scene)) return;
        if (string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Salve a cena antes de reverter."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup;
        try { backup = BackupScene(scene); }
        catch (Exception ex) { report = "Backup falhou; nada foi removido: " + ex.Message; return; }

        int removed = 0;
        foreach (SRGrabTopBarrierLateV276 c in SceneComponents<SRGrabTopBarrierLateV276>(scene))
            if (c) { Undo.DestroyObjectImmediate(c); removed++; }
        foreach (SRGrabTopBarrierV276 c in SceneComponents<SRGrabTopBarrierV276>(scene))
            if (c) { Undo.DestroyObjectImmediate(c); removed++; }
        // Mantem marcadores V27.5 anteriores: podem ser usados por outros sistemas.
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "V27.6 REVERTIDA: " + removed + " componentes removidos. Backup: " + backup +
                 "\nMarcadores antigos V27.5 e scripts originais foram preservados.";
    }
}
#endif
