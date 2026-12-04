using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SausageRun3D.InGameV31;
using SausageRun3D.InGameV27;

namespace SausageRun3D.InGameV32
{
    /// <summary>
    /// Somente o cartao visivel "G - Comer racao/Beber agua" fica verde enquanto
    /// a MESMA regra CanUse usada para pressionar G estiver verdadeira.
    /// Nao toca no input, em HUDs de agarrar, nem na logica de cura.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(30000)]
    public sealed class SR32BowlHUDGlow : MonoBehaviour
    {
        public SR31BowlInteraction bowls;
        public SRHUDV27 hud;
        [Range(.4f, 3f)] public float pulseSpeed = 1.25f;
        public Color readyBackground = new Color(.105f, .30f, .25f, .98f);
        public Color readyBorder = new Color(.34f, .92f, .63f, 1f);
        [NonSerialized] public bool isGreen;
        [NonSerialized] public string report = "Aguardando pote no alcance";
        private readonly Dictionary<Image, Color> originals = new Dictionary<Image, Color>();
        private Transform currentPanel;

        private void OnDisable() { Restore(); }
        private void OnDestroy() { Restore(); }

        private static Transform CommonAncestor(Transform a, Transform b, Transform limit)
        {
            for (Transform t = a; t && t != limit; t = t.parent)
                for (Transform u = b; u && u != limit; u = u.parent)
                    if (t == u) return t;
            return null;
        }

        private static bool HasVisibleCanvas(Transform from, Transform limit)
        {
            for (Transform t = from; t && t != limit; t = t.parent)
            {
                CanvasGroup group = t.GetComponent<CanvasGroup>();
                if (group && group.alpha < .02f) return false;
            }
            return true;
        }

        private static Vector3 Feet(Transform player)
        {
            if (!player) return Vector3.zero;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (!cc) cc = player.GetComponentInChildren<CharacterController>(true);
            if (cc && cc.enabled) return new Vector3(player.position.x, cc.bounds.min.y, player.position.z);
            Collider collider = player.GetComponent<Collider>();
            if (collider && collider.enabled) return new Vector3(player.position.x, collider.bounds.min.y, player.position.z);
            return player.position;
        }

        private void LateUpdate()
        {
            if (!bowls) bowls = GetComponent<SR31BowlInteraction>();
            if (!hud && bowls) hud = bowls.hud;
            if (!bowls || !hud || !hud.isActiveAndEnabled || Time.timeScale <= 0f)
            { Restore(); report = "HUD, jogador ou jogo indisponivel"; return; }

            // Estado lido DA SELECAO DO MESMO CONTROLADOR QUE PROCESSA G.
            SR31Bowl selected = bowls.ActiveBowl;
            if (!selected || !selected.isActiveAndEnabled || !bowls.scooby)
            { Restore(); report = "Nenhum pote selecionado pela interacao G"; return; }
            float distance;
            if (!selected.CanUse(bowls.scooby, Feet(bowls.scooby), out distance))
            { Restore(); report = "Pote fora de range, outro piso ou objeto obstruindo"; return; }

            Text action = null, key = null;
            foreach (Text label in hud.GetComponentsInChildren<Text>(true))
            {
                if (!label || !label.enabled || !label.gameObject.activeInHierarchy ||
                    !HasVisibleCanvas(label.transform, hud.transform)) continue;
                if (string.Equals((label.text ?? "").Trim(), selected.Action, StringComparison.OrdinalIgnoreCase))
                    action = label;
                else if (string.Equals((label.text ?? "").Trim(), "G", StringComparison.OrdinalIgnoreCase))
                    key = label;
            }
            if (!action || !key)
            { Restore(); report = "HUD atual nao exibe o G deste pote (ou outro prompt tem prioridade)"; return; }
            Transform panel = CommonAncestor(action.transform, key.transform, hud.transform);
            if (!panel || panel == hud.transform)
            { Restore(); report = "Nao foi possivel isolar o cartao de interacao"; return; }
            Image[] images = panel.GetComponentsInChildren<Image>(true);
            if (images.Length == 0 || images.Length > 12)
            { Restore(); report = "Painel contem imagens demais para colorir com seguranca"; return; }
            if (currentPanel != panel) { Restore(); currentPanel = panel; }
            float pulse = .82f + .18f * Mathf.Sin(Time.unscaledTime * pulseSpeed * 6.2831853f);
            foreach (Image image in images)
            {
                if (!image || !image.enabled || !image.gameObject.activeInHierarchy) continue;
                if (!originals.ContainsKey(image)) originals.Add(image, image.color);
                Color saved = originals[image];
                if (saved.a < .01f) continue;
                // Fundos escuros permanecem escuros/verde-floresta, moldura e
                // capsula da tecla mudam para verde-menta de maneira suave.
                float brightness = Mathf.Max(saved.r, Mathf.Max(saved.g, saved.b));
                Color desired = brightness > .45f ? readyBorder : readyBackground;
                desired.a = saved.a;
                image.color = Color.Lerp(saved, desired, pulse);
            }
            isGreen = true;
            report = selected.Action + " | G elegivel | distancia horizontal " + distance.ToString("F2") + " m";
        }

        private void Restore()
        {
            foreach (KeyValuePair<Image, Color> pair in originals)
                if (pair.Key) pair.Key.color = pair.Value;
            originals.Clear();
            currentPanel = null;
            isGreen = false;
        }
    }
}
