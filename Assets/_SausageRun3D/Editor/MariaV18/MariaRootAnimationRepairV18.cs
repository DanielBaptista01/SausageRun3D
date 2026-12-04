#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using SausageRun3D.MariaIntegration;

namespace SausageRun3D.MariaIntegration.Editor
{
    /// <summary>
    /// HOTFIX V18: preserva modelos, malha, materiais, FBX, estados e transicoes originais.
    /// Cria COPIAS editaveis dos clips e do AnimatorController, remove apenas CURVAS
    /// de Transform do objeto raiz (path vazio) e protege o visual em LateUpdate.
    /// </summary>
    public sealed class MariaRootAnimationRepairV18 : EditorWindow
    {
        const string Out = "Assets/_SausageRun3D/MariaV18";
        const string Generated = Out + "/Generated";
        const string Backups = Out + "/SceneBackups";
        const string NewController = Generated + "/Maria3D_Controller_V18_ROOT_FIX.controller";
        const string TargetName = "Maria_Visual_V17";

        Vector2 scroll;
        string report = "Primeiro selecione Maria > Maria_Visual_V17 e saia do Play Mode.";

        [MenuItem("Tools/Sausage Run 3D/Maria/Corrigir Maria deitada e gigante V18")]
        [MenuItem("Sausage Run/Maria/Corrigir Maria deitada e gigante V18")]
        static void Open()
        {
            GetWindow<MariaRootAnimationRepairV18>("Maria | Corrigir Root V18").minSize = new Vector2(605, 370);
        }

        void OnGUI()
        {
            EditorGUILayout.LabelField("MARIA V18 | ANIMACAO GIRANDO E ESCALANDO O PERSONAGEM", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Quando o Animator ativa, a raiz Maria_Visual_V17 aparece com X=-89.98 e escala=100. " +
                "Este reparo copia o Controller/clipes, remove apenas curvas que animam o Transform da raiz " +
                "(path vazio) e adiciona uma trava de root visual. Mantem os movimentos dos ossos.", MessageType.Info);
            if (GUILayout.Button("1 - DIAGNOSTICAR ROOT DO ANIMATOR", GUILayout.Height(32)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - CRIAR COPIAS CORRIGIDAS E APLICAR A MARIA", GUILayout.Height(34)))
                EditorApplication.delayCall += Repair;
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Relatorio", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.MinHeight(165), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("NUNCA execute durante o Play Mode. " +
                "O projeto original, os 11 FBX, a textura e a MariaAI nao sao modificados. " +
                "Teste Idle, Walk, Run, Search, Alert e Crouch depois.", MessageType.Warning);
        }

        static void MakeFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) MakeFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static bool IsRootTransformCurve(EditorCurveBinding binding)
        {
            if (!string.IsNullOrEmpty(binding.path)) return false;
            if (binding.type != typeof(Transform)) return false;
            string prop = binding.propertyName ?? "";
            // Curvas da raiz no FBX podem estar em Euler ou Quaternion.
            return prop.StartsWith("m_LocalPosition", StringComparison.Ordinal) ||
                   prop.StartsWith("m_LocalRotation", StringComparison.Ordinal) ||
                   prop.StartsWith("m_LocalScale", StringComparison.Ordinal) ||
                   prop.StartsWith("localEulerAngles", StringComparison.Ordinal) ||
                   prop.StartsWith("localPosition", StringComparison.Ordinal) ||
                   prop.StartsWith("localRotation", StringComparison.Ordinal) ||
                   prop.StartsWith("localScale", StringComparison.Ordinal);
        }

