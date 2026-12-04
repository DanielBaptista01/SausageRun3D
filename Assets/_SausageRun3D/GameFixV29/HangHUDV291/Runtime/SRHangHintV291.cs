using System;
using System.Reflection;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.GameFixV29
{
    /// <summary>
    /// Apenas apresenta dicas do sistema ScoobyPendurar: nao altera o input, a animacao
    /// nem a logica de escalada. Usa a HUD V27 existente para o aviso de preparacao.
    /// Monta uma placa UGUI independente somente durante o estado de pendurado.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(24000)] // executa depois de SRGameplayFeedbackV29 (20500)
    public sealed class SRHangHintV291 : MonoBehaviour
    {
        [Header("Objetos ja presentes na cena")]
        public MonoBehaviour gameplayFeedbackV29;
        public MonoBehaviour hangController;
        public MonoBehaviour hudV27;
        public Animator scoobyAnimator;

        [Header("Configuracao de estado")]
        [Tooltip("Opcional: nome EXATO de um bool de ScoobyPendurar, por exemplo 'estaPendurado'.")]
        public string hangingStateMember = "";
        [Tooltip("Se a classe nao expuser estado, ler clips de animacao Hang/Pendurar como alternativa.")]
        public bool detectAnimatorHangClips = true;
        [Tooltip("Apenas descricao de teclas na HUD: NAO muda controles de ScoobyPendurar.")]
        public bool showPreHangPrompt = true;

        [Header("V29.2 - Range exato da interacao (visual, sem mudar gameplay)")]
        [Tooltip("Bool do ScoobyPendurar que representa o momento exato em que a acao e possivel.")]
        public string canHangMember = "";
        [Tooltip("Se configurado, usa o alcance numerico original para restringir o prompt.")]
        public string realHangRangeMember = "";
        [Tooltip("SEM flag real nem callback, o aviso fica oculto. Mais seguro que exibir longe.")]
        public bool requireActualCanHang = true;
        [Tooltip("Desativado por padrao: proximidade de BordaPenduravel nao prova que Q funciona.")]
        public bool allowGeometryFallback = true;
        [Range(0.15f, 1.2f)] public float geometryRange = 0.35f;
        [Tooltip("Opcional: alem do flag real, exige um marcador a distancia 3D valida. Use so se os marcadores sao exatos.")]
        public bool requireMarkerAlongWithFlag = false;
        [Tooltip("V29.4: quando nao existe bool/callback de disponibilidade, permite mostrar ESPACO+Q ao encostar em marcador de borda a distancia curta. Aproximacao NAO equivale ao estado exato do script.")]
        public bool enableCloseLedgeRecovery = true;
        [Tooltip("Marcadores BordaPenduravel presentes na cena; usados somente no fallback opcional.")]
        public List<Transform> ledgeMarkers = new List<Transform>();

        [Header("Controles exibidos ENQUANTO pendurado (editar conforme gameplay real)")]
        public string sidewaysKeys = "A / D";
        public string sidewaysAction = "Mover pela borda";
        public string climbKeys = "W";
        public string climbAction = "Subir";
        public string descendKeys = "S";
        public string descendAction = "Descer / soltar";
        [Tooltip("Apenas HUD: confirma que ESPACO e a tecla usada pelo gameplay para saltar entre bordas.")]
        public string jumpKeys = "ESPAÇO";
        public string jumpAction = "Pular para outra borda";

        [Header("Aparencia")]
        public int sortingOrder = 28010;
        public Font fontOverride;
        [Range(0.08f, 0.5f)] public float transitionDuration = 0.15f;
        [Header("V29.3 - Realce quando pendurar esta DISPONIVEL")]
        public bool pulseReadyHangPrompt = true;
        [Range(0.5f, 4f)] public float pulseFrequency = 1.65f;
        [Range(0f, 0.045f)] public float pulseScale = 0.016f;

        [NonSerialized] public bool isHanging;
        [NonSerialized] public bool promptVisible;
        [NonSerialized] public string detectionSource = "Nao detectado";
        [NonSerialized] public string eligibilitySource = "Nao verificado";
        [NonSerialized] public float closestLedgeDistance = float.PositiveInfinity;

        private Canvas canvas;
        private CanvasGroup panelGroup;
        private CanvasGroup preHangGroup;
        private Text[] controlKeys = new Text[4];
        private Text[] controlActions = new Text[4];
        private Image preHangBorder;
        private Image preHangBadge;
        private RectTransform preHangRect;
        private Font font;
        private Sprite roundedSprite;
        private Texture2D roundedTexture;
        private MethodInfo hidePromptMethod;
        private bool stateFromCallback;
        private bool callbackIsAuthoritative;
        private float nextLookup;
        private float previewUntil;
        private bool callbackCanHang;
        private bool callbackCanHangActive;
        private Transform scooby;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] CanHangNames =
        {
            "podePendurar", "PodePendurar", "podeSePendurar", "podeAgarrarBorda",
            "bordaDisponivel", "pertoDaBorda", "canHang", "CanHang", "canGrabLedge", "CanGrabLedge"
        };
        private static readonly string[] HangRangeNames =
        {
            "distanciaPendurar", "alcancePendurar", "distanciaBorda", "alcanceBorda",
            "hangRange", "ledgeGrabDistance", "hangDistance", "ledgeRange", "alcanceMaximo"
        };
        private static readonly string[] HangingStateNames =
        {
            "estaPendurado", "estaPendurada", "isHanging", "IsHanging", "pendurado", "Pendurado",
            "emPendurar", "agarradoNaBorda", "isGrabbingLedge", "isLedgeHanging",
            "penduradoAtual", "estadoPendurado", "penduradaNaBorda"
        };
        private static readonly Color Panel = new Color(0.105f, 0.19f, 0.19f, 0.96f);
        private static readonly Color Gold = new Color(0.97f, 0.68f, 0.32f, 1f);
        private static readonly Color Cream = new Color(0.99f, 0.93f, 0.80f, 1f);
        private static readonly Color Accent = new Color(0.50f, 0.75f, 0.63f, 1f);
        private static readonly Color ReadyMint = new Color(0.47f, 0.94f, 0.70f, 1f);

        private void Awake()
        {
            font = fontOverride ? fontOverride : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            CreateRoundedSprite();
            CreateCanvas();
            LocateSources();
            ShowPanel(false, true);
            ShowPreHang(false, true);
        }

        private void LateUpdate()
        {
            if (Time.unscaledTime >= nextLookup)
            {
                if (!gameplayFeedbackV29 || !hangController || !hudV27 || !scoobyAnimator)
                    LocateSources();
                nextLookup = Time.unscaledTime + 2f;
            }

            isHanging = ReadHangingState();
            bool show = isHanging && Time.timeScale > 0f;
            ShowPanel(show, false);

            // Nao usa V29.hangPromptActive: aquele estado inclui um fallback de raio
            // que pode anunciar pendurar sem o ScoobyPendurar realmente permitir a acao.
            bool canHangNow = !show && showPreHangPrompt && Time.timeScale > 0f &&
                              (Time.unscaledTime < previewUntil || CanOfferHangNow());
            promptVisible = canHangNow;
            ShowPreHang(canHangNow, false);

            // A V29 publica um prompt antigo "Q" mesmo quando esta HUD nao deve abrir.
            // Remove SOMENTE o aviso pertencente a V29 a cada frame, sem tocar em G.
            if (gameplayFeedbackV29) CallHidePrompt(gameplayFeedbackV29);
        }

        /// <summary>
        /// Hook opcional para o script ScoobyPendurar chamar ao entrar/sair do estado.
        /// O HUD sera preciso mesmo se o script nao possuir um bool publico de estado.
        /// </summary>
        public void ReportHanging(bool hanging)
        {
            callbackIsAuthoritative = true;
            stateFromCallback = hanging;
        }
        public void OnHangStarted() { ReportHanging(true); }
        public void OnHangStopped() { ReportHanging(false); }
        public void ResumeAutomaticDetection() { callbackIsAuthoritative = false; }

        // API para scripts que possuem eventos reais de entrada/saida do range.
        // Chame ReportHangAvailability(true) quando o comando estiver permitido,
        // ReportHangAvailability(false) quando deixar de estar; sem simular input.
        public void ReportHangAvailability(bool available)
        {
            callbackCanHangActive = true;
            callbackCanHang = available;
        }
        public void ResumeAutomaticEligibility() { callbackCanHangActive = false; }
        /// <summary>PREVIA VISUAL no Editor/Play, nao altera o estado de pendurar.</summary>
        public void PreviewPromptForSeconds(float seconds = 2f)
        {
            previewUntil = Time.unscaledTime + Mathf.Clamp(seconds, 0.2f, 5f);
            eligibilitySource = "PREVIA VISUAL MANUAL (nao comprova alcance)";
        }

        private bool CanOfferHangNow()
        {
            if (!hangController || !hangController.isActiveAndEnabled)
            { eligibilitySource = "ScoobyPendurar ausente/desabilitado"; return false; }
            bool canHang = false;
            bool hasExact = false;
            if (callbackCanHangActive)
            {
                canHang = callbackCanHang;
                hasExact = true;
                eligibilitySource = "Callback exato do gameplay";
            }
            else if (!string.IsNullOrWhiteSpace(canHangMember))
            {
                hasExact = TryGetBool(hangController, canHangMember.Trim(), out canHang);
                eligibilitySource = hasExact ? "Bool: " + canHangMember : "Bool configurado inexistente: " + canHangMember;
            }
            else
            {
                foreach (var name in CanHangNames)
                    if (TryGetBool(hangController, name, out canHang))
                    {
                        hasExact = true;
                        eligibilitySource = "Bool ScoobyPendurar: " + name;
                        break;
                    }
                if (!hasExact) eligibilitySource = "ScoobyPendurar sem flag reconhecivel";
            }
            if (!hasExact && gameplayFeedbackV29)
            {
                // O gameplay tambem pode publicar uma permissao EXPLICITA via
                // SRGameplayFeedbackV29.SetHangAvailable(true). Este evento tem prazo
                // proprio e NAO depende da proximidade aproximada dos marcadores.
                bool manualAllowed;
                float until;
                if (TryGetBool(gameplayFeedbackV29, "manualHangAllowed", out manualAllowed) &&
                    TryGetDistance(gameplayFeedbackV29, "manualHangUntil", out until) &&
                    manualAllowed && Time.unscaledTime < until)
                {
                    hasExact = true;
                    canHang = true;
                    eligibilitySource = "Evento explicito V29.SetHangAvailable";
                }
            }
            if (hasExact)
            {
                if (!canHang) return false;
                if (requireMarkerAlongWithFlag) return IsNearRealLedge();
                return true; // Estado do gameplay prevalece; nao inventa alcance pela camera.
            }
            if (requireActualCanHang && !allowGeometryFallback && !enableCloseLedgeRecovery) return false;
            if (!allowGeometryFallback && !enableCloseLedgeRecovery) return false;
            eligibilitySource = "Fallback V29.5: distancia 3D reduzida + alcanceMaximo da borda (aproximado)";
            return IsNearRealLedge();
        }

        private bool IsNearRealLedge()
        {
            if (!scooby)
            {
                GameObject player = GameObject.Find("Scooby");
                if (player) scooby = player.transform;
            }
            if (!scooby) return false;
            // V29.5: fallback visual deliberadamente curto. O valor eh TETO,
            // nunca substitui range ou permissao real do ScoobyPendurar.
            float maxDist = Mathf.Clamp(geometryRange, .15f, 1.2f);
            if (!string.IsNullOrWhiteSpace(realHangRangeMember))
            {
                float discovered;
                if (TryGetDistance(hangController, realHangRangeMember, out discovered))
                    maxDist = Mathf.Min(maxDist, discovered);
            }
            else
            {
                foreach (var name in HangRangeNames)
                {
                    float discovered;
                    if (TryGetDistance(hangController, name, out discovered))
                    { maxDist = Mathf.Min(maxDist, discovered); break; }
                }
            }
            Vector3 probe = scooby.position + Vector3.up * .48f;
            closestLedgeDistance = float.PositiveInfinity;
            foreach (var marker in ledgeMarkers)
            {
                if (!marker || !marker.gameObject.activeInHierarchy) continue;
                Collider collider = marker.GetComponent<Collider>();
                if (!collider) collider = marker.GetComponentInChildren<Collider>();
                // Quando o collider da borda e ENORME (malha de piso/parede),
                // ClosestPoint pode retornar zero bem longe da borda verdadeira.
                // Nesse caso usa a posicao real do marcador para nao inundar a tela.
                bool smallMarker = collider && collider.enabled && !collider.isTrigger &&
                                   collider.bounds.size.magnitude < 2.5f;
                Vector3 point = smallMarker ? collider.ClosestPoint(probe) : marker.position;
                float distance = Vector3.Distance(point, probe);
                closestLedgeDistance = Mathf.Min(closestLedgeDistance, distance);

                // BordaPenduravel contem "alcanceMaximo" na cena original.
                // Respeita o limite declarado POR BORDA, sem ampliar o fallback.
                float allowedForMarker = maxDist;
                foreach (MonoBehaviour markerLogic in marker.GetComponents<MonoBehaviour>())
                {
                    if (!markerLogic || markerLogic.GetType().Name != "BordaPenduravel") continue;
                    float markerRange;
                    if (TryGetDistance(markerLogic, "alcanceMaximo", out markerRange))
                        allowedForMarker = Mathf.Min(allowedForMarker, markerRange);
                    float allowedHeightDifference;
                    if (TryGetDistance(markerLogic, "diferencaMaximaDeAltura", out allowedHeightDifference) &&
                        Mathf.Abs(probe.y - point.y) > allowedHeightDifference)
                        allowedForMarker = 0f;
                    break;
                }
                if (distance <= allowedForMarker) return true;
            }
            return false;
        }

        private static bool TryGetDistance(object source, string member, out float result)
        {
            result = 0f;
            if (source == null || string.IsNullOrEmpty(member)) return false;
            try
            {
                Type type = source.GetType();
                object raw = null;
                FieldInfo field = type.GetField(member, Flags);
                if (field != null) raw = field.GetValue(source);
                else
                {
                    PropertyInfo prop = type.GetProperty(member, Flags);
                    if (prop != null && prop.CanRead && prop.GetIndexParameters().Length == 0)
                        raw = prop.GetValue(source, null);
                }
                if (raw is float) result = (float)raw;
                else if (raw is int) result = (int)raw;
                else if (raw is double) result = (float)(double)raw;
                else return false;
                return !float.IsInfinity(result) && !float.IsNaN(result) && result > .01f;
            }
            catch (Exception) { return false; }
        }

        private bool ReadHangingState()
        {
            if (callbackIsAuthoritative)
            {
                detectionSource = "Evento do ScoobyPendurar";
                return stateFromCallback;
            }
            if (hangController)
            {
                bool value;
                if (!string.IsNullOrEmpty(hangingStateMember))
                {
                    if (TryGetBool(hangController, hangingStateMember, out value))
                    {
                        detectionSource = "Campo configurado: " + hangingStateMember;
                        return value;
                    }
                    detectionSource = "Campo de estado nao encontrado: " + hangingStateMember;
                    return false;
                }
                foreach (string name in HangingStateNames)
                {
                    if (TryGetBool(hangController, name, out value))
                    {
                        detectionSource = "Estado ScoobyPendurar: " + name;
                        return value;
                    }
                }
            }
            if (detectAnimatorHangClips && scoobyAnimator && scoobyAnimator.isActiveAndEnabled &&
                scoobyAnimator.runtimeAnimatorController)
            {
                int layers = scoobyAnimator.layerCount;
                for (int layer = 0; layer < layers; layer++)
                {
                    // So confia em estados/clips explicitamente nomeados Hang/Pendurar.
                    // Escalada (Climb) nao significa necessariamente que esta pendurado.
                    AnimatorStateInfo current = scoobyAnimator.GetCurrentAnimatorStateInfo(layer);
                    if (current.IsName("Hang") || current.IsName("Hanging") ||
                        current.IsName("Pendurar") || current.IsName("Pendurado"))
                    {
                        detectionSource = "Animator: estado pendurado";
                        return true;
                    }
                    if (HasHangClip(scoobyAnimator.GetCurrentAnimatorClipInfo(layer)))
                    {
                        detectionSource = "Animator: clip pendurado";
                        return true;
                    }
                    if (scoobyAnimator.IsInTransition(layer) &&
                        HasHangClip(scoobyAnimator.GetNextAnimatorClipInfo(layer)))
                    {
                        detectionSource = "Animator: transicao pendurado";
                        return true;
                    }
                }
            }
            detectionSource = "Estado pendurado nao exposto";
            return false;
        }

        private static bool HasHangClip(AnimatorClipInfo[] clips)
        {
            foreach (AnimatorClipInfo info in clips)
            {
                if (!info.clip) continue;
                string name = info.clip.name.ToLowerInvariant();
                if (name.Contains("pendur") || name.Contains("hang") || name.Contains("ledge_hold"))
                    return true;
            }
            return false;
        }

        private static bool TryGetBool(object source, string member, out bool value)
        {
            value = false;
            if (source == null || string.IsNullOrEmpty(member)) return false;
            Type t = source.GetType();
            FieldInfo field = t.GetField(member, Flags);
            if (field != null && field.FieldType == typeof(bool))
            {
                try { value = (bool)field.GetValue(source); return true; } catch { }
            }
            PropertyInfo prop = t.GetProperty(member, Flags);
            if (prop != null && prop.PropertyType == typeof(bool) && prop.CanRead &&
                prop.GetIndexParameters().Length == 0)
            {
                try { value = (bool)prop.GetValue(source, null); return true; } catch { }
            }
            return false;
        }

        private static bool ReadBoolean(object source, string name, bool fallback)
        {
            bool result;
            return TryGetBool(source, name, out result) ? result : fallback;
        }

        private void LocateSources()
        {
            // Restringe busca a mesma cena do objeto de HUD.
            var all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var candidate in all)
            {
                if (!candidate || candidate.gameObject.scene != gameObject.scene) continue;
                string typeName = candidate.GetType().Name;
                if (!gameplayFeedbackV29 && typeName == "SRGameplayFeedbackV29") gameplayFeedbackV29 = candidate;
                if (!hudV27 && typeName == "SRHUDV27") hudV27 = candidate;
                if (!hangController && typeName == "ScoobyPendurar") hangController = candidate;
            }
            if (!scoobyAnimator && hangController)
                scoobyAnimator = hangController.GetComponentInChildren<Animator>(true);
            if (!scoobyAnimator)
            {
                GameObject scooby = GameObject.Find("Scooby");
                if (scooby) scoobyAnimator = scooby.GetComponentInChildren<Animator>(true);
            }
            if (!scooby)
            {
                GameObject player = GameObject.Find("Scooby");
                if (player) scooby = player.transform;
            }
            if (ledgeMarkers == null) ledgeMarkers = new List<Transform>();
            if (ledgeMarkers.Count == 0)
            {
                foreach (var candidate in all)
                    if (candidate && candidate.gameObject.scene == gameObject.scene &&
                        candidate.GetType().Name == "BordaPenduravel" &&
                        !ledgeMarkers.Contains(candidate.transform)) ledgeMarkers.Add(candidate.transform);
            }
            if (hudV27)
            {
                Type hudType = hudV27.GetType();
                hidePromptMethod = hudType.GetMethod("HidePrompt", Flags, null,
                    new[] {typeof(UnityEngine.Object)}, null);
            }
        }

        private void CallHidePrompt(UnityEngine.Object owner)
        {
            if (!hudV27 || hidePromptMethod == null) return;
            try { hidePromptMethod.Invoke(hudV27, new object[] {owner}); }
            catch (Exception) { }
        }

        private void CreateCanvas()
        {
            var canvasGo = new GameObject("SR_HangingControls_V29_3", typeof(RectTransform), typeof(Canvas),
                typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = sortingOrder;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .5f;
            canvasGo.GetComponent<GraphicRaycaster>().enabled = false;

            Transform pre = AddImage("Pendurar_Borda_Dourada", canvasGo.transform,
                new Vector2(0f, 86f), new Vector2(458f, 72f), Gold);
            RectTransform preRect = (RectTransform)pre;
            preRect.anchorMin = preRect.anchorMax = new Vector2(.5f, 0f);
            preHangRect = preRect;
            preHangBorder = pre.GetComponent<Image>();
            AddImage("Pendurar_Interior", pre, Vector2.zero, new Vector2(452f, 66f), Panel);
            preHangGroup = pre.gameObject.AddComponent<CanvasGroup>();
            preHangGroup.interactable = false;
            preHangGroup.blocksRaycasts = false;
            Transform preKey = AddImage("Teclas_Espaco_Q", pre, new Vector2(-109f, 0f),
                new Vector2(166f, 48f), Gold);
            preHangBadge = preKey.GetComponent<Image>();
            AddLabel("Legenda_Espaco_Q", preKey, "ESPAÇO + Q", 22, FontStyle.Bold,
                Vector2.zero, new Vector2(156f, 46f), Panel);
            AddLabel("Acao_Pendurar", pre, "Pendurar", 26, FontStyle.Bold,
                new Vector2(106f, 0f), new Vector2(200f, 49f), Cream);

            // V29.3: QUATRO comandos na MESMA linha, inclusive ESPACO -> proxima borda.
            // Mantem ancoragem no rodape, sem cobrir coracoes, biscoitos ou Maria.
            Transform border = AddImage("Painel_Horizontal_Borda_Dourada", canvasGo.transform,
                new Vector2(0f, 155f), new Vector2(1128f, 144f), Gold);
            RectTransform borderRect = (RectTransform)border;
            borderRect.anchorMin = borderRect.anchorMax = new Vector2(.5f, 0f);
            AddImage("Painel_Horizontal_Fundo", border, Vector2.zero, new Vector2(1122f, 138f), Panel);
            panelGroup = border.gameObject.AddComponent<CanvasGroup>();
            panelGroup.blocksRaycasts = false;
            panelGroup.interactable = false;
            AddLabel("Titulo", border, "PENDURADO NA BORDA", 23, FontStyle.Bold,
                new Vector2(0f, 43f), new Vector2(1074f, 34f), Cream);
            AddImage("Barra_Menta", border, new Vector2(0f, 22f), new Vector2(1060f, 3f), Accent);
            float[] centers = { -405f, -135f, 135f, 405f };
            for (int i = 0; i < 4; i++)
            {
                float x = centers[i];
                bool isJump = i == 3;
                float badgeWidth = isJump ? 111f : 85f;
                Transform badge = AddImage("Tecla_" + i, border, new Vector2(x - 84f, -22f),
                    new Vector2(badgeWidth, 46f), Gold);
                controlKeys[i] = AddLabel("Texto_Tecla_" + i, badge, "", isJump ? 18 : 21,
                    FontStyle.Bold, Vector2.zero, new Vector2(badgeWidth - 4f, 42f), Panel);
                controlActions[i] = AddLabel("Texto_Acao_" + i, border, "", isJump ? 17 : 18,
                    FontStyle.Bold, new Vector2(x + 54f, -22f), new Vector2(154f, 47f), Cream);
            }
            UpdateControlLabels();
        }

        private void UpdateControlLabels()
        {
            string[] keys = { sidewaysKeys, climbKeys, descendKeys, jumpKeys };
            string[] actions = { sidewaysAction, climbAction, descendAction, jumpAction };
            for (int i = 0; i < 4; i++)
            {
                if (controlKeys[i]) controlKeys[i].text = keys[i];
                if (controlActions[i]) controlActions[i].text = actions[i];
            }
        }

        private static string Format(string keys, string action)
        {
            return string.IsNullOrWhiteSpace(keys) ? action : "[" + keys.Trim() + "]  " + action;
        }

        private void ShowPreHang(bool visible, bool immediate)
        {
            if (!preHangGroup) return;
            float target = visible ? 1f : 0f;
            if (immediate || transitionDuration <= 0f) preHangGroup.alpha = target;
            else preHangGroup.alpha = Mathf.MoveTowards(preHangGroup.alpha, target,
                Time.unscaledDeltaTime / transitionDuration);

            // Nunca anima um prompt fora da condicao de disponibilidade REAL.
            float wave = visible && pulseReadyHangPrompt
                ? (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseFrequency * Mathf.PI * 2f))
                : 0f;
            if (preHangBorder)
                preHangBorder.color = visible ? Color.Lerp(Accent, ReadyMint, 0.32f + wave * .68f) : Gold;
            if (preHangBadge)
                preHangBadge.color = visible ? Color.Lerp(Gold, ReadyMint, .35f + wave * .55f) : Gold;
            if (preHangRect)
                preHangRect.localScale = Vector3.one * (1f + (visible ? pulseScale * wave : 0f));
        }

        private void ShowPanel(bool visible, bool immediate)
        {
            if (!panelGroup) return;
            if (visible) UpdateControlLabels();
            float target = visible ? 1f : 0f;
            if (immediate || transitionDuration <= 0f) panelGroup.alpha = target;
            else panelGroup.alpha = Mathf.MoveTowards(panelGroup.alpha, target,
                Time.unscaledDeltaTime / transitionDuration);
            // O painel continua sem raycasts mesmo quando visivel: nao atrapalha a camera.
        }

        private void CreateRoundedSprite()
        {
            const int dimension = 48;
            const int radius = 11;
            roundedTexture = new Texture2D(dimension, dimension, TextureFormat.RGBA32, false);
            roundedTexture.wrapMode = TextureWrapMode.Clamp;
            roundedTexture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < dimension; y++)
            for (int x = 0; x < dimension; x++)
            {
                float px = Mathf.Clamp(x + .5f, radius, dimension - radius);
                float py = Mathf.Clamp(y + .5f, radius, dimension - radius);
                float dist = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(px, py));
                float alpha = Mathf.Clamp01(radius - dist + .6f);
                roundedTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            roundedTexture.Apply(false);
            roundedSprite = Sprite.Create(roundedTexture, new Rect(0, 0, dimension, dimension),
                new Vector2(.5f, .5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(12f, 12f, 12f, 12f));
        }

        private Transform AddImage(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            Image img = go.GetComponent<Image>();
            img.sprite = roundedSprite;
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return go.transform;
        }

        private Text AddLabel(string name, Transform parent, string content, int fontSize, FontStyle style,
            Vector2 position, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            Text t = go.GetComponent<Text>();
            t.font = font;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.text = content;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            t.raycastTarget = false;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(.01f, .04f, .04f, .65f);
            shadow.effectDistance = new Vector2(1f, -1f);
            return t;
        }

        private void OnDisable()
        {
            if (gameplayFeedbackV29) CallHidePrompt(gameplayFeedbackV29);
            CallHidePrompt(this);
            if (panelGroup) panelGroup.alpha = 0f;
            if (preHangGroup) preHangGroup.alpha = 0f;
            if (preHangRect) preHangRect.localScale = Vector3.one;
        }

        private void OnDestroy()
        {
            if (gameplayFeedbackV29) CallHidePrompt(gameplayFeedbackV29);
            CallHidePrompt(this);
            if (roundedSprite) Destroy(roundedSprite);
            if (roundedTexture) Destroy(roundedTexture);
        }
    }
}
