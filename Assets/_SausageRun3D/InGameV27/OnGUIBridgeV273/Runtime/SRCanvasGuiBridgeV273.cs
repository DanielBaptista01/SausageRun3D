using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SausageRun3D.GrabSideV275;
using SausageRun3D.GrabElevationV277;
using SausageRun3D.GameFixV29;

namespace SausageRun3D.VisualOnlyV273
{
    /// <summary>
    /// Apresentador estritamente visual: recebe as mensagens que antes eram desenhadas
    /// por GUI.Box / GUI.Label, sem desenhar nada em OnGUI e sem controlar gameplay.
    /// Nao depende do assembly da HUD V27 nem dos scripts do jogo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SRCanvasGuiBridgeV273 : MonoBehaviour
    {
        public static SRCanvasGuiBridgeV273 Instance { get; private set; }
        public Font fontOverride;
        [Range(14, 26)] public int textSize = 19;
        public float messageLifetime = 0.45f;
        public bool omitDebugText = true;

        private Canvas canvas;
        private Font font;
        private Sprite roundedSprite;
        private Texture2D roundedTexture;
        private readonly Dictionary<string, Entry> entries = new Dictionary<string, Entry>();
        private readonly List<string> expired = new List<string>();
        private Entry activeInteraction;
        private Entry statusTitle;
        private Entry statusSubtitle;
        private int lastVisualFrame;
        private Transform scoobyCache;
        [Tooltip("Maxima distancia 3D para exibir avisos de agarrar migrados de OnGUI.")]
        [Range(0.25f, 3f)] public float grabPromptRange = 1.25f;
        private float nextGrabSourceScan;
        private bool dedicatedGrabSourcePresent;
        private bool HasDedicatedGrabCard()
        {
            if (Time.unscaledTime < nextGrabSourceScan) return dedicatedGrabSourcePresent;
            nextGrabSourceScan = Time.unscaledTime + 1.5f;
            dedicatedGrabSourcePresent = false;
            foreach (var script in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!script || !script.isActiveAndEnabled || script.gameObject.scene != gameObject.scene ||
                    script.GetType().Name != "SRHUDPromptSourceV27") continue;
                try
                {
                    var field = script.GetType().GetField("actionLabel");
                    string action = field == null ? "" : field.GetValue(script) as string;
                    string lower = (action ?? "").ToLowerInvariant();
                    if (lower.Contains("agarrar") || lower.Contains("arrastar"))
                    { dedicatedGrabSourcePresent = true; break; }
                }
                catch (Exception) { }
            }
            return dedicatedGrabSourcePresent;
        }
        private bool BlockHangCard(string content)
        {
            string value = (content ?? "").ToLowerInvariant();
            if (!value.Contains("pendurar") && !value.Contains("pendurado")) return false;
            // O painel dedicado V29.2 controla sozinho este aviso e seu range real.
            var dedicated = GameObject.Find("SR_HangHelp_V29_1");
            return dedicated != null && dedicated.activeInHierarchy;
        }
        private bool BlockGrabCard(string content)
        {
            string c = (content ?? "").ToLowerInvariant();
            if (!c.Contains("agarrar") && !c.Contains("arrastar")) return false;
            // Se ha um aviso V27 dedicado, ele sozinho valida range, altura e flag.
            // Nao deixamos o relay do OnGUI antigo furar esse bloqueio.
            if (HasDedicatedGrabCard()) return true;
            if (!scoobyCache)
            {
                GameObject player = GameObject.Find("Scooby");
                if (player) scoobyCache = player.transform;
            }
            // O relay antigo nao informa qual movel gerou o texto.
            // Portanto apenas mostramos o aviso se houver um movel marcado
            // realmente ao alcance em 3D e ABAIXO da altura dos pes do Scooby.
            return !scoobyCache ||
                   !IsLegacyGrabTouching();
        }
        private bool IsLegacyGrabTouching()
        {
            SRDraggableSurfaceV275 touched;
            float contactGap;
            return scoobyCache && SRGrabPhysicalContactV294.TouchingAnyMovable(scoobyCache,
                       0.045f, out touched, out contactGap) && touched &&
                   SRPromptRangeV292.CanOffer(scoobyCache, touched, grabPromptRange);
        }
        // V27.4: relays de OnGUI podem incluir mensagens extras; exibimos apenas
        // as mais recentes por categoria e nunca caixas vazias/sem texto.

