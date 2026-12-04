#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using SausageRun3D.AudioV23;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun3D.EditorTools
{
    public sealed class SRAudioV236Installer : EditorWindow
    {
        private const string Base = "Assets/_SausageRun3D/AudioV23";
        private const string OriginalAmbientPath = Base + "/Audio/Music/Musica_Ambiente.ogg";
        private const string DefaultDragPath = Base + "/Audio/Furniture/Moveis_Arrasto_Madeira_01.wav";
        private float beginSuspense = 13f;
        private float endSuspense = 16f;
        private AudioClip oldAmbientClip;
        private AudioClip dragClip;
        private GameObject selectedFurniture;
        private readonly List<GameObject> candidates = new List<GameObject>();
        private readonly HashSet<GameObject> chosen = new HashSet<GameObject>();
        private string report = "Clique em DIAGNOSTICAR. Nao altere a cena antes de salvar.";
        private Vector2 scroll;

        [MenuItem("Tools/Sausage Run 3D/Audio/23.6 - Musica anterior + raio + arrasto de moveis")]
        private static void Open()
        {
            var window = GetWindow<SRAudioV236Installer>(false, "Audio | Sausage Run V23.6");
            window.minSize = new Vector2(590, 650);
            window.Show();
        }

        private void OnEnable()
        {
            oldAmbientClip = AssetDatabase.LoadAssetAtPath<AudioClip>(OriginalAmbientPath);
            if (!oldAmbientClip)
            {
                oldAmbientClip = AssetDatabase.LoadAssetAtPath<AudioClip>(Base + "/Audio/Music/Musica_Ambiente.wav");
                if (!oldAmbientClip) oldAmbientClip = AssetDatabase.LoadAssetAtPath<AudioClip>(Base + "/Audio/Music/Musica_Ambiente.mp3");
            }
            dragClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DefaultDragPath);
            selectedFurniture = Selection.activeGameObject;
        }
        private void OnSelectionChange() { Repaint(); }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | AUDIO V23.6", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Restaura a trilha ambiente do V23, aumenta o inicio do suspense para 13 m (encerra a 16 m), e toca som 3D apenas em moveis escolhidos quando realmente deslizam no piso. Nao mexe em MariaAI, Scooby, colisoes, modelos ou animacoes.", MessageType.Info);
            beginSuspense = EditorGUILayout.Slider("Inicio do suspense (m)", beginSuspense, 8f, 20f);
            endSuspense = EditorGUILayout.Slider("Saida do suspense (m)", Mathf.Max(beginSuspense + 1f, endSuspense), beginSuspense + 1f, 25f);
            EditorGUILayout.Space(4);
            oldAmbientClip = (AudioClip)EditorGUILayout.ObjectField("Musica ambiente ANTERIOR", oldAmbientClip, typeof(AudioClip), false);
            dragClip = (AudioClip)EditorGUILayout.ObjectField("Atrito ao arrastar movel", dragClip, typeof(AudioClip), false);
            EditorGUILayout.HelpBox("A trilha original esperada e Musica_Ambiente.ogg da V23. Se a musica anterior for outra, escolha o AudioClip correto aqui ANTES de instalar. A V23.5 mudou os gatilhos, nao o arquivo ambiente.", MessageType.None);
            EditorGUILayout.Space(5);
            if (GUILayout.Button("1 - DIAGNOSTICAR SEM ALTERAR A CENA", GUILayout.Height(33)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - BACKUP + RESTAURAR AMBIENTE / AUMENTAR RAIO", GUILayout.Height(36)))
                EditorApplication.delayCall += InstallMusic;
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("MOVEIS QUE PODEM PRODUZIR SOM DE ARRASTO", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Selecione SOMENTE moveis arrastaveis. A lista automatica usa Rigidbody; movel por script sem Rigidbody pode ser escolhido diretamente na Hierarchy.", MessageType.None);
            if (GUILayout.Button("LOCALIZAR MOVEIS COM RIGIDBODY", GUILayout.Height(27))) ScanCandidates();
            int shown = 0;
            foreach (GameObject go in candidates)
            {
                if (!go) continue;
                shown++;
                bool yes = chosen.Contains(go);
                bool now = EditorGUILayout.ToggleLeft(go.name + "   [" + HierarchyPath(go.transform) + "]", yes);
                if (now != yes) { if (now) chosen.Add(go); else chosen.Remove(go); }
                if (shown >= 35) { EditorGUILayout.LabelField("Mais objetos: escolha manualmente na Hierarchy."); break; }
            }
            EditorGUILayout.Space(3);
            selectedFurniture = (GameObject)EditorGUILayout.ObjectField("Movel escolhido manualmente", selectedFurniture, typeof(GameObject), true);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("3A - ADICIONAR AOS MOVEIS MARCADOS", GUILayout.Height(32)))
                EditorApplication.delayCall += InstallSelectedCandidates;
            if (GUILayout.Button("3B - ADICIONAR AO MOVEL MANUAL", GUILayout.Height(32)))
                EditorApplication.delayCall += InstallManual;
            EditorGUILayout.EndHorizontal();
            if (GUILayout.Button("4 - VALIDAR EFEITOS E REFERENCES", GUILayout.Height(31)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("5 - REVERTER SOMENTE V23.6", GUILayout.Height(30)))
                EditorApplication.delayCall += Revert;
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static GameObject FindByName(Scene scene, string target)
        {
            if (!scene.IsValid() || !scene.isLoaded) return null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name.Equals(target, StringComparison.OrdinalIgnoreCase)) return root;
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name.Equals(target, StringComparison.OrdinalIgnoreCase)) return t.gameObject;
            }
            return null;
        }
        private static SRMusicDirectorV23 Director(Scene scene)
        {
            GameObject go = FindByName(scene, "SR_AudioDirector_V23");
            return go ? go.GetComponent<SRMusicDirectorV23>() : null;
        }
        private static string HierarchyPath(Transform t)
        {
            string p = t.name;
            while (t.parent) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
        private static bool Excluded(GameObject obj, GameObject maria, GameObject scooby)
        {
            return !obj || (maria && obj.transform.IsChildOf(maria.transform)) ||
                (scooby && obj.transform.IsChildOf(scooby.transform)) ||
                obj.name.IndexOf("Camera", StringComparison.OrdinalIgnoreCase) >= 0;
        }
        private void ScanCandidates()
        {
            candidates.Clear();
            chosen.Clear();
            Scene scene = SceneManager.GetActiveScene();
            GameObject maria = FindByName(scene, "Maria"), scooby = FindByName(scene, "Scooby");
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Rigidbody rb in root.GetComponentsInChildren<Rigidbody>(true))
                {
                    if (!rb || Excluded(rb.gameObject, maria, scooby)) continue;
                    if (!rb.GetComponentInChildren<Collider>(true)) continue;
                    if (!candidates.Contains(rb.gameObject)) candidates.Add(rb.gameObject);
                }
            candidates.Sort((a, b) => string.Compare(a.name, b.name, StringComparison.OrdinalIgnoreCase));
            report = "Encontrados " + candidates.Count + " moveis/objetos com Rigidbody e Collider (nao selecionados automaticamente). Marque somente os realmente arrastaveis, ou escolha um objeto manualmente.\n" + report;
            Repaint();
        }

        private void Diagnose()
        {
            Scene scene = SceneManager.GetActiveScene();
            SRMusicDirectorV23 director = Director(scene);
            GameObject maria = FindByName(scene, "Maria"), scooby = FindByName(scene, "Scooby");
            AudioClip original = AssetDatabase.LoadAssetAtPath<AudioClip>(OriginalAmbientPath);
            int attached = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                attached += root.GetComponentsInChildren<SRFurnitureDragAudioV236>(true).Length;
            report = "AUDIO V23.6 | DIAGNOSTICO SEM ALTERAR\n" +
                "Cena: " + scene.name + "\n" +
                "Diretor V23: " + (director ? "ENCONTRADO" : "NAO ENCONTRADO") + "\n" +
                "Maria: " + (maria ? "OK" : "AUSENTE") + " / Scooby: " + (scooby ? "OK" : "AUSENTE") + "\n" +
                "Musica anterior V23: " + (original ? original.name : "NAO ENCONTRADA - escolha manualmente") + "\n" +
                "Musica atualmente atribuida: " + (director && director.ambientMusic ? director.ambientMusic.name : "NENHUMA") + "\n" +
                "Musica escolhida para restauracao: " + (oldAmbientClip ? oldAmbientClip.name : "NENHUMA") + "\n" +
                "Raio de suspense atual: " + (director ? director.proximityEnterDistance.ToString("F1") : "-") +
                " m / saida: " + (director ? director.proximityExitDistance.ToString("F1") : "-") + " m\n" +
                "Suspense de proximidade: " + (director && director.enableProximitySuspense ? "ATIVO" : "INATIVO") + "\n" +
                "Arquivo de atrito escolhido: " + (dragClip ? dragClip.name : "FALTA") + "\n" +
                "Moveis ja equipados V23.6: " + attached + "\n" +
                "Sons dos personagens V23.4 e musica Chase/Inspecao: nao alterados por esta ferramenta.";
            Repaint();
        }
        private static string Backup(Scene scene)
        {
            if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
                throw new InvalidOperationException("Salve a cena como arquivo .unity antes de instalar.");
            string directory = Base + "/SceneBackups";
            Directory.CreateDirectory(directory);
            string target = directory + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                "_ANTES_AUDIO_V236_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            if (!EditorSceneManager.SaveScene(scene, target, true))
                throw new InvalidOperationException("Falhou backup da cena. Nenhuma alteracao aplicada.");
            AssetDatabase.Refresh();
            return target;
        }
        private static bool CanEdit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Audio V23.6", "Pare o Play Mode antes de alterar a cena.", "OK");
                return false;
            }
            return true;
        }
        private void InstallMusic()
        {
            if (!CanEdit()) return;
            Scene scene = SceneManager.GetActiveScene();
            SRMusicDirectorV23 director = Director(scene);
            if (!director || !FindByName(scene, "Maria") || !FindByName(scene, "Scooby"))
            { report = "BLOQUEADO: cena precisa conter Maria, Scooby e SR_AudioDirector_V23."; Repaint(); return; }
            if (!oldAmbientClip)
            { report = "BLOQUEADO: selecione a musica ambiente anterior (campo AudioClip), para nao substituir por arquivo errado."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Audio V23.6", "Criar backup, restaurar a musica ambiente selecionada e aumentar o raio do suspense para " + beginSuspense.ToString("F1") + " m?", "Backup + aplicar", "Cancelar")) return;
            try
            {
                string backup = Backup(scene);
                SRV236RestoreState restore = director.GetComponent<SRV236RestoreState>();
                if (!restore) restore = Undo.AddComponent<SRV236RestoreState>(director.gameObject);
                if (!restore.captured)
                {
                    Undo.RecordObject(restore, "Guardar estado V23.5 para reversao");
                    restore.previousAmbient = director.ambientMusic;
                    restore.previousEnter = director.proximityEnterDistance;
                    restore.previousExit = director.proximityExitDistance;
                    restore.previousMode = director.mode;
                    restore.captured = true;
                    EditorUtility.SetDirty(restore);
                }
                Undo.RecordObject(director, "Restaurar ambiente e raio V23.6");
                director.ambientMusic = oldAmbientClip;
                director.enableProximitySuspense = true;
                director.proximityEnterDistance = beginSuspense;
                director.proximityExitDistance = Mathf.Max(beginSuspense + 1f, endSuspense);
                director.mode = SRMusicDirectorV23.MusicMode.Automatico;
                EditorUtility.SetDirty(director);
                EditorSceneManager.MarkSceneDirty(scene);
                report = "APLICADO: musica ambiente = " + oldAmbientClip.name +
                    "; suspense entra a " + director.proximityEnterDistance.ToString("F1") +
                    " m; sai a " + director.proximityExitDistance.ToString("F1") + " m.\nBackup: " + backup +
                    "\nMantidos Chase, Inspection, Pulso, vinheta e os efeitos V23.4. Ctrl+S para salvar e Play para testar.";
            }
            catch (Exception e) { report = "FALHA (verifique cena): " + e.Message; Debug.LogException(e); }
            Repaint();
        }
        private static bool CanAddFurniture(GameObject go, Scene scene, GameObject maria, GameObject scooby)
        {
            return go && go.scene.handle == scene.handle && !Excluded(go, maria, scooby) &&
                go.GetComponentInChildren<Collider>(true) &&
                !go.CompareTag("MainCamera");
        }
        private void AddTo(List<GameObject> objects)
        {
            if (!CanEdit()) return;
            Scene scene = SceneManager.GetActiveScene();
            GameObject maria = FindByName(scene, "Maria"), scooby = FindByName(scene, "Scooby");
            if (!scooby || !dragClip) { report = "BLOQUEADO: Scooby precisa existir e um AudioClip de atrito precisa estar selecionado."; Repaint(); return; }
            List<GameObject> valid = new List<GameObject>();
            foreach (GameObject go in objects)
                if (CanAddFurniture(go, scene, maria, scooby) && !valid.Contains(go)) valid.Add(go);
            if (valid.Count == 0) { report = "Nenhum movel valido selecionado. Selecione o OBJETO MOVEL que possui Collider, nao apenas uma malha do piso/cenario."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Audio V23.6", "Criar backup e adicionar atrito de movel a " + valid.Count + " objeto(s)? Fisica e controles nao serao alterados.", "Backup e instalar", "Cancelar")) return;
            try
            {
                string backup = Backup(scene);
                int added = 0, updated = 0;
                foreach (GameObject go in valid)
                {
                    SRFurnitureDragAudioV236 f = go.GetComponent<SRFurnitureDragAudioV236>();
                    if (!f) { f = Undo.AddComponent<SRFurnitureDragAudioV236>(go); added++; }
                    else updated++;
                    Undo.RecordObject(f, "V23.6 som ao arrastar movel");
                    f.scooby = scooby.transform;
                    f.scrapeClip = dragClip;
                    f.requireExplicitDrag = false; // objeto movendo no chao + Scooby perto; opcao de hook disponivel
                    EditorUtility.SetDirty(f);
                }
                EditorSceneManager.MarkSceneDirty(scene);
                report = "SOM DE ARRASTO INSTALADO em " + added + " objeto(s), atualizado em " + updated +
                    ".\nArquivo: " + dragClip.name + " / audio 3D, inicia somente com deslizamento no piso e Scooby proximo.\nBackup: " + backup +
                    "\nPara detectar apenas o grab verdadeiro, habilite requireExplicitDrag e chame BeginDrag/EndDrag do seu script de arrasto.";
            }
            catch (Exception e) { report = "FALHA: " + e.Message; Debug.LogException(e); }
            Repaint();
        }
        private void InstallSelectedCandidates()
        {
            var items = new List<GameObject>();
            foreach (GameObject go in candidates)
                if (go && chosen.Contains(go)) items.Add(go);
            AddTo(items);
        }
        private void InstallManual()
        {
            GameObject go = selectedFurniture ? selectedFurniture : Selection.activeGameObject;
            AddTo(new List<GameObject> { go });
        }
        private void Revert()
        {
            if (!CanEdit()) return;
            Scene scene = SceneManager.GetActiveScene();
            SRMusicDirectorV23 director = Director(scene);
            if (!director) { report = "Diretor musical nao encontrado."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Reverter V23.6", "Restaurar musica/raio salvos antes da V23.6 e remover so os componentes SRFurnitureDragAudioV236? Os arquivos WAV ficam intactos.", "Criar backup + reverter", "Cancelar")) return;
            try
            {
                string backup = Backup(scene);
                SRV236RestoreState state = director.GetComponent<SRV236RestoreState>();
                if (state && state.captured)
                {
                    Undo.RecordObject(director, "Reverter ambiente e raio V23.6");
                    director.ambientMusic = state.previousAmbient;
                    director.proximityEnterDistance = state.previousEnter;
                    director.proximityExitDistance = state.previousExit;
                    director.mode = state.previousMode;
                    EditorUtility.SetDirty(director);
                    Undo.DestroyObjectImmediate(state);
                }
                int n = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                    foreach (SRFurnitureDragAudioV236 f in root.GetComponentsInChildren<SRFurnitureDragAudioV236>(true))
                        if (f) { Undo.DestroyObjectImmediate(f); n++; }
                EditorSceneManager.MarkSceneDirty(scene);
                report = "REVERSAO V23.6. Removidos componentes de moveis: " + n + ". Backup: " + backup +
                    "\nV23.4 / V23.5 mantidos. Os audios WAV e a cena de origem nao foram excluidos.";
            }
            catch (Exception e) { report = "FALHA: " + e.Message; Debug.LogException(e); }
            Repaint();
        }
    }
}
#endif
