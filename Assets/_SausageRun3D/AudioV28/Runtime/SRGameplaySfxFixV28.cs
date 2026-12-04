using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;

namespace SausageRun3D.AudioV28
{
    /// <summary>
    /// Ponte de efeitos para eventos de coleta e movimento da tampa.
    /// Nao modifica os scripts de gameplay, Input System nem o diretor musical.
    /// Os metodos Publicos podem ser chamados diretamente pelos eventos originais.
    /// Monitores fornecem fallback quando um objeto e consumido/desativado.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    [DisallowMultipleComponent]
    public sealed class SRGameplaySfxFixV28 : MonoBehaviour
    {
        public enum CollectKind { Coin, Ball }

        [Serializable]
        public class CollectWatch
        {
            public CollectKind kind;
            public GameObject target;
            [Tooltip("Se true, acompanha o status e a desativacao do objeto. Nao toca apenas por proximidade.")]
            public bool monitor = true;
            [NonSerialized] public bool initialized;
            [NonSerialized] public bool previousVisible;
            [NonSerialized] public bool previousCollider;
            [NonSerialized] public bool previousCollected;
            [NonSerialized] public bool previousAttached;
            [NonSerialized] public Vector3 lastPosition;
            [NonSerialized] public EntityId key;
        }

        [Serializable]
        public class LidWatch
        {
            public Transform pivot;
            [Tooltip("Componente do bau com flag booleana tampaAberta / isOpen, se houver. Opcional.")]
            public MonoBehaviour stateOwner;
            [NonSerialized] public bool initialized;
            [NonSerialized] public Quaternion restingRotation;
            [NonSerialized] public bool wasOpen;
            [NonSerialized] public bool lastStateFlag;
            [NonSerialized] public bool hasStateFlag;
        }

        [Header("Personagem")]
        public Transform scooby;
        [Range(0.3f, 5f)] public float pickupVerificationRange = 2.5f;

        [Header("Clipes (originais fornecidos neste pacote)")]
        public AudioClip coinClip;
        public AudioClip ballClip;
        public AudioClip lidOpenClip;
        public AudioClip lidCloseClip;
        [Range(0f, 1f)] public float pickupVolume = 0.86f;
        [Range(0f, 1f)] public float lidVolume = 0.78f;

        [Header("Eventos existentes (nao disparam por mera proximidade)")]
        public List<CollectWatch> collectables = new List<CollectWatch>();
        public List<LidWatch> lids = new List<LidWatch>();
        public bool debugEvents;

        [Header("Tampa - movimento angular")]
        [Range(1.0f, 20f)] public float openAngleThreshold = 5f;
        [Range(0.1f, 8f)] public float closeAngleThreshold = 1.5f;

        private AudioSource pickupAudio;
        private AudioSource chestAudio;
        // IDs de objetos agora sao EntityId na Unity 6.6; nao converter em int.
        // A chave composta evita colisoes ao identificar eventos de diferentes objetos.
        private readonly Dictionary<string, Dictionary<EntityId, float>> lastObjectSignals =
            new Dictionary<string, Dictionary<EntityId, float>>();
        private readonly Dictionary<string, float> lastKindSignals = new Dictionary<string, float>();
        private readonly List<UnityEvent> eventRegistrations = new List<UnityEvent>();
        private readonly List<UnityAction> actionRegistrations = new List<UnityAction>();
        private bool initialized;
        [NonSerialized] public int coinsPlayed;
        [NonSerialized] public int ballsPlayed;
        [NonSerialized] public int lidsOpenedPlayed;
        [NonSerialized] public int lidsClosedPlayed;
        [NonSerialized] public string lastEvent;

        private void Awake()
        {
            AudioSource[] sources = GetComponents<AudioSource>();
            if (sources.Length >= 1) pickupAudio = sources[0];
            if (sources.Length >= 2) chestAudio = sources[1];
            if (!pickupAudio) pickupAudio = gameObject.AddComponent<AudioSource>();
            if (!chestAudio) chestAudio = gameObject.AddComponent<AudioSource>();
            Configure(pickupAudio, 0f);
            Configure(chestAudio, 0.35f);
            if (!scooby) scooby = FindScooby();
        }

        private static void Configure(AudioSource source, float spatial)
        {
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = spatial;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 2f;
            source.maxDistance = 18f;
            source.volume = 1f; // O controlador V26 aplica o volume de efeitos a esta fonte.
        }

