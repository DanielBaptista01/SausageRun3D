#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Remove SOMENTE o que o instalador da Etapa 40 mudou no Scooby.
/// Usa a copia da cena criada pelo proprio instalador da Etapa 40,
/// restaurando materiais, cameras e valores dos scripts sem voltar a fase inteira.
/// Nao usa referencia estatica a ScoobyCabecaLivre40, podendo remover seu script.
/// </summary>
public sealed class SausageRun40R_ReverterEtapa40 : EditorWindow
{
    private const string PastaBackup40 = "Assets/_SausageRun3D/Backups/Etapa40";
    private const float SensibilidadePadrao = 0.12f;
    private const float RecuoPadrao40 = 0.18f;
    private const float ReducaoAltura40 = 0.015f;

    private SceneAsset backupSelecionado;
    private bool arquivarScripts40 = true;
    private bool permitirReversaoSemBackup = false;
    private float recuoSemBackup = RecuoPadrao40;
    private float alturaSemBackup = ReducaoAltura40;
    private Vector2 scroll;
    private string resultado = "";

    [MenuItem("Sausage Run/40R - REMOVER Etapa 40 e restaurar WASD", false, 401)]
    [MenuItem("Tools/Sausage Run/40R - Reverter camera da Etapa 40", false, 401)]
    private static void Abrir()
    {
        GetWindow<SausageRun40R_ReverterEtapa40>(false, "Reverter Etapa 40", true).Show();
    }

    private void OnEnable()
    {
        if (backupSelecionado == null)
            backupSelecionado = LocalizarBackupMaisAntigo();
    }

    private static SceneAsset LocalizarBackupMaisAntigo()
    {
        string cena = SceneManager.GetActiveScene().path;
        string nome = Path.GetFileNameWithoutExtension(cena);
        if (string.IsNullOrEmpty(nome) || !Directory.Exists(PastaBackup40))
            return null;

        string[] arquivos = Directory.GetFiles(PastaBackup40, nome + "_*.unity", SearchOption.TopDirectoryOnly);
        Array.Sort(arquivos, StringComparer.Ordinal);
        foreach (string caminho in arquivos)
        {
            string assetPath = caminho.Replace('\\', '/');
            SceneAsset asset = AssetDatabase.LoadAssetAtPath<SceneAsset>(assetPath);
            if (asset != null) return asset;
        }
        return null;
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("CORRECAO 40R  |  VOLTAR AO SCOOBY ANTERIOR", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A Etapa 40 zerou 'sensibilidadeMouse', instalou ScoobyCabecaLivre40 e " +
            "substituiu materiais do Scooby. Esta ferramenta reverte essas alteracoes. " +
            "A sala, a IA, a mordida, o agachamento e a escalada NAO sao modificados.", MessageType.Info);
        EditorGUILayout.Space(8);

        Scene atual = SceneManager.GetActiveScene();
        Transform scooby = EncontrarScooby(atual);
        EditorGUILayout.LabelField("Cena atual", string.IsNullOrEmpty(atual.path) ? "(nao salva)" : atual.path);
        EditorGUILayout.LabelField("Scooby", scooby != null ? scooby.name : "NAO ENCONTRADO");
        EditorGUILayout.Space(8);

        EditorGUILayout.LabelField("BACKUP CRIADO ANTES DA ETAPA 40", EditorStyles.boldLabel);
        backupSelecionado = (SceneAsset)EditorGUILayout.ObjectField("Cena original", backupSelecionado, typeof(SceneAsset), false);
        if (GUILayout.Button("Procurar backup da Etapa 40", GUILayout.Height(25)))
            backupSelecionado = LocalizarBackupMaisAntigo();

        if (backupSelecionado != null)
        {
            string backupPath = AssetDatabase.GetAssetPath(backupSelecionado);
            EditorGUILayout.HelpBox("O backup sera lido apenas para recuperar componentes do Scooby: " + backupPath +
                "\nSua cena completa NAO sera substituida.", MessageType.Info);
        }
        else
        {
            EditorGUILayout.HelpBox(
                "O backup da Etapa 40 nao foi localizado. Sem ele, e possivel remover o controlador " +
                "defeituoso e restaurar uma sensibilidade aproximada, mas NAO os materiais originais com seguranca.",
                MessageType.Warning);
            permitirReversaoSemBackup = EditorGUILayout.ToggleLeft("Usar recuperacao parcial SEM backup (valores aproximados)", permitirReversaoSemBackup);
            if (permitirReversaoSemBackup)
            {
                recuoSemBackup = EditorGUILayout.Slider("Recuo aplicado pela Etapa 40", recuoSemBackup, 0f, 0.38f);
                alturaSemBackup = EditorGUILayout.Slider("Altura reduzida pela Etapa 40", alturaSemBackup, -0.08f, 0.08f);
                EditorGUILayout.HelpBox("Atenção: use estes valores somente se correspondem aos usados no instalador da Etapa 40.", MessageType.Warning);
            }
        }

        EditorGUILayout.Space(8);
        arquivarScripts40 = EditorGUILayout.ToggleLeft("Arquivar arquivos da Etapa 40 apos restaurar (remove seu menu)", arquivarScripts40);
        EditorGUILayout.HelpBox("Os arquivos antigos serao movidos para _Recovery_Etapa40, FORA de Assets. " +
            "Os materiais gerados por ela permanecem em Assets para nao quebrar outras referencias.", MessageType.None);
        EditorGUILayout.Space(10);

        bool pode = !EditorApplication.isPlaying && scooby != null && !string.IsNullOrEmpty(atual.path) &&
                    (backupSelecionado != null || permitirReversaoSemBackup);
        using (new EditorGUI.DisabledScope(!pode))
        {
            if (GUILayout.Button("CRIAR BACKUP E DESFAZER ETAPA 40", GUILayout.Height(42)))
                Reverter();
        }
        if (!string.IsNullOrEmpty(resultado))
            EditorGUILayout.HelpBox(resultado, MessageType.Info);
        if (EditorApplication.isPlaying)
            EditorGUILayout.HelpBox("Saia do Play Mode para aplicar.", MessageType.Warning);
        EditorGUILayout.EndScrollView();
    }

