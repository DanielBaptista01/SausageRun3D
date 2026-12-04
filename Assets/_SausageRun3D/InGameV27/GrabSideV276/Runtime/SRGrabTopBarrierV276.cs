using System.Collections.Generic;
using UnityEngine;
using SausageRun3D.GrabSideV275;
using SausageRun3D.GrabElevationV277;

namespace SausageRun3D.GrabSideV276
{
    /// <summary>
    /// Trava a movimentacao FISICA de um movel enquanto Scooby estiver apoiado no topo.
    /// Funciona mesmo se um script antigo iniciar arrasto sem consultar CanStartGrab.
    /// Nao interfere no movimento pela lateral: solta o bloqueio ao sair da superficie.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-30000)]
    public sealed class SRGrabTopBarrierV276 : MonoBehaviour
    {
        public Transform scooby;
        public SRDraggableSurfaceV275 surface;
        public bool preventMovementWhileSupported = true;
        public bool verboseDiagnostics = false;
        [Tooltip("Protege o movel quando Scooby esta em uma plataforma MAIS ALTA e perto dele, ainda que a plataforma nao seja arrastavel.")]
        public float elevatedGrabGuardHorizontalRange = SRGrabElevationV277.GuardHorizontalDistance;

        private bool locked;
        private int blockedMovementFrames;
        private Vector3 anchorPosition;
        private Quaternion anchorRotation;
        private Rigidbody[] rigidbodies;
        private RigidbodyConstraints[] originalConstraints;
        private readonly List<Vector3> bodyPositions = new List<Vector3>();
        private readonly List<Quaternion> bodyRotations = new List<Quaternion>();
        private float nextLookup;

        private static readonly List<SRGrabTopBarrierV276> Active = new List<SRGrabTopBarrierV276>();
        public bool IsPhysicallyLocked { get { return locked; } }
        public int BlockedMovementFrames { get { return blockedMovementFrames; } }

        private void Awake()
        {
            if (!surface) surface = GetComponent<SRDraggableSurfaceV275>();
            if (!scooby) LookupPlayer();
            CacheRigidbodies();
        }

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
        }

        private void OnDisable()
        {
            Unlock();
            Active.Remove(this);
        }

        private void OnDestroy() { Active.Remove(this); }

        public static bool IsStandingOnAnyMovable(Transform player)
        {
            if (!player) return false;
            for (int i = 0; i < Active.Count; i++)
            {
                SRGrabTopBarrierV276 obj = Active[i];
                if (obj && obj.enabled && obj.gameObject.activeInHierarchy && obj.surface &&
                    (obj.locked || SRGrabTopGeometryV276.IsStandingOn(player, obj.surface) ||
                     (SRGrabElevationV277.IsAboveFurnitureTop(player, obj.surface) &&
                      SRGrabElevationV277.HorizontalDistanceFromFurniture(player, obj.surface) <= obj.elevatedGrabGuardHorizontalRange)))
                    return true;
            }
            return false;
        }

        public static SRGrabTopBarrierV276 SupportedMovable(Transform player)
        {
            if (!player) return null;
            for (int i = 0; i < Active.Count; i++)
            {
                SRGrabTopBarrierV276 b = Active[i];
                if (b && b.enabled && b.gameObject.activeInHierarchy && b.surface &&
                    SRGrabTopGeometryV276.IsStandingOn(player, b.surface)) return b;
            }
            return null;
        }

        private void LookupPlayer()
        {
            GameObject go = GameObject.Find("Scooby");
            if (go) scooby = go.transform;
        }

        private void CacheRigidbodies()
        {
            // Nao congela o proprio Scooby se outro sistema o parentear temporariamente.
            var bodies = new List<Rigidbody>();
            foreach (Rigidbody rb in GetComponentsInChildren<Rigidbody>(true))
            {
                if (!rb || (scooby && (rb.transform == scooby || rb.transform.IsChildOf(scooby)))) continue;
                bodies.Add(rb);
            }
            rigidbodies = bodies.ToArray();
            originalConstraints = new RigidbodyConstraints[rigidbodies.Length];
            bodyPositions.Clear();
            bodyRotations.Clear();
            for (int i = 0; i < rigidbodies.Length; i++)
            {
                originalConstraints[i] = rigidbodies[i] ? rigidbodies[i].constraints : RigidbodyConstraints.None;
                bodyPositions.Add(Vector3.zero);
                bodyRotations.Add(Quaternion.identity);
            }
        }

