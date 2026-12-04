using System;
using System.Collections.Generic;
using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // V23.9: substitui o player V23.8 mantendo nome de classe, campos serializados e hooks.
    // Nunca bloqueia eventos futuros com flags permanentes de derrota/vitoria/posse.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class SRGameplaySfxV238 : MonoBehaviour
    {
        [Header("Clipes originais V23.7 / V23.8")]
        public AudioClip cookieSound;
        public AudioClip ballSound;
        public AudioClip defeatSound;
        public AudioClip victorySound;

        [Range(0f, 1f)] public float cookieVolume = .84f;
        [Range(0f, 1f)] public float ballVolume = .88f;
        [Range(0f, 1f)] public float defeatVolume = .90f;
        [Range(0f, 1f)] public float victoryVolume = .90f;

        [Header("V23.9: apenas anti-duplicacao do MESMO evento")]
        [Min(0f)] public float cookieDuplicateWindow = .12f;
        [Min(0f)] public float ballDuplicateWindow = .25f;
        [Min(0f)] public float outcomeDuplicateWindow = .4f;

        [Header("Diagnostico")]
        public bool logConfirmedEvents = true;
        [NonSerialized] public string lastEvent = "Nenhum evento confirmado";
        [NonSerialized] public int cookiesPlayed;
        [NonSerialized] public int ballsPlayed;
        [NonSerialized] public int defeatsPlayed;
        [NonSerialized] public int victoriesPlayed;

        // Necessario para reversao do instalador V23.8. NAO remover ou renomear.
        [Serializable] public sealed class LegacyState
        {
            public Behaviour component;
            public bool wasEnabled;
        }
        public List<LegacyState> disabledLegacyWatchers = new List<LegacyState>();

        private AudioSource source;
        private float cookieLast = -1000f;
        private float ballLast = -1000f;
        private float defeatLast = -1000f;
        private float victoryLast = -1000f;

        private void Awake() { ConfigureSource(); }

        private void ConfigureSource()
        {
            if (!source) source = GetComponent<AudioSource>();
            if (!source) return;
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = 1f;
            source.dopplerLevel = 0f;
            // O jogo pode colocar Time.timeScale=0 ou AudioListener.pause=true na tela de derrota.
            source.ignoreListenerPause = true;
        }

        private void OnEnable()
        {
            // Nova instancia/ativacao nunca herda debounce antigo.
            cookieLast = ballLast = defeatLast = victoryLast = -1000f;
        }

        private bool PlayEvent(AudioClip clip, float gain, string label, ref float last, float duplicateWindow)
        {
            if (!Application.isPlaying || !isActiveAndEnabled || !clip) return false;
            if (!source) ConfigureSource();
            if (!source || !source.enabled || !source.gameObject.activeInHierarchy) return false;

            // Tempo real: continua avançando durante pause/timeScale=0 e após o respawn.
            float now = Time.realtimeSinceStartup;
            if (now - last < Mathf.Max(0f, duplicateWindow)) return false;

            source.PlayOneShot(clip, Mathf.Clamp01(gain));
            last = now;
            lastEvent = label + " | " + clip.name + " | tempo real " + now.ToString("F2") + " s";
            if (logConfirmedEvents) Debug.Log("[Sausage Run Audio V23.9] " + lastEvent, this);
            return true;
        }

        public void CookieCollected()
        {
            if (PlayEvent(cookieSound, cookieVolume, "BISCOITO COLETADO", ref cookieLast, cookieDuplicateWindow))
                cookiesPlayed++;
        }
        public void BallPickedUp()
        {
            // Nao manter 'ballInPossession': o jogo pode devolver a bolinha sem chamar BallDropped.
            if (PlayEvent(ballSound, ballVolume, "BOLINHA PEGADA", ref ballLast, ballDuplicateWindow))
                ballsPlayed++;
        }
        public void BallDropped()
        {
            // Mantido por compatibilidade com hooks existentes.
        }
        public void CaughtByMaria()
        {
            // Cada NOVA captura pode tocar. Sem a trava 'defeated' da V23.8.
            if (PlayEvent(defeatSound, defeatVolume, "DERROTA CONFIRMADA", ref defeatLast, outcomeDuplicateWindow))
                defeatsPlayed++;
        }
        public void VictoryConfirmed()
        {
            // Cada NOVA entrega pode tocar. Sem a trava 'victorious' da V23.8.
            if (PlayEvent(victorySound, victoryVolume, "VITORIA CONFIRMADA", ref victoryLast, outcomeDuplicateWindow))
                victoriesPlayed++;
        }
        public void PlayerRespawned()
        {
            // Uma rodada nova pode ocorrer imediatamente apos a anterior.
            // Reinicia apenas a protecao anti-duplicacao, nao contadores nem sons existentes.
            cookieLast = ballLast = defeatLast = victoryLast = -1000f;
            lastEvent = "Rodada reiniciada: efeitos rearmados";
        }
        public void ResetForTesting() { PlayerRespawned(); }

        private void OnValidate()
        {
            cookieVolume = Mathf.Clamp01(cookieVolume);
            ballVolume = Mathf.Clamp01(ballVolume);
            defeatVolume = Mathf.Clamp01(defeatVolume);
            victoryVolume = Mathf.Clamp01(victoryVolume);
            cookieDuplicateWindow = Mathf.Max(0f, cookieDuplicateWindow);
            ballDuplicateWindow = Mathf.Max(0f, ballDuplicateWindow);
            outcomeDuplicateWindow = Mathf.Max(0f, outcomeDuplicateWindow);
        }
    }

    // Mantem 100% dos nomes ja utilizados pelos scripts de gameplay.
    public static class SRAudioSignalsV238
    {
        private static SRGameplaySfxV238 Find()
        {
            return UnityEngine.Object.FindFirstObjectByType<SRGameplaySfxV238>();
        }
        public static void CookieCollected() { var a = Find(); if (a) a.CookieCollected(); }
        public static void BallPickedUp() { var a = Find(); if (a) a.BallPickedUp(); }
        public static void BallDropped() { var a = Find(); if (a) a.BallDropped(); }
        public static void CaughtByMaria() { var a = Find(); if (a) a.CaughtByMaria(); }
        public static void VictoryConfirmed() { var a = Find(); if (a) a.VictoryConfirmed(); }
        public static void PlayerRespawned() { var a = Find(); if (a) a.PlayerRespawned(); }
        public static void NewRoundStarted() { PlayerRespawned(); }
    }
}
