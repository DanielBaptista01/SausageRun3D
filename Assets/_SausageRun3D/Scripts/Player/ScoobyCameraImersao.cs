using UnityEngine;

/// <summary>
/// Correcao 32C: unico controlador da POSICAO LOCAL da CameraScooby.
/// O ScoobyController continua controlando o pitch do mouse;
/// ScoobyCameraEffects pode continuar balancando o pivot PAI normalmente.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(250)]
public class ScoobyCameraImersao : MonoBehaviour
{
    [Header("Balanco da caminhada em pe")]
    [SerializeField, Range(0f, .05f)] private float amplitudeAndando = .012f;
    [SerializeField, Range(0f, .06f)] private float amplitudeCorrendo = .025f;
    [SerializeField, Range(.1f, 20f)] private float frequenciaAndando = 9f;
    [SerializeField, Range(.1f, 20f)] private float frequenciaCorrendo = 13f;
    [SerializeField, Min(.1f)] private float suavizacao = 11f;

    [Header("Agachado - passos perceptiveis sem tremor")]
    [SerializeField, Range(.015f, .08f)] private float amplitudeAgachado = .043f;
    [SerializeField, Range(3f, 13f)] private float frequenciaAgachado = 7.5f;
    [SerializeField, Range(.06f, .35f)] private float tempoSuavizacaoAltura = .18f;
    [SerializeField, Range(.06f, .35f)] private float tempoSuavizacaoPassos = .11f;

    [Header("Respiracao parado")]
    [SerializeField, Range(0f, .02f)] private float amplitudeRespiracao = .002f;
    [SerializeField, Min(.1f)] private float frequenciaRespiracao = 1.8f;

    private CharacterController controlador;
    private ScoobyController movimento;
    private ScoobyAgachar agachamento;
    private Vector3 posicaoLocalBase;
    private Vector3 ultimoLocalJogador;
    private Vector3 velocidadeCamera;
    private float fasePassos;
    private float alturaSuave;
    private float velocidadeAltura;
    private float intensidadeSuave;
    private bool inicializado;

    private void Awake()
    {
        Referencias();
        posicaoLocalBase = transform.localPosition;
        ultimoLocalJogador = controlador != null ? controlador.transform.position : transform.position;
        inicializado = true;
    }

    private void OnEnable()
    {
        Referencias();
        if (!inicializado)
        {
            posicaoLocalBase = transform.localPosition;
            inicializado = true;
        }
        if (controlador != null) ultimoLocalJogador = controlador.transform.position;
        velocidadeCamera = Vector3.zero;
        velocidadeAltura = 0f;
    }

    private void Referencias()
    {
        if (controlador == null) controlador = GetComponentInParent<CharacterController>();
        if (movimento == null) movimento = GetComponentInParent<ScoobyController>();
        if (agachamento == null) agachamento = GetComponentInParent<ScoobyAgachar>();
    }

    private void LateUpdate()
    {
        if (controlador == null || movimento == null) return;
        float dt = Mathf.Clamp(Time.deltaTime, .0001f, .05f);
        bool ativo = controlador.enabled && movimento.isActiveAndEnabled &&
                     !movimento.MovimentoBloqueadoExternamente;
        bool agachado = ativo && agachamento != null && agachamento.EstaAgachado;

        // Velocidade a partir do DESLOCAMENTO real: nao oscila por falsos
        // picos de CharacterController.velocity durante o empurra/puxa.
        Vector3 posAtual = controlador.transform.position;
        Vector3 deslocamento = posAtual - ultimoLocalJogador;
        ultimoLocalJogador = posAtual;
        deslocamento.y = 0f;
        float velocidadeHorizontal = ativo ? Mathf.Min(5f, deslocamento.magnitude / dt) : 0f;
        bool andando = ativo && velocidadeHorizontal > .10f &&
                       (controlador.isGrounded || velocidadeHorizontal < 1.7f);
        float intensidadeAlvo = andando ? Mathf.Clamp01(velocidadeHorizontal / (agachado ? .65f : 1.1f)) : 0f;
        intensidadeSuave = Mathf.MoveTowards(intensidadeSuave, intensidadeAlvo, dt * 6.5f);

        float amplitude = agachado ? amplitudeAgachado :
            Mathf.Lerp(amplitudeAndando, amplitudeCorrendo,
                Mathf.InverseLerp(2.5f, 4f, velocidadeHorizontal));
        if (andando)
        {
            float freq = agachado ? frequenciaAgachado :
                Mathf.Lerp(frequenciaAndando, frequenciaCorrendo,
                    Mathf.InverseLerp(2.5f, 4f, velocidadeHorizontal));
            float proporcao = agachado ? Mathf.Clamp(velocidadeHorizontal / 1.2f, .55f, 1.2f) :
                Mathf.Clamp(velocidadeHorizontal / 2.5f, .45f, 1.35f);
            fasePassos += dt * freq * proporcao;
        }

        float bobY = Mathf.Sin(fasePassos) * amplitude * intensidadeSuave;
        float bobX = Mathf.Cos(fasePassos * .5f) * amplitude * (agachado ? .18f : .45f) * intensidadeSuave;
        float respirar = Mathf.Sin(Time.time * frequenciaRespiracao) *
                         amplitudeRespiracao * (1f - intensidadeSuave);

        float alturaAlvo = agachado && agachamento != null ?
            agachamento.DeslocamentoCameraAgachada : 0f;
        alturaSuave = Mathf.SmoothDamp(alturaSuave, alturaAlvo, ref velocidadeAltura,
            tempoSuavizacaoAltura, Mathf.Infinity, dt);

        Vector3 alvo = posicaoLocalBase + new Vector3(bobX, -alturaSuave + bobY + respirar, 0f);
        transform.localPosition = Vector3.SmoothDamp(transform.localPosition, alvo,
            ref velocidadeCamera, agachado ? tempoSuavizacaoPassos : (1f / Mathf.Max(.1f, suavizacao)), Mathf.Infinity, dt);
    }

    private void OnDisable()
    {
        if (inicializado) transform.localPosition = posicaoLocalBase;
        velocidadeCamera = Vector3.zero;
        velocidadeAltura = 0f;
    }
}
