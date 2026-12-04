#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using UnityEditor;
using UnityEngine;

namespace SausageRun3D.AudioV23.Editor
{
    // Complements the V23 audio bank without touching the original V23 scripts,
    // scene, Character controllers, AI, or animation system.
    public sealed class SRAudioMissingFixV231 : EditorWindow
    {
        const string Base = "Assets/_SausageRun3D/AudioV23/Audio/";
        const string Mirror = "https://raw.githubusercontent.com/receptron/mulmocast-media/main/soundeffects/kenney/";
        const string Impact = Mirror + "impact-sounds/";
        const string Rpg = Mirror + "rpg-audio/";

        struct Item
        {
            public string target, url, source;
            public Item(string t,string u,string s){target=t;url=u;source=s;}
        }
        static readonly Item[] Items = {
            new Item("Maria/Maria_Walk_1",Impact+"footstep_concrete_000.ogg","Kenney Impact Sounds CC0"),
            new Item("Maria/Maria_Walk_2",Impact+"footstep_concrete_001.ogg","Kenney Impact Sounds CC0"),
            new Item("Maria/Maria_Walk_3",Impact+"footstep_concrete_003.ogg","Kenney Impact Sounds CC0"),
            new Item("Maria/Maria_Run_1",Impact+"footstep_concrete_002.ogg","Kenney Impact Sounds CC0"),
            new Item("Maria/Maria_Run_2",Impact+"footstep_concrete_004.ogg","Kenney Impact Sounds CC0"),
            new Item("Maria/Maria_Run_3",Rpg+"footstep01.ogg","Kenney RPG Audio CC0"),
            new Item("Maria/Maria_Jump",Impact+"footstep_wood_003.ogg","Kenney Impact Sounds CC0: takeoff accent"),
            new Item("Maria/Maria_Crouch",Rpg+"cloth2.ogg","Kenney RPG Audio CC0: clothing movement"),
            new Item("Scooby/Scooby_Walk_1",Impact+"footstep_carpet_000.ogg","Kenney Impact Sounds CC0"),
            new Item("Scooby/Scooby_Walk_2",Impact+"footstep_carpet_001.ogg","Kenney Impact Sounds CC0"),
            new Item("Scooby/Scooby_Walk_3",Impact+"footstep_carpet_003.ogg","Kenney Impact Sounds CC0"),
            new Item("Scooby/Scooby_Run_1",Impact+"footstep_carpet_002.ogg","Kenney Impact Sounds CC0"),
            new Item("Scooby/Scooby_Run_2",Impact+"footstep_carpet_004.ogg","Kenney Impact Sounds CC0"),
            new Item("Scooby/Scooby_Run_3",Rpg+"footstep05.ogg","Kenney RPG Audio CC0"),
            new Item("Scooby/Scooby_Jump",Impact+"footstep_wood_002.ogg","Kenney Impact Sounds CC0: takeoff accent"),
            new Item("Scooby/Scooby_Land",Impact+"impactSoft_heavy_001.ogg","Kenney Impact Sounds CC0: soft landing"),
            new Item("Scooby/Scooby_Crouch",Rpg+"cloth1.ogg","Kenney RPG Audio CC0: contact"),
            new Item("Scooby/Scooby_Bite",Rpg+"chop.ogg","Kenney RPG Audio CC0: bite impact substitute; audit listening"),
            new Item("Scooby/Scooby_Hang",Rpg+"clothBelt.ogg","Kenney RPG Audio CC0: fabric tension; audit listening")
        };
        static readonly string[] NaturalMissing = {"Scooby/Scooby_Whine", "Scooby/Scooby_Pant", "Scooby/Scooby_Sniff"};
        Vector2 scroll;
        string report="Execute 'Verificar' antes de importar. Esta ferramenta so complementa arquivos ausentes.";

