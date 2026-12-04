using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Missao: coletar os 5 biscoitos para liberar a bolinha.
/// O SausageRunGameManager original continua responsavel pela vitoria.
/// Somente na captura REAL pela Maria, os biscoitos retornam a seus lugares.
/// </summary>
public class DesafioBiscoitos : MonoBehaviour
{
    [Header("Referencias")]
    public BiscoitoColetavel[] biscoitos = new BiscoitoColetavel[0];
    public BolinhaColetavel bolinha;
    public GameObject portaoDaBolinha;
    public SausageRunGameManager jogo;
    public ScoobyController movimentoScooby;
    public ScoobyEscalada escaladaScooby;
    public ScoobyVida vidaScooby;
    public MariaAI maria;

    [Header("Interface")]
    public bool mostrarHUD = true;
    public float duracaoAviso = 3.0f;

    private readonly HashSet<BiscoitoColetavel> coletados = new HashSet<BiscoitoColetavel>();
    private string aviso = "";
    private float ateQuandoAviso;
    private bool capturadoNoFrameAnterior;
    private bool venceuNoFrameAnterior;

    public int Quantidade => coletados.Count;
    public int Total => biscoitos != null ? biscoitos.Length : 0;
    public bool BolinhaLiberada => Total > 0 && Quantidade >= Total;
    public bool JogoEncerrado => jogo != null && jogo.JogadorBloqueado;

    private void Awake()
    {
        if (jogo == null) jogo = FindFirstObjectByType<SausageRunGameManager>();
        if (bolinha == null) bolinha = FindFirstObjectByType<BolinhaColetavel>(FindObjectsInactive.Include);
        if (movimentoScooby == null) movimentoScooby = FindFirstObjectByType<ScoobyController>();
        if (escaladaScooby == null) escaladaScooby = FindFirstObjectByType<ScoobyEscalada>();
        if (vidaScooby == null) vidaScooby = FindFirstObjectByType<ScoobyVida>();
        if (maria == null) maria = FindFirstObjectByType<MariaAI>();
        if (biscoitos == null) biscoitos = new BiscoitoColetavel[0];
        foreach (BiscoitoColetavel b in biscoitos)
            if (b != null) b.desafio = this;

        DefinirTrava(true);
    }

    private void Update()
    {
        // Quando a Maria captura Scooby, ambos os controladores sao desativados.
        // Ao escalar somente ScoobyController e desativado; nao confundir escalada com captura.
        bool venceu = jogo != null && jogo.Venceu;
        // Durante entrada/saida do bau o movimento fica temporariamente
        // desativado. So MariaAI.CapturouScooby indica uma captura verdadeira.
        bool capturado = !venceu && maria != null && maria.CapturouScooby;
        // Recomeço manual do SausageRunGameManager quando a cena ainda nao esta no Build Profile.
        if (venceuNoFrameAnterior && !venceu)
            ReiniciarColecao();
        venceuNoFrameAnterior = venceu;
        if (capturado && !capturadoNoFrameAnterior)
            ReiniciarColecao();
        capturadoNoFrameAnterior = capturado;
    }

    public bool RegistrarColeta(BiscoitoColetavel biscoito)
    {
        if (biscoito == null || JogoEncerrado || !coletados.Add(biscoito))
            return false;

        if (vidaScooby == null) vidaScooby = FindFirstObjectByType<ScoobyVida>();
        if (vidaScooby != null) vidaScooby.Recuperar(vidaScooby.curaPorBiscoito);

        aviso = "Biscoito encontrado: " + biscoito.nomeDesafio;
        ateQuandoAviso = Time.time + duracaoAviso;

        if (BolinhaLiberada)
        {
            DefinirTrava(false);
            aviso = "5/5 BISCOITOS! A BOLINHA FOI LIBERADA!";
            ateQuandoAviso = Time.time + 5f;
            Debug.Log("Sausage Run: todos os biscoitos encontrados! Bolinha liberada.");
        }
        else
        {
            Debug.Log("Sausage Run: " + Quantidade + "/" + Total + " biscoitos encontrados.");
        }
        return true;
    }

    private void DefinirTrava(bool bloquear)
    {
        if (portaoDaBolinha != null) portaoDaBolinha.SetActive(bloquear);
        if (bolinha != null) bolinha.enabled = !bloquear;
    }

    private void ReiniciarColecao()
    {
        coletados.Clear();
        if (bolinha != null && bolinha.Carregada)
            bolinha.RestaurarBolinha();
        DefinirTrava(true);
        foreach (BiscoitoColetavel b in biscoitos)
            if (b != null) b.Restaurar();
        aviso = "Maria pegou Scooby! Os 5 biscoitos voltaram aos esconderijos.";
        ateQuandoAviso = Time.time + 4f;
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarHUD || (jogo != null && jogo.Venceu)) return;
        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.021f, 18f, 34f));
        estilo.alignment = TextAnchor.MiddleCenter;
        estilo.wordWrap = true;
        float largura = Mathf.Min(600f, Screen.width - 16f);
        Rect painel = new Rect((Screen.width - largura) * 0.5f, 12f, largura, 94f);
        string objetivo = bolinha != null && bolinha.Carregada &&
                          jogo != null && jogo.exigirCasinhaParaVencer
            ? "BOLINHA RESGATADA!\nLeve-a para dentro da casinha do Scooby no corredor."
            : BolinhaLiberada
                ? "BOLINHA LIBERADA!\nPegue a bolinha e fuja pela janela."
                : "BISCOITOS: " + Quantidade + " / " + Total +
                  "\nEncontre todos para liberar a bolinha.";
        SRV273Proxy_166E60BE9C4A1F.Box("SRV273Proxy_166E60BE9C4A1F_129_0", painel, objetivo, estilo);

        if (Time.time < ateQuandoAviso && !string.IsNullOrEmpty(aviso))
        {
            float w = Mathf.Min(Screen.width - 24f, 540f);
            SRV273Proxy_166E60BE9C4A1F.Box("SRV273Proxy_166E60BE9C4A1F_134_1", new Rect((Screen.width - w) * 0.5f, 112f, w, 64f), aviso, estilo);
        }
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_166E60BE9C4A1F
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

