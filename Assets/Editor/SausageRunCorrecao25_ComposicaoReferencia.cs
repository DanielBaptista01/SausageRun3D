#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 25: completa a composicao da regiao da TV de acordo com a imagem de referencia.
/// A TV, a poltrona azul, a escrivaninha e o armario alto sao APROVEITADOS, nao duplicados.
/// Toda geometria nova e posicionada em coordenadas de mundo, entre a face superior
/// de Chao_Sala e a face inferior de Teto_Completo_Sala.
/// </summary>
public sealed class SausageRunCorrecao25_ComposicaoReferencia : EditorWindow
{
    const string Menu = "Sausage Run/25 - Compor sala igual a referencia (DENTRO DO MAPA)";
    const string Group = "25_ComposicaoSala_Referencia";
    const string MaterialFolder = "Assets/_SausageRun3D/Materials";
    const float Margin = .14f;

    Renderer piso;
    Renderer teto;
    Renderer tv;
    Renderer sofa;
    Renderer estante;
    Renderer escrivaninha;

    bool substituirPlantaAntiga = true;
    bool manterBiscoito = true;
    bool mostrarPrevia = true;
    Vector2 scroll;
    string estado = "Use Detectar e confira todos os objetos antes de aplicar.";
    readonly List<Bounds> previa = new List<Bounds>();

    struct Eixos
    {
        public Vector3 direita;
        public Vector3 dentro;
        public Vector3 parede;
        public float chaoY, tetoY;
        public Bounds pisoBounds;
        public float sofaX, tvX, armarioX;
        public Vector3 origem;
    }

    struct Item
    {
        public string nome;
        public Vector3 centro;
        public Vector3 dimensoes;
        public Quaternion rot;
        public Color cor;
        public bool collider;
        public bool escalavel;
        public bool esfera;

        public Bounds bounds
        {
            get
            {
                Matrix4x4 m=Matrix4x4.Rotate(rot);
                Vector3 size=new Vector3(
                    Mathf.Abs(m.m00)*dimensoes.x+Mathf.Abs(m.m01)*dimensoes.y+Mathf.Abs(m.m02)*dimensoes.z,
                    Mathf.Abs(m.m10)*dimensoes.x+Mathf.Abs(m.m11)*dimensoes.y+Mathf.Abs(m.m12)*dimensoes.z,
                    Mathf.Abs(m.m20)*dimensoes.x+Mathf.Abs(m.m21)*dimensoes.y+Mathf.Abs(m.m22)*dimensoes.z);
                return new Bounds(centro,size);
            }
        }
        public Item(string n, Vector3 c, Vector3 d, Color co, bool col = true, bool esc = false, bool sphere = false)
        {
            nome=n; centro=c; dimensoes=d; cor=co; collider=col; escalavel=esc; esfera=sphere;
            rot=Quaternion.identity;
        }
    }

    [MenuItem(Menu)]
    public static void Abrir()
    {
        var w=GetWindow<SausageRunCorrecao25_ComposicaoReferencia>(true, "Correcao 25 - Sala de estar", true);
        w.minSize=new Vector2(640, 570);
        w.Detectar();
        w.Show();
    }

    void OnEnable() { SceneView.duringSceneGui += DesenharPrevia; }
    void OnDisable() { SceneView.duringSceneGui -= DesenharPrevia; }

