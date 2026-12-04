using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Coleta a bolinha pressionando E perto dela e cria uma representacao visual
/// junto a camera do Scooby. Corrigido para manter a cor aleatoria e cooperar
/// com o posicionamento automatico dentro da caixa/cesto.
/// </summary>
public class BolinhaColetavel : MonoBehaviour
{
    [Header("Referencias")]
    public Transform scooby;
    public Camera cameraScooby;
    public SausageRunGameManager jogo;

    [Header("Interacao")]
    [Min(0.2f)] public float distanciaColeta = 1.25f;
    public bool mostrarDica = true;

    public bool Carregada { get; private set; }

    private Vector3 posicaoOriginal;
    private Quaternion rotacaoOriginal;
    private Renderer renderizador;
    private Collider colisor;
    private GameObject bolinhaNaBoca;
    private BolinhaNaCaixa auxiliarCaixa;

    private void Awake()
    {
        renderizador = GetComponent<Renderer>();
        colisor = GetComponent<Collider>();
        auxiliarCaixa = GetComponent<BolinhaNaCaixa>();

        if (scooby == null)
        {
            GameObject go = GameObject.Find("Scooby");
            if (go != null) scooby = go.transform;
        }
        if (cameraScooby == null && scooby != null)
            cameraScooby = scooby.GetComponentInChildren<Camera>();
        if (jogo == null)
            jogo = FindFirstObjectByType<SausageRunGameManager>();

        AtualizarPosicaoOriginal();
    }

    private void Start()
    {
        if (auxiliarCaixa != null)
        {
            auxiliarCaixa.PosicionarAgora();
            AtualizarPosicaoOriginal();
        }
    }

    private void AtualizarPosicaoOriginal()
    {
        posicaoOriginal = transform.position;
        rotacaoOriginal = transform.rotation;
    }

    private void Update()
    {
        if (Carregada || scooby == null || (jogo != null && jogo.JogadorBloqueado))
            return;

        if (EstaAoAlcance() && TeclaInteracaoPressionada())
            Coletar();
    }

    private bool EstaAoAlcance()
    {
        Vector3 posScooby = scooby.position + Vector3.up * 0.35f;
        return Vector3.Distance(posScooby, transform.position) <= distanciaColeta;
    }

    private static bool TeclaInteracaoPressionada()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.E);
#else
        return false;
#endif
    }

    private void Coletar()
    {
        Carregada = true;
        if (renderizador != null) renderizador.enabled = false;
        if (colisor != null) colisor.enabled = false;

        if (cameraScooby != null)
        {
            bolinhaNaBoca = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bolinhaNaBoca.name = "Bolinha_Visual_Na_Boca";
            Collider colliderVisual = bolinhaNaBoca.GetComponent<Collider>();
            if (colliderVisual != null) Destroy(colliderVisual);

            bolinhaNaBoca.transform.SetParent(cameraScooby.transform, false);
            bolinhaNaBoca.transform.localPosition = new Vector3(0.22f, -0.20f, 0.55f);
            bolinhaNaBoca.transform.localRotation = Quaternion.identity;
            bolinhaNaBoca.transform.localScale = Vector3.one * 0.16f;

            Renderer visualNaBoca = bolinhaNaBoca.GetComponent<Renderer>();
            if (visualNaBoca != null)
                CopiarVisual(visualNaBoca);
        }

        Debug.Log("Scooby pegou a bolinha! Volte pela janela para o corredor.");
    }

    private void CopiarVisual(Renderer destino)
    {
        if (renderizador == null || destino == null) return;

        Material materialOrigem = renderizador.sharedMaterial;
        if (materialOrigem != null)
        {
            Material instancia = new Material(materialOrigem);
            destino.sharedMaterial = instancia;

            Color cor = Color.yellow;
            if (auxiliarCaixa != null) cor = auxiliarCaixa.ObterCorAtual();
            else
            {
                if (materialOrigem.HasProperty("_Color")) cor = materialOrigem.color;
                else if (materialOrigem.HasProperty("_BaseColor")) cor = materialOrigem.GetColor("_BaseColor");
            }
            if (instancia.HasProperty("_Color")) instancia.color = cor;
            if (instancia.HasProperty("_BaseColor")) instancia.SetColor("_BaseColor", cor);
            if (instancia.HasProperty("_EmissionColor")) instancia.SetColor("_EmissionColor", cor * 0.15f);
        }
    }

    public void RestaurarBolinha()
    {
        Carregada = false;
        if (auxiliarCaixa != null)
            auxiliarCaixa.PosicionarAgora();
        else
            transform.SetPositionAndRotation(posicaoOriginal, rotacaoOriginal);

        if (renderizador != null) renderizador.enabled = true;
        if (colisor != null) colisor.enabled = true;
        if (bolinhaNaBoca != null)
        {
            Destroy(bolinhaNaBoca);
            bolinhaNaBoca = null;
        }
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarDica || Carregada || scooby == null ||
            (jogo != null && jogo.JogadorBloqueado) || !EstaAoAlcance())
            return;

        const float largura = 260f;
        Rect caixa = new Rect((Screen.width - largura) * 0.5f, Screen.height - 95f,
            largura, 38f);
        SRV273Proxy_447BB1EB0AE665.Box("SRV273Proxy_447BB1EB0AE665_169_0", caixa, "[E] Pegar bolinha");
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_447BB1EB0AE665
{
    private static UnityEngine.GameObject target;
    private static void Send(string id, string kind, string text)
    {
        if (!UnityEngine.Application.isPlaying) return;
        if (!target) target = UnityEngine.GameObject.Find("SR_OnGUI_CanvasBridge_V273");
        if (target) target.SendMessage("ReceivePacket", new object[] { id, kind, text ?? "", null }, UnityEngine.SendMessageOptions.DontRequireReceiver);
    }
    public static void Box(string id, UnityEngine.Rect rect, string text) { Send(id,"box",text); }
    public static void Box(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,"box",text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,"box",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,"box",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,"box",""); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,"box",""); }
    public static void Label(string id, UnityEngine.Rect rect, string text) { Send(id,"label",text); }
    public static void Label(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,"label",text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,"label",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,"label",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,"label",""); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,"label",""); }
}

