using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 6E: deixa a sala consideravelmente mais desafiadora, mas ainda com cara de sala.
/// Mantem os 5 biscoitos da Etapa 7 e a grade da bolinha, reposicionando os percursos.
/// Requer a Etapa 7 já aplicada. Funciona melhor depois da 6D.
/// </summary>
public static class SausageRunSalaDesafio6E
{
    private const string Root = "SausageRun_Prototipo";
    private const string Fase7 = "07_Desafio_Biscoitos";
    private const string NomeGrupo = "06E_Sala_Mais_Desafiadora";
    private const string PastaMateriais = "Assets/_SausageRun3D/Materials";
    private const string PastaScenes = "Assets/_SausageRun3D/Scenes";
    private static readonly List<Collider> Plataformas = new List<Collider>();

    [MenuItem("Sausage Run/6E - Deixar a sala mais desafiadora")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Sausage Run 6E", "Saia do modo Play antes de aplicar a etapa 6E.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject root = GameObject.Find(Root);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject maria = GameObject.Find("Maria");
        GameObject navGo = GameObject.Find("Sala_NavMesh");
        if (root == null || scooby == null || maria == null || navGo == null || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Sausage Run 6E", "Abra e salve a cena Sala antes de continuar.", "OK");
            return;
        }

        Transform fase = root.transform.Find(Fase7);
        if (fase == null)
        {
            EditorUtility.DisplayDialog("Sausage Run 6E", "Esta etapa requer a Etapa 7 dos 5 biscoitos já aplicada.", "OK");
            return;
        }

        MonoBehaviour desafio = fase.GetComponent("DesafioBiscoitos") as MonoBehaviour;
        MonoBehaviour escalada = scooby.GetComponent("ScoobyEscalada") as MonoBehaviour;
        MonoBehaviour ia = maria.GetComponent("MariaAI") as MonoBehaviour;
        NavMeshSurface nav = navGo.GetComponent<NavMeshSurface>();
        if (desafio == null || escalada == null || ia == null || nav == null)
        {
            EditorUtility.DisplayDialog("Sausage Run 6E", "Não encontrei os scripts esperados (DesafioBiscoitos, ScoobyEscalada, MariaAI, NavMesh).", "OK");
            return;
        }

        SerializedObject soDesafio = new SerializedObject(desafio);
        SerializedProperty biscoitos = soDesafio.FindProperty("biscoitos");
        SerializedObject soEscalada = new SerializedObject(escalada);
        SerializedProperty extras = soEscalada.FindProperty("objetosEscalaveisExtras");
        if (biscoitos == null || !biscoitos.isArray || biscoitos.arraySize != 5 || extras == null)
        {
            EditorUtility.DisplayDialog("Sausage Run 6E", "Não encontrei os 5 biscoitos ou a lista de objetos escaláveis extras.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog(
            "Sausage Run 6E",
            "Aplicar uma versão MAIS DESAFIADORA da sala?\n\n" +
            "• o biscoito do canto inferior esquerdo volta a exigir escalar o sofá\n" +
            "• rotas mais longas e obrigatórias\n" +
            "• mais móveis reais e menos atalhos\n" +
            "• cinco desafios difíceis até liberar a bolinha\n\n" +
            "Um backup da cena será criado.",
            "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaScenes + "/Sala_BACKUP_Antes6E.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Sausage Run 6E", "Não foi possível salvar o backup. Nenhuma mudança aplicada.", "OK");
            return;
        }

        try
        {
            Transform antigo = fase.Find(NomeGrupo);
            if (antigo != null) Undo.DestroyObjectImmediate(antigo.gameObject);
            OcultarSeExistir(fase, "06D_SalaDeEstar_ComDesafios");
            OcultarSeExistir(fase, "06C_Percursos_Obrigatorios");
            OcultarSeExistir(fase, "01_Sofa_e_Tunel");
            OcultarSeExistir(fase, "02_Mesa_de_Jantar");
            OcultarSeExistir(fase, "03_Forte_de_Almofadas");
            OcultarSeExistir(fase, "04_Estantes_e_Caixas");
            OcultarSeExistir(fase, "05_Rack_e_Passagem_Secreta");
            OcultarSeExistir(fase, "10_Objetos_Extras_Sala");

            Plataformas.Clear();

            Transform novo = Grupo(NomeGrupo, fase);
            Transform gEstar = Grupo("01_Estar_Desafiador", novo);
            Transform gJantar = Grupo("02_Jantar_Desafiador", novo);
            Transform gBrinquedos = Grupo("03_Almofadas_e_Puff", novo);
            Transform gEstante = Grupo("04_Estante_e_Caixas", novo);
            Transform gTv = Grupo("05_Rack_e_Corredor_Oculto", novo);
            Transform gCentro = Grupo("06_Rotas_Centrais", novo);
            Transform gDeco = Grupo("07_Decoracao", novo);

            Material madeira = Mat("6E_Madeira", new Color(.58f, .41f, .24f));
            Material escuro = Mat("6E_Nogal", new Color(.26f, .20f, .16f));
            Material verde = Mat("6E_TecidoVerde", new Color(.21f, .39f, .31f));
            Material azul = Mat("6E_TecidoAzul", new Color(.27f, .42f, .58f));
            Material mostarda = Mat("6E_TecidoMostarda", new Color(.77f, .58f, .28f));
            Material creme = Mat("6E_Creme", new Color(.88f, .83f, .74f));
            Material tapete = Mat("6E_Tapete", new Color(.48f, .34f, .44f));
            Material papel = Mat("6E_Papelao", new Color(.69f, .50f, .29f));
            Material metal = Mat("6E_Metal", new Color(.53f, .56f, .60f));
            Material preto = Mat("6E_Preto", new Color(.08f, .09f, .12f));
            Material planta = Mat("6E_Planta", new Color(.27f, .50f, .31f));

            CriarEstarDesafiador(gEstar, verde, azul, madeira, escuro, tapete, mostarda);
            CriarJantarDesafiador(gJantar, madeira, escuro, azul, creme);
            CriarAlmofadasDesafiador(gBrinquedos, verde, azul, mostarda, papel, tapete);
            CriarEstanteDesafiador(gEstante, papel, madeira, escuro, metal);
            CriarTvDesafiador(gTv, madeira, escuro, preto, metal, creme);
            CriarCentroRotas(gCentro, madeira, azul, mostarda, tapete);
            CriarDecoracao(gDeco, creme, planta, madeira, metal);

            // Reposicionar biscoitos
            Vector3[] posBiscoitos =
            {
                new Vector3(-6.05f, 1.05f, -2.25f), // 1. Dentro do comodo/forte, entra escalando o sofa
                new Vector3(6.15f, 1.72f, -0.95f),  // 2. Em cima de um aparador apos cadeira + mesa
                new Vector3(-5.90f, 0.45f, 4.65f),  // 3. Labirinto de almofadas
                new Vector3(7.55f, 2.22f, 5.55f),   // 4. Ultima caixa alta
                new Vector3(0.0f, 0.46f, 8.15f)     // 5. Corredor atras do rack
            };
            string[] nomes =
            {
                "escalar o sofa e entrar no comodo do canto esquerdo",
                "subir pela cadeira e pelos moveis da area de jantar",
                "percorrer o labirinto de almofadas",
                "escalar a pilha completa de caixas ao lado da estante",
                "passar pelo corredor escondido atras do rack"
            };

            for (int i = 0; i < 5; i++)
            {
                Component bis = biscoitos.GetArrayElementAtIndex(i).objectReferenceValue as Component;
                if (bis == null) continue;
                Undo.RecordObject(bis.transform, "Mover biscoito 6E");
                bis.transform.position = posBiscoitos[i];
                EditorUtility.SetDirty(bis.transform);

                SerializedObject sb = new SerializedObject(bis);
                SerializedProperty nome = sb.FindProperty("nomeDesafio");
                if (nome != null) nome.stringValue = nomes[i];
                SerializedProperty dist = sb.FindProperty("distanciaDeColeta");
                if (dist != null) dist.floatValue = 0.52f;
                sb.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(bis);
            }

            soEscalada.Update();
            extras.arraySize = Plataformas.Count;
            for (int i = 0; i < Plataformas.Count; i++)
                extras.GetArrayElementAtIndex(i).objectReferenceValue = Plataformas[i];
            SetFloat(soEscalada, "alturaMaxima", 0.86f);
            SetFloat(soEscalada, "distanciaMaxima", 1.05f);
            SetFloat(soEscalada, "alturaMinima", 0.12f);
            soEscalada.ApplyModifiedProperties();
            EditorUtility.SetDirty(escalada);

            SerializedObject soIa = new SerializedObject(ia);
            SerializedProperty patrulha = soIa.FindProperty("pontosPatrulha");
            if (patrulha != null)
            {
                Vector3[] pontos =
                {
                    new Vector3(0.7f, 0f, -3.0f),
                    new Vector3(-2.4f, 0f, -2.2f),
                    new Vector3(-3.0f, 0f, 2.8f),
                    new Vector3(0.8f, 0f, 2.0f),
                    new Vector3(3.8f, 0f, 2.7f),
                    new Vector3(4.8f, 0f, 6.0f),
                    new Vector3(0.2f, 0f, 6.7f),
                    new Vector3(-3.8f, 0f, 5.5f)
                };
                patrulha.arraySize = pontos.Length;
                for (int i = 0; i < pontos.Length; i++)
                    patrulha.GetArrayElementAtIndex(i).vector3Value = pontos[i];
                soIa.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ia);
            }

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);

            bool navOk = false;
            try
            {
                nav.BuildNavMesh();
                EditorSceneManager.SaveScene(cena);
                navOk = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Sausage Run 6E: faça Bake manual de Sala_NavMesh. " + ex.Message);
            }

            Selection.activeGameObject = novo.gameObject;
            EditorGUIUtility.PingObject(novo.gameObject);
            EditorUtility.DisplayDialog("Etapa 6E aplicada",
                "A sala ficou mais desafiadora.\n\n" +
                "• o biscoito do canto inferior esquerdo voltou a exigir escalar o sofa\n" +
                "• os cinco biscoitos agora pedem rotas mais obrigatórias\n" +
                "• a bolinha continua bloqueada até 5/5\n\n" +
                (navOk ? "NavMesh reconstruída automaticamente.\n" : "Selecione Sala_NavMesh e clique Bake.\n") +
                "Backup salvo em:\n" + backup,
                "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Falha na Etapa 6E. Backup: " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Erro na Etapa 6E", "Veja o Console. A cena anterior está segura em:\n" + backup, "OK");
        }
    }

