using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao visual dos desafios 6C/7. Remove os paredoes artificiais e
/// recria os cinco percursos dentro de uma sala reconhecivel.
/// Mantem biscoitos, contador, bola, portao, teto, janela e personagens.
/// Unity 6, AI Navigation. Executar no Editor, fora do Play.
/// </summary>
public static class SausageRunSalaRealista6D
{
    private const string Root = "SausageRun_Prototipo";
    private const string Fase7 = "07_Desafio_Biscoitos";
    private const string Gerado = "06D_SalaDeEstar_ComDesafios";
    private const string Materiais = "Assets/_SausageRun3D/Materials";
    private const string PastaBackups = "Assets/_SausageRun3D/Scenes";
    private static readonly List<Collider> Plataformas = new List<Collider>();

    [MenuItem("Sausage Run/6D - Corrigir para sala de estar com desafios")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Sausage Run", "Saia do Play antes de editar a cena.", "OK");
            return;
        }
        Scene cena = SceneManager.GetActiveScene();
        GameObject root = GameObject.Find(Root);
        GameObject scooby = GameObject.Find("Scooby");
        GameObject maria = GameObject.Find("Maria");
        GameObject navGo = GameObject.Find("Sala_NavMesh");
        if (root == null || scooby == null || maria == null || navGo == null || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Sausage Run", "Abra e salve a cena Sala com Scooby, Maria e Sala_NavMesh.", "OK");
            return;
        }
        Transform fase = root.transform.Find(Fase7);
        MonoBehaviour desafio = fase == null ? null : fase.GetComponent("DesafioBiscoitos") as MonoBehaviour;
        MonoBehaviour escalada = scooby.GetComponent("ScoobyEscalada") as MonoBehaviour;
        MonoBehaviour ia = maria.GetComponent("MariaAI") as MonoBehaviour;
        NavMeshSurface nav = navGo.GetComponent<NavMeshSurface>();
        if (fase == null || desafio == null || escalada == null || ia == null || nav == null)
        {
            EditorUtility.DisplayDialog("Sausage Run", "Esta correcao requer a Etapa 7 dos cinco biscoitos ja aplicada na cena.", "OK");
            return;
        }
        SerializedObject objetivoSo = new SerializedObject(desafio);
        SerializedProperty listaBiscoitos = objetivoSo.FindProperty("biscoitos");
        SerializedObject escaladaSo = new SerializedObject(escalada);
        if (listaBiscoitos == null || !listaBiscoitos.isArray || listaBiscoitos.arraySize != 5 ||
            escaladaSo.FindProperty("objetosEscalaveisExtras") == null)
        {
            EditorUtility.DisplayDialog("Sausage Run", "Nao encontrei os 5 biscoitos ou a escalada ampliada. Verifique as Etapas 7 e 6C.", "OK");
            return;
        }
        for (int i = 0; i < 5; i++)
        {
            if (!(listaBiscoitos.GetArrayElementAtIndex(i).objectReferenceValue is Component))
            {
                EditorUtility.DisplayDialog("Sausage Run", "Ha biscoitos sem referencia no desafio. Nada foi alterado.", "OK");
                return;
            }
        }
        if (!AssetDatabase.IsValidFolder(PastaBackups))
        {
            EditorUtility.DisplayDialog("Sausage Run", "Salve a cena em Assets/_SausageRun3D/Scenes antes de continuar.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Corrigir sala de estar",
            "Substituir os paredoes da etapa 6C por uma sala de estar reconhecivel, com sofa, mesa de centro, poltronas, mesa de jantar, rack/TV e estantes?\n\n" +
            "Os cinco biscoitos serao reposicionados em desafios integrados aos moveis.\n" +
            "Bolinha, trava, scripts, janela, teto, corredor e Maria serao mantidos.\n\n" +
            "Um BACKUP da cena sera criado antes.\nNao execute no Play.", "Aplicar", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaBackups + "/Sala_BACKUP_AntesSalaRealista.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Sausage Run", "Nao foi possivel salvar o backup. Nenhuma mudanca aplicada.", "OK");
            return;
        }

