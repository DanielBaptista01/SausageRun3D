using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SausageRun3D.InGameV25;

public class SRGameplayCasaUpdaterV25 : EditorWindow
{
    private Transform doghouseRoot;
    private Transform scoobyRoot;
    private bool removeBottomDebug = true;
    private bool removeTopLeftDebug = true;
    private string report = "Clique em DIAGNOSTICAR para localizar a casinha, o texto SCOOBY e os overlays de debug.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/25 - Casinha + UI limpa + opcoes ingame")]
    public static void OpenWindow()
    {
        GetWindow<SRGameplayCasaUpdaterV25>("Gameplay V25");
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | GAMEPLAY V25", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Remove o texto grande 'SCOOBY', limpa overlays de debug, enriquece a casinha inicial, cria paginas internas com objetivo/controles, adiciona quadro do Scooby, potes de agua/racao interativos e instala um menu de opcoes dentro do jogo (ESC).", MessageType.Info);

        doghouseRoot = (Transform)EditorGUILayout.ObjectField("Raiz da casinha", doghouseRoot, typeof(Transform), true);
        scoobyRoot = (Transform)EditorGUILayout.ObjectField("Scooby (opcional)", scoobyRoot, typeof(Transform), true);
        removeTopLeftDebug = EditorGUILayout.ToggleLeft("Remover painel superior esquerdo (movimentos/teste)", removeTopLeftDebug);
        removeBottomDebug = EditorGUILayout.ToggleLeft("Remover caixa de debug inferior esquerda", removeBottomDebug);

        EditorGUILayout.Space(8);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + APLICAR V25", GUILayout.Height(34))) Apply();
        if (GUILayout.Button("3 - VALIDAR INSTALACAO", GUILayout.Height(34))) Validate();
        if (GUILayout.Button("4 - REVERTER SOMENTE OBJETOS V25", GUILayout.Height(34))) Revert();

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
    }

    private void Diagnose()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded)
        {
            report = "Nenhuma cena valida carregada.";
            return;
        }

        if (!doghouseRoot)
            doghouseRoot = FindDoghouse();
        if (!scoobyRoot)
            scoobyRoot = FindByNameContains("Scooby");

        List<GameObject> scoobyLabels = FindTextObjects("SCOOBY");
        List<GameObject> topLeft = FindDebugOverlayCandidates();
        List<GameObject> bottom = FindBottomDebugCandidates();
        bool hasOptions = FindByNameContains("SR_InGameOptions_V25") != null;
        bool hasPages = FindByNameContains("PaginaObjetivo_V25") != null && FindByNameContains("PaginaControles_V25") != null;
        bool hasBowls = FindByNameContains("SR_DogBowlStation_V25") != null;

        report = "DIAGNOSTICO V25 (SEM ALTERAR CENA)\n" +
                 "Cena: " + scene.name + "\n" +
                 "Casinha: " + (doghouseRoot ? FullPath(doghouseRoot) : "NAO ENCONTRADA") + "\n" +
                 "Scooby: " + (scoobyRoot ? FullPath(scoobyRoot) : "NAO ENCONTRADO") + "\n" +
                 "Texto(s) SCOOBY: " + scoobyLabels.Count + "\n" +
                 "Painel superior esquerdo (candidatos): " + topLeft.Count + "\n" +
                 "Debug inferior esquerdo (candidatos): " + bottom.Count + "\n" +
                 "Paginas internas ja instaladas: " + (hasPages ? "SIM" : "NAO") + "\n" +
                 "Potes interativos ja instalados: " + (hasBowls ? "SIM" : "NAO") + "\n" +
                 "Menu de opcoes V25 ja instalado: " + (hasOptions ? "SIM" : "NAO") + "\n\n" +
                 "IMPORTANTE: para este instalador, a raiz ideal e o objeto da propria casinha (ex.: 38_CasinhaScooby_Corredor).";
        Repaint();
    }

    private void Apply()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid())
        {
            report = "Falha: cena invalida.";
            return;
        }

        if (!doghouseRoot)
            doghouseRoot = FindDoghouse();
        if (!doghouseRoot)
        {
            report = "Falha: nao encontrei a casinha. Selecione a raiz da casinha manualmente e tente novamente.";
            return;
        }

        if (!scoobyRoot)
            scoobyRoot = FindByNameContains("Scooby");

        BackupScene(scene);
        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();

        try
        {
            RemoveExistingV25Roots();

            int removedLabels = RemoveScoobyLabels();
            int disabledTop = removeTopLeftDebug ? DisableObjects(FindDebugOverlayCandidates()) : 0;
            int disabledBottom = removeBottomDebug ? DisableObjects(FindBottomDebugCandidates()) : 0;

            DecorateDoghouse(doghouseRoot, scoobyRoot);
            InstallOptionsMenu(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            report = "V25 APLICADO COM SUCESSO\n" +
                     "Cena: " + scene.name + "\n" +
                     "Backup: criado em Assets/_SausageRun3D/InGameV25/SceneBackups\n" +
                     "Texto(s) SCOOBY removidos/desativados: " + removedLabels + "\n" +
                     "Overlays superiores desativados: " + disabledTop + "\n" +
                     "Overlays inferiores desativados: " + disabledBottom + "\n" +
                     "Casinha enriquecida: paginas nas paredes internas 1 e 3, quadro tricolor na parede 2, pequenos objetos e potes interativos.\n" +
                     "Menu de opcoes in-game instalado: abra com ESC durante o Play.";
        }
        catch (Exception ex)
        {
            report = "FALHA AO APLICAR V25:\n" + ex;
            Debug.LogException(ex);
        }
        finally
        {
            Undo.CollapseUndoOperations(undoGroup);
        }
    }

    private void Validate()
    {
        Scene scene = SceneManager.GetActiveScene();
        Transform v25Decor = FindByNameContains("SR_CasinhaDecorV25");
        Transform options = FindByNameContains("SR_InGameOptions_V25");
        bool pagesOk = FindByNameContains("PaginaObjetivo_V25") != null && FindByNameContains("PaginaControles_V25") != null;
        bool frameOk = FindByNameContains("QuadroScooby_V25") != null;
        bool bowlsOk = FindByNameContains("SR_DogBowlStation_V25") != null;
        bool debugTopActive = AnyActive(FindDebugOverlayCandidates());
        bool debugBottomActive = AnyActive(FindBottomDebugCandidates());
        int scoobyLabels = CountActive(FindTextObjects("SCOOBY"));

        report = "VALIDACAO V25\n" +
                 "Cena: " + scene.name + "\n" +
                 "Decoracao V25: " + (v25Decor ? "OK" : "FALTA") + "\n" +
                 "Paginas internas: " + (pagesOk ? "OK" : "FALTA") + "\n" +
                 "Quadro do Scooby: " + (frameOk ? "OK" : "FALTA") + "\n" +
                 "Potes interativos: " + (bowlsOk ? "OK" : "FALTA") + "\n" +
                 "Menu de opcoes ingame: " + (options ? "OK" : "FALTA") + "\n" +
                 "Texto grande SCOOBY ainda ativo: " + scoobyLabels + "\n" +
                 "Painel superior esquerdo ainda ativo: " + (debugTopActive ? "SIM" : "NAO") + "\n" +
                 "Debug inferior esquerdo ainda ativo: " + (debugBottomActive ? "SIM" : "NAO") + "\n\n" +
                 "Teste no Play: entrar na casinha, conferir pagina 1 na parede esquerda, pagina 2 na parede direita, quadro no fundo, pressionar G perto dos potes e abrir o menu com ESC.";
    }

    private void Revert()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Scene scene = SceneManager.GetActiveScene();
        int removed = 0;
        foreach (var go in FindAllSceneGameObjects())
        {
            if (!go) continue;
            if (go.name.StartsWith("SR_CasinhaDecorV25") || go.name.StartsWith("SR_InGameOptions_V25") || go.name.StartsWith("SR_DogBowlStation_V25"))
            {
                Undo.DestroyObjectImmediate(go);
                removed++;
            }
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report = "Reversao V25 concluida. Objetos V25 removidos: " + removed + ".\nObservacao: textos/overlays que foram apenas desativados permanecem desativados; reative-os manualmente se desejar.";
    }

    private Transform FindDoghouse()
    {
        Transform selected = Selection.activeTransform;
        if (selected && HasRendererInChildren(selected)) return selected;

        string[] names = { "casinha", "doghouse", "house", "casinhascooby", "casa_scooby", "casinha_scooby" };
        foreach (var go in FindAllSceneGameObjects())
        {
            string lower = go.name.ToLowerInvariant();
            for (int i = 0; i < names.Length; i++)
            {
                if (lower.Contains(names[i]))
                    return go.transform;
            }
        }
        return null;
    }

    private Transform FindByNameContains(string fragment)
    {
        string lower = fragment.ToLowerInvariant();
        foreach (var go in FindAllSceneGameObjects())
        {
            if (go.name.ToLowerInvariant().Contains(lower))
                return go.transform;
        }
        return null;
    }

    private Transform FindChildByNameContains(Transform root, params string[] fragments)
    {
        if (!root) return null;
        string self = root.name.ToLowerInvariant();
        for (int i = 0; i < fragments.Length; i++)
            if (self.Contains(fragments[i].ToLowerInvariant())) return root;
        for (int c = 0; c < root.childCount; c++)
        {
            var found = FindChildByNameContains(root.GetChild(c), fragments);
            if (found) return found;
        }
        return null;
    }

    private static IEnumerable<GameObject> FindAllSceneGameObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        var roots = scene.GetRootGameObjects();
        List<GameObject> all = new List<GameObject>(1024);
        foreach (var root in roots)
            Collect(root.transform, all);
        return all;
    }

    private static void Collect(Transform t, List<GameObject> list)
    {
        list.Add(t.gameObject);
        for (int i = 0; i < t.childCount; i++)
            Collect(t.GetChild(i), list);
    }

    private static bool HasRendererInChildren(Transform t)
    {
        return t.GetComponentInChildren<Renderer>(true) != null;
    }

    private List<GameObject> FindTextObjects(string exactText)
    {
        List<GameObject> results = new List<GameObject>();
        foreach (var go in FindAllSceneGameObjects())
        {
            string shown;
            if (TryReadAnyText(go, out shown) && string.Equals(shown.Trim(), exactText, StringComparison.OrdinalIgnoreCase))
                results.Add(go);
        }
        return results;
    }

    private List<GameObject> FindDebugOverlayCandidates()
    {
        List<GameObject> roots = new List<GameObject>();
        HashSet<GameObject> unique = new HashSet<GameObject>();
        string[] markers = { "morder", "pular", "agachar", "pendurar", "estado:", "somente visual", "andar", "teste de anima", "coracoes" };

        foreach (var go in FindAllSceneGameObjects())
        {
            string shown;
            if (!TryReadAnyText(go, out shown)) continue;
            string lower = shown.ToLowerInvariant();
            bool match = false;
            for (int i = 0; i < markers.Length; i++)
                if (lower.Contains(markers[i])) { match = true; break; }
            if (!match) continue;
            if (lower.Contains("biscoitos")) continue;
            GameObject root = FindOverlaySection(go.transform);
            if (root && unique.Add(root)) roots.Add(root);
        }
        return roots;
    }

    private List<GameObject> FindBottomDebugCandidates()
    {
        List<GameObject> roots = new List<GameObject>();
        HashSet<GameObject> unique = new HashSet<GameObject>();
        string[] markers = { "clip=", "bloqueio", "mordidas=", "alternancias", "tampa=", "seguro=", "chase", "bau=" };
        foreach (var go in FindAllSceneGameObjects())
        {
            string shown;
            if (!TryReadAnyText(go, out shown)) continue;
            string lower = shown.ToLowerInvariant();
            bool match = false;
            for (int i = 0; i < markers.Length; i++)
                if (lower.Contains(markers[i])) { match = true; break; }
            if (!match) continue;
            GameObject root = FindOverlaySection(go.transform);
            if (root && unique.Add(root)) roots.Add(root);
        }
        return roots;
    }

    private GameObject FindOverlaySection(Transform t)
    {
        Transform current = t;
        Transform candidate = t;
        while (current.parent != null)
        {
            if (ContainsProtectedHudText(current.parent)) break;
            if (CountTextElements(current.parent) <= 30)
                candidate = current.parent;
            current = current.parent;
        }
        return candidate ? candidate.gameObject : t.gameObject;
    }

    private bool ContainsProtectedHudText(Transform t)
    {
        string[] protectedWords = { "biscoitos", "encontre todos", "coracoes: 10" };
        foreach (var c in t.GetComponentsInChildren<Component>(true))
        {
            string text;
            if (!TryReadTextFromComponent(c, out text)) continue;
            string lower = text.ToLowerInvariant();
            for (int i = 0; i < protectedWords.Length; i++)
                if (lower.Contains(protectedWords[i])) return true;
        }
        return false;
    }

    private int CountTextElements(Transform t)
    {
        int count = 0;
        foreach (var c in t.GetComponentsInChildren<Component>(true))
        {
            string text;
            if (TryReadTextFromComponent(c, out text)) count++;
        }
        return count;
    }

    private bool TryReadAnyText(GameObject go, out string text)
    {
        foreach (var c in go.GetComponents<Component>())
            if (TryReadTextFromComponent(c, out text)) return true;
        text = null;
        return false;
    }

    private bool TryReadTextFromComponent(Component c, out string text)
    {
        text = null;
        if (!c) return false;
        if (c is Text uiText)
        {
            text = uiText.text;
            return !string.IsNullOrEmpty(text);
        }
        if (c is TextMesh textMesh)
        {
            text = textMesh.text;
            return !string.IsNullOrEmpty(text);
        }
        var type = c.GetType();
        var prop = type.GetProperty("text");
        if (prop != null && prop.PropertyType == typeof(string) && prop.CanRead)
        {
            try
            {
                text = prop.GetValue(c, null) as string;
                return !string.IsNullOrEmpty(text);
            }
            catch { }
        }
        return false;
    }

    private int DisableObjects(List<GameObject> list)
    {
        int count = 0;
        foreach (var go in list)
        {
            if (!go || !go.activeSelf) continue;
            Undo.RecordObject(go, "Disable overlay V25");
            go.SetActive(false);
            count++;
        }
        return count;
    }

    private int CountActive(List<GameObject> list)
    {
        int n = 0;
        foreach (var go in list)
            if (go && go.activeInHierarchy) n++;
        return n;
    }

    private bool AnyActive(List<GameObject> list) { return CountActive(list) > 0; }

    private int RemoveScoobyLabels()
    {
        int count = 0;
        foreach (var go in FindTextObjects("SCOOBY"))
        {
            if (!go) continue;
            Undo.DestroyObjectImmediate(go);
            count++;
        }
        return count;
    }

    private void DecorateDoghouse(Transform root, Transform scooby)
    {
        Bounds houseBounds = GetWorldBounds(root);
        Transform floor = FindChildByNameContains(root, "piso", "floor");
        Transform leftWall = FindChildByNameContains(root, "paredeesquerda", "leftwall", "left_wall");
        Transform rightWall = FindChildByNameContains(root, "parededireita", "rightwall", "right_wall");
        Transform backWall = FindChildByNameContains(root, "paredetraseira", "backwall", "back_wall", "traseira");
        Transform frontLeft = FindChildByNameContains(root, "frenteesquerda", "frontleft");
        Transform frontRight = FindChildByNameContains(root, "frentedireita", "frontright");

        GameObject decor = new GameObject("SR_CasinhaDecorV25");
        Undo.RegisterCreatedObjectUndo(decor, "Create V25 decor");
        decor.transform.SetParent(root, false);
        decor.transform.localPosition = Vector3.zero;
        decor.transform.localRotation = Quaternion.identity;
        decor.transform.localScale = Vector3.one;

        CreateWorldPage(decor.transform, leftWall ? leftWall : root, true, "PaginaObjetivo_V25");
        CreateWorldPage(decor.transform, rightWall ? rightWall : root, false, "PaginaControles_V25");
        CreatePictureFrameOnWall(decor.transform, backWall ? backWall : root);
        CreateInteriorProps(decor.transform, root, floor ? floor : root, leftWall ? leftWall : root, rightWall ? rightWall : root, backWall ? backWall : root, houseBounds);
        CreateBowlStation(decor.transform, root, scooby, rightWall ? rightWall : root, frontLeft, frontRight, floor ? floor : root, houseBounds);
    }

    private void CreateWorldPage(Transform decorParent, Transform wall, bool objectivePage, string pageName)
    {
        GameObject page = new GameObject(pageName, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(page, "Create page V25");
        page.transform.SetParent(decorParent, false);

        Canvas canvas = page.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        page.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 12f;
        page.AddComponent<GraphicRaycaster>();

        Bounds wb = GetWorldBounds(wall);
        Vector3 inward = GetWallInward(wall, decorParent.parent);
        Vector3 worldPos = wb.center + inward * 0.018f;

        RectTransform rt = page.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(360f, 470f);
        page.transform.position = worldPos;
        page.transform.rotation = Quaternion.LookRotation(inward, Vector3.up);
        page.transform.localScale = Vector3.one * 0.00135f;

        Image bg = CreateUiImage("Paper", page.transform, new Color(0.95f, 0.90f, 0.77f, 0.98f));
        Stretch(bg.rectTransform, Vector2.zero, Vector2.one, new Vector2(10, 10), new Vector2(-10, -10));
        var outline = bg.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.33f, 0.25f, 0.18f, 0.55f);
        outline.effectDistance = new Vector2(4f, -4f);

        if (objectivePage)
        {
            CreateUiText("Title", bg.transform, "OBJETIVO", 31, FontStyle.Bold, TextAnchor.UpperCenter,
                new Vector2(0.10f, 0.82f), new Vector2(0.90f, 0.96f), Vector2.zero, Vector2.zero);
            CreateUiText("Body", bg.transform,
                "1. Explore a casa com cuidado.\n\n" +
                "2. Encontre os 5 biscoitos escondidos.\n\n" +
                "3. Recupere a bolinha.\n\n" +
                "4. Evite a Maria quando ela estiver por perto.\n\n" +
                "5. Volte para a casinha levando a bolinha para vencer.",
                23, FontStyle.Normal, TextAnchor.UpperLeft,
                new Vector2(0.10f, 0.10f), new Vector2(0.90f, 0.78f), Vector2.zero, Vector2.zero);
        }
        else
        {
            CreateUiText("Title", bg.transform, "CONTROLES", 31, FontStyle.Bold, TextAnchor.UpperCenter,
                new Vector2(0.10f, 0.82f), new Vector2(0.90f, 0.96f), Vector2.zero, Vector2.zero);

            string[] keys = { "W A S D", "ESPACO", "CTRL", "C", "G", "ESC" };
            string[] actions = { "Mover-se", "Pular", "Agachar enquanto segura", "Alternar agachar", "Interagir", "Abrir opcoes" };
            for (int i = 0; i < keys.Length; i++)
            {
                float top = 0.76f - i * 0.10f;
                float bottom = top - 0.08f;
                CreateUiText("Key" + i, bg.transform, keys[i], 22, FontStyle.Bold, TextAnchor.MiddleRight,
                    new Vector2(0.08f, bottom), new Vector2(0.38f, top), Vector2.zero, Vector2.zero);
                CreateUiText("Act" + i, bg.transform, actions[i], 22, FontStyle.Normal, TextAnchor.MiddleLeft,
                    new Vector2(0.44f, bottom), new Vector2(0.92f, top), Vector2.zero, Vector2.zero);
            }
        }
    }

    private void CreatePictureFrameOnWall(Transform decorParent, Transform wall)
    {
        Bounds wb = GetWorldBounds(wall);
        Vector3 inward = GetWallInward(wall, decorParent.parent);
        Vector3 pos = wb.center + inward * 0.02f + Vector3.up * (wb.size.y * 0.02f);
        Quaternion rot = Quaternion.LookRotation(inward, Vector3.up);

        GameObject frame = new GameObject("QuadroScooby_V25");
        Undo.RegisterCreatedObjectUndo(frame, "Create picture frame");
        frame.transform.SetParent(decorParent, false);
        frame.transform.position = pos;
        frame.transform.rotation = rot;

        GameObject border = CreatePrimitiveDecor("Moldura", PrimitiveType.Cube, frame.transform,
            Vector3.zero, new Vector3(0.42f, 0.32f, 0.018f), new Color(0.44f, 0.28f, 0.18f), false);
        GameObject canvas = CreatePrimitiveDecor("Tela", PrimitiveType.Cube, frame.transform,
            new Vector3(0f, 0f, 0.012f), new Vector3(0.34f, 0.24f, 0.008f), new Color(0.90f, 0.86f, 0.78f), false);

        CreateBeagleArt(canvas.transform);
    }

    private void CreateBeagleArt(Transform parent)
    {
        CreatePrimitiveDecor("Body", PrimitiveType.Cube, parent, new Vector3(0f, -0.02f, 0.06f), new Vector3(0.18f, 0.08f, 0.02f), new Color(0.83f, 0.55f, 0.30f), false);
        CreatePrimitiveDecor("Chest", PrimitiveType.Cube, parent, new Vector3(-0.03f, -0.03f, 0.065f), new Vector3(0.06f, 0.05f, 0.01f), new Color(0.93f, 0.90f, 0.83f), false);
        CreatePrimitiveDecor("Head", PrimitiveType.Cube, parent, new Vector3(-0.11f, 0.01f, 0.06f), new Vector3(0.08f, 0.07f, 0.02f), new Color(0.83f, 0.55f, 0.30f), false);
        CreatePrimitiveDecor("Muzzle", PrimitiveType.Cube, parent, new Vector3(-0.145f, -0.005f, 0.07f), new Vector3(0.04f, 0.03f, 0.015f), new Color(0.93f, 0.90f, 0.83f), false);
        CreatePrimitiveDecor("Ear1", PrimitiveType.Cube, parent, new Vector3(-0.115f, -0.03f, 0.065f), new Vector3(0.025f, 0.06f, 0.01f), new Color(0.18f, 0.16f, 0.16f), false);
        CreatePrimitiveDecor("Ear2", PrimitiveType.Cube, parent, new Vector3(-0.08f, -0.03f, 0.065f), new Vector3(0.025f, 0.06f, 0.01f), new Color(0.18f, 0.16f, 0.16f), false);
        CreatePrimitiveDecor("PatchBack", PrimitiveType.Cube, parent, new Vector3(0.04f, 0.005f, 0.068f), new Vector3(0.06f, 0.05f, 0.01f), new Color(0.18f, 0.16f, 0.16f), false);
        CreatePrimitiveDecor("Tail", PrimitiveType.Cube, parent, new Vector3(0.12f, 0.02f, 0.06f), new Vector3(0.06f, 0.015f, 0.01f), new Color(0.83f, 0.55f, 0.30f), false).transform.localRotation = Quaternion.Euler(0f, 0f, 28f);
        for (int i = 0; i < 4; i++)
        {
            float x = -0.07f + i * 0.05f;
            CreatePrimitiveDecor("Leg" + i, PrimitiveType.Cube, parent, new Vector3(x, -0.085f, 0.06f), new Vector3(0.018f, 0.08f, 0.01f), new Color(0.83f, 0.55f, 0.30f), false);
        }
        CreatePrimitiveDecor("Nose", PrimitiveType.Sphere, parent, new Vector3(-0.165f, -0.005f, 0.075f), new Vector3(0.018f, 0.018f, 0.018f), new Color(0.06f, 0.06f, 0.06f), false);
        CreatePrimitiveDecor("Eye", PrimitiveType.Sphere, parent, new Vector3(-0.112f, 0.02f, 0.079f), new Vector3(0.014f, 0.014f, 0.014f), new Color(0.06f, 0.06f, 0.06f), false);
    }

    private void CreateInteriorProps(Transform decorParent, Transform houseRoot, Transform floor, Transform leftWall, Transform rightWall, Transform backWall, Bounds houseBounds)
    {
        Bounds fb = GetWorldBounds(floor);
        float y = fb.min.y + 0.045f;
        Vector3 leftIn = GetWallInward(leftWall, houseRoot);
        Vector3 rightIn = GetWallInward(rightWall, houseRoot);
        Vector3 backIn = GetWallInward(backWall, houseRoot);
        Vector3 frontIn = -backIn;

        Vector3 leftBase = GetWorldBounds(leftWall).center + leftIn * 0.09f;
        Vector3 rightBase = GetWorldBounds(rightWall).center + rightIn * 0.09f;
        Vector3 backBase = GetWorldBounds(backWall).center + backIn * 0.09f;
        Vector3 center = new Vector3(houseBounds.center.x, y, houseBounds.center.z);

        Vector3 p1 = new Vector3(leftBase.x, y, backBase.z) + frontIn * 0.08f;
        Vector3 p2 = new Vector3(leftBase.x, y, center.z) + frontIn * 0.18f;
        Vector3 p3 = new Vector3(rightBase.x, y, backBase.z) + frontIn * 0.08f;
        Vector3 p4 = new Vector3(rightBase.x, y, center.z) + frontIn * 0.18f;

        CreatePrimitiveDecor("Cantinho_1", PrimitiveType.Cube, decorParent, houseRoot.InverseTransformPoint(p1), new Vector3(0.07f, 0.05f, 0.07f), new Color(0.63f, 0.48f, 0.32f), false);
        CreatePrimitiveDecor("Cantinho_2", PrimitiveType.Cube, decorParent, houseRoot.InverseTransformPoint(p2), new Vector3(0.08f, 0.03f, 0.08f), new Color(0.77f, 0.68f, 0.50f), false);
        CreatePrimitiveDecor("Cantinho_3", PrimitiveType.Cube, decorParent, houseRoot.InverseTransformPoint(p3), new Vector3(0.07f, 0.05f, 0.07f), new Color(0.63f, 0.48f, 0.32f), false);
        CreatePrimitiveDecor("Cantinho_4", PrimitiveType.Cube, decorParent, houseRoot.InverseTransformPoint(p4), new Vector3(0.08f, 0.03f, 0.08f), new Color(0.77f, 0.68f, 0.50f), false);
    }

    private void CreateBowlStation(Transform decorParent, Transform houseRoot, Transform scooby, Transform sideWall, Transform frontLeft, Transform frontRight, Transform floor, Bounds houseBounds)
    {
        GameObject root = new GameObject("SR_DogBowlStation_V25");
        Undo.RegisterCreatedObjectUndo(root, "Create bowls V25");
        root.transform.SetParent(decorParent, false);

        Bounds sideBounds = GetWorldBounds(sideWall);
        Vector3 sideOut = -GetWallInward(sideWall, houseRoot);
        Vector3 forward = Vector3.forward;
        if (frontLeft && frontRight)
            forward = (frontLeft.position + frontRight.position) * 0.5f - houseBounds.center;
        else
            forward = -GetWallInward(FindChildByNameContains(houseRoot, "paredetraseira", "backwall", "back_wall", "traseira") ?? sideWall, houseRoot);
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f) forward = houseRoot.forward;
        forward.Normalize();

        float groundY = GetWorldBounds(floor).min.y + 0.03f;
        Vector3 station = sideBounds.center + sideOut * 0.18f + forward * 0.12f;
        station.y = groundY;

        CreateBowl(root.transform, houseRoot, station + forward * 0.07f, new Color(0.66f, 0.46f, 0.26f), new Color(0.38f, 0.23f, 0.12f), "Pote_Racao");
        CreateBowl(root.transform, houseRoot, station - forward * 0.07f, new Color(0.66f, 0.46f, 0.26f), new Color(0.30f, 0.60f, 0.88f), "Pote_Agua");

        var interact = root.AddComponent<SRDoghouseBowlInteractV25>();
        interact.scooby = scooby;
        interact.interactDistance = 1.35f;
        interact.promptText = "G - Comer / Beber";
    }

    private void CreateBowl(Transform parent, Transform houseRoot, Vector3 worldPos, Color outer, Color fill, string bowlName)
    {
        GameObject bowl = new GameObject(bowlName);
        Undo.RegisterCreatedObjectUndo(bowl, "Create bowl");
        bowl.transform.SetParent(parent, false);
        bowl.transform.position = worldPos;
        bowl.transform.rotation = Quaternion.identity;

        CreatePrimitiveDecor("Base", PrimitiveType.Cylinder, bowl.transform, Vector3.zero, new Vector3(0.10f, 0.02f, 0.10f), outer, false);
        CreatePrimitiveDecor("InnerWall", PrimitiveType.Cylinder, bowl.transform, new Vector3(0f, 0.010f, 0f), new Vector3(0.082f, 0.015f, 0.082f), new Color(0.89f, 0.83f, 0.73f), false);
        CreatePrimitiveDecor("Conteudo", PrimitiveType.Cylinder, bowl.transform, new Vector3(0f, 0.018f, 0f), new Vector3(0.070f, 0.008f, 0.070f), fill, false);
    }

    private Vector3 GetWallInward(Transform wall, Transform houseRoot)
    {
        Bounds wb = GetWorldBounds(wall);
        Bounds hb = GetWorldBounds(houseRoot);
        Vector3 inward = hb.center - wb.center;
        inward.y = 0f;
        if (inward.sqrMagnitude < 0.0001f) inward = houseRoot.forward;
        return inward.normalized;
    }

    private GameObject CreatePrimitiveDecor(string name, PrimitiveType type, Transform parent, Vector3 localPosition, Vector3 localScale, Color color, bool collider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Undo.RegisterCreatedObjectUndo(go, "Create decor V25");
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;
        if (!collider)
        {
            var col = go.GetComponent<Collider>();
            if (col) Undo.DestroyObjectImmediate(col);
        }
        var mr = go.GetComponent<Renderer>();
        if (mr)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (!shader) shader = Shader.Find("Standard");
            if (!shader) shader = Shader.Find("Diffuse");
            Material mat = new Material(shader);
            mat.color = color;
            mr.sharedMaterial = mat;
        }
        return go;
    }

    private void InstallOptionsMenu(Scene scene)
    {
        Transform existing = FindByNameContains("SR_InGameOptions_V25");
        if (existing) return;

        GameObject go = new GameObject("SR_InGameOptions_V25");
        Undo.RegisterCreatedObjectUndo(go, "Create options menu V25");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<SRInGameOptionsMenuV25>();
    }

    private void RemoveExistingV25Roots()
    {
        foreach (var go in FindAllSceneGameObjects())
        {
            if (!go) continue;
            if (go.name.StartsWith("SR_CasinhaDecorV25") || go.name.StartsWith("SR_InGameOptions_V25") || go.name.StartsWith("SR_DogBowlStation_V25"))
                Undo.DestroyObjectImmediate(go);
        }
    }

    private void BackupScene(Scene scene)
    {
        string scenePath = scene.path;
        if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath)) return;
        string backupDir = "Assets/_SausageRun3D/InGameV25/SceneBackups";
        if (!Directory.Exists(backupDir)) Directory.CreateDirectory(backupDir);
        string name = Path.GetFileNameWithoutExtension(scenePath);
        string backupPath = Path.Combine(backupDir, name + "_ANTES_V25_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
        File.Copy(scenePath, backupPath, true);
        AssetDatabase.Refresh();
    }

    private string FullPath(Transform t)
    {
        if (!t) return "(null)";
        string path = t.name;
        while (t.parent)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    private static Image CreateUiImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        return img;
    }

    private static Text CreateUiText(string name, Transform parent, string content, int fontSize, FontStyle style, TextAnchor anchor,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        Stretch(rt, anchorMin, anchorMax, offsetMin, offsetMax);
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = content;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = anchor;
        text.color = new Color(0.18f, 0.15f, 0.12f, 1f);
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        return text;
    }

    private static void Stretch(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
    }

    private Bounds GetWorldBounds(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(root.position, Vector3.one);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
        return b;
    }
}
