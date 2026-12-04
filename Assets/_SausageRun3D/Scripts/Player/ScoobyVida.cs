using UnityEngine;

/// <summary>
/// Sistema provisorio de vida para aumentar a dificuldade de exploracao.
/// Scooby comeca com 10 coracoes. Quedas causam dano.
/// Ao pegar um biscoito, pode recuperar coracoes via DesafioBiscoitos.
/// Se os coracoes zerarem, Scooby retorna ao inicio e recupera toda a vida.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class ScoobyVida : MonoBehaviour
{
    [Header("Vida")]
    [Min(1)] public int coracoesMaximos = 10;
    [Min(1)] public int curaPorBiscoito = 3;

    [Header("Dano de queda")]
    [Tooltip("Queda minima em metros para comecar a causar dano.")]
    [Min(0.5f)] public float alturaMinimaParaDano = 1.8f;
    [Tooltip("A cada quantos metros extras acima do limite mais 1 coracao e perdido.")]
    [Min(0.1f)] public float metrosPorCoracaoExtra = 0.8f;
    [Min(1)] public int danoMinimoAoUltrapassarLimite = 1;
    [Min(0f)] public float atrasoEntreQuedas = 0.25f;

    [Header("Interface")]
    public bool mostrarHUD = true;

    private CharacterController controller;
    private int coracoesAtuais;
    private bool estavaNoChao = true;
    private float maiorAlturaNoAr;
    private float proximoDanoPermitido;
    private Vector3 pontoRespawn;
    private string aviso;
    private float ateQuandoAviso;

    public int CoracoesAtuais => coracoesAtuais;
    public int CoracoesMaximos => coracoesMaximos;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        coracoesAtuais = Mathf.Clamp(coracoesMaximos, 1, coracoesMaximos);

        GameObject marcador = GameObject.Find("Scooby_Marcador_Inicio");
        pontoRespawn = marcador != null ? marcador.transform.position : transform.position;
        maiorAlturaNoAr = transform.position.y;
    }

    private void Update()
    {
        if (controller == null || !controller.enabled)
            return;

        if (controller.isGrounded)
        {
            if (!estavaNoChao)
            {
                float queda = maiorAlturaNoAr - transform.position.y;
                AplicarDanoDeQueda(queda);
            }

            estavaNoChao = true;
            maiorAlturaNoAr = transform.position.y;
        }
        else
        {
            if (estavaNoChao)
                maiorAlturaNoAr = transform.position.y;
            else if (transform.position.y > maiorAlturaNoAr)
                maiorAlturaNoAr = transform.position.y;

            estavaNoChao = false;
        }
    }

    private void AplicarDanoDeQueda(float queda)
    {
        if (Time.time < proximoDanoPermitido || queda < alturaMinimaParaDano)
            return;

        float excesso = Mathf.Max(0f, queda - alturaMinimaParaDano);
        int dano = danoMinimoAoUltrapassarLimite + Mathf.FloorToInt(excesso / metrosPorCoracaoExtra);
        ReceberDano(dano, "queda de " + queda.ToString("F1") + "m");
        proximoDanoPermitido = Time.time + atrasoEntreQuedas;
    }

    public void ReceberDano(int quantidade, string motivo = null)
    {
        if (quantidade <= 0) return;

        coracoesAtuais = Mathf.Max(0, coracoesAtuais - quantidade);
        aviso = string.IsNullOrEmpty(motivo)
            ? "Scooby perdeu " + quantidade + " coracoes."
            : "Scooby perdeu " + quantidade + " coracoes por " + motivo + ".";
        ateQuandoAviso = Time.time + 2.5f;

        if (coracoesAtuais <= 0)
            MorrerProvisoriamente();
    }

    public void Recuperar(int quantidade)
    {
        if (quantidade <= 0 || coracoesAtuais <= 0) return;
        int antes = coracoesAtuais;
        coracoesAtuais = Mathf.Min(coracoesMaximos, coracoesAtuais + quantidade);
        int ganho = coracoesAtuais - antes;
        if (ganho > 0)
        {
            aviso = "+" + ganho + " coracoes com o biscoito!";
            ateQuandoAviso = Time.time + 2.0f;
        }
    }

    public void RestaurarCompleto()
    {
        coracoesAtuais = coracoesMaximos;
        aviso = "Scooby recuperou todos os coracoes.";
        ateQuandoAviso = Time.time + 2.0f;
    }

    private void MorrerProvisoriamente()
    {
        aviso = "Scooby perdeu todos os coracoes! Voltando ao inicio...";
        ateQuandoAviso = Time.time + 3.0f;

        if (controller != null)
            controller.enabled = false;

        transform.position = pontoRespawn;

        if (controller != null)
            controller.enabled = true;

        coracoesAtuais = coracoesMaximos;
        estavaNoChao = true;
        maiorAlturaNoAr = transform.position.y;
        proximoDanoPermitido = Time.time + 0.75f;
    }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarHUD) return;

        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.017f, 14f, 26f));
        estilo.alignment = TextAnchor.MiddleLeft;

        string texto = "CORACOES: " + coracoesAtuais + " / " + coracoesMaximos;
        SRV273Proxy_6690D1722185C6.Box("SRV273Proxy_6690D1722185C6_152_0", new Rect(10f, 48f, 220f, 32f), texto, estilo);

        if (Time.time < ateQuandoAviso && !string.IsNullOrEmpty(aviso))
            SRV273Proxy_6690D1722185C6.Box("SRV273Proxy_6690D1722185C6_155_1", new Rect(10f, 84f, 320f, 44f), aviso, estilo);
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_6690D1722185C6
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

