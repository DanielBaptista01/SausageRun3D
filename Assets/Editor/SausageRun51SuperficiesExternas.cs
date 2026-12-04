#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 51: camera passa a ter colisao exclusivamente visual com superfícies
/// (em PhysicsScene independente). Calibracao fisica da lente sobre o cranio real.
/// Nunca altera Rigidbody, CharacterController, materiais, meshes, WASD ou cenario.
/// </summary>
public sealed class SausageRun51SuperficiesExternas : EditorWindow
{
    private enum Eixo { AutoPeloOssoHead, XPositivo, XNegativo, ZPositivo, ZNegativo }
    private Transform scooby;
    private Camera cameraOlhos;
    private SkinnedMeshRenderer malha;
    private Transform ossoHead;
    private Eixo eixo = Eixo.AutoPeloOssoHead;
    private bool alinharVisaoAoFocinho = false;
    private bool desabilitarAntigos = true;
    private bool desabilitarCameraDuplicada = true;
    private float alturaCranio = 0.78f;
    private float pontoFrontal = 0.73f;
    private float raioCamera = 0.055f;
    private bool previaValida;
    private Vector3 lenteEmScooby;
    private Vector3 narizEmScooby;
    private Vector3 frenteEmScooby;
    private string resumo = "Clique em DETECTAR. Nada sera aplicado sem previa e backup.";
    private readonly List<string> scripts = new List<string>();

    [MenuItem("Sausage Run/51 - Camera: APENAS superficies externas", false, 51)]
    private static void Abrir() => GetWindow<SausageRun51SuperficiesExternas>("Scooby 51 - Externo");

    [MenuItem("Tools/Scooby/51 - Camera somente externa (alternativo)")]
    private static void AbrirTools() => Abrir();

    private void OnEnable()
    {
        SceneView.duringSceneGui += DesenharPrevia;
        Detectar();
    }
    private void OnDisable() { SceneView.duringSceneGui -= DesenharPrevia; }

