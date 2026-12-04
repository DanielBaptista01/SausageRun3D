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
    public sealed class SRGameplayAudioInstallerV237 : EditorWindow
    {
        private const string Base = "Assets/_SausageRun3D/AudioV23";
        private const string ClipDir = Base + "/Audio/GameplayV237/";
        private const string DirectorName = "SR_Audio_Eventos_V237";
        private string report = "V23.7: clique DIAGNOSTICAR. Nao altera cena sem sua confirmacao.";
        private Vector2 scroll;
        private bool installChestSensors = true;
        private bool watchCollectibles = true;
        private bool autoEffort = true;
        private bool autoCatch = true;
        private bool watchVictoryState = true;
        private float muffleHz = 820f;
        private SRGameplayAudioDirectorV237 liveDirector;

        [MenuItem("Tools/Sausage Run 3D/Audio/23.7 - Efeitos de gameplay (bau, biscoito, bolinha, vitoria)")]
        [MenuItem("Sausage Run/Audio/23.7 - Efeitos de gameplay")]
        public static void Open()
        {
            var w = GetWindow<SRGameplayAudioInstallerV237>("Audio | Gameplay V23.7");
            w.minSize = new Vector2(690, 670);
            w.Show();
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | AUDIO DE GAMEPLAY V23.7", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Adiciona derrota, interior/tampa do bau, coleta, esforco do Scooby e vitoria. Nao substitui a trilha ambiente V23.6, os sons anteriores, a MariaAI, os controles ou a fisica.", MessageType.Info);
            EditorGUILayout.Space(4);
            installChestSensors = EditorGUILayout.Toggle("Detectar tampas e interior (sem colisores)", installChestSensors);
            watchCollectibles = EditorGUILayout.Toggle("Observar coleta de biscoitos e bolinha", watchCollectibles);
            autoEffort = EditorGUILayout.Toggle("Esforco por estados do Animator", autoEffort);
            autoCatch = EditorGUILayout.Toggle("Detectar Catch perto de Scooby (aproximado)", autoCatch);
            watchVictoryState = EditorGUILayout.Toggle("Observar estado de vitoria na casinha", watchVictoryState);
            muffleHz = EditorGUILayout.Slider("Som abafado no bau fechado (Hz)", muffleHz, 350f, 1350f);
            EditorGUILayout.HelpBox("Para sincronismo exato: chame os metodos do SRGameplayAudioDirectorV237 nos scripts que CONFIRMAM coleta, captura, entrada/saida do bau e entrega da bolinha. A deteccao automatica e auxiliar. Sem confirmar um evento nao ha som de vitoria/derrota por mera proximidade.", MessageType.None);
            EditorGUILayout.Space(5);
            if (GUILayout.Button("1 - DIAGNOSTICAR CENA E 7 SONS NOVOS", GUILayout.Height(36))) EditorApplication.delayCall += Diagnose;
            if (GUILayout.Button("2 - BACKUP + INSTALAR SOMENTE AUDIO DE GAMEPLAY", GUILayout.Height(38))) EditorApplication.delayCall += Install;
            if (GUILayout.Button("3 - VALIDAR COMPONENTES E VINCULOS", GUILayout.Height(34))) EditorApplication.delayCall += Validate;
            if (GUILayout.Button("4 - REVERTER SOMENTE V23.7", GUILayout.Height(32))) EditorApplication.delayCall += Revert;
            if (Application.isPlaying)
            {
                EditorGUILayout.Space(8);
                EditorGUILayout.LabelField("TESTES (PLAY MODE) - EFEITOS DE GAMEPLAY", EditorStyles.boldLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Biscoito")) Test("cookie");
                    if (GUILayout.Button("Bolinha")) Test("ball");
                    if (GUILayout.Button("Derrota")) Test("defeat");
                    if (GUILayout.Button("Vitoria")) Test("victory");
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button("Pulo: esforco")) Test("jump");
                    if (GUILayout.Button("Pendurar: esforco")) Test("hang");
                    if (GUILayout.Button("Bau: interior fechado")) Test("inside");
                    if (GUILayout.Button("Bau: sair")) Test("exit");
                }
            }
            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.ExpandHeight(true));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static GameObject FindName(Scene scene, string name)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                    if (string.Equals(t.name, name, StringComparison.OrdinalIgnoreCase)) return t.gameObject;
            return null;
        }
        private static IEnumerable<Transform> All(Scene s)
        {
            foreach (GameObject root in s.GetRootGameObjects())
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) yield return t;
        }
        private static bool HasScript(Transform t, string typeName)
        {
            foreach (MonoBehaviour m in t.GetComponents<MonoBehaviour>())
                if (m && m.GetType().Name == typeName) return true;
            return false;
        }
        private static List<GameObject> FindCookieItems(Scene s)
        {
            var result = new List<GameObject>();
            foreach (Transform t in All(s))
                if (HasScript(t, "BiscoitoColetavel")) result.Add(t.gameObject);
            return result;
        }
        private static List<GameObject> FindBalls(Scene s)
        {
            var result = new List<GameObject>();
            foreach (Transform t in All(s))
                if (HasScript(t, "BolinhaColetavel")) result.Add(t.gameObject);
            return result;
        }
        private static List<GameObject> FindGoals(Scene s)
        {
            var result = new List<GameObject>();
            foreach (Transform t in All(s))
                if (HasScript(t, "CasinhaScoobyObjetivo")) result.Add(t.gameObject);
            return result;
        }
        private static List<GameObject> FindChests(Scene s)
        {
            var result = new List<GameObject>();
            foreach (Transform t in All(s))
            {
                bool name = t.name.StartsWith("BauTesouro_Esconderijo", StringComparison.OrdinalIgnoreCase);
                bool script = HasScript(t, "BauEsconderijo") || HasScript(t, "BauTesouroEsconderijo");
                if (name || script) result.Add(t.gameObject);
            }
            return result;
        }
        private static AudioClip Clip(string file) { return AssetDatabase.LoadAssetAtPath<AudioClip>(ClipDir + file + ".wav"); }
        private static readonly string[] Files = { "Derrota_Maria", "Vitoria_Casinha", "Biscoito_Coletado",
            "Bolinha_Pegou", "Bau_Tampa_Abrir", "Bau_Tampa_Fechar", "Bau_Interior_Abafado" };
        private static SRGameplayAudioDirectorV237 Director(Scene s)
        {
            GameObject o = FindName(s, DirectorName);
            return o ? o.GetComponent<SRGameplayAudioDirectorV237>() : null;
        }
        private static string BackupScene(Scene s)
        {
            if (string.IsNullOrEmpty(s.path)) throw new InvalidOperationException("Salve primeiro sua copia da cena (File > Save As). Instalacao cancelada.");
            if (!EditorSceneManager.SaveScene(s)) throw new InvalidOperationException("Nao foi possivel salvar a cena antes do backup.");
            string dir = Base + "/SceneBackups";
            Directory.CreateDirectory(dir);
            string name = Path.GetFileNameWithoutExtension(s.path) + "_ANTES_V237_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity";
            string file = dir + "/" + name;
            File.Copy(s.path, file, false);
            AssetDatabase.Refresh();
            return file;
        }
        private void Diagnose()
        {
            Scene s = SceneManager.GetActiveScene();
            GameObject scooby = FindName(s, "Scooby"), maria = FindName(s, "Maria");
            int ready = 0; string missing = "";
            foreach (string f in Files) { if (Clip(f)) ready++; else missing += "\n  - " + f + ".wav"; }
            int cookies = FindCookieItems(s).Count, balls = FindBalls(s).Count, goals = FindGoals(s).Count, chests = FindChests(s).Count;
            var old = Director(s);
            report = "DIAGNOSTICO V23.7 (SEM MODIFICAR CENA)\nCena: " + s.name +
                "\nArquivos originais desta versao: " + ready + "/7" + missing +
                "\nScooby: " + (scooby ? "SIM" : "NAO") + " | Maria: " + (maria ? "SIM" : "NAO") +
                "\nBiscoitoColetavel: " + cookies + " | BolinhaColetavel: " + balls +
                "\nCasinhaScoobyObjetivo: " + goals + " | Baus: " + chests +
                "\nDiretor de audio V23.7: " + (old ? "JA INSTALADO (nao duplicar)" : "nao instalado") +
                "\nPode instalar: " + (scooby && maria && ready == Files.Length && !old && !string.IsNullOrEmpty(s.path) ? "SIM" : "NAO") +
                "\nObservacoes: a coleta tem detector de desativacao/parentesco; vitoria requer estado de conclusao confirmado ou hook; derrota aproxima Catch+distancia ou hook.\n";
            Repaint();
        }
        private static Transform FindLid(Transform chest)
        {
            foreach (Transform t in chest.GetComponentsInChildren<Transform>(true))
            {
                string n = t.name.ToLowerInvariant();
                if (t != chest && (n.Contains("tampa_pivo") || n.Contains("tampa_piv") || n.Contains("tampa_dobradica") || n.Contains("tampa_dobradi"))) return t;
            }
            return null;
        }
        private static void SetInteriorBounds(GameObject chest, SRChestAudioV237 observer)
        {
            // Math-only bounding volume. Never create any Collider or Rigidbody.
            Bounds bound = new Bounds(chest.transform.position + Vector3.up * .45f, new Vector3(.9f, .8f, .8f));
            Renderer[] renderers = chest.GetComponentsInChildren<Renderer>(true);
            bool got = false;
            foreach (Renderer r in renderers) if (r && r.enabled && r.gameObject.activeInHierarchy)
            { if (!got) { bound = r.bounds; got = true; } else bound.Encapsulate(r.bounds); }
            Transform root = chest.transform;
            observer.interiorLocalCenter = root.InverseTransformPoint(bound.center);
            Vector3 scale = root.lossyScale;
            float x = Mathf.Max(.15f, Mathf.Abs(scale.x)), y = Mathf.Max(.15f, Mathf.Abs(scale.y)), z = Mathf.Max(.15f, Mathf.Abs(scale.z));
            observer.interiorLocalSize = new Vector3(Mathf.Max(.5f, bound.size.x * .70f) / x,
                Mathf.Max(.60f, bound.size.y * .76f) / y, Mathf.Max(.5f, bound.size.z * .70f) / z);
        }
        private static T Add<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            return c ? c : Undo.AddComponent<T>(go);
        }
        private void Install()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare Play antes de instalar."; Repaint(); return; }
            Scene s = SceneManager.GetActiveScene();
            string path = "";
            try
            {
                GameObject maria = FindName(s, "Maria"), scooby = FindName(s, "Scooby");
                if (!maria || !scooby) throw new InvalidOperationException("Cena deve conter Maria e Scooby. Use corrigir_maria_teste_v21.");
                foreach (string f in Files) if (!Clip(f)) throw new InvalidOperationException("Arquivo ausente: " + f + ".wav. Extraia o ZIP na pasta correta.");
                if (Director(s)) { report = "V23.7 JA INSTALADA. Use VALIDAR; nao duplico componentes."; Repaint(); return; }
                path = BackupScene(s);
                GameObject go = new GameObject(DirectorName);
                Undo.RegisterCreatedObjectUndo(go, "V23.7 audio de gameplay");
                var d = Undo.AddComponent<SRGameplayAudioDirectorV237>(go);
                d.maria = maria.transform; d.scooby = scooby.transform;
                d.listener = FindFirstObjectByType<AudioListener>();
                d.scoobyAudio = scooby.GetComponentInChildren<SRCharacterAudioV23>(true);
                d.mariaAudio = maria.GetComponentInChildren<SRCharacterAudioV23>(true);
                d.closedChestLowPassHz = muffleHz;
                d.defeat = Clip("Derrota_Maria"); d.victory = Clip("Vitoria_Casinha");
                d.cookie = Clip("Biscoito_Coletado"); d.ballPickup = Clip("Bolinha_Pegou");
                d.chestOpen = Clip("Bau_Tampa_Abrir"); d.chestClose = Clip("Bau_Tampa_Fechar");
                d.chestInside = Clip("Bau_Interior_Abafado");
                // Use already-installed natural dog Foley for real efforts, not synthetic dog vocals.
                d.dogJumpEffort = AssetDatabase.LoadAssetAtPath<AudioClip>(Base + "/Audio/Scooby/Scooby_Whine.wav");
                d.dogHangingEffort = AssetDatabase.LoadAssetAtPath<AudioClip>(Base + "/Audio/Scooby/Scooby_Pant.wav");
                if (!d.dogJumpEffort) d.dogJumpEffort = AssetDatabase.LoadAssetAtPath<AudioClip>(Base + "/Audio/Scooby/Scooby_Growl_1.wav");
                if (autoEffort) { var e = Add<SRScoobyEffortAudioWatchV237>(scooby); e.audioDirector = d; e.movementRoot = scooby.transform; e.existingAudio = d.scoobyAudio; }
                if (autoCatch) { var e = Add<SRMariaCatchAudioWatchV237>(maria); e.audioDirector = d; e.scooby = scooby.transform; e.mariaAudio = d.mariaAudio; }
                int ck = 0, ball = 0, chest = 0, goal = 0;
                if (watchCollectibles)
                {
                    foreach (GameObject c in FindCookieItems(s))
                    { var a = Add<SRCollectibleAudioWatchV237>(c); a.audioDirector = d; a.scooby = scooby.transform; a.kind = SRCollectibleAudioWatchV237.Kind.Cookie; ck++; }
                    foreach (GameObject b in FindBalls(s))
                    { var a = Add<SRCollectibleAudioWatchV237>(b); a.audioDirector = d; a.scooby = scooby.transform; a.kind = SRCollectibleAudioWatchV237.Kind.Ball; ball++; }
                }
                if (watchVictoryState)
                    foreach (GameObject g in FindGoals(s))
                    { var a = Add<SRGoalAudioWatchV237>(g); a.audioDirector = d; goal++; }
                if (installChestSensors)
                    foreach (GameObject c in FindChests(s))
                    {
                        var a = Add<SRChestAudioV237>(c);
                        a.audioDirector = d; a.scoobyRoot = scooby.transform; a.lidPivot = FindLid(c.transform);
                        SetInteriorBounds(c, a);
                        chest++;
                    }
                EditorUtility.SetDirty(d);
                EditorSceneManager.MarkSceneDirty(s);
                report = "INSTALADO V23.7 (CENA COM ALTERACOES AINDA NAO SALVAS)\nBackup: " + path +
                    "\nBiscoitos com observador: " + ck + " | Bolinhas: " + ball +
                    "\nCasinha com observador: " + goal + " | Baus: " + chest +
                    "\nScooby esforco: " + autoEffort + " | Maria derrota: " + autoCatch +
                    "\nATENCAO: se um evento do jogo nao desativa/reparenta seu coletavel, use o hook publico explicito descrito no LEIA_PRIMEIRO.\nPressione CTRL+S e TESTE em Play.";
                AssetDatabase.SaveAssets();
            }
            catch (Exception ex)
            {
                report = "ERRO. Backup (se criado): " + path + "\n" + ex.Message + "\nVerifique a cena e use Undo ou restaure o backup.";
                Debug.LogException(ex);
            }
            Repaint();
        }
        private void Validate()
        {
            Scene s = SceneManager.GetActiveScene(); var d = Director(s);
            if (!d) { report = "V23.7 nao encontrado. Execute etapa 2 na cena correta."; Repaint(); return; }
            int cookie = 0, ball = 0, chest = 0, goal = 0;
            foreach (Transform t in All(s))
            {
                if (t.GetComponent<SRCollectibleAudioWatchV237>())
                { if (t.GetComponent<SRCollectibleAudioWatchV237>().kind == SRCollectibleAudioWatchV237.Kind.Cookie) cookie++; else ball++; }
                if (t.GetComponent<SRChestAudioV237>()) chest++;
                if (t.GetComponent<SRGoalAudioWatchV237>()) goal++;
            }
            report = "VALIDACAO V23.7\nCena: " + s.name +
                "\nArquivos: " + Files.Length + " originais, " + (d.defeat && d.cookie && d.ballPickup && d.victory && d.chestOpen && d.chestClose && d.chestInside ? "TODOS ATRIBUIDOS" : "FALTA ASSOCIAR") +
                "\nMaria: " + (d.maria ? "OK" : "AUSENTE") + " | Scooby: " + (d.scooby ? "OK" : "AUSENTE") +
                "\nDog jump clip: " + (d.dogJumpEffort ? "OK" : "AUSENTE; associe Scooby_Whine no Inspector") +
                "\nDog hang clip: " + (d.dogHangingEffort ? "OK" : "AUSENTE; associe Scooby_Pant no Inspector") +
                "\nBiscoitos: " + cookie + " | Bolinhas: " + ball + " | Baus: " + chest + " | Objetivo: " + goal +
                "\nVitoria e derrota confirmada podem exigir hook nos scripts de gameplay; veja LEIA_PRIMEIRO.\nO funcionamento em Play ainda deve ser testado.";
            Repaint();
        }
        private void Revert()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { report = "Pare Play antes de reverter."; Repaint(); return; }
            if (!EditorUtility.DisplayDialog("Reverter audio V23.7", "Remover SOMENTE componentes V23.7 e seu diretor da cena atual? Os WAV e a V23.6 permanecem intactos.", "Reverter", "Cancelar")) return;
            Scene s = SceneManager.GetActiveScene(); int count = 0;
            var all = new List<Transform>(All(s));
            foreach (Transform t in all)
            {
                if (!t) continue;
                foreach (var c in t.GetComponents<SRCollectibleAudioWatchV237>()) { Undo.DestroyObjectImmediate(c); count++; }
                foreach (var c in t.GetComponents<SRGoalAudioWatchV237>()) { Undo.DestroyObjectImmediate(c); count++; }
                foreach (var c in t.GetComponents<SRScoobyEffortAudioWatchV237>()) { Undo.DestroyObjectImmediate(c); count++; }
                foreach (var c in t.GetComponents<SRMariaCatchAudioWatchV237>()) { Undo.DestroyObjectImmediate(c); count++; }
                foreach (var c in t.GetComponents<SRChestAudioV237>()) { Undo.DestroyObjectImmediate(c); count++; }
                if (t.name == "SRV237_Interior_Detector") { Undo.DestroyObjectImmediate(t.gameObject); count++; }
            }
            var d = Director(s); if (d) { Undo.DestroyObjectImmediate(d.gameObject); count++; }
            EditorSceneManager.MarkSceneDirty(s);
            report = "REVERSAO V23.7: " + count + " componente(s)/objeto(s) removidos.\nNao foram apagados sons, cenas, MariaAI, Scooby, V23.6 ou animacoes. Salve a cena.";
            Repaint();
        }
        private void Test(string action)
        {
            var d = Director(SceneManager.GetActiveScene()); if (!d) { report = "Diretor V23.7 ausente nesta cena."; Repaint(); return; }
            switch (action)
            {
                case "cookie": d.OnCookieCollected(); break;
                case "ball": d.ballCollected = false; d.OnBallPickedUp(); break;
                case "defeat": d.OnPlayerRespawned(); d.OnCaughtByMaria(); break;
                case "victory": d.OnPlayerRespawned(); d.OnBallDeliveredToHouse(); break;
                case "jump": d.OnJumpEffort(); break;
                case "hang": d.OnHangingMoveEffort(); break;
                case "exit":
                    SRChestAudioV237 exitChest = FindFirstObjectByType<SRChestAudioV237>();
                    if (exitChest) exitChest.SetScoobyInside(false);
                    break;
                case "inside":
                    SRChestAudioV237 chest = FindFirstObjectByType<SRChestAudioV237>();
                    if (chest) { chest.SetScoobyInside(true); chest.CloseLid(false); }
                    else report = "Nao ha bau com sensor. Para testar, instale V23.7 na cena principal.";
                    break;
            }
            Repaint();
        }
    }
}
#endif
