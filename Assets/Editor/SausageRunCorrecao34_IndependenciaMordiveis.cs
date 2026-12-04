#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 34: separa os objetos que podem ser mordidos em instancias
/// independentes, SEM recriar moveis ou alterar sua pose em coordenadas globais.
/// </summary>
public sealed class SausageRunCorrecao34_IndependenciaMordiveis : EditorWindow
{
    private const string Menu = "Sausage Run/34 - Tornar copias mordiveis independentes";
    private const string Grupo = "34_MoveisMordiveis_Independentes";
    private const string PastaBackup = "Assets/_SausageRun3D/Scenes";

    private Vector2 scroll;
    private List<ObjetoMordivel> encontrados = new List<ObjetoMordivel>();
    private int aninhados;
    private int nomesDuplicados;

    [MenuItem(Menu)]
    public static void Abrir()
    {
        var janela = GetWindow<SausageRunCorrecao34_IndependenciaMordiveis>(true,
            "Correcao 34 - Mordiveis independentes", true);
        janela.minSize = new Vector2(650f, 430f);
        janela.Diagnosticar();
        janela.Show();
    }

    private void OnEnable()
    {
        EditorApplication.hierarchyChanged += AoAlterarHierarchy;
    }

    private void OnDisable()
    {
        EditorApplication.hierarchyChanged -= AoAlterarHierarchy;
    }

    private void AoAlterarHierarchy()
    {
        if (!EditorApplication.isPlayingOrWillChangePlaymode)
            Diagnosticar();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("CORRECAO 34 | Mover apenas o movel mordido", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Cada banco, bau ou movel com ObjetoMordivel deve ser independente, " +
            "mesmo quando e copia de outro. Esta ferramenta separa os objetos " +
            "mordiveis sob um grupo neutro (sem controlador de movimento), " +
            "preservando a posicao, rotacao e escala mundial de cada um.\n\n" +
            "Nao recria geometria, nao altera a fase e nao mexe no Scooby nem na Maria.",
            MessageType.Info);

        if (GUILayout.Button("VERIFICAR OBJETOS MORDIVEIS DA CENA", GUILayout.Height(32)))
            Diagnosticar();

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Objetos mordiveis identificados", encontrados.Count.ToString());
        EditorGUILayout.LabelField("Objetos dentro de outro mordivel", aninhados.ToString());
        EditorGUILayout.LabelField("Nomes que aparecem repetidos", nomesDuplicados.ToString());

        if (aninhados > 0)
            EditorGUILayout.HelpBox("Foram encontrados objetos mordiveis aninhados. " +
                "Eles podem herdar a movimentacao do pai. Aplique a separacao para corrigir.", MessageType.Warning);
        else if (nomesDuplicados > 0)
            EditorGUILayout.HelpBox("Existem copias com nomes semelhantes. " +
                "Ter o mesmo nome nao deveria sincronizar o movimento; " +
                "o reparo garante que cada uma tenha sua propria raiz de movimentacao.", MessageType.Info);
        else
            EditorGUILayout.HelpBox("Nenhum aninhamento direto entre mordiveis foi encontrado. " +
                "A separacao ainda remove dependencias de grupos pais que possam se mover.", MessageType.Info);

        EditorGUILayout.Space(6);
        foreach (ObjetoMordivel m in encontrados)
        {
            if (m == null) continue;
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.ObjectField(m, typeof(ObjetoMordivel), true);
                if (GUILayout.Button("Localizar", GUILayout.Width(76)))
                {
                    Selection.activeGameObject = m.gameObject;
                    EditorGUIUtility.PingObject(m.gameObject);
                }
            }
        }

        EditorGUILayout.Space(12);
        GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode && encontrados.Count > 0;
        if (GUILayout.Button("CRIAR BACKUP E SEPARAR OS MOVEIS", GUILayout.Height(43)))
            Aplicar();
        GUI.enabled = true;
        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "O grupo criado serve SOMENTE para organizar. Mova/duplique os " +
            "moveis individualmente, nunca o grupo 34_MoveisMordiveis_Independentes. " +
            "Os componentes PercursoJanelaMordida continuam apontando para " +
            "as mesmas instancias do banco e bau.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static List<ObjetoMordivel> Todos(Scene cena)
    {
        var lista = new List<ObjetoMordivel>();
        if (!cena.IsValid()) return lista;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            lista.AddRange(raiz.GetComponentsInChildren<ObjetoMordivel>(true));
        return lista.Where(m => m != null).Distinct().ToList();
    }

    private void Diagnosticar()
    {
        Scene cena = SceneManager.GetActiveScene();
        encontrados = Todos(cena);
        aninhados = encontrados.Count(m => m.transform.parent != null &&
            m.transform.parent.GetComponentInParent<ObjetoMordivel>() != null);

        nomesDuplicados = encontrados.GroupBy(m => NomeBase(m.name))
            .Count(g => g.Count() > 1);
        Repaint();
    }

