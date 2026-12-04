#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 60: retorna a CAMERA e a mecânica dos BAUS aos seus scripts ORIGINAIS.
/// Não executa mouse-look paralelo, não redefine rotação/posição do Scooby ou da câmera.
/// 
/// A Etapa 58 adicionou um controlador (SR58OlharBau) que sobrescrevia a rotação
/// em LateUpdate; restauramos a responsabilidade exclusiva de BauTesouroEsconderijo.
/// Os dois parâmetros modificados pelo instalador 58 podem ser copiados do backup
/// da cena criado antes da aplicação dessa etapa, sem afetar o restante do jogo.
/// </summary>
public sealed class SR60RestaurarBausOriginais : EditorWindow
{
    private const string Menu1 = "Sausage Run/60 - BAUS: restaurar controle ORIGINAL";
    private const string Menu2 = "Tools/Scooby/60 - Restaurar camera dos baus";
    private const string BackupDir = "Assets/SausageRun60/Backups";

    private Camera olhos;
    private Transform scooby;
    private SceneAsset cenaAntes58;
    private readonly List<MonoBehaviour> baus = new List<MonoBehaviour>();
    private readonly List<MonoBehaviour> auxiliares = new List<MonoBehaviour>();
    private readonly List<MonoBehaviour> guardas58 = new List<MonoBehaviour>();
    private readonly List<MonoBehaviour> guardas59 = new List<MonoBehaviour>();
    private readonly Dictionary<string, ValoresOriginais> valoresBackup = new Dictionary<string, ValoresOriginais>();
    private bool restaurarParametros58 = true;
    private bool sincronizarExcecao59 = true;
    private bool desligarRecuo58Duplicado = true;
    private bool reabilitarScriptsDeBauDesativados;
    private bool backupCarregado;
    private string relatorio = "Clique DETECTAR para analisar a cena. Nenhuma alteração é feita sem confirmação.";

    private struct ValoresOriginais
    {
        public string nome;
        public float sensibilidade;
        public float angulo;
    }

    [MenuItem(Menu1, false, 60)]
    private static void AbrirPeloMenu() { GetWindow<SR60RestaurarBausOriginais>("Scooby 60 - Baus originais"); }

    [MenuItem(Menu2, false, 60)]
    private static void AbrirPeloTools() { AbrirPeloMenu(); }

    private void OnEnable() { Detectar(); }

    private static IEnumerable<MonoBehaviour> TodosScripts(Scene s)
    {
        if (!s.IsValid() || !s.isLoaded) yield break;
        foreach (GameObject raiz in s.GetRootGameObjects())
            foreach (MonoBehaviour m in raiz.GetComponentsInChildren<MonoBehaviour>(true))
                if (m != null) yield return m;
    }