        private void Start()
        {
            // Amostre o estado inicial para nao tocar efeitos ao abrir a cena.
            for (int i = 0; i < collectables.Count; i++) SetupCollectible(collectables[i]);
            for (int i = 0; i < lids.Count; i++) SetupLid(lids[i]);
            RegisterUnityEvents();
            initialized = true;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < eventRegistrations.Count; i++)
            {
                if (eventRegistrations[i] != null)
                    eventRegistrations[i].RemoveListener(actionRegistrations[i]);
            }
            eventRegistrations.Clear();
            actionRegistrations.Clear();
        }

        // Opcional: captura UnityEvents publicos de coleta/baus ja presentes em scripts legados.
        // Eventos de outros tipos, com parametros, sao deixados intocados.
        private void RegisterUnityEvents()
        {
            foreach (CollectWatch watch in collectables)
            {
                if (watch == null || !watch.target) continue;
                foreach (var component in watch.target.GetComponents<MonoBehaviour>())
                {
                    if (!component) continue;
                    foreach (var field in component.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                    {
                        if (field.FieldType != typeof(UnityEvent)) continue;
                        string n = field.Name.ToLowerInvariant();
                        if (!(n.Contains("collect") || n.Contains("colet") || n.Contains("pickup") || n.Contains("pegar"))) continue;
                        try
                        {
                            UnityEvent ev = field.GetValue(component) as UnityEvent;
                            if (ev == null) continue;
                            UnityAction callback = watch.kind == CollectKind.Coin
                                ? (UnityAction)(() => PlayCoin(watch.key))
                                : (UnityAction)(() => PlayBall(watch.key));
                            ev.AddListener(callback);
                            eventRegistrations.Add(ev);
                            actionRegistrations.Add(callback);
                        }
                        catch (Exception) { }
                    }
                }
            }
            foreach (LidWatch watch in lids)
            {
                if (watch == null || !watch.stateOwner) continue;
                foreach (var field in watch.stateOwner.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    if (field.FieldType != typeof(UnityEvent)) continue;
                    string n = field.Name.ToLowerInvariant();
                    bool opening = n.Contains("open") || n.Contains("abrir") || n.Contains("aberta");
                    bool closing = n.Contains("close") || n.Contains("fechar") || n.Contains("fechada");
                    if (!opening && !closing) continue;
                    try
                    {
                        UnityEvent ev = field.GetValue(watch.stateOwner) as UnityEvent;
                        if (ev == null) continue;
                        UnityAction callback = opening
                            ? (UnityAction)(() => PlayLidOpen(watch.pivot ? watch.pivot.position : transform.position, watch.pivot ? watch.pivot.GetEntityId() : EntityId.None))
                            : (UnityAction)(() => PlayLidClose(watch.pivot ? watch.pivot.position : transform.position, watch.pivot ? watch.pivot.GetEntityId() : EntityId.None));
                        ev.AddListener(callback);
                        eventRegistrations.Add(ev);
                        actionRegistrations.Add(callback);
                    }
                    catch (Exception) { }
                }
            }
        }

        private void Update()
        {
            if (!initialized) return;
            if (!scooby) scooby = FindScooby();
            for (int i = 0; i < collectables.Count; i++) ObserveCollectible(collectables[i]);
            for (int i = 0; i < lids.Count; i++) ObserveLid(lids[i]);
        }

        private static Transform FindScooby()
        {
            GameObject go = GameObject.Find("Scooby");
            return go ? go.transform : null;
        }

        private static bool ExistsAndVisible(GameObject go)
        {
            if (!go || !go.activeInHierarchy) return false;
            // A grande maioria dos coletaveis possui um Renderer. Se nenhum existir,
            // nao infere "coletado" a partir do renderer inexistente.
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return true;
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] && renderers[i].enabled && renderers[i].gameObject.activeInHierarchy) return true;
            return false;
        }

        private static bool HasActiveCollider(GameObject go)
        {
            if (!go || !go.activeInHierarchy) return false;
            var colliders = go.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] && colliders[i].enabled && colliders[i].gameObject.activeInHierarchy) return true;
            return false;
        }

        private void SetupCollectible(CollectWatch w)
        {
            if (w == null) return;
            w.initialized = true;
            w.key = w.target ? w.target.GetEntityId() : EntityId.None;
            w.lastPosition = w.target ? w.target.transform.position : Vector3.zero;
            w.previousVisible = ExistsAndVisible(w.target);
            w.previousCollider = HasActiveCollider(w.target);
            w.previousCollected = ReadCollectedFlag(w);
            w.previousAttached = IsAttachedToScooby(w.target);
        }

        private void ObserveCollectible(CollectWatch w)
        {
            if (w == null || !w.monitor) return;
            if (!w.initialized) SetupCollectible(w);
            Vector3 previousPosition = w.lastPosition;
            if (w.target) w.lastPosition = w.target.transform.position;

            bool visible = ExistsAndVisible(w.target);
            bool colliderActive = HasActiveCollider(w.target);
            bool collected = ReadCollectedFlag(w);
            bool attached = IsAttachedToScooby(w.target);

            // Mudancas reais, nao distancia sozinha. Depois de uma reinicializacao,
            // a volta ao estado ativo rearma o monitor para coletar novamente.
            bool eventNow = (!visible && w.previousVisible) ||
                            (!colliderActive && w.previousCollider) ||
                            (collected && !w.previousCollected) ||
                            (attached && !w.previousAttached);

            if (eventNow && (ScoobyIsNear(previousPosition) || ScoobyIsNear(w.lastPosition)))
            {
                if (w.kind == CollectKind.Coin) PlayCoin(w.key);
                else PlayBall(w.key);
            }

            w.previousVisible = visible;
            w.previousCollider = colliderActive;
            w.previousCollected = collected;
            w.previousAttached = attached;
        }

        private bool ScoobyIsNear(Vector3 position)
        {
            if (!scooby) return false;
            return Vector3.Distance(scooby.position, position) <= pickupVerificationRange;
        }

        private bool IsAttachedToScooby(GameObject target)
        {
            if (!target || !scooby) return false;
            return target.transform.IsChildOf(scooby);
        }

        private static readonly string[] CollectedNames =
        {
            "coletado", "coletada", "foiColetado", "foiColetada", "isCollected", "collected",
            "jaColetado", "jaColetada", "pegou", "foiPego", "wasPickedUp", "isPickedUp", "pickedUp",
            "capturada", "capturado", "coletadaPeloScooby"
        };

        private static bool ReadCollectedFlag(CollectWatch w)
        {
            if (w == null || !w.target) return false;
            MonoBehaviour[] comps = w.target.GetComponents<MonoBehaviour>();
            foreach (var c in comps)
            {
                if (!c) continue;
                string type = c.GetType().Name.ToLowerInvariant();
                bool isMatching = w.kind == CollectKind.Ball
                    ? (type.Contains("bolinha") || type.Contains("ball"))
                    : (type.Contains("moeda") || type.Contains("coin") || type.Contains("biscoito") || type.Contains("collect"));
                if (!isMatching) continue;
                Type t = c.GetType();
                BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
                foreach (string name in CollectedNames)
                {
                    try
                    {
                        FieldInfo f = t.GetField(name, flags);
                        if (f != null && f.FieldType == typeof(bool) && (bool)f.GetValue(c)) return true;
                        PropertyInfo p = t.GetProperty(name, flags);
                        if (p != null && p.PropertyType == typeof(bool) && p.CanRead && p.GetIndexParameters().Length == 0 && (bool)p.GetValue(c, null)) return true;
                    }
                    catch (Exception) { /* scripts legados podem ter getters invalidos */ }
                }
            }
            return false;
        }

        private void SetupLid(LidWatch w)
        {
            if (w == null) return;
            w.initialized = true;
            if (!w.pivot) return;
            w.restingRotation = w.pivot.localRotation;
            bool open;
            w.hasStateFlag = TryReadLidOpen(w, out open);
            w.lastStateFlag = open;
            w.wasOpen = w.hasStateFlag && open;
        }

        private void ObserveLid(LidWatch w)
        {
            if (w == null || !w.pivot) return;
            if (!w.initialized) SetupLid(w);

            float angle = Quaternion.Angle(w.restingRotation, w.pivot.localRotation);
            // Quando nao existe bool confiavel, use o movimento angular real.
            bool open = w.wasOpen ? angle > closeAngleThreshold : angle >= openAngleThreshold;
            bool state;
            bool hasState = TryReadLidOpen(w, out state);
            if (hasState && (!w.hasStateFlag || state != w.lastStateFlag))
            {
                // Uma alteracao de estado tem prioridade sobre a geometria.
                open = state;
            }
            w.hasStateFlag = hasState;
            w.lastStateFlag = state;
            if (open == w.wasOpen) return;
            w.wasOpen = open;
            if (open) PlayLidOpen(w.pivot.position, w.pivot.GetEntityId());
            else PlayLidClose(w.pivot.position, w.pivot.GetEntityId());
        }

        private static readonly string[] LidNames =
        {
            "tampaAberta", "TampaAberta", "isOpen", "IsOpen", "isOpened", "aberto", "aberta",
            "estaAberta", "estaAberto", "lidOpen", "isLidOpen", "opened"
        };

        private static bool TryReadLidOpen(LidWatch w, out bool open)
        {
            open = false;
            if (w == null || !w.stateOwner) return false;
            var type = w.stateOwner.GetType();
            BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            foreach (var name in LidNames)
            {
                try
                {
                    var field = type.GetField(name, flags);
                    if (field != null && field.FieldType == typeof(bool))
                    { open = (bool)field.GetValue(w.stateOwner); return true; }
                    var property = type.GetProperty(name, flags);
                    if (property != null && property.PropertyType == typeof(bool) && property.CanRead && property.GetIndexParameters().Length == 0)
                    { open = (bool)property.GetValue(w.stateOwner, null); return true; }
                }
                catch (Exception) { }
            }
            return false;
        }

        // Hooks para UnityEvent/SendMessage/chamadas diretas do evento real.
        public void OnCoinCollected() { PlayCoin(EntityId.None); }
        public void OnBallCollected() { PlayBall(EntityId.None); }
        public void OnChestOpened() { PlayLidOpen(transform.position, EntityId.None); }
        public void OnChestClosed() { PlayLidClose(transform.position, EntityId.None); }
        public void OnCoinCollectedFrom(GameObject go) { PlayCoin(go ? go.GetEntityId() : EntityId.None); }
        public void OnBallCollectedFrom(GameObject go) { PlayBall(go ? go.GetEntityId() : EntityId.None); }
        public void OnChestOpenedFrom(Transform pivot) { PlayLidOpen(pivot ? pivot.position : transform.position, pivot ? pivot.GetEntityId() : EntityId.None); }
        public void OnChestClosedFrom(Transform pivot) { PlayLidClose(pivot ? pivot.position : transform.position, pivot ? pivot.GetEntityId() : EntityId.None); }

        private bool AllowEvent(string kind, EntityId objectId)
        {
            Dictionary<EntityId, float> perObject;
            if (!lastObjectSignals.TryGetValue(kind, out perObject))
            {
                perObject = new Dictionary<EntityId, float>();
                lastObjectSignals.Add(kind, perObject);
            }

            float previous;
            float now = Time.unscaledTime;
            if (perObject.TryGetValue(objectId, out previous) && now - previous < 0.20f)
                return false; // nao duplica o mesmo objeto no mesmo instante
            if (lastKindSignals.TryGetValue(kind, out previous) && now - previous < 0.10f)
                return false; // hook e monitor podem emitir o mesmo evento
            perObject[objectId] = now;
            lastKindSignals[kind] = now;
            return true;
        }

        private void PlayCoin(EntityId id)
        {
            if (!AllowEvent("coin", id)) return;
            coinsPlayed++;
            lastEvent = "Moeda coletada";
            if (coinClip && pickupAudio) pickupAudio.PlayOneShot(coinClip, pickupVolume);
            if (debugEvents) Debug.Log("[Audio V28] Moeda coletada" + (coinClip ? " - som" : " - sem clip"), this);
        }

        private void PlayBall(EntityId id)
        {
            if (!AllowEvent("ball", id)) return;
            ballsPlayed++;
            lastEvent = "Bolinha coletada";
            if (ballClip && pickupAudio) pickupAudio.PlayOneShot(ballClip, pickupVolume);
            if (debugEvents) Debug.Log("[Audio V28] Bolinha coletada" + (ballClip ? " - som" : " - sem clip"), this);
        }

        private void PlayLidOpen(Vector3 pos, EntityId id)
        {
            if (!AllowEvent("lid-open", id)) return;
            lidsOpenedPlayed++;
            lastEvent = "Tampa aberta";
            if (lidOpenClip && chestAudio)
            { chestAudio.transform.position = pos; chestAudio.PlayOneShot(lidOpenClip, lidVolume); }
            if (debugEvents) Debug.Log("[Audio V28] Tampa abrindo" + (lidOpenClip ? " - som" : " - sem clip"), this);
        }

        private void PlayLidClose(Vector3 pos, EntityId id)
        {
            if (!AllowEvent("lid-close", id)) return;
            lidsClosedPlayed++;
            lastEvent = "Tampa fechada";
            if (lidCloseClip && chestAudio)
            { chestAudio.transform.position = pos; chestAudio.PlayOneShot(lidCloseClip, lidVolume); }
            if (debugEvents) Debug.Log("[Audio V28] Tampa fechando" + (lidCloseClip ? " - som" : " - sem clip"), this);
        }
    }
}
