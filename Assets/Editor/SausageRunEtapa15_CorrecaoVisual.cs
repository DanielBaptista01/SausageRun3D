using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 15:
/// corrige a fase para uma leitura mais natural e confortavel de sala de estar,
/// removendo sobreposicoes e percursos artificiais. Tambem sobe os biscoitos.
/// </summary>
public static class SausageRunEtapa15_CorrecaoVisual
{
    private const string RootName = "SausageRun_Prototipo";
    private const string DesafioName = "07_Desafio_Biscoitos";
    private const string GroupName = "15_SalaNatural_Confortavel";
    private const string ScenesFolder = "Assets/_SausageRun3D/Scenes";
    private const string MaterialsFolder = "Assets/_SausageRun3D/Materials";

    private static readonly List<Collider> climbables = new List<Collider>();

    [MenuItem("Sausage Run/15 - Corrigir visuais e subir biscoitos")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Etapa 15", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject root = GameObject.Find(RootName);
        Transform desafioRoot = root ? root.transform.Find(DesafioName) : null;
        DesafioBiscoitos desafio = desafioRoot ? desafioRoot.GetComponent<DesafioBiscoitos>() : null;
        GameObject scooby = GameObject.Find("Scooby");
        ScoobyEscalada escalada = scooby ? scooby.GetComponent<ScoobyEscalada>() : null;
        ScoobyVida vida = scooby ? scooby.GetComponent<ScoobyVida>() : null;
        GameObject navGO = GameObject.Find("Sala_NavMesh");
        NavMeshSurface nav = navGO ? navGO.GetComponent<NavMeshSurface>() : null;

        if (string.IsNullOrEmpty(scene.path) || root == null || desafioRoot == null || desafio == null ||
            desafio.biscoitos == null || desafio.biscoitos.Length != 5 || escalada == null || nav == null)
        {
            EditorUtility.DisplayDialog("Etapa 15", "Abra a cena Sala com as etapas anteriores aplicadas.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Etapa 15 - Correcao visual",
            "Aplicar uma correcao visual completa?\n\n" +
            "• reorganiza os moveis como sala de estar\n" +
            "• remove sobreposicoes e bagunca visual\n" +
            "• cria percursos naturais apoiados em moveis e estantes\n" +
            "• sobe um pouco todos os biscoitos para melhorar a coleta\n\n" +
            "Um backup da cena sera criado.", "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(ScenesFolder + "/Sala_BACKUP_AntesEtapa15.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Etapa 15", "Nao foi possivel criar o backup.", "OK");
            return;
        }

        try
        {
            if (vida != null)
            {
                vida.coracoesMaximos = 10;
                vida.curaPorBiscoito = 3;
                vida.alturaMinimaParaDano = 1.8f;
                vida.metrosPorCoracaoExtra = 0.75f;
                EditorUtility.SetDirty(vida);
                desafio.vidaScooby = vida;
                EditorUtility.SetDirty(desafio);
            }

            // Desativa grupos antigos que poluem a fase.
            Disable(root.transform, "04_Moveis_e_obstaculos");
            Disable(root.transform, "14_SalaDeEstar_Anos2000_RotasNaturais");
            Disable(root.transform, "15_SalaNatural_Confortavel");
            Disable(desafioRoot, "09_Percursos_Pendurados");
            Disable(desafioRoot, "10_Percursos_Parede_Rampas");
            Disable(desafioRoot, "11_Percursos_Penduraveis_Rampas_Dano");
            Disable(desafioRoot, "12_Prateleiras_Limpas_Conforme_Esboco");
            Disable(desafioRoot, "13_Percursos_Aereos_Largos");

            climbables.Clear();

            Transform group = NewGroup(GroupName, root.transform);
            Transform baseGroup = NewGroup("01_Sala_Base", group);
            Transform routesGroup = NewGroup("02_Rotas", group);
            Transform decoGroup = NewGroup("03_Decor", group);

            Material wood = Mat("15_Madeira", new Color(0.72f, 0.58f, 0.42f));
            Material dark = Mat("15_MadeiraEscura", new Color(0.33f, 0.24f, 0.19f));
            Material green = Mat("15_VerdeSofa", new Color(0.30f, 0.45f, 0.34f));
            Material blue = Mat("15_Azul", new Color(0.35f, 0.48f, 0.68f));
            Material beige = Mat("15_Bege", new Color(0.86f, 0.80f, 0.70f));
            Material black = Mat("15_Preto", new Color(0.14f, 0.14f, 0.16f));
            Material mustard = Mat("15_Mostarda", new Color(0.80f, 0.66f, 0.33f));
            Material rug = Mat("15_Tapete", new Color(0.48f, 0.40f, 0.58f));
            Material ivory = Mat("15_Ivory", new Color(0.90f, 0.88f, 0.83f));
            Material steel = Mat("15_Metal", new Color(0.60f, 0.63f, 0.68f));

            // Sala base mais limpa.
            BuildBaseRoom(baseGroup, decoGroup, wood, dark, green, blue, beige, black, rug, ivory, steel);

            // Rotas naturais, sem sobreposicao.
            Vector3 bisc0 = BuildClosedSofaChallenge(routesGroup, wood, dark, mustard, green);
            Vector3 bisc1 = BuildLeftWallRoute(routesGroup, wood, dark, mustard);
            Vector3 bisc2 = BuildRightWallRoute(routesGroup, wood, dark, mustard);
            Vector3 bisc3 = BuildBackWallRoute(routesGroup, wood, dark, mustard);
            Vector3 bisc4 = BuildTvRoute(routesGroup, wood, dark, mustard);

            // Todos os biscoitos um pouco mais altos.
            PlaceBiscuit(desafio.biscoitos[0], bisc0, "desafio do sofa fechado");
            PlaceBiscuit(desafio.biscoitos[1], bisc1, "rota da parede esquerda");
            PlaceBiscuit(desafio.biscoitos[2], bisc2, "rota da parede direita");
            PlaceBiscuit(desafio.biscoitos[3], bisc3, "rota da parede do fundo");
            PlaceBiscuit(desafio.biscoitos[4], bisc4, "rota da parede da TV");

            UpdateClimbables(escalada);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            try { nav.BuildNavMesh(); } catch (Exception ex) { Debug.LogWarning("Etapa 15: refaca o bake da NavMesh se necessario. " + ex.Message); }
            EditorSceneManager.SaveScene(scene);

            Selection.activeGameObject = group.gameObject;
            EditorGUIUtility.PingObject(group.gameObject);
            EditorUtility.DisplayDialog("Etapa 15 aplicada",
                "A sala foi corrigida para ficar mais natural e confortavel de jogar.\n\n" +
                "Os biscoitos tambem foram colocados um pouco mais altos para facilitar a coleta.\n\n" +
                "Backup salvo em:\n" + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 15 falhou. Backup em " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Etapa 15", "Ocorreu um erro. Veja o Console. Backup salvo em:\n" + backup, "OK");
        }
    }

    private static void BuildBaseRoom(Transform baseGroup, Transform deco, Material wood, Material dark, Material green, Material blue, Material beige, Material black, Material rug, Material ivory, Material steel)
    {
        // Tapete central.
        Box("Tapete", baseGroup, -0.35f, 0.02f, 1.20f, 5.20f, 0.04f, 3.60f, rug, true, false);

        // Sofa principal na esquerda.
        Sofa(baseGroup, "Sofa_Principal", -6.90f, 0.30f, 1.10f, 1.15f, 0.60f, 4.20f, green, dark);
        Box("Pufe_Frente_Sofa", baseGroup, -5.20f, 0.22f, 0.15f, 0.82f, 0.44f, 0.82f, beige, true, true);
        Box("Mesa_Lateral_Sofa", baseGroup, -5.35f, 0.36f, 2.95f, 0.62f, 0.72f, 0.62f, dark, true, true);
        Bookcase(baseGroup, "Estante_Esquerda", -7.55f, 1.38f, 5.70f, 0.90f, 2.76f, 1.35f, wood, dark, true);

        // Centro da sala.
        Box("MesaCentro_Tampo", baseGroup, -0.10f, 0.42f, 1.05f, 1.90f, 0.10f, 0.90f, dark, true, true);
        Legs(baseGroup, "MesaCentro", -0.10f, 0.22f, 1.05f, 1.72f, 0.44f, 0.72f, dark);
        Box("Banco_1", baseGroup, -1.85f, 0.20f, 0.40f, 1.10f, 0.40f, 0.50f, blue, true, true);
        Box("Banco_2", baseGroup, 1.70f, 0.20f, 1.95f, 1.20f, 0.40f, 0.50f, blue, true, true);

        // Parede direita.
        Sideboard(baseGroup, "Aparador_Direita", 7.00f, 0.52f, 0.85f, 1.00f, 1.04f, 2.00f, wood, dark, true);
        Box("Banqueta_Direita", baseGroup, 5.65f, 0.20f, 0.20f, 0.90f, 0.40f, 0.52f, beige, true, true);
        DisplayCabinet(baseGroup, "Vitrine_Direita", 7.15f, 1.36f, 5.10f, 1.00f, 2.72f, 1.22f, wood, dark, true);

        // Fundo.
        Armchair(baseGroup, "Poltrona_Fundo", -2.55f, 0.30f, 6.35f, 1.20f, 0.60f, 1.20f, blue, dark);
        Box("Mesa_Lateral_Fundo", baseGroup, -1.10f, 0.34f, 6.35f, 0.70f, 0.68f, 0.70f, dark, true, true);
        LowCabinet(baseGroup, "Aparador_Fundo", 1.20f, 0.55f, 7.35f, 2.30f, 1.10f, 0.72f, wood, dark, true);
        Bookcase(baseGroup, "Estante_Fundo", 4.35f, 1.35f, 7.35f, 1.05f, 2.70f, 0.82f, wood, dark, true);

        // Parede frontal / TV.
        Box("Banco_TV", baseGroup, 0.40f, 0.20f, -1.65f, 0.90f, 0.40f, 0.50f, beige, true, true);
        TvRack(baseGroup, "Rack_TV", 2.20f, 0.52f, -2.65f, 2.45f, 1.04f, 0.76f, wood, dark, black, true);
        Box("Speaker_TV", baseGroup, 4.50f, 0.72f, -2.65f, 0.52f, 1.44f, 0.52f, black, true, true);

        // Decoracao simples.
        FloorLamp(deco, "Luminaria", -4.60f, 0.00f, 5.80f, steel, ivory);
        Box("Quadro_Frontal", deco, -1.10f, 1.65f, -3.24f, 1.20f, 0.05f, 0.82f, ivory, false, false);
        Box("Quadro_Direita", deco, 8.42f, 1.78f, 2.30f, 0.05f, 0.90f, 1.80f, ivory, false, false);
        Box("Quadro_Esquerda", deco, -8.42f, 1.75f, 2.10f, 0.05f, 0.90f, 1.60f, ivory, false, false);
    }

    private static Vector3 BuildClosedSofaChallenge(Transform routes, Material wood, Material dark, Material mustard, Material green)
    {
        Transform g = NewGroup("01_Desafio_Sofa_Fechado", routes);
        // Pequeno comodo com entrada pelo sofa e parede curta, semelhante ao desafio anterior.
        Box("ParedeA", g, -6.00f, 1.20f, 4.05f, 0.18f, 2.40f, 2.10f, dark, true, false);
        Box("ParedeB", g, -4.10f, 1.20f, 5.55f, 3.60f, 2.40f, 0.18f, dark, true, false);
        Box("ParedeC", g, -2.20f, 1.20f, 4.05f, 0.18f, 2.40f, 2.10f, dark, true, false);
        Box("Sofa_Ponte", g, -3.15f, 0.58f, 4.05f, 1.70f, 1.16f, 0.95f, green, true, true);
        Box("Plataforma_Interna", g, -4.10f, 0.55f, 4.90f, 1.20f, 1.10f, 1.15f, wood, true, true);
        return new Vector3(-4.10f, 1.30f, 4.90f);
    }

    private static Vector3 BuildLeftWallRoute(Transform routes, Material wood, Material dark, Material mustard)
    {
        Transform g = NewGroup("02_Rota_Esquerda", routes);
        // pufe -> sofa assento/encosto -> shelf1 -> shelf2 -> estante topo -> rampa -> final
        ShelfOnXWall(g, "Shelf_E1", -8.38f, 1.90f, 1.60f, 1.45f, 0.42f, wood, false, 0.95f, out BordaPenduravel e1);
        ShelfOnXWall(g, "Shelf_E2", -8.38f, 2.15f, 3.30f, 1.45f, 0.42f, wood, true, 1.20f, out BordaPenduravel e2);
        ConnectPair(e1, e2, 1.45f);
        Box("Topo_EstanteE", g, -7.55f, 2.82f, 5.70f, 0.96f, 0.12f, 1.28f, dark, true, true);
        RampZ(g, "Rampa_E", -7.18f, 2.95f, 6.45f, 0.72f, 0.10f, 1.50f, -18f, mustard);
        Box("Final_E", g, -6.88f, 3.20f, 7.28f, 1.10f, 0.12f, 0.78f, wood, true, true);
        return new Vector3(-6.88f, 3.42f, 7.28f);
    }

    private static Vector3 BuildRightWallRoute(Transform routes, Material wood, Material dark, Material mustard)
    {
        Transform g = NewGroup("03_Rota_Direita", routes);
        ShelfOnXWall(g, "Shelf_D1", 8.38f, 1.90f, 1.40f, 1.45f, 0.42f, wood, false, 0.95f, out BordaPenduravel d1);
        ShelfOnXWall(g, "Shelf_D2", 8.38f, 2.15f, 3.15f, 1.45f, 0.42f, wood, true, 1.20f, out BordaPenduravel d2);
        ConnectPair(d1, d2, 1.45f);
        Box("Topo_VitrineD", g, 7.15f, 2.78f, 5.10f, 1.00f, 0.12f, 1.15f, dark, true, true);
        RampZ(g, "Rampa_D", 6.78f, 2.92f, 5.90f, 0.72f, 0.10f, 1.45f, -18f, mustard);
        Box("Final_D", g, 6.50f, 3.18f, 6.75f, 1.10f, 0.12f, 0.78f, wood, true, true);
        return new Vector3(6.50f, 3.40f, 6.75f);
    }

    private static Vector3 BuildBackWallRoute(Transform routes, Material wood, Material dark, Material mustard)
    {
        Transform g = NewGroup("04_Rota_Fundo", routes);
        ShelfOnZWall(g, "Shelf_F1", 0.45f, 8.38f, 1.88f, 1.35f, 0.42f, wood, false, 0.95f, out BordaPenduravel f1);
        ShelfOnZWall(g, "Shelf_F2", 2.15f, 8.38f, 2.15f, 1.35f, 0.42f, wood, true, 1.20f, out BordaPenduravel f2);
        ConnectPair(f1, f2, 1.50f);
        Box("Topo_EstanteF", g, 4.35f, 2.78f, 7.35f, 1.00f, 0.12f, 0.78f, dark, true, true);
        RampX(g, "Rampa_F", 5.28f, 2.92f, 7.05f, 1.42f, 0.10f, 0.72f, 18f, mustard);
        Box("Final_F", g, 6.35f, 3.18f, 7.00f, 1.05f, 0.12f, 0.78f, wood, true, true);
        return new Vector3(6.35f, 3.40f, 7.00f);
    }

    private static Vector3 BuildTvRoute(Transform routes, Material wood, Material dark, Material mustard)
    {
        Transform g = NewGroup("05_Rota_TV", routes);
        // Banco -> rack -> speaker -> prateleiras ao lado da TV -> final.
        ShelfOnZWall(g, "Shelf_T1", 5.70f, -3.18f, 1.92f, 1.35f, 0.42f, wood, false, 0.95f, out BordaPenduravel t1);
        ShelfOnZWall(g, "Shelf_T2", 7.35f, -3.18f, 2.18f, 1.35f, 0.42f, wood, true, 1.20f, out BordaPenduravel t2);
        ConnectPair(t1, t2, 1.45f);
        RampX(g, "Rampa_T", 8.28f, 2.32f, -2.80f, 1.25f, 0.10f, 0.72f, 18f, mustard);
        Box("Final_T", g, 9.12f, 2.55f, -2.80f, 1.00f, 0.12f, 0.78f, wood, true, true);
        return new Vector3(9.12f, 2.78f, -2.80f);
    }

    private static void PlaceBiscuit(BiscoitoColetavel biscuit, Vector3 pos, string desc)
    {
        if (biscuit == null) return;
        Undo.RecordObject(biscuit.transform, "Mover biscoito etapa 15");
        biscuit.transform.position = pos;
        Undo.RecordObject(biscuit, "Atualizar biscoito etapa 15");
        biscuit.nomeDesafio = desc;
        biscuit.distanciaDeColeta = 0.80f;
        EditorUtility.SetDirty(biscuit.transform);
        EditorUtility.SetDirty(biscuit);
    }

    private static void UpdateClimbables(ScoobyEscalada escalada)
    {
        SerializedObject so = new SerializedObject(escalada);
        SerializedProperty extras = so.FindProperty("objetosEscalaveisExtras");
        if (extras == null || !extras.isArray) return;

        List<Collider> list = new List<Collider>();
        for (int i = 0; i < extras.arraySize; i++)
        {
            Collider c = extras.GetArrayElementAtIndex(i).objectReferenceValue as Collider;
            if (c != null && c.enabled && c.gameObject.activeInHierarchy && !list.Contains(c)) list.Add(c);
        }
        foreach (Collider c in climbables)
            if (c != null && !list.Contains(c)) list.Add(c);

        extras.arraySize = list.Count;
        for (int i = 0; i < list.Count; i++) extras.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(escalada);
    }

    // ----- primitive furniture helpers -----
    private static void Sofa(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, Material fabric, Material dark)
    {
        Box(name + "_Assento", p, x, y, z, sx, sy, sz, fabric, true, true);
        Box(name + "_Encosto", p, x - 0.38f, y + 0.40f, z, 0.20f, 0.80f, sz, fabric, true, true);
        Box(name + "_Braco1", p, x, y + 0.18f, z - sz * 0.5f + 0.13f, sx, 0.46f, 0.26f, dark, true, true);
        Box(name + "_Braco2", p, x, y + 0.18f, z + sz * 0.5f - 0.13f, sx, 0.46f, 0.26f, dark, true, true);
    }

    private static void Armchair(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, Material fabric, Material dark)
    {
        Box(name + "_Assento", p, x, y, z, sx, sy, sz, fabric, true, true);
        Box(name + "_Encosto", p, x, y + 0.36f, z + 0.36f, sx, 0.72f, 0.18f, fabric, true, true);
        Box(name + "_BracoE", p, x - 0.42f, y + 0.12f, z, 0.18f, 0.40f, sz, dark, true, true);
        Box(name + "_BracoD", p, x + 0.42f, y + 0.12f, z, 0.18f, 0.40f, sz, dark, true, true);
    }

    private static void Sideboard(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material dark, bool climbable)
    {
        Box(name + "_Corpo", p, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", p, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, dark, true, climbable);
    }

    private static void LowCabinet(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material dark, bool climbable)
    {
        Box(name + "_Corpo", p, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", p, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, dark, true, climbable);
    }

    private static void DisplayCabinet(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material dark, bool climbable)
    {
        Box(name + "_Corpo", p, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Tampo", p, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, dark, true, climbable);
        Box(name + "_MolduraVidro", p, x, y + 0.10f, z, sx + 0.02f, sy * 0.68f, sz * 0.74f, dark, true, false);
    }

    private static void Bookcase(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material dark, bool climbable)
    {
        Box(name + "_Corpo", p, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Topo", p, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, dark, true, climbable);
        Box(name + "_LadoE", p, x - sx * 0.5f + 0.06f, y, z, 0.12f, sy, sz, dark, true, false);
        Box(name + "_LadoD", p, x + sx * 0.5f - 0.06f, y, z, 0.12f, sy, sz, dark, true, false);
        Box(name + "_Prat1", p, x, y - 0.35f, z, sx - 0.16f, 0.08f, sz - 0.04f, dark, true, false);
        Box(name + "_Prat2", p, x, y + 0.20f, z, sx - 0.16f, 0.08f, sz - 0.04f, dark, true, false);
        Box(name + "_Prat3", p, x, y + 0.75f, z, sx - 0.16f, 0.08f, sz - 0.04f, dark, true, false);
    }

    private static void TvRack(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, Material wood, Material dark, Material black, bool climbable)
    {
        Box(name + "_Corpo", p, x, y, z, sx, sy, sz, wood, true, climbable);
        Box(name + "_Topo", p, x, y + sy * 0.5f + 0.04f, z, sx, 0.08f, sz, dark, true, climbable);
        Box(name + "_TV_Base", p, x, y + sy + 0.26f, z, 0.16f, 0.50f, 0.12f, black, true, false);
        Box(name + "_TV_Tela", p, x, y + sy + 0.72f, z, 1.25f, 0.70f, 0.08f, black, true, false);
    }

    private static void FloorLamp(Transform p, string name, float x, float y, float z, Material steel, Material ivory)
    {
        Box(name + "_Base", p, x, y + 0.05f, z, 0.36f, 0.10f, 0.36f, steel, true, false);
        Box(name + "_Haste", p, x, y + 0.95f, z, 0.08f, 1.90f, 0.08f, steel, true, false);
        Box(name + "_Cupula", p, x, y + 2.00f, z, 0.48f, 0.34f, 0.48f, ivory, true, false);
    }

    private static void ShelfOnXWall(Transform p, string name, float x, float topY, float z, float lenZ, float depthX, Material mat, bool canClimbUp, float minOrigin, out BordaPenduravel edge)
    {
        GameObject shelf = Box(name, p, x, topY - 0.06f, z, depthX, 0.12f, lenZ, mat, true, false);
        float supportX = x + (x < 0 ? 0.12f : -0.12f);
        Box(name + "_Sup1", p, supportX, topY - 0.18f, z - lenZ * 0.25f, 0.10f, 0.22f, 0.10f, mat, true, false);
        Box(name + "_Sup2", p, supportX, topY - 0.18f, z + lenZ * 0.25f, 0.10f, 0.22f, 0.10f, mat, true, false);
        edge = shelf.AddComponent<BordaPenduravel>();
        edge.permiteSubir = canClimbUp;
        edge.alturaMinimaOrigem = minOrigin;
        edge.distanciaMaxima = 0.85f;
    }

    private static void ShelfOnZWall(Transform p, string name, float x, float z, float topY, float lenX, float depthZ, Material mat, bool canClimbUp, float minOrigin, out BordaPenduravel edge)
    {
        GameObject shelf = Box(name, p, x, topY - 0.06f, z, lenX, 0.12f, depthZ, mat, true, false);
        float supportZ = z + (z < 0 ? 0.12f : -0.12f);
        Box(name + "_Sup1", p, x - lenX * 0.25f, topY - 0.18f, supportZ, 0.10f, 0.22f, 0.10f, mat, true, false);
        Box(name + "_Sup2", p, x + lenX * 0.25f, topY - 0.18f, supportZ, 0.10f, 0.22f, 0.10f, mat, true, false);
        edge = shelf.AddComponent<BordaPenduravel>();
        edge.permiteSubir = canClimbUp;
        edge.alturaMinimaOrigem = minOrigin;
        edge.distanciaMaxima = 0.85f;
    }

    private static void ConnectPair(BordaPenduravel a, BordaPenduravel b, float reach)
    {
        ConexaoPendurada ca = a.gameObject.AddComponent<ConexaoPendurada>();
        ConexaoPendurada cb = b.gameObject.AddComponent<ConexaoPendurada>();
        ca.proximaEsquerda = b; ca.proximaDireita = b;
        cb.proximaEsquerda = a; cb.proximaDireita = a;
        ca.alcanceMaximo = reach; cb.alcanceMaximo = reach;
        ca.diferencaMaximaDeAltura = 0.28f; cb.diferencaMaximaDeAltura = 0.28f;
    }

    private static void RampZ(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, float angleX, Material mat)
    {
        GameObject ramp = Box(name, p, x, y, z, sx, sy, sz, mat, true, false);
        ramp.transform.localRotation = Quaternion.Euler(angleX, 0f, 0f);
    }

    private static void RampX(Transform p, string name, float x, float y, float z, float sx, float sy, float sz, float angleZ, Material mat)
    {
        GameObject ramp = Box(name, p, x, y, z, sx, sy, sz, mat, true, false);
        ramp.transform.localRotation = Quaternion.Euler(0f, 0f, angleZ);
    }

    private static void Legs(Transform p, string prefix, float x, float y, float z, float sx, float sy, float sz, Material mat)
    {
        float hx = sx * 0.5f - 0.08f;
        float hz = sz * 0.5f - 0.08f;
        Box(prefix + "_1", p, x - hx, y, z - hz, 0.10f, sy, 0.10f, mat, true, false);
        Box(prefix + "_2", p, x - hx, y, z + hz, 0.10f, sy, 0.10f, mat, true, false);
        Box(prefix + "_3", p, x + hx, y, z - hz, 0.10f, sy, 0.10f, mat, true, false);
        Box(prefix + "_4", p, x + hx, y, z + hz, 0.10f, sy, 0.10f, mat, true, false);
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
        Undo.RegisterCreatedObjectUndo(go, "Criar objeto etapa 15");
        return go;
    }

    private static void Disable(Transform parent, string name)
    {
        if (parent == null) return;
        Transform t = parent.Find(name);
        if (t == null) return;
        if (t.gameObject.activeSelf)
        {
            Undo.RecordObject(t.gameObject, "Desativar grupo");
            t.gameObject.SetActive(false);
            EditorUtility.SetDirty(t.gameObject);
        }
    }

    private static Transform NewGroup(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar grupo etapa 15");
        return go.transform;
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
