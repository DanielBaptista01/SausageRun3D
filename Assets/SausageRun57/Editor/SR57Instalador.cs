#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun57;

public sealed class SR57Instalador : EditorWindow
{
    private Transform scooby;
    private Camera olhos;
    private MonoBehaviour agachar, mordida;
    private Animator animator;
    private Transform referenciaFocinho;
    private float alcanceMordida = .55f;
    private bool desativarEscurecimento = true;
    private bool sincronizarAnimator = true;
    private bool ajustarRange = true;
    private string estadoAgachar = "Crouch";
    private bool verificarBaús = true;
    private string relatorio = "Clique DETECTAR para auditar a cena sem modifica-la.";
    private readonly List<string> avisos = new List<string>();

    [MenuItem("Sausage Run/57 - ESTABILIZAR camera, agachar, baus e mordida")]
    public static void Abrir() { GetWindow<SR57Instalador>("Sausage Run 57"); }

    [MenuItem("Tools/Scooby/57 - Diagnostico 4 mecanicas")]
    public static void AbrirAlternativo() { Abrir(); }

    private static Transform Encontrar(Scene scene, string nome)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t;
        return null;
    }

    private static MonoBehaviour EncontrarScript(Transform root, string nome)
    {
        if (!root) return null;
        foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true))
            if (b != null && b.GetType().Name == nome) return b;
        return null;
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("57 | REPAROS CONTROLADOS PARA 4 MECANICAS", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Nao modifica a fase nem substitui as mecanicas de bau/mordida. " +
            "Remove os mascaramentos conhecidos que causam tela preta e configura a animacao original de agachamento. " +
            "A integracao profunda dos baus exige o fonte de BauTesouroEsconderijo.cs.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR E DIAGNOSTICAR", GUILayout.Height(34))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby raiz", scooby, typeof(Transform), true);
        olhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
        animator = (Animator)EditorGUILayout.ObjectField("Animator do Scooby REAL", animator, typeof(Animator), true);
        agachar = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyAgachar", agachar, typeof(MonoBehaviour), true);
        mordida = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyMordida", mordida, typeof(MonoBehaviour), true);
        referenciaFocinho = (Transform)EditorGUILayout.ObjectField("Focinho/cabeca (referencia)", referenciaFocinho, typeof(Transform), true);
        EditorGUILayout.Space();
        desativarEscurecimento = EditorGUILayout.ToggleLeft("1. Desligar APENAS os mascaramentos pretos das etapas 52/53/56", desativarEscurecimento);
        sincronizarAnimator = EditorGUILayout.ToggleLeft("2. Adicionar ponte para animacao de agachar do Animator original", sincronizarAnimator);
        estadoAgachar = EditorGUILayout.TextField("Estado real no Animator", estadoAgachar);
        ajustarRange = EditorGUILayout.ToggleLeft("3. Ajustar alcanceMordida serializado (sem trocar a mecanica)", ajustarRange);
        alcanceMordida = EditorGUILayout.Slider("Alcance de mordida (unidades)", alcanceMordida, .20f, 1.0f);
        verificarBaús = EditorGUILayout.ToggleLeft("4. Incluir baus no relatorio (sem alterar a logica interna)", verificarBaús);
        if (GUILayout.Button("2. GERAR RELATORIO DETALHADO", GUILayout.Height(30))) GerarRelatorio();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || scooby == null || olhos == null))
            if (GUILayout.Button("3. BACKUP E APLICAR AJUSTES SEGUROS", GUILayout.Height(44))) Aplicar();
        EditorGUILayout.HelpBox(relatorio, MessageType.Info);
        foreach (string a in avisos) EditorGUILayout.LabelField(a, EditorStyles.wordWrappedMiniLabel);
    }

    private void Detectar()
    {
        Scene scene = SceneManager.GetActiveScene();
        scooby = Encontrar(scene, "Scooby");
        Transform tOlhos = Encontrar(scene, "Scooby_Visao_Olhos");
        olhos = tOlhos ? tOlhos.GetComponent<Camera>() : null;
        agachar = EncontrarScript(scooby, "ScoobyAgachar");
        mordida = EncontrarScript(scooby, "ScoobyMordida");
        Transform visual = Encontrar(scene, "Scooby_Visual3D");
        animator = visual ? visual.GetComponent<Animator>() : null;
        if (!animator && scooby) animator = scooby.GetComponentInChildren<Animator>();
        Transform head = Encontrar(scene, "head");
        referenciaFocinho = head;
        GerarRelatorio();
    }

    private static string Campos(SerializedObject obj)
    {
        StringBuilder b = new StringBuilder();
        SerializedProperty prop = obj.GetIterator();
        bool enter = true;
        while (prop.NextVisible(enter))
        {
            enter = false;
            if (prop.name.StartsWith("m_", StringComparison.Ordinal)) continue;
            if (prop.propertyType == SerializedPropertyType.Float) b.Append(prop.name + "=" + prop.floatValue.ToString("F3") + "; ");
            if (prop.propertyType == SerializedPropertyType.Boolean) b.Append(prop.name + "=" + prop.boolValue + "; ");
        }
        return b.ToString();
    }

    private void GerarRelatorio()
    {
        avisos.Clear();
        Scene scene = SceneManager.GetActiveScene();
        StringBuilder b = new StringBuilder();
        b.AppendLine("[SR57] Cena: " + scene.path);
        b.AppendLine("Scooby=" + (scooby ? scooby.name : "AUSENTE") +
            " Camera=" + (olhos ? olhos.name : "AUSENTE") +
            " Animator=" + (animator ? animator.name : "AUSENTE"));
        b.AppendLine("ScoobyAgachar=" + (agachar ? agachar.GetType().FullName : "AUSENTE"));
        b.AppendLine("ScoobyMordida=" + (mordida ? mordida.GetType().FullName : "AUSENTE"));
        if (agachar) b.AppendLine("Agachar: " + Campos(new SerializedObject(agachar)));
        if (mordida) b.AppendLine("Mordida: " + Campos(new SerializedObject(mordida)));
        if (animator)
        {
            b.Append("Animator parameters: ");
            foreach (AnimatorControllerParameter p in animator.parameters) b.Append(p.name + "(" + p.type + ") ");
            b.AppendLine();
            b.AppendLine("Estado '" + estadoAgachar + "' no layer 0=" + animator.HasState(0, Animator.StringToHash(estadoAgachar)));
        }
        if (olhos)
        {
            b.AppendLine("Camera pos=" + olhos.transform.position.ToString("F3") + " local=" + olhos.transform.localPosition.ToString("F3"));
            foreach (MonoBehaviour c in olhos.GetComponents<MonoBehaviour>())
            {
                if (c == null) continue;
                string type = c.GetType().Name;
                if (type.StartsWith("SR52") || type.StartsWith("SR53") || type.StartsWith("SR56"))
                    b.AppendLine(type + " enabled=" + c.enabled + " " + Campos(new SerializedObject(c)));
            }
        }
        if (verificarBaús)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (MonoBehaviour c in root.GetComponentsInChildren<MonoBehaviour>(true))
                    if (c && c.GetType().Name == "BauTesouroEsconderijo")
                        b.AppendLine("Bau: " + c.name + " enabled=" + c.enabled + " " + Campos(new SerializedObject(c)));
        }
        relatorio = b.ToString();
        GUIUtility.systemCopyBuffer = relatorio;
        Debug.Log(relatorio);
        if (agachar == null) avisos.Add("Nao encontrei ScoobyAgachar. A animação nao pode ser sincronizada automaticamente.");
        if (mordida == null) avisos.Add("Nao encontrei ScoobyMordida. O alcance nao sera alterado.");
        if (animator == null) avisos.Add("Nao encontrei Animator. A ponte de agachar nao sera instalada.");
        if (olhos == null) avisos.Add("Nao encontrei Scooby_Visao_Olhos. Confira a cena ativa.");
        Repaint();
    }

    private static bool DefinirBooleano(MonoBehaviour componente, string nome, bool valor)
    {
        SerializedObject s = new SerializedObject(componente);
        SerializedProperty p = s.FindProperty(nome);
        if (p == null || p.propertyType != SerializedPropertyType.Boolean) return false;
        Undo.RecordObject(componente, "57 - Desligar mascara preta de camera");
        p.boolValue = valor;
        s.ApplyModifiedProperties();
        return true;
    }

    private void Aplicar()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrWhiteSpace(scene.path) || !scooby || !olhos || EditorApplication.isPlaying)
        { EditorUtility.DisplayDialog("Etapa 57", "Salve a cena e confirme Scooby/Camera antes de aplicar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Etapa 57", "Aplicar somente ajustes seguros com backup? Nao altera o comportamento interno dos baus.", "APLICAR", "CANCELAR")) return;
        string dir = "Assets/SausageRun57/Backups";
        Directory.CreateDirectory(dir);
        string backup = AssetDatabase.GenerateUniqueAssetPath(dir + "/" + Path.GetFileNameWithoutExtension(scene.path) + "_antes57.unity");
        File.Copy(scene.path, backup);
        AssetDatabase.ImportAsset(backup);
        int alteracoes = 0;
        if (desativarEscurecimento)
        {
            foreach (MonoBehaviour b in olhos.GetComponents<MonoBehaviour>())
            {
                if (!b) continue;
                string t = b.GetType().Name;
                if (t == "SR56ProtecaoProximidade")
                    if (DefinirBooleano(b, "bloquearVisaoSeInsegura", false)) alteracoes++;
                if (t == "SR53CameraExteriorGuard")
                    if (DefinirBooleano(b, "ocultarVisaoInsegura", false)) alteracoes++;
                if (t == "SR52CameraGuard")
                    if (DefinirBooleano(b, "ocultarCenaSeLenteInvalida", false)) alteracoes++;
            }
        }
        if (ajustarRange && mordida)
        {
            SerializedObject so = new SerializedObject(mordida);
            SerializedProperty property = so.FindProperty("alcanceMordida");
            if (property != null && property.propertyType == SerializedPropertyType.Float)
            {
                Undo.RecordObject(mordida, "57 - Limitar alcance da mordida");
                property.floatValue = alcanceMordida;
                so.ApplyModifiedProperties(); alteracoes++;
            }
            else Debug.LogWarning("[SR57] Nao existe float alcanceMordida em ScoobyMordida. Alteracao ignorada.");
        }
        if (sincronizarAnimator && animator)
        {
            SR57AnimatorAgachar ponte = scooby.GetComponent<SR57AnimatorAgachar>();
            if (!ponte) ponte = Undo.AddComponent<SR57AnimatorAgachar>(scooby.gameObject);
            Undo.RecordObject(ponte, "57 - Ligar animator de agachamento");
            ponte.animatorScooby = animator;
            ponte.estadoAgachado = estadoAgachar;
            // Se o estado nao existe, nao forcar estado errado.
            ponte.controlarEstadoDoAnimator = animator.HasState(0, Animator.StringToHash(estadoAgachar));
            if (!ponte.controlarEstadoDoAnimator) Debug.LogWarning("[SR57] Estado de agachar nao detectado. Ajuste nome no Inspector e ative o componente apos verificar.");
            alteracoes++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        relatorio = "Backup: " + backup + "\n" + alteracoes + " alteracao(oes) aplicada(s). " +
                    "A visao nao deve mais ser substituida por mascara preta das etapas 52/53/56. " +
                    "Isso nao garante que a camera nao atravesse malhas; revise colisoes e scripts reais.";
        EditorUtility.DisplayDialog("Etapa 57", relatorio, "OK");
        Debug.Log("[SR57] " + relatorio);
    }
}
#endif
