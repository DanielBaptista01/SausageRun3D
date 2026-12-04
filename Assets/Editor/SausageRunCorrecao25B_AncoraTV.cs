#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correction 25B: assemble only the missing pieces of the 2000s living-room
/// corner, using the existing TV and the REAL floor as spatial anchors.
/// This intentionally DOES NOT depend on a sofa or tall cabinet on another wall.
/// Keeps existing TV, Scooby, Maria, cookies, windows and existing climbs intact.
/// </summary>
public sealed class SausageRunCorrecao25B_AncoraTV : EditorWindow
{
    private const string Menu = "Sausage Run/25B - Sala de estar a partir da TV (sem referencias distantes)";
    private const string RootName = "25B_SalaDeEstar_AncoraTV";
    private const string Materials = "Assets/_SausageRun3D/Materials";
    private const string Scenes = "Assets/_SausageRun3D/Scenes";
    private Renderer floor, ceiling, tv;
    private bool createBlueSofaIfMissing = true;
    private bool createTallBookcaseIfMissing = false; // leave the user's existing cabinet alone by default
    private bool createHangingShelves = true;
    private bool showPreview = true;
    private Vector2 scroll;
    private string status = "Selecione Chao_Sala, Teto_Completo_Sala e a TV existente.";
    private readonly List<PlannedGroup> preview = new List<PlannedGroup>();
    private readonly List<string> skipped = new List<string>();
    private Frame frame;
    private bool frameValid;

    private sealed class Part
    {
        public string name;
        public Vector3 localPos, scale;
        public Color color;
        public bool collide, climbable, hang;
        public Part(string name, Vector3 pos, Vector3 scale, Color color, bool collide = true, bool climbable = false, bool hang = false)
        { this.name=name; localPos=pos; this.scale=scale; this.color=color; this.collide=collide; this.climbable=climbable; this.hang=hang; }
    }
    private sealed class PlannedGroup
    {
        public string name;
        public readonly List<Part> parts = new List<Part>();
        public bool required;
        public PlannedGroup(string name, bool required = false) { this.name=name; this.required=required; }
        public PlannedGroup Box(string n, float x,float y,float z,float sx,float sy,float sz,Color c,bool solid=true,bool climb=false,bool hang=false)
        { parts.Add(new Part(n,new Vector3(x,y,z),new Vector3(sx,sy,sz),c,solid,climb,hang)); return this; }
    }
    private struct Frame
    {
        public Bounds room;
        public float ground, roof;
        public Vector3 origin;
        public Quaternion orientation;
        public Vector3 right, inward;
        public bool existingSofa, existingHighCabinet;
        public string sofaName, cabinetName;
    }

    [MenuItem(Menu)]
    public static void Open()
    {
        var w = GetWindow<SausageRunCorrecao25B_AncoraTV>(true, "Correcao 25B - Sala de estar", true);
        w.minSize = new Vector2(675, 570);
        w.Detect();
        w.Show();
    }
    private void OnEnable() { SceneView.duringSceneGui += DrawPreview; }
    private void OnDisable() { SceneView.duringSceneGui -= DrawPreview; }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("25B | Compor a sala usando a TV como ancora",EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A Correcao 25 escolheu sofa e vitrine de PAREDES DIFERENTES.\n"+
            "Esta revisao exige apenas o piso real, o teto e a TV existente. " +
            "Preserva o sofa, a escrivaninha, a estante e o biscoito da fase; " +
            "acrescenta apenas o que couber ao redor da TV: planta, abajur, movel de livros e apoios de escalada.",MessageType.Info);
        if(GUILayout.Button("DETECTAR PISO, TETO E TV",GUILayout.Height(30))) Detect();
        floor=(Renderer)EditorGUILayout.ObjectField("PISO real: Chao_Sala",floor,typeof(Renderer),true);
        ceiling=(Renderer)EditorGUILayout.ObjectField("TETO: Teto_Completo_Sala",ceiling,typeof(Renderer),true);
        tv=(Renderer)EditorGUILayout.ObjectField("TV existente (tela preta)",tv,typeof(Renderer),true);
        EditorGUILayout.Space(8);
        createBlueSofaIfMissing=EditorGUILayout.ToggleLeft("Criar sofa azul SOMENTE se nao houver outro nessa regiao",createBlueSofaIfMissing);
        createTallBookcaseIfMissing=EditorGUILayout.ToggleLeft("Criar estante alta se nao houver nenhuma proxima (desmarcado por seguranca)",createTallBookcaseIfMissing);
        createHangingShelves=EditorGUILayout.ToggleLeft("Adicionar prateleiras penduraveis onde houver espaco",createHangingShelves);
        showPreview=EditorGUILayout.ToggleLeft("Mostrar contornos ANTES de aplicar",showPreview);
        EditorGUILayout.Space(7);