    private static Transform Achar(string nome)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return null;
        foreach (GameObject go in scene.GetRootGameObjects())
            foreach (Transform tr in go.GetComponentsInChildren<Transform>(true))
                if (tr.name == nome) return tr;
        return null;
    }

    private static bool NomeHead(string n)
    {
        n = n.ToLowerInvariant();
        return n == "head" || n == "cabeca" || n == "cabeça" || n == "cranio" ||
               n == "skull" || n.EndsWith("_head") || n.Contains("head_bone");
    }

    private static bool ScriptAntigoQueInterfere(string nome)
    {
        // Nao desabilitar controlador WASD, IA, coleta ou o olhar vertical 41.
        return nome == "ScoobyCabecaLivre40" || nome == "ScoobyCamera42Referencia" ||
               nome == "ScoobyCamera43PrimeiraPessoa" || nome == "Scooby44OcultacaoInterna" ||
               nome == "Scooby45VisaoExterna" || nome == "Scooby46ApenasFacesExternas" ||
               nome == "Scooby47SomenteMalhaOriginalNaCamera" ||
               nome == "ScoobyEyeViewSettings" || nome == "Scooby49SeguirSuperficieOcular";
    }

    private void Detectar()
    {
        previaValida = false;
        scooby = Achar("Scooby");
        Transform cam = Achar("Scooby_Visao_Olhos");
        cameraOlhos = cam == null ? null : cam.GetComponent<Camera>();
        malha = null;
        ossoHead = null;
        scripts.Clear();
        if (scooby != null)
        {
            foreach (SkinnedMeshRenderer m in scooby.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (m.sharedMesh != null && (malha == null || m.sharedMesh.vertexCount > malha.sharedMesh.vertexCount))
                    malha = m;
            if (malha != null)
                foreach (Transform b in malha.bones)
                    if (b != null && NomeHead(b.name)) { ossoHead = b; break; }
            if (ossoHead == null)
                foreach (Transform b in scooby.GetComponentsInChildren<Transform>(true))
                    if (NomeHead(b.name)) { ossoHead = b; break; }
            foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != null && (ScriptAntigoQueInterfere(b.GetType().Name) || b.GetType().Name == "ScoobyOlharVertical41"))
                    scripts.Add((b.enabled ? "ATIVO: " : "inativo: ") + b.GetType().Name + " / " + b.name);
        }
        resumo = "Scooby " + (scooby ? "OK" : "NAO ENCONTRADO") +
                 " | Camera " + (cameraOlhos ? "OK" : "NAO ENCONTRADA") +
                 " | Malha " + (malha ? malha.name : "NAO ENCONTRADA") +
                 " | Osso Head " + (ossoHead ? ossoHead.name : "NAO ENCONTRADO") +
                 ".\nSem osso Head e pesos de pele, nao sera aplicada calibracao artificial.";
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 51 | PROTECAO GEOMETRICA SEM CORTAR MODELOS", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Impede que a lente entre em superficies detectadas. " +
            "Os colliders sao copiados APENAS para uma PhysicsScene privada, sem modificar " +
            "WASD, gravidade, colisores de jogo, malha, materiais ou mobiliario. " +
            "Para o Scooby, calibra primeiro a lente ACIMA da superficie real da cabeca.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR CAMERA / SCOOBY / CONFLITOS", GUILayout.Height(32))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        malha = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Scooby_Mesh (Skinned)", malha, typeof(SkinnedMeshRenderer), true);
        ossoHead = (Transform)EditorGUILayout.ObjectField("Osso Head", ossoHead, typeof(Transform), true);
        Eixo novo = (Eixo)EditorGUILayout.EnumPopup("Focinho aponta (eixo LOCAL Scooby)", eixo);
        if (novo != eixo) { eixo = novo; previaValida = false; }
        float novof = EditorGUILayout.Slider("Profundidade dos olhos na cabeca", pontoFrontal, .55f, .88f);
        if (!Mathf.Approximately(novof, pontoFrontal)) { pontoFrontal = novof; previaValida = false; }
        float novoh = EditorGUILayout.Slider("Altura do ponto ocular", alturaCranio, .62f, .90f);
        if (!Mathf.Approximately(novoh, alturaCranio)) { alturaCranio = novoh; previaValida = false; }
        float novor = EditorGUILayout.Slider("Raio fisico da lente", raioCamera, .03f, .10f);
        if (!Mathf.Approximately(novor, raioCamera)) { raioCamera = novor; previaValida = false; }
        alinharVisaoAoFocinho = EditorGUILayout.ToggleLeft("Alinhar SOMENTE a orientacao inicial da camera ao focinho (opcional)", alinharVisaoAoFocinho);
        EditorGUILayout.HelpBox("Mantenha desmarcado para preservar o WASD. Marque apenas se o diagnostico " +
            "confirmar camera apontando para o lado oposto: jogos que calculam WASD usando camera.forward " +
            "podem perceber mudanca de direcao com esta rotacao.", MessageType.None);
        desabilitarAntigos = EditorGUILayout.ToggleLeft("Desativar controladores conflitantes 40/42-47/49 (obrigatorio)", desabilitarAntigos);
        desabilitarCameraDuplicada = EditorGUILayout.ToggleLeft("Desativar Cameras antigas duplicadas, se ativas", desabilitarCameraDuplicada);
        using (new EditorGUI.DisabledScope(scooby == null || cameraOlhos == null || malha == null || ossoHead == null))
            if (GUILayout.Button("2. AUDITAR MALHA E MOSTRAR OS OLHOS (SEM MODIFICAR)", GUILayout.Height(38))) Previa();
        if (previaValida)
        {
            EditorGUILayout.LabelField("Lente proposta: " + lenteEmScooby.ToString("F4"));
            EditorGUILayout.LabelField("Nariz real: " + narizEmScooby.ToString("F4"));
            EditorGUILayout.LabelField("Direcao: " + frenteEmScooby.ToString("F3"));
            if (GUILayout.Button("FOCAR PREVIA NO SCENE VIEW"))
            {
                SceneView sv = SceneView.lastActiveSceneView;
                if (sv != null)
                {
                    Vector3 f = scooby.TransformDirection(frenteEmScooby);
                    sv.LookAt(scooby.TransformPoint(lenteEmScooby), Quaternion.LookRotation(f, scooby.up), .22f);
                }
            }
        }
        using (new EditorGUI.DisabledScope(!previaValida || EditorApplication.isPlaying || !desabilitarAntigos))
            if (GUILayout.Button("3. FAZER BACKUP E APLICAR ETAPA 51", GUILayout.Height(43))) Aplicar();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(resumo, previaValida ? MessageType.Info : MessageType.Warning);
        foreach (string s in scripts) EditorGUILayout.LabelField("   " + s, EditorStyles.miniLabel);
    }

    private void DesenharPrevia(SceneView sv)
    {
        if (!previaValida || scooby == null) return;
        Vector3 eye = scooby.TransformPoint(lenteEmScooby);
        Vector3 nariz = scooby.TransformPoint(narizEmScooby);
        Handles.color = Color.green;
        Handles.SphereHandleCap(0, eye, Quaternion.identity, HandleUtility.GetHandleSize(eye) * .11f, EventType.Repaint);
        Handles.DrawDottedLine(eye, nariz, 4f);
        Handles.Label(eye + Vector3.up * .07f, "SR51 - lente EXTERNA");
        Handles.color = Color.yellow;
        Handles.SphereHandleCap(0, nariz, Quaternion.identity, HandleUtility.GetHandleSize(nariz) * .08f, EventType.Repaint);
    }

    private static bool LigadoAoOsso(BoneWeight p, int indice)
    {
        return (p.boneIndex0 == indice && p.weight0 >= .12f) ||
               (p.boneIndex1 == indice && p.weight1 >= .12f) ||
               (p.boneIndex2 == indice && p.weight2 >= .12f) ||
               (p.boneIndex3 == indice && p.weight3 >= .12f);
    }

    private static bool Triangulo(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float dist)
    {
        dist = 0f;
        Vector3 e1 = b - a, e2 = c - a;
        Vector3 p = Vector3.Cross(d, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < .00000001f) return false;
        float inv = 1f / det;
        Vector3 t = o - a;
        float u = Vector3.Dot(t, p) * inv;
        if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(t, e1);
        float v = Vector3.Dot(d, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        float dt = Vector3.Dot(e2, q) * inv;
        if (dt < 0f) return false;
        dist = dt; return true;
    }

    private Vector3 EscolherFrente(Vector3 centroTotal)
    {
        switch (eixo)
        {
            case Eixo.XPositivo: return Vector3.right;
            case Eixo.XNegativo: return Vector3.left;
            case Eixo.ZPositivo: return Vector3.forward;
            case Eixo.ZNegativo: return Vector3.back;
        }
        Vector3 head = scooby.InverseTransformPoint(ossoHead.position);
        Vector3 delta = head - centroTotal;
        delta.y = 0;
        if (delta.sqrMagnitude < .002f)
            throw new Exception("Nao e seguro inferir a frente. Selecione +/-X ou +/-Z apos conferir a Scene View.");
        return Mathf.Abs(delta.x) > Mathf.Abs(delta.z) ?
            (delta.x >= 0 ? Vector3.right : Vector3.left) :
            (delta.z >= 0 ? Vector3.forward : Vector3.back);
    }

    private void Previa()
    {
        previaValida = false;
        if (scooby == null || cameraOlhos == null || malha == null || ossoHead == null || malha.sharedMesh == null) return;
        Mesh baked = new Mesh { name = "SR51_Snapshot_Descartar" };
        try
        {
            // BakeMesh(true) gera vertices locais compativeis com TransformPoint.
            malha.BakeMesh(baked, true);
            Vector3[] vertices = baked.vertices;
            if (vertices.Length < 300) throw new Exception("Malha animada sem vertices suficientes.");
            Vector3[] p = new Vector3[vertices.Length];
            Bounds total = new Bounds();
            for (int i = 0; i < p.Length; ++i)
            {
                p[i] = scooby.InverseTransformPoint(malha.transform.TransformPoint(vertices[i]));
                if (i == 0) total = new Bounds(p[i], Vector3.zero); else total.Encapsulate(p[i]);
            }
            frenteEmScooby = EscolherFrente(total.center);
            int headIndex = Array.IndexOf(malha.bones, ossoHead);
            BoneWeight[] weights = malha.sharedMesh.boneWeights;
            if (headIndex < 0 || weights == null || weights.Length != p.Length)
                throw new Exception("Head nao pertence ao rig desta malha ou os pesos nao correspondem aos vertices.");
            bool[] isHead = new bool[p.Length];
            List<Vector3> headVerts = new List<Vector3>();
            for (int i = 0; i < p.Length; ++i)
                if (LigadoAoOsso(weights[i], headIndex)) { isHead[i] = true; headVerts.Add(p[i]); }
            if (headVerts.Count < 45)
                throw new Exception("Malha nao tem vertices suficientes associados ao osso Head; calibracao bloqueada.");
            Bounds headBounds = new Bounds(headVerts[0], Vector3.zero);
            float minF = float.PositiveInfinity, maxF = float.NegativeInfinity;
            foreach (Vector3 v in headVerts)
            {
                headBounds.Encapsulate(v);
                float a = Vector3.Dot(v, frenteEmScooby);
                minF = Mathf.Min(minF, a); maxF = Mathf.Max(maxF, a);
            }
            float spanF = Mathf.Abs(maxF - minF);
            if (spanF < .06f) throw new Exception("Profundidade de Head muito pequena; direcao da frente possivelmente errada.");
            float planoF = Mathf.Lerp(minF, maxF, pontoFrontal);
            Vector3 boneLocal = scooby.InverseTransformPoint(ossoHead.position);
            // Centro lateral do osso Head, nivel ocular a partir das proporcoes da cabeca.
            Vector3 baseP = boneLocal + frenteEmScooby * (planoF - Vector3.Dot(boneLocal, frenteEmScooby));
            Vector3 o = new Vector3(baseP.x, headBounds.max.y + total.size.y + 1f, baseP.z);
            float melhor = float.PositiveInfinity;
            Vector3 intersecao = Vector3.zero;
            for (int sub = 0; sub < baked.subMeshCount; ++sub)
            {
                int[] tri = baked.GetTriangles(sub);
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    if (!isHead[tri[i]] || !isHead[tri[i + 1]] || !isHead[tri[i + 2]]) continue;
                    if (Triangulo(o, Vector3.down, p[tri[i]], p[tri[i + 1]], p[tri[i + 2]], out float dist) && dist < melhor)
                    { melhor = dist; intersecao = o + Vector3.down * dist; }
                }
            }
            if (float.IsInfinity(melhor))
                throw new Exception("Nao encontrei a superficie SUPERIOR de Head nesta profundidade. Ajuste Profundidade dos olhos.");
            // A lente fica ACIMA da pele, deixando folga igual ao raio protegido.
            lenteEmScooby = intersecao + Vector3.up * (raioCamera + .026f);
            float narizF = float.NegativeInfinity;
            narizEmScooby = Vector3.zero;
            foreach (Vector3 v in headVerts)
            {
                float alturaRel = (v.y - headBounds.min.y) / Mathf.Max(.001f, headBounds.size.y);
                float proj = Vector3.Dot(v, frenteEmScooby);
                if (alturaRel >= .16f && alturaRel <= .82f && proj > narizF)
                { narizF = proj; narizEmScooby = v; }
            }
            if (narizF - Vector3.Dot(lenteEmScooby, frenteEmScooby) < .038f)
                throw new Exception("A lente ficou a frente do focinho. Ajuste profundidade/eixo para nao perder o nariz.");
            // Outro criterio: camera ja pode estar olhando para um lado diferente.
            Vector3 horizontalAtual = Vector3.ProjectOnPlane(cameraOlhos.transform.forward, scooby.up);
            float dot = horizontalAtual.sqrMagnitude > .001f ?
                Vector3.Dot(horizontalAtual.normalized, scooby.TransformDirection(frenteEmScooby)) : -1f;
            if (!alinharVisaoAoFocinho && dot < .72f)
                throw new Exception("A camera esta virada para o lado oposto/fora do focinho (dot=" + dot.ToString("F2") +
                                    "). Marque 'Alinhar SOMENTE a orientacao inicial' ou revise o eixo do Scooby.");
            previaValida = true;
            resumo = "PREVIA PASSOU NA POSE ATUAL: " + p.Length + " vertices, " + headVerts.Count +
                     " do osso Head. Direcao: " + frenteEmScooby + ".\n" +
                     "Lente fora da testa e atras do nariz; CAMERA AINDA NAO TESTADA durante animacoes. " +
                     "Confirme a esfera VERDE no Scene View antes de prosseguir.";
            SceneView.RepaintAll();
        }
        catch (Exception e)
        {
            resumo = "APLICACAO BLOQUEADA: " + e.Message;
            Debug.LogWarning("[SR51] " + resumo);
        }
        finally { DestroyImmediate(baked); Repaint(); }
    }

    private void Aplicar()
    {
        if (!previaValida || EditorApplication.isPlaying || !desabilitarAntigos || scooby == null || cameraOlhos == null) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        { EditorUtility.DisplayDialog("SR51", "Salve a cena antes de instalar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("ETAPA 51 - Confirmacao", "Fazer BACKUP e proteger somente a camera?\n\n" +
            "O Scooby, os moveis, a fisica e o WASD nao serao alterados. " +
            "Controladores VISUAIS conflitantes serao desativados.", "BACKUP + INSTALAR", "Cancelar")) return;
        try
        {
            string backupDir = "Assets/_SausageRun3D/Backups/Etapa51";
            Directory.CreateDirectory(backupDir);
            string backup = AssetDatabase.GenerateUniqueAssetPath(backupDir + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_antes51.unity");
            File.Copy(scene.path, backup);
            AssetDatabase.ImportAsset(backup);
            Undo.IncrementCurrentGroup();
            int grupo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Etapa51 - Camera superfices externas");
            int desligados = 0;
            foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (b == null || !ScriptAntigoQueInterfere(b.GetType().Name)) continue;
                if (b.GetType().Name == "Scooby47SomenteMalhaOriginalNaCamera")
                {
                    SerializedProperty prop = new SerializedObject(b).FindProperty("malhaCompleta");
                    Mesh original = prop == null ? null : prop.objectReferenceValue as Mesh;
                    if (original != null && malha.sharedMesh != original)
                    { Undo.RecordObject(malha, "51: restaurar malha completa"); malha.sharedMesh = original; }
                }
                if (b.enabled)
                { Undo.RecordObject(b, "51: desativar controller visual antigo"); b.enabled = false; desligados++; }
            }
            Transform artificial = Achar("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
            if (artificial != null && artificial != scooby) Undo.DestroyObjectImmediate(artificial.gameObject);
            Undo.RecordObject(malha, "51: garantir Scooby original");
            malha.enabled = true; malha.forceRenderingOff = false;
            Transform anchor = ossoHead.Find("SR51_Olhos_Externos");
            if (anchor == null)
            {
                GameObject obj = new GameObject("SR51_Olhos_Externos");
                Undo.RegisterCreatedObjectUndo(obj, "51: criar so Transform dos olhos");
                Undo.SetTransformParent(obj.transform, ossoHead, "51: seguir cabeca verdadeira");
                anchor = obj.transform;
            }
            Undo.RecordObject(anchor, "51: posicao ocular superficial");
            anchor.position = scooby.TransformPoint(lenteEmScooby);
            anchor.localScale = Vector3.one;
            // Camera sob Scooby raiz, sem orientacao herdada indevida do osso Head.
            Undo.SetTransformParent(cameraOlhos.transform, scooby, "51: camera sob raiz Scooby");
            Undo.RecordObject(cameraOlhos.transform, "51: colocar camera fora da pele");
            cameraOlhos.transform.position = anchor.position;
            if (alinharVisaoAoFocinho)
                cameraOlhos.transform.rotation = Quaternion.LookRotation(scooby.TransformDirection(frenteEmScooby), scooby.up);
            Undo.RecordObject(cameraOlhos, "51: camera original sem clipping excessivo");
            cameraOlhos.cullingMask |= 1 << 0;
            foreach (Renderer r in scooby.GetComponentsInChildren<Renderer>(true))
                cameraOlhos.cullingMask |= 1 << r.gameObject.layer;
            cameraOlhos.nearClipPlane = Mathf.Min(cameraOlhos.nearClipPlane, .012f);
            cameraOlhos.enabled = true;
            SR51ProtecaoSuperficiesCamera guard = cameraOlhos.GetComponent<SR51ProtecaoSuperficiesCamera>();
            if (guard == null) guard = Undo.AddComponent<SR51ProtecaoSuperficiesCamera>(cameraOlhos.gameObject);
            Undo.RecordObject(guard, "51: protecao dedicada da camera");
            guard.raizScooby = scooby;
            guard.ancoraOcularExterna = anchor;
            guard.malhaScooby = malha;
            guard.raioLente = raioCamera;
            guard.acompanharAncora = true;
            guard.protegerCorpoOriginal = true;
            guard.enabled = true;
            if (desabilitarCameraDuplicada)
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
                    {
                        if (c == cameraOlhos || !c.enabled) continue;
                        if (c.name != "CameraScooby" && c.name != "Main Camera") continue;
                        Undo.RecordObject(c, "51: desativar apenas camera duplicada");
                        c.enabled = false;
                        AudioListener oldListener = c.GetComponent<AudioListener>();
                        if (oldListener != null && oldListener.enabled)
                        { Undo.RecordObject(oldListener, "51: audio sem duplicidade"); oldListener.enabled = false; }
                    }
            }
            AudioListener listen = cameraOlhos.GetComponent<AudioListener>();
            if (listen != null && !listen.enabled)
            { Undo.RecordObject(listen, "51: audio da camera olhos"); listen.enabled = true; }
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            resumo = "ETAPA 51 INSTALADA na cena aberta. Scripts visuais antigos desativados: " + desligados +
                     ".\nBackup: " + backup +
                     "\nTESTE EM PLAY MODE OBRIGATORIO (nao foi executado neste ambiente).";
            Debug.Log("[SR51] " + resumo, cameraOlhos);
            EditorUtility.DisplayDialog("Etapa 51", resumo, "OK");
            previaValida = false;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Erro SR51", e.Message + "\nConfira o Console e restaure o backup da Etapa 51.", "OK");
        }
        Repaint();
    }
}
#endif
