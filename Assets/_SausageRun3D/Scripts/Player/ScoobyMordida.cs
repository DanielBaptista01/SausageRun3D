using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Etapa 28B: morder/soltar com G (inclusive no corredor), mover com WASD.
/// Nao depende do cursor travado nem exige mirar com precisao milimetrica.
/// O ScoobyController continua sendo o unico responsavel por mover o jogador.
/// </summary>
[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
public sealed class ScoobyMordida : MonoBehaviour
{
    [Header("Mordida")]
    [Min(0.5f)] public float distanciaMaxima = 1.70f;
    [Range(-1f, 1f)] public float alinhamentoMinimo = -0.15f;
    [Min(1f)] public float distanciaSoltar = 2.20f;
    [Min(0.5f)] public float velocidadeAndarFallback = 2.5f;
    [Min(0.5f)] public float velocidadeCorrerFallback = 4f;
    public bool mostrarAjuda = true;

    CharacterController cc;
    ScoobyController movimento;
    ScoobyAgachar agachamento;
    ObjetoMordivel alvo;
    ObjetoMordivel disponivel;
    // A unica fonte da velocidade do movel e o DESLOCAMENTO REAL de Scooby.
    // O objeto nao e mais avancado em Update e devolvido em LateUpdate.
    bool moverNesteQuadro;
    Vector3 inicioScooby;
    Vector3 direcaoDesejada;
    private readonly List<Collider> ignorados = new List<Collider>();

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        movimento = GetComponent<ScoobyController>();
        agachamento = GetComponent<ScoobyAgachar>();
    }

    void Update()
    {
        moverNesteQuadro = false;
        Keyboard teclado = Keyboard.current;
        if (teclado == null || cc == null) return;
        if (movimento != null && (!movimento.isActiveAndEnabled ||
            movimento.MovimentoBloqueadoExternamente || !cc.enabled))
        {
            Soltar();
            return;
        }

        if (teclado.gKey.wasPressedThisFrame)
        {
            if (alvo != null) Soltar();
            else
            {
                disponivel = BuscarObjeto();
                if (disponivel != null)
                {
                    alvo = disponivel;
                    alvo.DefinirMordida(true);
                    IgnorarColisaoComObjeto(true);
                }
            }
        }

        if (alvo == null)
        {
            disponivel = BuscarObjeto();
            return;
        }
        if (!alvo.isActiveAndEnabled || !alvo.podeMover)
        {
            Soltar();
            return;
        }

        Vector3 diferenca = alvo.transform.position - transform.position;
        diferenca.y = 0f;
        if (diferenca.magnitude > distanciaSoltar)
        {
            Soltar();
            return;
        }

        float h = (teclado.dKey.isPressed ? 1f : 0f) - (teclado.aKey.isPressed ? 1f : 0f);
        float v = (teclado.wKey.isPressed ? 1f : 0f) - (teclado.sKey.isPressed ? 1f : 0f);
        Vector2 entrada = Vector2.ClampMagnitude(new Vector2(h, v), 1f);
        if (entrada.sqrMagnitude < .0001f) return;

        direcaoDesejada = transform.right * entrada.x + transform.forward * entrada.y;
        direcaoDesejada.y = 0f;
        if (direcaoDesejada.sqrMagnitude < .00001f) return;
        direcaoDesejada.Normalize();
        inicioScooby = transform.position;
        moverNesteQuadro = true;
    }

    private void LateUpdate()
    {
        if (!moverNesteQuadro || alvo == null || cc == null) return;
        moverNesteQuadro = false;

        // ScoobyController ja executou Move() em Update. Logo, os bloqueios
        // reais do jogador e a velocidade do agachamento estao incluidos.
        Vector3 deslocamentoReal = transform.position - inicioScooby;
        deslocamentoReal.y = 0f;
        float avanco = Vector3.Dot(deslocamentoReal, direcaoDesejada);
        if (avanco < .0001f) return;
        // Filtra deslocamentos de scripts externos/teleportes no mesmo frame.
        float limite = 4.5f * Time.deltaTime;
        if (agachamento == null) agachamento = GetComponent<ScoobyAgachar>();
        if (agachamento != null && agachamento.EstaAgachado)
            limite = Mathf.Max(.001f, LerVelocidade(false) * agachamento.FatorVelocidade * Time.deltaTime);
        else
            limite = Mathf.Max(.001f, LerVelocidade(true) * Time.deltaTime);
        Vector3 delta = direcaoDesejada * Mathf.Min(avanco, limite);
        // Nao existe mais correcao para tras no mesmo frame: nada de
        // jitter na camera ou de objetos correndo mais que Scooby.
        alvo.TentarDeslizar(delta, cc);
    }

    private void IgnorarColisaoComObjeto(bool ignorar)
    {
        if (cc == null) return;
        if (ignorar)
        {
            ignorados.Clear();
            if (alvo == null) return;
            foreach (Collider col in alvo.GetComponentsInChildren<Collider>(true))
            {
                if (col == null || col == cc || col.isTrigger) continue;
                Physics.IgnoreCollision(cc, col, true);
                ignorados.Add(col);
            }
        }
        else
        {
            foreach (Collider col in ignorados)
                if (col != null) Physics.IgnoreCollision(cc, col, false);
            ignorados.Clear();
        }
    }

    ObjetoMordivel BuscarObjeto()
    {
        Vector3 origem = transform.position + Vector3.up * 0.28f;
        Vector3 frente = transform.forward;
        frente.y = 0f;
        if (frente.sqrMagnitude < 0.001f) frente = Vector3.forward;
        frente.Normalize();

        float melhorNota = float.PositiveInfinity;
        ObjetoMordivel escolhido = null;
        foreach (ObjetoMordivel obj in FindObjectsByType<ObjetoMordivel>(FindObjectsSortMode.None))
        {
            if (obj == null || !obj.isActiveAndEnabled || !obj.podeMover) continue;
            Collider col = obj.GetComponent<Collider>();
            if (col == null || !col.enabled) continue;

            Vector3 ponto = col.ClosestPoint(origem);
            Vector3 vetor = ponto - origem;
            vetor.y = 0f;
            float distancia = vetor.magnitude;
            if (distancia > Mathf.Min(distanciaMaxima, obj.alcanceMordida)) continue;
            float alinhamento = distancia > 0.01f ? Vector3.Dot(frente, vetor / distancia) : 1f;
            if (alinhamento < alinhamentoMinimo) continue;
            float nota = distancia + (1f - alinhamento) * 0.15f;
            if (nota >= melhorNota) continue;
            escolhido = obj;
            melhorNota = nota;
        }
        return escolhido;
    }

    float LerVelocidade(bool correr)
    {
        float fallback = correr ? velocidadeCorrerFallback : velocidadeAndarFallback;
        if (movimento == null) return fallback;
        string[] nomes = correr
            ? new[] { "velocidadeCorrendo", "velocidadeCorrer" }
            : new[] { "velocidadeAndando", "velocidadeAndar" };
        foreach (string nome in nomes)
        {
            FieldInfo field = movimento.GetType().GetField(nome,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (field != null && field.FieldType == typeof(float))
                return Mathf.Max(0.5f, (float)field.GetValue(movimento));
        }
        return fallback;
    }

    void Soltar()
    {
        moverNesteQuadro = false;
        IgnorarColisaoComObjeto(false);
        if (alvo != null) alvo.DefinirMordida(false);
        alvo = null;
    }

    void OnDisable() { Soltar(); }

    void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarAjuda) return;
        string msg = alvo != null
            ? "MORDENDO: " + alvo.nomeExibicao + "  |  W empurrar  S puxar  A/D mover  G soltar"
            : disponivel != null ? "[G] Morder " + disponivel.nomeExibicao : null;
        if (msg == null) return;
        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.023f, 18f, 27f));
        estilo.wordWrap = true;
        estilo.alignment = TextAnchor.MiddleCenter;
        float largura = Mathf.Min(960f, Screen.width - 24f);
        SRV273Proxy_C63D70284BEF8C.Box("SRV273Proxy_C63D70284BEF8C_220_0", new Rect((Screen.width - largura) * 0.5f, Screen.height - 92f,
            largura, 65f), msg, estilo);
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_C63D70284BEF8C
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