    private static Transform EncontrarTransform(Scene s, string nome)
    {
        if (!s.IsValid() || !s.isLoaded) return null;
        foreach (GameObject raiz in s.GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                if (t.name == nome) return t;
        return null;
    }

    private static string Caminho(Transform t)
    {
        if (!t) return "";
        var partes = new List<string>();
        while (t)
        {
            partes.Add(t.name + "#" + t.GetSiblingIndex());
            t = t.parent;
        }
        partes.Reverse();
        return string.Join("/", partes.ToArray());
    }

    private static SerializedProperty Campo(MonoBehaviour m, string nome)
    {
        if (!m) return null;
        return new SerializedObject(m).FindProperty(nome);
    }

    private static Transform Referencia(MonoBehaviour m, string nome)
    {
        if (!m) return null;
        SerializedObject so = new SerializedObject(m);
        SerializedProperty p = so.FindProperty(nome);
        return p != null && p.propertyType == SerializedPropertyType.ObjectReference
            ? p.objectReferenceValue as Transform : null;
    }

    private void Detectar()
    {
        baus.Clear(); auxiliares.Clear(); guardas58.Clear(); guardas59.Clear();
        Scene cena = SceneManager.GetActiveScene();
        scooby = EncontrarTransform(cena, "Scooby");
        Transform cameraTransform = EncontrarTransform(cena, "Scooby_Visao_Olhos");
        olhos = cameraTransform ? cameraTransform.GetComponent<Camera>() : null;
        foreach (MonoBehaviour m in TodosScripts(cena))
        {
            string n = m.GetType().Name;
            if (n == "BauTesouroEsconderijo") baus.Add(m);
            else if (n == "SR58OlharBau") auxiliares.Add(m);
            else if (n == "SR58CameraContatoSeguro") guardas58.Add(m);
            else if (n == "SR59BarreiraVisaoExterna") guardas59.Add(m);
        }
        if (cenaAntes58 == null)
        {
            string[] ids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/SausageRun58/Backups" });
            foreach (string id in ids)
            {
                string path = AssetDatabase.GUIDToAssetPath(id);
                if (path.IndexOf("_antes58", StringComparison.OrdinalIgnoreCase) < 0 ||
                    !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(cena.path) &&
                    Path.GetFileName(path).IndexOf(Path.GetFileNameWithoutExtension(cena.path), StringComparison.OrdinalIgnoreCase) < 0)
                    continue;
                cenaAntes58 = AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
                if (cenaAntes58 != null) break;
            }
        }
        backupCarregado = false;
        valoresBackup.Clear();
        MontarRelatorio();
    }

    private void MontarRelatorio()
    {
        var s = new StringBuilder();
        s.AppendLine("ETAPA 60 - DIAGNOSTICO NA CENA ATUAL");
        s.AppendLine("Cena: " + SceneManager.GetActiveScene().path);
        s.AppendLine("Scooby: " + (scooby ? "OK" : "NAO ENCONTRADO") +
                     " | Scooby_Visao_Olhos: " + (olhos ? "OK" : "NAO ENCONTRADA"));
        s.AppendLine("BauTesouroEsconderijo: " + baus.Count +
                     " | SR58OlharBau: " + auxiliares.Count +
                     " | camera guard 58: " + guardas58.Count +
                     " | camera guard 59: " + guardas59.Count);
        s.AppendLine("Backup pre-58: " + (cenaAntes58 ? AssetDatabase.GetAssetPath(cenaAntes58) : "nao encontrado"));
        foreach (MonoBehaviour b in baus)
        {
            Transform dentro = Referencia(b, "pontoInterior");
            Transform saida = Referencia(b, "pontoSaida");
            Transform tampa = Referencia(b, "tampaPivo");
            s.AppendLine("- BAU " + Caminho(b.transform) +
                         " | original ativo=" + b.enabled +
                         " | pontoInterior=" + (dentro ? "OK" : "AUSENTE") +
                         " | pontoSaida=" + (saida ? "OK" : "AUSENTE") +
                         " | tampaPivo=" + (tampa ? "OK" : "AUSENTE"));
        }
        foreach (MonoBehaviour a in auxiliares)
            s.AppendLine("- CONFLITO " + Caminho(a.transform) + " | SR58OlharBau habilitado=" + a.enabled);
        foreach (MonoBehaviour a in guardas58)
            s.AppendLine("- PROTECAO 58 " + Caminho(a.transform) + " | habilitada=" + a.enabled);
        foreach (MonoBehaviour a in guardas59)
            s.AppendLine("- PROTECAO 59 " + Caminho(a.transform) + " | habilitada=" + a.enabled);
        if (backupCarregado)
            s.AppendLine("Dados anteriores a 58 carregados: " + valoresBackup.Count + " baus correspondentes.");
        s.AppendLine("A Etapa 60 NAO cria um controlador de camera. A logica fica no BauTesouroEsconderijo ORIGINAL.");
        relatorio = s.ToString();
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("ETAPA 60 | RESTAURAR CAMERA E CONTROLE ORIGINAIS DOS BAUS", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("A Etapa 58 adicionou SR58OlharBau, que altera a rotacao da camera no LateUpdate. " +
            "A 60 DESATIVA essa interferencia e devolve controle ao BauTesouroEsconderijo original. " +
            "Nao modifica posicao/rotacao dos baus, pontos de entrada, tampa ou animações.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR BAUS E CONTROLADORES", GUILayout.Height(34))) Detectar();
        EditorGUILayout.ObjectField("Camera Scooby_Visao_Olhos", olhos, typeof(Camera), true);
        EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
        SceneAsset novo = (SceneAsset)EditorGUILayout.ObjectField("Cena backup ANTES da 58", cenaAntes58, typeof(SceneAsset), false);
        if (novo != cenaAntes58) { cenaAntes58 = novo; backupCarregado = false; valoresBackup.Clear(); }
        restaurarParametros58 = EditorGUILayout.ToggleLeft("Restaurar sensibilidade/limite de olhar do backup anterior a 58 (se disponivel)", restaurarParametros58);
        sincronizarExcecao59 = EditorGUILayout.ToggleLeft("Manter barreira 59 fora da camera quando o Scooby estiver no interior do bau", sincronizarExcecao59);
        desligarRecuo58Duplicado = EditorGUILayout.ToggleLeft("Desativar recuo de camera duplicado da Etapa 58 quando houver a barreira 59", desligarRecuo58Duplicado);
        reabilitarScriptsDeBauDesativados = EditorGUILayout.ToggleLeft("Reabilitar BauTesouroEsconderijo desativados (somente se devem funcionar)", reabilitarScriptsDeBauDesativados);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || !cenaAntes58))
        {
            if (GUILayout.Button("2. LER PARAMETROS DOS BAUS DO BACKUP (SOMENTE LEITURA)", GUILayout.Height(37))) LerBackup58();
        }
        if (!backupCarregado && restaurarParametros58)
            EditorGUILayout.HelpBox("Sem leitura valida do backup, os parametros originais NAO serao adivinhados nem alterados.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || !olhos || baus.Count == 0))
        {
            if (GUILayout.Button("3. FAZER BACKUP E REMOVER INTERFERENCIAS DOS BAUS", GUILayout.Height(44))) Aplicar();
        }
        if (GUILayout.Button("COPIAR DIAGNOSTICO")) GUIUtility.systemCopyBuffer = relatorio;
        EditorGUILayout.SelectableLabel(relatorio, EditorStyles.textArea, GUILayout.MinHeight(160));
        if (EditorApplication.isPlaying)
        {
            EditorGUILayout.HelpBox("Saia do Play Mode para aplicar. O teste deve incluir baus pequenos, grandes e rotacionados.", MessageType.Warning);
            MostrarDiagnosticoEmPlayMode();
        }
    }