        private sealed class Entry
        {
            public string id;
            public string content;
            public string category;
            public float lastSeen;
            public GameObject gameObject;
            public Text text;
            public RectTransform rect;
        }

        private static readonly Color Teal = new Color(.105f, .21f, .215f, .97f);
        private static readonly Color Creme = new Color(.995f, .945f, .815f, 1f);
        private static readonly Color Gold = new Color(.965f, .69f, .345f, 1f);
        private static readonly Color Mint = new Color(.46f, .76f, .60f, 1f);

        private void Awake()
        {
            if (Instance && Instance != this) { enabled = false; return; }
            Instance = this;
            font = fontOverride ? fontOverride : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CreateRoundedSprite();
            BuildCanvas();
        }

        private void LateUpdate()
        {
            if (!canvas) return;
            expired.Clear();
            foreach (var pair in entries)
            {
                var item = pair.Value;
                if (BlockHangCard(item.content) || BlockGrabCard(item.content))
                {
                    item.lastSeen = -1000f;
                    if (item.gameObject) item.gameObject.SetActive(false);
                }
                if (Time.unscaledTime - item.lastSeen > messageLifetime)
                {
                    if (item.gameObject) item.gameObject.SetActive(false);
                    if (Time.unscaledTime - item.lastSeen > 5f) expired.Add(pair.Key);
                }
            }
            foreach (string key in expired)
            {
                Entry value;
                if (!entries.TryGetValue(key, out value)) continue;
                if (value.gameObject) Destroy(value.gameObject);
                entries.Remove(key);
            }
            LayoutVisibleEntries();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (roundedSprite) Destroy(roundedSprite);
            if (roundedTexture) Destroy(roundedTexture);
        }

        // Usado somente pelas pequenas classes-relay locais inseridas em cada arquivo
        // de origem. Nao usa referencia cruzada entre assemblies.
        public void ReceivePacket(object packet)
        {
            var data = packet as object[];
            if (data == null || data.Length < 4) return;
            string id = data[0] as string;
            string kind = data[1] as string;
            string content = data[2] as string;
            if (string.IsNullOrEmpty(id) || string.IsNullOrWhiteSpace(content)) return;
            if (BlockHangCard(content) || BlockGrabCard(content))
            {
                Entry old;
                if (entries.TryGetValue(id, out old))
                {
                    old.lastSeen = -1000f;
                    if (old.gameObject) old.gameObject.SetActive(false);
                }
                return;
            }
            // Acoes visuais so ficam ativas enquanto o script original as publica.
            // Sem publicacao (interacao indisponivel), o cartao expira. 
            if (omitDebugText && IsDebugOnly(content)) return;

            string category = Categorize(content);
            if (category == "hidden") return;

            Entry entry;
            if (!entries.TryGetValue(id, out entry))
            {
                entry = MakeEntry(id, category);
                entries[id] = entry;
            }
            entry.category = category;
            entry.content = content.Trim();
            entry.lastSeen = Time.unscaledTime;
            if (entry.text) entry.text.text = entry.content;
            if (entry.gameObject && !entry.gameObject.activeSelf) entry.gameObject.SetActive(true);
            lastVisualFrame = Time.frameCount;
        }

