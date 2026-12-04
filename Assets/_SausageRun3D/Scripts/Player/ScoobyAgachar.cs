using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Etapa 32: agachar com C (alternar) ou Ctrl (segurar).
/// Diminui realmente o CharacterController e a altura da camera.
/// Ao soltar, nao permite levantar se houver um obstaculo acima.
/// Modula a percepcao de MariaAI durante a agachada sem substituir MariaAI.cs.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(ScoobyController))]
[DefaultExecutionOrder(-300)]
public sealed class ScoobyAgachar : MonoBehaviour
{
    [Header("Teclas: C alterna / Ctrl segura")]
    [SerializeField, Range(.38f, .9f)] private float proporcaoAltura = .60f;
    [SerializeField, Range(.50f, 1f)] private float proporcaoRaio = .76f;
    [SerializeField, Range(.20f, .95f)] private float fatorVelocidade = .48f;
    [SerializeField, Range(2f, 20f)] private float suavidadeCamera = 10f;
    [SerializeField] private bool bloquearPuloAgachado = true;

    [Header("Maria detecta com mais dificuldade")]
    [SerializeField, Range(.20f, 1f)] private float fatorAlcanceVisual = .56f;
    [SerializeField, Range(.20f, 1f)] private float fatorAnguloVisual = .78f;
    [SerializeField, Range(.10f, 1f)] private float fatorAlcancePassos = .34f;
    [SerializeField, Range(.10f, 1f)] private float fatorAlcanceCorrida = .45f;
    [SerializeField] private MariaAI maria;
    [SerializeField] private bool mostrarIndicador = true;

    public bool EstaAgachado { get; private set; }
    public float FatorVelocidade { get { return EstaAgachado ? fatorVelocidade : 1f; } }
    public bool PodePular { get { return !EstaAgachado || !bloquearPuloAgachado; } }
    // Consumido por ScoobyCameraImersao, nunca aplicado aqui diretamente.
    public float DeslocamentoCameraAgachada
    {
        get
        {
            float h = Mathf.Max(raioPadrao * proporcaoRaio * 2f + .015f,
                alturaPadrao * proporcaoAltura);
            return Mathf.Max(0f, alturaPadrao - h) * .86f;
        }
    }

    private CharacterController cc;
    private ScoobyController movimento;
    private Camera cameraScooby;
    private float alturaPadrao;
    private float raioPadrao;
    private float stepPadrao;
    private Vector3 centroPadrao;
    private bool capturouMedidas;
    private bool alternadoPorC;
    private bool querAgachar;
    private bool semEspacoParaLevantar;
    private bool mariaModificada;
    private float visaoPadrao, anguloPadrao, passosPadrao, corridaPadrao;
    private float proximaBuscaMaria;

    private void Awake()
    {
        cc = GetComponent<CharacterController>();
        movimento = GetComponent<ScoobyController>();
        cameraScooby = GetComponentInChildren<Camera>(true);
        CapturarMedidas();
        // A camera tem UM unico controlador de posicao, evitando as duas
        // LateUpdates que disputavam a altura e causavam tremor.
        if (cameraScooby != null && cameraScooby.GetComponent<ScoobyCameraImersao>() == null)
            cameraScooby.gameObject.AddComponent<ScoobyCameraImersao>();
        LocalizarMaria();
    }

    private void CapturarMedidas()
    {
        if (capturouMedidas || cc == null) return;
        alturaPadrao = cc.height;
        raioPadrao = cc.radius;
        centroPadrao = cc.center;
        stepPadrao = cc.stepOffset;
        capturouMedidas = true;
    }

    private void LocalizarMaria()
    {
        if (maria == null) maria = FindFirstObjectByType<MariaAI>();
        if (maria == null) { proximaBuscaMaria = Time.time + 2f; return; }
        visaoPadrao = maria.alcanceVisao;
        anguloPadrao = maria.anguloVisao;
        passosPadrao = maria.alcancePassos;
        corridaPadrao = maria.alcanceCorrida;
        mariaModificada = false;
    }

    private void Update()
    {
        if (cc == null || movimento == null) return;
        if (!movimento.isActiveAndEnabled || !cc.enabled) return;

        bool ctrl = false;
#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.cKey.wasPressedThisFrame) alternadoPorC = !alternadoPorC;
            ctrl = k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.C)) alternadoPorC = !alternadoPorC;
        ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
