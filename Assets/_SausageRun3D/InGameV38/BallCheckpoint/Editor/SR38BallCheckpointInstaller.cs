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
/// Scene installer with undo & backup; never patches original ball/victory gameplay code.
/// </summary>
public sealed class SR38BallCheckpointInstaller : EditorWindow
{
    private const string BackupDir = "Assets/_SausageRun3D/InGameV38/BallCheckpoint/SceneBackups";
    private Transform scooby;
    private Transform doghouse;
    private Transform spawn;
    private Transform floor;
    private MonoBehaviour originalBall;
    private Transform ballVisual;
    private MonoBehaviour originalVictory;
    private float displayRange = 1.80f;
    private float fallbackPickupRange = .65f;
    private string canCollectMember = "";
    private bool removeOldBallPrompt = true;
    private string report = "Abra a cena JOGAVEL, saia do Play e clique DIAGNOSTICAR.";
    private Vector2 scroll;

    [MenuItem("Tools/Sausage Run 3D/Gameplay/38 - HUD da bolinha + checkpoint animado")]
    private static void Show() { GetWindow<SR38BallCheckpointInstaller>("Bolinha + Victory V38"); }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("SAUSAGE RUN 3D | BOLINHA + VICTORY POINT V38",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Instala HUD da bolinha com cor VERDE na faixa de coleta e um marco de vitoria animado dentro da casinha. Mantem intactos BolinhaColetavel, DesafioBiscoitos e CasinhaScoobyObjetivo. A animacao NAO aciona a vitoria; o script original continua responsavel.",MessageType.Info);
        scooby = (Transform)EditorGUILayout.ObjectField("Scooby",scooby,typeof(Transform),true);
        originalBall = (MonoBehaviour)EditorGUILayout.ObjectField("BolinhaColetavel",originalBall,typeof(MonoBehaviour),true);
        ballVisual = (Transform)EditorGUILayout.ObjectField("Bolinha visual",ballVisual,typeof(Transform),true);
        doghouse = (Transform)EditorGUILayout.ObjectField("Casinha do Scooby",doghouse,typeof(Transform),true);
        floor = (Transform)EditorGUILayout.ObjectField("PisoInterno (obrigatorio)",floor,typeof(Transform),true);
        spawn = (Transform)EditorGUILayout.ObjectField("Spawn_Scooby (opcional)",spawn,typeof(Transform),true);
        originalVictory = (MonoBehaviour)EditorGUILayout.ObjectField("Objetivo vitoria (informativo)",originalVictory,typeof(MonoBehaviour),true);
        displayRange = EditorGUILayout.Slider("Mostrar HUD perto da bolinha (m)",displayRange,.7f,2.5f);
        fallbackPickupRange = EditorGUILayout.Slider("Range fallback sem fonte (m)",fallbackPickupRange,.2f,1.1f);
        canCollectMember = EditorGUILayout.TextField("Booleano exato (se existir)",canCollectMember);
        removeOldBallPrompt = EditorGUILayout.Toggle("Ocultar somente prompts duplicados da bolinha",removeOldBallPrompt);
        EditorGUILayout.HelpBox("Range de coleta: o instalador le distanciaDeColeta em BolinhaColetavel. Sem fonte de estado que confirme a permissao real, a cor verde usa aproximacao CONSERVADORA por distancia e linha de visao. Para igualdade exata, associe a flag autorizada no campo acima.", MessageType.Warning);
        if (GUILayout.Button("1 - DIAGNOSTICAR OBJETOS E CONDICOES",GUILayout.Height(35))) Diagnose();
        if (GUILayout.Button("2 - BACKUP + INSTALAR V38 NA CENA",GUILayout.Height(40))) Install();
        if (GUILayout.Button("3 - VALIDAR EM PLAY",GUILayout.Height(33))) Validate();
        if (GUILayout.Button("4 - LOCALIZAR CHECKPOINT NA SCENE",GUILayout.Height(32))) Locate();
        if (GUILayout.Button("5 - REVERTER SOMENTE V38",GUILayout.Height(33))) Revert();
        EditorGUILayout.Space(6);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.TextArea(report,GUILayout.ExpandHeight(true));
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<Transform> Transforms()
    {
        Scene s = SceneManager.GetActiveScene();
        if (!s.IsValid() || !s.isLoaded) yield break;
        foreach (GameObject root in s.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t) yield return t;
    }

    private static MonoBehaviour FindMonoByType(string typeName)
    {
        foreach (Transform t in Transforms())
            foreach (MonoBehaviour mb in t.GetComponents<MonoBehaviour>())
                if (mb && mb.GetType().Name == typeName) return mb;
        return null;
    }

    private static Transform FindByName(string exact)
    {
        foreach (Transform t in Transforms()) if (t.name == exact) return t;
        return null;
    }

    private static Transform DescendantNamed(Transform parent, string name)
    {
        if (!parent) return null;
        foreach (Transform t in parent.GetComponentsInChildren<Transform>(true))
            if (t && t.name == name) return t;
        return null;
    }

    private void Resolve()
    {
        if (!scooby) scooby = FindByName("Scooby");
        if (!doghouse) doghouse = FindByName("38_CasinhaScooby_Corredor");
        if (!originalBall) originalBall = FindMonoByType("BolinhaColetavel");
        if (!ballVisual && originalBall) ballVisual = originalBall.transform;
        if (!ballVisual) ballVisual = FindByName("Bolinha");
        if (!spawn) spawn = DescendantNamed(doghouse,"Spawn_Scooby");
        if (!floor) floor = DescendantNamed(doghouse,"PisoInterno");
        if (!originalVictory) originalVictory = FindMonoByType("CasinhaScoobyObjetivo");
        if (!originalVictory) originalVictory = FindMonoByType("SR38D_CasinhaObjetivo");
    }

    private static string ObjName(UnityEngine.Object o) { return o ? o.name : "AUSENTE"; }

    private static string SafeScene()
    {
        Scene s = SceneManager.GetActiveScene();
        return s.IsValid() && s.isLoaded ? s.name : "CENA NAO CARREGADA";
    }

    private void Diagnose()
    {
        Resolve();
        var sb = new StringBuilder();
        sb.AppendLine("DIAGNOSTICO V38 - " + SafeScene());
        sb.AppendLine("Scooby: " + ObjName(scooby));
        sb.AppendLine("BolinhaColetavel: " + ObjName(originalBall) + " (" + (originalBall ? originalBall.GetType().FullName : "sem script") + ")");
        sb.AppendLine("Bolinha visual: " + ObjName(ballVisual));
        sb.AppendLine("Casinha: " + ObjName(doghouse));
        sb.AppendLine("Piso interno: " + ObjName(floor) + " | Spawn: " + ObjName(spawn));
        sb.AppendLine("Objetivo original: " + ObjName(originalVictory));
        float d;
        sb.AppendLine("distanciaDeColeta: " + (SR38BallHUD.TryReadFloat(originalBall,"distanciaDeColeta",out d) ? d.ToString("F3")+" m" : "nao encontrada"));
        sb.AppendLine("bool de disponibilidade real: " + (string.IsNullOrEmpty(canCollectMember) ? "nao informado" : canCollectMember));
        if (floor)
        {
            Renderer r = floor.GetComponent<Renderer>();
            if (!r) r = floor.GetComponentInChildren<Renderer>(true);
            sb.AppendLine("Renderer do PisoInterno: " + (r ? "ENCONTRADO" : "AUSENTE"));
        }
        int duplicates = 0;
        foreach (Transform t in Transforms())
            foreach (MonoBehaviour component in t.GetComponents<MonoBehaviour>())
                if (IsOldBallPrompt(component)) duplicates++;
        sb.AppendLine("Prompts anteriores so da bolinha detectados: " + duplicates);
        var current = FindByName("SR38_BallAndVictory");
        sb.AppendLine("V38 ja instalada: " + (current ? "SIM" : "NAO"));
        if (EditorApplication.isPlaying && current)
        {
            var hud = current.GetComponent<SR38BallHUD>();
            if (hud) sb.AppendLine("HUD: " + hud.detectionSource + " | verde=" + hud.readyGreen +
                " | distancia=" + hud.currentDistance.ToString("F3") + " | range=" + hud.effectiveRange.ToString("F3"));
        }
        report=sb.ToString();
    }

    private static bool IsOldBallPrompt(MonoBehaviour c)
    {
        if (!c || c.GetType().Name != "SRHUDPromptSourceV27") return false;
        Type type=c.GetType();
        FieldInfo f=type.GetField("actionLabel",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic);
        string text=f == null ? "" : f.GetValue(c) as string;
        if (string.IsNullOrEmpty(text)) return false;
        text=text.ToLowerInvariant();
        return text.Contains("bolinha") || text.Contains("pegar bola") || text.Contains("coletar bola");
    }

    private static bool TryFloorPosition(Transform floor, Transform spawn, out Vector3 position, out string reason)
    {
        position = Vector3.zero; reason = "";
        if (!floor) { reason = "PisoInterno ausente: escolha a casinha correta e um piso interno."; return false; }
        Renderer surface = floor.GetComponent<Renderer>();
        if (!surface) surface = floor.GetComponentInChildren<Renderer>(true);
        if (!surface) { reason = "PisoInterno nao possui renderer; selecione outro piso com bounds confiaveis."; return false; }
        Bounds b=surface.bounds;
        if (b.size.x < .45f || b.size.z < .45f)
        { reason = "PisoInterno menor que 0.45 m: escolha o piso real e nao uma moldura."; return false; }
        Vector3 proposed=spawn ? spawn.position : b.center;
        float margin=.18f;
        float mx=Mathf.Min(margin,b.size.x*.20f);
        float mz=Mathf.Min(margin,b.size.z*.20f);
        float px=Mathf.Clamp(proposed.x,b.min.x+mx,b.max.x-mx);
        float pz=Mathf.Clamp(proposed.z,b.min.z+mz,b.max.z-mz);
        position = new Vector3(px,b.max.y + .03f,pz);
        if (float.IsNaN(px)||float.IsNaN(pz))
        { reason = "Coordenadas de piso invalidas"; return false; }
        reason = "Piso validado; marker posicionado no interior e sem colliders";
        return true;
    }


    private static void SaveGeneratedVisualAssets(Transform marker)
    {
        const string folder="Assets/_SausageRun3D/InGameV38/BallCheckpoint/Generated";
        Directory.CreateDirectory(folder);
        AssetDatabase.Refresh();
        var visited = new HashSet<Material>();
        foreach (Renderer renderer in marker.GetComponentsInChildren<Renderer>(true))
        {
            if (!renderer) continue;
            foreach (Material mat in renderer.sharedMaterials)
            {
                if (!mat || !mat.name.StartsWith("SR38_Victory_") || AssetDatabase.Contains(mat) || !visited.Add(mat)) continue;
                string path = AssetDatabase.GenerateUniqueAssetPath(folder+"/SR38_Marco_"+
                    ColorUtility.ToHtmlStringRGB(mat.color)+".mat");
                AssetDatabase.CreateAsset(mat,path);
            }
        }
        foreach (MeshFilter filter in marker.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!filter || !filter.sharedMesh || AssetDatabase.Contains(filter.sharedMesh)) continue;
            // Malhas de primitivas internas ja pertencem a Unity: nao salva-las.
            if (filter.gameObject.name != "Ponta_Setinha") continue;
            string path=AssetDatabase.GenerateUniqueAssetPath(folder+"/SR38_Flecha_Triangular.asset");
            AssetDatabase.CreateAsset(filter.sharedMesh,path);
        }
        AssetDatabase.SaveAssets();
    }
    private static string BackupScene(Scene scene)
    {
        Directory.CreateDirectory(BackupDir);
        string start=BackupDir+"/"+Path.GetFileNameWithoutExtension(scene.path)+"_ANTES_V38_"+DateTime.Now.ToString("yyyyMMdd_HHmmss");
        string path=start+".unity"; int n=1;
        while(File.Exists(path)) path=start+"_"+(n++)+".unity";
        File.Copy(scene.path,path);
        AssetDatabase.ImportAsset(path);
        return path;
    }

