using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace SausageRun55
{
    /// <summary>
    /// Reproduz os DOIS esbocos do usuario no espaco da tela:
    /// - frente/cima: orelhas laterais, focinho curto inferior e nariz preto;
    /// - baixo: mesmo focinho reduzido, ambas as patinhas dianteiras.
    /// Desenha malha 2D opaca em Canvas ScreenSpaceOverlay. NAO usa a geometria
    /// recortada do cachorro, nao mexe em camera, mouse, colliders ou WASD.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    [DisallowMultipleComponent]
    public sealed class SR55VisaoEsboco : MaskableGraphic
    {
        [Header("Camera original")]
        public Camera cameraOlhos;
        public Transform raizScooby;
        public Canvas tela;
        [Header("Cores — ajustaveis conforme Scooby real")]
        public Color pelo = new Color(.735f, .441f, .288f, 1f);
        public Color peloSombra = new Color(.57f, .292f, .177f, 1f);
        public Color peloLuz = new Color(.795f, .522f, .359f, 1f);
        public Color contorno = new Color(.275f, .137f, .097f, 1f);
        public Color nariz = new Color(.075f, .061f, .055f, 1f);
        [Header("Geometria em tela")]
        [Range(.17f, .44f)] public float alturaFocinhoFrente = .412f;
        [Range(.08f, .25f)] public float alturaFocinhoBaixo = .115f;
        [Range(.10f, .23f)] public float meiaLarguraFocinhoFrente = .157f;
        [Range(.06f, .15f)] public float meiaLarguraFocinhoBaixo = .091f;
        [Range(.05f, .17f)] public float larguraOrelha = .103f;
        [Range(.05f, .15f)] public float larguraPatas = .105f;
        [Range(8f, 55f)] public float iniciarPatasGraus = 18f;
        [Range(40f, 86f)] public float patasCompletasGraus = 64f;
        [Header("Controle")]
        public bool ocultarEmBau = true;
        public bool movimentoRespiracao = false;
        [Range(0f, .005f)] public float amplitudeRespiracao = .0014f;
        public bool modoBauAtivo;

        private float quantoBaixo;
        private float ultimoBaixo = -1f;
        private float ultimaRespiracao;
        private Canvas canvasOriginal;
        private Behaviour guardEspecial;
        private FieldInfo flagBau;
        private Color paletaAnterior;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
            if (cameraOlhos == null) cameraOlhos = Camera.main;
            if (tela == null) tela = GetComponentInParent<Canvas>();
            LocalizarCameraEspecial();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            raycastTarget = false;
        }

        public void DefinirBauAtivo(bool ativo) { modoBauAtivo = ativo; AtualizarVisibilidade(); }

#if UNITY_EDITOR
        // Apenas no Editor: permita comparar as duas imagens antes do Play Mode.
        public void DefinirPreviaEditor(bool olhandoParaBaixo)
        {
            if (Application.isPlaying) return;
            quantoBaixo = olhandoParaBaixo ? 1f : 0f;
            ultimoBaixo = quantoBaixo;
            SetVerticesDirty();
        }
#endif

        private void LocalizarCameraEspecial()
        {
            guardEspecial = null;
            flagBau = null;
            if (cameraOlhos == null) return;
            foreach (MonoBehaviour c in cameraOlhos.GetComponents<MonoBehaviour>())
            {
                if (c == null || c.GetType().Name != "SR53CameraExteriorGuard") continue;
                guardEspecial = c;
                flagBau = c.GetType().GetField("cameraEspecialAtiva", BindingFlags.Public | BindingFlags.Instance);
                break;
            }
        }

        private void LateUpdate()
        {
            if (cameraOlhos == null) return;
            // Angulo medido no mundo: funciona independente de yaw e roll da camera.
            float pitchBaixo = -Mathf.Asin(Mathf.Clamp(Vector3.Dot(cameraOlhos.transform.forward, Vector3.up), -1f, 1f)) * Mathf.Rad2Deg;
            float min = Mathf.Min(iniciarPatasGraus, patasCompletasGraus - 1f);
            float max = Mathf.Max(patasCompletasGraus, min + 1f);
            float normalizado = Mathf.Clamp01((pitchBaixo - min) / (max - min));
            float novo = normalizado * normalizado * (3f - 2f * normalizado);
            float pulso = movimentoRespiracao ? Mathf.Sin(Time.time * 2.3f) * amplitudeRespiracao : 0f;
            if (Mathf.Abs(novo - ultimoBaixo) > .0001f || Mathf.Abs(pulso - ultimaRespiracao) > .0001f)
            {
                ultimoBaixo = novo;
                quantoBaixo = novo;
                ultimaRespiracao = pulso;
                SetVerticesDirty();
            }
            AtualizarVisibilidade();
        }

        private void AtualizarVisibilidade()
        {
            if (tela == null) return;
            bool bau = modoBauAtivo;
            if (ocultarEmBau && guardEspecial != null && flagBau != null && guardEspecial.isActiveAndEnabled)
            {
                try { bau |= (bool)flagBau.GetValue(guardEspecial); }
                catch { /* campo foi removido em outra versao: manter estado manual */ }
            }
            bool renderizar = cameraOlhos != null && cameraOlhos.isActiveAndEnabled && !bau;
            if (tela.enabled != renderizar) tela.enabled = renderizar;
        }

        private static Color ComAlpha(Color c, float alpha)
        {
            c.a = Mathf.Clamp01(c.a * alpha);
            return c;
        }

        private Vector3 Pos(float x, float y)
        {
            Rect r = rectTransform.rect;
            return new Vector3(r.xMin + x * r.width, r.yMin + y * r.height, 0f);
        }

        private void Tri(VertexHelper vh, Vector2 a, Color ca, Vector2 b, Color cb, Vector2 c, Color cc)
        {
            int id = vh.currentVertCount;
            vh.AddVert(Pos(a.x, a.y), ca, Vector2.zero);
            vh.AddVert(Pos(b.x, b.y), cb, Vector2.zero);
            vh.AddVert(Pos(c.x, c.y), cc, Vector2.zero);
            vh.AddTriangle(id, id + 1, id + 2);
        }

        private void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color aColor, Color bColor, Color cColor, Color dColor)
        {
            int id = vh.currentVertCount;
            vh.AddVert(Pos(a.x, a.y), aColor, Vector2.zero);
            vh.AddVert(Pos(b.x, b.y), bColor, Vector2.zero);
            vh.AddVert(Pos(c.x, c.y), cColor, Vector2.zero);
            vh.AddVert(Pos(d.x, d.y), dColor, Vector2.zero);
            vh.AddTriangle(id, id + 1, id + 2);
            vh.AddTriangle(id, id + 2, id + 3);
        }

        private void Linha(VertexHelper vh, Vector2 a, Vector2 b, float espessura, Color c)
        {
            Vector2 delta = b - a;
            if (delta.sqrMagnitude < 1e-9f) return;
            // Espessura aproximadamente uniforme em pixels, independente do aspect ratio.
            Rect r = rectTransform.rect;
            Vector2 pixelDelta = new Vector2(delta.x * r.width, delta.y * r.height).normalized;
            Vector2 normal = new Vector2(-pixelDelta.y * espessura / Mathf.Max(1f, r.width),
                                          pixelDelta.x * espessura / Mathf.Max(1f, r.height));
            Quad(vh, a + normal, b + normal, b - normal, a - normal, c, c, c, c);
        }

        private void Elipse(VertexHelper vh, Vector2 centro, float rx, float ry, Color c, int lados = 24)
        {
            for (int k = 0; k < lados; k++)
            {
                float a = 2f * Mathf.PI * k / lados;
                float b = 2f * Mathf.PI * (k + 1) / lados;
                Tri(vh, centro, c,
                    centro + new Vector2(rx * Mathf.Cos(a), ry * Mathf.Sin(a)), c,
                    centro + new Vector2(rx * Mathf.Cos(b), ry * Mathf.Sin(b)), c);
            }
        }

        private float ContornoOrelha(float y)
        {
            // Banda periferica — contorno reproduz orelhas caidas dos esbocos.
            float[] ys = { 0f, .14f, .34f, .54f, .70f, .81f, .89f, .94f, 1f };
            float[] xs = { .052f, .048f, .050f, .077f, .096f, .090f, .060f, .018f, .005f };
            for (int i = 0; i < ys.Length - 1; i++)
                if (y <= ys[i + 1]) return Mathf.Lerp(xs[i], xs[i + 1], Mathf.InverseLerp(ys[i], ys[i + 1], y)) * (larguraOrelha / .103f);
            return xs[xs.Length - 1] * (larguraOrelha / .103f);
        }

        private void DesenharOrelha(VertexHelper vh, bool esquerda)
        {
            const int n = 32;
            Vector2 anterior = Vector2.zero;
            for (int i = 0; i <= n; i++)
            {
                float y = i / (float)n;
                float x = ContornoOrelha(y);
                float xi = esquerda ? x : 1f - x;
                float xo = esquerda ? -.008f : 1.008f;
                Vector2 borda = new Vector2(xi, y);
                if (i > 0)
                {
                    float yp = (i - 1) / (float)n;
                    float xm = esquerda ? ContornoOrelha(yp) : 1f - ContornoOrelha(yp);
                    Quad(vh, new Vector2(xo, yp), new Vector2(xm, yp), borda, new Vector2(xo, y),
                         peloSombra, peloLuz, pelo, peloSombra);
                    Linha(vh, anterior, borda, 2.9f, contorno);
                }
                anterior = borda;
            }
            // Pliegue da orelha, longe do meio da imagem.
            float ox = esquerda ? .020f : .980f;
            Linha(vh, new Vector2(ox, .91f), new Vector2(ox + (esquerda ? .022f : -.022f), .86f), 2.0f, peloSombra);
        }

        private void DesenharFocinho(VertexHelper vh)
        {
            float t = quantoBaixo;
            float alto = Mathf.Lerp(alturaFocinhoFrente, alturaFocinhoBaixo, t) + ultimaRespiracao;
            float meio = Mathf.Lerp(meiaLarguraFocinhoFrente, meiaLarguraFocinhoBaixo, t);
            float topoLargura = Mathf.Lerp(.043f, .041f, t);
            const int n = 18;
            Vector2 prevLeft = Vector2.zero, prevRight = Vector2.zero;
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n;
                float y = Mathf.Lerp(-.015f, alto, u);
                // Levemente curvado: estreito perto da ponta, largo junto ao focinho.
                float lateral = Mathf.Lerp(meio, topoLargura, Mathf.Pow(u, 1.48f));
                Vector2 left = new Vector2(.5f - lateral, y);
                Vector2 right = new Vector2(.5f + lateral, y);
                Vector2 center = new Vector2(.5f, y);
                if (i > 0)
                {
                    float yp = Mathf.Lerp(-.015f, alto, (i - 1) / (float)n);
                    Quad(vh, prevLeft, new Vector2(.5f, yp), center, left, peloSombra, peloLuz, peloLuz, peloSombra);
                    Quad(vh, new Vector2(.5f, yp), prevRight, right, center, peloLuz, peloSombra, peloSombra, peloLuz);
                    Linha(vh, prevLeft, left, 2.3f, contorno);
                    Linha(vh, prevRight, right, 2.3f, contorno);
                }
                prevLeft = left;
                prevRight = right;
            }
            Elipse(vh, new Vector2(.5f, alto - .006f), Mathf.Lerp(.048f, .041f, t), Mathf.Lerp(.023f, .017f, t), contorno, 24);
            Elipse(vh, new Vector2(.5f, alto - .003f), Mathf.Lerp(.043f, .036f, t), Mathf.Lerp(.020f, .014f, t), nariz, 24);
            Elipse(vh, new Vector2(.492f, alto + .003f), .012f, .005f, new Color(.22f,.20f,.18f,1f), 16);
        }

        private void DesenharPata(VertexHelper vh, bool esquerda)
        {
            float vis = quantoBaixo;
            if (vis < .004f) return;
            float centro = esquerda ? .235f : .765f;
            float largura = larguraPatas;
            float surgimento = Mathf.Lerp(-.30f, 0f, vis);
            float baixo = surgimento - .04f;
            float top = surgimento + .235f;
            float alpha = Mathf.Clamp01(vis * 2.2f);
            Color cor = ComAlpha(pelo, alpha), sombra = ComAlpha(peloSombra, alpha), luz = ComAlpha(peloLuz, alpha), borda = ComAlpha(contorno, alpha);
            // Pata curta e compacta; contorno externo convexo e sem recortes.
            Vector2[] pts = {
                new Vector2(centro - largura*.50f, baixo),
                new Vector2(centro - largura*.49f, top-.064f),
                new Vector2(centro - largura*.35f, top-.021f),
                new Vector2(centro - largura*.08f, top+.005f),
                new Vector2(centro + largura*.26f, top-.008f),
                new Vector2(centro + largura*.47f, top-.060f),
                new Vector2(centro + largura*.48f, baixo)
            };
            Vector2 medio = new Vector2(centro, top-.15f);
            for(int i=0;i<pts.Length;i++) Tri(vh, medio,luz,pts[i], i==0||i==6?sombra:cor,pts[(i+1)%pts.Length],cor);
            for (int i=1;i<6;i++) Linha(vh,pts[i],pts[i+1],2f,borda);
            // Tres dedos e unhas discretas seguindo o desenho das patas.
            for (int k=-1;k<=1;k++)
            {
                float x = centro + k * largura * .257f;
                float ajuste = k == 0 ? .018f : -.002f;
                Elipse(vh,new Vector2(x,top-.033f+ajuste),largura*.155f,.040f,cor,12);
                Elipse(vh,new Vector2(x,top+.002f+ajuste),largura*.090f,.018f,borda,12);
                Tri(vh,new Vector2(x-largura*.065f,top+.005f+ajuste),borda,
                       new Vector2(x,top+.035f+ajuste),borda,
                       new Vector2(x+largura*.065f,top+.005f+ajuste),borda);
            }
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (rectTransform.rect.width <= 0f || rectTransform.rect.height <= 0f) return;
            DesenharOrelha(vh, true);
            DesenharOrelha(vh, false);
            DesenharPata(vh, true);
            DesenharPata(vh, false);
            DesenharFocinho(vh);
        }
    }
}
