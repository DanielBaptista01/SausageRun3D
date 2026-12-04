using UnityEngine;

namespace SausageRun56
{
    /// <summary>
    /// Additional camera near-plane collision guard. Does not add/change gameplay
    /// colliders or character movement. If the camera approaches an existing solid
    /// collider it temporarily disables geometry rendering rather than expose its
    /// backfaces. Missing colliders and open models REQUIRE separate asset repair.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [DefaultExecutionOrder(32790)]
    public sealed class SR56ProtecaoProximidade : MonoBehaviour
    {
        public Camera cameraOlhos;
        public Transform raizScooby;
        public SR56VisaoAnatomicaReal visao;
        public SkinnedMeshRenderer malhaScooby;
        [Range(1, 8)] public int frequenciaTesteMalha = 2;
        private Mesh malhaDeformada;
        private int[] triangulosScooby;
        private bool dentroMalha;
        [Tooltip("Only use solid gameplay colliders; triggers don't represent visible surfaces.")]
        public LayerMask camadasCenario = ~0;
        [Range(.004f, .06f)] public float margem = .012f;
        public bool bloquearVisaoSeInsegura = true;
        public bool diagnostico;
        public int UltimaQuantidadeDeObstaculos { get; private set; }
        public bool Seguro { get; private set; } = true;

        private readonly Collider[] sobreposicoes = new Collider[128];
        private CameraClearFlags flagsOriginais;
        private Color fundoOriginal;
        private int mascaraOriginal;
        private bool capturado;

        private void Awake()
        {
            if (!cameraOlhos) cameraOlhos = GetComponent<Camera>();
            if (!visao) visao = GetComponent<SR56VisaoAnatomicaReal>();
            if (!raizScooby && visao) raizScooby = visao.raizScooby;
        }
        private void OnEnable()
        {
            if (!cameraOlhos) cameraOlhos = GetComponent<Camera>();
            if (!malhaScooby && visao) malhaScooby = visao.modeloOriginal;
            if (malhaDeformada == null) malhaDeformada = new Mesh { name = "SR56_Bake_Inspecao_Camera" };
            Capturar();
        }
        private void OnDisable() { RestaurarRender(); }
        private void OnDestroy()
        {
            RestaurarRender();
            if (malhaDeformada != null) Destroy(malhaDeformada);
        }
        private void Capturar()
        {
            if (!cameraOlhos || capturado) return;
            flagsOriginais = cameraOlhos.clearFlags;
            fundoOriginal = cameraOlhos.backgroundColor;
            mascaraOriginal = cameraOlhos.cullingMask;
            capturado = true;
        }
        private void RestaurarRender()
        {
            if (!capturado || !cameraOlhos) return;
            cameraOlhos.clearFlags = flagsOriginais;
            cameraOlhos.backgroundColor = fundoOriginal;
            cameraOlhos.cullingMask = mascaraOriginal;
            capturado = false;
        }
        private void LateUpdate()
        {
            if (!cameraOlhos) return;
            if (!capturado) Capturar();
            if (visao && visao.EmCameraEspecial) { Seguro = true; RestaurarRender(); Capturar(); return; }

            float near = Mathf.Max(.005f, cameraOlhos.nearClipPlane);
            float th = Mathf.Tan(cameraOlhos.fieldOfView * .5f * Mathf.Deg2Rad);
            float radius = Mathf.Max(.015f, near * Mathf.Sqrt(1f + th * th * (1f + cameraOlhos.aspect * cameraOlhos.aspect)) + margem);
            Vector3 pos = transform.position;
            // A sphere centered at the lens catches the vast majority of
            // near-plane penetration into colliders, regardless of rotation.
            int n = Physics.OverlapSphereNonAlloc(pos, radius, sobreposicoes, camadasCenario, QueryTriggerInteraction.Ignore);
            int collisions = 0;
            for (int i = 0; i < n; i++)
            {
                Collider c = sobreposicoes[i];
                if (!c || !c.enabled || !c.gameObject.activeInHierarchy) continue;
                if (raizScooby && c.transform.IsChildOf(raizScooby)) continue;
                // Sphere overlap alone is conservative; actual surface proximity
                // is checked with ClosestPoint, not object bounding-box center.
                Vector3 point = c.ClosestPoint(pos);
                if ((point - pos).sqrMagnitude <= radius * radius + 1e-5f) collisions++;
            }
            UltimaQuantidadeDeObstaculos = collisions;
            if (malhaScooby && Time.frameCount % frequenciaTesteMalha == 0)
                dentroMalha = DentroDaMalhaDeformada(pos);
            Seguro = collisions == 0 && !dentroMalha;
            if (bloquearVisaoSeInsegura && !Seguro)
            {
                cameraOlhos.cullingMask = 0;
                cameraOlhos.clearFlags = CameraClearFlags.SolidColor;
                cameraOlhos.backgroundColor = Color.black;
            }
            else
            {
                cameraOlhos.cullingMask = mascaraOriginal;
                cameraOlhos.clearFlags = flagsOriginais;
                cameraOlhos.backgroundColor = fundoOriginal;
            }
        }

