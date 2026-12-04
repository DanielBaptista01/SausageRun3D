#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun58;

public sealed class SR58Instalador : EditorWindow
{
    private Transform scooby;
    private Camera olhos;
    private SkinnedMeshRenderer mesh;
    private Animator animator;
    private MonoBehaviour agachar, mordida;
    private Transform cabeca;
    private readonly List<MonoBehaviour> baus = new List<MonoBehaviour>();
    private float alcanceG = .38f;
    private float toleranciaVertical = .26f;
    private bool aplicarCamera = true, aplicarMordida = true, aplicarAgachar = true, aplicarBaus = true;
    private bool reduzirCapsula = true;
    private string nomeCampoAgachar = "agachado";
    private AnimationClip clipAgachar;
    private string relatorio = "1. Detecte os componentes. 2. Revise a animacao e os parametros. 3. Aplique em uma COPIA da cena.";
    private const string Pasta = "Assets/SausageRun58";

    [MenuItem("Sausage Run/58 - REPARAR camera, bau, mordida e agachamento")]
    public static void Menu() { GetWindow<SR58Instalador>("Sausage Run 58"); }
    [MenuItem("Tools/Scooby/58 - Reparos criticos (alternativo)")]
    public static void Menu2() { Menu(); }

    private static Transform FindTransform(Scene s, string name)
    {
        foreach (GameObject root in s.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
        return null;
    }
    private static MonoBehaviour FindScript(Scene s, string name)
    {
        foreach (GameObject root in s.GetRootGameObjects())
            foreach (MonoBehaviour c in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (c && c.GetType().Name == name) return c;
        return null;
    }
    private static List<MonoBehaviour> FindScripts(Scene s, string name)
    {
        var list = new List<MonoBehaviour>();
        foreach (GameObject root in s.GetRootGameObjects())
            foreach (MonoBehaviour c in root.GetComponentsInChildren<MonoBehaviour>(true))
                if (c && c.GetType().Name == name) list.Add(c);
        return list;
    }
    private static Transform GetTransformField(MonoBehaviour b, string name)
    {
        if (!b) return null;
        FieldInfo f = b.GetType().GetField(name, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        return f == null ? null : f.GetValue(b) as Transform;
    }
    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 58 | QUATRO CORRECOES CONTROLADAS", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Nao substitui scripts existentes sem acesso ao codigo-fonte. Adiciona componentes auxiliares reversiveis, " +
            "desliga os protetores que causam tela preta e instala a animacao 3D EXISTENTE de agachar. " +
            "Nao modifica meshes, WASD, IA ou objetos de cena.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR E GERAR RELATORIO", GUILayout.Height(36))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        olhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
        animator = (Animator)EditorGUILayout.ObjectField("Animator 3D original", animator, typeof(Animator), true);
        agachar = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyAgachar", agachar, typeof(MonoBehaviour), true);
        mordida = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyMordida", mordida, typeof(MonoBehaviour), true);
        cabeca = (Transform)EditorGUILayout.ObjectField("head (referencia para boca)", cabeca, typeof(Transform), true);
        EditorGUILayout.LabelField("Baus reconhecidos: " + baus.Count);
        EditorGUILayout.Space();
        aplicarCamera = EditorGUILayout.ToggleLeft("1. Camera: recuo fisico sem tela preta", aplicarCamera);
        aplicarBaus = EditorGUILayout.ToggleLeft("2. Baus: olhar para saida, mouse-look quando abertos", aplicarBaus);
        aplicarMordida = EditorGUILayout.ToggleLeft("3. Mordida: distancia real + G somente perto", aplicarMordida);
        alcanceG = EditorGUILayout.Slider("G: distancia da boca (metros Unity)", alcanceG, .18f, .75f);
        toleranciaVertical = EditorGUILayout.Slider("G: diferenca vertical maxima", toleranciaVertical, .10f, .55f);
        aplicarAgachar = EditorGUILayout.ToggleLeft("4. Agachar: animacao EXISTENTE do modelo", aplicarAgachar);
        clipAgachar = (AnimationClip)EditorGUILayout.ObjectField("Clip real 'Crouch/Agachar'", clipAgachar, typeof(AnimationClip), false);
        nomeCampoAgachar = EditorGUILayout.TextField("Bool do ScoobyAgachar (se houver)", nomeCampoAgachar);
        reduzirCapsula = EditorGUILayout.ToggleLeft("Reduzir CapsuleCollider/CharacterController ao agachar", reduzirCapsula);
        EditorGUILayout.Space();
        if (GUILayout.Button("2. COPIAR RELATORIO (SEM ALTERAR)", GUILayout.Height(31))) GerarRelatorio();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || !scooby || !olhos ||
            (aplicarAgachar && (!animator || clipAgachar == null)) || (aplicarMordida && (!mordida || !cabeca))))
            if (GUILayout.Button("3. BACKUP DA CENA E APLICAR CORRECOES", GUILayout.Height(42))) Aplicar();
        EditorGUILayout.HelpBox(relatorio, MessageType.Warning);
    }
    private void Detectar()
    {
        Scene s = SceneManager.GetActiveScene();
        scooby = FindTransform(s, "Scooby");
        Transform t = FindTransform(s, "Scooby_Visao_Olhos");
        olhos = t ? t.GetComponent<Camera>() : null;
        agachar = FindScript(s, "ScoobyAgachar");
        mordida = FindScript(s, "ScoobyMordida");
        cabeca = FindTransform(s, "head");
        Transform visual = FindTransform(s, "Scooby_Visual3D");
        animator = visual ? visual.GetComponent<Animator>() : null;
        if (!animator && scooby) animator = scooby.GetComponentInChildren<Animator>(true);
        mesh = visual ? visual.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;
        baus.Clear(); baus.AddRange(FindScripts(s, "BauTesouroEsconderijo"));
        if (animator && animator.runtimeAnimatorController)
        {
            // O nome pode incluir Crouch, CrouchEnter, Agachar. Nao confundir Enter/Exit com pose de agachar.
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
            {
                string n = clip.name.ToLowerInvariant();
                if ((n.Contains("crouch") || n.Contains("agach")) && !n.Contains("enter") && !n.Contains("exit") && !n.Contains("entrada") && !n.Contains("saida"))
                { clipAgachar = clip; break; }
            }
        }
        GerarRelatorio();
    }
    private void GerarRelatorio()
    {
        StringBuilder b = new StringBuilder();
        b.AppendLine("Cena: " + SceneManager.GetActiveScene().path);
        b.AppendLine("Scooby=" + (scooby ? "OK" : "AUSENTE") + " | Camera=" + (olhos ? "OK" : "AUSENTE") + " | Animator=" + (animator ? "OK" : "AUSENTE"));
        b.AppendLine("Mordida=" + (mordida ? mordida.GetType().Name : "AUSENTE") + " | Agachar=" + (agachar ? agachar.GetType().Name : "AUSENTE"));
        b.AppendLine("Clip agachar=" + (clipAgachar ? clipAgachar.name : "NAO LOCALIZADO - selecione manualmente"));
        if (animator) b.AppendLine("Controller: " + animator.runtimeAnimatorController?.name);
        foreach (MonoBehaviour bau in baus)
            b.AppendLine("Bau: " + bau.name + " / pontoInterior=" + (GetTransformField(bau,"pontoInterior") ? "OK" : "NAO") +
                " / pontoSaida=" + (GetTransformField(bau,"pontoSaida") ? "OK" : "NAO") +
                " / tampaPivo=" + (GetTransformField(bau,"tampaPivo") ? "OK" : "NAO"));
        if (agachar)
        {
            SerializedObject so = new SerializedObject(agachar);
            SerializedProperty it = so.GetIterator(); bool enter = true;
            b.Append("Campos bool agachar: ");
            while (it.NextVisible(enter)) { enter = false; if (it.propertyType == SerializedPropertyType.Boolean) b.Append(it.name + "; "); }
            b.AppendLine();
        }
        if (olhos)
        {
            b.AppendLine("Camera mask=" + olhos.cullingMask + " near=" + olhos.nearClipPlane + " pos=" + olhos.transform.position);
            foreach (MonoBehaviour m in olhos.GetComponents<MonoBehaviour>())
                if (m && (m.GetType().Name.StartsWith("SR5") || m.GetType().Name.StartsWith("Scooby")))
                    b.AppendLine("  " + m.GetType().Name + " (ativo=" + m.enabled + ")");
        }
        b.AppendLine("Limitacao: nao recebemos ScoobyMordida.cs, ScoobyAgachar.cs nem BauTesouroEsconderijo.cs atuais.");
        relatorio = b.ToString(); GUIUtility.systemCopyBuffer = relatorio; Debug.Log("[SR58] " + relatorio);
        Repaint();
    }
    private static void DisablePrevious(Camera cam)
    {
        foreach (MonoBehaviour mb in cam.GetComponents<MonoBehaviour>())
        {
            if (!mb) continue;
            string n = mb.GetType().Name;
            if (n == "SR52CameraGuard" || n == "SR53CameraExteriorGuard" || n == "SR56ProtecaoProximidade" || n == "SR57LimitadorMordida")
            { Undo.RecordObject(mb, "58 - Desativar protetor antigo"); mb.enabled = false; }
        }
    }
    private string InstalarClipAgachar()
    {
        if (!animator || !clipAgachar) return "Nao foi possivel instalar clip de agachar.";
        AnimatorController antigo = animator.runtimeAnimatorController as AnimatorController;
        if (!antigo) return "Controller nao e AnimatorController comum. Selecione um AnimatorController editavel.";
        string original = AssetDatabase.GetAssetPath(antigo);
        if (!original.EndsWith(".controller", StringComparison.OrdinalIgnoreCase))
            return "Controller nao e asset .controller: " + original;
        string pasta = Pasta + "/Generated";
        Directory.CreateDirectory(pasta);
        string copiaPath = AssetDatabase.GenerateUniqueAssetPath(pasta + "/Scooby_Animator_Etapa58.controller");
        if (!AssetDatabase.CopyAsset(original, copiaPath)) return "Falha ao copiar Controller. Original preservado.";
        AssetDatabase.ImportAsset(copiaPath);
        AnimatorController copia = AssetDatabase.LoadAssetAtPath<AnimatorController>(copiaPath);
        if (!copia || copia.layers.Length == 0) return "Controller copiado mas sem layers";
        AnimatorStateMachine machine = copia.layers[0].stateMachine;
        AnimatorState state = machine.states.Select(x => x.state).FirstOrDefault(x => x.name == "SR58_Agachar_Real");
        if (!state) state = machine.AddState("SR58_Agachar_Real", new Vector3(450, 220, 0));
        state.motion = clipAgachar;
        state.writeDefaultValues = true;
        EditorUtility.SetDirty(state); EditorUtility.SetDirty(copia);
        Undo.RecordObject(animator, "58 - Usar copia controller com agachar real");
        animator.runtimeAnimatorController = copia;
        return copiaPath;
    }
    private void Aplicar()
    {
        if (EditorApplication.isPlaying || !scooby || !olhos) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        { EditorUtility.DisplayDialog("Etapa 58", "Salve a cena antes da instalacao.", "OK"); return; }
        if (aplicarAgachar && (!clipAgachar || !animator))
        { EditorUtility.DisplayDialog("Etapa 58", "Selecione o CLIP REAL de agachar antes de aplicar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Etapa 58", "APLICAR NA CENA COM BACKUP?\n\n" +
            "Novos componentes serao adicionados e os guardas de tela preta serao desativados. " +
            "A integracao original de baus e mordidas exige validacao em Play Mode.", "FAZER BACKUP E APLICAR", "Cancelar")) return;
        try
        {
            string dir = Pasta + "/Backups";
            Directory.CreateDirectory(dir);
            string destino = AssetDatabase.GenerateUniqueAssetPath(dir + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_antes58.unity");
            File.Copy(scene.path, destino); AssetDatabase.ImportAsset(destino);
            string controller = "NAO APLICADO";
            if (aplicarAgachar) controller = InstalarClipAgachar();
            if (aplicarCamera)
            {
                DisablePrevious(olhos);
                Undo.RecordObject(olhos, "58 - Garantir renderizar Default");
                olhos.cullingMask |= 1;
                SR58CameraContatoSeguro g = olhos.GetComponent<SR58CameraContatoSeguro>();
                if (!g) g = Undo.AddComponent<SR58CameraContatoSeguro>(olhos.gameObject);
                Undo.RecordObject(g, "58 - Instalar recuo de camera"); g.scooby = scooby; g.cameraOlhos = olhos;
            }
            if (aplicarBaus)
            {
                SR58OlharBau b = olhos.GetComponent<SR58OlharBau>();
                if (!b) b = Undo.AddComponent<SR58OlharBau>(olhos.gameObject);
                Undo.RecordObject(b, "58 - Restaurar olhar do bau");
                b.scooby = scooby; b.cameraOlhos = olhos; b.baus.Clear(); b.baus.AddRange(baus);
                SR58CameraContatoSeguro g = olhos.GetComponent<SR58CameraContatoSeguro>();
                if (g) { Undo.RecordObject(g, "58 - Ignorar movimento da camera especial"); g.olharBau = b; }
                foreach (MonoBehaviour bau in baus)
                {
                    SerializedObject so = new SerializedObject(bau);
                    SerializedProperty sens = so.FindProperty("sensibilidadeVisaoDentro");
                    SerializedProperty limite = so.FindProperty("anguloMaximoOlharLateral");
                    if (sens != null && sens.propertyType == SerializedPropertyType.Float && sens.floatValue < .1f) sens.floatValue = 1.2f;
                    if (limite != null && limite.propertyType == SerializedPropertyType.Float && limite.floatValue < 30f) limite.floatValue = 85f;
                    so.ApplyModifiedProperties();
                }
            }
            if (aplicarMordida)
            {
                SR58MordidaCurta g = scooby.GetComponent<SR58MordidaCurta>();
                if (!g) g = Undo.AddComponent<SR58MordidaCurta>(scooby.gameObject);
                Undo.RecordObject(g, "58 - Alcance fisico da mordida");
                g.scoobyMordida = mordida; g.raizScooby = scooby; g.referenciaBoca = cabeca;
                g.distanciaMaxima = alcanceG; g.diferencaVerticalMaxima = toleranciaVertical;
                // Um gate antigo no mesmo objeto faria o script alternar enabled duas vezes.
                foreach (MonoBehaviour mb in scooby.GetComponents<MonoBehaviour>())
                    if (mb && mb.GetType().Name == "SR57LimitadorMordida")
                    { Undo.RecordObject(mb,"58 - Gate de mordida anterior"); mb.enabled = false; }
            }
            if (aplicarAgachar)
            {
                SR58AgachamentoReal a = scooby.GetComponent<SR58AgachamentoReal>();
                if (!a) a = Undo.AddComponent<SR58AgachamentoReal>(scooby.gameObject);
                Undo.RecordObject(a, "58 - Animacao fisica agachar");
                a.controleAgachar = agachar; a.animatorReal = animator;
                a.campoEstadoAgachar = nomeCampoAgachar;
                a.alterarCapsula = reduzirCapsula;
                foreach (MonoBehaviour mb in scooby.GetComponents<MonoBehaviour>())
                    if (mb && mb.GetType().Name == "SR57AnimatorAgachar")
                    { Undo.RecordObject(mb,"58 - Ponte antiga agachar"); mb.enabled = false; }
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            string msg = "BACKUP: " + destino + "\nANIMATOR: " + controller +
                "\nScripts antigos de gameplay preservados. Teste os 4 casos separadamente.";
            Debug.Log("[SR58] " + msg); EditorUtility.DisplayDialog("Etapa 58", msg, "OK");
            GerarRelatorio();
        }
        catch (Exception ex) { Debug.LogException(ex); EditorUtility.DisplayDialog("SR58 FALHA", ex.Message, "OK"); }
    }
}
#endif