    private void Reverter()
    {
        Scene atual = SceneManager.GetActiveScene();
        Transform atualScooby = EncontrarScooby(atual);
        if (EditorApplication.isPlaying || atualScooby == null || string.IsNullOrEmpty(atual.path)) return;

        string pathBackupOriginal = backupSelecionado != null ? AssetDatabase.GetAssetPath(backupSelecionado) : "";
        if (!string.IsNullOrEmpty(pathBackupOriginal) && pathBackupOriginal == atual.path)
        {
            EditorUtility.DisplayDialog("Etapa 40R", "Selecione uma CENA DE BACKUP, nao a cena atual.", "OK");
            return;
        }
        if (!EditorUtility.DisplayDialog("Reverter Etapa 40", "Criar copia de seguranca e desfazer as mudancas da Etapa 40 SOMENTE no Scooby?", "SIM, REVERTER", "CANCELAR"))
            return;

        try
        {
            EditorSceneManager.SaveScene(atual);
            string raizProjeto = Directory.GetParent(Application.dataPath).FullName;
            string pastaRecuperacao = Path.Combine(raizProjeto, "_Recovery_Etapa40");
            Directory.CreateDirectory(pastaRecuperacao);
            string carimbo = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string copiaAntes = Path.Combine(pastaRecuperacao,
                Path.GetFileNameWithoutExtension(atual.path) + "_ANTES_REVERTER_" + carimbo + ".unity");
            File.Copy(Path.Combine(raizProjeto, atual.path), copiaAntes, true);

            int cameras = 0, materiais = 0, olhos = 0, controladores = 0, removidos = 0;
            Scene cenaBackup = new Scene();
            bool abriuBackup = false;
            try
            {
                if (!string.IsNullOrEmpty(pathBackupOriginal))
                {
                    cenaBackup = EditorSceneManager.OpenScene(pathBackupOriginal, OpenSceneMode.Additive);
                    abriuBackup = cenaBackup.IsValid() && cenaBackup.isLoaded;
                    if (!abriuBackup) throw new InvalidOperationException("Nao foi possivel abrir a copia original da Etapa 40.");

                    Transform scoobyOriginal = EncontrarScooby(cenaBackup);
                    if (scoobyOriginal == null)
                        throw new InvalidOperationException("O backup nao contem o objeto 'Scooby'. Nenhuma alteracao foi aplicada.");

                    RestaurarDoBackup(atualScooby, scoobyOriginal,
                        ref cameras, ref materiais, ref olhos, ref controladores);
                }
                else
                {
                    RestaurarSemBackup(atualScooby, recuoSemBackup, alturaSemBackup,
                        ref cameras, ref olhos, ref controladores);
                }
                removidos = RemoverControladores40(atualScooby);
            }
            finally
            {
                if (abriuBackup) EditorSceneManager.CloseScene(cenaBackup, true);
                SceneManager.SetActiveScene(atual);
            }

            EditorSceneManager.MarkSceneDirty(atual);
            if (!EditorSceneManager.SaveScene(atual))
                throw new IOException("A Unity nao conseguiu salvar a cena alterada.");

            if (arquivarScripts40)
            {
                // Faz a movimentacao APOS fechar a janela de reversao, sem remover
                // o tipo MonoBehaviour enquanto ainda esta sendo destruido da cena.
                EditorApplication.delayCall += () => ArquivarScripts40(pastaRecuperacao, carimbo);
            }

            resultado = "Reversao aplicada. Cameras: " + cameras +
                "; Renderers com materiais restaurados: " + materiais +
                "; EyeView restaurados: " + olhos +
                "; ScoobyController restaurados: " + controladores +
                "; componentes da Etapa 40 removidos: " + removidos +
                ".\nCopia de seguranca: " + copiaAntes;
            if (backupSelecionado == null)
                resultado += "\nSEM backup original: materiais nao foram restaurados.";
            Debug.Log("[Sausage Run 40R] " + resultado);
            EditorUtility.DisplayDialog("Etapa 40 revertida", resultado, "OK");
        }
        catch (Exception e)
        {
            Debug.LogError("[Sausage Run 40R] Erro ao reverter: " + e);
            EditorUtility.DisplayDialog("Erro na reversao", e.Message + "\n\nConfira a pasta _Recovery_Etapa40 antes de repetir.", "OK");
        }
    }

