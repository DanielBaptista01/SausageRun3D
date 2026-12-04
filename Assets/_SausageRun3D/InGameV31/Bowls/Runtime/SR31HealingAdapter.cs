using System;
using System.Reflection;
using UnityEngine;

namespace SausageRun3D.InGameV31
{
    /// <summary>Integração cuidadosa com ScoobyVida (arquivo original NÃO enviado).
    /// Prefere API de CURA; somente usa campo de corações atual quando o máximo
    /// também está disponível. Não cria vida alternativa nem muda o HUD.</summary>
    public static class SR31HealingAdapter
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public |
            BindingFlags.NonPublic | BindingFlags.IgnoreCase;
        private static readonly string[] MaximumNames = {
            "coracoesMaximos", "maxCoracoes", "vidaMaxima", "maxVida", "maximumHealth",
            "maxHealth", "maxHearts", "totalCoracoes", "coracoesTotal"
        };
        private static readonly string[] CurrentNames = {
            "coracoesAtuais", "coracoesAtual", "coracoesRestantes", "vidaAtual",
            "pontosDeVida", "pontosVida", "currentHealth", "currentHearts",
            "_coracoesAtuais", "_vidaAtual", "coracoes", "vida"
        };
        private static readonly string[] FillNames = {
            "RestaurarVidaCompleta", "RestaurarVidaTotal", "RecuperarVidaCompleta",
            "RecuperarVidaTotal", "CurarTudo", "CuraTotal", "CurarTotalmente",
            "RestaurarTudo", "RecuperarTudo", "RestaurarTodosCoracoes", "ReporVida",
            "FullHeal", "RestoreFullHealth", "HealFull"
        };
        private static readonly string[] HealNames = {
            "Curar", "RecuperarVida", "RestaurarVida", "AdicionarVida",
            "ReceberCura", "CurarCoracoes", "RecuperarCoracoes", "AdicionarCoracoes",
            "Heal", "RestoreHealth", "AddHealth"
        };
        private static readonly string[] UpdateNames = {
            "AtualizarHUD", "AtualizarCoracoes", "AtualizarInterface", "AtualizarVidaUI",
            "AtualizarVida", "RefreshHUD", "RefreshHealthUI", "UpdateHUD"
        };

        private static MemberInfo FindMember(Type t, string[] names, bool mustWrite)
        {
            foreach (string name in names)
            {
                FieldInfo field = t.GetField(name, Flags);
                if (field != null && !field.IsStatic && (!mustWrite || (!field.IsInitOnly && !field.IsLiteral)))
                    if (IsNumeric(field.FieldType)) return field;
                PropertyInfo prop = t.GetProperty(name, Flags);
                if (prop != null && prop.GetIndexParameters().Length == 0 && prop.CanRead &&
                    (!mustWrite || prop.CanWrite) && IsNumeric(prop.PropertyType)) return prop;
            }
            return null;
        }

        private static bool IsNumeric(Type type)
        {
            return type == typeof(int) || type == typeof(float) || type == typeof(double) ||
                   type == typeof(short) || type == typeof(byte);
        }
        private static Type MemberType(MemberInfo member)
        {
            return member is FieldInfo ? ((FieldInfo)member).FieldType : ((PropertyInfo)member).PropertyType;
        }
        private static object ReadMember(MonoBehaviour target, MemberInfo member)
        {
            return member is FieldInfo ? ((FieldInfo)member).GetValue(target) :
                ((PropertyInfo)member).GetValue(target, null);
        }
        private static void WriteMember(MonoBehaviour target, MemberInfo member, object v)
        {
            if (member is FieldInfo) ((FieldInfo)member).SetValue(target, v);
            else ((PropertyInfo)member).SetValue(target, v, null);
        }
        private static object ConvertNumber(double value, Type type)
        {
            if (type == typeof(int)) return (int)Math.Round(value);
            if (type == typeof(short)) return (short)Math.Round(value);
            if (type == typeof(byte)) return (byte)Math.Round(value);
            if (type == typeof(float)) return (float)value;
            return value;
        }
        private static MethodInfo Method(Type t, string[] names, int parameters)
        {
            foreach (string name in names)
                foreach (MethodInfo m in t.GetMethods(Flags))
                {
                    if (!string.Equals(m.Name, name, StringComparison.OrdinalIgnoreCase) ||
                        m.IsStatic || m.IsGenericMethod || m.GetParameters().Length != parameters) continue;
                    if (parameters == 1 && !IsNumeric(m.GetParameters()[0].ParameterType)) continue;
                    return m;
                }
            return null;
        }
        private static void UpdateHud(MonoBehaviour health)
        {
            MethodInfo updater = Method(health.GetType(), UpdateNames, 0);
            if (updater == null) return;
            try { updater.Invoke(health, null); }
            catch (Exception e) { Debug.LogWarning("[SR31] Cura aplicada, mas atualização de HUD falhou: " + e.Message, health); }
        }

