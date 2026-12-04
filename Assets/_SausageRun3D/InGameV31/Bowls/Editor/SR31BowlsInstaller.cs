#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV31;
using SausageRun3D.InGameV27;

/// <summary>
/// Não modifica scripts do jogo. Reutiliza Pote_Agua e Pote_Racao presentes na
/// cena atual; acrescenta conteúdo visível, áudio e interação G com ScoobyVida.
/// </summary>
public sealed class SR31BowlsInstaller : EditorWindow
{
    private const string Root = "Assets/_SausageRun3D/InGameV31/Bowls";
    private const string Generated = Root + "/Generated";
    private const string Audio = Root + "/Audio";
    private const string SceneBackups = Root + "/SceneBackups";
    private Transform house;
    private Transform scooby;
    private GameObject waterObject;
    private GameObject foodObject;
    private SRHUDV27 hud;
    private MonoBehaviour health;
    private float interactionDistance = 0.95f;
    private string manualHealMethod = "";
    private bool placeByDoghouse = true;
    private float frontOffset = 0.34f;
    private float sideOffset = 0.37f;
    private string report = "Abra a cena JOGÁVEL, pare Play e execute o diagnóstico.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/31 - Potes de racao e agua + cura + audio")]
    private static void Open() { GetWindow<SR31BowlsInstaller>("Potes V31"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | POTES DE SCOOBY V31", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("A cena enviada já tem Pote_Agua e Pote_Racao. O instalador reutiliza esses objetos, " +
            "adiciona conteúdo visível, interação G próxima, cura completa pelo ScoobyVida original e sons distintos de beber/comer. " +
            "Não altera o controle do Scooby, a casinha, câmera, IA nem outras HUDs.", MessageType.Info);
        house = (Transform)EditorGUILayout.ObjectField("Casinha", house, typeof(Transform), true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        foodObject = (GameObject)EditorGUILayout.ObjectField("Pote de ração", foodObject, typeof(GameObject), true);
        waterObject = (GameObject)EditorGUILayout.ObjectField("Pote de água", waterObject, typeof(GameObject), true);
        health = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyVida (OBRIGATÓRIO)", health, typeof(MonoBehaviour), true);
        hud = (SRHUDV27)EditorGUILayout.ObjectField("HUD V27", hud, typeof(SRHUDV27), true);
        interactionDistance = EditorGUILayout.Slider("Alcance G (metros)", interactionDistance, 0.55f, 1.3f);
        manualHealMethod = EditorGUILayout.TextField("Método de cura (opcional)", manualHealMethod);
        placeByDoghouse = EditorGUILayout.ToggleLeft("Alinhar os potes existentes junto da casinha", placeByDoghouse);
        if (placeByDoghouse)
        {
            frontOffset = EditorGUILayout.Slider("Folga à frente da casinha", frontOffset, .12f, .8f);
            sideOffset = EditorGUILayout.Slider("Folga lateral da parede", sideOffset, .18f, .85f);
        }
        EditorGUILayout.Space(6);
        if (GUILayout.Button("1 - DIAGNOSTICAR OBJETOS, VIDA E AUDIO", GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR POTES V31 NA CENA", GUILayout.Height(38))) Install();
        if (GUILayout.Button("3 - VALIDAR NO PLAY", GUILayout.Height(33))) Validate();
        if (GUILayout.Button("4 - LOCALIZAR OS POTES NA SCENE", GUILayout.Height(30))) FrameBowls();
        EditorGUILayout.HelpBox("Os WAV inclusos são efeitos originais sintetizados (não gravações reais). " +
            "Se a API interna de ScoobyVida for diferente dos métodos conhecidos, o diagnóstico indicará " +
            "a ausência de ligação para que a cura seja integrada explicitamente.", MessageType.None);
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

    private static GameObject FindName(string value)
    {
        foreach (GameObject go in SceneObjects())
            if (go.name == value) return go;
        return null;
    }
    private static T Find<T>() where T : Component
    {
        foreach (GameObject go in SceneObjects())
        {
            T v = go.GetComponent<T>();
            if (v) return v;
        }
        return null;
    }
    private static MonoBehaviour FindMono(string typeName, Transform preferParent)
    {
        if (preferParent)
            foreach (MonoBehaviour mono in preferParent.GetComponentsInChildren<MonoBehaviour>(true))
                if (mono && mono.GetType().Name == typeName) return mono;
        foreach (GameObject go in SceneObjects())
            foreach (MonoBehaviour mono in go.GetComponents<MonoBehaviour>())
                if (mono && mono.GetType().Name == typeName) return mono;
        return null;
    }
    private void Resolve()
    {
        if (!house) { GameObject o = FindName("38_CasinhaScooby_Corredor"); if (o) house = o.transform; }
        if (!scooby) { GameObject o = FindName("Scooby"); if (o) scooby = o.transform; }
        if (!waterObject) waterObject = FindName("Pote_Agua");
        if (!foodObject) foodObject = FindName("Pote_Racao");
        if (!hud) hud = Find<SRHUDV27>();
        if (!health) health = FindMono("ScoobyVida", scooby);
    }

    private static string ObjectName(UnityEngine.Object x) { return x ? x.name : "NÃO ENCONTRADO"; }
    private static Bounds RenderBounds(Transform target, bool includeGenerated)
    {
        var rendererList = target.GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(target.position, Vector3.one * .5f);
        bool any = false;
        foreach (Renderer r in rendererList)
        {
            if (!r || !r.enabled) continue;
            if (!includeGenerated && IsGenerated(r.transform)) continue;
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        if (!any && !includeGenerated)
            return RenderBounds(target, true); // pote novo tem somente malha SR31_
        return b;
    }
    private static bool IsGenerated(Transform t)
    {
        while (t)
        {
            if (t.name.StartsWith("SR31_", StringComparison.Ordinal)) return true;
            t = t.parent;
        }
        return false;
    }
    private static Transform FindChildRecursive(Transform parent, string name)
    {
        if (!parent) return null;
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }
    private static string Pos(Transform t)
    { return t ? t.position.ToString("F2") : "N/A"; }

    private void Diagnose()
    {
        Resolve();
        var b = new StringBuilder();
        b.AppendLine("DIAGNÓSTICO V31 (NÃO MODIFICA A CENA)");
        b.AppendLine("Cena: " + SceneManager.GetActiveScene().name);
        b.AppendLine("Casinha: " + ObjectName(house) + " / posição: " + Pos(house));
        b.AppendLine("Scooby: " + ObjectName(scooby));
        b.AppendLine("Pote água: " + ObjectName(waterObject) + (waterObject ? " / " + Pos(waterObject.transform) : ""));
        b.AppendLine("Pote ração: " + ObjectName(foodObject) + (foodObject ? " / " + Pos(foodObject.transform) : ""));
        b.AppendLine("ScoobyVida: " + ObjectName(health));
        b.AppendLine("API de vida: " + SR31HealingAdapter.Diagnose(health));
        b.AppendLine("Métodos de cura possíveis: " + SR31HealingAdapter.CandidateHealMethods(health));
        b.AppendLine("Cura compatível: " + (SR31HealingAdapter.CanHeal(health) ? "SIM" : "NÃO - veja o relatório"));
        b.AppendLine("HUD V27: " + ObjectName(hud));
        b.AppendLine("Som de água: " + ObjectName(AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + "/SR31_Scooby_BebendoAgua.wav")));
        b.AppendLine("Som de ração: " + ObjectName(AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + "/SR31_Scooby_ComendoRacao.wav")));
        SR31BowlInteraction manager = scooby ? scooby.GetComponent<SR31BowlInteraction>() : null;
        b.AppendLine("Interação V31 já instalada: " + (manager ? "SIM" : "NÃO"));
        b.AppendLine("Os potes de nome original são reaproveitados; a instalação é idempotente.");
        report = b.ToString();
    }

    private static Material MakeMaterial(string filename, Color color, float metallic = 0f, float smooth = .4f)
    {
        string path = Generated + "/" + filename + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (!shader) shader = Shader.Find("Standard");
        if (!shader) shader = Shader.Find("Unlit/Color");
        if (!shader) throw new InvalidOperationException("Shader adequado ausente para criar material do pote");
        m = new Material(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    private static Mesh BowlMesh()
    {
        string path = Generated + "/SR31_BowlMesh.asset";
        Mesh saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (saved) return saved;
        // Perfil fechado com base, borda arredondada e cavidade interna.
        float[] radii = { .015f, .20f, .255f, .288f, .3f, .295f, .273f, .247f, .215f, .015f };
        float[] heights = { .007f, .007f, .021f, .069f, .082f, .095f, .102f, .070f, .032f, .031f };
        const int segments = 32;
        Vector3[] vertices = new Vector3[radii.Length * segments];
        Vector2[] uv = new Vector2[vertices.Length];
        var triangles = new List<int>();
        for (int j = 0; j < radii.Length; j++)
            for (int i = 0; i < segments; i++)
            {
                float a = (float)(i * 2.0 * Math.PI / segments);
                int at = j * segments + i;
                vertices[at] = new Vector3(Mathf.Cos(a) * radii[j], heights[j], Mathf.Sin(a) * radii[j]);
                uv[at] = new Vector2((float)i / segments, (float)j / (radii.Length - 1));
            }
        for (int j = 0; j < radii.Length - 1; j++)
            for (int i = 0; i < segments; i++)
            {
                int next = (i + 1) % segments;
                int a = j * segments + i, b = j * segments + next;
                int c = (j + 1) * segments + i, d = (j + 1) * segments + next;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
        Mesh mesh = new Mesh { name = "SR31_BowlMesh" };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.triangles = triangles.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);
        return mesh;
    }

    private static GameObject NewObject(string name, Transform parent)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Criar elemento V31: " + name);
        go.transform.SetParent(parent, false);
        return go;
    }
    private static GameObject MakePrimitive(string name, PrimitiveType type, Transform parent,
        Vector3 worldPosition, Vector3 scale, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Undo.RegisterCreatedObjectUndo(go, "Criar detalhe V31");
        go.transform.SetParent(parent, false);
        go.transform.position = worldPosition;
        go.transform.localScale = scale;
        Collider collider = go.GetComponent<Collider>();
        if (collider) Undo.DestroyObjectImmediate(collider);
        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer) renderer.sharedMaterial = material;
        return go;
    }

    private static GameObject CreateBowl(string name, SR31BowlKind kind, Transform parent)
    {
        // Na ausência de pote original, criamos o novo como objeto-raiz da cena
        // para não herdarmos escala/rotação não uniformes da casinha.
        GameObject go = NewObject(name, null);
        SceneManager.MoveGameObjectToScene(go, SceneManager.GetActiveScene());
        GameObject shell = NewObject("SR31_Casca", go.transform);
        MeshFilter f = Undo.AddComponent<MeshFilter>(shell);
        f.sharedMesh = BowlMesh();
        MeshRenderer r = Undo.AddComponent<MeshRenderer>(shell);
        r.sharedMaterial = MakeMaterial(kind == SR31BowlKind.Water ? "Tigela_Azul" : "Tigela_Vermelha",
            kind == SR31BowlKind.Water ? new Color(.14f, .42f, .72f) : new Color(.73f, .26f, .20f), .10f, .60f);
        return go;
    }

    private static float GroundY(Vector3 planned, Transform doghouse)
    {
        float fallback = doghouse ? RenderBounds(doghouse, false).min.y + .02f : planned.y;
        Transform floor = FindChildRecursive(doghouse, "PisoInterno");
        if (floor)
        {
            Renderer r = floor.GetComponent<Renderer>();
            if (r) fallback = r.bounds.max.y;
        }
        RaycastHit[] hits = Physics.RaycastAll(new Vector3(planned.x, fallback + 2f, planned.z),
            Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore);
        float closest = float.MaxValue;
        foreach (RaycastHit h in hits)
        {
            if (h.normal.y < .75f || Mathf.Abs(h.point.y - fallback) > .55f) continue;
            if (h.collider && (h.collider.name.StartsWith("Pote_") ||
                h.collider.GetComponentInParent<SR31Bowl>())) continue;
            float d = Mathf.Abs(h.point.y - fallback);
            if (d < closest) { closest = d; fallback = h.point.y; }
        }
        return fallback;
    }

    private static void BowlsPlacement(Transform doghouse, float front, float side,
        out Vector3 water, out Vector3 food)
    {
        Bounds bounds = RenderBounds(doghouse, false);
        Transform left = FindChildRecursive(doghouse, "FrenteEsquerda");
        Transform right = FindChildRecursive(doghouse, "FrenteDireita");
        Transform back = FindChildRecursive(doghouse, "ParedeTraseira");
        Vector3 facing;
        Vector3 frontCenter;
        float houseWidth = Mathf.Clamp(Mathf.Max(bounds.size.x, bounds.size.z), .85f, 2.5f);
        if (left && right)
        {
            Renderer lr = left.GetComponent<Renderer>();
            Renderer rr = right.GetComponent<Renderer>();
            Vector3 a = lr ? lr.bounds.center : left.position;
            Vector3 b = rr ? rr.bounds.center : right.position;
            frontCenter = (a + b) * .5f;
            houseWidth = Mathf.Clamp(Vector3.Distance(a, b) + .4f, .9f, 2.1f);
            facing = back ? frontCenter - back.position : frontCenter - bounds.center;
        }
        else
        {
            frontCenter = bounds.center;
            facing = doghouse.forward;
        }
        facing.y = 0f;
        if (facing.sqrMagnitude < .01f) facing = doghouse.forward;
        facing.y = 0f;
        if (facing.sqrMagnitude < .01f) facing = Vector3.forward;
        facing.Normalize();
        Vector3 horizontalRight = Vector3.Cross(Vector3.up, facing).normalized;
        // Ambos colocados do mesmo lado EXTERNO da casinha, um perto do outro.
        Vector3 sidePoint = frontCenter + horizontalRight * (houseWidth * .5f + side);
        water = sidePoint + facing * front;
        food = sidePoint + facing * (front + .42f);
        water.y = GroundY(water, doghouse);
        food.y = GroundY(food, doghouse);
    }

    private static void AlignBowl(GameObject o, Vector3 planned)
    {
        // Preserva prefab e escala original. Eleva até sua borda inferior
        // repousar sobre o piso, mesmo que pivot da malha esteja deslocado.
        Undo.RecordObject(o.transform, "Reposicionar pote ao lado da casinha");
        Bounds shell = RenderBounds(o.transform, false);
        o.transform.position += planned - new Vector3(shell.center.x, shell.min.y, shell.center.z);
        EditorUtility.SetDirty(o.transform);
    }

    private static void FillBowl(GameObject o, SR31BowlKind kind)
    {
        Transform group = FindChildRecursive(o.transform,
            kind == SR31BowlKind.Water ? "SR31_ConteudoAgua" : "SR31_ConteudoRacao");
        if (group) return; // reinstalação NÃO duplica água nem ração
        Bounds shell = RenderBounds(o.transform, false);
        float radius = Mathf.Clamp(Mathf.Min(shell.size.x, shell.size.z) * .39f, .12f, .245f);
        Vector3 center = shell.center;
        center.y = shell.max.y - Mathf.Clamp(shell.size.y * .29f, .023f, .045f);
        GameObject g = NewObject(kind == SR31BowlKind.Water ?
            "SR31_ConteudoAgua" : "SR31_ConteudoRacao", o.transform);
        g.transform.position = center;
        if (kind == SR31BowlKind.Water)
        {
            var water = MakeMaterial("Agua_Cheia", new Color(.14f, .69f, .87f), .16f, .86f);
            // O cilindro padrão tem diâmetro 1 e altura 2.
            MakePrimitive("SR31_NivelCheio", PrimitiveType.Cylinder, g.transform,
                center, new Vector3(radius * 2f, .008f, radius * 2f), water);
            Material glint = MakeMaterial("Reflexo_Agua", new Color(.57f, .89f, .96f), .1f, .95f);
            for (int i = 0; i < 3; i++)
            {
                GameObject shine = MakePrimitive("SR31_Reflexo_" + i, PrimitiveType.Sphere,
                    g.transform, center + new Vector3((i - 1) * radius * .42f, .013f,
                    (i % 2 == 0 ? .32f : -.17f) * radius),
                    new Vector3(radius * .42f, .0035f, radius * .10f), glint);
                shine.transform.rotation = Quaternion.Euler(0f, (i * 37f) % 180f, 0f);
            }
        }
        else
        {
            Material baseMat = MakeMaterial("Racao_Base", new Color(.58f, .34f, .18f), 0f, .23f);
            Material dark = MakeMaterial("Racao_Escura", new Color(.43f, .25f, .12f), 0f, .19f);
            Material light = MakeMaterial("Racao_Clara", new Color(.71f, .46f, .25f), 0f, .18f);
            MakePrimitive("SR31_Racao_Cheia", PrimitiveType.Cylinder, g.transform,
                center - Vector3.up * .004f,
                new Vector3(radius * 2f, .008f, radius * 2f), baseMat);
            var rng = new System.Random(31031);
            for (int i = 0; i < 32; i++)
            {
                double angle = rng.NextDouble() * Math.PI * 2.0;
                float r = radius * .84f * Mathf.Sqrt((float)rng.NextDouble());
                Vector3 point = center + new Vector3(Mathf.Cos((float)angle) * r,
                    .018f + .004f * (float)rng.NextDouble(), Mathf.Sin((float)angle) * r);
                float size = radius * (.20f + .07f * (float)rng.NextDouble());
                GameObject kibble = MakePrimitive("SR31_Grão_" + (i + 1).ToString("00"),
                    PrimitiveType.Sphere, g.transform, point,
                    new Vector3(size, size * .60f, size * .85f), i % 3 == 0 ? light : i % 3 == 1 ? dark : baseMat);
                kibble.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 180f, 0f);
            }
        }
    }

    private static SR31Bowl ConfigureBowl(GameObject go, SR31BowlKind type,
        AudioClip clip, float range)
    {
        SR31Bowl comp = go.GetComponent<SR31Bowl>();
        if (!comp) comp = Undo.AddComponent<SR31Bowl>(go);
        Undo.RecordObject(comp, "Configurar pote V31");
        comp.kind = type;
        comp.alwaysFull = true;
        comp.interactionRange = range;
        comp.maximumFootHeightDifference = .65f;
        comp.useSound = clip;
        comp.cooldown = 0.85f;
        AudioSource source = go.GetComponent<AudioSource>();
        if (!source) source = Undo.AddComponent<AudioSource>(go);
        Undo.RecordObject(source, "Configurar efeito 3D pote V31");
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = .68f;
        source.minDistance = 0.65f;
        source.maxDistance = 9f;
        source.rolloffMode = AudioRolloffMode.Linear;
        comp.soundSource = source;
        Transform anchor = FindChildRecursive(go.transform, "SR31_PontoInteracao");
        if (!anchor) anchor = NewObject("SR31_PontoInteracao", go.transform).transform;
        Undo.RecordObject(anchor, "Configurar ponto de interação V31");
        Bounds b = RenderBounds(go.transform, false);
        anchor.position = new Vector3(b.center.x, b.max.y + .02f, b.center.z);
        comp.interactionAnchor = anchor;
        EditorUtility.SetDirty(comp);
        EditorUtility.SetDirty(source);
        return comp;
    }

    private void Install()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Instalação bloqueada: PARE o Play e abra uma cena jogável SALVA."; return; }
        Resolve();
        if (!house || !scooby || !health || health.GetType().Name != "ScoobyVida")
        { report = "Instalação bloqueada: casinha, Scooby e ScoobyVida original precisam estar na cena."; return; }
        AudioClip sWater = AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + "/SR31_Scooby_BebendoAgua.wav");
        AudioClip sFood = AssetDatabase.LoadAssetAtPath<AudioClip>(Audio + "/SR31_Scooby_ComendoRacao.wav");
        if (!sWater || !sFood)
        { report = "Instalação bloqueada: WAV de beber e/ou comer não foram importados. Extraia o ZIP inteiro em Assets/."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(SceneBackups);
        string prefix = SceneBackups + "/" + Path.GetFileNameWithoutExtension(scene.path) +
            "_ANTES_POTES_V31_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string backup = prefix + ".unity";
        int seq = 1;
        while (File.Exists(backup)) backup = prefix + "_" + (seq++) + ".unity";
        try { File.Copy(scene.path, backup); AssetDatabase.ImportAsset(backup); }
        catch (Exception ex) { report = "Não foi possível criar backup: " + ex.Message; return; }
        try
        {
            Directory.CreateDirectory(Generated);
            AssetDatabase.Refresh();
            bool originalWater = waterObject != null, originalFood = foodObject != null;
            if (!waterObject) waterObject = CreateBowl("Pote_Agua", SR31BowlKind.Water, house);
            if (!foodObject) foodObject = CreateBowl("Pote_Racao", SR31BowlKind.Food, house);
            if (placeByDoghouse)
            {
                Vector3 w, f;
                BowlsPlacement(house, frontOffset, sideOffset, out w, out f);
                // Até na cena que já tem os potes, alinha o posicionamento externo.
                AlignBowl(waterObject, w);
                AlignBowl(foodObject, f);
            }
            FillBowl(waterObject, SR31BowlKind.Water);
            FillBowl(foodObject, SR31BowlKind.Food);
            SR31Bowl waterComp = ConfigureBowl(waterObject, SR31BowlKind.Water, sWater, interactionDistance);
            SR31Bowl foodComp = ConfigureBowl(foodObject, SR31BowlKind.Food, sFood, interactionDistance);
            SR31BowlInteraction controller = scooby.GetComponent<SR31BowlInteraction>();
            if (!controller) controller = Undo.AddComponent<SR31BowlInteraction>(scooby.gameObject);
            Undo.RecordObject(controller, "Vincular potes, HUD e ScoobyVida");
            controller.scooby = scooby;
            controller.scoobyVida = health;
            controller.water = waterComp;
            controller.food = foodComp;
            controller.hud = hud;
            controller.promptPriority = 90;
            controller.customHealMethod = manualHealMethod;
            controller.enablePrompt = hud != null;
            EditorUtility.SetDirty(controller);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report = "V31 INSTALADA EM " + scene.name + "\nBackup: " + backup +
                "\nPote água (existia antes): " + originalWater + " | " + Pos(waterObject.transform) +
                "\nPote ração (existia antes): " + originalFood + " | " + Pos(foodObject.transform) +
                "\nÁgua e ração: cheias permanentemente; consumo repetível\n" +
                "Sons WAV: Beber=" + sWater.name + " / Comer=" + sFood.name +
                "\nInteração: G na proximidade de UM pote por vez, distância " + interactionDistance.ToString("F2") + " m" +
                "\nHUD V27: " + (hud ? "AVISO CONTEXTUAL G" : "AUSENTE - G ainda executa cura/áudio") +
                "\nCura: " + SR31HealingAdapter.Diagnose(health) +
                "\nMétodos disponíveis: " + SR31HealingAdapter.CandidateHealMethods(health) +
                "\nCura provável: " + (SR31HealingAdapter.CanHeal(health) ? "SIM" : "NÃO: conferir ScoobyVida.cs") +
                "\nA física, IA, câmera e scripts originais não foram alterados. TESTE no Play.";
        }
        catch (Exception e)
        {
            report = "FALHA V31 (backup preservado): " + e;
            Debug.LogException(e);
        }
    }

    private void Validate()
    {
        Resolve();
        if (!EditorApplication.isPlaying) { report = "Entre em Play para validar cura, G e áudios."; return; }
        SR31BowlInteraction c = scooby ? scooby.GetComponent<SR31BowlInteraction>() : null;
        if (!c) { report = "Não encontrei SR31BowlInteraction em Scooby; reinstale na cena correta."; return; }
        report = "VALIDAÇÃO V31 (PLAY)\n" +
            "Jogador: " + ObjectName(scooby) + "\n" +
            "Próximo pote: " + c.SelectedBowl + "\n" +
            "G: " + c.InputStatus + "\n" +
            "Última cura: " + c.HealingStatus + "\n" +
            "API de vida: " + SR31HealingAdapter.Diagnose(c.scoobyVida) + "\n" +
            "Total de usos água: " + (c.water ? c.water.Uses : 0) + "\n" +
            "Total de usos ração: " + (c.food ? c.food.Uses : 0) + "\n" +
            "Cura só é confirmada pelo ScoobyVida original (não foi criada outra barra).";
    }

    private void FrameBowls()
    {
        Resolve();
        if (!waterObject && !foodObject) { report = "Não há potes encontrados para localizar."; return; }
        GameObject go = waterObject ? waterObject : foodObject;
        Selection.activeGameObject = go;
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.FrameSelected();
        report = "Pote selecionado: " + go.name + ". Ajuste a posição no Inspector se necessário.";
    }
}
#endif
