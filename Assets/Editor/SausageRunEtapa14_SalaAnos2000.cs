using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 14:
/// recria a sala com leitura mais natural de sala de estar dos anos 2000,
/// reorganizando moveis e percursos aereos. Os percursos passam por moveis,
/// prateleiras presas a parede, estantes e rampas limpas, em vez de blocos soltos.
/// </summary>
public static class SausageRunEtapa14_SalaAnos2000
{
    private const string RootName = "SausageRun_Prototipo";
    private const string DesafioName = "07_Desafio_Biscoitos";
    private const string GroupName = "14_SalaDeEstar_Anos2000_RotasNaturais";
    private const string ScenesFolder = "Assets/_SausageRun3D/Scenes";
    private const string MaterialsFolder = "Assets/_SausageRun3D/Materials";

    private static readonly List<Collider> climbables = new List<Collider>();

    [MenuItem("Sausage Run/14 - Sala de estar anos 2000 e rotas naturais")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Etapa 14", "Saia do modo Play antes de aplicar.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject root = GameObject.Find(RootName);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject navGO = GameObject.Find("Sala_NavMesh");
        Transform desafioRoot = root ? root.transform.Find(DesafioName) : null;
        DesafioBiscoitos desafio = desafioRoot ? desafioRoot.GetComponent<DesafioBiscoitos>() : null;
        ScoobyEscalada escalada = scooby ? scooby.GetComponent<ScoobyEscalada>() : null;
        ScoobyVida vida = scooby ? scooby.GetComponent<ScoobyVida>() : null;
        NavMeshSurface nav = navGO ? navGO.GetComponent<NavMeshSurface>() : null;

        if (string.IsNullOrEmpty(scene.path) || root == null || desafioRoot == null || desafio == null ||
            desafio.biscoitos == null || desafio.biscoitos.Length != 5 || escalada == null || nav == null)
        {
            EditorUtility.DisplayDialog("Etapa 14", "Abra a cena Sala com as etapas anteriores aplicadas.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run - Etapa 14",
            "Aplicar uma versao mais natural da sala?\n\n" +
            "• reorganiza os moveis como sala de estar dos anos 2000\n" +
            "• cria rotas aereas apoiadas em moveis reais, estantes, prateleiras e rampas\n" +
            "• remove a sensacao de retangulos jogados na fase\n" +
            "• mantem dano de queda e cura por biscoito\n\n" +
            "Um backup da cena sera criado.", "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(ScenesFolder + "/Sala_BACKUP_AntesEtapa14.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Etapa 14", "Nao foi possivel salvar o backup.", "OK");
            return;
        }

        try
        {
            if (vida == null) vida = Undo.AddComponent<ScoobyVida>(scooby);
            vida.coracoesMaximos = 10;
            vida.curaPorBiscoito = 3;
            vida.alturaMinimaParaDano = 1.8f;
            vida.metrosPorCoracaoExtra = 0.75f;
            EditorUtility.SetDirty(vida);
            desafio.vidaScooby = vida;
            EditorUtility.SetDirty(desafio);

            DisableIfExists(desafioRoot, "09_Percursos_Pendurados");
            DisableIfExists(desafioRoot, "10_Percursos_Parede_Rampas");
            DisableIfExists(desafioRoot, "11_Percursos_Penduraveis_Rampas_Dano");
            DisableIfExists(desafioRoot, "12_Prateleiras_Limpas_Conforme_Esboco");
            DisableIfExists(desafioRoot, "13_Percursos_Aereos_Largos");

            Transform old = root.transform.Find(GroupName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

            // Esconde o grupo antigo de moveis simples para evitar mistura visual.
            DisableIfExists(root.transform, "04_Moveis_e_obstaculos");

            climbables.Clear();
            Transform group = NewGroup(GroupName, root.transform);
            Transform furniture = NewGroup("01_Moveis_Base", group);
            Transform routes = NewGroup("02_Rotas_Aereas", group);
            Transform decor = NewGroup("03_Detalhes", group);

            Material wallWood = Mat("14_MadeiraClara", new Color(.76f, .60f, .42f));
            Material darkWood = Mat("14_MadeiraEscura", new Color(.38f, .28f, .21f));
            Material fabricGreen = Mat("14_TecidoVerde", new Color(.29f, .43f, .31f));
            Material fabricBlue = Mat("14_TecidoAzul", new Color(.29f, .40f, .53f));
            Material beige = Mat("14_Bege", new Color(.84f, .79f, .71f));
            Material black = Mat("14_Preto", new Color(.16f, .16f, .17f));
            Material metal = Mat("14_Metal", new Color(.60f, .62f, .67f));
            Material mustard = Mat("14_Mostarda", new Color(.79f, .64f, .33f));
            Material rugMat = Mat("14_Tapete", new Color(.47f, .41f, .56f));
            Material cream = Mat("14_Creme", new Color(.90f, .88f, .82f));

            BuildLivingRoomBase(furniture, decor, wallWood, darkWood, fabricGreen, fabricBlue, beige, black, metal, rugMat, cream);

            Vector3 b1 = BuildLeftSofaRoute(routes, wallWood, darkWood, mustard, fabricGreen);
            Vector3 b2 = BuildRightSideboardRoute(routes, wallWood, darkWood, mustard, beige);
            Vector3 b3 = BuildBackBookcaseRoute(routes, wallWood, darkWood, mustard, fabricBlue);
            Vector3 b4 = BuildTvWallRoute(routes, wallWood, darkWood, mustard, black);

            // Mantem o biscoito do desafio do sofa fechado (indice 0) como o usuario pediu anteriormente.
            MoveBiscuit(desafio.biscoitos[1], b1, "rota do sofa para estante da esquerda");
            MoveBiscuit(desafio.biscoitos[2], b2, "rota do aparador da direita");
            MoveBiscuit(desafio.biscoitos[3], b3, "rota da estante do fundo");
            MoveBiscuit(desafio.biscoitos[4], b4, "rota da parede da TV");

            UpdateClimbables(escalada);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            try { nav.BuildNavMesh(); } catch (Exception ex) { Debug.LogWarning("Etapa 14: refaca o Bake da NavMesh se necessario. " + ex.Message); }
            EditorSceneManager.SaveScene(scene);

            Selection.activeGameObject = group.gameObject;
            EditorGUIUtility.PingObject(group.gameObject);
            EditorUtility.DisplayDialog("Etapa 14 aplicada",
                "A sala foi reorganizada para parecer mais uma sala de estar.\n\n" +
                "Agora os percursos aereos passam por moveis reais, prateleiras presas a parede, estantes e rampas, em vez de blocos soltos.\n\n" +
                "Backup salvo em:\n" + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 14 falhou. Backup: " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Etapa 14", "Ocorreu um erro. Veja o Console. Backup salvo em:\n" + backup, "OK");
        }
    }

    private static void BuildLivingRoomBase(Transform furniture, Transform decor, Material wood, Material darkWood, Material fabricGreen, Material fabricBlue, Material beige, Material black, Material metal, Material rugMat, Material cream)
    {
        // Tapete e mesa de centro centrais.
        Box("Tapete_Sala", furniture, 0.10f, 0.02f, 0.85f, 4.40f, 0.04f, 3.20f, rugMat, true, false);
        Box("MesaCentro_Tampo", furniture, 0.20f, 0.42f, 0.80f, 1.70f, 0.10f, 0.90f, darkWood, true, true);
        CreateTableLegs(furniture, "MesaCentro", 0.20f, 0.20f, 0.80f, 1.55f, 0.36f, 0.75f, black);

        // Sofa principal na parede esquerda.
        CreateSofa(furniture, "Sofa_Principal", -6.90f, 0.28f, 0.80f, 1.20f, 0.56f, 3.20f, fabricGreen, darkWood);
        Box("Pufe_Sofa", furniture, -5.60f, 0.22f, -0.55f, 0.80f, 0.44f, 0.80f, beige, true, true);
        Box("Mesa_Lateral_Sofa", furniture, -5.65f, 0.33f, 2.55f, 0.60f, 0.66f, 0.60f, darkWood, true, true);

        // Estante canto esquerdo/fundo.
        CreateBookcase(furniture, "Estante_CantoEsquerdo", -7.45f, 1.25f, 4.90f, 0.85f, 2.50f, 1.35f, wood, darkWood, 4, true);

        // Parede direita: aparador + vitrine.
        CreateSideboard(furniture, "Aparador_Direita", 7.25f, 0.52f, 0.95f, 0.90f, 1.04f, 2.10f, wood, darkWood, true);
        Box("Banco_Direita", furniture, 6.05f, 0.24f, 0.20f, 0.90f, 0.48f, 0.75f, beige, true, true);
        CreateDisplayCabinet(furniture, "Vitrine_Direita", 7.30f, 1.30f, 4.80f, 0.90f, 2.60f, 1.20f, wood, darkWood, true);

        // Parede do fundo: poltrona + estantes.
        CreateArmchair(furniture, "Poltrona_Fundo", -2.95f, 0.26f, 6.20f, 1.10f, 0.52f, 1.05f, fabricBlue, darkWood);
        Box("MesaLateral_Fundo", furniture, -1.60f, 0.32f, 6.35f, 0.70f, 0.64f, 0.70f, darkWood, true, true);
        CreateLowBookcase(furniture, "Estante_Baixa_Fundo", 0.30f, 0.65f, 7.45f, 2.20f, 1.30f, 0.62f, wood, darkWood, true);
        CreateBookcase(furniture, "Estante_Alta_Fundo", 3.20f, 1.30f, 7.45f, 1.00f, 2.60f, 0.72f, wood, darkWood, 4, true);

        // Parede frontal / TV.
        Box("Banco_TV_Acesso", furniture, 0.55f, 0.22f, -1.95f, 0.90f, 0.44f, 0.75f, beige, true, true);
        CreateTvRack(furniture, "Rack_TV", 2.10f, 0.52f, -2.85f, 2.30f, 1.04f, 0.70f, wood, darkWood, black, true);
        CreateSpeaker(furniture, "CaixaSom_Frontal", 4.50f, 0.72f, -2.82f, 0.55f, 1.44f, 0.55f, black, true);

        // Detalhes anos 2000.
        CreateFloorLamp(decor, "Luminaria_Canto", -4.80f, 0.00f, 5.85f, metal, cream);
        Box("Quadro_Frontal", decor, 5.40f, 1.75f, -3.22f, 1.80f, 0.06f, 0.90f, beige, false, false);
        Box("Quadro_Direita", decor, 8.42f, 1.78f, 2.30f, 0.06f, 0.90f, 1.60f, beige, false, false);
        Box("Quadro_Esquerda", decor, -8.42f, 1.75f, 2.15f, 0.06f, 0.85f, 1.55f, beige, false, false);
    }

    private static Vector3 BuildLeftSofaRoute(Transform routes, Material wood, Material darkWood, Material rampMat, Material fabric)
    {
        Transform g = NewGroup("01_Rota_Sofa_EstanteEsquerda", routes);
        // Subida: pufe -> sofa assento -> encosto -> prateleiras parede esquerda -> estante -> rampa -> plataforma final.
        CreateWallShelfX(g, "L_Shelf1", -8.44f, 1.82f, 1.20f, 1.55f, 0.46f, wood, false, 0.90f, out BordaPenduravel s1);
        CreateWallShelfX(g, "L_Shelf2", -8.44f, 2.04f, 2.95f, 1.55f, 0.46f, wood, true, 1.25f, out BordaPenduravel s2);
        ConnectPairBidirectional(s1, s2, 1.55f);

        // Topo de estante para caminhar.
        Box("L_Plataforma_Estante", g, -7.45f, 2.32f, 4.90f, 0.98f, 0.12f, 1.30f, darkWood, true, true);
        RampZ(g, "L_Rampa_Final", -7.10f, 2.46f, 5.72f, 0.82f, 0.10f, 1.55f, -18f, rampMat);
        Box("L_Plataforma_Final", g, -6.80f, 2.75f, 6.70f, 1.15f, 0.12f, 0.85f, wood, true, true);
        return new Vector3(-6.80f, 2.86f, 6.70f);
    }

    private static Vector3 BuildRightSideboardRoute(Transform routes, Material wood, Material darkWood, Material rampMat, Material beige)
    {
        Transform g = NewGroup("02_Rota_Aparador_Direito", routes);
        CreateWallShelfX(g, "R_Shelf1", 8.44f, 1.82f, 1.55f, 1.60f, 0.46f, wood, false, 0.95f, out BordaPenduravel s1);
        CreateWallShelfX(g, "R_Shelf2", 8.44f, 2.04f, 3.25f, 1.60f, 0.46f, wood, true, 1.25f, out BordaPenduravel s2);
        ConnectPairBidirectional(s1, s2, 1.55f);

        Box("R_Plataforma_Vitrine", g, 7.30f, 2.42f, 4.80f, 0.98f, 0.12f, 1.20f, darkWood, true, true);
        RampZ(g, "R_Rampa_Final", 6.98f, 2.55f, 5.55f, 0.82f, 0.10f, 1.55f, -18f, rampMat);
        Box("R_Plataforma_Final", g, 6.72f, 2.85f, 6.55f, 1.20f, 0.12f, 0.85f, wood, true, true);
        return new Vector3(6.72f, 2.96f, 6.55f);
    }

    private static Vector3 BuildBackBookcaseRoute(Transform routes, Material wood, Material darkWood, Material rampMat, Material fabricBlue)
    {
        Transform g = NewGroup("03_Rota_Estante_Fundo", routes);
        CreateWallShelfZ(g, "B_Shelf1", -0.35f, 8.44f, 1.84f, 1.60f, 0.46f, wood, false, 0.95f, out BordaPenduravel s1);
        CreateWallShelfZ(g, "B_Shelf2", 1.55f, 8.44f, 2.06f, 1.60f, 0.46f, wood, true, 1.28f, out BordaPenduravel s2);
        ConnectPairBidirectional(s1, s2, 1.65f);

        Box("B_Plataforma_EstanteAlta", g, 3.20f, 2.42f, 7.45f, 1.05f, 0.12f, 0.72f, darkWood, true, true);
        RampX(g, "B_Rampa_Final", 4.12f, 2.56f, 7.12f, 1.60f, 0.10f, 0.82f, 18f, rampMat);
        Box("B_Plataforma_Final", g, 5.28f, 2.85f, 7.08f, 1.20f, 0.12f, 0.86f, wood, true, true);
        return new Vector3(5.28f, 2.96f, 7.08f);
    }

    private static Vector3 BuildTvWallRoute(Transform routes, Material wood, Material darkWood, Material rampMat, Material black)
    {
        Transform g = NewGroup("04_Rota_Parede_TV", routes);
        CreateWallShelfZ(g, "F_Shelf1", 1.10f, -3.22f, 1.84f, 1.55f, 0.46f, wood, false, 0.95f, out BordaPenduravel s1);
        CreateWallShelfZ(g, "F_Shelf2", 2.95f, -3.22f, 2.06f, 1.55f, 0.46f, wood, true, 1.28f, out BordaPenduravel s2);
        ConnectPairBidirectional(s1, s2, 1.60f);

        Box("F_Plataforma_CaixaSom", g, 4.50f, 2.12f, -2.82f, 0.62f, 0.12f, 0.60f, darkWood, true, true);
        RampX(g, "F_Rampa_Final", 5.45f, 2.32f, -2.82f, 1.55f, 0.10f, 0.82f, 18f, rampMat);
        Box("F_Plataforma_Final", g, 6.55f, 2.65f, -2.82f, 1.20f, 0.12f, 0.86f, wood, true, true);
        return new Vector3(6.55f, 2.76f, -2.82f);
    }

    private static void UpdateClimbables(ScoobyEscalada escalada)
    {
        SerializedObject so = new SerializedObject(escalada);
        SerializedProperty extras = so.FindProperty("objetosEscalaveisExtras");
        if (extras == null || !extras.isArray)
            throw new InvalidOperationException("ScoobyEscalada precisa da lista objetosEscalaveisExtras.");

        List<Collider> active = new List<Collider>();
        for (int i = 0; i < extras.arraySize; i++)
        {
            Collider c = extras.GetArrayElementAtIndex(i).objectReferenceValue as Collider;
            if (c != null && c.enabled && c.gameObject.activeInHierarchy && !active.Contains(c))
                active.Add(c);
        }
        foreach (Collider c in climbables)
            if (c != null && !active.Contains(c)) active.Add(c);

        extras.arraySize = active.Count;
        for (int i = 0; i < active.Count; i++)
            extras.GetArrayElementAtIndex(i).objectReferenceValue = active[i];
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(escalada);
    }

    private static void MoveBiscuit(BiscoitoColetavel biscuit, Vector3 pos, string description)
    {
        if (biscuit == null) return;
        Undo.RecordObject(biscuit.transform, "Mover biscoito etapa 14");
        biscuit.transform.position = pos;
        Undo.RecordObject(biscuit, "Atualizar descricao biscoito etapa 14");
        biscuit.nomeDesafio = description;
        biscuit.distanciaDeColeta = 0.55f;
        EditorUtility.SetDirty(biscuit.transform);
        EditorUtility.SetDirty(biscuit);
    }

    // ---------- furniture builders ----------

    private static void CreateSofa(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material fabric, Material baseMat)
    {
        Box(name + "_Assento", parent, x, y, z, sx, sy, sz, fabric, true, true);
        Box(name + "_Encosto", parent, x - 0.34f, y + 0.34f, z, 0.18f, 0.68f, sz, fabric, true, true);
        Box(name + "_Braco1", parent, x, y + 0.14f, z - sz * 0.5f + 0.12f, sx, 0.44f, 0.24f, baseMat, true, true);
        Box(name + "_Braco2", parent, x, y + 0.14f, z + sz * 0.5f - 0.12f, sx, 0.44f, 0.24f, baseMat, true, true);
    }

    private static void CreateArmchair(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material fabric, Material wood)
    {
        Box(name + "_Assento", parent, x, y, z, sx, sy, sz, fabric, true, true);
        Box(name + "_Encosto", parent, x, y + 0.36f, z + 0.30f, sx, 0.72f, 0.18f, fabric, true, true);
        Box(name + "_BracoE", parent, x - 0.36f, y + 0.10f, z, 0.18f, 0.36f, sz, wood, true, true);
        Box(name + "_BracoD", parent, x + 0.36f, y + 0.10f, z, 0.18f, 0.36f, sz, wood, true, true);
    }

    private static void CreateTvRack(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material darkWood, Material black, bool climbable)
    {
        Box(name + "_Corpo", parent, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", parent, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, darkWood, true, climbable);
        Box(name + "_TV_Base", parent, x, y + sy + 0.30f, z, 0.18f, 0.60f, 0.16f, black, true, false);
        Box(name + "_TV_Tela", parent, x, y + sy + 0.78f, z, 1.35f, 0.78f, 0.10f, black, true, false);
    }

    private static void CreateSideboard(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material darkWood, bool climbable)
    {
        Box(name + "_Corpo", parent, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", parent, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, darkWood, true, climbable);
        Box(name + "_PortaA", parent, x, y, z - sz * 0.20f, sx + 0.02f, sy * 0.74f, sz * 0.32f, wood, true, false);
        Box(name + "_PortaB", parent, x, y, z + sz * 0.20f, sx + 0.02f, sy * 0.74f, sz * 0.32f, wood, true, false);
    }

    private static void CreateDisplayCabinet(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material darkWood, bool climbable)
    {
        Box(name + "_Corpo", parent, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", parent, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, darkWood, true, climbable);
        Box(name + "_VidroFake", parent, x, y + 0.15f, z, sx + 0.01f, sy * 0.70f, sz * 0.68f, darkWood, true, false);
    }

    private static void CreateLowBookcase(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material darkWood, bool climbable)
    {
        Box(name + "_Corpo", parent, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", parent, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, darkWood, true, climbable);
        Box(name + "_DivA", parent, x - 0.52f, y, z, 0.08f, sy * 0.85f, sz, darkWood, true, false);
        Box(name + "_DivB", parent, x + 0.52f, y, z, 0.08f, sy * 0.85f, sz, darkWood, true, false);
    }

    private static void CreateBookcase(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material darkWood, int shelves, bool climbable)
    {
        Box(name + "_Corpo", parent, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", parent, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, darkWood, true, climbable);
        Box(name + "_LadoE", parent, x - sx * 0.5f + 0.06f, y, z, 0.12f, sy, sz, darkWood, true, false);
        Box(name + "_LadoD", parent, x + sx * 0.5f - 0.06f, y, z, 0.12f, sy, sz, darkWood, true, false);
        for (int i = 0; i < shelves; i++)
        {
            float yy = y - sy * 0.35f + i * (sy * 0.22f);
            Box(name + "_Prat_" + i, parent, x, yy, z, sx - 0.14f, 0.08f, sz - 0.04f, darkWood, true, false);
        }
    }

    private static void CreateSpeaker(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, Material black, bool climbable)
    {
        Box(name, parent, x, y, z, sx, sy, sz, black, true, climbable);
    }

    private static void CreateFloorLamp(Transform parent, string name, float x, float y, float z, Material metal, Material cream)
    {
        Box(name + "_Base", parent, x, y + 0.05f, z, 0.40f, 0.10f, 0.40f, metal, true, false);
        Box(name + "_Haste", parent, x, y + 0.95f, z, 0.08f, 1.90f, 0.08f, metal, true, false);
        Box(name + "_Cupula", parent, x, y + 2.00f, z, 0.50f, 0.34f, 0.50f, cream, true, false);
    }

    // ---------- route pieces ----------

    private static void CreateWallShelfX(Transform parent, string name, float x, float topY, float z, float lengthZ, float depthX, Material mat, bool canClimbUp, float minOrigin, out BordaPenduravel edge)
    {
        GameObject shelf = Box(name, parent, x, topY - 0.06f, z, depthX, 0.12f, lengthZ, mat, true, false);
        Box(name + "_Suporte1", parent, x + (x < 0 ? 0.12f : -0.12f), topY - 0.18f, z - lengthZ * 0.24f, 0.10f, 0.22f, 0.10f, mat, true, false);
        Box(name + "_Suporte2", parent, x + (x < 0 ? 0.12f : -0.12f), topY - 0.18f, z + lengthZ * 0.24f, 0.10f, 0.22f, 0.10f, mat, true, false);
        edge = shelf.AddComponent<BordaPenduravel>();
        edge.permiteSubir = canClimbUp;
        edge.alturaMinimaOrigem = minOrigin;
        edge.distanciaMaxima = 0.78f;
    }

    private static void CreateWallShelfZ(Transform parent, string name, float x, float z, float topY, float lengthX, float depthZ, Material mat, bool canClimbUp, float minOrigin, out BordaPenduravel edge)
    {
        GameObject shelf = Box(name, parent, x, topY - 0.06f, z, lengthX, 0.12f, depthZ, mat, true, false);
        Box(name + "_Suporte1", parent, x - lengthX * 0.24f, topY - 0.18f, z + (z < 0 ? 0.12f : -0.12f), 0.10f, 0.22f, 0.10f, mat, true, false);
        Box(name + "_Suporte2", parent, x + lengthX * 0.24f, topY - 0.18f, z + (z < 0 ? 0.12f : -0.12f), 0.10f, 0.22f, 0.10f, mat, true, false);
        edge = shelf.AddComponent<BordaPenduravel>();
        edge.permiteSubir = canClimbUp;
        edge.alturaMinimaOrigem = minOrigin;
        edge.distanciaMaxima = 0.78f;
    }

    private static void ConnectPairBidirectional(BordaPenduravel a, BordaPenduravel b, float reach)
    {
        ConexaoPendurada ca = a.gameObject.AddComponent<ConexaoPendurada>();
        ConexaoPendurada cb = b.gameObject.AddComponent<ConexaoPendurada>();
        ca.proximaEsquerda = b;
        ca.proximaDireita = b;
        cb.proximaEsquerda = a;
        cb.proximaDireita = a;
        ca.alcanceMaximo = reach;
        cb.alcanceMaximo = reach;
        ca.diferencaMaximaDeAltura = 0.22f;
        cb.diferencaMaximaDeAltura = 0.22f;
    }

    private static void RampZ(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, float angleX, Material mat)
    {
        GameObject ramp = Box(name, parent, x, y, z, sx, sy, sz, mat, true, false);
        ramp.transform.localRotation = Quaternion.Euler(angleX, 0f, 0f);
    }

    private static void RampX(Transform parent, string name, float x, float y, float z, float sx, float sy, float sz, float angleZ, Material mat)
    {
        GameObject ramp = Box(name, parent, x, y, z, sx, sy, sz, mat, true, false);
        ramp.transform.localRotation = Quaternion.Euler(0f, 0f, angleZ);
    }

    // ---------- generic helpers ----------

    private static void CreateTableLegs(Transform parent, string prefix, float x, float y, float z, float sx, float height, float sz, Material mat)
    {
        float hx = sx * 0.5f - 0.07f;
        float hz = sz * 0.5f - 0.07f;
        Box(prefix + "_Pe1", parent, x - hx, y, z - hz, 0.10f, height, 0.10f, mat, true, false);
        Box(prefix + "_Pe2", parent, x - hx, y, z + hz, 0.10f, height, 0.10f, mat, true, false);
        Box(prefix + "_Pe3", parent, x + hx, y, z - hz, 0.10f, height, 0.10f, mat, true, false);
        Box(prefix + "_Pe4", parent, x + hx, y, z + hz, 0.10f, height, 0.10f, mat, true, false);
    }

    private static GameObject Box(string name, Transform parent, float x, float y, float z, float sx, float sy, float sz, Material mat, bool collide, bool climbable)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localScale = new Vector3(sx, sy, sz);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = mat;
        BoxCollider c = go.GetComponent<BoxCollider>();
        c.enabled = collide;
        if (collide && climbable) climbables.Add(c);
        Undo.RegisterCreatedObjectUndo(go, "Criar objeto etapa 14");
        return go;
    }

    private static Transform NewGroup(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar grupo etapa 14");
        return go.transform;
    }

    private static void DisableIfExists(Transform parent, string name)
    {
        if (parent == null) return;
        Transform t = parent.Find(name);
        if (t == null || !t.gameObject.activeSelf) return;
        Undo.RecordObject(t.gameObject, "Desativar grupo anterior");
        t.gameObject.SetActive(false);
        EditorUtility.SetDirty(t.gameObject);
    }

    private static Material Mat(string name, Color color)
    {
        if (!AssetDatabase.IsValidFolder(MaterialsFolder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D")) AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        }

        string path = MaterialsFolder + "/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