        frameValid = Prepare(out frame, preview, skipped, out string reason);
        status=reason;
        EditorGUILayout.HelpBox(status,frameValid ? MessageType.Info:MessageType.Warning);
        if(frameValid)
        {
            EditorGUILayout.LabelField("Pecas que serao adicionadas (sem duplicar TV):",EditorStyles.boldLabel);
            foreach(var g in preview) EditorGUILayout.LabelField("  + " + g.name + " ("+g.parts.Count+" pecas)");
            if(skipped.Count>0)
            {
                EditorGUILayout.Space(3);
                EditorGUILayout.LabelField("Itens preservados/ignorados:",EditorStyles.boldLabel);
                foreach(string s in skipped) EditorGUILayout.LabelField("  - " + s);
            }
        }
        if(GUILayout.Button("FOCAR TV NA SCENE VIEW",GUILayout.Height(24)) && tv!=null)
        { Selection.activeObject=tv.gameObject; SceneView.lastActiveSceneView?.FrameSelected(); }
        GUI.enabled=frameValid && preview.Count>0 && !EditorApplication.isPlayingOrWillChangePlaymode;
        if(GUILayout.Button("CRIAR BACKUP E APLICAR SOMENTE AS PECAS PREVISTAS",GUILayout.Height(43))) Apply();
        GUI.enabled=true;
        EditorGUILayout.Space(8);
        EditorGUILayout.HelpBox("A ferramenta nunca usa o teto como piso, nao move a TV, nao move o biscoito e nao apaga as etapas anteriores. " +
            "Se uma planta, estante ou pufe nao couber, a peca sera OMITIDA; nao sera criada por cima de outro movel. " +
            "Um backup da cena e criado antes de qualquer alteracao.",MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static IEnumerable<Renderer> Renderers(Scene s)
    {
        if(!s.IsValid())yield break;
        foreach(GameObject root in s.GetRootGameObjects())
            foreach(Renderer r in root.GetComponentsInChildren<Renderer>(true))
                if(r!=null && r.gameObject.activeInHierarchy) yield return r;
    }
    private static Renderer FindExact(IEnumerable<Renderer> all, params string[] names)
    {
        foreach(string name in names)
        {
            Renderer r=all.FirstOrDefault(x => x.name.Equals(name,StringComparison.OrdinalIgnoreCase));
            if(r!=null)return r;
        }
        return null;
    }
    private void Detect()
    {
        List<Renderer> all=Renderers(SceneManager.GetActiveScene()).ToList();
        floor=FindExact(all,"Chao_Sala","Piso_Sala");
        ceiling=FindExact(all,"Teto_Completo_Sala");
        tv=FindExact(all,"TV_Tela_24","TV_Tela","TV_Tela_17","Rack_TV_Tela","Televisao_Tela");
        Repaint();
    }

    private bool Prepare(out Frame f, List<PlannedGroup> groups, List<string> omissions, out string reason)
    {
        f=new Frame(); groups.Clear(); omissions.Clear();
        Scene scene=SceneManager.GetActiveScene();
        if(EditorApplication.isPlayingOrWillChangePlaymode){reason="Saia do Play Mode.";return false;}
        if(!scene.IsValid() || string.IsNullOrEmpty(scene.path)){reason="Abra e salve a cena Sala.";return false;}
        if(floor==null || ceiling==null || tv==null){reason="Selecione o piso Chao_Sala, o teto e a tela da TV atual.";return false;}
        if(floor.gameObject.scene!=scene || ceiling.gameObject.scene!=scene || tv.gameObject.scene!=scene ||
           !floor.gameObject.activeInHierarchy || !tv.gameObject.activeInHierarchy)
        {reason="Use objetos ATIVOS dessa mesma cena.";return false;}
        if(!(floor.name=="Chao_Sala" || floor.name=="Piso_Sala"))
        {reason="BLOQUEADO: o piso precisa ser Chao_Sala ou Piso_Sala, nunca o teto.";return false;}
        if(ceiling.name!="Teto_Completo_Sala")
        {reason="BLOQUEADO: selecione Teto_Completo_Sala como LIMITE superior.";return false;}
        f.room=floor.bounds; f.ground=f.room.max.y; f.roof=ceiling.bounds.min.y;
        if(f.room.size.x<5f || f.room.size.z<5f || f.room.size.y>.9f || f.roof-f.ground<2.7f)
        {reason="Piso ou teto invalido: confira o objeto Chao_Sala da cena e a altura livre.";return false;}
        if(!InsideXZ(tv.bounds.center,f.room,.35f) || tv.bounds.min.y<f.ground-.03f || tv.bounds.max.y>f.roof-.10f)
        {reason="A TV escolhida precisa estar DENTRO da sala e abaixo do teto.";return false;}
        if(tv.bounds.size.y<.25f || tv.bounds.size.y>1.7f || tv.bounds.size.x>3.3f)
        {reason="O objeto selecionado nao parece ser a tela da TV. Escolha TV_Tela_24.";return false;}

        // Choose the room wall closest to the TV (only in X/Z), never from a roof or outside anchor.
        Vector3 t=tv.bounds.center; Bounds b=f.room;
        float[] distances={t.x-b.min.x,b.max.x-t.x,t.z-b.min.z,b.max.z-t.z};
        int side=Array.IndexOf(distances,distances.Min());
        f.inward=side==0?Vector3.right:side==1?Vector3.left:side==2?Vector3.forward:Vector3.back;
        f.right=Vector3.Cross(Vector3.up,f.inward);
        f.orientation=Quaternion.LookRotation(f.inward,Vector3.up);
        Vector3 anchor=t; anchor.y=f.ground;
        if(side==0) anchor.x=b.min.x+.17f;
        else if(side==1) anchor.x=b.max.x-.17f;
        else if(side==2) anchor.z=b.min.z+.17f;
        else anchor.z=b.max.z-.17f;
        f.origin=anchor;

        List<Renderer> others=Renderers(scene).ToList();
        // C# nao permite capturar um parametro out (f) em lambdas (CS1628).
        // Use uma copia local somente na fase de identificacao dos moveis.
        Frame detectionFrame = f;
        Func<Renderer,bool> isSofa = r =>
            (Path(r).Contains("sofa") || Path(r).Contains("poltrona")) &&
            (r.name.ToLowerInvariant().Contains("assento") || r.name.ToLowerInvariant().Contains("base")) &&
            r.bounds.size.y<.95f && Mathf.Abs(r.bounds.min.y-detectionFrame.ground)<.45f;
        Func<Renderer,bool> isCabinet = r =>
            (Path(r).Contains("estante") || Path(r).Contains("vitrine") || Path(r).Contains("armario")) &&
            r.bounds.size.y>1.40f && Mathf.Abs(r.bounds.min.y-detectionFrame.ground)<.50f;
        // A local object must be in the SAME TV-wall strip (not a sofa on the other side of the house).
        Func<Renderer,bool> sofaIsHere = r =>
        {
            Vector3 local=Quaternion.Inverse(detectionFrame.orientation)*(r.bounds.center-detectionFrame.origin);
            return local.x<-.48f && local.x>-4.4f && local.z>=-.25f && local.z<2.85f;
        };
        Func<Renderer,bool> cabinetIsHere = r =>
        {
            Vector3 local=Quaternion.Inverse(detectionFrame.orientation)*(r.bounds.center-detectionFrame.origin);
            return local.x>.65f && local.x<5.1f && local.z>=-.25f && local.z<2.85f;
        };
        Renderer nearSofa=others.Where(r=>isSofa(r) && sofaIsHere(r))
            .OrderBy(r=>HorizontalDistance(r.bounds.center,t)).FirstOrDefault();
        Renderer nearCabinet=others.Where(r=>isCabinet(r) && cabinetIsHere(r))
            .OrderBy(r=>HorizontalDistance(r.bounds.center,t)).FirstOrDefault();
        f.existingSofa=nearSofa!=null && HorizontalDistance(nearSofa.bounds.center,t)<4.5f;
        f.existingHighCabinet=nearCabinet!=null && HorizontalDistance(nearCabinet.bounds.center,t)<5.2f;
        f.sofaName=f.existingSofa?nearSofa.name:"nenhum proximo";
        f.cabinetName=f.existingHighCabinet?nearCabinet.name:"nenhum proximo";
        omissions.Add(f.existingSofa?"Sofa atual preservado: "+f.sofaName:"Nao foi encontrado sofa proximo.");
        omissions.Add(f.existingHighCabinet?"Estante alta preservada: "+f.cabinetName:"Estante alta distante: nao sera movida.");
        omissions.Add("TV atual e rack preservados, sem duplicar.");

        Color blue=new Color(.29f,.43f,.64f), blueDark=new Color(.23f,.32f,.45f);
        Color wood=new Color(.71f,.57f,.40f), dark=new Color(.34f,.25f,.19f);
        Color cream=new Color(.88f,.84f,.78f), white=new Color(.92f,.90f,.86f);
        Color green=new Color(.31f,.52f,.38f), gold=new Color(.76f,.66f,.48f);

        List<PlannedGroup> candidates=new List<PlannedGroup>();
        if(!f.existingSofa && createBlueSofaIfMissing)
        {
            var g=new PlannedGroup("Sofa_Azul_Compacto",true);
            g.Box("Assento",-2.10f,.30f,1.07f,1.45f,.60f,.88f,blue,true,true);
            g.Box("Encosto",-2.10f,.69f,.73f,1.45f,.55f,.17f,blue);
            g.Box("Braco_E",-2.78f,.46f,1.07f,.14f,.58f,.85f,blueDark);
            g.Box("Braco_D",-1.42f,.46f,1.07f,.14f,.58f,.85f,blueDark);
            candidates.Add(g);
        }
        else if(f.existingSofa) omissions.Add("Sofa azul: nao sera duplicado.");

        var plant=new PlannedGroup("Planta_Vaso_Branco",false);
        plant.Box("Vaso_Branco",-3.08f,.25f,.45f,.30f,.50f,.30f,white);
        plant.Box("Tronco",-3.08f,.59f,.45f,.11f,.24f,.11f,dark,false);
        plant.Box("Folhagem",-3.08f,1.02f,.45f,.55f,.67f,.55f,green,false);
        candidates.Add(plant);

        var lamp=new PlannedGroup("Abajur_e_Mesa_Lateral",false);
        lamp.Box("Mesa_Apoio",-1.25f,.35f,.58f,.46f,.70f,.46f,wood,true,true);
        lamp.Box("Base_Abajur",-1.25f,.76f,.58f,.23f,.11f,.23f,dark,false);
        lamp.Box("Haste",-1.25f,1.04f,.58f,.07f,.45f,.07f,gold,false);
        lamp.Box("Cupula",-1.25f,1.35f,.58f,.37f,.23f,.37f,cream,false);
        candidates.Add(lamp);

        var book=new PlannedGroup("Estante_Baixa_Livros",false);
        float bookX=1.57f, bookZ=.62f;
        book.Box("Lateral_E",bookX-.44f,.55f,bookZ,.09f,1.10f,.40f,wood,true,true);
        book.Box("Lateral_D",bookX+.44f,.55f,bookZ,.09f,1.10f,.40f,wood,true,true);
        book.Box("Base",bookX,.07f,bookZ,.98f,.14f,.40f,wood,true,true);
        book.Box("Prateleira",bookX,.55f,bookZ,.91f,.07f,.36f,wood,true,true);
        book.Box("Tampo_Escalavel",bookX,1.15f,bookZ,1.02f,.10f,.45f,dark,true,true);
        for(int i=0;i<5;i++)book.Box("Livro_"+(i+1),bookX-.33f+i*.16f,.35f,bookZ,.12f,.38f,.28f,i%2==0?blueDark:gold,false);
        candidates.Add(book);

        var pouf=new PlannedGroup("Pufe_Primeiro_Degrau",false);
        pouf.Box("Pufe",-.83f,.21f,1.63f,.52f,.42f,.48f,blue,true,true);
        candidates.Add(pouf);

        if(!f.existingHighCabinet && createTallBookcaseIfMissing)
        {
            var high=new PlannedGroup("Estante_Alta_Anos2000",false);
            float x=3.0f,z=.49f;
            high.Box("Lateral_E",x-.43f,1.12f,z,.08f,2.24f,.43f,dark,true,true);
            high.Box("Lateral_D",x+.43f,1.12f,z,.08f,2.24f,.43f,dark,true,true);
            high.Box("Fundo",x,1.12f,z-.18f,.88f,2.24f,.07f,wood);
            high.Box("Base",x,.05f,z,.88f,.10f,.43f,dark,true,true);
            for(int i=0;i<3;i++)high.Box("Prat_"+i,x,.55f+i*.52f,z,.83f,.07f,.40f,wood,true,true);
            high.Box("Topo",x,2.22f,z,.94f,.12f,.46f,dark,true,true);
            candidates.Add(high);
        }
        else if(f.existingHighCabinet) omissions.Add("Estante alta existente mantida no lugar.");

        if(createHangingShelves)
        {
            var shelf1=new PlannedGroup("Prateleira_Penduravel_Acesso_1",false);
            shelf1.Box("TampoPenduravel",.85f,1.55f,.19f,1.0f,.11f,.36f,wood,true,false,true);
            shelf1.Box("Suporte_A",.60f,1.38f,.18f,.08f,.24f,.12f,dark,false);
            shelf1.Box("Suporte_B",1.10f,1.38f,.18f,.08f,.24f,.12f,dark,false);
            candidates.Add(shelf1);
            var shelf2=new PlannedGroup("Prateleira_Penduravel_Acesso_2",false);
            shelf2.Box("TampoPenduravel",2.15f,1.89f,.19f,1.0f,.11f,.36f,wood,true,false,true);
            shelf2.Box("Suporte_A",1.90f,1.72f,.18f,.08f,.24f,.12f,dark,false);
            shelf2.Box("Suporte_B",2.40f,1.72f,.18f,.08f,.24f,.12f,dark,false);
            candidates.Add(shelf2);
        }

        List<Bounds> occupied=new List<Bounds>();
        List<Renderer> blockers=others.Where(IsPhysicalBlocker).ToList();
        foreach(PlannedGroup original in candidates)
        {
            bool success=false;
            // Small local translations only. Never place furniture off the floor or through the roof.
            Vector2[] shifts=original.name.StartsWith("Prateleira")
                ? new[]{Vector2.zero,new Vector2(-.32f,0f),new Vector2(.32f,0f)}
                : new[]{Vector2.zero,new Vector2(-.38f,0f),new Vector2(.38f,0f),
                    new Vector2(0f,.28f),new Vector2(-.62f,.32f),new Vector2(.62f,.32f),
                    new Vector2(0f,.65f)};
            foreach(Vector2 shift in shifts)
            {
                if(!AllFit(original,shift,f)) continue;
                if(HasOverlap(original,shift,f,blockers,occupied)) continue;
                foreach(Part p in original.parts) p.localPos += new Vector3(shift.x,0f,shift.y);
                groups.Add(original);
                foreach(Part p in original.parts)
                    if(p.collide) occupied.Add(ToWorldBounds(p,f));
                success=true;
                break;
            }
            if(!success)
            {
                if(original.required)
                {reason="Nao ha espaco livre para um sofa nesta parede. Desmarque 'Criar sofa se faltar' " +
                        "ou escolha uma TV com mais area disponivel. Nenhuma alteracao sera feita.";return false;}
                omissions.Add("Sem espaco: "+original.name+" (nao sera criado sobre outros moveis).");
            }
        }
        reason="PISO e TETO corretos. TV usada como ancora; " + groups.Count +
            " grupos novos cabem nesta sala. Sofa/armario distantes nao bloqueiam a ferramenta. " +
            "Veja os contornos na Scene View antes de aplicar.";
        return groups.Count>0;
    }

    private static string Path(Renderer r)
    {
        string n=r.name.ToLowerInvariant();
        for(Transform t=r.transform.parent;t!=null;t=t.parent)n=t.name.ToLowerInvariant()+"/"+n;
        return n;
    }
    private static float HorizontalDistance(Vector3 a,Vector3 b)
    { a.y=0f;b.y=0f;return Vector3.Distance(a,b); }
    private static bool InsideXZ(Vector3 p,Bounds b,float margin)
    { return p.x>b.min.x+margin && p.x<b.max.x-margin && p.z>b.min.z+margin && p.z<b.max.z-margin; }
    private static Bounds ToWorldBounds(Part p,Frame f)
    {
        Vector3 center=f.origin+f.orientation*p.localPos;
        Vector3 right=f.orientation*Vector3.right,forward=f.orientation*Vector3.forward;
        Vector3 size=new Vector3(Mathf.Abs(right.x)*p.scale.x+Mathf.Abs(forward.x)*p.scale.z,
            p.scale.y,Mathf.Abs(right.z)*p.scale.x+Mathf.Abs(forward.z)*p.scale.z);
        return new Bounds(center,size);
    }
    private static bool AllFit(PlannedGroup g,Vector2 shift,Frame f)
    {
        foreach(Part p in g.parts)
        {
            Part tmp=new Part(p.name,p.localPos+new Vector3(shift.x,0f,shift.y),p.scale,p.color,p.collide,p.climbable,p.hang);
            Bounds b=ToWorldBounds(tmp,f);
            if(b.min.x<f.room.min.x+.13f || b.max.x>f.room.max.x-.13f ||
               b.min.z<f.room.min.z+.13f || b.max.z>f.room.max.z-.13f ||
               b.min.y<f.ground-.025f || b.max.y>f.roof-.15f) return false;
        }
        return true;
    }
    private static bool HasOverlap(PlannedGroup g,Vector2 shift,Frame f,List<Renderer> existing,List<Bounds> planned)
    {
        // Each group consists of intentional internal intersections. Check only against OTHER objects.
        foreach(Part p in g.parts)
        {
            if(!p.collide)continue;
            Part tmp=new Part(p.name,p.localPos+new Vector3(shift.x,0f,shift.y),p.scale,p.color,p.collide,p.climbable,p.hang);
            Bounds b=ToWorldBounds(tmp,f); b.Expand(-.055f);
            foreach(Renderer r in existing)
                if(r.bounds.Intersects(b)) return true;
            foreach(Bounds old in planned)
            {
                Bounds check=old; check.Expand(-.055f);
                if(check.Intersects(b))return true;
            }
        }
        return false;
    }
    private static bool IsPhysicalBlocker(Renderer r)
    {
        string path=Path(r);
        if(path.Contains("25b_saladeestar_ancoratv") || path.Contains("25_composicaosala_referencia"))return false;
        if(path.Contains("chao")||path.Contains("piso")||path.Contains("floor")||
           path.Contains("teto")||path.Contains("parede")||path.Contains("wall")||
           path.Contains("porta")||path.Contains("janela")||path.Contains("tapete")||
           path.Contains("corredor")||path.Contains("planta_"))return false;
        if(r.bounds.size.x<.08f && r.bounds.size.y<.08f && r.bounds.size.z<.08f)return false;
        return r.bounds.size.y>.07f;
    }
    private void DrawPreview(SceneView scene)
    {
        if(!showPreview || !frameValid) return;
        Handles.color=new Color(.13f,.80f,.50f,.8f);
        foreach(PlannedGroup g in preview)
            foreach(Part p in g.parts)
                if(p.collide)
                {
                    Bounds b=ToWorldBounds(p,frame);
                    Handles.DrawWireCube(b.center,b.size);
                }
        if(tv!=null)
        { Handles.color=Color.cyan; Handles.DrawWireCube(tv.bounds.center,tv.bounds.size); }
    }
    private void Apply()
    {
        if(!Prepare(out Frame f,preview,skipped,out string why))
        { EditorUtility.DisplayDialog("Correcao 25B",why,"OK");return; }
        if(!EditorUtility.DisplayDialog("Confirmar composicao local",
            "Criar "+preview.Count+" grupos somente nas areas LIVRES perto da TV?\n\n"+
            "Nao move TV, sofa existente, estante existente, paredes ou biscoitos.\n"+
            "Cria backup e permite Undo.\n\n"+
            "Piso: "+floor.name+" | Teto: "+ceiling.name,"Criar backup e aplicar","Cancelar"))return;
        Scene scene=SceneManager.GetActiveScene();
        if(!AssetDatabase.IsValidFolder(Scenes))
        {EditorUtility.DisplayDialog("Correcao 25B","Nao existe a pasta "+Scenes+". Salve a cena do projeto antes.","OK");return;}
        string backup=AssetDatabase.GenerateUniqueAssetPath(Scenes+"/Sala_BACKUP_Antes25B.unity");
        if(!EditorSceneManager.SaveScene(scene,backup,true))
        {EditorUtility.DisplayDialog("Correcao 25B","Falha ao salvar backup. A cena nao foi alterada.","OK");return;}
        int undo=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Correcao 25B - Compor sala perto da TV");
        try
        {
            Transform old=FindInScene(scene,RootName);
            if(old!=null) Undo.DestroyObjectImmediate(old.gameObject);
            var root=new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root,"Criar grupo 25B");
            root.transform.position=f.origin;
            root.transform.rotation=f.orientation;
            root.transform.localScale=Vector3.one;
            var partsByGroup=new Dictionary<string,GameObject>();
            var climbables=new List<Collider>();
            foreach(PlannedGroup g in preview)
            {
                var parent=new GameObject(g.name);
                Undo.RegisterCreatedObjectUndo(parent,"Criar "+g.name);
                parent.transform.SetParent(root.transform,false);
                foreach(Part p in g.parts)
                {
                    var go=GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Undo.RegisterCreatedObjectUndo(go,"Criar "+p.name);
                    go.name=p.name;
                    go.transform.SetParent(parent.transform,false);
                    go.transform.localPosition=p.localPos;
                    go.transform.localRotation=Quaternion.identity;
                    go.transform.localScale=p.scale;
                    Renderer renderer=go.GetComponent<Renderer>();
                    if(renderer!=null)renderer.sharedMaterial=GetMaterial(g.name+"_"+p.name,p.color);
                    Collider col=go.GetComponent<Collider>();
                    if(col!=null) col.enabled=p.collide;
                    if(p.climbable && col!=null)climbables.Add(col);
                    if(p.hang)AttachHangComponent(go);
                    if(p.hang)partsByGroup[g.name]=go;
                }
            }
            if(partsByGroup.TryGetValue("Prateleira_Penduravel_Acesso_1",out GameObject a) &&
               partsByGroup.TryGetValue("Prateleira_Penduravel_Acesso_2",out GameObject b))
                AttachHangConnection(a,b);
            RegisterClimbables(climbables);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject=root;
            EditorGUIUtility.PingObject(root);
            EditorUtility.DisplayDialog("Correcao 25B aplicada",
                "Composicao criada usando Chao_Sala e a TV existente.\n"+
                "Grupos criados: "+preview.Count+"\n\nBackup: "+backup+"\n\n"+
                "Teste o percurso no Play Mode. As prateleiras novas so aparecem onde havia espaco livre.","OK");
            Close();
        }
        catch(Exception ex)
        {
            Debug.LogError("Falha na Correcao 25B: "+ex);
            Undo.RevertAllDownToGroup(undo);
            EditorUtility.DisplayDialog("Correcao 25B",
                "Ocorreu um erro; as criacoes deste passo foram desfeitas.\nBackup: "+backup,"OK");
        }
    }

