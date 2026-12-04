using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV27
{
    /// <summary>
    /// HUD em UGUI/Canvas para Scooby. UI apenas: não controla vida, coleta nem interações.
    /// Lê os valores existentes, conserva os scripts de gameplay e aceita eventos explícitos.
    /// Todos os objetos gráficos são reconstruídos em runtime; nada é feito em OnGUI.
    /// </summary>
    [DefaultExecutionOrder(18000)]
    [DisallowMultipleComponent]
    public sealed class SRHUDV27 : MonoBehaviour
    {
        public static SRHUDV27 Instance { get; private set; }
        public static bool IsActive { get { return Instance && Instance.isActiveAndEnabled; } }

        [Header("Fontes e dados")]
        public Font fontOverride;
        public Transform scooby;
        public bool hideLegacyPanels = true;
        public bool readLegacyHud = true;
        public bool showInteractionPrompt = true;
        public int defaultMaxHearts = 10;
        public int defaultRequiredBiscuits = 5;
        public float refreshInterval = 0.20f;

        private Canvas hudCanvas;
        private Texture2D roundedTexture;
        private Sprite roundedSprite;
        private Font hudFont;
        private Text titleLife;
        private Text biscuitsValue;
        private Text objectiveDescription;
        private Image biscuitFill;
        private readonly List<SRHeartGraphicV27> hearts = new List<SRHeartGraphicV27>();
        private CanvasGroup promptGroup;
        private Text promptKey;
        private Text promptText;
        private CanvasGroup notificationGroup;
        private Text notificationText;
        private float notifyUntil;
        private float nextRefresh;
        private float nextLegacyScan;

        private readonly Dictionary<Graphic, bool> legacyGraphics = new Dictionary<Graphic, bool>();
        private readonly Dictionary<Behaviour, bool> legacyTextBehaviours = new Dictionary<Behaviour, bool>();
        private readonly Dictionary<UnityEngine.Object, PromptInfo> prompts = new Dictionary<UnityEngine.Object, PromptInfo>();
        private readonly List<MonoBehaviour> gameScripts = new List<MonoBehaviour>();
        private readonly List<Text> legacyTextSources = new List<Text>();
        private readonly List<MonoBehaviour> tmpTextSources = new List<MonoBehaviour>();
        private float nextSourcesScan;

        private int healthOverride = -1;
        private int maxHealthOverride = -1;
        private int biscuitOverride = -1;
        private int biscuitMaxOverride = -1;
        private bool ballCarried;
        private bool ballUnlocked;
        private bool explicitBallState;

        private struct PromptInfo
        {
            public string key;
            public string action;
            public int priority;
            public float lastSeen;
        }

        private static readonly Color Dark = new Color(0.105f, 0.205f, 0.215f, 0.97f);
        private static readonly Color Mint = new Color(0.49f, 0.76f, 0.62f, 1f);
        private static readonly Color Cream = new Color(0.99f, 0.93f, 0.79f, 1f);
        private static readonly Color Gold = new Color(0.96f, 0.70f, 0.36f, 1f);
        private static readonly Color Muted = new Color(0.58f, 0.69f, 0.63f, 1f);
        private static readonly Color Heart = new Color(0.96f, 0.45f, 0.49f, 1f);

        private void Awake()
        {
            if (Instance && Instance != this)
            {
                enabled = false;
                return;
            }
            Instance = this;
            hudFont = fontOverride ? fontOverride : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            BuildRoundedSprite();
            BuildHUD();
        }

        private void Start()
        {
            RefreshGameComponents();
            if (hideLegacyPanels) HideLegacyUI();
            RefreshNumbers();
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextSourcesScan)
            {
                RefreshGameComponents();
                nextSourcesScan = Time.unscaledTime + 4f;
            }
            if (Time.unscaledTime >= nextRefresh)
            {
                nextRefresh = Time.unscaledTime + Mathf.Clamp(refreshInterval, .07f, 2f);
                RefreshNumbers();
            }
            if (hideLegacyPanels && Time.unscaledTime >= nextLegacyScan)
            {
                HideLegacyUI();
                nextLegacyScan = Time.unscaledTime + 0.85f;
            }
            UpdatePrompts();
            if (notificationGroup)
            {
                float target = Time.unscaledTime < notifyUntil ? 1f : 0f;
                notificationGroup.alpha = Mathf.MoveTowards(notificationGroup.alpha, target, Time.unscaledDeltaTime * 7f);
            }
        }

        private void OnDestroy()
        {
            foreach (var item in legacyGraphics)
                if (item.Key) item.Key.enabled = item.Value;
            foreach (var item in legacyTextBehaviours)
                if (item.Key) item.Key.enabled = item.Value;
            if (roundedSprite) Destroy(roundedSprite);
            if (roundedTexture) Destroy(roundedTexture);
            if (Instance == this) Instance = null;
        }

        public void SetHealth(int value, int maximum)
        {
            healthOverride = Mathf.Max(0, value);
            maxHealthOverride = Mathf.Max(1, maximum);
            RefreshNumbers();
        }

        public void SetBiscuits(int collected, int needed)
        {
            biscuitOverride = Mathf.Max(0, collected);
            biscuitMaxOverride = Mathf.Max(1, needed);
            RefreshNumbers();
        }

        public void SetBallState(bool unlocked, bool carrying)
        {
            explicitBallState = true;
            ballUnlocked = unlocked;
            ballCarried = carrying;
            RefreshNumbers();
        }

        public void ShowPrompt(UnityEngine.Object owner, string key, string action, int priority = 10)
        {
            if (!owner || !showInteractionPrompt) return;
            prompts[owner] = new PromptInfo
            {
                key = string.IsNullOrEmpty(key) ? "G" : key,
                action = string.IsNullOrEmpty(action) ? "Interagir" : action,
                priority = priority,
                lastSeen = Time.unscaledTime
            };
        }

        /// <summary>Para eventos de entrada/saída: permanece visível até HidePrompt.</summary>
        public void ShowPersistentPrompt(UnityEngine.Object owner, string key, string action, int priority = 50)
        {
            if (!owner || !showInteractionPrompt) return;
            prompts[owner] = new PromptInfo
            {
                key = string.IsNullOrEmpty(key) ? "G" : key,
                action = string.IsNullOrEmpty(action) ? "Interagir" : action,
                priority = priority,
                lastSeen = float.PositiveInfinity
            };
        }

        public void HidePrompt(UnityEngine.Object owner)
        {
            if (owner) prompts.Remove(owner);
        }

        public void ShowNotification(string message, float duration = 2f)
        {
            if (notificationText) notificationText.text = message ?? "";
            notifyUntil = Time.unscaledTime + Mathf.Max(0.6f, duration);
        }

        private void UpdatePrompts()
        {
            if (!promptGroup) return;
            float now = Time.unscaledTime;
            var expired = new List<UnityEngine.Object>();
            int chosenPriority = int.MinValue;
            PromptInfo chosen = default(PromptInfo);
            bool found = false;
            foreach (var item in prompts)
            {
                if (!item.Key || now - item.Value.lastSeen > 0.5f)
                {
                    expired.Add(item.Key);
                    continue;
                }
                if (!found || item.Value.priority > chosenPriority)
                {
                    chosen = item.Value;
                    chosenPriority = item.Value.priority;
                    found = true;
                }
            }
            foreach (var item in expired) prompts.Remove(item);
            float target = found && showInteractionPrompt ? 1f : 0f;
            promptGroup.alpha = Mathf.MoveTowards(promptGroup.alpha, target, Time.unscaledDeltaTime * 8f);
            if (found)
            {
                if (promptKey) promptKey.text = chosen.key;
                if (promptText) promptText.text = chosen.action;
            }
        }

        private void RefreshGameComponents()
        {
            gameScripts.Clear();
            legacyTextSources.Clear();
            tmpTextSources.Clear();
            legacyTextSources.AddRange(FindObjectsOfType<Text>(true));
            if (!scooby)
            {
                var found = GameObject.Find("Scooby");
                if (found) scooby = found.transform;
            }
            if (scooby)
                gameScripts.AddRange(scooby.GetComponentsInChildren<MonoBehaviour>(true));
            foreach (var script in FindObjectsOfType<MonoBehaviour>(true))
            {
                if (!script || script is SRHUDV27) continue;
                if (!gameScripts.Contains(script)) gameScripts.Add(script);
                if (script.GetType().FullName == "TMPro.TextMeshProUGUI")
                    tmpTextSources.Add(script);
            }
        }

        private void RefreshNumbers()
        {
            int current = 10, max = Mathf.Max(1, defaultMaxHearts);
            bool life = false;
            if (healthOverride >= 0)
            {
                current = healthOverride;
                max = maxHealthOverride;
                life = true;
            }
            else if (readLegacyHud)
            {
                life = TryReadHudRatio(new[] { "corações", "coracoes", "scooby vida", "vida" }, out current, out max);
                if (!life) life = ReadComponentValues(
                    new[] { "coracoes", "coracoesAtuais", "currentHearts", "vidaAtual", "currentHealth", "health", "vida" },
                    new[] { "coracoesMaximos", "maxHearts", "vidaMaxima", "maxHealth", "maxVida", "maxCoracoes" },
                    out current, out max);
            }

            if (titleLife) titleLife.text = "SCOOBY";
            for (int i = 0; i < hearts.Count; i++)
            {
                hearts[i].gameObject.SetActive(i < Mathf.Min(max, 10));
                hearts[i].Filled = i < current;
                hearts[i].color = i < current ? Heart : Muted;
            }

            int collected = 0, needed = Mathf.Max(1, defaultRequiredBiscuits);
            bool biscuits = false;
            if (biscuitOverride >= 0)
            {
                collected = biscuitOverride;
                needed = biscuitMaxOverride;
                biscuits = true;
            }
            else if (readLegacyHud)
            {
                biscuits = TryReadHudRatio(new[] { "biscoitos" }, out collected, out needed);
                if (!biscuits) biscuits = ReadComponentValues(
                    new[] { "biscoitosColetados", "biscoitos", "coletados", "cookiesCollected", "collectedCookies" },
                    new[] { "totalBiscoitos", "biscoitosNecessarios", "quantidadeBiscoitos", "requiredCookies" },
                    out collected, out needed);
            }

            // Um HUD legado pode publicar 0/0 antes de a fase carregar. Nao
            // interpretar isso como objetivo concluido / bolinha liberada.
            if (needed <= 0 || needed > 100) needed = Mathf.Max(1, defaultRequiredBiscuits);
            collected = Mathf.Clamp(collected, 0, needed);
            if (biscuitsValue) biscuitsValue.text = "BISCOITOS  " + collected + " / " + needed;
            if (biscuitFill) biscuitFill.fillAmount = Mathf.Clamp01(collected / (float)Mathf.Max(needed, 1));
            if (objectiveDescription)
            {
                objectiveDescription.text = explicitBallState && ballCarried
                    ? "Leve a bolinha de volta para a casinha"
                    : (explicitBallState && ballUnlocked || collected >= needed)
                    ? "Pegue a bolinha e volte para a casinha"
                    : "Encontre todos para liberar a bolinha";
            }
        }

        private bool TryReadHudRatio(string[] markers, out int value, out int maximum)
        {
            value = maximum = 0;
            foreach (var source in legacyTextSources)
            {
                if (!source || source.transform.IsChildOf(transform)) continue;
                if (TryExtract(source.text, markers, out value, out maximum)) return true;
            }
            // TextMeshProUGUI e lido por reflexao, sem dependencia obrigatoria do pacote TMP.
            foreach (var component in tmpTextSources)
            {
                if (!component || component.transform.IsChildOf(transform)) continue;
                try
                {
                    var prop = component.GetType().GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
                    if (prop != null && TryExtract(prop.GetValue(component, null) as string, markers, out value, out maximum)) return true;
                }
                catch { }
            }
            return false;
        }

        private static bool TryExtract(string text, string[] markers, out int value, out int maximum)
        {
            value = maximum = 0;
            if (string.IsNullOrEmpty(text)) return false;
            bool match = false;
            foreach (string marker in markers)
                if (text.IndexOf(marker, StringComparison.OrdinalIgnoreCase) >= 0) { match = true; break; }
            if (!match) return false;
            var ratio = Regex.Match(text, @"(\d+)\s*/\s*(\d+)");
            return ratio.Success && int.TryParse(ratio.Groups[1].Value, out value)
                   && int.TryParse(ratio.Groups[2].Value, out maximum)
                   && maximum > 0 && maximum <= 100;
        }

        private bool ReadComponentValues(string[] currentNames, string[] maxNames, out int value, out int maximum)
        {
            value = maximum = 0;
            if (gameScripts.Count == 0) RefreshGameComponents();
            foreach (var script in gameScripts)
            {
                if (!script || script is SRHUDV27 || script.GetType().FullName.StartsWith("SausageRun3D.InGameV26.SRCompactHud")) continue;
                int c, m;
                if (!ReadNumber(script, currentNames, out c) || !ReadNumber(script, maxNames, out m)) continue;
                if (m < 1 || m > 100 || c < 0 || c > m) continue;
                value = c;
                maximum = m;
                return true;
            }
            return false;
        }

        private static bool ReadNumber(MonoBehaviour owner, string[] names, out int result)
        {
            result = 0;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            Type type = owner.GetType();
            foreach (string name in names)
            {
                try
                {
                    var f = type.GetField(name, flags);
                    if (f != null && (f.FieldType == typeof(int) || f.FieldType == typeof(byte)))
                    {
                        result = Convert.ToInt32(f.GetValue(owner));
                        return true;
                    }
                    var p = type.GetProperty(name, flags);
                    if (p != null && p.CanRead && (p.PropertyType == typeof(int) || p.PropertyType == typeof(byte)))
                    {
                        result = Convert.ToInt32(p.GetValue(owner, null));
                        return true;
                    }
                }
                catch { }
            }
            return false;
        }

        private void HideLegacyUI()
        {
            foreach (var t in FindObjectsOfType<Text>(true))
            {
                if (!t || t.transform.IsChildOf(transform) || !t.enabled) continue;
                var ownerCanvas = t.GetComponentInParent<Canvas>();
                if (!ownerCanvas || ownerCanvas.renderMode == RenderMode.WorldSpace) continue;
                if (!IsOldOverlay(t.text)) continue;
                SaveAndHideGraphic(t);
                HideBackground(t.transform);
            }
            foreach (var behaviour in FindObjectsOfType<MonoBehaviour>(true))
            {
                if (!behaviour || behaviour.transform.IsChildOf(transform) || !behaviour.enabled ||
                    behaviour.GetType().FullName != "TMPro.TextMeshProUGUI") continue;
                var ownerCanvas = behaviour.GetComponentInParent<Canvas>();
                if (!ownerCanvas || ownerCanvas.renderMode == RenderMode.WorldSpace) continue;
                try
                {
                    var prop = behaviour.GetType().GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
                    if (prop == null || !IsOldOverlay(prop.GetValue(behaviour, null) as string)) continue;
                    if (!legacyTextBehaviours.ContainsKey(behaviour)) legacyTextBehaviours.Add(behaviour, true);
                    behaviour.enabled = false;
                    HideBackground(behaviour.transform);
                }
                catch { }
            }
        }

        private static bool IsOldOverlay(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string s = text.Trim().ToLowerInvariant();
            return s.Contains("biscoitos") || s.Contains("coracoes") || s.Contains("corações") ||
                   s.Contains("scooby vida") || s.Contains("comer / beber") ||
                   s.Contains("g - agarrar") || s.Contains("g - interagir") ||
                   s.Contains("aguardando entrada") || s.Contains("[63 mouse]") ||
                   s.Contains("yaw=") || s.Contains("pitch=") ||
                   s.Contains("janela:") || s.Contains("teste de anima") ||
                   s.Contains("somente visual") || s.Contains("bau=nao") || s.Contains("baú=não");
        }

        private void SaveAndHideGraphic(Graphic item)
        {
            if (!item || !item.enabled) return;
            if (!legacyGraphics.ContainsKey(item)) legacyGraphics.Add(item, true);
            item.enabled = false;
        }

        private void HideBackground(Transform source)
        {
            Transform t = source.parent;
            for (int depth = 0; depth < 3 && t; depth++, t = t.parent)
            {
                if (t.GetComponentInChildren<Button>(true) != null) return;
                int count = t.GetComponentsInChildren<Text>(true).Length;
                if (count > 6) return;
                var bg = t.GetComponent<Image>();
                if (bg)
                {
                    SaveAndHideGraphic(bg);
                    return;
                }
            }
        }

        private void BuildRoundedSprite()
        {
            const int size = 96;
            roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            roundedTexture.name = "SR_V27_Rounded_UI";
            roundedTexture.filterMode = FilterMode.Bilinear;
            roundedTexture.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color32[size * size];
            const float radius = 18f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Max(18f - x, x - (size - 19f));
                    float cy = Mathf.Max(18f - y, y - (size - 19f));
                    float d = Mathf.Sqrt(Mathf.Max(0, cx) * Mathf.Max(0, cx) + Mathf.Max(0, cy) * Mathf.Max(0, cy));
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt((radius - d + 1f) * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            roundedTexture.SetPixels32(pixels);
            roundedTexture.Apply();
            roundedSprite = Sprite.Create(roundedTexture, new Rect(0,0,size,size), new Vector2(.5f,.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(24,24,24,24));
        }

        private void BuildHUD()
        {
            GameObject root = new GameObject("Canvas_HUD_V27", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(transform, false);
            hudCanvas = root.GetComponent<Canvas>();
            hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            hudCanvas.sortingOrder = 28000;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = 0.5f;

            Transform life = Card("CartaoVida", root.transform, new Vector2(0f, 1f),
                new Vector2(236f, -79f), new Vector2(418f, 106f), Dark);
            titleLife = Label("NomeScooby", life, "SCOOBY", 24, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Vector2(0f, 31f), new Vector2(340f, 32f), Cream);
            for (int i = 0; i < 10; i++)
            {
                GameObject go = new GameObject("Coracao_" + (i+1), typeof(RectTransform), typeof(CanvasRenderer), typeof(SRHeartGraphicV27));
                go.transform.SetParent(life, false);
                var r = go.GetComponent<RectTransform>();
                r.anchorMin = r.anchorMax = new Vector2(.5f, .5f);
                r.anchoredPosition = new Vector2(-173f + i * 38.5f, -19f);
                r.sizeDelta = new Vector2(34f, 33f);
                var h = go.GetComponent<SRHeartGraphicV27>();
                h.raycastTarget = false;
                h.color = Heart;
                hearts.Add(h);
            }

            Transform objective = Card("CartaoObjetivo", root.transform, new Vector2(.5f, 1f),
                new Vector2(0, -83f), new Vector2(540f, 114f), Dark);
            biscuitsValue = Label("Biscoitos", objective, "BISCOITOS  0 / 5", 30,
                FontStyle.Bold, TextAnchor.MiddleCenter, new Vector2(0, 22), new Vector2(490, 43), Cream);
            objectiveDescription = Label("ProximoPasso", objective, "Encontre todos para liberar a bolinha", 19,
                FontStyle.Normal, TextAnchor.MiddleCenter, new Vector2(0, -19), new Vector2(490, 33), Cream);
            var progressBack = CreateImage("ProgressoFundo", objective, Muted, new Vector2(0,-44f), new Vector2(452, 8));
            biscuitFill = CreateImage("ProgressoBiscoitos", progressBack.transform, Gold, Vector2.zero, new Vector2(452,8));
            biscuitFill.type = Image.Type.Filled;
            biscuitFill.fillMethod = Image.FillMethod.Horizontal;
            biscuitFill.fillOrigin = 0;
            biscuitFill.fillAmount = 0f;

            Transform prompt = Card("AvisoInteracao", root.transform, new Vector2(.5f, 0f),
                new Vector2(0, 84f), new Vector2(445f, 68f), Dark);
            // V27.4: ocultar a moldura EXTERNA tambem; antes so o fundo sumia.
            promptGroup = prompt.parent.gameObject.AddComponent<CanvasGroup>();
            promptGroup.alpha = 0f;
            promptGroup.blocksRaycasts = false;
            promptGroup.interactable = false;
            Transform key = Card("Tecla", prompt, new Vector2(.5f,.5f),
                new Vector2(-170,0), new Vector2(53,47), Gold);
            promptKey = Label("LegendaTecla", key, "G", 26, FontStyle.Bold, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(53,45), Dark);
            promptText = Label("NomeInteracao", prompt, "Interagir", 26, FontStyle.Bold,
                TextAnchor.MiddleLeft, new Vector2(42,0), new Vector2(335,58), Cream);

            Transform note = Card("Notificacao", root.transform, new Vector2(.5f,0f),
                new Vector2(0,162f), new Vector2(520,54), Dark);
            // V27.4: impedir que a borda laranja fique visivel sem notificacao.
            notificationGroup = note.parent.gameObject.AddComponent<CanvasGroup>();
            notificationGroup.alpha = 0;
            notificationGroup.blocksRaycasts = false;
            notificationText = Label("NotificacaoTexto", note, "", 22, FontStyle.Bold,
                TextAnchor.MiddleCenter, Vector2.zero, new Vector2(495,46), Cream);
        }

        private Transform Card(string name, Transform parent, Vector2 anchor,
            Vector2 anchoredPosition, Vector2 dimensions, Color inner)
        {
            Image border = CreateImage(name, parent, Gold, anchoredPosition, dimensions, anchor);
            Image background = CreateImage("Interior", border.transform, inner, Vector2.zero,
                dimensions - new Vector2(4f, 4f));
            background.raycastTarget = false;
            border.raycastTarget = false;
            return background.transform;
        }

        private Image CreateImage(string name, Transform parent, Color color, Vector2 position, Vector2 size, Vector2? anchor = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor ?? new Vector2(.5f,.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.sprite = roundedSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private Text Label(string name, Transform parent, string text, int size, FontStyle style,
            TextAnchor align, Vector2 pos, Vector2 dimensions, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(.5f,.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = dimensions;
            var label = go.GetComponent<Text>();
            label.font = hudFont;
            label.text = text;
            label.fontSize = size;
            label.fontStyle = style;
            label.alignment = align;
            label.color = color;
            label.resizeTextForBestFit = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            label.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(.01f,.04f,.04f,.75f);
            shadow.effectDistance = new Vector2(1f,-1f);
            return label;
        }
    }
}