    private static string NomeBase(string nome)
    {
        if (string.IsNullOrEmpty(nome)) return "";
        string n = nome.Trim();
        if (n.EndsWith("(Clone)", StringComparison.OrdinalIgnoreCase))
            n = n.Substring(0, n.Length - 7).Trim();
        int abre = n.LastIndexOf(" (", StringComparison.Ordinal);
        if (abre >= 0 && n.EndsWith(")", StringComparison.Ordinal))
        {
            string indice = n.Substring(abre + 2, n.Length - abre - 3);
            if (int.TryParse(indice, out _)) n = n.Substring(0, abre);
        }
        return n;
    }

    private static int Profundidade(Transform tf)
    {
        int valor = 0;
        for (Transform atual = tf.parent; atual != null; atual = atual.parent) valor++;
        return valor;
    }

    private static void GarantirPasta(string caminho)
    {
        string[] partes = caminho.Split('/');
        string atual = partes[0];
        for (int i = 1; i < partes.Length; i++)
        {
            string proximo = atual + "/" + partes[i];
            if (!AssetDatabase.IsValidFolder(proximo)) AssetDatabase.CreateFolder(atual, partes[i]);
            atual = proximo;
        }
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 34", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 34", "Abra e salve a cena Sala antes de aplicar.", "OK");
            return;
        }
        Diagnosticar();
        if (encontrados.Count == 0) return;
        if (!EditorUtility.DisplayDialog("Correcao 34 - Confirmacao",
            "Separar " + encontrados.Count + " moveis mordiveis em instancias independentes?\n\n" +
            "A posicao, rotacao e escala VISUAL serao preservadas. " +
            "As referencias dos percursos permanecem validas. " +
            "Um backup sera criado antes de alterar a Hierarchy.", "Criar backup e corrigir", "Cancelar"))
            return;

        GarantirPasta(PastaBackup);
        string caminhoBackup = AssetDatabase.GenerateUniqueAssetPath(
            PastaBackup + "/Sala_BACKUP_Antes34_Mordiveis.unity");
        if (!EditorSceneManager.SaveScene(cena, caminhoBackup, true))
        {
            EditorUtility.DisplayDialog("Correcao 34", "Falha ao criar o backup. Nada foi alterado.", "OK");
            return;
        }

        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Correcao 34 - Objetos mordiveis independentes");
        try
        {
            GameObject grupo = null;
            foreach (GameObject raiz in cena.GetRootGameObjects())
                if (raiz.name == Grupo) { grupo = raiz; break; }
            if (grupo == null)
            {
                grupo = new GameObject(Grupo);
                Undo.RegisterCreatedObjectUndo(grupo, "Criar grupo neutro de moveis");
                grupo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                grupo.transform.localScale = Vector3.one;
            }

            // O grupo nao possui Rigidbody, Collider ou script de movimento.
            // A ordem do mais profundo para o mais raso trata tambem copias aninhadas.
            List<ObjetoMordivel> lista = encontrados.OrderByDescending(m => Profundidade(m.transform)).ToList();
            int movidos = 0;
            int rigidbodies = 0;
            foreach (ObjetoMordivel mordivel in lista)
            {
                if (mordivel == null) continue;
                Transform tf = mordivel.transform;
                if (tf.parent != grupo.transform)
                {
                    Vector3 posicaoMundo = tf.position;
                    Quaternion rotacaoMundo = tf.rotation;
                    Vector3 escalaMundo = tf.lossyScale;
                    Undo.SetTransformParent(tf, grupo.transform, "Separar copia mordivel");
                    Undo.RecordObject(tf, "Preservar pose mundial do movel");
                    tf.SetPositionAndRotation(posicaoMundo, rotacaoMundo);
                    // O grupo neutro tem escala (1,1,1).
                    tf.localScale = escalaMundo;
                    movidos++;
                }

                Rigidbody rb = tf.GetComponent<Rigidbody>();
                if (rb == null)
                {
                    rb = Undo.AddComponent<Rigidbody>(tf.gameObject);
                    rigidbodies++;
                }
                Undo.RecordObject(rb, "Rigidbody exclusivo do movel");
                rb.isKinematic = true;
                rb.useGravity = false;
                rb.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
                EditorUtility.SetDirty(rb);
            }
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            Undo.CollapseUndoOperations(grupoUndo);
            Diagnosticar();
            EditorUtility.DisplayDialog("Correcao 34 aplicada",
                "Moveis reorganizados: " + movidos + "\n" +
                "Rigidbody individual adicionado: " + rigidbodies + "\n" +
                "Objetos mordiveis totais: " + lista.Count + "\n\n" +
                "Backup: " + caminhoBackup + "\n\n" +
                "Teste mover o banco do corredor: a copia da sala deve permanecer parada.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            Undo.RevertAllDownToGroup(grupoUndo);
            EditorUtility.DisplayDialog("Correcao 34 - Erro",
                "Nao foi possivel concluir. As alteracoes foram revertidas.\n" +
                "Backup: " + caminhoBackup + "\nConfira o Console.", "OK");
        }
    }
}
#endif
