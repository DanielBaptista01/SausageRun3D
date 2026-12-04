using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SausageRun3D.InGameV27;
using SausageRun3D.GrabElevationV277;
using SausageRun3D.GrabSideV275;

namespace SausageRun3D.GameFixV29
{
    /// <summary>
    /// Efeito SOMENTE visual para o prompt G de agarrar, sem tocar em input,
    /// raycast, Rigidbody, superficies ou codigo de interacao.
    /// A cor de pronto exige um aviso real da V27 + o mesmo teste usado por ele.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(27000)]
    public sealed class SRGrabPromptReadyFxV293 : MonoBehaviour
    {
        public SRHUDV27 hud;
        public Transform scooby;
        [Tooltip("Caso o aviso G venha de um OnGUI antigo, so realca se nao existir fonte V27 correspondente e um movel elegivel passar na mesma checagem 3D da V29.2.")]
        public bool allowLegacyPromptFallback = true;
        [Tooltip("No V29.4, verde EXIGE toque real do colisor do Scooby no movel (nao basta estar dentro de 1.25m).")]
        [Range(0.005f, 0.075f)] public float physicalContactGap = 0.045f;
        [Range(0.3f, 2f)] public float legacyPromptRange = 1.25f;
        [Header("V29.6 - Destaque verde no alcance de agarrar")]
        [Tooltip("Distancia maxima dos pes ate a SUPERFICIE do alvo quando o handler nao expoe uma flag de agarrar. Valor conservador, ajustavel apos diagnostico no Play.")]
        [Range(0.08f, 1.5f)] public float readySurfaceDistance = 0.55f;
        [Tooltip("Quando houver bool confirmado no handler ORIGINAL e verdadeiro, usa esse estado + CanOffer. Nunca ignora a restricao de altura/topo.")]
        public bool trustConfirmedGameplayEligibility = true;
        [Tooltip("Se nao houver collider apropriado para medir distancia, usa somente o CanOffer da fonte. Deixe DESLIGADO para nao inventar um range.")]
        public bool allowUnmeasuredRangeFallback = false;
        [NonSerialized] public float lastSurfaceDistance = float.PositiveInfinity;
        [NonSerialized] public string lastTargetName = "Sem alvo";
        [Range(0.5f, 4f)] public float pulseFrequency = 1.8f;
        [Range(0f, 0.04f)] public float pulseScale = .013f;
        public Color readyColor = new Color(.46f, .94f, .68f, 1f);
        [NonSerialized] public bool readyNow;
        [NonSerialized] public string readinessSource = "Nao verificado";

        private readonly List<SRHUDPromptSourceV27> grabSources = new List<SRHUDPromptSourceV27>();
        private CanvasGroup promptGroup;
        private Text promptLabel;
        private Text promptKey;
        private Image promptBorder;
        private Image promptBackground;
        private Image keyBadge;
        private RectTransform cardRect;
        private Color originalBorder;
        private Color originalBackground;
        private Color originalBadge;
        private Color originalText;
        private Vector3 originalScale = Vector3.one;
        private float nextLookup;
        private bool hasOriginal;

        private static bool IsGrab(string value)
        {
            string s = (value ?? "").ToLowerInvariant();
            return s.Contains("agarrar") || s.Contains("arrastar") || s.Contains("puxar movel") ||
                   s.Contains("puxar móvel");
        }

        private void OnEnable()
        {
            nextLookup = 0f;
            readyNow = false;
            hasOriginal = false;
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextLookup)
            {
                Locate();
                nextLookup = Time.unscaledTime + 1.0f;
            }
            bool eligible = IsReady();
            readyNow = eligible;
            if (!hasOriginal) return;
            if (!eligible || Time.timeScale <= 0f)
            {
                ResetVisual();
                return;
            }

