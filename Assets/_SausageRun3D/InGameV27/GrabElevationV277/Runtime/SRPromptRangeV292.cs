using System;
using System.Reflection;
using UnityEngine;
using SausageRun3D.GrabSideV275;

namespace SausageRun3D.GrabElevationV277
{
    /// <summary>
    /// Fonte comum para os indicadores de agarrar: range 3D, alvo especifico,
    /// topo-Y e eventual estado/range REAL disponibilizado pelo script do gameplay.
    /// Nunca executa agarrar nem altera o estado do personagem.
    /// </summary>
    public static class SRPromptRangeV292
    {
        public const float DefaultGrabRange = 1.25f;
        private static readonly BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly string[] GrabFlags = {
            "podeAgarrar", "PodeAgarrar", "podeArrastar", "PodeArrastar", "canGrab", "CanGrab",
            "canDrag", "CanDrag", "podePuxar", "agarrarDisponivel", "canInteract", "podeInteragir"
        };
        private static readonly string[] GrabRanges = {
            "distanciaAgarrar", "alcanceAgarrar", "distanciaArrasto", "alcanceInteracao",
            "distanciaInteracao", "raioInteracao", "grabRange", "grabDistance", "interactionRange", "maxGrabDistance"
        };
        private static SRDraggableSurfaceV275[] surfaces;
        private static float nextRefresh = -1f;

        public static bool TryReadBool(MonoBehaviour component, string member, out bool value)
        {
            value = false;
            if (!component || string.IsNullOrEmpty(member)) return false;
            try
            {
                Type type = component.GetType();
                FieldInfo field = type.GetField(member, Flags);
                if (field != null && field.FieldType == typeof(bool))
                { value = (bool)field.GetValue(component); return true; }
                PropertyInfo prop = type.GetProperty(member, Flags);
                if (prop != null && prop.CanRead && prop.PropertyType == typeof(bool) && prop.GetIndexParameters().Length == 0)
                { value = (bool)prop.GetValue(component, null); return true; }
            }
            catch (Exception) { }
            return false;
        }

        public static bool TryReadRange(MonoBehaviour component, string member, out float value)
        {
            value = 0f;
            if (!component || string.IsNullOrEmpty(member)) return false;
            try
            {
                Type type = component.GetType();
                FieldInfo field = type.GetField(member, Flags);
                object obj = field != null ? field.GetValue(component) : null;
                if (obj == null)
                {
                    PropertyInfo prop = type.GetProperty(member, Flags);
                    if (prop != null && prop.CanRead && prop.GetIndexParameters().Length == 0)
                        obj = prop.GetValue(component, null);
                }
                if (obj is float) value = (float)obj;
                else if (obj is int) value = (int)obj;
                else if (obj is double) value = (float)(double)obj;
                else return false;
                return !float.IsNaN(value) && !float.IsInfinity(value) && value > 0.01f;
            }
            catch (Exception) { return false; }
        }

        public static bool HasEligibility(MonoBehaviour component, string specified, out bool available)
        {
            available = false;
            if (!component || !component.isActiveAndEnabled) return false;
            if (!string.IsNullOrEmpty(specified)) return TryReadBool(component, specified, out available);
            foreach (string name in GrabFlags)
                if (TryReadBool(component, name, out available)) return true;
            return false;
        }

        public static float EffectiveGrabRange(MonoBehaviour handler, string rangeMember, float configured)
        {
            float maxRange = Mathf.Clamp(configured, 0.25f, 3f);
            if (!handler) return maxRange;
            float range;
            if (!string.IsNullOrEmpty(rangeMember))
                return TryReadRange(handler, rangeMember, out range) ? Mathf.Min(maxRange, range) : maxRange;
            foreach (string name in GrabRanges)
                if (TryReadRange(handler, name, out range)) return Mathf.Min(maxRange, range);
            return maxRange;
        }

        private static bool IsScoobyHanging(Transform player)
        {
            if (!player) return false;
            foreach (var script in player.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!script || !script.isActiveAndEnabled || script.GetType().Name != "ScoobyPendurar") continue;
                bool hanging;
                foreach (var field in new [] { "estaPendurado", "isHanging", "pendurado", "isLedgeHanging" })
                    if (TryReadBool(script, field, out hanging)) return hanging;
            }
            return false;
        }

        public static bool CanOffer(Transform scooby, SRDraggableSurfaceV275 target,
            float configuredRange, MonoBehaviour handler = null, string eligibilityMember = null,
            string rangeMember = null, bool requireExactFlag = false)
        {
            if (!scooby || !target || !target.isActiveAndEnabled || IsScoobyHanging(scooby)) return false;
            bool available;
            bool found = HasEligibility(handler, eligibilityMember, out available);
            if (found && !available) return false;
            // O modo estrito nunca mostra o prompt se a logica real nao expoe disponibilidade.
            if (requireExactFlag && !found) return false;
            float maxRange = EffectiveGrabRange(handler, rangeMember, configuredRange);
            return SRGrabElevationV277.CanOfferGrab(scooby, target, maxRange);
        }

        private static SRDraggableSurfaceV275[] GetSurfaces()
        {
            if (surfaces == null || Time.unscaledTime >= nextRefresh)
            {
                surfaces = UnityEngine.Object.FindObjectsByType<SRDraggableSurfaceV275>(
                    FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                nextRefresh = Time.unscaledTime + .4f;
            }
            return surfaces;
        }

        public static bool CanOfferAny(Transform scooby, float configuredRange)
        {
            if (!scooby) return false;
            foreach (var target in GetSurfaces())
            {
                if (target && CanOffer(scooby, target, configuredRange)) return true;
            }
            return false;
        }
    }
}
