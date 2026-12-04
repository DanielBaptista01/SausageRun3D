using UnityEngine;

/// <summary>
/// Etapa 38: ponto de spawn dentro da casinha e area de entrega da bolinha.
/// A area de vitoria fica no interior REAL da casinha: nao vence apenas ao
/// retornar ao corredor nem encostando na parede externa da casinha.
/// A casinha inteira pode ser movida/rotacionada pelo Transform raiz.
/// </summary>
[DefaultExecutionOrder(-800)]
public class CasinhaScoobyObjetivo : MonoBehaviour
{
    [Header("Referencias")]
    public Transform scooby;
    public Transform pontoSpawn;
    public SausageRunGameManager jogo;

    [Header("Spawn")]
    public bool reposicionarScoobyNoInicio = true;

    [Header("Area interior (coordenadas locais da casinha)")]
    public Vector3 centroInteriorLocal = new Vector3(0f, 0.40f, -0.12f);
    public Vector3 tamanhoInteriorLocal = new Vector3(1.05f, 0.90f, 1.22f);

    private void Awake()
    {
        ResolverReferencias();
        if (reposicionarScoobyNoInicio && scooby != null && pontoSpawn != null)
            ColocarScoobyNoSpawn();
    }

    private void Start()
    {
        ResolverReferencias();
    }

    private void Update()
    {
        if (scooby == null || jogo == null)
        {
            ResolverReferencias();
            if (scooby == null || jogo == null) return;
        }

        if (!jogo.Venceu && ScoobyEstaDentro(scooby))
            jogo.TentarVencerNaCasinha(this);
    }

    private void ResolverReferencias()
    {
        if (scooby == null)
        {
            GameObject player = GameObject.Find("Scooby");
            if (player != null) scooby = player.transform;
        }
        if (pontoSpawn == null) pontoSpawn = transform.Find("Spawn_Scooby");
        if (jogo == null) jogo = FindFirstObjectByType<SausageRunGameManager>();
    }

    private void ColocarScoobyNoSpawn()
    {
        CharacterController controller = scooby.GetComponent<CharacterController>();
        bool estavaAtivo = controller != null && controller.enabled;
        if (estavaAtivo) controller.enabled = false;

        scooby.SetPositionAndRotation(pontoSpawn.position, pontoSpawn.rotation);
        Physics.SyncTransforms();

        if (estavaAtivo) controller.enabled = true;
    }

    public bool ScoobyEstaDentro(Transform personagem)
    {
        if (personagem == null) return false;
        // Ponto no interior do corpo do cachorro, nao o pivot do objeto.
        Vector3 centroCorpo = personagem.position + Vector3.up * 0.28f;
        Vector3 pLocal = transform.InverseTransformPoint(centroCorpo) - centroInteriorLocal;
        Vector3 meia = tamanhoInteriorLocal * 0.5f;
        return Mathf.Abs(pLocal.x) <= meia.x &&
               Mathf.Abs(pLocal.y) <= meia.y &&
               Mathf.Abs(pLocal.z) <= meia.z;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.27f, 0.82f, 0.31f, 0.35f);
        Matrix4x4 anterior = Gizmos.matrix;
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(centroInteriorLocal, tamanhoInteriorLocal);
        Gizmos.color = new Color(0.26f, 0.78f, 0.24f, 1f);
        Gizmos.DrawWireCube(centroInteriorLocal, tamanhoInteriorLocal);
        Gizmos.matrix = anterior;
    }
}
