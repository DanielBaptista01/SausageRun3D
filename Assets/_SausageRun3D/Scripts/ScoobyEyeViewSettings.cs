using UnityEngine;

namespace SausageRun3D.Scooby
{
    // Mantem os nomes dos campos das versoes anteriores para nao quebrar a cena.
    // IMPORTANTE: keepApplied=false permite que o script de olhar vertical controle
    // a rotacao da camera (versoes anteriores resetavam a rotacao em LateUpdate).
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public class ScoobyEyeViewSettings : MonoBehaviour
    {
        [Header("Ajuste fino (posicao relativa ao Scooby)")]
        public Vector3 localEyePosition = new Vector3(0f, 0.38f, 0.24f);
        public Vector3 localEyeEuler = new Vector3(4f, 0f, 0f);
        [Range(55f, 110f)] public float fieldOfView = 84f;
        [Range(0.01f, 0.2f)] public float nearClip = 0.03f;
        public bool keepApplied = true;

        [HideInInspector] public Camera previousCamera;
        [HideInInspector] public bool previousCameraEnabled;
        [HideInInspector] public AudioListener previousListener;
        [HideInInspector] public bool previousListenerEnabled;
        [HideInInspector] public SkinnedMeshRenderer scoobyRenderer;
        [HideInInspector] public Mesh originalMesh;
        [HideInInspector] public Material[] originalMaterials;
        [HideInInspector] public GameObject[] affectedObjects;
        [HideInInspector] public int[] previousLayers;

        private void OnEnable()
        {
            if (keepApplied) ApplyView();
        }

        private void OnValidate()
        {
            if (keepApplied) ApplyView();
        }

        private void LateUpdate()
        {
            if (keepApplied) ApplyView();
        }

        public void ApplyView()
        {
            transform.localPosition = localEyePosition;
            transform.localRotation = Quaternion.Euler(localEyeEuler);
            Camera view = GetComponent<Camera>();
            if (view != null)
            {
                view.fieldOfView = fieldOfView;
                view.nearClipPlane = nearClip;
            }
        }
    }
}
