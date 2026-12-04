using UnityEngine;

/// <summary>
/// Objetivos do percurso no corredor. A janela fica fechada apenas como REGRA
/// do desafio ate que banco e bau estejam alinhados. Perto da janela E nao
/// teleporta Scooby: a subida exige objetos fisicos e pulo com Espaco.
/// </summary>
public sealed class PercursoJanelaMordida : MonoBehaviour
{
    public Transform scooby;
    public ObjetoMordivel banco;
    public ObjetoMordivel bau;
    public Vector3 destinoBanco;
    public Vector3 destinoBau;
    [Range(.2f, 1.5f)] public float tolerancia = .48f;
    public bool mostrarOrientacao = true;

    [Header("Janela so libera com percurso montado")]
    public Collider bloqueioJanela;
    public bool bloquearAberturaAteMontar = true;
    public bool desativarTeclaEProximoJanela = true;
    [Min(.5f)] public float raioSemEscaladaE = 2.6f;
    public Vector3 centroJanela;

    ScoobyEscalada escalada;
    bool foiDesativadoAqui;
    public bool Pronto { get; private set; }

    void Awake()
    {
        if (scooby != null) escalada = scooby.GetComponent<ScoobyEscalada>();
    }

    void Update()
    {
        Pronto = Alinhado(banco, destinoBanco) && Alinhado(bau, destinoBau);
        if (bloqueioJanela != null)
            bloqueioJanela.enabled = bloquearAberturaAteMontar && !Pronto;

        if (scooby == null || !desativarTeclaEProximoJanela) { RestaurarEscalada(); return; }
        if (escalada == null) escalada = scooby.GetComponent<ScoobyEscalada>();
        if (escalada == null) return;
        Vector3 delta = scooby.position - centroJanela;
        delta.y = 0f;
        bool perto = delta.sqrMagnitude <= raioSemEscaladaE * raioSemEscaladaE;
        if (perto && escalada.enabled)
        {
            escalada.enabled = false;
            foiDesativadoAqui = true;
        }
        else if (!perto) RestaurarEscalada();
    }

    void RestaurarEscalada()
    {
        if (foiDesativadoAqui && escalada != null)
            escalada.enabled = true;
        foiDesativadoAqui = false;
    }

    bool Alinhado(ObjetoMordivel obj, Vector3 ponto)
    {
        if (obj == null || !obj.gameObject.activeInHierarchy) return false;
        Vector3 d = obj.transform.position - ponto;
        d.y = 0f;
        return d.magnitude <= tolerancia;
    }

    void OnDisable()
    {
        RestaurarEscalada();
        if (bloqueioJanela != null) bloqueioJanela.enabled = false;
    }

    void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarOrientacao || scooby == null) return;
        Vector3 d = scooby.position - centroJanela;
        d.y = 0f;
        if (d.sqrMagnitude > 49f) return;
        bool ok1 = Alinhado(banco, destinoBanco);
        bool ok2 = Alinhado(bau, destinoBau);
        string msg = Pronto
            ? "PERCURSO PRONTO! G solte o movel, Espaco para saltar pelos dois degraus e passar a janela."
            : "JANELA: leve banco e bau aos locais marcados (G morder; WASD mover). " +
              (ok1 ? "Banco OK. " : "Posicione o banco. ") +
              (ok2 ? "Bau OK." : "Posicione o bau.");
        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.023f, 18f, 26f));
        estilo.alignment = TextAnchor.MiddleLeft;
        estilo.wordWrap = true;
        SRV273Proxy_C689D7ECD49664.Box("SRV273Proxy_C689D7ECD49664_94_0", new Rect(12f, Screen.height - 185f,
            Mathf.Min(890f, Screen.width - 24f), 76f), msg, estilo);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(.2f, .85f, 1f, .8f);
        Gizmos.DrawWireCube(destinoBanco, new Vector3(.70f, .28f, .64f));
        Gizmos.color = new Color(1f, .75f, .22f, .8f);
        Gizmos.DrawWireCube(destinoBau, new Vector3(.70f, .58f, .70f));
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_C689D7ECD49664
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

