#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Recupera a composicao da regiao da TV com posicionamento preso ao piso real,
/// nunca ao teto. Nao duplica o sofa, a escrivaninha, a estante nem a prateleira.
/// Criacao repetida substitui somente o grupo da propria correcao 24.
/// </summary>
public sealed class SausageRunCorrecao24_RegiaoInterna : EditorWindow
{
    private const string MenuPath = "Sausage Run/24 - Regiao da TV DENTRO da sala (segura)";
    private const string GroupName = "24_RegiaoTV_Interna";
    private const float Margin = 0.25f;

    private Renderer floor;
    private Renderer sofa;
    private Renderer tallCabinet;
    private Renderer desk;
    private Renderer lowCabinet;
    private Renderer roof;
    private bool moveBiscuit = true;
    private bool disableOld23 = true;
    private Vector2 scroll;
    private string report = "Clique em Detectar. Confira que o piso e Chao_Sala (NAO Teto_Completo_Sala).";

    [MenuItem(MenuPath)]
    private static void Open()
    {
        var w = GetWindow<SausageRunCorrecao24_RegiaoInterna>(true, "Correcao 24 - Dentro da sala", true);
        w.minSize = new Vector2(590, 520);
        w.Detect();
        w.Show();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(8);
        EditorGUILayout.LabelField("Correcao 24 | Sala de estar dentro do mapa", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Reaproveita o sofa azul, a escrivaninha, o armario alto e as prateleiras existentes. " +
            "Coloca a TV apoiada em rack, uma planta e, se houver espaco, um pufe baixo para a escalada. " +
            "O biscoito do percurso do fundo pode ser ajustado. Nao altera o restante da fase.", MessageType.Info);
        if (GUILayout.Button("DETECTAR OBJETOS DA REGIAO", GUILayout.Height(30))) Detect();
        GUILayout.Space(8);
        floor = (Renderer)EditorGUILayout.ObjectField("PISO Chao_Sala (obrigatorio)", floor, typeof(Renderer), true);
        sofa = (Renderer)EditorGUILayout.ObjectField("Sofa / poltrona azul (obrigatorio)", sofa, typeof(Renderer), true);
        tallCabinet = (Renderer)EditorGUILayout.ObjectField("Armario alto (obrigatorio)", tallCabinet, typeof(Renderer), true);
        desk = (Renderer)EditorGUILayout.ObjectField("Escrivaninha existente (opcional)", desk, typeof(Renderer), true);
        lowCabinet = (Renderer)EditorGUILayout.ObjectField("Rack / estante baixa (opcional)", lowCabinet, typeof(Renderer), true);
        roof = (Renderer)EditorGUILayout.ObjectField("Teto (somente limite superior)", roof, typeof(Renderer), true);
        GUILayout.Space(5);
        moveBiscuit = EditorGUILayout.ToggleLeft("Ajustar o biscoito deste percurso (nao criar outro)", moveBiscuit);
        disableOld23 = EditorGUILayout.ToggleLeft("Desativar a tentativa antiga da Correcao 23, se existir", disableOld23);
        GUILayout.Space(8);
        bool ok = Validate(out string validation, out Layout layout);
        EditorGUILayout.HelpBox(report + "\n\n" + validation, ok ? MessageType.Info : MessageType.Warning);
        GUILayout.Space(4);
        if (GUILayout.Button("SELECIONAR PISO CORRETO NA HIERARCHY", GUILayout.Height(24)))
        {
            if (floor != null) { Selection.activeGameObject = floor.gameObject; EditorGUIUtility.PingObject(floor.gameObject); }
        }
        GUI.enabled = ok && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("APLICAR CORRECAO 24 COM BACKUP", GUILayout.Height(45))) Apply(layout);
        GUI.enabled = true;
        GUILayout.Space(8);
        EditorGUILayout.LabelField("Seguranca da instalacao", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Se a ferramenta detectar o teto no campo do piso, ela BLOQUEIA a aplicacao. " +
            "As novas pecas so sao criadas quando seus limites ficam dentro de Chao_Sala, " +
            "entre o nivel do piso e a altura inferior do teto.\n" +
            "A correção cria um backup e pode ser desfeita pelo menu Edit > Undo.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private void Detect()
    {
        Scene scene = SceneManager.GetActiveScene();
        var all = Renderers(scene);
        floor = FindExact(all, "Chao_Sala") ?? FindExact(all, "Piso_Sala");
        // Os componentes especificos da Etapa 14 tem prioridade. Nao confundir plataforma com sofa.
        sofa = FindExact(all, "Poltrona_Fundo_Assento") ?? FindExact(all, "Sofa_Lateral_Assento") ??
               FindExact(all, "Sofa_Principal_Assento") ?? FindExact(all, "Sofa_2Lugares/Base");
        tallCabinet = FindExact(all, "Estante_Alta_Fundo_Corpo") ??
                      FindExact(all, "Vitrine_Direita_Corpo") ?? FindExact(all, "Armario_Biscoito/Corpo");
        desk = FindExact(all, "22B_Escrivaninha_Integrada/Escrivaninha_Tampo") ??
               FindExact(all, "Escrivaninha_Tampo");
        lowCabinet = FindExact(all, "Estante_Baixa_Fundo_Corpo") ??
                     FindExact(all, "Aparador_Fundo_Corpo") ?? FindExact(all, "RackTV_Base");
        roof = FindExact(all, "Teto_Completo_Sala");
        report = "Deteccao: " + Name(floor) + " | Sofa: " + Name(sofa) +
                 " | Armario: " + Name(tallCabinet) + " | Escrivaninha: " + Name(desk) +
                 " | Rack: " + Name(lowCabinet) + " | Teto: " + Name(roof);
        Repaint();
    }

    private static string Name(Renderer r) { return r == null ? "nao encontrado" : r.name; }

    private bool Validate(out string reason, out Layout l)
    {
        l = new Layout();
        if (floor == null || sofa == null || tallCabinet == null)
        {
            reason = "Selecione o Chao_Sala, o sofa e a estante alta. Os campos opcionais podem ficar vazios.";
            return false;
        }
        var scene = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(scene.path) || floor.gameObject.scene != scene ||
            sofa.gameObject.scene != scene || tallCabinet.gameObject.scene != scene)
        {
            reason = "Abra a cena Sala salva e utilize apenas objetos dessa mesma cena.";
            return false;
        }
        string fn = floor.name.ToLowerInvariant();
        if (fn.Contains("teto") || fn.Contains("ceiling") ||
            !(fn.Equals("chao_sala") || fn.Equals("piso_sala")))
        {
            reason = "BLOQUEADO: o piso precisa ser exatamente Chao_Sala ou Piso_Sala. " +
                     "Teto_Completo_Sala nao pode ser usado como referencia.";
            return false;
        }
        Bounds fb = floor.bounds;
        Bounds sb = sofa.bounds;
        Bounds cb = tallCabinet.bounds;
        float fY = fb.max.y;
        if (fb.size.y > 0.75f || fb.size.x < 6f || fb.size.z < 5f)
        {
            reason = "BLOQUEADO: a referencia nao parece ser uma superficie horizontal de piso.";
            return false;
        }
        if (!sofa.gameObject.activeInHierarchy || !tallCabinet.gameObject.activeInHierarchy)
        {
            reason = "Sofa e estante devem estar ativos na cena.";
            return false;
        }
        if (!Contains(fb, sb.center, .15f) || !Contains(fb, cb.center, .15f))
        {
            reason = "Sofa/estante nao estao sobre a area Chao_Sala selecionada. " +
                     "Selecione os moveis da regiao mostrada na sua imagem.";
            return false;
        }
        if (Mathf.Abs(sb.min.y - fY) > .75f || Mathf.Abs(cb.min.y - fY) > .75f)
        {
            reason = "BLOQUEADO: o sofa ou armario nao esta apoiado no nivel de Chao_Sala (Y = " +
                     fY.ToString("F2") + "). Verifique se o piso selecionado nao e o teto.";
            return false;
        }
        if (roof == null || roof.gameObject.scene != scene ||
            roof.name.IndexOf("teto", StringComparison.OrdinalIgnoreCase) < 0)
        {
            reason = "BLOQUEADO: selecione o Teto_Completo_Sala no campo Teto para validar a altura livre.";
            return false;
        }
        float roofY = roof.bounds.min.y;
        if (roofY <= fY + 1.75f)
        {
            reason = "BLOQUEADO: o teto selecionado nao esta acima do piso Chao_Sala.";
            return false;
        }
        if (roofY < fY + 2.30f)
        {
            reason = "BLOQUEADO: altura util insuficiente entre piso e teto.";
            return false;
        }
        // A parede e identificada pela linha sofa -> estante. Se formam uma fileira no eixo X,
        // usa a parede +Z ou -Z (e vice-versa). Nunca usa o Y do teto como origem.
        Vector3 diff = cb.center - sb.center;
        bool alongX = Mathf.Abs(diff.x) >= Mathf.Abs(diff.z);
        Vector3 inward;
        Vector3 tangent;
        if (alongX)
        {
            inward = (sb.center.z + cb.center.z) * .5f >= fb.center.z ? Vector3.back : Vector3.forward;
            tangent = cb.center.x >= sb.center.x ? Vector3.right : Vector3.left;
        }
        else
        {
            inward = (sb.center.x + cb.center.x) * .5f >= fb.center.x ? Vector3.left : Vector3.right;
            tangent = cb.center.z >= sb.center.z ? Vector3.forward : Vector3.back;
        }
        // centro de referencia no chao, na mesma faixa da estante e sofa
        Vector3 center = .5f * (sb.center + cb.center);
        center.y = fY;
        Vector3 wallOut = -inward;
        float roomWall = alongX ? (wallOut.z > 0 ? fb.max.z : fb.min.z) :
                                    (wallOut.x > 0 ? fb.max.x : fb.min.x);
        // Nao extrapola o corredor, pois Chao_Sala define a area limite.
        if (alongX) center.z = roomWall + (inward.z * 1.36f);
        else center.x = roomWall + (inward.x * 1.36f);

        l.floor = fb;
        l.origin = center;
        l.floorY = fY;
        l.roofY = roofY;
        l.inward = inward;
        l.tangent = tangent;
        l.sofa = sb;
        l.cabinet = cb;
        l.rack = lowCabinet != null && lowCabinet.gameObject.activeInHierarchy ? lowCabinet.bounds : (Bounds?)null;
        l.desk = desk != null && desk.gameObject.activeInHierarchy ? desk.bounds : (Bounds?)null;
        l.hasRack = l.rack.HasValue && Contains(fb, l.rack.Value.center, .20f) &&
                    Mathf.Abs(l.rack.Value.center.y - fY) < 1.6f &&
                    Vector3.Distance(l.rack.Value.center, center) < 5f;
        l.hasDesk = l.desk.HasValue && Contains(fb, l.desk.Value.center, .20f) &&
                    Vector3.Distance(l.desk.Value.center, center) < 5f;
        if (Vector3.Distance(sb.center, cb.center) > 8f)
        {
            reason = "Sofa e estante estao muito distantes. Selecione os dois moveis da mesma regiao.";
            return false;
        }
        // Determinacao de TV e decoracao antes de criar objetos.
        Vector3 tvXZ = l.hasRack ? l.rack.Value.center : Point(l, 0f, -.01f, 0f);
        float rackTop = l.hasRack ? l.rack.Value.max.y : fY + .56f;
        tvXZ.y = fY;
        l.tvXz = tvXZ;
        l.rackTop = rackTop;
        l.screenHeight = Mathf.Clamp(roofY - rackTop - .52f, .45f, .72f);
        if (l.screenHeight < .45f || rackTop + l.screenHeight + .28f > roofY - .12f)
        {
            reason = "Rack/TV muito perto do teto. Escolha um rack mais baixo.";
            return false;
        }
        l.tvZOffset = l.hasRack ? Mathf.Clamp(l.rack.Value.extents.z * .45f, .12f, .25f) : .08f;
        l.plant = sb.center - tangent * (sb.extents.x + .50f) + inward * .02f;
        l.plant.y = fY;
        if (!Contains(fb, l.plant, .36f))
            l.plant = sb.center + tangent * (sb.extents.x + .42f) + inward * .28f;
        l.plant.y = fY;
        l.pouf = l.hasDesk ? l.desk.Value.center - tangent * .80f + inward * .75f :
                             sb.center + tangent * .65f + inward * .80f;
        l.pouf.y = fY;

        // O pacote so adiciona volumes que cabem estritamente DENTRO DO PISO.
        var volumes = PlannedVolumes(l);
        foreach (Bounds b in volumes)
        {
            if (!Fits(l, b))
            {
                reason = "BLOQUEADO: um objeto planejado nao caberia entre o piso e o teto " +
                         "ou ultrapassaria a borda da sala. Nenhum objeto foi criado.";
                return false;
            }
        }
        reason = "VALIDADO: piso real Y=" + fY.ToString("F2") +
                 ", teto minimo Y=" + roofY.ToString("F2") +
                 ". Sofa e armario estao dentro de Chao_Sala. " +
                 (l.hasRack ? "Rack existente sera reaproveitado. " : "Sera criado um rack baixo. ") +
                 (l.hasDesk ? "Escrivaninha existente sera mantida." : "Sem escrivaninha detectada: nenhuma sera duplicada.");
        return true;
    }

