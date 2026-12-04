using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace SausageRun3D.InGameV25
{
    /// <summary>
    /// Menu de opcoes em runtime. Abre com ESC e salva configuracoes em PlayerPrefs.
    /// Criado para funcionar sem depender de prefabs externos.
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public class SRInGameOptionsMenuV25 : MonoBehaviour
    {
        public KeyCode toggleKey = KeyCode.Escape;
        public bool lockPlayerWhenOpen = true;
        public string menuTitle = "OPCOES";

        private Canvas canvas;
        private GameObject panel;
        private Slider masterSlider;
        private Slider musicSlider;
        private Slider sfxSlider;
        private Toggle fullScreenToggle;
        private Text masterValueText;
        private Text musicValueText;
        private Text sfxValueText;
        private Text fullScreenStateText;
        private RectTransform fullScreenKnob;
        // Opcional: associe aqui apenas controladores que FORCAM o bloqueio do cursor.
        // Outros scripts do Scooby e da IA nao sao alterados automaticamente.
        public MonoBehaviour[] optionalCursorLockControllers;
        // Apenas scripts com nome claramente associado ao controle de mouse/camera.
        public bool autoSuspendKnownMouseLookScripts = true;
        private bool[] suspendedStates;
        private readonly System.Collections.Generic.Dictionary<MonoBehaviour, bool> autoSuspended =
            new System.Collections.Generic.Dictionary<MonoBehaviour, bool>();
        private bool isOpen;
        private float previousTimeScale = 1f;
        private CursorLockMode previousCursorLockState;
        private bool previousCursorVisible;

        const string PrefMaster = "SR_V25_Master";
        const string PrefMusic = "SR_V25_Music";
        const string PrefSfx = "SR_V25_Sfx";
        const string PrefFullscreen = "SR_V25_Fullscreen";

        public static float MasterVolume => PlayerPrefs.GetFloat(PrefMaster, 0.90f);
        public static float MusicVolume => PlayerPrefs.GetFloat(PrefMusic, 0.70f);
        public static float SfxVolume => PlayerPrefs.GetFloat(PrefSfx, 0.85f);

        void Awake()
        {
            EnsureEventSystem();
            BuildUi();
            ApplySavedSettings();
            isOpen = false;
            if (canvas) canvas.enabled = false;
        }

        void Update()
        {
            if (SRInputCompatV253.WasPressedThisFrame(toggleKey))
                SetOpen(!isOpen, true);
        }

        // O controlador de camera pode recapturar o ponteiro em Update/LateUpdate
        // apos um clique. Executamos o guardiao por ultimo sem depender de timeScale.
        void LateUpdate()
        {
            if (isOpen) EnforceMenuCursor();
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (hasFocus && isOpen) EnforceMenuCursor();
        }

        // Reforco durante o ciclo de GUI em caso de scripts que travam o ponteiro ao clicar.
        void OnGUI()
        {
            if (isOpen) EnforceMenuCursor();
        }

        private void EnforceMenuCursor()
        {
            if (Cursor.lockState != CursorLockMode.None)
                Cursor.lockState = CursorLockMode.None;
            if (!Cursor.visible)
                Cursor.visible = true;
        }

        void OnDisable()
        {
            if (isOpen) SetOpen(false, false);
        }

        private void SuspendOptionalCursorControllers(bool pause)
        {
            if (pause && autoSuspendKnownMouseLookScripts)
            {
                foreach (var c in FindObjectsOfType<MonoBehaviour>(true))
                {
                    if (!c || c == this || !c.isActiveAndEnabled) continue;
                    string typeName = c.GetType().Name.ToLowerInvariant();
                    bool isLook = typeName.Contains("mouselook") || typeName.Contains("cursorlock") ||
                                  typeName.Contains("firstpersoncamera") || typeName.Contains("camerascooby") ||
                                  typeName.Contains("scoobylook");
                    if (!isLook || autoSuspended.ContainsKey(c)) continue;
                    autoSuspended.Add(c, c.enabled);
                    c.enabled = false;
                }
            }
            if (!pause && autoSuspended.Count > 0)
            {
                foreach (var kv in autoSuspended)
                    if (kv.Key) kv.Key.enabled = kv.Value;
                autoSuspended.Clear();
            }
            if (optionalCursorLockControllers == null) return;
            if (pause)
            {
                suspendedStates = new bool[optionalCursorLockControllers.Length];
                for (int i = 0; i < optionalCursorLockControllers.Length; i++)
                {
                    var controller = optionalCursorLockControllers[i];
                    if (!controller || controller == this) continue;
                    suspendedStates[i] = controller.enabled;
                    controller.enabled = false;
                }
            }
            else if (suspendedStates != null)
            {
                for (int i = 0; i < optionalCursorLockControllers.Length && i < suspendedStates.Length; i++)
                {
                    var controller = optionalCursorLockControllers[i];
                    if (controller && controller != this) controller.enabled = suspendedStates[i];
                }
                suspendedStates = null;
            }
        }

        private void EnsureEventSystem()
        {
            // Corrige apenas o EventSystem desta cena (sem modificar controles do personagem).
            EventSystem chosen = null;
            EventSystem[] systems = FindObjectsOfType<EventSystem>(true);
            for (int i = 0; i < systems.Length; i++)
            {
                EventSystem candidate = systems[i];
                if (candidate && candidate.isActiveAndEnabled)
                {
                    chosen = candidate;
                    break;
                }
            }

            // Um EventSystem desativado nao recebe cliques. Se nao ha nenhum ativo,
            // criamos outro em vez de usar um objeto desativado de uma cena antiga.
            if (!chosen)
            {
                var obj = new GameObject("SR_EventSystem_InputSystem_V253", typeof(EventSystem));
                chosen = obj.GetComponent<EventSystem>();
            }

#if ENABLE_INPUT_SYSTEM
            // StandaloneInputModule chama Input.mousePosition/GetKeyDown e gera excecao
            // no projeto configurado para Input System Package (New).
            foreach (var system in systems)
            {
                if (!system || !system.gameObject.activeInHierarchy) continue;
                foreach (var legacy in system.GetComponents<StandaloneInputModule>())
                    legacy.enabled = false;
            }
            // Para cenas que criaram o EventSystem acima, nao ha modulos antigos.
            foreach (var legacy in chosen.GetComponents<StandaloneInputModule>())
                legacy.enabled = false;

            InputSystemUIInputModule modern = chosen.GetComponent<InputSystemUIInputModule>();
            if (!modern) modern = chosen.gameObject.AddComponent<InputSystemUIInputModule>();
            modern.enabled = true;
            if (modern.point == null || modern.leftClick == null)
                modern.AssignDefaultActions();
            // Somente o EventSystem escolhido recebe cliques do menu.
            foreach (var system in systems)
            {
                if (!system || system == chosen) continue;
                foreach (var duplicate in system.GetComponents<InputSystemUIInputModule>())
                    duplicate.enabled = false;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (!chosen.GetComponent<StandaloneInputModule>())
                chosen.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildUi()
        {
            var root = new GameObject("SR_OptionsCanvas_V25", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;

            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            var dim = CreateImage("Dim", root.transform, new Color(0f, 0f, 0f, 0.60f));
            StretchFull(dim.rectTransform);

            panel = CreateImage("Panel", root.transform, new Color(0.12f, 0.21f, 0.24f, 0.96f)).gameObject;
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(760, 840);
            prt.anchoredPosition = Vector2.zero;

            var outline = panel.AddComponent<Outline>();
            outline.effectColor = new Color(0.90f, 0.88f, 0.75f, 0.60f);
            outline.effectDistance = new Vector2(3, -3);

            CreateText("Title", panel.transform, menuTitle, 50, FontStyle.Bold, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -46), new Vector2(600, 70));
            CreateText("Subtitle", panel.transform, "Ajuste o jogo do seu jeito", 24, FontStyle.Normal, TextAnchor.UpperCenter,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -100), new Vector2(600, 40));

            float startY = -184f;
            float gap = 104f;
            masterSlider = CreateSliderRow(panel.transform, "Volume geral", startY, out masterValueText);
            musicSlider = CreateSliderRow(panel.transform, "Musica", startY - gap, out musicValueText);
            sfxSlider = CreateSliderRow(panel.transform, "Efeitos", startY - gap * 2f, out sfxValueText);

            // NAO reaplicar Screen.fullScreen a cada clique de Slider:
            // isso pode tirar o foco da janela Game e fazer o ponteiro desaparecer.
            masterSlider.onValueChanged.AddListener(v =>
            {
                PlayerPrefs.SetFloat(PrefMaster, v);
                AudioListener.volume = v;
                UpdateValueLabels(v, musicSlider.value, sfxSlider.value);
                PlayerPrefs.Save();
            });
            musicSlider.onValueChanged.AddListener(v =>
            {
                PlayerPrefs.SetFloat(PrefMusic, v);
                UpdateValueLabels(masterSlider.value, v, sfxSlider.value);
                PlayerPrefs.Save();
            });
            sfxSlider.onValueChanged.AddListener(v =>
            {
                PlayerPrefs.SetFloat(PrefSfx, v);
                UpdateValueLabels(masterSlider.value, musicSlider.value, v);
                PlayerPrefs.Save();
            });

            fullScreenToggle = CreateToggleRow(panel.transform, "Tela cheia", startY - gap * 3f - 5f);
            fullScreenToggle.onValueChanged.AddListener(v =>
            {
                PlayerPrefs.SetInt(PrefFullscreen, v ? 1 : 0);
#if UNITY_STANDALONE
                Screen.fullScreenMode = v ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
                Screen.fullScreen = v;
#else
                Screen.fullScreen = v;
#endif
                PlayerPrefs.Save();
                RefreshToggleState(v);
            });

            CreateText("Hint", panel.transform, "ESC abre/fecha. Jogo pausado enquanto o menu estiver aberto.", 20, FontStyle.Italic,
                TextAnchor.MiddleCenter, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 289), new Vector2(660, 32));

            CreateButton(panel.transform, "Continuar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 215), new Vector2(310, 62), new Color(0.50f, 0.76f, 0.62f), () => SetOpen(false, true));
            CreateButton(panel.transform, "Reiniciar fase", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 137), new Vector2(310, 62), new Color(0.88f, 0.73f, 0.38f), () =>
            {
                Time.timeScale = 1f;
                SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            });
            CreateButton(panel.transform, "Sair do jogo", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 59), new Vector2(310, 62), new Color(0.75f, 0.47f, 0.42f), () =>
            {
#if UNITY_EDITOR
                Debug.Log("[SRInGameOptionsMenuV25] Botao sair acionado no Editor.");
#else
                Application.Quit();
#endif
            });
        }

        private void ApplySavedSettings()
        {
            float master = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMaster, 0.90f));
            float music = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefMusic, 0.70f));
            float sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefSfx, 0.85f));
            bool fullscreen = PlayerPrefs.GetInt(PrefFullscreen, Screen.fullScreen ? 1 : 0) == 1;

            if (masterSlider) masterSlider.SetValueWithoutNotify(master);
            if (musicSlider) musicSlider.SetValueWithoutNotify(music);
            if (sfxSlider) sfxSlider.SetValueWithoutNotify(sfx);
            if (fullScreenToggle) fullScreenToggle.SetIsOnWithoutNotify(fullscreen);
            UpdateValueLabels(master, music, sfx);
            RefreshToggleState(fullscreen);

            AudioListener.volume = master;
