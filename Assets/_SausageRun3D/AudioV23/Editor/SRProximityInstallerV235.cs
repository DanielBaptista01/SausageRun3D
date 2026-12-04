#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.AudioV23;

namespace SausageRun3D.AudioV23.Editor
{
    // Self-contained incremental installer; it does not invoke the original V23 installer.
    public sealed class SRProximityInstallerV235 : EditorWindow
    {
        private const string Base = "Assets/_SausageRun3D/AudioV23";
        private string report = "Abra uma COPIA de corrigir_maria_teste_v21, pare o Play e clique Diagnosticar.";
        private Vector2 scroll;
        private float startMeters = 11f;
        private float leaveMeters = 14f;
        private float fullMeters = 2.5f;
        private float darkness = .25f;

        [MenuItem("Tools/Sausage Run 3D/Audio/23.5 - Suspense por proximidade + vinheta")]
        [MenuItem("Sausage Run/Audio/23.5 - Suspense por proximidade + vinheta")]
        public static void Open()
        {
            SRProximityInstallerV235 w = GetWindow<SRProximityInstallerV235>("Audio | Proximidade V23.5");
            w.minSize = new Vector2(610f, 530f);
            w.Show();
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | PROXIMIDADE E TENSÃO V23.5", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Maria perto de Scooby ativa suspense MESMO no Idle ou fora de Search. Em Chase, a musica de perseguicao tem prioridade. A vinheta sutil acompanha a DISTANCIA em ambos os casos. Nao modifica IA, Animators, personagens, cameras ou colisores.", MessageType.Info);
            startMeters = EditorGUILayout.Slider("Iniciar suspense (m)", startMeters, 3f, 30f);
            leaveMeters = EditorGUILayout.Slider("Encerrar suspense (m)", leaveMeters, startMeters + 1f, 38f);
            fullMeters = EditorGUILayout.Slider("Tensao maxima (m)", fullMeters, .5f, Mathf.Max(.6f, startMeters - .5f));
            darkness = EditorGUILayout.Slider("Escurecer bordas (leve)", darkness, .05f, .38f);
            EditorGUILayout.HelpBox("Use distancias medidas a partir dos objetos RAIZ Maria e Scooby, em metros da cena. Musicas 2D com crossfade; vinheta nao intercepta controles do jogador.", MessageType.None);

            EditorGUILayout.Space(6);
            if (GUILayout.Button("1 - DIAGNOSTICAR CENA + DIRETOR MUSICAL", GUILayout.Height(38)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - BACKUP + ATIVAR SUSPENSE DE PROXIMIDADE", GUILayout.Height(38)))
                EditorApplication.delayCall += Install;
            if (GUILayout.Button("3 - VALIDAR REFERENCIAS E EFEITOS", GUILayout.Height(35)))
                EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("4 - DESATIVAR SOMENTE V23.5 (REVERSAO)", GUILayout.Height(32)))
                EditorApplication.delayCall += Revert;
            EditorGUILayout.Space(5);
            EditorGUILayout.HelpBox("Pressione Play e aproxime Scooby da Maria: entre <= distancia inicial, afaste ate >= distancia final. Se Maria correr em perseguicao, trilha Chase assume; a vinheta permanece enquanto estiver perto.", MessageType.None);
            if (EditorApplication.isPlaying)
            {
                SRMusicDirectorV23 director = FindDirector(SceneManager.GetActiveScene());
                if (director)
                {
                    EditorGUILayout.LabelField("MODO ATUAL: " + director.CurrentMode);
                    EditorGUILayout.LabelField("DISTANCIA: " + director.CurrentDistance.ToString("F1") + " m");
                    EditorGUILayout.LabelField("AMEACA: " + (director.ProximityIntensity * 100f).ToString("F0") + "%");
                    EditorGUILayout.LabelField("PROXIMIDADE: " + (director.ProximityThreatActive ? "ATIVA" : "INATIVA"));
                    Repaint();
                }
            }
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static GameObject FindObject(Scene scene, string target)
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

        private static SRMusicDirectorV23 FindDirector(Scene scene)
        {
            GameObject go = FindObject(scene, "SR_AudioDirector_V23");
            return go ? go.GetComponent<SRMusicDirectorV23>() : null;
        }

        private static AudioClip Music(string filename)
        {
            string basePath = Base + "/Audio/Music/" + filename;
            foreach (string ext in new[] { ".ogg", ".wav", ".mp3" })
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(basePath + ext);
                if (clip) return clip;
            }
            return null;
        }

        private void Diagnose()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject m = FindObject(scene, "Maria"), s = FindObject(scene, "Scooby");
            SRMusicDirectorV23 music = FindDirector(scene);
            SRProximityVignetteV235 vignette = music ? music.GetComponent<SRProximityVignetteV235>() : null;
            report = "DIAGNOSTICO V23.5 (NAO ALTERA CENA)\nCena: " + scene.name +
                "\nMaria: " + (m ? "ENCONTRADA" : "FALTA") +
                "\nScooby: " + (s ? "ENCONTRADO" : "FALTA") +
                "\nDiretor SR_AudioDirector_V23: " + (music ? "ENCONTRADO" : "FALTA (instale V23 antes)") +
                "\nMusica inspecao: " + (music && music.inspectionMusic ? "ASSOCIADA" : "NAO ASSOCIADA") +
                "\nPulso suspense: " + (music && music.inspectionPulse ? "ASSOCIADO" : "NAO ASSOCIADO") +
                "\nMusica perseguicao: " + (music && music.chaseMusic ? "ASSOCIADA" : "NAO ASSOCIADA") +
                "\nVinheta V23.5: " + (vignette ? "PRESENTE" : "AINDA NAO INSTALADA") +
                "\nProximidade: " + (music && music.enableProximitySuspense ? "ATIVA" : "INATIVA") +
                "\nPronto: " + (m && s && music && (music.inspectionMusic || Music("Musica_Inspecao")) && (music.inspectionPulse || Music("Musica_Inspecao_Pulso")) ? "SIM" : "NAO") +
                "\nOBS: a trilha de persecucao permanece prioritaria durante a corrida/IA Chase. Verifique a distancia no PLAY.";
            Repaint();
        }

