#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.Scooby;

namespace SausageRun3D.EditorTools
{
    /// <summary>
    /// Reverts EXACT effects from the previous 43 FPS overlay installer.
    /// Does not change Scooby's FBX, mesh, materials, Animator, colliders or movement scripts.
    /// </summary>
    public sealed class ScoobyReverterVisualFalso44 : EditorWindow
    {
        private const string BackupDir = "Assets/_SausageRun3D/Backups";
        private const string OverlayName = "Scooby_FPS_Visual";
        private const string HiddenLayer = "ScoobyFP_CorpoOculto";
        private GameObject player;
        private Transform visual;
        private Camera cameraEyes;
        private bool bindRealHead = true;
        private bool restoreEyeScript = true;
        private string result = "";

        [MenuItem("Tools/Sausage Run 3D/Scooby/44 - Remover visual artificial e usar modelo real")]
        private static void Open()
        {
            var w = GetWindow<ScoobyReverterVisualFalso44>("Scooby | Reverter FPS falso");
            w.minSize = new Vector2(570, 425);
            w.Detect();
            w.Show();
        }

        private void OnEnable() => Detect();

        private void Detect()
        {
            var all = Resources.FindObjectsOfTypeAll<GameObject>()
                .Where(go => go != null && go.scene.IsValid() && go.scene.isLoaded && !EditorUtility.IsPersistent(go)).ToArray();
            player = all.FirstOrDefault(go => go.name == "Scooby" && go.transform.parent == null) ??
                     all.FirstOrDefault(go => go.name == "Scooby");
            visual = player == null ? null : FindChild(player.transform, "Scooby_Visual3D");
            Transform cam = player == null ? null : FindChild(player.transform, "Scooby_Visao_Olhos");
            cameraEyes = cam != null ? cam.GetComponent<Camera>() : null;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("ETAPA 44 | Remover focinho/patas artificiais", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Remove apenas Scooby_FPS_Visual e seu script, restaura as camadas do Scooby_Mesh e a mascara da camera. A malha REAL sera usada novamente. NAO altera WASD, Animator, FBX, texturas ou colisores.", MessageType.Info);
            player = (GameObject)EditorGUILayout.ObjectField("Jogador Scooby", player, typeof(GameObject), true);
            visual = (Transform)EditorGUILayout.ObjectField("Scooby_Visual3D", visual, typeof(Transform), true);
            cameraEyes = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", cameraEyes, typeof(Camera), true);
            restoreEyeScript = EditorGUILayout.ToggleLeft("Restaurar script anterior da camera (sem travar rotacao)", restoreEyeScript);
            bindRealHead = EditorGUILayout.ToggleLeft("Acoplar olhar ao osso HEAD do modelo REAL (se existir)", bindRealHead);
            EditorGUILayout.Space();
            if (GUILayout.Button("Detectar objetos", GUILayout.Height(26))) Detect();
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button("44 - REMOVER VISUAL ARTIFICIAL (criar backup)", GUILayout.Height(46))) Revert();
            }
            EditorGUILayout.Space();
            EditorGUILayout.HelpBox("Nao recrie a Etapa 43 depois desta reversao. Caso o esqueleto nao tenha um osso head valido, o programa NAO fabricara partes: o rig precisara ser corrigido no Blender.", MessageType.None);
            if (!string.IsNullOrEmpty(result)) EditorGUILayout.HelpBox(result, MessageType.Info);
        }

        private bool ValidateScene()
        {
            if (player == null || visual == null || cameraEyes == null)
            {
                EditorUtility.DisplayDialog("Scooby 44", "Selecione Scooby, Scooby_Visual3D e Scooby_Visao_Olhos.", "OK");
                return false;
            }
            if (!visual.IsChildOf(player.transform) || !cameraEyes.transform.IsChildOf(player.transform))
            {
                EditorUtility.DisplayDialog("Scooby 44", "O modelo visual e a camera devem ser filhos do mesmo Scooby.", "OK");
                return false;
            }
            Scene scene = player.scene;
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
            {
                EditorUtility.DisplayDialog("Scooby 44", "Salve sua cena antes de executar a etapa 44.", "OK");
                return false;
            }
            return true;
        }

