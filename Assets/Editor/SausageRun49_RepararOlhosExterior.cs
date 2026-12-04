#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Step 49: inspects the ACTUAL, animated skinned mesh and locates an EXTERIOR
/// brow/eye camera point by intersecting a horizontal ray from IN FRONT of the face.
/// It refuses to modify the scene if it cannot establish a safe position.
/// No changes to WASD, physics, geometry, materials, FBX, or animation assets.
/// </summary>
public sealed class SausageRun49_RepararOlhosExterior : EditorWindow
{
    private enum Direcao { Automatico, MaisX, MenosX, MaisZ, MenosZ }

    private Transform scooby;
    private Camera cameraOlhos;
    private SkinnedMeshRenderer modelo;
    private Transform ossoCabeca;
    private Camera cameraLegada;
    private Direcao direcao = Direcao.Automatico;
    private float nivelOlhos = .77f;
    private float folgaLente = .022f;
    private bool restaurarAlteracoes45 = true;
    private bool desligarAntigos = true;
    private bool valido;
    private Vector3 ocularRaiz, narizRaiz, frenteRaiz;
    private string relatorio = "Pressione DETECTAR. A cena nao sera alterada ate voce confirmar APLICAR.";
    private readonly List<string> componentesEncontrados = new List<string>();

    [MenuItem("Sausage Run/49 - Scooby: restaurar malha e calibrar olhos REAIS")]
    private static void Abrir() => GetWindow<SausageRun49_RepararOlhosExterior>("Scooby 49 - Camera ocular");

    [MenuItem("Tools/Scooby/49 - Calibrar camera real (alternativo)")]
    private static void AbrirAlternativo() => Abrir();

    private void OnEnable() { SceneView.duringSceneGui += MostrarPrevia; }
    private void OnDisable() { SceneView.duringSceneGui -= MostrarPrevia; }

