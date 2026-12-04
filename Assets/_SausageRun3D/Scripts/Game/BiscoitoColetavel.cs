using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Correcao 37: cada biscoito e coletado por sua propria area fisica, sem usar
/// bounds de outras pecas da fase ou de outros biscoitos.
/// Mantem os campos publicos das correcoes anteriores para preservar a cena.
/// </summary>
public class BiscoitoColetavel : MonoBehaviour
{
    [Header("Identificacao")]
    public string nomeDesafio;
    public DesafioBiscoitos desafio;
    public Transform scooby;

    [Header("Movimento visual")]
    [Min(0f)] public float amplitudeFlutuacao = 0.08f;
    [Min(0.1f)] public float velocidadeFlutuacao = 1.5f;
    [Tooltip("Compatibilidade com cenas antigas. Sem rotacao automatica.")]
    public float rotacaoPorSegundo = 0f;

    [Header("Coleta individual")]
    [Tooltip("Margem extra em metros alem da esfera do biscoito. Limite de 0,24 m.")]
    [Min(0f)] public float distanciaDeColeta = 0.20f;
    [Tooltip("Campo legado; nao pode expandir a area de coleta exageradamente.")]
    [Min(0f)] public float margemAdicionalCollider = 0f;
    [Min(0f)] public float distanciaContatoDireto = 0.20f;

    private Vector3 posicaoInicial;
    private Quaternion rotacaoInicial;
    private float tempoInicial;
    private float fase;
    private bool coletado;
    private bool iniciado;
    private bool avisou;
    private int ultimaTentativaFrame = -1;

    private SphereCollider esfera;
    private CharacterController controlador;
    private Renderer[] renderizadores;
    private bool[] renderizadoresAntes;
    private Collider[] colliders;
    private bool[] collidersAntes;

    private void Awake()
    {
        posicaoInicial = transform.position;
        rotacaoInicial = transform.rotation;
        fase = transform.GetSiblingIndex() * 0.55f;
        tempoInicial = Time.time;
        esfera = GetComponent<SphereCollider>();
        ColetarComponentesProprios();
        EncontrarReferencias();
        iniciado = true;
    }

    private void ColetarComponentesProprios()
    {
        List<Renderer> rs = new List<Renderer>();
        List<Collider> cs = new List<Collider>();

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            if (r != null && r.GetComponentInParent<BiscoitoColetavel>() == this)
                rs.Add(r);
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            if (c != null && c.GetComponentInParent<BiscoitoColetavel>() == this)
                cs.Add(c);

        renderizadores = rs.ToArray();
        colliders = cs.ToArray();
        renderizadoresAntes = new bool[renderizadores.Length];
        collidersAntes = new bool[colliders.Length];
        for (int i = 0; i < renderizadores.Length; i++)
            renderizadoresAntes[i] = renderizadores[i].enabled;
        for (int i = 0; i < colliders.Length; i++)
            collidersAntes[i] = colliders[i].enabled;
    }

    private void Update()
    {
        if (!iniciado || coletado) return;

        float altura = Mathf.Sin((Time.time - tempoInicial) *
            Mathf.Max(0.1f, velocidadeFlutuacao) + fase) * Mathf.Max(0f, amplitudeFlutuacao);

        transform.SetPositionAndRotation(
            new Vector3(posicaoInicial.x, posicaoInicial.y + altura, posicaoInicial.z),
            rotacaoInicial);
    }

    private void LateUpdate()
    {
        TentarColetar();
    }

    private void OnTriggerEnter(Collider outro)
    {
        if (PertenceAoScooby(outro)) TentarColetar();
    }

    private void OnTriggerStay(Collider outro)
    {
        if (PertenceAoScooby(outro)) TentarColetar();
    }

    private bool PertenceAoScooby(Collider outro)
    {
        if (outro == null) return false;
        EncontrarReferencias();
        if (scooby == null) return false;
        return outro.transform == scooby || outro.transform.IsChildOf(scooby);
    }

    private void EncontrarReferencias()
    {
        if (scooby == null)
        {
            GameObject go = GameObject.Find("Scooby");
            if (go != null) scooby = go.transform;
        }
        if (desafio == null)
            desafio = FindFirstObjectByType<DesafioBiscoitos>();
        if (scooby != null && controlador == null)
            controlador = scooby.GetComponent<CharacterController>();
    }

