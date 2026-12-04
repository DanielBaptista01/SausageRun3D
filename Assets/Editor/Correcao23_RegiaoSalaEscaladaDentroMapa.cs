using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class Correcao23_RegiaoSalaEscaladaDentroMapa : EditorWindow
{
    private const string MenuOpen = "Sausage Run/23 - Integrar regiao de sala escalavel dentro do mapa";
    private const string GroupName = "23_RegiaoSalaEscalada_DentroMapa";
    private const string BackupPrefix = "Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes23";

    private Renderer floor;
    private Renderer sofa;
    private Renderer cabinet;
    private Renderer tvRackCandidate;
    private bool moveNearestCookie = true;
    private bool disableNearbyTemporaryObjects = true;
    private Vector2 scroll;
    private string status = "Clique em Detectar automaticamente ou preencha os campos manualmente.";

    [MenuItem(MenuOpen)]
    public static void OpenWindow()
    {
        GetWindow<Correcao23_RegiaoSalaEscaladaDentroMapa>(true, "Correcao 23", true).minSize = new Vector2(620, 480);
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("Correcao 23 - Regiao da sala escalavel dentro do mapa", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Esta correcao monta DENTRO DA SALA uma regiao natural com TV, rack, escrivaninha, " +
            "muretas/blocos baixos para escalar, prateleiras penduraveis e um percurso ate o biscoito.\n\n" +
            "Ela usa como base: o chao da sala, o sofa da regiao e a estante/armario alto do biscoito.",
            MessageType.Info);

        if (GUILayout.Button("Detectar automaticamente na cena", GUILayout.Height(30)))
            Detect();

        EditorGUILayout.Space(8);
        floor = (Renderer)EditorGUILayout.ObjectField("Chao da sala", floor, typeof(Renderer), true);
        sofa = (Renderer)EditorGUILayout.ObjectField("Sofa / poltrona da regiao", sofa, typeof(Renderer), true);
        cabinet = (Renderer)EditorGUILayout.ObjectField("Estante / armario alto do biscoito", cabinet, typeof(Renderer), true);
        tvRackCandidate = (Renderer)EditorGUILayout.ObjectField("Rack / regiao da TV existente (opcional)", tvRackCandidate, typeof(Renderer), true);

        EditorGUILayout.Space(8);
        moveNearestCookie = EditorGUILayout.ToggleLeft("Reposicionar o biscoito mais proximo para o topo do percurso", moveNearestCookie);
        disableNearbyTemporaryObjects = EditorGUILayout.ToggleLeft("Desativar objetos temporarios/bagunçados dessa regiao", disableNearbyTemporaryObjects);

        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(status, MessageType.None);

        GUI.enabled = floor != null && sofa != null && cabinet != null && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("APLICAR CORRECAO 23", GUILayout.Height(42)))
            Apply();
        GUI.enabled = true;
        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Dica: se a deteccao automatica falhar, arraste manualmente da Hierarchy: \n" +
            "• o piso/chao da sala\n• o sofa azul da regiao\n• o armario/estante alta do biscoito\n\n" +
            "A ferramenta faz backup antes de alterar a cena.", MessageType.Warning);
        EditorGUILayout.EndScrollView();
    }

    private void Detect()
    {
        Scene s = SceneManager.GetActiveScene();
        List<Renderer> all = AllSceneRenderers(s);

        floor = all.Where(r => r.gameObject.activeInHierarchy)
            .Where(r => HasAny(r, "chao", "piso", "floor", "chao_sala", "piso_sala") ||
                        (r.bounds.size.x >= 7f && r.bounds.size.z >= 6f && r.bounds.size.y <= 1f))
            .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z)
            .FirstOrDefault();

        sofa = all.Where(r => r.gameObject.activeInHierarchy)
            .Where(r => HasAny(r, "sofa", "poltrona", "armchair") && (HasAny(r, "assento", "seat", "base") || r.bounds.size.x > 0.7f))
            .OrderByDescending(r => r.bounds.center.z)
            .FirstOrDefault();

        cabinet = all.Where(r => r.gameObject.activeInHierarchy)
            .Where(r => HasAny(r, "estante", "armario", "vitrine", "bookcase", "cabinet") && r.bounds.size.y > 1.3f)
            .OrderByDescending(r => r.bounds.size.y)
            .FirstOrDefault();

        tvRackCandidate = all.Where(r => r.gameObject.activeInHierarchy)
            .Where(r => HasAny(r, "rack", "tv", "aparador") || (r.bounds.size.x > 1.2f && r.bounds.size.y < 1.0f && r.bounds.size.z < 1.0f))
            .OrderBy(r => sofa != null ? Vector3.Distance(r.bounds.center, sofa.bounds.center) : 0f)
            .FirstOrDefault();

        status =
            (floor != null ? "Chao: " + floor.name : "Chao NAO encontrado") + " | " +
            (sofa != null ? "Sofa: " + sofa.name : "Sofa NAO encontrado") + " | " +
            (cabinet != null ? "Estante: " + cabinet.name : "Estante NAO encontrada") + " | " +
            (tvRackCandidate != null ? "Rack/TV: " + tvRackCandidate.name : "Rack/TV opcional nao encontrado");

        Repaint();
    }

    private void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 23", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Correcao 23", "Abra e salve a cena Sala antes de aplicar.", "OK");
            return;
        }

        if (floor == null || sofa == null || cabinet == null)
        {
            EditorUtility.DisplayDialog("Correcao 23", "Informe o chao da sala, o sofa e a estante/armario alto.", "OK");
            return;
        }

        string backupPath = AssetDatabase.GenerateUniqueAssetPath(BackupPrefix + ".unity");
        if (!EditorSceneManager.SaveScene(scene, backupPath, true))
        {
            EditorUtility.DisplayDialog("Correcao 23", "Nao foi possivel salvar o backup da cena.", "OK");
            return;
        }

        try
        {
            Transform old = FindSceneTransform(scene, GroupName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            Bounds room = floor.bounds;
            Vector3 roomCenter = room.center;
            Vector3 sofaCenter = sofa.bounds.center;
            Vector3 cabCenter = cabinet.bounds.center;

            RegionBasis basis = BuildBasis(room, cabCenter, sofaCenter);
            Vector3 regionCenter = ProjectToWallStrip((sofaCenter + cabCenter) * 0.5f, room, basis) + basis.normal * 0.05f;
            regionCenter.y = room.max.y;

            if (disableNearbyTemporaryObjects)
                DisableNearbyTemporaryObjects(scene, regionCenter, basis, room);

            GameObject rootGo = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(rootGo, "Criar correcao 23");
            Transform root = rootGo.transform;
            root.position = regionCenter;
            root.rotation = Quaternion.LookRotation(basis.normal, Vector3.up);

            BuildRegion(root, room, sofa.bounds, cabinet.bounds, basis, scene);

            if (moveNearestCookie)
                MoveNearestCookie(scene, root, new Vector3(2.55f, 2.08f, 0.12f));

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            EditorUtility.DisplayDialog("Correcao 23",
                "Correcao aplicada com sucesso.\n\nBackup salvo em:\n" + backupPath +
                "\n\nAgora a regiao foi montada DENTRO da sala, usando sofa + estante + escrivaninha + percurso aereo.",
                "OK");
            Close();
        }
        catch (Exception ex)
        {
            Debug.LogError(ex);
            EditorUtility.DisplayDialog("Correcao 23", "Ocorreu um erro. Veja o Console.\n\nBackup salvo em:\n" + backupPath, "OK");
        }
    }

    private static void BuildRegion(Transform root, Bounds room, Bounds sofaBounds, Bounds cabinetBounds, RegionBasis basis, Scene scene)
    {
        // Usaremos o sofa e armario existentes como parte da composicao.
        Vector3 sofaLocal = root.InverseTransformPoint(sofaBounds.center);
        Vector3 cabinetLocal = root.InverseTransformPoint(cabinetBounds.center);
        float left = Mathf.Min(sofaLocal.x, cabinetLocal.x);
        float right = Mathf.Max(sofaLocal.x, cabinetLocal.x);

        float routeDeskX = Mathf.Lerp(left, right, 0.32f);
        float firstShelfX = Mathf.Lerp(left, right, 0.48f);
        float secondShelfX = Mathf.Lerp(left, right, 0.70f);
        float cabinetTopX = Mathf.Clamp(cabinetLocal.x, left + 1.0f, right + 0.4f);
        float cabinetTopY = cabinetBounds.max.y - root.position.y + 0.08f;
        float startZ = 1.05f;

        // Tapete / definicao visual da regiao
        Transform rug = CreateBox(root, "Tapete_RegiaoTV", new Vector3((left + right) * 0.5f, 0.01f, 0.62f), new Vector3(Mathf.Clamp((right - left) + 2.4f, 3.2f, 5.8f), 0.02f, 2.35f), new Color(0.90f, 0.90f, 0.88f));
        Collider rugCol = rug.GetComponent<Collider>();
        if (rugCol != null) rugCol.enabled = false;

        // TV e rack natural entre sofa e armario
        float tvX = Mathf.Lerp(left, right, 0.56f);
        CreateBox(root, "RackTV_Base", new Vector3(tvX, 0.26f, 0.44f), new Vector3(1.95f, 0.52f, 0.48f), new Color(0.73f, 0.66f, 0.55f));
        CreateBox(root, "RackTV_Tampo", new Vector3(tvX, 0.53f, 0.44f), new Vector3(2.02f, 0.06f, 0.52f), new Color(0.28f, 0.20f, 0.14f));
        CreateBox(root, "TV_Tela", new Vector3(tvX, 0.98f, 0.32f), new Vector3(1.32f, 0.74f, 0.08f), new Color(0.09f, 0.09f, 0.11f));
        CreateBox(root, "TV_Pe", new Vector3(tvX, 0.69f, 0.38f), new Vector3(0.18f, 0.28f, 0.14f), new Color(0.10f, 0.10f, 0.10f));

        // Escrivaninha natural para ajudar no percurso
        BuildDesk(root, new Vector3(routeDeskX, 0f, startZ), new Vector3(1.18f, 0.76f, 0.64f));

        // Muretas/blocos baixos naturais entre sofa e escrivaninha
        CreateBox(root, "Pufe_Escalada_01", new Vector3(routeDeskX - 0.92f, 0.22f, startZ + 0.18f), new Vector3(0.46f, 0.44f, 0.46f), new Color(0.62f, 0.44f, 0.25f));
        CreateBox(root, "Pufe_Escalada_02", new Vector3(routeDeskX - 0.45f, 0.18f, startZ + 0.55f), new Vector3(0.40f, 0.36f, 0.40f), new Color(0.86f, 0.86f, 0.84f));
        CreateBox(root, "MesaLateral_Escalada", new Vector3(routeDeskX - 0.15f, 0.29f, startZ - 0.50f), new Vector3(0.48f, 0.58f, 0.48f), new Color(0.34f, 0.24f, 0.19f));

        // Prateleiras penduraveis organizadas na parede
        Transform shelf1 = CreateWallShelf(root, "Prateleira_Penduravel_01", new Vector3(firstShelfX, 1.18f, 0.09f), new Vector3(0.82f, 0.10f, 0.26f));
        Transform shelf2 = CreateWallShelf(root, "Prateleira_Penduravel_02", new Vector3(secondShelfX, 1.46f, 0.09f), new Vector3(0.86f, 0.10f, 0.26f));
        Transform shelf3 = CreateWallShelf(root, "Prateleira_Penduravel_03", new Vector3(cabinetTopX, cabinetTopY, 0.12f), new Vector3(0.80f, 0.12f, 0.30f));
        EnsureHangScript(shelf1.gameObject);
        EnsureHangScript(shelf2.gameObject);
        EnsureHangScript(shelf3.gameObject);

        // Rampa suave de prateleira 2 para prateleira 3
        Vector3 r1 = new Vector3(secondShelfX + 0.10f, 1.58f, 0.21f);
        Vector3 r2 = new Vector3(cabinetTopX - 0.18f, cabinetTopY - 0.06f, 0.20f);
        BuildRampBetween(root, "Rampa_Penduravel_Para_Topo", r1, r2, 0.18f, new Color(0.78f, 0.70f, 0.43f));

        // Plataforma do biscoito no topo, integrada ao armario
        CreateBox(root, "Plataforma_Biscoito", new Vector3(cabinetTopX + 0.20f, cabinetTopY + 0.03f, 0.18f), new Vector3(0.46f, 0.08f, 0.34f), new Color(0.72f, 0.66f, 0.54f));

        // Quadro e lampada para dar naturalidade, sem bloquear o percurso
        CreateBox(root, "Quadro_Parede", new Vector3(tvX - 1.45f, 1.50f, 0.03f), new Vector3(0.62f, 0.42f, 0.04f), new Color(0.92f, 0.91f, 0.88f));
        CreateBox(root, "Abajur_Base", new Vector3(routeDeskX - 0.18f, 0.84f, startZ - 0.48f), new Vector3(0.12f, 0.12f, 0.12f), new Color(0.92f, 0.92f, 0.92f));
        CreateBox(root, "Abajur_Haste", new Vector3(routeDeskX - 0.18f, 1.10f, startZ - 0.48f), new Vector3(0.05f, 0.40f, 0.05f), new Color(0.80f, 0.80f, 0.80f));
        CreateBox(root, "Abajur_Cupula", new Vector3(routeDeskX - 0.18f, 1.34f, startZ - 0.48f), new Vector3(0.22f, 0.18f, 0.22f), new Color(0.97f, 0.97f, 0.95f));

        // Um puff perto do sofa para transicao mais natural
        CreateBox(root, "Pufe_Sofa_Apoio", new Vector3(sofaLocal.x + 0.58f, 0.20f, 0.98f), new Vector3(0.42f, 0.40f, 0.42f), new Color(0.78f, 0.74f, 0.67f));
    }

    private static void BuildDesk(Transform root, Vector3 basePos, Vector3 size)
    {
        float width = size.x;
        float height = size.y;
        float depth = size.z;
        float legH = height - 0.06f;
        CreateBox(root, "Escrivaninha_Tampo", new Vector3(basePos.x, height, basePos.z), new Vector3(width, 0.08f, depth), new Color(0.60f, 0.43f, 0.28f));
        CreateBox(root, "Escrivaninha_Pe_1", new Vector3(basePos.x - width * 0.42f, legH * 0.5f, basePos.z - depth * 0.36f), new Vector3(0.08f, legH, 0.08f), new Color(0.18f, 0.18f, 0.18f));
        CreateBox(root, "Escrivaninha_Pe_2", new Vector3(basePos.x + width * 0.42f, legH * 0.5f, basePos.z - depth * 0.36f), new Vector3(0.08f, legH, 0.08f), new Color(0.18f, 0.18f, 0.18f));
        CreateBox(root, "Escrivaninha_Pe_3", new Vector3(basePos.x - width * 0.42f, legH * 0.5f, basePos.z + depth * 0.36f), new Vector3(0.08f, legH, 0.08f), new Color(0.18f, 0.18f, 0.18f));
        CreateBox(root, "Escrivaninha_Pe_4", new Vector3(basePos.x + width * 0.42f, legH * 0.5f, basePos.z + depth * 0.36f), new Vector3(0.08f, legH, 0.08f), new Color(0.18f, 0.18f, 0.18f));
    }

    private static void MoveNearestCookie(Scene scene, Transform root, Vector3 localTarget)
    {
        Transform cookie = FindNearestCookie(scene, root.position);
        if (cookie == null) return;
        Undo.RecordObject(cookie, "Reposicionar biscoito");
        cookie.position = root.TransformPoint(localTarget + new Vector3(0f, 0.16f, 0f));
        EditorUtility.SetDirty(cookie);
    }

    private static Transform FindNearestCookie(Scene scene, Vector3 point)
    {
        Transform best = null;
        float bestDist = float.MaxValue;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (!(n.Contains("biscoito") || n.Contains("cookie"))) continue;
                float d = (t.position - point).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = t;
                }
            }
        }
        return best;
    }

    private static void DisableNearbyTemporaryObjects(Scene scene, Vector3 regionCenter, RegionBasis basis, Bounds room)
    {
        Bounds worldBounds = new Bounds(regionCenter + basis.normal * 0.70f, new Vector3(6.0f, 3.4f, 3.4f));
        string[] names =
        {
            "22b_escrivaninha_integrada", "17_regiaotv_natural", "23_regiaosalaescalada_dentromapa",
            "escrivaninha_tampo", "escrivaninha_pe", "racktv", "tv_tela", "tv_pe", "aparador", "prateleira_penduravel"
        };

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t.parent == null || !t.gameObject.activeInHierarchy) continue;
                string low = t.name.ToLowerInvariant();
                if (!names.Any(low.Contains)) continue;
                Renderer r = t.GetComponent<Renderer>();
                if (r == null) continue;
                if (!worldBounds.Intersects(r.bounds)) continue;
                if (Inside(room, r.bounds.center, 0.3f))
                {
                    Undo.RecordObject(t.gameObject, "Desativar tentativa antiga");
                    t.gameObject.SetActive(false);
                    EditorUtility.SetDirty(t.gameObject);
                }
            }
        }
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
        Renderer r = go.GetComponent<Renderer>();
        if (r != null)
        {
            Material m = new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            m.color = color;
            r.sharedMaterial = m;
        }
        return go.transform;
    }

    private static Transform CreateWallShelf(Transform parent, string name, Vector3 localPos, Vector3 localScale)
    {
        Transform shelf = CreateBox(parent, name, localPos, localScale, new Color(0.81f, 0.72f, 0.54f));
        CreateBox(shelf, "Suporte_A", new Vector3(-localScale.x * 0.26f, -0.11f / localScale.y, 0f), new Vector3(0.10f / localScale.x, 0.18f / localScale.y, 0.10f / localScale.z), new Color(0.76f, 0.67f, 0.49f));
        CreateBox(shelf, "Suporte_B", new Vector3( localScale.x * 0.26f, -0.11f / localScale.y, 0f), new Vector3(0.10f / localScale.x, 0.18f / localScale.y, 0.10f / localScale.z), new Color(0.76f, 0.67f, 0.49f));
        return shelf;
    }

    private static void BuildRampBetween(Transform root, string name, Vector3 localA, Vector3 localB, float thickness, Color color)
    {
        Vector3 mid = (localA + localB) * 0.5f;
        Vector3 dir = localB - localA;
        float len = dir.magnitude;
        if (len < 0.1f) len = 0.1f;
        Transform t = CreateBox(root, name, mid, new Vector3(0.22f, thickness, len), color);
        t.localRotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
    }

    private static void EnsureHangScript(GameObject go)
    {
        try
        {
            Type hangType = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a =>
                {
                    try { return a.GetTypes(); }
                    catch { return new Type[0]; }
                })
                .FirstOrDefault(t => t.Name.Equals("BordaPenduravel", StringComparison.OrdinalIgnoreCase) ||
                                     t.Name.Equals("ObjetoPenduravel", StringComparison.OrdinalIgnoreCase));
            if (hangType != null && go.GetComponent(hangType) == null)
                go.AddComponent(hangType);
        }
        catch { }
    }

    private static Transform FindSceneTransform(Scene scene, string exactName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.Equals(exactName, StringComparison.OrdinalIgnoreCase)) return t;
            }
        }
        return null;
    }

    private static List<Renderer> AllSceneRenderers(Scene s)
    {
        List<Renderer> result = new List<Renderer>();
        if (!s.IsValid()) return result;
        foreach (GameObject root in s.GetRootGameObjects())
            result.AddRange(root.GetComponentsInChildren<Renderer>(true));
        return result;
    }

    private static bool HasAny(Renderer r, params string[] words)
    {
        string n = GetPath(r.transform).ToLowerInvariant();
        return words.Any(w => n.Contains(w));
    }

    private static string GetPath(Transform t)
    {
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }

    private static bool Inside(Bounds room, Vector3 p, float margin)
    {
        return p.x >= room.min.x + margin && p.x <= room.max.x - margin &&
               p.z >= room.min.z + margin && p.z <= room.max.z - margin;
    }

    private struct RegionBasis
    {
        public Vector3 normal;
        public Vector3 right;
        public float wallCoord;
        public enum WallSide { MinX, MaxX, MinZ, MaxZ }
        public WallSide side;
    }

    private static RegionBasis BuildBasis(Bounds room, Vector3 cabinetCenter, Vector3 sofaCenter)
    {
        float dMinX = Mathf.Abs(cabinetCenter.x - room.min.x);
        float dMaxX = Mathf.Abs(room.max.x - cabinetCenter.x);
        float dMinZ = Mathf.Abs(cabinetCenter.z - room.min.z);
        float dMaxZ = Mathf.Abs(room.max.z - cabinetCenter.z);
        float min = Mathf.Min(dMinX, dMaxX, dMinZ, dMaxZ);
        RegionBasis b = new RegionBasis();
        if (min == dMinX)
        {
            b.side = RegionBasis.WallSide.MinX;
            b.normal = Vector3.right;
            b.right = Vector3.forward;
            b.wallCoord = room.min.x;
        }
        else if (min == dMaxX)
        {
            b.side = RegionBasis.WallSide.MaxX;
            b.normal = Vector3.left;
            b.right = Vector3.forward;
            b.wallCoord = room.max.x;
        }
        else if (min == dMinZ)
        {
            b.side = RegionBasis.WallSide.MinZ;
            b.normal = Vector3.forward;
            b.right = Vector3.right;
            b.wallCoord = room.min.z;
        }
        else
        {
            b.side = RegionBasis.WallSide.MaxZ;
            b.normal = Vector3.back;
            b.right = Vector3.right;
            b.wallCoord = room.max.z;
        }
        return b;
    }

    private static Vector3 ProjectToWallStrip(Vector3 desired, Bounds room, RegionBasis basis)
    {
        switch (basis.side)
        {
            case RegionBasis.WallSide.MinX:
                return new Vector3(room.min.x, desired.y, Mathf.Clamp(desired.z, room.min.z + 1.8f, room.max.z - 1.8f));
            case RegionBasis.WallSide.MaxX:
                return new Vector3(room.max.x, desired.y, Mathf.Clamp(desired.z, room.min.z + 1.8f, room.max.z - 1.8f));
            case RegionBasis.WallSide.MinZ:
                return new Vector3(Mathf.Clamp(desired.x, room.min.x + 1.8f, room.max.x - 1.8f), desired.y, room.min.z);
            default:
                return new Vector3(Mathf.Clamp(desired.x, room.min.x + 1.8f, room.max.x - 1.8f), desired.y, room.max.z);
        }
    }
}
