#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun66;

/// <summary>
/// Instala animacao ORIGINAL de agachar na copia do Controller, vinculando-a
/// ao estado do ScoobyAgachar existente; faz backup da cena antes de alterar.
/// Não altera WASD, veloc., rigidbody, camera, baus, mordida ou arte.
/// </summary>
public sealed class SR66Instalador : EditorWindow
{
    private Transform scooby;
    private MonoBehaviour scoobyAgachar;
    private Animator animator;
    private MonoBehaviour preview;
    private AnimationClip clip;
    private string nomeCampo = "agachado";
    private bool permitirEntradaPorTecla = true;
    private KeyCode teclaAgacharExistente = KeyCode.LeftControl;
    private bool alternarTecla;
    private bool suspenderPreview = true;
    private bool ajustarCapsula;
    private string relatorio = "Clique em DETECTAR.";
    private Vector2 scroll;
    private const string basePath = "Assets/SausageRun66";

    [MenuItem("Sausage Run/66 - AGACHAR: animacao REAL do Scooby (corrigir)", false, 66)]
    public static void Abrir() { GetWindow<SR66Instalador>("Scooby 66 - Agachar real"); }

    [MenuItem("Sausage Run/66A - AGACHAR: destravar ligacao com ScoobyAgachar", false, 66)]
    public static void Abrir66A() { Abrir(); }

    [MenuItem("Tools/Scooby/66 - Vincular animacao real de agachar", false, 66)]
    public static void Menu2() { Abrir(); }

    private void OnEnable() { Detectar(); }