    void OnGUI()
    {
        scroll=EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(7);
        EditorGUILayout.LabelField("ETAPA 25  |  Reproduzir a composicao da segunda imagem", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Manter: TV existente, rack, sofa/poltrona azul, escrivaninha, estante alta, " +
            "prateleiras e rampa. Adicionar: planta em vaso branco, abajur, aparador baixo, " +
            "livreiro baixo e dois apoios para escalar.\n" +
            "O piso REAL e obrigatorio. Nada sera criado acima do teto ou fora do piso.", MessageType.Info);
        GUILayout.Space(6);
        if (GUILayout.Button("DETECTAR OBJETOS DA CENA", GUILayout.Height(29))) Detectar();
        piso=(Renderer)EditorGUILayout.ObjectField("Piso real: Chao_Sala",piso,typeof(Renderer),true);
        teto=(Renderer)EditorGUILayout.ObjectField("Teto: Teto_Completo_Sala",teto,typeof(Renderer),true);
        tv=(Renderer)EditorGUILayout.ObjectField("TV existente (tela preta)",tv,typeof(Renderer),true);
        sofa=(Renderer)EditorGUILayout.ObjectField("Sofa azul / assento da poltrona",sofa,typeof(Renderer),true);
        estante=(Renderer)EditorGUILayout.ObjectField("Armario alto do biscoito",estante,typeof(Renderer),true);
        escrivaninha=(Renderer)EditorGUILayout.ObjectField("Escrivaninha ja criada (opcional)",escrivaninha,typeof(Renderer),true);
        GUILayout.Space(6);
        substituirPlantaAntiga=EditorGUILayout.ToggleLeft("Substituir somente a planta antiga da Correcao 24, se existir",substituirPlantaAntiga);
        manterBiscoito=EditorGUILayout.ToggleLeft("Preservar o biscoito atual e os cinco objetivos (recomendado)",manterBiscoito);
        mostrarPrevia=EditorGUILayout.ToggleLeft("Mostrar contornos da regiao na Scene View",mostrarPrevia);
        GUILayout.Space(7);

        bool valido=Calcular(out Eixos eixos, out List<Item> items, out string falha);
        if (valido)
        {
            previa.Clear();
            foreach (Item it in items) previa.Add(it.bounds);
        }
        else previa.Clear();
        estado=valido ? "VALIDADO. " + items.Count + " pecas formam os novos moveis. " +
            "O piso nao e o teto; a TV, sofa e armario estao dentro da sala. " +
            "Os volumes principais foram verificados. Confira os contornos antes de aplicar." : falha;
        EditorGUILayout.HelpBox(estado, valido ? MessageType.Info : MessageType.Warning);
        if (GUILayout.Button("FOCAR TV NA SCENE VIEW", GUILayout.Height(25)) && tv != null)
        {
            Selection.activeObject=tv.gameObject;
            SceneView.lastActiveSceneView?.FrameSelected();
        }
        GUI.enabled=valido && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("APLICAR COM BACKUP - SEM DUPLICAR A TV", GUILayout.Height(42))) Aplicar(eixos,items);
        GUI.enabled=true;
        GUILayout.Space(8);
        EditorGUILayout.HelpBox(
            "Se a deteccao selecionar uma plataforma no lugar do sofa, corrija arrastando o Assento azul da Hierarchy. " +
            "Nunca selecione Teto_Completo_Sala no campo Piso. " +
            "Os moveis da Etapa 25 podem ser removidos desativando o grupo '"+Group+"'.",MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    static bool MesmoScene(Renderer r,Scene s) { return r != null && r.gameObject.scene == s && r.gameObject.activeInHierarchy; }
    static string Nome(Renderer r) { return r==null ? "nao encontrado" : r.name; }

    void Detectar()
    {
        var s=SceneManager.GetActiveScene();
        List<Renderer> all=Renderers(s).Where(r=>r!=null && r.gameObject.activeInHierarchy).ToList();
        piso=Escolher(all,new[]{"Chao_Sala", "Piso_Sala"});
        teto=Escolher(all,new[]{"Teto_Completo_Sala"});
        tv=Escolher(all,new[]{"TV_Tela_24", "TV_Tela", "Rack_TV_Tela", "TV_Tela_17", "Televisao_Tela"});
        sofa=Escolher(all,new[]{"Poltrona_Fundo_Assento", "Sofa_Lateral_Assento", "Sofa_Principal_Assento", "Sofa_2Lugares_Assento", "Assento"},
            r=>r.bounds.size.y<1f && r.bounds.size.x>.55f && r.bounds.min.y<4f);
        estante=Escolher(all,new[]{"Vitrine_Direita_Corpo", "Estante_Alta_Fundo_Corpo", "Estante_CantoEsquerdo_Corpo", "Armario_Biscoito", "Armario_Alto"},
            r=>r.bounds.size.y>1.3f);
        escrivaninha=Escolher(all,new[]{"Escrivaninha_Tampo", "Escrivaninha_Tampo_22B", "Tampo_Escrivaninha"});
        if (piso != null)
        {
            // Se ha varias opcoes, manter apenas elementos ativos e sobre o piso real.
            if (sofa == null) sofa=all.Where(r=>Trilha(r).ToLowerInvariant().Contains("sofa") && r.name.ToLowerInvariant().Contains("assento"))
                .Where(r=>Perto(r.bounds.center,piso.bounds,0.0f)).OrderBy(r=> tv ? Vector3.Distance(r.bounds.center,tv.bounds.center):0f).FirstOrDefault();
            if (estante == null) estante=all.Where(r=>r.bounds.size.y>1.4f &&
                (Trilha(r).ToLowerInvariant().Contains("estante") || Trilha(r).ToLowerInvariant().Contains("vitrine")))
                .Where(r=>Perto(r.bounds.center,piso.bounds,.05f)).OrderBy(r=>tv ? Vector3.Distance(r.bounds.center,tv.bounds.center):0f).FirstOrDefault();
        }
        estado="Detectado: Piso="+Nome(piso)+", Teto="+Nome(teto)+", TV="+Nome(tv)+
            ", Sofa="+Nome(sofa)+", Armario="+Nome(estante)+", Escrivaninha="+Nome(escrivaninha)+".";
        Repaint();
    }

    static Renderer Escolher(List<Renderer> all,string[] nomes,Func<Renderer,bool> filtro=null)
    {
        foreach (string nome in nomes)
        {
            var rs=all.Where(r=>r.name.Equals(nome,StringComparison.OrdinalIgnoreCase) && (filtro==null || filtro(r))).ToList();
            // Evitar pegar componentes de grupos antigos desativados.
            if (rs.Count>0) return rs[0];
        }
        return null;
    }

    static string Trilha(Renderer r)
    {
        if (r==null)return "";
        string p=r.name;
        for(Transform t=r.transform.parent;t!=null;t=t.parent)p=t.name+"/"+p;
        return p;
    }
    static List<Renderer> Renderers(Scene s)
    {
        var result=new List<Renderer>();
        if(!s.IsValid())return result;
        foreach(var go in s.GetRootGameObjects())result.AddRange(go.GetComponentsInChildren<Renderer>(true));
        return result;
    }
    static bool Perto(Vector3 p,Bounds b,float margem)
    {
        return p.x>b.min.x+margem && p.x<b.max.x-margem && p.z>b.min.z+margem && p.z<b.max.z-margem;
    }

    bool Calcular(out Eixos e,out List<Item> itens,out string erro)
    {
        e=new Eixos(); itens=new List<Item>(); erro="";
        Scene scene=SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode){erro="Saia do Play Mode.";return false;}
        if(!scene.IsValid() || string.IsNullOrEmpty(scene.path)){erro="Abra e salve a cena Sala.";return false;}
        if(!MesmoScene(piso,scene)||!MesmoScene(teto,scene)||!MesmoScene(tv,scene)||
           !MesmoScene(sofa,scene)||!MesmoScene(estante,scene))
        {erro="Preencha os 5 campos obrigatorios com objetos ATIVOS da cena Sala.";return false;}
        if(!piso.name.Equals("Chao_Sala",StringComparison.OrdinalIgnoreCase) &&
           !piso.name.Equals("Piso_Sala",StringComparison.OrdinalIgnoreCase))
        {erro="BLOQUEADO: piso nao e Chao_Sala/Piso_Sala. Teto nunca serve como referencia.";return false;}
        if(!teto.name.Equals("Teto_Completo_Sala",StringComparison.OrdinalIgnoreCase))
        {erro="Selecione Teto_Completo_Sala como limite superior.";return false;}
        Bounds room=piso.bounds, ceiling=teto.bounds, sb=sofa.bounds, cb=estante.bounds, tb=tv.bounds;
        if(room.size.x<5f||room.size.z<5f||room.size.y>.85f)
        {erro="O objeto selecionado nao parece ser o chao horizontal da sala.";return false;}
        float ground=room.max.y, roof=ceiling.min.y;
        if(roof-ground<2.5f)
        {erro="Altura livre insuficiente: selecione o piso e o teto reais.";return false;}
        if(!Perto(tb.center,room,.15f)||!Perto(sb.center,room,.15f)||!Perto(cb.center,room,.15f))
        {erro="TV, sofa e armario precisam estar dentro de Chao_Sala. Verifique a selecao.";return false;}
        if(Mathf.Abs(sb.min.y-ground)>.80f||Mathf.Abs(cb.min.y-ground)>.85f)
        {erro="Sofa/armario nao estao no nivel do piso. Selecione os moveis corretos, nao uma plataforma.";return false;}
        if(cb.size.y<1.45f || cb.size.y>roof-ground+.25f)
        {erro="A estante escolhida nao tem altura de um armario real.";return false;}
        if(tb.size.y<.25f || tb.size.y>1.7f || tb.size.x>3f || tb.size.z>3f)
        {erro="A TV escolhida nao parece ser a tela existente. Arraste TV_Tela_24 ou equivalente.";return false;}
        if(Vector3.Distance(sb.center,cb.center)>8.5f || Vector3.Distance(tb.center,cb.center)>6.5f)
        {erro="Referencias muito distantes: selecione sofa, TV e armario da mesma parede.";return false;}
        if(escrivaninha!=null && (!MesmoScene(escrivaninha,scene)||!Perto(escrivaninha.bounds.center,room,.10f)))
        {erro="A escrivaninha opcional selecionada nao esta dentro do piso. Remova a referencia.";return false;}

        // Escolhe o eixo horizontal que liga TV -> armario. Por isso a composicao
        // funciona tanto em paredes X quanto Z sem coordenadas fixas do Unity.
        Vector3 horizontal=cb.center-tb.center;
        bool aoLongoX=Mathf.Abs(horizontal.x)>=Mathf.Abs(horizontal.z);
        Vector3 dir=aoLongoX ? (horizontal.x>=0?Vector3.right:Vector3.left) :
                                    (horizontal.z>=0?Vector3.forward:Vector3.back);
        Vector3 inside=aoLongoX ? (tb.center.z>=room.center.z?Vector3.back:Vector3.forward) :
                                       (tb.center.x>=room.center.x?Vector3.left:Vector3.right);
        e.direita=dir; e.dentro=inside; e.chaoY=ground; e.tetoY=roof; e.pisoBounds=room;
        e.parede=-inside;
        // Origem da composicao = parede verdadeira, nao o centro da TV.
        // Assim as prateleiras sao montadas JUNTO A PAREDE, sem flutuar no meio.
        Vector3 baseTv=new Vector3(tb.center.x,ground,tb.center.z);
        if(aoLongoX)
        {
            float paredeZ=inside.z>0f ? room.min.z : room.max.z;
            baseTv.z=paredeZ+inside.z*.20f;
        }
        else
        {
            float paredeX=inside.x>0f ? room.min.x : room.max.x;
            baseTv.x=paredeX+inside.x*.20f;
        }
        e.origem=baseTv;
        e.sofaX=Vector3.Dot(sb.center-e.origem,dir);
        e.tvX=0f;
        e.armarioX=Vector3.Dot(cb.center-e.origem,dir);
        // Se o sofa foi selecionado do outro lado da TV, precisamos respeitar
        // a ordem da imagem: sofa -> TV -> estante.
        if(e.armarioX<.7f || e.sofaX>-.45f)
        {erro="Selecione os tres objetos na ordem da referencia: sofa a esquerda, TV ao centro, armario a direita.";return false;}
        if(e.armarioX>5.8f || e.sofaX< -5.8f)
        {erro="Os moveis escolhidos estao afastados demais para esta composicao.";return false;}

        Vector3 origemLocal=e.origem;
        Vector3 Pos(float x,float z,float y) { return origemLocal + dir*x + inside*z + Vector3.up*y; }
        Color verde=new Color(.27f,.49f,.35f), branco=new Color(.89f,.89f,.85f),
              madeira=new Color(.65f,.51f,.37f), escuro=new Color(.32f,.24f,.20f),
              bege=new Color(.78f,.67f,.54f), azul=new Color(.27f,.43f,.66f);

        // 1) Vaso/planta: antes da poltrona azul, como na segunda imagem.
        float plantaX=e.sofaX-1.0f;
        float plantaZ=.18f;
        if(!CabePlanta(Pos(plantaX,plantaZ,.60f),room,ground,roof))
        {
            plantaX=e.sofaX+.98f;
            plantaZ=.22f;
        }
        itens.Add(new Item("Planta_Vaso_Branco",Pos(plantaX,plantaZ,.22f),new Vector3(.30f,.44f,.30f),branco));
        itens.Add(new Item("Planta_Tronco",Pos(plantaX,plantaZ,.55f),new Vector3(.10f,.32f,.10f),escuro,false));
        itens.Add(new Item("Planta_Folhagem",Pos(plantaX,plantaZ,.96f),new Vector3(.53f,.61f,.53f),verde,false));

        // 2) Abajur branco em mesa pequena, visivel atras do sofa (estilo anos 2000).
        float abajurX=Mathf.Lerp(e.sofaX,0f,.49f);
        float abajurZ=.04f;
        itens.Add(new Item("Mesa_Abajur_Base",Pos(abajurX,abajurZ,.35f),new Vector3(.40f,.70f,.37f),madeira,true,true));
        itens.Add(new Item("Abajur_Haste",Pos(abajurX,abajurZ,.92f),new Vector3(.08f,.52f,.08f),bege,false));
        itens.Add(new Item("Abajur_Cupula",Pos(abajurX,abajurZ,1.24f),new Vector3(.38f,.25f,.37f),branco,false));

        // 3) Banquinho e gaveteiro/estante baixa para escalar de maneira natural.
        // O gaveteiro fica no vao entre TV e estante, sem interceptar o rack.
        float livroX=Mathf.Lerp(0f,e.armarioX,.64f);
        float livroZ=.84f;
        float livroW=Mathf.Min(.82f,Mathf.Max(.55f,(e.armarioX-1.2f)*.40f));
        itens.Add(new Item("Livraria_Baixa_LadoE",Pos(livroX-livroW*.46f,livroZ,.57f),new Vector3(.07f,1.14f,.38f),madeira,true,true));
        itens.Add(new Item("Livraria_Baixa_LadoD",Pos(livroX+livroW*.46f,livroZ,.57f),new Vector3(.07f,1.14f,.38f),madeira,true,true));
        itens.Add(new Item("Livraria_Baixa_Base",Pos(livroX,livroZ,.07f),new Vector3(livroW,.12f,.41f),madeira,true,true));
        itens.Add(new Item("Livraria_Baixa_Prateleira",Pos(livroX,livroZ,.62f),new Vector3(livroW,.07f,.38f),bege,true,true));
        itens.Add(new Item("Livraria_Baixa_Tampo",Pos(livroX,livroZ,1.16f),new Vector3(livroW+.04f,.10f,.42f),escuro,true,true));
        // Cores dos livros, pequenos e em nichos, para parecer realmente uma estante.
        for(int i=0;i<5;i++)
        {
            Color livro=i%2==0?new Color(.38f,.43f,.55f):new Color(.70f,.50f,.30f);
            itens.Add(new Item("Livro_"+(i+1),Pos(livroX-livroW*.32f+i*.12f,livroZ,.32f),
                new Vector3(.08f,.44f,.24f),livro,false));
        }

        // Um apoio baixo no lado do sofa; nao criar outro sofa/TV.
        float bancoX=Mathf.Lerp(e.sofaX,livroX,.55f);
        itens.Add(new Item("Pufe_Acesso_Azul",Pos(bancoX,1.42f,.22f),new Vector3(.52f,.44f,.48f),azul,true,true));

        // 4) Nichos de parede: degraus curtos e naturais, conectados a estante alta.
        // O primeiro e acessivel a partir da livraria baixa e o segundo continua a subida.
        // Mantem os nichos ENTRE a TV e a estante, sem entrar no corpo do armario.
        float sh1X=Mathf.Max(.90f,livroX-.52f);
        float sh2X=Mathf.Min(e.armarioX-.92f,livroX+.36f);
        if(sh2X-sh1X<.75f)
        {erro="A TV e o armario estao proximos demais para criar prateleiras sem sobreposicao. " +
            "Escolha o armario do biscoito na parede correta.";return false;}

        float h1=1.53f,h2=1.90f;
        float prateleiraZ=.25f;
        // Cada nicho tem uma prancha e dois suportes discretos.
        AddShelf(itens,Pos,sh1X,prateleiraZ,h1,"Prateleira_Acesso_01",.92f,bege);
        AddShelf(itens,Pos,sh2X,prateleiraZ,h2,"Prateleira_Acesso_02",.84f,bege);

        // 5) Quadro discreto, longe do percurso e sem novo rack nem outra TV.
        // Apenas se houver largura suficiente entre o sofa e a TV.
        if(Mathf.Abs(e.sofaX)>2.0f)
        {
            float quadroX=Mathf.Lerp(e.sofaX,0f,.71f);
            itens.Add(new Item("Quadro_Creme",Pos(quadroX,.01f,1.84f),new Vector3(.40f,.38f,.045f),branco,false));
        }

        // Nao criar bola/biscoito novo: preservar o objeto ja configurado.
        // Roda a largura dos moveis para ficar paralela a parede escolhida.
        Quaternion align=Quaternion.LookRotation(inside,Vector3.up);
        for(int k=0;k<itens.Count;k++)
        {
            Item v=itens[k];
            v.rot=align;
            itens[k]=v;
        }

        // Busca posicoes livres de outros moveis sem alterar a TV ou o sofa.
        if(!AjustarSemSobreposicoes(scene,e,itens,out string colisao))
        {erro=colisao;return false;}

        foreach(Item i in itens)
        {
            if (!Cabe(i,room,ground,roof,Margin))
            {erro="A composicao ultrapassaria o piso ou teto na peca '"+i.nome+"'. " +
                "Nada sera criado. Verifique as referencias ou use outra regiao.";return false;}
        }
        return true;
    }

