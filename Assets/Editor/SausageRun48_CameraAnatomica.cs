#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 48: remove conflitos de renderizacao 43..47 e posiciona a camera usando
/// a superficie EXTERNA da malha original. Nunca edita a malha, rig, fisica ou WASD.
/// Testes em Play Mode continuam obrigatorios: o Editor nao valida animacoes.
/// </summary>
public sealed class SausageRun48_CameraAnatomica : EditorWindow
{
    private Transform scooby;
    private Camera cameraOlhos;
    private SkinnedMeshRenderer malha;
    private Transform ossoCabeca;
    private Camera cameraAntiga;

    private bool frentePositivaZ = true;
    private float recuoProporcional = 0.14f;
    private float folgaSuperficie = 0.018f;
    private Vector3 ajusteFinoLocal = Vector3.zero;
    private bool desligarCameraAntiga = true;
    private bool apagarViewmodelArtificial = true;
    private bool abrirCenaNaCamera = true;
    private bool previewCalculado;
    private Vector3 propostaRaiz;
    private Vector3 pontaFocinhoRaiz;
    private string diagnostico = "Abra a cena e execute DETECTAR. Nao altera nada ate APLICAR.";
    private readonly List<string> conflitos = new List<string>();

    [MenuItem("Sausage Run/48 - Scooby: camera anatomica SEM RECORTES")]
    public static void Abrir() => GetWindow<SausageRun48_CameraAnatomica>("Scooby 48 - Camera anatomica");

    [MenuItem("Tools/Scooby/48 - Camera anatomica (alternativo)")]
    public static void AbrirAlternativo() => Abrir();

    private void OnEnable() { SceneView.duringSceneGui += DesenharPreviaNaCena; }
    private void OnDisable() { SceneView.duringSceneGui -= DesenharPreviaNaCena; }

    private void DesenharPreviaNaCena(SceneView view)
    {
        if (!previewCalculado || scooby == null) return;
        Vector3 olho = scooby.TransformPoint(propostaRaiz);
        Vector3 nariz = scooby.TransformPoint(pontaFocinhoRaiz);
        Handles.color = Color.green;
        Handles.SphereHandleCap(0, olho, Quaternion.identity, HandleUtility.GetHandleSize(olho) * 0.13f, EventType.Repaint);
        Handles.DrawDottedLine(olho, nariz, 4f);
        Handles.Label(olho + scooby.up * .045f, "48: CAMERA AQUI (fora da testa)");
        Handles.color = Color.yellow;
        Handles.Label(nariz, "Ponta do focinho real");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 48 | MODELO ORIGINAL, CAMERA FORA DA CABECA", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Remove os recortes e representacoes artificiais 44-47. O modelo 3D inteiro volta a ser desenhado na camera real. " +
            "A posicao proposta e obtida a partir da malha animada e do osso da cabeca. " +
            "O controlador WASD e o script de olhar vertical 41 nao sao alterados.", MessageType.Info);

