using UnityEngine;
using SausageRun3D.GrabSideV275;
using SausageRun3D.GrabSideV276;

namespace SausageRun3D.GrabElevationV277
{
    /// <summary>
    /// Regra da V27.7: nunca agarrar um movel se os pes do Scooby estiverem
    /// na altura/acima do topo do movel, mesmo apoiado em OUTRO objeto.
    /// Tambem exige distancia real 3D, nao apenas XZ, para mostrar os prompts.
    /// </summary>
    public static class SRGrabElevationV277
    {
        // O collider do Scooby oscila alguns centimetros na borda de uma plataforma.
        // Uma tolerancia pequena previne um frame de interacao indevida.
        public const float HeightTolerance = 0.055f;
        public const float MaxGrabDistance = 1.65f;
        public const float GuardHorizontalDistance = 2.70f;

        private static SRDraggableSurfaceV275[] candidates;
        private static float nextScan;

        public static bool TryGetPlayerFeet(Transform player, out Vector3 feet)
        {
            feet = Vector3.zero;
            Vector3 center;
            float y, radius;
            if (!SRGrabTopGeometryV276.TryFindFeet(player, out center, out y, out radius)) return false;
            feet = new Vector3(center.x, y, center.z);
            return true;
        }

        public static bool TryGetFurnitureBounds(SRDraggableSurfaceV275 surface, out Bounds bounds)
        {
            bounds = new Bounds();
            if (!surface || !surface.isActiveAndEnabled || !surface.gameObject.activeInHierarchy) return false;
            bool found = false;
            foreach (Collider col in surface.GetComponentsInChildren<Collider>(true))
            {
                if (!col || !col.enabled || col.isTrigger || !col.gameObject.activeInHierarchy) continue;
                // Um collider do personagem nunca deve fazer parte da geometria alvo.
                if (!found) { bounds = col.bounds; found = true; }
                else bounds.Encapsulate(col.bounds);
            }
            return found;
        }

        public static bool IsAboveFurnitureTop(Transform player, SRDraggableSurfaceV275 surface,
                                                float tolerance = HeightTolerance)
        {
            Vector3 feet;
            Bounds b;
            if (!TryGetPlayerFeet(player, out feet) || !TryGetFurnitureBounds(surface, out b)) return false;
            // Se Scooby for temporariamente parentado ao movel, a restricao
            // continua valida. Ignoramos somente marcadores que sao filhos do proprio Scooby.
            if (surface.transform == player || surface.transform.IsChildOf(player)) return false;
            return feet.y >= b.max.y - Mathf.Max(0f, tolerance);
        }

        public static float HorizontalDistanceFromFurniture(Transform player, SRDraggableSurfaceV275 surface)
        {
            Vector3 feet;
            Bounds b;
            if (!TryGetPlayerFeet(player, out feet) || !TryGetFurnitureBounds(surface, out b)) return float.PositiveInfinity;
            float dx = Mathf.Max(b.min.x - feet.x, 0f, feet.x - b.max.x);
            float dz = Mathf.Max(b.min.z - feet.z, 0f, feet.z - b.max.z);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float RealDistanceToFurniture(Transform player, SRDraggableSurfaceV275 surface)
        {
            Vector3 feet;
            if (!TryGetPlayerFeet(player, out feet) || !surface) return float.PositiveInfinity;
            // Usa o corpo proximo ao chao. Evita distancia zero se jogador
            // esta acima de uma caixa mas sem contato direto com ela.
            Vector3 probe = feet + Vector3.up * 0.12f;
            float best = float.PositiveInfinity;
            foreach (Collider c in surface.GetComponentsInChildren<Collider>(true))
            {
                if (!c || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                best = Mathf.Min(best, Vector3.Distance(probe, c.ClosestPoint(probe)));
            }
            return best;
        }

        public static bool CanOfferGrab(Transform player, SRDraggableSurfaceV275 surface,
                                         float maxDistance = MaxGrabDistance)
        {
            if (!player || !surface || !TryGetFurnitureBounds(surface, out _)) return false;
            if (IsAboveFurnitureTop(player, surface)) return false;
            return RealDistanceToFurniture(player, surface) <= Mathf.Max(0.2f, maxDistance);
        }

        private static SRDraggableSurfaceV275[] FindCandidates()
        {
            if (candidates == null || Time.unscaledTime >= nextScan)
            {
                candidates = Object.FindObjectsByType<SRDraggableSurfaceV275>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                nextScan = Time.unscaledTime + 0.8f;
            }
            return candidates;
        }

        /// <summary>
        /// Fallback para scripts antigos em que o evento G nao fornece o alvo.
        /// A VERIFICACAO POR ALVO (CanOfferGrab) tem prioridade quando possivel.
        /// </summary>
        public static bool IsTooHighForNearbyFurniture(Transform player, float range = GuardHorizontalDistance)
        {
            if (!player) return false;
            foreach (var movable in FindCandidates())
            {
                if (!movable) continue;
                if (HorizontalDistanceFromFurniture(player, movable) > range) continue;
                if (IsAboveFurnitureTop(player, movable)) return true;
            }
            return false;
        }

        public static bool CanOfferAnyGrabPrompt(Transform player, float maxDistance = MaxGrabDistance)
        {
            if (!player) return false;
            foreach (var movable in FindCandidates())
                if (CanOfferGrab(player, movable, maxDistance)) return true;
            return false;
        }

        public static SRDraggableSurfaceV275 FindNearestTo(Transform source, float maxDistance)
        {
            if (!source) return null;
            float best = maxDistance;
            SRDraggableSurfaceV275 chosen = null;
            foreach (var movable in FindCandidates())
            {
                if (!movable || !TryGetFurnitureBounds(movable, out Bounds b)) continue;
                Vector3 nearest = b.ClosestPoint(source.position);
                float distance = Vector3.Distance(nearest, source.position);
                if (distance < best) { best = distance; chosen = movable; }
            }
            return chosen;
        }
    }
}