    private void Install()
    {
        Scene scene=SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path)||!File.Exists(scene.path))
        { report="PARE o Play e salve a cena JOGAVEL antes de instalar."; return; }
        Resolve();
        if (!scooby || !doghouse || !originalBall || !ballVisual || !floor)
        { report="INSTALACAO BLOQUEADA: Scooby, Casinha, BolinhaColetavel, Bolinha visual e PisoInterno sao obrigatorios. Execute DIAGNOSTICAR."; return; }
        if (originalBall.GetType().Name!="BolinhaColetavel")
        { report="INSTALACAO BLOQUEADA: script escolhido nao e BolinhaColetavel."; return; }
        Vector3 position; string reason;
        if (!TryFloorPosition(floor,spawn,out position,out reason))
        { report="INSTALACAO BLOQUEADA: "+reason; return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup = BackupScene(scene);
        Transform root=FindByName("SR38_BallAndVictory");
        if (!root)
        {
            GameObject go=new GameObject("SR38_BallAndVictory");
            Undo.RegisterCreatedObjectUndo(go,"Criar HUD + checkpoint V38");
            SceneManager.MoveGameObjectToScene(go,scene);
            root=go.transform;
        }
        SR38BallHUD hud=root.GetComponent<SR38BallHUD>();
        if (!hud) hud=Undo.AddComponent<SR38BallHUD>(root.gameObject);
        Undo.RecordObject(hud,"Associar bolinha no HUD V38");
        hud.scooby=scooby;
        hud.bolinhaColetavel=originalBall;
        hud.bolinhaVisual=ballVisual;
        hud.previewDistance=displayRange;
        hud.fallbackPickupDistance=fallbackPickupRange;
        hud.originalCanCollectBool=canCollectMember;
        hud.requireLineOfSight=true;
        hud.useOriginalPickupDistance=true;
        EditorUtility.SetDirty(hud);

        Transform marker=root.Find("SR38_VictoryPoint");
        if (!marker)
        {
            GameObject go=new GameObject("SR38_VictoryPoint");
            Undo.RegisterCreatedObjectUndo(go,"Criar ponto de vitoria V38");
            go.transform.SetParent(root,false); marker=go.transform;
        }
        Undo.RecordObject(marker,"Apoiar checkpoint no piso interno");
        marker.position=position;
        SR38VictoryBeacon beacon=marker.GetComponent<SR38VictoryBeacon>();
        if (!beacon) beacon=Undo.AddComponent<SR38VictoryBeacon>(marker.gameObject);
        Undo.RecordObject(beacon,"Configurar checkpoint V38");
        beacon.scooby=scooby;
        beacon.doghouse=doghouse;
        beacon.targetPoint=spawn ? spawn : floor;
        beacon.GenerateForSceneEdit();
        SaveGeneratedVisualAssets(marker);
        EditorUtility.SetDirty(beacon);
        hud.checkpoint=beacon;
        EditorUtility.SetDirty(hud);

        int duplicates=0;
        if (removeOldBallPrompt)
            foreach(Transform t in Transforms())
                foreach(MonoBehaviour c in t.GetComponents<MonoBehaviour>())
                    if (IsOldBallPrompt(c) && c.enabled)
                    {
                        Undo.RecordObject(c,"Desabilitar somente prompt duplicado da bolinha");
                        if (!hud.disabledOldBallPrompts.Contains(c)) hud.disabledOldBallPrompts.Add(c);
                        c.enabled=false; EditorUtility.SetDirty(c); duplicates++;
                    }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        report="V38 INSTALADA - "+scene.name+"\nBackup: "+backup+
            "\nHUD: unica fonte SR38BallHUD; status verde condicionado ao alcance do script original quando conhecido"+
            "\nCheckpoint: "+position+" | "+reason+
            "\nPrompts anteriores da bolinha desativados: "+duplicates+
            "\nNENHUMA tecla, script original de coleta ou regra de vitoria foi modificada."+
            "\nSe precisar de alcance matematicamente EXATO, vincule originalCanCollectBool ou OnBallCollected no evento original.";
    }

    private void Validate()
    {
        Resolve();
        Transform root=FindByName("SR38_BallAndVictory");
        if (!root) { report="V38 nao localizada na cena; instale antes."; return; }
        SR38BallHUD hud=root.GetComponent<SR38BallHUD>();
        SR38VictoryBeacon beacon=root.GetComponentInChildren<SR38VictoryBeacon>(true);
        var sb=new StringBuilder(); sb.AppendLine("VALIDACAO V38 - "+SafeScene());
        sb.AppendLine("HUD instalado: "+(hud ? "SIM" : "NAO"));
        sb.AppendLine("Checkpoint: "+(beacon ? "SIM" : "NAO"));
        if (beacon) sb.AppendLine("Posicao no piso: "+beacon.transform.position+" | Bolinha obtida: "+beacon.ballAcquired);
        if (hud)
        {
            sb.AppendLine("Fonte de alcance: "+hud.detectionSource);
            sb.AppendLine("Em alcance: "+hud.isInPickupRange+" | verde: "+hud.readyGreen);
            sb.AppendLine("Distancia/limite: "+hud.currentDistance.ToString("F3")+"m / "+hud.effectiveRange.ToString("F3")+"m");
        }
        sb.AppendLine("Teste: G/contato original da bolinha deve continuar intacto. Objetivo da casinha deve continuar dando vitoria pelo sistema do jogo.");
        report=sb.ToString();
    }

    private void Locate()
    {
        Transform root=FindByName("SR38_BallAndVictory");
        Transform marker=root ? root.Find("SR38_VictoryPoint") : null;
        if (!marker) { report="Checkpoint V38 nao localizado; execute INSTALAR."; return; }
        Selection.activeTransform=marker;
        if (SceneView.lastActiveSceneView) SceneView.lastActiveSceneView.Frame(new Bounds(marker.position, Vector3.one * 3f), false);
        report="Checkpoint selecionado na Scene: "+marker.position;
    }

    private void Revert()
    {
        Scene scene=SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.IsValid() || !scene.isLoaded ||
            string.IsNullOrEmpty(scene.path)||!File.Exists(scene.path))
        { report="Saia de Play e abra a cena antes de reverter."; return; }
        Transform root=FindByName("SR38_BallAndVictory");
        if (!root) { report="V38 nao encontrada."; return; }
        if (!EditorUtility.DisplayDialog("Reverter V38", "Remover HUD e checkpoint V38? Os componentes de gameplay originais permanecem. Um backup sera criado.","Reverter","Cancelar")) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string backup=BackupScene(scene);
        SR38BallHUD hud = root.GetComponent<SR38BallHUD>();
        var modifiedPrompts = hud ? new List<MonoBehaviour>(hud.disabledOldBallPrompts) : new List<MonoBehaviour>();
        Undo.DestroyObjectImmediate(root.gameObject);
        int count=0;
        foreach (MonoBehaviour c in modifiedPrompts)
            if (c && IsOldBallPrompt(c) && !c.enabled)
            {
                Undo.RecordObject(c,"Reativar somente prompt desativado pela V38");
                c.enabled=true; EditorUtility.SetDirty(c); count++;
            }
        EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        report="V38 revertida; prompts da bolinha reativados: "+count+"\nBackup: "+backup;
    }
}
#endif
