#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using UnityEditor;
using UnityEngine;

namespace SausageRun3D.AudioV23.Editor
{
    /// <summary>
    /// Complements only Scooby_Whine, Scooby_Pant and Scooby_Sniff.
    /// Does not touch the scene, controller, existing clips or V23 code.
    /// </summary>
    public sealed class SRAudioMissingDogV232 : EditorWindow
    {
        private const string AudioDir = "Assets/_SausageRun3D/AudioV23/Audio/Scooby";
        private const string Menu = "Tools/Sausage Run 3D/Audio/23.2 - Completar 3 sons do Scooby";

        private sealed class Entry
        {
            internal readonly string Name;
            internal readonly string Label;
            internal readonly string SourcePage;
            internal readonly string License;
            internal readonly bool AI;
            internal readonly string[] Urls;

            internal Entry(string name, string label, string sourcePage, string license,
                bool ai, params string[] urls)
            {
                Name = name;
                Label = label;
                SourcePage = sourcePage;
                License = license;
                AI = ai;
                Urls = urls;
            }
        }

        // Verified pages: see ORIGENS_V23_2.txt (CC0); audio URLs retrieved on user's machine.
        private static readonly Entry[] Entries =
        {
            new Entry("Scooby_Whine", "Choramingo natural",
                "https://freesound.org/people/15GPanskaBokstefflova_Nicola/sounds/461527/",
                "Freesound CC0 1.0; rehosted by vighriday/stay-for-dogs", false,
                "https://raw.githubusercontent.com/vighriday/stay-for-dogs/main/public/test-audio/dog/461527-dog-whining-1-wav.mp3",
                "https://sfxmint.com/dl/dog-whine-05.mp3"),
            new Entry("Scooby_Pant", "Respiracao ofegante",
                "https://sfxmint.com/sounds/dog-panting-05", "SFXMint CC0 1.0 (gerado por IA)", true,
                "https://sfxmint.com/dl/dog-panting-05.mp3",
                "https://sfxmint.com/dl/dog-panting-05.wav"),
            new Entry("Scooby_Sniff", "Farejar",
                "https://sfxmint.com/sounds/dog-sniff-06", "SFXMint CC0 1.0 (gerado por IA)", true,
                "https://sfxmint.com/dl/dog-sniff-06.mp3",
                "https://sfxmint.com/dl/dog-sniff-06.wav")
        };

        private string report = "Esta ferramenta completa apenas os 3 sons ausentes do Scooby. " +
            "Clique em VERIFICAR. Nenhum dos outros 35 arquivos e alterado.";
        private Vector2 scroll;
        private bool allowAIGenerated = false;

        [MenuItem(Menu)]
        private static void OpenWindow()
        {
            var window = GetWindow<SRAudioMissingDogV232>("Audio Scooby V23.2");
            window.minSize = new Vector2(650, 455);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("SAUSAGE RUN 3D | COMPLEMENTO AUDIO V23.2", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Diag. anterior: 35/38. Falta Whine, Pant e Sniff. " +
                "So instala/baixa sons para esses tres eventos. " +
                "Nao mexe em MariaAI, Scooby, animations, cena ou outros audios.", MessageType.Info);
            if (GUILayout.Button("1 - VERIFICAR OS 3 SONS", GUILayout.Height(31))) Verify();
            allowAIGenerated = EditorGUILayout.ToggleLeft(
                "Aceito sons naturalistas de IA para Pant/Sniff (nao sao gravacoes reais)",
                allowAIGenerated);
            if (GUILayout.Button("2 - BAIXAR APENAS ARQUIVOS AUSENTES (CC0)", GUILayout.Height(35))) DownloadMissing();
            EditorGUILayout.Space(7);
            EditorGUILayout.LabelField("Alternativa: importar gravacoes reais CC0 do seu computador", EditorStyles.boldLabel);
            foreach (Entry e in Entries)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(e.Label + (e.AI ? " | fonte online: IA" : " | fonte online: gravacao"), GUILayout.MinWidth(375));
                if (GUILayout.Button("Escolher WAV/OGG/MP3", GUILayout.Width(172))) ImportLocal(e);
                if (GUILayout.Button("Fonte", GUILayout.Width(55))) Application.OpenURL(e.SourcePage);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.Space(5);
            if (GUILayout.Button("3 - REIMPORTAR E VERIFICAR", GUILayout.Height(31)))
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Verify();
            }
            EditorGUILayout.HelpBox(
                "Quando aparecerem 3/3, reabra o Instalador seguro V23, execute " +
                "1 - DIAGNOSTICAR e confirme 38/38 antes de instalar.", MessageType.None);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report, GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }

