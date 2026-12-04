#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun3D.AudioV23.Editor
{
    public sealed class SRGameplayEventFixInstallerV238 : EditorWindow
    {
        private const string AssetsRoot = "Assets/_SausageRun3D/AudioV23";
        private const string ClipsRoot = AssetsRoot + "/Audio/GameplayV237/";
        private const string FallbackClipsRoot = AssetsRoot + "/Audio/GameplayV238/";
        private const string DirectorName = "SR_Audio_Eventos_V238";
        private Vector2 scroll;
        private string report = "V23.8: diagnosticar antes de instalar. Sem tocar nos scripts de gameplay.";
        private bool log = true;
        private SRGameplaySfxV238 sfx;
        private static readonly string[] CookieTypes = { "BiscoitoColetavel" };
        private static readonly string[] BallTypes = { "BolinhaColetavel" };
        private static readonly string[] GoalTypes = { "SR38D_CasinhaObjetivo", "CasinhaScoobyObjetivo" };
        private static readonly string[] PriorWatchers = {
            "SRCollectibleAudioWatchV237", "SRGoalAudioWatchV237", "SRMariaCatchAudioWatchV237"
        };

        [MenuItem("Tools/Sausage Run 3D/Audio/23.8 - Corrigir biscoito, bolinha, derrota e vitoria")]
        [MenuItem("Sausage Run/Audio/23.8 - Corrigir eventos de gameplay")]
        public static void Open()
        {
            SRGameplayEventFixInstallerV238 w = GetWindow<SRGameplayEventFixInstallerV238>("Audio | Eventos V23.8");
            w.minSize = new Vector2(660, 630);
            w.Show();
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | REPARAR 4 EVENTOS DE AUDIO V23.8", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Usa os 4 sons existentes da V23.7, mas corrige os observadores de Biscoito, Bolinha, Derrota e Vitoria. Preserva baus, musicas, passos, modelos, IA e outros SFX.", MessageType.Info);
            log = EditorGUILayout.Toggle("Registrar eventos confirmados no Console", log);
            EditorGUILayout.Space(5);
            if (GUILayout.Button("1 - DIAGNOSTICAR CENA + 4 WAV + COMPONENTES", GUILayout.Height(37))) EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - BACKUP + INSTALAR FIX V23.8", GUILayout.Height(42))) EditorApplication.delayCall += Install;
            if (GUILayout.Button("3 - VALIDAR EVENTOS E ASSOCIACOES", GUILayout.Height(38))) EditorApplication.delayCall += Validate;
            if (GUILayout.Button("4 - REVERTER SOMENTE V23.8", GUILayout.Height(33))) EditorApplication.delayCall += Revert;
            EditorGUILayout.Space(8);
            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField("PLAY MODE | TESTE ISOLADO DOS 4 ARQUIVOS WAV", EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("Estes botoes testam o AUDIO, nao validam o evento. Os disparos REAIS aparecem como BISCOITO/BOLINHA/DERROTA/VITORIA no Console.", MessageType.None);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Ouvir biscoito")) Test("cookie");
                    if (GUILayout.Button("Ouvir bolinha")) Test("ball");
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Ouvir derrota")) Test("defeat");
                    if (GUILayout.Button("Ouvir vitoria")) Test("victory");
                }
                if (GUILayout.Button("Resetar trava de derrota/vitoria (APENAS TESTE)"))
                {
                    SRGameplaySfxV238 resetDirector = FindDirector(SceneManager.GetActiveScene());
                    if (resetDirector) resetDirector.ResetForTesting();
                }
                var d = FindDirector(SceneManager.GetActiveScene());
                if (d)
                {
                    EditorGUILayout.LabelField("Ultimo: " + d.lastEvent);
                    EditorGUILayout.LabelField("Tocou biscoito " + d.cookiesPlayed + " | bolinha " + d.ballsPlayed +
                        " | derrota " + d.defeatsPlayed + " | vitoria " + d.victoriesPlayed);
                }
            }
            EditorGUILayout.HelpBox("Se o WAV tocar no botao, mas nao no evento real, o script de gameplay nao expôs uma confirmacao observavel. Use as quatro chamadas de uma linha descritas no LEIA_PRIMEIRO_V23_8.txt no ponto de sucesso dos respectivos scripts.", MessageType.Warning);
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static IEnumerable<GameObject> Objects(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) yield return t.gameObject;
        }
        private static GameObject Named(Scene scene, string objectName)
        {
            foreach (GameObject go in Objects(scene)) if (go.name == objectName) return go;
            return null;
        }
        private static MonoBehaviour Script(Scene scene, params string[] names)
        {
            foreach (GameObject go in Objects(scene))
                foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
                    if (m && Matches(m.GetType().Name, names)) return m;
            return null;
        }
        private static bool Matches(string name, string[] names)
        {
            foreach (string n in names) if (string.Equals(n, name, StringComparison.Ordinal)) return true;
            return false;
        }
        private static List<GameObject> WithScripts(Scene scene, string[] names)
        {
            var result = new List<GameObject>();
            foreach (GameObject go in Objects(scene))
            {
                foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
                    if (m && Matches(m.GetType().Name, names)) { result.Add(go); break; }
            }
            return result;
        }
        private static List<Behaviour> Legacy(Scene scene)
        {
            var result = new List<Behaviour>();
            foreach (GameObject go in Objects(scene))
                foreach (MonoBehaviour m in go.GetComponents<MonoBehaviour>())
                    if (m && Matches(m.GetType().Name, PriorWatchers)) result.Add(m);
            return result;
        }
        private static AudioClip Clip(string n)
        {
            AudioClip previous = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipsRoot + n + ".wav");
            return previous ? previous : AssetDatabase.LoadAssetAtPath<AudioClip>(FallbackClipsRoot + n + ".wav");
        }
        private static SRGameplaySfxV238 FindDirector(Scene scene)
        {
            var go = Named(scene, DirectorName);
            return go ? go.GetComponent<SRGameplaySfxV238>() : null;
        }
        private static string Backup(Scene scene)
        {
            if (string.IsNullOrEmpty(scene.path)) throw new InvalidOperationException("Salve sua cena primeiro: File > Save As.");
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Falha ao salvar cena antes do backup.");
            string folder = AssetsRoot + "/SceneBackups";
            Directory.CreateDirectory(folder);
            string destination = folder + "/" + Path.GetFileNameWithoutExtension(scene.path) +
                "_ANTES_V238_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
            File.Copy(scene.path, destination, false);
            AssetDatabase.Refresh();
            return destination;
        }
        private static T GetOrAdd<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c ? c : Undo.AddComponent<T>(go);
        }
        private void Diagnose()
        {
            Scene scene = SceneManager.GetActiveScene();
            string[] files = { "Biscoito_Coletado", "Bolinha_Pegou", "Derrota_Maria", "Vitoria_Casinha" };
            int found = 0; string missing = "";
            foreach (string file in files) { if (Clip(file)) found++; else missing += "\nFALTA " + file + ".wav"; }
            int cookies = WithScripts(scene, CookieTypes).Count;
            int balls = WithScripts(scene, BallTypes).Count;
            int goals = WithScripts(scene, GoalTypes).Count;
            GameObject scooby = Named(scene, "Scooby"), maria = Named(scene, "Maria");
            var manager = Script(scene, "SausageRunGameManager");
            var health = Script(scene, "ScoobyVida");
            var controller = FindDirector(scene);
            report = "DIAGNOSTICO V23.8 (SEM ALTERAR CENA)" +
                "\nCena: " + scene.name + "\nWAV de gameplay: " + found + "/4" + missing +
                "\nScooby: " + (scooby ? "OK" : "FALTA") + " | Maria: " + (maria ? "OK" : "FALTA") +
                "\nBiscoitoColetavel: " + cookies + " | BolinhaColetavel: " + balls +
                "\nObjetivo da casinha (SR38D_CasinhaObjetivo): " + goals +
                "\nSausageRunGameManager: " + (manager ? "SIM" : "NAO") +
                "\nScoobyVida: " + (health ? "SIM" : "NAO") +
                "\nObservadores antigos V23.7: " + Legacy(scene).Count +
                "\nDiretor V23.8: " + (controller ? "JA INSTALADO" : "NAO INSTALADO") +
                "\nPronto para instalar: " + (found == 4 && scooby && maria && cookies > 0 && balls > 0 && goals > 0 &&
                    !controller && !string.IsNullOrEmpty(scene.path) ? "SIM" : "NAO") +
                "\nImportante: estados internos da IA/objetivo so sao lidos, nao modificados. Captura/vitoria sem flags publicas ou observaveis precisam de hook de confirmacao.";
            Repaint();
        }
        private void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "PARE PLAY MODE antes de instalar."; Repaint(); return; }
            Scene scene = SceneManager.GetActiveScene();
            string backup = "";
            try
            {
                if (FindDirector(scene)) { report = "V23.8 ja existe; use VALIDAR, nao instale uma segunda copia."; Repaint(); return; }
                GameObject scooby = Named(scene, "Scooby"), maria = Named(scene, "Maria");
                if (!scooby || !maria) throw new InvalidOperationException("Cena sem Maria/Scooby. Use corrigir_som ou copia da cena principal.");
                var cookies = WithScripts(scene, CookieTypes);
                var balls = WithScripts(scene, BallTypes);
                var goals = WithScripts(scene, GoalTypes);
                if (cookies.Count == 0 || balls.Count == 0 || goals.Count == 0)
                    throw new InvalidOperationException("Faltam BiscoitoColetavel, BolinhaColetavel ou SR38D_CasinhaObjetivo.");
                string[] files = { "Biscoito_Coletado", "Bolinha_Pegou", "Derrota_Maria", "Vitoria_Casinha" };
                foreach (string file in files) if (!Clip(file)) throw new InvalidOperationException("Falta WAV V23.7: " + file + ".wav");
                backup = Backup(scene);
                var obj = new GameObject(DirectorName);
                Undo.RegisterCreatedObjectUndo(obj, "Audio V23.8");
                var sfx = Undo.AddComponent<SRGameplaySfxV238>(obj);
                sfx.cookieSound = Clip(files[0]); sfx.ballSound = Clip(files[1]);
                sfx.defeatSound = Clip(files[2]); sfx.victorySound = Clip(files[3]);
                sfx.logConfirmedEvents = log;
                var watcher = Undo.AddComponent<SRGameOutcomeWatchV238>(obj);
                watcher.audio = sfx; watcher.scooby = scooby.transform; watcher.maria = maria.transform;
                watcher.goal = Script(scene, GoalTypes); // handles SR38D_CasinhaObjetivo, missing in V23.7
                watcher.gameManager = Script(scene, "SausageRunGameManager");
                watcher.scoobyHealth = Script(scene, "ScoobyVida");
                watcher.mariaLogic = Script(scene, "MariaAI");
                watcher.ballContainer = Script(scene, "BolinhaNaCaixa");
                var progress = Undo.AddComponent<SRProgressAudioWatchV238>(obj);
                progress.audio = sfx;
                progress.gameManager = watcher.gameManager;
                progress.cookieChallenge = Script(scene, "DesafioBiscoitos");
                progress.ballScript = Script(scene, "BolinhaColetavel");
                int installedCookies = 0, installedBalls = 0;
                foreach (GameObject go in cookies)
                {
                    var detector = GetOrAdd<SRCollectibleWatchV238>(go);
                    detector.audio = sfx; detector.scooby = scooby.transform;
                    detector.item = SRCollectibleWatchV238.Item.Cookie;
                    installedCookies++;
                }
                foreach (GameObject go in balls)
                {
                    var detector = GetOrAdd<SRCollectibleWatchV238>(go);
                    detector.audio = sfx; detector.scooby = scooby.transform;
                    detector.item = SRCollectibleWatchV238.Item.Ball;
                    installedBalls++;
                }
                // Disable old V23.7 observers rather than deleting/changing their audio director.
                // Restore exactly their previous enabled states on revert.
                int oldDisabled = 0;
                foreach (Behaviour old in Legacy(scene))
                {
                    var state = new SRGameplaySfxV238.LegacyState();
                    state.component = old; state.wasEnabled = old.enabled;
                    sfx.disabledLegacyWatchers.Add(state);
                    if (old.enabled) { Undo.RecordObject(old, "V23.8 disable duplicate audio watcher"); old.enabled = false; oldDisabled++; }
                }
                EditorUtility.SetDirty(sfx);
                EditorSceneManager.MarkSceneDirty(scene);
                report = "V23.8 INSTALADA\nBackup: " + backup +
                    "\nBiscoitos monitorados: " + installedCookies +
                    "\nBolinhas monitoradas: " + installedBalls +
                    "\nObjetivo real da casinha: " + (watcher.goal ? watcher.goal.GetType().Name : "NAO ENCONTRADO") +
                    "\nObservadores V23.7 desativados para evitar duplicacao: " + oldDisabled +
                    "\nOs sons V23.7 foram REUTILIZADOS, nao substituidos.\nCTRL+S, depois Play e VALIDE os eventos.";
            }
            catch (Exception e) { report = "INSTALACAO NAO CONCLUIDA\nBackup: " + backup + "\n" + e; Debug.LogException(e); }
            Repaint();
        }
        private void Validate()
        {
            Scene scene = SceneManager.GetActiveScene();
            var d = FindDirector(scene);
            if (!d) { report = "Diretor V23.8 NAO instalado. Execute botao 2."; Repaint(); return; }
            int cookies = 0, balls = 0;
            foreach (GameObject go in Objects(scene))
            {
                var w = go.GetComponent<SRCollectibleWatchV238>();
                if (w) { if (w.item == SRCollectibleWatchV238.Item.Cookie) cookies++; else balls++; }
            }
            var outcome = d.GetComponent<SRGameOutcomeWatchV238>();
            report = "VALIDACAO V23.8" +
                "\nCookie WAV: " + (d.cookieSound ? "OK" : "FALTA") +
                "\nBall WAV: " + (d.ballSound ? "OK" : "FALTA") +
                "\nDefeat WAV: " + (d.defeatSound ? "OK" : "FALTA") +
                "\nVictory WAV: " + (d.victorySound ? "OK" : "FALTA") +
                "\nObservadores de biscoito/bolinha: " + cookies + "/" + balls +
                "\nObjetivo da casinha: " + (outcome && outcome.goal ? outcome.goal.GetType().Name : "FALTA") +
                "\nGameManager: " + (outcome && outcome.gameManager ? "OK" : "FALTA") +
                "\nMonitor do progresso: " + (d.GetComponent<SRProgressAudioWatchV238>() ? "OK" : "FALTA") +
                "\nLegacy backups para reversao: " + d.disabledLegacyWatchers.Count +
                "\nEVENTOS EM TEMPO REAL: execute Play, use botoes de teste, recolha biscoito/bolinha e observe Debug.Log no Console." +
                "\nDerrota e vitoria: sem transicao de estado exposta pelo gameplay, ligue os hooks do LEIA_PRIMEIRO_V23_8.txt para acionar no evento confirmado.";
            Repaint();
        }
        private void Revert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare Play para reverter."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Reverter V23.8", "Desinstalar somente o novo monitor V23.8 e restaurar os observadores V23.7? WAV e V23.6/23.7 preservados.", "Reverter", "Cancelar")) return;
            Scene scene = SceneManager.GetActiveScene();
            var d = FindDirector(scene);
            if (!d) { report = "Nenhuma V23.8 instalada."; Repaint(); return; }
            try
            {
                string backup = Backup(scene);
                foreach (var state in d.disabledLegacyWatchers)
                {
                    if (state == null || !state.component) continue;
                    Undo.RecordObject(state.component, "V23.8 restore old watch");
                    state.component.enabled = state.wasEnabled;
                }
                int count = 0;
                foreach (GameObject go in Objects(scene))
                {
                    var w = go.GetComponent<SRCollectibleWatchV238>();
                    if (w) { Undo.DestroyObjectImmediate(w); count++; }
                }
                Undo.DestroyObjectImmediate(d.gameObject);
                EditorSceneManager.MarkSceneDirty(scene);
                report = "V23.8 removida. " + count + " observadores removidos, estados V23.7 restaurados.\nBackup: " + backup + "\nCTRL+S.";
            }
            catch (Exception ex) { report = "Falha na reversao: " + ex; Debug.LogException(ex); }
            Repaint();
        }
        private void Test(string sound)
        {
            var d = FindDirector(SceneManager.GetActiveScene());
            if (!d) { report = "V23.8 nao instalada."; Repaint(); return; }
            switch (sound)
            {
                case "cookie": d.CookieCollected(); break;
                case "ball": d.ResetForTesting(); d.BallPickedUp(); break;
                case "defeat": d.ResetForTesting(); d.CaughtByMaria(); break;
                case "victory": d.ResetForTesting(); d.VictoryConfirmed(); break;
            }
            Repaint();
        }
    }
}
#endif