    private struct Layout
    {
        public Bounds floor, sofa, cabinet;
        public Bounds? rack, desk;
        public Vector3 origin, tangent, inward, tvXz, plant, pouf;
        public float floorY, roofY, rackTop, screenHeight, tvZOffset;
        public bool hasRack, hasDesk;
    }

    private static Vector3 Point(Layout l, float side, float front, float up)
    { return l.origin + side * l.tangent + front * l.inward + up * Vector3.up; }

    private static List<Bounds> PlannedVolumes(Layout l)
    {
        List<Bounds> b = new List<Bounds>();
        if (!l.hasRack) b.Add(new Bounds(l.tvXz + Vector3.up * (.28f), new Vector3(1.85f, .56f, .60f)));
        b.Add(new Bounds(l.tvXz + l.inward * l.tvZOffset + Vector3.up *
            ((l.rackTop - l.floorY) + .16f + l.screenHeight * .5f),
            new Vector3(1.26f, l.screenHeight, .09f)));
        b.Add(new Bounds(l.plant + Vector3.up * .76f, new Vector3(.50f, 1.52f, .50f)));
        // O pufe so sera criado se couber sem atingir moveis existentes.
        return b;
    }

    private static bool Contains(Bounds floorBounds, Vector3 p, float margin)
    {
        return p.x >= floorBounds.min.x + margin && p.x <= floorBounds.max.x - margin &&
               p.z >= floorBounds.min.z + margin && p.z <= floorBounds.max.z - margin;
    }