        private static string Absolute(string assetPath)
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        }

        private static string ExistingAsset(Entry e)
        {
            foreach (string ext in new[] { ".wav", ".ogg", ".mp3" })
            {
                string p = AudioDir + "/" + e.Name + ext;
                if (File.Exists(Absolute(p))) return p;
            }
            return null;
        }

        private static string Extension(string url)
        {
            string ext = Path.GetExtension(new Uri(url).AbsolutePath).ToLowerInvariant();
            return ext == ".wav" || ext == ".ogg" ? ext : ".mp3";
        }

        private static bool ValidAudio(string path)
        {
            if (!File.Exists(path) || new FileInfo(path).Length < 8192) return false;
            byte[] b = new byte[12];
            using (var stream = File.OpenRead(path))
            {
                if (stream.Read(b, 0, b.Length) < b.Length) return false;
            }
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".wav") return b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F' &&
                                      b[8] == 'W' && b[9] == 'A' && b[10] == 'V' && b[11] == 'E';
            if (ext == ".ogg") return b[0] == 'O' && b[1] == 'g' && b[2] == 'g' && b[3] == 'S';
            if (ext == ".mp3") return (b[0] == 'I' && b[1] == 'D' && b[2] == '3') ||
                                      (b[0] == 0xff && (b[1] & 0xe0) == 0xe0);
            return false;
        }

        private void Verify()
        {
            int count = 0;
            var lines = new List<string> { "AUDIO V23.2 - VERIFICACAO DOS 3 SONS" };
            foreach (Entry entry in Entries)
            {
                string asset = ExistingAsset(entry);
                bool ok = asset != null && ValidAudio(Absolute(asset)) &&
                          AssetDatabase.LoadAssetAtPath<AudioClip>(asset) != null;
                if (ok) count++;
                lines.Add((ok ? "OK: " : "FALTA/IMPORTACAO INVALIDA: ") + entry.Name +
                          (asset == null ? "" : " -> " + asset));
            }
            lines.Add("Total: " + count + "/3. Esperado no V23: " + (35 + count) + "/38 " +
                      "(se os outros 35 continuarem associados)." );
            report = string.Join("\n", lines.ToArray());
            Repaint();
        }

        private void DownloadMissing()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                report = "PARE O PLAY MODE ANTES DE BAIXAR OU IMPORTAR.";
                return;
            }
            var lines = new List<string>();
            int installed = 0;
            try
            {
                foreach (Entry e in Entries)
                {
                    if (ExistingAsset(e) != null) { lines.Add("Mantido: " + e.Name); continue; }
                    if (e.AI && !allowAIGenerated)
                    {
                        lines.Add("Nao baixado: " + e.Name + " (IA nao autorizada; importar gravacao manualmente)");
                        continue;
                    }
                    bool downloaded = false;
                    foreach (string url in e.Urls)
                    {
                        string extension = Extension(url);
                        string temp = Path.Combine(Path.GetTempPath(), "sausage_audio_v232_" + e.Name + extension);
                        try
                        {
                            if (File.Exists(temp)) File.Delete(temp);
                            using (var client = new WebClient())
                            {
                                client.Headers[HttpRequestHeader.UserAgent] = "Mozilla/5.0 SausageRun3D-Audio-V23.2";
                                client.Headers[HttpRequestHeader.Accept] = "audio/*,application/octet-stream,*/*";
                                client.DownloadFile(url, temp);
                            }
                            if (!ValidAudio(temp)) throw new IOException("resposta nao e audio valido");
                            string asset = AudioDir + "/" + e.Name + extension;
                            string target = Absolute(asset);
                            Directory.CreateDirectory(Path.GetDirectoryName(target));
                            if (ExistingAsset(e) == null)
                            {
                                File.Copy(temp, target);
                                installed++;
                                lines.Add("BAIXADO: " + e.Name + " | " + e.License + " | " + url);
                            }
                            downloaded = true;
                            break;
                        }
                        catch (Exception error)
                        {
                            lines.Add("Fonte indisponivel para " + e.Name + ": " + error.Message);
                        }
                        finally
                        {
                            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                        }
                    }
                    if (!downloaded) lines.Add("PENDENTE: " + e.Name + " - use importar arquivo local.");
                }
            }
            finally
            {
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            report = "Download concluido. Novos arquivos: " + installed + "\n" +
                     string.Join("\n", lines.ToArray()) + "\n\n";
            AppendVerification();
        }

        private void ImportLocal(Entry entry)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                report = "PARE O PLAY MODE ANTES DE IMPORTAR.";
                return;
            }
            if (ExistingAsset(entry) != null)
            {
                report = "Arquivo ja existe para " + entry.Name + ". Nao foi sobrescrito.";
                return;
            }
            string selected = EditorUtility.OpenFilePanel("Importar " + entry.Name, "", "wav,ogg,mp3");
            if (string.IsNullOrEmpty(selected)) return;
            if (!ValidAudio(selected))
            {
                report = "Arquivo nao e WAV/OGG/MP3 valido ou e muito pequeno: " + selected;
                return;
            }
            string path = AudioDir + "/" + entry.Name + Path.GetExtension(selected).ToLowerInvariant();
            string absolute = Absolute(path);
            Directory.CreateDirectory(Path.GetDirectoryName(absolute));
            if (ExistingAsset(entry) == null) File.Copy(selected, absolute);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            report = "Importado: " + entry.Name + "\nConfirme que voce possui permissao de uso " +
                     "e documente a licenca e origem dessa gravacao.\n";
            AppendVerification();
        }

        private void AppendVerification()
        {
            int count = 0;
            foreach (Entry e in Entries)
            {
                string path = ExistingAsset(e);
                bool ok = path != null && ValidAudio(Absolute(path)) &&
                          AssetDatabase.LoadAssetAtPath<AudioClip>(path) != null;
                if (ok) count++;
                report += (ok ? "OK " : "FALTA ") + e.Name + "\n";
            }
            report += "Total V23.2: " + count + "/3. Execute Diagnostico V23.\n";
            Repaint();
        }
    }
}
#endif
