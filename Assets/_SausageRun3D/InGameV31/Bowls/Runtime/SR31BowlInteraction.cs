using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using SausageRun3D.InGameV27;

namespace SausageRun3D.InGameV31
{
    /// <summary>Controla UMA única tecla G e UM único prompt contextual,
    /// evitando disparar os dois potes simultaneamente ou gerar OnGUI.</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(18500)]
    public sealed class SR31BowlInteraction : MonoBehaviour
    {
        public Transform scooby;
        public MonoBehaviour scoobyVida;
        public SRHUDV27 hud;
        public SR31Bowl water;
        public SR31Bowl food;
        [Range(0, 200)] public int promptPriority = 90;
        [Tooltip("Opcional. Nome exato de uma função de cura existente em ScoobyVida, sem parâmetros ou com um parâmetro numérico. Só use se o diagnóstico não reconhecer a API.")]
        public string customHealMethod = "";
        [Tooltip("Diagnóstico: se o HUD V27 estiver em outra cena ou não existir, interação continua funcionando.")]
        public bool enablePrompt = true;

        [Header("Runtime - somente leitura")]
        [SerializeField] private string selectedBowl = "Nenhum";
        [SerializeField] private string inputStatus = "Não testado";
        [SerializeField] private string healingStatus = "Não testado";
        private SR31Bowl current;
        private bool sentPrompt;
        public string SelectedBowl { get { return selectedBowl; } }
        // V32: origem unica e segura da elegibilidade compartilhada com o HUD verde.
        public SR31Bowl ActiveBowl { get { return current; } }
        public string InputStatus { get { return inputStatus; } }
        public string HealingStatus { get { return healingStatus; } }

        private void Awake() { if (!scooby) scooby = transform; }
        private void OnDisable() { ClearPrompt(); }
        private void OnDestroy() { ClearPrompt(); }

        private Vector3 ScoobyFeet()
        {
            if (!scooby) return transform.position;
            CharacterController controller = scooby.GetComponent<CharacterController>();
            if (!controller) controller = scooby.GetComponentInChildren<CharacterController>(true);
            if (controller && controller.enabled) return new Vector3(
                scooby.position.x, controller.bounds.min.y, scooby.position.z);
            Collider collider = scooby.GetComponent<Collider>();
            if (collider && collider.enabled) return new Vector3(
                scooby.position.x, collider.bounds.min.y, scooby.position.z);
            return scooby.position;
        }

        private void Update()
        {
            if (!scooby) return;
            if (Time.timeScale <= 0f)
            {
                current = null;
                selectedBowl = "Pausado";
                ClearPrompt();
                return;
            }
            Vector3 feet = ScoobyFeet();
            SR31Bowl nearest = null;
            float shortest = float.PositiveInfinity;
            float distance;
            if (food && food.CanUse(scooby, feet, out distance) && distance < shortest)
            { nearest = food; shortest = distance; }
            if (water && water.CanUse(scooby, feet, out distance) && distance < shortest)
            { nearest = water; shortest = distance; }
            if (nearest != current)
            {
                ClearPrompt();
                current = nearest;
            }
            selectedBowl = current ? current.name + " (" + shortest.ToString("F2") + " m)" : "Fora do alcance";
            if (current && enablePrompt && hud && hud.isActiveAndEnabled)
            {
                // A HUD arbitra prompts com fontes existentes; não esconde nem
                // modifica os avisos de agarrar/pendurar/biscoito/baú.
                hud.ShowPrompt(this, "G", current.Action, promptPriority);
                sentPrompt = true;
            }
            else ClearPrompt();

            if (current && GPressed())
            {
                inputStatus = "G recebido em " + current.name;
                bool used = current.TryConsume(scoobyVida, customHealMethod);
                healingStatus = used ? current.LastHealingReport : "Pote em cooldown / jogo pausado";
            }
        }

        private void ClearPrompt()
        {
            if (sentPrompt && hud) hud.HidePrompt(this);
            sentPrompt = false;
        }

        private static bool GPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.G);
#else
            return false;
#endif
        }
    }
}