    private static bool Fits(Layout l, Bounds b)
    {
        return b.min.x >= l.floor.min.x + Margin && b.max.x <= l.floor.max.x - Margin &&
               b.min.z >= l.floor.min.z + Margin && b.max.z <= l.floor.max.z - Margin &&
               b.min.y >= l.floorY - .03f && b.max.y <= l.roofY - .12f;
    }

    private void Apply(Layout l)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!Validate(out string reason, out Layout validated))
        {
            EditorUtility.DisplayDialog("Correcao 24", reason, "OK");
            return;
        }
        l = validated;
        if (!EditorUtility.DisplayDialog("Confirmar Correcao 24",
            "O piso foi confirmado como Chao_Sala (Y=" + l.floorY.ToString("F2") + ").\n" +
            "Sofa e estante encontrados DENTRO desse piso.\n\n" +
            "Esta correcao reaproveita os moveis existentes, cria TV, rack somente se necessario, planta e " +
            "um pequeno apoio quando houver espaco. Nao modifica o teto.\n\n" +
            "Criar backup e aplicar?", "Aplicar", "Cancelar")) return;

        string dir = "Assets/_SausageRun3D/Scenes";
        if (!AssetDatabase.IsValidFolder(dir))
        {
            EditorUtility.DisplayDialog("Correcao 24", "Pasta de cenas nao encontrada: " + dir, "OK");
            return;
        }
        string backup = AssetDatabase.GenerateUniqueAssetPath(dir + "/Sala_BACKUP_Antes24.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 24", "Falha ao salvar o backup. Nada foi alterado.", "OK");
            return;
        }

        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run - Correcao 24 dentro da sala");
        try
        {
            Transform old = FindSceneTransform(scene, GroupName);
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
            if (disableOld23)
            {
                Transform old23 = FindSceneTransform(scene, "23_RegiaoSalaEscalada_DentroMapa");
                if (old23 != null && old23.gameObject.activeSelf)
                {
                    Undo.RecordObject(old23.gameObject, "Desativar tentativa 23");
                    old23.gameObject.SetActive(false);
                }
            }

            GameObject go = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(go, "Criar regiao dentro da sala");
            Transform parent = go.transform;
            // No scene root, WORLD SPACE puro; Y e sempre superficie de Chao_Sala.
            parent.position = new Vector3(0f, l.floorY, 0f);
            parent.rotation = Quaternion.identity;
            parent.localScale = Vector3.one;

            Material dark = MakeMaterial("Madeira_escura", new Color(.31f, .23f, .19f));
            Material light = MakeMaterial("Madeira_clara", new Color(.73f, .62f, .48f));
            Material leaf = MakeMaterial("Folhagem", new Color(.22f, .43f, .30f));
            Material ceramic = MakeMaterial("Vaso", new Color(.87f, .87f, .83f));
            Material screen = MakeMaterial("Tela_TV", new Color(.075f, .084f, .095f));
            Material baseMat = MakeMaterial("TV_suporte", new Color(.12f, .12f, .13f));
            Material ottomanMat = MakeMaterial("Pufe_tecido", new Color(.56f, .40f, .28f));

            if (!l.hasRack)
            {
                CreateBox(parent, "Rack_TV_Corpo_24", l.tvXz + Vector3.up * .26f,
                    new Vector3(1.85f, .52f, .60f), light, false);
                CreateBox(parent, "Rack_TV_Tampo_24", l.tvXz + Vector3.up * .54f,
                    new Vector3(1.93f, .045f, .64f), dark, false);
            }
            Vector3 tvBase = l.tvXz + l.inward * l.tvZOffset + Vector3.up * (l.rackTop + .01f - l.floorY);
            CreateBox(parent, "TV_Base_24", tvBase + Vector3.up * .018f,
                new Vector3(.39f, .036f, .25f), baseMat, false);
            CreateBox(parent, "TV_Pe_24", tvBase + Vector3.up * .12f,
                new Vector3(.10f, .22f, .10f), baseMat, false);
            CreateBox(parent, "TV_Tela_24", tvBase + Vector3.up * (.18f + l.screenHeight * .5f),
                new Vector3(1.26f, l.screenHeight, .09f), screen, false);

            // Planta do canto esquerdo da composicao, sem duplicar o sofa azul.
            CreateBox(parent, "Planta_Vaso_24", l.plant + Vector3.up * .23f,
                new Vector3(.30f, .46f, .30f), ceramic, false);
            CreateBox(parent, "Planta_Caule_24", l.plant + Vector3.up * .65f,
                new Vector3(.10f, .48f, .10f), dark, false);
            CreateBox(parent, "Planta_Folhagem_24", l.plant + Vector3.up * 1.08f,
                new Vector3(.52f, .69f, .51f), leaf, false);

            // Pequeno apoio opcional, com collider para Scooby iniciar a escalada.
            Bounds poufBounds = new Bounds(l.pouf + Vector3.up * .20f, new Vector3(.49f, .40f, .49f));
            if (Fits(l, poufBounds) && FreeOfExistingFurniture(scene, poufBounds, go))
            {
                GameObject pouf = CreateBox(parent, "Pufe_Acesso_Escalada_24", poufBounds.center,
                    poufBounds.size, ottomanMat, true);
                AddClimbableToScooby(pouf.GetComponent<Collider>());
            }

            // Prateleiras penduraveis e rampa da versao 14 sao mantidas: nao duplicar.
            // Adiciona o tampo da escrivaninha existente a lista de moveis escalaveis.
            if (l.hasDesk && desk != null)
                AddClimbableToScooby(desk.GetComponent<Collider>());

            if (moveBiscuit) AdjustOnlyBackWallCookie(scene, l);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(undo);
            Selection.activeObject = go;
            EditorGUIUtility.PingObject(go);
            EditorUtility.DisplayDialog("Correcao 24 aplicada",
                "A TV, o rack (se necessario) e a planta foram colocados dentro de Chao_Sala.\n" +
                "O sofa, a escrivaninha e a estante existentes foram mantidos, sem duplicacoes.\n\n" +
                "Backup: " + backup + "\n\nTeste no Play Mode a escalada e a coleta.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Correcao 24 falhou: " + ex);
            Undo.RevertAllDownToGroup(undo);
            EditorUtility.DisplayDialog("Correcao 24", "A operacao falhou e foi desfeita.\nBackup: " + backup +
                "\nConfira o Console.", "OK");
        }
    }

    private static bool FreeOfExistingFurniture(Scene scene, Bounds planned, GameObject ownGroup)
    {
        // Somente superficies existentes a altura do pufe podem bloquea-lo.
        foreach (Renderer r in Renderers(scene))
        {
            if (!r.gameObject.activeInHierarchy || r.gameObject == ownGroup || r.transform.IsChildOf(ownGroup.transform)) continue;
            if (r.GetComponent<Collider>() == null || !r.GetComponent<Collider>().enabled) continue;
            string n = r.name.ToLowerInvariant();
            if (n.Contains("chao") || n.Contains("piso") || n.Contains("tapete") ||
                n.Contains("teto") || n.Contains("parede") || n.Contains("wall")) continue;
            Bounds other = r.bounds;
            // Volume ocupado; tolerancia de 3cm para evitar atravessar mobiliario.
            other.Expand(-.06f);
            if (other.Intersects(planned)) return false;
        }
        return true;
    }

    private static void AdjustOnlyBackWallCookie(Scene scene, Layout l)
    {
        DesafioBiscoitos desafio = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            desafio = root.GetComponentInChildren<DesafioBiscoitos>(true);
            if (desafio != null) break;
        }
        if (desafio == null || desafio.biscoitos == null || desafio.biscoitos.Length <= 3) return;
        BiscoitoColetavel cookie = desafio.biscoitos[3]; // Rota do fundo na Etapa 14.
        if (cookie == null) return;
        Vector3 target = l.cabinet.center;
        // Preferir a plataforma final original se estiver dentro da sala e abaixo do teto.
        Transform finalShelf = FindSceneTransform(scene, "B_Plataforma_Final");
        if (finalShelf != null && finalShelf.gameObject.activeInHierarchy)
        {
            Renderer r = finalShelf.GetComponent<Renderer>();
            if (r != null && Contains(l.floor, r.bounds.center, .25f) && r.bounds.max.y + .30f < l.roofY - .25f)
                target = new Vector3(r.bounds.center.x, r.bounds.max.y + .28f, r.bounds.center.z);
        }
        if (target == l.cabinet.center)
        {
            target = new Vector3(l.cabinet.center.x, l.cabinet.max.y + .22f,
                l.cabinet.center.z) + l.inward * .13f;
            target.y = Mathf.Min(target.y, l.roofY - .36f);
        }
        if (!Contains(l.floor, target, .25f) || target.y < l.floorY + .75f || target.y >= l.roofY - .25f) return;
        Undo.RecordObject(cookie.transform, "Ajustar biscoito da rota do fundo");
        Undo.RecordObject(cookie, "Ampliar alcance do biscoito");
        cookie.transform.position = target;
        cookie.distanciaDeColeta = Mathf.Max(.83f, cookie.distanciaDeColeta);
        EditorUtility.SetDirty(cookie);
        EditorUtility.SetDirty(cookie.transform);
    }

    private static void AddClimbableToScooby(Collider collider)
    {
        if (collider == null) return;
        ScoobyEscalada scooby = UnityEngine.Object.FindFirstObjectByType<ScoobyEscalada>();
        if (scooby == null) return;
        SerializedObject so = new SerializedObject(scooby);
        SerializedProperty list = so.FindProperty("objetosEscalaveisExtras");
        if (list == null || !list.isArray) return;
        for (int i = 0; i < list.arraySize; i++)
            if (list.GetArrayElementAtIndex(i).objectReferenceValue == collider) return;
        list.InsertArrayElementAtIndex(list.arraySize);
        list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = collider;
        so.ApplyModifiedProperties();
        EditorUtility.SetDirty(scooby);
    }

    private static GameObject CreateBox(Transform parent, string name, Vector3 worldCenter,
        Vector3 scale, Material material, bool climbing)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar " + name);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.position = worldCenter;
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = material;
        if (!climbing) // TV e decorativos nao devem bloquear a movimentacao ou serem considerados obstaculos
        {
            if (name.StartsWith("TV_", StringComparison.Ordinal) || name.Contains("Planta"))
                go.GetComponent<Collider>().enabled = false;
        }
        return go;
    }

    private static Material MakeMaterial(string name, Color color)
    {
        const string parentPath = "Assets/_SausageRun3D";
        const string folder = "Assets/_SausageRun3D/Materials";
        if (!AssetDatabase.IsValidFolder(parentPath)) AssetDatabase.CreateFolder("Assets", "_SausageRun3D");
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(parentPath, "Materials");
        string path = folder + "/Cor24_" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    private static List<Renderer> Renderers(Scene s)
    {
        var all = new List<Renderer>();
        if (!s.IsValid()) return all;
        foreach (GameObject root in s.GetRootGameObjects())
            all.AddRange(root.GetComponentsInChildren<Renderer>(true));
        return all;
    }

    private static Renderer FindExact(List<Renderer> all, string name)
    {
        if (name.IndexOf('/') >= 0)
        {
            string[] parts = name.Split('/');
            string simple = parts[parts.Length - 1];
            return all.FirstOrDefault(r => r.name.Equals(simple, StringComparison.OrdinalIgnoreCase) &&
                       GetPath(r.transform).IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0 &&
                       r.gameObject.activeInHierarchy);
        }
        return all.FirstOrDefault(r => r.name.Equals(name, StringComparison.OrdinalIgnoreCase) &&
                   r.gameObject.activeInHierarchy);
    }

    private static string GetPath(Transform t)
    {
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }

    private static Transform FindSceneTransform(Scene scene, string exactName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Equals(exactName, StringComparison.Ordinal)) return t;
        return null;
    }
}
#endif