    private static Transform FindInScene(Scene s,string n)
    {
        foreach(GameObject r in s.GetRootGameObjects())
            foreach(Transform t in r.GetComponentsInChildren<Transform>(true))
                if(t.name.Equals(n,StringComparison.Ordinal))return t;
        return null;
    }
    private static Material GetMaterial(string name,Color c)
    {
        if(!AssetDatabase.IsValidFolder("Assets/_SausageRun3D"))AssetDatabase.CreateFolder("Assets","_SausageRun3D");
        if(!AssetDatabase.IsValidFolder(Materials))AssetDatabase.CreateFolder("Assets/_SausageRun3D","Materials");
        string file=Materials+"/25B_"+name.Replace(' ','_')+".mat";
        Material m=AssetDatabase.LoadAssetAtPath<Material>(file);
        if(m==null)
        {
            Shader shader=Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Simple Lit") ?? Shader.Find("Standard");
            m=new Material(shader);
            AssetDatabase.CreateAsset(m,file);
        }
        if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
        if(m.HasProperty("_Color"))m.SetColor("_Color",c);
        EditorUtility.SetDirty(m);
        return m;
    }
    private static Type FindType(string simpleName)
    {
        foreach(var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type t=null;
            try {t=a.GetTypes().FirstOrDefault(x=>x.Name.Equals(simpleName,StringComparison.Ordinal));}
            catch(ReflectionTypeLoadException e){t=e.Types.FirstOrDefault(x=>x!=null && x.Name.Equals(simpleName,StringComparison.Ordinal));}
            catch {continue;}
            if(t!=null)return t;
        }
        return null;
    }
    private static void SetFieldOrProperty(object instance,string name,object value)
    {
        if(instance==null)return;
        Type t=instance.GetType();
        FieldInfo fi=t.GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        if(fi!=null && (value==null || fi.FieldType.IsInstanceOfType(value) || fi.FieldType==value.GetType())) {fi.SetValue(instance,value);return;}
        PropertyInfo p=t.GetProperty(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);
        if(p!=null && p.CanWrite && (value==null || p.PropertyType.IsInstanceOfType(value) || p.PropertyType==value.GetType()))p.SetValue(instance,value,null);
    }
    private static void AttachHangComponent(GameObject go)
    {
        Type t=FindType("BordaPenduravel");
        if(t==null || !typeof(Component).IsAssignableFrom(t))return;
        Component hang=go.GetComponent(t) ?? Undo.AddComponent(go,t);
        SetFieldOrProperty(hang,"permiteSubir",true);
        SetFieldOrProperty(hang,"alturaMinimaOrigem",.65f);
        SetFieldOrProperty(hang,"distanciaMaxima",.85f);
    }
    private static void AttachHangConnection(GameObject a,GameObject b)
    {
        Type t=FindType("ConexaoPendurada");
        Type border=FindType("BordaPenduravel");
        if(t==null || border==null || !typeof(Component).IsAssignableFrom(t))return;
        Component ba=a.GetComponent(border),bb=b.GetComponent(border);
        if(ba==null || bb==null)return;
        Component ca=a.GetComponent(t) ?? Undo.AddComponent(a,t);
        Component cb=b.GetComponent(t) ?? Undo.AddComponent(b,t);
        SetFieldOrProperty(ca,"proximaEsquerda",bb);
        SetFieldOrProperty(ca,"proximaDireita",bb);
        SetFieldOrProperty(cb,"proximaEsquerda",ba);
        SetFieldOrProperty(cb,"proximaDireita",ba);
        SetFieldOrProperty(ca,"alcanceMaximo",1.50f);
        SetFieldOrProperty(cb,"alcanceMaximo",1.50f);
        SetFieldOrProperty(ca,"diferencaMaximaDeAltura",.40f);
        SetFieldOrProperty(cb,"diferencaMaximaDeAltura",.40f);
    }
    private static void RegisterClimbables(List<Collider> extras)
    {
        Type t=FindType("ScoobyEscalada");
        if(t==null || !typeof(Component).IsAssignableFrom(t))return;
        Component[] all=UnityEngine.Object.FindObjectsByType<Component>(FindObjectsInactive.Exclude,FindObjectsSortMode.None);
        Component player=all.FirstOrDefault(c=>c!=null && c.GetType()==t);
        if(player==null)return;
        SerializedObject so=new SerializedObject(player);
        SerializedProperty arr=so.FindProperty("objetosEscalaveisExtras");
        if(arr==null || !arr.isArray)return;
        var list=new List<Collider>();
        for(int i=0;i<arr.arraySize;i++)
        {
            var c=arr.GetArrayElementAtIndex(i).objectReferenceValue as Collider;
            if(c!=null && c.enabled && c.gameObject.activeInHierarchy && !list.Contains(c))list.Add(c);
        }
        foreach(Collider c in extras)if(c!=null && !list.Contains(c))list.Add(c);
        arr.arraySize=list.Count;
        for(int i=0;i<list.Count;i++)arr.GetArrayElementAtIndex(i).objectReferenceValue=list[i];
        so.ApplyModifiedProperties();
    }
}
#endif
