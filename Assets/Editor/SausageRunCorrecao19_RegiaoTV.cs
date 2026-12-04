using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class SausageRunCorrecao19_RegiaoTV
{
    private const string MenuPath = "Sausage Run/19 - Corrigir sofa, armario do biscoito e muretas";
    private const string RootName = "17_RegiaoTV_Natural";
    private const string BackupPrefix = "Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes19";

    [MenuItem(MenuPath)]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 19", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        var scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Correcao 19", "Abra e salve a cena Sala antes de aplicar.", "OK");
            return;
        }

        Transform root = GameObject.Find(RootName)?.transform;
        if (root == null)
        {
            EditorUtility.DisplayDialog("Correcao 19", "Nao encontrei o grupo '" + RootName + "'.\n\nAplique primeiro a regiao da TV ja existente e depois rode esta correcao.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
                "Correcao 19 - Somente essa regiao",
                "Esta correcao mexe SOMENTE na regiao da TV.\n\n" +
                "Ela vai:\n" +
                "- refazer o sofa\n" +
                "- reorganizar o armario do biscoito\n" +
                "- refazer as muretas/plataformas de escalada\n" +
                "- manter o resto da fase intacto\n\n" +
                "Um backup da cena sera salvo antes.",
                "Aplicar", "Cancelar"))
        {
            return;
        }

        string backupPath = AssetDatabase.GenerateUniqueAssetPath(BackupPrefix + ".unity");
        if (!EditorSceneManager.SaveScene(scene, backupPath, true))
        {
            EditorUtility.DisplayDialog("Correcao 19", "Nao foi possivel salvar o backup da cena.", "OK");
            return;
        }

        try
        {
            RemoveIfExists(root, "Poltrona_Azul");
            RemoveIfExists(root, "Mesa_Lateral");
            RemoveIfExists(root, "Estante_Direita");
            RemoveIfExists(root, "Aparador_Baixo");
            RemoveIfExists(root, "Aparador_Tampo");
            RemoveIfExists(root, "Prateleira_Decor_01");
            RemoveIfExists(root, "Prateleira_Decor_01_SuporteA");
            RemoveIfExists(root, "Prateleira_Decor_01_SuporteB");
            RemoveIfExists(root, "Prateleira_Decor_02");
            RemoveIfExists(root, "Prateleira_Decor_02_SuporteA");
            RemoveIfExists(root, "Prateleira_Decor_02_SuporteB");
            RemoveIfExists(root, "Prateleira_Alta_Biscoito");
            RemoveIfExists(root, "Prateleira_Alta_Biscoito_SuporteA");
            RemoveIfExists(root, "Prateleira_Alta_Biscoito_SuporteB");
            RemoveIfExists(root, "Rampa_Estante_Prateleira");

            BuildNaturalSofa(root);
            BuildCookieCabinet(root);
            BuildClimbRoute(root);
            RepositionNearestCookie(root);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorUtility.DisplayDialog("Correcao 19", "Regiao corrigida com sucesso.\n\nBackup salvo em:\n" + backupPath, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError(ex);
            EditorUtility.DisplayDialog("Correcao 19", "Ocorreu um erro. Verifique o Console.\n\nBackup salvo em:\n" + backupPath, "OK");
        }
    }

    private static void BuildNaturalSofa(Transform root)
    {
        Transform sofa = new GameObject("Sofa_2Lugares").transform;
        Undo.RegisterCreatedObjectUndo(sofa.gameObject, "Criar sofa");
        sofa.SetParent(root, false);
        sofa.localPosition = new Vector3(-1.95f, 0f, 1.40f);
        sofa.localRotation = Quaternion.identity;

        Color main = new Color(0.24f, 0.43f, 0.71f);
        Color dark = new Color(0.16f, 0.24f, 0.39f);

        CreateBox(sofa, "Base", new Vector3(0f, 0.22f, 0f), new Vector3(1.55f, 0.44f, 0.80f), main);
        CreateBox(sofa, "Encosto", new Vector3(0f, 0.62f, -0.28f), new Vector3(1.55f, 0.62f, 0.12f), main);
        CreateBox(sofa, "Braco_Esquerdo", new Vector3(-0.72f, 0.44f, 0f), new Vector3(0.12f, 0.44f, 0.80f), dark);
        CreateBox(sofa, "Braco_Direito", new Vector3(0.72f, 0.44f, 0f), new Vector3(0.12f, 0.44f, 0.80f), dark);
        CreateBox(sofa, "Almofada_1", new Vector3(-0.36f, 0.34f, 0.02f), new Vector3(0.60f, 0.08f, 0.64f), main * 1.05f);
        CreateBox(sofa, "Almofada_2", new Vector3(0.36f, 0.34f, 0.02f), new Vector3(0.60f, 0.08f, 0.64f), main * 1.05f);
        CreateBox(sofa, "Pe_Esquerdo", new Vector3(-0.60f, 0.06f, 0.28f), new Vector3(0.08f, 0.12f, 0.08f), dark);
        CreateBox(sofa, "Pe_Direito", new Vector3(0.60f, 0.06f, 0.28f), new Vector3(0.08f, 0.12f, 0.08f), dark);
    }

    private static void BuildCookieCabinet(Transform root)
    {
        Transform armario = new GameObject("Armario_Biscoito").transform;
        Undo.RegisterCreatedObjectUndo(armario.gameObject, "Criar armario do biscoito");
        armario.SetParent(root, false);
        armario.localPosition = new Vector3(2.22f, 0f, 0.58f);
        armario.localRotation = Quaternion.identity;

        Color wood = new Color(0.68f, 0.58f, 0.44f);
        Color trim = new Color(0.26f, 0.18f, 0.13f);
        float w = 0.92f, h = 2.15f, d = 0.46f;

        CreateBox(armario, "Lateral_Esquerda", new Vector3(-w * 0.5f + 0.04f, h * 0.5f, 0f), new Vector3(0.08f, h, d), trim);
        CreateBox(armario, "Lateral_Direita", new Vector3(w * 0.5f - 0.04f, h * 0.5f, 0f), new Vector3(0.08f, h, d), trim);
        CreateBox(armario, "Topo", new Vector3(0f, h - 0.04f, 0f), new Vector3(w, 0.08f, d), trim);
        CreateBox(armario, "Base", new Vector3(0f, 0.04f, 0f), new Vector3(w, 0.08f, d), trim);
        CreateBox(armario, "Fundo", new Vector3(0f, h * 0.5f, -d * 0.45f), new Vector3(w, h, 0.04f), wood * 0.92f);
        CreateBox(armario, "Prateleira_Meio", new Vector3(0f, 1.05f, 0f), new Vector3(w - 0.10f, 0.06f, d - 0.02f), wood);
        CreateBox(armario, "Prateleira_Alta", new Vector3(0f, 1.55f, 0f), new Vector3(w - 0.10f, 0.06f, d - 0.02f), wood);

        CreateBox(armario, "Plataforma_Biscoito", new Vector3(0f, 2.02f, 0.04f), new Vector3(0.96f, 0.10f, 0.58f), new Color(0.78f, 0.69f, 0.53f));
    }

    private static void BuildClimbRoute(Transform root)
    {
        // Muretas/plataformas baixas e naturais, sem bagunca visual.
        CreateBox(root, "Mureta_Subida_01", new Vector3(-1.12f, 0.20f, 1.10f), new Vector3(0.42f, 0.40f, 0.42f), new Color(0.42f, 0.28f, 0.20f));
        CreateBox(root, "Mureta_Subida_02", new Vector3(-0.55f, 0.28f, 1.10f), new Vector3(0.52f, 0.56f, 0.42f), new Color(0.76f, 0.70f, 0.62f));
        CreateBox(root, "Mureta_Subida_03", new Vector3(0.78f, 0.24f, 1.04f), new Vector3(0.62f, 0.48f, 0.32f), new Color(0.82f, 0.77f, 0.70f));

        // Prateleira intermediaria na parede, alinhada e larga.
        CreateWallShelf(root, "Prateleira_Meio_Subida", new Vector3(1.36f, 1.18f, 0.10f), new Vector3(0.92f, 0.10f, 0.28f));

        // Rampa curta do topo do armario para a plataforma do biscoito.
        CreateRamp(root, "Rampa_Armario_Biscoito", new Vector3(2.55f, 1.95f, 0.31f), new Vector3(0.84f, 0.10f, 0.30f), -18f, new Color(0.77f, 0.68f, 0.41f));

        // Pequena prateleira de apoio do lado esquerdo da TV, apenas decorativa/possivel apoio.
        CreateWallShelf(root, "Prateleira_Lateral_Esquerda", new Vector3(-0.92f, 1.16f, 0.10f), new Vector3(0.72f, 0.10f, 0.26f));
    }

    private static void RepositionNearestCookie(Transform root)
    {
        Vector3 target = root.TransformPoint(new Vector3(2.22f, 2.22f, 0.64f));
        MonoBehaviour nearest = null;
        float best = float.MaxValue;
        var all = UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (var mb in all)
        {
            if (mb == null || mb.GetType().Name != "BiscoitoColetavel") continue;
            float d = Vector3.Distance(mb.transform.position, target);
            if (d < best)
            {
                best = d;
                nearest = mb;
            }
        }

        if (nearest != null)
        {
            Undo.RecordObject(nearest.transform, "Mover biscoito");
            nearest.transform.position = target;
            nearest.transform.rotation = Quaternion.identity;
            EditorUtility.SetDirty(nearest.transform);

            FieldInfo distField = nearest.GetType().GetField("distanciaDeColeta", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (distField != null && distField.FieldType == typeof(float))
            {
                distField.SetValue(nearest, 0.95f);
                EditorUtility.SetDirty(nearest);
            }
        }
    }

    private static void RemoveIfExists(Transform root, string name)
    {
        Transform t = root.Find(name);
        if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
    }

    private static void CreateWallShelf(Transform root, string name, Vector3 pos, Vector3 size)
    {
        CreateBox(root, name, pos, size, new Color(0.78f, 0.69f, 0.53f));
        CreateBox(root, name + "_SuporteA", pos + new Vector3(-size.x * 0.24f, -0.12f, 0f), new Vector3(0.08f, 0.12f, 0.08f), new Color(0.73f, 0.62f, 0.46f));
        CreateBox(root, name + "_SuporteB", pos + new Vector3(size.x * 0.24f, -0.12f, 0f), new Vector3(0.08f, 0.12f, 0.08f), new Color(0.73f, 0.62f, 0.46f));
    }

    private static void CreateRamp(Transform root, string name, Vector3 pos, Vector3 size, float xAngle, Color color)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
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
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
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
        var r = go.GetComponent<Renderer>();
        if (r == null) return;
        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (mat.shader == null) mat = new Material(Shader.Find("Standard"));
        mat.color = color;
        r.sharedMaterial = mat;
    }
}
