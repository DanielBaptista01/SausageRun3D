using UnityEngine;

namespace SausageRun3D.Scooby
{
    /// <summary>
    /// Rotates ONLY an existing bone in the skinned Scooby 3D model.
    /// Never creates camera-attached meshes, paws, muzzle, or extra models.
    /// The Animator remains responsible for the base pose.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(10000)]
    public sealed class ScoobyRealHeadFollow : MonoBehaviour
    {
        [Header("References: actual Scooby 3D skeleton")]
        public Transform playerRoot;
        public Camera viewpoint;
        public SkinnedMeshRenderer scoobyMesh;
        public Transform headBone;

        [Header("Head follows vertical look")]
        public bool follow = true;
        [Range(0f, 1f)] public float strength = 0.6f;
        [Range(0f, 70f)] public float maxUpAngle = 26f;
        [Range(0f, 70f)] public float maxDownAngle = 38f;
        public bool invertPitch;

        private Quaternion lastAppliedWorld;
        private Quaternion lastBaseWorld;
        private bool modifiedLastFrame;

        private void LateUpdate()
        {
            if (!Application.isPlaying || !follow || playerRoot == null || viewpoint == null ||
                scoobyMesh == null || headBone == null || !IsActualSkinBone())
            {
                RestoreIfUnchanged();
                return;
            }

            // Determine pitch relative to the dog's up axis, not camera localEulerAngles,
            // which can be misleading with parent rotations.
            Vector3 up = playerRoot.up.normalized;
            Vector3 forward = viewpoint.transform.forward.normalized;
            float signedUpPitch = Mathf.Asin(Mathf.Clamp(Vector3.Dot(forward, up), -1f, 1f)) * Mathf.Rad2Deg;
            float downPitch = -signedUpPitch;
            float pitch = Mathf.Clamp(downPitch * strength, -maxUpAngle, maxDownAngle);
            if (invertPitch) pitch = -pitch;

            // Respect the Animator. If an animation did not update this bone this frame,
            // remove our previous offset rather than accumulating rotations each frame.
            Quaternion sampled = headBone.rotation;
            Quaternion basePose = modifiedLastFrame && Quaternion.Angle(sampled, lastAppliedWorld) < 0.1f
                ? lastBaseWorld : sampled;

            Vector3 axis = viewpoint.transform.right.normalized;
            Quaternion wanted = Quaternion.AngleAxis(pitch, axis) * basePose;
            headBone.rotation = wanted;
            lastBaseWorld = basePose;
            lastAppliedWorld = wanted;
            modifiedLastFrame = true;
        }

        private bool IsActualSkinBone()
        {
            Transform[] bones = scoobyMesh.bones;
            if (bones == null) return false;
            foreach (Transform bone in bones)
            {
                if (bone == headBone) return true;
            }
            return false;
        }

        private void RestoreIfUnchanged()
        {
            if (headBone != null && modifiedLastFrame &&
                Quaternion.Angle(headBone.rotation, lastAppliedWorld) < 0.1f)
                headBone.rotation = lastBaseWorld;
            modifiedLastFrame = false;
        }

        private void OnDisable() => RestoreIfUnchanged();
    }
}
