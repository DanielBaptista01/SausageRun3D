using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV27
{
    /// <summary>Coração vetorial de UI; dispensa sprites externos, não usa OnGUI.</summary>
    [AddComponentMenu("")]
    public sealed class SRHeartGraphicV27 : MaskableGraphic
    {
        [SerializeField] private bool filled = true;
        public bool Filled
        {
            get { return filled; }
            set { if (filled == value) return; filled = value; SetVerticesDirty(); }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            Rect r = GetPixelAdjustedRect();
            float half = Mathf.Min(r.width, r.height) * 0.46f;
            Vector2 center = r.center + Vector2.down * (half * 0.02f);
            const int steps = 80;
            // Two concentric solid hearts: interior is smaller and desaturated when empty.
            float scale = filled ? 1f : 0.91f;
            UIVertex vertex = UIVertex.simpleVert;
            vertex.color = color;
            vertex.position = new Vector3(center.x, center.y - half * 0.12f, 0);
            vh.AddVert(vertex);
            for (int i = 0; i <= steps; i++)
            {
                float t = (i / (float)steps) * 2f * Mathf.PI;
                float s = Mathf.Sin(t);
                float x = 16f * s * s * s / 17.5f;
                float y = (13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f*t)
                         - 2f * Mathf.Cos(3f*t) - Mathf.Cos(4f*t)) / 17.5f;
                vertex.position = new Vector3(center.x + x * half * scale,
                                              center.y + y * half * scale, 0f);
                vh.AddVert(vertex);
            }
            for (int i = 1; i <= steps; i++) vh.AddTriangle(0, i, i + 1);
        }
    }
}
