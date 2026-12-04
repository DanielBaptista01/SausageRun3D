#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using UnityEditor;
using UnityEngine;

namespace SausageRun3D.AudioV23.Editor
{
    /// <summary>One-time acquisition. Imports original CC0 files, never the synthetic AudioV22 waveforms.</summary>
    internal static class SRAudioSourceDownloaderV23
    {
        const string Root = "Assets/_SausageRun3D/AudioV23";
        static readonly string Cache = Path.GetFullPath(Path.Combine(Application.dataPath, "../Library/SausageAudioV23_Cache"));
        static readonly string Bank = Root + "/Biblioteca_CC0";
        static readonly string Audio = Root + "/Audio";

        // Links are taken from the public asset pages identified in ORIGENS_E_LICENCAS.txt.
        static readonly (string key, string file, string url)[] Sources = {
            ("kenney_impact", "kenney_impact-sounds.zip", "https://kenney.nl/media/pages/assets/impact-sounds/87b4ddecda-1677589768/kenney_impact-sounds.zip"),
            ("kenney_rpg", "kenney_rpg-audio.zip", "https://kenney.nl/media/pages/assets/rpg-audio/8e99002d76-1677590336/kenney_rpg-audio.zip"),
            ("bark_mono", "dog_barking_mono.wav", "https://opengameart.org/sites/default/files/dog_barking_mono.wav"),
            ("bark_stereo", "dog%20barking.ogg", "https://opengameart.org/sites/default/files/dog%20barking.ogg"),
            ("growl", "dog-growl.ogg", "https://opengameart.org/sites/default/files/dog-growl.ogg"),
            ("children", "children.wav", "https://opengameart.org/sites/default/files/children.wav"),
            ("breath", "breathing%20tired.wav", "https://opengameart.org/sites/default/files/breathing%20tired.wav"),
            ("dog_whine", "dog-whine-05.wav", "https://sfxmint.com/dl/dog-whine-05.wav"),
            ("dog_pant", "dog-panting-05.wav", "https://sfxmint.com/dl/dog-panting-05.wav"),
            ("dog_sniff", "dog-sniff-06.wav", "https://sfxmint.com/dl/dog-sniff-06.wav"),
            ("music_ambient", "rpg.ogg", "https://opengameart.org/sites/default/files/rpg.ogg"),
            ("music_inspection", "title.wav", "https://opengameart.org/sites/default/files/title.wav"),
            ("music_pulse", "opening_theme.wav", "https://opengameart.org/sites/default/files/opening_theme.wav"),
            ("music_chase", "determined_pursuit_loop.wav", "https://opengameart.org/sites/default/files/determined_pursuit_loop.wav")
        };

