using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace SausageRun58
{
    /// <summary>
    /// Auxiliar de camera ao esconder-se: olha para a ENTRADA do bau e permite mouse-look
    /// quando a tampa abre. Nao altera o modelo, a tampa, a IA, a entrada/saida ou o escurecimento fechado.
    /// Detecta o baú por camera junto ao pontoInterior e distancia Scooby/pontoInterior;
    /// nunca controla camera na sala ou corredor.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(31970)]
    public sealed class SR58OlharBau : MonoBehaviour
    {
        public Transform scooby;
        public Camera cameraOlhos;
        public List<MonoBehaviour> baus = new List<MonoBehaviour>();
        [Range(.15f, 1.5f)] public float raioCameraInterior = .48f;
        [Range(.15f, 1.5f)] public float raioScoobyInterior = .82f;
        [Range(.05f, 3f)] public float sensibilidade = 1.15f;
        [Range(15f, 160f)] public float limiteHorizontal = 85f;
        [Range(10f, 80f)] public float limiteVertical = 48f;
        [Range(5f, 70f)] public float aberturaMinimaGraus = 16f;
        public bool diagnostico;
        public bool manterCameraNoPontoInteriorAberto = true;
        public bool Ativo { get; private set; }
        private MonoBehaviour atual;
        private float yaw, pitch;
        private bool avisou;
        private readonly Dictionary<Transform, Quaternion> tampasFechadas = new Dictionary<Transform, Quaternion>();
        private static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static Transform Referencia(MonoBehaviour obj, string nome)
        {
            if (!obj) return null;
            Type t = obj.GetType();
            FieldInfo f = t.GetField(nome, F);
            if (f != null) return f.GetValue(obj) as Transform;
            PropertyInfo p = t.GetProperty(nome, F);
            return p != null ? p.GetValue(obj, null) as Transform : null;
        }
        private bool Dentro(MonoBehaviour bau)
        {
            if (!bau || !bau.isActiveAndEnabled || !scooby) return false;
            Transform pos = Referencia(bau, "pontoInterior");
            if (!pos) return false;
            float dScooby = Vector3.Distance(scooby.position, pos.position);
            float dCamera = Vector3.Distance(transform.position, pos.position);
            return dScooby < .32f || (dScooby < raioScoobyInterior && dCamera < raioCameraInterior);
        }
        private bool Aberto(MonoBehaviour bau)
        {
            Transform tampa = Referencia(bau, "tampaPivo");
            if (!tampa) return false;
            if (!tampasFechadas.ContainsKey(tampa))
            {
                tampasFechadas[tampa] = tampa.localRotation;
                return false;
            }
            // Se o jogo inicia com a tampa aberta, o diagnostico mostrara esse bloqueio;
            // nenhum estado de visao sera forçado sem abertura identificavel.
            return Quaternion.Angle(tampasFechadas[tampa], tampa.localRotation) > aberturaMinimaGraus;
        }
        private Quaternion OrientacaoEntrada(MonoBehaviour bau)
        {
            Transform saida = Referencia(bau, "pontoSaida");
            Transform dentro = Referencia(bau, "pontoInterior");
            Vector3 v = saida && dentro ? saida.position - dentro.position : -bau.transform.forward;
            v.y = 0f;
            if (v.sqrMagnitude < .008f) v = -bau.transform.forward;
            if (v.sqrMagnitude < .008f) v = transform.forward;
            return Quaternion.LookRotation(v.normalized, Vector3.up);
        }
        private void Awake()
        {
            if (!cameraOlhos) cameraOlhos = GetComponent<Camera>();
            foreach (MonoBehaviour b in baus)
            {
                Transform piv = Referencia(b, "tampaPivo");
                if (piv && !tampasFechadas.ContainsKey(piv)) tampasFechadas.Add(piv, piv.localRotation);
            }
        }
        private void LateUpdate()
        {
            MonoBehaviour dentro = null;
            foreach (MonoBehaviour b in baus) if (Dentro(b)) { dentro = b; break; }
            if (dentro == null) { Ativo = false; atual = null; yaw = pitch = 0; return; }
            Ativo = true;
            if (dentro != atual) { atual = dentro; yaw = pitch = 0f; }
            if (!Aberto(dentro)) return; // Bau fechado: preservar a escuridao legitima.
            Transform pontoInterior = Referencia(dentro, "pontoInterior");
            if (manterCameraNoPontoInteriorAberto && pontoInterior)
                cameraOlhos.transform.position = pontoInterior.position;
            try
            {
                yaw = Mathf.Clamp(yaw + Input.GetAxisRaw("Mouse X") * sensibilidade,
                    -limiteHorizontal, limiteHorizontal);
                pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * sensibilidade,
                    -limiteVertical, limiteVertical);
            }
            catch (InvalidOperationException)
            {
                if (!avisou) Debug.LogWarning("[SR58] Mouse-look do bau exige suporte ao Input Legacy ou integracao com o novo Input System.", this);
                avisou = true;
            }
            // Nao move camera: somente orienta a partir da entrada, para nao sair do baú.
            cameraOlhos.transform.rotation = OrientacaoEntrada(dentro) * Quaternion.Euler(pitch, yaw, 0f);
        }
    }
}