        public static string Diagnose(MonoBehaviour health)
        {
            if (!health) return "ScoobyVida não atribuído";
            Type t = health.GetType();
            var max = FindMember(t, MaximumNames, false);
            var current = FindMember(t, CurrentNames, true);
            var full = Method(t, FillNames, 0);
            var partial = Method(t, HealNames, 1);
            return t.Name + " | max: " + (max != null ? max.Name : "não encontrado") +
                " | corações atuais: " + (current != null ? current.Name : "não encontrado") +
                " | cura total: " + (full != null ? full.Name + "()" : "não encontrada") +
                " | cura numérica: " + (partial != null ? partial.Name + "(...)" : "não encontrada");
        }

        public static bool CanHeal(MonoBehaviour health)
        {
            if (!health) return false;
            Type t = health.GetType();
            if (Method(t, FillNames, 0) != null) return true;
            MemberInfo max = FindMember(t, MaximumNames, false);
            if (max != null && Method(t, HealNames, 1) != null) return true;
            return max != null && FindMember(t, CurrentNames, true) != null;
        }

        public static string CandidateHealMethods(MonoBehaviour health)
        {
            if (!health) return "ScoobyVida ausente";
            var names = new System.Collections.Generic.List<string>();
            foreach (MethodInfo m in health.GetType().GetMethods(Flags))
            {
                if (m.IsStatic || m.IsSpecialName || m.IsGenericMethod) continue;
                string low = m.Name.ToLowerInvariant();
                if (!low.Contains("cura") && !low.Contains("vida") && !low.Contains("corac") &&
                    !low.Contains("heal") && !low.Contains("restaur") && !low.Contains("regen")) continue;
                ParameterInfo[] p = m.GetParameters();
                if (p.Length == 0 || (p.Length == 1 && IsNumeric(p[0].ParameterType)))
                    names.Add(m.Name + "(" + (p.Length == 0 ? "" : p[0].ParameterType.Name) + ")");
            }
            return names.Count == 0 ? "Nenhum método candidato visível" : string.Join(", ", names);
        }

        public static bool TryRestoreFull(MonoBehaviour health, out string report, string explicitHealMethod = "")
        {
            report = Diagnose(health);
            if (!health || !health.isActiveAndEnabled) return false;
            Type t = health.GetType();
            try
            {
                string[] overrideName = string.IsNullOrWhiteSpace(explicitHealMethod) ? null :
                    new [] { explicitHealMethod.Trim() };
                MethodInfo full = overrideName != null ? Method(t, overrideName, 0) : null;
                if (full == null) full = Method(t, FillNames, 0);
                if (full != null)
                {
                    object value = full.Invoke(health, null);
                    if (full.ReturnType == typeof(bool) && value is bool && !(bool)value)
                    { report = "API " + full.Name + " retornou false; verifique ScoobyVida"; return false; }
                    report = "Vida restaurada pela API " + t.Name + "." + full.Name + "()";
                    return true;
                }
                MemberInfo max = FindMember(t, MaximumNames, false);
                if (max == null)
                {
                    report = "Sem máximo de vida reconhecido em " + t.Name +
                        "; configure um método de cura total no ScoobyVida original";
                    return false;
                }
                double maximum = Convert.ToDouble(ReadMember(health, max));
                if (double.IsNaN(maximum) || maximum <= 0 || maximum > 100000)
                { report = "Máximo de vida inválido: " + maximum; return false; }
                MemberInfo current = FindMember(t, CurrentNames, true);
                double before = current != null ? Convert.ToDouble(ReadMember(health, current)) : double.NaN;
                MethodInfo heal = overrideName != null ? Method(t, overrideName, 1) : null;
                if (heal == null) heal = Method(t, HealNames, 1);
                if (heal != null)
                {
                    // A API recebe a diferença quando a leitura atual existe.
                    // Se não, recebe o máximo e a API original deve limitar a cura.
                    double amount = double.IsNaN(before) ? maximum : Math.Max(0, maximum - before);
                    if (amount > 0.0001)
                    {
                        object result = heal.Invoke(health, new[] {
                            ConvertNumber(amount, heal.GetParameters()[0].ParameterType)
                        });
                        if (heal.ReturnType == typeof(bool) && result is bool && !(bool)result)
                        { report = "API de cura rejeitou o uso"; return false; }
                    }
                    report = "Vida restaurada via " + t.Name + "." + heal.Name +
                        "(" + amount.ToString("F0") + ") / máximo=" + maximum.ToString("F0");
                    return true;
                }
                if (current != null)
                {
                    WriteMember(health, current, ConvertNumber(maximum, MemberType(current)));
                    UpdateHud(health);
                    report = "Corações restaurados em " + current.Name + " = " +
                        maximum.ToString("F0") + " (campo original); HUD deve refletir o estado";
                    return true;
                }
                report = "ScoobyVida não expõe método/campo de cura seguro: " + Diagnose(health);
                return false;
            }
            catch (Exception e)
            {
                report = "Falha ao curar ScoobyVida: " + (e.InnerException != null ?
                    e.InnerException.Message : e.Message);
                return false;
            }
        }
    }
}
