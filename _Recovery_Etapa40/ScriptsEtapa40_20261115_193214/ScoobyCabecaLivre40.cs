using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Etapa 40: olhar com a cabeca, inclinacao e giro suave do corpo ao passar do limite do pescoco.
/// Coloque apenas na Camera principal do Scooby. Nao muda fisica, colisao ou movimento.
/// O instalador desativa o giro por mouse no ScoobyController para evitar comandos duplos.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(950)]
public sealed class ScoobyCabecaLivre40 : MonoBehaviour
{
    [Header("Corpo e camera")]
    public Transform corpoScooby;
    public bool capturarMouseNoPlay = true;

    [Header("Movimento com mouse")]
    [Range(0.02f, 0.8f)] public float sensibilidade = 0.12f;
    [Range(15f, 85f)] public float limiteLados = 58f;
    [Range(10f, 75f)] public float olharParaCima = 32f;
    [Range(20f, 89f)] public float olharParaBaixo = 72f;
    [Range(2f, 30f)] public float inclinacaoMaxima = 12f;
    [Range(1f, 24f)] public float suavizacaoRotacao = 14f;

    [Header("Cabeca inclinada")]
    public KeyCode inclinarEsquerda = KeyCode.Z;
    public KeyCode inclinarDireita = KeyCode.X;
    [Range(15f, 160f)] public float velocidadeInclinacao = 75f;

    private Quaternion rotacaoNeutraLocal;
    private float yawCabeca;
    private float pitchCabeca;
    private float rollCabeca;
    private bool inicializado;

    private void Awake()
    {
        rotacaoNeutraLocal = transform.localRotation;
        if (corpoScooby == null)
        {
            CharacterController c = GetComponentInParent<CharacterController>();
            if (c != null) corpoScooby = c.transform;
        }
        inicializado = true;
    }

    private void Start()
    {
        if (capturarMouseNoPlay && Application.isPlaying)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void LateUpdate()
    {
        if (!inicializado || corpoScooby == null) return;

        bool esc = false;
        bool click = false;
        float dx = 0f, dy = 0f;
        bool inclinandoEsquerda = false, inclinandoDireita = false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            esc = Keyboard.current.escapeKey.wasPressedThisFrame;
            inclinandoEsquerda = Keyboard.current.zKey.isPressed;
            inclinandoDireita = Keyboard.current.xKey.isPressed;
        }
        if (Mouse.current != null)
        {
            click = Mouse.current.leftButton.wasPressedThisFrame;
            Vector2 delta = Mouse.current.delta.ReadValue();
            dx = delta.x;
            dy = delta.y;
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        esc = Input.GetKeyDown(KeyCode.Escape);
        click = Input.GetMouseButtonDown(0);
        inclinandoEsquerda = Input.GetKey(inclinarEsquerda);
        inclinandoDireita = Input.GetKey(inclinarDireita);
        dx = Input.GetAxisRaw("Mouse X") * 10f;
        dy = Input.GetAxisRaw("Mouse Y") * 10f;
#endif
        if (esc) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (click && Cursor.lockState != CursorLockMode.Locked && capturarMouseNoPlay)
        { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

        if (Cursor.lockState == CursorLockMode.Locked)
        {
            float novoYaw = yawCabeca + dx * sensibilidade;
            float yawClamped = Mathf.Clamp(novoYaw, -limiteLados, limiteLados);
            float excedente = novoYaw - yawClamped;
            yawCabeca = yawClamped;
            if (Mathf.Abs(excedente) > 0.0001f)
                corpoScooby.Rotate(Vector3.up, excedente, Space.Self);

            // Rotacao X positiva no Unity faz a camera olhar para baixo.
            pitchCabeca = Mathf.Clamp(pitchCabeca - dy * sensibilidade,
                -olharParaCima, olharParaBaixo);
        }

        float direcaoRoll = (inclinandoEsquerda ? 1f : 0f) - (inclinandoDireita ? 1f : 0f);
        float rollDesejado = direcaoRoll * inclinacaoMaxima;
        rollCabeca = Mathf.MoveTowards(rollCabeca, rollDesejado,
            velocidadeInclinacao * Time.deltaTime);

        Quaternion alvo = rotacaoNeutraLocal * Quaternion.Euler(pitchCabeca, yawCabeca, rollCabeca);
        float t = 1f - Mathf.Exp(-suavizacaoRotacao * Time.deltaTime);
        transform.localRotation = Quaternion.Slerp(transform.localRotation, alvo, t);
    }

    public void RecalibrarPosicaoNeutra()
    {
        rotacaoNeutraLocal = transform.localRotation;
        yawCabeca = pitchCabeca = rollCabeca = 0f;
    }
}