        try
        {
            // Repetir o comando substitui somente sua propria geracao, sem duplicar.
            Transform anterior = fase.Find(Gerado);
            if (anterior != null) Undo.DestroyObjectImmediate(anterior.gameObject);
            Transform antes6C = fase.Find("06C_Percursos_Obrigatorios");
            if (antes6C != null) Ativar(antes6C.gameObject, false);
            string[] antigos = { "01_Sofa_e_Tunel", "02_Mesa_de_Jantar", "03_Forte_de_Almofadas", "04_Estantes_e_Caixas", "05_Rack_e_Passagem_Secreta", "10_Objetos_Extras_Sala" };
            foreach (string nome in antigos)
            {
                Transform t = fase.Find(nome);
                if (t != null) Ativar(t.gameObject, false);
            }
            Transform antigo4 = root.transform.Find("04_Moveis_e_obstaculos");
            if (antigo4 != null)
                foreach (Transform t in antigo4)
                    if (t.name != "Caixa_Externa_Janela" && t.name != "Caixa_Interna_Janela")
                        Ativar(t.gameObject, false);
            Transform exp6B = root.transform.Find("06B_Expansao/01_Novos_Moveis_Sala");
            if (exp6B != null) Ativar(exp6B.gameObject, false);
            Transform lab6B = root.transform.Find("06B_LabirintosFechados/01_Sala_Labirintos");
            if (lab6B != null) Ativar(lab6B.gameObject, false);

            Plataformas.Clear();
            Transform novo = Grupo(Gerado, fase);
            Transform estar = Grupo("01_Estar_Sofa_Mesa_Poltronas", novo);
            Transform jantar = Grupo("02_Jantar_Cadeiras", novo);
            Transform brinquedos = Grupo("03_Canto_Almofadas_Brinquedos", novo);
            Transform subir = Grupo("04_Caixas_e_Estante_Escalavel", novo);
            Transform tv = Grupo("05_Rack_Televisao_e_Tunel", novo);
            Transform decoracao = Grupo("06_Decoracao_Domestica", novo);

            Material madeira = Mat("6D_Madeira", new Color(.62f,.43f,.26f));
            Material escuro = Mat("6D_MadeiraNogal", new Color(.30f,.23f,.18f));
            Material tecido = Mat("6D_TecidoVerde", new Color(.24f,.45f,.36f));
            Material azul = Mat("6D_AlmofadasAzul", new Color(.29f,.47f,.62f));
            Material amarelo = Mat("6D_AlmofadasMostarda", new Color(.79f,.58f,.29f));
            Material bege = Mat("6D_Areia", new Color(.87f,.76f,.64f));
            Material tapete = Mat("6D_Tapete", new Color(.59f,.38f,.47f));
            Material metal = Mat("6D_Metal", new Color(.46f,.48f,.50f));
            Material preto = Mat("6D_TelaTV", new Color(.08f,.10f,.14f));
            Material papel = Mat("6D_CaixasPapelao", new Color(.71f,.53f,.30f));
            Material verdePlanta = Mat("6D_Folhagem", new Color(.28f,.51f,.31f));
            Material branco = Mat("6D_Ceramica", new Color(.88f,.88f,.83f));

            Estar(estar, tecido, azul, madeira, escuro, tapete, amarelo);
            Jantar(jantar, madeira, escuro, azul, branco);
            CantoBrinquedos(brinquedos, tecido, azul, amarelo, escuro, papel, tapete);
            Escalada(subir, papel, madeira, escuro, metal);
            Rack(tv, madeira, escuro, preto, metal, bege);
            Decoracao(decoracao, madeira, escuro, branco, verdePlanta, tapete, azul, amarelo);

            // Biscoitos existentes, sem duplicar nem recriar missao/trava.
            Vector3[] pos = {
                new Vector3(-6.20f, .40f, -1.18f),    // Sob sofa (precisa entrar no vao)
                new Vector3(5.85f, 1.34f, -1.55f),    // Em cima da mesa: cadeira > tampo
                new Vector3(-6.10f, .45f, 4.72f),     // Entre almofadas e sofa lateral
                new Vector3(7.27f, 2.01f, 5.35f),     // No alto da ultima caixa
                new Vector3(0f, .43f, 8.22f)         // Atrás do rack, entrada por baixo
            };
            string[] desc = { "embaixo do sofa", "sobre a mesa de jantar", "escondido nas almofadas", "alto das caixas", "atras do rack" };
            for (int i = 0; i < 5; i++)
            {
                Component b = (Component)listaBiscoitos.GetArrayElementAtIndex(i).objectReferenceValue;
                Undo.RecordObject(b.transform, "Mover biscoito para sala de estar");
                b.transform.position = pos[i];
                EditorUtility.SetDirty(b.transform);
                SerializedObject sb = new SerializedObject(b);
                SerializedProperty nome = sb.FindProperty("nomeDesafio");
                if (nome != null) nome.stringValue = desc[i];
                SerializedProperty alcance = sb.FindProperty("distanciaDeColeta");
                if (alcance != null) alcance.floatValue = .55f;
                sb.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(b);
            }
            escaladaSo.Update();
            SerializedProperty extras = escaladaSo.FindProperty("objetosEscalaveisExtras");
            extras.arraySize = Plataformas.Count;
            for (int i = 0; i < Plataformas.Count; i++)
                extras.GetArrayElementAtIndex(i).objectReferenceValue = Plataformas[i];
            SerializedProperty max = escaladaSo.FindProperty("alturaMaxima");
            if (max != null) max.floatValue = .85f;
            SerializedProperty distancia = escaladaSo.FindProperty("distanciaMaxima");
            if (distancia != null) distancia.floatValue = 1.05f;
            escaladaSo.ApplyModifiedProperties();
            EditorUtility.SetDirty(escalada);

            // Patrol em zona de piso livre; o agente contorna furniture via NavMesh.
            SerializedObject si = new SerializedObject(ia);
            SerializedProperty pt = si.FindProperty("pontosPatrulha");
            if (pt != null)
            {
                Vector3[] pontos = {
                    new Vector3(.9f,0f,-3.2f), new Vector3(-2.6f,0f,-1.8f),
                    new Vector3(-2.8f,0f,3.1f), new Vector3(2.9f,0f,3.3f),
                    new Vector3(3.2f,0f,6.2f), new Vector3(-3f,0f,6.0f),
                    new Vector3(1.3f,0f,.2f)
                };
                pt.arraySize = pontos.Length;
                for (int i = 0; i < pontos.Length; i++)
                    pt.GetArrayElementAtIndex(i).vector3Value = pontos[i];
                si.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(ia);
            }

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            bool feito = false;
            try
            {
                nav.BuildNavMesh();
                EditorSceneManager.SaveScene(cena);
                feito = true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Refinamento sala: confira Bake de Sala_NavMesh. " + ex.Message);
            }
            Selection.activeGameObject = novo.gameObject;
            EditorGUIUtility.PingObject(novo.gameObject);
            EditorUtility.DisplayDialog("Sala corrigida",
                "O paredao da 6C foi ocultado e substituido por moveis reconheciveis.\n\n" +
                "Os cinco biscoitos foram mantidos e reposicionados.\n" +
                "Escalada na mesa e nas caixas atualizada.\n" +
                "Teto, paredes externas, janela, grade da bola e IA preservados.\n\n" +
                (feito ? "NavMesh reconstruida.\n" : "Refaca o Bake de Sala_NavMesh.\n") +
                "Backup: " + backup + "\n\n" +
                "Faca uma partida completa para conferir cada acesso.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Falha na correcao. Recupere o backup: " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Falha ao corrigir sala", "Veja os erros no Console. A cena anterior esta salva em:\n" + backup, "OK");
        }
    }