    private static GameObject Buscar(string nome)
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid()) return null;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t.gameObject;
        return null;
    }

    private static string Nome(MonoBehaviour b) => b == null ? "(script ausente)" : b.GetType().Name;

    private static bool LegadoQueInterfere(string nome)
    {
        return nome == "ScoobyCabecaLivre40" || nome == "ScoobyEyeViewSettings" ||
               nome == "ScoobyCamera42Referencia" || nome == "ScoobyCamera43PrimeiraPessoa" ||
               nome == "Scooby44OcultacaoInterna" || nome == "Scooby45VisaoExterna" ||
               nome == "Scooby46ApenasFacesExternas" ||
               nome == "Scooby47SomenteMalhaOriginalNaCamera";
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("49 | SUPERFICIE REAL DO ROSTO - SEM RECORTAR A MALHA", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A Etapa 48 fazia uma busca vertical na testa e assumia +/-Z como direcao do focinho. " +
            "Este instalador encontra a direcao frontal na geometria importada e procura a superficie " +
            "em linha HORIZONTAL, na altura dos olhos. Nao altera WASD nem gira a camera. " +
            "BLOQUEIA a aplicacao caso nao consiga validar a posicao.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR MALHA, CAMERAS E CONFLITOS", GUILayout.Height(32))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby raiz", scooby, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraOlhos, typeof(Camera), true);
        modelo = (SkinnedMeshRenderer)EditorGUILayout.ObjectField("Skinned Mesh ORIGINAL", modelo, typeof(SkinnedMeshRenderer), true);
        ossoCabeca = (Transform)EditorGUILayout.ObjectField("Osso Head", ossoCabeca, typeof(Transform), true);
        cameraLegada = (Camera)EditorGUILayout.ObjectField("CameraScooby (antiga)", cameraLegada, typeof(Camera), true);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Calibracao anatômica", EditorStyles.boldLabel);
        Direcao dNova = (Direcao)EditorGUILayout.EnumPopup("Eixo do focinho NO SCOOBY", direcao);
        if (direcao != dNova) { direcao = dNova; valido = false; }
        float novoNivel = EditorGUILayout.Slider("Altura na cabeca (0..1)", nivelOlhos, .60f, .90f);
        if (!Mathf.Approximately(novoNivel, nivelOlhos)) { nivelOlhos = novoNivel; valido = false; }
        float novaFolga = EditorGUILayout.Slider("Distancia fora da pele", folgaLente, .01f, .045f);
        if (!Mathf.Approximately(novaFolga, folgaLente)) { folgaLente = novaFolga; valido = false; }
        desligarAntigos = EditorGUILayout.ToggleLeft("Desativar componentes antigos de posicao/recorte 40-47", desligarAntigos);
        restaurarAlteracoes45 = EditorGUILayout.ToggleLeft("Restaurar camadas e mascaras salvas na etapa 45, se existirem", restaurarAlteracoes45);
        using (new EditorGUI.DisabledScope(scooby == null || cameraOlhos == null || modelo == null || ossoCabeca == null))
            if (GUILayout.Button("2. ANALISAR GEOMETRIA E MOSTRAR POSICAO (SEM ALTERAR)", GUILayout.Height(38))) Calcular();
        if (valido)
        {
            EditorGUILayout.LabelField("Olho previsto (local Scooby): " + ocularRaiz.ToString("F4"));
            EditorGUILayout.LabelField("Ponta do focinho (malha): " + narizRaiz.ToString("F4"));
            EditorGUILayout.LabelField("Direcao frontal local: " + frenteRaiz.ToString("F3"));
            if (GUILayout.Button("ENQUADRAR PREVIA NO SCENE VIEW"))
            {
                Vector3 p = scooby.TransformPoint(ocularRaiz);
                Vector3 f = scooby.TransformDirection(frenteRaiz);
                if (SceneView.lastActiveSceneView != null)
                    SceneView.lastActiveSceneView.LookAt(p, Quaternion.LookRotation(f, scooby.up), .24f);
                SceneView.RepaintAll();
            }
        }
        using (new EditorGUI.DisabledScope(!valido || EditorApplication.isPlaying))
            if (GUILayout.Button("3. FAZER BACKUP E APLICAR (SOMENTE COM PREVIA VALIDA)", GUILayout.Height(45))) Aplicar();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox(relatorio, valido ? MessageType.Info : MessageType.Warning);
        foreach (string c in componentesEncontrados) EditorGUILayout.LabelField("  " + c, EditorStyles.miniLabel);
    }

    private void MostrarPrevia(SceneView v)
    {
        if (!valido || scooby == null) return;
        Vector3 olhos = scooby.TransformPoint(ocularRaiz);
        Vector3 nariz = scooby.TransformPoint(narizRaiz);
        Vector3 frente = scooby.TransformDirection(frenteRaiz);
        Handles.color = Color.green;
        Handles.SphereHandleCap(0, olhos, Quaternion.identity, HandleUtility.GetHandleSize(olhos) * .12f, EventType.Repaint);
        Handles.DrawLine(olhos, olhos + frente * .24f);
        Handles.Label(olhos + Vector3.up * .04f, "49 - LENTE EXTERNA (PREVIA)");
        Handles.color = Color.yellow;
        Handles.SphereHandleCap(0, nariz, Quaternion.identity, HandleUtility.GetHandleSize(nariz) * .08f, EventType.Repaint);
        Handles.Label(nariz, "Nariz (malha real)");
    }

    private void Detectar()
    {
        valido = false;
        GameObject raiz = Buscar("Scooby");
        scooby = raiz != null ? raiz.transform : null;
        GameObject cam = Buscar("Scooby_Visao_Olhos");
        cameraOlhos = cam ? cam.GetComponent<Camera>() : null;
        GameObject antiga = Buscar("CameraScooby");
        cameraLegada = antiga ? antiga.GetComponent<Camera>() : null;
        ossoCabeca = null;
        modelo = null;
        componentesEncontrados.Clear();
        if (scooby != null)
        {
            foreach (SkinnedMeshRenderer s in scooby.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (s.sharedMesh != null && (modelo == null || s.sharedMesh.vertexCount > modelo.sharedMesh.vertexCount)) modelo = s;
            if (modelo != null)
                foreach (Transform t in modelo.bones)
                    if (t != null && (t.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                                      t.name.Equals("cabeca", StringComparison.OrdinalIgnoreCase) ||
                                      t.name.Equals("cabeça", StringComparison.OrdinalIgnoreCase)))
                    { ossoCabeca = t; break; }
            if (ossoCabeca == null)
                foreach (Transform t in scooby.GetComponentsInChildren<Transform>(true))
                    if (t.name.Equals("head", StringComparison.OrdinalIgnoreCase)) { ossoCabeca = t; break; }
            foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
                if (b != null && (LegadoQueInterfere(Nome(b)) || Nome(b) == "ScoobyOlharVertical41"))
                    componentesEncontrados.Add((b.enabled ? "ATIVO " : "inativo ") + Nome(b) + " / " + b.name);
        }
        relatorio = "Scooby: " + (scooby ? "OK" : "NAO LOCALIZADO") +
                    " | camera: " + (cameraOlhos ? "OK" : "NAO LOCALIZADA") +
                    " | skinned: " + (modelo ? modelo.sharedMesh.name : "NAO LOCALIZADA") +
                    " | osso Head: " + (ossoCabeca ? ossoCabeca.name : "NAO LOCALIZADO") +
                    ".\nNenhuma alteracao aplicada.";
    }

    private static bool Intersectar(Vector3 orig, Vector3 dir, Vector3 a, Vector3 b, Vector3 c, out float dist)
    {
        dist = 0f;
        Vector3 e1 = b - a, e2 = c - a;
        Vector3 p = Vector3.Cross(dir, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < 1e-8f) return false;
        float inv = 1f / det;
        Vector3 t = orig - a;
        float u = Vector3.Dot(t, p) * inv;
        if (u < 0f || u > 1f) return false;
        Vector3 q = Vector3.Cross(t, e1);
        float v = Vector3.Dot(dir, q) * inv;
        if (v < 0f || u + v > 1f) return false;
        float result = Vector3.Dot(e2, q) * inv;
        if (result < 0f) return false;
        dist = result;
        return true;
    }

    private bool UsarPesoCabeca(BoneWeight bw, int boneId)
    {
        return (bw.boneIndex0 == boneId && bw.weight0 > .14f) ||
               (bw.boneIndex1 == boneId && bw.weight1 > .14f) ||
               (bw.boneIndex2 == boneId && bw.weight2 > .14f) ||
               (bw.boneIndex3 == boneId && bw.weight3 > .14f);
    }

    private Vector3 DirecaoForcada()
    {
        switch (direcao)
        {
            case Direcao.MaisX: return Vector3.right;
            case Direcao.MenosX: return Vector3.left;
            case Direcao.MaisZ: return Vector3.forward;
            case Direcao.MenosZ: return Vector3.back;
            default: return Vector3.zero;
        }
    }

    private void Calcular()
    {
        valido = false;
        if (modelo == null || modelo.sharedMesh == null || scooby == null || ossoCabeca == null || cameraOlhos == null) return;
        Mesh baked = new Mesh { name = "Scooby49_Temporario" };
        try
        {
            // BakeMesh(true/false) returns vertices local to the renderer;
            // with useScale=false transform.TransformPoint can map to world.
            modelo.BakeMesh(baked, false);
            Vector3[] v0 = baked.vertices;
            if (v0.Length < 300) throw new Exception("A malha animada esta vazia/incompleta.");
            Vector3[] p = new Vector3[v0.Length];
            Bounds total = new Bounds();
            for (int i = 0; i < v0.Length; i++)
            {
                p[i] = scooby.InverseTransformPoint(modelo.transform.TransformPoint(v0[i]));
                if (i == 0) total = new Bounds(p[i], Vector3.zero); else total.Encapsulate(p[i]);
            }
            Vector3 head = scooby.InverseTransformPoint(ossoCabeca.position);
            Vector3 frente = DirecaoForcada();
            if (direcao == Direcao.Automatico)
            {
                Vector3 paraFrente = head - total.center;
                // A direcao do Blender original e -X; no Unity depende da
                // rotacao de Scooby_Visual3D. Portanto nao se presume +Z.
                paraFrente.y = 0;
                if (paraFrente.sqrMagnitude < 0.0004f)
                    throw new Exception("Nao foi possivel determinar a frente a partir do osso Head. Selecione o eixo manualmente.");
                if (Mathf.Abs(paraFrente.x) >= Mathf.Abs(paraFrente.z))
                    frente = paraFrente.x >= 0 ? Vector3.right : Vector3.left;
                else frente = paraFrente.z >= 0 ? Vector3.forward : Vector3.back;
            }
            frenteRaiz = frente;
            // Use skin weights rather than cutting vertices by world X/Z coordinates.
            int indexHead = Array.IndexOf(modelo.bones, ossoCabeca);
            BoneWeight[] pesos = modelo.sharedMesh.boneWeights;
            bool pesosValidos = indexHead >= 0 && pesos != null && pesos.Length == p.Length;
            List<Vector3> cabeca = new List<Vector3>();
            if (pesosValidos)
                for (int i = 0; i < p.Length; i++)
                    if (UsarPesoCabeca(pesos[i], indexHead)) cabeca.Add(p[i]);
            if (cabeca.Count < 30)
            {
                throw new Exception("Nao foi possivel isolar a regiao da cabeca pelos pesos do osso Head. " +
                                    "Interrompido para nao usar o corpo inteiro como referencia. Confira o rig importado.");
            }
            Bounds bHead = new Bounds(cabeca[0], Vector3.zero);
            foreach (Vector3 pt in cabeca) bHead.Encapsulate(pt);
            float eyeY = Mathf.Lerp(bHead.min.y, bHead.max.y, nivelOlhos);
            // Center line goes through the head bone, not through the body's bbox.
            Vector3 centroLinha = head;
            centroLinha.y = eyeY;
            float maxProjection = float.NegativeInfinity;
            float minProjection = float.PositiveInfinity;
            foreach (Vector3 pt in p)
            {
                float d = Vector3.Dot(pt, frente);
                maxProjection = Mathf.Max(maxProjection, d);
                minProjection = Mathf.Min(minProjection, d);
            }
            float headFront = float.NegativeInfinity;
            narizRaiz = Vector3.zero;
            foreach (Vector3 pt in cabeca)
            {
                float z = Vector3.Dot(pt, frente);
                // Only select muzzle-height vertices on head/face. Avoid ear tips.
                if (pt.y >= bHead.min.y + bHead.size.y * .25f &&
                    pt.y <= bHead.min.y + bHead.size.y * .72f && z > headFront)
                { headFront = z; narizRaiz = pt; }
            }
            if (float.IsNegativeInfinity(headFront))
                throw new Exception("Focinho nao identificado pela geometria da cabeca.");
            Vector3 orig = centroLinha + frente * (maxProjection - Vector3.Dot(centroLinha, frente) + total.size.magnitude * .5f);
            Vector3 ray = -frente;
            float melhor = float.PositiveInfinity;
            Vector3 hit = Vector3.zero;
            for (int sub = 0; sub < baked.subMeshCount; sub++)
            {
                int[] tri = baked.GetTriangles(sub);
                for (int i = 0; i + 2 < tri.Length; i += 3)
                {
                    if (Intersectar(orig, ray, p[tri[i]], p[tri[i + 1]], p[tri[i + 2]], out float dist) && dist < melhor)
                    { melhor = dist; hit = orig + ray * dist; }
                }
            }
            if (float.IsInfinity(melhor))
                throw new Exception("Nao encontrei a superficie FRONTAL da cabeca na altura selecionada. Modifique 'Altura na cabeca'.");
            float folga = Mathf.Max(.008f, folgaLente);
            Vector3 proposta = hit + frente * folga;
            // Reject a viewpoint ahead of the muzzle: it would make the nose disappear.
            float projOlho = Vector3.Dot(proposta, frente);
            float projNariz = Vector3.Dot(narizRaiz, frente);
            float alcanceNariz = projNariz - projOlho;
            if (alcanceNariz < Mathf.Max(.01f, total.size.magnitude * .018f))
                throw new Exception("A lente calculada ficou muito a frente do focinho. " +
                                    "Interrompido: reduza a altura dos olhos ou confira o eixo frontal.");
            Vector3 dirCamera = Vector3.ProjectOnPlane(cameraOlhos.transform.forward, scooby.up);
            if (dirCamera.sqrMagnitude < .01f)
                throw new Exception("Camera esta apontando quase na vertical. Centralize a rotacao na Scene View para auditar a direcao frontal.");
            float coerencia = Vector3.Dot(dirCamera.normalized, scooby.TransformDirection(frente));
            if (coerencia < .60f)
                throw new Exception("A camera atual NAO olha para o mesmo lado que o focinho (dot=" +
                                    coerencia.ToString("F2") + "). Aplique a orientacao visual do modelo no Unity ANTES de corrigir a camera, sem alterar WASD.");
            ocularRaiz = proposta;
            valido = true;
            relatorio = "PREVIA VALIDA (na pose do Editor): " + p.Length + " vertices, " + cabeca.Count +
                        " associados a Head. Lente a " + folga.ToString("F3") + "m da superficie frontal. " +
                        "Nariz " + alcanceNariz.ToString("F3") + "m a frente dos olhos.\n" +
                        "Confirme visualmente no Scene View antes de instalar. " +
                        "As animacoes AINDA NAO foram testadas.";
            SceneView.RepaintAll();
        }
        catch (Exception e) { relatorio = "APLICACAO BLOQUEADA: " + e.Message; Debug.LogWarning("[Scooby49] " + relatorio); }
        finally { DestroyImmediate(baked); Repaint(); }
    }

    private static void Restaurar45(MonoBehaviour componente)
    {
        if (componente == null) return;
        SerializedObject so = new SerializedObject(componente);
        SerializedProperty obj = so.FindProperty("objetosOriginais");
        SerializedProperty lay = so.FindProperty("camadasOriginais");
        if (obj != null && lay != null && obj.isArray && lay.isArray)
            for (int i = 0; i < Mathf.Min(obj.arraySize, lay.arraySize); i++)
            {
                GameObject go = obj.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                if (go == null) continue;
                Undo.RecordObject(go, "49: restaurar camada original 45");
                go.layer = lay.GetArrayElementAtIndex(i).intValue;
            }
        SerializedProperty cam = so.FindProperty("camerasAnteriores");
        SerializedProperty masks = so.FindProperty("mascarasAnteriores");
        if (cam != null && masks != null && cam.isArray && masks.isArray)
            for (int i = 0; i < Mathf.Min(cam.arraySize, masks.arraySize); i++)
            {
                Camera c = cam.GetArrayElementAtIndex(i).objectReferenceValue as Camera;
                if (c == null) continue;
                Undo.RecordObject(c, "49: restaurar mascara original 45");
                c.cullingMask = masks.GetArrayElementAtIndex(i).intValue;
            }
    }

    private void Aplicar()
    {
        if (!valido || EditorApplication.isPlaying || scooby == null || cameraOlhos == null || ossoCabeca == null || modelo == null) return;
        if (!desligarAntigos)
        { EditorUtility.DisplayDialog("Scooby 49", "Desativar controladores de recorte/posicao antigos e obrigatorio para evitar os mesmos bugs.", "OK"); return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        { EditorUtility.DisplayDialog("Scooby 49", "Salve a cena antes de aplicar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Scooby 49 - Confirmar",
            "Fazer backup e corrigir APENAS a camera do Scooby?\n\n" +
            "Desativar controladores de recorte/posicao anteriores, restaurar o Mesh real e " +
            "posicionar a camera em uma ancora externa da cabeca.\n" +
            "WASD, fisica, colliders, materiais e animacoes serao preservados.\n\n" +
            "OLHOS: " + ocularRaiz.ToString("F4"), "FAZER BACKUP E APLICAR", "Cancelar")) return;

        string pasta = "Assets/_SausageRun3D/Backups/Etapa49";
        Directory.CreateDirectory(pasta);
        string destino = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_antes49.unity");
        File.Copy(scene.path, destino);
        AssetDatabase.ImportAsset(destino);
        int grupo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Scooby49 - Restaurar e posicionar olhos externos");
        int desativados = 0;
        foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (b == null || !LegadoQueInterfere(Nome(b))) continue;
            if (Nome(b) == "Scooby47SomenteMalhaOriginalNaCamera")
            {
                SerializedProperty original = new SerializedObject(b).FindProperty("malhaCompleta");
                Mesh completa = original != null ? original.objectReferenceValue as Mesh : null;
                if (completa != null && modelo.sharedMesh != completa)
                { Undo.RecordObject(modelo, "49: restaurar mesh completo"); modelo.sharedMesh = completa; }
            }
            if (b.enabled && desligarAntigos)
            { Undo.RecordObject(b, "49: desativar controlador conflitante"); b.enabled = false; desativados++; }
            if (Nome(b) == "Scooby45VisaoExterna" && restaurarAlteracoes45) Restaurar45(b);
        }
        GameObject artificial = Buscar("45_Scooby_Exterior_Apenas_PrimeiraPessoa");
        if (artificial != null && artificial.transform != scooby) Undo.DestroyObjectImmediate(artificial);
        Undo.RecordObject(modelo, "49: exibir mesh real");
        modelo.enabled = true;
        modelo.forceRenderingOff = false;
        Undo.RecordObject(cameraOlhos, "49: exibir personagem na camera FP");
        foreach (Renderer r in scooby.GetComponentsInChildren<Renderer>(true))
            if (r != null && !r.name.StartsWith("45_", StringComparison.Ordinal))
                cameraOlhos.cullingMask |= (1 << r.gameObject.layer);
        cameraOlhos.enabled = true;

        Transform ancora = ossoCabeca.Find("SR49_Olhos_Superficie_Externa");
        if (ancora == null)
        {
            GameObject go = new GameObject("SR49_Olhos_Superficie_Externa");
            Undo.RegisterCreatedObjectUndo(go, "49: criar ponto ocular vazio");
            Undo.SetTransformParent(go.transform, ossoCabeca, "49: ancorar aos ossos");
            ancora = go.transform;
        }
        Undo.RecordObject(ancora, "49: posicao ocular sobre osso Head");
        ancora.position = scooby.TransformPoint(ocularRaiz);
        ancora.rotation = scooby.rotation;
        ancora.localScale = Vector3.one;
        // Keep the camera's parent at the player root, so the existing vertical
        // look controller still interprets local pitch in Scooby coordinates.
        Undo.SetTransformParent(cameraOlhos.transform, scooby, "49: evitar pitch em eixos arbitrarios do osso Head");
        Undo.RecordObject(cameraOlhos.transform, "49: posicionar lente verdadeira");
        cameraOlhos.transform.position = ancora.position;
        // DO NOT modify camera rotation or camera yaw: restores WASD correspondence.
        Scooby49SeguirSuperficieOcular follow = cameraOlhos.GetComponent<Scooby49SeguirSuperficieOcular>();
        if (follow == null) follow = Undo.AddComponent<Scooby49SeguirSuperficieOcular>(cameraOlhos.gameObject);
        Undo.RecordObject(follow, "49: seguir cabeca sem interferir na rotacao");
        follow.ancoraOcular = ancora;
        foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
            if (b != null && b.GetType().Name == "ScoobyController") { follow.controladorMovimento = b; break; }
        follow.enabled = true;

        if (cameraLegada != null && cameraLegada != cameraOlhos)
        {
            Undo.RecordObject(cameraLegada, "49: camera redundante"); cameraLegada.enabled = false;
            AudioListener outro = cameraLegada.GetComponent<AudioListener>();
            if (outro != null) { Undo.RecordObject(outro, "49: audio unico"); outro.enabled = false; }
        }
        AudioListener audio = cameraOlhos.GetComponent<AudioListener>();
        if (audio != null && !audio.enabled) { Undo.RecordObject(audio, "49: restaurar audio FP"); audio.enabled = true; }
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        relatorio = "INSTALACAO ESTRUTURAL realizada na cena. Backup em: " + destino +
                    "\nDesativados: " + desativados +
                    ". NAO e validacao visual: abra Play Mode e teste frente, baixo, cima, giro, salto e agachamento.";
        Debug.Log("[Scooby49] " + relatorio, cameraOlhos);
        EditorUtility.DisplayDialog("Scooby 49", relatorio, "OK");
        Detectar();
    }
}
#endif
