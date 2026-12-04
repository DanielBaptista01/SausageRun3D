#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SausageRun3D.MenuV24;

namespace SausageRun3D.MenuV241Editor
{
    /// <summary>
    /// V24.1 upgrades the ALREADY CREATED V24 menu scene. Does not recreate the gameplay
    /// or change Build Profiles, models, animations or music. Backup before any edit.
    /// </summary>
    public sealed class SRMenuV241Updater : EditorWindow
    {
        private const string Base = "Assets/_SausageRun3D/MenuV24";
        private const string ScenePath = Base + "/Scenes/SR_MenuPrincipal_V24.unity";
        private const string BackupPath = Base + "/Backups/SR_MenuPrincipal_V24_ANTES_V241.unity";
        private const string NewBackground = Base + "/Textures/Menu_Fundo_V241.png";
        private const string MenuName = "Sausage Run | Menu V24.1";
        private string report = "Execute Diagnosticar antes de atualizar o menu V24.";
        private Vector2 scroll;

        [MenuItem("Tools/Sausage Run 3D/Menu/24.1 - Corrigir layout, historia e tela cheia")]
        private static void Open()
        {
            SRMenuV241Updater w = GetWindow<SRMenuV241Updater>(MenuName);
            w.minSize = new Vector2(590f, 490f);
        }

