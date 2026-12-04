using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Sausage Run 3D - Correcao 20
/// Remove da visualizacao as regioes 17/19 ancoradas fora do mapa.
/// Restaura a base da Etapa 14 SEM construir nenhuma geometria nova.
/// Recupera apenas os biscoitos que estao realmente fora dos limites do piso.
/// </summary>
public static class SausageRunCorrecao20_RetornoAoMapa
{
    private const string MenuName = "Sausage Run/20 - Remover correcoes 17-19 fora do mapa";
    private const string SceneFolder = "Assets/_SausageRun3D/Scenes";
    private const string Stage14Name = "14_SalaDeEstar_Anos2000_RotasNaturais";
    private const string Stage17Name = "17_RegiaoTV_Natural";

    [MenuItem(MenuName)]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 20", "Saia do Play Mode antes de executar.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        GameObject proto = GameObject.Find("SausageRun_Prototipo");
        Transform stage14 = proto == null ? null : proto.transform.Find(Stage14Name);
        Transform floor = proto == null ? null : proto.transform.Find("01_Pisos/Chao_Sala");
        Renderer floorRenderer = floor == null ? null : floor.GetComponent<Renderer>();
        Transform challengeGroup = proto == null ? null : proto.transform.Find("07_Desafio_Biscoitos");
        DesafioBiscoitos challenge = challengeGroup == null ? null : challengeGroup.GetComponent<DesafioBiscoitos>();

        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path) || stage14 == null ||
            floorRenderer == null || challenge == null || challenge.biscoitos == null ||
            challenge.biscoitos.Length != 5)
        {
            EditorUtility.DisplayDialog("Correcao 20",
                "A cena Sala precisa ter a Etapa 14, o piso Chao_Sala e os 5 biscoitos.\n\n" +
                "Nenhuma alteracao foi feita.\n" +
                "Para uma correcao precisa, envie o arquivo .unity da cena e os scripts relevantes.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(SceneFolder))
        {
            EditorUtility.DisplayDialog("Correcao 20", "A pasta de backup nao existe: " + SceneFolder + ". Nenhuma alteracao foi feita.", "OK");
            return;
        }

        Bounds room = floorRenderer.bounds;
        if (room.size.x < 5f || room.size.z < 5f || room.size.x > 80f || room.size.z > 80f)
        {
            EditorUtility.DisplayDialog("Correcao 20", "O piso encontrado nao tem dimensoes validas. Nenhuma alteracao foi feita.", "OK");
            return;
        }

        Transform stage17 = FindInSceneIncludingInactive(scene, Stage17Name);
        Transform stage15 = proto.transform.Find("15_SalaNatural_Confortavel");
        if (!EditorUtility.DisplayDialog("Correcao 20 - voltar ao mapa",
            "A Correcao 19 alterou objetos dentro do grupo 17. Esse grupo pertence a uma ancora " +
            "que ficou fora do comodo.\n\n" +
            "Esta operacao:\n" +
            "1. Desativa o grupo 17, com o sofa/armario/muretas da 19.\n" +
            "2. Reativa a base existente da Etapa 14.\n" +
            "3. Recupera biscoitos fora do piso para as plataformas da 14.\n" +
            "4. NAO cria ou move moveis novos.\n\n" +
            "Um backup da cena sera criado.", "Aplicar", "Cancelar")) return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(SceneFolder + "/Sala_BACKUP_AntesCorrecao20.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 20", "Falha ao criar backup. Nenhuma alteracao feita.", "OK");
            return;
        }

        try
        {
            int disabled = 0;
            if (stage17 != null && stage17.gameObject.activeSelf)
            {
                Undo.RecordObject(stage17.gameObject, "Desativar regiao 17/19 fora do mapa");
                stage17.gameObject.SetActive(false);
                EditorUtility.SetDirty(stage17.gameObject);
                disabled++;
            }

            // A 15 ja havia sido descartada. Se estiver ativa simultaneamente com a 14,
            // ela cria moveis duplicados: desativa-a sem apagar.
            if (stage15 != null && stage15.gameObject.activeSelf)
            {
                Undo.RecordObject(stage15.gameObject, "Desativar duplicacao da etapa 15");
                stage15.gameObject.SetActive(false);
                EditorUtility.SetDirty(stage15.gameObject);
                disabled++;
            }

            if (!stage14.gameObject.activeSelf)
            {
                Undo.RecordObject(stage14.gameObject, "Reativar sala da Etapa 14");
                stage14.gameObject.SetActive(true);
                EditorUtility.SetDirty(stage14.gameObject);
            }

            int recovered = RecoverCookiesOutsideRoom(challenge.biscoitos, stage14, room);
            Physics.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Selection.activeTransform = stage14;
            EditorGUIUtility.PingObject(stage14.gameObject);

            EditorUtility.DisplayDialog("Correcao 20 concluida",
                "A cena volta a usar a base da Etapa 14.\n" +
                "Grupos indesejados desativados: " + disabled + "\n" +
                "Biscoitos recuperados para a sala: " + recovered + "\n\n" +
                "Nenhum objeto novo foi criado.\n\n" +
                "Backup: " + backup + "\n\n" +
                "Confira a vista Scene antes de salvar novos ajustes.", "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Sausage Run Correcao 20: " + ex);
            EditorUtility.DisplayDialog("Correcao 20", "Falha ao aplicar. Use o backup:\n" + backup + "\nConsulte o Console.", "OK");
        }
    }

    private static Transform FindInSceneIncludingInactive(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindRecursive(root.transform, name);
            if (found != null) return found;
        }
        return null;
    }

    private static Transform FindRecursive(Transform t, string name)
    {
        if (t.name == name) return t;
        for (int i = 0; i < t.childCount; i++)
        {
            Transform found = FindRecursive(t.GetChild(i), name);
            if (found != null) return found;
        }
        return null;
    }

    private static int RecoverCookiesOutsideRoom(BiscoitoColetavel[] cookies, Transform stage14, Bounds floor)
    {
        Transform routes = stage14.Find("02_Rotas_Aereas");
        if (routes == null) return 0;

        string[] routeGroups = {
            null,
            "01_Rota_Sofa_EstanteEsquerda",
            "02_Rota_Aparador_Direito",
            "03_Rota_Estante_Fundo",
            "04_Rota_Parede_TV"
        };
        string[] platformNames = {
            null,
            "L_Plataforma_Final",
            "R_Plataforma_Final",
            "B_Plataforma_Final",
            "F_Plataforma_Final"
        };

        int count = 0;
        for (int i = 0; i < cookies.Length; i++)
        {
            BiscoitoColetavel cookie = cookies[i];
            if (cookie == null) continue;
            Vector3 pos = cookie.transform.position;
            bool outOfBounds = pos.x < floor.min.x + .10f || pos.x > floor.max.x - .10f ||
                               pos.z < floor.min.z + .10f || pos.z > floor.max.z - .10f;
            if (!outOfBounds) continue;

            if (i == 0)
            {
                // O cookie 1 pertence ao desafio especial do sofa e nao pode ser movido
                // automaticamente para outro ponto. Nao inventamos sua coordenada.
                Debug.LogWarning("Correcao 20: o biscoito 1 esta fora da sala. " +
                                 "Revise o desafio original do sofa. Ele nao foi movido automaticamente.");
                continue;
            }

            Transform group = routes.Find(routeGroups[i]);
            Transform platform = group == null ? null : group.Find(platformNames[i]);
            Renderer platformRenderer = platform == null ? null : platform.GetComponent<Renderer>();
            if (platformRenderer == null || !platform.gameObject.activeInHierarchy)
            {
                Debug.LogWarning("Correcao 20: plataforma nao encontrada para biscoito " + (i + 1));
                continue;
            }

            Bounds platformBounds = platformRenderer.bounds;
            Vector3 destination = platformBounds.center;
            destination.y = platformBounds.max.y + .24f;
            bool destinationInside = destination.x > floor.min.x + .2f && destination.x < floor.max.x - .2f &&
                                     destination.z > floor.min.z + .2f && destination.z < floor.max.z - .2f;
            if (!destinationInside)
            {
                Debug.LogWarning("Correcao 20: plataforma fora do piso para biscoito " + (i + 1) + ". Nao alterado.");
                continue;
            }

            Undo.RecordObject(cookie.transform, "Recuperar biscoito fora da sala");
            cookie.transform.position = destination;
            EditorUtility.SetDirty(cookie.transform);

            if (cookie.distanciaDeColeta < .8f)
            {
                Undo.RecordObject(cookie, "Ajustar distancia coleta");
                cookie.distanciaDeColeta = .8f;
                EditorUtility.SetDirty(cookie);
            }
            count++;
        }
        return count;
    }
}
