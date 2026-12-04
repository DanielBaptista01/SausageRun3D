using UnityEngine;

namespace SausageRun3D.InGameV31
{
    public enum SR31BowlKind { Water, Food }

    /// <summary>Componente de um pote. O alimento/água permanece cheio e pode ser usado novamente.
    /// NÃO lê teclado: um único controlador escolhe o pote mais próximo por vez.</summary>
    [DisallowMultipleComponent]
    public sealed class SR31Bowl : MonoBehaviour
    {
        [Header("Pote / conteúdo")]
        public SR31BowlKind kind;
        public Transform interactionAnchor;
        [Tooltip("Exige o personagem junto do pote; distância no plano XZ.")]
        [Range(0.4f, 1.6f)] public float interactionRange = 1.0f;
        [Tooltip("Desnível máximo entre os pés de Scooby e a base do pote.")]
        [Range(0.15f, 0.9f)] public float maximumFootHeightDifference = 0.65f;
        public bool alwaysFull = true;

        [Header("Áudio específico")]
        public AudioClip useSound;
        [Range(0f, 1f)] public float soundVolume = 0.85f;
        public AudioSource soundSource;
        [Tooltip("Tempo mínimo entre usos sucessivos (impede repetição múltipla no mesmo frame).")]
        [Min(0.1f)] public float cooldown = 0.85f;

        [Header("Diagnóstico runtime")]
        [SerializeField] private int uses;
        [SerializeField] private string lastHealingReport = "Ainda não utilizado";
        private float nextUseAt;

        public int Uses { get { return uses; } }
        public string LastHealingReport { get { return lastHealingReport; } }
        public string Action { get { return kind == SR31BowlKind.Water ? "Beber água" : "Comer ração"; } }

        public Vector3 InteractionPosition
        {
            get { return interactionAnchor ? interactionAnchor.position : transform.position + Vector3.up * 0.12f; }
        }

        public bool CanUse(Transform scooby, Vector3 feet, out float planarDistance)
        {
            planarDistance = float.PositiveInfinity;
            if (!isActiveAndEnabled || !gameObject.activeInHierarchy || !scooby) return false;
            Vector3 p = InteractionPosition;
            planarDistance = Vector2.Distance(new Vector2(feet.x, feet.z), new Vector2(p.x, p.z));
            // interactionAnchor está no alto do pote; compara com a BASE do pote,
            // para impedir G de um piso superior ou de dentro de outro móvel.
            float bowlFloor = interactionAnchor ? interactionAnchor.position.y - .12f : transform.position.y;
            if (Mathf.Abs(feet.y - bowlFloor) > maximumFootHeightDifference) return false;
            if (planarDistance > interactionRange) return false;
            // Checa obstrução entre Scooby e o pote; ignora o próprio pote e Scooby.
            Vector3 from = feet + Vector3.up * 0.22f;
            Vector3 to = p + Vector3.up * 0.03f;
            Vector3 segment = to - from;
            float length = segment.magnitude;
            if (length > 0.1f)
            {
                RaycastHit[] hits = Physics.RaycastAll(from, segment / length, length,
                    ~0, QueryTriggerInteraction.Ignore);
                foreach (RaycastHit h in hits)
                {
                    if (!h.collider || h.distance >= length - .07f) continue;
                    if (h.collider.transform.IsChildOf(scooby) ||
                        h.collider.transform.IsChildOf(transform)) continue;
                    // Não interagir através de paredes, baús e móveis sólidos.
                    return false;
                }
            }
            return true;
        }

        public bool TryConsume(MonoBehaviour scoobyVida, string customHealMethod = "")
        {
            if (!isActiveAndEnabled || Time.timeScale <= 0f || Time.unscaledTime < nextUseAt)
                return false;
            nextUseAt = Time.unscaledTime + Mathf.Max(.1f, cooldown);
            uses++;

            bool healed = SR31HealingAdapter.TryRestoreFull(scoobyVida, out lastHealingReport, customHealMethod);
            if (!healed)
            {
                Debug.LogWarning("[SR31 Potes] " + name + ": não foi possível confirmar a cura. " +
                    lastHealingReport + ". Verifique a ligação com ScoobyVida.", this);
            }
            if (useSound)
            {
                if (!soundSource) soundSource = GetComponent<AudioSource>();
                if (soundSource)
                {
                    soundSource.pitch = Random.Range(0.96f, 1.04f);
                    soundSource.PlayOneShot(useSound, soundVolume);
                }
                else Debug.LogWarning("[SR31 Potes] AudioSource ausente em " + name, this);
            }
            return true;
        }
    }
}
