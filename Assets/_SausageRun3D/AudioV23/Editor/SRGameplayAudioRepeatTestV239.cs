#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using SausageRun3D.AudioV23;

namespace SausageRun3D.AudioV23.Editor
{
    // Ferramenta de TESTE: nao modifica objetos nem instala componentes.
    public sealed class SRGameplayAudioRepeatTestV239 : EditorWindow
    {
        private string report = "Entre em Play para conferir que cada efeito toca em duas chamadas sucessivas.";
        private string scheduledEvent;
        private double scheduledAt;
        private int counterBefore;
        private SRGameplaySfxV238 scheduledDirector;
        private bool scheduled;

        [MenuItem("Tools/Sausage Run 3D/Audio/23.9 - Testar repeticao de eventos")]
        public static void Open()
        {
            var window = GetWindow<SRGameplayAudioRepeatTestV239>("Audio | Repetir V23.9");
            window.minSize = new Vector2(540f, 330f);
            window.Show();
        }
        private void OnEnable() { EditorApplication.update += OnEditorUpdate; }
        private void OnDisable() { EditorApplication.update -= OnEditorUpdate; }
        private static SRGameplaySfxV238 Director()
        {
            return Object.FindFirstObjectByType<SRGameplaySfxV238>();
        }
        private static int Count(SRGameplaySfxV238 s, string kind)
        {
            switch (kind)
            {
                case "biscoito": return s.cookiesPlayed;
                case "bolinha": return s.ballsPlayed;
                case "derrota": return s.defeatsPlayed;
                case "vitoria": return s.victoriesPlayed;
                default: return 0;
            }
        }
        private static void Fire(SRGameplaySfxV238 s, string kind)
        {
            switch (kind)
            {
                case "biscoito": s.CookieCollected(); break;
                case "bolinha": s.BallPickedUp(); break;
                case "derrota": s.CaughtByMaria(); break;
                case "vitoria": s.VictoryConfirmed(); break;
            }
        }
        private void StartDoubleTest(string kind)
        {
            SRGameplaySfxV238 s = Director();
            if (!EditorApplication.isPlaying || !s)
            {
                report = "PLAY requerido e diretor SR_Audio_Eventos_V238 ativo na cena.";
                Repaint();
                return;
            }
            scheduledDirector = s;
            scheduledEvent = kind;
            counterBefore = Count(s, kind);
            s.PlayerRespawned(); // A rotina de teste zera somente o debounce.
            Fire(s, kind);
            scheduledAt = EditorApplication.timeSinceStartup + .75;
            scheduled = true;
            report = "Teste " + kind + ": primeira chamada realizada; segunda agendada apos 0,75 s. Este teste nao simula uma coleta REAL.";
            Repaint();
        }
        private void OnEditorUpdate()
        {
            if (!scheduled) return;
            if (EditorApplication.timeSinceStartup < scheduledAt) return;
            scheduled = false;
            if (!EditorApplication.isPlaying || !scheduledDirector)
            {
                report = "Teste interrompido: saiu do Play ou diretor foi destruido.";
            }
            else
            {
                Fire(scheduledDirector, scheduledEvent);
                int delta = Count(scheduledDirector, scheduledEvent) - counterBefore;
                report = "TESTE " + scheduledEvent + " | reproducoes registradas: " + delta + "/2.\n" +
                         (delta == 2 ? "OK: duas chamadas separadas reproduziram o som." :
                         "FALHA: verifique AudioSource ativo, clip atribuido, volume e Console.");
            }
            Repaint();
        }
        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | AUDIO V23.9: REPETICAO", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Testa cada efeito duas vezes, separadas por 0,75 segundo. Nao altera IA, cena, itens ou pontuacao. O teste verifica SOM, nao o evento real.", MessageType.Info);
            SRGameplaySfxV238 s = Director();
            EditorGUILayout.LabelField("Diretor V23.8 presente: " + (s ? "SIM" : "NAO"));
            if (s)
            {
                EditorGUILayout.LabelField("WAV: biscoito " + (s.cookieSound ? "OK" : "FALTA") +
                    " | bolinha " + (s.ballSound ? "OK" : "FALTA") +
                    " | derrota " + (s.defeatSound ? "OK" : "FALTA") +
                    " | vitoria " + (s.victorySound ? "OK" : "FALTA"));
                EditorGUILayout.LabelField("Reproducoes desde Play: biscoito " + s.cookiesPlayed +
                    " | bolinha " + s.ballsPlayed + " | derrota " + s.defeatsPlayed + " | vitoria " + s.victoriesPlayed);
            }
            EditorGUI.BeginDisabledGroup(!EditorApplication.isPlaying || !s || scheduled);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("BISCOITO 2x", GUILayout.Height(38))) StartDoubleTest("biscoito");
                if (GUILayout.Button("BOLINHA 2x", GUILayout.Height(38))) StartDoubleTest("bolinha");
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("DERROTA 2x", GUILayout.Height(38))) StartDoubleTest("derrota");
                if (GUILayout.Button("VITORIA 2x", GUILayout.Height(38))) StartDoubleTest("vitoria");
            }
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(report, MessageType.None);
            EditorGUILayout.HelpBox("Se o teste tocar 2/2 mas uma acao real nao tocar, o gameplay nao notificou o audio. Use SRAudioSignalsV238 depois da confirmacao real da acao (veja o LEIA_PRIMEIRO).", MessageType.Warning);
        }
    }
}
#endif
