#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 31F: utilitario apenas de selecao no Editor.
/// Nao cria, move, escala, rotaciona, ativa ou modifica objetos/cenas.
/// Substitui o seletor 31E para funcionar mesmo sem selecao na Hierarchy.
/// </summary>
public static class SausageRunCorrecao31E_SelecionarBau
{
    private const string MenuAntigo = "Sausage Run/31E - Selecionar BAU INTEIRO para reposicionar";
    private const string MenuNovo = "Sausage Run/31F - Localizar baus e selecionar para mover";

    [MenuItem(MenuAntigo)]
    private static void AbrirMenuAntigo() { SelecionarOuListar(); }

    [MenuItem(MenuNovo)]
    private static void AbrirMenuNovo() { JanelaSelecaoBaus.Abrir(); }

    private static void SelecionarOuListar()
    {
        Transform atual = Selection.activeTransform;
        if (atual != null)
        {
            BauTesouroEsconderijo bau = atual.GetComponentInParent<BauTesouroEsconderijo>(true);
            if (bau != null && bau.gameObject.scene.IsValid())
            {
                Selecionar(bau);
                return;
            }
        }
        // Nenhuma selecao, ou objeto selecionado nao pertence a um bau:
        // abrir lista dos baus existentes em vez de mostrar erro.
        JanelaSelecaoBaus.Abrir();
    }

    internal static List<BauTesouroEsconderijo> EncontrarNaCena()
    {
        var encontrados = new List<BauTesouroEsconderijo>();
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            GameObject[] raizes = scene.GetRootGameObjects();
            foreach (GameObject raiz in raizes)
            {
                if (raiz == null) continue;
                // Inclui baus desativados, mas ignora assets fora da cena.
                BauTesouroEsconderijo[] componentes = raiz.GetComponentsInChildren<BauTesouroEsconderijo>(true);
                foreach (BauTesouroEsconderijo componente in componentes)
                    if (componente != null && !encontrados.Contains(componente))
                        encontrados.Add(componente);
            }
        }
        encontrados.Sort((a, b) => string.CompareOrdinal(Caminho(a.transform), Caminho(b.transform)));
        return encontrados;
    }

    internal static string Caminho(Transform t)
    {
        if (t == null) return "(desconhecido)";
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }

    internal static void Selecionar(BauTesouroEsconderijo bau)
    {
        if (bau == null) return;
        Selection.activeGameObject = bau.gameObject;
        EditorGUIUtility.PingObject(bau.gameObject);
        // Somente muda a selecao no Editor; nao toca no Transform.
    }
}

/// <summary>
/// Exibe os baus presentes na(s) cena(s) aberta(s), sem alterar nenhum objeto.
/// </summary>
public sealed class JanelaSelecaoBaus : EditorWindow
{
    private Vector2 rolagem;
    private List<BauTesouroEsconderijo> baus = new List<BauTesouroEsconderijo>();

    public static void Abrir()
    {
        JanelaSelecaoBaus janela = GetWindow<JanelaSelecaoBaus>("Selecionar baú para mover");
        janela.minSize = new Vector2(500, 250);
        janela.Atualizar();
        janela.Show();
    }

    private void OnFocus() { Atualizar(); }

    private void Atualizar()
    {
        baus = SausageRunCorrecao31E_SelecionarBau.EncontrarNaCena();
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("CORREÇÃO 31F — Selecionar o baú inteiro", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Escolha o baú que deseja mover. A ferramenta apenas SELECIONA o objeto raiz que contém " +
            "BauTesouroEsconderijo — não altera aparência, posição, tampa, scripts nem a cena.\n" +
            "Após selecionar, use W na Scene View ou Transform > Position no Inspector.", MessageType.Info);

        if (GUILayout.Button("Atualizar lista de baús", GUILayout.Height(27))) Atualizar();
        EditorGUILayout.Space(4);

        if (baus == null || baus.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "Nenhum componente BauTesouroEsconderijo foi encontrado nas cenas abertas. " +
                "Verifique se a cena Sala está aberta e se os baús da Etapa 31 possuem esse componente.",
                MessageType.Warning);
            return;
        }

        EditorGUILayout.LabelField("Baús encontrados: " + baus.Count, EditorStyles.boldLabel);
        rolagem = EditorGUILayout.BeginScrollView(rolagem);
        foreach (BauTesouroEsconderijo bau in baus)
        {
            if (bau == null) continue;
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(SausageRunCorrecao31E_SelecionarBau.Caminho(bau.transform), EditorStyles.boldLabel);
            Vector3 pos = bau.transform.position;
            EditorGUILayout.LabelField("Posição atual (mundo): " +
                pos.x.ToString("F2") + ", " + pos.y.ToString("F2") + ", " + pos.z.ToString("F2"));
            if (!bau.gameObject.activeInHierarchy)
                EditorGUILayout.HelpBox("Este baú está desativado na Hierarchy.", MessageType.Warning);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Selecionar BAÚ INTEIRO", GUILayout.Height(28)))
                SausageRunCorrecao31E_SelecionarBau.Selecionar(bau);
            if (GUILayout.Button("Selecionar e focar", GUILayout.Height(28)))
            {
                SausageRunCorrecao31E_SelecionarBau.Selecionar(bau);
                if (SceneView.lastActiveSceneView != null)
                    SceneView.lastActiveSceneView.FrameSelected();
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Mova sempre o objeto raiz selecionado. Não mova apenas Tampa_Madeira, Tampa_Pivo, Fundo_Bau ou a fechadura.",
            MessageType.None);
    }
}
#endif
