using UnityEngine;

namespace SausageRun3D.AudioV23
{
    [DisallowMultipleComponent]
    public sealed class SRChestAudioV237 : MonoBehaviour
    {
        public SRGameplayAudioDirectorV237 audioDirector;
        public Transform lidPivot;
        public Transform scoobyRoot;
        public BoxCollider interiorArea; // Opcional: collider existente do bau, sem criar nova fisica.
        [Tooltip("Caixa interna local calculada pelo instalador; NAO adiciona Collider nem Trigger.")]
        public Vector3 interiorLocalCenter = new Vector3(0f, .4f, 0f);
        public Vector3 interiorLocalSize = new Vector3(.8f, .8f, .8f);
        public bool detectMovingLid = true;
        public bool autoDetectScoobyInside = true;
        [Range(8f, 65f)] public float openingAngle = 15f;
        [Range(1f, 14f)] public float closingAngle = 6f;
        public bool lidInitiallyOpen;
        [Range(.08f, 1f)] public float lidSoundCooldown = .30f;
        private Quaternion closedRotation;
        private bool isOpen;
        private bool isInside;
        private bool wasInside;
        private float lastLidSound = -100f;
        private float spawnedTime;
        public bool IsInside { get { return isInside; } }
        public bool IsLidOpen { get { return isOpen; } }
        private void Awake()
        {
            if (!audioDirector) audioDirector = FindFirstObjectByType<SRGameplayAudioDirectorV237>();
            if (!scoobyRoot && audioDirector) scoobyRoot = audioDirector.scooby;
            if (lidPivot) closedRotation = lidPivot.localRotation;
            isOpen = lidInitiallyOpen;
            spawnedTime = Time.time;
        }
        private void Update()
        {
            if (detectMovingLid && lidPivot && Time.time - spawnedTime >= .25f)
            {
                float angle = Quaternion.Angle(lidPivot.localRotation, closedRotation);
                if (!isOpen && angle >= openingAngle) OpenLid(true);
                else if (isOpen && angle <= closingAngle) CloseLid(true);
            }
            if (autoDetectScoobyInside && scoobyRoot)
            {
                Vector3 check = scoobyRoot.position + Vector3.up * .35f;
                bool inArea;
                if (interiorArea) inArea = interiorArea.enabled && interiorArea.gameObject.activeInHierarchy && interiorArea.bounds.Contains(check);
                else
                {
                    Vector3 local = transform.InverseTransformPoint(check) - interiorLocalCenter;
                    Vector3 half = interiorLocalSize * .5f;
                    inArea = Mathf.Abs(local.x) < half.x && Mathf.Abs(local.y) < half.y && Mathf.Abs(local.z) < half.z;
                }
                if (inArea != wasInside) { wasInside = inArea; SetScoobyInside(inArea); }
            }
        }
        public void OpenLid(bool playSound)
        {
            if (isOpen) return;
            isOpen = true;
            if (playSound && Time.time - lastLidSound > lidSoundCooldown && audioDirector)
            { audioDirector.PlayChestAt(transform.position, audioDirector.chestOpen); lastLidSound = Time.time; }
            SyncEnclosure();
        }
        public void CloseLid(bool playSound)
        {
            if (!isOpen) return;
            isOpen = false;
            if (playSound && Time.time - lastLidSound > lidSoundCooldown && audioDirector)
            { audioDirector.PlayChestAt(transform.position, audioDirector.chestClose); lastLidSound = Time.time; }
            SyncEnclosure();
        }
        public void SetScoobyInside(bool inside)
        {
            if (inside == isInside) return;
            isInside = inside;
            SyncEnclosure();
        }
        private void SyncEnclosure()
        {
            if (audioDirector) audioDirector.SetChestOccupiedClosed(this, isInside && !isOpen);
        }
        private void OnDisable() { if (audioDirector) audioDirector.SetChestOccupiedClosed(this, false); }
        private void OnDestroy() { if (audioDirector) audioDirector.SetChestOccupiedClosed(this, false); }
    }

    // Optional enter/exit sensor; does not block characters or modify gameplay collisions.
    [DisallowMultipleComponent]
    public sealed class SRChestInteriorTriggerV237 : MonoBehaviour
    {
        public SRChestAudioV237 owner;
        private void OnTriggerEnter(Collider other)
        {
            if (owner && owner.scoobyRoot && other &&
                (other.transform == owner.scoobyRoot || other.transform.IsChildOf(owner.scoobyRoot)))
                owner.SetScoobyInside(true);
        }
        private void OnTriggerExit(Collider other)
        {
            if (owner && owner.scoobyRoot && other &&
                (other.transform == owner.scoobyRoot || other.transform.IsChildOf(owner.scoobyRoot)))
                owner.SetScoobyInside(false);
        }
    }
}