        static bool TryGetSelection(out GameObject visual, out Animator animator,
            out AnimatorController controller, out string error)
        {
            visual = null;
            animator = null;
            controller = null;
            error = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                error = "Saia do Play Mode antes do diagnostico/reparo.";
                return false;
            }
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                error = "Selecione Maria_Visual_V17 na Hierarchy (nao no Project).";
                return false;
            }
            // Aceita Maria selecionada, mas procura o visual somente entre seus filhos.
            if (selected.name == "Maria")
            {
                Transform child = selected.transform.Find(TargetName);
                selected = child != null ? child.gameObject : null;
            }
            if (selected == null || selected.name != TargetName)
            {
                error = "Selecione precisamente Maria > " + TargetName + " na Hierarchy.";
                return false;
            }
            if (!selected.scene.IsValid() || !selected.scene.isLoaded || string.IsNullOrEmpty(selected.scene.path))
            {
                error = "Abra e salve a cena implement_maria antes de executar.";
                return false;
            }
            Animator a = selected.GetComponent<Animator>();
            if (!a)
            {
                error = "Animator nao encontrado no objeto Maria_Visual_V17.";
                return false;
            }
            var c = a.runtimeAnimatorController as AnimatorController;
            if (c == null)
            {
                error = "AnimatorController nao encontrado. Precisa ser um Controller normal, nao Override Controller.";
                return false;
            }
            visual = selected;
            animator = a;
            controller = c;
            return true;
        }

        static IEnumerable<AnimatorState> AllStates(AnimatorStateMachine machine)
        {
            foreach (ChildAnimatorState item in machine.states) yield return item.state;
            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                foreach (AnimatorState state in AllStates(child.stateMachine)) yield return state;
        }

        static string Detail(AnimationClip clip)
        {
            var rootBindings = AnimationUtility.GetCurveBindings(clip).Where(IsRootTransformCurve).ToArray();
            var sb = new StringBuilder();
            sb.Append(clip.name).Append(": curvas raiz = ").Append(rootBindings.Length);
            foreach (EditorCurveBinding b in rootBindings)
            {
                var curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length == 0) continue;
                sb.Append("\n      ").Append(b.propertyName).Append(": ")
                    .Append(curve.keys[0].value.ToString("0.###"))
                    .Append(" -> ").Append(curve.keys[curve.length - 1].value.ToString("0.###"));
            }
            return sb.ToString();
        }

        void Diagnose()
        {
            GameObject visual;
            Animator animator;
            AnimatorController controller;
            string error;
            if (!TryGetSelection(out visual, out animator, out controller, out error))
            {
                report = error; Repaint(); return;
            }
            var states = controller.layers.SelectMany(layer => AllStates(layer.stateMachine)).ToArray();
            var clips = states.Select(s => s.motion).OfType<AnimationClip>().Distinct().ToArray();
            var sb = new StringBuilder();
            sb.AppendLine("DIAGNOSTICO SEM ALTERAR A CENA");
            sb.AppendLine("Visual: " + visual.name);
            sb.AppendLine("Transform Edit Mode: rotacao " + visual.transform.localEulerAngles +
                " | escala " + visual.transform.localScale);
            sb.AppendLine("Animator: " + controller.name);
            sb.AppendLine("Clipes: " + clips.Length + " / Estados: " + states.Length);
            foreach (AnimationClip clip in clips) sb.AppendLine(Detail(clip));
            if (clips.Length != 11)
                sb.AppendLine("ATENCAO: esperado 11 clipes. Nao e seguro aplicar reparo automatico.");
            if (clips.All(c => !AnimationUtility.GetCurveBindings(c).Any(IsRootTransformCurve)))
                sb.AppendLine("Nenhuma curva de Transform na raiz detectada. A trava secundaria pode impedir a deitacao; exportacao FBX/Avatar ainda deve ser revisada.");
            report = sb.ToString();
            Debug.Log("[Maria V18] " + report);
            Repaint();
        }

        void Repair()
        {
            GameObject visual;
            Animator animator;
            AnimatorController controller;
            string error;
            if (!TryGetSelection(out visual, out animator, out controller, out error))
            {
                report = error; Repaint(); return;
            }
            if (AssetDatabase.GetAssetPath(controller) == NewController)
            {
                report = "V18 ja esta aplicada. Nao criar duplicatas. Teste o Play Mode.";
                Repaint(); return;
            }
            var states = controller.layers.SelectMany(layer => AllStates(layer.stateMachine)).ToArray();
            if (states.Length != 11 || states.Any(s => !(s.motion is AnimationClip)))
            {
                report = "A instalacao esperava 11 estados, cada um com um AnimationClip direto. " +
                    "Encontrados: " + states.Length + ". Reparo cancelado para evitar alterar uma configuracao personalizada.";
                Repaint(); return;
            }
            var clips = states.Select(s => (AnimationClip)s.motion).Distinct().ToArray();
            if (clips.Length != 11)
            {
                report = "Foram encontradas referencias de clipes duplicadas. Reparo cancelado.";
                Repaint(); return;
            }
            Vector3 rot = visual.transform.localEulerAngles;
            Vector3 scale = visual.transform.localScale;
            if (Vector3.Distance(scale, Vector3.one) > 0.1f ||
                Quaternion.Angle(visual.transform.localRotation, Quaternion.identity) > 10f)
            {
                report = "O visual ja possui transform nao neutro EM EDIT MODE: " +
                    "escala=" + scale + ", rotacao=" + rot + ". Nao vou gravar este valor como referencia. " +
                    "Pare o Play, confira os overrides e restaure o prefab visual para escala (1,1,1) e rotacao (0,0,0) antes.";
                Repaint(); return;
            }
            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(NewController) != null)
            {
                report = "Controlador V18 ja existe, mas nao esta atribuido ao visual. " +
                    "Nao sobrescrever recursos existentes. Verifique a cena ou renomeie o Controller V18 apos um backup.";
                Repaint(); return;
            }
            if (!EditorUtility.DisplayDialog("Maria V18 - corrigir root da animacao",
                "Farei backup da cena e COPIAS de 11 clipes e do Controller. " +
                "Removerei apenas curvas do Transform da raiz do visual e adicionarei trava local. " +
                "A malha, os ossos, a textura, os FBX, a IA e o Scooby ficarao inalterados. Continuar?",
                "Criar backup e corrigir", "Cancelar")) return;

            // Primeiro copia a cena; nao modifica nada nela se o backup falhar.
            var scene = visual.scene;
            try
            {
                MakeFolder(Generated);
                MakeFolder(Backups);
                if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Nao foi possivel salvar a cena.");
                string backup = AssetDatabase.GenerateUniqueAssetPath(Backups + "/" +
                    Path.GetFileNameWithoutExtension(scene.path) + "_ANTES_ROOT_V18.unity");
                if (!AssetDatabase.CopyAsset(scene.path, backup))
                    throw new Exception("Backup da cena falhou. Nada sera alterado.");
                AssetDatabase.SaveAssets();

                // Copiar controller preserva estados, parametros e transicoes.
                string sourceController = AssetDatabase.GetAssetPath(controller);
                if (!AssetDatabase.CopyAsset(sourceController, NewController))
                    throw new Exception("Nao foi possivel copiar o controller original.");
                AnimatorController newController = AssetDatabase.LoadAssetAtPath<AnimatorController>(NewController);
                if (!newController) throw new Exception("Copia do AnimatorController nao pode ser carregada.");

                var replacements = new Dictionary<AnimationClip, AnimationClip>();
                var log = new StringBuilder();
                int removed = 0;
                foreach (AnimationClip original in clips)
                {
                    AnimationClip copy = Instantiate(original);
                    copy.name = original.name + "_V18_no_root";
                    copy.hideFlags = HideFlags.None;
                    string path = AssetDatabase.GenerateUniqueAssetPath(Generated + "/" + copy.name + ".anim");
                    AssetDatabase.CreateAsset(copy, path);
                    int count = 0;
                    foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(copy))
                    {
                        if (!IsRootTransformCurve(binding)) continue;
                        AnimationUtility.SetEditorCurve(copy, binding, null);
                        count++;
                    }
                    replacements.Add(original, copy);
                    removed += count;
                    log.AppendLine(original.name + ": " + count + " curvas de root removidas");
                    EditorUtility.SetDirty(copy);
                }

                var newStates = newController.layers.SelectMany(l => AllStates(l.stateMachine)).ToArray();
                int replaced = 0;
                foreach (AnimatorState state in newStates)
                {
                    var original = state.motion as AnimationClip;
                    AnimationClip corrected;
                    if (!original || !replacements.TryGetValue(original, out corrected))
                    {
                        // Em controlador clonado, o clip pode ter a MESMA origem mas instancia diferente;
                        // buscar pelo caminho + nome como alternativa segura.
                        string origPath = original ? AssetDatabase.GetAssetPath(original) : null;
                        var pair = replacements.FirstOrDefault(kv => kv.Key && original &&
                            kv.Key.name == original.name && AssetDatabase.GetAssetPath(kv.Key) == origPath);
                        corrected = pair.Value;
                    }
                    if (!corrected) throw new Exception("Nao foi possivel mapear estado " + state.name + " para o clip corrigido.");
                    state.motion = corrected;
                    EditorUtility.SetDirty(state);
                    replaced++;
                }
                if (replaced != 11) throw new Exception("Nao foram alterados todos os 11 estados.");
                EditorUtility.SetDirty(newController);

                Undo.RecordObject(animator, "Maria V18 - corrigir controller");
                animator.runtimeAnimatorController = newController;
                animator.applyRootMotion = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
                MariaVisualRootLockV18 lockRoot = visual.GetComponent<MariaVisualRootLockV18>();
                if (!lockRoot) lockRoot = Undo.AddComponent<MariaVisualRootLockV18>(visual);
                Undo.RecordObject(lockRoot, "Maria V18 - proteger root visual");
                lockRoot.ConfigureFromCurrentTransform();
                EditorUtility.SetDirty(lockRoot);
                PrefabUtility.RecordPrefabInstancePropertyModifications(lockRoot);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                AssetDatabase.SaveAssets();

                report = "CORRECAO V18 APLICADA\nBackup: " + backup +
                    "\nController antigo preservado: " + sourceController +
                    "\nController novo: " + NewController +
                    "\nClipes corrigidos: " + replacements.Count + "/11" +
                    "\nCurvas de root removidas: " + removed +
                    "\nTrava local instalada: " + visual.name +
                    "\nO Animator deve permanecer LIGADO durante o teste.\n\n" + log +
                    "\nValidar em Play: escala 1/1/1, rotacao 0/0/0, sem interferencia na MariaAI." +
                    "\nSe a Maria continuar deitada mesmo com transform neutro, os problemas estao em curvas de ossos ou na conversao de Avatar: precisara corrigir a origem no Blender.";
                Debug.Log("[Maria V18] " + report);
                EditorGUIUtility.PingObject(newController);
                Repaint();
            }
            catch (Exception ex)
            {
                report = "REPARO INTERROMPIDO: " + ex.Message + "\nBackup da cena criado antes de editar quando possivel. " +
                    "Verifique Generated antes de executar de novo.\n" + ex;
                Debug.LogError("[Maria V18] " + ex);
                Repaint();
            }
        }
    }
}
#endif
