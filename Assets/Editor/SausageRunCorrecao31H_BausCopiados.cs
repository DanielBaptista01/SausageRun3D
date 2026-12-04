#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 31H: corrige somente os componentes/referencias de interacao de baus
/// duplicados na Hierarchy. Nao muda escala, posicao, rotacao, materiais,
/// colliders, tampa, desenho, IA ou personagens da cena.
/// </summary>
public sealed class SausageRunCorrecao31H_BausCopiados : EditorWindow
{
    private const string Menu = "Sausage Run/31H - Reconhecer e corrigir baus copiados";
    private Vector2 scroll;
    private readonly List<Transform> baus = new List<Transform>();
    private Scene cena;

    [MenuItem(Menu)]
    public static void Abrir()
    {
        var w = GetWindow<SausageRunCorrecao31H_BausCopiados>("Correcao 31H - Baus copiados");
        w.minSize = new Vector2(670, 380);
        w.Atualizar();
        w.Show();
    }

    private void OnFocus() { Atualizar(); }

    private void Atualizar()
    {
        baus.Clear();
        cena = SceneManager.GetActiveScene();
        if (cena.IsValid() && cena.isLoaded)
        {
            foreach (GameObject raiz in cena.GetRootGameObjects())
            {
                foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                {
                    if (t.Find("Fundo_Bau") == null) continue;
                    if (Buscar(t, "Tampa_Pivo_Dobradiça") == null) continue;
                    if (!baus.Contains(t)) baus.Add(t);
                }
            }
        }
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Space(9);
        EditorGUILayout.LabelField("CORRECAO 31H  |  Interacao de baus duplicados", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Corrige a copia do bau que nao mostra [F] para interagir. " +
            "A ferramenta encontra os baus com Fundo_Bau e dobradica, " +
            "adiciona o componente de esconderijo quando estiver faltando e " +
            "ajusta referencias que estejam apontando para outro bau.\n\n" +
            "Nao move, rotaciona, escala, apaga nem reconstrói nenhuma peca.",
            MessageType.Info);
        if (GUILayout.Button("ATUALIZAR LISTA DE BAUS", GUILayout.Height(28))) Atualizar();
        GUILayout.Space(4);
        if (baus.Count == 0)
        {
            EditorGUILayout.HelpBox(
                "Nenhum baú completo foi encontrado nesta cena. " +
                "Se você duplicou apenas uma peça visual, duplique o objeto raiz inteiro na Hierarchy.", MessageType.Warning);
            return;
        }

        EditorGUILayout.LabelField("Baús completos encontrados: " + baus.Count, EditorStyles.boldLabel);
        if (baus.Count < 4)
            EditorGUILayout.HelpBox(
                "Se você possui quatro baús e apenas " + baus.Count + " aparecem aqui, " +
                "o quarto provavelmente foi copiado sem a raiz completa (Fundo_Bau + tampa). " +
                "Nesse caso, duplique o BAÚ INTEIRO, não apenas suas peças visuais.",
                MessageType.Warning);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (Transform bau in baus)
        {
            if (bau == null) continue;
            BauTesouroEsconderijo logica = bau.GetComponent<BauTesouroEsconderijo>();
            Transform dobradica = Buscar(bau, "Tampa_Pivo_Dobradiça");
            bool referenciasOk = logica != null && logica.tampaPivo != null &&
                logica.tampaPivo.IsChildOf(bau) &&
                (logica.pontoInterior == null || logica.pontoInterior.IsChildOf(bau)) &&
                (logica.pontoSaida == null || logica.pontoSaida.IsChildOf(bau));
            string status;
            if (!bau.gameObject.activeInHierarchy) status = "Objeto desativado (nao interage enquanto inativo)";
            else if (logica == null) status = "FALTA BauTesouroEsconderijo";
            else if (!logica.enabled) status = "Script de interacao desativado";
            else if (!referenciasOk) status = "Referencias incorretas";
            else status = "Interacao instalada";

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(Caminho(bau), EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Status: " + status);
            EditorGUILayout.LabelField("Tampa propria: " + (dobradica == null ? "nao encontrada" : dobradica.name));
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Selecionar na Hierarchy", GUILayout.Width(185)))
                {
                    Selection.activeGameObject = bau.gameObject;
                    EditorGUIUtility.PingObject(bau.gameObject);
                }
                EditorGUILayout.LabelField("Posicao: " + bau.position.ToString("F2"));
            }
            EditorGUILayout.EndVertical();
        }
        EditorGUILayout.EndScrollView();
        GUILayout.Space(8);
        GUI.enabled = !EditorApplication.isPlayingOrWillChangePlaymode && baus.Count > 0;
        if (GUILayout.Button("CRIAR BACKUP E CORRIGIR INTERACAO DOS BAUS", GUILayout.Height(38))) Reparar();
        GUI.enabled = true;
        GUILayout.Space(5);
        EditorGUILayout.HelpBox(
            "Para novos baus, duplique sempre o objeto raiz BauTesouro_Esconderijo_XX. " +
            "Depois rode esta correção. A tela de interação só aparece se Scooby estiver perto do corpo físico.",
            MessageType.None);
    }