    private static void CriarEstarDesafiador(Transform root, Material verde, Material azul, Material madeira, Material escuro, Material tapete, Material mostarda)
    {
        // Biscoito 1: comodo fechado no canto inferior esquerdo. O acesso é pelo sofá elevado.
        Cubo("Tapete_Estar", root, -5.95f, 0.012f, -2.15f, 4.8f, 0.024f, 3.8f, tapete, false);

        // Comodo do biscoito: laterais de estante/aparador, sem parecer paredes genéricas.
        Cubo("Comodo_Estante_Esquerda", root, -7.95f, 1.05f, -2.15f, 0.36f, 2.10f, 2.55f, escuro);
        Cubo("Comodo_Aparador_Fundo", root, -6.05f, 1.00f, -3.35f, 3.45f, 2.00f, 0.34f, madeira);
        Cubo("Comodo_Estante_Direita", root, -4.15f, 1.00f, -2.55f, 0.34f, 2.00f, 1.85f, escuro);
        Cubo("Comodo_Bau_Interno", root, -5.00f, 0.33f, -1.65f, 0.95f, 0.66f, 0.75f, mostarda);

        // Sofa como acesso obrigatório: o lado externo é o único lado prático de entrada.
        Cubo("Sofa_Acesso_Assento", root, -6.05f, 0.80f, -0.95f, 3.05f, 0.14f, 1.55f, verde, true, true);
        Cubo("Sofa_Acesso_Encosto", root, -6.05f, 1.28f, -0.22f, 3.08f, 0.96f, 0.22f, verde);
        Cubo("Sofa_Acesso_Braco_E", root, -7.63f, 1.03f, -0.95f, 0.22f, 0.72f, 1.55f, verde);
        Cubo("Sofa_Acesso_Braco_D", root, -4.47f, 1.03f, -0.95f, 0.22f, 0.72f, 1.55f, verde);
        foreach (float dx in new[] { -1.30f, 1.30f })
            foreach (float dz in new[] { -0.58f, 0.58f })
                Cubo("Sofa_Pe", root, -6.05f + dx, 0.34f, -0.95f + dz, 0.10f, 0.68f, 0.10f, escuro);
        Cubo("Almofada_Visual_A", root, -6.75f, 0.94f, -0.95f, 0.78f, 0.09f, 1.05f, azul, false);
        Cubo("Almofada_Visual_B", root, -5.35f, 0.94f, -0.95f, 0.78f, 0.09f, 1.05f, mostarda, false);

        // Mobiliário adicional para dar vida.
        Cubo("Mesa_Centro", root, -3.10f, 0.66f, -2.00f, 1.60f, 0.12f, 0.90f, madeira);
        foreach (float dx in new[] { -0.62f, 0.62f })
            foreach (float dz in new[] { -0.30f, 0.30f })
                Cubo("Mesa_Centro_Pe", root, -3.10f + dx, 0.30f, -2.00f + dz, 0.10f, 0.60f, 0.10f, escuro);
        Cubo("Pufe_Estar", root, -2.10f, 0.28f, -0.60f, 0.78f, 0.56f, 0.78f, azul, true, true);
    }

