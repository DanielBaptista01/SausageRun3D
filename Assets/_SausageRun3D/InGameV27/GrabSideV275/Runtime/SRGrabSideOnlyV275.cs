using System;
using System.Collections.Generic;
using UnityEngine;
using SausageRun3D.GrabSideV276;
using SausageRun3D.GrabElevationV277;

namespace SausageRun3D.GrabSideV275
{
    /// <summary>
    /// Restricao de agarrar/arrastar: nao permite iniciar a acao enquanto
    /// Scooby estiver APOIADO sobre um movel marcado com SRDraggableSurfaceV275.
    /// Testa o suporte real em fisica, nao o angulo da camera nem so distancia.
    /// Para bloquear o inicio da acao e indispensavel chamar CanStartGrab no handler
    /// original (o instalador pode fazer isso quando reconhece um unico if de G).
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-220)]
    public sealed class SRGrabSideOnlyV275 : MonoBehaviour
    {
        public Transform scooby;
        [Range(0.10f, 0.55f)] public float probeStartAboveFeet = 0.30f;
        [Range(0.25f, 0.90f)] public float probeDistance = 0.56f;
        [Range(0.4f, 0.9f)] public float minimumSupportNormalY = 0.68f;
        [Range(0.05f, 0.35f)] public float maxFootAboveSupport = 0.24f;
        [Range(0.05f, 0.30f)] public float maxFootBelowSupport = 0.16f;
        public bool showDebugGizmos = false;

        private readonly RaycastHit[] hits = new RaycastHit[32];
        private int cachedFrame = -1;
        private bool cachedStanding;
        private SRDraggableSurfaceV275 cachedSurface;

        public bool IsOnDraggableTop { get { Refresh(); return cachedStanding; } }
        public SRDraggableSurfaceV275 SurfaceBelow { get { Refresh(); return cachedSurface; } }

        private void Awake()
        {
            if (!scooby) scooby = transform;
        }

        // Colocar esta verificacao no inicio da tentativa REAL de agarrar:
        // if (!SRGrabSideOnlyV275.CanStartGrab(transform)) return;
        public static bool CanStartGrab(Transform player)
        {
            // Usado pelo hook no handler de G: somente moveis fisicamente
            // ao alcance em 3D e abaixo da altura dos PES podem ser agarrados.
            if (!player || IsStandingOnAnyDraggable(player)) return false;
            return SRGrabElevationV277.CanOfferAnyGrabPrompt(player, 1.85f);
        }

        // Usado pela integracao no handler legado, que pode estar no componente
        // do proprio movel, e nao no Scooby. So e avaliado ao pressionar G.
        public static bool CanStartGrabCurrentScooby()
        {
            GameObject found = GameObject.Find("Scooby");
            return !found || CanStartGrab(found.transform);
        }

        public static bool IsStandingOnAnyDraggable(Transform player)
        {
            if (!player) return false;
            SRGrabSideOnlyV275 guard = player.GetComponent<SRGrabSideOnlyV275>();
            if (!guard) guard = player.GetComponentInParent<SRGrabSideOnlyV275>();
            if (!guard) guard = player.GetComponentInChildren<SRGrabSideOnlyV275>(true);
            // V27.6: a barreira fisica detecta o topo por colisor + pes, inclusive
            // quando o raycast anterior V27.5 deixava de detectar o objeto.
            if (SRGrabElevationV277.IsTooHighForNearbyFurniture(player)) return true;
            if (SRGrabTopBarrierV276.IsStandingOnAnyMovable(player)) return true;
            return guard && guard.IsOnDraggableTop;
        }

        private void Update()
        {
            // Mantem a verificacao pronta no frame de entrada para prompt e G.
            Refresh();
        }

        private void Refresh()
        {
            if (cachedFrame == Time.frameCount) return;
            cachedFrame = Time.frameCount;
            cachedStanding = false;
            cachedSurface = null;

            Transform root = scooby ? scooby : transform;
            float footY;
            float lateralRadius;
            Vector3 basePosition;
            DetermineFeet(root, out basePosition, out footY, out lateralRadius);
            float side = Mathf.Clamp(lateralRadius * 0.55f, 0.07f, 0.20f);
            // Cinco probes predefinidos: sem alocar vetores/arrays a cada frame.
            for (int o = 0; o < 5; o++)
            {
                Vector3 offset = Vector3.zero;
                if (o == 1) offset.x = side;
                else if (o == 2) offset.x = -side;
                else if (o == 3) offset.z = side;
                else if (o == 4) offset.z = -side;
                Vector3 origin = new Vector3(basePosition.x, footY + probeStartAboveFeet, basePosition.z) + offset;
                int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, probeDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float closest = float.PositiveInfinity;
                SRDraggableSurfaceV275 best = null;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = hits[i];
                    Collider collider = hit.collider;
                    if (!collider || collider.isTrigger || hit.normal.y < minimumSupportNormalY) continue;
                    if (collider.transform == root || collider.transform.IsChildOf(root)) continue;
                    SRDraggableSurfaceV275 marker = collider.GetComponentInParent<SRDraggableSurfaceV275>();
                    if (!marker || !marker.isActiveAndEnabled || !marker.IsOwnCollider(collider)) continue;
                    float gap = footY - hit.point.y;
                    if (gap > maxFootAboveSupport || gap < -maxFootBelowSupport) continue;
                    if (hit.distance >= closest) continue;
                    closest = hit.distance;
                    best = marker;
                }
                if (best)
                {
                    cachedStanding = true;
                    cachedSurface = best;
                    break;
                }
            }
        }

        private static void DetermineFeet(Transform player, out Vector3 basePos, out float footY, out float radius)
        {
            basePos = player.position;
            footY = basePos.y;
            radius = 0.24f;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (!cc) cc = player.GetComponentInChildren<CharacterController>(true);
            if (cc && cc.enabled)
            {
                Bounds b = cc.bounds;
                basePos = b.center;
                footY = b.min.y;
                radius = Mathf.Min(b.extents.x, b.extents.z);
                return;
            }
            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            if (!capsule) capsule = player.GetComponentInChildren<CapsuleCollider>(true);
            if (capsule && capsule.enabled)
            {
                Bounds b = capsule.bounds;
                basePos = b.center;
                footY = b.min.y;
                radius = Mathf.Min(b.extents.x, b.extents.z);
                return;
            }
            Collider collider = player.GetComponent<Collider>();
            if (collider && collider.enabled)
            {
                Bounds b = collider.bounds;
                basePos = b.center;
                footY = b.min.y;
                radius = Mathf.Min(b.extents.x, b.extents.z);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!showDebugGizmos || !Application.isPlaying) return;
            Gizmos.color = IsOnDraggableTop ? Color.red : Color.green;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.15f, 0.16f);
        }
    }

}
