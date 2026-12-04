using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Integra a pendurada a sala realista (6D) ou desafiadora (6E),
/// sem recriar a cena ou duplicar biscoitos.
/// </summary>
public static class SausageRunPendurarSetup
{
    private const string Raiz = "SausageRun_Prototipo";
    private const string Fase = "07_Desafio_Biscoitos";
    private const string Materiais = "Assets/_SausageRun3D/Materials";
    private const string Grupo = "08_Detalhes_Penduradas";

    [MenuItem("Sausage Run/8 - Ativar pendurada em moveis")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Sausage Run", "Pare o Play antes de aplicar a etapa 8.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        GameObject jogador = GameObject.Find("Scooby");
        GameObject root = GameObject.Find(Raiz);
        if (string.IsNullOrEmpty(cena.path) || jogador == null || root == null ||
            jogador.GetComponent<ScoobyController>() == null || jogador.GetComponent<ScoobyEscalada>() == null)
        {
            EditorUtility.DisplayDialog("Sausage Run",
                "Abra e salve Sala com o ScoobyController e ScoobyEscalada instalados.", "OK");
            return;
        }

        Transform fase = root.transform.Find(Fase);
        Transform curso = fase != null ? fase.Find("06E_Sala_Mais_Desafiadora") : null;
        bool versao6E = curso != null && curso.gameObject.activeInHierarchy;
        if (!versao6E) curso = fase != null ? fase.Find("06D_SalaDeEstar_ComDesafios") : null;
        if (curso == null || !curso.gameObject.activeInHierarchy)
        {
            EditorUtility.DisplayDialog("Sausage Run",
                "Aplique antes a sala realista 6D ou a sala desafiadora 6E. Nenhum objeto foi alterado.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run — Etapa 8",
            "Ativar a mecanica de agarrar bordas altas (sem E)?\n\n" +
            "• Espaco para saltar; agarrar automaticamente na descida\n" +
            "• A/D: mover pendurado; W: subir; S: soltar\n" +
            "• Sofa: pendurar no encosto para alcancar o canto esquerdo\n" +
            "• Mesa, aparador, caixas e estante com bordas especificas\n" +
            "• Ultimo trecho da estante exige mover lateralmente\n\n" +
            "Uma copia de seguranca da cena sera criada.", "Aplicar", "Cancelar"))
            return;

        string pastaBackup = "Assets/_SausageRun3D/Scenes";
        if (!AssetDatabase.IsValidFolder(pastaBackup))
        {
            EditorUtility.DisplayDialog("Sausage Run", "Pasta de cenas nao encontrada: " + pastaBackup, "OK");
            return;
        }
        string backup = AssetDatabase.GenerateUniqueAssetPath(pastaBackup + "/Sala_BACKUP_AntesPendurar.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Sausage Run", "Nao foi possivel criar backup. Operacao cancelada.", "OK");
            return;
        }