    private static void Estar(Transform root, Material tecido, Material azul, Material madeira, Material escuro, Material tapete, Material amarelo)
    {
        // Sofa reconhecivel com pes, assento elevado e encosto. Espaco real por baixo.
        Cubo("Tapete_Estar", root, -5.3f, .012f, -1.2f, 5.7f, .024f, 3.2f, tapete, false);
        Cubo("Sofa_Assento_Elevado", root, -6.20f, .84f, -1.28f, 3.10f, .12f, 1.62f, tecido); // baixo y=.78
        Cubo("Sofa_Encosto", root, -6.20f, 1.30f, -.49f, 3.12f, .94f, .23f, tecido);
        Cubo("Sofa_Braco_E", root, -7.80f, 1.05f, -1.28f, .23f, .68f, 1.60f, tecido);
        Cubo("Sofa_Braco_D", root, -4.60f, 1.05f, -1.28f, .23f, .68f, 1.60f, tecido);
        foreach (float dx in new [] { -1.38f, 1.38f })
            foreach (float dz in new [] { -.60f, .60f })
                Cubo("Pe_Sofa", root, -6.20f+dx, .36f, -1.28f+dz, .11f, .72f, .12f, escuro);
        for (int i = 0; i < 3; i++)
            Cubo("Almofada_Sofa_"+i, root, -7.16f+i*.96f, .955f, -1.35f, .80f, .09f, 1.05f, i%2==0?azul:amarelo, false);

        // Mesa com quatro pes e centro livre, funcionando como passagem e cobertura.
        Cubo("Mesa_Centro_Tampo", root, -4.1f, .68f, -2.55f, 2.0f, .12f, 1.0f, madeira, true, true);
        foreach (float dx in new [] { -.80f, .80f })
            foreach (float dz in new [] { -.36f, .36f })
                Cubo("Mesa_Centro_Pe", root, -4.1f+dx, .31f, -2.55f+dz, .10f, .62f, .10f, escuro);
        Cubo("Pufe_Azul", root, -2.55f, .29f, -1.7f, .82f, .58f, .82f, azul, true, true);

        // Poltrona simples: arm rests/seat/back, not wall-like rectangle.
        Cubo("Poltrona_Assento", root, -2.65f, .39f, .55f, 1.20f, .78f, 1.20f, azul, true, true);
        Cubo("Poltrona_Encosto", root, -2.65f, .92f, 1.10f, 1.20f, 1.12f, .20f, azul);
        Cubo("Poltrona_Braco_E", root, -3.28f, .59f, .55f, .14f, .95f, 1.19f, azul);
        Cubo("Poltrona_Braco_D", root, -2.02f, .59f, .55f, .14f, .95f, 1.19f, azul);
    }