        // Three ray parity checks against the REAL skinned mesh. Designed to
        // detect accidentally placing the lens inside a closed body. Open/non-
        // manifold meshes do NOT have a meaningful mathematical "inside";
        // those assets must be repaired in the 3D editor.
        private bool DentroDaMalhaDeformada(Vector3 worldEye)
        {
            if (malhaScooby == null || malhaScooby.sharedMesh == null) return false;
            Bounds bound = malhaScooby.bounds; bound.Expand(.08f);
            if (!bound.Contains(worldEye)) return false;
            try
            {
                if (malhaDeformada == null) malhaDeformada = new Mesh();
                malhaScooby.BakeMesh(malhaDeformada, true);
                Vector3[] vertices = malhaDeformada.vertices;
                if (triangulosScooby == null) triangulosScooby = malhaDeformada.triangles;
                Matrix4x4 m = malhaScooby.transform.localToWorldMatrix;
                Vector3[] rays = {
                    new Vector3(1f, .137f, .061f).normalized,
                    new Vector3(.047f, 1f, .103f).normalized,
                    new Vector3(.091f, .071f, 1f).normalized
                };
                int inside = 0;
                for (int r = 0; r < rays.Length; r++)
                {
                    int hits = 0;
                    for (int i = 0; i + 2 < triangulosScooby.Length; i += 3)
                    {
                        Vector3 a = m.MultiplyPoint3x4(vertices[triangulosScooby[i]]);
                        Vector3 b = m.MultiplyPoint3x4(vertices[triangulosScooby[i + 1]]);
                        Vector3 c = m.MultiplyPoint3x4(vertices[triangulosScooby[i + 2]]);
                        if (InterceptarRaioTriangulo(worldEye, rays[r], a, b, c)) hits++;
                    }
                    if ((hits & 1) == 1) inside++;
                }
                return inside >= 2;
            }
            catch (System.Exception ex)
            {
                if (diagnostico) Debug.LogWarning("[SR56] Nao foi possivel verificar interior do mesh: " + ex.Message, this);
                return false;
            }
        }

        private static bool InterceptarRaioTriangulo(Vector3 origin, Vector3 dir, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a;
            Vector3 p = Vector3.Cross(dir, ac);
            float det = Vector3.Dot(ab, p);
            if (Mathf.Abs(det) < 1e-8f) return false;
            float inv = 1f / det;
            Vector3 t = origin - a;
            float u = Vector3.Dot(t, p) * inv;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(t, ab);
            float v = Vector3.Dot(dir, q) * inv;
            return v >= 0f && u + v <= 1f && Vector3.Dot(ac, q) * inv > 1e-5f;
        }

        private void OnGUI()
        {
        if (Application.isPlaying && UnityEngine.GameObject.Find("SR_InGameHUD_V27") != null) return; // SR_V27_ONGUI_GUARD

            if (!diagnostico || Seguro) return;
            SRV273Proxy_C9C39EB819A07E.Label("SRV273Proxy_C9C39EB819A07E_178_0", new Rect(12, Screen.height - 48, 700, 30),
                "[SR56] Lente proxima a um collider. Visao 3D bloqueada preventivamente.");
        }
    }
}


// SR_V273_RELAY - ponte visual gerada automaticamente. Backup em ScriptBackups.
internal static class SRV273Proxy_C9C39EB819A07E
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