#if UNITY_STANDALONE
            Screen.fullScreenMode = fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed;
#endif
            Screen.fullScreen = fullscreen;
            PlayerPrefs.Save();
        }

        public void SetOpen(bool open, bool fromInput)
        {
            if (open == isOpen)
            {
                if (canvas) canvas.enabled = open;
                return;
            }

            isOpen = open;
            if (canvas) canvas.enabled = open;

            if (open)
            {
                previousTimeScale = Time.timeScale;
                previousCursorLockState = Cursor.lockState;
                previousCursorVisible = Cursor.visible;
                if (lockPlayerWhenOpen)
                    Time.timeScale = 0f;
                SuspendOptionalCursorControllers(true);
                EnforceMenuCursor();
            }
            else
            {
                SuspendOptionalCursorControllers(false);
                if (lockPlayerWhenOpen)
                    Time.timeScale = previousTimeScale;
                Cursor.lockState = previousCursorLockState;
                Cursor.visible = previousCursorVisible;
            }
        }

        private static Image CreateImage(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            return image;
        }

        private static Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, TextAnchor anchor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.raycastTarget = false;
            t.text = content;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.alignment = anchor;
            t.color = new Color(0.95f, 0.93f, 0.86f, 1f);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Slider CreateSliderRow(Transform parent, string label, float y, out Text valueText)
        {
            CreateText(label + "Label", parent, label, 28, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90, y), new Vector2(200, 40));

            valueText = CreateText(label + "Value", parent, "100%", 28, FontStyle.Bold, TextAnchor.MiddleRight,
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-90, y), new Vector2(120, 40));

            var sliderGo = new GameObject(label + "Slider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(parent, false);
            var rt = sliderGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, y - 42f);
            rt.sizeDelta = new Vector2(500, 24);

            var bg = CreateImage("Background", sliderGo.transform, new Color(0.36f, 0.46f, 0.30f, 1f));
            StretchFull(bg.rectTransform);
            // Imagem simples: nao requer Sprite para renderizar corretamente no Unity 6.6.

            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            var fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = Vector2.zero;
            fillAreaRt.anchorMax = Vector2.one;
            fillAreaRt.offsetMin = new Vector2(10, 4);
            fillAreaRt.offsetMax = new Vector2(-26, -4);

            var fill = CreateImage("Fill", fillArea.transform, new Color(0.54f, 0.85f, 0.74f, 1f));
            StretchFull(fill.rectTransform);

            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            var handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = Vector2.zero;
            handleAreaRt.offsetMax = Vector2.zero;

            var handle = CreateImage("Handle", handleArea.transform, new Color(0.86f, 0.60f, 0.42f, 1f));
            var handleRt = handle.rectTransform;
            handleRt.sizeDelta = new Vector2(28, 40);

            var slider = sliderGo.GetComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handleRt;
            slider.targetGraphic = handle;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.wholeNumbers = false;
            var labelText = valueText;
            slider.onValueChanged.AddListener(v => labelText.text = Mathf.RoundToInt(v * 100f) + "%");
            valueText.text = Mathf.RoundToInt(slider.value * 100f) + "%";
            return slider;
        }

        private Toggle CreateToggleRow(Transform parent, string label, float y)
        {
            CreateText(label + "Label", parent, label, 28, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90, y), new Vector2(250, 40));

            var toggleGo = new GameObject(label + "Toggle", typeof(RectTransform), typeof(Toggle));
            toggleGo.transform.SetParent(parent, false);
            var rt = toggleGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-120, y);
            rt.sizeDelta = new Vector2(120, 40);

            var background = CreateImage("Background", toggleGo.transform, new Color(0.36f, 0.46f, 0.30f, 1f));
            var bgRt = background.rectTransform;
            bgRt.anchorMin = new Vector2(0, 0.5f);
            bgRt.anchorMax = new Vector2(0, 0.5f);
            bgRt.sizeDelta = new Vector2(80, 30);
            bgRt.anchoredPosition = Vector2.zero;

            var checkmark = CreateImage("Checkmark", background.transform, new Color(0.86f, 0.60f, 0.42f, 1f));
            var ckRt = checkmark.rectTransform;
            ckRt.anchorMin = new Vector2(0f, 0.5f);
            ckRt.anchorMax = new Vector2(0f, 0.5f);
            ckRt.sizeDelta = new Vector2(28, 28);
            ckRt.anchoredPosition = new Vector2(18, 0);

            var state = CreateText("State", toggleGo.transform, "OFF", 24, FontStyle.Bold, TextAnchor.MiddleCenter,
                new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0, 0), new Vector2(80, 36));
            fullScreenStateText = state;
            fullScreenKnob = ckRt;

            var toggle = toggleGo.GetComponent<Toggle>();
            toggle.targetGraphic = background;
            toggle.graphic = checkmark;
            toggle.onValueChanged.AddListener(v => RefreshToggleState(v));
            return toggle;
        }

        private void UpdateValueLabels(float master, float music, float sfx)
        {
            if (masterValueText) masterValueText.text = Mathf.RoundToInt(master * 100f) + "%";
            if (musicValueText) musicValueText.text = Mathf.RoundToInt(music * 100f) + "%";
            if (sfxValueText) sfxValueText.text = Mathf.RoundToInt(sfx * 100f) + "%";
        }

        private void RefreshToggleState(bool on)
        {
            if (fullScreenStateText) fullScreenStateText.text = on ? "ON" : "OFF";
            if (fullScreenKnob) fullScreenKnob.anchoredPosition = on ? new Vector2(62, 0) : new Vector2(18, 0);
        }

        private void CreateButton(Transform parent, string text, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(text, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.color = color;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            CreateText("Text", go.transform, text.ToUpperInvariant(), 28, FontStyle.Bold, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(20, 10));
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