    private static void Jantar(Transform root, Material madeira, Material escuro, Material azul, Material ceramica)
    {
        // Mesa real, seis lugares. Biscoito so alcancavel depois de subir na cadeira.
        Cubo("Mesa_Jantar_Tampo", root, 5.85f, 1.035f, -1.55f, 2.60f, .13f, 1.65f, madeira, true, true);
        foreach (float dx in new [] { -1.02f, 1.02f })
            foreach (float dz in new [] { -.63f, .63f })
                Cubo("Pe_Mesa_Jantar", root, 5.85f+dx, .485f, -1.55f+dz, .13f, .97f, .13f, escuro);
        Cadeira(root, "Cadeira_Escalada", 3.89f, -1.55f, madeira, azul, true);
        Cadeira(root, "Cadeira_Fundo", 7.88f, -1.60f, madeira, azul, false);
        Cadeira(root, "Cadeira_Lateral", 5.85f, -.04f, madeira, azul, false);
        Cubo("Fruteira", root, 6.48f, 1.18f, -1.85f, .47f, .14f, .36f, ceramica, false);
    }

    private static void Cadeira(Transform root, string nome, float x, float z, Material madeira, Material tecido, bool escalavel)
    {
        Cubo(nome+"_Assento", root, x, .47f, z, .74f, .11f, .76f, tecido, true, escalavel);
        Cubo(nome+"_Encosto", root, x-.31f, .76f, z, .11f, .63f, .74f, madeira);
        foreach (float dx in new [] { -.26f, .26f })
            foreach (float dz in new [] { -.26f, .26f })
                Cubo(nome+"_Pe", root, x+dx, .21f, z+dz, .085f, .42f, .085f, madeira);
    }

