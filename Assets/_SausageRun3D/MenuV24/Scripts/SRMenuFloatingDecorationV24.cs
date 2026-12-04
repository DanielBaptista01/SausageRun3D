using UnityEngine;

namespace SausageRun3D.MenuV24
{
    public sealed class SRMenuFloatingDecorationV24 : MonoBehaviour
    {
        public Vector2 drift = new Vector2(0f, 8f);
        public float frequency = 1f;
        public float phase = 0f;
        private RectTransform rt;
        private Vector2 start;
        private void Awake() { rt = transform as RectTransform; if (rt) start = rt.anchoredPosition; }
        private void Update()
        {
            if (rt) rt.anchoredPosition = start + drift * Mathf.Sin(Time.unscaledTime * frequency + phase);
        }
    }
}
