using UnityEngine;
using UnityEngine.EventSystems;

namespace SausageRun3D.MenuV24
{
    [DisallowMultipleComponent]
    public sealed class SRMenuButtonFeelV24 : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, ISelectHandler, IDeselectHandler
    {
        public SRMenuV24Controller controller;
        public float hoverScale = 1.045f;
        private RectTransform rect;
        private bool hover;

        private void Awake() { rect = transform as RectTransform; }
        private void OnDisable() { hover = false; if (rect) rect.localScale = Vector3.one; }
        public void OnPointerEnter(PointerEventData e) { Enter(); }
        public void OnPointerExit(PointerEventData e) { hover = false; }
        public void OnSelect(BaseEventData e) { Enter(); }
        public void OnDeselect(BaseEventData e) { hover = false; }
        private void Enter()
        {
            if (!hover && controller) controller.Hover();
            hover = true;
        }
        private void Update()
        {
            if (!rect) return;
            rect.localScale = Vector3.Lerp(rect.localScale, Vector3.one * (hover ? hoverScale : 1f),
                Mathf.Clamp01(Time.unscaledDeltaTime * 13f));
        }
    }
}