    private static void CriarJantarDesafiador(Transform root, Material madeira, Material escuro, Material azul, Material creme)
    {
        // Biscoito 2: cadeira escalável -> mesa -> aparador baixo -> biscoito.
        Cubo("Mesa_Jantar", root, 5.35f, 1.00f, -1.35f, 2.45f, 0.13f, 1.45f, madeira);
        foreach (float dx in new[] { -0.92f, 0.92f })
            foreach (float dz in new[] { -0.52f, 0.52f })
                Cubo("Mesa_Jantar_Pe", root, 5.35f + dx, 0.47f, -1.35f + dz, 0.12f, 0.94f, 0.12f, escuro);
        Cadeira(root, "Cadeira_Acesso", 3.75f, -1.35f, madeira, azul, true);
        Cadeira(root, "Cadeira_B", 6.95f, -1.35f, madeira, azul, false);
        Cadeira(root, "Cadeira_C", 5.35f, -0.05f, madeira, azul, false);
        Cadeira(root, "Cadeira_D", 5.35f, -2.55f, madeira, azul, false);

        Cubo("Aparador_Alto_Tampo", root, 6.15f, 1.58f, -0.95f, 1.05f, 0.12f, 0.70f, escuro, true, true);
        Cubo("Aparador_Alto_Base", root, 6.15f, 1.05f, -0.95f, 0.90f, 0.94f, 0.62f, madeira);
        Cubo("Bowl_Visual", root, 5.65f, 1.16f, -1.10f, 0.35f, 0.15f, 0.35f, creme, false);
    }

