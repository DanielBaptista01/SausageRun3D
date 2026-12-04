using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // Lightweight non-interactive screen-space vignette.
    // No post-process stack, URP renderer feature, Canvas, camera or physics modification.
    [DisallowMultipleComponent]
    public sealed class SRProximityVignetteV235 : MonoBehaviour
    {
        [Header("Fonte de proximidade V23.5")]
        public SRMusicDirectorV23 musicDirector;
        [Header("Escurecimento suave da borda da tela")]
        public bool enableVignette = true;
        [Tooltip("Maximo de opacidade nas extremidades; baixo para nao prejudicar a visibilidade.")]
        [Range(0f, .45f)] public float maxEdgeDarkness = .25f;
        [Tooltip("Porcao central da imagem que permanece praticamente transparente.")]
        [Range(.2f, .75f)] public float clearCenterRadius = .49f;
        [Range(.2f, 4f)] public float vignetteFadeInSeconds = .7f;
        [Range(.2f, 5f)] public float vignetteFadeOutSeconds = 1.2f;

        private Texture2D vignetteTexture;
        private float currentOpacity;
        private float cachedRadius = -1f;
        private const int TextureSize = 256;

        private void Awake() { RebuildTexture(); }
        private void OnEnable() { currentOpacity = 0f; }
        private void OnDisable() { DisposeTexture(); }
        private void OnDestroy() { DisposeTexture(); }

        private void Update()
        {
            if (!musicDirector) musicDirector = GetComponent<SRMusicDirectorV23>();
            float target = enableVignette && musicDirector && musicDirector.enableProximitySuspense
                ? musicDirector.ProximityIntensity * maxEdgeDarkness : 0f;
            float secs = target > currentOpacity ? vignetteFadeInSeconds : vignetteFadeOutSeconds;
            currentOpacity = Mathf.MoveTowards(currentOpacity, target,
                Mathf.Max(0f, Time.deltaTime) * maxEdgeDarkness / Mathf.Max(.2f, secs));
        }

        private void RebuildTexture()
        {
            DisposeTexture();
            cachedRadius = clearCenterRadius;
            vignetteTexture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false, true);
            vignetteTexture.name = "SR_Proximity_Vignette_Gradient_V235";
            vignetteTexture.hideFlags = HideFlags.HideAndDontSave;
            vignetteTexture.wrapMode = TextureWrapMode.Clamp;
            vignetteTexture.filterMode = FilterMode.Bilinear;
            Color32[] pixels = new Color32[TextureSize * TextureSize];
            float start = Mathf.Clamp(clearCenterRadius, .2f, .75f);
            float end = 1.18f;
            for (int y = 0; y < TextureSize; y++)
            {
                float ny = (y + .5f) / TextureSize * 2f - 1f;
                for (int x = 0; x < TextureSize; x++)
                {
                    float nx = (x + .5f) / TextureSize * 2f - 1f;
                    float radius = Mathf.Sqrt(nx * nx * .72f + ny * ny * .72f);
                    float t = Mathf.Clamp01((radius - start) / (end - start));
                    t = t * t * (3f - 2f * t);
                    pixels[y * TextureSize + x] = new Color32(0, 0, 0, (byte)Mathf.RoundToInt(t * 255f));
                }
            }
            vignetteTexture.SetPixels32(pixels);
            vignetteTexture.Apply(false, true);
        }

        private void DisposeTexture()
        {
            if (!vignetteTexture) return;
            if (Application.isPlaying) Destroy(vignetteTexture);
            else DestroyImmediate(vignetteTexture);
            vignetteTexture = null;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || currentOpacity < .005f) return;
            if (!vignetteTexture || !Mathf.Approximately(cachedRadius, clearCenterRadius)) RebuildTexture();
            Color oldColor = GUI.color;
            int oldDepth = GUI.depth;
            GUI.depth = -9999; // Draw on top of gameplay HUD, without intercepting input.
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(currentOpacity));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height),
                vignetteTexture, ScaleMode.StretchToFill, true);
            GUI.color = oldColor;
            GUI.depth = oldDepth;
        }
    }
}