        static void Log(List<string> log, string text) { log.Add(text); Debug.Log("[Audio V23] " + text); }
        static string CacheFile(string key) { return Path.Combine(Cache, key + "_" + Path.GetFileName(Sources.First(s=>s.key == key).file)); }
        static bool IsAudioValid(string filename)
        {
            if (!File.Exists(filename) || new FileInfo(filename).Length < 1000) return false;
            byte[] b = new byte[4];
            using (FileStream fs = File.OpenRead(filename)) if (fs.Read(b,0,4) != 4) return false;
            if (filename.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) return b[0]==80 && b[1]==75;
            if (filename.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)) return b[0]==82 && b[1]==73 && b[2]==70 && b[3]==70;
            if (filename.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase)) return b[0]==79 && b[1]==103 && b[2]==103 && b[3]==83;
            return false;
        }
        static string Fetch((string key, string file, string url) src, List<string> log)
        {
            string output = CacheFile(src.key);
            if (IsAudioValid(output)) return output;
            if (File.Exists(output)) File.Delete(output);
            using (WebClient client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 SausageRunAudioV23 UnityEditor";
                client.Headers[HttpRequestHeader.Accept] = "audio/*,application/zip,application/octet-stream,*/*";
                try { client.DownloadFile(src.url, output); }
                catch (Exception e) { Log(log, "FALHOU download " + src.key + ": " + e.Message); return null; }
            }
            if (!IsAudioValid(output)) { try { File.Delete(output); } catch {} Log(log,"Resposta nao era um arquivo valido: " + src.key); return null; }
            Log(log, "Recebido " + src.key + ": " + new FileInfo(output).Length + " bytes");
            return output;
        }
        static void UnpackKenney(string archive, string pack, List<string> log)
        {
            if (String.IsNullOrEmpty(archive)) return;
            string directory = Bank + "/" + pack;
            Directory.CreateDirectory(directory);
            int count = 0;
            using (ZipArchive z = ZipFile.OpenRead(archive))
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    if (!e.FullName.EndsWith(".ogg",StringComparison.OrdinalIgnoreCase)) continue;
                    string name = Path.GetFileName(e.FullName);
                    if (String.IsNullOrEmpty(name)) continue;
                    string output = directory + "/" + name;
                    if (!File.Exists(output)) { using (Stream input=e.Open()) using (Stream dest=File.Create(output)) input.CopyTo(dest); }
                    count++;
                }
            Log(log, "Banco " + pack + ": " + count + " arquivos OGG");
        }
        static void ImportOriginal(string key, List<string> log)
        {
            string from = CacheFile(key);
            if (!IsAudioValid(from)) return;
            string output = Bank + "/" + key + Path.GetExtension(from);
            if (!File.Exists(output)) File.Copy(from,output);
        }
        static List<string> BankFiles()
        {
            if (!Directory.Exists(Bank)) return new List<string>();
            return Directory.GetFiles(Bank,"*",SearchOption.AllDirectories)
                .Where(f=>f.EndsWith(".ogg",StringComparison.OrdinalIgnoreCase) || f.EndsWith(".wav",StringComparison.OrdinalIgnoreCase))
                .OrderBy(x=>x, StringComparer.OrdinalIgnoreCase).ToList();
        }
        static string Pick(List<string> files,string pack,string pattern,int index=0)
        {
            List<string> candidates = files.Where(f=>f.Replace('\\','/').IndexOf("/"+pack+"/",StringComparison.OrdinalIgnoreCase)>=0 &&
                Path.GetFileName(f).IndexOf(pattern,StringComparison.OrdinalIgnoreCase)>=0).ToList();
            if (candidates.Count == 0) return null;
            return candidates[Mathf.Abs(index) % candidates.Count];
        }
        static void CopySlot(string target, string from, List<string> log)
        {
            if (String.IsNullOrEmpty(from) || !File.Exists(from)) { Log(log,"PENDENTE (sem gravacao): " + target); return; }
            string relative = Audio + "/" + target;
            string existing = null;
            foreach (string ext in new[]{".ogg",".wav",".mp3"}) if (File.Exists(relative+ext)) { existing=relative+ext; break; }
            if (existing != null) { Log(log,"Mantido arquivo existente: " + Path.GetFileName(existing)); return; }
            Directory.CreateDirectory(Path.GetDirectoryName(relative));
            string destination=relative+Path.GetExtension(from).ToLowerInvariant();
            File.Copy(from,destination);
        }
        // Creates short, different PCM segments of a CC0 child-voice recording. No synthesized voices.
        static void ChildSegments(List<string> log)
        {
            string childPath = Bank + "/children.wav";
            AudioImporter imp = AssetImporter.GetAtPath(childPath) as AudioImporter;
            if (imp == null) { Log(log,"Sem arquivo children.wav para segmentar"); return; }
            imp.forceToMono = true;
            AudioImporterSampleSettings settings=imp.defaultSampleSettings;
            settings.loadType=AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat=AudioCompressionFormat.PCM;
            imp.defaultSampleSettings=settings;
            imp.SaveAndReimport();
            AudioClip src=AssetDatabase.LoadAssetAtPath<AudioClip>(childPath);
            if (!src) return;
            float[] all=new float[src.samples*src.channels];
            if (!src.GetData(all,0)) { Log(log,"children.wav nao pode ser amostrado; utilize o arquivo inteiro manualmente"); return; }
            string[] targets={"Maria/Maria_Alert","Maria/Maria_Catch","Maria/Maria_Voice_Hmm","Maria/Maria_Voice_Ah","Maria/Maria_Voice_Heh","Maria/Maria_Giggle"};
            int frames = Mathf.Max(1,Mathf.Min(src.samples, Mathf.RoundToInt(src.frequency*1.05f)));
            int blocks=Mathf.Max(1,src.samples/frames);
            var ranked = new List<KeyValuePair<float,int>>();
            for (int b=0; b<blocks;b++)
            {
                int start=b*frames*src.channels; int len=Mathf.Min(frames*src.channels,all.Length-start);
                double power=0; for(int i=0;i<len;i+=4) power+=all[start+i]*all[start+i];
                ranked.Add(new KeyValuePair<float,int>((float)(power / Mathf.Max(1,len/4)),b));
            }
            var chosen=ranked.OrderByDescending(p=>p.Key).Take(Mathf.Min(6, ranked.Count)).Select(p=>p.Value).ToList();
            for(int j=0;j<targets.Length;j++)
            {
                string path=Audio+"/"+targets[j]+".wav";
                if(File.Exists(path) || File.Exists(Path.ChangeExtension(path,"ogg")))continue;
                int block=chosen.Count>0?chosen[j%chosen.Count]:0;
                int start=block*frames*src.channels; int len=Mathf.Min(frames*src.channels,all.Length-start);
                if(len<=0)continue;
                float[] segment=new float[len]; Array.Copy(all,start,segment,0,len);
                int fade=Mathf.Min(len/8,Mathf.RoundToInt(src.frequency*.018f)*src.channels);
                for(int i=0;i<fade;i++){float gain=(float)i/Mathf.Max(1,fade); for(int c=0;c<src.channels;c++){
                    segment[i*src.channels+c]*=gain; segment[len-1-i*src.channels-c]*=gain;
                }}
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                WriteWav(path,segment,src.channels,src.frequency);
            }
            Log(log,"Segmentos de voz CC0 gerados (conteudo deve ser ouvido e aprovado antes de publicar).");
        }
        static void WriteWav(string path,float[] samples,int channels,int rate)
        {
            using (BinaryWriter w = new BinaryWriter(File.Create(path)))
            {
                int size=samples.Length*2;
                w.Write(new char[]{'R','I','F','F'}); w.Write(36+size);
                w.Write(new char[]{'W','A','V','E'});
                w.Write(new char[]{'f','m','t',' '}); w.Write(16); w.Write((short)1);
                w.Write((short)channels); w.Write(rate); w.Write(rate*channels*2); w.Write((short)(channels*2));w.Write((short)16);
                w.Write(new char[]{'d','a','t','a'}); w.Write(size);
                foreach(float sample in samples)w.Write((short)Mathf.RoundToInt(Mathf.Clamp(sample,-.999f,.999f)*32767f));
            }
        }
        public static string DownloadAndPrepare()
        {
            List<string> log=new List<string>{"AUDIO NATURAL V23 — ORIGENS CC0","Audios V22 nao sao reutilizados."};
            Directory.CreateDirectory(Cache); Directory.CreateDirectory(Bank); Directory.CreateDirectory(Audio);
            try
            {
                for (int i=0;i<Sources.Length;i++)
                {
                    var src=Sources[i];
                    if(EditorUtility.DisplayCancelableProgressBar("Audio natural V23", "Baixando " + src.key + " ("+(i+1)+"/"+Sources.Length+")", (float)i/Sources.Length))
                    { Log(log,"Download cancelado. Arquivos validos anteriores preservados."); break; }
                    string from=Fetch(src,log);
                    if(src.key=="kenney_impact") UnpackKenney(from,"kenney_impact",log);
                    else if(src.key=="kenney_rpg") UnpackKenney(from,"kenney_rpg",log);
                    else if(from != null) ImportOriginal(src.key,log);
                }
                EditorUtility.DisplayProgressBar("Audio V23","Preparando 34 efeitos e 4 musicas",.98f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                List<string> files=BankFiles();
                for (int i=1;i<=3;i++)
                {
                    CopySlot("Maria/Maria_Walk_"+i,Pick(files,"kenney_impact","footstep_concrete_",i-1),log);
                    CopySlot("Maria/Maria_Run_"+i,Pick(files,"kenney_impact","footstep_concrete_",i+2),log);
                    CopySlot("Scooby/Scooby_Walk_"+i,Pick(files,"kenney_impact","footstep_carpet_",i-1),log);
                    CopySlot("Scooby/Scooby_Run_"+i,Pick(files,"kenney_impact","footstep_carpet_",i+2),log);
                }
                // An action has its own slot and is played by movement/Animation Event hooks.
                CopySlot("Maria/Maria_Crouch",Pick(files,"kenney_impact","footstep_carpet_",1),log);
                CopySlot("Maria/Maria_Jump",Pick(files,"kenney_impact","footstep_wood_",3)??Pick(files,"kenney_impact","footstep_concrete_",5),log);
                CopySlot("Maria/Maria_Search_Sniff",File.Exists(Bank+"/breath.wav")?Bank+"/breath.wav":null,log);
                ChildSegments(log);
                CopySlot("Scooby/Scooby_Bark_1",Bank+"/bark_mono.wav",log);
                CopySlot("Scooby/Scooby_Bark_2",Bank+"/bark_stereo.ogg",log);
                CopySlot("Scooby/Scooby_Bark_3",Bank+"/bark_mono.wav",log);
                CopySlot("Scooby/Scooby_Growl_1",Bank+"/growl.ogg",log);
                CopySlot("Scooby/Scooby_Growl_2",Bank+"/growl.ogg",log);
                CopySlot("Scooby/Scooby_Whine",Bank+"/dog_whine.wav",log);
                CopySlot("Scooby/Scooby_Pant",Bank+"/dog_pant.wav",log);
                CopySlot("Scooby/Scooby_Sniff",Bank+"/dog_sniff.wav",log);
                CopySlot("Scooby/Scooby_Jump",Pick(files,"kenney_impact","footstep_wood_",2)??Pick(files,"kenney_impact","footstep_carpet_",2),log);
                CopySlot("Scooby/Scooby_Land",Pick(files,"kenney_impact","impact_wood_",1)??Pick(files,"kenney_impact","footstep_carpet_",3),log);
                CopySlot("Scooby/Scooby_Crouch",Pick(files,"kenney_impact","footstep_carpet_",4),log);
                CopySlot("Scooby/Scooby_Bite",Pick(files,"kenney_impact","impact_wood_",3)??Pick(files,"kenney_impact","footstep_wood_",4),log);
                CopySlot("Scooby/Scooby_Hang",Pick(files,"kenney_rpg","cloth",0)??Pick(files,"kenney_impact","impact_wood_",5)??Pick(files,"kenney_impact","footstep_carpet_",6),log);
                CopySlot("Music/Musica_Ambiente",Bank+"/music_ambient.ogg",log);
                CopySlot("Music/Musica_Inspecao",Bank+"/music_inspection.wav",log);
                CopySlot("Music/Musica_Inspecao_Pulso",Bank+"/music_pulse.wav",log);
                CopySlot("Music/Musica_Perseguicao",Bank+"/music_chase.wav",log);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Log(log,"Preparacao concluida; use o diagnostico V23 antes de instalar.");
            }
            catch(Exception e){ Log(log,"ERRO: "+e); }
            finally {EditorUtility.ClearProgressBar();}
            return string.Join("\n",log.ToArray());
        }
    }
}
#endif