        private void OnGUI()
        {
            GUILayout.Space(12);
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | MENU V24.1", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Atualiza SOMENTE a cena SR_MenuPrincipal_V24: fundo com Scooby/Maria em destaque, " +
                "letras contrastantes, controles alinhados, Historia e carregamento legivel. " +
                "Tela cheia: maximiza Game no Editor, modo janela/tela cheia no build.", MessageType.Info);
            GUILayout.Space(8);
            if (GUILayout.Button("1 - DIAGNOSTICAR MENU EXISTENTE", GUILayout.Height(38))) Diagnose();
            if (GUILayout.Button("2 - BACKUP + APLICAR CORRECOES V24.1", GUILayout.Height(43))) Safe(ApplyUpdate);
            if (GUILayout.Button("3 - ABRIR MENU CORRIGIDO", GUILayout.Height(37))) Safe(OpenMenu);
            if (GUILayout.Button("4 - VALIDAR CORRECOES", GUILayout.Height(38))) Validate();
            GUILayout.Space(5);
            if (GUILayout.Button("REVERTER CENA DO MENU V24 (backup)", GUILayout.Height(30))) Safe(RevertScene);
            EditorGUILayout.HelpBox(
                "IMPORTANTE: salve a cena do menu antes de aplicar. Nenhuma cena de gameplay ou " +
                "configuracao do Build Profiles sera alterada. A imagem antiga continua no projeto.", MessageType.None);
            GUILayout.Space(8);
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MinHeight(170f));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private void Safe(Action op)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                report = "Pare o Play Mode antes de alterar cenas.";
                return;
            }
            try { op(); }
            catch (Exception ex)
            {
                report = "ERRO: " + ex.Message + "\nA cena original ficou preservada no backup (caso criado).";
                Debug.LogException(ex);
            }
            Repaint();
        }

        private void Diagnose()
        {
            string result = "Unity: " + Application.unityVersion;
            result += "\nCena V24: " + (File.Exists(ScenePath) ? "ENCONTRADA" : "AUSENTE");
            result += "\nNova ilustracao Scooby/Maria: " + (File.Exists(NewBackground) ? "ENCONTRADA" : "AUSENTE");
            result += "\nBackup anterior: " + (File.Exists(BackupPath) ? "SIM" : "NAO");
            result += "\nController V24: " + (AssetDatabase.LoadAssetAtPath<MonoScript>(Base + "/Scripts/SRMenuV24Controller.cs") ? "ENCONTRADO" : "AUSENTE");
            result += "\nCena de gameplay: NAO SERA MODIFICADA";
            if (!File.Exists(ScenePath)) result += "\nCrie primeiro a cena pelo instalador V24 original.";
            report = result;
            Repaint();
        }

        private static Transform Find(Transform parent, string name)
        {
            if (!parent) return null;
            Transform[] all = parent.GetComponentsInChildren<Transform>(true);
            foreach (Transform t in all)
                if (t.name == name) return t;
            return null;
        }

        private static Text FindText(Transform root, string name)
        {
            Transform t = Find(root, name);
            return t ? t.GetComponent<Text>() : null;
        }

        private static void SetText(Text t, string value, int size, Color color)
        {
            if (!t) return;
            t.text = value;
            t.fontSize = size;
            t.color = color;
            t.resizeTextForBestFit = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
        }

        private static void Place(RectTransform rect, Vector2 size, Vector2 pos)
        {
            if (!rect) return;
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
            rect.pivot = new Vector2(.5f, .5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = pos;
        }

        private static RectTransform AddRect(string title, Transform parent, Vector2 size, Vector2 position)
        {
            GameObject o = new GameObject(title, typeof(RectTransform));
            o.transform.SetParent(parent, false);
            RectTransform rect = (RectTransform)o.transform;
            Place(rect, size, position);
            return rect;
        }

        private static Text AddText(Transform parent, string title, string value, Font font, int size,
            Vector2 dimensions, Vector2 pos, TextAnchor anchor, Color color, bool bold)
        {
            GameObject o = new GameObject(title, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            o.transform.SetParent(parent, false);
            RectTransform r = (RectTransform)o.transform;
            Place(r, dimensions, pos);
            Text t = o.GetComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.text = value;
            t.alignment = anchor;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.lineSpacing = 1.05f;
            return t;
        }

        private static void ContrastText(Transform root)
        {
            if (!root) return;
            Text[] all = root.GetComponentsInChildren<Text>(true);
            Color cream = new Color(.99f, .96f, .85f, 1f);
            Color light = new Color(.89f, .94f, .88f, 1f);
            Color buttonInk = new Color(.13f, .22f, .22f, 1f);
            foreach (Text text in all)
            {
                if (!text) continue;
                bool inButton = text.transform.parent != null && text.transform.parent.GetComponent<Button>() != null;
                text.color = inButton ? buttonInk : (text.name == "Subtitulo" || text.name == "Nota" ? light : cream);
                text.raycastTarget = false;
                text.resizeTextForBestFit = false;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                if (inButton)
                {
                    text.fontSize = 34;
                    text.fontStyle = FontStyle.Bold;
                }
            }
        }

        private static void PatchPanel(CanvasGroup grp)
        {
            if (!grp) return;
            Image i = grp.GetComponent<Image>();
            if (i) i.color = new Color(1f, 1f, 1f, .96f);
        }

        private static void PatchHelp(CanvasGroup help, Font font)
        {
            if (!help) throw new InvalidOperationException("Painel Como jogar nao encontrado.");
            Text old = FindText(help.transform, "Controles");
            if (old) old.gameObject.SetActive(false);
            Transform oldLayout = Find(help.transform, "Controles Alinhados V24.1");
            if (oldLayout) UnityEngine.Object.DestroyImmediate(oldLayout.gameObject);
            RectTransform rows = AddRect("Controles Alinhados V24.1", help.transform, new Vector2(570, 370), new Vector2(0, 4));
            string[] keys = {"W A S D", "ESPAÇO", "CTRL", "C", "G"};
            string[] actions = {"Mover-se", "Pular", "Agachar enquanto segura", "Alternar agachamento", "Interagir com objetos"};
            Color keyFill = new Color(.22f, .37f, .35f, .96f);
            Color keyText = new Color(.99f, .96f, .86f, 1f);
            Color text = new Color(.99f, .95f, .83f, 1f);
            for (int i = 0; i < keys.Length; i++)
            {
                float y = 138f - i * 70f;
                RectTransform bg = AddRect("Tecla Fundo " + (i+1), rows, new Vector2(182, 56), new Vector2(-184f, y));
                bg.gameObject.AddComponent<CanvasRenderer>();
                Image img = bg.gameObject.AddComponent<Image>();
                img.color = keyFill;
                img.raycastTarget = false;
                AddText(bg, "Tecla", keys[i], font, 26, new Vector2(180, 52), Vector2.zero,
                    TextAnchor.MiddleCenter, keyText, true);
                AddText(rows, "Acao " + (i+1), actions[i], font, 26, new Vector2(348, 60),
                    new Vector2(132f, y), TextAnchor.MiddleLeft, text, false);
            }
            SetText(FindText(help.transform, "Titulo"), "COMO JOGAR", 65, text);
            SetText(FindText(help.transform, "Introducao"), "Ajude Scooby a explorar a casa!", 27, text);
            Text goal = FindText(help.transform, "Objetivo");
            SetText(goal, "Encontre os 5 biscoitos, pegue a bolinha e volte à casinha. Cuidado com Maria!", 25, text);
            if (goal) Place(goal.rectTransform, new Vector2(550, 108), new Vector2(0, -232));
        }

        private static void PatchStory(SRMenuV24Controller c, Font font)
        {
            // Keep the serialized 'creditsPanel' reference intact to avoid broken UnityEvents.
            if (!c.creditsPanel) throw new InvalidOperationException("Painel Creditos V24 nao encontrado.");
            c.creditsPanel.gameObject.name = "04 | Historia";
            SetText(FindText(c.creditsPanel.transform, "Titulo"), "HISTÓRIA", 70,
                new Color(.99f, .96f, .85f, 1f));
            Text story = FindText(c.creditsPanel.transform, "Texto");
            if (!story)
                story = AddText(c.creditsPanel.transform, "Texto", "", font, 25, new Vector2(555, 520),
                    new Vector2(0, 22), TextAnchor.MiddleCenter, Color.white, false);
            SetText(story,
                "Scooby vive em uma casa cheia de brinquedos, cantinhos secretos e aventuras!\n\n" +
                "Mas Maria está por perto e pode encontrá-lo a qualquer momento.\n\n" +
                "Explore a casa, junte os 5 biscoitos, esconda-se quando for preciso " +
                "e descubra onde está a bolinha.\n\n" +
                "Depois, leve a bolinha até a casinha do Scooby para vencer!",
                25, new Color(.99f, .96f, .85f, 1f));
            Place(story.rectTransform, new Vector2(554, 502), new Vector2(0, 18));
            story.alignment = TextAnchor.MiddleCenter;
            story.lineSpacing = 1.15f;
            story.fontStyle = FontStyle.Normal;
            if (c.backFromCreditsButton) c.backFromCreditsButton.gameObject.name = "VOLTAR HISTORIA";
            if (!c.mainPanel) return;
            Transform buttonTransform = Find(c.mainPanel.transform, "CREDITOS");
            if (!buttonTransform) buttonTransform = Find(c.mainPanel.transform, "HISTORIA");
            if (buttonTransform)
            {
                buttonTransform.name = "HISTORIA";
                SetText(FindText(buttonTransform, "Texto"), "HISTÓRIA", 34, new Color(.13f,.22f,.22f,1f));
                Transform icon = Find(buttonTransform, "Icone_Pata");
                if (icon)
                {
                    Image img = icon.GetComponent<Image>();
                    Sprite newSprite = AssetDatabase.LoadAssetAtPath<Sprite>(Base + "/Textures/Biscoito.png");
                    if (img && newSprite) img.sprite = newSprite;
                }
            }
        }

        private static void PatchLoading(SRMenuV24Controller c)
        {
            if (!c.loadingPanel) throw new InvalidOperationException("Painel de carregamento nao encontrado.");
            Image bg = c.loadingPanel.GetComponent<Image>();
            if (bg) bg.color = new Color(.085f, .17f, .19f, .995f);
            Text title = FindText(c.loadingPanel.transform, "Aguarde");
            SetText(title, "CARREGANDO A AVENTURA...", 61, new Color(1f, .97f, .87f, 1f));
            if (title) Place(title.rectTransform, new Vector2(1240, 106), new Vector2(0, 100));
            SetText(c.loadingLabel, "Preparando a aventura...", 33, new Color(.99f,.94f,.81f,1f));
            if (c.loadingLabel) Place(c.loadingLabel.rectTransform, new Vector2(970, 76), new Vector2(0, -124));
            Transform bar = Find(c.loadingPanel.transform, "Progresso Fundo");
            if (bar) Place((RectTransform)bar, new Vector2(630, 36), new Vector2(0, -30));
            Transform fill = bar ? Find(bar, "Progresso") : null;
            if (fill) Place((RectTransform)fill, new Vector2(630, 36), Vector2.zero);
        }

        private static void PatchFullscreen(SRMenuV24Controller c)
        {
            if (!c.fullscreenToggle) throw new InvalidOperationException("Toggle Tela Cheia nao encontrado.");
            GameObject toggleGO = c.fullscreenToggle.gameObject;
            if (!toggleGO.GetComponent<CanvasRenderer>()) toggleGO.AddComponent<CanvasRenderer>();
            Image area = toggleGO.GetComponent<Image>();
            if (!area) area = toggleGO.AddComponent<Image>();
            area.sprite = null;
            area.color = new Color(1f, 1f, 1f, 0f);
            area.raycastTarget = true; // Clicking on the label also reaches the Toggle.
            RectTransform rt = toggleGO.transform as RectTransform;
            if (rt) Place(rt, new Vector2(510, 64), new Vector2(0, -200));
            Text label = FindText(toggleGO.transform, "Texto");
            SetText(label, "Tela cheia", 27, new Color(.99f,.96f,.86f,1f));
        }

        private void ApplyUpdate()
        {
            if (!File.Exists(ScenePath)) throw new InvalidOperationException("Cena V24 nao existe. Crie o menu V24 primeiro.");
            if (!File.Exists(NewBackground)) throw new InvalidOperationException("Imagem V24.1 nao encontrada. Extraia o ZIP completo.");
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool loaded = scene.IsValid() && scene.isLoaded;
            if (loaded && scene.isDirty)
                throw new InvalidOperationException("Salve primeiro a cena do menu com Ctrl+S antes de atualizar.");
            Directory.CreateDirectory(Base + "/Backups");
            if (!File.Exists(BackupPath))
            {
                File.Copy(ScenePath, BackupPath, false);
                AssetDatabase.ImportAsset(BackupPath);
            }
            AssetDatabase.ImportAsset(NewBackground, ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(NewBackground) as TextureImporter;
            if (importer == null) throw new InvalidOperationException("Nao foi possivel obter o importador PNG V24.1.");
            if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled ||
                importer.textureCompression != TextureImporterCompression.Uncompressed)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.filterMode = FilterMode.Bilinear;
                importer.SaveAndReimport();
            }
            Sprite picture = AssetDatabase.LoadAssetAtPath<Sprite>(NewBackground);
            if (!picture) throw new InvalidOperationException("Unity nao importou a ilustracao como Sprite.");
            bool openedHere = false;
            if (!loaded)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }
            try
            {
                SRMenuV24Controller ctl = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    ctl = root.GetComponentInChildren<SRMenuV24Controller>(true);
                    if (ctl) break;
                }
                if (!ctl) throw new InvalidOperationException("SRMenuV24Controller nao encontrado na cena.");
                Canvas canvas = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    canvas = root.GetComponentInChildren<Canvas>(true);
                    if (canvas) break;
                }
                if (!canvas) throw new InvalidOperationException("Canvas do menu V24 nao encontrado.");
                Transform backdrop = Find(canvas.transform, "Fundo | Casa low-poly");
                if (!backdrop) throw new InvalidOperationException("Fundo V24 esperado nao encontrado.");
                Image bg = backdrop.GetComponent<Image>();
                if (!bg) throw new InvalidOperationException("Imagem de fundo do menu nao encontrada.");
                bg.sprite = picture;
                bg.color = Color.white;
                bg.type = Image.Type.Simple;
                // New illustration is centered on the right: Scooby and Maria both visible.
                bg.preserveAspect = false;
                bg.raycastTarget = false;
                canvas.pixelPerfect = true;
                Transform deco = Find(canvas.transform, "Biscoito flutuante");
                if (deco) deco.gameObject.SetActive(false); // Background already contains treats.

                PatchPanel(ctl.mainPanel);
                PatchPanel(ctl.settingsPanel);
                PatchPanel(ctl.helpPanel);
                PatchPanel(ctl.creditsPanel);
                ContrastText(canvas.transform);
                Font font = null;
                Text title = ctl.mainPanel ? FindText(ctl.mainPanel.transform,"Logo Linha 1") : null;
                if (title) font = title.font;
                if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (!font) throw new InvalidOperationException("Fonte UI V24 nao encontrada.");
                PatchHelp(ctl.helpPanel, font);
                PatchStory(ctl, font);
                PatchFullscreen(ctl);
                PatchLoading(ctl);
                if (ctl.mainPanel)
                {
                    SetText(FindText(ctl.mainPanel.transform,"PreTitulo"),"UMA AVENTURA EM CASA",23,new Color(.90f,.95f,.86f,1f));
                    SetText(FindText(ctl.mainPanel.transform,"Logo Linha 1"),"SAUSAGE",84,new Color(1f,.96f,.85f,1f));
                    SetText(FindText(ctl.mainPanel.transform,"Logo Linha 2"),"RUN 3D",76,new Color(1f,.75f,.41f,1f));
                    SetText(FindText(ctl.mainPanel.transform,"Subtitulo"),"Scooby, Maria e uma casa cheia de aventuras!",25,new Color(.98f,.93f,.78f,1f));
                    SetText(ctl.statusLabel,"Encontre 5 biscoitos e resgate a bolinha!",22,new Color(.92f,.95f,.88f,1f));
                }
                if (ctl.settingsPanel)
                    SetText(FindText(ctl.settingsPanel.transform,"Nota"),
                        "No Editor, tela cheia maximiza a aba Game. No jogo, ocupa a tela.",18,
                        new Color(.92f,.95f,.87f,1f));
                Text footer = FindText(canvas.transform, "Rodape");
                if (footer) footer.text = "SAUSAGE RUN 3D • MENU V24.1";
                EditorUtility.SetDirty(ctl);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new InvalidOperationException("Nao foi possivel salvar a cena V24.1.");
                report = "SUCESSO - Menu atualizado V24.1.\n" +
                    "Backup: " + BackupPath + "\n" +
                    "Scooby e Maria reposicionados no novo fundo.\n" +
                    "Contraste reforcado; carregamento legivel; controles em colunas.\n" +
                    "Creditos substituido por HISTORIA.\n" +
                    "Tela cheia: clicar em qualquer ponto da linha; maximiza Game no Editor.\n" +
                    "Cena jogavel e Build Profiles preservados.\n" +
                    "Abra a cena do menu para testar no Play.";
                Debug.Log("[Menu V24.1] " + report);
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private void OpenMenu()
        {
            if (!File.Exists(ScenePath)) throw new InvalidOperationException("Cena V24 nao encontrada.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                report = "Abertura cancelada. Cenas atuais preservadas.";
                return;
            }
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            report = "Menu V24.1 aberto. Pressione Play e teste as 5 opcoes, Historia, controles, " +
                "carregamento e tela cheia (no Editor maximiza Game).";
        }

        private void Validate()
        {
            if (!File.Exists(ScenePath)) { report = "Menu V24 nao existe."; return; }
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !(scene.IsValid() && scene.isLoaded);
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                SRMenuV24Controller controller = null;
                Canvas canvas = null;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (!controller) controller = root.GetComponentInChildren<SRMenuV24Controller>(true);
                    if (!canvas) canvas = root.GetComponentInChildren<Canvas>(true);
                }
                if (!controller || !canvas) { report = "Menu incompleto: Controller ou Canvas ausente."; return; }
                bool background = false;
                Transform imgTransform = Find(canvas.transform, "Fundo | Casa low-poly");
                Image image = imgTransform ? imgTransform.GetComponent<Image>() : null;
                if (image && image.sprite) background = image.sprite.name == "Menu_Fundo_V241";
                bool story = Find(canvas.transform, "HISTORIA") != null && Find(canvas.transform, "04 | Historia") != null;
                bool controls = controller.helpPanel && Find(controller.helpPanel.transform, "Controles Alinhados V24.1") != null;
                bool fullscreen = controller.fullscreenToggle && controller.fullscreenToggle.GetComponent<Image>() != null;
                bool loading = controller.loadingPanel && controller.loadingLabel && controller.loadingFill;
                report = "VALIDACAO V24.1\nNovo fundo Scooby/Maria: " + (background ? "OK" : "PENDENTE") +
                    "\nHistoria substitui Creditos: " + (story ? "OK" : "PENDENTE") +
                    "\nTeclas alinhadas em colunas: " + (controls ? "OK" : "PENDENTE") +
                    "\nArea clicavel Tela cheia: " + (fullscreen ? "OK" : "PENDENTE") +
                    "\nTela de carregamento: " + (loading ? "OK" : "PENDENTE") +
                    "\nCena do jogo: " + controller.gameplayScenePath +
                    "\nLembre: confirme a funcionalidade da tela cheia no Play e no build.";
            }
            finally
            {
                if (openedHere && scene.IsValid() && scene.isLoaded)
                    EditorSceneManager.CloseScene(scene, true);
            }
        }

        private void RevertScene()
        {
            if (!File.Exists(BackupPath)) { report = "Backup V24 anterior nao existe."; return; }
            Scene loaded = SceneManager.GetSceneByPath(ScenePath);
            if (loaded.IsValid() && loaded.isLoaded)
            {
                report = "Abra primeiro uma outra cena (gameplay), fechando o menu, e tente reverter novamente.";
                return;
            }
            if (!EditorUtility.DisplayDialog("Restaurar Menu V24", "Restaurar o menu anterior a V24.1? A imagem V24.1 e seus scripts nao serao apagados.",
                "Restaurar", "Cancelar")) return;
            File.Copy(BackupPath, ScenePath, true);
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            report = "Cena V24 antiga restaurada do backup. As cenas de gameplay permaneceram intactas.";
        }
    }
}
#endif
