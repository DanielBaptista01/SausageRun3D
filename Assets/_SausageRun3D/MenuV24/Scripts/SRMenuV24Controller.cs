using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace SausageRun3D.MenuV24
{
    /// <summary>
    /// V24 - menu principal isolado. Nao altera sistemas da cena de jogo.
    /// Configuracao ligada por eventos persistentes na cena criada pelo instalador.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SRMenuV24Controller : MonoBehaviour
    {
        private const string MusicKey = "SausageRun.MenuV24.Music";
        private const string SfxKey = "SausageRun.MenuV24.Sfx";
        private const string MasterKey = "SausageRun.MenuV24.Master";
        private const string FullscreenKey = "SausageRun.MenuV24.Fullscreen";

        [Header("Destino (cena incluida no Build Profiles)")]
        public string gameplayScenePath = "";

        [Header("Audio 2D - menu")]
        public AudioSource musicSource;
        public AudioSource ambienceSource;
        public AudioSource interfaceSource;
        public AudioClip menuMusic;
        public AudioClip menuAmbience;
        public AudioClip hoverClip;
        public AudioClip clickClip;
        public AudioClip confirmClip;
        public AudioClip backClip;
        public AudioClip openPanelClip;

        [Header("UI")]
        public CanvasGroup mainPanel;
        public CanvasGroup settingsPanel;
        public CanvasGroup helpPanel;
        public CanvasGroup creditsPanel;
        public CanvasGroup loadingPanel;
        public CanvasGroup fadePanel;
        public Button firstButton;
        public Button backFromSettingsButton;
        public Button backFromHelpButton;
        public Button backFromCreditsButton;
        public Slider musicSlider;
        public Slider sfxSlider;
        public Slider masterSlider;
        public Toggle fullscreenToggle;
        public Text musicPercent;
        public Text sfxPercent;
        public Text masterPercent;
        public Text statusLabel;
        public Text loadingLabel;
        public Image loadingFill;

        private bool loading;
        private string panel = "main";
        private float lastHoverSound = -20f;
        private float sfxVolume = 0.78f;
        private float musicVolume = 0.48f;

        private void Awake()
        {
            Time.timeScale = 1f;
            float globalVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MasterKey, 0.86f));
            musicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 0.48f));
            sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SfxKey, 0.78f));
            AudioListener.volume = globalVolume;
            if (musicSlider) musicSlider.SetValueWithoutNotify(musicVolume);
            if (sfxSlider) sfxSlider.SetValueWithoutNotify(sfxVolume);
            if (masterSlider) masterSlider.SetValueWithoutNotify(globalVolume);
            bool preferFullscreen = PlayerPrefs.GetInt(FullscreenKey, Application.isEditor ? 0 : (Screen.fullScreen ? 1 : 0)) == 1;
            if (fullscreenToggle) fullscreenToggle.SetIsOnWithoutNotify(preferFullscreen);
            // The Editor Game view does not respond to Screen.fullScreen.
            // In player builds use a real display mode; in Editor maximize Game view.
            ApplyFullscreenMode(preferFullscreen, false);
            RefreshNumbers();
            Show("main", false);
            SetGroup(loadingPanel, false);
            if (fadePanel)
            {
                fadePanel.gameObject.SetActive(true);
                fadePanel.alpha = 0f;
                fadePanel.interactable = false;
                fadePanel.blocksRaycasts = false;
            }
            if (musicSource)
            {
                musicSource.playOnAwake = false;
                musicSource.loop = true;
                musicSource.spatialBlend = 0f;
                musicSource.clip = menuMusic;
                musicSource.volume = musicVolume;
            }
            if (ambienceSource)
            {
                ambienceSource.playOnAwake = false;
                ambienceSource.loop = true;
                ambienceSource.spatialBlend = 0f;
                ambienceSource.clip = menuAmbience;
                ambienceSource.volume = 0.22f * musicVolume;
            }
            if (interfaceSource)
            {
                interfaceSource.playOnAwake = false;
                interfaceSource.spatialBlend = 0f;
            }
        }

        private void Start()
        {
            if (musicSource && menuMusic) musicSource.Play();
            if (ambienceSource && menuAmbience) ambienceSource.Play();
            Focus(firstButton);
        }

        private void Update()
        {
            if (loading || panel == "main") return;
            bool cancel = false;
#if ENABLE_LEGACY_INPUT_MANAGER
            cancel |= Input.GetKeyDown(KeyCode.Escape);
#endif
#if ENABLE_INPUT_SYSTEM
            if (UnityEngine.InputSystem.Keyboard.current != null)
                cancel |= UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#endif
            if (cancel) BackToMain();
        }

        private static void SetGroup(CanvasGroup g, bool visible)
        {
            if (!g) return;
            g.gameObject.SetActive(visible);
            g.alpha = visible ? 1f : 0f;
            g.interactable = visible;
            g.blocksRaycasts = visible;
        }

        private void Show(string target, bool sound)
        {
            if (loading) return;
            panel = target;
            SetGroup(mainPanel, target == "main");
            SetGroup(settingsPanel, target == "settings");
            SetGroup(helpPanel, target == "help");
            SetGroup(creditsPanel, target == "story" || target == "credits");
            if (sound) PlaySfx(openPanelClip ? openPanelClip : clickClip);
            switch (target)
            {
                case "settings": Focus(backFromSettingsButton); break;
                case "help": Focus(backFromHelpButton); break;
                case "credits":
                case "story": Focus(backFromCreditsButton); break;
                default: Focus(firstButton); break;
            }
        }

        private static void Focus(Button b)
        {
            if (b && EventSystem.current)
                EventSystem.current.SetSelectedGameObject(b.gameObject);
        }

        private void PlaySfx(AudioClip sound)
        {
            if (sound && interfaceSource) interfaceSource.PlayOneShot(sound, sfxVolume);
        }

        public void Hover()
        {
            if (loading || Time.unscaledTime - lastHoverSound < 0.09f) return;
            lastHoverSound = Time.unscaledTime;
            PlaySfx(hoverClip);
        }

        public void OpenSettings() { Show("settings", true); }
        public void OpenHelp() { Show("help", true); }
        // The serialized field/legacy method names remain for prefab/event compatibility.
        public void OpenCredits() { OpenStory(); }
        public void OpenStory() { Show("story", true); }
        public void BackToMain() { PlaySfx(backClip); Show("main", false); }

        public void SetMusicVolume(float amount)
        {
            musicVolume = Mathf.Clamp01(amount);
            if (musicSource) musicSource.volume = musicVolume;
            if (ambienceSource) ambienceSource.volume = 0.22f * musicVolume;
            PlayerPrefs.SetFloat(MusicKey, musicVolume);
            RefreshNumbers();
        }

        public void SetSfxVolume(float amount)
        {
            sfxVolume = Mathf.Clamp01(amount);
            PlayerPrefs.SetFloat(SfxKey, sfxVolume);
            RefreshNumbers();
        }

        public void SetMasterVolume(float amount)
        {
            AudioListener.volume = Mathf.Clamp01(amount);
            PlayerPrefs.SetFloat(MasterKey, AudioListener.volume);
            RefreshNumbers();
        }

        private int savedWindowWidth;
        private int savedWindowHeight;

        public void SetFullscreen(bool value)
        {
            ApplyFullscreenMode(value, true);
        }

        private void ApplyFullscreenMode(bool enabled, bool savePreference)
        {
            if (savePreference)
            {
                PlayerPrefs.SetInt(FullscreenKey, enabled ? 1 : 0);
                PlayerPrefs.Save();
                PlaySfx(clickClip);
            }
            if (fullscreenToggle && fullscreenToggle.isOn != enabled)
                fullscreenToggle.SetIsOnWithoutNotify(enabled);

#if UNITY_EDITOR
            // Game view in the Editor is NOT an operating-system full-screen player.
            // Maximizing this window provides an immediate, visible editor equivalent.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (!UnityEditor.EditorApplication.isPlaying) return;
                try
                {
                    System.Type t = typeof(UnityEditor.EditorWindow).Assembly.GetType("UnityEditor.GameView");
                    if (t == null) return;
                    UnityEditor.EditorWindow gameView = UnityEditor.EditorWindow.GetWindow(t);
                    if (gameView != null) gameView.maximized = enabled;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[Menu V24.1] Nao foi possivel maximizar Game view: " + e.Message);
                }
            };
