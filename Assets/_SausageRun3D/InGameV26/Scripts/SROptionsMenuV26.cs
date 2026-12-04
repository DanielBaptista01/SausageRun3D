using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SausageRun3D.InGameV26
{
    /// <summary>Runtime UGUI menu replacing the previous V25 menu; no gameplay objects change.</summary>
    [DefaultExecutionOrder(16000)]
    public sealed class SROptionsMenuV26 : MonoBehaviour
    {
        public SRAudioVolumesV26 audioSettings;
        public KeyCode toggleKey = KeyCode.Escape;
        public bool pauseOnOpen = true;
        public bool restoreCursorOnClose = true;

        private Canvas canvas;
        private GameObject panel;
        private Slider masterSlider, musicSlider, effectSlider;
        private Text masterValue, musicValue, effectValue, fullscreenState, audioStatus;
        private Toggle fullscreenToggle;
        private bool open;
        private float previousTimeScale = 1f;
        private CursorLockMode previousLock = CursorLockMode.Locked;
        private bool previousCursorVisible;
        private bool hasCursorSnapshot;
        private int windowedWidth = 1280, windowedHeight = 720;

        private static readonly Color Cream = new Color(0.99f, 0.94f, 0.80f);
        private static readonly Color Ink = new Color(0.13f, 0.23f, 0.25f);
        private static readonly Color Mint = new Color(0.43f, 0.76f, 0.62f);
        private static readonly Color Gold = new Color(0.99f, 0.75f, 0.41f);

        private void Awake()
        {
            if (!audioSettings) audioSettings = GetComponent<SRAudioVolumesV26>();
            if (!audioSettings) audioSettings = gameObject.AddComponent<SRAudioVolumesV26>();
            SetupEventSystem();
            BuildCanvas();
            open = false;
            canvas.enabled = false;
        }

        private void Start()
        {
            // Audio Awake may occur after this menu Awake; sync the visible values again.
            if (!audioSettings) return;
            if (masterSlider) masterSlider.SetValueWithoutNotify(audioSettings.master);
            if (musicSlider) musicSlider.SetValueWithoutNotify(audioSettings.music);
            if (effectSlider) effectSlider.SetValueWithoutNotify(audioSettings.effects);
            UpdateLabel(masterValue, audioSettings.master);
            UpdateLabel(musicValue, audioSettings.music);
            UpdateLabel(effectValue, audioSettings.effects);
            if (PlayerPrefs.HasKey("SR_V26_Fullscreen")) ApplyFullscreen(ReadFullScreen());
        }

        private void Update()
        {
            if (PressedToggle()) SetOpen(!open);
        }

        private void LateUpdate()
        {
            if (open)
            {
                // The first-person Scooby controller may lock the cursor each frame.
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            if (audioStatus && audioSettings)
                audioStatus.text = "Fontes detectadas: " + audioSettings.MusicSources + " musica  |  " + audioSettings.EffectSources + " efeitos";
        }

        private bool PressedToggle()
        {
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current == null) return false;
            if (toggleKey == KeyCode.Escape) return Keyboard.current.escapeKey.wasPressedThisFrame;
            return false;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(toggleKey);
#else
            return false;
#endif
        }

        public void SetOpen(bool show)
        {
            if (show == open) return;
            open = show;
            if (canvas) canvas.enabled = show;
            if (show)
            {
                previousTimeScale = Time.timeScale;
                previousLock = Cursor.lockState;
                previousCursorVisible = Cursor.visible;
                hasCursorSnapshot = true;
                if (pauseOnOpen) Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            }
            else
            {
                if (pauseOnOpen) Time.timeScale = previousTimeScale;
                if (restoreCursorOnClose && hasCursorSnapshot)
                {
                    Cursor.lockState = previousLock;
                    Cursor.visible = previousCursorVisible;
                }
            }
        }

        private void OnDisable()
        {
            if (open) SetOpen(false);
        }

        private static void SetupEventSystem()
        {
            EventSystem chosen = null;
            foreach (var es in FindObjectsOfType<EventSystem>(true))
            {
                if (es && es.gameObject.activeInHierarchy && es.enabled)
                {
                    chosen = es;
                    break;
                }
            }
            if (!chosen)
            {
                var go = new GameObject("SR_EventSystem_UI_V26");
                chosen = go.AddComponent<EventSystem>();
            }
#if ENABLE_INPUT_SYSTEM
            foreach (var old in chosen.GetComponents<StandaloneInputModule>()) old.enabled = false;
            var ui = chosen.GetComponent<InputSystemUIInputModule>();
            if (!ui) ui = chosen.gameObject.AddComponent<InputSystemUIInputModule>();
            ui.enabled = true;
            if (ui.point == null || ui.leftClick == null)
                ui.AssignDefaultActions();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (!chosen.GetComponent<StandaloneInputModule>()) chosen.gameObject.AddComponent<StandaloneInputModule>();
#endif
        }

        private void BuildCanvas()
        {
            var root = new GameObject("Canvas_Opcoes_V26", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;

            var dim = Image("FundoEscurecido", root.transform, new Color(0.035f, 0.06f, 0.07f, 0.88f));
            AnchorStretch(dim.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            panel = Image("CartaoOpcoes", root.transform, new Color(0.14f, 0.27f, 0.29f, 1f)).gameObject;
            var pr = panel.GetComponent<RectTransform>();
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.anchoredPosition = Vector2.zero;
            pr.sizeDelta = new Vector2(770f, 900f);
            var edge = panel.AddComponent<Outline>();
            edge.effectColor = new Color(0.72f, 0.83f, 0.70f, 0.85f);
            edge.effectDistance = new Vector2(3f, -3f);

            AddText("Cabecalho", panel.transform, "OPÇÕES", 56, FontStyle.Bold, TextAnchor.MiddleCenter,
                new Vector2(0, 325), new Vector2(660, 76), Cream);
            AddText("Subtitulo", panel.transform, "Uma aventura do seu jeito", 24, FontStyle.Normal,
                TextAnchor.MiddleCenter, new Vector2(0, 262), new Vector2(660, 50), Cream);

            masterSlider = SliderRow("Volume geral", 160f, out masterValue);
            musicSlider = SliderRow("Música", 54f, out musicValue);
            effectSlider = SliderRow("Efeitos", -52f, out effectValue);
            masterSlider.SetValueWithoutNotify(audioSettings.master);
            musicSlider.SetValueWithoutNotify(audioSettings.music);
            effectSlider.SetValueWithoutNotify(audioSettings.effects);
            UpdateLabel(masterValue, audioSettings.master);
            UpdateLabel(musicValue, audioSettings.music);
            UpdateLabel(effectValue, audioSettings.effects);

            masterSlider.onValueChanged.AddListener(v => { audioSettings.SetMaster(v); UpdateLabel(masterValue, v); });
            musicSlider.onValueChanged.AddListener(v => { audioSettings.SetMusic(v); UpdateLabel(musicValue, v); });
            effectSlider.onValueChanged.AddListener(v => { audioSettings.SetEffects(v); UpdateLabel(effectValue, v); });

            fullscreenToggle = FullscreenRow(-164f);
            fullscreenToggle.SetIsOnWithoutNotify(ReadFullScreen());
            UpdateFullscreenText(ReadFullScreen());
            fullscreenToggle.onValueChanged.AddListener(ChangeFullscreen);

            audioStatus = AddText("FontesAudio", panel.transform, "Fontes de audio: analisando...", 19,
                FontStyle.Italic, TextAnchor.MiddleCenter, new Vector2(0, -245f), new Vector2(670, 34), new Color(0.83f, 0.88f, 0.80f));

            Button("CONTINUAR", new Vector2(0f, -298f), new Vector2(280, 62), Mint, () => SetOpen(false));
            Button("REINICIAR FASE", new Vector2(0f, -363f), new Vector2(280, 55), Gold, Restart);
            // Exit action is explicit; there is no guessed menu scene name.
            Button("SAIR DO JOGO", new Vector2(0f, -425f), new Vector2(280, 52), new Color(0.77f, 0.45f, 0.41f), Quit);
        }

        private Slider SliderRow(string title, float y, out Text valueLabel)
        {
            AddText(title + "_Titulo", panel.transform, title, 28, FontStyle.Bold, TextAnchor.MiddleLeft,
                new Vector2(-252f, y + 20), new Vector2(310, 44), Cream);
            valueLabel = AddText(title + "_Valor", panel.transform, "", 28, FontStyle.Bold, TextAnchor.MiddleRight,
                new Vector2(250f, y + 20), new Vector2(120, 44), Cream);

            var go = new GameObject(title + "_Slider", typeof(RectTransform), typeof(Slider));
            go.transform.SetParent(panel.transform, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(0f, y - 21f);
            r.sizeDelta = new Vector2(530, 35);
            var bg = Image("Trilho", go.transform, new Color(0.29f, 0.42f, 0.34f));
            AnchorStretch(bg.rectTransform, Vector2.zero, Vector2.one, new Vector2(0, 10), new Vector2(0, -10));

            var fillArea = new GameObject("AreaPreenchimento", typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            AnchorStretch(fillArea.GetComponent<RectTransform>(), Vector2.zero, Vector2.one,
                new Vector2(12, 10), new Vector2(-12, -10));
            var fill = Image("Preenchido", fillArea.transform, new Color(0.56f, 0.83f, 0.66f));
            AnchorStretch(fill.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var handleArea = new GameObject("AreaPuxador", typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            AnchorStretch(handleArea.GetComponent<RectTransform>(), Vector2.zero, Vector2.one,
                new Vector2(12, 0), new Vector2(-12, 0));
            var handle = Image("Puxador", handleArea.transform, Gold);
            var hr = handle.rectTransform;
            hr.sizeDelta = new Vector2(25, 42);

            var slider = go.GetComponent<Slider>();
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.fillRect = fill.rectTransform;
            slider.handleRect = hr;
            slider.targetGraphic = handle;
            return slider;
        }

        private Toggle FullscreenRow(float y)
        {
            var go = new GameObject("TelaCheia_Alternar", typeof(RectTransform), typeof(Image), typeof(Toggle));
            go.transform.SetParent(panel.transform, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = new Vector2(0f, y);
            r.sizeDelta = new Vector2(560, 70);
            var img = go.GetComponent<Image>();
            img.color = new Color(0.25f, 0.39f, 0.39f, 1f);
            var label = AddText("Nome", go.transform, "Tela cheia", 28, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Vector2(-152, 0), new Vector2(265, 50), Cream);
            label.raycastTarget = false;
            var checkbox = Image("Marcador", go.transform, new Color(0.50f, 0.68f, 0.50f));
            var cr = checkbox.rectTransform;
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0.5f);
            cr.anchoredPosition = new Vector2(160, 0);
            cr.sizeDelta = new Vector2(46, 32);
            var check = Image("Ativo", checkbox.transform, Gold);
            AnchorStretch(check.rectTransform, Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -6));
            fullscreenState = AddText("Estado", go.transform, "", 23, FontStyle.Bold,
                TextAnchor.MiddleCenter, new Vector2(240, 0), new Vector2(90, 50), Cream);
            fullscreenState.raycastTarget = false;
            var toggle = go.GetComponent<Toggle>();
            toggle.targetGraphic = img;
            toggle.graphic = check;
            return toggle;
        }

        private bool ReadFullScreen()
        {
            if (PlayerPrefs.HasKey("SR_V26_Fullscreen")) return PlayerPrefs.GetInt("SR_V26_Fullscreen") == 1;
            if (PlayerPrefs.HasKey("SR_V25_Fullscreen")) return PlayerPrefs.GetInt("SR_V25_Fullscreen") == 1;
#if UNITY_EDITOR
            return false;
#else
            return Screen.fullScreen;
#endif
        }

        private void ChangeFullscreen(bool enabled)
        {
            PlayerPrefs.SetInt("SR_V26_Fullscreen", enabled ? 1 : 0);
            PlayerPrefs.Save();
            ApplyFullscreen(enabled);
            UpdateFullscreenText(enabled);
        }

        private void UpdateFullscreenText(bool enabled)
        {
            if (fullscreenState) fullscreenState.text = enabled ? "ON" : "OFF";
        }

        private void ApplyFullscreen(bool enabled)
        {
#if UNITY_EDITOR
            // Screen.fullScreen cannot fullscreen the standalone Game tab in Editor.
            // Maximizing the GameView is a reliable Editor-specific preview of fullscreen.
            var windows = Resources.FindObjectsOfTypeAll<EditorWindow>();
            foreach (var editorWindow in windows)
                if (editorWindow && editorWindow.GetType().Name == "GameView")
                {
                    editorWindow.maximized = enabled;
                    break;
                }
#else
            if (enabled)
            {
                if (!Screen.fullScreen)
                {
                    windowedWidth = Screen.width;
                    windowedHeight = Screen.height;
                }
                Resolution res = Screen.currentResolution;
                Screen.SetResolution(res.width, res.height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                Screen.SetResolution(Mathf.Max(640, windowedWidth), Mathf.Max(480, windowedHeight), FullScreenMode.Windowed);
            }
#endif
        }

        private void Restart()
        {
            SetOpen(false);
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0) SceneManager.LoadScene(scene.buildIndex);
            else if (Application.CanStreamedLevelBeLoaded(scene.name)) SceneManager.LoadScene(scene.name);
            else Debug.LogWarning("[Menu V26] Cena nao esta em Build Profiles; reinicie manualmente pela Hierarchy. Cena: " + scene.name);
        }

        private void Quit()
        {
            SetOpen(false);
#if UNITY_EDITOR
            Debug.Log("[Menu V26] Sair: simulado no Editor; executavel fecha pelo Application.Quit.");
#else
            Application.Quit();
#endif
        }

        private static Text AddText(string name, Transform parent, string content, int size, FontStyle weight,
            TextAnchor align, Vector2 center, Vector2 dimensions, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = center;
            r.sizeDelta = dimensions;
            Text t = go.GetComponent<Text>();
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = content;
            t.fontSize = size;
            t.fontStyle = weight;
            t.alignment = align;
            t.color = color;
            t.raycastTarget = false;
            return t;
        }

        private void Button(string name, Vector2 center, Vector2 dimensions, Color color, UnityEngine.Events.UnityAction click)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(panel.transform, false);
            var r = go.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = center;
            r.sizeDelta = dimensions;
            var img = go.GetComponent<Image>();
            img.color = color;
            var b = go.GetComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img;
            b.onClick.AddListener(click);
            AddText("Texto", go.transform, name, 26, FontStyle.Bold, TextAnchor.MiddleCenter,
                Vector2.zero, dimensions, Ink);
        }

        private static Image Image(string name, Transform parent, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        private static void AnchorStretch(RectTransform r, Vector2 min, Vector2 max, Vector2 oMin, Vector2 oMax)
        {
            r.anchorMin = min;
            r.anchorMax = max;
            r.offsetMin = oMin;
            r.offsetMax = oMax;
        }

        private static void UpdateLabel(Text label, float value)
        {
            if (label) label.text = Mathf.RoundToInt(value * 100f) + "%";
        }
    }
}