        private void Revert()
        {
            if (!ValidateScene()) return;
            var scene = player.scene;
            if (!BackupScene(scene))
            {
                EditorUtility.DisplayDialog("Scooby 44", "Falha ao criar backup; nenhuma alteracao foi aplicada.", "OK");
                return;
            }

            var notes = new List<string>();
            try
            {
                // 43 attached this MonoBehaviour to the camera. Resolve by type NAME, so 44
                // can still compile even if the old script is later deleted from disk.
                MonoBehaviour oldNatural = cameraEyes.GetComponents<MonoBehaviour>()
                    .FirstOrDefault(x => x != null && x.GetType().Name == "ScoobyFirstPersonNatural");

                bool hadRecordedBackup = false;
                int savedMask = cameraEyes.cullingMask;
                Behaviour originalEyeScript = null;
                bool originalEyeScriptEnabled = false;

                if (oldNatural != null)
                {
                    var so = new SerializedObject(oldNatural);
                    var wasBackedUp = so.FindProperty("backupCaptured");
                    hadRecordedBackup = wasBackedUp != null && wasBackedUp.boolValue;
                    var objs = so.FindProperty("originalLayerObjects");
                    var layers = so.FindProperty("originalLayers");
                    int restored = 0;
                    if (hadRecordedBackup && objs != null && layers != null)
                    {
                        int count = Mathf.Min(objs.arraySize, layers.arraySize);
                        for (int i = 0; i < count; i++)
                        {
                            GameObject obj = objs.GetArrayElementAtIndex(i).objectReferenceValue as GameObject;
                            if (obj == null || !obj.transform.IsChildOf(visual)) continue;
                            int oldLayer = layers.GetArrayElementAtIndex(i).intValue;
                            if (oldLayer < 0 || oldLayer > 31) continue;
                            Undo.RecordObject(obj, "Scooby 44 restaurar layer original");
                            obj.layer = oldLayer;
                            restored++;
                        }
                        notes.Add("Camadas originais restauradas: " + restored);
                    }
                    var mask = so.FindProperty("originalCullingMask");
                    if (hadRecordedBackup && mask != null) savedMask = mask.intValue;
                    var eyeComponent = so.FindProperty("eyeViewSettingsComponent");
                    if (eyeComponent != null) originalEyeScript = eyeComponent.objectReferenceValue as Behaviour;
                    var enabled = so.FindProperty("eyeViewSettingsEnabled");
                    if (enabled != null) originalEyeScriptEnabled = enabled.boolValue;
                }

                // Fallback if backup references were lost or old script is missing.
                int oldHiddenLayer = LayerMask.NameToLayer(HiddenLayer);
                int fallbackCount = 0;
                if (oldHiddenLayer >= 0)
                {
                    foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.gameObject.layer != oldHiddenLayer) continue;
                        Undo.RecordObject(t.gameObject, "Scooby 44 liberar layer artificial");
                        t.gameObject.layer = 0; // Default; original layers unavailable.
                        fallbackCount++;
                    }
                }
                if (fallbackCount > 0) notes.Add("Layers artificiais remanescentes -> Default: " + fallbackCount);