#else
            if (enabled)
            {
                if (savedWindowWidth <= 0) savedWindowWidth = Screen.width;
                if (savedWindowHeight <= 0) savedWindowHeight = Screen.height;
                Resolution desktop = Screen.currentResolution;
                Screen.SetResolution(desktop.width, desktop.height, FullScreenMode.FullScreenWindow);
            }
            else
            {
                int width = savedWindowWidth > 0 ? savedWindowWidth : 1280;
                int height = savedWindowHeight > 0 ? savedWindowHeight : 720;
                Screen.SetResolution(width, height, FullScreenMode.Windowed);
            }
#endif
        }

        private void RefreshNumbers()
        {
            if (musicPercent) musicPercent.text = Mathf.RoundToInt(musicVolume * 100f) + "%";
            if (sfxPercent) sfxPercent.text = Mathf.RoundToInt(sfxVolume * 100f) + "%";
            if (masterPercent) masterPercent.text = Mathf.RoundToInt(AudioListener.volume * 100f) + "%";
        }

        public void StartGame()
        {
            if (loading) return;
            if (string.IsNullOrEmpty(gameplayScenePath) || !Application.CanStreamedLevelBeLoaded(gameplayScenePath))
            {
                if (statusLabel) statusLabel.text = "Cena do jogo nao encontrada. Configure-a no instalador V24.";
                PlaySfx(backClip);
                Debug.LogWarning("[Menu V24] Cena indisponivel no Build Profiles: " + gameplayScenePath);
                return;
            }
            PlaySfx(confirmClip);
            StartCoroutine(LoadGameplay());
        }

        private IEnumerator LoadGameplay()
        {
            loading = true;
            if (fadePanel)
            {
                fadePanel.gameObject.SetActive(true);
                fadePanel.blocksRaycasts = true;
                fadePanel.interactable = true;
            }
            float elapsed = 0f;
            float initial = musicSource ? musicSource.volume : 0f;
            while (elapsed < 0.42f)
            {
                elapsed += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(elapsed / 0.42f);
                if (fadePanel) fadePanel.alpha = k;
                if (musicSource) musicSource.volume = initial * (1f - k);
                if (ambienceSource) ambienceSource.volume = 0.22f * musicVolume * (1f - k);
                yield return null;
            }
            SetGroup(loadingPanel, true);
            if (loadingLabel) loadingLabel.text = "Preparando a aventura... 0%";
            if (loadingFill) loadingFill.fillAmount = 0f;
            AsyncOperation op = SceneManager.LoadSceneAsync(gameplayScenePath, LoadSceneMode.Single);
            if (op == null)
            {
                if (loadingLabel) loadingLabel.text = "Nao foi possivel iniciar o jogo.";
                yield break;
            }
            op.allowSceneActivation = false;
            float visibleFor = 0f;
            while (op.progress < 0.9f)
            {
                float progress = Mathf.Clamp01(op.progress / 0.9f);
                if (loadingFill) loadingFill.fillAmount = progress;
                if (loadingLabel) loadingLabel.text = "Preparando a aventura... " + Mathf.RoundToInt(progress * 100f) + "%";
                visibleFor += Time.unscaledDeltaTime;
                yield return null;
            }
            // Keep the loading screen visible long enough to read on fast machines.
            while (visibleFor < 0.75f)
            {
                visibleFor += Time.unscaledDeltaTime;
                yield return null;
            }
            if (loadingFill) loadingFill.fillAmount = 1f;
            if (loadingLabel) loadingLabel.text = "Pronto! Boa aventura!";
            yield return new WaitForSecondsRealtime(0.16f);
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
        }

        public void ExitGame()
        {
            if (loading) return;
            PlaySfx(backClip);
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
