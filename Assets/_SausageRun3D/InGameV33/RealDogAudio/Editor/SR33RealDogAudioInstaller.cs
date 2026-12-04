#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV31;

/// <summary>
/// Replaces the V31 synthesized bowl sounds with user supplied REAL dog recordings.
/// The audio samples are copied from a REAL source clip; this script does not synthesize sounds.
/// Existing V31 inputs, healing, HUD, bowl meshes, and the original ScoobyVida remain unchanged.
/// </summary>
public sealed class SR33RealDogAudioInstaller : EditorWindow
{
    private const string Root = "Assets/_SausageRun3D/InGameV33/RealDogAudio";
    private const string Originals = Root + "/ImportedRecordings";
    private const string Crops = Root + "/GameClips";
    private const string Backups = Root + "/SceneBackups";

    private const string OldSynthWaterSha = "6a39410dc3785b75a8a35bd8b1ee68fee759a030283d230557f3857d958892c9";
    private const string OldSynthFoodSha  = "d94e6d7266eb1f16541b3ca37b1a79b0b22b5381201353ec80117f7c4f9839f8";

    private AudioClip foodRecording;
    private AudioClip waterRecording;
    private float foodStart = 0f;
    private float waterStart = 0f;
    private float clipSeconds = 3.4f;
    private bool acknowledgeWaterBreed = false;
    private SR31Bowl food;
    private SR31Bowl water;
    private string report = "Use gravações reais em WAV, OGG ou MP3. Este ZIP não inclui nem gera sons artificiais.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/33 - Trocar sons sintetizados por gravacoes reais")]
    public static void Open() { GetWindow<SR33RealDogAudioInstaller>("Scooby Audio Real V33"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | AUDIO REAL DOS POTES V33", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Substitui APENAS os sons da ração e água. Nenhum áudio é gerado por IA, síntese, oscilador ou algoritmo.\n"+
            "É necessária uma gravação real de cada ação. A cura e G continuam exatamente como V31/V32.", MessageType.Info);

        EditorGUILayout.Space(5);
        EditorGUILayout.LabelField("1. Fonte REAL: COMENDO RAÇÃO (dachshund comprovado)", EditorStyles.boldLabel);
        if (GUILayout.Button("Abrir Freesound: Soul Food 4.wav - dachshund Soul [CC BY 4.0]", GUILayout.Height(28)))
            Application.OpenURL("https://freesound.org/people/delphidebrain/sounds/234161/");
        foodRecording = (AudioClip)EditorGUILayout.ObjectField("Gravação de ração", foodRecording, typeof(AudioClip), false);
        if (GUILayout.Button("Importar gravação REAL de comida do computador")) ImportAudio(true);
        foodStart = Mathf.Max(0f, EditorGUILayout.FloatField("Início do trecho de ração (s)", foodStart));

        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("2. Fonte REAL: BEBENDO ÁGUA (raça não confirmada)", EditorStyles.boldLabel);
        if (GUILayout.Button("Abrir Freesound: Dog Drinking Water [CC0]", GUILayout.Height(28)))
            Application.OpenURL("https://freesound.org/people/Ivana___/sounds/832571/");
        waterRecording = (AudioClip)EditorGUILayout.ObjectField("Gravação de água", waterRecording, typeof(AudioClip), false);
        if (GUILayout.Button("Importar gravação REAL de água do computador")) ImportAudio(false);
        waterStart = Mathf.Max(0f, EditorGUILayout.FloatField("Início do trecho de água (s)", waterStart));
        acknowledgeWaterBreed = EditorGUILayout.ToggleLeft("Confirmo que a gravação de água é real (a raça pode não ser dachshund)", acknowledgeWaterBreed);

        EditorGUILayout.Space(6);
        clipSeconds = EditorGUILayout.Slider("Duração de cada trecho (s)", clipSeconds, 1.2f, 7.0f);
        EditorGUILayout.HelpBox("Para a ração, o arquivo original tem 1m56s. Escolha um trecho em que ele esteja realmente mastigando. " +
            "O instalador recorta somente amostras reais e faz fade de 15 ms nas pontas; não inventa nem imita sons.", MessageType.None);
        food = (SR31Bowl)EditorGUILayout.ObjectField("Pote ração V31", food, typeof(SR31Bowl), true);
        water = (SR31Bowl)EditorGUILayout.ObjectField("Pote água V31", water, typeof(SR31Bowl), true);
        EditorGUILayout.Space(6);
        if (GUILayout.Button("1 - DIAGNOSTICAR CLIPES E POTES", GUILayout.Height(33))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR SOM REAL", GUILayout.Height(39))) Install();
        if (GUILayout.Button("3 - VALIDAR AS REFERÊNCIAS DA CENA", GUILayout.Height(33))) Diagnose();
        EditorGUILayout.Space(6);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static void EnsureDir(string assetDir)
    {
        Directory.CreateDirectory(assetDir);
    }

    private void ImportAudio(bool isFood)
    {
        string chosen = EditorUtility.OpenFilePanel("Selecionar gravação autêntica do cachorro", "", "");
        if (string.IsNullOrEmpty(chosen)) return;
        string extension = Path.GetExtension(chosen).ToLowerInvariant();
        if (extension != ".wav" && extension != ".ogg" && extension != ".mp3")
        { report = "Arquivo inválido: selecione um áudio WAV, OGG ou MP3."; return; }
        if (IsOldSyntheticFile(chosen))
        { report = "BLOQUEADO: o arquivo é idêntico ao som artificial antigo da V31."; return; }
        EnsureDir(Originals);
        string assetPath = AssetDatabase.GenerateUniqueAssetPath(Originals + "/" +
            (isFood ? "GRAVACAO_REAL_RACAO_" : "GRAVACAO_REAL_AGUA_") + Path.GetFileName(chosen));
        File.Copy(chosen, assetPath);
        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        if (!clip)
        { report = "Falha ao importar. Verifique se o arquivo de áudio pode ser lido no Unity."; return; }
        if (isFood) foodRecording = clip; else waterRecording = clip;
        report = "Gravação importada: " + assetPath + " (" + clip.length.ToString("F2") + "s)";
    }

    private static string Sha256File(string file)
    {
        using (SHA256 sha = SHA256.Create())
        using (FileStream fs = File.OpenRead(file))
            return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
    }

    private static bool IsOldSyntheticFile(string absolutePath)
    {
        if (!File.Exists(absolutePath)) return false;
        string hash = Sha256File(absolutePath);
        return hash == OldSynthWaterSha || hash == OldSynthFoodSha;
    }

    private static bool IsLegacySynthetic(AudioClip clip)
    {
        if (!clip) return false;
        string path = AssetDatabase.GetAssetPath(clip);
        if (string.IsNullOrEmpty(path)) return true;
        string filename = Path.GetFileName(path);
        if (filename == "SR31_Scooby_BebendoAgua.wav" || filename == "SR31_Scooby_ComendoRacao.wav") return true;
        return IsOldSyntheticFile(path);
    }

    private void Resolve()
    {
        if (food && water) return;
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (SR31Bowl bowl in root.GetComponentsInChildren<SR31Bowl>(true))
            {
                if (!bowl || bowl.gameObject.scene != scene) continue;
                if (bowl.kind == SR31BowlKind.Food && !food) food = bowl;
                if (bowl.kind == SR31BowlKind.Water && !water) water = bowl;
            }
    }

    private static string ClipInfo(AudioClip clip)
    {
        if (!clip) return "NÃO ATRIBUÍDO";
        return clip.name + " | " + clip.length.ToString("F2") + "s | " + clip.frequency + "Hz | " +
            clip.channels + " canais | " + (IsLegacySynthetic(clip) ? "ARTIFICIAL V31 - BLOQUEADO" : "Não corresponde ao sintético V31");
    }

    private void Diagnose()
    {
        Resolve();
        StringBuilder b = new StringBuilder();
        b.AppendLine("DIAGNÓSTICO GRAVAÇÕES REAIS V33 - CENA: " + SceneManager.GetActiveScene().name);
        b.AppendLine("Pote ração: " + (food ? food.name : "NÃO ENCONTRADO"));
        b.AppendLine("Pote água: " + (water ? water.name : "NÃO ENCONTRADO"));
        b.AppendLine("SOM Ração atual: " + (food ? ClipInfo(food.useSound) : "n/a"));
        b.AppendLine("SOM Água atual: " + (water ? ClipInfo(water.useSound) : "n/a"));
        b.AppendLine("GRAVAÇÃO ração a instalar: " + ClipInfo(foodRecording));
        b.AppendLine("GRAVAÇÃO água a instalar: " + ClipInfo(waterRecording));
        b.AppendLine("Raça da gravação de água: NÃO VERIFICADA, a não ser que o usuário tenha gravação própria.");
        b.AppendLine("Comida do Dachshund Soul: autoria delphidebrain; CC BY 4.0 exige crédito no jogo.");
        b.AppendLine("Nenhum script de vida, tecla G, HUD, física ou potes é alterado.");
        report = b.ToString();
    }

    private static void PrepareReading(AudioClip source)
    {
        string path = AssetDatabase.GetAssetPath(source);
        AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
        if (!importer) throw new InvalidOperationException("A gravação deve ser um AudioClip importado como asset.");
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (settings.loadType != AudioClipLoadType.DecompressOnLoad ||
            settings.compressionFormat != AudioCompressionFormat.PCM)
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = AudioCompressionFormat.PCM;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }
    }

    // Creates a WAV from ORIGINAL source PCM samples; no synthesis, pitch shifting or procedural noise.
    private static AudioClip CreateExcerpt(AudioClip source, float at, float duration, string target)
    {
        if (!source) throw new InvalidOperationException("Gravação original ausente");
        // Never rewrite import settings of an unrelated source asset. Work on
        // a private copy for decoding, leaving all existing sounds untouched.
        string sourcePath = AssetDatabase.GetAssetPath(source);
        if (!sourcePath.StartsWith(Originals + "/", StringComparison.Ordinal))
        {
            EnsureDir(Originals);
            string privateCopy = AssetDatabase.GenerateUniqueAssetPath(Originals + "/" + Path.GetFileName(sourcePath));
            if (!AssetDatabase.CopyAsset(sourcePath, privateCopy))
                throw new IOException("Nao foi possivel copiar gravacao original: " + sourcePath);
            source = AssetDatabase.LoadAssetAtPath<AudioClip>(privateCopy);
            if (!source) throw new IOException("Copia da gravacao original nao importou: " + privateCopy);
        }
        PrepareReading(source);
        source = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GetAssetPath(source));
        if (!source.LoadAudioData()) throw new InvalidOperationException("Falha em LoadAudioData da gravação");
        if (source.frequency <= 0 || source.samples <= 0 || source.channels < 1)
            throw new InvalidOperationException("Fonte WAV/OGG/MP3 não contém amostras válidas");
        int first = Mathf.RoundToInt(Mathf.Max(0f, at) * source.frequency);
        if (first >= source.samples - source.frequency / 2)
            throw new InvalidOperationException("O início do trecho ultrapassa a duração da gravação: " + source.name);
        int frames = Mathf.Min(Mathf.CeilToInt(duration * source.frequency), source.samples - first);
        if (frames < source.frequency / 2)
            throw new InvalidOperationException("Trecho curto demais: " + source.name);
        int channels = source.channels;
        float[] samples = new float[frames * channels];
        if (!source.GetData(samples, first))
            throw new InvalidOperationException("GetData falhou. Confira áudio original e configurações de importação: " + source.name);
        int fadeFrames = Mathf.Max(1, Mathf.RoundToInt(.015f * source.frequency));
        EnsureDir(Crops);
        using (var stream = new FileStream(target, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(stream))
        {
            int dataSize = samples.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + dataSize);
            w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt "));
            w.Write(16); // PCM fmt chunk size
            w.Write((short)1); // PCM
            w.Write((short)channels);
            w.Write(source.frequency);
            w.Write(source.frequency * channels * 2);
            w.Write((short)(channels * 2));
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(dataSize);
            for (int frame = 0; frame < frames; frame++)
            {
                float fade = Mathf.Min(1f,
                    Mathf.Min((frame + 1f) / fadeFrames, (frames - frame) / (float)fadeFrames));
                for (int channel = 0; channel < channels; channel++)
                {
                    float v = Mathf.Clamp(samples[frame * channels + channel] * fade, -1f, 1f);
                    w.Write((short)Mathf.RoundToInt(v * 32767f));
                }
            }
        }
        AssetDatabase.ImportAsset(target, ImportAssetOptions.ForceSynchronousImport);
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(target);
        if (!clip) throw new IOException("Arquivo recortado não importou corretamente: " + target);
        return clip;
    }

    private void Install()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        { report = "Pare o Play antes de instalar."; return; }
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        { report = "Abra e salve a CENA JOGÁVEL antes de instalar."; return; }
        Resolve();
        if (!food || !water || food.kind != SR31BowlKind.Food || water.kind != SR31BowlKind.Water)
        { report = "Instalação bloqueada: ambos os potes com SR31Bowl são necessários. Rode a V31/V32 antes."; return; }
        if (!foodRecording || !waterRecording || IsLegacySynthetic(foodRecording) || IsLegacySynthetic(waterRecording))
        { report = "Instalação bloqueada: selecione DUAS gravações reais. Os WAV sintetizados da V31 são rejeitados."; return; }
        if (!acknowledgeWaterBreed)
        { report = "Assinale a confirmação de gravação REAL de água. Não é correto afirmar que a raça é dachshund sem prova."; return; }
        if (foodRecording == waterRecording)
        { report = "Escolha arquivos distintos: comer e beber devem ter gravações independentes."; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        try
        {
            EnsureDir(Backups);
            string backup = AssetDatabase.GenerateUniqueAssetPath(Backups + "/" +
                Path.GetFileNameWithoutExtension(scene.path) + "_ANTES_V33_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".unity");
            File.Copy(scene.path, backup);
            AssetDatabase.ImportAsset(backup);
            AudioClip foodClip = CreateExcerpt(foodRecording, foodStart, clipSeconds, Crops + "/SR33_Scooby_Racao_GRAVACAO_REAL.wav");
            AudioClip waterClip = CreateExcerpt(waterRecording, waterStart, clipSeconds, Crops + "/SR33_Scooby_Agua_GRAVACAO_REAL.wav");
            Assign(food, foodClip);
            Assign(water, waterClip);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            report = "SUCESSO: áudio REAL V33 aplicado em " + scene.name + "\n" +
                "Ração: " + ClipInfo(foodClip) + "\nÁgua: " + ClipInfo(waterClip) + "\n"+
                "Backup: " + backup + "\n"+
                "Ambos os potes continuam com G, cura, HUD e reaproveitamento; teste em Play.\n"+
                "Licença da gravação Soul Food 4: CC BY 4.0; inclua crédito delphidebrain no jogo.";
        }
        catch (Exception ex)
        {
            report = "FALHA: " + ex.Message + "\nNenhum som sintético novo foi criado. " +
                "Se a cena foi alterada, restaure a cópia anterior e revise o áudio de origem.";
            Debug.LogException(ex);
        }
    }

    private static void Assign(SR31Bowl bowl, AudioClip clip)
    {
        Undo.RecordObject(bowl, "Trocar som sintetizado por gravação real V33");
        bowl.useSound = clip;
        bowl.soundVolume = .85f;
        AudioSource source = bowl.soundSource ? bowl.soundSource : bowl.GetComponent<AudioSource>();
        if (!source) source = Undo.AddComponent<AudioSource>(bowl.gameObject);
        Undo.RecordObject(source, "Configurar reprodução 3D de gravação real V33");
        source.playOnAwake = false;
        source.loop = false;
        source.clip = null; // SR31Bowl.TryConsume usa PlayOneShot(bowl.useSound).
        source.spatialBlend = .75f;
        source.minDistance = .65f;
        source.maxDistance = 8f;
        source.rolloffMode = AudioRolloffMode.Linear;
        bowl.soundSource = source;
        EditorUtility.SetDirty(source);
        EditorUtility.SetDirty(bowl);
    }
}
#endif
