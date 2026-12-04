using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun3D.InGameV38
{
    /// <summary>
    /// Marco de retorno VISUAL: nao substitui CasinhaScoobyObjetivo nem entrega uma vitoria falsa.
    /// O evento de retorno continua sendo executado exclusivamente pelo jogo original.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SR38VictoryBeacon : MonoBehaviour
    {
        [Header("Cena")]
        public Transform doghouse;
        public Transform scooby;
        public Transform targetPoint;

        [Header("Comportamento")]
        public bool ballAcquired;
        public bool hideAtCloseDistance = false; // Legado V38.2: proximidade nao esconde mais a chegada.
        [Range(.3f, 2f)] public float closeDistance = .75f;
        [Range(.05f, .30f)] public float bobAmplitude = .11f;
        [Range(.45f, 1.5f)] public float arrowBaseHeight = .73f;
        [Range(.5f, 3f)] public float bobFrequency = 1.25f;
        public bool gentleRotation = true;
        [Tooltip("Somente visual: para vitoria real, mantenha o script existente da casinha.")]
        public bool isVictoryConfirmed;

        private Transform arrow;
        private Transform labelPivot;
        private TextMesh label;
        private Transform readableLabelPivot;
        private Canvas readableCanvas;
        private Text readableText;
        private bool visualsVisible;
        private Camera currentCamera;
        private float nextCameraLookup;
        private Transform ring;
        private readonly List<Transform> glints = new List<Transform>();
        private readonly List<Renderer> renderers = new List<Renderer>();
        private Material gold, teal, cream, mint;
        private float theta;
        private bool built;
        private bool hasMaterials;
        private bool createdRuntimeMaterials;

        // Chamado pelo instalador com o Play desligado. Gera geometria REAL
        // na Scene; materiais e malhas sao salvos como Assets pelo instalador.
        public void GenerateForSceneEdit()
        {
            BuildVisuals();
            // A cena salva NUNCA deve mostrar o checkpoint antes de Scooby pegar a bolinha.
            ballAcquired = false;
            isVictoryConfirmed = false;
            EnsureReadableLabel();
            UpdateStatusText();
            ApplyVisibility(false);
        }

        // Utilizado pelo instalador V38.2 apos atualizar a cena existente.
        public void RepairForV382()
        {
            if (!built) BuildVisuals();
            if (!built) return;
            EnsureReadableLabel();
            hideAtCloseDistance = false;
            ballAcquired = false;
            isVictoryConfirmed = false;
            UpdateStatusText();
            ApplyVisibility(false);
        }


        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(.40f, 1f, .72f, .65f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up*.05f, .47f);
        }

        public void SetBallAcquired(bool yes)
        {
            ballAcquired = yes;
            UpdateStatusText();
            ApplyVisibility(ballAcquired);
            if (ballAcquired && !currentCamera) currentCamera = Camera.main;
        }
        public void OnGameVictory()
        {
            isVictoryConfirmed = true;
            ballAcquired = true;
            UpdateStatusText();
            ApplyVisibility(true);
        }
        public void ResetCheckpoint()
        {
            ballAcquired = false;
            isVictoryConfirmed = false;
            UpdateStatusText();
            ApplyVisibility(false);
        }

        private void Awake()
        {
            BuildVisuals();
            // Reinicio de fase: respeita o estado serializado (por padrao: false).
            // A confirmacao de coleta vem do SR38BallHUD / evento original.
            ApplyVisibility(ballAcquired);
        }
        private void OnEnable()
        {
            if (!built) BuildVisuals();
            ApplyVisibility(ballAcquired);
        }

        private void LateUpdate()
        {
            if (!built) BuildVisuals();
            // Defensivo contra alteracoes externas de SetActive/visibilidade:
            // a seta, placa, anel e brilhos sao um so conjunto condicional.
            if (!ballAcquired)
            {
                ApplyVisibility(false);
                return;
            }
            ApplyVisibility(true);
            if (!currentCamera && Time.unscaledTime >= nextCameraLookup)
            {
                currentCamera = Camera.main;
                if (!currentCamera)
                    foreach (Camera c in Camera.allCameras)
                        if (c && c.isActiveAndEnabled && c.targetTexture == null)
                        { currentCamera = c; break; }
                nextCameraLookup = Time.unscaledTime + .35f;
            }
            theta += Time.deltaTime * (Mathf.PI * 2f) * bobFrequency;
            if (arrow)
            {
                arrow.localPosition = new Vector3(0f, arrowBaseHeight + Mathf.Sin(theta) * bobAmplitude, 0f);
                arrow.localRotation = gentleRotation ? Quaternion.Euler(0f, Mathf.Sin(theta * .42f) * 8f, 0f) : Quaternion.identity;
                if (currentCamera)
                {
                    Vector3 facing = currentCamera.transform.position - arrow.position;
                    facing.y = 0f;
                    if (facing.sqrMagnitude > .001f)
                        arrow.rotation = Quaternion.LookRotation(facing.normalized, Vector3.up);
                }
            }
            if (ring)
            {
                float s = 1f + .045f * Mathf.Sin(theta);
                ring.localScale = new Vector3(s, 1f, s);
            }
            for (int i = 0; i < glints.Count; i++)
            {
                Transform t = glints[i];
                if (!t) continue;
                float a = theta * .32f + i * Mathf.PI * .5f;
                t.localPosition = new Vector3(Mathf.Cos(a) * .44f, .08f + .045f * Mathf.Sin(theta + i), Mathf.Sin(a) * .44f);
                t.localScale = Vector3.one * (.042f + .012f * (.5f + .5f * Mathf.Sin(theta + i)));
            }
            if (readableLabelPivot && currentCamera)
            {
                // Canvas World Space de Unity: a orientacao correta e a MESMA da camera.
                // LookRotation(camera.position - canvas.position) virava o texto pelo verso,
                // fazendo CHEGADA aparecer espelhado. Camera.rotation conserva +X à direita.
                readableLabelPivot.rotation = currentCamera.transform.rotation;
                // Compensa uma eventual escala espelhada de um ascendente no prefab/casinha.
                float sign = readableLabelPivot.parent &&
                    readableLabelPivot.parent.localToWorldMatrix.determinant < 0f ? -1f : 1f;
                readableLabelPivot.localScale = new Vector3(.002f * sign, .002f, .002f);
                if (readableText && readableText.text != "CHEGADA") readableText.text = "CHEGADA";
            }
            // V38.6: a seta jamais desaparece por estar perto do personagem.
            // So a coleta da bolinha controla a visibilidade do conjunto.

        }

        private void BuildVisuals()
        {
            if (built) return;
            if (transform.Find("SR38_Anel"))
            {
                BindPrebuiltVisuals();
                return;
            }
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader) shader = Shader.Find("Unlit/Color");
            if (!shader) shader = Shader.Find("Sprites/Default");
            if (!shader) shader = Shader.Find("Standard");
            if (!shader) { Debug.LogWarning("SR38: Shader nao encontrado; verifique render pipeline."); return; }
            gold = CreateMaterial(shader, new Color(1f, .70f, .30f));
            teal = CreateMaterial(shader, new Color(.12f, .30f, .30f));
            cream = CreateMaterial(shader, new Color(1f, .93f, .77f));
            mint = CreateMaterial(shader, new Color(.37f, .94f, .72f));
            hasMaterials = true;
            createdRuntimeMaterials = Application.isPlaying;

            // Marca discreta sobre o piso. Sem colliders: nao atrapalha a movimentacao.
            ring = new GameObject("SR38_Anel").transform;
            ring.SetParent(transform, false);
            ring.localPosition = new Vector3(0,.035f,0);
            LineRenderer circle = ring.gameObject.AddComponent<LineRenderer>();
            circle.loop = true; circle.useWorldSpace = false;
            circle.positionCount = 49; circle.widthMultiplier = .035f;
            circle.numCornerVertices = 4; circle.material = mint;
            circle.startColor = circle.endColor = Color.white;
            for (int i = 0; i < 49; i++)
            {
                float angle = 2f * Mathf.PI * i / 48f;
                circle.SetPosition(i,new Vector3(.47f * Mathf.Cos(angle),0,.47f * Mathf.Sin(angle)));
            }
            renderers.Add(circle);
            for (int i = 0; i < 4; i++)
            {
                GameObject star = CreatePrimitive(PrimitiveType.Sphere, ring, "Brilho" + (i+1), mint,
                    Vector3.zero, Vector3.one * .047f);
                glints.Add(star.transform);
            }

            arrow = new GameObject("SR38_Seta_Flutuante").transform;
            arrow.SetParent(transform, false);
            arrow.localPosition = new Vector3(0,arrowBaseHeight,0);
            // Pequeno brasao arredondado: fundo teal + detalhes dourados.
            CreatePrimitive(PrimitiveType.Cube, arrow, "Placa_Fundo", teal, new Vector3(0,.30f,.02f), new Vector3(.83f,.39f,.08f));
            CreatePrimitive(PrimitiveType.Cube, arrow, "Placa_Borda", gold, new Vector3(0,.30f,.077f), new Vector3(.88f,.42f,.022f));
            CreatePrimitive(PrimitiveType.Cube, arrow, "Placa_Centro", teal, new Vector3(0,.30f,.09f), new Vector3(.83f,.37f,.029f));
            CreatePrimitive(PrimitiveType.Cube, arrow, "Haste", gold, new Vector3(0,-.06f,.065f), new Vector3(.125f,.27f,.078f));
            var arrowMesh = new GameObject("Ponta_Setinha", typeof(MeshFilter), typeof(MeshRenderer));
            arrowMesh.transform.SetParent(arrow, false);
            arrowMesh.transform.localPosition = new Vector3(0,-.255f,.082f);
            var filter = arrowMesh.GetComponent<MeshFilter>();
            Mesh mesh = new Mesh(); mesh.name = "SR38_Flecha_Triangular";
            mesh.vertices = new[] { new Vector3(-.29f,.10f,0), new Vector3(.29f,.10f,0), new Vector3(0,-.27f,0),
                new Vector3(.29f,.10f,0), new Vector3(-.29f,.10f,0), new Vector3(0,-.27f,0) };
            mesh.triangles = new[] { 0,1,2,3,4,5 }; mesh.RecalculateNormals();
            filter.sharedMesh = mesh;
            Renderer ar = arrowMesh.GetComponent<Renderer>(); ar.sharedMaterial = gold;
            renderers.Add(ar);

            labelPivot = new GameObject("Texto_Vitoria").transform;
            labelPivot.SetParent(arrow, false);
            labelPivot.localPosition = new Vector3(0,.32f,.12f);
            GameObject textGo = new GameObject("Texto",typeof(TextMesh));
            textGo.transform.SetParent(labelPivot,false);
            textGo.transform.localRotation = Quaternion.identity;
            textGo.transform.localPosition = new Vector3(0,0,.05f);
            label = textGo.GetComponent<TextMesh>();
            Font builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (builtinFont)
            {
                label.font = builtinFont;
                var textRenderer = textGo.GetComponent<MeshRenderer>();
                if (textRenderer) textRenderer.sharedMaterial = builtinFont.material;
            }
            label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center;
            label.fontSize = 64; label.characterSize = .018f; label.color = new Color(1f,.93f,.77f);
            built = true;
            EnsureReadableLabel();
            UpdateStatusText();
            ApplyVisibility(ballAcquired);
        }

        private void BindPrebuiltVisuals()
        {
            ring = transform.Find("SR38_Anel");
            arrow = transform.Find("SR38_Seta_Flutuante");
            glints.Clear();
            renderers.Clear();
            if (ring)
                for (int i=1; i<=4; i++)
                {
                    Transform t=ring.Find("Brilho"+i);
                    if (t) glints.Add(t);
                }
            if (arrow)
            {
                labelPivot=arrow.Find("Texto_Vitoria");
                if (labelPivot) label=labelPivot.GetComponentInChildren<TextMesh>(true);
                foreach (Renderer r in arrow.GetComponentsInChildren<Renderer>(true))
                    if (r && (!label || r.gameObject != label.gameObject)) renderers.Add(r);
            }
            if (ring)
                foreach (Renderer r in ring.GetComponentsInChildren<Renderer>(true))
                    if (r) renderers.Add(r);
            built = true;
            EnsureReadableLabel();
            UpdateStatusText();
            ApplyVisibility(ballAcquired);
        }

        private static Material CreateMaterial(Shader shader, Color color)
        {
            var mat = new Material(shader);
            mat.name = "SR38_Victory_" + ColorUtility.ToHtmlStringRGB(color);
            mat.color = color;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        private GameObject CreatePrimitive(PrimitiveType kind, Transform parent, string name,
            Material material, Vector3 localPosition, Vector3 scale)
        {
            GameObject o = GameObject.CreatePrimitive(kind);
            o.name = name; o.transform.SetParent(parent, false);
            o.transform.localPosition = localPosition; o.transform.localRotation = Quaternion.identity;
            o.transform.localScale = scale;
            var collider = o.GetComponent<Collider>();
            if (collider)
            {
                collider.enabled = false;
                if (Application.isPlaying) Destroy(collider);
                else DestroyImmediate(collider);
            }
            Renderer r = o.GetComponent<Renderer>(); if (r) { r.sharedMaterial = material; renderers.Add(r); }
            return o;
        }

        private void EnsureReadableLabel()
        {
            if (!arrow) return;
            if (label)
            {
                Renderer legacyRenderer = label.GetComponent<Renderer>();
                if (legacyRenderer) legacyRenderer.enabled = false;
            }
            readableLabelPivot = arrow.Find("SR382_ChegadaSempreLegivel");
            if (!readableLabelPivot)
            {
                GameObject world = new GameObject("SR382_ChegadaSempreLegivel", typeof(RectTransform),
                    typeof(Canvas), typeof(CanvasScaler));
                world.transform.SetParent(arrow, false);
                readableLabelPivot = world.transform;
                readableLabelPivot.localPosition = new Vector3(0f, .30f, .14f);
                readableLabelPivot.localRotation = Quaternion.identity;
                readableLabelPivot.localScale = Vector3.one * .0020f;
                RectTransform root = world.GetComponent<RectTransform>();
                root.sizeDelta = new Vector2(400, 140);
                Canvas c = world.GetComponent<Canvas>();
                c.renderMode = RenderMode.WorldSpace;
                c.overrideSorting = true;
                c.sortingOrder = 110;
                CanvasScaler scaler = world.GetComponent<CanvasScaler>();
                scaler.dynamicPixelsPerUnit = 20f;
                GameObject textObj = new GameObject("CHEGADA", typeof(RectTransform), typeof(Text));
                textObj.transform.SetParent(readableLabelPivot, false);
                RectTransform tr = textObj.GetComponent<RectTransform>();
                tr.anchorMin = Vector2.zero;
                tr.anchorMax = Vector2.one;
                tr.offsetMin = tr.offsetMax = Vector2.zero;
                Text txt = textObj.GetComponent<Text>();
                txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                txt.fontSize = 57;
                txt.fontStyle = FontStyle.Bold;
                txt.alignment = TextAnchor.MiddleCenter;
                txt.color = new Color(1f, .94f, .80f);
                txt.raycastTarget = false;
                txt.horizontalOverflow = HorizontalWrapMode.Overflow;
                txt.verticalOverflow = VerticalWrapMode.Overflow;
                var shadow = textObj.AddComponent<Shadow>();
                shadow.effectDistance = new Vector2(2f,-2f);
                shadow.effectColor = new Color(0,0,0,.60f);
            }
            readableCanvas = readableLabelPivot.GetComponent<Canvas>();
            readableText = readableLabelPivot.GetComponentInChildren<Text>(true);
            if (readableText) readableText.text = "CHEGADA";
        }

        // Esta funcao afeta a geometria SOMENTE do checkpoint V38.
        // O componente raiz permanece ligado para poder receber SetBallAcquired(true).
        private void ApplyVisibility(bool shouldShow)
        {
            visualsVisible = shouldShow;
            if (arrow && arrow.gameObject.activeSelf != shouldShow)
                arrow.gameObject.SetActive(shouldShow);
            if (ring && ring.gameObject.activeSelf != shouldShow)
                ring.gameObject.SetActive(shouldShow);
            if (label)
            {
                Renderer legacyRenderer = label.GetComponent<Renderer>();
                if (legacyRenderer) legacyRenderer.enabled = false;
            }
            if (readableCanvas) readableCanvas.enabled = shouldShow;
            // Versoes anteriores deixavam Renderer.enabled=false ao se aproximar.
            // Restaurar explicitamente evita um checkpoint "sumido" mesmo com a raiz ativa.
            foreach (Renderer r in renderers)
                if (r && ((arrow && r.transform.IsChildOf(arrow)) ||
                          (ring && r.transform.IsChildOf(ring))))
                    r.enabled = shouldShow;
        }

        private void UpdateStatusText()
        {
            // Nunca "VOLTE AQUI" e nunca "VITORIA": texto invariavel solicitado.
            if (label) label.text = "CHEGADA";
            if (readableText) readableText.text = "CHEGADA";
        }

        private void OnDestroy()
        {
            // Materiais gerados no Editor viram Assets persistentes e JAMAIS
            // devem ser destruídos ao trocar de cena.
            if (!createdRuntimeMaterials) return;
            if (gold) Destroy(gold);
            if (teal) Destroy(teal);
            if (mint) Destroy(mint);
            if (cream) Destroy(cream);
        }
    }
}
