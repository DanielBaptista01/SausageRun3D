#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun65;

/// <summary>
/// Etapa 65: altera a entrada ORIGINAL de G no ScoobyMordida, e nao alterna
/// ScoobyMordida.enabled a cada frame. NAO reescreve codigo desconhecido.
/// </summary>
public sealed class SR65Instalador : EditorWindow
{
    private Transform scooby;
    private Transform boca;
    private MonoBehaviour mordidaOriginal;
    private MonoScript fonte;
    private string caminhoOriginal;
    private string textoFonte;
    private Match gatilho;
    private float alcance = 0.30f;
    private float vertical = 0.23f;
    private float narizAdiante = 0.10f;
    private bool verificou;
    private string diagnostico = "Detecte o Scooby e o script original.";
    private Vector2 scroll;

    private static readonly Regex TeclaOriginal = new Regex(
        @"(?<![A-Za-z0-9_])(?:UnityEngine\s*\.\s*)?Input\s*\.\s*GetKeyDown\s*\(\s*(?:UnityEngine\s*\.\s*)?KeyCode\s*\.\s*G\s*\)|\bKeyboard\s*\.\s*current\s*\.\s*gKey\s*\.\s*wasPressedThisFrame\b",
        RegexOptions.Compiled);
    private const string Marcador = "SausageRun65.SR65AlcanceMordida.PermiteG(this)";

    [MenuItem("Sausage Run/65 - MORDIDA: alcance real do focinho (corrigir G)", false, 65)]
    public static void Abrir() { GetWindow<SR65Instalador>("Scooby 65 - Alcance G"); }
    [MenuItem("Tools/Scooby/65 - Corrigir distancia da mordida", false, 65)]
    public static void AbrirAlternativo() { Abrir(); }

    private static Transform Localizar(Scene cena, string nome)
    {
        foreach (GameObject go in cena.GetRootGameObjects())
            foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t;
        return null;
    }

    private static MonoBehaviour LocalizarComponente(Scene cena, string nome)
    {
        foreach (GameObject go in cena.GetRootGameObjects())
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                if (mb && mb.GetType().Name == nome) return mb;
        return null;
    }

    private void Detectar()
    {
        verificou = true;
        Scene cena = SceneManager.GetActiveScene();
        scooby = Localizar(cena, "Scooby");
        mordidaOriginal = LocalizarComponente(cena, "ScoobyMordida");
        Transform head = Localizar(cena, "head");
        boca = head ? head : scooby;
        if (mordidaOriginal)
        {
            if (!scooby) scooby = mordidaOriginal.transform.root;
            fonte = MonoScript.FromMonoBehaviour(mordidaOriginal);
            caminhoOriginal = fonte ? AssetDatabase.GetAssetPath(fonte) : null;
        }
        else { fonte = null; caminhoOriginal = null; }
        DiagnosticarFonte();
    }

