using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // Read-only observer. It never calls a gameplay method, changes AI or awards collectibles.
    [DisallowMultipleComponent]
    public sealed class SRGameOutcomeWatchV238 : MonoBehaviour
    {
        public SRGameplaySfxV238 audio;
        public Transform scooby;
        public Transform maria;
        [Header("Original game scripts - fill automatically from scene")]
        public MonoBehaviour gameManager; // SausageRunGameManager
        public MonoBehaviour goal;        // SR38D_CasinhaObjetivo
        public MonoBehaviour ballContainer; // BolinhaNaCaixa
        public MonoBehaviour mariaLogic;  // MariaAI
        public MonoBehaviour scoobyHealth; // ScoobyVida
        [Range(.5f, 5f)] public float mariaCatchProximity = 2.4f;
        public bool detectConfirmedOutcomes = true;
        public bool detectCatchAnimationWithContact = true;
        public bool diagnosticLogs;
        [NonSerialized] public string lastObserved = "Aguardando estado de jogo";

        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private readonly Dictionary<string, bool> last = new Dictionary<string, bool>();
        private readonly Dictionary<string, string> lastStrings = new Dictionary<string, string>();
        private float nextPoll;
        private bool warmed;
        private bool wasCatchAnimation;
        private static readonly string[] VictoryNames = {
            "vitoria", "venceu", "venceuJogo", "ganhou", "objetivoConcluido", "objetivoCompleto",
            "jogoVencido", "gameWon", "hasWon", "isComplete", "concluiu", "concluido",
            "missaoConcluida", "entregaConcluida", "bolinhaEntregue", "faseConcluida", "faseCompleta"
        };
        private static readonly string[] DefeatNames = {
            "derrota", "perdeu", "jogoPerdido", "isCaught", "foiCapturado", "capturado",
            "scoobyCapturado", "capturouScooby", "foiPegoPelaMaria", "gameOverDerrota", "isDead", "morreu"
        };
        private void Awake()
        {
            if (!audio) audio = FindFirstObjectByType<SRGameplaySfxV238>();
            if (!scooby) { GameObject s = GameObject.Find("Scooby"); if (s) scooby = s.transform; }
            if (!maria) { GameObject m = GameObject.Find("Maria"); if (m) maria = m.transform; }
        }
        private static bool Match(string memberName, string[] names)
        {
            foreach (string name in names)
                if (string.Equals(memberName, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        private static object ReadValue(object target, MemberInfo member)
        {
            try
            {
                if (member is FieldInfo) return ((FieldInfo)member).GetValue(target);
                var p = member as PropertyInfo;
                if (p != null && p.GetIndexParameters().Length == 0 && p.CanRead) return p.GetValue(target, null);
            }
            catch (Exception) { /* missing/dynamic state, do not interfere with gameplay */ }
            return null;
        }
        private void ReadFlags(MonoBehaviour behaviour, string[] names, bool win, bool initializeOnly)
        {
            if (!behaviour) return;
            Type type = behaviour.GetType();
            var members = new List<MemberInfo>();
            members.AddRange(type.GetFields(Flags));
            members.AddRange(type.GetProperties(Flags));
            foreach (var member in members)
            {
                if (!Match(member.Name, names)) continue;
                object raw = ReadValue(behaviour, member);
                if (!(raw is bool)) continue;
                bool current = (bool)raw;
                string key = type.FullName + ":" + behaviour.name + ":" + member.Name;
                bool previous;
                if (last.TryGetValue(key, out previous) && !previous && current && !initializeOnly)
                {
                    lastObserved = type.Name + "." + member.Name + " = true";
                    if (diagnosticLogs) Debug.Log("[Audio V23.8] " + lastObserved, this);
                    if (win) audio.VictoryConfirmed();
                    else if (NearMaria() || !scooby || !maria) audio.CaughtByMaria();
                }
                last[key] = current;
            }
        }
        private bool NearMaria()
        {
            return scooby && maria && Vector3.Distance(scooby.position, maria.position) <= mariaCatchProximity;
        }
        private void ReadStateString(MonoBehaviour behaviour, bool initializeOnly)
        {
            if (!behaviour) return;
            Type t = behaviour.GetType();
            foreach (var f in t.GetFields(Flags))
            {
                if (!string.Equals(f.Name, "estadoAtual", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(f.Name, "estadoJogo", StringComparison.OrdinalIgnoreCase) &&
                    !string.Equals(f.Name, "gameState", StringComparison.OrdinalIgnoreCase)) continue;
                object value = ReadValue(behaviour, f);
                if (value == null) continue;
                string current = value.ToString().ToLowerInvariant();
                string key = t.FullName + ":" + behaviour.name + ":" + f.Name;
                string prev;
                if (lastStrings.TryGetValue(key, out prev) && prev != current && !initializeOnly)
                {
                    if (current.Contains("vitoria") || current.Contains("victory") || current.Contains("won") || current.Contains("venceu"))
                    { lastObserved = t.Name + "." + f.Name + " = " + current; audio.VictoryConfirmed(); }
                    if ((current.Contains("derrota") || current.Contains("captur") || current.Contains("derrot") ||
                         current.Contains("caught") || current.Contains("gameover")) && NearMaria())
                    { lastObserved = t.Name + "." + f.Name + " = " + current; audio.CaughtByMaria(); }
                }
                lastStrings[key] = current;
            }
        }
        private void Poll(bool init)
        {
            if (!audio || !detectConfirmedOutcomes) return;
            ReadFlags(goal, VictoryNames, true, init);
            ReadFlags(ballContainer, VictoryNames, true, init);
            ReadFlags(gameManager, VictoryNames, true, init);
            ReadFlags(gameManager, DefeatNames, false, init);
            ReadFlags(scoobyHealth, DefeatNames, false, init);
            ReadFlags(mariaLogic, DefeatNames, false, init);
            ReadStateString(goal, init);
            ReadStateString(gameManager, init);
            ReadStateString(mariaLogic, init);
        }
        private void Update()
        {
            if (Time.time < nextPoll) return;
            nextPoll = Time.time + .12f;
            if (!warmed) { Poll(true); warmed = true; return; }
            Poll(false);
            if (!audio || !detectCatchAnimationWithContact || !NearMaria()) { wasCatchAnimation = false; return; }
            // Secondary detector: only when Maria enters Catch animation in actual contact range.
            Animator animator = maria ? maria.GetComponentInChildren<Animator>() : null;
            if (!animator || animator.runtimeAnimatorController == null) return;
            var state = animator.GetCurrentAnimatorStateInfo(0);
            bool catchNow = state.IsName("Catch") || state.IsName("Maria_Catch") ||
                            state.IsName("Base Layer.Catch") || state.IsName("Maria_Anim_Catch");
            foreach (var info in animator.GetCurrentAnimatorClipInfo(0))
            {
                if (!info.clip) continue;
                string n = info.clip.name.ToLowerInvariant();
                if (n.Contains("catch") || n.Contains("captur")) { catchNow = true; break; }
            }
            if (catchNow && !wasCatchAnimation) { lastObserved = "Maria entered Catch in contact range"; audio.CaughtByMaria(); }
            wasCatchAnimation = catchNow;
        }
    }
}