        private static string BackupScene(Scene scene)
        {
            if (string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Salve a cena como .unity antes de instalar.");
            const string directory = Base + "/SceneBackups";
            Directory.CreateDirectory(directory);
            string target = directory + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                "_ANTES_PROX_V235_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            if (!EditorSceneManager.SaveScene(scene, target, true))
                throw new InvalidOperationException("Falha ao criar backup da cena; nada foi alterado.");
            AssetDatabase.Refresh();
            return target;
        }

        private void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play antes da instalacao."; Repaint(); return; }
            Scene scene = SceneManager.GetActiveScene();
            GameObject maria = FindObject(scene, "Maria"), scooby = FindObject(scene, "Scooby");
            SRMusicDirectorV23 director = FindDirector(scene);
            if (!maria || !scooby || !director)
            {
                report = "BLOQUEADO: exige Maria, Scooby e SR_AudioDirector_V23 na MESMA cena. Instale o Audio V23 primeiro.";
                Repaint(); return;
            }
            AudioClip ins = director.inspectionMusic ? director.inspectionMusic : Music("Musica_Inspecao");
            AudioClip pul = director.inspectionPulse ? director.inspectionPulse : Music("Musica_Inspecao_Pulso");
            if (!ins || !pul)
            {
                report = "BLOQUEADO: trilhas Musica_Inspecao e Musica_Inspecao_Pulso ainda nao estao associadas/importadas. Execute diagnostico V23.";
                Repaint(); return;
            }
            if (!EditorUtility.DisplayDialog("Proximidade V23.5", "Criar copia da cena e ativar suspense por proximidade e vinheta sutil? V23.4 e os demais recursos permanecerao intactos.", "Backup e instalar", "Cancelar")) return;
            try
            {
                string backup = BackupScene(scene);
                Undo.RecordObject(director, "Proximidade suspense V23.5");
                director.maria = maria.transform;
                director.scooby = scooby.transform;
                director.mariaAudio = maria.GetComponent<SRCharacterAudioV23>();
                director.inspectionMusic = ins;
                director.inspectionPulse = pul;
                director.enableProximitySuspense = true;
                director.proximityEnterDistance = startMeters;
                director.proximityExitDistance = Mathf.Max(startMeters + 1f, leaveMeters);
                director.proximityFullIntensityDistance = Mathf.Min(fullMeters, startMeters - .5f);
                director.mode = SRMusicDirectorV23.MusicMode.Automatico;
                EditorUtility.SetDirty(director);

                SRProximityVignetteV235 fx = director.GetComponent<SRProximityVignetteV235>();
                if (!fx) fx = Undo.AddComponent<SRProximityVignetteV235>(director.gameObject);
                Undo.RecordObject(fx, "Vinheta de proximidade V23.5");
                fx.musicDirector = director;
                fx.enableVignette = true;
                fx.maxEdgeDarkness = darkness;
                EditorUtility.SetDirty(fx);
                EditorSceneManager.MarkSceneDirty(scene);
                report = "V23.5 APLICADA COM BACKUP: " + backup +
                    "\nMaria: " + maria.name + " / Scooby: " + scooby.name +
                    "\nSuspense inicia a " + startMeters.ToString("F1") + " m e encerra apos " + leaveMeters.ToString("F1") + " m" +
                    "\nBordas com opacidade maxima " + darkness.ToString("F2") +
                    "\nMusicas e scripts anteriores preservados. CTRL+S, Play; teste Idle perto, corrida, investigacao e afastamento.";
            }
            catch (Exception ex) { Debug.LogException(ex); report = "INSTALACAO FALHOU: " + ex.Message; }
            Repaint();
        }

        private void Revert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play para reverter."; return; }
            Scene scene = SceneManager.GetActiveScene();
            SRMusicDirectorV23 d = FindDirector(scene);
            if (!d) { report = "Diretor V23 nao encontrado."; return; }
            if (!EditorUtility.DisplayDialog("Reverter V23.5", "Desativar o suspense por PROXIMIDADE e remover somente a vinheta V23.5? Nao afetara musica V23, IA ou animacoes.", "Reverter V23.5", "Cancelar")) return;
            try
            {
                string backup = BackupScene(scene);
                Undo.RecordObject(d, "Reverter proximidade V23.5");
                d.enableProximitySuspense = false;
                EditorUtility.SetDirty(d);
                SRProximityVignetteV235 fx = d.GetComponent<SRProximityVignetteV235>();
                if (fx) Undo.DestroyObjectImmediate(fx);
                EditorSceneManager.MarkSceneDirty(scene);
                report = "VINHETA REMOVIDA E PROXIMIDADE DESATIVADA. Backup: " + backup +
                    "\nAs musicas de inspecao e Chase por IA continuam como na V23. Para restaurar o script da V23.4, use sua copia de seguranca do arquivo SRMusicDirectorV23.cs.";
            }
            catch (Exception e) { Debug.LogException(e); report = "REVERSAO FALHOU: " + e.Message; }
            Repaint();
        }
    }
}
#endif