        private static string Categorize(string content)
        {
            string s = content.Trim().ToLowerInvariant();
            if (s.Length < 2) return "hidden";
            if (s.Contains("maria") || s.Contains("patrulh") || s.Contains("procurando") || s.Contains("alerta") ||
                s.Contains("evite fazer barulho") || s.Contains("investig")) return "status";
            if (s.Contains("comer") || s.Contains("beber") || s.Contains("agarrar") || s.Contains("arrastar") ||
                s.Contains("morder") || s.Contains("puxar") || s.Contains("empurrar") ||
                s.Contains("soltar") || s.Contains("interacao") || s.Contains("interação") ||
                s.Contains("interagir") || s.Contains("abrir") || s.Contains("fechar") || s.Contains("entrar") ||
                s.Contains("sair do ba") || s.Contains("coletar") || s.Contains("bolinha") || s.Contains("pendurar") ||
                s.StartsWith("[g]") || s.StartsWith("g -") || s.StartsWith("[e]") ||
                s.StartsWith("[f]") || s.StartsWith("[r]") || s.Contains("pressione g") ||
                s.Contains("aperte g") || s.Contains("pressione e") || s.Contains("tecla g")) return "interaction";
            return "message";
        }

        private static bool IsDebugOnly(string content)
        {
            string s = content.ToLowerInvariant();
            return s.Contains("yaw=") || s.Contains("pitch=") || s.Contains("[63 mouse]") ||
                   s.Contains("bau=nao detectado") || s.Contains("baú=não detectado") ||
                   s.Contains("amostras=") || s.Contains("alternancias=") || s.Contains("clip=false") ||
                   s.Contains("frame=") || s.Contains("fps=") || s.Contains("debug:") ||
                   s.Contains("somente visual") || s.Contains("teste de animacoes");
        }

        private void LayoutVisibleEntries()
        {
            // A posicao antiga do IMGUI e ignorada intencionalmente: os elementos
            // ganham posicoes responsivas para nao colidir com coracoes e biscoitos V27.
            var status = new List<Entry>();
            var interactions = new List<Entry>();
            var messages = new List<Entry>();
            float now = Time.unscaledTime;
            foreach (Entry e in entries.Values)
            {
                bool visible = now - e.lastSeen <= messageLifetime;
                if (e.gameObject) e.gameObject.SetActive(visible);
                if (!visible) continue;
                if (e.category == "status") status.Add(e);
                else if (e.category == "interaction") interactions.Add(e);
                else messages.Add(e);
            }
            status.Sort((a, b) =>
            {
                bool am = a.content.IndexOf("maria", StringComparison.OrdinalIgnoreCase) >= 0;
                bool bm = b.content.IndexOf("maria", StringComparison.OrdinalIgnoreCase) >= 0;
                if (am != bm) return am ? -1 : 1;
                return b.lastSeen.CompareTo(a.lastSeen);
            });
            interactions.Sort((a, b) => b.lastSeen.CompareTo(a.lastSeen));
            messages.Sort((a, b) => b.lastSeen.CompareTo(a.lastSeen));

            // Cartao de status unico, no alto a direita: nunca ocupa a area
            // dos coracoes. Reune as duas informacoes curtas da Maria.
            if (status.Count > 0)
            {
                Entry primary = status[0];
                string line = primary.content;
                if (status.Count > 1 && status[1].content != line && line.Length < 85)
                    line += "\n" + status[1].content;
                if (primary.text) primary.text.text = line;
                primary.rect.anchorMin = primary.rect.anchorMax = new Vector2(1f, 1f);
                primary.rect.pivot = new Vector2(1f, 1f);
                primary.rect.anchoredPosition = new Vector2(-24f, -28f);
                primary.rect.sizeDelta = new Vector2(365f, 75f);
            }
            for (int i = 1; i < status.Count; i++)
                if (status[i].gameObject) status[i].gameObject.SetActive(false);
            // Um unico contexto de interacao por vez evita o efeito de caixas sobrepostas.
            bool v27AlreadyShowsPrompt = IsExistingV27PromptVisible();
            for (int i = 0; i < interactions.Count; i++)
            {
                Entry e = interactions[i];
                if (e.gameObject) e.gameObject.SetActive(i == 0 && !v27AlreadyShowsPrompt);
                if (i != 0) continue;
                e.rect.anchorMin = e.rect.anchorMax = new Vector2(.5f, 0f);
                e.rect.pivot = new Vector2(.5f, 0f);
                e.rect.anchoredPosition = new Vector2(0f, 58f);
                e.rect.sizeDelta = new Vector2(445f, 64f);
            }
            for (int i = 0; i < messages.Count; i++)
            {
                Entry e = messages[i];
                // Limite visual para evitar espalhar caixas pela tela.
                if (e.gameObject) e.gameObject.SetActive(i == 0);
                if (i != 0) continue;
                e.rect.anchorMin = e.rect.anchorMax = new Vector2(.5f, .0f);
                e.rect.pivot = new Vector2(.5f, 0f);
                e.rect.anchoredPosition = new Vector2(0f, 118f + i * 60f);
                e.rect.sizeDelta = new Vector2(455f, 55f);
            }
        }

