using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SausageRunEtapa17_RegiaoTVNatural
{
    private const string MenuPath = "Sausage Run/17 - Organizar regiao da TV como sala de estar";
    private const string BackupPrefix = "Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes17";
    private static readonly string[] ProtectedNameHints =
    {
        "scooby", "maria", "camera", "directional light", "global volume",
        "navmesh", "sala_navmesh", "piso", "chao", "floor", "parede", "wall",
        "teto", "ceiling", "porta", "door", "janela", "window", "corredor", "corridor"
    };

    [MenuItem(MenuPath)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Etapa 17", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        if (Selection.activeTransform == null)
        {
            EditorUtility.DisplayDialog(
                "Etapa 17",
                "Selecione um Empty como ancora antes de aplicar.\n\n" +
                "Sugestao:\n" +
                "1. Crie um Empty chamado Anchor_RegiaoTV\n" +
                "2. Posicione-o no CHAO, encostado na parede dessa regiao\n" +
                "3. Deixe a seta AZUL apontando para dentro da sala\n" +
                "4. Rode novamente o menu da etapa 17.",
                "OK");
            return;
        }

        Transform anchor = Selection.activeTransform;
        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Etapa 17", "Abra e salve a cena Sala antes de aplicar.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
                "Etapa 17 - Organizar regiao da TV",
                "Esta etapa vai modificar SOMENTE a regiao em volta da ancora selecionada.\n\n" +
                "Ela vai:\n" +
                "• desativar objetos baguncados nessa area\n" +
                "• montar um canto de sala de estar natural\n" +
                "• apoiar a TV corretamente sobre o rack\n" +
                "• reorganizar esta area sem recriar a fase inteira\n" +
                "• recolocar o biscoito dessa regiao em uma posicao acessivel\n\n" +
                "Um backup da cena sera salvo antes.",
                "Aplicar", "Cancelar"))
        {
            return;
        }

        string backupPath = AssetDatabase.GenerateUniqueAssetPath(BackupPrefix + ".unity");
        if (!EditorSceneManager.SaveScene(scene, backupPath, true))
        {
            EditorUtility.DisplayDialog("Etapa 17", "Nao foi possivel salvar o backup da cena.", "OK");
            return;
        }

        try
        {
            string rootName = "17_RegiaoTV_Natural";
            Transform oldGroup = GameObject.Find(rootName)?.transform;
            if (oldGroup != null)
            {
                Undo.DestroyObjectImmediate(oldGroup.gameObject);
            }

            DeactivateClutterNearAnchor(anchor);
            Transform group = CreateRoot(rootName, anchor);
            BuildNaturalLivingRoomCorner(group);
            RepositionNearestCookie(anchor, group);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorUtility.DisplayDialog("Etapa 17", "Regiao organizada com sucesso.\n\nBackup salvo em:\n" + backupPath, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError(ex);
            EditorUtility.DisplayDialog("Etapa 17", "Ocorreu um erro. Verifique o Console.\n\nBackup salvo em:\n" + backupPath, "OK");
        }
    }

    private static Transform CreateRoot(string name, Transform anchor)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Criar regiao TV natural");
        go.transform.position = anchor.position;
        go.transform.rotation = anchor.rotation;
        return go.transform;
    }

    private static void DeactivateClutterNearAnchor(Transform anchor)
    {
        Bounds localBounds = new Bounds(new Vector3(0f, 1.1f, 1.25f), new Vector3(6.8f, 3.4f, 4.2f));
        GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (GameObject root in roots)
        {
            DeactivateRecursive(root.transform, anchor, localBounds);
        }
    }

    private static void DeactivateRecursive(Transform t, Transform anchor, Bounds localBounds)
    {
        if (t == null) return;
        GameObject go = t.gameObject;

        if (go == anchor.gameObject)
        {
            for (int i = 0; i < t.childCount; i++) DeactivateRecursive(t.GetChild(i), anchor, localBounds);
            return;
        }

        string low = go.name.ToLowerInvariant();
        bool isProtected = false;
        for (int i = 0; i < ProtectedNameHints.Length; i++)
        {
            if (low.Contains(ProtectedNameHints[i]))
            {
                isProtected = true;
                break;
            }
        }

        if (!isProtected && go.activeInHierarchy)
        {
            bool hasVisual = go.GetComponent<MeshRenderer>() != null || go.GetComponent<SkinnedMeshRenderer>() != null;
            if (hasVisual)
            {
                Vector3 lp = anchor.InverseTransformPoint(go.transform.position);
                if (localBounds.Contains(lp))
                {
                    Undo.RecordObject(go, "Desativar bagunca local");
                    go.SetActive(false);
                    EditorUtility.SetDirty(go);
                    return;
                }
            }
        }

        for (int i = 0; i < t.childCount; i++) DeactivateRecursive(t.GetChild(i), anchor, localBounds);
    }

    private static void BuildNaturalLivingRoomCorner(Transform root)
    {
        // Tapete
        Transform rug = CreateBox(root, "Tapete_TV", new Vector3(0f, 0.01f, 1.28f), new Vector3(3.9f, 0.02f, 2.35f), new Color(0.90f, 0.90f, 0.88f));
        rug.GetComponent<Collider>().enabled = false;

        // Rack e TV apoiada naturalmente
        CreateBox(root, "Rack_Base", new Vector3(0f, 0.24f, 0.52f), new Vector3(2.25f, 0.48f, 0.52f), new Color(0.72f, 0.64f, 0.52f));
        CreateBox(root, "Rack_Tampo", new Vector3(0f, 0.50f, 0.52f), new Vector3(2.32f, 0.06f, 0.56f), new Color(0.28f, 0.20f, 0.14f));
        CreateBox(root, "TV_Tela", new Vector3(0f, 1.00f, 0.34f), new Vector3(1.45f, 0.82f, 0.07f), new Color(0.08f, 0.09f, 0.11f));
        CreateBox(root, "TV_Pe", new Vector3(0f, 0.69f, 0.40f), new Vector3(0.20f, 0.32f, 0.14f), new Color(0.10f, 0.10f, 0.10f));

        // Poltrona azul pequena, sem sobreposicao
        BuildArmchair(root, "Poltrona_Azul", new Vector3(-1.82f, 0f, 1.42f), new Color(0.30f, 0.48f, 0.78f));

        // Mesa lateral simples
        CreateBox(root, "Mesa_Lateral", new Vector3(-1.05f, 0.28f, 1.24f), new Vector3(0.48f, 0.56f, 0.48f), new Color(0.34f, 0.24f, 0.19f));

        // Estante direita natural e alinhada
        BuildBookcase(root, "Estante_Direita", new Vector3(2.18f, 0f, 0.46f), 0.96f, 2.20f, 0.42f, new Color(0.66f, 0.56f, 0.42f), new Color(0.22f, 0.16f, 0.12f));

        // Nicho / armario baixo do lado direito para compor a sala
        CreateBox(root, "Aparador_Baixo", new Vector3(1.35f, 0.33f, 1.42f), new Vector3(0.90f, 0.66f, 0.52f), new Color(0.76f, 0.70f, 0.62f));
        CreateBox(root, "Aparador_Tampo", new Vector3(1.35f, 0.66f, 1.42f), new Vector3(0.96f, 0.05f, 0.56f), new Color(0.28f, 0.20f, 0.14f));

        // Prateleiras decorativas alinhadas na parede direita
        CreateWallShelf(root, "Prateleira_Decor_01", new Vector3(1.12f, 1.42f, 0.08f), new Vector3(0.90f, 0.10f, 0.24f));
        CreateWallShelf(root, "Prateleira_Decor_02", new Vector3(-1.08f, 1.42f, 0.08f), new Vector3(0.82f, 0.10f, 0.24f));

        // Pequeno quadro / painel discreto
        CreateBox(root, "Quadro_Parede", new Vector3(-0.92f, 1.56f, 0.03f), new Vector3(0.56f, 0.40f, 0.04f), new Color(0.93f, 0.92f, 0.88f));

        // Percurso simples e natural: topo da estante para prateleira alta via rampa curta
        CreateWallShelf(root, "Prateleira_Alta_Biscoito", new Vector3(2.60f, 2.02f, 0.08f), new Vector3(0.88f, 0.12f, 0.28f));
        CreateRamp(root, "Rampa_Estante_Prateleira", new Vector3(2.34f, 1.88f, 0.24f), new Vector3(1.05f, 0.10f, 0.30f), -18f, new Color(0.76f, 0.67f, 0.40f));

        // Planta para dar naturalidade no canto esquerdo
        CreateBox(root, "Vaso", new Vector3(-2.62f, 0.28f, 0.48f), new Vector3(0.26f, 0.56f, 0.26f), new Color(0.88f, 0.88f, 0.84f));
        CreateBox(root, "Planta", new Vector3(-2.62f, 0.78f, 0.48f), new Vector3(0.54f, 0.72f, 0.54f), new Color(0.28f, 0.52f, 0.35f));
    }

    private static void BuildArmchair(Transform root, string name, Vector3 basePos, Color color)
    {
        Transform chair = new GameObject(name).transform;
        Undo.RegisterCreatedObjectUndo(chair.gameObject, "Criar poltrona");
        chair.SetParent(root, false);
        chair.localPosition = basePos;
        chair.localRotation = Quaternion.identity;

        CreateBox(chair, "Assento", new Vector3(0f, 0.24f, 0f), new Vector3(1.05f, 0.48f, 0.90f), color);
        CreateBox(chair, "Encosto", new Vector3(0f, 0.64f, -0.30f), new Vector3(1.05f, 0.80f, 0.14f), color);
        CreateBox(chair, "Braco_Esquerdo", new Vector3(-0.46f, 0.42f, 0f), new Vector3(0.12f, 0.50f, 0.90f), color * 0.85f);
        CreateBox(chair, "Braco_Direito", new Vector3(0.46f, 0.42f, 0f), new Vector3(0.12f, 0.50f, 0.90f), color * 0.85f);
    }

    private static void BuildBookcase(Transform root, string name, Vector3 basePos, float width, float height, float depth, Color wood, Color trim)
    {
        Transform shelf = new GameObject(name).transform;
        Undo.RegisterCreatedObjectUndo(shelf.gameObject, "Criar estante");
        shelf.SetParent(root, false);
        shelf.localPosition = basePos;
        shelf.localRotation = Quaternion.identity;

        CreateBox(shelf, "Lateral_Esquerda", new Vector3(-width * 0.5f + 0.04f, height * 0.5f, 0f), new Vector3(0.08f, height, depth), trim);
        CreateBox(shelf, "Lateral_Direita", new Vector3(width * 0.5f - 0.04f, height * 0.5f, 0f), new Vector3(0.08f, height, depth), trim);
        CreateBox(shelf, "Topo", new Vector3(0f, height - 0.04f, 0f), new Vector3(width, 0.08f, depth), trim);
        CreateBox(shelf, "Base", new Vector3(0f, 0.04f, 0f), new Vector3(width, 0.08f, depth), trim);
        CreateBox(shelf, "Fundo", new Vector3(0f, height * 0.5f, -depth * 0.45f), new Vector3(width, height, 0.04f), wood * 0.95f);
        CreateBox(shelf, "Prateleira_1", new Vector3(0f, 0.62f, 0f), new Vector3(width - 0.10f, 0.06f, depth - 0.02f), wood);
        CreateBox(shelf, "Prateleira_2", new Vector3(0f, 1.14f, 0f), new Vector3(width - 0.10f, 0.06f, depth - 0.02f), wood);
        CreateBox(shelf, "Prateleira_3", new Vector3(0f, 1.66f, 0f), new Vector3(width - 0.10f, 0.06f, depth - 0.02f), wood);
    }

    private static void CreateWallShelf(Transform root, string name, Vector3 pos, Vector3 size)
    {
        CreateBox(root, name, pos, size, new Color(0.78f, 0.69f, 0.53f));
        CreateBox(root, name + "_SuporteA", pos + new Vector3(-size.x * 0.24f, -0.12f, 0f), new Vector3(0.08f, 0.12f, 0.08f), new Color(0.73f, 0.62f, 0.46f));
        CreateBox(root, name + "_SuporteB", pos + new Vector3(size.x * 0.24f, -0.12f, 0f), new Vector3(0.08f, 0.12f, 0.08f), new Color(0.73f, 0.62f, 0.46f));
    }

    private static void CreateRamp(Transform root, string name, Vector3 pos, Vector3 size, float xAngle, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar rampa");
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(xAngle, 0f, 0f);
        go.transform.localScale = size;
        SetColor(go, color);
    }

    private static Transform CreateBox(Transform parent, string name, Vector3 localPos, Vector3 localScale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar " + name);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = localScale;
        SetColor(go, color);
        return go.transform;
    }

    private static void SetColor(GameObject go, Color color)
    {
        Renderer r = go.GetComponent<Renderer>();
        if (r == null) return;
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (mat.shader == null) mat = new Material(Shader.Find("Standard"));
        mat.color = color;
        r.sharedMaterial = mat;
    }

    private static void RepositionNearestCookie(Transform anchor, Transform root)
    {
        // ponto natural: prateleira alta da direita
        Vector3 cookieTarget = root.TransformPoint(new Vector3(2.60f, 2.19f, 0.08f));

        MonoBehaviour nearest = null;
        float best = float.MaxValue;
        MonoBehaviour[] all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (MonoBehaviour mb in all)
        {
            if (mb == null) continue;
            if (mb.GetType().Name != "BiscoitoColetavel") continue;
            float d = Vector3.Distance(mb.transform.position, anchor.position);
            if (d < 8f && d < best)
            {
                best = d;
                nearest = mb;
            }
        }

        if (nearest != null)
        {
            Undo.RecordObject(nearest.transform, "Mover biscoito local");
            nearest.transform.position = cookieTarget;
            nearest.transform.rotation = Quaternion.identity;
            EditorUtility.SetDirty(nearest.transform);

            FieldInfo distField = nearest.GetType().GetField("distanciaDeColeta", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (distField != null && distField.FieldType == typeof(float))
            {
                distField.SetValue(nearest, 0.85f);
                EditorUtility.SetDirty(nearest);
            }
        }
    }
}