        private void FixedUpdate()
        {
            if (!preventMovementWhileSupported) { Unlock(); return; }
            if (!locked && ShouldBlockMovement()) Lock();
            if (locked) ReinforceRigidbodies();
        }

        private void Update()
        {
            if (!preventMovementWhileSupported) { Unlock(); return; }
            if (!locked && ShouldBlockMovement()) Lock();
            if (locked) ReinforceRigidbodies();
        }

        // Chamado por um segundo componente no FIM do LateUpdate, apos scripts
        // antigos que atualizam o transform durante Update ou LateUpdate.
        public void ReconcileAfterGameplay()
        {
            if (!preventMovementWhileSupported) { Unlock(); return; }
            if (!locked)
            {
                if (ShouldBlockMovement()) Lock();
                return;
            }

            // Restaura deslocamentos iniciados por handlers de arrasto antigos.
            bool moved = (transform.position - anchorPosition).sqrMagnitude > .00000001f ||
                         Quaternion.Angle(transform.rotation, anchorRotation) > .001f;
            if (moved) transform.SetPositionAndRotation(anchorPosition, anchorRotation);
            for (int i = 0; i < rigidbodies.Length; i++)
            {
                Rigidbody rb = rigidbodies[i];
                if (!rb) continue;
                if ((rb.position - bodyPositions[i]).sqrMagnitude > .00000001f ||
                    Quaternion.Angle(rb.rotation, bodyRotations[i]) > .001f)
                {
                    rb.position = bodyPositions[i];
                    rb.rotation = bodyRotations[i];
                    moved = true;
                }
            }
            ReinforceRigidbodies();
            if (moved)
            {
                blockedMovementFrames++;
                Physics.SyncTransforms();
            }

            // Agora que a posicao original foi restaurada, verificamos a saida:
            // andar/pular para fora libera o movel normalmente.
            if (!ShouldBlockMovement()) Unlock();
        }

        /// <summary>
        /// Nao precisa estar APOIADO no movel. Quando o personagem esta sobre
        /// outra plataforma, acima do topo Y deste movel e dentro do raio de
        /// alcance horizontal de seu antigo handler, o arrasto e bloqueado.
        /// </summary>
        public bool ShouldBlockMovement()
        {
            if (!preventMovementWhileSupported || !surface) return false;
            if (!scooby && Time.unscaledTime >= nextLookup) LookupPlayer();
            if (!scooby) return false;
            if (IsPlayerStanding()) return true;
            return SRGrabElevationV277.IsAboveFurnitureTop(scooby, surface) &&
                   SRGrabElevationV277.HorizontalDistanceFromFurniture(scooby, surface) <=
                   Mathf.Max(0.25f, elevatedGrabGuardHorizontalRange);
        }

        private bool IsPlayerStanding()
        {
            if (!scooby && Time.unscaledTime >= nextLookup)
            {
                LookupPlayer();
                nextLookup = Time.unscaledTime + 1f;
            }
            return scooby && surface && SRGrabTopGeometryV276.IsStandingOn(scooby, surface);
        }

        private void Lock()
        {
            if (locked) return;
            if (rigidbodies == null) CacheRigidbodies();
            locked = true;
            anchorPosition = transform.position;
            anchorRotation = transform.rotation;
            for (int i = 0; i < rigidbodies.Length; i++)
            {
                Rigidbody rb = rigidbodies[i];
                if (!rb) continue;
                originalConstraints[i] = rb.constraints;
                bodyPositions[i] = rb.position;
                bodyRotations[i] = rb.rotation;
            }
            ReinforceRigidbodies();
            if (verboseDiagnostics) Debug.Log("[GRAB V27.6] Travado por apoio: " + name, this);
        }

        private void ReinforceRigidbodies()
        {
            if (!locked || rigidbodies == null) return;
            foreach (Rigidbody rb in rigidbodies)
            {
                if (!rb) continue;
                rb.constraints = RigidbodyConstraints.FreezeAll;
                if (!rb.isKinematic)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }

        private void Unlock()
        {
            if (!locked) return;
            locked = false;
            if (rigidbodies != null)
            {
                for (int i = 0; i < rigidbodies.Length; i++)
                {
                    Rigidbody rb = rigidbodies[i];
                    if (rb) rb.constraints = originalConstraints[i];
                }
            }
            if (verboseDiagnostics) Debug.Log("[GRAB V27.6] Liberado: " + name, this);
        }
    }
}