    static void AddShelf(List<Item> items,Func<float,float,float,Vector3> pos,float x,float z,float top,
        string name,float width,Color color)
    {
        items.Add(new Item(name,pos(x,z,top-.055f),new Vector3(width,.11f,.34f),color,true,true));
        items.Add(new Item(name+"_SuporteE",pos(x-width*.28f,z-.08f,top-.17f),new Vector3(.07f,.22f,.08f),color,false));
        items.Add(new Item(name+"_SuporteD",pos(x+width*.28f,z-.08f,top-.17f),new Vector3(.07f,.22f,.08f),color,false));
    }

    static bool CabePlanta(Vector3 c,Bounds floor,float low,float ceiling)
    {
        var b=new Bounds(c,new Vector3(.55f,1.3f,.55f));
        return b.min.x>=floor.min.x+Margin && b.max.x<=floor.max.x-Margin &&
               b.min.z>=floor.min.z+Margin && b.max.z<=floor.max.z-Margin && b.max.y<ceiling-.12f;
    }
    static bool Cabe(Item i,Bounds floor,float ground,float ceiling,float margin)
    {
        Bounds b=i.bounds;
        return b.min.x>=floor.min.x+margin && b.max.x<=floor.max.x-margin &&
               b.min.z>=floor.min.z+margin && b.max.z<=floor.max.z-margin &&
               b.min.y>=ground-.035f && b.max.y<=ceiling-.16f;
    }

