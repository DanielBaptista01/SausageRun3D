using System;
using System.Collections.Generic;
using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // Extra audio only. Does not replace V23 effects, music, gameplay controllers or colliders.
    [DisallowMultipleComponent]
    public sealed class SRGameplayAudioDirectorV237 : MonoBehaviour
    {
        [Header("Personagens / escuta")]
        public Transform scooby;
        public Transform maria;
        public AudioListener listener;
        public SRCharacterAudioV23 scoobyAudio;
        public SRCharacterAudioV23 mariaAudio;
        [Header("Clipes novos (samples acusticos / Foley)")]
        public AudioClip defeat, cookie, ballPickup, victory, chestOpen, chestClose, chestInside;
        [Header("Esforco do Scooby (usar Foley real importado na V23)")]
        public AudioClip dogJumpEffort, dogHangingEffort;
        [Header("Mistura")]
        [Range(0f, 1f)] public float uiEffectVolume = .75f;
        [Range(0f, 1f)] public float dogEffortVolume = .34f;
        [Range(0f, 1f)] public float chestRoomVolume = .12f;
        [Range(260f, 1600f)] public float closedChestLowPassHz = 820f;
        [Range(.1f, 2f)] public float chestMuffleTransition = .45f;
        public bool allowAutomaticDetection = true;
        [NonSerialized] public bool ballCollected;

        private AudioSource cueSource, dogSource, roomSource;
        private AudioLowPassFilter lowPass;
        private float originalCutoff = 22000f;
        private bool ownFilter;
        private bool prepared;
        private readonly HashSet<SRChestAudioV237> occupiedClosedChests = new HashSet<SRChestAudioV237>();
        private readonly Dictionary<string, float> lastEvents = new Dictionary<string, float>();
        private float stopDogAt = -1f;
        private float nextHangEffort;
        private bool closedMuffle;
        private bool onceDefeat;
        private bool onceVictory;

        public bool InsideClosedChest { get { return closedMuffle; } }
        public bool VictoryPlayed { get { return onceVictory; } }

        private void Awake()
        {
            if (!scooby) scooby = GameObject.Find("Scooby") ? GameObject.Find("Scooby").transform : null;
            if (!maria) maria = GameObject.Find("Maria") ? GameObject.Find("Maria").transform : null;
            if (!listener) listener = FindFirstObjectByType<AudioListener>();
            if (!scoobyAudio && scooby) scoobyAudio = scooby.GetComponentInChildren<SRCharacterAudioV23>(true);
            if (!mariaAudio && maria) mariaAudio = maria.GetComponentInChildren<SRCharacterAudioV23>(true);
            cueSource = NewSource("SRV237_Eventos_2D", false, 0f);
            dogSource = NewSource("SRV237_Esforco_Scooby_3D", false, 1f);
            roomSource = NewSource("SRV237_Interior_Bau_2D", true, 0f);
            if (roomSource) { roomSource.clip = chestInside; roomSource.volume = 0f; }
            prepared = true;
        }

        private AudioSource NewSource(string name, bool loop, float spatial)
        {
            Transform existing = transform.Find(name);
            GameObject go = existing ? existing.gameObject : new GameObject(name);
            if (!existing) go.transform.SetParent(transform, false);
            AudioSource a = go.GetComponent<AudioSource>();
            if (!a) a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = loop;
            a.spatialBlend = spatial;
            a.dopplerLevel = 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.5f;
            a.maxDistance = 16f;
            return a;
        }

        private bool Gate(string key, float seconds)
        {
            float previous;
            if (lastEvents.TryGetValue(key, out previous) && Time.unscaledTime - previous < seconds) return false;
            lastEvents[key] = Time.unscaledTime;
            return true;
        }
        private void PlayCue(AudioClip clip, float gain)
        {
            if (clip && cueSource && isActiveAndEnabled) cueSource.PlayOneShot(clip, Mathf.Clamp01(uiEffectVolume * gain));
        }
        private void PlayDog(AudioClip clip, float gain, float duration)
        {
            if (!clip || !dogSource || !scooby) return;
            dogSource.transform.position = scooby.position;
            dogSource.Stop();
            dogSource.clip = clip;
            dogSource.pitch = UnityEngine.Random.Range(.94f, 1.04f);
            dogSource.volume = Mathf.Clamp01(dogEffortVolume * gain);
            dogSource.Play();
            stopDogAt = Time.time + Mathf.Min(duration, clip.length);
        }

        // Call ONLY from successful gameplay actions, not from keydown events.
        public void OnCaughtByMaria() { if (!onceDefeat && Gate("defeat", 2f)) { onceDefeat = true; PlayCue(defeat, 1f); } }
        public void OnPlayerRespawned() { onceDefeat = false; onceVictory = false; ballCollected = false; occupiedClosedChests.Clear(); }
        public void OnCookieCollected() { if (Gate("cookie", .22f)) PlayCue(cookie, .83f); }
        public void OnBallPickedUp() { if (!ballCollected && Gate("ball", .6f)) { ballCollected = true; PlayCue(ballPickup, .85f); } }
        public void OnBallDropped() { /* Does not cancel first pickup; goal requires confirmed completion. */ }
        public void OnBallDeliveredToHouse() { if (!onceVictory && Gate("victory", 2f)) { onceVictory = true; PlayCue(victory, 1f); } }
        public void OnJumpEffort() { if (Gate("jump-effort", .43f)) PlayDog(dogJumpEffort, .68f, .35f); }
        public void OnHangingMoveEffort() { if (Time.time >= nextHangEffort) { nextHangEffort = Time.time + .95f; PlayDog(dogHangingEffort, .65f, .32f); } }
        public void OnHangingEnded() { if (dogSource) dogSource.Stop(); stopDogAt = -1f; }
        public void OnChestLidOpened(Transform chest)
        {
            SRChestAudioV237 c = chest ? chest.GetComponentInParent<SRChestAudioV237>() : null;
            if (c) c.OpenLid(true);
            else PlayChestAt(chest ? chest.position : (scooby ? scooby.position : Vector3.zero), chestOpen);
        }
        public void OnChestLidClosed(Transform chest)
        {
            SRChestAudioV237 c = chest ? chest.GetComponentInParent<SRChestAudioV237>() : null;
            if (c) c.CloseLid(true);
            else PlayChestAt(chest ? chest.position : (scooby ? scooby.position : Vector3.zero), chestClose);
        }
        public void OnEnterChest(SRChestAudioV237 chest) { if (chest) chest.SetScoobyInside(true); }
        public void OnExitChest(SRChestAudioV237 chest) { if (chest) chest.SetScoobyInside(false); }
        public void PlayChestAt(Vector3 position, AudioClip clip)
        {
            if (!clip) return;
            AudioSource.PlayClipAtPoint(clip, position, .58f);
        }
        public void SetChestOccupiedClosed(SRChestAudioV237 chest, bool state)
        {
            if (!chest) return;
            if (state) occupiedClosedChests.Add(chest);
            else occupiedClosedChests.Remove(chest);
            closedMuffle = occupiedClosedChests.Count > 0;
        }

        private void EnsureFilter()
        {
            if (lowPass || !listener) return;
            lowPass = listener.GetComponent<AudioLowPassFilter>();
            if (!lowPass) { lowPass = listener.gameObject.AddComponent<AudioLowPassFilter>(); ownFilter = true; lowPass.cutoffFrequency = 22000f; }
            else originalCutoff = lowPass.cutoffFrequency;
        }
        private void Update()
        {
            if (!prepared) return;
            if (stopDogAt > 0f && Time.time >= stopDogAt) { if (dogSource) dogSource.Stop(); stopDogAt = -1f; }
            if (dogSource && scooby) dogSource.transform.position = scooby.position;
            if (closedMuffle) EnsureFilter();
            float f = 1f - Mathf.Exp(-Mathf.Max(0f, Time.unscaledDeltaTime) * 5f / Mathf.Max(.1f, chestMuffleTransition));
            if (lowPass) lowPass.cutoffFrequency = Mathf.Lerp(lowPass.cutoffFrequency,
                closedMuffle ? closedChestLowPassHz : originalCutoff, f);
            if (roomSource)
            {
                if (closedMuffle && roomSource.clip && !roomSource.isPlaying) roomSource.Play();
                roomSource.volume = Mathf.Lerp(roomSource.volume, closedMuffle ? chestRoomVolume : 0f, f);
                if (!closedMuffle && roomSource.isPlaying && roomSource.volume < .002f) roomSource.Stop();
            }
        }
        private void OnDisable()
        {
            if (roomSource) roomSource.Stop();
            if (dogSource) dogSource.Stop();
            if (lowPass) lowPass.cutoffFrequency = originalCutoff;
            closedMuffle = false;
            occupiedClosedChests.Clear();
        }
        private void OnDestroy()
        {
            if (ownFilter && lowPass) Destroy(lowPass);
        }
    }
}
