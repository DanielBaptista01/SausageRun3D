using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

namespace SausageRun3D.InGameV36
{
    /// <summary>
    /// Overlay responsivo para o menu de opções original.
    /// Preserva os callbacks existentes, mas esconde os visuais duplicados do menu-base.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(32000)]
    public sealed class SRResponsiveOptionsV36 : MonoBehaviour
    {
        [Header("Visual")]
        public bool enableResponsiveOverlay = true;
        [Range(.70f, .99f)] public float maxViewportHeight = .92f;
        [Range(.55f, .96f)] public float maxViewportWidth = .83f;
        public int maxPanelWidth = 765;
        public int maxPanelHeight = 790;

        // Documentacao visual. Estes campos NAO alteram as teclas reais do jogo.
        [Header("V39 - Teclas do tutorial (ajustaveis no Inspector)")]
        public string sprintKeyLabel = "SHIFT";
        public string biteKeyLabel = "G";

        [Header("Diagnostics (read only in Play)")]
        public bool menuFound;
        public bool menuVisible;
        public string currentStatus = "Aguardando menu de opcoes...";
        public int originalSliderCount;
        public int originalButtonCount;
        public bool keysHelpVisible { get { return keysPageOpen && keysPage && keysPage.activeInHierarchy; } }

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
        private RectTransform fullscreenLabelRect;
        private RectTransform fullscreenToggleRect;
        private Text fullscreenState;
        private Toggle fullscreenToggle;
        private Button fullscreenFallbackButton;
        private Button[] actionButtons = new Button[4];
        private RectTransform[] actionRects = new RectTransform[4];
        // V39: Tela de teclas DENTRO do mesmo menu; nenhuma UI sobreposta ou segundo Canvas.
        private GameObject keysPage;
        private bool keysPageOpen;
        private RectTransform keysTitleRect;
        private RectTransform keysSubtitleRect;
        private RectTransform keysScrollRect;
        private RectTransform keysContentRect;
        private RectTransform keysBackRect;
        private ScrollRect keysScroll;
        // V39.1: barra de rolagem visivel e arrastavel dentro da propria pagina TECLAS.
        private Scrollbar keysVerticalScrollbar;
        private RectTransform keysVerticalScrollbarRect;
        private RectTransform keysHintRect;
        private readonly List<KeySection> keysSections = new List<KeySection>();
        private sealed class KeySection
        {
            public RectTransform card;
            public RectTransform heading;
            public RectTransform divider;
            public RectTransform[] rows;
            public RectTransform[] keyBadges;
            public RectTransform[] descriptions;
            public Text[] keyTexts;
            public Text[] descriptionTexts;
        }
        private RectTransform titleRect, subtitleRect, footerRect;
        private Font font;
        private float searchAt;
        private int lastWidth = -1, lastHeight = -1;
        private bool assigningUi;
        private bool inputBindingMade;
        private bool originalVisualsHidden;
        private bool restartPending;
        private float restartDeadline;
        private bool closeOnNewScene;
        private float initialCloseDeadline;
        private bool closedSinceRestart;
        private float nextLegacyCheck;
        private bool inBeforeRender;
        private static SRResponsiveOptionsV36 singleton;
        private bool persistent;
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

        // A reinstalacao do componente nao depende de uma cena especifica.
        // Caso Reiniciar Fase carregue outro .unity, o menu atual continua disponivel.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (singleton) return;
            foreach (SRResponsiveOptionsV36 existing in Resources.FindObjectsOfTypeAll<SRResponsiveOptionsV36>())
            {
                if (!existing || !existing.gameObject.scene.IsValid()) continue;
                singleton = existing;
                singleton.persistent = true;
                DontDestroyOnLoad(singleton.gameObject);
                return;
            }
            GameObject owner = new GameObject("SR_V36_OpcoesPersistentes");
            DontDestroyOnLoad(owner);
            singleton = owner.AddComponent<SRResponsiveOptionsV36>();
            singleton.persistent = true;
        }