    static bool AjustarSemSobreposicoes(Scene scene,Eixos e,List<Item> itens,out string erro)
    {
        erro="";
        // Cada grupo move-se inteiro para preservar a composicao e impedir intersecoes.
        // Peças internas da estante (livros, tampo, laterais) sao tratados como unidade.
        var grupos=new List<Tuple<string,Func<string,bool>,bool>>
        {
            Tuple.Create("Planta",new Func<string,bool>(n=>n.StartsWith("Planta_")),true),
            Tuple.Create("Abajur",new Func<string,bool>(n=>n.StartsWith("Abajur_") || n.StartsWith("Mesa_Abajur_")),false),
            Tuple.Create("Livraria baixa",new Func<string,bool>(n=>n.StartsWith("Livraria_") || n.StartsWith("Livro_")),true),
            Tuple.Create("Pufe",new Func<string,bool>(n=>n.StartsWith("Pufe_")),false),
            Tuple.Create("Prateleira 1",new Func<string,bool>(n=>n.StartsWith("Prateleira_Acesso_01")),false),
            Tuple.Create("Prateleira 2",new Func<string,bool>(n=>n.StartsWith("Prateleira_Acesso_02")),false),
            Tuple.Create("Quadro",new Func<string,bool>(n=>n.StartsWith("Quadro_")),false)
        };
        List<Renderer> ocupantes=Renderers(scene).Where(r=>r!=null && r.gameObject.activeInHierarchy)
            .Where(r=>!IgnorarComoObstaculo(r)).ToList();
        List<Bounds> novos=new List<Bounds>();
        foreach(var grupo in grupos)
        {
            List<int> indices=new List<int>();
            for(int i=0;i<itens.Count;i++)if(grupo.Item2(itens[i].nome))indices.Add(i);
            if(indices.Count==0)continue;
            // Escala de busca proxima da localizacao original, sem espalhar moveis.
            Vector2[] candidatos=grupo.Item1.StartsWith("Prateleira") ?
                new[]{new Vector2(0f,0f),new Vector2(-.22f,0f),new Vector2(.22f,0f)} :
                new[]{new Vector2(0f,0f),new Vector2(-.35f,0f),new Vector2(.35f,0f),
                    new Vector2(0f,.35f),new Vector2(.55f,.25f),new Vector2(-.55f,.25f),
                    new Vector2(.75f,.42f),new Vector2(-.75f,.42f),
                    new Vector2(1.10f,.55f),new Vector2(-1.10f,.55f),
                    new Vector2(0f,.90f)};
            bool colocado=false;
            foreach(Vector2 candidate in candidatos)
            {
                Vector3 shift=e.direita*candidate.x + e.dentro*candidate.y;
                bool ok=true;
                foreach(int ix in indices)
                {
                    Item i=itens[ix]; i.centro+=shift;
                    if(!Cabe(i,e.pisoBounds,e.chaoY,e.tetoY,Margin)){ok=false;break;}
                }
                if(!ok)continue;
                // Testa somente o volume principal dos grupos. Para estantes, usa
                // as laterais e tampo; para prateleiras, somente a prancha.
                foreach(int ix in indices)
                {
                    Item i=itens[ix];
                    if((!i.collider && i.nome!="Planta_Folhagem" && i.nome!="Abajur_Cupula") ||
                       i.nome.Contains("Suporte") || i.nome.StartsWith("Livro_"))continue;
                    Bounds check=i.bounds;
                    check.Expand(-.045f);
                    foreach(Renderer r in ocupantes)
                    {
                        if(r.bounds.Intersects(check))
                        {
                            ok=false;break;
                        }
                    }
                    if(!ok)break;
                    foreach(Bounds ocupado in novos)
                        if(ocupado.Intersects(check)){ok=false;break;}
                    if(!ok)break;
                }
                if(!ok)continue;
                foreach(int ix in indices)
                {
                    Item moved=itens[ix]; moved.centro+=shift; itens[ix]=moved;
                    // Reserva apenas o volume principal para nao impedir encaixes
                    // de livros e suportes dentro do proprio movel.
                    if(moved.collider && !moved.nome.Contains("Suporte") && !moved.nome.StartsWith("Livro_"))
                    {
                        Bounds reserve=moved.bounds;reserve.Expand(-.05f);novos.Add(reserve);
                    }
                }
                colocado=true;
                break;
            }
            if(!colocado)
            {
                if(grupo.Item3)
                {
                    erro="A " + grupo.Item1 + " nao encontrou uma posicao livre na regiao. " +
                        "A cena foi preservada. Confira o sofa, TV e estante escolhidos ou libere o espaco.";
                    return false;
                }
                // Elemento opcional: nao o colocar sobre outro movel.
                for(int j=indices.Count-1;j>=0;j--)itens.RemoveAt(indices[j]);
            }
        }
        return true;
    }