        try
        {
            ScoobyPendurar pendurar = jogador.GetComponent<ScoobyPendurar>();
            if (pendurar == null) pendurar = Undo.AddComponent<ScoobyPendurar>(jogador);
            pendurar.enabled = true;
            EditorUtility.SetDirty(pendurar);

            Transform anterior = curso.Find(Grupo);
            if (anterior != null) Undo.DestroyObjectImmediate(anterior.gameObject);
            Transform detalhes = new GameObject(Grupo).transform;
            detalhes.SetParent(curso, false);
            Undo.RegisterCreatedObjectUndo(detalhes.gameObject, "Detalhes de pendurada");

            HashSet<Collider> requerPendurada = new HashSet<Collider>();
            Transform sofa, mesa, estantes;
            if (versao6E)
            {
                sofa = curso.Find("01_Estar_Desafiador");
                mesa = curso.Find("02_Jantar_Desafiador");
                estantes = curso.Find("04_Estante_e_Caixas");
            }
            else
            {
                sofa = curso.Find("01_Estar_Sofa_Mesa_Poltronas");
                mesa = curso.Find("02_Jantar_Cadeiras");
                estantes = curso.Find("04_Caixas_e_Estante_Escalavel");
            }

            if (sofa == null || mesa == null || estantes == null)
                throw new InvalidOperationException("Nao achei os grupos de sofa, jantar e estante na sala ativa.");

            // O sofazinho do canto inferior esquerdo recupera o percurso dificil:
            // subir no assento, saltar, agarrar o ENCOSTO e passar para o outro lado.
            string nomeEncosto = versao6E ? "Sofa_Acesso_Encosto" : "Sofa_Encosto";
            Transform encosto = sofa.Find(nomeEncosto);
            if (encosto != null)
            {
                Undo.RecordObject(encosto, "Permitir apoio sobre o encosto do sofa");
                Vector3 escala = encosto.localScale;
                escala.z = .64f; // largura real suficiente para o Scooby apoiar os pes
                encosto.localScale = escala;
                EditorUtility.SetDirty(encosto);
                AdicionarBorda(encosto, 0f, requerPendurada);
            }

            string mesaNome = versao6E ? "Mesa_Jantar" : "Mesa_Jantar_Tampo";
            AdicionarBorda(mesa.Find(mesaNome), .38f, requerPendurada);
            if (versao6E)
                AdicionarBorda(mesa.Find("Aparador_Alto_Tampo"), .88f, requerPendurada);

            string[] caixas = versao6E ?
                new [] { "Caixa_C", "Caixa_D", "Caixa_E" } :
                new [] { "Caixa_03_Alta", "Caixa_04_Destino" };
            foreach (string nome in caixas)
                AdicionarBorda(estantes.Find(nome), 0f, requerPendurada);

            // Desafio final: hang na prateleira, deslize A/D ate o espaco sem livros,
            // so entao W consegue subir. A fisica impede atravessar livros com colisao.
            Transform prateleira = estantes.Find(versao6E ? "Estante_Topo" : "Estante_Tampo");
            if (prateleira != null)
            {
                AdicionarBorda(prateleira, 1.3f, requerPendurada);
                Material corLivros = CriarMaterial("8_Livros_Laranja", new Color(.76f, .38f, .23f));
                Material corLivros2 = CriarMaterial("8_Livros_Azul", new Color(.23f, .39f, .61f));
                Bounds b = prateleira.GetComponent<Collider>().bounds;
                // Tres pilhas impedem subir logo na primeira posicao.
                // Deixamos o ultimo pedaco da prateleira livre para escalar.
                for (int i = 0; i < 3; i++)
                {
                    float z = b.min.z + .28f + .39f * i;
                    CriarCubo("Livros_Bloqueio_" + (i + 1), detalhes,
                        new Vector3(b.center.x, b.max.y + .17f, z),
                        new Vector3(Mathf.Min(.54f, b.size.x - .08f), .34f, .33f),
                        i % 2 == 0 ? corLivros : corLivros2);
                }

                // Move SOMENTE o quarto biscoito, sem criar item adicional.
                MonoBehaviour desafio = fase.GetComponent("DesafioBiscoitos") as MonoBehaviour;
                if (desafio != null)
                {
                    SerializedObject sd = new SerializedObject(desafio);
                    SerializedProperty list = sd.FindProperty("biscoitos");
                    if (list != null && list.isArray && list.arraySize == 5)
                    {
                        Component bis = list.GetArrayElementAtIndex(3).objectReferenceValue as Component;
                        if (bis != null)
                        {
                            Undo.RecordObject(bis.transform, "Mover quarto biscoito para prateleira");
                            bis.transform.position = new Vector3(b.center.x, b.max.y + .44f, b.max.z - .43f);
                            EditorUtility.SetDirty(bis.transform);
                            // Ao jogar, o BiscoitoColetavel armazena a nova posicao em Awake.
                        }
                    }
                }
            }

            // Nao deixar o E pular diretamente as etapas altas. Mantemos E nas caixas baixas
            // e na janela como antes. Marcadores de borda assumem o controle nas altas.
            ScoobyEscalada escalada = jogador.GetComponent<ScoobyEscalada>();
            SerializedObject so = new SerializedObject(escalada);
            SerializedProperty extras = so.FindProperty("objetosEscalaveisExtras");
            if (extras != null && extras.isArray)
            {
                List<UnityEngine.Object> manter = new List<UnityEngine.Object>();
                for (int i = 0; i < extras.arraySize; i++)
                {
                    UnityEngine.Object objeto = extras.GetArrayElementAtIndex(i).objectReferenceValue;
                    if (objeto is Collider col && requerPendurada.Contains(col)) continue;
                    if (objeto != null) manter.Add(objeto);
                }
                extras.arraySize = manter.Count;
                for (int i = 0; i < manter.Count; i++)
                    extras.GetArrayElementAtIndex(i).objectReferenceValue = manter[i];
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(escalada);
            }

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);