    private static void CriarAlmofadasDesafiador(Transform root, Material verde, Material azul, Material mostarda, Material papel, Material tapete)
    {
        // Biscoito 3: labirinto fechado com almofadas e pufes grandes.
        Cubo("Tapete_Almofadas", root, -6.00f, 0.010f, 4.45f, 4.2f, 0.02f, 3.4f, tapete, false);
        Cubo("Sofa_Lateral_Assento", root, -7.45f, 0.36f, 5.80f, 2.25f, 0.72f, 0.85f, verde);
        Cubo("Sofa_Lateral_Encosto", root, -7.45f, 0.92f, 6.22f, 2.25f, 1.12f, 0.18f, verde);
        Cubo("Puff_Entrada", root, -4.15f, 0.28f, 3.25f, 0.85f, 0.56f, 0.85f, azul);
        Cubo("Almofada_A", root, -6.95f, 0.34f, 3.55f, 1.35f, 0.68f, 0.54f, mostarda);
        Cubo("Almofada_B", root, -5.35f, 0.34f, 4.18f, 1.40f, 0.68f, 0.54f, azul);
        Cubo("Almofada_C", root, -6.82f, 0.34f, 4.85f, 1.24f, 0.68f, 0.54f, mostarda);
        Cubo("Almofada_D", root, -5.15f, 0.34f, 5.35f, 1.22f, 0.68f, 0.54f, azul);
        Cubo("Cesto_Brinquedos", root, -4.35f, 0.28f, 5.15f, 0.78f, 0.56f, 0.78f, papel);
        Cubo("Mesinha_Brinquedos", root, -6.15f, 0.62f, 2.72f, 1.80f, 0.12f, 0.62f, papel);
        foreach (float dx in new[] { -0.72f, 0.72f })
            foreach (float dz in new[] { -0.22f, 0.22f })
                Cubo("Mesinha_Brinquedos_Pe", root, -6.15f + dx, 0.28f, 2.72f + dz, 0.09f, 0.56f, 0.09f, papel);
    }

