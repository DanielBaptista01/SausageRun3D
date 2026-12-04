using UnityEngine;

namespace SausageRun56
{
    /// <summary>
    /// Uses ONLY the actual animated Scooby SkinnedMeshRenderer. There is no HUD,
    /// extra camera, fake ear, 2D nose, or duplicated dog mesh.
    /// The existing camera look script still owns its rotation; this component
    /// adjusts the animated HEAD bone, and follows a real eye reference on it.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(32700)]
    public sealed class SR56VisaoAnatomicaReal : MonoBehaviour
    {
        [Header("Required: existing Scooby and animated Head bone")]
        public Transform raizScooby;
        public Transform ossoCabeca;
        public Transform referenciaOlhos;
        public SkinnedMeshRenderer modeloOriginal;
        public Camera cameraOlhos;

        [Header("Physical head-look limits in degrees")]
        [Range(0f, 65f)] public float limiteCima = 40f;
        [Range(0f, 85f)] public float limiteBaixo = 80f;
        [Range(0f, 65f)] public float limiteLateral = 50f;
        [Range(0f, 1f)] public float acompanhamentoCabeca = 1f;

        [Header("Do not override special chest/cutscene cameras")]
        public bool cameraEspecialAtiva;
        public bool detectarCameraEspecial = true;
        [Min(.15f)] public float limiarCameraEspecial = .65f;
        public bool mostrarGizmos;

        private Quaternion baseLocal;
        private Quaternion resultadoLocal;
        private bool temUltimo;
        private Vector3 ultimaCamera;
        private Vector3 ultimaRaiz;
        private bool temPose;
        private bool suspensoAuto;
        public bool EmCameraEspecial { get { return cameraEspecialAtiva || suspensoAuto; } }
        public void DefinirCameraEspecial(bool ativo) { cameraEspecialAtiva = ativo; if (!ativo) { suspensoAuto = false; temPose = false; } }

        private void Awake()
        {
            if (!cameraOlhos) cameraOlhos = GetComponent<Camera>();
            if (ossoCabeca) { baseLocal = ossoCabeca.localRotation; resultadoLocal = baseLocal; }
            if (raizScooby) ultimaRaiz = raizScooby.position;
            ultimaCamera = transform.position;
        }

        private void OnEnable()
        {
            temPose = false;
            suspensoAuto = false;
            temUltimo = false;
        }

        private void LateUpdate()
        {
            if (!raizScooby || !ossoCabeca || !referenciaOlhos || !cameraOlhos || !modeloOriginal) return;
            // A player controller can intentionally place the camera elsewhere
            // inside a chest. Do not snap it back to Scooby's head.
            if (cameraEspecialAtiva) { temPose = false; ultimaCamera = transform.position; ultimaRaiz = raizScooby.position; return; }
            if (detectarCameraEspecial && temPose)
            {
                float rootMove = Vector3.Distance(raizScooby.position, ultimaRaiz);
                float camMove = Vector3.Distance(transform.position, ultimaCamera);
                if (!suspensoAuto && camMove > limiarCameraEspecial && rootMove < limiarCameraEspecial * .40f)
                    suspensoAuto = true;
                if (suspensoAuto)
                {
                    // Only resume when a cutscene/controller has returned the
                    // camera to the character. No forced teleports.
                    if (Vector3.Distance(transform.position, referenciaOlhos.position) < limiarCameraEspecial * .35f)
                        suspensoAuto = false;
                    else { ultimaCamera = transform.position; ultimaRaiz = raizScooby.position; return; }
                }
            }

            // Animator typically rewrites bone pose in Update. If it has NOT,
            // restore the base pose before applying a new mouse look delta;
            // otherwise rotations would accumulate each frame.
            if (temUltimo && Quaternion.Angle(ossoCabeca.localRotation, resultadoLocal) < .08f)
                ossoCabeca.localRotation = baseLocal;
            baseLocal = ossoCabeca.localRotation;

            Vector3 localLook = raizScooby.InverseTransformDirection(transform.forward).normalized;
            float pitch = -Mathf.Asin(Mathf.Clamp(localLook.y, -1f, 1f)) * Mathf.Rad2Deg;
            float yaw = Mathf.Atan2(localLook.x, localLook.z) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, -limiteCima, limiteBaixo);
            yaw = Mathf.Clamp(yaw, -limiteLateral, limiteLateral);

            // Apply to the ORIGINAL head/ear/muzzle geometry via its real bone.
            // Camera rotation is untouched, preserving mouse look and WASD.
            Quaternion orientacao = raizScooby.rotation * Quaternion.Euler(pitch, yaw, 0f) * Quaternion.Inverse(raizScooby.rotation);
            Quaternion normal = ossoCabeca.rotation;
            ossoCabeca.rotation = Quaternion.Slerp(normal, orientacao * normal, acompanhamentoCabeca);
            resultadoLocal = ossoCabeca.localRotation;
            temUltimo = true;

            // The eye reference is an empty Transform fixed inside the actual
            // bone hierarchy: no new visual components or fictional geometry.
            transform.position = referenciaOlhos.position;
            ultimaCamera = transform.position;
            ultimaRaiz = raizScooby.position;
            temPose = true;
        }

        private void OnDrawGizmosSelected()
        {
            if (!mostrarGizmos || !referenciaOlhos) return;
            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(referenciaOlhos.position, .025f);
            Gizmos.DrawRay(referenciaOlhos.position, transform.forward * .22f);
        }
    }
}