            bool bakeOk = false;
            GameObject nav = GameObject.Find("Sala_NavMesh");
            NavMeshSurface surface = nav != null ? nav.GetComponent<NavMeshSurface>() : null;
            if (surface != null)
            {
                try { surface.BuildNavMesh(); EditorSceneManager.SaveScene(cena); bakeOk = true; }
                catch (Exception ex) { Debug.LogWarning("Etapa 8: refaca Bake da NavMesh se preciso. " + ex.Message); }
            }

            Selection.activeGameObject = detalhes.gameObject;
            EditorGUIUtility.PingObject(detalhes.gameObject);
            EditorUtility.DisplayDialog("Sausage Run — Pendurada aplicada",
                "ScoobyPendurar instalado. Bordas altas configuradas no sofa, jantar, caixas e estante.\n\n" +
                "Espaco: pule perto da borda\n" +
                "A/D: desloque pendurado\n" +
                "W: suba se houver espaco\n" +
                "S: solte\n\n" +
                "O quarto biscoito passou para o alto da estante, depois das pilhas de livros.\n" +
                (bakeOk ? "NavMesh atualizada.\n" : "Confira o Bake da NavMesh.\n") +
                "Backup: " + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Sausage Run Etapa 8: falha. Recupere o backup: " + backup + "\n" + ex);
            EditorUtility.DisplayDialog("Erro na Etapa 8", "Veja o Console. Um backup da cena foi salvo em:\n" + backup, "OK");
        }
    }

    private static void AdicionarBorda(Transform t, float alturaMinimaOrigem, HashSet<Collider> requer)
    {
        if (t == null) return;
        BoxCollider col = t.GetComponent<BoxCollider>();
        if (col == null || !col.enabled) return;
        BordaPenduravel b = t.GetComponent<BordaPenduravel>();
        if (b == null) b = Undo.AddComponent<BordaPenduravel>(t.gameObject);
        Undo.RecordObject(b, "Configurar borda penduravel");
        b.alturaMinimaOrigem = alturaMinimaOrigem;
        b.distanciaMaxima = .68f;
        b.permiteSubir = true;
        EditorUtility.SetDirty(b);
        requer.Add(col);
    }

    private static GameObject CriarCubo(string nome, Transform parent, Vector3 pos, Vector3 escala, Material m)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = nome;
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.localScale = escala;
        g.GetComponent<Renderer>().sharedMaterial = m;
        Undo.RegisterCreatedObjectUndo(g, "Criar detalhe da estante");
        return g;
    }

    private static Material CriarMaterial(string nome, Color cor)
    {
        if (!AssetDatabase.IsValidFolder(Materiais))
            AssetDatabase.CreateFolder("Assets/_SausageRun3D", "Materials");
        string path = Materiais + "/" + nome + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", cor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", cor);
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
