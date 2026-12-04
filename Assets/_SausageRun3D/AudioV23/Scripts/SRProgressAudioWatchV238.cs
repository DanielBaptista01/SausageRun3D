using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // Supplemental read-only detection when the game hides a collectible without disabling it.
    [DisallowMultipleComponent]
    public sealed class SRProgressAudioWatchV238 : MonoBehaviour
    {
        public SRGameplaySfxV238 audio;
        public MonoBehaviour gameManager;       // SausageRunGameManager
        public MonoBehaviour cookieChallenge;   // DesafioBiscoitos
        public MonoBehaviour ballScript;        // BolinhaColetavel
        public bool monitorKnownProgressFields = true;
        [NonSerialized] public string latestChange = "Sem transicao de progresso observada";

        private static readonly string[] CookieCounters = {
            "biscoitosColetados", "totalBiscoitosColetados", "quantidadeColetada", "coletados",
            "biscoitosPegos", "contadorBiscoitos", "numeroDeBiscoitos", "cookiesCollected",
            "quantidadeBiscoitos", "biscoitosObtidos", "biscoitosRestantes", "cookiesRemaining"
        };
        private static readonly string[] BallFlags = {
            "pegouBolinha", "bolinhaPega", "bolinhaColetada", "possuiBolinha", "comBolinha",
            "temBolinha", "estaComBolinha", "ballCollected", "hasBall", "isCarryingBall",
            "estaCarregando", "foiPega", "coletada", "foiColetada"
        };
        private readonly Dictionary<string, int> counters = new Dictionary<string, int>();
        private readonly Dictionary<string, bool> flags = new Dictionary<string, bool>();
        private bool warmed;
        private float nextPoll;
        private const BindingFlags Access = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static bool Matches(string s, string[] names)
        {
            foreach (string n in names) if (string.Equals(s, n, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
        private static object TryGet(MonoBehaviour m, MemberInfo member)
        {
            try
            {
                if (member is FieldInfo) return ((FieldInfo)member).GetValue(m);
                PropertyInfo p = member as PropertyInfo;
                if (p != null && p.CanRead && p.GetIndexParameters().Length == 0) return p.GetValue(m, null);
            }
            catch (Exception) { }
            return null;
        }
        private void Poll(MonoBehaviour target, bool first)
        {
            if (!target || !audio) return;
            Type t = target.GetType();
            var members = new List<MemberInfo>();
            members.AddRange(t.GetFields(Access));
            members.AddRange(t.GetProperties(Access));
            foreach (MemberInfo m in members)
            {
                if (!Matches(m.Name, CookieCounters) && !Matches(m.Name, BallFlags)) continue;
                object value = TryGet(target, m);
                if (value == null) continue;
                string key = t.Name + "/" + target.name + "/" + m.Name;
                if (Matches(m.Name, CookieCounters) && (value is int || value is short || value is byte))
                {
                    int count = Convert.ToInt32(value);
                    int previous;
                    if (counters.TryGetValue(key, out previous) && !first)
                    {
                        bool remaining = m.Name.IndexOf("Restant", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                         m.Name.IndexOf("Remaining", StringComparison.OrdinalIgnoreCase) >= 0;
                        if ((!remaining && count > previous) || (remaining && count < previous))
                        { latestChange = key + " " + previous + " -> " + count; audio.CookieCollected(); }
                    }
                    counters[key] = count;
                }
                if (Matches(m.Name, BallFlags) && value is bool)
                {
                    bool now = (bool)value, previous;
                    if (flags.TryGetValue(key, out previous) && !first)
                    {
                        if (!previous && now) { latestChange = key + " true"; audio.BallPickedUp(); }
                        if (previous && !now) audio.BallDropped();
                    }
                    flags[key] = now;
                }
            }
        }
        private void Update()
        {
            if (!monitorKnownProgressFields || !audio || Time.time < nextPoll) return;
            nextPoll = Time.time + .12f;
            Poll(gameManager, !warmed);
            Poll(cookieChallenge, !warmed);
            Poll(ballScript, !warmed);
            warmed = true;
        }
    }
}
