#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using SausageRun3D.MenuV24;

namespace SausageRun3D.MenuV24Editor
{
    public sealed class SRMenuInstallerV24 : EditorWindow
    {
        private const string Base = "Assets/_SausageRun3D/MenuV24";
        private const string ScenePath = Base + "/Scenes/SR_MenuPrincipal_V24.unity";
        private const string BuildBackup = Base + "/Backups/BuildSettings_ANTES_MenuV24.txt";
        private static readonly Color Ink = new Color(.94f,.93f,.84f,1f);
        private static readonly Color Pale = new Color(.94f,.88f,.71f,1f);
        private static readonly Color Muted = new Color(.75f,.82f,.79f,1f);
        private string[] scenes = new string[0];
        private int selected;
        private string report = "Selecione a cena jogavel. O menu sera criado em uma cena NOVA.";
        private Vector2 scroll;
        private Font uiFont;

        [MenuItem("Tools/Sausage Run 3D/Menu/24 - Criar menu principal")]
        private static void Open() { GetWindow<SRMenuInstallerV24>("Sausage Run | Menu V24").minSize = new Vector2(570f, 580f); }

        private void OnEnable() { RefreshScenes(); }
        private void RefreshScenes()
        {
            var scenePaths = AssetDatabase.FindAssets("t:Scene")
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".unity", StringComparison.OrdinalIgnoreCase) && p != ScenePath && p.StartsWith("Assets/"))
                .OrderBy(p => p).ToArray();
            scenes = scenePaths;
            string saved = EditorPrefs.GetString("SausageRun.MenuV24.GameScene", "");
            selected = Array.IndexOf(scenes, saved);
            if (selected < 0)
            {
                selected = Array.FindIndex(scenes, p => p.IndexOf("corrigir_som", StringComparison.OrdinalIgnoreCase) >= 0);
                if (selected < 0) selected = Array.FindIndex(scenes, p => p.IndexOf("corrigir_maria", StringComparison.OrdinalIgnoreCase) >= 0);
                if (selected < 0) selected = Array.FindIndex(scenes, p => p.IndexOf("versaoAtual", StringComparison.OrdinalIgnoreCase) >= 0);
                if (selected < 0) selected = 0;
            }
        }

        private string SelectedPath { get { return selected >= 0 && selected < scenes.Length ? scenes[selected] : ""; } }

        private void OnGUI()
        {
            GUILayout.Space(13);
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | MENU PRINCIPAL V24", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Cria uma cena de menu nova com audio, Jogar, Como jogar, Opcoes, Creditos e Sair. Nao substitui a cena original nem modifica Scooby, Maria, IA, fisica ou Audio V23.", MessageType.Info);
            GUILayout.Space(6);
            EditorGUILayout.LabelField("CENA DO JOGO PARA O BOTAO JOGAR", EditorStyles.boldLabel);
            if (scenes.Length == 0)
                EditorGUILayout.HelpBox("Nenhuma cena .unity foi encontrada em Assets. Salve sua cena principal primeiro.", MessageType.Error);
            else
            {
                string[] labels = scenes.Select(p => Path.GetFileNameWithoutExtension(p) + "  [" + Path.GetDirectoryName(p).Replace('\\','/') + "]").ToArray();
                int current = EditorGUILayout.Popup("Cena de destino", selected, labels);
                if (current != selected)
                {
                    selected = current;
                    EditorPrefs.SetString("SausageRun.MenuV24.GameScene", SelectedPath);
                }
                EditorGUILayout.SelectableLabel(SelectedPath, EditorStyles.textField, GUILayout.Height(20));
            }
            GUILayout.Space(8);
            EditorGUI.BeginDisabledGroup(scenes.Length == 0);
            if (GUILayout.Button("1 - DIAGNOSTICAR ARQUIVOS E CENA", GUILayout.Height(36))) Diagnose();
            if (GUILayout.Button("2 - CRIAR CENA DO MENU (SEM ALTERAR O GAMEPLAY)", GUILayout.Height(39))) SafeExecute(CreateMenuScene);
            EditorGUI.EndDisabledGroup();
            EditorGUI.BeginDisabledGroup(!File.Exists(ScenePath) || scenes.Length == 0);
            if (GUILayout.Button("3 - REGISTRAR MENU + JOGO NO BUILD PROFILES", GUILayout.Height(39))) SafeExecute(RegisterBuildScenes);
            if (GUILayout.Button("4 - ABRIR CENA DO MENU PARA TESTAR", GUILayout.Height(36))) SafeExecute(OpenMenuScene);
            if (GUILayout.Button("5 - VALIDAR CENA, AUDIO, BOTAO JOGAR", GUILayout.Height(36))) ValidateMenu();
            EditorGUI.EndDisabledGroup();
            GUILayout.Space(9);
            if (GUILayout.Button("REVERTER APENAS A ORDEM DAS CENAS (BUILD SETTINGS)", GUILayout.Height(30))) SafeExecute(RestoreBuildScenes);
            EditorGUILayout.HelpBox("Instale 2, depois 3. Antes de apertar Play, abra a cena do menu em 4. O botao Jogar inicia a cena selecionada. O backup de Build Settings fica em MenuV24/Backups.", MessageType.None);
            GUILayout.Space(8);
            EditorGUILayout.LabelField("RELATORIO", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.MinHeight(130));
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static void SafeLog(string message) { Debug.Log("[Menu V24] " + message); }
        private void SafeExecute(Action action)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                report = "Pare o Play Mode antes de modificar cenas ou Build Profiles.";
                Repaint(); return;
            }
            try { action(); }
            catch (Exception ex) { report = "FALHA: " + ex.Message + "\n" + ex; Debug.LogException(ex); }
            Repaint();
        }

        private void Diagnose()
        {
            RefreshSceneNotNeeded();
            string[] images = {"Menu_Fundo_Casa", "Painel", "Botao_Verde", "Botao_Claro", "Botao_Amarelo", "Pata", "Biscoito", "Bola"};
            string[] sounds = {"Menu_Musica_Suave_Original", "Menu_Ambiente_Quintal", "Menu_Hover_Madeira", "Menu_Clique_Madeira", "Menu_Voltar_Madeira", "Menu_Confirmar", "Menu_Abrir_Painel"};
            var missing = new List<string>();
            foreach (string file in images) if (!File.Exists(Base + "/Textures/" + file + ".png")) missing.Add(file + ".png");
            foreach (string file in sounds) if (!File.Exists(Base + "/Audio/" + file + ".wav")) missing.Add(file + ".wav");
            report = "Unity " + Application.unityVersion + "\nCena jogavel: " + SelectedPath +
                "\nMenu ja existe: " + (File.Exists(ScenePath) ? "SIM" : "NAO") +
                "\nArtes: " + (images.Length - missing.Count(x => x.EndsWith(".png"))) + "/8\nAudios: " +
                (sounds.Length - missing.Count(x => x.EndsWith(".wav"))) + "/7" +
                "\nArquivos ausentes: " + (missing.Count == 0 ? "nenhum" : string.Join(", ", missing)) +
                "\nModifica gameplay: NAO\nDependencia: Unity UI (com.unity.ugui)";
        }
        private void RefreshSceneNotNeeded() { if (scenes == null || scenes.Length == 0) RefreshScenes(); }

        private static Sprite S(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(Base + "/Textures/" + name + ".png");
        }
        private static AudioClip A(string name)
        {
            return AssetDatabase.LoadAssetAtPath<AudioClip>(Base + "/Audio/" + name + ".wav");
        }

        private static RectTransform Layout(GameObject go, Transform parent, Vector2 anchor, Vector2 size, Vector2 pos)
        {
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            if (!rt) rt = go.AddComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(.5f,.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            rt.localScale = Vector3.one;
            return rt;
        }
        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(.5f,.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
        private static Image Visual(Transform parent, string name, Sprite graphic, Vector2 anchor, Vector2 size, Vector2 pos, bool sliced, Color color)
        {
            GameObject g = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            Layout(g, parent, anchor, size, pos);
            Image i = g.GetComponent<Image>();
            i.sprite = graphic;
            i.color = color;
            i.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
            i.raycastTarget = false;
            return i;
        }
        private Text Label(Transform parent, string name, string value, int size, Color color, FontStyle style,
            Vector2 anchor, Vector2 dimensions, Vector2 position, TextAnchor align = TextAnchor.MiddleCenter)
        {
            GameObject g = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            Layout(g, parent, anchor, dimensions, position);
            Text txt = g.GetComponent<Text>();
            txt.font = uiFont;
            txt.text = value;
            txt.fontSize = size;
            txt.color = color;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.raycastTarget = false;
            if (style == FontStyle.Bold)
            {
                Shadow sh = g.AddComponent<Shadow>();
                sh.effectColor = new Color(.08f,.15f,.18f,.52f);
                sh.effectDistance = new Vector2(2f,-3f);
            }
            return txt;
        }

        private CanvasGroup Panel(Transform root, string name)
        {
            Image bg = Visual(root, name, S("Painel"), new Vector2(0f,.5f), new Vector2(680,980),
                new Vector2(380,0),true,new Color(1f,1f,1f,.78f));
            CanvasGroup grp = bg.gameObject.AddComponent<CanvasGroup>();
            return grp;
        }

        private Button Button(Transform parent, string name, string title, float y, string icon,
            string skin, SRMenuV24Controller ctl, UnityAction action)
        {
            Image b = Visual(parent, name, S(skin), new Vector2(.5f,.5f), new Vector2(476,85),
                new Vector2(0,y),true,Color.white);
            b.raycastTarget = true;
            Button btn = b.gameObject.AddComponent<Button>();
            btn.targetGraphic = b;
            btn.transition = Selectable.Transition.ColorTint;
            ColorBlock cb = ColorBlock.defaultColorBlock;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1f,1f,1f,1f);
            cb.selectedColor = new Color(1f,.96f,.84f,1f);
            cb.pressedColor = new Color(.85f,.94f,.87f,1f);
            cb.disabledColor = new Color(.6f,.6f,.6f,.5f);
            cb.fadeDuration = .12f;
            btn.colors = cb;
            if (action != null) UnityEventTools.AddPersistentListener(btn.onClick, action);
            var feel = b.gameObject.AddComponent<SRMenuButtonFeelV24>();
            feel.controller = ctl;
            Label(b.transform, "Texto", title, 32,new Color(.16f,.28f,.27f,1f), FontStyle.Bold,
                new Vector2(.5f,.5f),new Vector2(352,74),new Vector2(21,1),TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(icon))
                Visual(b.transform,"Icone_"+icon,S(icon),new Vector2(.5f,.5f),new Vector2(53,53),new Vector2(-183,0),false,Color.white);
            return btn;
        }

        private Slider VolumeSlider(Transform parent, string title, float y, float initial, SRMenuV24Controller ctl,
            UnityAction<float> callback, out Text counter)
        {
            Label(parent,title+"_Rotulo",title,27,Ink,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(420,38),new Vector2(-16,y+43),TextAnchor.MiddleLeft);
            GameObject g = new GameObject(title+"_Slider",typeof(RectTransform),typeof(Slider));
            Layout(g,parent,new Vector2(.5f,.5f),new Vector2(440,44),new Vector2(-8,y-5));
            Image track = Visual(g.transform,"Trilho",S("Botao_Claro"),new Vector2(.5f,.5f),new Vector2(420,13),Vector2.zero,true,new Color(.40f,.52f,.50f,1f));
            track.raycastTarget = true; // Recebe clique no trilho e encaminha ao Slider.
            GameObject fillArea = new GameObject("Fill Area",typeof(RectTransform));
            RectTransform area = Layout(fillArea,g.transform,new Vector2(.5f,.5f),new Vector2(400,12),new Vector2(-2,0));
            Image fill = Visual(area,"Fill",S("Botao_Verde"),new Vector2(.5f,.5f),new Vector2(400,12),Vector2.zero,true,Color.white);
            Stretch(fill.rectTransform);
            fill.raycastTarget = false;
            Image handle = Visual(g.transform,"Handle",S("Bola"),new Vector2(.5f,.5f),new Vector2(35,35),Vector2.zero,false,Color.white);
            handle.raycastTarget = true;
            Slider s = g.GetComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = handle.rectTransform;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.wholeNumbers = false;
            s.SetValueWithoutNotify(initial);
            UnityEventTools.AddPersistentListener(s.onValueChanged,callback);
            counter = Label(parent,title+"_Porcentagem","--",23,Pale,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(70,40),new Vector2(245,y+45),TextAnchor.MiddleCenter);
            return s;
        }

        private Toggle FullscreenToggle(Transform parent, SRMenuV24Controller ctl)
        {
            GameObject go = new GameObject("Tela_Cheia",typeof(RectTransform),typeof(Toggle));
            Layout(go,parent,new Vector2(.5f,.5f),new Vector2(470,60),new Vector2(-5,-203));
            Image square = Visual(go.transform,"Caixa",S("Botao_Claro"),new Vector2(.5f,.5f),new Vector2(40,40),new Vector2(-205,0),true,Color.white);
            square.raycastTarget = true;
            Image check = Visual(square.transform,"Marcado",S("Pata"),new Vector2(.5f,.5f),new Vector2(29,29),Vector2.zero,false,Color.white);
            Label(go.transform,"Texto","Tela cheia",27,Ink,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(260,50),new Vector2(-30,0),TextAnchor.MiddleLeft);
            Toggle t = go.GetComponent<Toggle>();
            t.targetGraphic = square;
            t.graphic = check;
            t.isOn = Screen.fullScreen;
            UnityEventTools.AddPersistentListener(t.onValueChanged,new UnityAction<bool>(ctl.SetFullscreen));
            return t;
        }

        private void ConfigureSpriteImporters()
        {
            string root = Base+"/Textures/";
            foreach (string path in Directory.GetFiles(root,"*.png"))
            {
                string assetPath = path.Replace('\\','/');
                TextureImporter ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null) continue;
                bool changed = ti.textureType != TextureImporterType.Sprite || ti.mipmapEnabled;
                if (ti.textureType != TextureImporterType.Sprite) ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.filterMode = FilterMode.Bilinear;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                if (Path.GetFileName(path).StartsWith("Botao_") || Path.GetFileName(path) == "Painel.png")
                    ti.spriteBorder = new Vector4(27f,23f,27f,23f);
                if (changed || ti.spriteBorder.x == 0) ti.SaveAndReimport();
            }
        }

        private static AudioClip DiscoverExistingAmbient()
        {
            string[] guids = AssetDatabase.FindAssets("Musica_Ambiente t:AudioClip");
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.Contains("AudioV23") && Path.GetFileNameWithoutExtension(path).Equals("Musica_Ambiente", StringComparison.OrdinalIgnoreCase))
                {
                    AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                    if (clip) return clip;
                }
            }
            return null;
        }
        private void CreateMenuScene()
        {
            Diagnose();
            if (File.Exists(ScenePath))
            {
                report = "A cena do menu ja existe. Nao sobrescrevi: " + ScenePath + "\nUse 'Abrir cena' ou altere o destino na cena ja criada.";
                return;
            }
            if (!File.Exists(Base+"/Textures/Menu_Fundo_Casa.png") || !File.Exists(Base+"/Audio/Menu_Confirmar.wav"))
                throw new InvalidOperationException("Arquivos do pacote ausentes. Extraia o ZIP completo no diretorio do projeto.");
            Directory.CreateDirectory(Base+"/Scenes");
            Directory.CreateDirectory(Base+"/Backups");
            AssetDatabase.Refresh();
            ConfigureSpriteImporters();
            AssetDatabase.Refresh();
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null) throw new InvalidOperationException("Fonte interna LegacyRuntime.ttf nao encontrada. Verifique o pacote Unity UI.");
            Scene previousScene = SceneManager.GetActiveScene();
            Scene menuScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(menuScene);
                BuildContents();
                EditorSceneManager.MarkSceneDirty(menuScene);
                if (!EditorSceneManager.SaveScene(menuScene,ScenePath))
                    throw new InvalidOperationException("Unity nao conseguiu salvar a nova cena do menu.");
            }
            finally
            {
                if (previousScene.IsValid() && previousScene.isLoaded) SceneManager.SetActiveScene(previousScene);
                if (menuScene.IsValid() && menuScene.isLoaded) EditorSceneManager.CloseScene(menuScene,true);
            }
            AssetDatabase.Refresh();
            report = "SUCESSO - Cena do menu criada em:\n" + ScenePath +
                "\nCena do jogo configurada: " + SelectedPath +
                "\nProximo passo: 3 - registrar no Build Profiles.\nA cena do gameplay NAO foi modificada.";
            SafeLog(report);
        }

        private void BuildContents()
        {
            GameObject camera = new GameObject("MenuCamera (somente menu)");
            camera.tag = "MainCamera";
            Camera cam = camera.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(.12f,.23f,.26f,1f);
            cam.orthographic = true;
            camera.AddComponent<AudioListener>();
            GameObject root = new GameObject("SAUSAGE RUN | Menu Principal V24");
            SRMenuV24Controller ctl = root.AddComponent<SRMenuV24Controller>();
            ctl.gameplayScenePath = SelectedPath;
            ctl.menuMusic = DiscoverExistingAmbient();
            if (ctl.menuMusic == null) ctl.menuMusic = A("Menu_Musica_Suave_Original");
            ctl.menuAmbience = A("Menu_Ambiente_Quintal");
            ctl.hoverClip = A("Menu_Hover_Madeira");
            ctl.clickClip = A("Menu_Clique_Madeira");
            ctl.confirmClip = A("Menu_Confirmar");
            ctl.backClip = A("Menu_Voltar_Madeira");
            ctl.openPanelClip = A("Menu_Abrir_Painel");
            ctl.musicSource = NewAudio(root.transform,"Musica 2D",ctl.menuMusic);
            ctl.ambienceSource = NewAudio(root.transform,"Ambiente 2D",ctl.menuAmbience);
            ctl.interfaceSource = NewAudio(root.transform,"Interacoes 2D",null);
            GameObject canvasGO = new GameObject("Canvas - Menu V24",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(root.transform,false);
            Canvas canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 20;
            CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920,1080);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = .55f;
            Image backdrop = Visual(canvas.transform,"Fundo | Casa low-poly", S("Menu_Fundo_Casa"),new Vector2(.5f,.5f),new Vector2(1920,1080),Vector2.zero,false,Color.white);
            Stretch(backdrop.rectTransform);
            // Decorations on foreground - subtle motion, no effects in gameplay.
            Image cookie = Visual(canvas.transform,"Biscoito flutuante",S("Biscoito"),new Vector2(.78f,.18f),new Vector2(88,88),Vector2.zero,false,new Color(1,1,1,.92f));
            SRMenuFloatingDecorationV24 floatCookie = cookie.gameObject.AddComponent<SRMenuFloatingDecorationV24>();
            floatCookie.phase = 1.2f;floatCookie.drift = new Vector2(0,11);floatCookie.frequency=.78f;
            ctl.mainPanel = Panel(canvas.transform,"01 | Principal");
            CanvasGroup main = ctl.mainPanel;
            Label(main.transform,"PreTitulo","UMA AVENTURA EM CASA",21,Muted,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(560,43),new Vector2(0,410));
            Label(main.transform,"Logo Linha 1","SAUSAGE",81,Ink,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(560,100),new Vector2(0,314));
            Label(main.transform,"Logo Linha 2","RUN 3D",73,new Color(1f,.72f,.40f,1f),FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(540,90),new Vector2(0,237));
            Label(main.transform,"Subtitulo","Scooby, Maria e uma casa cheia de aventuras!",24,Pale,FontStyle.Normal,new Vector2(.5f,.5f),new Vector2(555,65),new Vector2(0,161));
            ctl.firstButton = Button(main.transform,"JOGAR","JOGAR",65,"Pata","Botao_Verde",ctl,new UnityAction(ctl.StartGame));
            Button(main.transform,"COMO JOGAR","COMO JOGAR",-42,"Biscoito","Botao_Claro",ctl,new UnityAction(ctl.OpenHelp));
            Button(main.transform,"OPCOES","OPÇÕES",-149,"Bola","Botao_Claro",ctl,new UnityAction(ctl.OpenSettings));
            Button(main.transform,"CREDITOS","CRÉDITOS",-256,"Pata","Botao_Claro",ctl,new UnityAction(ctl.OpenCredits));
            Button(main.transform,"SAIR","SAIR",-363,"","Botao_Amarelo",ctl,new UnityAction(ctl.ExitGame));
            ctl.statusLabel = Label(main.transform,"Aviso", "Encontre biscoitos, explore e divirta-se!",21,Muted,FontStyle.Normal,
                new Vector2(.5f,.5f),new Vector2(550,44),new Vector2(0,-450));
            // Settings panel
            ctl.settingsPanel = Panel(canvas.transform,"02 | Opcoes");
            CanvasGroup settings = ctl.settingsPanel;
            Label(settings.transform,"Titulo","OPÇÕES",70,Ink,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(560,95),new Vector2(0,323));
            Label(settings.transform,"Subtitulo","Ajuste os sons do seu jeito",25,Pale,FontStyle.Normal,new Vector2(.5f,.5f),new Vector2(560,45),new Vector2(0,259));
            Text musicPct, sfxPct, masterPct;
            ctl.musicSlider = VolumeSlider(settings.transform,"Música",176,.48f,ctl,new UnityAction<float>(ctl.SetMusicVolume),out musicPct);
            ctl.sfxSlider = VolumeSlider(settings.transform,"Efeitos",62,.78f,ctl,new UnityAction<float>(ctl.SetSfxVolume),out sfxPct);
            ctl.masterSlider = VolumeSlider(settings.transform,"Volume geral",-52,.86f,ctl,new UnityAction<float>(ctl.SetMasterVolume),out masterPct);
            ctl.musicPercent = musicPct;ctl.sfxPercent = sfxPct;ctl.masterPercent = masterPct;
            ctl.fullscreenToggle = FullscreenToggle(settings.transform,ctl);
            Label(settings.transform,"Nota","Música e efeitos: menu. Volume geral: jogo inteiro.",19,Muted,FontStyle.Normal,
                new Vector2(.5f,.5f),new Vector2(540,50),new Vector2(0,-264));
            ctl.backFromSettingsButton = Button(settings.transform,"VOLTAR OPCOES","VOLTAR",-348,"","Botao_Amarelo",ctl,new UnityAction(ctl.BackToMain));
            // How to play panel
            ctl.helpPanel = Panel(canvas.transform,"03 | Como jogar");
            CanvasGroup help = ctl.helpPanel;
            Label(help.transform,"Titulo","COMO JOGAR",64,Ink,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(580,100),new Vector2(0,345));
            Label(help.transform,"Introducao","Ajude Scooby a explorar a casa!",26,Pale,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(550,55),new Vector2(0,268));
            Label(help.transform,"Controles", "W A S D    Mover-se\nESPAÇO    Pular\nCTRL    Agachar enquanto segura\nC    Alternar agachar\nG    Interagir com objetos",29,Ink,FontStyle.Normal,
                new Vector2(.5f,.5f),new Vector2(540,325),new Vector2(0,56),TextAnchor.MiddleCenter);
            Label(help.transform,"Objetivo","Encontre os 5 biscoitos, recupere a bolinha e volte para a casinha. Cuidado com Maria!",24,Pale,FontStyle.Normal,
                new Vector2(.5f,.5f),new Vector2(548,134),new Vector2(0,-177));
            ctl.backFromHelpButton = Button(help.transform,"VOLTAR COMO JOGAR","VOLTAR",-362,"","Botao_Amarelo",ctl,new UnityAction(ctl.BackToMain));
            // Credits panel
            ctl.creditsPanel = Panel(canvas.transform,"04 | Creditos");
            CanvasGroup credits = ctl.creditsPanel;
            Label(credits.transform,"Titulo","CRÉDITOS",70,Ink,FontStyle.Bold,new Vector2(.5f,.5f),new Vector2(565,90),new Vector2(0,335));
            Label(credits.transform,"Texto","SAUSAGE RUN 3D\n\nUma aventura de Scooby e Maria\n\nPersonagens low-poly, exploração,\nesconderijos e biscoitos!\n\nMenu e efeitos originais V24\npara Unity 6.6",29,Pale,FontStyle.Normal,
                new Vector2(.5f,.5f),new Vector2(555,465),new Vector2(0,36));
            ctl.backFromCreditsButton = Button(credits.transform,"VOLTAR CREDITOS","VOLTAR",-362,"","Botao_Amarelo",ctl,new UnityAction(ctl.BackToMain));
            // Overlay: fade and loading panel
            Image fade = Visual(canvas.transform,"Transicao escura",null,new Vector2(.5f,.5f),new Vector2(1920,1080),Vector2.zero,false,Color.black);
            Stretch(fade.rectTransform);
            ctl.fadePanel = fade.gameObject.AddComponent<CanvasGroup>();
            ctl.fadePanel.alpha = 0f;
            ctl.fadePanel.blocksRaycasts = false;
            fade.raycastTarget = false;
            Image loading = Visual(canvas.transform,"Tela carregando",null,new Vector2(.5f,.5f),new Vector2(1920,1080),Vector2.zero,false,new Color(.11f,.20f,.22f,.96f));
            Stretch(loading.rectTransform);
            ctl.loadingPanel = loading.gameObject.AddComponent<CanvasGroup>();
            Label(loading.transform,"Aguarde","CARREGANDO A AVENTURA...",54,Ink,FontStyle.Bold,
                new Vector2(.5f,.5f),new Vector2(1060,95),new Vector2(0,72));
            Image barBg = Visual(loading.transform,"Progresso Fundo",S("Botao_Claro"),new Vector2(.5f,.5f),new Vector2(545,33),new Vector2(0,-45),true,new Color(.27f,.42f,.42f,1f));
            Image fill = Visual(barBg.transform,"Progresso",S("Botao_Verde"),new Vector2(.5f,.5f),new Vector2(545,33),Vector2.zero,true,Color.white);
            Stretch(fill.rectTransform);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;
            ctl.loadingFill = fill;
            ctl.loadingLabel = Label(loading.transform,"Mensagem","Prepare as patinhas!",28,Muted,FontStyle.Normal,
                new Vector2(.5f,.5f),new Vector2(750,65),new Vector2(0,-115));
            Label(canvas.transform,"Rodape","SAUSAGE RUN 3D  •  Menu V24",17,new Color(1,1,1,.7f),FontStyle.Normal,
                new Vector2(1f,0f),new Vector2(360,35),new Vector2(-205,40));
            ctl.settingsPanel.gameObject.SetActive(false);
            ctl.helpPanel.gameObject.SetActive(false);
            ctl.creditsPanel.gameObject.SetActive(false);
            ctl.loadingPanel.gameObject.SetActive(false);
            // UGUI EventSystem supports both input backends without hard dependency on Input System assembly.
            GameObject ev = new GameObject("EventSystem - Menu V24");
            ev.transform.SetParent(root.transform,false);
            ev.AddComponent<EventSystem>();
            Type inputSystemType = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputSystemType != null) ev.AddComponent(inputSystemType);
            else ev.AddComponent<StandaloneInputModule>();
            EditorUtility.SetDirty(ctl);
        }

        private static AudioSource NewAudio(Transform root,string title,AudioClip clip)
        {
            GameObject g = new GameObject(title,typeof(AudioSource));
            g.transform.SetParent(root,false);
            AudioSource a=g.GetComponent<AudioSource>();
            a.playOnAwake=false;
            a.loop=clip!=null;
            a.clip=clip;
            a.spatialBlend=0f;
            return a;
        }

        private void BackupSettingsOnce()
        {
            Directory.CreateDirectory(Base+"/Backups");
            if (File.Exists(BuildBackup)) return;
            File.WriteAllLines(BuildBackup,EditorBuildSettings.scenes.Select(x => (x.enabled ? "1" : "0") + "|" + x.path));
            AssetDatabase.ImportAsset(BuildBackup);
        }
        private void RegisterBuildScenes()
        {
            if (!File.Exists(ScenePath)) throw new InvalidOperationException("Primeiro crie a cena do menu (passo 2).");
            string target = SelectedPath;
            if (target == "" || !File.Exists(target)) throw new InvalidOperationException("Selecione uma cena de gameplay valida.");
            BackupSettingsOnce();
            List<EditorBuildSettingsScene> b = new List<EditorBuildSettingsScene>();
            b.Add(new EditorBuildSettingsScene(ScenePath,true));
            b.Add(new EditorBuildSettingsScene(target,true));
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s.path != ScenePath && s.path != target) b.Add(s);
            EditorBuildSettings.scenes = b.ToArray();
            // If a new scene destination was picked, update the menu (without overwriting geometry).
            UpdateDestinationIfNeeded(target);
            report = "SUCESSO - Menu inicia na primeira cena.\n1. " + ScenePath +
                "\n2. " + target + "\nOutras cenas preservadas.\nBackup da lista anterior: " + BuildBackup;
            SafeLog(report);
        }
        private void UpdateDestinationIfNeeded(string target)
        {
            Scene menu = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !menu.IsValid() || !menu.isLoaded;
            if (openedHere) menu = EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Additive);
            try
            {
                SRMenuV24Controller c = null;
                foreach (var root in menu.GetRootGameObjects())
                {
                    c = root.GetComponentInChildren<SRMenuV24Controller>(true);
                    if (c) break;
                }
                if (c == null) throw new InvalidOperationException("SRMenuV24Controller nao encontrado na cena.");
                if (c.gameplayScenePath != target)
                {
                    c.gameplayScenePath = target;
                    EditorUtility.SetDirty(c);
                    EditorSceneManager.MarkSceneDirty(menu);
                    EditorSceneManager.SaveScene(menu);
                }
            }
            finally { if (openedHere && menu.IsValid() && menu.isLoaded) EditorSceneManager.CloseScene(menu,true); }
        }
        private void OpenMenuScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) { report="Abertura cancelada: salve ou descarte as alteracoes da cena atual.";return; }
            EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
            report = "Menu V24 aberto. Pressione PLAY para testar.\nClique em Jogar para abrir: " + SelectedPath;
        }
        private void ValidateMenu()
        {
            if (!File.Exists(ScenePath)) { report="Cena Menu V24 ainda nao foi criada.";return; }
            string target = SelectedPath;
            var build = EditorBuildSettings.scenes;
            bool menuRegistered = build.Length>0 && build[0].path==ScenePath && build[0].enabled;
            bool gameRegistered = build.Any(x=>x.path==target && x.enabled);
            bool foundMusic = DiscoverExistingAmbient() != null;
            report = "VALIDACAO V24\nMenu: " + (File.Exists(ScenePath)?"CRIADO":"AUSENTE")+
                "\nMenu inicia no Build Profiles: " + (menuRegistered?"SIM":"NAO")+
                "\nCena jogavel incluida: " + (gameRegistered?"SIM":"NAO")+
                "\nMusica ambiente V23 encontrada: " + (foundMusic?"SIM - reutilizada":"NAO - usa tema original incluido")+
                "\nDestino: " + target + "\nJogar: carrega cena por SceneManager.LoadSceneAsync"+
                "\nDependencias: UnityEngine.UI (UGUI) e EventSystem.";
            Debug.Log("[Menu V24] " + report);
        }
        private void RestoreBuildScenes()
        {
            if (!File.Exists(BuildBackup)) { report="Backup de Build Settings nao encontrado. Nada alterado.";return; }
            if (!EditorUtility.DisplayDialog("Reverter Build Profiles", "Restaurar a lista de cenas anterior a V24? A cena do menu e seus arquivos serao PRESERVADOS.","Restaurar","Cancelar"))return;
            var results = new List<EditorBuildSettingsScene>();
            foreach (string line in File.ReadAllLines(BuildBackup))
            {
                int sep = line.IndexOf('|');
                if (sep<0) continue;
                string path = line.Substring(sep+1);
                if (!string.IsNullOrEmpty(path)) results.Add(new EditorBuildSettingsScene(path,line.Substring(0,sep)=="1"));
            }
            EditorBuildSettings.scenes = results.ToArray();
            report="LISTA ANTERIOR RESTAURADA. Arquivos e cena V24 mantidos intactos.";
        }
    }
}
#endif
