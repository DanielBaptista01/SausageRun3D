using UnityEngine;

namespace SausageRun3D.SR59CameraSafetyV1
{
    /// <summary>
    /// Verifica a posicao real da lente contra colliders solidos no inicio do jogo.
    /// Nao substitui nem desabilita SR59BarreiraVisaoExterna; age antes de seu LateUpdate.
    /// Limita a correcao espacial e recusa quando nao ha uma solucao geometrica segura.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30000)]
    [RequireComponent(typeof(Camera))]
    public sealed class SR59LensPreflightV1 : MonoBehaviour
    {
        [Tooltip("Raiz do personagem; seus colliders nao sao considerados obstaculos ambientais.")]
        public Transform scoobyRoot;

        [Min(0.015f)] public float lensRadius = 0.065f;
        [Min(0.005f)] public float surfaceClearance = 0.025f;
        [Range(0.08f, 0.45f)] public float maximumCorrection = 0.24f;
        [Range(0f, 4f)] public float startupWindowSeconds = 1.5f;
        public bool emitDiagnosticWarnings = true;
        [Tooltip("Nao aceita corrigir a lente para uma posicao separada do Scooby por parede ou movel solido.")]
        public bool keepCameraOnPlayerSide = true;

        [HideInInspector] public int correctionsApplied;
        [HideInInspector] public bool lastPositionHadObstruction;
        [HideInInspector] public bool lastCorrectionFailed;
        [HideInInspector] public string lastObstructionName;

        private readonly Collider[] overlaps = new Collider[128];
        private GameObject probeObject;
        private SphereCollider probe;
        private float startupTime;
        private bool warned;
        private bool hadValidCameraPose;
        private Vector3 lastValidCameraPosition;

        private void Awake()
        {
            startupTime = Time.unscaledTime;
            MakeProbe();
        }

        private void OnEnable()
        {
            startupTime = Time.unscaledTime;
            warned = false;
        }

        private void Start()
        {
            ValidateAndCorrect();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime - startupTime > startupWindowSeconds) return;
            ValidateAndCorrect();
        }

        private void MakeProbe()
        {
            if (probe) return;
            probeObject = new GameObject("SR59_Temporary_Lens_Sphere_DoNotSave");
            probeObject.hideFlags = HideFlags.HideAndDontSave;
            probe = probeObject.AddComponent<SphereCollider>();
            probe.radius = lensRadius;
            probe.isTrigger = true;
            probe.enabled = false; // So usado em ComputePenetration; nunca bloqueia o jogador.
        }

        private bool IsEnvironment(Collider collider)
        {
            if (!collider || !collider.enabled || collider.isTrigger) return false;
            if (!collider.gameObject.activeInHierarchy) return false;
            if (collider.transform.IsChildOf(transform)) return false;
            if (scoobyRoot && collider.transform.IsChildOf(scoobyRoot)) return false;
            return true;
        }

        private bool EvaluateSphere(Vector3 position, out Vector3 separation, out string culprit)
        {
            separation = Vector3.zero;
            culprit = null;
            if (!probe) return false;
            probe.radius = lensRadius;
            int count = Physics.OverlapSphereNonAlloc(position, lensRadius, overlaps, ~0,
                                                     QueryTriggerInteraction.Ignore);
            if (count >= overlaps.Length)
            {
                // Nunca mover baseado em um conjunto incompleto de colisoes.
                culprit = "Muitos colliders ao redor da lente (buffer lotado)";
                separation = Vector3.positiveInfinity;
                return true;
            }

            float deepest = 0f;
            for (int i = 0; i < count; ++i)
            {
                Collider other = overlaps[i];
                if (!IsEnvironment(other)) continue;
                Vector3 direction;
                float penetration;
                if (Physics.ComputePenetration(probe, position, Quaternion.identity,
                                               other, other.transform.position,
                                               other.transform.rotation,
                                               out direction, out penetration) &&
                    penetration > deepest + 0.0001f)
                {
                    deepest = penetration;
                    separation = direction * (penetration + surfaceClearance);
                    culprit = other.name;
                }
            }
            return deepest > 0.0001f;
        }

