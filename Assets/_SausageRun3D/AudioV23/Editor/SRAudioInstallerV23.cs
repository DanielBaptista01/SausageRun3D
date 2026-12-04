#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.AudioV23;

namespace SausageRun3D.AudioV23.Editor
{
    public sealed class SRAudioInstallerV23 : EditorWindow
    {
        private const string Base = "Assets/_SausageRun3D/AudioV23";
                                private string report = "Abra uma cena que contenha Maria e Scooby. Execute DIAGNOSTICAR antes de instalar.";
        private Vector2 scroll;
        private float musicVolume = .40f;
        private float mariaVolume = .62f;
        private float scoobyVolume = .70f;
        private bool autoVoices = true;
        private bool useLegacyKeys = false;

        [MenuItem("Tools/Sausage Run 3D/Audio/Instalador seguro V23")]
        [MenuItem("Sausage Run/Audio/Instalador seguro V23")]
        public static void ShowWindow()
        {
            SRAudioInstallerV23 w = GetWindow<SRAudioInstallerV23>("Audio | Sausage Run V23");
            w.minSize = new Vector2(550, 590);
            w.Show();
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | AUDIO IMERSIVO V23", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("34 eventos sonoros + 4 trilhas CC0 (baixados por este instalador). Preserva animacoes, personagens, cameras, IA, cenas e fisica. Instala somente componentes de audio.", MessageType.Info);
            EditorGUILayout.Space(5);
            musicVolume = EditorGUILayout.Slider("Volume da musica", musicVolume, 0f, 1f);
            mariaVolume = EditorGUILayout.Slider("Volume da Maria", mariaVolume, 0f, 1f);
            scoobyVolume = EditorGUILayout.Slider("Volume do Scooby", scoobyVolume, 0f, 1f);
            autoVoices = EditorGUILayout.Toggle("Vocalizacoes ocasionais", autoVoices);
            useLegacyKeys = EditorGUILayout.Toggle("Fallback teclas G / C / Ctrl / Espaco (opcional)", useLegacyKeys);
            EditorGUILayout.HelpBox("Acoes especiais sao disparadas automaticamente quando seu Animator usa estados com nomes reconhecidos. Para sincronismo exato com mordida, pulo e pendurar, chame os hooks publicos do audio a partir dos scripts de gameplay/Animation Events. O fallback por teclas fica DESLIGADO por padrao.", MessageType.None);
            EditorGUILayout.Space(7);
            if (GUILayout.Button("0 - BAIXAR/ORGANIZAR GRAVACOES CC0 (INTERNET)", GUILayout.Height(38))) EditorApplication.delayCall += DownloadNaturalAssets;
            if (GUILayout.Button("1 - DIAGNOSTICAR CENA E 38 ARQUIVOS DE AUDIO", GUILayout.Height(36))) EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - BACKUP E INSTALAR AUDIO EM MARIA + SCOOBY", GUILayout.Height(38))) EditorApplication.delayCall += Install;
            if (GUILayout.Button("3 - VALIDAR INSTALACAO", GUILayout.Height(34))) EditorApplication.delayCall += Validate;
            if (GUILayout.Button("4 - REMOVER APENAS COMPONENTES DE AUDIO V23 (REVERSAO)", GUILayout.Height(32))) EditorApplication.delayCall += Revert;
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.Space(7);
                EditorGUILayout.LabelField("TESTES MANUAIS (SOMENTE NO PLAY)", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Scooby: Latir")) PlayTest("Scooby", "bark");
                    if (GUILayout.Button("Scooby: Morder")) PlayTest("Scooby", "bite");
                    if (GUILayout.Button("Scooby: Pular")) PlayTest("Scooby", "jump");
                    if (GUILayout.Button("Maria: Alerta")) PlayTest("Maria", "alert");
                    if (GUILayout.Button("Maria: Voz")) PlayTest("Maria", "voice");
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Musica: Ambiente")) MusicTest(0);
                    if (GUILayout.Button("Musica: Investigar")) MusicTest(1);
                    if (GUILayout.Button("Musica: Perseguir")) MusicTest(2);
                    if (GUILayout.Button("Musica: Auto")) MusicTest(3);
                }
            }
            EditorGUILayout.Space(8);
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
            EditorGUILayout.HelpBox("TESTE: entre em Play. Musica ambiente inicia automaticamente. Inspecao = Maria em Search/Alert; perseguicao = Maria Run perto do Scooby. Use os metodos da IA para informar os estados reais de chase/inspecao. A instalacao NAO muda qualquer controlador de animacao.", MessageType.Warning);
        }
        private static GameObject FindByName(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (string.Equals(root.name, name, StringComparison.OrdinalIgnoreCase)) return root;
                foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
                    if (string.Equals(item.name, name, StringComparison.OrdinalIgnoreCase)) return item.gameObject;
            }
            return null;
        }
        private static bool ContainsMariaAI(GameObject maria)
        {
            if (!maria) return false;
            foreach (MonoBehaviour s in maria.GetComponents<MonoBehaviour>())
                if (s && s.GetType().Name.IndexOf("MariaAI", StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
        private static AudioClip Clip(string relative)
        {
            string stub = Path.ChangeExtension(Base + "/Audio/" + relative, null);
            foreach (string suffix in new[] { ".wav", ".ogg", ".mp3" })
            {
                AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(stub + suffix);
                if (clip) return clip;
            }
            return null;
        }
        private static AudioClip[] Clips(string folder, string prefix, int count)
        {
            AudioClip[] result = new AudioClip[count];
            for (int i = 0; i < count; i++) result[i] = Clip(folder + "/" + prefix + "_" + (i + 1) + ".wav");
            return result;
        }
        private static string[] RequiredAudio()
        {
            var names = new List<string>();
            foreach (string name in new[] { "Maria_Walk", "Maria_Run" })
                for (int i = 1; i <= 3; i++) names.Add("Maria/" + name + "_" + i + ".wav");
            foreach (string n in new[] { "Maria_Alert", "Maria_Search_Sniff", "Maria_Catch", "Maria_Jump", "Maria_Crouch", "Maria_Voice_Hmm", "Maria_Voice_Ah", "Maria_Voice_Heh", "Maria_Giggle" })
                names.Add("Maria/" + n + ".wav");
            foreach (string name in new[] { "Scooby_Walk", "Scooby_Run", "Scooby_Bark" })
                for (int i = 1; i <= 3; i++) names.Add("Scooby/" + name + "_" + i + ".wav");
            for (int i = 1; i <= 2; i++) names.Add("Scooby/Scooby_Growl_" + i + ".wav");
            foreach (string n in new[] { "Scooby_Jump", "Scooby_Land", "Scooby_Crouch", "Scooby_Bite", "Scooby_Hang", "Scooby_Whine", "Scooby_Pant", "Scooby_Sniff" })
                names.Add("Scooby/" + n + ".wav");
            foreach (string n in new[] { "Musica_Ambiente", "Musica_Inspecao", "Musica_Inspecao_Pulso", "Musica_Perseguicao" })
                names.Add("Music/" + n + ".ogg");
            return names.ToArray();
        }
        private static Animator ChooseAnimator(GameObject actor)
        {
            if (!actor) return null;
            Animator[] all = actor.GetComponentsInChildren<Animator>(true);
            foreach (Animator a in all) if (a && a.enabled && a.gameObject.activeInHierarchy && a.name.IndexOf("V21", StringComparison.OrdinalIgnoreCase) >= 0) return a;
            foreach (Animator a in all) if (a && a.enabled && a.gameObject.activeInHierarchy) return a;
            return null;
        }
        private static bool CheckClips(out string log)
        {
            int present = 0; var missing = new List<string>();
            string[] required = RequiredAudio();
            foreach (string name in required)
            {
                if (Clip(name)) present++; else missing.Add(name);
            }
            log = "Audio natural CC0: " + present + "/" + required.Length + " arquivos associados.";
            if (missing.Count > 0) log += "\nFaltando:\n - " + string.Join("\n - ", missing.ToArray());
            return missing.Count == 0;
        }
        private void Diagnose()
        {
            Scene s = SceneManager.GetActiveScene();
            GameObject maria = FindByName(s, "Maria");
            GameObject scooby = FindByName(s, "Scooby");
            string audioReport;
            bool allClips = CheckClips(out audioReport);
            report = "DIAGNOSTICO AUDIO V23 (SEM ALTERAR CENA)\nCena: " + s.name + "\n" +
                audioReport + "\nMaria: " + (maria ? GetPath(maria.transform) : "NAO ENCONTRADA") +
                "\nMariaAI no root: " + (ContainsMariaAI(maria) ? "SIM" : "nao identificado / examine Inspector") +
                "\nAnimator Maria: " + (ChooseAnimator(maria) ? ChooseAnimator(maria).name : "nao encontrado") +
                "\nScooby: " + (scooby ? GetPath(scooby.transform) : "NAO ENCONTRADO") +
                "\nAnimator Scooby: " + (ChooseAnimator(scooby) ? ChooseAnimator(scooby).name : "nao encontrado") +
                "\nPronto para instalar: " + (allClips && maria && scooby ? "SIM" : "NAO") +
                "\nOBS: audio de perseguicao automatico requer Maria em Run E Scooby proximo; para estado exato use hooks do diretor.";
            Repaint();
        }
        private static string GetPath(Transform t)
        {
            string name = t.name;
            while (t.parent) { t = t.parent; name = t.name + "/" + name; }
            return name;
        }
        private static void Populate(SRCharacterAudioV23 audio, bool isMaria, float volume, bool voices, bool keyboard)
        {
            Undo.RecordObject(audio, "Configurar audio V23");
            audio.actorKind = isMaria ? SRCharacterAudioV23.ActorKind.Maria : SRCharacterAudioV23.ActorKind.Scooby;
            audio.movementRoot = audio.transform;
            audio.visualAnimator = ChooseAnimator(audio.gameObject);
            audio.characterVolume = volume;
            audio.enableOccasionalVoices = voices;
            audio.fallbackToLegacyPlayerKeys = !isMaria && keyboard;
            if (isMaria)
            {
                audio.walkSteps = Clips("Maria", "Maria_Walk", 3);
                audio.runSteps = Clips("Maria", "Maria_Run", 3);
                audio.alertSound = Clip("Maria/Maria_Alert.wav");
                audio.searchSound = Clip("Maria/Maria_Search_Sniff.wav");
                audio.catchSound = Clip("Maria/Maria_Catch.wav");
                audio.mariaJump = Clip("Maria/Maria_Jump.wav");
                audio.mariaCrouch = Clip("Maria/Maria_Crouch.wav");
                audio.childVoices = new[] { Clip("Maria/Maria_Voice_Hmm.wav"), Clip("Maria/Maria_Voice_Ah.wav"), Clip("Maria/Maria_Voice_Heh.wav") };
                audio.childGiggle = Clip("Maria/Maria_Giggle.wav");
            }
            else
            {
                audio.walkSteps = Clips("Scooby", "Scooby_Walk", 3);
                audio.runSteps = Clips("Scooby", "Scooby_Run", 3);
                audio.scoobyJump = Clip("Scooby/Scooby_Jump.wav");
                audio.scoobyLand = Clip("Scooby/Scooby_Land.wav");
                audio.scoobyCrouch = Clip("Scooby/Scooby_Crouch.wav");
                audio.biteSound = Clip("Scooby/Scooby_Bite.wav");
                audio.hangSound = Clip("Scooby/Scooby_Hang.wav");
                audio.dogBarks = Clips("Scooby", "Scooby_Bark", 3);
                audio.dogGrowls = Clips("Scooby", "Scooby_Growl", 2);
                audio.dogWhine = Clip("Scooby/Scooby_Whine.wav");
                audio.dogPant = Clip("Scooby/Scooby_Pant.wav");
                audio.dogSniff = Clip("Scooby/Scooby_Sniff.wav");
            }
            EditorUtility.SetDirty(audio);
        }
        private static string CreateBackup(Scene scene)
        {
            if (string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Salve a cena atual em um arquivo .unity antes de instalar.");
            const string root = Base + "/SceneBackups";
            Directory.CreateDirectory(root);
            string name = Path.GetFileNameWithoutExtension(scene.path);
            string assetPath = root + "/" + name + "_ANTES_AUDIO_V23_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            if (!EditorSceneManager.SaveScene(scene, assetPath, true)) throw new InvalidOperationException("Nao consegui criar copia de seguranca da cena.");
            return assetPath;
        }
        private void DownloadNaturalAssets()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Saia do Play antes de baixar."; return; }
            if (!EditorUtility.DisplayDialog("Audio CC0 V23", "Baixar bibliotecas externas de som sob licenca CC0? Requer internet e pode transferir dezenas de MB. Os sons V22 nao serao sobrescritos.", "Baixar", "Cancelar")) return;
            report = SRAudioSourceDownloaderV23.DownloadAndPrepare();
            Repaint();
        }
        private static void DisableLegacyV22(GameObject go)
        {
            if (!go) return;
            foreach (MonoBehaviour component in go.GetComponents<MonoBehaviour>())
            {
                if (!component) continue;
                string n = component.GetType().Name;
                if (n == "SRCharacterAudioV22" || n == "SRMusicDirectorV22")
                {
                    Undo.RecordObject(component, "Desligar audio legado V22");
                    component.enabled = false;
                    EditorUtility.SetDirty(component);
                }
            }
        }
        private void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode antes de instalar."; return; }
            Scene scene = SceneManager.GetActiveScene();
            GameObject maria = FindByName(scene, "Maria"), scooby = FindByName(scene, "Scooby");
            string assets;
            if (!CheckClips(out assets)) { report = "ERRO: Audio incompleto. " + assets; return; }
            if (!maria || !scooby) { report = "CENA INCOMPATIVEL: requer GameObjects 'Maria' e 'Scooby'.\n" + assets; return; }
            if (!EditorUtility.DisplayDialog("Sausage Run Audio V23", "Criar backup e adicionar audio a Maria e Scooby na cena '" + scene.name + "'?\nOs scripts e materiais atuais nao serao modificados.", "Fazer backup e instalar", "Cancelar")) return;
            try
            {
                string backup = CreateBackup(scene);
                // Desliga os geradores V22 existentes sem eliminar objetos, audio ou dados.
                DisableLegacyV22(maria); DisableLegacyV22(scooby);
                GameObject previousMusic = FindByName(scene, "SR_AudioDirector_V22");
                if (previousMusic) DisableLegacyV22(previousMusic);
                SRCharacterAudioV23 ma = maria.GetComponent<SRCharacterAudioV23>();
                if (!ma) ma = Undo.AddComponent<SRCharacterAudioV23>(maria);
                SRCharacterAudioV23 sc = scooby.GetComponent<SRCharacterAudioV23>();
                if (!sc) sc = Undo.AddComponent<SRCharacterAudioV23>(scooby);
                Populate(ma, true, mariaVolume, autoVoices, false);
                Populate(sc, false, scoobyVolume, autoVoices, useLegacyKeys);
                GameObject director = FindByName(scene, "SR_AudioDirector_V23");
                if (!director) { director = new GameObject("SR_AudioDirector_V23"); Undo.RegisterCreatedObjectUndo(director, "Criar diretor audio V23"); }
                SRMusicDirectorV23 music = director.GetComponent<SRMusicDirectorV23>();
                if (!music) music = Undo.AddComponent<SRMusicDirectorV23>(director);
                Undo.RecordObject(music, "Configurar trilhas adaptativas");
                music.ambientMusic = Clip("Music/Musica_Ambiente.ogg");
                music.inspectionMusic = Clip("Music/Musica_Inspecao.ogg");
                music.inspectionPulse = Clip("Music/Musica_Inspecao_Pulso.ogg");
                music.chaseMusic = Clip("Music/Musica_Perseguicao.ogg");
                music.maria = maria.transform;
                music.scooby = scooby.transform;
                music.mariaAudio = ma;
                music.musicVolume = musicVolume;
                music.mode = SRMusicDirectorV23.MusicMode.Automatico;
                EditorUtility.SetDirty(music);
                EnsureRelay(ma, music);
                EnsureRelay(sc, music);
                EditorSceneManager.MarkSceneDirty(scene);
                report = "INSTALACAO CONCLUIDA NO EDITOR\nBackup: " + backup +
                    "\nMaria: " + GetPath(maria.transform) + "\nScooby: " + GetPath(scooby.transform) +
                    "\nAudio 3D: " + assets + "\nDiretor: SR_AudioDirector_V23" +
                    "\nAnimator Maria: " + (ma.visualAnimator ? ma.visualAnimator.name : "nao identificado (passos pelo movimento ainda funcionam)") +
                    "\nAnimator Scooby: " + (sc.visualAnimator ? sc.visualAnimator.name : "nao identificado (passos pelo movimento ainda funcionam)") +
                    "\nPRESS CTRL+S e Play; teste seus movimentos. Acoes sem estados reconheciveis requerem hooks no gameplay.";
                Repaint();
            }
            catch (Exception e) { Debug.LogException(e); report = "FALHA AO INSTALAR. Nao continue. " + e.Message; }
        }
        private static void EnsureRelay(SRCharacterAudioV23 actor, SRMusicDirectorV23 music)
        {
            if (!actor || !actor.visualAnimator) return;
            GameObject target = actor.visualAnimator.gameObject;
            SRAudioEventRelayV23 relay = target.GetComponent<SRAudioEventRelayV23>();
            if (!relay) relay = Undo.AddComponent<SRAudioEventRelayV23>(target);
            Undo.RecordObject(relay, "Configurar eventos de audio V23");
            relay.audioActor = actor;
            relay.music = music;
            EditorUtility.SetDirty(relay);
        }
        private void Validate()
        {
            Scene s = SceneManager.GetActiveScene();
            GameObject maria = FindByName(s, "Maria"), scooby = FindByName(s, "Scooby");
            GameObject director = FindByName(s, "SR_AudioDirector_V23");
            SRCharacterAudioV23 ma = maria ? maria.GetComponent<SRCharacterAudioV23>() : null;
            SRCharacterAudioV23 sc = scooby ? scooby.GetComponent<SRCharacterAudioV23>() : null;
            SRMusicDirectorV23 mu = director ? director.GetComponent<SRMusicDirectorV23>() : null;
            string files; CheckClips(out files);
            report = "VALIDACAO AUDIO V23\n" + files +
                "\nMaria: " + (ma ? "COMPONENTE INSTALADO" : "NAO") +
                "\nScooby: " + (sc ? "COMPONENTE INSTALADO" : "NAO") +
                "\nMusica: " + (mu ? "DIRETOR INSTALADO" : "NAO") +
                "\nPonte Mario/Maria visual: " + (ma && ma.visualAnimator ? ma.visualAnimator.name : "sem Animator; usar hooks da IA") +
                "\nPonte Scooby visual: " + (sc && sc.visualAnimator ? sc.visualAnimator.name : "sem Animator; usar hooks") +
                "\nMariaAI mantida: " + (ContainsMariaAI(maria) ? "SIM" : "nao localizada") +
                "\nListener(s) na cena carregada: " + UnityEngine.Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length +
                "\nObservacao: somente Play prova que transicoes e acoes especiais foram acionadas corretamente.";
            Repaint();
        }
        private void PlayTest(string name, string sound)
        {
            GameObject target = FindByName(SceneManager.GetActiveScene(), name);
            SRCharacterAudioV23 actor = target ? target.GetComponent<SRCharacterAudioV23>() : null;
            if (!actor) { report = "Nao encontrei audio em " + name; return; }
            switch (sound)
            {
                case "bark": actor.ActionBark(); break;
                case "bite": actor.ActionBite(); break;
                case "jump": actor.ActionJump(); break;
                case "alert": actor.ActionAlert(); break;
                case "voice": actor.PlayVoice(); break;
            }
            report = "Teste executado: " + name + "/" + sound + ". Confira AudioListener e volume se nao ouvir.";
        }
        private void MusicTest(int what)
        {
            GameObject go = FindByName(SceneManager.GetActiveScene(), "SR_AudioDirector_V23");
            SRMusicDirectorV23 director = go ? go.GetComponent<SRMusicDirectorV23>() : null;
            if (!director) { report = "Diretor de musica V23 nao encontrado."; return; }
            switch (what)
            {
                case 0: director.PlayAmbientMusic(); break;
                case 1: director.PlayInspectionMusic(); break;
                case 2: director.PlayChaseMusic(); break;
                case 3: director.UseAutomaticStateDetection(); break;
            }
        }
        private void Revert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare o Play Mode antes de reverter."; return; }
            if (!EditorUtility.DisplayDialog("Reverter audio V23", "Remover APENAS scripts SRCharacterAudioV23 e SRMusicDirectorV23 da cena, e o GameObject de musica V23? Arquivos de audio e backups permanecerao no projeto.", "Reverter", "Cancelar")) return;
            Scene s = SceneManager.GetActiveScene();
            foreach (string name in new[] { "Maria", "Scooby" })
            {
                GameObject item = FindByName(s, name);
                if (item)
                {
                    SRCharacterAudioV23 comp = item.GetComponent<SRCharacterAudioV23>();
                    if (comp)
                    {
                        foreach (SRAudioEventRelayV23 relay in item.GetComponentsInChildren<SRAudioEventRelayV23>(true))
                            if (relay) Undo.DestroyObjectImmediate(relay);
                        Undo.DestroyObjectImmediate(comp);
                    }
                    foreach (string childName in new[] { "SRAudio_Acoes_V23", "SRAudio_Passos_V23" })
                    {
                        Transform child = item.transform.Find(childName);
                        if (child) Undo.DestroyObjectImmediate(child.gameObject);
                    }
                }
            }
            GameObject director = FindByName(s, "SR_AudioDirector_V23");
            if (director) Undo.DestroyObjectImmediate(director);
            // A reversao nao reativa V22 automaticamente; o backup pode ser restaurado.
            EditorSceneManager.MarkSceneDirty(s);
            report = "REVERSAO CONCLUIDA NA CENA. Somente recursos de audio V23 foram removidos.\nSalve a cena com Ctrl+S. Os arquivos originais e backup continuam disponiveis.";
            Repaint();
        }
    }
}
#endif
