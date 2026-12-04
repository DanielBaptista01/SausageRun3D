using UnityEngine;

namespace SausageRun58
{
    /// <summary>
    /// Protecao por colisao da lente sem mascara preta, teleporte do personagem ou alteracao de fisica.
    /// Opera APENAS na camera, depois de controladores existentes. Nao pode impedir clipping
    /// em renderers sem colisores adequados / geometria aberta.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(31980)]
    public sealed class SR58CameraContatoSeguro : MonoBehaviour
    {
        public Transform scooby;
        public Camera cameraOlhos;
        public SR58OlharBau olharBau;
        public LayerMask camadasObstaculos = ~0;
        [Range(.005f, .055f)] public float folga = .016f;
        [Range(.03f, .45f)] public float recuoMaximo = .24f;
        public bool diagnostico;
        public int conflitosNoUltimoFrame { get; private set; }
        private readonly Collider[] colliders = new Collider[128];
        private readonly RaycastHit[] impactos = new RaycastHit[128];
        private GameObject objetoConsulta;
        private SphereCollider esferaConsulta;
        private Vector3 anteriorSeguro;
        private bool temAnterior;

        private void Awake()
        {
            if (!cameraOlhos) cameraOlhos = GetComponent<Camera>();
            objetoConsulta = new GameObject("SR58_SondaCamera_Temporaria");
            objetoConsulta.hideFlags = HideFlags.HideAndDontSave;
            objetoConsulta.transform.SetParent(transform, false);
            esferaConsulta = objetoConsulta.AddComponent<SphereCollider>();
            esferaConsulta.isTrigger = true;
            esferaConsulta.enabled = false; // Apenas usado em ComputePenetration, nunca na fisica do gameplay.
        }
        private void OnDestroy()
        {
            if (objetoConsulta) Destroy(objetoConsulta);
        }
        private bool Valido(Collider c)
        {
            return c && c.enabled && c.gameObject.activeInHierarchy &&
                   !(scooby && c.transform.IsChildOf(scooby));
        }
        private float RaioPlanoProximo()
        {
            float n = Mathf.Max(.008f, cameraOlhos.nearClipPlane);
            float halfH = n * Mathf.Tan(Mathf.Clamp(cameraOlhos.fieldOfView, 15f, 155f) * Mathf.Deg2Rad * .5f);
            float halfW = halfH * Mathf.Max(.25f, cameraOlhos.aspect);
            return Mathf.Clamp(Mathf.Sqrt(halfH * halfH + halfW * halfW) + folga, .024f, .16f);
        }
        private bool Sobreposto(Vector3 pos, float raio, out Vector3 correcao)
        {
            correcao = Vector3.zero;
            int n = Physics.OverlapSphereNonAlloc(pos, raio, colliders, camadasObstaculos, QueryTriggerInteraction.Ignore);
            conflitosNoUltimoFrame = 0;
            // OverlapSphere usa volumes; ComputePenetration usa as geometrias reais suportadas.
            for (int i = 0; i < n; i++)
            {
                Collider c = colliders[i];
                if (!Valido(c)) continue;
                if (esferaConsulta != null)
                {
                    esferaConsulta.radius = raio;
                    if (Physics.ComputePenetration(esferaConsulta, pos, Quaternion.identity,
                        c, c.transform.position, c.transform.rotation, out Vector3 normal, out float profundidade))
                    {
                        correcao += normal * (profundidade + folga);
                        conflitosNoUltimoFrame++;
                    }
                    else
                    {
                        // MeshCollider de geometria irregular pode nao fornecer penetracao;
                        // checar tambem a superficie mais proxima, sem supor faces internas.
                        Vector3 q = c.ClosestPoint(pos);
                        Vector3 d = pos - q;
                        float dist = d.magnitude;
                        if (dist > .0001f && dist < raio)
                        {
                            correcao += d / dist * (raio - dist + folga);
                            conflitosNoUltimoFrame++;
                        }
                    }
                }
                else
                {
                    Vector3 q = c.ClosestPoint(pos);
                    float d = Vector3.Distance(pos, q);
                    if (d < raio) { correcao += (pos - q).normalized * (raio - d + folga); conflitosNoUltimoFrame++; }
                }
            }
            return conflitosNoUltimoFrame > 0;
        }
        private void LateUpdate()
        {
            if (!cameraOlhos || !scooby || (olharBau && olharBau.Ativo)) return;
            // A origem segue a altura do olho, mas permanece proxima do centro do animal,
            // evitando a origem no outro lado de uma parede.
            Vector3 desejado = cameraOlhos.transform.position;
            Vector3 local = scooby.InverseTransformPoint(desejado);
            Vector3 origem = scooby.TransformPoint(new Vector3(0f, Mathf.Clamp(local.y, .18f, .83f), 0f));
            Vector3 delta = desejado - origem;
            float comprimento = delta.magnitude;
            if (comprimento < .001f) return;
            float raio = RaioPlanoProximo();
            Vector3 dir = delta / comprimento;
            int n = Physics.SphereCastNonAlloc(origem, raio, dir, impactos,
                comprimento + folga, camadasObstaculos, QueryTriggerInteraction.Ignore);
            float livre = comprimento;
            for (int i = 0; i < n; i++)
            {
                if (!Valido(impactos[i].collider)) continue;
                livre = Mathf.Min(livre, Mathf.Max(0f, impactos[i].distance - folga));
            }
            Vector3 candidato = origem + dir * livre;
            // Segunda verificacao do centro do near plane (e seus cantos pela esfera circunscrita).
            for (int i = 0; i < 3; i++)
            {
                Vector3 pontoPlano = candidato + transform.forward * Mathf.Max(.008f, cameraOlhos.nearClipPlane);
                if (!Sobreposto(pontoPlano, raio, out Vector3 ajuste)) break;
                if (ajuste.sqrMagnitude < 1e-8f) break;
                candidato += Vector3.ClampMagnitude(ajuste, .10f);
            }
            float deslocamento = Vector3.Distance(desejado, candidato);
            if (deslocamento > recuoMaximo)
            {
                // Uma correcao extrema sugeriria geometria invalida. Evita saltos de camera;
                // nao mascara a cena nem desliga o cullingMask.
                candidato = temAnterior && Vector3.Distance(anteriorSeguro, desejado) < .30f
                    ? anteriorSeguro : Vector3.MoveTowards(desejado, candidato, recuoMaximo);
                if (diagnostico && Time.frameCount % 120 == 0)
                    Debug.LogWarning("[SR58] Correcao de camera limitada. Confira colisores e o ponto ocular.", this);
            }
            cameraOlhos.transform.position = candidato;
            if (deslocamento < recuoMaximo) { anteriorSeguro = candidato; temAnterior = true; }
        }
    }
}
