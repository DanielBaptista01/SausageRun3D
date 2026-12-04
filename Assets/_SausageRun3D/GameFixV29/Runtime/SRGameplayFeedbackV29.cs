using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SausageRun3D.GameFixV29
{
    /// <summary>
    /// Ponte apenas de apresentacao e audio. Nao executa coleta, pendurar ou controle do bau.
    /// Prioriza o contador real do desafio e so usa transicoes verificadas como fallback.
    /// </summary>
    [DefaultExecutionOrder(20500)]
    [DisallowMultipleComponent]
    public sealed class SRGameplayFeedbackV29 : MonoBehaviour
    {
        [Serializable]
        public class BiscuitWatch
        {
            public GameObject target;
            [NonSerialized] public bool initialized;
            [NonSerialized] public bool wasPresent;
            [NonSerialized] public bool wasCollected;
            [NonSerialized] public bool wasInteractable;
            [NonSerialized] public bool counted;
            [NonSerialized] public Vector3 lastPosition;
        }

        [Serializable]
        public class LidWatch
        {
            public Transform pivot;
            public MonoBehaviour stateOwner;
            public string stateMember;
            [NonSerialized] public bool initialized;
            [NonSerialized] public Quaternion closedRotation;
            [NonSerialized] public bool lastOpen;
            [NonSerialized] public bool hasFlag;
            [NonSerialized] public bool hadOpened;
        }

        [Header("Referencias da cena")]
        public Transform scooby;
        public MonoBehaviour gameBiscuitsController;
        public string collectedCounterMember;
        public MonoBehaviour hudV27;
        public GameObject ballPickup;
        public MonoBehaviour hangController;
        public MonoBehaviour previousAudioV28;

        [Header("Colecionaveis e tampas")]
        public List<BiscuitWatch> biscuits = new List<BiscuitWatch>();
        public List<LidWatch> lids = new List<LidWatch>();
        [Range(1f, 5f)] public float pickupRange = 3f;
        [Range(1, 30)] public int biscuitsRequired = 5;

        [Header("Sons (eventos reais, nao proximidade)")]
        public AudioClip biscuitClip;
        public AudioClip ballClip;
        public AudioClip lidCloseClip;
        [Range(0f, 1f)] public float soundVolume = 0.8f;
        public bool reportEvents;

        [Header("Q - Pendurar")]
        public bool showHangPrompt = true;
        public bool enableMarkedLedgeFallback = true;
        [Range(.3f, 3f)] public float ledgeRange = 1.5f;
        public List<Transform> hangLedges = new List<Transform>();
        public string canHangBoolMember;

        [NonSerialized] public int publishedBiscuits;
        [NonSerialized] public string sourceOfCount = "Inicializando";
        [NonSerialized] public int cookieSounds;
        [NonSerialized] public int ballSounds;
        [NonSerialized] public int closeSounds;
        [NonSerialized] public bool hangPromptActive;
        [NonSerialized] public string lastEvent = "Nenhum";

        private bool started;
        private bool hasCounter;
        private int previousCounter;
        private int lastPublishedHud = -1;
        private int explicitCookieEvents;
        private float lastBiscuitSoundAt = -99f;
        private float lastBallSoundAt = -99f;
        private float lastCloseSoundAt = -99f;
        private AudioSource effects;
        private bool ballInitialized;
        private bool ballWasPresent;
        private bool ballWasCollected;
        private Vector3 ballLastPosition;
        private bool manualHangAllowed;
        private float manualHangUntil;
        private int v28CookiesBaseline;
        private int v28BallBaseline;
        private int v28CloseBaseline;
        private MethodInfo setBiscuitsMethod;
        private MethodInfo showPromptMethod;
        private MethodInfo hidePromptMethod;
        private static readonly BindingFlags MemberFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] CounterNames = {
            "biscoitosColetados", "BiscoitosColetados", "quantidadeColetada", "totalColetados",
            "biscoitosPegos", "biscoitosEncontrados", "qtdColetada", "coletados", "collectedCount",
            "collectedCookies", "cookiesCollected", "currentCookies", "contadorBiscoitos", "totalBiscoitosColetados",
            "biscoitosAtuais", "biscoitosObtidos", "quantidadeBiscoitosColetados", "numBiscoitosColetados"
        };
        private static readonly string[] CollectedFlagNames = {
            "coletado", "coletada", "foiColetado", "foiColetada", "isCollected", "collected", "jaColetado", "jaColetada",
            "foiPego", "pegou", "isPickedUp", "pickedUp", "capturado", "capturada"
        };
        private static readonly string[] OpenNames = {
            "tampaAberta", "TampaAberta", "isOpen", "IsOpen", "aberto", "aberta", "estaAberta", "lidOpen", "isLidOpen"
        };
        private static readonly string[] CanHangNames = {
            "podePendurar", "PodePendurar", "podeSePendurar", "podeAgarrarBorda", "bordaDisponivel", "pertoDaBorda",
            "canHang", "CanHang", "canGrabLedge", "CanGrabLedge", "canLedgeGrab", "podeAgarrar", "emAlcance"
        };
        private static readonly string[] IsHangingNames = {
            "estaPendurado", "estaPendurada", "pendurado", "isHanging", "emPendurar", "isClimbing", "escalando"
        };

        private void Awake()
        {
            effects = GetComponent<AudioSource>();
            if (!effects) effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.loop = false;
            effects.spatialBlend = 0f;
            effects.volume = 1f; // Volume de efeitos do jogo pode regular este AudioSource.
        }

        private void Start()
        {
            ResolveReferences();
            foreach (var w in biscuits) InitializeBiscuit(w);
            foreach (var w in lids) InitializeLid(w);
            InitializeBall();
            int count;
            hasCounter = ReadAuthoritativeCount(out count);
            previousCounter = hasCounter ? count : 0;
            v28CookiesBaseline = V28Counter("coinsPlayed");
            v28BallBaseline = V28Counter("ballsPlayed");
            v28CloseBaseline = V28Counter("lidsClosedPlayed");
            started = true;
            RefreshPresentation();
        }

        private void LateUpdate()
        {
            if (!started) return;
            if (!scooby || !hudV27) ResolveReferences();

            int confirmedVisualCollections = 0;
            foreach (var w in biscuits)
            {
                ObserveBiscuit(w);
                if (w != null && w.counted) confirmedVisualCollections++;
            }
            ObserveBall();
            foreach (var w in lids) ObserveLid(w);

            int realCount;
            bool nowHasCounter = ReadAuthoritativeCount(out realCount);
            if (nowHasCounter)
            {
                if (!hasCounter) previousCounter = realCount; // primeira leitura nao e coleta
                else if (realCount > previousCounter)
                {
                    // Contador mudou de fato. O Audio V28 ou o monitor podem ja ter tocado.
                    if (Time.unscaledTime - lastBiscuitSoundAt >= .15f) PlayBiscuit();
                }
                previousCounter = realCount;
                hasCounter = true;
            }
            else
            {
                hasCounter = false;
            }
            publishedBiscuits = Mathf.Clamp(nowHasCounter ? realCount : Mathf.Max(explicitCookieEvents, confirmedVisualCollections), 0, biscuitsRequired);
            sourceOfCount = nowHasCounter ? "DesafioBiscoitos (contador real)" : "BiscoitoColetavel (transicoes proximas)";
            RefreshPresentation();
            PublishHangPrompt();
        }

        private void ResolveReferences()
        {
            if (!scooby)
            {
                GameObject player = GameObject.Find("Scooby");
                if (player) scooby = player.transform;
            }
            MonoBehaviour[] all = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (MonoBehaviour mb in all)
            {
                if (!mb || mb == this || mb.gameObject.scene != gameObject.scene) continue;
                string name = mb.GetType().Name;
                if (!gameBiscuitsController && name == "DesafioBiscoitos") gameBiscuitsController = mb;
                if (!hudV27 && name == "SRHUDV27") hudV27 = mb;
                if (!hangController && (name == "ScoobyPendurar" || name == "ScoobyEscalada"))
                {
                    if (!scooby || mb.transform == scooby || mb.transform.IsChildOf(scooby)) hangController = mb;
                }
                if (!previousAudioV28 && name == "SRGameplaySfxFixV28") previousAudioV28 = mb;
            }
            if (hudV27)
            {
                Type type = hudV27.GetType();
                setBiscuitsMethod = type.GetMethod("SetBiscuits", MemberFlags, null, new[] {typeof(int),typeof(int)}, null);
                showPromptMethod = type.GetMethod("ShowPrompt", MemberFlags, null,
                    new[] {typeof(UnityEngine.Object), typeof(string), typeof(string), typeof(int)}, null);
                hidePromptMethod = type.GetMethod("HidePrompt", MemberFlags, null, new[] {typeof(UnityEngine.Object)}, null);
            }
        }

        private void RefreshPresentation()
        {
            if (!hudV27 || setBiscuitsMethod == null || lastPublishedHud == publishedBiscuits) return;
            try
            {
                setBiscuitsMethod.Invoke(hudV27, new object[]{ publishedBiscuits, biscuitsRequired });
                lastPublishedHud = publishedBiscuits;
            }
            catch (Exception e) { if (reportEvents) Debug.LogWarning("[V29 HUD] " + e.Message, this); }
        }

        private bool ReadAuthoritativeCount(out int count)
        {
            count = 0;
            if (!gameBiscuitsController) return false;
            if (!string.IsNullOrEmpty(collectedCounterMember))
            {
                if (ReadIntMember(gameBiscuitsController, collectedCounterMember, out count))
                    return count >= 0 && count <= biscuitsRequired;
                return false;
            }
            foreach (string candidate in CounterNames)
            {
                if (ReadIntMember(gameBiscuitsController, candidate, out count) && count >= 0 && count <= biscuitsRequired)
                    return true;
            }
            // Aceita contador com nome diferente somente se contiver referencia explicita a biscoito+coleta.
            foreach (FieldInfo field in gameBiscuitsController.GetType().GetFields(MemberFlags))
            {
                string s = field.Name.ToLowerInvariant();
                if (!(s.Contains("biscoit") || s.Contains("cookie")) ||
                    !(s.Contains("colet") || s.Contains("encontr") || s.Contains("pego") || s.Contains("obtido"))) continue;
                if (ReadIntMember(gameBiscuitsController, field.Name, out count) && count >= 0 && count <= biscuitsRequired)
                    return true;
            }
            return false;
        }

        public static bool ReadIntMember(MonoBehaviour component, string member, out int result)
        {
            result = 0;
            if (!component || string.IsNullOrEmpty(member)) return false;
            try
            {
                Type t = component.GetType();
                var field = t.GetField(member, MemberFlags);
                if (field != null && (field.FieldType == typeof(int) || field.FieldType == typeof(byte) || field.FieldType == typeof(short)))
                { result = Convert.ToInt32(field.GetValue(component)); return true; }
                var prop = t.GetProperty(member, MemberFlags);
                if (prop != null && prop.CanRead && prop.GetIndexParameters().Length == 0 &&
                    (prop.PropertyType == typeof(int) || prop.PropertyType == typeof(short) || prop.PropertyType == typeof(byte)))
                { result = Convert.ToInt32(prop.GetValue(component, null)); return true; }
            }
            catch (Exception) { }
            return false;
        }

        public static bool ReadBoolMember(MonoBehaviour component, string member, out bool result)
        {
            result = false;
            if (!component || string.IsNullOrEmpty(member)) return false;
            try
            {
                Type t = component.GetType();
                var field = t.GetField(member, MemberFlags);
                if (field != null && field.FieldType == typeof(bool))
                { result = (bool)field.GetValue(component); return true; }
                var prop = t.GetProperty(member, MemberFlags);
                if (prop != null && prop.PropertyType == typeof(bool) && prop.CanRead && prop.GetIndexParameters().Length == 0)
                { result = (bool)prop.GetValue(component, null); return true; }
            }
            catch (Exception) { }
            return false;
        }

        private static bool AnyTrue(MonoBehaviour component, string[] names)
        {
            bool b;
            foreach (string name in names)
                if (ReadBoolMember(component, name, out b) && b) return true;
            return false;
        }

        private static bool CollectedByScript(GameObject go)
        {
            if (!go) return false;
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
            {
                if (!mb || !(mb.GetType().Name.Contains("BiscoitoColetavel") || mb.GetType().Name.Contains("BolinhaColetavel"))) continue;
                if (AnyTrue(mb, CollectedFlagNames)) return true;
            }
            return false;
        }

        private static bool Present(GameObject go)
        {
            if (!go || !go.activeInHierarchy) return false;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            bool anyRenderer = false;
            foreach (var r in rs) { if (r && r.gameObject.activeInHierarchy && r.enabled) { anyRenderer = true; break; } }
            if (rs.Length > 0) return anyRenderer;
            // Sem renderers, usa ativo como sinal; nao interpreta inexistencia de renderers como coleta.
            return true;
        }

        private void InitializeBiscuit(BiscuitWatch w)
        {
            if (w == null) return;
            w.initialized = true;
            w.lastPosition = w.target ? w.target.transform.position : Vector3.zero;
            w.wasPresent = Present(w.target);
            w.wasCollected = CollectedByScript(w.target);
            w.wasInteractable = HasEnabledCollectible(w.target);
            w.counted = false;
        }

        private void ObserveBiscuit(BiscuitWatch w)
        {
            if (w == null) return;
            if (!w.initialized) InitializeBiscuit(w);
            Vector3 before = w.lastPosition;
            if (w.target) w.lastPosition = w.target.transform.position;
            bool currentPresent = Present(w.target);
            bool currentFlag = CollectedByScript(w.target);
            bool interactable = HasEnabledCollectible(w.target);
            bool transition = (w.wasPresent && !currentPresent) || (!w.wasCollected && currentFlag) ||
                              (w.wasInteractable && !interactable);
            if (transition && PlayerNear(before, w.lastPosition))
            {
                w.counted = true;
                if (Time.unscaledTime - lastBiscuitSoundAt >= .15f) PlayBiscuit();
                Event("Biscoito coletado (transicao real)");
            }
            else if (currentPresent && !currentFlag && !w.wasPresent && w.counted)
            {
                // Coletavel reapareceu por reinicio da fase: rearmar para proxima coleta.
                w.counted = false;
            }
            w.wasPresent = currentPresent;
            w.wasCollected = currentFlag;
            w.wasInteractable = interactable;
        }

        private static bool HasEnabledCollectible(GameObject go)
        {
            if (!go || !go.activeInHierarchy) return false;
            foreach (MonoBehaviour mb in go.GetComponents<MonoBehaviour>())
                if (mb && mb.enabled && mb.GetType().Name == "BiscoitoColetavel") return true;
            return false;
        }

        private bool PlayerNear(Vector3 before, Vector3 after)
        {
            if (!scooby) return false;
            return Vector3.Distance(scooby.position, before) <= pickupRange ||
                   Vector3.Distance(scooby.position, after) <= pickupRange;
        }

        private void InitializeBall()
        {
            ballInitialized = true;
            ballLastPosition = ballPickup ? ballPickup.transform.position : Vector3.zero;
            ballWasPresent = Present(ballPickup);
            ballWasCollected = CollectedByScript(ballPickup);
        }

        private void ObserveBall()
        {
            if (!ballInitialized) InitializeBall();
            if (!ballPickup && !ballWasPresent) return;
            Vector3 before = ballLastPosition;
            if (ballPickup) ballLastPosition = ballPickup.transform.position;
            bool currentPresent = Present(ballPickup);
            bool currentFlag = CollectedByScript(ballPickup);
            bool collected = (ballWasPresent && !currentPresent) || (!ballWasCollected && currentFlag);
            if (collected && PlayerNear(before, ballLastPosition)) PlayBall();
            ballWasPresent = currentPresent;
            ballWasCollected = currentFlag;
        }

        private void InitializeLid(LidWatch w)
        {
            if (w == null) return;
            w.initialized = true;
            if (!w.pivot) return;
            w.closedRotation = w.pivot.localRotation;
            bool flag;
            w.hasFlag = ReadLidFlag(w, out flag);
            w.lastOpen = w.hasFlag && flag;
            w.hadOpened = w.lastOpen;
        }

        private static bool ReadLidFlag(LidWatch w, out bool flag)
        {
            flag = false;
            if (w == null || !w.stateOwner) return false;
            if (!string.IsNullOrEmpty(w.stateMember)) return ReadBoolMember(w.stateOwner, w.stateMember, out flag);
            foreach (string member in OpenNames)
                if (ReadBoolMember(w.stateOwner, member, out flag)) return true;
            return false;
        }

        private void ObserveLid(LidWatch w)
        {
            if (w == null || !w.pivot) return;
            if (!w.initialized) InitializeLid(w);
            bool open;
            bool hasFlag = ReadLidFlag(w, out open);
            if (!hasFlag)
            {
                float angle = Quaternion.Angle(w.closedRotation, w.pivot.localRotation);
                open = w.lastOpen ? angle > 2f : angle >= 6f;
            }
            if (open && !w.lastOpen) w.hadOpened = true;
            if (!open && w.lastOpen && w.hadOpened)
            {
                PlayLidClose();
                Event("Tampa fechada (estado / rotacao)");
            }
            w.lastOpen = open;
            w.hasFlag = hasFlag;
        }

        private int V28Counter(string member)
        {
            int result;
            return ReadIntMember(previousAudioV28, member, out result) ? result : 0;
        }

        private void Play(AudioClip clip, string eventName)
        {
            if (!clip || !effects) { Event(eventName + " (clipe nao associado)"); return; }
            effects.PlayOneShot(clip, soundVolume);
            Event(eventName);
        }

        private void PlayBiscuit()
        {
            lastBiscuitSoundAt = Time.unscaledTime;
            if (V28Counter("coinsPlayed") > v28CookiesBaseline) // outro sistema ja tocou nesta passagem
            {
                v28CookiesBaseline = V28Counter("coinsPlayed");
                Event("Biscoito - audio V28 ja executado"); return;
            }
            cookieSounds++;
            Play(biscuitClip, "Som do biscoito");
        }

        private void PlayBall()
        {
            if (Time.unscaledTime - lastBallSoundAt < .20f) return;
            lastBallSoundAt = Time.unscaledTime;
            if (V28Counter("ballsPlayed") > v28BallBaseline)
            { v28BallBaseline = V28Counter("ballsPlayed"); return; }
            ballSounds++;
            Play(ballClip, "Som da bolinha");
        }

        private void PlayLidClose()
        {
            if (Time.unscaledTime - lastCloseSoundAt < .25f) return;
            lastCloseSoundAt = Time.unscaledTime;
            if (V28Counter("lidsClosedPlayed") > v28CloseBaseline)
            { v28CloseBaseline = V28Counter("lidsClosedPlayed"); return; }
            closeSounds++;
            Play(lidCloseClip, "Som do bau fechando");
        }

        private void Event(string message)
        {
            lastEvent = message;
            if (reportEvents) Debug.Log("[GameFix V29] " + message, this);
        }

        // Hooks opcionais para o callback original, caso a logica o exponha.
        // Nunca executam gameplay: somente HUD e som.
        public void OnBiscuitCollected()
        {
            if (!hasCounter)
            {
                explicitCookieEvents = Mathf.Clamp(explicitCookieEvents + 1, 0, biscuitsRequired);
                publishedBiscuits = Mathf.Max(publishedBiscuits, explicitCookieEvents);
            }
            if (Time.unscaledTime - lastBiscuitSoundAt >= .15f) PlayBiscuit();
            RefreshPresentation();
        }
        public void OnBallPickedUp() { PlayBall(); }
        public void OnChestLidClosed() { PlayLidClose(); }
        public void ResetRound()
        {
            explicitCookieEvents = 0;
            publishedBiscuits = 0;
            lastPublishedHud = -1;
            foreach (var w in biscuits) InitializeBiscuit(w);
            InitializeBall();
            int live;
            hasCounter = ReadAuthoritativeCount(out live);
            previousCounter = hasCounter ? live : 0;
            RefreshPresentation();
        }
        public void SetHangAvailable(bool available)
        {
            manualHangAllowed = available;
            manualHangUntil = Time.unscaledTime + .35f;
        }

        private bool IsAlreadyHanging()
        {
            return hangController && AnyTrue(hangController, IsHangingNames);
        }

        private bool FromHangController(out bool canHang)
        {
            canHang = false;
            if (!hangController) return false;
            bool b;
            if (!string.IsNullOrEmpty(canHangBoolMember))
                return ReadBoolMember(hangController, canHangBoolMember, out canHang);
            foreach (string name in CanHangNames)
            {
                if (ReadBoolMember(hangController, name, out b))
                { canHang = b; return true; }
            }
            return false;
        }

        private bool NearActualHangMarker()
        {
            if (!scooby) return false;
            Vector3 p = scooby.position + Vector3.up * .45f;
            foreach (Transform marker in hangLedges)
            {
                if (!marker || !marker.gameObject.activeInHierarchy) continue;
                Collider c = marker.GetComponent<Collider>();
                if (!c) c = marker.GetComponentInChildren<Collider>();
                Vector3 nearest = c && c.enabled ? c.ClosestPoint(p) : marker.position;
                // Checagem 3D impede aviso para prateleira muito acima/abaixo.
                if (Vector3.Distance(p, nearest) <= ledgeRange &&
                    Mathf.Abs(scooby.position.y - nearest.y) <= 1.9f)
                    return true;
            }
            return false;
        }

        private void PublishHangPrompt()
        {
            hangPromptActive = false;
            if (!showHangPrompt || !hudV27 || !hudV27.isActiveAndEnabled || IsAlreadyHanging())
            { ClearHangPrompt(); return; }
            bool available;
            bool hasExactFlag = FromHangController(out available);
            bool valid = hasExactFlag ? available :
                (manualHangAllowed && Time.unscaledTime < manualHangUntil) ||
                (enableMarkedLedgeFallback && NearActualHangMarker());
            if (!valid || showPromptMethod == null) { ClearHangPrompt(); return; }
            try
            {
                showPromptMethod.Invoke(hudV27, new object[]{ this, "Q", "Pendurar", 35 });
                hangPromptActive = true;
            }
            catch (Exception e) { if (reportEvents) Debug.LogWarning("[V29 Q] " + e.Message, this); }
        }

        private void ClearHangPrompt()
        {
            if (!hudV27 || hidePromptMethod == null) return;
            try { hidePromptMethod.Invoke(hudV27, new object[] {this}); }
            catch (Exception) { }
        }

        private void OnDisable() { ClearHangPrompt(); }

        // Testes de audio por botao sao isolados e nao incrementam contadores de gameplay.
        public void TestBiscuitClip() { Play(biscuitClip, "Teste isolado: biscoito"); }
        public void TestBallClip() { Play(ballClip, "Teste isolado: bolinha"); }
        public void TestLidCloseClip() { Play(lidCloseClip, "Teste isolado: tampa"); }
    }
}
