using UnityEngine;
using SausageRun3D.GrabSideV275;
using SausageRun3D.GrabElevationV277;

namespace SausageRun3D.GameFixV29
{
    /// <summary>
    /// VERIFICACAO VISUAL: verde apenas quando o corpo colide/encosta lateralmente
    /// em UM movel arrastavel. Nao altera o comando G nem a fisica do jogador.
    /// Proximidade 1.25m NAO equivale a contato.
    /// </summary>
    public static class SRGrabPhysicalContactV294
    {
        // A folga do CharacterController e dos PhysX colliders pode deixar
        // menos de 5 cm entre duas superficies aparentemente encostadas.
        public const float DefaultSkinGap = 0.045f;

        private static Collider FindBody(Transform player)
        {
            if (!player) return null;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (!cc) cc = player.GetComponentInChildren<CharacterController>(true);
            if (cc && cc.enabled && cc.gameObject.activeInHierarchy) return cc;
            CapsuleCollider capsule = player.GetComponent<CapsuleCollider>();
            if (!capsule) capsule = player.GetComponentInChildren<CapsuleCollider>(true);
            if (capsule && capsule.enabled && !capsule.isTrigger && capsule.gameObject.activeInHierarchy)
                return capsule;
            Collider own = player.GetComponent<Collider>();
            if (own && own.enabled && !own.isTrigger && own.gameObject.activeInHierarchy) return own;
            return null;
        }

        public static bool HasValidPlayerBody(Transform player) { return FindBody(player) != null; }

        private static bool CloseEnough(Collider body, Collider furniture, float gap, out float distance)
        {
            distance = float.PositiveInfinity;
            if (!body || !furniture || !body.enabled || !furniture.enabled || furniture.isTrigger ||
                !body.gameObject.activeInHierarchy || !furniture.gameObject.activeInHierarchy) return false;

            Bounds a = body.bounds;
            Bounds b = furniture.bounds;
            a.Expand(gap * 2.0f);
            if (!a.Intersects(b)) return false;

            // Calcula o contato entre superfícies, nao entre os pivôs.
            Vector3 onFurniture = furniture.ClosestPoint(body.bounds.center);
            Vector3 onPlayer = body.ClosestPoint(onFurniture);
            onFurniture = furniture.ClosestPoint(onPlayer);
            onPlayer = body.ClosestPoint(onFurniture);
            distance = Vector3.Distance(onFurniture, onPlayer);
            if (distance <= gap) return true;

            // Corpos que ja se interpenetram sao tambem contato, se ComputePenetration
            // suportar o tipo de colisor presente (mesh nao convexo e ignorado).
            try
            {
                Vector3 direction; float penetration;
                if (Physics.ComputePenetration(body, body.transform.position, body.transform.rotation,
                    furniture, furniture.transform.position, furniture.transform.rotation,
                    out direction, out penetration))
                {
                    distance = 0f;
                    return true;
                }
            }
            catch (System.Exception) { /* Colisores nao suportados; usa ClosestPoint. */ }
            return false;
        }

        public static bool TryTouchingMovable(Transform player, SRDraggableSurfaceV275 movable,
            float contactGap, out float minimumGap)
        {
            minimumGap = float.PositiveInfinity;
            if (!player || !movable || !movable.isActiveAndEnabled || !movable.gameObject.activeInHierarchy)
                return false;
            if (movable.transform == player || movable.transform.IsChildOf(player)) return false;
            // Regra V27.7: sobre o movel ou sobre uma plataforma MAIS ALTA, jamais agarrar.
            if (SRGrabElevationV277.IsAboveFurnitureTop(player, movable)) return false;
            Collider body = FindBody(player);
            if (!body) return false;
            float gap = Mathf.Clamp(contactGap, .005f, .075f);
            // Quando Scooby utiliza CharacterController, o skinWidth cria uma
            // folga fisica normal mesmo quando visualmente ja encostou no movel.
            CharacterController motor = body as CharacterController;
            if (motor) gap = Mathf.Min(.09f, Mathf.Max(gap, motor.skinWidth * 1.08f));
            foreach (Collider candidate in movable.GetComponentsInChildren<Collider>(false))
            {
                if (!candidate || candidate.transform.IsChildOf(player) || candidate.isTrigger || !candidate.enabled)
                    continue;
                float distance;
                if (CloseEnough(body, candidate, gap, out distance))
                {
                    minimumGap = Mathf.Min(minimumGap, distance);
                    return true;
                }
                minimumGap = Mathf.Min(minimumGap, distance);
            }
            return false;
        }

        public static bool TouchingAnyMovable(Transform player, float contactGap,
            out SRDraggableSurfaceV275 touched, out float closestGap)
        {
            touched = null;
            closestGap = float.PositiveInfinity;
            if (!player) return false;
            foreach (SRDraggableSurfaceV275 movable in Object.FindObjectsByType<SRDraggableSurfaceV275>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                float gap;
                if (TryTouchingMovable(player, movable, contactGap, out gap))
                {
                    touched = movable;
                    closestGap = gap;
                    return true;
                }
                closestGap = Mathf.Min(closestGap, gap);
            }
            return false;
        }
    }
}
