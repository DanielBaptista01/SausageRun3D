using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV26
{
    /// <summary>
    /// Small cohesive HUD; gets values from existing HUD texts or game component fields.
    /// Does not modify gameplay counters. Only graphical flags are suppressed (restored on destroy).
    /// </summary>
    public sealed class SRCompactHudV26 : MonoBehaviour
    {
        public bool hideLegacyDebugText = true;
        public bool hideLegacyUGUITexts = true;
        public bool showCompactHud = true;
        public bool showDiagnostics;
        [Tooltip("Fonte opcional do projeto para textos mais nitidos. Usa LegacyRuntime.ttf se vazio.")]
        public Font readableFont;

        private Canvas canvas;
        private Text heartsText;
        private Text biscuitsText;
        private Text missionText;
        private float nextUpdate;
        private float nextUiScan;
        private readonly List<SavedField> changedFlags = new List<SavedField>();
        private readonly Dictionary<Text, bool> hiddenTexts = new Dictionary<Text, bool>();
        private readonly Dictionary<Image, bool> hiddenDebugBackgrounds = new Dictionary<Image, bool>();
        private readonly List<MonoBehaviour> sceneScripts = new List<MonoBehaviour>();

        private sealed class SavedField
        {
            public MonoBehaviour component;
            public FieldInfo field;
            public bool value;
        }

        private void Start()
        {
            if (hideLegacyDebugText) HideDebugFlags();
            if (hideLegacyUGUITexts) HideOldUiTexts();
            if (showCompactHud) BuildHud();
            UpdateValues();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime < nextUpdate) return;
            nextUpdate = Time.unscaledTime + 0.22f;
            if (hideLegacyUGUITexts && Time.unscaledTime >= nextUiScan)
            {
                HideOldUiTexts();
                nextUiScan = Time.unscaledTime + 1.0f;
            }
            UpdateValues();
        }

        private void OnDestroy()
        {
            foreach (var entry in changedFlags)
            {
                if (!entry.component) continue;
                try { entry.field.SetValue(entry.component, entry.value); } catch { }
            }
            foreach (var entry in hiddenTexts)
                if (entry.Key) entry.Key.enabled = entry.Value;
            foreach (var entry in hiddenDebugBackgrounds)
                if (entry.Key) entry.Key.enabled = entry.Value;
        }

        private void HideDebugFlags()
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "mostrarDiagnostico", "mostrarDiagnosticoNoGame", "mostrarEstadoNaTela",
                "mostrarInformacoesNaTela", "mostrarGizmos", "mostrarDebug",
                "exibirDebug", "showDebug", "showDebugUI", "showDiagnostics",
                "mostrarPainelDebug", "mostrarPainelDiagnostico"
            };
            foreach (var script in FindObjectsOfType<MonoBehaviour>(true))
            {
                if (!script || script is SRCompactHudV26) continue;
                sceneScripts.Add(script);
                var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
                foreach (var field in script.GetType().GetFields(flags))
                {
                    if (field.FieldType != typeof(bool) || !names.Contains(field.Name)) continue;
                    try
                    {
                        bool oldValue = (bool)field.GetValue(script);
                        if (!oldValue) continue;
                        changedFlags.Add(new SavedField { component = script, field = field, value = oldValue });
                        field.SetValue(script, false);
                    }
                    catch { }
                }
            }
        }

        private void HideOldUiTexts()
        {
            // Keep the source Text components alive, so original UI controllers can still update their text.
            foreach (var t in FindObjectsOfType<Text>(true))
            {
                if (!t || !t.enabled || t.GetComponentInParent<SRCompactHudV26>()) continue;
                string lower = (t.text ?? string.Empty).ToLowerInvariant();
                if (!lower.Contains("biscoitos") && !lower.Contains("corações") &&
                    !lower.Contains("coracoes") && !lower.Contains("janela:") &&
                    !lower.Contains("teste de anim") && !lower.Contains("somente visual") &&
                    !lower.Contains("aguardando entrada no bau") && !lower.Contains("aguardando entrada no baú") &&
                    !lower.Contains("[63 mouse]") && !lower.Contains("bau=nao detectado") &&
                    !lower.Contains("yaw=") && !lower.Contains("clip=")) continue;
                // O painel de telemetria e distinto do HUD de progresso/biscoitos.
                bool telemetry = lower.Contains("[63 mouse]") || lower.Contains("bau=nao detectado") ||
                                 lower.Contains("aguardando entrada no bau") || lower.Contains("yaw=");
                if (telemetry) HideDebugBackground(t);
                hiddenTexts[t] = t.enabled;
                t.enabled = false;
            }
        }

        private void HideDebugBackground(Text source)
        {
            Transform node = source.transform.parent;
            int levels = 0;
            while (node && levels < 4)
            {
                var image = node.GetComponent<Image>();
                if (image && image.enabled && node.GetComponentInChildren<Button>(true) == null)
                {
                    // Nao remover imagem se o painel tambem inclui objetivos importantes.
                    bool hasGameObjective = false;
                    foreach (var text in node.GetComponentsInChildren<Text>(true))
                    {
                        if (!text) continue;
                        string value = (text.text ?? string.Empty).ToLowerInvariant();
                        if (value.Contains("biscoitos") || value.Contains("coracoes") ||
                            value.Contains("corações")) { hasGameObjective = true; break; }
                    }
                    if (!hasGameObjective)
                    {
                        hiddenDebugBackgrounds[image] = image.enabled;
                        image.enabled = false;
                    }
                    return;
                }
                node = node.parent;
                levels++;
            }
        }

        private void BuildHud()
        {
            var root = new GameObject("HUDCompacto_V26", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 250;
            canvas.pixelPerfect = true;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // Menos elementos e contraste forte: nada cobrindo o rodape do jogo.
            // As duas areas ficam no topo, longe de prompts de interacao.
            var left = AddPanel("EnergiaScooby", root.transform,
                new Vector2(0f, 1f), new Vector2(248f, -60f), new Vector2(450f, 76f));
            heartsText = AddLabel("Coroes", left.transform, 34, TextAnchor.MiddleLeft,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(24f, 0f), new Vector2(-20f, 0f));

            var top = AddPanel("ProgressoJogo", root.transform,
                new Vector2(0.5f, 1f), new Vector2(0f, -75f), new Vector2(640f, 112f));
            biscuitsText = AddLabel("ContadorBiscoitos", top.transform, 36, TextAnchor.MiddleCenter,
                new Vector2(0f, 0.49f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -5f));
            missionText = AddLabel("ProximoObjetivo", top.transform, 24, TextAnchor.MiddleCenter,
                new Vector2(0f, 0f), new Vector2(1f, 0.52f), new Vector2(22f, 6f), new Vector2(-22f, 0f));

            heartsText.text = "SCOOBY   ENERGIA";
            biscuitsText.text = "BISCOITOS   —";
            missionText.text = "Encontre os biscoitos para liberar a bolinha";
        }

        private static Image AddPanel(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 dims)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = dims;
            var bg = go.GetComponent<Image>();
            bg.color = new Color(0.085f, 0.17f, 0.185f, 0.97f);
            bg.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0.80f, 0.87f, 0.76f, 0.95f);
            outline.effectDistance = new Vector2(2f, -2f);
            return bg;
        }

        private Text AddLabel(string name, Transform parent, int size, TextAnchor alignment,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 insetMin, Vector2 insetMax)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = insetMin;
            rect.offsetMax = insetMax;
            var label = go.GetComponent<Text>();
            label.font = readableFont ? readableFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.fontSize = size;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(1f, 0.99f, 0.92f, 1f);
            label.alignment = alignment;
            label.supportRichText = false;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.01f, 0.03f, 0.035f, 0.90f);
            shadow.effectDistance = new Vector2(1f, -1f);
            return label;
        }

        private void UpdateValues()
        {
            if (!showCompactHud || !canvas) return;
            int current, max;
            bool heartsFound = ReadHudNumerics("coracoes", "corações", out current, out max);
            if (!heartsFound)
                heartsFound = ReadComponentsNumeric(new[] {"coracoes", "coracoesAtuais", "currentHearts", "vidaAtual", "currentHealth"},
                    new[] {"coracoesMaximos", "maxHearts", "vidaMaxima", "maxHealth"}, out current, out max);
            if (heartsText) heartsText.text = heartsFound ? ("SCOOBY   VIDA  " + current + " / " + max) : "SCOOBY   ENERGIA";

            bool biscuitsFound = ReadHudNumerics("biscoitos", null, out current, out max);
            if (!biscuitsFound)
                biscuitsFound = ReadComponentsNumeric(new[] {"biscoitosColetados", "coletados", "biscoitos", "totalColetados"},
                    new[] {"biscoitosNecessarios", "totalBiscoitos", "quantidadeBiscoitos", "objetivoBiscoitos"}, out current, out max);
            if (biscuitsText) biscuitsText.text = biscuitsFound ? ("BISCOITOS   " + current + " / " + max) : "BISCOITOS   —";
            if (missionText)
                missionText.text = biscuitsFound && current >= max
                    ? "Pegue a bolinha e volte para a casinha"
                    : "Encontre cinco biscoitos para liberar a bolinha";
        }

        private bool ReadHudNumerics(string marker, string alternate, out int current, out int max)
        {
            current = max = 0;
            foreach (var text in FindObjectsOfType<Text>(true))
            {
                if (!text || text == heartsText || text == biscuitsText || text == missionText) continue;
                string value = text.text ?? "";
                if (value.IndexOf(marker, StringComparison.OrdinalIgnoreCase) < 0 &&
                    (string.IsNullOrEmpty(alternate) || value.IndexOf(alternate, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                var m = Regex.Match(value, @"(\d+)\s*/\s*(\d+)");
                if (m.Success && int.TryParse(m.Groups[1].Value, out current) &&
                    int.TryParse(m.Groups[2].Value, out max) && max > 0) return true;
            }
            return false;
        }

        private bool ReadComponentsNumeric(string[] currNames, string[] maxNames, out int current, out int max)
        {
            current = max = 0;
            foreach (var b in sceneScripts)
            {
                if (!b) continue;
                int n, m;
                if (!ReadNumber(b, currNames, out n) || !ReadNumber(b, maxNames, out m)) continue;
                if (m < 1 || m > 1000 || n < 0 || n > m) continue;
                current = n;
                max = m;
                return true;
            }
            return false;
        }

        private bool ReadNumber(MonoBehaviour c, string[] names, out int value)
        {
            value = 0;
            var type = c.GetType();
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            foreach (var name in names)
            {
                try
                {
                    var f = type.GetField(name, flags);
                    if (f != null && IsNumeric(f.FieldType))
                    {
                        value = Convert.ToInt32(f.GetValue(c));
                        return true;
                    }
                    var p = type.GetProperty(name, flags);
                    if (p != null && p.CanRead && IsNumeric(p.PropertyType))
                    {
                        value = Convert.ToInt32(p.GetValue(c, null));
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private static bool IsNumeric(Type type)
        {
            return type == typeof(int) || type == typeof(short) || type == typeof(byte);
        }
    }
}

namespace SausageRun3D.InGameV26
{
    // A ferramenta de reparo pode inserir uma verificacao no OnGUI do script
    // responsavel exclusivamente pelo painel de debug "[63 MOUSE]".
    // O script de gameplay continua ativo; somente sua interface antiga e omitida.
    public static class SRLegacyDebugOverlayGateV261
    {
        public static bool SuppressDebugOverlay = true;
    }
}
