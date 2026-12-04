#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV27;
using SausageRun3D.InGameV31;
using SausageRun3D.InGameV32;

/// <summary>
/// Remodella os objetos EXISTENTES Pote_Agua e Pote_Racao e valida apoio fisico
/// no piso JOGAVEL antes de mover um unico objeto. Nao modifica scripts de
/// Scooby, vida, som ou camera. V31 deve estar instalado.
/// </summary>
public sealed class SR32BowlsRemodelInstaller : EditorWindow
{
    private const string Root = "Assets/_SausageRun3D/InGameV32/Bowls";
    private const string Generated = Root + "/Generated";
    private const string Backups = Root + "/SceneBackups";
    private Transform house;
    private Transform scooby;
    private Transform spawn;
    private GameObject food;
    private GameObject water;
    private SRHUDV27 hud;
    private bool useAutoPlacement = true;
    private Transform manualPosition;
    private float sideGap = .32f;
    private float pairSpacing = .92f;
    private string report = "Abra a cena jogavel corrigir_potes e execute o diagnostico.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/32 - Remodellar potes + posicionar no piso + HUD verde")]
    private static void Open() { GetWindow<SR32BowlsRemodelInstaller>("Potes V32"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | POTES V32", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Corrige a colocacao FORA do mapa; remodella agua e racao seguindo a referencia (azul brilhante, base laranja, patinha branca). O HUB Comer/Beber fica verde SOMENTE se o mesmo SR31Bowl.CanUse que autoriza G estiver verdadeiro.", MessageType.Info);
        house = (Transform)EditorGUILayout.ObjectField("Casinha", house, typeof(Transform), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        spawn = (Transform)EditorGUILayout.ObjectField("Spawn Scooby (opcional)", spawn, typeof(Transform), true);
        food = (GameObject)EditorGUILayout.ObjectField("Pote ração existente", food, typeof(GameObject), true);
        water = (GameObject)EditorGUILayout.ObjectField("Pote água existente", water, typeof(GameObject), true);
        hud = (SRHUDV27)EditorGUILayout.ObjectField("HUD V27", hud, typeof(SRHUDV27), true);
        useAutoPlacement = EditorGUILayout.ToggleLeft("Posicionar automaticamente no lado com piso jogavel", useAutoPlacement);
        sideGap = EditorGUILayout.Slider("Folga da parede (m)", sideGap, .18f, .8f);
        pairSpacing = EditorGUILayout.Slider("Distancia entre potes (m)", pairSpacing, .88f, 1.30f);
        manualPosition = (Transform)EditorGUILayout.ObjectField("Ponto manual no piso (alternativa)", manualPosition, typeof(Transform), true);
        EditorGUILayout.HelpBox("O posicionamento automatico so sera aplicado se AMBOS os potes tiverem apoio no piso. Se o mapa usa piso SEM Collider e a geometria nao o identificar, selecione manualmente um Transform colocado SOBRE o piso e desmarque o automatico. Nenhum objeto sera movido sem validacao.", MessageType.Warning);
        EditorGUILayout.Space(6);
        if (GUILayout.Button("1 - DIAGNOSTICAR PISO, POSICOES E INTERACAO", GUILayout.Height(36))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + REMODELAR + CORRIGIR POSICAO", GUILayout.Height(39))) Install();
        if (GUILayout.Button("3 - VALIDAR NO PLAY", GUILayout.Height(34))) Validate();
        if (GUILayout.Button("4 - LOCALIZAR POTES NA SCENE", GUILayout.Height(30))) FrameBowls();
        EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<GameObject> SceneObjects()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t.gameObject;
    }
    private static GameObject FindName(string name)
    {
        foreach (GameObject go in SceneObjects()) if (go.name == name) return go;
        return null;
    }
    private static T Find<T>() where T : Component
    {
        foreach (GameObject go in SceneObjects())
        { T found = go.GetComponent<T>(); if (found) return found; }
        return null;
    }
    private void Resolve()
    {
        if (!house) { GameObject g = FindName("38_CasinhaScooby_Corredor"); if (g) house = g.transform; }
        if (!scooby) { GameObject g = FindName("Scooby"); if (g) scooby = g.transform; }
        if (!spawn) { GameObject g = FindName("Spawn_Scooby"); if (g) spawn = g.transform; }
        if (!food) food = FindName("Pote_Racao");
        if (!water) water = FindName("Pote_Agua");
        if (!hud) hud = Find<SRHUDV27>();
    }
    private static string Name(UnityEngine.Object o) { return o ? o.name : "NAO ENCONTRADO"; }

    private static Transform NamedChild(Transform parent, string name)
    {
        if (!parent) return null;
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t && t.name == name) return t;
        return null;
    }
    private static bool IsBowl(Transform t)
    {
        return t && (t.GetComponentInParent<SR31Bowl>() != null || t.name.StartsWith("Pote_"));
    }
    private static Bounds HouseBounds(Transform doghouse)
    {
        Transform floor = NamedChild(doghouse, "PisoInterno");
        if (floor)
        {
            Renderer r = floor.GetComponent<Renderer>();
            if (r) return r.bounds;
            Collider c = floor.GetComponent<Collider>();
            if (c) return c.bounds;
        }
        bool exists = false;
        Bounds b = new Bounds(doghouse.position, new Vector3(1.1f, .45f, 1.1f));
        foreach (Renderer r in doghouse.GetComponentsInChildren<Renderer>(true))
        {
            if (!r || !r.enabled || r.name.StartsWith("SR31_") || r.name.StartsWith("SR32_")) continue;
            if (!exists) { b = r.bounds; exists = true; } else b.Encapsulate(r.bounds);
        }
        return b;
    }
    private static bool LooksLikeFloor(string name)
    {
        string x = (name ?? "").ToLowerInvariant();
        return x.Contains("piso") || x.Contains("chao") || x.Contains("chão") ||
            x.Contains("floor") || x.Contains("ground") || x.Contains("plane") || x.Contains("tapete");
    }
    private static bool IsWalkableFlat(Bounds b)
    {
        return b.size.x >= .95f && b.size.z >= .95f && b.size.y < .48f;
    }

    private static bool Supported(Vector3 point, float expectedY, out float groundY, out string surface)
    {
        groundY = float.NaN;
        surface = "sem apoio fisico ou piso validado";
        float best = float.PositiveInfinity;
        // Importante: nao aceitar topo do movel ou o proprio pote como piso.
        // O raio parte perto da altura do piso da CASINHA e nao do telhado.
        Vector3 origin = new Vector3(point.x, expectedY + 1.2f, point.z);
        foreach (RaycastHit hit in Physics.RaycastAll(origin, Vector3.down, 2.4f, ~0,
            QueryTriggerInteraction.Ignore))
        {
            if (!hit.collider || IsBowl(hit.collider.transform) || hit.normal.y < .83f ||
                !LooksLikeFloor(hit.collider.name) && !LooksLikeFloor(hit.collider.transform.parent ?
                    hit.collider.transform.parent.name : "")) continue;
            float difference = Mathf.Abs(hit.point.y - expectedY);
            if (difference > .48f || difference >= best) continue;
            best = difference;
            groundY = hit.point.y;
            surface = "Collider " + hit.collider.name;
        }
        // Em cenas com piso visual e Collider removido, nao inventar o chao:
        // aceitar apenas renderer achatado cujo AABB contem ambos os pontos.
        if (float.IsNaN(groundY))
        {
            foreach (GameObject go in SceneObjects())
            {
                Renderer renderer = go.GetComponent<Renderer>();
                if (!renderer || !renderer.enabled || IsBowl(renderer.transform) ||
                    !LooksLikeFloor(go.name) || !IsWalkableFlat(renderer.bounds)) continue;
                Bounds b = renderer.bounds;
                const float inset = .19f; // potes nao podem ficar pendurados na borda
                if (point.x < b.min.x + inset || point.x > b.max.x - inset ||
                    point.z < b.min.z + inset || point.z > b.max.z - inset) continue;
                float difference = Mathf.Abs(b.max.y - expectedY);
                if (difference > .48f || difference >= best) continue;
                best = difference;
                groundY = b.max.y;
                surface = "Renderer " + go.name + " (sem colisao: confirmar no Play)";
            }
        }
        return !float.IsNaN(groundY);
    }

    private static bool IsClear(Vector3 point, float y)
    {
        // Verifica parede/caixa proxima da borda do pote, sem considerar o piso.
        foreach (Collider hit in Physics.OverlapSphere(new Vector3(point.x, y + .155f, point.z),
            .20f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (!hit || IsBowl(hit.transform)) continue;
            if (LooksLikeFloor(hit.name) || hit.bounds.max.y < y + .05f) continue;
            return false;
        }
        return true;
    }
    private bool ValidatePair(Vector3 a, Vector3 b, float expectedY,
        out Vector3 validA, out Vector3 validB, out string diagnostic)
    {
        validA = a; validB = b;
        float floorA, floorB;
        string surfaceA, surfaceB;
        if (!Supported(a, expectedY, out floorA, out surfaceA) ||
            !Supported(b, expectedY, out floorB, out surfaceB))
        { diagnostic = "Pelo menos um pote ficaria sem piso"; return false; }
        if (Mathf.Abs(floorA - floorB) > .12f)
        { diagnostic = "Alturas de piso diferentes entre potes"; return false; }
        if (!IsClear(a, floorA) || !IsClear(b, floorB))
        { diagnostic = "Parede/objeto solido atravessa a posicao dos potes"; return false; }
        validA.y = floorA + .012f;
        validB.y = floorB + .012f;
        diagnostic = surfaceA + " / " + surfaceB;
        return true;
    }

    private bool FindPlacement(out Vector3 outWater, out Vector3 outFood, out string detail)
    {
        outWater = water ? water.transform.position : Vector3.zero;
        outFood = food ? food.transform.position : Vector3.zero;
        detail = "Piso ainda nao validado";
        if (!house) { detail = "Casinha ausente"; return false; }
        Physics.SyncTransforms();
        Bounds b = HouseBounds(house);
        float ground = b.max.y;
        Vector3 center = new Vector3(b.center.x, ground, b.center.z);

        if (!useAutoPlacement)
        {
            if (!manualPosition) { detail = "Selecione um Transform manual sobre o piso"; return false; }
            Vector3 right = manualPosition.right;
            right.y = 0f;
            right = right.sqrMagnitude > .01f ? right.normalized : Vector3.right;
            Vector3 w = manualPosition.position - right * (pairSpacing * .5f);
            Vector3 f = manualPosition.position + right * (pairSpacing * .5f);
            bool ok = ValidatePair(w, f, manualPosition.position.y, out outWater, out outFood, out detail);
            return ok;
        }

        Transform left = NamedChild(house, "FrenteEsquerda");
        Transform rightWall = NamedChild(house, "FrenteDireita");
        Transform back = NamedChild(house, "ParedeTraseira");
        Vector3 forward = house.forward;
        if (left && rightWall)
        {
            Vector3 frontCenter = (left.position + rightWall.position) * .5f;
            forward = back ? frontCenter - back.position : frontCenter - center;
        }
        forward.y = 0f;
        if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
        forward.Normalize();
        Vector3 side = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3[] axes = { side, -side, forward, -forward };
        Vector3[] tangent = { forward, forward, side, side };
        float bestScore = float.NegativeInfinity;
        string winner = "Sem par de posicoes com piso seguro (revisar PisoInterno/fisica)";
        Vector3 reference = spawn ? spawn.position : (scooby ? scooby.position : center);
        // Procura OS DOIS potes sobre piso do corredor; se houver apenas o vazio
        // externo, a busca NAO escolhe o primeiro lado geometricamente proximo.
        foreach (float gap in new [] { sideGap, .42f, .60f, .82f, 1.00f, 1.25f })
        for (int axisId = 0; axisId < axes.Length; axisId++)
        for (int lateral = -3; lateral <= 3; lateral++)
        {
            Vector3 axis = axes[axisId];
            Vector3 t = tangent[axisId];
            // Projecao AABB da casinha: sua escala nao precisa ser uniforme.
            float extent = Mathf.Abs(axis.x) * b.extents.x + Mathf.Abs(axis.z) * b.extents.z;
            float sideShift = lateral * .18f;
            Vector3 middle = center + axis * (extent + gap + .38f) + t * sideShift;
            Vector3 a = middle - t * pairSpacing * .5f;
            Vector3 f = middle + t * pairSpacing * .5f;
            Vector3 acceptedA, acceptedF;
            string supports;
            if (!ValidatePair(a, f, ground, out acceptedA, out acceptedF, out supports)) continue;
            // Prioriza o LADO da casinha, piso com colisao, pouca distancia da
            // parede e local na mesma regiao que o spawn original do Scooby.
            float score = (axisId < 2 ? 12f : 0f) - gap * 4f - Mathf.Abs(lateral) * .28f;
            if (supports.Contains("Collider")) score += 1.5f;
            score -= Vector3.Distance(new Vector3(reference.x, 0f, reference.z),
                new Vector3(middle.x, 0f, middle.z)) * .20f;
            if (score <= bestScore) continue;
            bestScore = score;
            outWater = acceptedA;
            outFood = acceptedF;
            winner = "Lado " + axisId + "; apoio: " + supports + "; dist. parede " + gap.ToString("F2") + "m";
        }
        detail = winner;
        return !float.IsNegativeInfinity(bestScore);
    }

    private static Material MaterialAsset(string name, Color color, float metallic = 0f, float smooth = .5f)
    {
        string path = Generated + "/" + name + ".mat";
        Material asset = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (asset) return asset;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) shader = Shader.Find("Unlit/Color");
        if (!shader) throw new InvalidOperationException("Shader Lit/Standard nao encontrado");
        asset = new Material(shader) { name = name };
        if (asset.HasProperty("_BaseColor")) asset.SetColor("_BaseColor", color);
        if (asset.HasProperty("_Color")) asset.SetColor("_Color", color);
        if (asset.HasProperty("_Metallic")) asset.SetFloat("_Metallic", metallic);
        if (asset.HasProperty("_Smoothness")) asset.SetFloat("_Smoothness", smooth);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    private static Mesh SaveMesh(string name, Mesh mesh)
    {
        string path = Generated + "/" + name + ".asset";
        Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing) { UnityEngine.Object.DestroyImmediate(mesh); return existing; }
        mesh.name = name;
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static Mesh Lathe(float[] radii, float[] heights, int segments)
    {
        int count = radii.Length;
        var vertices = new List<Vector3>(count * segments);
        var uvs = new List<Vector2>(count * segments);
        var triangles = new List<int>(segments * count * 6);
        for (int j = 0; j < count; j++)
            for (int i = 0; i < segments; i++)
            {
                float angle = (float)(Math.PI * 2 * i / segments);
                vertices.Add(new Vector3(radii[j] * Mathf.Cos(angle), heights[j], radii[j] * Mathf.Sin(angle)));
                uvs.Add(new Vector2((float)i / segments, (float)j / (count - 1)));
            }
        for (int j = 0; j < count - 1; j++)
            for (int i = 0; i < segments; i++)
            {
                int n = (i + 1) % segments;
                int a = j * segments + i, b = j * segments + n;
                int c = (j + 1) * segments + i, d = (j + 1) * segments + n;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        Mesh mesh = new Mesh();
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Mesh Disk(int sides, float radius)
    {
        var verts = new List<Vector3> { Vector3.zero };
        var idx = new List<int>();
        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI * 2f / sides;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
        for (int i = 0; i < sides; i++)
        { idx.Add(0); idx.Add(1 + ((i + 1) % sides)); idx.Add(1 + i); }
        Mesh m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(idx, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }

    // Rounded cubes made from a spherified, bevelled grid instead of spheres:
    // match the cubic kibble with softened edges in the reference image.
    private static Mesh BeveledCube()
    {
        var verts = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var tri = new List<int>();
        for (int face = 0; face < 6; face++)
        {
            int offset = verts.Count;
            for (int j = 0; j <= 6; j++)
                for (int i = 0; i <= 6; i++)
                {
                    float u = i / 6f - .5f, v = j / 6f - .5f;
                    Vector3 p;
                    if (face == 0) p = new Vector3(.5f, u, v);
                    else if (face == 1) p = new Vector3(-.5f, u, -v);
                    else if (face == 2) p = new Vector3(u, .5f, v);
                    else if (face == 3) p = new Vector3(u, -.5f, -v);
                    else if (face == 4) p = new Vector3(u, v, .5f);
                    else p = new Vector3(-u, v, -.5f);
                    Vector3 core = new Vector3(Mathf.Clamp(p.x, -.38f, .38f),
                        Mathf.Clamp(p.y, -.38f, .38f), Mathf.Clamp(p.z, -.38f, .38f));
                    Vector3 delta = p - core;
                    Vector3 normal = delta.sqrMagnitude > .000001f ? delta.normalized : p.normalized;
                    verts.Add(core + normal * .12f);
                    normals.Add(normal);
                    uv.Add(new Vector2(i / 6f, j / 6f));
                }
            for (int j = 0; j < 6; j++)
                for (int i = 0; i < 6; i++)
                {
                    int a = offset + j * 7 + i;
                    int b = a + 1, c = a + 7, d = c + 1;
                    // Face normal is validated by triangle winding below.
                    Vector3 geometric = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]);
                    bool correct = Vector3.Dot(geometric, normals[a]) > 0;
                    if (correct) { tri.Add(a); tri.Add(b); tri.Add(c); tri.Add(b); tri.Add(d); tri.Add(c); }
                    else { tri.Add(a); tri.Add(c); tri.Add(b); tri.Add(b); tri.Add(c); tri.Add(d); }
                }
        }
        Mesh m = new Mesh();
        m.SetVertices(verts); m.SetNormals(normals); m.SetUVs(0, uv);
        m.SetTriangles(tri, 0); m.RecalculateBounds();
        return m;
    }

    private static GameObject Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Criar visual do pote V32");
        go.transform.SetParent(parent, false);
        return go;
    }
    private static GameObject AddMesh(string name, Transform parent, Mesh mesh, Material material,
        Vector3 position, Vector3 scale)
    {
        GameObject go = Child(name, parent);
        go.transform.localPosition = position;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = material;
        return go;
    }
    private static void Ellipsoid(string name, Transform parent, Vector3 pos, Vector3 scale, Material material)
    {
        GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Undo.RegisterCreatedObjectUndo(sphere, "Patinha V32");
        sphere.name = name;
        sphere.transform.SetParent(parent, false);
        sphere.transform.localPosition = pos;
        sphere.transform.localScale = scale;
        sphere.GetComponent<Renderer>().sharedMaterial = material;
        Collider c = sphere.GetComponent<Collider>();
        if (c) Undo.DestroyObjectImmediate(c);
    }

    private static void DisableOldVisuals(Transform bowl)
    {
        foreach (Renderer renderer in bowl.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer || !renderer.enabled || renderer.transform.name.StartsWith("SR32_")) continue;
            Undo.RecordObject(renderer, "Ocultar visual antigo da tigela V31");
            renderer.enabled = false;
            EditorUtility.SetDirty(renderer);
        }
        foreach (Collider col in bowl.GetComponentsInChildren<Collider>(true))
        {
            if (!col || !col.enabled || col.transform.name.StartsWith("SR32_")) continue;
            Undo.RecordObject(col, "Evitar colisao da bandeja antiga");
            col.enabled = false;
            EditorUtility.SetDirty(col);
        }
    }

    private static Transform BuildVisual(GameObject root, bool waterBowl, Vector3 forward)
    {
        Transform prior = root.transform.Find("SR32_Visuals");
        if (prior) Undo.DestroyObjectImmediate(prior.gameObject);
        DisableOldVisuals(root.transform);
        Transform parent = Child("SR32_Visuals", root.transform).transform;
        parent.position = root.transform.position;
        parent.rotation = Quaternion.LookRotation(forward.sqrMagnitude > .01f ? forward : Vector3.forward, Vector3.up);
        Vector3 lossy = root.transform.lossyScale;
        parent.localScale = new Vector3(1f / Mathf.Max(.001f, Mathf.Abs(lossy.x)),
            1f / Mathf.Max(.001f, Mathf.Abs(lossy.y)),
            1f / Mathf.Max(.001f, Mathf.Abs(lossy.z)));
        Material orange = MaterialAsset("SR32_BaseLaranja", new Color(.98f, .59f, .19f), .02f, .50f);
        Material blue = MaterialAsset("SR32_AzulVivo", new Color(.08f, .55f, .96f), .06f, .75f);
        Material white = MaterialAsset("SR32_PatinhaMarfim", new Color(.93f, .95f, 1f), .05f, .72f);
        Material inside = MaterialAsset("SR32_InteriorAzul", new Color(.08f, .39f, .79f), .04f, .70f);
        Mesh baseMesh = SaveMesh("SR32_Base_Anel", Lathe(
            new [] { .06f, .28f, .36f, .395f, .408f, .411f, .399f, .382f, .34f, .06f },
            new [] { .016f, .013f, .018f, .037f, .057f, .079f, .094f, .093f, .058f, .032f }, 48));
        Mesh shellMesh = SaveMesh("SR32_Tigela_Azul", Lathe(
            new [] { .055f, .23f, .27f, .291f, .313f, .336f, .339f, .333f, .321f,
                .310f, .289f, .268f, .244f, .09f, .05f },
            new [] { .060f, .060f, .073f, .098f, .148f, .214f, .238f, .253f, .260f,
                .255f, .239f, .164f, .086f, .080f, .080f }, 48));
        AddMesh("SR32_BaseLaranja", parent, baseMesh, orange, Vector3.zero, Vector3.one);
        AddMesh("SR32_CorpoAzul", parent, shellMesh, blue, Vector3.zero, Vector3.one);
        AddMesh("SR32_Cavidade", parent, SaveMesh("SR32_DiscoFundo",
            Disk(48, .238f)), inside, new Vector3(0f, .083f, 0f), Vector3.one);
        // A patinha fica na parede frontal convexa: 1 almofada + 4 dedos.
        Ellipsoid("SR32_Patinha_Almofada", parent, new Vector3(0f, .145f, .319f),
            new Vector3(.142f, .096f, .018f), white);
        float[] toeX = { -.103f, -.037f, .036f, .103f };
        float[] toeY = { .219f, .244f, .244f, .219f };
        for (int i = 0; i < 4; i++)
            Ellipsoid("SR32_Patinha_Dedo" + i, parent,
                new Vector3(toeX[i], toeY[i], .345f),
                new Vector3(.044f, .065f, .018f), white);

        if (waterBowl)
        {
            Material water = MaterialAsset("SR32_AguaCheia", new Color(.18f, .72f, .98f), .08f, .92f);
            Material reflection = MaterialAsset("SR32_Reflexo", new Color(.73f, .94f, 1f), .05f, .9f);
            AddMesh("SR32_AguaVisivel", parent, SaveMesh("SR32_DiscoAgua",
                Disk(48, .288f)), water, new Vector3(0f, .227f, 0f), Vector3.one);
            for (int i = 0; i < 3; i++)
                Ellipsoid("SR32_ReflexoAgua_" + i, parent,
                    new Vector3((i - 1) * .085f, .230f, (i % 2 == 0 ? .06f : -.09f)),
                    new Vector3(.105f, .002f, .019f), reflection);
        }
        else
        {
            Material brown = MaterialAsset("SR32_RacaoCaramelo", new Color(.62f, .29f, .11f), 0f, .36f);
            Material dark = MaterialAsset("SR32_RacaoEscura", new Color(.47f, .20f, .07f), 0f, .33f);
            Material light = MaterialAsset("SR32_RacaoClara", new Color(.76f, .38f, .16f), 0f, .40f);
            Mesh cube = SaveMesh("SR32_GrãoCubicoArredondado", BeveledCube());
            AddMesh("SR32_BaseDaRacao", parent, SaveMesh("SR32_DiscoRacao",
                Disk(48, .276f)), brown, new Vector3(0f, .212f, 0f), Vector3.one);
            var random = new System.Random(320032);
            for (int i = 0; i < 64; i++)
            {
                float angle = (float)(random.NextDouble() * Math.PI * 2);
                float radius = Mathf.Sqrt((float)random.NextDouble()) * .255f;
                float height = .231f + .016f * (float)random.NextDouble() + (radius < .16f ? .018f : 0f);
                float sx = .052f + .028f * (float)random.NextDouble();
                GameObject piece = AddMesh("SR32_Racao_Cubo_" + i.ToString("00"), parent,
                    cube, i % 4 == 0 ? dark : i % 4 == 1 ? light : brown,
                    new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius),
                    new Vector3(sx, sx * .81f, sx * (.8f + .4f * (float)random.NextDouble())));
                piece.transform.localRotation = Quaternion.Euler(
                    (float)random.NextDouble() * 15f, (float)random.NextDouble() * 360f, 0f);
            }
        }
        BoxCollider collider = Undo.AddComponent<BoxCollider>(parent.gameObject);
        collider.center = new Vector3(0f, .134f, 0f);
        collider.size = new Vector3(.64f, .26f, .64f);
        EditorUtility.SetDirty(parent.gameObject);
        return parent;
    }

    private void Diagnose()
    {
        Resolve();
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V32 | " + SceneManager.GetActiveScene().name);
        sb.AppendLine("Casinha: " + Name(house) + " / " + (house ? house.position.ToString("F2") : "N/A"));
        sb.AppendLine("Pote ração: " + Name(food) + " / " + (food ? food.transform.position.ToString("F2") : "N/A"));
        sb.AppendLine("Pote água: " + Name(water) + " / " + (water ? water.transform.position.ToString("F2") : "N/A"));
        sb.AppendLine("Scooby: " + Name(scooby) + " | HUD V27: " + Name(hud));
        if (house)
        {
            float expectedY = HouseBounds(house).max.y;
            float y;
            string groundName;
            if (food) sb.AppendLine("Racao atual tem piso: " +
                (Supported(food.transform.position, expectedY, out y, out groundName) ?
                    "SIM - " + groundName : "NAO (fora do corredor ou suspenso)"));
            if (water) sb.AppendLine("Agua atual tem piso: " +
                (Supported(water.transform.position, expectedY, out y, out groundName) ?
                    "SIM - " + groundName : "NAO (fora do corredor ou suspenso)"));
        }
        var manager = scooby ? scooby.GetComponent<SR31BowlInteraction>() : null;
        sb.AppendLine("Interacao V31 instalada: " + (manager ? "SIM" : "NAO"));
        sb.AppendLine("Pote ração V31: " + (food && food.GetComponent<SR31Bowl>() ? "SIM" : "NAO"));
        sb.AppendLine("Pote agua V31: " + (water && water.GetComponent<SR31Bowl>() ? "SIM" : "NAO"));
        Vector3 w, f;
        string support;
        bool found = FindPlacement(out w, out f, out support);
        sb.AppendLine("Piso jogavel para ambos: " + (found ? "CONFIRMADO" : "NAO VALIDADO"));
        sb.AppendLine("Detalhes: " + support);
        if (found) sb.AppendLine("Novo agua: " + w.ToString("F2") + " | Novo racao: " + f.ToString("F2"));
        sb.AppendLine("Sem piso: NAO aplicar, selecione ponto manual sobre o piso.");
        report = sb.ToString();
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "PARE o Play e abra a cena jogavel SALVA antes de instalar."; return; }
        Resolve();
        if (!house || !scooby || !food || !water || !hud)
        { report = "Bloqueado: exige casinha, Scooby, ambos potes V31 e HUD V27."; return; }
        SR31BowlInteraction manager = scooby.GetComponent<SR31BowlInteraction>();
        SR31Bowl foodBowl = food.GetComponent<SR31Bowl>();
        SR31Bowl waterBowl = water.GetComponent<SR31Bowl>();
        if (!manager || !foodBowl || !waterBowl || !manager.scoobyVida ||
            manager.scoobyVida.GetType().Name != "ScoobyVida")
        { report = "Bloqueado: V31 precisa estar instalada com ScoobyVida original ligado. Instale/valide V31 primeiro."; return; }
        Vector3 waterPosition, foodPosition;
        string floorReport;
        if (!FindPlacement(out waterPosition, out foodPosition, out floorReport))
        { report = "POSICIONAMENTO NAO EXECUTADO (seguranca): " + floorReport +
            ". Selecione ponto MANUAL no piso da sala e desmarque o modo automatico."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Backups);
        string backup = Backups + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_V32_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
        int n = 1;
        while (File.Exists(backup)) backup = Backups + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_V32_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + "_" + (n++) + ".unity";
        try { File.Copy(scene.path, backup); AssetDatabase.ImportAsset(backup); }
        catch (Exception e) { report = "Falha no backup da cena, nada aplicado: " + e.Message; return; }

        try
        {
            Directory.CreateDirectory(Generated);
            AssetDatabase.Refresh();
            Undo.RecordObject(water.transform, "Mover agua sobre piso jogavel V32");
            Undo.RecordObject(food.transform, "Mover racao sobre piso jogavel V32");
            water.transform.position = waterPosition;
            food.transform.position = foodPosition;
            // Sempre voltados para o centro do corredor/ponto de spawn.
            Vector3 face = spawn ? spawn.position - (waterPosition + foodPosition) * .5f :
                scooby.position - (waterPosition + foodPosition) * .5f;
            face.y = 0f;
            if (face.sqrMagnitude < .01f) face = house.forward;
            BuildVisual(water, true, face.normalized);
            BuildVisual(food, false, face.normalized);
            // SR31Bowl.CanUse usa anchor.y - .12f para validar os pes.
            if (waterBowl.interactionAnchor)
            {
                Undo.RecordObject(waterBowl.interactionAnchor, "Alinhar interacao do pote de agua");
                waterBowl.interactionAnchor.position = waterPosition + Vector3.up * .135f;
            }
            if (foodBowl.interactionAnchor)
            {
                Undo.RecordObject(foodBowl.interactionAnchor, "Alinhar interacao do pote de racao");
                foodBowl.interactionAnchor.position = foodPosition + Vector3.up * .135f;
            }
            SR32BowlHUDGlow glow = scooby.GetComponent<SR32BowlHUDGlow>();
            if (!glow) glow = Undo.AddComponent<SR32BowlHUDGlow>(scooby.gameObject);
            Undo.RecordObject(glow, "Conectar verde ao mesmo CanUse do G");
            glow.bowls = manager;
            glow.hud = hud;
            glow.enabled = true;
            EditorUtility.SetDirty(glow);
            EditorUtility.SetDirty(food.transform);
            EditorUtility.SetDirty(water.transform);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report = "V32 APLICADA na cena " + scene.name +
                "\nBackup: " + backup +
                "\nAgua: " + waterPosition.ToString("F2") +
                "\nRacao: " + foodPosition.ToString("F2") +
                "\nApoio: " + floorReport +
                "\nTigelas azuis / base laranja / patinha branca / agua e racao cheias. " +
                "\nHUD verde ligado ao CanUse do V31. Sons e cura originais preservados.";
        }
        catch (Exception e)
        {
            report = "FALHA DURANTE INSTALACAO (restaure o backup da cena): " + e;
            Debug.LogException(e);
        }
    }

    private void Validate()
    {
        Resolve();
        if (!EditorApplication.isPlaying) { report = "Entre em Play para validar o verde e as distancias."; return; }
        SR31BowlInteraction manager = scooby ? scooby.GetComponent<SR31BowlInteraction>() : null;
        SR32BowlHUDGlow glow = scooby ? scooby.GetComponent<SR32BowlHUDGlow>() : null;
        report = "VALIDACAO V32 EM PLAY\nPote G selecionado: " + (manager ? manager.SelectedBowl : "SEM CONTROLADOR") +
            "\nCura: " + (manager ? manager.HealingStatus : "N/A") +
            "\nHUD verde: " + (glow && glow.isGreen ? "SIM" : "NAO") +
            "\nRazao do HUD: " + (glow ? glow.report : "SR32BowlHUDGlow AUSENTE") +
            "\nSom agua: " + (manager && manager.water && manager.water.useSound ? "OK" : "FALTA") +
            "\nSom racao: " + (manager && manager.food && manager.food.useSound ? "OK" : "FALTA") +
            "\nVerifique visualmente se os potes estao sobre o piso e dentro da sala.";
    }
    private void FrameBowls()
    {
        Resolve();
        if (!food || !water) { report = "Potes ausentes"; return; }
        Selection.objects = new UnityEngine.Object[] { food, water };
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
        report = "Potes selecionados na Hierarchy. Confirme a posicao dentro do mapa.";
    }
}
#endif