    private static void CantoBrinquedos(Transform root, Material tecido, Material azul, Material amarelo, Material escuro, Material papel, Material tapete)
    {
        // Forte caseiro criado com sofa, duas poltronas, mesa pequena e almofadas.
        // Nao sao corredores feitos de paredes de concreto.
        Cubo("Tapete_Das_Criancas", root, -6.2f, .011f, 4.1f, 4.3f, .02f, 3.25f, tapete, false);
        Cubo("Sofa_Canto_Assento", root, -6.07f, .36f, 5.66f, 2.62f, .72f, .85f, tecido);
        Cubo("Sofa_Canto_Encosto", root, -6.07f, .92f, 6.09f, 2.62f, 1.12f, .18f, tecido);
        Cubo("Sofa_Canto_Braco_E", root, -7.45f, .60f, 5.66f, .15f, .88f, .86f, tecido);
        Cubo("Sofa_Canto_Braco_D", root, -4.69f, .60f, 5.66f, .15f, .88f, .86f, tecido);
        Cubo("Poltrona_Forte_E", root, -8.0f, .48f, 3.25f, .75f, .95f, 1.10f, azul);
        Cubo("Poltrona_Forte_D", root, -4.20f, .48f, 3.10f, .75f, .95f, 1.10f, azul);
        Cubo("Mesa_Brinquedos_Tampo", root, -6.1f, .68f, 2.58f, 2.05f, .12f, .66f, escuro, true, true);
        foreach (float dx in new[] { -.85f, .85f })
            foreach (float dz in new[] { -.25f, .25f })
                Cubo("Mesa_Brinquedos_Pe", root, -6.1f+dx, .30f, 2.58f+dz, .10f, .60f, .10f, escuro);
        // Duas curvas com almofadas grandes: cada pilha parece brinquedo de sala.
        Cubo("Almofada_1", root, -6.95f, .35f, 3.58f, 1.42f, .70f, .55f, amarelo);
        Cubo("Almofada_2", root, -5.22f, .35f, 4.36f, 1.48f, .70f, .55f, azul);
        Cubo("Almofada_3", root, -7.22f, .27f, 4.75f, .85f, .54f, .68f, amarelo);
        Cubo("Cesto_Dos_Brinquedos", root, -4.47f, .30f, 5.20f, .78f, .60f, .78f, papel);
        Cubo("Bola_De_Borracha_Cenario", root, -5.30f, .21f, 3.6f, .35f, .42f, .35f, azul, false);
    }

    private static void Escalada(Transform root, Material papel, Material madeira, Material escuro, Material metal)
    {
        // Caixas guardadas ao lado da estante. Progressao vertical obrigatoria.
        Cubo("Caixa_01_Baixa", root, 4.08f, .21f, 3.11f, .82f, .42f, .82f, papel, true, true);
        Cubo("Caixa_02_Media", root, 5.16f, .42f, 3.78f, .82f, .84f, .82f, papel, true, true);
        Cubo("Caixa_03_Alta", root, 6.27f, .63f, 4.46f, .82f, 1.26f, .82f, papel, true, true);
        Cubo("Caixa_04_Destino", root, 7.27f, .83f, 5.35f, 1.02f, 1.66f, 1.02f, papel, true, true);
        // Prateleira bem identificavel na parede, sem ser um paredao liso.
        Cubo("Estante_Lado_E", root, 8.4f, 1.18f, 5.95f, .18f, 2.36f, 2.50f, escuro);
        Cubo("Estante_Lado_D", root, 7.70f, 1.18f, 7.05f, 1.35f, 2.36f, .16f, escuro);
        Cubo("Estante_Tampo", root, 8.05f, 2.30f, 6.0f, .88f, .13f, 2.3f, madeira);
        foreach (float h in new[] { .45f, 1.05f, 1.65f })
            Cubo("Prateleira", root, 8.05f, h, 6.0f, .84f, .09f, 2.26f, madeira);
        Cubo("Porta_Armario_Alta", root, 8.10f, 1.12f, 7.14f, .65f, 1.90f, .09f, madeira, false);
        Cubo("Alca_Armario", root, 7.88f, 1.12f, 7.22f, .045f, .35f, .05f, metal, false);
    }