    static bool IgnorarComoObstaculo(Renderer r)
    {
        string path=Trilha(r).ToLowerInvariant();
        string name=r.name.ToLowerInvariant();
        if(path.Contains("17_regiaotv_natural") || path.Contains("19_") ||
           path.Contains("25_composicaosala_referencia"))return true;
        if(name.Contains("chao")||name.Contains("piso")||name.Contains("teto") ||
           name.Contains("parede")||name.Contains("wall")||name.Contains("ceiling")||
           name.Contains("tapete")||name.Contains("carpete") ||
           name.Contains("planta_")||name.Contains("porta") ||name.Contains("janela"))return true;
        // Ignorar suportes finos e pequenos detalhes, pois nao ocupam area funcional.
        if(r.bounds.size.magnitude<.15f)return true;
        return false;
    }

    void DesenharPrevia(SceneView view)
    {
        if(!mostrarPrevia || previa.Count==0) return;
        Handles.color=new Color(.12f,.75f,.45f,.85f);
        foreach(Bounds b in previa)Handles.DrawWireCube(b.center,b.size);
        if(tv!=null){Handles.color=Color.cyan;Handles.DrawWireCube(tv.bounds.center,tv.bounds.size);}
    }

    void Aplicar(Eixos e,List<Item> items)
    {
        if(!Calcular(out e,out items,out string erro))
        {
            EditorUtility.DisplayDialog("Correcao 25",erro,"OK");
            return;
        }
        Scene scene=SceneManager.GetActiveScene();
        if(!EditorUtility.DisplayDialog("Confirmar composicao dentro da sala",
            "Aplicar " + items.Count + " pecas para montar a composicao da segunda imagem?\n\n"+
            "Piso confirmado: " + piso.name + " (Y="+e.chaoY.ToString("F2")+")\n"+
            "Teto confirmado: " + teto.name + " (Y="+e.tetoY.ToString("F2")+")\n"+
            "TV, sofa e armario EXISTENTES serao preservados.\n"+
            "Apenas moveis complementares serao criados.\n\n"+
            "Um BACKUP sera salvo antes de modificar a cena.","Criar backup e aplicar","Cancelar"))return;

        const string scenes="Assets/_SausageRun3D/Scenes";
        if(!AssetDatabase.IsValidFolder(scenes))
        {
            EditorUtility.DisplayDialog("Correcao 25", "Pasta de cenas nao encontrada: " + scenes, "OK");
            return;
        }
        string backup=AssetDatabase.GenerateUniqueAssetPath(scenes+"/Sala_BACKUP_Antes25.unity");
        if(!EditorSceneManager.SaveScene(scene,backup,true))
        {
            EditorUtility.DisplayDialog("Correcao 25", "Falha ao criar backup. Cena nao alterada.","OK");
            return;
        }

        int undo=Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 25 - Composicao natural dentro do mapa");
        try
        {
            Transform old=Buscar(scene,Group);
            if(old!=null) Undo.DestroyObjectImmediate(old.gameObject);

            // A planta da etapa 24 pode estar fora da tela ou duplicada.
            // Esconder somente suas 3 pecas, sem desativar o rack ou a TV.
            if(substituirPlantaAntiga)
            {
                DesativarPeloNome(scene,"Planta_Vaso_24");
                DesativarPeloNome(scene,"Planta_Caule_24");
                DesativarPeloNome(scene,"Planta_Folhagem_24");
            }

            GameObject go=new GameObject(Group);
            Undo.RegisterCreatedObjectUndo(go,"Criar composicao 25");
            Transform parent=go.transform;
            Transform anchor=Buscar(scene,"SausageRun_Prototipo");
            if(anchor!=null)
            {
                parent.SetParent(anchor,true);
                parent.position=Vector3.zero;
                parent.rotation=Quaternion.identity;
                // A escala do grupo pai e normalizada para respeitar os metros de mundo.
                Vector3 parentScale=parent.parent.lossyScale;
                parent.localScale=new Vector3(
                    DivSeguro(1f,parentScale.x),DivSeguro(1f,parentScale.y),DivSeguro(1f,parentScale.z));
            }
            else
            {
                parent.position=Vector3.zero;
                parent.rotation=Quaternion.identity;
                parent.localScale=Vector3.one;
            }

            var criados=new Dictionary<string,GameObject>();
            foreach(Item it in items)
            {
                GameObject obj=CriarPeca(parent,it);
                criados.Add(it.nome,obj);
                if(it.escalavel)RegistrarEscalavel(obj.GetComponent<Collider>(),scene);
            }
            // As duas prateleiras novas passam a usar a mesma mecanica de pendurar
            // que o Scooby ja tem nas etapas anteriores, se presente no projeto.
            foreach(string prateleira in new[]{"Prateleira_Acesso_01","Prateleira_Acesso_02"})
            {
                if(criados.TryGetValue(prateleira,out GameObject obj))
                    ConfigurarPenduravel(obj);
            }
            if(criados.TryGetValue("Prateleira_Acesso_01",out GameObject p1) &&
               criados.TryGetValue("Prateleira_Acesso_02",out GameObject p2))
                ConectarPrateleiras(p1,p2);

            // Nao criar ou teleportar biscoitos: o objeto do percurso continua sendo o mesmo.
            // A lista original de 5 biscoitos permanece intacta.
            if(manterBiscoito) { /* intencionalmente sem mutacao */ }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(undo);
            Selection.activeGameObject=go;
            EditorGUIUtility.PingObject(go);
            EditorUtility.DisplayDialog("Correcao 25 aplicada",
                "A composicao foi criada dentro do piso real da sala!\n\n"+
                "TV, sofa e armario foram preservados.\n"+
                "Planta, abajur, livraria de escalada, pufe e prateleiras foram adicionados.\n\n"+
                "Backup: " +backup+"\n\n"+
                "Teste no Play Mode os saltos e a pendurada antes de continuar.","OK");
            Close();
        }
        catch(Exception ex)
        {
            Debug.LogError("Correcao 25 nao aplicada: " + ex);
            Undo.RevertAllDownToGroup(undo);
            EditorUtility.DisplayDialog("Correcao 25 - Erro",
                "Falha ao aplicar. As alteracoes foram desfeitas.\n"+
                "Backup: " + backup + "\n"+
                "Consulte o Console para identificar o problema.","OK");
        }
    }