    private void DiagnosticarFonte()
    {
        gatilho = null;
        textoFonte = null;
        if (mordidaOriginal)
        {
            fonte = MonoScript.FromMonoBehaviour(mordidaOriginal);
            caminhoOriginal = fonte ? AssetDatabase.GetAssetPath(fonte) : null;
        }
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().path);
        sb.AppendLine("Scooby: " + (scooby ? scooby.name : "NAO ENCONTRADO"));
        sb.AppendLine("ScoobyMordida: " + (mordidaOriginal ? "OK" : "NAO ENCONTRADO"));
        sb.AppendLine("Referencia do focinho (ajustavel): " + (boca ? boca.name : "NAO ENCONTRADA"));
        sb.AppendLine("Codigo-fonte original: " + (string.IsNullOrEmpty(caminhoOriginal) ? "NAO DISPONIVEL" : caminhoOriginal));
        if (string.IsNullOrEmpty(caminhoOriginal) || !File.Exists(caminhoOriginal))
        {
            sb.AppendLine("BLOQUEADO: nao encontrei ScoobyMordida.cs em Assets; nao vou simular reparo de G.");
            diagnostico = sb.ToString(); return;
        }
        textoFonte = File.ReadAllText(caminhoOriginal, Encoding.UTF8);
        if (textoFonte.Contains(Marcador))
        {
            sb.AppendLine("O codigo original JA CONTEM a verificacao 65 (idempotente).");
            diagnostico = sb.ToString(); return;
        }
        MatchCollection entradas = TeclaOriginal.Matches(textoFonte);
        sb.AppendLine("Leituras reconhecidas da tecla G: " + entradas.Count);
        if (entradas.Count != 1)
            sb.AppendLine("BLOQUEADO: a estrutura de entrada G e diferente/ambigua. Envie ScoobyMordida.cs para adaptacao direta.");
        else
        {
            gatilho = entradas[0];
            int inicioLinha = textoFonte.LastIndexOf('\n', Math.Max(0, gatilho.Index - 1)) + 1;
            string prefixo = textoFonte.Substring(inicioLinha, gatilho.Index - inicioLinha).TrimStart();
            if (prefixo.StartsWith("//", StringComparison.Ordinal) || prefixo.StartsWith("*", StringComparison.Ordinal))
            {
                sb.AppendLine("BLOQUEADO: a ocorrencia de G esta num comentario, nao numa condicao de jogo.");
                gatilho = null; diagnostico = sb.ToString(); return;
            }
            sb.AppendLine("Trecho original encontrado: " + gatilho.Value);
            sb.AppendLine("O filtro sera adicionado ao MESMO local, sem remover o controlador original.");
            sb.AppendLine("Observe: so e seguro se esta leitura for o inicio da mordida; confirme no arquivo.");
        }
        diagnostico = sb.ToString();
    }

    private bool PodeAplicar()
    {
        return !EditorApplication.isPlaying && !EditorApplication.isCompiling &&
               verificou && scooby && boca && mordidaOriginal && fonte &&
               !string.IsNullOrEmpty(caminhoOriginal) && File.Exists(caminhoOriginal) &&
               textoFonte != null && (gatilho != null || textoFonte.Contains(Marcador));
    }

    private void OnGUI()
    {
        GUILayout.Label("ETAPA 65 | G SOMENTE PERTO DO FOCINHO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Corrige o ponto de leitura de G do ScoobyMordida ORIGINAL, sem desligar o controlador " +
            "e sem criar outro sistema de arrasto. Exige superficie mordivel proxima ao focinho, " +
            "altura plausivel, direcao frontal e linha sem parede. Se nao reconhecer a entrada G, nao aplica.",
            MessageType.Info);
        if (GUILayout.Button("1. DETECTAR SCOOBY, MORDEDOR E CODIGO ORIGINAL", GUILayout.Height(34))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
        EditorGUILayout.ObjectField("ScoobyMordida ORIGINAL", mordidaOriginal, typeof(MonoBehaviour), true);
        boca = (Transform)EditorGUILayout.ObjectField("Focinho / head", boca, typeof(Transform), true);
        alcance = EditorGUILayout.Slider("Distancia max. focinho/superficie", alcance, .16f, .50f);
        vertical = EditorGUILayout.Slider("Diferenca vertical max.", vertical, .12f, .38f);
        narizAdiante = EditorGUILayout.Slider("Avanco da referencia da boca", narizAdiante, 0f, .22f);
        EditorGUILayout.HelpBox("Inicial: alcance 0,30 unidade Unity, altura 0,23. O ponto deve ser calibrado no Scene View " +
            "para corresponder ao focinho do Scooby. Objetos sem collider mordivel nao serao liberados.", MessageType.None);
        if (GUILayout.Button("2. REVERIFICAR CODIGO-FONTE (SEM ALTERAR)", GUILayout.Height(27))) DiagnosticarFonte();
        using (new EditorGUI.DisabledScope(!PodeAplicar()))
            if (GUILayout.Button("3. BACKUP + CORRIGIR SCRIPT ORIGINAL E ALCANCE", GUILayout.Height(42))) Aplicar();
        if (GUILayout.Button("COPIAR DIAGNOSTICO")) EditorGUIUtility.systemCopyBuffer = diagnostico;
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.SelectableLabel(diagnostico, EditorStyles.textArea, GUILayout.MinHeight(160));
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        if (!PodeAplicar()) return;
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("65", "Salve a cena primeiro.", "OK"); return;
        }
        // Se houve edicao desde a pre-visualizacao, evita aplicar em arquivo diferente.
        string conteudoAtual = File.ReadAllText(caminhoOriginal, Encoding.UTF8);
        if (conteudoAtual != textoFonte)
        {
            EditorUtility.DisplayDialog("65", "ScoobyMordida.cs mudou desde o diagnostico. Detecte novamente.", "OK");
            DiagnosticarFonte(); return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("ETAPA 65", "Criar BACKUP da cena e do codigo ScoobyMordida.cs? " +
            "Em seguida, adicionar um filtro de proximidade diretamente na leitura de G?\n" +
            "Nao modifica WASD, baus, camera ou fisica.", "FAZER BACKUP E APLICAR", "Cancelar")) return;
        const string pasta = "Assets/SausageRun65/Backups";
        Directory.CreateDirectory(pasta);
        string copiaCena = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
            Path.GetFileNameWithoutExtension(cena.path) + "_antes65.unity");
        string copiaCodigo = AssetDatabase.GenerateUniqueAssetPath(pasta + "/ScoobyMordida_antes65.cs.txt");
        if (!AssetDatabase.CopyAsset(cena.path, copiaCena))
        {
            EditorUtility.DisplayDialog("65", "Falha no backup da cena. Nada alterado.", "OK"); return;
        }
        File.WriteAllText(copiaCodigo, conteudoAtual, new UTF8Encoding(false));
        AssetDatabase.ImportAsset(copiaCodigo);
        try
        {
            SR65AlcanceMordida f = scooby.GetComponent<SR65AlcanceMordida>();
            if (!f) f = Undo.AddComponent<SR65AlcanceMordida>(scooby.gameObject);
            Undo.RecordObject(f, "65: alcance da mordida");
            f.controladorOriginal = mordidaOriginal;
            f.raizScooby = scooby;
            f.referenciaBoca = boca;
            f.alcance = alcance;
            f.diferencaVerticalMaxima = vertical;
            f.deslocamentoFrontalBoca = narizAdiante;
            f.exigirLinhaLivre = true;
            f.enabled = true;
            EditorUtility.SetDirty(f);
            // Serializados da mecânica ORIGINAL: o mesmo limite precisa afetar o aviso da UI.
            int camposAjustados = 0;
            foreach (GameObject raiz in cena.GetRootGameObjects())
                foreach (MonoBehaviour mb in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if (!mb) continue;
                    string tipo = mb.GetType().Name;
                    if (tipo != "ScoobyMordida" && tipo != "ObjetoMordivel") continue;
                    SerializedObject so = new SerializedObject(mb);
                    foreach (string nome in new[] { "alcanceMordida", "distanciaMordida", "raioMordida", "alcanceInteracao", "distanciaInteracao" })
                    {
                        SerializedProperty p = so.FindProperty(nome);
                        if (p != null && p.propertyType == SerializedPropertyType.Float)
                        {
                            p.floatValue = Mathf.Min(Mathf.Max(.05f, p.floatValue), alcance);
                            camposAjustados++;
                        }
                    }
                    so.ApplyModifiedProperties();
                }
            // Nao deixar filtros antigos alternarem enabled da mecânica original a cada frame.
            foreach (MonoBehaviour mb in scooby.GetComponents<MonoBehaviour>())
            {
                if (!mb) continue;
                string n = mb.GetType().Name;
                if (n == "SR58MordidaCurta" || n == "SR57LimitadorMordida")
                {
                    Undo.RecordObject(mb, "65: evitar conflito de filtro anterior");
                    mb.enabled = false;
                }
            }
            EditorSceneManager.MarkSceneDirty(cena);
            if (!EditorSceneManager.SaveScene(cena)) throw new IOException("Falha ao salvar a cena");
            if (!conteudoAtual.Contains(Marcador))
            {
                if (gatilho == null) throw new InvalidOperationException("Leitura G nao detectada");
                string originalG = gatilho.Value;
                string troca = "(" + originalG + " && " + Marcador + ")";
                string novo = conteudoAtual.Substring(0, gatilho.Index) + troca +
                              conteudoAtual.Substring(gatilho.Index + gatilho.Length);
                File.WriteAllText(caminhoOriginal, novo, new UTF8Encoding(false));
            }
            Debug.Log("[SR65] Filtro de G no script original aplicado; alcance " + alcance.ToString("F2") +
                      "; campos serializados ajustados " + camposAjustados + ". Backup de cena: " + copiaCena +
                      " | backup do codigo: " + copiaCodigo + ". Verifique Console apos recompilacao.");
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("65 - Instalado para teste", "Arquivo ORIGINAL ScoobyMordida.cs filtrado e " +
                camposAjustados + " campos de alcance ajustados.\n" +
                "Teste G longe, perto, por cima, atras de parede e durante arrasto. " +
                "Se a UI ainda oferecer G longe, e preciso editar tambem a condicao do aviso original.\n" +
                "Backups: " + pasta, "OK");
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            // Restaurar o codigo C# em caso de falha antes da compilacao.
            File.WriteAllText(caminhoOriginal, conteudoAtual, new UTF8Encoding(false));
            AssetDatabase.Refresh();
            EditorUtility.DisplayDialog("65 - ERRO", "A alteracao nao foi concluida. Use backups da pasta " + pasta +
                ". Detalhes: " + ex.Message, "OK");
        }
    }
}
#endif
