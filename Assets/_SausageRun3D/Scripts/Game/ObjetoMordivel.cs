using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Correcao 34: mordida individual, mantendo suporte a sala + corredor.
/// Mover uma instancia nao pode arrastar outra copia mordivel, inclusive
/// quando uma foi colocada acidentalmente dentro da hierarquia da outra.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider))]
public sealed class ObjetoMordivel : MonoBehaviour
{
    [Header("Movimentacao")]
    [Min(0.2f)] public float velocidadeMaxima = 4f;
    [Min(0.05f)] public float alcanceMordida = 1.70f;
    [Tooltip("Limites legados usados apenas se nenhum piso valido for encontrado.")]
    public Vector2 limiteMinXZ;
    public Vector2 limiteMaxXZ;

    [Header("Pisos permitidos - Etapa 30")]
    [Tooltip("Referencia antiga. Continua valida, mas nao limita mais ao corredor.")]
    public Renderer pisoPermitido;
    [Tooltip("Pode conter Chao_Sala, Chao_Corredor e outros pisos desejados.")]
    public Renderer[] pisosAdicionais;
    [Tooltip("Descobre automaticamente Chao_Sala e Chao_Corredor, inclusive em cenas antigas.")]
    public bool permitirSalaECorredor = true;
    [Min(0.03f)] public float toleranciaAlturaDoPiso = 0.30f;

    [Header("Jogo")]
    public string nomeExibicao = "movel";
    public bool podeMover = true;

    readonly List<Renderer> pisosValidos = new List<Renderer>();
    readonly List<Transform> copiasAninhadas = new List<Transform>();
    readonly List<Vector3> posicoesCopias = new List<Vector3>();
    readonly List<Quaternion> rotacoesCopias = new List<Quaternion>();
    BoxCollider caixa;
    Rigidbody corpo;
    float alturaOriginal;
    bool avisouSemPiso;
    public bool SendoMordido { get; private set; }

    void Awake()
    {
        caixa = GetComponent<BoxCollider>();
        corpo = GetComponent<Rigidbody>();
        alturaOriginal = transform.position.y;
        PrepararCorpo();
        AtualizarPisosPermitidos();
    }

    void OnEnable()
    {
        if (caixa == null) caixa = GetComponent<BoxCollider>();
        if (corpo == null) corpo = GetComponent<Rigidbody>();
        alturaOriginal = transform.position.y;
        AtualizarPisosPermitidos();
    }

    void PrepararCorpo()
    {
        if (corpo == null) return;
        corpo.isKinematic = true;
        corpo.useGravity = false;
        corpo.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;
    }

    static bool NomeDePisoConhecido(string nome)
    {
        return nome == "Chao_Sala" || nome == "Piso_Sala" ||
               nome == "Chao_Corredor" || nome == "Piso_Corredor";
    }

    void AdicionarPiso(Renderer piso)
    {
        if (piso != null && piso.gameObject.activeInHierarchy && !pisosValidos.Contains(piso))
            pisosValidos.Add(piso);
    }

