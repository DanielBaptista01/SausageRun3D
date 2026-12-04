#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using SausageRun3D.InGameV38;

/// <summary>
/// Patch V38.2 — sem tocar no script original de coleta e de vitoria.
/// Corrige a exibicao do checkpoint V38 e cria painel de instrucoes na parede INTERNA direita.
/// </summary>
public sealed class SR38CheckpointFixInstallerV382 : EditorWindow
{
    private const string SceneBackups = "Assets/_SausageRun3D/InGameV38/BallCheckpoint/SceneBackups";
    private const string BoardName = "SR382_Quadro_Missao_Interno";
    private SR38VictoryBeacon beacon;
    private SR38BallHUD hud;
    private Transform doghouse;
    private Transform rightWall;
    private Transform houseFloor;
    private Vector2 scroll;
    private string report = "Abra a cena JOGAVEL atual, pare o Play e clique em DIAGNOSTICAR.";

    [MenuItem("Tools/Sausage Run 3D/Gameplay/38.2 - Checkpoint so apos bolinha + quadro da missao")]
    private static void Open() { GetWindow<SR38CheckpointFixInstallerV382>("Checkpoint V38.2"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | CHECKPOINT V38.2",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Esconde o marco de CHEGADA ate a coleta da bolinha; placa de frente para a camera; " +
            "instala objetivo dentro da casinha. Mantem intacta a coleta, a tecla G e o script original de vitoria.",
            MessageType.Info);
        beacon=(SR38VictoryBeacon)EditorGUILayout.ObjectField("Checkpoint V38 existente",beacon,typeof(SR38VictoryBeacon),true);
        hud=(SR38BallHUD)EditorGUILayout.ObjectField("HUD Bolinha V38",hud,typeof(SR38BallHUD),true);
        doghouse=(Transform)EditorGUILayout.ObjectField("Casinha",doghouse,typeof(Transform),true);
        rightWall=(Transform)EditorGUILayout.ObjectField("Parede DIREITA (interna)",rightWall,typeof(Transform),true);
        houseFloor=(Transform)EditorGUILayout.ObjectField("Piso interno",houseFloor,typeof(Transform),true);
        EditorGUILayout.Space(4);
        if (GUILayout.Button("1 - DIAGNOSTICAR CENA E ESTADO DA BOLINHA",GUILayout.Height(34))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR V38.2",GUILayout.Height(40))) Install();
        if (GUILayout.Button("3 - VALIDAR EM PLAY",GUILayout.Height(33))) Validate();
        if (GUILayout.Button("4 - LOCALIZAR QUADRO NA SCENE",GUILayout.Height(33))) Locate();
        if (GUILayout.Button("5 - REVERTER QUADRO V38.2 (BACKUP)",GUILayout.Height(33))) RevertBoard();
        EditorGUILayout.HelpBox("A tela CHEGADA aparece ao receber SetBallAcquired(true) do HUD da bolinha. " +
            "Se a coleta original nao registrar estado no HUD V38, conecte o evento real de coleta a OnBallCollected. " +
            "Nao se habilita o checkpoint por proximidade ou pelo simples aparecimento da bolinha.",MessageType.Warning);
        scroll=EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report,GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<Transform> SceneTransforms()
    {
        Scene scene=SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) yield break;
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if(t) yield return t;
    }

    private static Transform Named(string name)
    {
        foreach(Transform t in SceneTransforms()) if(t.name==name) return t;
        return null;
    }

    private static Transform ChildNamed(Transform root,string name)
    {
        if(!root) return null;
        foreach(Transform t in root.GetComponentsInChildren<Transform>(true)) if(t.name==name) return t;
        return null;
    }

    private static string Obj(UnityEngine.Object o) { return o ? o.name : "AUSENTE"; }

    private void Resolve()
    {
        if (!beacon)
            foreach (Transform t in SceneTransforms())
            {
                var x=t.GetComponent<SR38VictoryBeacon>();
                if(x) { beacon=x; break; }
            }
        if (!hud)
            foreach (Transform t in SceneTransforms())
            {
                var x=t.GetComponent<SR38BallHUD>();
                if(x) { hud=x; break; }
            }
        if (!doghouse) doghouse=Named("38_CasinhaScooby_Corredor");
        if (!rightWall) rightWall=ChildNamed(doghouse,"ParedeDireita");
        if (!houseFloor) houseFloor=ChildNamed(doghouse,"PisoInterno");
    }

    private static Renderer FindRenderer(Transform t)
    {
        if(!t) return null;
        Renderer r=t.GetComponent<Renderer>();
        return r ? r : t.GetComponentInChildren<Renderer>(true);
    }

    private static bool WallPlacement(Transform wall, Transform floor,
        out Vector3 point, out Quaternion rotation, out float width, out float height, out string reason)
    {
        point=Vector3.zero; rotation=Quaternion.identity;
        width=height=0f; reason="";
        Renderer wr=FindRenderer(wall), fr=FindRenderer(floor);
        if(!wr || !fr)
        {
            reason="A parede direita e/ou piso interno nao possuem Renderer (bounds). Selecione os objetos corretos.";
            return false;
        }
        Bounds b=wr.bounds;
        if (b.size.y < .40f) { reason="A parede selecionada e muito baixa para o quadro."; return false; }
        // As paredes cubicas da casinha sao paralelas a X ou Z.
        // Seu eixo horizontal mais fino define o normal; aponta para o piso.
        bool thinX=b.size.x <= b.size.z;
        Vector3 candidateNormal=thinX ? Vector3.right : Vector3.forward;
        Vector3 toInterior=fr.bounds.center - b.center; toInterior.y=0;
        if(Vector3.Dot(candidateNormal,toInterior)<0f) candidateNormal=-candidateNormal;
        if(Vector3.Dot(candidateNormal,toInterior)<.02f)
        { reason="Nao foi possivel determinar claramente o lado interno da parede. Verifique o PisoInterno."; return false; }
        float lateral=thinX ? b.size.z : b.size.x;
        width=Mathf.Min(1.46f,lateral-.14f);
        height=Mathf.Min(1.08f,b.size.y-.18f);
        if(width < .45f || height < .40f)
        { reason="O espaco real livre da parede e pequeno para o quadro."; return false; }
        float halfThickness=thinX ? b.extents.x : b.extents.z;
        point=b.center + candidateNormal*(halfThickness+.025f);
        rotation=Quaternion.LookRotation(candidateNormal,Vector3.up);
        reason="Parede interna detectada: eixo fino "+(thinX?"X":"Z")+
            " | larg="+width.ToString("F2")+" m | alt="+height.ToString("F2")+" m";
        return true;
    }

    private void Diagnose()
    {
        Resolve();
        var sb=new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V38.2 | Cena: "+SceneManager.GetActiveScene().name);
        sb.AppendLine("Checkpoint: "+Obj(beacon));
        sb.AppendLine("HUD bolinha: "+Obj(hud));
        sb.AppendLine("Casinha: "+Obj(doghouse));
        sb.AppendLine("ParedeDireita: "+Obj(rightWall));
        sb.AppendLine("PisoInterno: "+Obj(houseFloor));
        Vector3 p;Quaternion q;float w,h;string info;
        sb.AppendLine("Posicionamento: "+(WallPlacement(rightWall,houseFloor,out p,out q,out w,out h,out info) ? "OK" : "INVIAVEL")+" | "+info);
        sb.AppendLine("Quadro atual: "+Obj(Named(BoardName)));
        if(beacon)
        {
            sb.AppendLine("Checkpoint ativo apos coleta: "+beacon.ballAcquired);
            Transform arrow=beacon.transform.Find("SR38_Seta_Flutuante");
            Transform ring=beacon.transform.Find("SR38_Anel");
            sb.AppendLine("Seta visivel: "+(arrow&&arrow.gameObject.activeSelf));
            sb.AppendLine("Anel visivel: "+(ring&&ring.gameObject.activeSelf));
            sb.AppendLine("Texto novo: "+Obj(arrow?arrow.Find("SR382_ChegadaSempreLegivel"):null));
        }
        if(hud)
            sb.AppendLine("HUD coleta: " + hud.detectionSource + " | bolinha obtida="+hud.ballCollected);
        report=sb.ToString();
    }

    private static string Backup(Scene scene)
    {
        Directory.CreateDirectory(SceneBackups);
        string stem=SceneBackups+"/"+Path.GetFileNameWithoutExtension(scene.path)+
            "_ANTES_V382_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string dest=stem+".unity"; int i=1;
        while(File.Exists(dest)) dest=stem+"_"+(i++)+".unity";
        File.Copy(scene.path,dest);
        AssetDatabase.ImportAsset(dest);
        return dest;
    }

    private static GameObject NewUI(string name,Transform parent)
    {
        GameObject go=new GameObject(name,typeof(RectTransform));
        go.transform.SetParent(parent,false); return go;
    }

    private static void Stretch(RectTransform t,Vector2 inset)
    {
        t.anchorMin=Vector2.zero; t.anchorMax=Vector2.one;
        t.offsetMin=inset; t.offsetMax=-inset;
    }

    private static Image RectFill(GameObject obj,Color color)
    {
        Image i=obj.AddComponent<Image>();i.color=color;i.raycastTarget=false;return i;
    }

    private static Text AddText(Transform parent,string name,string text,int size,
        Color color,Vector2 min,Vector2 max,TextAnchor alignment)
    {
        var go=NewUI(name,parent);
        RectTransform r=go.GetComponent<RectTransform>();
        r.anchorMin=min; r.anchorMax=max;
        r.offsetMin=r.offsetMax=Vector2.zero;
        Text t=go.AddComponent<Text>();
        t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text=text;t.fontSize=size;t.fontStyle=FontStyle.Bold;
        t.color=color;t.alignment=alignment;t.raycastTarget=false;
        t.horizontalOverflow=HorizontalWrapMode.Wrap;
        t.verticalOverflow=VerticalWrapMode.Truncate;
        return t;
    }

    private static GameObject BuildMissionBoard(Transform owner,Vector3 at,Quaternion rot,float w,float h)
    {
        GameObject board=new GameObject(BoardName,typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler));
        board.transform.SetParent(owner,false);
        Undo.RegisterCreatedObjectUndo(board,"Criar quadro dos objetivos do Scooby V38.2");
        board.transform.position=at;
        // O Canvas World Space estava legivel apenas pelo verso em algumas cenas,
        // exibindo o texto espelhado para o jogador dentro da casinha.
        // Inverte 180 graus no eixo Y para garantir leitura correta pelo lado interno.
        board.transform.rotation=rot*Quaternion.Euler(0f,180f,0f);
        RectTransform baseRect=board.GetComponent<RectTransform>();
        baseRect.sizeDelta=new Vector2(700,530);
        float uiScale=Mathf.Min(w/700f,h/530f);
        board.transform.localScale=Vector3.one*uiScale; // sera sobrescrito por localScale apos parent com escala 1.
        var canvas=board.GetComponent<Canvas>();
        canvas.renderMode=RenderMode.WorldSpace;
        canvas.overrideSorting=false;
        board.GetComponent<CanvasScaler>().dynamicPixelsPerUnit=16f;
        var border=NewUI("Moldura_Dourada",board.transform);
        Stretch(border.GetComponent<RectTransform>(),Vector2.zero);
        RectFill(border,new Color(.95f,.67f,.33f,1f));
        var face=NewUI("Quadro_VerdePetroleo",border.transform);
        Stretch(face.GetComponent<RectTransform>(),new Vector2(9,9));
        RectFill(face,new Color(.11f,.30f,.31f,1f));
        var title=AddText(face.transform,"Titulo","MISSÃO DO SCOOBY",47,
            new Color(1f,.93f,.78f),new Vector2(.08f,.79f),new Vector2(.92f,.97f),TextAnchor.MiddleCenter);
        var sep=NewUI("Traco_Decorativo",face.transform);
        RectTransform sr=sep.GetComponent<RectTransform>();
        sr.anchorMin=new Vector2(.09f,.785f);sr.anchorMax=new Vector2(.91f,.791f);
        sr.offsetMin=sr.offsetMax=Vector2.zero;
        RectFill(sep,new Color(.49f,.87f,.71f));
        AddText(face.transform,"Passo_1","1. ENCONTRE OS 5 BISCOITOS",31,
            new Color(1f,.95f,.83f),new Vector2(.07f,.58f),new Vector2(.93f,.76f),TextAnchor.MiddleLeft);
        AddText(face.transform,"Passo_2","2. PEGUE A BOLINHA",31,
            new Color(1f,.95f,.83f),new Vector2(.07f,.41f),new Vector2(.93f,.59f),TextAnchor.MiddleLeft);
        AddText(face.transform,"Passo_3","3. VOLTE PARA A CASINHA",31,
            new Color(1f,.95f,.83f),new Vector2(.07f,.24f),new Vector2(.93f,.42f),TextAnchor.MiddleLeft);
        AddText(face.transform,"Aviso","CUIDADO COM A MARIA!",29,
            new Color(1f,.72f,.50f),new Vector2(.07f,.055f),new Vector2(.93f,.22f),TextAnchor.MiddleCenter);
        // Quadro WORLD SPACE sem Raycaster e sem colliders: nao intercepta o jogador.
        return board;
    }

