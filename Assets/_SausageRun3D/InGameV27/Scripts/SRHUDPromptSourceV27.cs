using UnityEngine;
using SausageRun3D.GrabSideV275;
using SausageRun3D.GrabElevationV277;
using SausageRun3D.GameFixV29;

namespace SausageRun3D.InGameV27
{
    /// <summary>
    /// Conecta visualmente uma interação existente à HUD, SEM executar a interação.
    /// Não cria tecla nem altera a lógica do objeto (esta continua no script original).
    /// </summary>
    public sealed class SRHUDPromptSourceV27 : MonoBehaviour
    {
        public Transform scooby;
        public Transform interactionCenter;
        public string actionLabel = "Interagir";
        public string keyLabel = "G";
        [Range(0.3f, 5f)] public float range = 1.45f;
        public int priority = 10;
        public bool requireSameFloor = true;
        [Tooltip("Bloqueia o aviso de agarrar enquanto Scooby esta em cima de um movel arrastavel.")]
        public bool blockGrabWhenStandingOnMovable = true;
        [Tooltip("A V27.7 compara o Y dos pes ao topo deste movel especifico.")]
        public SRDraggableSurfaceV275 grabTarget;
        [Header("V29.2 - Disponibilidade real do agarrar")]
        [Tooltip("Componente ORIGINAL que decide se o movel pode ser agarrado. Opcional; diagnosticar antes de marcar estrito.")]
        public MonoBehaviour grabLogic;
        [Tooltip("Bool verdadeiro exatamente quando agarrar estiver permitido. Em branco: tenta nomes usuais.")]
        public string grabEligibilityMember = "";
        [Tooltip("Campo numerico com alcance REAL do handler, se existir.")]
        public string grabRangeMember = "";
        [Tooltip("Se ativado, nao mostra G sem um bool de disponibilidade confirmado pelo handler.")]
        public bool requireExactGrabEligibility = false;

        [Header("V29.4 - Aproximacao real de agarrar")]
        [Tooltip("Compatibilidade V29.4: agora o contato controla APENAS a cor verde. O aviso normal depende do range/altura do gameplay.")]
        public bool requireActualSurfaceContact = true;
        [Range(0.005f, 0.075f)] public float allowedContactGap = 0.045f;

        private bool IsGrabPrompt()
        {
            string action = (actionLabel ?? "").ToLowerInvariant();
            return action.Contains("agarrar") || action.Contains("arrastar") || action.Contains("puxar movel") || action.Contains("puxar móvel");
        }

        private void Update()
        {
            var hud = SRHUDV27.Instance;
            if (!hud) return;
            if (!scooby)
            {
                var p = GameObject.Find("Scooby");
                if (p) scooby = p.transform;
            }
            if (!scooby) { hud.HidePrompt(this); return; }
            if (IsGrabPrompt())
            {
                // Nunca usa distancia projetada em XZ para moveis agarraveis.
                // O Y do Scooby e comparado ao Y do TOPO do alvo.
                if (!grabTarget)
                    grabTarget = GetComponentInParent<SRDraggableSurfaceV275>();
                if (!grabTarget)
                    grabTarget = SRGrabElevationV277.FindNearestTo(
                        interactionCenter ? interactionCenter : transform, 1.2f);

                // Regra de seguranca obrigatoria para qualquer prompt Agarrar:
                // nao pode ser desabilitada por configs antigas do Inspector.
                // !CanOfferGrab cobre Y >= topo e distancia em 3D.
                // Respeita range fisico 3D e, quando expostos, o flag/range do comando real.
                // V29.5: separar VISIBILIDADE do cartão e DESTAQUE VERDE.
                // O prompt normal pode aparecer no alcance do comando real,
                // mesmo sem contato. A verificação de colisão é EXCLUSIVA do
                // SRGrabPromptReadyFxV293, que colore o cartão de verde.
                // Na V29.4 a exigência de contato aqui ocultava completamente G.
                if (grabTarget && SRPromptRangeV292.CanOffer(scooby, grabTarget, range,
                    grabLogic, grabEligibilityMember, grabRangeMember, requireExactGrabEligibility))
                    hud.ShowPrompt(this, keyLabel, actionLabel, priority);
                else
                    hud.HidePrompt(this);
                return;
            }

            Vector3 a = scooby.position;
            Vector3 b = interactionCenter ? interactionCenter.position : transform.position;
            bool floorOK = !requireSameFloor || Mathf.Abs(a.y - b.y) < 1.6f;
            a.y = b.y = 0f;
            if (floorOK && Vector3.Distance(a, b) <= range)
                hud.ShowPrompt(this, keyLabel, actionLabel, priority);
            else
                hud.HidePrompt(this);
        }

        private void OnDisable()
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.HidePrompt(this);
        }
    }
}