    static float DivSeguro(float a,float b) { return Mathf.Abs(b)<.0001f ? 1f : a/b; }

    static Transform Buscar(Scene scene,string nome)
    {
        foreach(GameObject r in scene.GetRootGameObjects())
            foreach(Transform t in r.GetComponentsInChildren<Transform>(true))
                if(t.name.Equals(nome,StringComparison.OrdinalIgnoreCase))return t;
        return null;
    }
    static void DesativarPeloNome(Scene scene,string nome)
    {
        Transform t=Buscar(scene,nome);
        if(t!=null && t.gameObject.activeSelf)
        {
            Undo.RecordObject(t.gameObject,"Desativar planta antiga");
            t.gameObject.SetActive(false);
            EditorUtility.SetDirty(t.gameObject);
        }
    }

    static GameObject CriarPeca(Transform parent,Item it)
    {
        GameObject go=GameObject.CreatePrimitive(it.esfera ? PrimitiveType.Sphere : PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go,"Criar "+it.nome);
        go.name=it.nome;
        go.transform.SetParent(parent,true);
        go.transform.position=it.centro;
        go.transform.rotation=it.rot;
        // Compensa a escala do pai para que o volume mundial respeite o piso.
        Vector3 sc=parent.lossyScale;
        go.transform.localScale=new Vector3(DivSeguro(it.dimensoes.x,sc.x),
            DivSeguro(it.dimensoes.y,sc.y),DivSeguro(it.dimensoes.z,sc.z));
        Renderer r=go.GetComponent<Renderer>();
        if(r!=null) r.sharedMaterial=MatForColor(it.cor,it.nome);
        Collider c=go.GetComponent<Collider>();
        if(c!=null)c.enabled=it.collider;
        return go;
    }