    private static void Rack(Transform root, Material madeira, Material escuro, Material tv, Material metal, Material areia)
    {
        // Rack tradicional com TV; altura livre sob o tampo central e ~0.73m.
        // Estantes laterais impedem chegar no biscoito pela lateral; teto/TV visuais.
        Cubo("Tapete_TV", root, 0f, .009f, 7.45f, 4.7f, .018f, 2.6f, areia, false);
        Cubo("Rack_Modulo_Esquerdo", root, -1.45f, .42f, 7.35f, 1.10f, .84f, .90f, madeira);
        Cubo("Rack_Modulo_Direito", root, 1.45f, .42f, 7.35f, 1.10f, .84f, .90f, madeira);
        Cubo("Rack_Tampo_Central_Passagem", root, 0f, .84f, 7.35f, 1.83f, .13f, .95f, escuro); // baixo .775m
        foreach (float x in new[] { -.81f, .81f })
            Cubo("Rack_Pe_Central", root, x, .35f, 7.35f, .10f, .70f, .90f, escuro);
        // Estantes baixas prolongadas ate a parede do fundo, sem virar parede artificial.
        Cubo("Estante_Livros_Esquerda", root, -2.16f, .86f, 7.75f, .34f, 1.72f, 2.00f, madeira);
        Cubo("Estante_Livros_Direita", root, 2.16f, .86f, 7.75f, .34f, 1.72f, 2.00f, madeira);
        for (int i=0; i<3; i++)
        {
            Cubo("Livros_Visuais_E", root, -2.16f, .43f+i*.43f, 7.4f, .36f, .23f, .36f, areia, false);
            Cubo("Livros_Visuais_D", root, 2.16f, .43f+i*.43f, 7.4f, .36f, .23f, .36f, areia, false);
        }
        Cubo("TV_Tela", root, 0f, 1.43f, 8.13f, 2.05f, 1.10f, .13f, tv, false);
        Cubo("TV_Suporte", root, 0f, .93f, 8.03f, .34f, .12f, .37f, metal, false);
        Cubo("Vaso_Decorativo", root, 1.63f, 1.00f, 7.31f, .25f, .26f, .25f, areia, false);
    }

    private static void Decoracao(Transform root, Material madeira, Material escuro, Material ceramica, Material folhas, Material tapete, Material azul, Material amarelo)
    {
        // Itens domesticos com colliders apenas onde existe volume significativo.
        Cubo("Tapete_Central", root, .1f, .010f, .5f, 4.2f, .020f, 3.2f, tapete, false);
        Cubo("Mesa_Apoio_Tampo", root, 1.9f, .63f, .8f, .83f, .12f, .80f, madeira, true, true);
        Cubo("Mesa_Apoio_Pe", root, 1.9f, .30f, .8f, .13f, .60f, .13f, escuro);
        Cubo("Vaso_Planta_01", root, -8.2f, .30f, 7.55f, .52f, .60f, .52f, ceramica);
        Cubo("Folhas_01", root, -8.2f, 1.05f, 7.55f, .80f, .85f, .75f, folhas, false);
        Cubo("Vaso_Planta_02", root, 8.0f, .30f, -3.8f, .50f, .60f, .50f, ceramica);
        Cubo("Folhas_02", root, 8.0f, .97f, -3.8f, .75f, .80f, .75f, folhas, false);
        Cubo("Banquinho_Escalavel", root, 2.70f, .28f, 1.80f, .84f, .56f, .84f, madeira, true, true);
        Cubo("Caixa_Jogos", root, -3.60f, .23f, 6.8f, .78f, .46f, .72f, amarelo);
        Cubo("Pufe_Extra", root, 2.65f, .29f, -1.6f, .85f, .58f, .85f, azul, true, true);
    }

    private static Transform Grupo(string nome, Transform pai)
    {
        GameObject g = new GameObject(nome);
        g.transform.SetParent(pai, false);
        Undo.RegisterCreatedObjectUndo(g, "Criar grupo sala de estar");
        return g.transform;
    }
    private static void Ativar(GameObject g, bool ativo)
    {
        if (g == null || g.activeSelf == ativo) return;
        Undo.RecordObject(g, "Ocultar cenario antigo");
        g.SetActive(ativo);
        EditorUtility.SetDirty(g);
    }
    private static GameObject Cubo(string nome, Transform pai, float x,float y,float z, float sx,float sy,float sz,
        Material material, bool colidir = true, bool escalavel = false)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nome;
        go.transform.SetParent(pai, false);
        go.transform.localPosition = new Vector3(x,y,z);
        go.transform.localScale = new Vector3(sx,sy,sz);
        go.GetComponent<Renderer>().sharedMaterial = material;
        BoxCollider col = go.GetComponent<BoxCollider>();
        col.enabled = colidir;
        if (colidir && escalavel) Plataformas.Add(col);
        Undo.RegisterCreatedObjectUndo(go, "Adicionar movel da sala: " + nome);
        return go;
    }
    private static Material Mat(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(Materiais))
        {
            if (!AssetDatabase.IsValidFolder("Assets/_SausageRun3D"))
                AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        }
        string path = Materiais + "/" + nome + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (sh == null) sh = Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m,path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", cor);
        if (m.HasProperty("_Color")) m.SetColor("_Color", cor);
        EditorUtility.SetDirty(m);
        return m;
    }
}
