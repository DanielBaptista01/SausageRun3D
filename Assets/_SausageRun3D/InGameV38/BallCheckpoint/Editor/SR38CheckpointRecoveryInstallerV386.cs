#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV38;

/// <summary>
/// Correcao restrita ao checkpoint V38 existente: preserva colocacao,
/// missao, HUDs, vitoria original e arquivos .meta.
/// </summary>
public sealed class SR38CheckpointRecoveryInstallerV386 : EditorWindow
{
    private const string Backups = "Assets/_SausageRun3D/InGameV38/BallCheckpoint/SceneBackups";
    private SR38VictoryBeacon marker;
    private SR38BallHUD hud;
    private MonoBehaviour originalBall;
    private MonoBehaviour originalVictory;
    private Transform scooby;
    private string report = "Abra e salve a cena jogavel; pare o Play; execute DIAGNOSTICAR.";
    private Vector2 scroll;
    private bool showRuntimeTest;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/38.6 - Recuperar checkpoint e corrigir CHEGADA")]
    private static void ShowWindow()
    {
        GetWindow<SR38CheckpointRecoveryInstallerV386>("Checkpoint V38.6");
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | CHECKPOINT V38.6", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Restaura a seta apos coletar a bolinha; elimina o desaparecimento por proximidade " +
            "e orienta CHEGADA no sentido da camera, sem espelhamento. Nao cria uma nova vitoria.",
            MessageType.Info);
        marker = (SR38VictoryBeacon)EditorGUILayout.ObjectField("Checkpoint V38",marker,typeof(SR38VictoryBeacon),true);
        hud = (SR38BallHUD)EditorGUILayout.ObjectField("HUD da bolinha",hud,typeof(SR38BallHUD),true);
        originalBall = (MonoBehaviour)EditorGUILayout.ObjectField("BolinhaColetavel",originalBall,typeof(MonoBehaviour),true);
        originalVictory = (MonoBehaviour)EditorGUILayout.ObjectField("Objetivo de vitoria",originalVictory,typeof(MonoBehaviour),true);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby",scooby,typeof(Transform),true);
        GUILayout.Space(6);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA E COLETA",GUILayout.Height(36))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + RECUPERAR CHECKPOINT V38.6",GUILayout.Height(40))) Repair();
        if (GUILayout.Button("3 - VALIDAR EM PLAY",GUILayout.Height(34))) Validate();
        if (GUILayout.Button("4 - LOCALIZAR CHECKPOINT NA SCENE",GUILayout.Height(32))) Locate();
        if (EditorApplication.isPlaying)
        {
            showRuntimeTest=EditorGUILayout.ToggleLeft("Mostrar teste isolado de visibilidade (nao simula coleta real)",showRuntimeTest);
            if (showRuntimeTest)
            {
                if (GUILayout.Button("TESTE: mostrar SOMENTE o marco visual",GUILayout.Height(26)))
                {
                    Resolve();
                    if(marker) marker.SetBallAcquired(true);
                    report = "Teste visual temporario: marcador ligado manualmente. Nao representa coleta nem vitoria; reinicie o Play para limpar.";
                }
                if (GUILayout.Button("TESTE: esconder marco visual",GUILayout.Height(26)))
                {
                    Resolve();
                    if(marker) marker.SetBallAcquired(false);
                    report="Teste visual desligado. O evento original de coleta continua intacto.";
                }
            }
        }
        EditorGUILayout.HelpBox(
            "O marcador fica INVISIVEL antes da coleta. O contador 5/5 refere-se aos biscoitos, " +
            "nao confirma por si so a posse da bolinha. O script original e a unica fonte da vitoria.",
            MessageType.None);
        EditorGUILayout.LabelField("RELATORIO",EditorStyles.boldLabel);
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report,GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<Transform> AllSceneTransforms()
    {
        Scene s=SceneManager.GetActiveScene();
        if (!s.IsValid() || !s.isLoaded) yield break;
        foreach(GameObject root in s.GetRootGameObjects())
            foreach(Transform t in root.GetComponentsInChildren<Transform>(true))
                if(t) yield return t;
    }

    private static MonoBehaviour FindMonoByTypeName(string name)
    {
        foreach(Transform t in AllSceneTransforms())
            foreach(MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
                if(mb && mb.GetType().Name==name) return mb;
        return null;
    }

    private static Transform FindByName(string name)
    {
        foreach(Transform t in AllSceneTransforms())
            if(t.name==name) return t;
        return null;
    }

    private void Resolve()
    {
        if(!marker)
            foreach(Transform t in AllSceneTransforms())
            {
                SR38VictoryBeacon b=t.GetComponent<SR38VictoryBeacon>();
                if(b) {marker=b;break;}
            }
        if(!hud)
            foreach(Transform t in AllSceneTransforms())
            {
                SR38BallHUD h=t.GetComponent<SR38BallHUD>();
                if(h) {hud=h;break;}
            }
        if(!scooby) scooby=FindByName("Scooby");
        if(!originalBall) originalBall=FindMonoByTypeName("BolinhaColetavel");
        if(!originalVictory) originalVictory=FindMonoByTypeName("CasinhaScoobyObjetivo");
        if(!originalVictory) originalVictory=FindMonoByTypeName("SR38D_CasinhaObjetivo");
    }

    private static string NameOf(UnityEngine.Object obj) {return obj?obj.name:"AUSENTE";}

    private static string BooleanMembers(MonoBehaviour component)
    {
        if(!component) return "(sem componente)";
        Type type=component.GetType();
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        var sb=new StringBuilder();
        foreach(FieldInfo f in type.GetFields(flags))
        {
            if(f.FieldType!=typeof(bool)) continue;
            string n=f.Name.ToLowerInvariant();
            if(!n.Contains("bol") && !n.Contains("bola") && !n.Contains("collect") && !n.Contains("pego") && !n.Contains("pegou") && !n.Contains("tem")) continue;
            try { sb.Append(f.Name).Append('=').Append(f.GetValue(component)).Append(' '); }
            catch(Exception) {}
        }
        foreach(PropertyInfo p in type.GetProperties(flags))
        {
            if(p.PropertyType!=typeof(bool) || !p.CanRead || p.GetIndexParameters().Length!=0) continue;
            string n=p.Name.ToLowerInvariant();
            if(!n.Contains("bol") && !n.Contains("bola") && !n.Contains("collect") && !n.Contains("pego") && !n.Contains("pegou") && !n.Contains("tem")) continue;
            try { sb.Append(p.Name).Append('=').Append(p.GetValue(component,null)).Append(' '); }
            catch(Exception) {}
        }
        return sb.Length==0?"(nenhuma flag publica/privada identificada)":sb.ToString();
    }

    private void Diagnose()
    {
        Resolve();
        Scene scene=SceneManager.GetActiveScene();
        var sb=new StringBuilder();
        sb.AppendLine("CHECKPOINT V38.6 | cena: "+(scene.IsValid()?scene.name:"NAO CARREGADA"));
        sb.AppendLine("Checkpoint: "+NameOf(marker)+" | componente: "+(marker?"SIM":"NAO"));
        sb.AppendLine("HUD bolinha: "+NameOf(hud));
        sb.AppendLine("Scooby: "+NameOf(scooby));
        sb.AppendLine("BolinhaColetavel: "+NameOf(originalBall));
        sb.AppendLine("Objetivo original: "+NameOf(originalVictory));
        sb.AppendLine("Flags de posse (bolinha): "+BooleanMembers(originalBall));
        sb.AppendLine("Flags de posse (objetivo): "+BooleanMembers(originalVictory));
        if(marker)
        {
            Transform arrow=marker.transform.Find("SR38_Seta_Flutuante");
            Transform ring=marker.transform.Find("SR38_Anel");
            sb.AppendLine("Check point ativo: "+marker.gameObject.activeInHierarchy);
            sb.AppendLine("Bolinha obtida (beacon): "+marker.ballAcquired);
            sb.AppendLine("Ocultar por proximidade LEGADO: "+marker.hideAtCloseDistance);
            sb.AppendLine("Seta presente: "+NameOf(arrow)+" | ativo: "+(arrow&&arrow.gameObject.activeInHierarchy));
            sb.AppendLine("Anel presente: "+NameOf(ring)+" | ativo: "+(ring&&ring.gameObject.activeInHierarchy));
            if(arrow)
                sb.AppendLine("Canvas CHEGADA: "+NameOf(arrow.Find("SR382_ChegadaSempreLegivel")));
        }
        if(hud)
        {
            sb.AppendLine("HUD checkpoint conectado: "+(hud.checkpoint==marker));
            sb.AppendLine("Bolinha visual: "+NameOf(hud.bolinhaVisual));
            sb.AppendLine("Coleta confirmada: "+hud.ballCollected+" | "+hud.collectionEvidence);
            sb.AppendLine("Fonte de alcance: "+hud.detectionSource);
        }
        if(EditorApplication.isPlaying && marker)
            sb.AppendLine("Depois de coletar: beacon.ballAcquired e HUD.ballCollected devem ficar true no mesmo Play.");
        report=sb.ToString();
        Repaint();
    }

    private static string Backup(Scene scene)
    {
        Directory.CreateDirectory(Backups);
        string stem=Backups+"/"+Path.GetFileNameWithoutExtension(scene.path)+
            "_ANTES_V386_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string destination=stem+".unity";int suffix=1;
        while(File.Exists(destination)) destination=stem+"_"+(suffix++)+".unity";
        File.Copy(scene.path,destination);
        AssetDatabase.ImportAsset(destination);
        return destination;
    }

    private void Repair()
    {
        Scene scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
           String.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        {report="Instalacao bloqueada: pare Play, abra e salve a cena jogavel.";return;}
        Resolve();
        if(!marker || !hud)
        {report="Instalacao bloqueada: checkpoint SR38VictoryBeacon ou HUD SR38BallHUD ausente. Rode o instalador V38 original primeiro.";return;}
        Transform arrow=marker.transform.Find("SR38_Seta_Flutuante");
        Transform ring=marker.transform.Find("SR38_Anel");
        if(!arrow || !ring)
        {report="Instalacao bloqueada: geometria da seta/anel ausente. Recrie o marcador com o instalador V38 e execute o V38.6 novamente.";return;}
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup=Backup(scene);
        Undo.RecordObject(marker,"Corrigir marcador CHEGADA V38.6");
        Undo.RecordObject(hud,"Reconectar coleta da bolinha V38.6");
        marker.hideAtCloseDistance=false;
        marker.enabled=true;
        if(!marker.gameObject.activeSelf) Undo.RegisterFullObjectHierarchyUndo(marker.gameObject,"Reativar raiz do checkpoint V38.6");
        marker.gameObject.SetActive(true);
        hud.enabled=true;
        hud.checkpoint=marker;
        if(!hud.scooby && scooby) hud.scooby=scooby;
        if(!hud.bolinhaColetavel && originalBall) hud.bolinhaColetavel=originalBall;
        if(!hud.originalVictoryObjective && originalVictory) hud.originalVictoryObjective=originalVictory;
        if(!hud.bolinhaVisual && hud.bolinhaColetavel)
            hud.bolinhaVisual=hud.bolinhaColetavel.transform;
        // Preserva posicao e objetos da casinha; reseta somente o indicador visual.
        marker.RepairForV382();
        EditorUtility.SetDirty(marker);
        EditorUtility.SetDirty(hud);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report="V38.6 instalada com backup: "+backup+
            "\nCheckpoint original mantido no mesmo lugar."+
            "\nOcultacao por proximidade eliminada; renderers restaurados quando ballAcquired=true."+
            "\nCHEGADA orientada em runtime igual a rotacao da camera."+
            "\nHUD ligado ao marcador; monitoramento de coleta atualizado."+
            "\nNAO foram modificados os scripts de gameplay nem a vitoria original.";
    }

    private void Validate()
    {
        if(!EditorApplication.isPlaying)
        {report="Entre em Play. Antes da coleta a seta deve ficar oculta; depois da coleta deve permanecer visivel mesmo dentro da casinha.";return;}
        Diagnose();
        report+="\nTESTE: (1) coletar os 5 biscoitos; (2) pegar a bolinha com a acao real; "+
            "(3) confirmar HUD.ballCollected=true e beacon.ballAcquired=true; "+
            "(4) entrar na casinha, verificar seta e CHEGADA sem espelhamento.";
    }

    private void Locate()
    {
        Resolve();
        if(!marker) {report="Checkpoint V38 nao encontrado na cena.";return;}
        Selection.activeGameObject=marker.gameObject;
        if(SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.Frame(new Bounds(marker.transform.position,Vector3.one*2f),false);
        report="Checkpoint selecionado em "+marker.transform.position+
            ". O marcador pode estar oculto no Edit Mode: isso e esperado antes de pegar a bolinha.";
    }
}
#endif