    static Material MatForColor(Color color,string nome)
    {
        // Poucos materiais reutilizados por cor para evitar assets duplicados.
        if(!AssetDatabase.IsValidFolder("Assets/_SausageRun3D"))
            AssetDatabase.CreateFolder("Assets","_SausageRun3D");
        if(!AssetDatabase.IsValidFolder(MaterialFolder))
            AssetDatabase.CreateFolder("Assets/_SausageRun3D","Materials");
        string hex=ColorUtility.ToHtmlStringRGB(color);
        string path=MaterialFolder+"/Cor25_"+hex+".mat";
        Material mat=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(mat==null)
        {
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");
            if(shader==null)shader=Shader.Find("Standard");
            if(shader==null)throw new InvalidOperationException("Nenhum shader Lit da Unity foi encontrado.");
            mat=new Material(shader);
            AssetDatabase.CreateAsset(mat,path);
        }
        if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",color);
        if(mat.HasProperty("_Color"))mat.SetColor("_Color",color);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void RegistrarEscalavel(Collider c,Scene scene)
    {
        if(c==null)return;
        foreach(GameObject root in scene.GetRootGameObjects())
        foreach(MonoBehaviour mb in root.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if(mb==null || mb.GetType().Name!="ScoobyEscalada")continue;
            SerializedObject so=new SerializedObject(mb);
            SerializedProperty list=so.FindProperty("objetosEscalaveisExtras");
            if(list==null || !list.isArray)return;
            for(int i=0;i<list.arraySize;i++)
                if(list.GetArrayElementAtIndex(i).objectReferenceValue==c)return;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize-1).objectReferenceValue=c;
            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(mb);
            return;
        }
    }