        private void Awake()
        {
            if (singleton && singleton != this)
            {
                // Preserva o dono persistente e evita duplicar interface.
                if (gameObject.name == "SR_OptionsPersistent_V36") Destroy(gameObject);
                else enabled = false;
                return;
            }
            singleton = this;
        }

        private void OnEnable()
        {
            if (singleton && singleton != this) { enabled = false; return; }
            SceneManager.sceneLoaded += SceneWasLoaded;
            SceneManager.activeSceneChanged += ActiveSceneWasChanged;
            Canvas.preWillRenderCanvases += BeforeCanvasRender;
            searchAt = 0f;
            // No primeiro carregamento, NUNCA fechar um ESC solicitado pelo usuario.
            closeOnNewScene = false;
            initialCloseDeadline = 0f;
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= SceneWasLoaded;
            SceneManager.activeSceneChanged -= ActiveSceneWasChanged;
            Canvas.preWillRenderCanvases -= BeforeCanvasRender;
            SetOriginalVisualsHidden(false);
        }

        private void SceneWasLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single || scene == SceneManager.GetActiveScene())
                ResetForScene();
        }
        private void ActiveSceneWasChanged(Scene previous, Scene current)
        {
            ResetForScene();
        }

        private void ResetForScene()
        {
            SetOriginalVisualsHidden(false);
            if (overlay) Destroy(overlay);
            overlay = null;
            keysPage = null;
            keysPageOpen = false;
            keysScroll = null;
            keysVerticalScrollbar = null;
            keysVerticalScrollbarRect = null;
            keysHintRect = null;
            keysSections.Clear();
            originalGraphicStates.Clear();
            originalTitle = null;
            originalCanvas = null;
            originalMenuRoot = null;
            originalSliders = null;
            continueButton = null;
            restartButton = null;
            exitButton = null;
            fullscreenButton = null;
            originalFullscreenToggle = null;
            originalSourceCount = null;
            inputBindingMade = false;
            menuFound = false;
            menuVisible = false;
            originalVisualsHidden = false;
            lastWidth = lastHeight = -1;
            searchAt = 0f;
            nextLegacyCheck = 0f;
            closeOnNewScene = restartPending;
            initialCloseDeadline = Time.unscaledTime + .7f;
            closedSinceRestart = false;
            currentStatus = "Reinicializando referências após a troca de cena.";
        }

        private static bool LegacyType(Behaviour b)
        {
            if (!b) return false;
            string name = b.GetType().Name;
            return name == "SRResponsiveOptionsV34" || name == "SRResponsiveOptionsV35";
        }

        private void DisablePreviousVisualAdapters()
        {
            // Os menus V25/V26 permanecem ativos: sao a fonte real dos eventos.
            foreach (Behaviour b in Resources.FindObjectsOfTypeAll<Behaviour>())
            {
                if (!b || b == this || !b.gameObject.scene.IsValid() || !LegacyType(b)) continue;
                if (b.enabled) b.enabled = false;
            }
        }

        private void Update()
        {
            if (Time.unscaledTime >= nextLegacyCheck)
            {
                nextLegacyCheck = Time.unscaledTime + .3f;
                DisablePreviousVisualAdapters();
            }
            UpdateMenuConnection();
        }

        private void UpdateMenuConnection()
        {
            if (!enableResponsiveOverlay)
            {
                if (overlay) overlay.SetActive(false);
                SetOriginalVisualsHidden(false);
                return;
            }
            if (restartPending && Time.unscaledTime > restartDeadline) restartPending = false;
            if (closeOnNewScene && Time.unscaledTime > initialCloseDeadline) closeOnNewScene = false;

            // V37: bind mesmo quando o menu da cena EXISTE mas esta INATIVO.
            // Remove a espera de 250 ms e permite criar a HUD antes do primeiro ESC.
            if (!originalTitle || !originalCanvas || originalSliders == null || !inputBindingMade)
            {
                TryBindOriginal();
                if (!inputBindingMade) return;
            }

            menuVisible = IsOriginalVisible();
            if (!menuVisible && (restartPending || closeOnNewScene))
            {
                restartPending = false;
                closeOnNewScene = false;
                closedSinceRestart = true;
            }
            if (menuVisible && (restartPending || closeOnNewScene) && !closedSinceRestart)
            {
                closedSinceRestart = true;
                closeOnNewScene = false;
                restartPending = false;
                if (continueButton && continueButton.isActiveAndEnabled)
                {
                    continueButton.onClick.Invoke();
                    menuVisible = IsOriginalVisible();
                }
            }
            if (!menuVisible && keysPageOpen) ShowOptionsPage();
            if (overlay && overlay.activeSelf != menuVisible) overlay.SetActive(menuVisible);
            // O fundo antigo permanece INVISIVEL desde a vinculacao, e nao
            // reaparece no primeiro frame em que ESC ativa a UI.
            SetOriginalVisualsHidden(true);
            if (!menuVisible) return;
            if (overlay && (lastWidth != Screen.width || lastHeight != Screen.height))
                ApplyResponsiveLayout();
            SynchronizeFromOriginal();
        }

        private void LateUpdate()
        {
            // Apos a execucao das lógicas de tela: detectar menus construidos
            // na propria abertura, no mesmo frame, SEM espera entre ESC e overlay.
            if (enableResponsiveOverlay && !inputBindingMade) TryBindOriginal();
            if (inputBindingMade && enableResponsiveOverlay)
            {
                menuVisible = IsOriginalVisible();
                if (!menuVisible && keysPageOpen) ShowOptionsPage();
                if (overlay && overlay.activeSelf != menuVisible) overlay.SetActive(menuVisible);
                SetOriginalVisualsHidden(true);
                HideLegacyMenuGraphics();
                if (menuVisible) SynchronizeFromOriginal();
            }
        }

        private void BeforeCanvasRender()
        {
            if (inBeforeRender || !enableResponsiveOverlay) return;
            inBeforeRender = true;
            try
            {
                // Protecao de ultimo momento: mesmo um menu criado durante
                // o update de um Canvas nao pode renderizar o visual antigo.
                if (!inputBindingMade) TryBindOriginal();
                if (inputBindingMade)
                {
                    menuVisible = IsOriginalVisible();
                    if (!menuVisible && keysPageOpen) ShowOptionsPage();
                    if (overlay && overlay.activeSelf != menuVisible) overlay.SetActive(menuVisible);
                    SetOriginalVisualsHidden(true);
                    HideLegacyMenuGraphics();
                }
            }
            finally { inBeforeRender = false; }
        }

        private void HideLegacyMenuGraphics()
        {
            if (!originalMenuRoot) return;
            foreach (Graphic g in originalMenuRoot.GetComponentsInChildren<Graphic>(true))
            {
                if (!g || IsOurChild(g.transform)) continue;
                if (!originalGraphicStates.ContainsKey(g))
                    originalGraphicStates.Add(g,
                        new GraphicState { color = g.color, raycastTarget = g.raycastTarget });
                Color c = g.color;
                if (c.a > .001f) g.color = new Color(c.r, c.g, c.b, 0f);
                if (g.raycastTarget) g.raycastTarget = false;
            }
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
                    !IsOptionsTitle(title.text))
                    continue;

                Canvas sourceCanvas = title.GetComponentInParent<Canvas>(true);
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
                // A nova cena iniciou com o menu FECHADO: nao tratar o proximo
                // ESC do jogador como se fosse um painel residual do restart.
                if (!menuVisible && (restartPending || closeOnNewScene))
                {
                    restartPending = false;
                    closeOnNewScene = false;
                    closedSinceRestart = true;
                }
                if (menuVisible && (restartPending || closeOnNewScene) && !closedSinceRestart)
                {
                    closedSinceRestart = true;
                    closeOnNewScene = false;
                    restartPending = false;
                    if (continueButton && continueButton.isActiveAndEnabled)
                    {
                        continueButton.onClick.Invoke();
                        menuVisible = IsOriginalVisible();
                    }
                }
                if (overlay) overlay.SetActive(menuVisible);
                SetOriginalVisualsHidden(true);
                HideLegacyMenuGraphics();
                menuFound = true;
                currentStatus = "V39: menu V37 preservado; botao TECLAS e pagina de ajuda interativa adicionados.";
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
            roundTexture.name = "SR V36 Rounded UI Runtime";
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
            overlay = Create("SR_V36_OptionsResponsiveOverlay_RUNTIME", transform);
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
            fullscreenLabelRect = fullscreenLabel.rectTransform;
            fullscreenState = AddText("Fullscreen_State", fullscreenRow, "ON", 21, softGold, TextAnchor.MiddleRight);
            Anchored(fullscreenState.rectTransform, 185, 0, 64, 40);

            if (originalFullscreenToggle)
            {
                var toggleGo = Create("Fullscreen_Toggle", fullscreenRow);
                var bgGo = Create("Toggle_Background", toggleGo.transform);
                var checkGo = Create("Toggle_Checkmark", bgGo.transform);
                RectTransform outer = toggleGo.GetComponent<RectTransform>();
                fullscreenToggleRect = outer;
                Anchored(outer, 0, 0, 52, 32);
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
                fullscreenToggleRect = fullscreenFallbackButton.GetComponent<RectTransform>();
                Anchored(fullscreenToggleRect, 0, 0, 60, 34);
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

            // V39: novo botao TECLAS imediatamente depois de CONTINUAR.
            // Outros botoes disparam os mesmos eventos nativos da V37.
            Button[] originals = { continueButton, null, restartButton, exitButton };
            string[] btnLabels = { "CONTINUAR", "TECLAS", "REINICIAR FASE", "SAIR DO JOGO" };
            Color[] colors = { mint, new Color(.47f, .70f, .76f, 1f), softGold,
                new Color(.80f, .51f, .45f, 1f) };
            for (int i = 0; i < 4; i++)
            {
                actionButtons[i] = NewButton(panel, "Button_" + i, btnLabels[i], colors[i]);
                actionRects[i] = actionButtons[i].GetComponent<RectTransform>();
                int idx = i;
                actionButtons[i].onClick.AddListener(() =>
                {
                    if (idx == 1) { ShowKeysPage(); return; }
                    if (idx == 2)
                    {
                        // Reinicializacao da fase pode recriar o menu sem sceneLoaded.
                        restartPending = true;
                        restartDeadline = Time.unscaledTime + 4f;
                        closedSinceRestart = false;
                        if (overlay) overlay.SetActive(false);
                    }
                    if (originals[idx] && originals[idx].isActiveAndEnabled && originals[idx].interactable)
                        originals[idx].onClick.Invoke();
                });
            }

            BuildKeysPage();
            ApplyResponsiveLayout();
        }


        // --------------------------- V39: tela TECLAS ---------------------------
        private void ShowKeysPage()
        {
            if (!keysPage || !panel || !menuVisible) return;
            keysPageOpen = true;
            panel.gameObject.SetActive(false);
            keysPage.SetActive(true);
            // Recalcula as dimensoes antes de retornar ao topo (inclusive apos reiniciar).
            Canvas.ForceUpdateCanvases();
            if (keysScroll)
            {
                keysScroll.StopMovement();
                keysScroll.verticalNormalizedPosition = 1f;
            }
        }

        private void ShowOptionsPage()
        {
            keysPageOpen = false;
            if (keysPage) keysPage.SetActive(false);
            if (panel) panel.gameObject.SetActive(true);
        }

        // Apresentacao em capsulas: teclas e descricao em colunas. Nao captura inputs de gameplay.
        private static RectTransform FromTop(RectTransform rect, float x, float down, float w, float h)
        {
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -down);
            rect.sizeDelta = new Vector2(w, h);
            return rect;
        }

        private void AddKeySection(string heading, string[] keys, string[] explanations)
        {
            var section = new KeySection();
            section.card = Create("KeyCard_" + keysSections.Count, keysContentRect).GetComponent<RectTransform>();
            AddImage(section.card.gameObject, new Color(.18f, .38f, .39f, 1f), false);
            section.heading = AddText("GroupTitle", section.card, heading, 18, softGold,
                TextAnchor.MiddleLeft).rectTransform;
            var line = Create("Divider", section.card);
            section.divider = line.GetComponent<RectTransform>();
            Image lineImage = line.AddComponent<Image>();
            lineImage.color = new Color(.51f, .77f, .67f, .86f);
            lineImage.raycastTarget = false;

            section.rows = new RectTransform[keys.Length];
            section.keyBadges = new RectTransform[keys.Length];
            section.descriptions = new RectTransform[keys.Length];
            section.keyTexts = new Text[keys.Length];
            section.descriptionTexts = new Text[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                var row = Create("Row_" + i, section.card);
                section.rows[i] = row.GetComponent<RectTransform>();
                var keycap = Create("Tecla_" + i, row.transform);
                section.keyBadges[i] = keycap.GetComponent<RectTransform>();
                AddImage(keycap, new Color(.97f, .73f, .43f, 1f), false);
                section.keyTexts[i] = AddText("Key", keycap.transform, keys[i], 15, ink);
                section.keyTexts[i].fontStyle = FontStyle.Bold;
                section.keyTexts[i].rectTransform.anchorMin = Vector2.zero;
                section.keyTexts[i].rectTransform.anchorMax = Vector2.one;
                section.keyTexts[i].rectTransform.offsetMin = section.keyTexts[i].rectTransform.offsetMax = Vector2.zero;
                section.descriptionTexts[i] = AddText("Action", row.transform, explanations[i], 15,
                    cream, TextAnchor.MiddleLeft);
                section.descriptions[i] = section.descriptionTexts[i].rectTransform;
            }
            keysSections.Add(section);
        }

        private void BuildKeysPage()
        {
            keysSections.Clear();
            // Reutiliza moldura dourada V37, sem um novo Canvas ou um menu por cima.
            var frame = panel.parent;
            keysPage = Create("SR39_Teclas_Page", frame);
            RectTransform page = keysPage.GetComponent<RectTransform>();
            page.anchorMin = Vector2.zero;
            page.anchorMax = Vector2.one;
            page.offsetMin = new Vector2(3f, 3f);
            page.offsetMax = new Vector2(-3f, -3f);
            AddImage(keysPage, panelColor, true);

            keysTitleRect = AddText("Teclas_Title", page, "TECLAS & MECÂNICAS", 37, cream).rectTransform;
            keysTitleRect.GetComponent<Text>().fontStyle = FontStyle.Bold;
            keysSubtitleRect = AddText("Teclas_Subtitle", page,
                "Descubra tudo o que o Scooby pode fazer!", 18, softGold).rectTransform;

            GameObject scrollGo = Create("Scroll_Lista_De_Teclas", page);
            keysScrollRect = scrollGo.GetComponent<RectTransform>();
            Image scrollImage = scrollGo.AddComponent<Image>();
            scrollImage.color = new Color(0f, 0f, 0f, .001f);
            scrollImage.raycastTarget = true;
            keysScroll = scrollGo.AddComponent<ScrollRect>();
            keysScroll.horizontal = false;
            keysScroll.vertical = true;
            keysScroll.inertia = true;
            keysScroll.movementType = ScrollRect.MovementType.Clamped;
            keysScroll.scrollSensitivity = 38f;

            var viewportGo = Create("Viewport", scrollGo.transform);
            var viewportRect = viewportGo.GetComponent<RectTransform>();
            viewportRect.anchorMin = Vector2.zero;
            viewportRect.anchorMax = Vector2.one;
            // Reserva uma faixa a direita, sem esconder os cartões sob a barra.
            viewportRect.offsetMin = Vector2.zero;
            viewportRect.offsetMax = new Vector2(-32f, 0f);
            viewportGo.AddComponent<RectMask2D>();
            var content = Create("Content", viewportGo.transform);
            keysContentRect = content.GetComponent<RectTransform>();
            keysContentRect.anchorMin = keysContentRect.anchorMax = new Vector2(.5f, 1f);
            keysContentRect.pivot = new Vector2(.5f, 1f);
            keysContentRect.anchoredPosition = Vector2.zero;
            keysScroll.viewport = viewportRect;
            keysScroll.content = keysContentRect;

            // Barra de rolagem uGUI ligada ao ScrollRect existente.
            // Roda do mouse, arrastar o indicador e arrastar os cartoes continuam disponiveis.
            GameObject scrollbarGo = Create("Barra_Rolagem_Vertical", scrollGo.transform);
            keysVerticalScrollbarRect = scrollbarGo.GetComponent<RectTransform>();
            Image trackImage = AddImage(scrollbarGo, new Color(.10f, .25f, .27f, .94f), true);
            GameObject slidingArea = Create("Area_Deslizante", scrollbarGo.transform);
            RectTransform slidingAreaRect = slidingArea.GetComponent<RectTransform>();
            slidingAreaRect.anchorMin = Vector2.zero;
            slidingAreaRect.anchorMax = Vector2.one;
            slidingAreaRect.offsetMin = new Vector2(2f, 3f);
            slidingAreaRect.offsetMax = new Vector2(-2f, -3f);
            GameObject thumbGo = Create("Indicador_Dourado", slidingArea.transform);
            RectTransform thumbRect = thumbGo.GetComponent<RectTransform>();
            thumbRect.anchorMin = Vector2.zero;
            thumbRect.anchorMax = Vector2.one;
            thumbRect.offsetMin = thumbRect.offsetMax = Vector2.zero;
            Image thumbImage = AddImage(thumbGo, gold, true);
            keysVerticalScrollbar = scrollbarGo.AddComponent<Scrollbar>();
            keysVerticalScrollbar.direction = Scrollbar.Direction.BottomToTop;
            keysVerticalScrollbar.handleRect = thumbRect;
            keysVerticalScrollbar.targetGraphic = thumbImage;
            keysVerticalScrollbar.numberOfSteps = 0;
            keysVerticalScrollbar.value = 1f;
            keysScroll.verticalScrollbar = keysVerticalScrollbar;
            keysScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            keysScroll.verticalScrollbarSpacing = 0f;

            AddKeySection("MOVIMENTO", new[] { "W A S D", "MOUSE", sprintKeyLabel, "ESPAÇO", "CTRL", "C" },
                new[] { "Mover-se", "Olhar ao redor", "Correr", "Pular", "Agachar segurando", "Alternar agachamento" });
            AddKeySection("INTERAÇÕES", new[] { "G", "G", "G", biteKeyLabel },
                new[] { "Agarrar / arrastar móveis", "Comer ração / beber água", "Interagir com objetos", "Morder (quando disponível)" });
            AddKeySection("PENDURADO", new[] { "ESPAÇO+Q", "A / D", "W", "S", "ESPAÇO" },
                new[] { "Pendurar em uma borda", "Mover pela borda", "Subir", "Descer / soltar", "Saltar para outra borda" });
            AddKeySection("DENTRO DO BAÚ", new[] { "MOUSE", "F", "ESPAÇO", "ESC" },
                new[] { "Olhar para os lados", "Abrir / fechar a tampa", "Sair do baú", "Opções / pausar" });
            AddKeySection("OBJETIVO", new[] { "5 BISCOITOS", "BOLINHA", "CHEGADA" },
                new[] { "Encontrar pela casa", "Recuperar após os biscoitos", "Voltar para a casinha" });

            keysHintRect = AddText("Indicacao_Rolagem", page,
                "Role o mouse ou arraste a barra para ver todas as mecânicas", 13,
                softGold).rectTransform;
            Button back = NewButton(page, "Voltar_Opcoes", "VOLTAR", mint);
            keysBackRect = back.GetComponent<RectTransform>();
            back.onClick.AddListener(ShowOptionsPage);
            keysPage.SetActive(false);
        }

        private void LayoutKeysPage(float w, float h)
        {
            if (!keysPage || !keysScrollRect || !keysContentRect) return;
            Anchored(keysTitleRect, 0, h * .398f, w * .91f, h * .080f);
            keysTitleRect.GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .057f, 24, 42));
            Anchored(keysSubtitleRect, 0, h * .333f, w * .89f, h * .055f);
            keysSubtitleRect.GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .027f, 13, 19));
            float scrollWidth = w * .91f;
            float scrollHeight = h * .62f;
            Anchored(keysScrollRect, 0, -h * .027f, scrollWidth, scrollHeight);
            if (keysVerticalScrollbarRect)
                Anchored(keysVerticalScrollbarRect, scrollWidth / 2f - 12f, 0f,
                    17f, scrollHeight - 12f);
            if (keysHintRect)
                Anchored(keysHintRect, 0, -h * .366f, w * .87f, h * .035f);
            Anchored(keysBackRect, 0, -h * .433f, w * .48f, h * .060f);
            Text backText = keysBackRect.GetComponentInChildren<Text>();
            if (backText) backText.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .030f, 16, 23));

            // Largura util exclui a zona da barra de rolagem.
            float availableW = scrollWidth - 32f;
            bool twoColumns = availableW >= 520f;
            float margin = 7f;
            float gap = 12f;
            float cardWidth = twoColumns ? (availableW - gap - margin * 2f) / 2f : availableW - margin * 2f;
            float textScale = Mathf.Clamp(cardWidth / 315f, .72f, 1.18f);
            float rowHeight = Mathf.Clamp(32f * textScale, 27f, 38f);
            float headingHeight = Mathf.Clamp(41f * textScale, 35f, 46f);
            float top = 10f;
            for (int i = 0; i < keysSections.Count; )
            {
                int perRow = twoColumns ? 2 : 1;
                float maxH = 0f;
                for (int c = 0; c < perRow && i + c < keysSections.Count; c++)
                {
                    KeySection section = keysSections[i + c];
                    float neededH = headingHeight + section.rows.Length * rowHeight + 9f;
                    maxH = Mathf.Max(maxH, neededH);
                }
                for (int c = 0; c < perRow && i + c < keysSections.Count; c++)
                {
                    KeySection section = keysSections[i + c];
                    float x = twoColumns ? (c == 0 ? -(cardWidth + gap) / 2f : (cardWidth + gap) / 2f) : 0f;
                    FromTop(section.card, x, top, cardWidth, maxH);
                    FromTop(section.heading, 0, 7f, cardWidth - 23f, headingHeight - 5f);
                    section.heading.GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(18 * textScale, 13f, 19f));
                    FromTop(section.divider, 0, headingHeight - 3f, cardWidth - 24f, 2f);
                    float rowWidth = cardWidth - 22f;
                    float keyW = Mathf.Clamp(rowWidth * .35f, 83f, 120f);
                    float descW = Mathf.Max(100f, rowWidth - keyW - 10f);
                    for (int r = 0; r < section.rows.Length; r++)
                    {
                        FromTop(section.rows[r], 0, headingHeight + r * rowHeight, rowWidth, rowHeight - 2f);
                        Anchored(section.keyBadges[r], -rowWidth / 2f + keyW / 2f,
                            0f, keyW, rowHeight - 7f);
                        Anchored(section.descriptions[r], rowWidth / 2f - descW / 2f,
                            0f, descW, rowHeight - 2f);
                        section.keyTexts[r].fontSize = Mathf.RoundToInt(Mathf.Clamp(14f * textScale, 10f, 16f));
                        section.descriptionTexts[r].fontSize = Mathf.RoundToInt(Mathf.Clamp(14f * textScale, 10f, 17f));
                    }
                }
                top += maxH + gap;
                i += perRow;
            }
            keysContentRect.sizeDelta = new Vector2(availableW, top + 3f);
            keysContentRect.anchoredPosition = new Vector2(0f, keysContentRect.anchoredPosition.y);
        }
        // ----------------------------------------------------------------------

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
            Anchored(handleRect, 0, 0, 17, 29);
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
            RectTransform canvasRect = overlay.GetComponent<RectTransform>();
            float scale = Mathf.Max(.01f, uiCanvas.scaleFactor);
            float viewportW = canvasRect.rect.width > 0f ? canvasRect.rect.width : Screen.width / scale;
            float viewportH = canvasRect.rect.height > 0f ? canvasRect.rect.height : Screen.height / scale;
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

            // V37: um grid consistente (rotulo | controle | valor) para quatro linhas.
            // Nenhuma linha usa offset especial, evitando "Tela cheia" desalinhada.
            float labelX = -w * .305f;
            float labelW = w * .265f;
            float controlX = w * .045f;
            float controlW = w * .43f;
            float valueX = w * .346f;
            float valueW = w * .120f;
            float[] rowY = { h * .197f, h * .105f, h * .013f, -h * .079f };
            for (int i = 0; i < 3; i++)
            {
                Anchored(labelRects[i], labelX, rowY[i], labelW, h * .065f);
                Anchored(valueRects[i], valueX, rowY[i], valueW, h * .065f);
                Anchored(sliderRects[i], controlX, rowY[i], controlW,
                    Mathf.Max(30f, h * .047f));
                labelRects[i].GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .030f, 15, 23));
                valueRects[i].GetComponent<Text>().fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .029f, 15, 22));
            }
            Anchored(fullscreenRow, 0, rowY[3], w * .90f, h * .076f);
            if (fullscreenLabelRect)
                Anchored(fullscreenLabelRect, labelX, 0, labelW, h * .065f);
            if (fullscreenToggleRect)
                Anchored(fullscreenToggleRect, controlX, 0, 52, 32);
            if (fullscreenState)
                Anchored(fullscreenState.rectTransform, valueX, 0, valueW, h * .065f);
            Anchored(footerRect, 0, -h * .197f, w * .81f, h * .042f);
            uiFooter.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .020f, 12, 16));

            // Quatro botoes com largura igual, sem cortar o ultimo na borda inferior.
            float[] yButton = { -h * .265f, -h * .325f, -h * .385f, -h * .445f };
            for (int i = 0; i < 4; i++)
            {
                Anchored(actionRects[i], 0, yButton[i], w * .54f, h * .054f);
                Text label = actionRects[i].GetComponentInChildren<Text>();
                if (label) label.fontSize = Mathf.RoundToInt(Mathf.Clamp(h * .029f, 16, 23));
            }

            RectTransform separator = panel.Find("Divider") as RectTransform;
            if (separator) Anchored(separator, 0, h * .288f, w * .72f, 2f);
            LayoutKeysPage(w, h);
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

                Button[] originalActions = { continueButton, null, restartButton, exitButton };
                for (int i = 0; i < 4; i++)
                    if (actionButtons[i] && originalActions[i])
                        actionButtons[i].interactable = originalActions[i].interactable;

                if (uiFooter)
                    uiFooter.text = "Tudo pronto? Ajuste e continue a diversão!";
            }
            finally { assigningUi = false; }
        }

        private void OnDestroy()
        {
            Canvas.preWillRenderCanvases -= BeforeCanvasRender;
            SceneManager.sceneLoaded -= SceneWasLoaded;
            SceneManager.activeSceneChanged -= ActiveSceneWasChanged;
            SetOriginalVisualsHidden(false);
            if (overlay) Destroy(overlay);
            keysSections.Clear();
            if (roundSprite) Destroy(roundSprite);
            if (roundTexture) Destroy(roundTexture);
            originalGraphicStates.Clear();
            if (singleton == this) singleton = null;
        }
    }
}
