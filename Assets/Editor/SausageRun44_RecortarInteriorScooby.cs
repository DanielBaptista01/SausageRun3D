#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 44: protege a camera em primeira pessoa contra interior do Scooby.
/// Nao reposiciona nem gira camera, Scooby ou ambiente. Nao altera materiais no Editor.
/// </summary>
public sealed class SausageRun44_RecortarInteriorScooby : EditorWindow
{
    private Transform scooby;
    private Transform visual;
    private Camera cameraOlhos;
    private Vector3 deslocamento = new Vector3(0f, .025f, -.035f);
    private Vector3 metade = new Vector3(.72f, .31f, .40f);
    private float raio = .12f;
    private bool desativarControladores43 = true;
    private bool preservarDetalhesSeparados = true;
    private bool usarCorVertices = false;
    private string status = "";
    private Vector2 scroll;
    private readonly List<Camera> cameras = new List<Camera>();

    [MenuItem("Sausage Run/44 - Ocultar interior do Scooby (SEM mover camera)", false, 440)]
    [MenuItem("Tools/Sausage Run/44 - Ocultacao interna primeira pessoa", false, 440)]
    public static void Abrir()
    {
        var janela = GetWindow<SausageRun44_RecortarInteriorScooby>(false, "Scooby 44 - Recorte", true);
        janela.minSize = new Vector2(590, 630);
        janela.Localizar();
        janela.Show();
    }