    private static void CriarEstanteDesafiador(Transform root, Material papel, Material madeira, Material escuro, Material metal)
    {
        // Biscoito 4: 5 degraus progressivos, sem salto direto.
        Cubo("Caixa_A", root, 4.25f, 0.22f, 3.05f, 0.84f, 0.44f, 0.84f, papel, true, true);
        Cubo("Caixa_B", root, 5.10f, 0.36f, 3.72f, 0.84f, 0.72f, 0.84f, papel, true, true);
        Cubo("Caixa_C", root, 5.95f, 0.50f, 4.35f, 0.84f, 1.00f, 0.84f, papel, true, true);
        Cubo("Caixa_D", root, 6.80f, 0.64f, 4.95f, 0.84f, 1.28f, 0.84f, papel, true, true);
        Cubo("Caixa_E", root, 7.55f, 0.78f, 5.55f, 0.98f, 1.56f, 0.98f, papel, true, true);

        Cubo("Estante_Lado_E", root, 8.55f, 1.20f, 5.95f, 0.18f, 2.40f, 2.60f, escuro);
        Cubo("Estante_Lado_D", root, 7.65f, 1.20f, 7.20f, 1.62f, 2.40f, 0.18f, escuro);
        Cubo("Estante_Topo", root, 8.10f, 2.34f, 6.10f, 0.90f, 0.12f, 2.40f, madeira);
        foreach (float y in new[] { 0.48f, 1.08f, 1.68f })
            Cubo("Prateleira", root, 8.10f, y, 6.10f, 0.86f, 0.08f, 2.34f, madeira);
        Cubo("Caixa_Metalica_Visual", root, 8.18f, 0.52f, 5.20f, 0.30f, 0.22f, 0.50f, metal, false);
    }

    private static void CriarTvDesafiador(Transform root, Material madeira, Material escuro, Material preto, Material metal, Material creme)
    {
        // Biscoito 5: passagem por baixo e corredor escondido atrás do rack.
        Cubo("Tapete_TV", root, 0.0f, 0.009f, 7.35f, 5.1f, 0.018f, 2.8f, creme, false);
        Cubo("Rack_Esquerda", root, -1.55f, 0.42f, 7.25f, 1.10f, 0.84f, 0.90f, madeira);
        Cubo("Rack_Direita", root, 1.55f, 0.42f, 7.25f, 1.10f, 0.84f, 0.90f, madeira);
        Cubo("Rack_Central_Tampo", root, 0.0f, 0.82f, 7.25f, 1.95f, 0.13f, 0.95f, escuro); // vão livre por baixo
        foreach (float x in new[] { -0.84f, 0.84f })
            Cubo("Rack_Pilar", root, x, 0.34f, 7.25f, 0.10f, 0.68f, 0.92f, escuro);
        Cubo("TV", root, 0.0f, 1.40f, 8.05f, 2.20f, 1.08f, 0.10f, preto, false);
        Cubo("TV_Base", root, 0.0f, 0.96f, 7.98f, 0.32f, 0.12f, 0.32f, metal, false);
        Cubo("Estante_Baixa_E", root, -2.25f, 0.68f, 7.72f, 0.36f, 1.36f, 2.10f, madeira);
        Cubo("Estante_Baixa_D", root, 2.25f, 0.68f, 7.72f, 0.36f, 1.36f, 2.10f, madeira);
        Cubo("Bau_Atras_Rack", root, 0.0f, 0.26f, 8.65f, 1.05f, 0.52f, 0.70f, madeira);
    }