    private void Install()
    {
        Scene scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
           string.IsNullOrEmpty(scene.path) || !File.Exists(scene.path))
        {report="Saia do Play, abra e SALVE a cena jogavel antes de instalar.";return;}
        Resolve();
        if(!beacon || !hud || !doghouse || !rightWall || !houseFloor)
        {report="Instalacao BLOQUEADA. Necessarios: checkpoint V38, HUD da bolinha, casinha, ParedeDireita e PisoInterno.";return;}
        Vector3 point;Quaternion rotation;float w,h;string info;
        if(!WallPlacement(rightWall,houseFloor,out point,out rotation,out w,out h,out info))
        {report="Instalacao BLOQUEADA: "+info;return;}
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup=Backup(scene);
        Transform root=Named("SR38_BallAndVictory");
        if(!root)
        {report="Falha: raiz do checkpoint V38 nao localizada. Backup: "+backup;return;}
        Undo.RecordObject(beacon,"Corrigir condicao e frente da placa CHEGADA");
        beacon.RepairForV382();
        hud.checkpoint=beacon;
        EditorUtility.SetDirty(hud);
        EditorUtility.SetDirty(beacon);

        Transform previous=Named(BoardName);
        if(previous) Undo.DestroyObjectImmediate(previous.gameObject);
        GameObject board=BuildMissionBoard(root,point,rotation,w,h);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report="V38.2 INSTALADA NA CENA: "+scene.name+
            "\nBackup: "+backup+
            "\nCheckpoint: oculto desde o inicio ate bolinha ser coletada.\n"+
            "CHEGADA: Canvas 3D voltado para camera, independentemente do lado.\n"+
            "Quadro: "+board.name+" | "+info+"\nPosicao: "+point+
            "\nNao foram alterados os scripts originais de BolinhaColetavel nem CasinhaScoobyObjetivo."+
            "\nVerifique no Play: coletar bolinha -> seta aparece; reiniciar -> desaparece.";
    }

    private void Validate()
    {
        Resolve();
        if(!EditorApplication.isPlaying) {report="Entre em Play para validar. O ponto fica invisivel antes da coleta.";return;}
        bool acquired=beacon && beacon.ballAcquired;
        Transform arrow=beacon?beacon.transform.Find("SR38_Seta_Flutuante"):null;
        Transform ring=beacon?beacon.transform.Find("SR38_Anel"):null;
        var label=arrow?arrow.GetComponentInChildren<Text>(true):null;
        report="VALIDACAO EM PLAY: "+SceneManager.GetActiveScene().name+
            "\nBolinha obtida (HUD): "+(hud&&hud.ballCollected)+
            "\nCheckpoint habilitado: "+acquired+
            "\nSeta ativa: "+(arrow&&arrow.gameObject.activeSelf)+
            "\nAnel ativo: "+(ring&&ring.gameObject.activeSelf)+
            "\nInscricao: "+(label?label.text:"AUSENTE")+
            "\nQuadro: "+Obj(Named(BoardName))+
            "\nO resultado esperado e invisivel antes da coleta e visivel depois dela.";
    }

    private void Locate()
    {
        Transform board=Named(BoardName);
        if(!board) {report="Quadro nao localizado. Execute INSTALAR.";return;}
        Selection.activeTransform=board;
        if(SceneView.lastActiveSceneView)
            SceneView.lastActiveSceneView.Frame(new Bounds(board.position,Vector3.one*1.8f),false);
        report="Quadro selecionado no editor: "+board.position;
    }

    private void RevertBoard()
    {
        Scene scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid()||!scene.isLoaded||
            string.IsNullOrEmpty(scene.path)||!File.Exists(scene.path))
        {report="Pare Play antes de reverter.";return;}
        Transform board=Named(BoardName);
        if(!board) {report="O quadro V38.2 nao foi localizado.";return;}
        if(!EditorUtility.DisplayDialog("Reverter quadro V38.2",
            "Remover somente o quadro de objetivos? A seta continua com a correção V38.2. Sera feito backup.",
            "Remover","Cancelar")) return;
        if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup=Backup(scene);
        Undo.DestroyObjectImmediate(board.gameObject);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report="Quadro removido; backup: "+backup+". Para voltar totalmente ao estado V38, restaure o backup de cena.";
    }
}
#endif