    private void MostrarDiagnosticoEmPlayMode()
    {
        if (!olhos || baus.Count == 0) return;
        MonoBehaviour maisProximo = null;
        float menor = float.MaxValue;
        foreach (MonoBehaviour b in baus)
        {
            Transform interno = Referencia(b, "pontoInterior");
            if (!interno) continue;
            float dist = Vector3.Distance(olhos.transform.position, interno.position);
            if (dist < menor) { menor = dist; maisProximo = b; }
        }
        if (!maisProximo) return;
        Transform saida = Referencia(maisProximo, "pontoSaida");
        float angulo = -1f;
        if (saida)
        {
            Vector3 direcao = saida.position - olhos.transform.position;
            if (direcao.sqrMagnitude > .001f) angulo = Vector3.Angle(olhos.transform.forward, direcao);
        }
        EditorGUILayout.LabelField("PLAY MODE - DIAGNOSTICO SOMENTE LEITURA", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Bau proximo: " + maisProximo.name + " | olho-interior: " + menor.ToString("F2") + "m");
        EditorGUILayout.LabelField("Angulo lente -> pontoSaida: " + (angulo < 0 ? "indisponivel" : angulo.ToString("F1") + " graus"));
        if (angulo >= 0 && menor < 1f && angulo > 100f)
            EditorGUILayout.HelpBox("A camera aponta para longe do pontoSaida. Se voce NAO moveu o mouse, verifique orientacao interna do baú e o script ORIGINAL.", MessageType.Warning);
    }

    private void LerBackup58()
    {
        backupCarregado = false;
        valoresBackup.Clear();
        string path = AssetDatabase.GetAssetPath(cenaAntes58);
        Scene ativa = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(path) || path == ativa.path ||
            path.IndexOf("_antes58", StringComparison.OrdinalIgnoreCase) < 0)
        {
            EditorUtility.DisplayDialog("Etapa 60", "Selecione a CENA anterior a Etapa 58 (*_antes58.unity).", "OK");
            return;
        }
        Scene backup = default(Scene);
        try
        {
            backup = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            foreach (MonoBehaviour b in TodosScripts(backup))
            {
                if (b.GetType().Name != "BauTesouroEsconderijo") continue;
                SerializedObject so = new SerializedObject(b);
                SerializedProperty sens = so.FindProperty("sensibilidadeVisaoDentro");
                SerializedProperty angulo = so.FindProperty("anguloMaximoOlharLateral");
                if (sens == null || angulo == null || sens.propertyType != SerializedPropertyType.Float ||
                    angulo.propertyType != SerializedPropertyType.Float) continue;
                valoresBackup[Caminho(b.transform)] = new ValoresOriginais
                {
                    nome = b.name,
                    sensibilidade = sens.floatValue,
                    angulo = angulo.floatValue
                };
            }
            // Nao permitir restaurar parametros do bau ERRADO.
            int pares = 0;
            foreach (MonoBehaviour b in baus)
                if (valoresBackup.TryGetValue(Caminho(b.transform), out ValoresOriginais v) && v.nome == b.name)
                    pares++;
            if (pares != baus.Count)
                throw new InvalidOperationException("Backup difere da hierarquia atual: apenas " + pares + "/" + baus.Count +
                    " baus correspondem em nome e caminho. Nenhum parametro sera restaurado.");
            backupCarregado = true;
            MontarRelatorio();
            EditorUtility.DisplayDialog("Etapa 60", "Backup anterior a 58 verificado: " + pares + " baus correspondem. " +
                "Nenhum objeto da cena atual foi alterado.", "OK");
        }
        catch (Exception ex)
        {
            backupCarregado = false;
            valoresBackup.Clear();
            relatorio = "Falha na leitura do backup: " + ex.Message + "\n" + relatorio;
            Debug.LogWarning("[SR60] " + ex.Message);
            EditorUtility.DisplayDialog("Etapa 60 - Backup", ex.Message, "OK");
        }
        finally
        {
            if (backup.IsValid() && backup.isLoaded) EditorSceneManager.CloseScene(backup, true);
            if (ativa.IsValid() && ativa.isLoaded) SceneManager.SetActiveScene(ativa);
            Repaint();
        }
    }

