using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV25
{
    /// <summary>
    /// Interacao simples com os potes da casinha.
    /// Ao pressionar G perto deles, tenta restaurar a vida/coracoes do Scooby por reflexao
    /// e atualiza o HUD de coracoes para o valor maximo.
    /// </summary>
    public class SRDoghouseBowlInteractV25 : MonoBehaviour
    {
        public Transform scooby;
        public float interactDistance = 1.35f;
        public KeyCode interactKey = KeyCode.G;
        public string promptText = "G - Comer / Beber";
        public float promptHeight = 0.18f;

        private bool restoredLastFrame;
        private float feedbackUntil;
        private GUIStyle promptStyle;

        void Awake()
        {
            if (!scooby)
                scooby = FindScooby();
        }

        void Update()
        {
            if (!scooby)
                scooby = FindScooby();
            if (!scooby) return;

            if (SRInputCompatV253.WasPressedThisFrame(interactKey) && IsScoobyNear())
            {
                bool ok = RestoreScoobyFully();
                restoredLastFrame = ok;
                feedbackUntil = Time.unscaledTime + 1.25f;
            }
        }

        void OnGUI()
        {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

            if (!scooby) return;
            if (promptStyle == null)
            {
                promptStyle = new GUIStyle(GUI.skin.box);
                promptStyle.fontSize = 16;
                promptStyle.alignment = TextAnchor.MiddleCenter;
                promptStyle.normal.textColor = new Color(0.97f, 0.95f, 0.88f);
            }

            string text = null;
            if (IsScoobyNear())
                text = promptText;
            else if (Time.unscaledTime < feedbackUntil)
                text = restoredLastFrame ? "Scooby recuperou toda a energia!" : "Interacao realizada.";

            if (string.IsNullOrEmpty(text)) return;
            float width = 280f;
            float height = 32f;
            Rect rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 120f, width, height);
            SRV273Proxy_141226FEA56AD0.Box("SRV273Proxy_141226FEA56AD0_70_0", rect, text, promptStyle);
        }

        private bool IsScoobyNear()
        {
            Vector3 a = transform.position;
            Vector3 b = scooby.position;
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b) <= interactDistance;
        }

        private Transform FindScooby()
        {
            GameObject byName = GameObject.Find("Scooby");
            if (byName) return byName.transform;
            foreach (var t in FindObjectsOfType<Transform>(true))
            {
                if (t.name.IndexOf("scooby", StringComparison.OrdinalIgnoreCase) >= 0)
                    return t;
            }
            return null;
        }

        private bool RestoreScoobyFully()
        {
            bool changed = false;

            if (!scooby) return false;

            // 1) Tenta aplicar em componentes do Scooby e de seus filhos/pais.
            List<Component> components = new List<Component>();
            components.AddRange(scooby.GetComponentsInChildren<Component>(true));
            if (scooby.parent)
                components.AddRange(scooby.parent.GetComponentsInChildren<Component>(true));

            HashSet<Component> unique = new HashSet<Component>();
            for (int i = 0; i < components.Count; i++)
            {
                Component c = components[i];
                if (!c || !unique.Add(c)) continue;
                if (TryInvokeFullRestore(c)) changed = true;
                if (TrySetHealthStyleMembers(c)) changed = true;
            }

            // 2) Atualiza textos de HUD contendo CORACOES / VIDA.
            foreach (var text in FindObjectsOfType<Text>(true))
            {
                if (TryRefreshHudText(text)) changed = true;
            }
            foreach (var mesh in FindObjectsOfType<TextMesh>(true))
            {
                if (TryRefreshHudText(mesh)) changed = true;
            }

            return changed;
        }

        private bool TryInvokeFullRestore(Component c)
        {
            Type type = c.GetType();
            string[] methodNames =
            {
                "RestoreFullHealth", "RecoverFullHealth", "RecoverAllHearts", "RefillHearts",
                "FullHeal", "HealFull", "ResetHearts", "RestoreHealth", "RefillLife"
            };

            for (int i = 0; i < methodNames.Length; i++)
            {
                MethodInfo mi = type.GetMethod(methodNames[i], BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (mi != null && mi.GetParameters().Length == 0)
                {
                    try { mi.Invoke(c, null); return true; }
                    catch { }
                }
            }
            return false;
        }

        private bool TrySetHealthStyleMembers(Component c)
        {
            Type type = c.GetType();
            BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

            object maxValue = null;
            string[] maxNames = { "maxHealth", "MaxHealth", "maxHearts", "MaxHearts", "vidaMaxima", "coracoesMaximos", "coracoesMax", "heartsMax" };
            string[] currentNames = { "currentHealth", "CurrentHealth", "health", "Health", "currentHearts", "CurrentHearts", "hearts", "Hearts", "vida", "coracoes", "coracoesAtuais" };

            for (int i = 0; i < maxNames.Length; i++)
            {
                if (TryGetFieldOrPropertyValue(c, maxNames[i], flags, out maxValue)) break;
            }
            if (maxValue == null) maxValue = 10;

            bool changed = false;
            for (int i = 0; i < currentNames.Length; i++)
            {
                if (TrySetFieldOrPropertyValue(c, currentNames[i], flags, maxValue)) changed = true;
            }

            MethodInfo setHealth = type.GetMethod("SetHealth", flags);
            if (setHealth != null)
            {
                var ps = setHealth.GetParameters();
                if (ps.Length == 1)
                {
                    try
                    {
                        setHealth.Invoke(c, new object[] { ConvertTo(ps[0].ParameterType, maxValue) });
                        changed = true;
                    }
                    catch { }
                }
            }

            return changed;
        }

        private bool TryGetFieldOrPropertyValue(Component c, string name, BindingFlags flags, out object value)
        {
            value = null;
            Type type = c.GetType();
            FieldInfo fi = type.GetField(name, flags);
            if (fi != null)
            {
                try { value = fi.GetValue(c); return value != null; } catch { }
            }
            PropertyInfo pi = type.GetProperty(name, flags);
            if (pi != null && pi.CanRead)
            {
                try { value = pi.GetValue(c, null); return value != null; } catch { }
            }
            return false;
        }

        private bool TrySetFieldOrPropertyValue(Component c, string name, BindingFlags flags, object rawValue)
        {
            Type type = c.GetType();
            FieldInfo fi = type.GetField(name, flags);
            if (fi != null)
            {
                try
                {
                    fi.SetValue(c, ConvertTo(fi.FieldType, rawValue));
                    return true;
                }
                catch { }
            }

            PropertyInfo pi = type.GetProperty(name, flags);
            if (pi != null && pi.CanWrite)
            {
                try
                {
                    pi.SetValue(c, ConvertTo(pi.PropertyType, rawValue), null);
                    return true;
                }
                catch { }
            }
            return false;
        }

        private object ConvertTo(Type targetType, object value)
        {
            try
            {
                if (targetType == typeof(int)) return Convert.ToInt32(value);
                if (targetType == typeof(float)) return Convert.ToSingle(value);
                if (targetType == typeof(double)) return Convert.ToDouble(value);
                if (targetType == typeof(long)) return Convert.ToInt64(value);
                if (targetType == typeof(short)) return Convert.ToInt16(value);
                if (targetType == typeof(byte)) return Convert.ToByte(value);
                return value;
            }
            catch
            {
                return value;
            }
        }

        private bool TryRefreshHudText(Text text)
        {
            if (!text || string.IsNullOrEmpty(text.text)) return false;
            string lower = text.text.ToLowerInvariant();
            if (lower.Contains("coracoes") || lower.Contains("corações") || lower.Contains("vida"))
            {
                text.text = NormalizeHealthHud(text.text);
                return true;
            }
            return false;
        }

        private bool TryRefreshHudText(TextMesh text)
        {
            if (!text || string.IsNullOrEmpty(text.text)) return false;
            string lower = text.text.ToLowerInvariant();
            if (lower.Contains("coracoes") || lower.Contains("corações") || lower.Contains("vida"))
            {
                text.text = NormalizeHealthHud(text.text);
                return true;
            }
            return false;
        }

        private string NormalizeHealthHud(string original)
        {
            string updated = Regex.Replace(original, @"(coracoes|corações)\s*:\s*\d+\s*/\s*\d+", "CORACOES: 10 / 10", RegexOptions.IgnoreCase);
            updated = Regex.Replace(updated, @"(vida)\s*:\s*\d+\s*/\s*\d+", "VIDA: 10 / 10", RegexOptions.IgnoreCase);
            if (updated == original && (original.IndexOf("coracoes", StringComparison.OrdinalIgnoreCase) >= 0 || original.IndexOf("corações", StringComparison.OrdinalIgnoreCase) >= 0))
                updated = "CORACOES: 10 / 10";
            return updated;
        }
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_141226FEA56AD0
{
    private static UnityEngine.GameObject target;
    private static void Send(string id, string kind, string text)
    {
        if (!UnityEngine.Application.isPlaying) return;
        if (!target) target = UnityEngine.GameObject.Find("SR_OnGUI_CanvasBridge_V273");
        if (target) target.SendMessage("ReceivePacket", new object[] { id, kind, text ?? "", null }, UnityEngine.SendMessageOptions.DontRequireReceiver);
    }
    public static void Box(string id, UnityEngine.Rect rect, string text) { Send(id,"box",text); }
    public static void Box(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,"box",text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,"box",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,"box",content == null ? null : content.text); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,"box",""); }
    public static void Box(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,"box",""); }
    public static void Label(string id, UnityEngine.Rect rect, string text) { Send(id,"label",text); }
    public static void Label(string id, UnityEngine.Rect rect, string text, UnityEngine.GUIStyle style) { Send(id,"label",text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content) { Send(id,"label",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.GUIContent content, UnityEngine.GUIStyle style) { Send(id,"label",content == null ? null : content.text); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image) { Send(id,"label",""); }
    public static void Label(string id, UnityEngine.Rect rect, UnityEngine.Texture image, UnityEngine.GUIStyle style) { Send(id,"label",""); }
}

