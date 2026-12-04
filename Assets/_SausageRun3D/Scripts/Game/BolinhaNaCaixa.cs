using UnityEngine;

/// <summary>
/// Posiciona a bolinha sempre sobre o piso REAL da caixa da missao, sem
/// confundir a caixa com os baus de esconderijo colocados pelo jogador.
/// A bolinha permanece VISIVEL desde 0/5, mas nao pode ser coletada ate 5/5.
/// </summary>
[DisallowMultipleComponent]
public class BolinhaNaCaixa : MonoBehaviour
{
    [Header("Caixa da missao (nao e um bau de esconderijo)")]
    [Tooltip("Campo legado. A prioridade e sempre o pisoDaCaixa abaixo.")]
    public Transform caixaRaiz;
    public bool detectarAutomaticamente = true;
    [Tooltip("Arraste aqui o objeto Bau_Bola_Piso, filho da caixa da bolinha.")]
    public Transform pisoDaCaixa;

    [Header("Posicionamento")]
    [Min(0f)] public float margemLateral = 0.06f;
    [Min(0f)] public float margemDoPiso = 0.04f;
    [Tooltip("Campo legado: nao altera mais a escala do objeto automaticamente.")]
    [Min(0.02f)] public float escalaVisual = 0.22f;

    [Header("Cor da bolinha")]
    public bool randomizarCorAoIniciar = true;
    [SerializeField] private int indiceCor = -1;

    private static readonly Color[] Paleta =
    {
        new Color(0.20f, 0.47f, 0.95f), // Azul
        new Color(0.56f, 0.30f, 0.82f), // Roxo
        new Color(0.22f, 0.68f, 0.35f), // Verde
        new Color(1.00f, 0.83f, 0.16f), // Amarelo
        new Color(0.90f, 0.23f, 0.24f)  // Vermelho
    };

    private Renderer[] renderizadores;
    private MaterialPropertyBlock bloco;

    private void Awake()
    {
        if (randomizarCorAoIniciar || indiceCor < 0 || indiceCor >= Paleta.Length)
            indiceCor = Random.Range(0, Paleta.Length);
        AplicarCorAtual();
        PosicionarAgora();
    }

    private void Start()
    {
        // Funciona ainda que o script BolinhaColetavel esteja desativado ate 5/5.
        PosicionarAgora();
        AplicarCorAtual();
    }

    public bool PosicionarAgora()
    {
        Transform piso = LocalizarPiso();
        if (piso == null) return false;

        Renderer pisoRenderer = piso.GetComponent<Renderer>();
        Collider pisoCollider = piso.GetComponent<Collider>();
        if (pisoRenderer == null && pisoCollider == null) return false;
        Bounds pisoBounds = pisoCollider != null ? pisoCollider.bounds : pisoRenderer.bounds;

        float raio = ObterRaioVertical();
        Vector3 posicao = pisoBounds.center;
        posicao.y = pisoBounds.max.y + Mathf.Max(0.01f, margemDoPiso) + raio;
        transform.position = posicao;
        return true;
    }

    public Transform LocalizarPiso()
    {
        if (pisoDaCaixa != null && PisoValido(pisoDaCaixa)) return pisoDaCaixa;
        if (!detectarAutomaticamente) return null;

        // Prioridade a referencia da missao, nunca a qualquer objeto com "Bau" no nome.
        DesafioBiscoitos desafio = FindFirstObjectByType<DesafioBiscoitos>();
        if (desafio != null && desafio.portaoDaBolinha != null)
        {
            Transform grupo = desafio.portaoDaBolinha.transform.parent;
            if (grupo != null)
            {
                Transform candidato = grupo.Find("Bau_Bola_Piso");
                if (candidato != null && PisoValido(candidato))
                {
                    pisoDaCaixa = candidato;
                    caixaRaiz = grupo;
                    return pisoDaCaixa;
                }
            }
        }

        // Busca pelo nome EXATO criado na Etapa 7 (inclui objetos desativados).
        Transform[] todos = FindObjectsByType<Transform>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (Transform t in todos)
        {
            if (!PisoValido(t)) continue;
            pisoDaCaixa = t;
            caixaRaiz = t.parent;
            return t;
        }
        return null;
    }

    private static bool PisoValido(Transform t)
    {
        if (t == null) return false;
        return t.name == "Bau_Bola_Piso" || t.name == "Baú_Bola_Piso" ||
               t.name == "Bau_Bolinha_Piso";
    }

    private float ObterRaioVertical()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null) return Mathf.Max(0.025f, r.bounds.extents.y);
        Collider c = GetComponent<Collider>();
        if (c != null) return Mathf.Max(0.025f, c.bounds.extents.y);
        return Mathf.Max(0.025f, transform.lossyScale.y * 0.5f);
    }

    private void AplicarCorAtual()
    {
        if (indiceCor < 0 || indiceCor >= Paleta.Length) return;
        if (renderizadores == null) renderizadores = GetComponentsInChildren<Renderer>(true);
        if (bloco == null) bloco = new MaterialPropertyBlock();
        foreach (Renderer r in renderizadores)
        {
            if (r == null) continue;
            // PropertyBlock: nao modifica nem duplica o material original do projeto.
            r.GetPropertyBlock(bloco);
            Color cor = Paleta[indiceCor];
            bloco.SetColor("_BaseColor", cor); // URP
            bloco.SetColor("_Color", cor);     // Standard / legado
            r.SetPropertyBlock(bloco);
        }
    }

    public Color ObterCorAtual()
    {
        if (indiceCor >= 0 && indiceCor < Paleta.Length) return Paleta[indiceCor];
        return Color.yellow;
    }
}
