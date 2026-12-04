using UnityEngine;

namespace SausageRun3D.GrabSideV275
{
    /// <summary>Identifica as superficies de um movel arrastavel; nao muda fisica.</summary>
    [DisallowMultipleComponent]
    public sealed class SRDraggableSurfaceV275 : MonoBehaviour
    {
        private Collider[] ownColliders;
        private void Awake() { RefreshColliders(); }
        public void RefreshColliders()
        {
            ownColliders = GetComponentsInChildren<Collider>(true);
        }
        public bool IsOwnCollider(Collider collider)
        {
            if (!collider) return false;
            if (ownColliders == null) RefreshColliders();
            for (int i = 0; i < ownColliders.Length; i++)
                if (ownColliders[i] == collider) return true;
            return false;
        }
    }
}
