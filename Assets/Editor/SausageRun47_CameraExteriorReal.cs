#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 47 - baseada na topologia ORIGINAL Scooby_SausageRun_Base.blend:
/// 8055 vertices, corpo longitudinal, cabeca em uma extremidade, patas na inferior.
/// Nao cria GameObjects e nao altera o FBX/Blender. Gera somente um Mesh.asset com
/// triangulos originais selecionados e o usa na camera de primeira pessoa.
/// </summary>
public sealed class SausageRun47_CameraExteriorReal : EditorWindow
{
    private Camera cameraOlhos;
    private Transform raizScooby;
    private SkinnedMeshRenderer skinned;
    private MeshFilter filtro;
    private string diagnostico = "Clique em Detectar. A cena nao e alterada ate Aplicar.";

    // Fracoes da malha; formato original Blender: focinho nos primeiros 15% do
    // comprimento longitudinal; patas dianteiras entre 15% e 35%, perto do chao.
    private float narizComprimento = 0.19f;
    private float narizAlturaMin = 0.57f;
    private float narizAlturaMax = 0.85f;
    private float narizLargura = 0.78f;
    private float patasComeco = 0.13f;
    private float patasFim = 0.36f;
    private float patasAltura = 0.39f;
    private bool desativarConflitos = true;
    private bool removerFalsoFocinho45 = true;
    private int triangulosPrevistos;

    [MenuItem("Sausage Run/47 - Scooby ORIGINAL: vista externa sem interior")]
    public static void Abrir() { GetWindow<SausageRun47_CameraExteriorReal>("Scooby 47 - Visao externa"); }