        private bool FindSafeCandidate(Vector3 origin, out Vector3 corrected, out string culprit)
        {
            corrected = origin;
            Vector3 step;
            if (!EvaluateSphere(origin, out step, out culprit)) return true;
            if (float.IsInfinity(step.x)) return false;

            Vector3 candidate = origin;
            // Se ja temos uma posicao limpa, prioriza ela; nunca saltar atraves de um obstaculo.
            if (hadValidCameraPose &&
                Vector3.Distance(origin, lastValidCameraPosition) <= maximumCorrection &&
                !EvaluateSphere(lastValidCameraPosition, out step, out culprit))
            {
                corrected = lastValidCameraPosition;
                return true;
            }

            // Resolve intersecoes de paredes/quinas, sem teleportar o personagem.
            for (int iteration = 0; iteration < 6; ++iteration)
            {
                if (!EvaluateSphere(candidate, out step, out culprit))
                {
                    corrected = candidate;
                    return true;
                }
                if (float.IsInfinity(step.x)) return false;
                Vector3 next = candidate + step;
                if (Vector3.Distance(origin, next) > maximumCorrection) return false;
                candidate = next;
            }
            if (!EvaluateSphere(candidate, out step, out culprit))
            {
                corrected = candidate;
                return true;
            }
            return false;
        }

        private bool HasObstacleBetweenScoobyAndCandidate(Vector3 candidate)
        {
            if (!scoobyRoot || !keepCameraOnPlayerSide) return false;
            // Compara na mesma altura da camera para nao confundir o proprio piso.
            Vector3 eyeReference = scoobyRoot.position;
            eyeReference.y = candidate.y;
            Vector3 segment = candidate - eyeReference;
            float length = segment.magnitude;
            if (length < lensRadius * 2f) return false;
            RaycastHit[] hits = Physics.RaycastAll(eyeReference, segment / length, length,
                                                   ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (!IsEnvironment(hit.collider)) continue;
                // Quando existe barreira entre a raiz e a posicao proposta,
                // nao atravessa a parede automaticamente.
                if (hit.distance < length - lensRadius) return true;
            }
            return false;
        }

        public void ValidateAndCorrect()
        {
            if (!isActiveAndEnabled) return;
            if (!probe) MakeProbe();
            Physics.SyncTransforms();
            Vector3 start = transform.position;
            Vector3 step;
            string obstruction;
            lastPositionHadObstruction = EvaluateSphere(start, out step, out obstruction);
            lastObstructionName = obstruction;
            lastCorrectionFailed = false;
            if (!lastPositionHadObstruction)
            {
                hadValidCameraPose = true;
                lastValidCameraPosition = start;
                return;
            }
            Vector3 corrected;
            if (FindSafeCandidate(start, out corrected, out obstruction) &&
                (corrected - start).sqrMagnitude > 0.00000001f &&
                !HasObstacleBetweenScoobyAndCandidate(corrected))
            {
                transform.position = corrected;
                correctionsApplied++;
                lastPositionHadObstruction = false;
                hadValidCameraPose = true;
                lastValidCameraPosition = corrected;
            }
            else
            {
                lastCorrectionFailed = true;
                if (emitDiagnosticWarnings && !warned)
                {
                    warned = true;
                    Debug.LogWarning("[SR59 Preflight] A lente esta intersectando '" +
                        (obstruction ?? "geometria nao identificada") +
                        "' e nao foi encontrada correcao segura em " + maximumCorrection +
                        "m. Camera mantida na posicao original. Inspecione o collider e o spawn.", this);
                }
            }
        }

        private void OnDestroy()
        {
            if (probeObject)
            {
                if (Application.isPlaying) Destroy(probeObject);
                else DestroyImmediate(probeObject);
            }
        }
    }
}