    private bool ListadoNaMissao()
    {
        if (desafio == null || desafio.biscoitos == null) return false;
        foreach (BiscoitoColetavel b in desafio.biscoitos)
            if (b == this) return true;
        return false;
    }

    private bool TemOutroBiscoitoFilho()
    {
        foreach (BiscoitoColetavel b in GetComponentsInChildren<BiscoitoColetavel>(true))
            if (b != null && b != this) return true;
        return false;
    }

    private void TentarColetar()
    {
        if (!iniciado || coletado || ultimaTentativaFrame == Time.frameCount) return;
        ultimaTentativaFrame = Time.frameCount;
        EncontrarReferencias();
        if (scooby == null || desafio == null || desafio.JogoEncerrado) return;

        // Evita desativar um grupo inteiro por engano. O reparo 37 organiza
        // as raizes como irmas, cada uma com exatamente um modelo visual.
        if (TemOutroBiscoitoFilho() || !ListadoNaMissao())
        {
            if (!avisou)
            {
                avisou = true;
                Debug.LogWarning("Biscoito 37: hierarquia ou referencia incorreta em '" +
                    name + "'. Use Sausage Run > 37 - Reparar 5 biscoitos independentes.", this);
            }
            return;
        }

        Vector3 centro = esfera != null
            ? esfera.transform.TransformPoint(esfera.center) : transform.position;
        float raio = 0.23f;
        if (esfera != null)
        {
            Vector3 s = esfera.transform.lossyScale;
            raio = esfera.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y), Mathf.Abs(s.z));
        }
        raio = Mathf.Clamp(raio, 0.07f, 0.38f);

        // Distancia da superficie da capsula, nao do pivot da camera nem de
        // outros colliders do Scooby que podem atingir a fase inteira.
        float distancia = DistanciaSuperficieScooby(centro);
        float margem = Mathf.Clamp(distanciaDeColeta, 0f, 0.24f) +
                       Mathf.Clamp(margemAdicionalCollider, 0f, 0.02f);

        if (distancia > raio + margem) return;
        if (!desafio.RegistrarColeta(this)) return;

        coletado = true;
        MostrarSomenteEsteBiscoito(false);
        Debug.Log("Coletado 1 biscoito: " + name + " | " +
                  desafio.Quantidade + "/" + desafio.Total, this);
    }

    private float DistanciaSuperficieScooby(Vector3 alvo)
    {
        if (controlador == null)
        {
            Vector3 centroFallback = scooby.position + Vector3.up * 0.30f;
            return Vector3.Distance(alvo, centroFallback);
        }

        Vector3 escala = controlador.transform.lossyScale;
        float raio = Mathf.Max(0.05f, controlador.radius *
            Mathf.Max(Mathf.Abs(escala.x), Mathf.Abs(escala.z)));
        float altura = Mathf.Max(2f * raio, controlador.height * Mathf.Abs(escala.y));
        Vector3 eixo = controlador.transform.up;
        Vector3 centro = controlador.transform.TransformPoint(controlador.center);
        float segmento = altura * 0.5f - raio;
        Vector3 a = centro - eixo * segmento;
        Vector3 b = centro + eixo * segmento;
        Vector3 v = b - a;
        float t = v.sqrMagnitude < 0.00001f ? 0f :
            Mathf.Clamp01(Vector3.Dot(alvo - a, v) / v.sqrMagnitude);
        return Mathf.Max(0f, Vector3.Distance(alvo, a + v * t) - raio);
    }

    private void MostrarSomenteEsteBiscoito(bool ativo)
    {
        if (renderizadores != null)
            for (int i = 0; i < renderizadores.Length; i++)
                if (renderizadores[i] != null)
                    renderizadores[i].enabled = ativo && renderizadoresAntes[i];
        if (colliders != null)
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] != null)
                    colliders[i].enabled = ativo && collidersAntes[i];
    }

    public void Restaurar()
    {
        coletado = false;
        avisou = false;
        ultimaTentativaFrame = -1;
        if (!gameObject.activeSelf) gameObject.SetActive(true);
        MostrarSomenteEsteBiscoito(true);
        if (!iniciado) return;
        transform.SetPositionAndRotation(posicaoInicial, rotacaoInicial);
        tempoInicial = Time.time;
    }
}
