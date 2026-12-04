using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun3D.AudioV23
{
    // V23.9: observador de coleta reutilizavel em itens que reaparecem ou sao reativados.
    [DisallowMultipleComponent]
    public sealed class SRCollectibleWatchV238 : MonoBehaviour
    {
        public enum Item { Cookie, Ball }
        public Item item;
        public Transform scooby;
        public SRGameplaySfxV238 audio;
        [Range(.5f, 5f)] public float pickupProximity = 2.6f;
        public bool detectRendererAndColliderChanges = true;

        private Transform originalParent;
        private Vector3 lastPosition;
        private bool originalHadVisual, originalHadCollider, wasVisible, wasTouchable;
        private bool fired, quitting, warmed, wasCarried;
        private float warmAt, lastPlayerNear;
        private Renderer[] visuals;
        private Collider[] colliders;
        private Collider2D[] colliders2d;

        private void Awake()
        {
            originalParent = transform.parent;
            visuals = GetComponentsInChildren<Renderer>(true);
            colliders = GetComponentsInChildren<Collider>(true);
            colliders2d = GetComponentsInChildren<Collider2D>(true);
            originalHadVisual = AnyVisual();
            originalHadCollider = AnyCollision();
            if (!audio) audio = FindFirstObjectByType<SRGameplaySfxV238>();
            if (!scooby)
            {
                GameObject player = GameObject.Find("Scooby");
                if (player) scooby = player.transform;
            }
            ArmForNextCollection();
        }

        private void OnEnable()
        {
            // Reaparecer de um pool deve permitir UMA nova coleta do mesmo item.
            if (Application.isPlaying) ArmForNextCollection();
        }

        private void ArmForNextCollection()
        {
            fired = false;
            warmed = false;
            warmAt = Time.unscaledTime + .2f;
            lastPlayerNear = -1000f;
            wasVisible = AnyVisual();
            wasTouchable = AnyCollision();
            lastPosition = transform.position;
            wasCarried = item == Item.Ball && scooby && transform.IsChildOf(scooby);
        }
        private bool AnyVisual()
        {
            if (visuals == null) return false;
            foreach (Renderer r in visuals) if (r && r.enabled && r.gameObject.activeInHierarchy) return true;
            return false;
        }
        private bool AnyCollision()
        {
            if (colliders != null) foreach (Collider c in colliders)
                if (c && c.enabled && c.gameObject.activeInHierarchy) return true;
            if (colliders2d != null) foreach (Collider2D c in colliders2d)
                if (c && c.enabled && c.gameObject.activeInHierarchy) return true;
            return false;
        }
        private bool RecentlyNear()
        {
            if (!scooby) return false;
            if ((scooby.position - lastPosition).sqrMagnitude <= pickupProximity * pickupProximity)
                lastPlayerNear = Time.unscaledTime;
            return Time.unscaledTime - lastPlayerNear <= .55f;
        }
        private void NotifyCollected()
        {
            if (fired || quitting || !warmed || !audio || !Application.isPlaying) return;
            if (!RecentlyNear()) return;
            Scene scene = gameObject.scene;
            if (!scene.IsValid() || !scene.isLoaded || scene != SceneManager.GetActiveScene()) return;
            fired = true;
            if (item == Item.Cookie) audio.CookieCollected();
            else audio.BallPickedUp();
        }
        private void LateUpdate()
        {
            if (!audio || !Application.isPlaying) return;
            if (Time.unscaledTime >= warmAt) warmed = true;
            RecentlyNear();
            bool visible = AnyVisual();
            bool touchable = AnyCollision();
            bool ballCarried = item == Item.Ball && scooby && transform.IsChildOf(scooby);

            if (fired)
            {
                // Rearmar somente quando o item estiver novamente disponivel no mundo.
                // Nao rearmar enquanto a bolinha ainda estiver na mao do Scooby.
                bool returnedToWorld = !ballCarried &&
                    ((originalHadVisual && visible) || (originalHadCollider && touchable));
                if (returnedToWorld &&
                    ((!wasVisible && visible) || (!wasTouchable && touchable) ||
                     (item == Item.Ball && transform.parent == originalParent)))
                    ArmForNextCollection();
            }
            else if (warmed)
            {
                // Nao atribuir coleta simplesmente por proximidade.
                if (ballCarried && !wasCarried && originalParent != transform.parent)
                    NotifyCollected();
                if (detectRendererAndColliderChanges &&
                    ((originalHadVisual && wasVisible && !visible) ||
                     (originalHadCollider && wasTouchable && !touchable)))
                    NotifyCollected();
            }
            wasVisible = visible;
            wasTouchable = touchable;
            wasCarried = ballCarried;
            lastPosition = transform.position;
        }
        private void OnDisable()
        {
            // Em pools, o OnEnable posterior rearmara o mesmo objeto.
            if (warmed) NotifyCollected();
        }
        private void OnDestroy() { if (warmed) NotifyCollected(); }
        private void OnApplicationQuit() { quitting = true; }
    }
}