    private static IEnumerable<Transform> Todos(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject r in cena.GetRootGameObjects())
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true)) yield return t;
    }

    private static MonoBehaviour LocalizarScript(Transform root, string nome)
    {
        if (!root) return null;
        foreach (MonoBehaviour b in root.GetComponentsInChildren<MonoBehaviour>(true))
            if (b && b.GetType().Name == nome) return b;
        return null;
    }

    private static bool CampoBool(MonoBehaviour obj, string nome)
    {
        if (!obj || string.IsNullOrEmpty(nome)) return false;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type type = obj.GetType();
        FieldInfo f = type.GetField(nome, flags);
        if (f != null && f.FieldType == typeof(bool)) return true;
        PropertyInfo p = type.GetProperty(nome, flags);
        return p != null && p.PropertyType == typeof(bool) && p.CanRead && p.GetIndexParameters().Length == 0;
    }

    private static List<string> CamposBooleanosDeAgachar(MonoBehaviour obj)
    {
        List<string> candidatos = new List<string>();
        if (!obj) return candidatos;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type type = obj.GetType();
        foreach (FieldInfo f in type.GetFields(flags))
        {
            string n = f.Name.ToLowerInvariant();
            if (f.FieldType == typeof(bool) &&
                (n.Contains("agach") || n.Contains("crouch") || n.Contains("duck")))
                candidatos.Add(f.Name);
        }
        foreach (PropertyInfo prop in type.GetProperties(flags))
        {
            string n = prop.Name.ToLowerInvariant();
            if (prop.PropertyType == typeof(bool) && prop.CanRead &&
                prop.GetIndexParameters().Length == 0 &&
                (n.Contains("agach") || n.Contains("crouch") || n.Contains("duck")) &&
                !candidatos.Contains(prop.Name)) candidatos.Add(prop.Name);
        }
        return candidatos;
    }

    private static bool Candidato(AnimationClip c)
    {
        if (!c || c.legacy || c.length < 0.04f) return false;
        string n = c.name.ToLowerInvariant();
        if (!n.Contains("crouch") && !n.Contains("agach") && !n.Contains("duck")) return false;
        if (n.Contains("enter") || n.Contains("exit") || n.Contains("entrada") || n.Contains("saida") ||
            n.Contains("start") || n.Contains("stop")) return false;
        return true;
    }

    private void Detectar()
    {
        scooby = null; animator = null; preview = null; scoobyAgachar = null;
        Scene cena = SceneManager.GetActiveScene();
        foreach (Transform t in Todos(cena)) if (t.name == "Scooby") { scooby = t; break; }
        if (scooby)
        {
            scoobyAgachar = LocalizarScript(scooby, "ScoobyAgachar");
            if (!CampoBool(scoobyAgachar, nomeCampo))
            {
                List<string> candidatos = CamposBooleanosDeAgachar(scoobyAgachar);
                if (candidatos.Count == 1) nomeCampo = candidatos[0];
            }
            Transform visual = null;
            foreach (Transform t in scooby.GetComponentsInChildren<Transform>(true))
                if (t.name == "Scooby_Visual3D") { visual = t; break; }
            animator = visual ? visual.GetComponent<Animator>() : null;
            if (!animator) animator = scooby.GetComponentInChildren<Animator>(true);
            preview = LocalizarScript(scooby, "Scooby3DMapPreview");
        }
        if (animator && animator.runtimeAnimatorController)
        {
            foreach (AnimationClip c in animator.runtimeAnimatorController.animationClips)
                if (Candidato(c)) { clip = c; break; }
        }
        if (!clip)
        {
            string[] ids = AssetDatabase.FindAssets("t:AnimationClip");
            foreach (string guid in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AnimationClip candidate = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
                if (Candidato(candidate)) { clip = candidate; break; }
                foreach (UnityEngine.Object a in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    AnimationClip sub = a as AnimationClip;
                    if (Candidato(sub)) { clip = sub; break; }
                }
                if (clip) break;
            }
        }
        Relatorio();
    }

    private static int Bindings(AnimationClip c)
    {
        if (!c) return 0;
        try { return AnimationUtility.GetCurveBindings(c).Length + AnimationUtility.GetObjectReferenceCurveBindings(c).Length; }
        catch (Exception) { return 0; }
    }

    private void Relatorio()
    {
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().path);
        sb.AppendLine("Scooby: " + (scooby ? "OK" : "FALTA") + " | ScoobyAgachar: " + (scoobyAgachar ? "OK" : "FALTA"));
        sb.AppendLine("Animator no modelo: " + (animator ? animator.name : "FALTA"));
        sb.AppendLine("Controller: " + (animator && animator.runtimeAnimatorController ? animator.runtimeAnimatorController.name : "FALTA"));
        sb.AppendLine("Clipe selecionado: " + (clip ? clip.name : "FALTA") + " | curvas=" + Bindings(clip));
        bool boolDisponivel = CampoBool(scoobyAgachar, nomeCampo);
        sb.AppendLine("Bool original '" + nomeCampo + "': " + (boolDisponivel ? "OK" : "NAO ENCONTRADO"));
        List<string> candidatos = CamposBooleanosDeAgachar(scoobyAgachar);
        sb.AppendLine("Outros candidatos booleanos: " + (candidatos.Count == 0 ? "nenhum exposto" : string.Join(", ", candidatos.ToArray())));
        sb.AppendLine("Entrada usada: " + (boolDisponivel ? "estado do ScoobyAgachar" :
            permitirEntradaPorTecla ? "ESPELHAR tecla " + teclaAgacharExistente + (alternarTecla ? " (alternar)" : " (segurar)") : "INATIVA"));
        sb.AppendLine("Preview animacoes: " + (preview ? preview.name + " | ativo=" + preview.enabled : "NAO LOCALIZADO"));
        if (animator && animator.runtimeAnimatorController)
        {
            AnimatorController ac = animator.runtimeAnimatorController as AnimatorController;
            sb.AppendLine("Controller editavel: " + (ac ? "SIM (sera copiado)" : "NAO: selecione AnimatorController comum"));
            if (ac) sb.AppendLine("Path: " + AssetDatabase.GetAssetPath(ac));
        }
        if (scooby)
        {
            SR66AgachamentoAnimado existing = scooby.GetComponent<SR66AgachamentoAnimado>();
            sb.AppendLine("SR66 existente: " + (existing ? "SIM (sera atualizado)" : "NAO"));
            foreach (MonoBehaviour m in scooby.GetComponents<MonoBehaviour>())
                if (m && (m.GetType().Name == "SR57AnimatorAgachar" || m.GetType().Name == "SR58AgachamentoReal"))
                    sb.AppendLine("Ponte antiga: " + m.GetType().Name + " | ativo=" + m.enabled);
            sb.AppendLine("Capsula: " + (scooby.GetComponent<CapsuleCollider>() ? "SIM" : "NAO") +
                " | CharacterController: " + (scooby.GetComponent<CharacterController>() ? "SIM" : "NAO"));
        }
        if (clip && Bindings(clip) == 0 && !clip.humanMotion)
            sb.AppendLine("ATENCAO: o clip nao expõe curvas de animacao. Verifique se é uma animação real compatível com o rig.");
        sb.AppendLine("NOTA: sem ScoobyAgachar.cs, a tecla de agachar nao pode ser detectada no codigo original; ajuste-a manualmente e confira em Play Mode.");
        relatorio = sb.ToString(); Repaint();
    }

    private bool PodeAplicar()
    {
        if (EditorApplication.isPlaying || EditorApplication.isCompiling || !scooby || !scoobyAgachar ||
            !animator || !clip || (Bindings(clip) == 0 && !clip.humanMotion) ||
            (!CampoBool(scoobyAgachar, nomeCampo) && !permitirEntradaPorTecla)) return false;
        AnimatorController ac = animator.runtimeAnimatorController as AnimatorController;
        if (!ac || ac.layers.Length == 0 || ac.layers[0].stateMachine == null) return false;
        string p = AssetDatabase.GetAssetPath(ac);
        return !string.IsNullOrEmpty(p) && p.EndsWith(".controller", StringComparison.OrdinalIgnoreCase);
    }

    private void OnGUI()
    {
        GUILayout.Label("CORRECAO 66A | AGACHAR COM A ANIMACAO ORIGINAL", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Integra o estado real ScoobyAgachar ao Animator 3D. O Controller é COPIADO; " +
            "nao cria malhas, nao altera escala, WASD, camera, mordida, baus ou fisica. " +
            "Desliga apenas pontes de animacao SR57/58 em conflito.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR SCOOBY, AGACHAR E CLIP", GUILayout.Height(34))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        scoobyAgachar = (MonoBehaviour)EditorGUILayout.ObjectField("ScoobyAgachar original", scoobyAgachar, typeof(MonoBehaviour), true);
        animator = (Animator)EditorGUILayout.ObjectField("Animator 3D", animator, typeof(Animator), true);
        preview = (MonoBehaviour)EditorGUILayout.ObjectField("Animacao preview", preview, typeof(MonoBehaviour), true);
        clip = (AnimationClip)EditorGUILayout.ObjectField("Clip REAL de agachar", clip, typeof(AnimationClip), false);
        nomeCampo = EditorGUILayout.TextField("Campo bool no ScoobyAgachar", nomeCampo);
        if (!CampoBool(scoobyAgachar, nomeCampo))
        {
            EditorGUILayout.HelpBox("O bool '" + nomeCampo + "' NAO existe nesse ScoobyAgachar. " +
                "Use a tecla que ja aciona o agachamento no jogo. Essa ponte aciona somente a ANIMACAO, nao cria movimento paralelo.", MessageType.Warning);
            permitirEntradaPorTecla = EditorGUILayout.ToggleLeft("Espelhar tecla de AGACHAR existente (se nao houver bool)", permitirEntradaPorTecla);
            if (permitirEntradaPorTecla)
            {
                teclaAgacharExistente = (KeyCode)EditorGUILayout.EnumPopup("Tecla de agachar JA usada", teclaAgacharExistente);
                alternarTecla = EditorGUILayout.ToggleLeft("Modo alternar (um toque agacha / outro levanta)", alternarTecla);
                EditorGUILayout.HelpBox("Escolha a MESMA tecla e o MESMO modo usados pelo ScoobyAgachar. " +
                    "Se o original usa segurar Ctrl, deixe modo alternar desmarcado. Se usa pressionar C uma vez para agachar, marque alternar.", MessageType.Info);
            }
        }
        suspenderPreview = EditorGUILayout.ToggleLeft("Pausar controlador preview ENQUANTO agachado", suspenderPreview);
        ajustarCapsula = EditorGUILayout.ToggleLeft("Opcional: reduzir capsula existente (somente se original NAO fizer)", ajustarCapsula);
        EditorGUILayout.HelpBox("O clip precisa dobrar o corpo/patas no proprio rig. Se ele nao tiver essa pose, " +
            "nenhum script pode transformar uma animacao em pose de agachar sem editar a animacao. " +
            "A opcao de capsula nao substitui animacao.", MessageType.Warning);
        if (GUILayout.Button("2. REVERIFICAR COMPONENTES E CLIP", GUILayout.Height(30))) Relatorio();
        if (!PodeAplicar())
            EditorGUILayout.HelpBox("INSTALACAO BLOQUEADA: confira ScoobyAgachar, AnimatorController, clip e origem do agachamento (bool OU tecla).", MessageType.Error);
        using (new EditorGUI.DisabledScope(!PodeAplicar()))
            if (GUILayout.Button("3. BACKUP + INSTALAR AGACHAMENTO ANIMADO", GUILayout.Height(42))) Aplicar();
        if (GUILayout.Button("COPIAR RELATORIO")) EditorGUIUtility.systemCopyBuffer = relatorio;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(relatorio, EditorStyles.textArea, GUILayout.MinHeight(230));
        EditorGUILayout.EndScrollView();
    }

    private static AnimatorState EncontrarEstado(AnimatorStateMachine m, string nome)
    {
        foreach (ChildAnimatorState a in m.states) if (a.state && a.state.name == nome) return a.state;
        return null;
    }

    private static AnimatorController CriarController(AnimatorController original, AnimationClip c)
    {
        const string pasta = basePath + "/Generated";
        if (!Directory.Exists(pasta)) Directory.CreateDirectory(pasta);
        string origem = AssetDatabase.GetAssetPath(original);
        string path = AssetDatabase.GenerateUniqueAssetPath(pasta + "/Scooby_Agachar66.controller");
        if (!AssetDatabase.CopyAsset(origem, path)) throw new IOException("Falha ao copiar o AnimatorController original.");
        AssetDatabase.ImportAsset(path);
        AnimatorController novo = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (!novo) throw new InvalidOperationException("Copia do AnimatorController nao pode ser carregada: " + path);
        bool existe = false;
        foreach (AnimatorControllerParameter x in novo.parameters)
            if (x.name == "SR66_Agachado")
            {
                if (x.type != AnimatorControllerParameterType.Bool)
                    throw new InvalidOperationException("Parametro SR66_Agachado ja existe com tipo diferente de bool.");
                existe = true;
            }
        if (!existe) novo.AddParameter("SR66_Agachado", AnimatorControllerParameterType.Bool);
        AnimatorStateMachine machine = novo.layers[0].stateMachine;
        AnimatorState retorno = machine.defaultState;
        AnimatorState crouch = EncontrarEstado(machine, "SR66_Crouch");
        if (!crouch) crouch = machine.AddState("SR66_Crouch", new Vector3(420, 280, 0));
        crouch.motion = c;
        crouch.speed = 1f;
        crouch.writeDefaultValues = true;
        // entrada imediata a partir de qualquer estado, sem exigir fim de Idle ou Walk
        AnimatorStateTransition enter = null;
        foreach (AnimatorStateTransition t in machine.anyStateTransitions)
            if (t.destinationState == crouch) { enter = t; break; }
        if (enter == null) enter = machine.AddAnyStateTransition(crouch);
        enter.hasExitTime = false;
        enter.hasFixedDuration = true;
        enter.duration = .12f;
        enter.canTransitionToSelf = false;
        enter.AddCondition(AnimatorConditionMode.If, 0f, "SR66_Agachado");
        // retorno ao estado que o controller ja usava quando estava em pe
        if (!retorno || retorno == crouch) retorno = EncontrarEstado(machine, "Idle");
        if (!retorno || retorno == crouch)
            throw new InvalidOperationException("Controller sem estado em pe para sair do agachamento. Nenhuma mudanca aplicada a cena.");
        AnimatorStateTransition exit = null;
        foreach (AnimatorStateTransition t in crouch.transitions)
            if (t.destinationState == retorno) { exit = t; break; }
        if (exit == null) exit = crouch.AddTransition(retorno);
        exit.hasExitTime = false;
        exit.hasFixedDuration = true;
        exit.duration = .12f;
        exit.AddCondition(AnimatorConditionMode.IfNot, 0f, "SR66_Agachado");
        EditorUtility.SetDirty(crouch);
        EditorUtility.SetDirty(machine);
        EditorUtility.SetDirty(novo);
        AssetDatabase.SaveAssets();
        return novo;
    }

    private void Aplicar()
    {
        if (!PodeAplicar()) return;
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("Etapa 66", "Salve a cena antes de instalar.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("ETAPA 66", "Criar backup e instalar animacao real de agachar? " +
            "A copia do AnimatorController usara o clipe '" + clip.name + "'.", "BACKUP + INSTALAR", "Cancelar")) return;
        string backup = null;
        try
        {
            const string pasta = basePath + "/Backups";
            if (!Directory.Exists(pasta)) Directory.CreateDirectory(pasta);
            backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
                Path.GetFileNameWithoutExtension(cena.path) + "_antes66.unity");
            if (!AssetDatabase.CopyAsset(cena.path, backup)) throw new IOException("Nao foi possivel gerar backup da cena.");
            AnimatorController fonte = animator.runtimeAnimatorController as AnimatorController;
            AnimatorController novo = CriarController(fonte, clip);
            Undo.RecordObject(animator, "SR66 - AnimatorController com Crouch original");
            animator.runtimeAnimatorController = novo;
            EditorUtility.SetDirty(animator);
            SR66AgachamentoAnimado ponte = scooby.GetComponent<SR66AgachamentoAnimado>();
            if (!ponte) ponte = Undo.AddComponent<SR66AgachamentoAnimado>(scooby.gameObject);
            Undo.RecordObject(ponte, "SR66 - integrar agachamento no Animator");
            ponte.scoobyAgacharOriginal = scoobyAgachar;
            ponte.animatorScooby = animator;
            ponte.controladorPreview = preview;
            ponte.campoEstado = nomeCampo;
            ponte.parametroAnimator = "SR66_Agachado";
            ponte.nomeEstado = "SR66_Crouch";
            ponte.suspenderPreviewEnquantoAgachado = suspenderPreview;
            ponte.ajustarCapsulaExistente = ajustarCapsula;
            ponte.permitirTeclaAlternativa = !CampoBool(scoobyAgachar, nomeCampo) && permitirEntradaPorTecla;
            ponte.teclaAlternativa = teclaAgacharExistente;
            ponte.alternarTeclaAlternativa = alternarTecla;
            ponte.forcarAgachamentoParaTeste = false;
            ponte.diagnosticoEmTela = true;
            ponte.enabled = true;
            EditorUtility.SetDirty(ponte);
            foreach (MonoBehaviour b in scooby.GetComponents<MonoBehaviour>())
            {
                if (!b) continue;
                string n = b.GetType().Name;
                if ((n == "SR57AnimatorAgachar" || n == "SR58AgachamentoReal") && b.enabled)
                { Undo.RecordObject(b, "SR66 - desligar ponte antiga de agachamento"); b.enabled = false; EditorUtility.SetDirty(b); }
            }
            EditorSceneManager.MarkSceneDirty(cena);
            if (!EditorSceneManager.SaveScene(cena)) throw new IOException("Cena nao foi salva.");
            AssetDatabase.SaveAssets();
            Debug.Log("[SR66A] INSTALADO para teste. Cena backup: " + backup + "; Animator: " + AssetDatabase.GetAssetPath(novo) + "; clip: " + clip.name);
            EditorUtility.DisplayDialog("Correcao 66A - Preparada para teste", "Backup: " + backup +
                "\nController: " + novo.name +
                "\nEntre no Play Mode e observe o diagnostico SR66. " +
                "Se 'original=OK', 'agachado=True' e 'clip=True' mas a pose nao baixar, " +
                "a ANIMACAO SELECIONADA nao flexiona o rig: examine o clipe original.", "OK");
            Relatorio();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("66 - Instalacao interrompida", e.Message +
                "\nBackup disponivel: " + (backup ?? "nao gerado") +
                ". Confira/recupere a cena antes de tentar novamente.", "OK");
        }
    }
}
#endif
