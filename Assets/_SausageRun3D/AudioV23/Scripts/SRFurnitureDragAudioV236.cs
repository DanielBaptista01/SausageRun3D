using UnityEngine;

namespace SausageRun3D.AudioV23
{
    /// <summary>
    /// Som posicional de atrito de um movel que REALMENTE desliza no piso.
    /// Nao adiciona Rigidbody, nao altera collider nem movimentacao do objeto.
    /// Detecta deslizamento fisico perto do Scooby ou pode receber BeginDrag/EndDrag.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SRFurnitureDragAudioV236 : MonoBehaviour
    {
        [Header("Arquivo de som (substituivel por gravacao real)")]
        public AudioClip scrapeClip;
        [Header("Referencias e modo de acionamento")]
        public Transform scooby;
        [Tooltip("Se ativo, somente BeginDrag/EndDrag acionam o som. Conecte aos eventos de arrasto existentes.")]
        public bool requireExplicitDrag = false;
        [Tooltip("No modo automatico, o arrasto so e ouvido se Scooby estiver proximo.")]
        [Min(0.5f)] public float playerDistance = 3.2f;
        [Tooltip("Exige contato do movel com o piso (nao toca ao transportar no ar).")]
        public bool requireGroundContact = true;

        [Header("Velocidade real do movel")]
        [Min(0.01f)] public float minimumHorizontalSpeed = 0.10f;
        [Min(0.1f)] public float fullVolumeSpeed = 1.5f;
        [Min(0.2f)] public float teleportSpeedCutoff = 9f;
        [Range(0f, 1f)] public float maxVolume = 0.45f;
        [Range(0.05f, 1f)] public float fadeSeconds = 0.18f;
        [Range(2f, 30f)] public float maxAudibleDistance = 15f;

        private AudioSource source;
        private Collider[] objectColliders;
        private readonly RaycastHit[] floorHits = new RaycastHit[16];
        private Vector3 lastPosition;
        private bool hasSample;
        private bool explicitDragActive;
        private float smoothedHorizontalSpeed;
        private float lastTime;
        private bool initialized;

        public bool IsMakingScrapeSound { get { return source && source.isPlaying && source.volume > 0.02f; } }

        private void Awake()
        {
            InitializeAudio();
            ResetMotion();
        }
        private void OnEnable() { ResetMotion(); }
        private void OnDisable()
        {
            explicitDragActive = false;
            if (source) source.Stop();
        }

        private void InitializeAudio()
        {
            if (initialized) return;
            initialized = true;
            // Fonte exclusiva: nunca reconfigura um AudioSource que o movel ja utiliza.
            Transform child = transform.Find("SR_Furniture_Scrape_V236");
            GameObject soundGo = child ? child.gameObject : new GameObject("SR_Furniture_Scrape_V236");
            if (!child) soundGo.transform.SetParent(transform, false);
            source = soundGo.GetComponent<AudioSource>();
            if (!source) source = soundGo.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Logarithmic;
            source.minDistance = 1.2f;
            source.maxDistance = maxAudibleDistance;
            source.volume = 0f;
            objectColliders = GetComponentsInChildren<Collider>(true);
        }
        private void ResetMotion()
        {
            lastPosition = transform.position;
            lastTime = Time.time;
            hasSample = false;
            smoothedHorizontalSpeed = 0f;
        }

        /// <summary>Conectar ao comeco real do agarrar/arrastar (opcional).</summary>
        public void BeginDrag()
        {
            explicitDragActive = true;
            ResetMotion(); // nao emite impacto falso por deslocamento anterior
        }
        /// <summary>Conectar ao fim real do arrasto (opcional).</summary>
        public void EndDrag()
        {
            explicitDragActive = false;
            if (source) source.volume = 0f;
            if (source) source.Stop();
            ResetMotion();
        }
        public void SetDragging(bool dragging)
        {
            if (dragging && !explicitDragActive) BeginDrag();
            else if (!dragging && explicitDragActive) EndDrag();
        }

        private bool IsOneOfOurColliders(Collider hit)
        {
            if (!hit) return false;
            return hit.transform == transform || hit.transform.IsChildOf(transform);
        }
        private bool OnFloor()
        {
            if (!requireGroundContact) return true;
            if (objectColliders == null || objectColliders.Length == 0)
                objectColliders = GetComponentsInChildren<Collider>(true);
            if (objectColliders.Length == 0) return false;
            Bounds bounds = new Bounds();
            bool found = false;
            for (int i = 0; i < objectColliders.Length; i++)
            {
                Collider c = objectColliders[i];
                if (!c || !c.enabled || c.isTrigger) continue;
                if (!found) { bounds = c.bounds; found = true; }
                else bounds.Encapsulate(c.bounds);
            }
            if (!found) return false;
            // Origem acima do ponto inferior para detectar o piso sob o movel.
            Vector3 origin = new Vector3(bounds.center.x, bounds.min.y + 0.23f, bounds.center.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, floorHits, 0.41f,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = floorHits[i].collider;
                if (c && !IsOneOfOurColliders(c)) return true;
            }
            return false;
        }

        private void LateUpdate()
        {
            InitializeAudio();
            if (!source) return;
            if (source.clip != scrapeClip)
            {
                if (source.isPlaying) source.Stop();
                source.clip = scrapeClip;
                source.volume = 0f;
            }
            source.maxDistance = maxAudibleDistance;
            if (!scrapeClip) return;

            float now = Time.time;
            float dt = now - lastTime;
            Vector3 at = transform.position;
            if (!hasSample) { lastPosition = at; lastTime = now; hasSample = true; return; }
            if (dt <= 0.0001f) return;
            Vector3 delta = at - lastPosition;
            float speed = new Vector2(delta.x, delta.z).magnitude / dt;
            float verticalSpeed = Mathf.Abs(delta.y) / dt;
            lastPosition = at;
            lastTime = now;
            // Desconsidera teleporte, arrasto vertical, rigido lancado no ar.
            bool physicallySliding = speed >= minimumHorizontalSpeed && speed <= teleportSpeedCutoff &&
                verticalSpeed < 1.5f && OnFloor();
            bool nearPlayer = scooby && Vector3.Distance(scooby.position, at) <= playerDistance;
            bool allowed = requireExplicitDrag ? explicitDragActive : nearPlayer;
            float target = (physicallySliding && allowed) ? maxVolume *
                Mathf.InverseLerp(minimumHorizontalSpeed, Mathf.Max(minimumHorizontalSpeed + 0.1f, fullVolumeSpeed), speed) : 0f;
            smoothedHorizontalSpeed = Mathf.MoveTowards(smoothedHorizontalSpeed, speed, dt * 3.0f);
            source.pitch = Mathf.Lerp(0.94f, 1.07f,
                Mathf.InverseLerp(minimumHorizontalSpeed, fullVolumeSpeed, smoothedHorizontalSpeed));
            float newVolume = Mathf.MoveTowards(source.volume, target,
                dt * maxVolume / Mathf.Max(0.05f, fadeSeconds));
            if (newVolume > 0.001f && !source.isPlaying) source.Play();
            source.volume = newVolume;
            if (source.isPlaying && newVolume <= 0.001f) source.Stop();
        }
    }
}