    private static bool Guard59Ativo(List<MonoBehaviour> lista)
    {
        foreach (MonoBehaviour m in lista) if (m && m.enabled && m.gameObject.activeInHierarchy) return true;
        return false;
    }

    private int AssociarPontosInteriorA59()
    {
        int alterados = 0;
        var pontos = new List<Transform>();
        foreach (MonoBehaviour b in baus)
        {
            Transform t = Referencia(b, "pontoInterior");
            if (t != null && !pontos.Contains(t)) pontos.Add(t);
        }
        foreach (MonoBehaviour m in guardas59)
        {
            if (!m || !m.enabled) continue;
            SerializedObject so = new SerializedObject(m);
            SerializedProperty prop = so.FindProperty("pontosInterioresBaus");
            if (prop == null || !prop.isArray) continue;
            var antigos = new List<UnityEngine.Object>();
            for (int i = 0; i < prop.arraySize; i++)
            {
                SerializedProperty item = prop.GetArrayElementAtIndex(i);
                if (item.propertyType == SerializedPropertyType.ObjectReference && item.objectReferenceValue != null &&
                    !antigos.Contains(item.objectReferenceValue)) antigos.Add(item.objectReferenceValue);
            }
            foreach (Transform p in pontos) if (!antigos.Contains(p)) antigos.Add(p);
            if (antigos.Count == prop.arraySize) continue;
            Undo.RecordObject(m, "SR60: sincronizar excecao de baus na barreira 59");
            prop.arraySize = antigos.Count;
            for (int i = 0; i < antigos.Count; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = antigos[i];
            so.ApplyModifiedProperties();
            alterados++;
        }
        return alterados;
    }

    private void Aplicar()
    {
        if (EditorApplication.isPlaying || !olhos || baus.Count == 0) return;
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || !cena.isLoaded || string.IsNullOrEmpty(cena.path))
        {
            EditorUtility.DisplayDialog("Etapa 60", "Salve a cena antes da instalacao.", "OK");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string resumo = "Controle do baú: BauTesouroEsconderijo ORIGINAL.\n" +
                        "Desativar SR58OlharBau habilitados: " + auxiliares.Count(x => x && x.enabled) + "\n" +
                        "Backup anterior a 58: " + (restaurarParametros58 && backupCarregado ? "restaurar dois parametros" : "NAO restaurar parametros") + "\n" +
                        "Manter a Etapa 59 ativa fora dos baus; nao mover camara ou Scooby.\n\n" +
                        "Uma copia da cena atual sera salva antes da alteracao.";
        if (!EditorUtility.DisplayDialog("Sausage Run 60 - Restaurar BAUS", resumo, "FAZER BACKUP E APLICAR", "Cancelar")) return;
        try
        {
            Directory.CreateDirectory(BackupDir);
            string destino = AssetDatabase.GenerateUniqueAssetPath(BackupDir + "/" +
                Path.GetFileNameWithoutExtension(cena.path) + "_antes60.unity");
            File.Copy(cena.path, destino, false);
            AssetDatabase.ImportAsset(destino);
            Undo.IncrementCurrentGroup();
            int grupo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Etapa 60 - Restaurar BAUS originais");
            int desativados = 0, sensRestaurados = 0, guardasDesativados = 0, originaisReativados = 0;
            // Devolve o controle de camera e mouse unicamente ao script original do bau.
            foreach (MonoBehaviour m in auxiliares)
            {
                if (!m || !m.enabled) continue;
                Undo.RecordObject(m, "60: desativar SR58OlharBau que sobrescreve camera");
                m.enabled = false;
                EditorUtility.SetDirty(m);
                desativados++;
            }
            if (reabilitarScriptsDeBauDesativados)
                foreach (MonoBehaviour b in baus)
                {
                    if (!b || b.enabled) continue;
                    Undo.RecordObject(b, "60: reabilitar script original de bau");
                    b.enabled = true;
                    EditorUtility.SetDirty(b);
                    originaisReativados++;
                }
            // 58 e 59 juntos podem disputar a posicao da lente. A 59 continua protegendo o mapa.
            if (desligarRecuo58Duplicado && Guard59Ativo(guardas59))
                foreach (MonoBehaviour m in guardas58)
                {
                    if (!m || !m.enabled) continue;
                    Undo.RecordObject(m, "60: desativar recuo duplicado da camera 58");
                    m.enabled = false;
                    EditorUtility.SetDirty(m);
                    guardasDesativados++;
                }
            if (restaurarParametros58 && backupCarregado)
            {
                foreach (MonoBehaviour b in baus)
                {
                    if (!b || !valoresBackup.TryGetValue(Caminho(b.transform), out ValoresOriginais v) || v.nome != b.name) continue;
                    SerializedObject so = new SerializedObject(b);
                    SerializedProperty sens = so.FindProperty("sensibilidadeVisaoDentro");
                    SerializedProperty limite = so.FindProperty("anguloMaximoOlharLateral");
                    if (sens == null || limite == null || sens.propertyType != SerializedPropertyType.Float ||
                        limite.propertyType != SerializedPropertyType.Float) continue;
                    Undo.RecordObject(b, "60: recuperar limites originais do baú no backup 58");
                    sens.floatValue = v.sensibilidade;
                    limite.floatValue = v.angulo;
                    so.ApplyModifiedProperties();
                    sensRestaurados++;
                }
            }
            int sincronizados = sincronizarExcecao59 ? AssociarPontosInteriorA59() : 0;
            Undo.CollapseUndoOperations(grupo);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            string fim = "ETAPA 60 aplicada.\nBackup da cena: " + destino +
                "\nControladores de camera paralelos desativados: " + desativados +
                "\nRecuos duplicados desativados: " + guardasDesativados +
                "\nScripts originais reativados: " + originaisReativados +
                "\nBaús com parâmetros de olhar recuperados: " + sensRestaurados +
                "\nBarreiras 59 sincronizadas: " + sincronizados +
                "\nOs scripts ORIGINAIS dos baus permanecem sem alteracoes. Teste em Play Mode.";
            Debug.Log("[SR60] " + fim);
            EditorUtility.DisplayDialog("Sausage Run 60", fim, "OK");
            Detectar();
        }
        catch (Exception ex)
        {
            Debug.LogException(ex);
            EditorUtility.DisplayDialog("Sausage Run 60 - ERRO", ex.Message +
                "\nConsulte o Console e restaure a cena do backup se necessario.", "OK");
        }
    }
}
#endif
