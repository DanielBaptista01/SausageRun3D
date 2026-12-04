using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Corrige o problema em que selecionar Biscoito_3 destaca os cinco ossinhos:
/// varios MeshRenderers de biscoitos distintos foram colocados sob o mesmo
/// Modelo_Osso. Redistribui as pecas pelos cinco objetos de coleta preservando
/// seu visual em coordenadas de mundo (sem recriar biscoitos nem mover moveis).
/// </summary>
public static class SausageRunCorrecao37_BiscoitosIndividuais
{
    private const string Menu = "Sausage Run/37 - Reparar 5 biscoitos independentes";
    private const float DistanciaAgrupamento = 0.42f;
    private const float DistanciaMaximaPonta = 1.05f;

    private sealed class GrupoVisual
    {
        public Vector3 centro;
        public readonly List<Renderer> corpos = new List<Renderer>();
        public readonly List<Renderer> pontas = new List<Renderer>();
        public IEnumerable<Renderer> Pecas => corpos.Concat(pontas);
    }

    [MenuItem(Menu)]
    private static void Reparar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 37", "Saia do Play Mode antes de corrigir a cena.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 37", "Abra e salve primeiro a cena Sala.", "OK");
            return;
        }

        List<DesafioBiscoitos> desafios = BuscarComponentesCena<DesafioBiscoitos>(cena);
        if (desafios.Count != 1)
        {
            EditorUtility.DisplayDialog("Correcao 37 - diagnostico",
                "Preciso de exatamente um DesafioBiscoitos nesta cena. Encontrados: " + desafios.Count +
                ". Nao alterei nada.", "OK");
            return;
        }

        DesafioBiscoitos desafio = desafios[0];
        List<BiscoitoColetavel> todos = BuscarComponentesCena<BiscoitoColetavel>(cena);
        List<BiscoitoColetavel> biscoitos = new List<BiscoitoColetavel>();
        BiscoitoColetavel[] registrados = desafio.biscoitos;
        bool listaRegistradaOK = registrados != null && registrados.Length == 5 &&
            registrados.All(b => b != null && b.gameObject.scene == cena) &&
            registrados.Distinct().Count() == 5;

        if (listaRegistradaOK)
            biscoitos.AddRange(registrados);
        else if (todos.Count == 5)
            biscoitos.AddRange(todos);
        else
        {
            EditorUtility.DisplayDialog("Correcao 37 - referencias ambiguas",
                "A missao nao tem cinco referencias distintas.\n" +
                "Componentes BiscoitoColetavel encontrados: " + todos.Count + "\n" +
                "Entradas no array da missao: " + (registrados == null ? 0 : registrados.Length) +
                "\n\nNada foi modificado. Confira o componente DesafioBiscoitos no Inspector.", "OK");
            return;
        }

        GameObject scooby = GameObject.Find("Scooby");
        if (scooby == null)
        {
            EditorUtility.DisplayDialog("Correcao 37", "Nao encontrei o GameObject Scooby.", "OK");
            return;
        }

        // Recolher apenas os modelos dentro dos cinco objetos cadastrados.
        HashSet<Renderer> renderers = new HashSet<Renderer>();
        foreach (BiscoitoColetavel b in biscoitos)
            foreach (Renderer r in b.GetComponentsInChildren<Renderer>(true))
                if (r != null && (Corpo(r.name) || Ponta(r.name)))
                    renderers.Add(r);

        List<Renderer> corpos = renderers.Where(r => Corpo(r.name))
            .OrderBy(r => r.bounds.center.x).ThenBy(r => r.bounds.center.z).ToList();
        List<Renderer> pontas = renderers.Where(r => Ponta(r.name)).ToList();

        List<GrupoVisual> grupos = AgruparCorpos(corpos);
        string contagem = "Coletores: " + biscoitos.Count +
            " | Corpos visuais: " + corpos.Count +
            " | Grupos espaciais: " + grupos.Count +
            " | Pontas: " + pontas.Count;

        if (grupos.Count != 5)
        {
            EditorUtility.DisplayDialog("Correcao 37 - verificar modelos",
                contagem + "\n\nNao foi possivel identificar cinco modelos visuais em lugares distintos " +
                "com seguranca. Nenhuma alteracao foi feita.\n\n" +
                "Envie esta contagem e uma captura com a Hierarchy dos biscoitos expandida.", "OK");
            return;
        }

        // Cada ponta do osso vai para o corpo visual mais proximo.
        int pontasMuitoDistantes = 0;
        foreach (Renderer ponta in pontas)
        {
            GrupoVisual proximo = grupos.OrderBy(g =>
                (g.centro - ponta.bounds.center).sqrMagnitude).First();
            if (Vector3.Distance(proximo.centro, ponta.bounds.center) > DistanciaMaximaPonta)
                pontasMuitoDistantes++;
            else
                proximo.pontas.Add(ponta);
        }

        if (pontasMuitoDistantes > 0)
        {
            EditorUtility.DisplayDialog("Correcao 37 - modelos desalinhados",
                contagem + "\n" + pontasMuitoDistantes +
                " pecas estao longe de qualquer corpo visual.\n\n" +
                "Para nao separar pecas erradas, o reparo foi cancelado. " +
                "Nenhum objeto foi modificado.", "OK");
            return;
        }

        BiscoitoColetavel[] raizes = biscoitos
            .OrderBy(b => NumeroBiscoito(b.name))
            .ThenBy(b => b.name, StringComparer.OrdinalIgnoreCase).ToArray();

        int[] atribuicao = MelhorAtribuicao(raizes, grupos);
        if (atribuicao == null)
        {
            EditorUtility.DisplayDialog("Correcao 37", "Nao consegui associar os modelos aos cinco coletores.", "OK");
            return;
        }

        string resumo = contagem + "\n\nMODELOS → COLETORES:\n";
        float maiorDesvio = 0f;
        for (int i = 0; i < raizes.Length; i++)
        {
            GrupoVisual g = grupos[atribuicao[i]];
            float distancia = Vector3.Distance(raizes[i].transform.position, g.centro);
            maiorDesvio = Mathf.Max(maiorDesvio, distancia);
            resumo += "• " + raizes[i].name + "\n    posicao: " +
                g.centro.ToString("F2") + " | distancia do antigo collider: " +
                distancia.ToString("F2") + " m | pecas: " +
                (g.corpos.Count + g.pontas.Count) + "\n";
        }

        if (maiorDesvio > 2.0f)
            resumo += "\nATENCAO: um ou mais coletores estavam bem afastados do modelo visual. " +
                      "A posicao dos MODELOS sera preservada, e o collider passara a acompanha-los.\n";
        resumo += "\nO reparo nao muda as posicoes VISIVEIS dos cinco modelos, " +
                  "nem mexe nos moveis, nos materiais ou nos percursos.";

        if (!EditorUtility.DisplayDialog("Correcao 37 - conferir antes de aplicar",
                resumo, "BACKUP E CORRIGIR", "Cancelar"))
            return;

        if (!CriarBackup(cena, out string backup, out string erro))
        {
            EditorUtility.DisplayDialog("Correcao 37", "Falha ao criar backup: " + erro +
                "\nNenhuma alteracao aplicada.", "OK");
            return;
        }

        try
        {
            AplicarReparo(cena, desafio, raizes, grupos, atribuicao, scooby.transform);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            EditorUtility.DisplayDialog("Correcao 37 - concluida",
                "Os cinco ossinhos agora pertencem a cinco objetos separados.\n" +
                "Cada collider acompanha seu modelo e cada coleta conta apenas uma vez.\n\n" +
                "Backup salvo em:\n" + backup +
                "\n\nTESTE: no Play Mode, encoste em um biscoito. " +
                "O contador deve ir a 1/5, sem sumir com os outros quatro.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Correcao 37 - erro",
                "Erro durante a reparacao. Use Ctrl+Z ou restaure o backup:\n" + backup +
                "\n\nDetalhes no Console:\n" + ex.Message, "OK");
        }
    }

    private static void AplicarReparo(Scene cena, DesafioBiscoitos desafio,
        BiscoitoColetavel[] raizes, List<GrupoVisual> grupos, int[] atribuicao,
        Transform scooby)
    {
        Undo.IncrementCurrentGroup();
        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Correcao 37 - separar cinco modelos de biscoito");

        GameObject contenedor = new GameObject("37_Biscoitos_Independentes");
        SceneManager.MoveGameObjectToScene(contenedor, cena);
        Undo.RegisterCreatedObjectUndo(contenedor, "Criar grupo de biscoitos");

        GameObject temporario = new GameObject("__37_Separacao_Temporaria");
        SceneManager.MoveGameObjectToScene(temporario, cena);
        // Obter todas as pecas antes de alterar os pais para nao arrastar
        // visualmente os outros ossinhos junto com o modelo original.
        List<Renderer> pecas = grupos.SelectMany(g => g.Pecas).Distinct().ToList();
        foreach (Renderer r in pecas)
            MudarPaiSemMover(r.transform, temporario.transform);

        // Separar as cinco raizes, inclusive quando uma foi criada filha de outra.
        for (int i = 0; i < raizes.Length; i++)
            MudarPaiSemMover(raizes[i].transform, contenedor.transform);

        for (int i = 0; i < raizes.Length; i++)
        {
            BiscoitoColetavel b = raizes[i];
            GrupoVisual g = grupos[atribuicao[i]];

            Undo.RecordObject(b.transform, "Alinhar collider ao osso visual");
            b.transform.position = g.centro;

            GameObject modelo = new GameObject("Modelo_Osso_Individual");
            Undo.RegisterCreatedObjectUndo(modelo, "Criar modelo individual");
            MudarPaiSemMover(modelo.transform, b.transform);
            modelo.transform.position = b.transform.position;
            modelo.transform.rotation = Quaternion.identity;
            modelo.transform.localScale = Vector3.one;

            foreach (Renderer r in g.Pecas)
                MudarPaiSemMover(r.transform, modelo.transform);

            SphereCollider collider = b.GetComponent<SphereCollider>();
            if (collider == null) collider = Undo.AddComponent<SphereCollider>(b.gameObject);
            Undo.RecordObject(collider, "Corrigir contato do biscoito");
            collider.isTrigger = true;
            collider.center = Vector3.zero;
            collider.radius = RaioLocal(g, b.transform);

            Rigidbody corpo = b.GetComponent<Rigidbody>();
            if (corpo == null) corpo = Undo.AddComponent<Rigidbody>(b.gameObject);
            Undo.RecordObject(corpo, "Configurar Rigidbody do biscoito");
            corpo.isKinematic = true;
            corpo.useGravity = false;

            Undo.RecordObject(b, "Associar biscoito individual a missao");
            b.scooby = scooby;
            b.desafio = desafio;
            b.distanciaDeColeta = 0.20f;
            b.margemAdicionalCollider = 0f;
            b.enabled = true;
            EditorUtility.SetDirty(b);
            EditorUtility.SetDirty(collider);
        }

        Undo.RecordObject(desafio, "Referenciar os cinco biscoitos corretos");
        desafio.biscoitos = raizes;
        EditorUtility.SetDirty(desafio);

        // Agora vazio: os MeshRenderers originais foram realocados.
        UnityEngine.Object.DestroyImmediate(temporario);
        Selection.activeObject = raizes[0].gameObject;
        Undo.CollapseUndoOperations(grupoUndo);
    }

    private static float RaioLocal(GrupoVisual grupo, Transform root)
    {
        float raioMundo = 0.22f;
        foreach (Renderer r in grupo.Pecas)
        {
            float distancia = Vector3.Distance(r.bounds.center, grupo.centro) +
                r.bounds.extents.magnitude;
            raioMundo = Mathf.Max(raioMundo, distancia);
        }
        raioMundo = Mathf.Clamp(raioMundo, 0.22f, 0.55f);
        Vector3 s = root.lossyScale;
        float fator = Mathf.Max(0.001f,
            Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z)));
        return raioMundo / fator;
    }

    private static void MudarPaiSemMover(Transform objeto, Transform novoPai)
    {
        // Unity mantem o transform mundial por padrao ao definir novo pai.
        Vector3 pos = objeto.position;
        Quaternion rot = objeto.rotation;
        Vector3 escalaMundo = objeto.lossyScale;
        Undo.SetTransformParent(objeto, novoPai, "Separar visual sem mover no mundo");
        objeto.SetPositionAndRotation(pos, rot);
        Vector3 escalaPai = novoPai.lossyScale;
        objeto.localScale = new Vector3(
            DividirSeguro(escalaMundo.x, escalaPai.x),
            DividirSeguro(escalaMundo.y, escalaPai.y),
            DividirSeguro(escalaMundo.z, escalaPai.z));
    }

    private static float DividirSeguro(float a, float b)
    {
        return Mathf.Abs(b) <= 0.00001f ? a : a / b;
    }

    private static List<GrupoVisual> AgruparCorpos(List<Renderer> corpos)
    {
        List<GrupoVisual> grupos = new List<GrupoVisual>();
        foreach (Renderer r in corpos)
        {
            Vector3 p = r.bounds.center;
            GrupoVisual g = grupos
                .OrderBy(x => (x.centro - p).sqrMagnitude)
                .FirstOrDefault();
            if (g == null || Vector3.Distance(g.centro, p) > DistanciaAgrupamento)
            {
                g = new GrupoVisual { centro = p };
                grupos.Add(g);
            }
            g.corpos.Add(r);
            Vector3 soma = Vector3.zero;
            foreach (Renderer outro in g.corpos) soma += outro.bounds.center;
            g.centro = soma / g.corpos.Count;
        }
        return grupos;
    }

    private static bool Corpo(string nome)
    {
        return nome.StartsWith("Corpo_do_Biscoito", StringComparison.OrdinalIgnoreCase);
    }

    private static bool Ponta(string nome)
    {
        return nome.StartsWith("Ponta_do_Osso", StringComparison.OrdinalIgnoreCase);
    }

    private static int NumeroBiscoito(string nome)
    {
        const string prefixo = "Biscoito_";
        int pos = nome.IndexOf(prefixo, StringComparison.OrdinalIgnoreCase);
        if (pos < 0) return int.MaxValue;
        pos += prefixo.Length;
        int final = pos;
        while (final < nome.Length && char.IsDigit(nome[final])) final++;
        return int.TryParse(nome.Substring(pos, final - pos), out int numero)
            ? numero : int.MaxValue;
    }

    private static int[] MelhorAtribuicao(BiscoitoColetavel[] raizes, List<GrupoVisual> grupos)
    {
        int n = raizes.Length;
        if (n != 5 || grupos.Count != 5) return null;
        int[] atual = new int[n];
        int[] melhor = null;
        float custoMin = float.PositiveInfinity;

        void Procurar(int i, int usados, float custo)
        {
            if (custo >= custoMin) return;
            if (i == n)
            {
                custoMin = custo;
                melhor = (int[])atual.Clone();
                return;
            }
            for (int j = 0; j < n; j++)
            {
                if ((usados & (1 << j)) != 0) continue;
                atual[i] = j;
                float d = (raizes[i].transform.position - grupos[j].centro).sqrMagnitude;
                Procurar(i + 1, usados | (1 << j), custo + d);
            }
        }
        Procurar(0, 0, 0f);
        return melhor;
    }

    private static List<T> BuscarComponentesCena<T>(Scene cena) where T : Component
    {
        List<T> resultado = new List<T>();
        foreach (GameObject raiz in cena.GetRootGameObjects())
            resultado.AddRange(raiz.GetComponentsInChildren<T>(true));
        return resultado;
    }

    private static bool CriarBackup(Scene cena, out string caminho, out string erro)
    {
        caminho = "";
        erro = "";
        try
        {
            if (!EditorSceneManager.SaveScene(cena))
            {
                erro = "Nao foi possivel salvar a cena atual.";
                return false;
            }
            string pastaProjeto = Directory.GetParent(Application.dataPath).FullName;
            string pastaBackups = Path.Combine(pastaProjeto, "Backups_SausageRun");
            Directory.CreateDirectory(pastaBackups);
            string caminhoOriginal = Path.Combine(pastaProjeto, cena.path);
            caminho = Path.Combine(pastaBackups,
                Path.GetFileNameWithoutExtension(cena.path) +
                "_Antes37_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
            File.Copy(caminhoOriginal, caminho, false);
            return true;
        }
        catch (Exception ex)
        {
            erro = ex.Message;
            return false;
        }
    }
}