        if (GUILayout.Button("1. DETECTAR HIERARQUIA E CONFLITOS", GUILayout.Height(30))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        malha = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Malha original (Skinned)", malha, typeof(SkinnedMeshRenderer), true);
        ossoCabeca = (Transform)EditorGUILayout.ObjectField("Osso da cabeca", ossoCabeca, typeof(Transform), true);
        cameraAntiga = (Camera)EditorGUILayout.ObjectField("CameraScooby antiga", cameraAntiga, typeof(Camera), true);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Calibracao sem deslocamento aleatorio", EditorStyles.boldLabel);
        frentePositivaZ = EditorGUILayout.Toggle("Focinho aponta para +Z local", frentePositivaZ);
        recuoProporcional = EditorGUILayout.Slider("Posicao atras da ponta do focinho", recuoProporcional, 0.07f, 0.25f);
        folgaSuperficie = EditorGUILayout.Slider("Folga ACIMA da superficie da testa (m)", folgaSuperficie, 0.008f, 0.05f);
        ajusteFinoLocal = EditorGUILayout.Vector3Field("Ajuste anatomico (Scooby local)", ajusteFinoLocal);
        EditorGUILayout.HelpBox(
            "Confira o sentido do focinho no Scene View. O ponto calculado fica fora da testa, " +
            "perto do plano dos olhos; pequenas correcoes podem ser necessarias conforme o rig. " +
            "Nao e um novo modelo de focinho.", MessageType.None);

        desligarCameraAntiga = EditorGUILayout.ToggleLeft("Desativar somente o componente Camera de CameraScooby (evitar duas imagens)", desligarCameraAntiga);
        apagarViewmodelArtificial = EditorGUILayout.ToggleLeft("Remover somente o objeto artificial 45_Scooby_Exterior_Apenas_PrimeiraPessoa", apagarViewmodelArtificial);
        abrirCenaNaCamera = EditorGUILayout.ToggleLeft("Selecionar e enquadrar camera apos aplicar", abrirCenaNaCamera);

        using (new EditorGUI.DisabledScope(scooby == null || cameraOlhos == null || malha == null || ossoCabeca == null))
        {
            if (GUILayout.Button("2. CALCULAR POSICAO EXTERNA (PREVIA SEM ALTERAR)", GUILayout.Height(32))) CalcularPrevia();
        }
        if (previewCalculado)
        {
            EditorGUILayout.LabelField("Ponto proposto na raiz", propostaRaiz.ToString("F4"));
            EditorGUILayout.LabelField("Ponta real do focinho (estimada)", pontaFocinhoRaiz.ToString("F4"));
            if (GUILayout.Button("VER POSICAO PROPOSTA NO SCENE VIEW (sem alterar Camera)"))
            {
                Vector3 pos = scooby.TransformPoint(propostaRaiz);
                Vector3 direcao = scooby.TransformDirection(frentePositivaZ ? Vector3.forward : Vector3.back);
                SceneView.lastActiveSceneView?.LookAt(pos, Quaternion.LookRotation(direcao, scooby.up), 0.2f);
                SceneView.RepaintAll();
            }
        }
        using (new EditorGUI.DisabledScope(!previewCalculado || EditorApplication.isPlaying))
        {
            if (GUILayout.Button("3. FAZER BACKUP E APLICAR CORRECAO 48", GUILayout.Height(42))) Aplicar();
        }
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Diagnostico", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(diagnostico, MessageType.None);
        if (conflitos.Count > 0)
        {
            EditorGUILayout.LabelField("Scripts de camera/renderizacao encontrados:");
            foreach (string c in conflitos) EditorGUILayout.LabelField("  " + c, EditorStyles.miniLabel);
        }
    }

