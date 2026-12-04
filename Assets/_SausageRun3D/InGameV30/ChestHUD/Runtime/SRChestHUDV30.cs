using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV30
{
    /// <summary>
    /// Interface APENAS visual do baú. Não lê input e não executa comandos.
    /// Os componentes SRHUDPromptSourceV27 do baú são desligados pelo instalador
    /// sem tocar no BauTesouroEsconderijo original.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(14000)]
    public sealed class SRChestHUDV30 : MonoBehaviour
    {
        [Header("Referências da fase")]
        public Transform scooby;
        [Tooltip("Componentes BauTesouroEsconderijo existentes na cena")]
        public List<MonoBehaviour> chests = new List<MonoBehaviour>();
        [Tooltip("Somente para reverter fontes de G do baú desativadas pelo instalador")]
        public List<MonoBehaviour> chestPromptSources = new List<MonoBehaviour>();

        [Header("Controles VISUAIS (edite se os comandos originais forem diferentes)")]
        // Campos legados mantidos para nao quebrar a serializacao da HUD V30
        // ja instalada em cenas. Eles NAO sao usados para desenhar o painel.
        [HideInInspector] public string lookLeftKey = "A";
        [HideInInspector] public string lookRightKey = "D";
        [Header("Olhar no bau com o mouse - V30.1")]
        public string lookKey = "MOUSE";
        public string lookText = "Olhar à esquerda / direita";
        public string lidKey = "F";
        public string exitKey = "ESPAÇO";
        [HideInInspector] public string lookLeftText = "Olhar à esquerda";
        [HideInInspector] public string lookRightText = "Olhar à direita";
        public string lidText = "Abrir / fechar tampa";
        public string exitText = "Sair do baú";

        [Header("Detecção sem alterar o jogo")]
        [Tooltip("Prioriza o estado bool lido no script ORIGINAL do baú, se existir")]
        public bool autoDetectFromChestState = true;
        [Tooltip("Se nenhum estado legível existir, permite detectar Scooby dentro do pontoInterior. NÃO substitui evento original.")]
        public bool allowPositionFallback = true;
        [Range(0.18f, 0.7f)] public float nearInteriorThreshold = 0.38f;
        [Tooltip("Oculta somente as instruções OnGUI do BAÚ enquanto Scooby estiver dentro; restaura ao sair")]
        public bool muteOriginalChestInstructionsWhileInside = true;

        [Header("Monitoramento")]
        [SerializeField] private bool isInside;
        [SerializeField] private string lastDetection = "Ainda não avaliado";
        [SerializeField] private string activeChestName = "Nenhum";
        public bool IsInside { get { return isInside; } }
        public string DetectionInfo { get { return lastDetection; } }
        public string ActiveChestName { get { return activeChestName; } }

        private readonly Dictionary<MonoBehaviour, MemberInfo> insideMembers = new Dictionary<MonoBehaviour, MemberInfo>();
        private readonly Dictionary<MonoBehaviour, bool> originalInstructions = new Dictionary<MonoBehaviour, bool>();
        private readonly Dictionary<MonoBehaviour, MemberInfo> instructionMembers = new Dictionary<MonoBehaviour, MemberInfo>();
        private CanvasGroup panelGroup;
        private GameObject runtimeCanvas;
        private bool? manualInside;
        private MonoBehaviour manualChest;
        private float previewUntil;
        private float nextDiscovery;
        private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private void Awake() { Discover(); BuildCanvas(); }
        private void OnEnable() { nextDiscovery = 0f; }
        private void Start() { Discover(); BuildCanvas(); }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextDiscovery)
            {
                nextDiscovery = Time.unscaledTime + 1f;
                Discover();
            }
            MonoBehaviour selected;
            bool inside = DetermineInside(out selected);
            isInside = inside;
            activeChestName = selected ? selected.name : "Nenhum";
            if (!panelGroup) BuildCanvas();
            if (panelGroup)
            {
                bool visible = inside || Time.unscaledTime < previewUntil;
                panelGroup.alpha = visible ? 1f : 0f;
                panelGroup.interactable = false;
                panelGroup.blocksRaycasts = false;
            }
            if (muteOriginalChestInstructionsWhileInside)
                UpdateOriginalChestInstructions(inside, selected);
            else RestoreChestInstructions();
        }

        /// <summary>Integração exata: chamar ao terminar a animação de entrada do baú.</summary>
        public void ReportEnteredChest(MonoBehaviour chest)
        {
            manualInside = true;
            manualChest = chest;
            lastDetection = "EVENTO REAL: ReportEnteredChest";
        }

        /// <summary>Integração exata: chamar quando Scooby sair do baú.</summary>
        public void ReportExitedChest()
        {
            manualInside = false;
            manualChest = null;
            lastDetection = "EVENTO REAL: ReportExitedChest";
        }

        /// <summary>Se uma cena é reiniciada e o controlador foi reconfigurado, volta ao diagnóstico automático.</summary>
        public void ResumeAutomaticDetection() { manualInside = null; manualChest = null; }

        /// <summary>Somente teste VISUAL. Não simula a entrada do Scooby.</summary>
        public void PreviewForSeconds(float seconds = 3f)
        {
            previewUntil = Time.unscaledTime + Mathf.Clamp(seconds, 0.25f, 6f);
        }

        private bool DetermineInside(out MonoBehaviour selected)
        {
            selected = null;
            if (manualInside.HasValue)
            {
                selected = manualInside.Value ? manualChest : null;
                lastDetection = "Evento explícito do baú: " + (manualInside.Value ? "dentro" : "fora");
                return manualInside.Value;
            }

            bool foundReadableState = false;
            if (autoDetectFromChestState)
            {
                foreach (MonoBehaviour chest in chests)
                {
                    if (!chest || !chest.isActiveAndEnabled || !chest.gameObject.activeInHierarchy) continue;
                    bool state;
                    if (!TryGetInsideState(chest, out state)) continue;
                    foundReadableState = true;
                    if (state)
                    {
                        selected = chest;
                        lastDetection = "Estado do BauTesouroEsconderijo (bool original)";
                        return true;
                    }
                }
            }
            if (foundReadableState)
            {
                lastDetection = "Estado original disponível: Scooby fora do baú";
                return false;
            }

            if (allowPositionFallback && scooby)
            {
                foreach (MonoBehaviour chest in chests)
                {
                    if (!chest || !chest.isActiveAndEnabled || !chest.gameObject.activeInHierarchy) continue;
                    Transform anchor = GetTransformMember(chest, "pontoInterior");
                    if (!anchor) continue;
                    // Apenas quando a raiz física se encontra realmente junto ao ponto
                    // interior. Estar na frente do baú NÃO basta.
                    float delta = Vector3.Distance(scooby.position, anchor.position);
                    if (delta <= nearInteriorThreshold)
                    {
                        selected = chest;
                        lastDetection = "Fallback por Scooby no pontoInterior: " + delta.ToString("F3") + "m";
                        return true;
                    }
                    // Algumas versões guardam o corpo na entrada do baú e
                    // deslocam SOMENTE a câmera dos olhos para o interior.
                    // Exige os dois critérios para não ativar ao olhar de fora.
                    Camera viewing = Camera.main;
                    if (viewing && viewing.gameObject.scene == gameObject.scene &&
                        Vector3.Distance(viewing.transform.position, anchor.position) <= nearInteriorThreshold &&
                        delta <= 1.1f)
                    {
                        selected = chest;
                        lastDetection = "Fallback por câmera NO interior + Scooby próximo (aproximado)";
                        return true;
                    }
                }
                lastDetection = "Scooby fora do pontoInterior dos baús";
            }
            else lastDetection = "Sem bool detectado; conecte ReportEnteredChest/ReportExitedChest para estado exato";
            return false;
        }

        private static bool ValidMemberName(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("pode") || n.Contains("permit") || n.Contains("alcance") ||
                n.Contains("entrar") || n.Contains("sair") || n.Contains("tampa") ||
                n.Contains("aberto") || n.Contains("fechad") || n.Contains("automatic") ||
                n.Contains("mostrar") || n.Contains("ocultar") || n.Contains("camera") ||
                n.Contains("maria")) return false;
            return n.Contains("dentro") || n.Contains("inside") || n.Contains("escondido") ||
                n.Contains("escondida") || n.Contains("no_bau") || n.Contains("nobau") ||
                n.Contains("embau") || n.Contains("in_chest") ||
                n.Contains("ischest") || n.Contains("playerhidden");
        }

        private static MemberInfo FindBoolMember(Type t)
        {
            foreach (FieldInfo f in t.GetFields(Flags))
                if (f.FieldType == typeof(bool) && ValidMemberName(f.Name)) return f;
            foreach (PropertyInfo p in t.GetProperties(Flags))
                if (p.PropertyType == typeof(bool) && p.CanRead &&
                    p.GetIndexParameters().Length == 0 && ValidMemberName(p.Name)) return p;
            return null;
        }

        private bool TryGetInsideState(MonoBehaviour chest, out bool value)
        {
            value = false;
            MemberInfo member;
            if (!insideMembers.TryGetValue(chest, out member))
            {
                member = FindBoolMember(chest.GetType());
                insideMembers[chest] = member;
            }
            if (member == null) return false;
            try
            {
                object v = member is FieldInfo ? ((FieldInfo)member).GetValue(chest) :
                    ((PropertyInfo)member).GetValue(chest, null);
                if (v is bool) { value = (bool)v; return true; }
            }
            catch (Exception) { }
            return false;
        }

        private static Transform GetTransformMember(MonoBehaviour chest, string name)
        {
            FieldInfo field = chest.GetType().GetField(name, Flags);
            if (field != null && typeof(Transform).IsAssignableFrom(field.FieldType))
            {
                try { return field.GetValue(chest) as Transform; }
                catch (Exception) { }
            }
            PropertyInfo property = chest.GetType().GetProperty(name, Flags);
            if (property != null && typeof(Transform).IsAssignableFrom(property.PropertyType) &&
                property.CanRead && property.GetIndexParameters().Length == 0)
            {
                try { return property.GetValue(chest, null) as Transform; }
                catch (Exception) { }
            }
            return null;
        }

        private void Discover()
        {
            if (!scooby)
            {
                foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (t.gameObject.scene == gameObject.scene && t.name == "Scooby") { scooby = t; break; }
            }
            foreach (MonoBehaviour b in FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b && b.gameObject.scene == gameObject.scene &&
                    b.GetType().Name == "BauTesouroEsconderijo" && !chests.Contains(b)) chests.Add(b);
            chests.RemoveAll(c => !c);
        }

        private void UpdateOriginalChestInstructions(bool inside, MonoBehaviour selected)
        {
            foreach (MonoBehaviour chest in chests)
            {
                if (!chest) continue;
                MemberInfo m;
                if (!instructionMembers.TryGetValue(chest, out m))
                {
                    m = chest.GetType().GetField("mostrarInstrucoes", Flags);
                    if (m == null) m = chest.GetType().GetProperty("mostrarInstrucoes", Flags);
                    instructionMembers[chest] = m;
                }
                if (m == null) continue;
                bool shouldMute = inside && chest == selected;
                try
                {
                    if (shouldMute)
                    {
                        if (!originalInstructions.ContainsKey(chest))
                        {
                            object old = m is FieldInfo ? ((FieldInfo)m).GetValue(chest) : ((PropertyInfo)m).GetValue(chest, null);
                            if (!(old is bool)) continue;
                            originalInstructions.Add(chest, (bool)old);
                        }
                        SetInstructionMember(chest, m, false);
                    }
                    else if (originalInstructions.ContainsKey(chest))
                    {
                        SetInstructionMember(chest, m, originalInstructions[chest]);
                        originalInstructions.Remove(chest);
                    }
                }
                catch (Exception) { }
            }
        }

        private static void SetInstructionMember(MonoBehaviour chest, MemberInfo m, bool value)
        {
            FieldInfo field = m as FieldInfo;
            if (field != null && field.FieldType == typeof(bool)) field.SetValue(chest, value);
            PropertyInfo prop = m as PropertyInfo;
            if (prop != null && prop.PropertyType == typeof(bool) && prop.CanWrite) prop.SetValue(chest, value, null);
        }

        private void RestoreChestInstructions()
        {
            foreach (var item in originalInstructions)
            {
                if (!item.Key) continue;
                MemberInfo m;
                if (instructionMembers.TryGetValue(item.Key, out m) && m != null)
                {
                    try { SetInstructionMember(item.Key, m, item.Value); }
                    catch (Exception) { }
                }
            }
            originalInstructions.Clear();
        }

        private void OnDisable()
        {
            RestoreChestInstructions();
            if (runtimeCanvas) Destroy(runtimeCanvas);
            runtimeCanvas = null;
            panelGroup = null;
        }

        private void OnDestroy() { RestoreChestInstructions(); }

        private static readonly Color Dark = new Color(.13f, .20f, .19f, .96f);
        private static readonly Color Card = new Color(.19f, .28f, .26f, .99f);
        private static readonly Color Gold = new Color(.96f, .68f, .35f, 1f);
        private static readonly Color Cream = new Color(1f, .94f, .81f, 1f);
        private static readonly Color Mint = new Color(.55f, .83f, .69f, 1f);
        private Font selectedFont;

        private Font LoadFont()
        {
            if (selectedFont) return selectedFont;
            foreach (Text text in FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (text && text.font && text.gameObject.scene == gameObject.scene)
                { selectedFont = text.font; break; }
            if (!selectedFont)
                selectedFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!selectedFont)
                selectedFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Liberation Sans" }, 20);
            return selectedFont;
        }

        private GameObject MakeElement(string label, Transform parent)
        {
            var go = new GameObject(label, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private Image ImageOn(GameObject go, Color color)
        {
            Image img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Text TextOn(GameObject go, string value, int size, Color color, TextAnchor anchor)
        {
            Text text = go.AddComponent<Text>();
            text.font = LoadFont();
            text.text = value;
            text.fontSize = size;
            text.color = color;
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            return text;
        }

        private static void Fill(RectTransform t, float x0 = 0f, float y0 = 0f, float x1 = 0f, float y1 = 0f)
        {
            t.anchorMin = Vector2.zero;
            t.anchorMax = Vector2.one;
            t.offsetMin = new Vector2(x0, y0);
            t.offsetMax = new Vector2(-x1, -y1);
        }

        private void BuildCanvas()
        {
            if (runtimeCanvas || !Application.isPlaying) return;
            runtimeCanvas = MakeElement("SR_BauHUD_V30_Runtime_Overlay", transform);
            Canvas canvas = runtimeCanvas.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 320;
            CanvasScaler scaler = runtimeCanvas.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            runtimeCanvas.AddComponent<GraphicRaycaster>().enabled = false;

            GameObject frame = MakeElement("Painel_Horizontal_Interior_Bau", runtimeCanvas.transform);
            RectTransform outer = (RectTransform)frame.transform;
            outer.anchorMin = new Vector2(.5f, 0f);
            outer.anchorMax = new Vector2(.5f, 0f);
            outer.pivot = new Vector2(.5f, 0f);
            outer.sizeDelta = new Vector2(1140, 138);
            outer.anchoredPosition = new Vector2(0, 26);
            ImageOn(frame, Gold);
            panelGroup = frame.AddComponent<CanvasGroup>();
            panelGroup.alpha = 0f;
            panelGroup.blocksRaycasts = false;
            panelGroup.interactable = false;

            GameObject inner = MakeElement("Painel_VerdeEscuro", frame.transform);
            Fill((RectTransform)inner.transform, 3, 3, 3, 3);
            ImageOn(inner, Dark);

            GameObject header = MakeElement("Cabecalho_DentroDoBau", inner.transform);
            RectTransform headRect = (RectTransform)header.transform;
            headRect.anchorMin = new Vector2(0f, 1f);
            headRect.anchorMax = new Vector2(1f, 1f);
            headRect.pivot = new Vector2(.5f, 1f);
            headRect.anchoredPosition = new Vector2(0, -5);
            headRect.sizeDelta = new Vector2(0, 33);
            TextOn(header, "DENTRO DO BAÚ", 21, Cream, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;

            GameObject rule = MakeElement("Filete_Separador", inner.transform);
            RectTransform line = (RectTransform)rule.transform;
            line.anchorMin = new Vector2(0f, 1f);
            line.anchorMax = new Vector2(1f, 1f);
            line.pivot = new Vector2(.5f, 1f);
            line.anchoredPosition = new Vector2(0, -42);
            line.sizeDelta = new Vector2(-40, 2);
            ImageOn(rule, Mint);

            GameObject controls = MakeElement("Controles_NumaLinha", inner.transform);
            RectTransform controlsRect = (RectTransform)controls.transform;
            controlsRect.anchorMin = new Vector2(0f, 0f);
            controlsRect.anchorMax = new Vector2(1f, 0f);
            controlsRect.pivot = new Vector2(.5f, 0f);
            controlsRect.anchoredPosition = new Vector2(0, 10);
            controlsRect.sizeDelta = new Vector2(-28, 73);
            HorizontalLayoutGroup layout = controls.AddComponent<HorizontalLayoutGroup>();
            layout.padding = new RectOffset(0, 0, 0, 0);
            layout.spacing = 8f;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            // V30.1: olhar para os dois lados usa o movimento do MOUSE, nao A/D.
            // Tres cartoes no mesmo eixo horizontal, sem alterar a camera.
            MakeControl(controls.transform, "OlharMouse", lookKey, lookText);
            MakeControl(controls.transform, "Tampa", lidKey, lidText);
            MakeControl(controls.transform, "Sair", exitKey, exitText);
        }

        private void MakeControl(Transform container, string id, string key, string action)
        {
            GameObject card = MakeElement("Cartao_" + id, container);
            ImageOn(card, Card);
            LayoutElement element = card.AddComponent<LayoutElement>();
            element.flexibleWidth = 1f;
            element.minWidth = 180f;
            RectTransform badge = (RectTransform)MakeElement("Tecla_" + id, card.transform).transform;
            badge.anchorMin = new Vector2(0, .5f);
            badge.anchorMax = new Vector2(0, .5f);
            badge.pivot = new Vector2(0, .5f);
            bool wideKey = id == "Sair" || id == "OlharMouse";
            badge.sizeDelta = new Vector2(id == "OlharMouse" ? 112 : id == "Sair" ? 97 : 68, 46);
            badge.anchoredPosition = new Vector2(9, 0);
            ImageOn(badge.gameObject, Gold);
            TextOn(badge.gameObject.AddTextChild("TextoTecla"), key, wideKey ? 16 : 20,
                Dark, TextAnchor.MiddleCenter).fontStyle = FontStyle.Bold;
            RectTransform actionRect = (RectTransform)MakeElement("Descricao_" + id, card.transform).transform;
            actionRect.anchorMin = new Vector2(0, 0);
            actionRect.anchorMax = new Vector2(1, 1);
            actionRect.offsetMin = new Vector2(id == "OlharMouse" ? 126 : id == "Sair" ? 111 : 81, 3);
            actionRect.offsetMax = new Vector2(-5, -3);
            TextOn(actionRect.gameObject, action, 16, Cream, TextAnchor.MiddleLeft).fontStyle = FontStyle.Bold;
        }
    }

    internal static class SRChestUIBuildV30
    {
        public static GameObject AddTextChild(this GameObject parent, string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(parent.transform, false);
            var rect = child.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return child;
        }
    }
}