        private static bool IsExistingV27PromptVisible()
        {
            // Se a HUD V27 ja apresenta a mesma interacao, nao coloca outro
            // cartao por cima. O Canvas legado continua como fallback visual.
            CanvasGroup[] groups = FindObjectsOfType<CanvasGroup>(true);
            foreach (CanvasGroup g in groups)
            {
                if (!g || !g.gameObject.activeInHierarchy || g.alpha <= .12f) continue;
                if (g.transform.name == "AvisoInteracao") return true;
                Transform parent = g.transform.parent;
                if (parent && parent.name == "AvisoInteracao") return true;
            }
            return false;
        }

        private Entry MakeEntry(string id, string category)
        {
            GameObject go = new GameObject("CartaoIMGUI_" + id, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            go.transform.SetParent(canvas.transform, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            Image bg = go.GetComponent<Image>();
            bg.color = Teal;
            bg.sprite = roundedSprite;
            bg.type = Image.Type.Sliced;
            bg.raycastTarget = false;
            var line = go.GetComponent<Outline>();
            line.effectColor = Gold;
            line.effectDistance = new Vector2(1.5f, -1.5f);
            GameObject labelGo = new GameObject("Texto", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            labelGo.transform.SetParent(go.transform, false);
            var labelRt = labelGo.GetComponent<RectTransform>();
            labelRt.anchorMin = Vector2.zero;
            labelRt.anchorMax = Vector2.one;
            labelRt.offsetMin = new Vector2(18f, 5f);
            labelRt.offsetMax = new Vector2(-18f, -5f);
            Text text = labelGo.GetComponent<Text>();
            text.font = font;
            text.color = Creme;
            text.fontSize = textSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            var shadow = labelGo.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, .6f);
            shadow.effectDistance = new Vector2(1f, -1f);
            return new Entry { id = id, category = category, gameObject = go, rect = rt, text = text };
        }

        private void BuildCanvas()
        {
            var go = new GameObject("Canvas_Visual_OnGUI_V273", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 26000; // HUD de vida e biscoitos V27 permanece acima (28000).
            CanvasScaler scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600f, 900f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
        }

        private void CreateRoundedSprite()
        {
            const int size = 64;
            roundedTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            roundedTexture.filterMode = FilterMode.Bilinear;
            roundedTexture.wrapMode = TextureWrapMode.Clamp;
            Color32[] data = new Color32[size * size];
            const float radius = 13f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(13f - x, x - (size - 14f));
                float dy = Mathf.Max(13f - y, y - (size - 14f));
                float distance = Mathf.Sqrt(Mathf.Max(0, dx) * Mathf.Max(0, dx) + Mathf.Max(0, dy) * Mathf.Max(0, dy));
                byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt((radius - distance + 1f) * 255f), 0, 255);
                data[y * size + x] = new Color32(255, 255, 255, alpha);
            }
            roundedTexture.SetPixels32(data);
            roundedTexture.Apply();
            roundedSprite = Sprite.Create(roundedTexture, new Rect(0, 0, size, size), new Vector2(.5f,.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(17, 17, 17, 17));
        }
    }
}
