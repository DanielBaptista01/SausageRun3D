using UnityEngine;

/// <summary>
/// Marca uma borda de movel que o Scooby pode agarrar quando esta no ar.
/// O objeto deve ter um BoxCollider (prateleira, encosto, caixa, aparador etc.).
/// Prototipo: a deteccao considera caixas nao rotacionadas nos eixos X/Z.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class BordaPenduravel : MonoBehaviour
{
    [Tooltip("Pode subir sobre a superficie com W, se houver espaco livre?")]
    public bool permiteSubir = true;

    [Tooltip("Altura minima do local de onde o Scooby iniciou o salto. Ex.: 0.4 obriga subir numa cadeira antes.")]
    [Min(0f)] public float alturaMinimaOrigem = 0f;

    [Tooltip("Distancia horizontal maxima para agarrar esta borda.")]
    [Range(0.35f, 0.9f)] public float distanciaMaxima = 0.65f;

    private BoxCollider caixa;
    public BoxCollider Caixa
    {
        get
        {
            if (caixa == null) caixa = GetComponent<BoxCollider>();
            return caixa;
        }
    }
}
