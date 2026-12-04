using UnityEngine;

/// <summary>
/// Define transferencias de pendurada especificas entre moveis.
/// O jogador precisa chegar a ponta da borda e apertar A/D + Espaco.
/// Sem conexao, nao existe transferencia para evitar atalhos indesejados.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BordaPenduravel))]
public sealed class ConexaoPendurada : MonoBehaviour
{
    [Header("Conexoes laterais")] 
    public BordaPenduravel proximaDireita;
    public BordaPenduravel proximaEsquerda;

    [Header("Dificuldade")]
    [Range(.55f, 1.5f)] public float alcanceMaximo = 1.16f;
    [Range(0f, .4f)] public float diferencaMaximaDeAltura = .18f;
}
