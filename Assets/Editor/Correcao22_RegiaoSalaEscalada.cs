#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 22B: substitui o instalador 22 que exigia caminhos e nomes rigidos.
/// Trabalha com os objetos JA existentes na cena e permite escolher referencias
/// pelo Inspector caso a deteccao automatica nao encontre os nomes esperados.
/// Monta SOMENTE uma escrivaninha funcional entre o sofa e a estante, validando
/// todos os limites e colisores antes de aplicar. Nao cria sofa, estante, borda
/// ou biscoito falso, e nao altera a TV, a Maria ou os outros percursos.
/// </summary>
public sealed class Correcao22_RegiaoSalaEscalada : EditorWindow
{
    private const string MenuNovo = "Sausage Run/22B - Corrigir referencias e montar escrivaninha";
    private const string MenuAntigo = "Sausage Run/Correcao 22 - Regiao Sofa + Escrivaninha + Estante";
    private const string GroupName = "22B_Escrivaninha_Integrada";

    private Renderer floor;
    private Renderer sofa;
    private Renderer bookcase;
    private Renderer sideTable;
    private Renderer lowBookcase;
    private Renderer hangingShelf;
    private bool forceCustomLocation;
    private Vector3 customPosition;
    private string status = "";
    private Vector2 scroll;

    [MenuItem(MenuNovo)]
    [MenuItem(MenuAntigo)]
    private static void ShowWindow()
    {
        Correcao22_RegiaoSalaEscalada window = GetWindow<Correcao22_RegiaoSalaEscalada>("Sausage 22B");
        window.minSize = new Vector2(440, 460);
        window.Detect();
        window.Show();
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        GUILayout.Space(8);
        EditorGUILayout.LabelField("CORRECAO 22B - REGIAO DO SOFA", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "O erro anterior era causado por referencias com nomes/caminhos obrigatorios. " +
            "Agora a ferramenta busca os moveis reais na cena; se algum nao for localizado, " +
            "voce pode arrasta-lo da Hierarchy para o campo correspondente.", MessageType.Info);

        if (GUILayout.Button("Detectar automaticamente na cena", GUILayout.Height(30))) Detect();
        GUILayout.Space(8);
        floor = (Renderer)EditorGUILayout.ObjectField("Chao da sala", floor, typeof(Renderer), true);
        sofa = (Renderer)EditorGUILayout.ObjectField("Assento sofa/poltrona azul", sofa, typeof(Renderer), true);
        bookcase = (Renderer)EditorGUILayout.ObjectField("Corpo da estante alta", bookcase, typeof(Renderer), true);
        sideTable = (Renderer)EditorGUILayout.ObjectField("Mesa lateral antiga (opcional)", sideTable, typeof(Renderer), true);
        lowBookcase = (Renderer)EditorGUILayout.ObjectField("Estante baixa (opcional)", lowBookcase, typeof(Renderer), true);
        hangingShelf = (Renderer)EditorGUILayout.ObjectField("Primeira prateleira (opcional)", hangingShelf, typeof(Renderer), true);

        GUILayout.Space(8);
        forceCustomLocation = EditorGUILayout.ToggleLeft("Ajustar manualmente o centro da escrivaninha", forceCustomLocation);
        if (forceCustomLocation)
            customPosition = EditorGUILayout.Vector3Field("Centro no mundo", customPosition);
        else
            EditorGUILayout.HelpBox("A escrivaninha e posicionada a partir do sofa e validada contra o piso e os moveis.", MessageType.None);

        GUILayout.Space(8);
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.Info);

        GUI.enabled = floor != null && sofa != null && bookcase != null && !EditorApplication.isPlayingOrWillChangePlaymode;
        if (GUILayout.Button("VALIDAR E APLICAR CORRECAO", GUILayout.Height(40))) Build();
        GUI.enabled = true;