                Undo.RecordObject(cameraEyes, "Scooby 44 restaurar Culling Mask");
                cameraEyes.cullingMask = savedMask;
                // Always show real Scooby mesh layers in THIS camera.
                foreach (var skinned in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    cameraEyes.cullingMask |= 1 << skinned.gameObject.layer;
                cameraEyes.enabled = true;
                notes.Add("Camera liberada para renderizar Scooby_Mesh real");

                // 43 disabled this script, but re-enabling keepApplied=true would reset
                // camera pitch every frame and conflict with ScoobyOlharVertical41.
                if (restoreEyeScript)
                {
                    Behaviour settings = originalEyeScript ?? cameraEyes.GetComponents<MonoBehaviour>()
                        .FirstOrDefault(x => x != null && x.GetType().Name == "ScoobyEyeViewSettings");
                    if (settings != null)
                    {
                        var settingsSo = new SerializedObject(settings);
                        SerializedProperty keep = settingsSo.FindProperty("keepApplied");
                        if (keep != null)
                        {
                            keep.boolValue = false;
                            settingsSo.ApplyModifiedProperties();
                        }
                        Undo.RecordObject(settings, "Scooby 44 restaurar script anterior");
                        settings.enabled = oldNatural != null ? originalEyeScriptEnabled : settings.enabled;
                        notes.Add("Camera liberada para olhar vertical (keepApplied=false)");
                    }
                }

                // Delete ONLY overlays by exact name that were created inside THIS player's camera.
                int overlaysRemoved = 0;
                foreach (Transform t in cameraEyes.GetComponentsInChildren<Transform>(true).ToArray())
                {
                    if (t == null || t == cameraEyes.transform || t.name != OverlayName) continue;
                    Undo.DestroyObjectImmediate(t.gameObject);
                    overlaysRemoved++;
                }
                // Also handle a mistakenly moved overlay under the player, excluding all real mesh objects.
                foreach (Transform t in player.GetComponentsInChildren<Transform>(true).ToArray())
                {
                    if (t == null || t.name != OverlayName || t.IsChildOf(visual)) continue;
                    Undo.DestroyObjectImmediate(t.gameObject);
                    overlaysRemoved++;
                }
                notes.Add("Scooby_FPS_Visual removidos: " + overlaysRemoved);

                if (oldNatural != null)
                {
                    Undo.DestroyObjectImmediate(oldNatural);
                    notes.Add("Script ScoobyFirstPersonNatural removido da camera");
                }

                // Real head motion is optional. Only bind a bone used by the actual mesh.
                var currentFollow = cameraEyes.GetComponent<ScoobyRealHeadFollow>();
                if (bindRealHead)
                {
                    SkinnedMeshRenderer mesh;
                    Transform head;
                    if (FindRealHead(out mesh, out head))
                    {
                        if (currentFollow == null) currentFollow = Undo.AddComponent<ScoobyRealHeadFollow>(cameraEyes.gameObject);
                        Undo.RecordObject(currentFollow, "Scooby 44 conectar head real");
                        currentFollow.playerRoot = player.transform;
                        currentFollow.viewpoint = cameraEyes;
                        currentFollow.scoobyMesh = mesh;
                        currentFollow.headBone = head;
                        currentFollow.follow = true;
                        EditorUtility.SetDirty(currentFollow);
                        notes.Add("Olhar associado ao osso REAL: " + head.name);
                    }
                    else
                    {
                        if (currentFollow != null) Undo.DestroyObjectImmediate(currentFollow);
                        notes.Add("Nenhum osso HEAD comprovado na malha: cabeca nao foi alterada");
                    }
                }
                else if (currentFollow != null)
                {
                    Undo.DestroyObjectImmediate(currentFollow);
                    notes.Add("Acompanhamento da cabeca mantido desligado");
                }

                EditorUtility.SetDirty(cameraEyes);
                EditorSceneManager.MarkSceneDirty(scene);
                Selection.activeGameObject = player;
                result = string.Join("\n", notes) + "\nSALVE com Ctrl+S e teste a Game View.";
                Debug.Log("[Scooby 44] " + result);
                EditorUtility.DisplayDialog("Scooby 44 - Concluido", result, "OK");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorUtility.DisplayDialog("Scooby 44 - Erro", "Consulte Console. Um backup foi criado em " + BackupDir + ".\n" + e.Message, "OK");
            }
        }

        private bool FindRealHead(out SkinnedMeshRenderer skinned, out Transform boneHead)
        {
            skinned = null;
            boneHead = null;
            var meshes = visual.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .Where(x => x != null && x.sharedMesh != null && x.bones != null && x.bones.Length > 0)
                .OrderByDescending(x => x.sharedMesh.vertexCount).ToArray();

            foreach (var mesh in meshes)
            {
                Transform direct = mesh.bones.FirstOrDefault(b => b != null &&
                    (b.name.Equals("head", StringComparison.OrdinalIgnoreCase) ||
                    b.name.Equals("DEF-head", StringComparison.OrdinalIgnoreCase) ||
                    b.name.Equals("cabeca", StringComparison.OrdinalIgnoreCase) ||
                    b.name.Equals("cabeça", StringComparison.OrdinalIgnoreCase)));
                if (direct == null)
                    direct = mesh.bones.FirstOrDefault(b => b != null &&
                        (b.name.StartsWith("head.", StringComparison.OrdinalIgnoreCase) ||
                        b.name.StartsWith("DEF-head.", StringComparison.OrdinalIgnoreCase) ||
                        b.name.StartsWith("cabeca.", StringComparison.OrdinalIgnoreCase)));
                if (direct == null) continue;
                skinned = mesh;
                boneHead = direct;
                return true;
            }
            return false;
        }

        private static Transform FindChild(Transform root, string name)
        {
            return root == null ? null : root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == name);
        }

        private static bool BackupScene(Scene scene)
        {
            string dir = BackupDir;
            string[] folders = dir.Split('/');
            string path = folders[0];
            for (int i = 1; i < folders.Length; i++)
            {
                if (!AssetDatabase.IsValidFolder(path + "/" + folders[i]))
                    AssetDatabase.CreateFolder(path, folders[i]);
                path += "/" + folders[i];
            }
            string target = BackupDir + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                            "_AntesDeReverter43_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            return EditorSceneManager.SaveScene(scene, target, true);
        }
    }
}
#endif