    private static void CriarCentroRotas(Transform root, Material madeira, Material azul, Material mostarda, Material tapete)
    {
        // Objetos centrais para fuga, mas não atalhos fáceis.
        Cubo("Tapete_Central", root, 0.85f, 0.010f, 1.05f, 4.0f, 0.02f, 3.2f, tapete, false);
        Cubo("Banco_A", root, 1.95f, 0.30f, 1.65f, 1.00f, 0.60f, 0.75f, madeira, true, true);
        Cubo("Banco_B", root, 2.75f, 0.30f, -1.10f, 0.95f, 0.60f, 0.72f, madeira, true, true);
        Cubo("Puff_Central", root, -0.75f, 0.28f, 0.75f, 0.85f, 0.56f, 0.85f, azul, true, true);
        Cubo("Caixa_Revistas", root, -0.10f, 0.20f, -1.35f, 0.70f, 0.40f, 0.55f, mostarda);
    }

    private static void CriarDecoracao(Transform root, Material creme, Material planta, Material madeira, Material metal)
    {
        Cubo("Vaso_Esquerdo", root, -8.10f, 0.28f, 7.40f, 0.46f, 0.56f, 0.46f, creme);
        Cubo("Folhagem_Esquerda", root, -8.10f, 1.00f, 7.40f, 0.72f, 0.84f, 0.72f, planta, false);
        Cubo("Vaso_Direito", root, 8.05f, 0.28f, -3.70f, 0.46f, 0.56f, 0.46f, creme);
        Cubo("Folhagem_Direita", root, 8.05f, 1.00f, -3.70f, 0.72f, 0.84f, 0.72f, planta, false);
        Cubo("Mesa_Apoio", root, -1.85f, 0.58f, 6.90f, 0.85f, 0.12f, 0.80f, madeira);
        Cubo("Mesa_Apoio_Pe", root, -1.85f, 0.28f, 6.90f, 0.10f, 0.56f, 0.10f, metal);
    }

    private static void Cadeira(Transform root, string nome, float x, float z, Material madeira, Material tecido, bool escalavel)
    {
        Cubo(nome + "_Assento", root, x, 0.46f, z, 0.74f, 0.11f, 0.74f, tecido, true, escalavel);
        Cubo(nome + "_Encosto", root, x - 0.31f, 0.76f, z, 0.11f, 0.60f, 0.74f, madeira);
        foreach (float dx in new[] { -0.26f, 0.26f })
            foreach (float dz in new[] { -0.26f, 0.26f })
                Cubo(nome + "_Pe", root, x + dx, 0.20f, z + dz, 0.08f, 0.40f, 0.08f, madeira);
    }

    private static void SetFloat(SerializedObject so, string propName, float value)
    {
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.floatValue = value;
    }

    private static void OcultarSeExistir(Transform parent, string nome)
    {
        Transform t = parent.Find(nome);
        if (t == null) return;
        if (!t.gameObject.activeSelf) return;
        Undo.RecordObject(t.gameObject, "Ocultar grupo anterior");
        t.gameObject.SetActive(false);
        EditorUtility.SetDirty(t.gameObject);
    }

    private static Transform Grupo(string nome, Transform pai)
    {
        GameObject go = new GameObject(nome);
        go.transform.SetParent(pai, false);
        Undo.RegisterCreatedObjectUndo(go, "Criar grupo 6E");
        return go.transform;
    }

    private static GameObject Cubo(string nome, Transform pai, float x, float y, float z, float sx, float sy, float sz,
        Material material, bool colidir = true, bool escalavel = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = new Vector3(x, y, z);
        go.transform.localScale = new Vector3(sx, sy, sz);
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = material;
        BoxCollider c = go.GetComponent<BoxCollider>();
        c.enabled = colidir;
        if (colidir && escalavel) Plataformas.Add(c);
        Undo.RegisterCreatedObjectUndo(go, "Adicionar móvel 6E: " + nome);
        return go;
    }

    private static Material Mat(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(PastaMateriais))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D")) AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        }

        string path = PastaMateriais + "/" + nome + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        EditorUtility.SetDirty(m);
        return m;
    }
}