            // Pulso discreto em verde-menta apenas enquanto a acao esta valida.
            float wave = .5f + .5f * Mathf.Sin(Time.unscaledTime * pulseFrequency * Mathf.PI * 2f);
            if (promptBorder) promptBorder.color = Color.Lerp(originalBorder, readyColor, .48f + wave * .50f);
            if (keyBadge) keyBadge.color = Color.Lerp(originalBadge, readyColor, .42f + wave * .55f);
            if (promptBackground) promptBackground.color = Color.Lerp(originalBackground,
                new Color(.12f, .27f, .22f, originalBackground.a), .25f + wave * .25f);
            if (promptLabel) promptLabel.color = Color.Lerp(originalText, Color.white, wave * .25f);
            if (cardRect) cardRect.localScale = originalScale * (1f + wave * pulseScale);
        }

        // A versao anterior exigia ClosestPoint entre dois colliders a 0.045 m.
        // Em CharacterControllers isso pode permanecer falso mesmo com G executavel.
        // Aqui verde depende de uma fonte G ATIVA e da mesma altura/range de CanOffer.
        // Uma flag verdadeira do handler original e a melhor evidencia; sem ela,
        // a folga e medida do pe ate a superficie (nao a distancia dos pivôs).
        private bool TargetIsReady(SRDraggableSurfaceV275 target, float hudRange,
            MonoBehaviour handler, string eligibilityMember, string rangeMember, bool requireExact,
            out string explanation)
        {
            explanation = "Alvo ausente";
            if (!target || !scooby) return false;
            if (!SRPromptRangeV292.CanOffer(scooby, target, hudRange, handler,
                eligibilityMember, rangeMember, requireExact))
            {
                explanation = "Fora do alcance 3D, acima do topo, pendurado ou flag negou o agarrar: " + target.name;
                return false;
            }
            // CanOffer ja checa SRGrabElevationV277.IsAboveFurnitureTop, inclusive
            // quando Scooby esta em CIMA de OUTRO objeto e o movel fica abaixo.
            bool flag;
            if (trustConfirmedGameplayEligibility &&
                SRPromptRangeV292.HasEligibility(handler, eligibilityMember, out flag) && flag)
            {
                lastSurfaceDistance = SRGrabElevationV277.RealDistanceToFurniture(scooby, target);
                lastTargetName = target.name;
                explanation = "Range 3D + disponibilidade REAL do handler: " + target.name;
                return true;
            }
            float d = SRGrabElevationV277.RealDistanceToFurniture(scooby, target);
            lastSurfaceDistance = d;
            lastTargetName = target.name;
            float limit = Mathf.Min(Mathf.Clamp(readySurfaceDistance, .08f, 1.5f),
                SRPromptRangeV292.EffectiveGrabRange(handler, rangeMember, hudRange));
            if (!float.IsNaN(d) && !float.IsInfinity(d) && d <= limit)
            {
                explanation = "Perto da superficie de " + target.name + " (" + d.ToString("F3") +
                              " m <= " + limit.ToString("F3") + " m)";
                return true;
            }
            if (float.IsInfinity(d) && allowUnmeasuredRangeFallback)
            {
                explanation = "Fallback sem collider: range de CanOffer valido para " + target.name;
                return true;
            }
            explanation = "Distancia da superficie = " +
                (float.IsInfinity(d) ? "indisponivel" : d.ToString("F3") + " m") +
                "; limite verde " + limit.ToString("F3") + " m; alvo " + target.name;
            return false;
        }

