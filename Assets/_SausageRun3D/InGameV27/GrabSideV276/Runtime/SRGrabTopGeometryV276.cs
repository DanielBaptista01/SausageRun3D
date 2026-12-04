using UnityEngine;
using SausageRun3D.GrabSideV275;

namespace SausageRun3D.GrabSideV276
{
    /// <summary>
    /// Testa apoio do personagem sobre a SUPERFICIE SUPERIOR de um movel arrastavel.
    /// Usa altura dos pes + sobreposicao XZ + raycasts na fisica; a camera nao participa.
    /// </summary>
    public static class SRGrabTopGeometryV276
    {
        public const float FootAboveTolerance = 0.32f;
        public const float FootBelowTolerance = 0.09f;
        private static readonly RaycastHit[] RayHits = new RaycastHit[32];

        public static bool TryFindFeet(Transform player, out Vector3 center, out float footY, out float radius)
        {
            center = player ? player.position : Vector3.zero;
            footY = center.y;
            radius = 0.16f;
            if (!player) return false;

            CharacterController controller = player.GetComponent<CharacterController>();
            if (!controller) controller = player.GetComponentInChildren<CharacterController>(true);
            if (controller && controller.enabled)
            {
                Bounds box = controller.bounds;
                center = box.center;
                footY = box.min.y;
                radius = Mathf.Clamp(Mathf.Min(box.extents.x, box.extents.z), .10f, .42f);
                return true;
            }

            Collider best = null;
            foreach (Collider c in player.GetComponentsInChildren<Collider>(true))
            {
                if (!c || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                if (!best || c.bounds.size.y > best.bounds.size.y) best = c;
            }
            if (best)
            {
                Bounds box = best.bounds;
                center = box.center;
                footY = box.min.y;
                radius = Mathf.Clamp(Mathf.Min(box.extents.x, box.extents.z), .10f, .42f);
                return true;
            }

            // Alguns controladores usam uma raiz posicionada nos pes, sem collider no root.
            center = player.position;
            footY = center.y;
            radius = .16f;
            return true;
        }

        public static bool IsStandingOn(Transform player, SRDraggableSurfaceV275 surface)
        {
            if (!player || !surface || !surface.isActiveAndEnabled ||
                !surface.gameObject.activeInHierarchy || surface.transform.IsChildOf(player)) return false;

            Vector3 center;
            float footY, radius;
            if (!TryFindFeet(player, out center, out footY, out radius)) return false;
            return IsStandingOn(player, surface, center, footY, radius);
        }

        public static bool IsStandingOn(Transform player, SRDraggableSurfaceV275 surface,
                                        Vector3 footCenter, float footY, float radius)
        {
            if (!player || !surface || !surface.isActiveAndEnabled) return false;
            Collider[] colliders = surface.GetComponentsInChildren<Collider>(true);
            float maxSpan = Mathf.Clamp(radius * .58f, .08f, .24f);

            for (int i = 0; i < colliders.Length; i++)
            {
                Collider collider = colliders[i];
                if (!collider || !collider.enabled || collider.isTrigger ||
                    !collider.gameObject.activeInHierarchy ||
                    collider.transform == player || collider.transform.IsChildOf(player)) continue;

                Bounds box = collider.bounds;
                float gap = footY - box.max.y;
                if (gap < -FootBelowTolerance || gap > FootAboveTolerance) continue;

                // O centro (ou a area dos pes) deve estar EM CIMA do objeto, nao ao lado.
                bool overlaps = false;
                for (int k = 0; k < 5; k++)
                {
                    float x = footCenter.x;
                    float z = footCenter.z;
                    if (k == 1) x += maxSpan;
                    else if (k == 2) x -= maxSpan;
                    else if (k == 3) z += maxSpan;
                    else if (k == 4) z -= maxSpan;
                    if (x < box.min.x - .015f || x > box.max.x + .015f ||
                        z < box.min.z - .015f || z > box.max.z + .015f) continue;

                    // Raio descendente evita classificar a face lateral como apoio.
                    Vector3 origin = new Vector3(x, Mathf.Max(footY, box.max.y) + .29f, z);
                    int hits = Physics.RaycastNonAlloc(origin, Vector3.down, RayHits,
                        .29f + FootAboveTolerance + .23f, Physics.DefaultRaycastLayers,
                        QueryTriggerInteraction.Ignore);
                    for (int h = 0; h < hits; h++)
                    {
                        RaycastHit hit = RayHits[h];
                        if (hit.collider != collider || hit.normal.y < .53f) continue;
                        float surfaceGap = footY - hit.point.y;
                        if (surfaceGap >= -FootBelowTolerance && surfaceGap <= FootAboveTolerance)
                            return true;
                    }
                    overlaps = true;
                }
                // Fallback para MeshCollider/CapsuleCollider cuja sondagem nao atingiu
                // o triangulo, mas a geometria dos pes esta exatamente na altura do topo.
                // Usa tolerancia MENOR para evitar bloquear apenas por proximidade lateral.
                if (overlaps && gap >= -.035f && gap <= .16f)
                    return true;
            }
            return false;
        }

        public static float GetHighestColliderTop(SRDraggableSurfaceV275 surface)
        {
            if (!surface) return float.NaN;
            float top = float.NegativeInfinity;
            foreach (Collider c in surface.GetComponentsInChildren<Collider>(true))
                if (c && c.enabled && !c.isTrigger && c.gameObject.activeInHierarchy)
                    top = Mathf.Max(top, c.bounds.max.y);
            return top;
        }
    }
}