    private void Reparar()
    {
        if (!EditorUtility.DisplayDialog("Correcao 31H",
            "Ajustar apenas os scripts de interacao e referencias dos baus detectados? " +
            "Um backup sera criado antes. Nenhuma peca visual sera modificada.",
            "Criar backup e corrigir", "Cancelar")) return;

        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Correcao 31H", "Abra e salve a cena Sala antes de aplicar.", "OK");
            return;
        }

        // Copia de seguranca antes de quaisquer alteracoes.
        string backup = AssetDatabase.GenerateUniqueAssetPath(
            "Assets/Sala_BACKUP_Antes31H.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 31H", "Nao foi possivel criar o backup. Operacao cancelada.", "OK");
            return;
        }

        Transform scooby = BuscarObjetoDaCena("Scooby");
        MariaAI maria = BuscarMariaDaCena();
        int adicionados = 0, corrigidos = 0, inativos = 0;
        int grupoUndo = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Correcao 31H - Interacao dos baus");

        foreach (Transform raiz in baus)
        {
            if (raiz == null) continue;
            if (!raiz.gameObject.activeInHierarchy) { inativos++; continue; }

            Transform pivo = Buscar(raiz, "Tampa_Pivo_Dobradiça");
            if (pivo == null) continue;
            BauTesouroEsconderijo logica = raiz.GetComponent<BauTesouroEsconderijo>();
            if (logica == null)
            {
                logica = Undo.AddComponent<BauTesouroEsconderijo>(raiz.gameObject);
                adicionados++;
            }
            Undo.RecordObject(logica, "Vincular baú copiado a própria tampa");
            bool mudou = false;
            if (!logica.enabled) { logica.enabled = true; mudou = true; }
            if (logica.tampaPivo != pivo) { logica.tampaPivo = pivo; mudou = true; }
            Transform interior = Buscar(raiz, "Scooby_Dentro");
            Transform saida = Buscar(raiz, "Scooby_Saida");
            if (interior != null && logica.pontoInterior != interior) { logica.pontoInterior = interior; mudou = true; }
            if (interior == null && logica.pontoInterior != null && !logica.pontoInterior.IsChildOf(raiz))
            { logica.pontoInterior = null; mudou = true; }
            if (saida != null && logica.pontoSaida != saida) { logica.pontoSaida = saida; mudou = true; }
            if (saida == null && logica.pontoSaida != null && !logica.pontoSaida.IsChildOf(raiz))
            { logica.pontoSaida = null; mudou = true; }
            Collider tampaCollider = Buscar(pivo, "Tampa_Madeira") != null ?
                Buscar(pivo, "Tampa_Madeira").GetComponent<Collider>() : null;
            if (tampaCollider != null &&
                (logica.collidersTampa == null || logica.collidersTampa.Length != 1 ||
                 logica.collidersTampa[0] != tampaCollider))
            {
                logica.collidersTampa = new Collider[] { tampaCollider };
                mudou = true;
            }
            if (scooby != null && logica.scooby != scooby) { logica.scooby = scooby; mudou = true; }
            if (maria != null && logica.maria != maria) { logica.maria = maria; mudou = true; }
            if (mudou) corrigidos++;
            EditorUtility.SetDirty(logica);
        }

        EditorSceneManager.MarkSceneDirty(cena);
        EditorSceneManager.SaveScene(cena);
        Undo.CollapseUndoOperations(grupoUndo);
        Atualizar();
        EditorUtility.DisplayDialog("Correcao 31H concluida",
            "Baús detectados: " + baus.Count + "\n" +
            "Scripts adicionados: " + adicionados + "\n" +
            "Referencias corrigidas: " + corrigidos + "\n" +
            "Baús inativos (ignorados): " + inativos + "\n\n" +
            "Backup: " + backup + "\n\n" +
            "Teste [F] ao lado do quarto baú no Play Mode.", "OK");
    }

    private static Transform Buscar(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (t != raiz && t.name == nome) return t;
        return null;
    }

    private static Transform BuscarObjetoDaCena(string nome)
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject raiz in scene.GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t;
        return null;
    }

    private static MariaAI BuscarMariaDaCena()
    {
        Scene scene = SceneManager.GetActiveScene();
        foreach (GameObject raiz in scene.GetRootGameObjects())
        {
            MariaAI[] agentes = raiz.GetComponentsInChildren<MariaAI>(true);
            if (agentes.Length > 0) return agentes[0];
        }
        return null;
    }

    private static string Caminho(Transform t)
    {
        string path = t.name;
        while (t.parent != null)
        {
            t = t.parent;
            path = t.name + "/" + path;
        }
        return path;
    }
}
#endif
