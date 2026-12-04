using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV38
{
    /// <summary>HUD exclusivo da bolinha. NAO captura teclas nem coleta o item.</summary>
    [DisallowMultipleComponent]
    public sealed class SR38BallHUD : MonoBehaviour
    {
        [Header("Referencias existentes")]
        public Transform scooby;
        public MonoBehaviour bolinhaColetavel;
        public Transform bolinhaVisual;
        public SR38VictoryBeacon checkpoint;
        [Tooltip("Opcional: objetivo original de retorno. A V38.6 pode ler bool de posse da bolinha dele.")]
        public MonoBehaviour originalVictoryObjective;

        [Header("Alcance / integracao")]
        [Tooltip("Usa o campo distanciaDeColeta do script original; NAO altera esse valor.")]
        public bool useOriginalPickupDistance = true;
        [Range(.1f, 3f)] public float fallbackPickupDistance = .65f;
        [Range(.05f, 3f)] public float previewDistance = 1.8f;
        [Tooltip("Opcional: campo bool que expressa a permissao REAL da acao no componente original.")]
        public string originalCanCollectBool = "";
        [Tooltip("Quando o valor real esta disponivel, a cor verde usa exclusivamente esse bool.")]
        public bool preferOriginalCanCollect = true;
        public bool requireLineOfSight = true;
        public bool hideIfCollected = true;

        [Header("Estado (somente diagnostico)")]
        public bool isInPickupRange;
        public bool readyGreen;
        public bool ballCollected;
        public float currentDistance;
        public float effectiveRange;
        public string detectionSource = "Aguardando";
        [HideInInspector] public List<MonoBehaviour> disabledOldBallPrompts = new List<MonoBehaviour>();

        private Canvas rootCanvas;
        private GameObject card;
        private Image border, background, keyBackground;
        private Text header, key;
        private float pulse;
        private Font font;
        private Sprite roundedSprite;
        private Texture2D roundedTexture;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] CollectedNames = {
            "coletada", "foiColetada", "estaColetada", "jaColetada", "collected", "isCollected",
            "pegouBolinha", "temBolinha", "bolinhaPega", "bolinhaColetada", "bolaColetada",
            "bolinhaFoiColetada", "pegouABolinha", "jaPegouBolinha", "possuiBolinha",
            "estaComBolinha", "carregandoBolinha", "carregaBolinha", "hasBall", "hasCollectedBall",
            "ballCollected", "isBallCollected", "ballPickedUp", "hasBallInMouth"
        };
        private bool explicitCollected;
        private bool sawActiveBall;
        private float lastReadyAt = -100f;
        private float lastNearBallAt = -100f;
        private float correlatedCarrySeconds;
        private bool motionSampleValid;
        private Vector3 lastBallPosition, lastScoobyPosition;
        [Header("Comprovacao da coleta (diagnostico)")]
        public string collectionEvidence = "Ainda nao confirmada";

        // O jogo original pode chamar o metodo sem precisar referenciar a V38 em um asmdef.
        public void OnBallCollected() { ConfirmCollection("Evento original OnBallCollected"); }
        public void MarkBallCollected() { ConfirmCollection("Evento original MarkBallCollected"); }
        private void ConfirmCollection(string evidence)
        {
            if (explicitCollected) return;
            explicitCollected = true;
            ballCollected = true;
            collectionEvidence = evidence;
            if (checkpoint) checkpoint.SetBallAcquired(true);
            if (card) card.SetActive(false);
        }
        public void ResetBallCollected()
        {
            explicitCollected = false;
            ballCollected = false;
            collectionEvidence = "Ainda nao confirmada";
            sawActiveBall = false;
            lastNearBallAt = -100f;
            lastReadyAt = -100f;
            correlatedCarrySeconds = 0f;
            motionSampleValid = false;
            if (checkpoint) checkpoint.SetBallAcquired(false);
        }

        private bool OriginalConfirmsCollection()
        {
            bool collected;
            if (TryReadBooleanAny(bolinhaColetavel, CollectedNames, out collected) && collected)
            { ConfirmCollection("Booleano da BolinhaColetavel"); return true; }
            if (TryReadBooleanAny(originalVictoryObjective, CollectedNames, out collected) && collected)
            { ConfirmCollection("Booleano do objetivo original de retorno"); return true; }
            return false;
        }

        private void ObserveCarriedMotion()
        {
            if (!bolinhaVisual || !scooby) return;
            Vector3 b = bolinhaVisual.position;
            Vector3 s = scooby.position;
            float distance = Vector3.Distance(b,s);
            if (motionSampleValid)
            {
                Vector3 bDelta = b-lastBallPosition;
                Vector3 sDelta = s-lastScoobyPosition;
                // So confirma se bolinha e personagem andam juntos por alguns frames.
                bool sameMovement = distance < 1.55f && sDelta.magnitude > .006f &&
                    bDelta.magnitude > .006f &&
                    (bDelta-sDelta).magnitude < Mathf.Max(.022f,sDelta.magnitude*.23f);
                correlatedCarrySeconds = sameMovement
                    ? Mathf.Min(1.2f,correlatedCarrySeconds+Time.deltaTime)
                    : Mathf.Max(0f,correlatedCarrySeconds-Time.deltaTime*2f);
                if (correlatedCarrySeconds >= .40f && sawActiveBall)
                    ConfirmCollection("Bolinha acompanhando movimento do Scooby (posse visual)");
            }
            lastBallPosition=b; lastScoobyPosition=s; motionSampleValid=true;
        }

        private void Awake() { MakeHud(); }

        private bool BallVisualAvailable()
        {
            if (!bolinhaVisual || !bolinhaVisual.gameObject.activeInHierarchy) return false;
            // Alguns coletores escondem somente o MeshRenderer e deixam o GameObject vivo.
            Renderer[] found = bolinhaVisual.GetComponentsInChildren<Renderer>(true);
            if (found.Length == 0) return true; // Sem renderer na raiz: nao inventar desaparecimento.
            foreach (Renderer r in found)
                if (r && r.enabled && r.gameObject.activeInHierarchy) return true;
            return false;
        }

        private void Update()
        {
            if (!card) MakeHud();
            if (!checkpoint) checkpoint = GetComponentInChildren<SR38VictoryBeacon>(true);
            if (explicitCollected)
            {
                ballCollected = true;
                if (checkpoint && !checkpoint.ballAcquired) checkpoint.SetBallAcquired(true);
                if (card) card.SetActive(false);
                return;
            }
            // A origem pode desativar/destruir a bolinha no mesmo frame da coleta.
            // Leia primeiro os estados do gameplay, antes de testar renderers/hierarquia.
            if (OriginalConfirmsCollection()) return;
            if (!scooby)
            {
                if (card) card.SetActive(false);
                detectionSource = "Referencia de Scooby nao conectada";
                return;
            }
            if (bolinhaVisual && bolinhaVisual.IsChildOf(scooby))
            {
                ConfirmCollection("Bolinha presa a hierarquia do Scooby");
                return;
            }
            if (!BallVisualAvailable())
            {
                // Uma bolinha que esteve ativa e DESAPARECEU proxima ao Scooby
                // foi coletada. Nao depende de ficar verde no frame exato.
                if (sawActiveBall && Time.time-lastNearBallAt <= 2.2f)
                    ConfirmCollection("Bolinha visivel desativada depois de Scooby se aproximar");
                if (card) card.SetActive(false);
                detectionSource = explicitCollected ? collectionEvidence : "Bolinha inativa/ausente";
                return;
            }
            sawActiveBall = true;

            float distFromScript;
            float pickupRange = fallbackPickupDistance;
            if (useOriginalPickupDistance &&
                TryReadFloat(bolinhaColetavel, "distanciaDeColeta", out distFromScript) && distFromScript > .01f)
                pickupRange = distFromScript;
            effectiveRange = pickupRange;

            Vector3 ballPoint = bolinhaVisual.position;
            Collider ownBallCollider = bolinhaVisual.GetComponent<Collider>();
            if (!ownBallCollider) ownBallCollider = bolinhaVisual.GetComponentInChildren<Collider>();
            if (!ownBallCollider && bolinhaColetavel)
                ownBallCollider = bolinhaColetavel.GetComponentInChildren<Collider>();
            if (ownBallCollider && ownBallCollider.enabled) ballPoint = ownBallCollider.bounds.center;
            currentDistance = Vector3.Distance(scooby.position, ballPoint);
            bool nearby = currentDistance <= pickupRange;
            bool preview = currentDistance <= Mathf.Max(previewDistance, pickupRange);
            // A proximidade serve exclusivamente para validar desaparecimento; a cor
            // verde continua usando a permissao real, distancia e linha de visao.
            if (currentDistance <= Mathf.Max(previewDistance, pickupRange * 1.4f))
                lastNearBallAt = Time.time;

            bool authoritative = false;
            bool foundAuthoritative = preferOriginalCanCollect &&
                !string.IsNullOrWhiteSpace(originalCanCollectBool) &&
                TryReadBoolean(bolinhaColetavel, originalCanCollectBool, out authoritative);
            bool unobstructed = !requireLineOfSight || HasLineOfSight(ballPoint);
            readyGreen = nearby && unobstructed && (!foundAuthoritative || authoritative);
            if (readyGreen) lastReadyAt = Time.time;
            isInPickupRange = nearby;
            detectionSource = foundAuthoritative
                ? "Alcance original + permissao " + originalCanCollectBool
                : "distanciaDeColeta + visibilidade (sem bool exato configurado)";

            // Algumas implementacoes mantem a bola visivel perto da boca sem mudar seu parent.
            // Acompanhar o movimento conjunto evita depender apenas de SetActive(false).
            ObserveCarriedMotion();
            if (explicitCollected) return;
            if (bolinhaColetavel && !bolinhaColetavel.enabled &&
                Time.time-lastNearBallAt <= 2.2f)
            {
                ConfirmCollection("Script de coleta desativado apos aproximacao");
                return;
            }

            if (!card) return;
            bool visible = preview && !ballCollected;
            if (card.activeSelf != visible) card.SetActive(visible);
            if (!visible) return;
            pulse += Time.unscaledDeltaTime * 5f;
            Color gold = new Color(1f, .69f, .34f);
            Color green = new Color(.39f, .94f, .70f);
            Color accent = readyGreen
                ? Color.Lerp(green,Color.white,(.5f+.5f*Mathf.Sin(pulse))*.22f)
                : gold;
            if (border) border.color = accent;
            if (keyBackground) keyBackground.color = accent;
            // O texto nao muda ao entrar no alcance; somente a cor.
            if (header && header.text != "Pegar a bolinha") header.text = "Pegar a bolinha";
            if (key && key.text != "E") key.text = "E";
        }

        private bool HasLineOfSight(Vector3 point)
        {
            Vector3 start = scooby.position + Vector3.up * .28f;
            Vector3 line = point - start;
            float length = line.magnitude;
            if (length < .01f) return true;
            RaycastHit[] hits = Physics.RaycastAll(start, line / length, length, ~0, QueryTriggerInteraction.Ignore);
            foreach (RaycastHit hit in hits)
            {
                if (!hit.collider) continue;
                Transform hitT = hit.collider.transform;
                if (hitT == scooby || hitT.IsChildOf(scooby) || scooby.IsChildOf(hitT) ||
                    hitT == bolinhaVisual || hitT.IsChildOf(bolinhaVisual) || bolinhaVisual.IsChildOf(hitT)) continue;
                if (hit.distance > .07f && hit.distance < length - .07f) return false;
            }
            return true;
        }

        public static bool TryReadFloat(MonoBehaviour component, string name, out float value)
        {
            value = 0f;
            if (!component || string.IsNullOrEmpty(name)) return false;
            Type t = component.GetType();
            try
            {
                var field = t.GetField(name, Flags | BindingFlags.IgnoreCase);
                if (field != null && (field.FieldType == typeof(float) || field.FieldType == typeof(int)))
                { value = Convert.ToSingle(field.GetValue(component)); return true; }
                var property = t.GetProperty(name, Flags | BindingFlags.IgnoreCase);
                if (property != null && property.CanRead && property.GetIndexParameters().Length == 0 &&
                    (property.PropertyType == typeof(float) || property.PropertyType == typeof(int)))
                { value = Convert.ToSingle(property.GetValue(component, null)); return true; }
            }
            catch (Exception) { /* refletir apenas em membros seguros */ }
            return false;
        }

        public static bool TryReadBoolean(MonoBehaviour component, string name, out bool result)
        {
            result = false;
            if (!component || string.IsNullOrEmpty(name)) return false;
            Type t = component.GetType();
            try
            {
                var f = t.GetField(name, Flags | BindingFlags.IgnoreCase);
                if (f != null && f.FieldType == typeof(bool)) { result = (bool)f.GetValue(component); return true; }
                var p = t.GetProperty(name, Flags | BindingFlags.IgnoreCase);
                if (p != null && p.PropertyType == typeof(bool) && p.CanRead && p.GetIndexParameters().Length == 0)
                { result = (bool)p.GetValue(component, null); return true; }
            }
            catch (Exception) { }
            return false;
        }

        private static bool TryReadBooleanAny(MonoBehaviour target, string[] names, out bool value)
        {
            bool found = false;
            bool candidate;
            foreach (string name in names)
                if (TryReadBoolean(target, name, out candidate))
                {
                    found = true;
                    if (candidate) { value = true; return true; }
                }
            value = false;
            return found;
        }

        private void MakeHud()
        {
            if (card) return;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            GameObject canvasGo = new GameObject("SR38_BolinhaCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            rootCanvas = canvasGo.GetComponent<Canvas>();
            rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rootCanvas.overrideSorting = true;
            rootCanvas.sortingOrder = 2000;
            CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1600, 900);
            scaler.matchWidthOrHeight = .5f;
            canvasGo.GetComponent<GraphicRaycaster>().enabled = false;

            card = UiObj("SR38_BolinhaPrompt", canvasGo.transform);
            var r = card.GetComponent<RectTransform>();
            r.anchorMin = r.anchorMax = new Vector2(.5f, 0);
            r.pivot = new Vector2(.5f, 0f);
            r.anchoredPosition = new Vector2(0, 66);
            r.sizeDelta = new Vector2(450, 68);
            border = card.AddComponent<Image>(); border.color = new Color(1f, .69f, .34f);
            border.sprite = Rounded(); border.type = Image.Type.Sliced; border.raycastTarget = false;
            GameObject inner = UiObj("Fundo", card.transform);
            RectTransform ir = inner.GetComponent<RectTransform>();
            ir.anchorMin = Vector2.zero; ir.anchorMax = Vector2.one;
            ir.offsetMin = new Vector2(2,2); ir.offsetMax = new Vector2(-2,-2);
            background = inner.AddComponent<Image>(); background.color = new Color(.14f, .22f, .20f, .96f);
            background.sprite = Rounded(); background.type = Image.Type.Sliced; background.raycastTarget = false;
            GameObject keyGo = UiObj("Indicador", inner.transform);
            RectTransform kr = keyGo.GetComponent<RectTransform>();
            kr.anchorMin = kr.anchorMax = new Vector2(0,.5f); kr.pivot = new Vector2(0,.5f);
            kr.anchoredPosition = new Vector2(15,0); kr.sizeDelta = new Vector2(54,46);
            keyBackground = keyGo.AddComponent<Image>(); keyBackground.sprite = Rounded();
            keyBackground.type = Image.Type.Sliced; keyBackground.raycastTarget = false;
            key = Text("Tecla_E", keyGo.transform, "E", 26, Color.black);
            Stretch(key.rectTransform);
            header = Text("Acao", inner.transform, "Pegar a bolinha", 26, new Color(1f,.93f,.78f), TextAnchor.MiddleLeft);
            RectTransform hr = header.rectTransform;
            hr.anchorMin = hr.anchorMax = new Vector2(0,.5f);
            hr.pivot = new Vector2(0,.5f);
            hr.anchoredPosition = new Vector2(85,0);
            hr.sizeDelta = new Vector2(340,52);
            card.SetActive(false);
        }

        private Sprite Rounded()
        {
            if (roundedSprite) return roundedSprite;
            const int n = 48;
            roundedTexture = new Texture2D(n,n,TextureFormat.ARGB32,false);
            roundedTexture.wrapMode = TextureWrapMode.Clamp;
            roundedTexture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[n*n];
            for(int y=0;y<n;y++) for(int x=0;x<n;x++)
            {
                float a=Mathf.Max(0,Mathf.Abs(x-23.5f)-13.5f);
                float b=Mathf.Max(0,Mathf.Abs(y-23.5f)-13.5f);
                float opacity=Mathf.Clamp01(10f-Mathf.Sqrt(a*a+b*b));
                pixels[y*n+x] = new Color(1,1,1,opacity);
            }
            roundedTexture.SetPixels(pixels);
            roundedTexture.Apply();
            roundedSprite=Sprite.Create(roundedTexture,new Rect(0,0,n,n), new Vector2(.5f,.5f),
                100f,0,SpriteMeshType.FullRect,new Vector4(18,18,18,18));
            return roundedSprite;
        }

        private void OnDestroy()
        {
            if (roundedSprite) Destroy(roundedSprite);
            if (roundedTexture) Destroy(roundedTexture);
        }

        private static GameObject UiObj(string name, Transform parent)
        { var o = new GameObject(name, typeof(RectTransform)); o.transform.SetParent(parent, false); return o; }
        private static void Stretch(RectTransform rect)
        { rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private Text Text(string name, Transform parent, string value, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            GameObject o = UiObj(name,parent);
            Text t = o.AddComponent<Text>(); t.font = font; t.text = value; t.fontSize = size;
            t.fontStyle = FontStyle.Bold; t.color = color; t.alignment = anchor; t.raycastTarget = false;
            return t;
        }
    }
}
