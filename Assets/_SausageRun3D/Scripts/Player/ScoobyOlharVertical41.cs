using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Etapa 41: somente inclinacao VERTICAL da camera do Scooby.
/// NUNCA altera transform/rotacao/velocidade do corpo, por isso nao interfere no WASD.
/// A rotacao e aplicada por ultimo, apos a camera de imersao, agachamento e controle antigo.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(30000)]
public sealed class ScoobyOlharVertical41 : MonoBehaviour
{
    [Header("Referencia")]
    public MonoBehaviour controladorMovimento; // ScoobyController ou controlador principal, apenas para checar estado

    [Header("Limites naturais da cabeca")]
    [Range(-85f, -5f)] public float limiteCima = -32f;
    [Range(15f, 85f)] public float limiteBaixo = 76f;
    [Range(0.01f, 0.8f)] public float sensibilidadeMousePixels = 0.12f;
    [Range(0.1f, 8f)] public float sensibilidadeMouseLegado = 1.35f;
    [Range(0.01f, 0.3f)] public float suavizacaoSegundos = 0.06f;
    public bool inverterVertical = false;

    [Header("Ajuste de camera em relacao ao corpo")]
    [Tooltip("Se quiser ajustar depois da instalacao, mova a camera pelo Transform no Editor. Este script nao muda sua POSICAO.")]
    public bool mostrarAvisoCamera = false;

    [HideInInspector] public Vector3 posicaoBaseNoScooby; // evita recuos cumulativos ao reinstalar
    [HideInInspector] public bool baseDeCameraRegistrada;

    private float alvoPitch;
    private float pitchExibido;
    private float velocidadePitch;
    private float yawLocalBase;
    private float rollLocalBase;
    private bool iniciou;

    private void OnEnable()
    {
        // Se a camera foi configurada com um pitch inicial, partimos dele.
        Vector3 e = transform.localEulerAngles;
        float x = Mathf.DeltaAngle(0f, e.x);
        alvoPitch = pitchExibido = Mathf.Clamp(x, limiteCima, limiteBaixo);
        yawLocalBase = Mathf.DeltaAngle(0f, e.y);
        rollLocalBase = Mathf.DeltaAngle(0f, e.z);
        velocidadePitch = 0f;
        iniciou = true;
    }

    private void LateUpdate()
    {
        if (!iniciou) OnEnable();
        if (controladorMovimento != null && !controladorMovimento.isActiveAndEnabled)
            return; // durante baus/captura, nao interfere na camera especial

        float dy = 0f;
        if (Cursor.lockState == CursorLockMode.Locked)
        {
#if ENABLE_INPUT_SYSTEM
            if (Mouse.current != null)
                dy = Mouse.current.delta.ReadValue().y * sensibilidadeMousePixels;
#elif ENABLE_LEGACY_INPUT_MANAGER
            dy = Input.GetAxis("Mouse Y") * sensibilidadeMouseLegado;
#endif
        }
        // Evita picos de sensibilidade ao retomar o foco da janela.
        dy = Mathf.Clamp(dy, -18f, 18f);
        if (inverterVertical) dy = -dy;

        alvoPitch = Mathf.Clamp(alvoPitch - dy, limiteCima, limiteBaixo);
        pitchExibido = Mathf.SmoothDampAngle(
            pitchExibido, alvoPitch, ref velocidadePitch,
            suavizacaoSegundos, Mathf.Infinity, Time.deltaTime);
        pitchExibido = Mathf.Clamp(pitchExibido, limiteCima, limiteBaixo);

        // Importante: nao chama Rotate no Scooby, nao gira o eixo Y do corpo.
        transform.localRotation = Quaternion.Euler(pitchExibido, yawLocalBase, rollLocalBase);
    }

    public void CentralizarVisao()
    {
        alvoPitch = 0f;
        pitchExibido = 0f;
        velocidadePitch = 0f;
    }
}