    public void AtualizarPisosPermitidos()
    {
        pisosValidos.Clear();
        AdicionarPiso(pisoPermitido);
        if (pisosAdicionais != null)
        {
            foreach (Renderer piso in pisosAdicionais) AdicionarPiso(piso);
        }
        if (permitirSalaECorredor)
        {
            // Descobre os dois tipos de piso mesmo que o Inspector antigo tenha
            // apenas Chao_Corredor em "Piso Permitido".
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r != null && NomeDePisoConhecido(r.name)) AdicionarPiso(r);
        }
    }

    public void DefinirMordida(bool ativo)
    {
        SendoMordido = ativo && podeMover;
        if (SendoMordido && pisosValidos.Count == 0) AtualizarPisosPermitidos();
    }

    bool PontoTemPiso(float x, float z, float baseY)
    {
        const float margem = 0.012f;
        foreach (Renderer piso in pisosValidos)
        {
            if (piso == null || !piso.gameObject.activeInHierarchy) continue;
            Bounds b = piso.bounds;
            if (x < b.min.x - margem || x > b.max.x + margem ||
                z < b.min.z - margem || z > b.max.z + margem)
                continue;
            // Nao confundir o teto ou um piso muito acima/abaixo com apoio valido.
            if (Mathf.Abs(b.max.y - baseY) <= toleranciaAlturaDoPiso)
                return true;
        }
        return false;
    }

    bool SobrePisosPermitidos(Bounds b)
    {
        // Testa o centro, as quatro quinas e os quatro meios das bordas.
        // Cada amostra pode estar sobre um piso diferente: permite cruzar
        // a transicao sala/corredor quando existe abertura fisica.
        float x0 = b.min.x + 0.035f;
        float x1 = b.max.x - 0.035f;
        float z0 = b.min.z + 0.035f;
        float z1 = b.max.z - 0.035f;
        if (x0 > x1) x0 = x1 = b.center.x;
        if (z0 > z1) z0 = z1 = b.center.z;
        float xm = b.center.x;
        float zm = b.center.z;
        float y = b.min.y;

        return PontoTemPiso(xm, zm, y) &&
               PontoTemPiso(x0, z0, y) && PontoTemPiso(x1, z0, y) &&
               PontoTemPiso(x0, z1, y) && PontoTemPiso(x1, z1, y) &&
               PontoTemPiso(xm, z0, y) && PontoTemPiso(xm, z1, y) &&
               PontoTemPiso(x0, zm, y) && PontoTemPiso(x1, zm, y);
    }

    static bool ColliderEhPiso(Collider c)
    {
        if (c == null) return false;
        string nome = c.name;
        return NomeDePisoConhecido(nome) ||
               nome.StartsWith("Chao_") || nome.StartsWith("Piso_") ||
               nome.StartsWith("Floor_");
    }

    bool NaoBloqueiaPorSerPiso(Collider outro, float baseY)
    {
        if (outro == null || outro.bounds.max.y > baseY + 0.10f) return false;
        if (ColliderEhPiso(outro)) return true;
        foreach (Renderer r in pisosValidos)
        {
            if (r == null) continue;
            if (outro.transform == r.transform ||
                outro.transform.IsChildOf(r.transform)) return true;
        }
        return false;
    }

    public bool TentarDeslizar(Vector3 delta, CharacterController scooby)
    {
        if (!SendoMordido || !podeMover || caixa == null || !caixa.enabled) return false;
        delta.y = 0f;
        if (delta.sqrMagnitude < 0.0000001f) return true;
        delta = Vector3.ClampMagnitude(delta, velocidadeMaxima * Time.deltaTime);
        Physics.SyncTransforms();

        Bounds atual = caixa.bounds;
        Bounds destinoBounds = new Bounds(atual.center + delta, atual.size);
        Vector3 destino = transform.position + delta;
        destino.y = alturaOriginal;

        // Se o objeto esta na sala, seu piso valido e Chao_Sala; se esta no corredor,
        // Chao_Corredor. Nao usamos os limites antigos exclusivos do corredor.
        if (pisosValidos.Count > 0)
        {
            if (!SobrePisosPermitidos(destinoBounds))
            {
                // Um piso pode ter sido ativado durante a partida: tentar atualizar.
                AtualizarPisosPermitidos();
                if (!SobrePisosPermitidos(destinoBounds)) return false;
            }
        }
        else
        {
            if (!avisouSemPiso)
            {
                Debug.LogWarning("ObjetoMordivel em '" + name + "' sem Chao_Sala/Chao_Corredor encontrados. Usando limites antigos.", this);
                avisouSemPiso = true;
            }
            if (limiteMaxXZ.x <= limiteMinXZ.x || limiteMaxXZ.y <= limiteMinXZ.y ||
                destinoBounds.min.x < limiteMinXZ.x || destinoBounds.max.x > limiteMaxXZ.x ||
                destinoBounds.min.z < limiteMinXZ.y || destinoBounds.max.z > limiteMaxXZ.y)
                return false;
        }

        // Colisao conservadora alinhada ao mundo: paredes, outros moveis e portas
        // continuam solidos. Nenhuma parede/collider da cena e modificado.
        Vector3 meio = new Vector3(
            Mathf.Max(0.035f, destinoBounds.extents.x - 0.023f),
            Mathf.Max(0.035f, destinoBounds.extents.y - 0.025f),
            Mathf.Max(0.035f, destinoBounds.extents.z - 0.023f));
        Collider[] contatos = Physics.OverlapBox(destinoBounds.center, meio,
            Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        foreach (Collider outro in contatos)
        {
            if (outro == null || outro == caixa || outro == scooby ||
                outro.transform.IsChildOf(transform) ||
                (scooby != null && outro.transform.IsChildOf(scooby.transform))) continue;
            if (NaoBloqueiaPorSerPiso(outro, destinoBounds.min.y)) continue;
            return false;
        }

        // Cada instancia mordivel e um objeto independente. Se uma copia tiver sido
        // colocada acidentalmente DENTRO de outra na Hierarchy, mover o pai nao
        // pode carregar a copia junto. Preserva a posicao mundial desses filhos.
        // Para eliminar o parentesco em definitivo, use o menu Correcao 34.
        SalvarPoseDasCopiasAninhadas();
        transform.position = destino;
        RestaurarPoseDasCopiasAninhadas();
        Physics.SyncTransforms();
        return true;
    }

    private void SalvarPoseDasCopiasAninhadas()
    {
        copiasAninhadas.Clear();
        posicoesCopias.Clear();
        rotacoesCopias.Clear();

        // So outros componentes ObjetoMordivel (nao as pecas do proprio banco)
        // devem ficar fixos: a almofada e as ferragens continuam acompanhando.
        foreach (ObjetoMordivel filho in GetComponentsInChildren<ObjetoMordivel>(true))
        {
            if (filho == null || filho == this) continue;
            // Se varios mordiveis estiverem aninhados, preservar apenas o
            // ancestral mordivel mais proximo, para nao quebrar as referencias.
            Transform outro = filho.transform;
            ObjetoMordivel ancestral = outro.parent != null
                ? outro.parent.GetComponentInParent<ObjetoMordivel>() : null;
            if (ancestral != this) continue;
            copiasAninhadas.Add(outro);
            posicoesCopias.Add(outro.position);
            rotacoesCopias.Add(outro.rotation);
        }
    }

    private void RestaurarPoseDasCopiasAninhadas()
    {
        for (int i = 0; i < copiasAninhadas.Count; i++)
        {
            Transform outro = copiasAninhadas[i];
            if (outro == null) continue;
            outro.SetPositionAndRotation(posicoesCopias[i], rotacoesCopias[i]);
        }
    }

    void OnDisable() { SendoMordido = false; }
}