#endif
        querAgachar = alternadoPorC || ctrl;

        if (querAgachar && !EstaAgachado) DefinirAgachado(true);
        else if (!querAgachar && EstaAgachado)
        {
            if (PodeLevantar())
            {
                semEspacoParaLevantar = false;
                DefinirAgachado(false);
            }
            else semEspacoParaLevantar = true;
        }
        else if (EstaAgachado && !querAgachar) semEspacoParaLevantar = !PodeLevantar();
        else semEspacoParaLevantar = false;

        if (maria == null && Time.time >= proximaBuscaMaria) LocalizarMaria();
        AtualizarDiscricao();
    }

    private void DefinirAgachado(bool abaixar)
    {
        CapturarMedidas();
        if (!capturouMedidas) return;
        float novoRaio = abaixar ? Mathf.Max(.08f, raioPadrao * proporcaoRaio) : raioPadrao;
        float novaAltura = abaixar
            ? Mathf.Max(novoRaio * 2f + .015f, alturaPadrao * proporcaoAltura)
            : alturaPadrao;
        // Mantem os pes sobre o mesmo chao: altera o centro compensando a altura.
        Vector3 novoCentro = centroPadrao;
        novoCentro.y += (novaAltura - alturaPadrao) * .5f;
        cc.radius = novoRaio;
        cc.height = novaAltura;
        cc.center = novoCentro;
        cc.stepOffset = abaixar
            ? Mathf.Min(stepPadrao * .55f, Mathf.Max(.015f, novaAltura - .04f))
            : stepPadrao;
        EstaAgachado = abaixar;
        AtualizarDiscricao();
    }

    /// <summary>Bloqueia levantar dentro de mesas, prateleiras e tunel baixo.</summary>
    private bool PodeLevantar()
    {
        if (cc == null) return true;
        float raio = Mathf.Max(.05f, raioPadrao - .013f);
        Vector3 centro = transform.TransformPoint(centroPadrao);
        float reta = Mathf.Max(0f, alturaPadrao * .5f - raio);
        Vector3 baseCapsula = centro - Vector3.up * reta;
        Vector3 topoCapsula = centro + Vector3.up * reta;
        Collider[] colisoes = Physics.OverlapCapsule(baseCapsula, topoCapsula,
            raio, ~0, QueryTriggerInteraction.Ignore);
        float piso = transform.TransformPoint(centroPadrao).y - alturaPadrao * .5f;
        foreach (Collider col in colisoes)
        {
            if (col == null || col == cc || col.transform.IsChildOf(transform)) continue;
            // Ignora o piso que toca os pes, nao o tampo de um movel acima.
            if (col.bounds.max.y <= piso + .065f) continue;
            return false;
        }
        return true;
    }

    private void AtualizarDiscricao()
    {
        if (maria == null) return;
        if (EstaAgachado)
        {
            maria.alcanceVisao = visaoPadrao * fatorAlcanceVisual;
            maria.anguloVisao = anguloPadrao * fatorAnguloVisual;
            maria.alcancePassos = passosPadrao * fatorAlcancePassos;
            maria.alcanceCorrida = corridaPadrao * fatorAlcanceCorrida;
            mariaModificada = true;
        }
        else if (mariaModificada) RestaurarPercepcao();
    }

    private void RestaurarPercepcao()
    {
        if (maria != null && mariaModificada)
        {
            maria.alcanceVisao = visaoPadrao;
            maria.anguloVisao = anguloPadrao;
            maria.alcancePassos = passosPadrao;
            maria.alcanceCorrida = corridaPadrao;
        }
        mariaModificada = false;
    }

    private void OnDisable()
    {
        RestaurarPercepcao();
        if (capturouMedidas && cc != null)
        {
            // Restaura somente se houver espaco: nao expande a capsula dentro de um teto.
            if (PodeLevantar())
            {
                cc.height = alturaPadrao;
                cc.radius = raioPadrao;
                cc.center = centroPadrao;
                cc.stepOffset = stepPadrao;
                EstaAgachado = false;
            }
        }
    }

    private void OnDestroy() { RestaurarPercepcao(); }

    private void OnGUI()
    {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

        if (!mostrarIndicador || !EstaAgachado || cc == null || !cc.enabled) return;
        GUIStyle estilo = new GUIStyle(GUI.skin.box);
        estilo.fontSize = Mathf.RoundToInt(Mathf.Clamp(Screen.height * 0.021f, 17f, 25f));
        estilo.wordWrap = true;
        estilo.alignment = TextAnchor.MiddleLeft;
        SRV273Proxy_01D6A63F23BE4D.Box("SRV273Proxy_01D6A63F23BE4D_229_0", new Rect(14f, Screen.height - 100f, Mathf.Min(470f, Screen.width - 28f), 64f),
            semEspacoParaLevantar ? "AGACHADO | Sem espaco para levantar" :
            "AGACHADO | Ctrl: segurar  |  C: alternar", estilo);
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_01D6A63F23BE4D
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