    [MenuItem("Tools/Scooby/47 - Camera sem interior (modelo real)")]
    public static void AbrirAlternativo() { Abrir(); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 47 | SCOOBY REAL EM PRIMEIRA PESSOA", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Corrige SOMENTE o que a camera renderiza. Nao move camera, nao altera WASD, animacoes, transform do Scooby, materiais ou ambiente. Utiliza TRIANGULOS DO FBX ORIGINAL, sem criar partes artificiais.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR SCOOBY / CAMERA / MALHA", GUILayout.Height(32))) Detectar();
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        raizScooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", raizScooby, typeof(Transform), true);
        skinned = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh (skinned)", skinned, typeof(SkinnedMeshRenderer), true);
        if (skinned == null) filtro = (MeshFilter)EditorGUILayout.ObjectField("MeshFilter (se nao rigado)", filtro, typeof(MeshFilter), true);

        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("Areas REAIS que a primeira pessoa podera desenhar", EditorStyles.boldLabel);
        narizComprimento = EditorGUILayout.Slider("Alcance focinho", narizComprimento, 0.06f, 0.30f);
        narizAlturaMin = EditorGUILayout.Slider("Altura inferior focinho", narizAlturaMin, 0.40f, 0.75f);
        narizAlturaMax = EditorGUILayout.Slider("Altura superior focinho", narizAlturaMax, 0.72f, 1f);
        narizLargura = EditorGUILayout.Slider("Largura focinho", narizLargura, 0.4f, 1f);
        patasComeco = EditorGUILayout.Slider("Inicio patas dianteiras", patasComeco, 0.07f, 0.27f);
        patasFim = EditorGUILayout.Slider("Fim patas dianteiras", patasFim, 0.25f, 0.5f);
        patasAltura = EditorGUILayout.Slider("Altura maxima patas", patasAltura, 0.18f, 0.55f);
        removerFalsoFocinho45 = EditorGUILayout.ToggleLeft("Remover objeto artificial da correcao 45 (se ainda existir)", removerFalsoFocinho45);
        desativarConflitos = EditorGUILayout.ToggleLeft("Desativar apenas scripts de renderizacao 43/44/45/46 conflitantes", desativarConflitos);
        EditorGUILayout.HelpBox("A camera renderiza somente faces originais do focinho e das patas; as partes laterais/internas da cabeca nao sao desenhadas nessa camera. Outras cameras continuam vendo o Scooby completo. O recorte pode mostrar bordas abruptas: ajuste os sliders e regenere, se preciso.", MessageType.None);
        using (new EditorGUI.DisabledScope(cameraOlhos == null || (skinned == null && filtro == null)))
        {
            if (GUILayout.Button("2. CONFERIR GEOMETRIA (sem alterar)", GUILayout.Height(27))) Conferir();
            if (GUILayout.Button("3. CRIAR BACKUP E APLICAR ETAPA 47", GUILayout.Height(38))) Aplicar();
        }
        EditorGUILayout.Space(7);
        EditorGUILayout.HelpBox(diagnostico, MessageType.None);
    }

    private static GameObject ProcurarNoScene(string nome)
    {
        Scene cena = SceneManager.GetActiveScene();
        foreach (GameObject r in cena.GetRootGameObjects())
        {
            GameObject encontrado = ProcurarRecursivo(r.transform, nome);
            if (encontrado != null) return encontrado;
        }
        return null;
    }

    private static GameObject ProcurarRecursivo(Transform t, string nome)
    {
        if (t.name == nome) return t.gameObject;
        for (int i = 0; i < t.childCount; i++)
        {
            GameObject v = ProcurarRecursivo(t.GetChild(i), nome);
            if (v != null) return v;
        }
        return null;
    }

    private void Detectar()
    {
        GameObject scooby = ProcurarNoScene("Scooby");
        GameObject olhos = ProcurarNoScene("Scooby_Visao_Olhos");
        raizScooby = scooby == null ? null : scooby.transform;
        cameraOlhos = olhos == null ? null : olhos.GetComponent<Camera>();
        if (raizScooby != null)
        {
            SkinnedMeshRenderer[] all = raizScooby.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            skinned = null;
            foreach (var r in all)
            {
                if (r.sharedMesh == null) continue;
                if (skinned == null || r.sharedMesh.vertexCount > skinned.sharedMesh.vertexCount)
                    skinned = r;
                if (r.name == "Scooby_Mesh") { skinned = r; break; }
            }
            filtro = null;
            if (skinned == null)
            {
                var mf = raizScooby.GetComponentsInChildren<MeshFilter>(true);
                foreach (var m in mf)
                    if (m.sharedMesh != null && (filtro == null || m.sharedMesh.vertexCount > filtro.sharedMesh.vertexCount)) filtro = m;
            }
        }
        Mesh mesh = Fonte();
        diagnostico = "Scooby: " + (raizScooby != null ? "OK" : "NAO ENCONTRADO") +
                      " | Camera: " + (cameraOlhos != null ? "OK" : "NAO ENCONTRADA") +
                      " | Mesh: " + (mesh != null ? mesh.name + " / " + mesh.vertexCount + " vertices" : "NAO ENCONTRADA");
        if (mesh != null && !mesh.isReadable) diagnostico += "\nERRO: FBX com Read/Write desativado. Ative Read/Write no Model Import Settings e clique Apply antes de prosseguir.";
        Repaint();
    }

    private Mesh Fonte()
    {
        var guard = raizScooby != null ? raizScooby.GetComponent<Scooby47SomenteMalhaOriginalNaCamera>() : null;
        if (guard != null && guard.malhaCompleta != null) return guard.malhaCompleta;
        return skinned != null ? skinned.sharedMesh : (filtro != null ? filtro.sharedMesh : null);
    }

    private struct Eixos
    {
        public int longo, vertical, largura, sinalFrente;
        public float frente, cauda, chao, teto, meioLargura, meiaLargura;
    }

    private static float Componente(Vector3 v, int indice)
    {
        return indice == 0 ? v.x : (indice == 1 ? v.y : v.z);
    }

    private static Eixos DetectarEixos(Vector3[] v)
    {
        Vector3 mn = v[0], mx = v[0];
        for (int i = 1; i < v.Length; i++) { mn = Vector3.Min(mn, v[i]); mx = Vector3.Max(mx, v[i]); }
        Vector3 extensao = mx - mn;
        int longo = 0;
        for (int j = 1; j < 3; j++) if (Componente(extensao, j) > Componente(extensao, longo)) longo = j;
        int vertical = -1;
        for (int j = 0; j < 3; j++) if (j != longo && (vertical < 0 || Componente(extensao, j) > Componente(extensao, vertical))) vertical = j;
        int largura = 3 - longo - vertical;
        float minL = Componente(mn, longo), maxL = Componente(mx, longo);
        float minV = Componente(mn, vertical), maxV = Componente(mx, vertical);
        float maxAltoNaEsquerda = minV, maxAltoNaDireita = minV;
        foreach (Vector3 p in v)
        {
            float l = Componente(p, longo), a = Componente(p, vertical);
            if (l < Mathf.Lerp(minL, maxL, 0.25f)) maxAltoNaEsquerda = Mathf.Max(maxAltoNaEsquerda, a);
            if (l > Mathf.Lerp(minL, maxL, 0.75f)) maxAltoNaDireita = Mathf.Max(maxAltoNaDireita, a);
        }
        // A cabeca e mais alta que a parte da cauda; por padrao Blender: -Y e frente.
        bool esquerdaFrente = maxAltoNaEsquerda >= maxAltoNaDireita;
        return new Eixos { longo = longo, vertical = vertical, largura = largura,
            sinalFrente = esquerdaFrente ? 1 : -1, frente = esquerdaFrente ? minL : maxL,
            cauda = esquerdaFrente ? maxL : minL, chao = minV, teto = maxV,
            meioLargura = (Componente(mn, largura) + Componente(mx, largura))*0.5f,
            meiaLargura = Mathf.Max(0.0001f,(Componente(mx, largura) - Componente(mn, largura))*0.5f)};
    }

    private bool Aceitar(Vector3 centro, Eixos e)
    {
        float comprimento = Mathf.Max(0.0001f, Mathf.Abs(e.cauda - e.frente));
        float fracL = (Componente(centro, e.longo) - e.frente) * e.sinalFrente / comprimento;
        float fracAltura = (Componente(centro, e.vertical)-e.chao) / Mathf.Max(0.0001f,e.teto-e.chao);
        float fracLargura = Mathf.Abs(Componente(centro, e.largura)-e.meioLargura) / e.meiaLargura;
        bool focinho = fracL >= -0.005f && fracL <= narizComprimento &&
                       fracAltura >= narizAlturaMin && fracAltura <= narizAlturaMax &&
                       fracLargura <= narizLargura;
        bool patas = fracL >= patasComeco && fracL <= patasFim &&
                     fracAltura <= patasAltura;
        return focinho || patas;
    }

    private Mesh CriarMalha(Mesh fonte, out int count)
    {
        Vector3[] vertices = fonte.vertices;
        if (vertices == null || vertices.Length == 0) throw new Exception("Mesh sem vertices. Ative Read/Write no FBX.");
        Eixos e = DetectarEixos(vertices);
        Mesh m = Instantiate(fonte);
        m.name = "Scooby47_TriangulosOriginais_VisaoFP";
        count = 0;
        for (int sub = 0; sub < fonte.subMeshCount; sub++)
        {
            int[] tri = fonte.GetTriangles(sub);
            List<int> idx = new List<int>(tri.Length / 3);
            for (int i = 0; i+2 < tri.Length; i+=3)
            {
                Vector3 centro = (vertices[tri[i]] + vertices[tri[i+1]] + vertices[tri[i+2]]) / 3f;
                if (!Aceitar(centro,e)) continue;
                idx.Add(tri[i]); idx.Add(tri[i+1]); idx.Add(tri[i+2]); count++;
            }
            m.SetTriangles(idx, sub, false);
        }
        // Mantem bounds originais para a animacao/skinning, nao recalcula as normais.
        m.bounds = fonte.bounds;
        return m;
    }

    private void Conferir()
    {
        Mesh fonte = Fonte();
        if (fonte == null) { diagnostico = "A malha nao foi encontrada.";return; }
        if (!fonte.isReadable) { diagnostico = "Ative Read/Write no importador FBX antes de continuar.";return; }
        try
        {
            Mesh tmp = CriarMalha(fonte, out triangulosPrevistos);
            DestroyImmediate(tmp);
            diagnostico = "Malha original: " + fonte.vertexCount + " vertices. \nTriangulos selecionados na malha real: " + triangulosPrevistos + ".\nNao foram criados objetos nem modificada a cena.";
            if (triangulosPrevistos < 40) diagnostico += "\nATENCAO: pouquissimas faces. Ajuste as regioes ou confira o modelo carregado.";
        }
        catch (Exception ex) { diagnostico = "ERRO: " + ex.Message; }
    }

    private void Aplicar()
    {
        Mesh fonte = Fonte();
        if (fonte == null || !fonte.isReadable || cameraOlhos == null || raizScooby == null)
        { EditorUtility.DisplayDialog("Scooby 47", "Selecione a camera, raiz e malha. O FBX precisa de Read/Write ligado.", "OK"); return; }
        Scene cena = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(cena.path)) { EditorUtility.DisplayDialog("Scooby 47", "Salve a cena antes de instalar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Scooby 47", "Criar backup e instalar renderizacao de faces do modelo real? Nenhum GameObject artificial sera criado.", "INSTALAR", "Cancelar")) return;
        try
        {
            // Backup real da cena em Assets, sem sobrescrever seu arquivo.
            string backupDir = "Assets/_SausageRun3D/Backups/Etapa47";
            Directory.CreateDirectory(backupDir);
            AssetDatabase.Refresh();
            string nomeScene = Path.GetFileNameWithoutExtension(cena.path);
            string backupScene = AssetDatabase.GenerateUniqueAssetPath(backupDir + "/" + nomeScene + "_antes47.unity");
            File.Copy(cena.path, backupScene);
            AssetDatabase.ImportAsset(backupScene);

            Mesh fp = CriarMalha(fonte, out int total);
            if (total < 40) { DestroyImmediate(fp);throw new Exception("Regioes selecionaram menos de 40 triangulos. Instalacao cancelada."); }
            string pasta = "Assets/_SausageRun3D/Models/Scooby/GeneratedFP47";
            Directory.CreateDirectory(pasta);
            AssetDatabase.Refresh();
            string caminho = AssetDatabase.GenerateUniqueAssetPath(pasta + "/Scooby47_Focinho_Patas_ModeloReal.asset");
            AssetDatabase.CreateAsset(fp,caminho);
            AssetDatabase.SaveAssets();

            Scooby47SomenteMalhaOriginalNaCamera guard = raizScooby.GetComponent<Scooby47SomenteMalhaOriginalNaCamera>();
            if (guard == null) guard = Undo.AddComponent<Scooby47SomenteMalhaOriginalNaCamera>(raizScooby.gameObject);
            Undo.RecordObject(guard, "Aplicar Scooby 47");
            guard.enabled = false;
            guard.cameraDosOlhos = cameraOlhos;
            guard.malhaAnimada = skinned;
            guard.malhaEstatica = filtro;
            guard.malhaCompleta = fonte;
            guard.malhaVisivelEmPrimeiraPessoa = fp;
            guard.enabled = true;
            EditorUtility.SetDirty(guard);

            Renderer renderer = skinned != null ? (Renderer)skinned : (filtro != null ? filtro.GetComponent<Renderer>() : null);
            if (renderer != null)
            {
                Undo.RecordObject(renderer, "Habilitar renderizacao original Scooby");
                renderer.enabled = true;
                renderer.forceRenderingOff = false;
                EditorUtility.SetDirty(renderer);
                Undo.RecordObject(cameraOlhos, "Restaurar camada da malha para Scooby FP");
                cameraOlhos.cullingMask |= (1 << renderer.gameObject.layer);
                EditorUtility.SetDirty(cameraOlhos);
            }
            if (removerFalsoFocinho45)
            {
                GameObject fake = ProcurarNoScene("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
                if (fake != null && fake.transform != raizScooby) Undo.DestroyObjectImmediate(fake);
            }
            if (desativarConflitos)
            {
                // Sao componentes das ETAPAS DE CAMERA, nao de movimentacao.
                foreach (var mb in raizScooby.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (mb == null || mb == guard) continue;
                    string tipo = mb.GetType().Name;
                    if (!(tipo.StartsWith("Scooby43", StringComparison.Ordinal) ||
                          tipo.StartsWith("Scooby44", StringComparison.Ordinal) ||
                          tipo.StartsWith("Scooby45", StringComparison.Ordinal) ||
                          tipo.StartsWith("Scooby46", StringComparison.Ordinal) ||
                          tipo == "ScoobyCamera43PrimeiraPessoa")) continue;
                    Undo.RecordObject(mb, "Desativar renderizacao anterior"); mb.enabled = false; EditorUtility.SetDirty(mb);
                }
            }
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            diagnostico = "ETAPA 47 APLICADA. Triangulos reais: " + total +
                          "\nBackup: " + backupScene + "\nMesh.asset gerado: " + caminho +
                          "\nWASD, movimentos e camera: sem alteracoes.";
            EditorUtility.DisplayDialog("Scooby 47", diagnostico + "\n\nTeste frente, cima e baixo no Play Mode.","OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Erro Scooby 47", ex.Message + "\nVerifique Console. Use o backup antes de retentar.", "OK");
        }
    }
}
#endif
