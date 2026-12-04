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
    /// Repara visual invisivel causado por curvas de FBX que sobrescrevem
    /// a conversao de eixos/unidades aplicada ao SkinnedMeshRenderer.
    /// E um hotfix controlado, NAO uma retopologia ou novo rig.
    /// </summary>
    public sealed class MariaMeshVisibilityFixV19 : EditorWindow
    {
        private const string VisualName = "Maria_Visual_V17";
        private const string BackupDir = "Assets/_SausageRun3D/MariaV19/SceneBackups";
        private Vector2 scroll;
        private string report = "Selecione Maria > Maria_Visual_V17 (na Hierarchy), saia do Play e clique 1 - DIAGNOSTICAR.";
        private bool usePrefabTransform = true;

        private struct RestTransform
        {
            public Vector3 position;
            public Quaternion rotation;
            public Vector3 scale;
            public string source;
        }

        [MenuItem("Tools/Sausage Run 3D/Maria/19 - Recuperar modelo invisivel")]
        [MenuItem("Sausage Run/Maria/19 - Recuperar modelo invisivel")]
        private static void Open()
        {
            GetWindow<MariaMeshVisibilityFixV19>("Maria V19 | Recuperar Visual").minSize = new Vector2(645, 400);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("MARIA V19 | RECUPERAR MALHA INVISIVEL", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Quando o Animator esta ativo, a malha pode perder o transform de importacao " +
                "(-89,98 graus / escala 100) e ficar invisivel. Este teste preserva os 11 clipes " +
                "V18 e restaura SOMENTE o transform visual do SkinnedMeshRenderer. " +
                "Nao modifica MariaAI, Rig, Bones, Scooby ou cameras.", MessageType.Info);
            usePrefabTransform = EditorGUILayout.Toggle(
                "Priorizar referencia do prefab de origem", usePrefabTransform);
            EditorGUILayout.Space();
            if (GUILayout.Button("1 - DIAGNOSTICAR ANTES DE ALTERAR", GUILayout.Height(32)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - BACKUP + RECUPERAR TRANSFORM DA MALHA", GUILayout.Height(38)))
                EditorApplication.delayCall += Repair;
            if (GUILayout.Button("3 - REVERTER SOMENTE A CORRECAO V19", GUILayout.Height(29)))
                EditorApplication.delayCall += UndoRepair;
            EditorGUILayout.Space(7);
            EditorGUILayout.LabelField("Relatorio tecnico", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.MinHeight(170), GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox(
                "Se o diagnostico nao identificar uma conversao de escala/eixo confiavel, " +
                "o reparo SERA BLOQUEADO. Nao altere o FBX nem a escala do root manualmente.", MessageType.Warning);
        }

        private static bool TryFind(out GameObject visual, out SkinnedMeshRenderer renderer, out string error)
        {
            visual = null;
            renderer = null;
            error = null;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                error = "Saia do Play Mode antes de analisar/aplicar a correcao.";
                return false;
            }
            GameObject selected = Selection.activeGameObject;
            if (!selected) { error = "Selecione Maria_Visual_V17 ou um de seus filhos."; return false; }
            Transform current = selected.transform;
            while (current != null && current.name != VisualName) current = current.parent;
            if (current == null) { error = "O selecionado nao pertence a Maria_Visual_V17."; return false; }
            visual = current.gameObject;
            if (!visual.scene.IsValid() || !visual.scene.isLoaded || string.IsNullOrEmpty(visual.scene.path))
            {
                error = "Abra e salve a cena da Maria antes de executar.";
                return false;
            }
            SkinnedMeshRenderer[] all = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (all.Length != 1)
            {
                error = "O pacote espera exatamente uma malha skinada (encontrado: " + all.Length +
                    "). Para multiplas malhas, revise manualmente antes.";
                return false;
            }
            renderer = all[0];
            if (!renderer.sharedMesh || !renderer.rootBone || renderer.bones.Length == 0)
            {
                error = "SkinnedMeshRenderer sem malha/Root Bone ou Bones. Corrigir rig primeiro.";
                return false;
            }
            return true;
        }

        private static RestTransform Capture(Transform source, string description)
        {
            return new RestTransform
            {
                position = source.localPosition,
                rotation = source.localRotation,
                scale = source.localScale,
                source = description
            };
        }

        private RestTransform ChooseRest(SkinnedMeshRenderer renderer)
        {
            RestTransform edit = Capture(renderer.transform, "Transform do objeto na cena EM EDIT MODE");
            GameObject original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(renderer.gameObject);
            if (original != null && usePrefabTransform)
            {
                RestTransform prefab = Capture(original.transform, "Transform do prefab importado: " + original.name);
                // Evita substituir um valor conhecido e nao-neutro por um prefab sem conversao.
                if (HasImportConversion(prefab)) return prefab;
            }
            return edit;
        }

        private static bool HasImportConversion(RestTransform r)
        {
            // O modelo original nas capturas tinha ~100x e aproximadamente 90 graus.
            float biggest = Mathf.Max(Mathf.Abs(r.scale.x), Mathf.Abs(r.scale.y), Mathf.Abs(r.scale.z));
            float smallest = Mathf.Min(Mathf.Abs(r.scale.x), Mathf.Abs(r.scale.y), Mathf.Abs(r.scale.z));
            if (smallest < 0.000001f || biggest > 10000f) return false;
            return Mathf.Abs(biggest - 1f) > 0.05f ||
                   Quaternion.Angle(r.rotation, Quaternion.identity) > 5f;
        }

        private static IEnumerable<AnimatorState> States(AnimatorStateMachine machine)
        {
            foreach (ChildAnimatorState st in machine.states) yield return st.state;
            foreach (ChildAnimatorStateMachine child in machine.stateMachines)
                foreach (AnimatorState st in States(child.stateMachine)) yield return st;
        }

        private static string DiagnoseBindings(GameObject visual, SkinnedMeshRenderer renderer)
        {
            Animator animator = visual.GetComponent<Animator>();
            if (!animator || animator.runtimeAnimatorController == null)
                return "Animator nao encontrado no objeto visual.";
            var builder = new StringBuilder();
            builder.AppendLine("Animator: " + animator.runtimeAnimatorController.name);
            var controller = animator.runtimeAnimatorController as AnimatorController;
            if (controller != null)
            {
                var clips = controller.layers.SelectMany(l => States(l.stateMachine))
                    .Select(s => s.motion).OfType<AnimationClip>().Distinct().ToArray();
                string path = AnimationUtility.CalculateTransformPath(renderer.transform, visual.transform);
                int total = 0;
                foreach (var clip in clips)
                {
                    var bindings = AnimationUtility.GetCurveBindings(clip);
                    int onMesh = bindings.Count(b => b.path == path && b.type == typeof(Transform));
                    int onRoot = bindings.Count(b => b.path == "" && b.type == typeof(Transform));
                    total += onMesh;
                    builder.AppendLine("  " + clip.name + "  | curves no mesh=" + onMesh +
                        " | curves no root=" + onRoot);
                }
                builder.AppendLine("Total de curvas de Transform da malha: " + total);
                if (total == 0)
                    builder.AppendLine("AVISO: Nenhuma curva de mesh identificada; talvez o problema envolva o bone Root ou bindposes. Este hotfix pode nao ser suficiente.");
            }
            else builder.AppendLine("Animator Controller customizado: nao e possivel listar estados automaticamente.");
            return builder.ToString();
        }

        private void Diagnose()
        {
            GameObject visual;
            SkinnedMeshRenderer renderer;
            string error;
            if (!TryFind(out visual, out renderer, out error)) { report = error; Repaint(); return; }
            RestTransform edit = Capture(renderer.transform, "cena");
            RestTransform rest = ChooseRest(renderer);
            var builder = new StringBuilder();
            builder.AppendLine("DIAGNOSTICO V19 - SEM ALTERAR CENA");
            builder.AppendLine("Cena: " + visual.scene.path);
            builder.AppendLine("Visual: " + visual.name + "  pos/rot/scale: " + visual.transform.localPosition +
                " | " + visual.transform.localEulerAngles + " | " + visual.transform.localScale);
            builder.AppendLine("Mesh: " + renderer.name);
            builder.AppendLine("Rest em Edit Mode: rot=" + edit.rotation.eulerAngles + " scale=" + edit.scale);
            builder.AppendLine("Referencia selecionada: " + rest.source);
            builder.AppendLine("Rest para reparar: pos=" + rest.position + " rot=" + rest.rotation.eulerAngles +
                " scale=" + rest.scale);
            builder.AppendLine("Bounds locais (antes): " + renderer.localBounds);
            builder.AppendLine("Renderer enabled=" + renderer.enabled + " GameObject active=" +
                renderer.gameObject.activeInHierarchy + " Bones=" + renderer.bones.Length);
            builder.AppendLine("updateWhenOffscreen=" + renderer.updateWhenOffscreen);
            builder.AppendLine(DiagnoseBindings(visual, renderer));
            if (!HasImportConversion(rest))
                builder.AppendLine("BLOQUEADO: nao identifiquei conversao de importacao nao-neutra.");
            else builder.AppendLine("Elegivel para teste, com backup obrigatorio.");
            report = builder.ToString();
            Debug.Log("[Maria V19] " + report);
            Repaint();
        }

        private static void MakeFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(parent)) MakeFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private void Repair()
        {
            GameObject visual;
            SkinnedMeshRenderer renderer;
            string error;
            if (!TryFind(out visual, out renderer, out error)) { report = error; Repaint(); return; }
            MariaMeshBindPoseGuardV19 already = renderer.GetComponent<MariaMeshBindPoseGuardV19>();
            if (already)
            {
                report = "V19 ja instalada no objeto " + renderer.name + ". Nao aplicar duplicata.";
                Repaint(); return;
            }
            RestTransform rest = ChooseRest(renderer);
            if (!HasImportConversion(rest))
            {
                report = "V19 NAO APLICADA: referencia insuficiente. Veja os valores do diagnostico. " +
                    "Nao forcarei scale=100/x=-90 sem comprovar no seu prefab.";
                Repaint(); return;
            }
            if (!EditorUtility.DisplayDialog("Maria V19 - reparo visual reversivel",
                "Farei backup da cena. A V19 restaurara APENAS a transformacao local de importacao " +
                "do SkinnedMeshRenderer apos o Animator.\n\nReferencia: " + rest.source +
                "\nRotacao: " + rest.rotation.eulerAngles + "\nEscala: " + rest.scale +
                "\n\nOs FBX, bones, clips V18, MariaAI e Scooby nao serao modificados.",
                "Backup e corrigir", "Cancelar")) return;
            int group = Undo.GetCurrentGroup();
            try
            {
                MakeFolder(BackupDir);
                if (!EditorSceneManager.SaveScene(visual.scene))
                    throw new Exception("Falha ao salvar cena antes do backup.");
                string backupPath = AssetDatabase.GenerateUniqueAssetPath(BackupDir + "/" +
                    Path.GetFileNameWithoutExtension(visual.scene.path) + "_ANTES_V19.unity");
                if (!AssetDatabase.CopyAsset(visual.scene.path, backupPath))
                    throw new Exception("Falha ao criar backup da cena. Reparo cancelado.");
                Undo.RecordObject(renderer, "Maria V19 - ativar atualizacao da malha");
                renderer.updateWhenOffscreen = true;
                EditorUtility.SetDirty(renderer);
                var guard = Undo.AddComponent<MariaMeshBindPoseGuardV19>(renderer.gameObject);
                Undo.RecordObject(guard, "Maria V19 - registrar rest do renderer");
                guard.Configure(rest.position, rest.rotation, rest.scale, renderer);
                EditorUtility.SetDirty(guard);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                PrefabUtility.RecordPrefabInstancePropertyModifications(guard);
                EditorSceneManager.MarkSceneDirty(visual.scene);
                EditorSceneManager.SaveScene(visual.scene);
                report = "V19 INSTALADA COM BACKUP.\n" +
                    "Cena de seguranca: " + backupPath + "\n" +
                    "Transform referencia: " + rest.source + "\n" +
                    "Rotacao local: " + rest.rotation.eulerAngles + "\n" +
                    "Escala local: " + rest.scale + "\n" +
                    "Script: " + renderer.gameObject.name + "/MariaMeshBindPoseGuardV19\n" +
                    "updateWhenOffscreen: true\n" +
                    "Testar no Play com Animator ATIVO. Nao modificar Root Lock nem scripts da IA.";
                Debug.Log("[Maria V19] " + report);
                Selection.activeGameObject = renderer.gameObject;
                Repaint();
            }
            catch (Exception ex)
            {
                Undo.RevertAllDownToGroup(group);
                report = "ERRO: " + ex.Message + "\nNenhum FBX modificado.";
                Debug.LogError("[Maria V19] " + ex);
                Repaint();
            }
        }

        private void UndoRepair()
        {
            GameObject visual;
            SkinnedMeshRenderer renderer;
            string error;
            if (!TryFind(out visual, out renderer, out error)) { report = error; Repaint(); return; }
            var guard = renderer.GetComponent<MariaMeshBindPoseGuardV19>();
            if (!guard) { report = "Nenhum guard V19 presente. Nada a reverter."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Reverter somente V19",
                "Remover apenas MariaMeshBindPoseGuardV19 da malha? " +
                "Clipes, Controller, Root Lock V18, FBX e IA serao mantidos.",
                "Remover V19", "Cancelar")) return;
            Undo.DestroyObjectImmediate(guard);
            // Nao restaurar updateWhenOffscreen automaticamente, pois pode ter sido configurado antes.
            EditorSceneManager.MarkSceneDirty(visual.scene);
            EditorSceneManager.SaveScene(visual.scene);
            report = "Guard V19 removido. Modelos, clipes e controlador preservados.";
            Repaint();
        }
    }
}
#endif