    static void ConectarPrateleiras(GameObject primeira,GameObject segunda)
    {
        if(primeira==null||segunda==null)return;
        Type tipoBorda=BuscarTipo("BordaPenduravel");
        Type tipoConexao=BuscarTipo("ConexaoPendurada");
        if(tipoBorda==null||tipoConexao==null)return;
        Component b1=primeira.GetComponent(tipoBorda);
        Component b2=segunda.GetComponent(tipoBorda);
        if(b1==null||b2==null)return;
        Component c1=primeira.GetComponent(tipoConexao);
        Component c2=segunda.GetComponent(tipoConexao);
        if(c1==null)c1=Undo.AddComponent(primeira,tipoConexao);
        if(c2==null)c2=Undo.AddComponent(segunda,tipoConexao);
        // O jogador pode usar A/D + Espaco na transicao. Como a parede pode
        // ser a esquerda ou a direita, ambas direcoes ligam as duas bordas.
        ConfigConexao(c1,b2);
        ConfigConexao(c2,b1);
    }

    static Type BuscarTipo(string nome)
    {
        return AppDomain.CurrentDomain.GetAssemblies()
            .Select(a=>
            {
                try{return a.GetTypes().FirstOrDefault(t=>t.Name==nome && typeof(Component).IsAssignableFrom(t));}
                catch{return null;}
            }).FirstOrDefault(t=>t!=null);
    }

    static void ConfigConexao(Component conexao,Component outro)
    {
        SerializedObject so=new SerializedObject(conexao);
        var p=so.FindProperty("proximaEsquerda");if(p!=null)p.objectReferenceValue=outro;
        p=so.FindProperty("proximaDireita");if(p!=null)p.objectReferenceValue=outro;
        p=so.FindProperty("alcanceMaximo");if(p!=null)p.floatValue=1.50f;
        p=so.FindProperty("diferencaMaximaDeAltura");if(p!=null)p.floatValue=.40f;
        so.ApplyModifiedProperties();
    }

    static void ConfigurarPenduravel(GameObject go)
    {
        Type tipo=BuscarTipo("BordaPenduravel");
        if(tipo==null)return;
        Component comp=go.GetComponent(tipo);
        if(comp==null) comp=Undo.AddComponent(go,tipo);
        SerializedObject so=new SerializedObject(comp);
        SerializedProperty p=so.FindProperty("permiteSubir");if(p!=null)p.boolValue=true;
        p=so.FindProperty("alturaMinimaOrigem");if(p!=null)p.floatValue=.80f;
        p=so.FindProperty("distanciaMaxima");if(p!=null)p.floatValue=.85f;
        so.ApplyModifiedProperties();
    }
}
#endif
