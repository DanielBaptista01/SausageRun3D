using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV35
{
    /// <summary>
    /// Overlay responsivo para o menu de opções original.
    /// Preserva os callbacks existentes, mas esconde os visuais duplicados do menu-base.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SRResponsiveOptionsV35 : MonoBehaviour
    {
        [Header("Visual")]
        public bool enableResponsiveOverlay = true;
        [Range(.70f, .99f)] public float maxViewportHeight = .92f;
        [Range(.55f, .96f)] public float maxViewportWidth = .83f;
        public int maxPanelWidth = 765;
        public int maxPanelHeight = 790;

        [Header("Diagnostics (read only in Play)")]
        public bool menuFound;
        public bool menuVisible;
        public string currentStatus = "Aguardando menu de opcoes...";
        public int originalSliderCount;
        public int originalButtonCount;

        private Text originalTitle;
        private Canvas originalCanvas;
        private Transform originalMenuRoot;
        private Slider[] originalSliders;
        private Button continueButton, restartButton, exitButton, fullscreenButton;
        private Toggle originalFullscreenToggle;
        private Text originalSourceCount;
        private GameObject overlay;
        private RectTransform panel;
        private Canvas uiCanvas;
        private Text uiFooter;
        private Slider[] sliders = new Slider[3];
        private Text[] values = new Text[3];
        private RectTransform[] labelRects = new RectTransform[3];
        private RectTransform[] valueRects = new RectTransform[3];
        private RectTransform[] sliderRects = new RectTransform[3];
        private RectTransform fullscreenRow;
        private Text fullscreenState;
        private Toggle fullscreenToggle;
        private Button fullscreenFallbackButton;
        private Button[] actionButtons = new Button[3];
        private RectTransform[] actionRects = new RectTransform[3];
        private RectTransform titleRect, subtitleRect, footerRect;
        private Font font;
        private float searchAt;
        private int lastWidth = -1, lastHeight = -1;
        private bool assigningUi;
        private bool inputBindingMade;
        private bool originalVisualsHidden;
        private Sprite roundSprite;
        private Texture2D roundTexture;
        private struct GraphicState { public Color color; public bool raycastTarget; }
        private readonly Dictionary<Graphic, GraphicState> originalGraphicStates = new Dictionary<Graphic, GraphicState>();

        private readonly Color ink = new Color(.14f, .245f, .25f, 1f);
        private readonly Color panelColor = new Color(.12f, .31f, .33f, 1f);
        private readonly Color gold = new Color(.96f, .72f, .39f, 1f);
        private readonly Color cream = new Color(1f, .94f, .82f, 1f);
        private readonly Color mint = new Color(.47f, .76f, .64f, 1f);
        private readonly Color softGold = new Color(.98f, .85f, .59f, 1f);
        private readonly Color trackGreen = new Color(.37f, .53f, .46f, 1f);

        private void OnEnable() { searchAt = 0f; }

        private void OnDisable() { SetOriginalVisualsHidden(false); }

        private void Update()
        {
            if (!enableResponsiveOverlay)
            {
                if (overlay) overlay.SetActive(false);
                SetOriginalVisualsHidden(false);
                return;
            }

            if (!originalTitle || !originalCanvas || originalSliders == null || !inputBindingMade)
            {
                if (Time.unscaledTime >= searchAt)
                {
                    searchAt = Time.unscaledTime + .8f;
                    TryBindOriginal();
                }
                return;
            }

            menuVisible = IsOriginalVisible();
            if (overlay && overlay.activeSelf != menuVisible) overlay.SetActive(menuVisible);
            SetOriginalVisualsHidden(menuVisible);
            if (!menuVisible) return;

            if (overlay && (lastWidth != Screen.width || lastHeight != Screen.height))
                ApplyResponsiveLayout();

            SynchronizeFromOriginal();
        }

        private static bool ContainsAny(string text, params string[] needles)
        {
            string normalized = Normalize(text);
            foreach (string needle in needles) if (normalized.Contains(Normalize(needle))) return true;
            return false;
        }

        private static string Normalize(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            string d = text.Normalize(NormalizationForm.FormD);
            var b = new StringBuilder();
            foreach (char ch in d)
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    b.Append(char.ToUpperInvariant(ch));
            return b.ToString().Normalize(NormalizationForm.FormC);
        }

        private static bool IsOptionsTitle(string text)
        {
            string value = Normalize(text).Trim();
            return value == "OPCOES" || value == "OPCOES DE JOGO";
        }

        private bool IsOurChild(Transform candidate)
        {
            return overlay && candidate && candidate.IsChildOf(overlay.transform);
        }

        private static bool VisibleInHierarchy(Component obj)
        {
            if (!obj || !obj.gameObject.activeInHierarchy) return false;
            for (Transform t = obj.transform; t; t = t.parent)
            {
                Canvas canvas = t.GetComponent<Canvas>();
                if (canvas && !canvas.enabled) return false;
                CanvasGroup group = t.GetComponent<CanvasGroup>();
                if (group && group.alpha <= .08f) return false;
            }
            return true;
        }

        private bool IsOriginalVisible()
        {
            if (!originalTitle || !originalTitle.isActiveAndEnabled || !VisibleInHierarchy(originalTitle)) return false;
            if (!originalCanvas || !originalCanvas.isActiveAndEnabled) return false;
            return true;
        }

        private static string ButtonCaption(Button b)
        {
            if (!b) return "";
            var sb = new StringBuilder();
            foreach (Text t in b.GetComponentsInChildren<Text>(true))
                if (t) sb.Append(t.text).Append(" ");
            return sb.ToString();
        }

        private static Button FindButton(List<Button> buttons, string required)
        {
            foreach (Button b in buttons)
                if (b && ContainsAny(ButtonCaption(b), required)) return b;
            return null;
        }

        private static IEnumerable<Transform> AncestorsInclusive(Transform child)
        {
            for (Transform t = child; t; t = t.parent) yield return t;
        }

        private static bool IsAncestorOfAll(Transform ancestor, params Component[] targets)
        {
            if (!ancestor) return false;
            foreach (Component c in targets)
            {
                if (!c || !c.transform.IsChildOf(ancestor)) return false;
            }
            return true;
        }

        private Transform FindMenuRoot(Transform canvasRoot)
        {
            if (!originalTitle || !continueButton || !restartButton || !exitButton) return canvasRoot;
            foreach (Transform candidate in AncestorsInclusive(originalTitle.transform))
            {
                if (candidate == null) continue;
                if (!candidate.IsChildOf(canvasRoot) && candidate != canvasRoot) continue;
                if (IsAncestorOfAll(candidate, originalTitle, continueButton, restartButton, exitButton,
                    originalSliders[0], originalSliders[1], originalSliders[2]))
                    return candidate;
            }
            return canvasRoot;
        }

        private void CacheOriginalGraphics()
        {
            originalGraphicStates.Clear();
            if (!originalMenuRoot) return;
            foreach (Graphic g in originalMenuRoot.GetComponentsInChildren<Graphic>(true))
            {
                if (!g || IsOurChild(g.transform)) continue;
                if (!originalGraphicStates.ContainsKey(g))
                    originalGraphicStates.Add(g, new GraphicState { color = g.color, raycastTarget = g.raycastTarget });
            }
        }

        private void SetOriginalVisualsHidden(bool hidden)
        {
            if (hidden == originalVisualsHidden) return;
            originalVisualsHidden = hidden;
            if (originalGraphicStates.Count == 0) return;
            foreach (var kv in originalGraphicStates)
            {
                Graphic g = kv.Key;
                if (!g) continue;
                GraphicState baseState = kv.Value;
                Color baseColor = baseState.color;
                g.color = hidden ? new Color(baseColor.r, baseColor.g, baseColor.b, 0f) : baseColor;
                g.raycastTarget = hidden ? false : baseState.raycastTarget;
            }
        }

        private void TryBindOriginal()
        {
            foreach (Text title in Resources.FindObjectsOfTypeAll<Text>())
            {
                if (!title || !title.gameObject.scene.IsValid() || IsOurChild(title.transform) ||
                    !IsOptionsTitle(title.text) || !title.isActiveAndEnabled || !VisibleInHierarchy(title))
                    continue;

                Canvas sourceCanvas = title.GetComponentInParent<Canvas>();
                if (!sourceCanvas || !sourceCanvas.gameObject.scene.IsValid() || IsOurChild(sourceCanvas.transform)) continue;

                var candidateSliders = new List<Slider>();
                foreach (Slider slider in sourceCanvas.GetComponentsInChildren<Slider>(true))
                    if (slider && !IsOurChild(slider.transform)) candidateSliders.Add(slider);
                if (candidateSliders.Count < 3) continue;

                var candidateButtons = new List<Button>();
                foreach (Button b in sourceCanvas.GetComponentsInChildren<Button>(true))
                    if (b && !IsOurChild(b.transform)) candidateButtons.Add(b);

                Button keep = FindButton(candidateButtons, "CONTINUAR");
                Button restart = FindButton(candidateButtons, "REINICIAR");
                Button quit = FindButton(candidateButtons, "SAIR");
                if (!keep || !restart || !quit) continue;

                candidateSliders.Sort((a, b) => b.transform.position.y.CompareTo(a.transform.position.y));
                originalTitle = title;
                originalCanvas = sourceCanvas;
                originalSliders = candidateSliders.GetRange(0, 3).ToArray();
                continueButton = keep;
                restartButton = restart;
                exitButton = quit;
                originalFullscreenToggle = null;
                fullscreenButton = null;

                foreach (Toggle t in sourceCanvas.GetComponentsInChildren<Toggle>(true))
                    if (t && !IsOurChild(t.transform)) { originalFullscreenToggle = t; break; }
                if (!originalFullscreenToggle)
                    fullscreenButton = FindButton(candidateButtons, "TELA CHEIA");

                originalSourceCount = null;
                foreach (Text t in sourceCanvas.GetComponentsInChildren<Text>(true))
                    if (t && ContainsAny(t.text, "FONTES DETECTADAS")) { originalSourceCount = t; break; }

                originalSliderCount = candidateSliders.Count;
                originalButtonCount = candidateButtons.Count;
                font = title.font ? title.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                originalMenuRoot = FindMenuRoot(sourceCanvas.transform);
                CacheOriginalGraphics();
                BuildOverlay();
                inputBindingMade = true;
                menuVisible = IsOriginalVisible();
                if (overlay) overlay.SetActive(menuVisible);
                SetOriginalVisualsHidden(menuVisible);
                menuFound = true;
                currentStatus = "Layout V35 vinculado aos controles originais, sem duplicar o menu base.";
                return;
            }
            currentStatus = "Aguardando painel uGUI original com titulo OPÇÕES, 3 sliders e Continuar/Reiniciar/Sair.";
        }

        private GameObject Create(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static RectTransform Anchored(RectTransform rect, float x, float y, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private Sprite RoundSprite()
        {
            if (roundSprite) return roundSprite;
            const int size = 64;
            roundTexture = new Texture2D(size, size, TextureFormat.ARGB32, false);
            roundTexture.name = "SR V35 Rounded UI Runtime";
            roundTexture.filterMode = FilterMode.Bilinear;
            roundTexture.wrapMode = TextureWrapMode.Clamp;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cornerX = Mathf.Max(0, Mathf.Abs(x - 31.5f) - 19f);
                    float cornerY = Mathf.Max(0, Mathf.Abs(y - 31.5f) - 19f);
                    float coverage = Mathf.Clamp01(12.5f - Mathf.Sqrt(cornerX * cornerX + cornerY * cornerY));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, coverage);
                }
            roundTexture.SetPixels(pixels);
            roundTexture.Apply();
            roundSprite = Sprite.Create(roundTexture, new Rect(0, 0, size, size), new Vector2(.5f, .5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(22, 22, 22, 22));
            return roundSprite;
        }

        private Image AddImage(GameObject go, Color color, bool intercept = false)
        {
            var image = go.AddComponent<Image>();
            image.sprite = RoundSprite();
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = intercept;
            return image;
        }

        private Text AddText(string name, Transform parent, string text, int size, Color color,
            TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            GameObject go = Create(name, parent);
            var label = go.AddComponent<Text>();
            label.font = font;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = FontStyle.Normal;
            label.alignment = alignment;
            label.color = color;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            var shade = go.AddComponent<Shadow>();
            shade.effectColor = new Color(0f, 0f, 0f, .20f);
            shade.effectDistance = new Vector2(1, -1);
            return label;
        }

        private void BuildOverlay()
        {
            if (overlay) Destroy(overlay);
            overlay = Create("SR_V35_OptionsResponsiveOverlay_RUNTIME", transform);
            uiCanvas = overlay.AddComponent<Canvas>();
            uiCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            uiCanvas.overrideSorting = true;
            uiCanvas.sortingOrder = 32000;
            var scaler = overlay.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            overlay.AddComponent<GraphicRaycaster>();
            RectTransform canvasRect = overlay.GetComponent<RectTransform>();
            canvasRect.anchorMin = Vector2.zero;
            canvasRect.anchorMax = Vector2.one;
            canvasRect.offsetMin = canvasRect.offsetMax = Vector2.zero;

            GameObject dim = Create("ScreenDim", overlay.transform);
            RectTransform dimRect = dim.GetComponent<RectTransform>();
            dimRect.anchorMin = Vector2.zero;
            dimRect.anchorMax = Vector2.one;
            dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;
            Image shade = dim.AddComponent<Image>();
            shade.color = new Color(.04f, .08f, .08f, .76f);
            shade.raycastTarget = true;

            GameObject borderGo = Create("WarmBorder", overlay.transform);
            RectTransform frame = borderGo.GetComponent<RectTransform>();
            Anchored(frame, 0, 0, 760, 785);
            AddImage(borderGo, gold, true);

            GameObject contentGo = Create("RoundedDarkPanel", borderGo.transform);
            panel = contentGo.GetComponent<RectTransform>();
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = new Vector2(3, 3);
            panel.offsetMax = new Vector2(-3, -3);
            AddImage(contentGo, panelColor, true);

            titleRect = AddText("Title", panel, "OPÇÕES", 45, cream).rectTransform;
            titleRect.GetComponent<Text>().fontStyle = FontStyle.Bold;
            subtitleRect = AddText("Subtitle", panel, "Deixe a aventura do Scooby do seu jeitinho", 20, softGold).rectTransform;

            var sep = Create("Divider", panel);
            Image sepGraphic = sep.AddComponent<Image>();
            sepGraphic.color = mint;
            sepGraphic.raycastTarget = false;
            Anchored(sep.GetComponent<RectTransform>(), 0, 0, 480, 2);

            string[] labels = { "Volume geral", "Música", "Efeitos" };
            for (int i = 0; i < 3; i++)
            {
                labelRects[i] = AddText("Label_" + i, panel, labels[i], 23, cream, TextAnchor.MiddleLeft).rectTransform;
                values[i] = AddText("Percentage_" + i, panel, "100%", 22, softGold, TextAnchor.MiddleRight);
                valueRects[i] = values[i].rectTransform;
                sliders[i] = NewSlider(i);
                sliderRects[i] = sliders[i].GetComponent<RectTransform>();
                int index = i;
                sliders[i].onValueChanged.AddListener(value =>
                {
                    if (!assigningUi && originalSliders != null && originalSliders.Length > index && originalSliders[index])
                        originalSliders[index].value = value;
                });
            }

            fullscreenRow = Create("Fullscreen_Row", panel).GetComponent<RectTransform>();
            AddImage(fullscreenRow.gameObject, new Color(.27f, .42f, .41f, .92f));
            var fullscreenLabel = AddText("Fullscreen_Label", fullscreenRow, "Tela cheia", 23, cream, TextAnchor.MiddleLeft);
            Anchored(fullscreenLabel.rectTransform, -158, 0, 280, 42);
            fullscreenState = AddText("Fullscreen_State", fullscreenRow, "ON", 21, softGold, TextAnchor.MiddleRight);
            Anchored(fullscreenState.rectTransform, 185, 0, 64, 40);

            if (originalFullscreenToggle)
            {
                var toggleGo = Create("Fullscreen_Toggle", fullscreenRow);
                var bgGo = Create("Toggle_Background", toggleGo.transform);
                var checkGo = Create("Toggle_Checkmark", bgGo.transform);
                RectTransform outer = toggleGo.GetComponent<RectTransform>();
                Anchored(outer, 117, 0, 52, 32);
                Anchored(bgGo.GetComponent<RectTransform>(), 0, 0, 45, 26);
                Anchored(checkGo.GetComponent<RectTransform>(), 0, 0, 26, 16);
                var bg = AddImage(bgGo, new Color(.40f, .56f, .47f, 1f), true);
                var check = AddImage(checkGo, gold, false);
                fullscreenToggle = toggleGo.AddComponent<Toggle>();
                fullscreenToggle.targetGraphic = bg;
                fullscreenToggle.graphic = check;
                fullscreenToggle.isOn = originalFullscreenToggle.isOn;
                fullscreenToggle.onValueChanged.AddListener(state =>
                {
                    if (!assigningUi && originalFullscreenToggle) originalFullscreenToggle.isOn = state;
                });
            }
            else
            {
                fullscreenFallbackButton = NewButton(fullscreenRow, "Fullscreen_Click", "", mint);
                Anchored(fullscreenFallbackButton.GetComponent<RectTransform>(), 115, 0, 60, 34);
                fullscreenFallbackButton.onClick.AddListener(() =>
                {
                    if (fullscreenButton && fullscreenButton.isActiveAndEnabled)
                        fullscreenButton.onClick.Invoke();
                    else
                        Screen.fullScreen = !Screen.fullScreen;
                });
            }

            uiFooter = AddText("Footer", panel, "Tudo pronto? Ajuste e continue a diversão!", 15, new Color(.86f, .91f, .86f, 1f));
            footerRect = uiFooter.rectTransform;

            Button[] originals = { continueButton, restartButton, exitButton };
            string[] btnLabels = { "CONTINUAR", "REINICIAR FASE", "SAIR DO JOGO" };
            Color[] colors = { mint, softGold, new Color(.80f, .51f, .45f, 1f) };
            for (int i = 0; i < 3; i++)
            {
                actionButtons[i] = NewButton(panel, "Button_" + i, btnLabels[i], colors[i]);
                actionRects[i] = actionButtons[i].GetComponent<RectTransform>();
                int idx = i;
                actionButtons[i].onClick.AddListener(() =>
                {
                    if (originals[idx] && originals[idx].isActiveAndEnabled && originals[idx].interactable)
                        originals[idx].onClick.Invoke();
                });
            }

            ApplyResponsiveLayout();
        }

        private Slider NewSlider(int index)
        {
            var sliderGo = Create("Slider_" + index, panel);
            var sliderHit = sliderGo.AddComponent<Image>();
            sliderHit.color = new Color(1f, 1f, 1f, 0f);
            sliderHit.raycastTarget = true;

            var track = Create("Track", sliderGo.transform);
            var fill = Create("Fill", sliderGo.transform);
            var handle = Create("Thumb", sliderGo.transform);
            RectTransform trackRect = track.GetComponent<RectTransform>();
            trackRect.anchorMin = new Vector2(0, .5f);
            trackRect.anchorMax = new Vector2(1, .5f);
            trackRect.offsetMin = new Vector2(0, -3.5f);
            trackRect.offsetMax = new Vector2(0, 3.5f);
            AddImage(track, trackGreen);

            RectTransform fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0, .5f);
            fillRect.anchorMax = new Vector2(1, .5f);
            fillRect.offsetMin = new Vector2(0, -3.5f);
            fillRect.offsetMax = new Vector2(0, 3.5f);
            AddImage(fill, mint);

            RectTransform handleRect = handle.GetComponent<RectTransform>();
            Anchored(handleRect, 0, 0, 18, 34);
            Image thumb = AddImage(handle, gold, true);

            Slider uiSlider = sliderGo.AddComponent<Slider>();
            uiSlider.direction = Slider.Direction.LeftToRight;
            uiSlider.fillRect = fillRect;
            uiSlider.handleRect = handleRect;
            uiSlider.targetGraphic = thumb;
            uiSlider.transition = Selectable.Transition.ColorTint;
            uiSlider.minValue = originalSliders[index].minValue;
            uiSlider.maxValue = originalSliders[index].maxValue;
            uiSlider.wholeNumbers = originalSliders[index].wholeNumbers;
            uiSlider.SetValueWithoutNotify(originalSliders[index].value);
            return uiSlider;
        }

        private Button NewButton(Transform parent, string name, string caption, Color color)
        {
            var go = Create(name, parent);
            Image face = AddImage(go, color, true);
            Button b = go.AddComponent<Button>();
            b.targetGraphic = face;
            b.transition = Selectable.Transition.ColorTint;
            ColorBlock block = b.colors;
            block.normalColor = Color.white;
            block.highlightedColor = new Color(1.07f, 1.07f, 1.07f, 1f);
            block.pressedColor = new Color(.82f, .82f, .82f, 1f);
            block.selectedColor = Color.white;
            block.disabledColor = new Color(.5f, .5f, .5f, .5f);
            b.colors = block;
            if (!string.IsNullOrEmpty(caption))
            {
                Text text = AddText(name + "_Text", go.transform, caption, 24, ink);
                text.fontStyle = FontStyle.Bold;
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            }
            return b;
        }

        private void ApplyResponsiveLayout()
        {
            if (!overlay || !uiCanvas || !panel) return;
            lastWidth = Screen.width;
            lastHeight = Screen.height;
            Canvas.ForceUpdateCanvases();
            RectTransform canvasRect = overlay.GetComponent<RectTransform>();
            float viewportW = canvasRect.rect.width;
            float viewportH = canvasRect.rect.height;
            float W = Mathf.Min(Mathf.Min(maxPanelWidth, viewportW * maxViewportWidth), viewportW - 28f);
            float H = Mathf.Min(Mathf.Min(maxPanelHeight, viewportH * maxViewportHeight), viewportH - 24f);
            W = Mathf.Max(260f, W);
            H = Mathf.Max(400f, H);
            RectTransform frame = panel.parent as RectTransform;
            Anchored(frame, 0, 0, W, H);

            float w = W - 7f, h = H - 7f;
            Anchored(titleRect, 0, h * .398f, w * .89f, h * .102f);
            Anchored(subtitleRect, 0, h * .326f, w * .83f, h * .055f);
            int headlineSize = Mathf.RoundToInt(Mathf.Clamp(h * .065f, 30, 50));
            titleRect.GetComponent<Text>().fontSize = headlineSize;
            subtitleRect.GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .029f, 15, 24));

            float[] yLabels = { h * .215f, h * .095f, -h * .025f };
            float[] ySliders = { h * .165f, h * .045f, -h * .075f };
            for (int i = 0; i < 3; i++)
            {
                Anchored(labelRects[i], -w * .21f, yLabels[i], w * .48f, h * .05f);
                Anchored(valueRects[i], w * .325f, yLabels[i], w * .145f, h * .05f);
                Anchored(sliderRects[i], 0, ySliders[i], w * .72f, Mathf.Max(24f, h * .032f));
                labelRects[i].GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .031f, 15, 24));
                valueRects[i].GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .030f, 15, 23));
            }

            Anchored(fullscreenRow, 0, -h * .165f, w * .72f, h * .077f);
            Anchored(footerRect, 0, -h * .232f, w * .81f, h * .035f);
            uiFooter.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .020f, 12, 16));

            float[] yButton = { -h * .302f, -h * .381f, -h * .460f };
            for (int i = 0; i < 3; i++)
            {
                Anchored(actionRects[i], 0, yButton[i], w * .52f, h * .067f);
                Text label = actionRects[i].GetComponentInChildren<Text>();
                if (label) label.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .031f, 16, 24));
            }

            RectTransform separator = panel.Find("Divider") as RectTransform;
            if (separator) Anchored(separator, 0, h * .286f, w * .72f, 2f);
        }

        private void SynchronizeFromOriginal()
        {
            if (originalSliders == null) return;
            assigningUi = true;
            try
            {
                for (int i = 0; i < 3; i++)
                {
                    if (!originalSliders[i] || !sliders[i]) continue;
                    Slider source = originalSliders[i];
                    sliders[i].minValue = source.minValue;
                    sliders[i].maxValue = source.maxValue;
                    sliders[i].wholeNumbers = source.wholeNumbers;
                    if (Mathf.Abs(sliders[i].value - source.value) > .001f)
                        sliders[i].SetValueWithoutNotify(source.value);
                    values[i].text = Mathf.RoundToInt(source.normalizedValue * 100f) + "%";
                    sliders[i].interactable = source.interactable;
                }

                if (fullscreenToggle && originalFullscreenToggle)
                {
                    if (fullscreenToggle.isOn != originalFullscreenToggle.isOn)
                        fullscreenToggle.SetIsOnWithoutNotify(originalFullscreenToggle.isOn);
                    fullscreenToggle.interactable = originalFullscreenToggle.interactable;
                }

                if (fullscreenState)
                    fullscreenState.text = (originalFullscreenToggle ? originalFullscreenToggle.isOn : Screen.fullScreen) ? "ON" : "OFF";

                Button[] originalActions = { continueButton, restartButton, exitButton };
                for (int i = 0; i < 3; i++)
                    if (actionButtons[i] && originalActions[i])
                        actionButtons[i].interactable = originalActions[i].interactable;

                if (uiFooter)
                    uiFooter.text = "Tudo pronto? Ajuste e continue a diversão!";
            }
            finally { assigningUi = false; }
        }

        private void OnDestroy()
        {
            SetOriginalVisualsHidden(false);
            if (overlay) Destroy(overlay);
            if (roundSprite) Destroy(roundSprite);
            if (roundTexture) Destroy(roundTexture);
            originalGraphicStates.Clear();
        }
    }
}