        [MenuItem("Tools/Sausage Run 3D/Audio/23.1 - Corrigir 22 sons ausentes")]
        static void Open(){GetWindow<SRAudioMissingFixV231>("Audio V23.1").minSize=new Vector2(610,420);}
        void OnGUI()
        {
            EditorGUILayout.HelpBox("Patch seguro V23.1. Importa 19 sons de foley CC0 que faltam. Os 3 sons de vocalizacao canina precisam de arquivos naturalistas autenticos. Nenhum recurso existente sera sobrescrito.",MessageType.Info);
            if(GUILayout.Button("1 - VERIFICAR ARQUIVOS ATUAIS",GUILayout.Height(34))) Verify();
            if(GUILayout.Button("2 - BAIXAR SOMENTE FOLEY CC0 AUSENTE (19)",GUILayout.Height(40))) DownloadMissing();
            if(GUILayout.Button("3 - REIMPORTAR E VERIFICAR",GUILayout.Height(34))){AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);Verify();}
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Para os 3 efeitos de cachorro: importe arquivos WAV/OGG de origem e licenca verificadas nos nomes abaixo.",EditorStyles.wordWrappedLabel);
            foreach(string s in NaturalMissing) EditorGUILayout.SelectableLabel(Base+s+".wav  (ou .ogg)",GUILayout.Height(19));
            EditorGUILayout.Space();
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.TextArea(report,GUILayout.ExpandHeight(true));
            EditorGUILayout.EndScrollView();
        }
        static bool Existing(string stem)
        {
            return File.Exists(Base+stem+".ogg") || File.Exists(Base+stem+".wav") || File.Exists(Base+stem+".mp3");
        }
        static bool IsOgg(string path)
        {
            if (!File.Exists(path) || new FileInfo(path).Length<1000) return false;
            using (FileStream f=File.OpenRead(path))
            {
                byte[] h=new byte[4];
                return f.Read(h,0,4)==4 && h[0]==79 && h[1]==103 && h[2]==103 && h[3]==83;
            }
        }
        void Verify()
        {
            int have=0; var missing=new List<string>();
            foreach(Item x in Items){if(Existing(x.target))have++;else missing.Add(x.target);}
            foreach(string s in NaturalMissing){if(Existing(s))have++;else missing.Add(s);}
            report="Complemento V23.1: "+have+"/22 sons presentes.\n";
            report+="Nao altera os outros 16 ja vinculados no V23.\n";
            foreach(string s in missing)report+="FALTA: "+s+"\n";
            report+="\nDepois execute novamente o Diagnostico Audio V23. O resultado ideal e 38/38.\n";
            Repaint();
        }
        void DownloadMissing()
        {
            int ok=0,failed=0,already=0;
            var lines=new List<string>();
            try
            {
                for(int i=0;i<Items.Length;i++)
                {
                    Item a=Items[i];
                    if(Existing(a.target)){already++;continue;}
                    if(EditorUtility.DisplayCancelableProgressBar("Audio V23.1", "Baixando "+a.target, (float)i/Items.Length))break;
                    string path=Base+a.target+".ogg";
                    string dir=Path.GetDirectoryName(path);
                    if(!Directory.Exists(dir))Directory.CreateDirectory(dir);
                    string temp=path+".download";
                    try
                    {
                        // Downloads are assets from the same Kenney CC0 sets listed in V23 license notes.
                        using(WebClient wc=new WebClient())
                        {
                            wc.Headers[HttpRequestHeader.UserAgent]="SausageRun3D Audio V23.1 Unity Editor";
                            wc.DownloadFile(a.url,temp);
                        }
                        if(!IsOgg(temp))throw new IOException("Resposta nao e OGG valido");
                        if(!Existing(a.target)){File.Move(temp,path);ok++;lines.Add("OK "+a.target+" | "+a.source);}
                    }
                    catch(Exception e){failed++;lines.Add("ERRO "+a.target+": "+e.Message);}
                    finally{if(File.Exists(temp))File.Delete(temp);}
                }
            }
            finally{EditorUtility.ClearProgressBar();AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);}
            report="Baixados: "+ok+" | ja existentes: "+already+" | falhas: "+failed+"\n"+string.Join("\n",lines.ToArray())+"\n\n";
            report+="Os tres sons Whine, Pant, Sniff NAO foram substituidos por arquivos falsos.\n";
            VerifyAppend();
        }
        void VerifyAppend()
        {
            int have=0;var missing=new List<string>();
            foreach(Item x in Items){if(Existing(x.target))have++;else missing.Add(x.target);}
            foreach(string s in NaturalMissing){if(Existing(s))have++;else missing.Add(s);}
            report+="\nResultado: "+have+"/22. Faltando:\n"+string.Join("\n",missing.ToArray());Repaint();
        }
    }
}
#endif