        if (floor == null || sofa == null || bookcase == null)
            EditorGUILayout.HelpBox("Para aplicar, informe no minimo o chao da sala, o sofa e o corpo da estante alta.", MessageType.Warning);
        GUILayout.Space(8);
        EditorGUILayout.LabelField("A ferramenta NAO cria outro sofa, estante, TV ou biscoito.", EditorStyles.miniLabel);
        EditorGUILayout.EndScrollView();
    }

    private void Detect()
    {
        Scene s = SceneManager.GetActiveScene();
        List<Renderer> all = AllSceneRenderers(s);
        floor = Select(all, "Chao_Sala") ?? Select(all, "Piso_Sala") ??
                all.Where(r => Has(r, "chao", "piso") && r.bounds.size.x >= 8f &&
                               r.bounds.size.z >= 7f && r.bounds.size.y <= .6f)
                   .OrderByDescending(r => r.bounds.size.x * r.bounds.size.z).FirstOrDefault();

        sofa = Select(all, "Poltrona_Fundo_Assento") ?? Select(all, "Sofa_2Lugares/Base") ??
               Select(all, "Sofa_Azul/Assento") ??
               all.Where(r => r.gameObject.activeInHierarchy && Has(r, "poltrona", "sofa") &&
                              Has(r, "assento", "base") && r.bounds.min.y < 1f)
                  .OrderByDescending(r => r.bounds.center.z).FirstOrDefault();

        bookcase = Select(all, "Estante_Alta_Fundo_Corpo") ??
                   Select(all, "Estante_Fundo_Corpo") ??
                   Select(all, "Armario_Biscoito/Corpo") ??
                   all.Where(r => r.gameObject.activeInHierarchy && Has(r, "estante", "armario", "vitrine") &&
                                  Has(r, "corpo", "base") && r.bounds.size.y > 1.5f)
                      .OrderByDescending(r => r.bounds.center.z).FirstOrDefault();

        sideTable = Select(all, "MesaLateral_Fundo") ?? Select(all, "Mesa_Lateral_Sofa") ??
                    all.Where(r => r.gameObject.activeInHierarchy && Has(r, "mesa") &&
                                   Has(r, "lateral") && sofa != null &&
                                   Vector3.Distance(r.bounds.center, sofa.bounds.center) < 3f)
                       .OrderBy(r => Vector3.Distance(r.bounds.center, sofa.bounds.center)).FirstOrDefault();

        lowBookcase = Select(all, "Estante_Baixa_Fundo_Tampo") ??
                      Select(all, "Aparador_Fundo_Tampo");
        hangingShelf = Select(all, "B_Shelf1") ??
                       all.Where(r => r.gameObject.activeInHierarchy && Has(r, "shelf", "prateleira") &&
                                      r.GetComponents<MonoBehaviour>().Any(m => m != null && m.GetType().Name == "BordaPenduravel"))
                          .OrderByDescending(r => r.bounds.center.z).FirstOrDefault();

        status = "Deteccao concluida. " +
                 (floor == null ? "Chao NAO encontrado. " : "Chao: " + floor.name + ". ") +
                 (sofa == null ? "Sofa NAO encontrado. " : "Sofa: " + sofa.name + ". ") +
                 (bookcase == null ? "Estante NAO encontrada. " : "Estante: " + bookcase.name + ". ") +
                 "Confira os campos antes de aplicar.";

        if (sofa != null && floor != null)
        {
            customPosition = EstimatePosition(floor.bounds, sofa.bounds, bookcase != null ? bookcase.bounds : sofa.bounds,
                                              sideTable != null ? (Bounds?)sideTable.bounds : null);
        }
        Repaint();
    }

    private static Renderer Select(List<Renderer> all, string exact)
    {
        Renderer active = all.FirstOrDefault(r => r.gameObject.activeInHierarchy &&
                                                       r.name.Equals(exact, StringComparison.OrdinalIgnoreCase));
        if (active != null) return active;
        return all.FirstOrDefault(r => r.gameObject.activeInHierarchy &&
                                       GetPath(r.transform).EndsWith(exact, StringComparison.OrdinalIgnoreCase));
    }

    private static bool Has(Renderer r, params string[] words)
    {
        string n = GetPath(r.transform).ToLowerInvariant();
        return words.Any(n.Contains);
    }

    private static string GetPath(Transform t)
    {
        string s = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
        return s;
    }

    private static List<Renderer> AllSceneRenderers(Scene s)
    {
        List<Renderer> result = new List<Renderer>();
        if (!s.IsValid()) return result;
        foreach (GameObject root in s.GetRootGameObjects())
            result.AddRange(root.GetComponentsInChildren<Renderer>(true));
        return result;
    }

    private static Vector3 EstimatePosition(Bounds room, Bounds couch, Bounds shelf, Bounds? oldDesk)
    {
        float direction = shelf.center.x >= couch.center.x ? 1f : -1f;
        float x = direction > 0f ? couch.max.x + .88f : couch.min.x - .88f;
        float z = couch.center.z + (shelf.center.z >= couch.center.z ? .12f : -.12f);
        if (oldDesk.HasValue && Vector2.Distance(new Vector2(oldDesk.Value.center.x, oldDesk.Value.center.z),
                                                 new Vector2(x, z)) < 1.35f)
        {
            x = oldDesk.Value.center.x;
            z = oldDesk.Value.center.z;
        }
        x = Mathf.Clamp(x, room.min.x + 1.00f, room.max.x - 1.00f);
        z = Mathf.Clamp(z, room.min.z + .75f, room.max.z - .75f);
        return new Vector3(x, room.max.y + .78f, z);
    }

    private void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path) ||
            floor == null || sofa == null || bookcase == null)
        {
            EditorUtility.DisplayDialog("Correcao 22B", "Abra e salve a cena Sala e preencha os tres campos obrigatorios.", "OK");
            return;
        }
        if (floor.gameObject.scene != scene || sofa.gameObject.scene != scene || bookcase.gameObject.scene != scene ||
            !sofa.gameObject.activeInHierarchy || !bookcase.gameObject.activeInHierarchy)
        {
            EditorUtility.DisplayDialog("Correcao 22B", "As referencias devem pertencer a cena ativa e estar visiveis.", "OK");
            return;
        }

        Bounds room = floor.bounds;
        Bounds couch = sofa.bounds;
        Bounds shelf = bookcase.bounds;
        if (room.size.x < 7 || room.size.z < 6 || room.size.y > 1.0f ||
            !Inside(room, couch.center, .2f) || !Inside(room, shelf.center, .2f) ||
            Mathf.Abs(couch.center.y - room.max.y) > 1.2f || shelf.size.y < 1.3f ||
            Vector3.Distance(new Vector3(couch.center.x, 0f, couch.center.z),
                             new Vector3(shelf.center.x, 0f, shelf.center.z)) > 12f)
        {
            EditorUtility.DisplayDialog("Correcao 22B", "Os objetos selecionados nao parecem pertencer a mesma regiao da sala.\nNenhuma alteracao feita.", "OK");
            return;
        }

        // Desenhar uma escrivaninha compacta, sem acrescentar outra sala/moveis grandes.
        Vector3 size = new Vector3(1.24f, .08f, .64f);
        Vector3 preferred = forceCustomLocation ? customPosition :
            EstimatePosition(room, couch, shelf, sideTable != null ? (Bounds?)sideTable.bounds : null);
        preferred.y = room.max.y + .79f;

        Transform oldGroup = FindSceneTransform(scene, GroupName);
        Renderer oldTable = sideTable != null && sideTable.gameObject.activeInHierarchy ? sideTable : null;
        List<Collider> obstacles = new List<Collider>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            {
                if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                if (IsChildOf(c.transform, floor.transform) || IsChildOf(c.transform, oldGroup)) continue;
                if (oldTable != null && IsChildOf(c.transform, oldTable.transform)) continue;
                // Objetos finos no chao podem ser tapetes; nao bloqueiam pernas.
                if (c.bounds.max.y <= room.max.y + .08f) continue;
                obstacles.Add(c);
            }
        }

        Vector3 chosen = default(Vector3);
        string lastObstacle = "";
        bool found = false;
        // Testa primeiro a posicao planejada, depois pequenos deslocamentos locais.
        float[] xs = forceCustomLocation ? new[] { 0f } : new[] { 0f, .25f, -.25f, .50f, -.50f, .75f, -.75f };
        float[] zs = forceCustomLocation ? new[] { 0f } : new[] { 0f, -.20f, .20f, -.45f, .45f, -.70f, .70f };
        foreach (float dx in xs)
        {
            foreach (float dz in zs)
            {
                Vector3 v = preferred + new Vector3(dx, 0, dz);
                Bounds footprint = new Bounds(new Vector3(v.x, room.max.y + .40f, v.z),
                                              new Vector3(size.x, .80f, size.z));
                if (!InsideRoom(room, footprint, .22f)) continue;
                // Deve continuar perto do sofa e da estante, sem saltos absurdos.
                if (Mathf.Abs(v.x - couch.center.x) > 3.30f ||
                    Mathf.Abs(v.z - couch.center.z) > 1.65f) continue;
                Collider blocker = obstacles.FirstOrDefault(c => OverlapWithMargin(footprint, c.bounds, .06f));
                if (blocker != null) { lastObstacle = blocker.name; continue; }
                chosen = v;
                found = true;
                break;
            }
            if (found) break;
        }
        if (!found)
        {
            EditorUtility.DisplayDialog("Correcao 22B - Sem espaco seguro",
                "Nao encontrei uma posicao livre perto do sofa, dentro do piso. " +
                (string.IsNullOrEmpty(lastObstacle) ? "" : "Um dos objetos que bloqueiam o local e: " + lastObstacle + ".\n") +
                "Nenhuma alteracao foi feita.\n\n" +
                "Voce pode ativar o ajuste manual e informar uma posicao livre, ou enviar o arquivo Sala.unity para um ajuste preciso.", "OK");
            return;
        }

        Transform parent = FindSceneTransform(scene, "14_SalaDeEstar_Anos2000_RotasNaturais");
        if (parent == null || !parent.gameObject.activeInHierarchy)
            parent = FindSceneTransform(scene, "SausageRun_Prototipo");
        if (parent == null) parent = sofa.transform.parent;
        if (parent == null)
        {
            EditorUtility.DisplayDialog("Correcao 22B", "Nao foi possivel localizar um grupo para a nova escrivaninha.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Correcao 22B - Confirmacao",
            "Posicao validada: " + chosen.ToString("F2") + ".\n\n" +
            "Vou montar SOMENTE a escrivaninha, perto do sofa e da estante existentes. " +
            "A mesa lateral antiga sera desativada se estiver selecionada, mas nao sera apagada. " +
            "As prateleiras e o biscoito existentes nao serao modificados.\n\n" +
            "Um backup da cena sera criado antes de aplicar.", "Aplicar", "Cancelar")) return;

        string backupDir = "Assets/_SausageRun3D/Scenes";
        if (!AssetDatabase.IsValidFolder(backupDir)) backupDir = "Assets";
        string backup = AssetDatabase.GenerateUniqueAssetPath(backupDir + "/Sala_BACKUP_AntesCorrecao22B.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 22B", "Falha ao salvar o backup. Nenhuma alteracao foi feita.", "OK");
            return;
        }

        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 22B: Escrivaninha integrada");
        try
        {
            if (oldGroup != null) Undo.DestroyObjectImmediate(oldGroup.gameObject);
            if (oldTable != null)
            {
                Undo.RecordObject(oldTable.gameObject, "Ocultar mesa antiga");
                oldTable.gameObject.SetActive(false);
                EditorUtility.SetDirty(oldTable.gameObject);
            }

            Material wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/_SausageRun3D/Materials/14_MadeiraClara.mat") ??
                            bookcase.sharedMaterial;
            Material dark = AssetDatabase.LoadAssetAtPath<Material>("Assets/_SausageRun3D/Materials/14_MadeiraEscura.mat") ??
                            bookcase.sharedMaterial;
            GameObject groupGo = new GameObject(GroupName);
            Undo.RegisterCreatedObjectUndo(groupGo, "Criar grupo escrivaninha");
            groupGo.transform.SetParent(parent, true);
            groupGo.transform.position = Vector3.zero;
            groupGo.transform.rotation = Quaternion.identity;
            Transform group = groupGo.transform;

            GameObject tabletop = Box(group, "Escrivaninha_Tampo", chosen, size, wood);
            float floorY = room.max.y;
            float sx = size.x * .5f - .08f;
            float sz = size.z * .5f - .07f;
            for (int ix = -1; ix <= 1; ix += 2)
                for (int iz = -1; iz <= 1; iz += 2)
                    Box(group, "Escrivaninha_Pe_" + ix + "_" + iz,
                        new Vector3(chosen.x + ix * sx, floorY + .375f, chosen.z + iz * sz),
                        new Vector3(.07f, .75f, .07f), dark);

            Box(group, "Escrivaninha_Gaveta",
                new Vector3(chosen.x, floorY + .67f, chosen.z - size.z * .5f + .045f),
                new Vector3(.55f, .13f, .07f), dark);

            // Registra o tampo como objeto escalavel, sem depender de uma
            // compilacao vinculada a uma versao especifica de ScoobyEscalada.
            bool registered = RegisterClimbableInScene(scene, tabletop.GetComponent<Collider>());
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new Exception("Nao foi possivel salvar a cena modificada.");
            Undo.CollapseUndoOperations(undoGroup);
            Selection.activeGameObject = groupGo;
            EditorGUIUtility.PingObject(groupGo);
            status = "Aplicado. Escrivaninha criada DENTRO da sala. Backup: " + backup;
            EditorUtility.DisplayDialog("Correcao 22B aplicada",
                "A escrivaninha foi colocada dentro da sala, aproveitando o sofa e a estante existentes.\n" +
                (registered ? "O tampo foi incluido na escalada.\n" :
                    "ATENCAO: adicione o collider Escrivaninha_Tampo manualmente na lista de escalada de Scooby.\n") +
                "\nBackup: " + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Correcao 22B: " + ex);
            Undo.RevertAllDownToGroup(undoGroup);
            EditorUtility.DisplayDialog("Correcao 22B", "Erro ao aplicar. Alteracoes revertidas pelo Undo.\nBackup: " + backup, "OK");
        }
    }

    private static bool RegisterClimbableInScene(Scene scene, Collider collider)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            MonoBehaviour[] behaviours = root.GetComponentsInChildren<MonoBehaviour>(true);
            foreach (MonoBehaviour mb in behaviours)
            {
                if (mb == null || mb.GetType().Name != "ScoobyEscalada") continue;
                SerializedObject so = new SerializedObject(mb);
                SerializedProperty array = so.FindProperty("objetosEscalaveisExtras");
                if (array == null || !array.isArray) continue;
                for (int i = 0; i < array.arraySize; i++)
                    if (array.GetArrayElementAtIndex(i).objectReferenceValue == collider) return true;
                array.InsertArrayElementAtIndex(array.arraySize);
                array.GetArrayElementAtIndex(array.arraySize - 1).objectReferenceValue = collider;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(mb);
                return true;
            }
        }
        return false;
    }

    private static Transform FindSceneTransform(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform t = FindRecursive(root.transform, name);
            if (t != null) return t;
        }
        return null;
    }
    private static Transform FindRecursive(Transform root, string name)
    {
        if (root.name == name) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            Transform t = FindRecursive(root.GetChild(i), name);
            if (t != null) return t;
        }
        return null;
    }
    private static bool IsChildOf(Transform t, Transform parent)
    {
        return parent != null && (t == parent || t.IsChildOf(parent));
    }
    private static bool Inside(Bounds floor, Vector3 p, float margin)
    {
        return p.x > floor.min.x + margin && p.x < floor.max.x - margin &&
               p.z > floor.min.z + margin && p.z < floor.max.z - margin;
    }
    private static bool InsideRoom(Bounds floor, Bounds objectBounds, float margin)
    {
        return objectBounds.min.x > floor.min.x + margin && objectBounds.max.x < floor.max.x - margin &&
               objectBounds.min.z > floor.min.z + margin && objectBounds.max.z < floor.max.z - margin;
    }
    private static bool OverlapWithMargin(Bounds a, Bounds b, float gap)
    {
        return a.min.x + gap < b.max.x && a.max.x - gap > b.min.x &&
               a.min.y + gap < b.max.y && a.max.y - gap > b.min.y &&
               a.min.z + gap < b.max.z && a.max.z - gap > b.min.z;
    }
    private static GameObject Box(Transform parent, string name, Vector3 worldPos, Vector3 size, Material material)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Undo.RegisterCreatedObjectUndo(go, "Criar " + name);
        go.name = name;
        go.transform.SetParent(parent, true);
        go.transform.position = worldPos;
        go.transform.rotation = Quaternion.identity;
        // Compensa escala de grupos que tenham sido redimensionados no Editor.
        Vector3 parentScale = parent.lossyScale;
        go.transform.localScale = new Vector3(size.x / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
                                              size.y / Mathf.Max(.001f, Mathf.Abs(parentScale.y)),
                                              size.z / Mathf.Max(.001f, Mathf.Abs(parentScale.z)));
        if (material != null) go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }
}
#endif