        private bool IsReady()
        {
            lastSurfaceDistance = float.PositiveInfinity;
            lastTargetName = "Sem alvo";
            if (!hud || !hud.isActiveAndEnabled || !scooby || !promptGroup ||
                !promptLabel || !promptKey || promptGroup.alpha < .02f ||
                !IsGrab(promptLabel.text) ||
                !string.Equals(promptKey.text.Trim(), "G", StringComparison.OrdinalIgnoreCase))
            {
                readinessSource = "HUD sem cartao G de agarrar visivel (ou referencias ausentes)";
                return false;
            }

            bool hasMatchingV27Source = false;
            string negativeReason = "";
            foreach (SRHUDPromptSourceV27 source in grabSources)
            {
                if (!source || !source.isActiveAndEnabled || !source.gameObject.activeInHierarchy ||
                    !IsGrab(source.actionLabel) || !string.Equals(source.actionLabel.Trim(),
                    promptLabel.text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                hasMatchingV27Source = true;
                SRDraggableSurfaceV275 target = source.grabTarget;
                if (!target) target = source.GetComponentInParent<SRDraggableSurfaceV275>();
                if (!target) target = SRGrabElevationV277.FindNearestTo(
                    source.interactionCenter ? source.interactionCenter : source.transform, 1.2f);
                string message;
                if (TargetIsReady(target, source.range, source.grabLogic,
                    source.grabEligibilityMember, source.grabRangeMember,
                    source.requireExactGrabEligibility, out message))
                {
                    readinessSource = "V29.6: " + message;
                    return true;
                }
                negativeReason = message;
            }
            // Evita acender o prompt errado: se a origem V27 corresponde ao
            // texto visto e negou o alvo, nao usa outro movel por proximidade.
            if (hasMatchingV27Source)
            {
                readinessSource = "Fonte V27: " + negativeReason;
                return false;
            }

            if (!allowLegacyPromptFallback)
            {
                readinessSource = "Prompt OnGUI sem fonte V27; fallback desligado";
                return false;
            }
            float nearest = float.PositiveInfinity;
            SRDraggableSurfaceV275 candidate = null;
            foreach (SRDraggableSurfaceV275 target in FindObjectsByType<SRDraggableSurfaceV275>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!target || target.gameObject.scene != gameObject.scene) continue;
                if (!SRPromptRangeV292.CanOffer(scooby, target, legacyPromptRange)) continue;
                float d = SRGrabElevationV277.RealDistanceToFurniture(scooby, target);
                if (d < nearest) { nearest = d; candidate = target; }
            }
            if (candidate)
            {
                string message;
                bool result = TargetIsReady(candidate, legacyPromptRange, null, "", "", false, out message);
                readinessSource = "G legado: " + message;
                return result;
            }
            readinessSource = "G legado: nenhum movel valido na distancia/altura permitida";
            return false;
        }

        private void Locate()
        {
            if (!hud)
            {
                foreach (var item in FindObjectsByType<SRHUDV27>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                    if (item && item.gameObject.scene == gameObject.scene)
                    { hud = item; break; }
            }
            if (!scooby)
            {
                var go = GameObject.Find("Scooby");
                if (go) scooby = go.transform;
            }
            grabSources.Clear();
            foreach (var item in FindObjectsByType<SRHUDPromptSourceV27>(FindObjectsInactive.Exclude,
                         FindObjectsSortMode.None))
                if (item && item.gameObject.scene == gameObject.scene && IsGrab(item.actionLabel))
                    grabSources.Add(item);
            if (!hud || hasOriginal) return;
            foreach (var rect in hud.GetComponentsInChildren<RectTransform>(true))
            {
                if (!rect || rect.name != "AvisoInteracao") continue;
                cardRect = rect;
                promptBorder = rect.GetComponent<Image>();
                foreach (var image in rect.GetComponentsInChildren<Image>(true))
                {
                    if (image.name == "Tecla") keyBadge = image;
                    else if (image.name == "Interior" && image.transform.parent == rect.transform)
                        promptBackground = image;
                }
                foreach (var t in rect.GetComponentsInChildren<Text>(true))
                {
                    if (t.name == "NomeInteracao") promptLabel = t;
                    if (t.name == "LegendaTecla") promptKey = t;
                }
                promptGroup = rect.GetComponentInChildren<CanvasGroup>(true);
                if (promptBorder && promptBackground && keyBadge && promptLabel && promptKey && promptGroup)
                {
                    originalBorder = promptBorder.color;
                    originalBackground = promptBackground.color;
                    originalBadge = keyBadge.color;
                    originalText = promptLabel.color;
                    originalScale = rect.localScale;
                    hasOriginal = true;
                }
                break;
            }
        }

        private void ResetVisual()
        {
            if (!hasOriginal) return;
            if (promptBorder) promptBorder.color = originalBorder;
            if (promptBackground) promptBackground.color = originalBackground;
            if (keyBadge) keyBadge.color = originalBadge;
            if (promptLabel) promptLabel.color = originalText;
            if (cardRect) cardRect.localScale = originalScale;
        }

        private void OnDisable() { readyNow = false; ResetVisual(); }
        private void OnDestroy() { ResetVisual(); }
    }
}