    private static GameObject AcharObjeto(string nome)
    {
        foreach (GameObject raiz in SceneManager.GetActiveScene().GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t.gameObject;
        return null;
    }

    private static bool ScriptConflitante(string nome)
    {
        return nome == "ScoobyCabecaLivre40" || nome == "ScoobyCamera42Referencia" ||
               nome == "ScoobyCamera43PrimeiraPessoa" || nome == "Scooby44OcultacaoInterna" ||
               nome == "Scooby45VisaoExterna" || nome == "Scooby46ApenasFacesExternas" ||
               nome == "Scooby47SomenteMalhaOriginalNaCamera" || nome == "ScoobyEyeViewSettings";
    }

    private void Detectar()
    {
        GameObject r = AcharObjeto("Scooby");
        GameObject c = AcharObjeto("Scooby_Visao_Olhos");
        GameObject antiga = AcharObjeto("CameraScooby");
        scooby = r != null ? r.transform : null;
        cameraOlhos = c != null ? c.GetComponent<Camera>() : null;
        cameraAntiga = antiga != null ? antiga.GetComponent<Camera>() : null;
        malha = null;
        ossoCabeca = null;
        conflitos.Clear();
        if (scooby != null)
        {
            foreach (SkinnedMeshRenderer m in scooby.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (m.sharedMesh != null && (malha == null || m.sharedMesh.vertexCount > malha.sharedMesh.vertexCount)) malha = m;
            if (malha != null)
            {
                foreach (Transform b in malha.bones)
                {
                    if (b == null) continue;
                    string n = b.name.ToLowerInvariant();
                    if (n == "head" || n == "cabeca" || n == "cabeça" || n.EndsWith("_head") || n.Contains("head_bone"))
                    { ossoCabeca = b; break; }
                }
            }
            foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != null && (ScriptConflitante(b.GetType().Name) || b.GetType().Name == "ScoobyOlharVertical41"))
                    conflitos.Add((b.enabled ? "ATIVO: " : "desativado: ") + b.GetType().Name + " em " + b.name);
        }
        previewCalculado = false;
        diagnostico = "Raiz=" + (scooby ? "OK" : "AUSENTE") +
            " | Camera FP=" + (cameraOlhos ? "OK" : "AUSENTE") +
            " | SkinnedMesh=" + (malha ? malha.sharedMesh.name : "AUSENTE") +
            " | Head bone=" + (ossoCabeca ? ossoCabeca.name : "NAO ENCONTRADO") +
            "\nO script ScoobyOlharVertical41 sera PRESERVADO. " +
            "Se o modelo nao tiver osso Head, a instalacao e bloqueada para nao inventar coordenadas.";
        if (malha != null && malha.sharedMesh != null && !malha.sharedMesh.isReadable)
            diagnostico += "\nAtive Read/Write no FBX (Model Import Settings) se a previa falhar.";
        Repaint();
    }

    // Intersecao raio-triangulo bilateral (nao depende de MeshCollider nem da fisica).
    private static bool RaioTriangulo(Vector3 origem, Vector3 direcao, Vector3 a, Vector3 b, Vector3 c, out float distancia)
    {
        distancia = 0;
        Vector3 e1 = b - a, e2 = c - a;
        Vector3 p = Vector3.Cross(direcao, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < 1e-8f) return false;
        float inv = 1f / det;
        Vector3 t = origem - a;
        float u = Vector3.Dot(t, p) * inv;
        if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(t, e1);
        float v = Vector3.Dot(direcao, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        float dist = Vector3.Dot(e2, q) * inv;
        if (dist < 0f) return false;
        distancia = dist;
        return true;
    }

    private bool PrepararGeometria(out Mesh baked, out Vector3[] verticesLocal, out Bounds caixa)
    {
        baked = null;
        verticesLocal = null;
        caixa = new Bounds();
        if (malha == null || malha.sharedMesh == null || scooby == null) return false;
        baked = new Mesh { name = "SR48_Temporario_Analise" };
        try
        {
            malha.BakeMesh(baked, true);
            if (baked.vertexCount < 100 || baked.subMeshCount == 0) throw new Exception("Malha resultante incompleta.");
            Vector3[] v = baked.vertices;
            verticesLocal = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
                verticesLocal[i] = scooby.InverseTransformPoint(malha.transform.TransformPoint(v[i]));
            caixa = new Bounds(verticesLocal[0], Vector3.zero);
            for (int i = 1; i < verticesLocal.Length; i++) caixa.Encapsulate(verticesLocal[i]);
            return true;
        }
        catch (Exception e)
        {
            diagnostico = "Nao foi possivel ler a geometria animada: " + e.Message;
            if (baked != null) DestroyImmediate(baked);
            baked = null;
            return false;
        }
    }

    private void CalcularPrevia()
    {
        previewCalculado = false;
        if (!PrepararGeometria(out Mesh baked, out Vector3[] v, out Bounds bounds)) return;
        try
        {
            float sinal = frentePositivaZ ? 1f : -1f;
            float zPonta = frentePositivaZ ? bounds.max.z : bounds.min.z;
            float comprimento = Mathf.Max(0.01f, bounds.size.z);
            float zOlhos = zPonta - sinal * comprimento * recuoProporcional;
            float xOlhos = scooby.InverseTransformPoint(ossoCabeca.position).x;
            float topoCabeca = float.NegativeInfinity;
            float alturaOrigem = bounds.max.y + bounds.size.y + 1f;
            Vector3 origem = new Vector3(xOlhos, alturaOrigem, zOlhos);
            Vector3 baixo = Vector3.down;

            // Achar exatamente a superficie externa da testa sobre o ponto dos olhos:
            // interseccao mais alta, em vez de assumir uma altura fixa da camera.
            for (int sub = 0; sub < baked.subMeshCount; sub++)
            {
                int[] tris = baked.GetTriangles(sub);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    if (RaioTriangulo(origem, baixo, v[tris[i]], v[tris[i + 1]], v[tris[i + 2]], out float dist))
                        topoCabeca = Mathf.Max(topoCabeca, alturaOrigem - dist);
                }
            }
            if (float.IsNegativeInfinity(topoCabeca))
            {
                // Restrito a vertices da cabeca: nao usar teto do modelo inteiro / cauda.
                float margemZ = comprimento * 0.075f;
                float margemX = Mathf.Max(0.03f, bounds.size.x * 0.18f);
                foreach (Vector3 p in v)
                    if (Mathf.Abs(p.z - zOlhos) < margemZ && Mathf.Abs(p.x - xOlhos) < margemX)
                        topoCabeca = Mathf.Max(topoCabeca, p.y);
            }
            if (float.IsNegativeInfinity(topoCabeca))
                throw new Exception("Nao encontrei a superficie da testa. Selecione o osso Head e confira o eixo Z.");
            propostaRaiz = new Vector3(xOlhos, topoCabeca + folgaSuperficie, zOlhos) + ajusteFinoLocal;

            // Ponta real do focinho apenas como referencia de enquadramento.
            float melhor = float.NegativeInfinity;
            pontaFocinhoRaiz = Vector3.zero;
            foreach (Vector3 p in v)
            {
                float score = sinal * (p.z - bounds.center.z);
                if (p.y < bounds.min.y + bounds.size.y * .48f || p.y > bounds.min.y + bounds.size.y * .89f) continue;
                if (Mathf.Abs(p.x - xOlhos) > bounds.size.x * .18f) continue;
                if (score > melhor) { melhor = score; pontaFocinhoRaiz = p; }
            }
            if (float.IsNegativeInfinity(melhor)) pontaFocinhoRaiz = new Vector3(xOlhos, topoCabeca - bounds.size.y * .15f, zPonta);
            previewCalculado = true;
            diagnostico = "Previa calculada da malha ORIGINAL (" + baked.vertexCount + " vertices). " +
                "Testa externa Y=" + topoCabeca.ToString("F4") + ", olho=" + propostaRaiz.ToString("F4") +
                ", focinho=" + pontaFocinhoRaiz.ToString("F4") +
                "\nIMPORTANTE: confira no Scene View a orientacao do modelo. " +
                "Este teste geometrico foi executado em POSE ATUAL de Editor, nao em animacoes.";
            Repaint();
        }
        catch (Exception e) { diagnostico = "PREVIA CANCELADA: " + e.Message; }
        finally { DestroyImmediate(baked); }
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying || !previewCalculado || scooby == null || cameraOlhos == null || malha == null || ossoCabeca == null) return;
        Scene scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path))
        { EditorUtility.DisplayDialog("Scooby 48", "Salve a cena primeiro. Nenhuma alteracao feita.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Scooby 48 - Confirmar", 
            "O arquivo atual da cena sera copiado para backup.\n\n" +
            "A ferramenta desativara componentes de camera 40/42/43/44/45/46/47, " +
            "restaurara a malha completa e ancorara Scooby_Visao_Olhos ao osso Head. " +
            "WASD, fisica e animacoes NAO serao alterados.\n\n" +
            "Aplicar a previa " + propostaRaiz.ToString("F3") + "?", "FAZER BACKUP E APLICAR", "Cancelar")) return;

        string backupDir = "Assets/_SausageRun3D/Backups/Etapa48";
        Directory.CreateDirectory(backupDir);
        string backup = AssetDatabase.GenerateUniqueAssetPath(backupDir + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_antesEtapa48.unity");
        File.Copy(scene.path, backup);
        AssetDatabase.ImportAsset(backup);
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Etapa 48 - camera anatomica sem recortes");
        int inativos = 0;
        foreach (MonoBehaviour script in scooby.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (script == null || !ScriptConflitante(script.GetType().Name)) continue;
            // Antes de desligar 47, restaurar malha integral referenciada pelo controlador.
            if (script.GetType().Name == "Scooby47SomenteMalhaOriginalNaCamera")
            {
                SerializedObject so = new SerializedObject(script);
                SerializedProperty prop = so.FindProperty("malhaCompleta");
                Mesh original = prop != null ? prop.objectReferenceValue as Mesh : null;
                if (original != null && malha != null && malha.sharedMesh != original)
                { Undo.RecordObject(malha, "Restaurar malha completa"); malha.sharedMesh = original; }
            }
            if (script.enabled)
            {
                Undo.RecordObject(script, "Desativar controlador conflitante");
                script.enabled = false;
                EditorUtility.SetDirty(script);
                inativos++;
            }
        }

        if (apagarViewmodelArtificial)
        {
            GameObject falso = AcharObjeto("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
            if (falso != null && falso.transform != scooby) Undo.DestroyObjectImmediate(falso);
        }

        Undo.RecordObject(malha, "Renderizar malha verdadeira do Scooby");
        malha.enabled = true;
        malha.forceRenderingOff = false;
        EditorUtility.SetDirty(malha);
        Undo.RecordObject(cameraOlhos, "Restaurar renderizacao do Scooby verdadeiro");
        cameraOlhos.cullingMask |= (1 << malha.gameObject.layer);
        foreach (Renderer r in scooby.GetComponentsInChildren<Renderer>(true))
            if (r != null && !r.name.StartsWith("45_", StringComparison.Ordinal))
                cameraOlhos.cullingMask |= (1 << r.gameObject.layer);
        cameraOlhos.enabled = true;
        EditorUtility.SetDirty(cameraOlhos);

        // Um transform VAZIO de referencia anatômica fica sob o osso Head.
        // Ele compensa a orientacao do bone importado, enquanto a camera possui
        // rotacao local zero. O script 41 continua controlando SOMENTE o pitch.
        Transform ancora = ossoCabeca.Find("SR48_AncoragemOcular");
        if (ancora == null)
        {
            GameObject go = new GameObject("SR48_AncoragemOcular");
            Undo.RegisterCreatedObjectUndo(go, "Criar referencia ocular sem renderizacao");
            Undo.SetTransformParent(go.transform, ossoCabeca, "Ancorar aos movimentos da cabeca");
            ancora = go.transform;
        }
        Undo.RecordObject(ancora, "Posicionar referencia externa aos olhos");
        ancora.position = scooby.TransformPoint(propostaRaiz);
        Vector3 direcao = scooby.TransformDirection(frentePositivaZ ? Vector3.forward : Vector3.back);
        ancora.rotation = Quaternion.LookRotation(direcao, scooby.up);
        ancora.localScale = Vector3.one;
        Undo.SetTransformParent(cameraOlhos.transform, ancora, "Camera FP segue referencia ocular");
        Undo.RecordObject(cameraOlhos.transform, "Camera FP no ponto ocular real");
        cameraOlhos.transform.localPosition = Vector3.zero;
        cameraOlhos.transform.localRotation = Quaternion.identity;
        EditorUtility.SetDirty(ancora);
        EditorUtility.SetDirty(cameraOlhos.transform);

        if (desligarCameraAntiga && cameraAntiga != null && cameraAntiga != cameraOlhos)
        {
            Undo.RecordObject(cameraAntiga, "Desativar renderizacao camera redundante");
            cameraAntiga.enabled = false;
            var ouvinte = cameraAntiga.GetComponent<AudioListener>();
            if (ouvinte != null)
            { Undo.RecordObject(ouvinte, "Evitar dois AudioListeners"); ouvinte.enabled = false; }
        }
        var listenerFP = cameraOlhos.GetComponent<AudioListener>();
        if (listenerFP != null && !listenerFP.enabled)
        { Undo.RecordObject(listenerFP, "Restaurar AudioListener principal"); listenerFP.enabled = true; }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        diagnostico = "Aplicado na CENA atual. Backup: " + backup +
            "\nComponentes antigos desativados: " + inativos +
            ".\nSkinned Mesh completo, materiais, colisores e WASD preservados. " +
            "\nProximo passo: validar 12 casos no Play Mode. Isto NAO significa que a validacao passou.";
        if (abrirCenaNaCamera)
        {
            Selection.activeObject = cameraOlhos.gameObject;
            SceneView.lastActiveSceneView?.FrameSelected();
        }
        Debug.Log("[Scooby 48] " + diagnostico, cameraOlhos);
        EditorUtility.DisplayDialog("Scooby 48", diagnostico, "OK");
        Detectar();
    }
}
#endif