    private static Transform EncontrarScooby(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) return null;
        foreach (GameObject raiz in cena.GetRootGameObjects())
        {
            if (raiz.name == "Scooby") return raiz.transform;
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == "Scooby") return t;
        }
        return null;
    }

    private static Dictionary<string, Transform> Mapear(Transform raiz)
    {
        var mapa = new Dictionary<string, Transform>(StringComparer.Ordinal);
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            mapa[Chave(t, raiz)] = t;
        return mapa;
    }

    private static string Chave(Transform t, Transform raiz)
    {
        if (t == raiz) return "Scooby";
        Transform pai = t.parent;
        int ordinal = 0;
        for (int i = 0; i < t.GetSiblingIndex(); i++)
            if (pai.GetChild(i).name == t.name) ordinal++;
        return Chave(pai, raiz) + "/" + t.name.Replace("/", "_slash_") + "[" + ordinal + "]";
    }

    private static void RestaurarDoBackup(
        Transform atual, Transform original, ref int cameras, ref int materiais,
        ref int olhos, ref int controladores)
    {
        Dictionary<string, Transform> mapaOriginal = Mapear(original);
        Dictionary<string, Transform> mapaAtual = Mapear(atual);
        foreach (KeyValuePair<string, Transform> par in mapaAtual)
        {
            Transform antigo;
            if (!mapaOriginal.TryGetValue(par.Key, out antigo)) continue;
            Transform agora = par.Value;

            Camera cameraNova = agora.GetComponent<Camera>();
            Camera cameraOriginal = antigo.GetComponent<Camera>();
            if (cameraNova != null && cameraOriginal != null)
            {
                Undo.RecordObject(agora, "Etapa 40R - camera original");
                agora.localPosition = antigo.localPosition;
                agora.localRotation = antigo.localRotation;
                agora.localScale = antigo.localScale;

                Undo.RecordObject(cameraNova, "Etapa 40R - propriedades camera");
                cameraNova.enabled = cameraOriginal.enabled;
                cameraNova.nearClipPlane = cameraOriginal.nearClipPlane;
                cameraNova.farClipPlane = cameraOriginal.farClipPlane;
                cameraNova.fieldOfView = cameraOriginal.fieldOfView;

                Undo.RecordObject(agora.gameObject, "Etapa 40R - tag camera");
                agora.gameObject.tag = antigo.gameObject.tag;

                AudioListener novaEscuta = agora.GetComponent<AudioListener>();
                AudioListener escutaOriginal = antigo.GetComponent<AudioListener>();
                if (novaEscuta != null && escutaOriginal != null)
                {
                    Undo.RecordObject(novaEscuta, "Etapa 40R - audio camera");
                    novaEscuta.enabled = escutaOriginal.enabled;
                }
                cameras++;
            }

            Renderer[] rendersAgora = agora.GetComponents<Renderer>();
            Renderer[] rendersOriginais = antigo.GetComponents<Renderer>();
            for (int i = 0; i < Mathf.Min(rendersAgora.Length, rendersOriginais.Length); i++)
            {
                Renderer a = rendersAgora[i], o = rendersOriginais[i];
                if (a == null || o == null || MateriaisIguais(a.sharedMaterials, o.sharedMaterials)) continue;
                Undo.RecordObject(a, "Etapa 40R - materiais Blender originais");
                a.sharedMaterials = o.sharedMaterials;
                materiais++;
            }

            MonoBehaviour[] compsAgora = agora.GetComponents<MonoBehaviour>();
            MonoBehaviour[] compsOriginais = antigo.GetComponents<MonoBehaviour>();
            foreach (MonoBehaviour b in compsAgora)
            {
                if (b == null) continue;
                string nome = b.GetType().Name;
                if (nome != "ScoobyEyeViewSettings" && nome != "ScoobyController") continue;
                MonoBehaviour orig = null;
                foreach (MonoBehaviour candidato in compsOriginais)
                    if (candidato != null && candidato.GetType() == b.GetType()) { orig = candidato; break; }
                if (orig == null) continue;
                if (nome == "ScoobyEyeViewSettings")
                {
                    Undo.RecordObject(b, "Etapa 40R - restaurar EyeView");
                    b.enabled = orig.enabled;
                    olhos++;
                }
                else if (RestaurarSensibilidade(b, orig))
                    controladores++;
            }
        }
    }

    private static bool MateriaisIguais(Material[] a, Material[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    private static bool RestaurarSensibilidade(MonoBehaviour atual, MonoBehaviour original)
    {
        SerializedObject de = new SerializedObject(original);
        SerializedProperty origem = de.FindProperty("sensibilidadeMouse");
        SerializedObject para = new SerializedObject(atual);
        SerializedProperty destino = para.FindProperty("sensibilidadeMouse");
        if (origem == null || destino == null || origem.propertyType != SerializedPropertyType.Float ||
            destino.propertyType != SerializedPropertyType.Float) return false;
        Undo.RecordObject(atual, "Etapa 40R - restaurar controle do mouse WASD");
        destino.floatValue = origem.floatValue;
        para.ApplyModifiedProperties();
        return true;
    }

    private static void RestaurarSemBackup(
        Transform scooby, float recuo, float altura,
        ref int cameras, ref int olhos, ref int controladores)
    {
        Transform t = Buscar(scooby, "Scooby_Visao_Olhos");
        if (t == null) t = Buscar(scooby, "CameraScooby");
        if (t != null)
        {
            Camera c = t.GetComponent<Camera>();
            if (c != null)
            {
                Undo.RecordObject(t, "Etapa 40R - corrigir deslocamento da camera");
                t.localPosition += new Vector3(0f, altura, recuo);
                Undo.RecordObject(c, "Etapa 40R - restaurar clipping");
                c.nearClipPlane = 0.03f;
                c.enabled = true;
                cameras++;
            }
        }
        foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (b == null) continue;
            string nome = b.GetType().Name;
            if (nome == "ScoobyEyeViewSettings")
            {
                Undo.RecordObject(b, "Etapa 40R - reativar EyeView");
                b.enabled = true;
                olhos++;
            }
            else if (nome == "ScoobyController")
            {
                SerializedObject so = new SerializedObject(b);
                SerializedProperty p = so.FindProperty("sensibilidadeMouse");
                if (p != null && p.propertyType == SerializedPropertyType.Float)
                {
                    Undo.RecordObject(b, "Etapa 40R - reativar giro do corpo");
                    p.floatValue = SensibilidadePadrao;
                    so.ApplyModifiedProperties();
                    controladores++;
                }
            }
        }
    }

    private static Transform Buscar(Transform raiz, string nome)
    {
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (t.name == nome) return t;
        return null;
    }

    private static int RemoverControladores40(Transform scooby)
    {
        int n = 0;
        foreach (MonoBehaviour b in scooby.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (b == null || b.GetType().Name != "ScoobyCabecaLivre40") continue;
            Undo.DestroyObjectImmediate(b);
            n++;
        }
        return n;
    }

    private static void ArquivarScripts40(string pastaRecuperacao, string carimbo)
    {
        string projeto = Directory.GetParent(Application.dataPath).FullName;
        string destino = Path.Combine(pastaRecuperacao, "ScriptsEtapa40_" + carimbo);
        Directory.CreateDirectory(destino);
        string[] caminhos =
        {
            "Assets/Editor/SausageRun40_CameraCoresScooby.cs",
            "Assets/_SausageRun3D/Scripts/Player/ScoobyCabecaLivre40.cs"
        };
        int movidos = 0;
        foreach (string assetPath in caminhos)
        {
            string origem = Path.Combine(projeto, assetPath);
            if (!File.Exists(origem)) continue;
            try
            {
                string raizLocal = Path.GetFileName(origem);
                string onde = Path.Combine(destino, raizLocal);
                if (File.Exists(onde)) onde = Path.Combine(destino, carimbo + "_" + raizLocal);
                File.Move(origem, onde);
                if (File.Exists(origem + ".meta")) File.Move(origem + ".meta", onde + ".meta");
                movidos++;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[Etapa 40R] Nao foi possivel arquivar " + assetPath + ": " + ex.Message);
            }
        }
        Debug.Log("[Etapa 40R] Scripts antigos arquivados fora de Assets: " + movidos +
            " em " + destino + ". Nenhum outro script foi movido.");
        AssetDatabase.Refresh();
    }
}
#endif