    private static Transform Descendente(Transform raiz, string nome)
    {
        if (raiz == null) return null;
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (string.Equals(t.name, nome, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    private void Localizar()
    {
        cameras.Clear();
        GameObject go = GameObject.Find("Scooby");
        if (go == null)
        {
            status = "Nao foi encontrado um objeto ativo chamado Scooby na cena.\n" +
                     "Se ele estiver inativo, ative-o temporariamente para instalar.";
            return;
        }
        scooby = go.transform;
        visual = Descendente(scooby, "Scooby_Visual3D");
        if (visual == null) visual = Descendente(scooby, "Scooby_GameRig");
        if (visual == null) visual = Descendente(scooby, "Scooby_Mesh");

        cameraOlhos = null;
        foreach (Camera cam in scooby.GetComponentsInChildren<Camera>(true))
            if (cam != null) cameras.Add(cam);

        // Priorizar camera realmente ativa, especialmente a MainCamera dentro de Scooby.
        foreach (Camera cam in cameras)
            if (cam.isActiveAndEnabled && cam.CompareTag("MainCamera")) { cameraOlhos = cam; break; }
        if (cameraOlhos == null)
            foreach (Camera cam in cameras)
                if (cam.isActiveAndEnabled) { cameraOlhos = cam; break; }
        if (cameraOlhos == null && cameras.Count > 0) cameraOlhos = cameras[0];
        status = "Scooby: " + scooby.name + " | Visual: " +
                (visual != null ? visual.name : "NAO ENCONTRADO") + " | Cameras: " + cameras.Count;
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("CORRECAO 44 | NAO VER O INTERIOR DO SCOOBY", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Esta correcao NAO reposiciona a camera, NAO gira a cabeca e NAO altera WASD. " +
            "Durante o Play Mode, uma regiao pequena do modelo deixa de ser desenhada " +
            "apenas na camera FP. Os materiais originais voltam ao sair do jogo.", MessageType.Info);
        if (GUILayout.Button("1. LOCALIZAR SCOOBY, CAMERA E MALHAS", GUILayout.Height(32))) Localizar();
        if (!string.IsNullOrEmpty(status)) EditorGUILayout.HelpBox(status, MessageType.None);

        scooby = (Transform)EditorGUILayout.ObjectField("Scooby raiz", scooby, typeof(Transform), true);
        visual = (Transform)EditorGUILayout.ObjectField("Visual 3D", visual, typeof(Transform), true);
        cameraOlhos = (Camera)EditorGUILayout.ObjectField("Camera da primeira pessoa", cameraOlhos, typeof(Camera), true);
        if (cameras.Count > 0)
        {
            EditorGUILayout.LabelField("Cameras encontradas:", EditorStyles.boldLabel);
            foreach (Camera c in cameras)
            {
                if (c == null) continue;
                EditorGUILayout.BeginHorizontal();
                string titulo = c.name + (c.isActiveAndEnabled ? " [ATIVA]" : " [inativa]");
                EditorGUILayout.LabelField(titulo, GUILayout.MinWidth(330));
                if (c == cameraOlhos) GUILayout.Label("SELECIONADA", GUILayout.Width(98));
                else if (GUILayout.Button("USAR", GUILayout.Width(80))) cameraOlhos = c;
                EditorGUILayout.EndHorizontal();
            }
        }
        int qtd = visual != null ? visual.GetComponentsInChildren<Renderer>(true).Length : 0;
        EditorGUILayout.HelpBox("Renderers sob Visual 3D: " + qtd + ". " +
            (qtd <= 1 ? "Se o FBX for uma malha unica, o recorte sera feito por fragmento do shader " +
                        "(nao desativa o modelo inteiro)." :
                        "Partes separadas de nariz, focinho, olhos e patas podem manter os materiais originais."),
            qtd == 0 ? MessageType.Error : MessageType.None);

        EditorGUILayout.Space(4);
        EditorGUILayout.LabelField("VOLUME OCULTO (REFERENCIA LOCAL, INDEPENDENTE DO OLHAR)", EditorStyles.boldLabel);
        deslocamento = EditorGUILayout.Vector3Field("Deslocamento do centro", deslocamento);
        metade = EditorGUILayout.Vector3Field("Metade X/Y/Z", metade);
        metade = new Vector3(Mathf.Clamp(metade.x, .03f, 1.3f),
                             Mathf.Clamp(metade.y, .03f, 1.1f),
                             Mathf.Clamp(metade.z, .03f, 1.1f));
        raio = EditorGUILayout.Slider("Raio junto da lente", raio, 0f, .28f);
        EditorGUILayout.HelpBox("Se ainda aparecer interior marrom, aumente Metade X e/ou Y. " +
            "Se o focinho ou patas desaparecerem, diminua Metade Z/Y. " +
            "Um cubo turquesa no Scene View mostra apenas a regiao que sera ocultada.", MessageType.None);
        preservarDetalhesSeparados = EditorGUILayout.ToggleLeft("Preservar malhas SEPARADAS de nariz, focinho, olhos e patas", preservarDetalhesSeparados);
        desativarControladores43 = EditorGUILayout.ToggleLeft("Desativar controlador 43, que forcava posicao da camera", desativarControladores43);
        usarCorVertices = EditorGUILayout.ToggleLeft("Modelo importado com cores nos VERTICES (desmarque se ficar escuro)", usarCorVertices);

        if (EditorApplication.isPlaying)
            EditorGUILayout.HelpBox("Saia do Play Mode antes de instalar ou remover.", MessageType.Warning);
        Shader shader = Shader.Find("SausageRun/Scooby44_RecortePrimeiraPessoa");
        if (shader == null || !shader.isSupported)
            EditorGUILayout.HelpBox("Shader de recorte nao encontrado ou nao suportado. " +
                "Verifique Assets/_SausageRun3D/Shaders/Scooby44_RecortePrimeiraPessoa.shader e Console. " +
                "A instalacao sera bloqueada.", MessageType.Error);
        else
            EditorGUILayout.HelpBox("Shader URP encontrado. Os materiais sao copiados somente em runtime.", MessageType.Info);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || cameraOlhos == null ||
                                           scooby == null || visual == null || qtd == 0 ||
                                           shader == null || !shader.isSupported))
        {
            if (GUILayout.Button("2. BACKUP E INSTALAR RECORTE INTERNO", GUILayout.Height(40))) Instalar();
            if (GUILayout.Button("ATUALIZAR PARAMETROS (sem alterar camera)", GUILayout.Height(28))) Atualizar();
            if (GUILayout.Button("DESINSTALAR 44 E REATIVAR 43 ORIGINAL", GUILayout.Height(28))) Desinstalar();
        }
        EditorGUILayout.Space(6);
        EditorGUILayout.HelpBox("No Play Mode, selecione a camera escolhida na Hierarchy > " +
            "Scooby44OcultacaoInterna. Altere 'Meia Extensao' durante o teste para refinar. " +
            "Fora do Play Mode, use ATUALIZAR PARAMETROS para salvar. " +
            "Em caso de aparencia rosa, desligue o componente imediatamente e confira Console.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private bool ReferenciasValidas()
    {
        if (scooby == null || visual == null || cameraOlhos == null) return false;
        return cameraOlhos.transform.IsChildOf(scooby) && visual.IsChildOf(scooby) &&
               cameraOlhos.gameObject.scene == scooby.gameObject.scene;
    }

    private bool Backup()
    {
        Scene cena = scooby.gameObject.scene;
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("Scooby 44", "Salve a cena .unity antes de instalar.", "OK"); return false; }
        if (!EditorSceneManager.SaveScene(cena)) return false;
        const string pasta = "Assets/_SausageRun3D/Backups/Etapa44";
        Directory.CreateDirectory(pasta);
        string nome = Path.GetFileNameWithoutExtension(cena.path) + "_antes44_" +
                      DateTime.Now.ToString("yyyyMMdd_HHmmssfff") + ".unity";
        string copia = pasta + "/" + nome;
        if (!AssetDatabase.CopyAsset(cena.path, copia))
        { EditorUtility.DisplayDialog("Scooby 44", "Nao foi possivel criar backup. Nenhuma alteracao feita.", "OK"); return false; }
        Debug.Log("[Scooby 44] Backup: " + copia);
        return true;
    }

    private void Instalar()
    {
        if (!ReferenciasValidas() || EditorApplication.isPlaying) return;
        if (!EditorUtility.DisplayDialog("Scooby 44", "Instalar mascara de recorte SOMENTE em " +
            cameraOlhos.name + "?\nWASD, camera, materiais do projeto e cenario nao serao modificados.",
            "INSTALAR", "CANCELAR")) return;
        if (!Backup()) return;
        Scooby44OcultacaoInterna c = cameraOlhos.GetComponent<Scooby44OcultacaoInterna>();
        bool novo = c == null;
        if (novo) c = Undo.AddComponent<Scooby44OcultacaoInterna>(cameraOlhos.gameObject);
        Undo.RecordObject(c, "Configurar recorte da camera do Scooby");
        c.scoobyRaiz = scooby;
        c.scoobyVisual = visual;
        c.deslocamentoCentro = deslocamento;
        c.meiaExtensao = metade;
        c.raioProximoDaLente = raio;
        c.preservarMalhasDistantes = preservarDetalhesSeparados;
        c.usarCoresDosVertices = usarCorVertices;
        c.enabled = true;

        if (desativarControladores43 && novo)
        {
            var scripts = new List<MonoBehaviour>();
            var estados = new List<bool>();
            foreach (MonoBehaviour mb in scooby.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (mb == null || mb.GetType().Name != "ScoobyCamera43PrimeiraPessoa") continue;
                scripts.Add(mb);
                estados.Add(mb.enabled);
                Undo.RecordObject(mb, "Desativar sobreposicao da camera 43");
                mb.enabled = false;
                EditorUtility.SetDirty(mb);
            }
            c.scripts43 = scripts.ToArray();
            c.estados43 = estados.ToArray();
        }
        EditorUtility.SetDirty(c);
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        Selection.activeObject = cameraOlhos.gameObject;
        EditorUtility.DisplayDialog("Scooby 44", "Instalado. Entre no Play Mode. " +
            "A geometria sera recortada perto da lente, sem mexer nos controles ou posicao. " +
            "Ajuste o cubo turquesa se necessario.", "OK");
    }

    private void Atualizar()
    {
        if (!ReferenciasValidas() || EditorApplication.isPlaying) return;
        Scooby44OcultacaoInterna c = cameraOlhos.GetComponent<Scooby44OcultacaoInterna>();
        if (c == null)
        { EditorUtility.DisplayDialog("Scooby 44", "Instale primeiro a etapa 44.", "OK"); return; }
        Undo.RecordObject(c, "Atualizar limites da mascara 44");
        c.deslocamentoCentro = deslocamento;
        c.meiaExtensao = metade;
        c.raioProximoDaLente = raio;
        c.preservarMalhasDistantes = preservarDetalhesSeparados;
        c.usarCoresDosVertices = usarCorVertices;
        EditorUtility.SetDirty(c);
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
    }

    private void Desinstalar()
    {
        if (!ReferenciasValidas() || EditorApplication.isPlaying) return;
        Scooby44OcultacaoInterna c = cameraOlhos.GetComponent<Scooby44OcultacaoInterna>();
        if (c == null) return;
        if (!EditorUtility.DisplayDialog("Scooby 44", "Remover recorte 44 e restaurar estados registrados dos scripts 43?",
            "REMOVER", "CANCELAR")) return;
        if (!Backup()) return;
        if (c.scripts43 != null && c.estados43 != null)
        {
            for (int i = 0; i < c.scripts43.Length && i < c.estados43.Length; i++)
            {
                MonoBehaviour b = c.scripts43[i];
                if (b == null) continue;
                Undo.RecordObject(b, "Restaurar estado previo do controlador 43");
                b.enabled = c.estados43[i];
                EditorUtility.SetDirty(b);
            }
        }
        Undo.DestroyObjectImmediate(c);
        EditorSceneManager.MarkSceneDirty(scooby.gameObject.scene);
        EditorSceneManager.SaveScene(scooby.gameObject.scene);
        EditorUtility.DisplayDialog("Scooby 44", "Removido. Nenhum material de projeto foi substituido.", "OK");
    }
}
#endif
