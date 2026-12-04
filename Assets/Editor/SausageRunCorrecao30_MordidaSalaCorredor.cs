#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Corrige as referencias dos objetos mordiveis existentes para Sala + Corredor;
/// tambem permite habilitar mordida em moveis selecionados, SEM criar geometria.
/// </summary>
public static class SausageRunCorrecao30_MordidaSalaCorredor
{
    const string MenuReparar = "Sausage Run/30 - Mordida na sala e corredor (atualizar existentes)";
    const string MenuSelecionados = "Sausage Run/30 - Tornar moveis selecionados mordiveis";
    const string PastaBackups = "Assets/_SausageRun3D/Scenes";

    [MenuItem(MenuReparar)]
    static void RepararExistentes()
    {
        Scene scene;
        if (!Preparar(out scene)) return;

        Renderer pisoSala = BuscarPiso(scene, "Chao_Sala", "Piso_Sala");
        Renderer pisoCorredor = BuscarPiso(scene, "Chao_Corredor", "Piso_Corredor");
        if (pisoSala == null || pisoCorredor == null)
        {
            EditorUtility.DisplayDialog("Etapa 30",
                "Nao encontrei os dois pisos.\nSala: " + (pisoSala == null ? "ausente" : pisoSala.name) +
                "\nCorredor: " + (pisoCorredor == null ? "ausente" : pisoCorredor.name) +
                "\n\nA cena nao foi alterada.", "OK");
            return;
        }

        List<ObjetoMordivel> moveis = TodosMordiveis(scene).Where(m => m != null).ToList();
        if (!EditorUtility.DisplayDialog("Etapa 30 - Sala e corredor",
            "Foram encontrados " + moveis.Count + " objetos com ObjetoMordivel.\n\n" +
            "Atualizar seus pisos permitidos para Chao_Sala + Chao_Corredor?\n\n" +
            "Nenhum movel sera criado, movido ou redimensionado.\n" +
            "Um backup da cena sera salvo primeiro.", "Aplicar", "Cancelar")) return;

        string backup;
        if (!Backup(scene, out backup)) return;

        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Etapa 30 - Liberar mordida sala e corredor");
        try
        {
            foreach (ObjetoMordivel m in moveis)
                PrepararMordivel(m, pisoSala, pisoCorredor);

            GarantirControladorScooby(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(undo);
            EditorUtility.DisplayDialog("Etapa 30 aplicada",
                moveis.Count + " objetos mordiveis agora aceitam os pisos da sala e corredor.\n" +
                "Paredes e colisoes continuam ativas.\n\nBackup: " + backup +
                "\n\nPara morder moveis da sala que ainda NAO tenham ObjetoMordivel, selecione-os na Hierarchy e use:\n" +
                "Sausage Run > 30 - Tornar moveis selecionados mordiveis.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 30 - falha: " + ex);
            Undo.RevertAllDownToGroup(undo);
            EditorUtility.DisplayDialog("Etapa 30", "Erro ao aplicar. Veja o Console.\nBackup: " + backup, "OK");
        }
    }

    [MenuItem(MenuSelecionados)]
    static void TornarSelecionadosMordiveis()
    {
        Scene scene;
        if (!Preparar(out scene)) return;
        Renderer pisoSala = BuscarPiso(scene, "Chao_Sala", "Piso_Sala");
        Renderer pisoCorredor = BuscarPiso(scene, "Chao_Corredor", "Piso_Corredor");
        if (pisoSala == null || pisoCorredor == null)
        {
            EditorUtility.DisplayDialog("Etapa 30", "Selecione uma cena que tenha Chao_Sala e Chao_Corredor.", "OK");
            return;
        }

        List<GameObject> selecionados = Selection.gameObjects
            .Where(go => go != null && go.scene == scene)
            .Distinct().ToList();
        if (selecionados.Count == 0)
        {
            EditorUtility.DisplayDialog("Etapa 30",
                "Selecione na Hierarchy um ou mais moveis da sala (pufe, bau, caixa, banquinho etc.) " +
                "e tente novamente.\n\nNao selecione parede, chao, teto, sofa inteiro ou grupos de toda a sala.", "OK");
            return;
        }

        foreach (GameObject go in selecionados)
        {
            if (ObjetoEstrutural(go))
            {
                EditorUtility.DisplayDialog("Etapa 30", "Selecao recusada: " + go.name +
                    " parece ser parte da estrutura da cena, nao um movel solto.", "OK");
                return;
            }
            // Se o objeto estiver aninhado em outro movel mordivel, nao duplicar componentes.
            ObjetoMordivel pai = go.GetComponentInParent<ObjetoMordivel>();
            if (pai != null && pai.gameObject != go)
            {
                EditorUtility.DisplayDialog("Etapa 30", "'" + go.name + "' e parte do movel mordivel '" + pai.name +
                    "'. Selecione a raiz do movel em vez de sua tampa/almofada.", "OK");
                return;
            }
        }

        string nomes = string.Join(", ", selecionados.Select(go => go.name).ToArray());
        if (!EditorUtility.DisplayDialog("Etapa 30 - Tornar mordiveis",
            "Marcar como mordiveis os seguintes objetos existentes?\n\n" + nomes +
            "\n\nA ferramenta adiciona componentes (BoxCollider, Rigidbody e ObjetoMordivel, se faltarem), " +
            "mas NAO modifica posicao, tamanho, materiais nem cria moveis.\n" +
            "Sera criado um backup da cena.", "Aplicar", "Cancelar")) return;

        string backup;
        if (!Backup(scene, out backup)) return;
        int undo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Etapa 30 - Tornar moveis mordiveis");
        try
        {
            int total = 0;
            foreach (GameObject go in selecionados)
            {
                BoxCollider box = go.GetComponent<BoxCollider>();
                if (box == null)
                {
                    box = Undo.AddComponent<BoxCollider>(go);
                    AjustarColliderAosRenderers(box);
                }
                if (!box.enabled)
                {
                    Undo.RecordObject(box, "Habilitar collider de mordida");
                    box.enabled = true;
                }

                Rigidbody corpo = go.GetComponent<Rigidbody>();
                if (corpo == null) corpo = Undo.AddComponent<Rigidbody>(go);
                Undo.RecordObject(corpo, "Corpo movel horizontal");
                corpo.isKinematic = true;
                corpo.useGravity = false;
                corpo.constraints = RigidbodyConstraints.FreezeRotation | RigidbodyConstraints.FreezePositionY;

                ObjetoMordivel mordivel = go.GetComponent<ObjetoMordivel>();
                if (mordivel == null) mordivel = Undo.AddComponent<ObjetoMordivel>(go);
                Undo.RecordObject(mordivel, "Mordida sala e corredor");
                mordivel.podeMover = true;
                mordivel.nomeExibicao = go.name.Replace('_', ' ');
                PrepararMordivel(mordivel, pisoSala, pisoCorredor);
                total++;
            }
            GarantirControladorScooby(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(undo);
            EditorUtility.DisplayDialog("Etapa 30",
                total + " moveis habilitados para mordida em sala e corredor!\n\n" +
                "G para morder/soltar; WASD para deslocar.\n\n" +
                "Backup salvo em:\n" + backup, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Etapa 30 - falha ao adicionar componente: " + ex);
            Undo.RevertAllDownToGroup(undo);
            EditorUtility.DisplayDialog("Etapa 30", "Nao foi possivel habilitar selecao. Veja Console.\nBackup: " + backup, "OK");
        }
    }

    static void PrepararMordivel(ObjetoMordivel m, Renderer sala, Renderer corredor)
    {
        Undo.RecordObject(m, "Liberar sala e corredor");
        m.permitirSalaECorredor = true;
        m.pisosAdicionais = new[] { sala, corredor };
        if (m.pisoPermitido == null)
        {
            Vector3 centro = m.transform.position;
            // Seleciona como referencia principal o piso onde o movel esta atualmente.
            m.pisoPermitido = DentroXZ(sala.bounds, centro) ? sala : corredor;
        }
        EditorUtility.SetDirty(m);
    }

    static bool DentroXZ(Bounds b, Vector3 p)
    {
        return p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z;
    }

    static void AjustarColliderAosRenderers(BoxCollider box)
    {
        Renderer[] renders = box.GetComponentsInChildren<Renderer>(true);
        if (renders.Length == 0) return;
        Bounds world = renders[0].bounds;
        foreach (Renderer r in renders.Skip(1)) world.Encapsulate(r.bounds);
        Transform t = box.transform;
        Vector3 min = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        Vector3 max = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
        Vector3[] xs = { new Vector3(world.min.x, 0, 0), new Vector3(world.max.x, 0, 0) };
        foreach (Vector3 xv in xs)
        foreach (float y in new[] { world.min.y, world.max.y })
        foreach (float z in new[] { world.min.z, world.max.z })
        {
            Vector3 local = t.InverseTransformPoint(new Vector3(xv.x, y, z));
            min = Vector3.Min(min, local);
            max = Vector3.Max(max, local);
        }
        box.center = (min + max) * .5f;
        box.size = max - min;
    }

    static bool ObjetoEstrutural(GameObject go)
    {
        string nome = go.name.ToLowerInvariant();
        string[] proibidos = { "scooby", "maria", "parede", "wall", "teto", "ceiling", "chao_", "piso_", "porta", "door", "janela", "window", "global volume", "main camera", "directional light", "sala_navmesh", "salsicharun" };
        if (proibidos.Any(p => nome.Contains(p))) return true;
        if (go.GetComponent<CharacterController>() != null) return true;
        Renderer[] r = go.GetComponentsInChildren<Renderer>(true);
        if (r.Length > 35) return true; // possivel grupo de cenario inteiro
        return false;
    }

    static bool Preparar(out Scene cena)
    {
        cena = SceneManager.GetActiveScene();
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Etapa 30", "Saia do Play Mode antes de aplicar.", "OK");
            return false;
        }
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Etapa 30", "Abra e salve a cena Sala antes de aplicar.", "OK");
            return false;
        }
        return true;
    }

    static bool Backup(Scene scene, out string backup)
    {
        CriarPastas(PastaBackups);
        backup = AssetDatabase.GenerateUniqueAssetPath(PastaBackups + "/Sala_BACKUP_Antes30.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Etapa 30", "Nao foi possivel salvar backup. Nada foi modificado.", "OK");
            return false;
        }
        return true;
    }

    static void CriarPastas(string path)
    {
        string[] parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    static Renderer BuscarPiso(Scene scene, params string[] names)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            if (r.gameObject.activeInHierarchy && names.Any(n => string.Equals(n, r.name, StringComparison.OrdinalIgnoreCase)))
                return r;
        return null;
    }

    static IEnumerable<ObjetoMordivel> TodosMordiveis(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (ObjetoMordivel obj in root.GetComponentsInChildren<ObjetoMordivel>(true))
            yield return obj;
    }

    static void GarantirControladorScooby(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (CharacterController cc in root.GetComponentsInChildren<CharacterController>(true))
        {
            if (!cc.name.Equals("Scooby", StringComparison.OrdinalIgnoreCase)) continue;
            if (cc.GetComponent<ScoobyMordida>() == null)
                Undo.AddComponent<ScoobyMordida>(cc.gameObject);
            return;
        }
        Debug.LogWarning("Etapa 30: Scooby com CharacterController nao foi encontrado. Mordida nao adicionada ao jogador.");
    }
}
#endif
