using UnityEngine;

/// <summary>
/// Guarda um ponto de restauracao da camera anterior a Correcao 42.
/// Este componente NAO possui Update, LateUpdate ou qualquer comando de movimento.
/// Portanto, nao altera WASD, camera, colisao, agachamento ou animacao em runtime.
/// </summary>
[DisallowMultipleComponent]
public sealed class ScoobyCamera42Referencia : MonoBehaviour
{
    [HideInInspector] public bool configurado;
    [HideInInspector] public Vector3 posicaoAnteriorNaRaiz;
    [HideInInspector] public float nearAnterior;
    [HideInInspector] public float fovAnterior;
    [HideInInspector] public Vector3 posicaoAtualNaRaiz;

    private void OnDrawGizmosSelected()
    {
        Camera c = GetComponent<Camera>();
        if (c == null) return;
        Gizmos.color = new Color(0.30f, 0.95f, 0.65f, 0.85f);
        Gizmos.DrawWireSphere(transform.position, 0.024f);
        Gizmos.DrawRay(transform.position, transform.forward * 0.30f);
    }
}
