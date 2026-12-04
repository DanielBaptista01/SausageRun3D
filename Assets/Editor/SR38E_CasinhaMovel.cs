#if UNITY_EDITOR
using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Etapa 38E: seleciona a casinha inteira e garante que spawn e area de vitoria
/// usem a transformacao da mesma raiz (sem reconstruir a casinha e sem mover moveis).
/// Compativel com 38D (SR38D_CasinhaObjetivo) e 38 (CasinhaScoobyObjetivo).
/// </summary>
public sealed class SR38E_CasinhaMovel : EditorWindow
{
    [MenuItem("Sausage Run/38E - Casinha movel: spawn e vitoria acompanham")]
    public static void AbrirMenu()
    {
        Abrir();
    }

    [MenuItem("Tools/Sausage Run/38E - Casinha movel")]
    public static void AbrirMenuAlternativo()
    {
        Abrir();
    }

    private static void Abrir()
    {
        SR38E_CasinhaMovel janela = GetWindow<SR38E_CasinhaMovel>("38E - Casinha movel");
        janela.minSize = new Vector2(525, 480);
        janela.Detectar();
        janela.Show();
    }

    private Transform casinha;
    private Vector3 novaPosicao;
    private float novoGiroY;
    private Vector3 novaEscala = Vector3.one;
    private Vector2 scroll;
    private bool alteracoesPreenchidas;

    private void OnEnable()
    {
        if (casinha == null) Detectar();
    }

    private static bool EhDaCena(Transform t)
    {
        return t != null && t.gameObject.scene.IsValid() && t.gameObject.scene.isLoaded;
    }

    private static MonoBehaviour ObterObjetivo(Transform raiz)
    {
        if (!EhDaCena(raiz)) return null;
        MonoBehaviour antigo = null;
        foreach (MonoBehaviour comp in raiz.GetComponents<MonoBehaviour>())
        {
            if (comp == null) continue;
            if (comp.GetType().Name == "SR38D_CasinhaObjetivo") return comp;
            if (comp.GetType().Name == "CasinhaScoobyObjetivo") antigo = comp;
        }
        return antigo;
    }

    private static Transform ProcurarPorNome(Transform raiz, string nome)
    {
        foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
            if (t != null && t.name == nome) return t;
        return null;
    }

    private static bool FilhaDe(Transform filha, Transform raiz)
    {
        return filha != null && raiz != null && filha.parent == raiz;
    }

    private static bool SpawnNoInterior(Transform ponto, Transform raiz, MonoBehaviour objetivo)
    {
        if (ponto == null || raiz == null || objetivo == null) return false;
        Vector3 centro = LerVetor(objetivo, NomeZona(objetivo, true), Vector3.zero);
        Vector3 tamanho = LerVetor(objetivo, NomeZona(objetivo, false), Vector3.one);
        Vector3 local = raiz.InverseTransformPoint(ponto.position) - centro;
        Vector3 metade = tamanho * 0.5f;
        return Mathf.Abs(local.x) <= metade.x && Mathf.Abs(local.y) <= metade.y &&
               Mathf.Abs(local.z) <= metade.z;
    }

    private void Detectar()
    {
        casinha = null;
        foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!EhDaCena(t)) continue;
            if (t.name == "38_CasinhaScooby_Corredor" && ObterObjetivo(t) != null)
            {
                casinha = t;
                break;
            }
        }

        if (casinha == null)
        {
            foreach (Transform t in UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (EhDaCena(t) && ObterObjetivo(t) != null)
                {
                    casinha = t;
                    break;
                }
            }
        }
        CopiarTransform();
        Repaint();
    }

    private void CopiarTransform()
    {
        if (casinha == null) { alteracoesPreenchidas = false; return; }
        novaPosicao = casinha.position;
        novoGiroY = casinha.eulerAngles.y;
        novaEscala = casinha.localScale;
        alteracoesPreenchidas = true;
    }

    private static FieldInfo Campo(object objeto, string nome)
    {
        return objeto == null ? null : objeto.GetType().GetField(nome,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
    }

    private static Transform ObterPontoSpawn(MonoBehaviour objetivo)
    {
        FieldInfo campo = Campo(objetivo, "pontoSpawn");
        return campo == null ? null : campo.GetValue(objetivo) as Transform;
    }

    private static Vector3 LerVetor(MonoBehaviour comp, string campo, Vector3 padrao)
    {
        FieldInfo f = Campo(comp, campo);
        if (f != null && f.FieldType == typeof(Vector3))
            return (Vector3)f.GetValue(comp);
        return padrao;
    }

    private static string NomeZona(MonoBehaviour comp, bool centro)
    {
        return comp != null && comp.GetType().Name == "SR38D_CasinhaObjetivo"
            ? (centro ? "centroLocal" : "dimensoesLocais")
            : (centro ? "centroInteriorLocal" : "tamanhoInteriorLocal");
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.LabelField("ETAPA 38E — CASINHA MOVEL", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "Mova, gire e redimensione SOMENTE a raiz da casinha. O spawn e o volume de vitoria acompanham automaticamente a mesma transformacao. Nao refaz paredes, telhado, móveis nem a fase.",
            MessageType.Info);
        EditorGUILayout.Space(7);

        using (new EditorGUILayout.HorizontalScope())
        {
            Transform escolhida = (Transform)EditorGUILayout.ObjectField("Casinha (raiz)", casinha, typeof(Transform), true);
            if (escolhida != casinha) { casinha = escolhida; CopiarTransform(); }
            if (GUILayout.Button("Localizar", GUILayout.Width(90))) Detectar();
        }

        if (casinha == null)
        {
            EditorGUILayout.HelpBox("Nenhuma casinha identificada. Abra a cena Sala e instale a Etapa 38D (uma unica vez).", MessageType.Warning);
            EditorGUILayout.EndScrollView();
            return;
        }

        MonoBehaviour objetivo = ObterObjetivo(casinha);
        if (objetivo == null)
        {
            EditorGUILayout.HelpBox("Selecione a raiz que possui CasinhaScoobyObjetivo ou SR38D_CasinhaObjetivo; nao selecione uma parede/telhado.", MessageType.Error);
            EditorGUILayout.EndScrollView();
            return;
        }

        Transform spawn = ObterPontoSpawn(objetivo);
        bool spawnOk = FilhaDe(spawn, casinha) && SpawnNoInterior(spawn, casinha, objetivo);
        Vector3 centro = LerVetor(objetivo, NomeZona(objetivo, true), Vector3.zero);
        Vector3 dimensoes = LerVetor(objetivo, NomeZona(objetivo, false), Vector3.one);
        bool dimensoesOk = dimensoes.x > 0f && dimensoes.y > 0f && dimensoes.z > 0f;

        EditorGUILayout.LabelField("Componente de objetivo", objetivo.GetType().Name);
        EditorGUILayout.LabelField("Spawn vinculado", spawnOk ? "OK — filho da casinha" : "PRECISA REPARAR");
        EditorGUILayout.LabelField("Zona de vitoria", dimensoesOk ? "OK — coordenadas locais da casinha" : "PRECISA REPARAR");

        if (!spawnOk || !dimensoesOk)
            EditorGUILayout.HelpBox("A casinha possui uma referencia fora da propria raiz ou zona com tamanho invalido. Use REPARAR VINCULOS.", MessageType.Warning);

        if (GUILayout.Button("SELECIONAR CASINHA INTEIRA NA HIERARCHY", GUILayout.Height(38)))
        {
            Selection.activeTransform = casinha;
            EditorGUIUtility.PingObject(casinha.gameObject);
            SceneView.lastActiveSceneView?.FrameSelected();
        }

        EditorGUILayout.Space(9);
        EditorGUILayout.LabelField("Mover e redimensionar a raiz", EditorStyles.boldLabel);
        if (!alteracoesPreenchidas) CopiarTransform();
        novaPosicao = EditorGUILayout.Vector3Field("Posicao mundo (X/Y/Z)", novaPosicao);
        novoGiroY = EditorGUILayout.FloatField("Rotacao Y (graus)", novoGiroY);
        novaEscala = EditorGUILayout.Vector3Field("Escala local (X/Y/Z)", novaEscala);
        EditorGUILayout.HelpBox("Recomendado: escala uniforme (X=Y=Z) para manter as proporcoes. Se reduzir demais, Scooby pode nao caber fisicamente na abertura.", MessageType.None);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("LER TRANSFORM ATUAL", GUILayout.Height(30))) CopiarTransform();
            if (GUILayout.Button("APLICAR TRANSFORM NA CASINHA INTEIRA", GUILayout.Height(34))) AplicarTransform();
        }

        EditorGUILayout.Space(10);
        if (GUILayout.Button("CRIAR BACKUP E REPARAR VINCULOS DE SPAWN/VITORIA", GUILayout.Height(38)))
            RepararVinculos();

        EditorGUILayout.Space(7);
        EditorGUILayout.LabelField("Visualizacao da area de vitoria", EditorStyles.boldLabel);
        EditorGUILayout.Vector3Field("Centro (local)", centro);
        EditorGUILayout.Vector3Field("Tamanho (local)", dimensoes);
        EditorGUILayout.HelpBox("O contorno verde da area de vitoria aparece ao selecionar a casinha na Scene View. Essa area usa transform.InverseTransformPoint, acompanhando posicao, rotacao e escala da raiz.", MessageType.None);
        EditorGUILayout.EndScrollView();
    }

    private static string CriarBackup()
    {
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path)) return null;
        if (!EditorSceneManager.SaveScene(cena)) return null;

        string pasta = "Assets/_SausageRun3D/Backups";
        Directory.CreateDirectory(pasta);
        AssetDatabase.Refresh();
        string destino = pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) +
                         "_Antes38E_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".unity";
        return AssetDatabase.CopyAsset(cena.path, destino) ? destino : null;
    }

    private bool ValidarCena(out string motivo)
    {
        motivo = null;
        if (EditorApplication.isPlaying)
        {
            motivo = "Saia do Play Mode antes de modificar a casinha.";
            return false;
        }
        if (casinha == null || ObterObjetivo(casinha) == null)
        {
            motivo = "Selecione uma raiz de casinha com seu componente de objetivo.";
            return false;
        }
        if (casinha.gameObject.scene != SceneManager.GetActiveScene())
        {
            motivo = "Abra e torne ativa a cena da casinha antes de aplicar.";
            return false;
        }
        if (string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
        {
            motivo = "Salve a cena Sala antes de aplicar.";
            return false;
        }
        return true;
    }

    private void AplicarTransform()
    {
        if (!ValidarCena(out string erro)) { EditorUtility.DisplayDialog("Etapa 38E", erro, "OK"); return; }
        if (!TodosPositivos(novaEscala))
        {
            EditorUtility.DisplayDialog("Etapa 38E", "A escala precisa ser positiva nos tres eixos (minimo 0.10).", "OK");
            return;
        }
        string backup = CriarBackup();
        if (backup == null)
        {
            EditorUtility.DisplayDialog("Etapa 38E", "Falha ao criar backup. Nada foi modificado.", "OK");
            return;
        }

        Undo.RecordObject(casinha, "38E Mover e redimensionar casinha");
        casinha.position = novaPosicao;
        Vector3 euler = casinha.eulerAngles;
        casinha.rotation = Quaternion.Euler(euler.x, novoGiroY, euler.z);
        casinha.localScale = novaEscala;
        EditorUtility.SetDirty(casinha);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeTransform = casinha;
        SceneView.RepaintAll();
        EditorUtility.DisplayDialog("38E - Casinha ajustada",
            "Posicao, giro e escala atualizados na raiz. Spawn e vitoria acompanham os mesmos eixos locais.\n\nBackup: " + backup +
            "\n\nSalve a cena com Ctrl+S.", "OK");
    }

    private static bool TodosPositivos(Vector3 v)
    {
        return v.x >= 0.1f && v.y >= 0.1f && v.z >= 0.1f &&
               !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
               !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }

    private void RepararVinculos()
    {
        if (!ValidarCena(out string erro)) { EditorUtility.DisplayDialog("Etapa 38E", erro, "OK"); return; }
        MonoBehaviour objetivo = ObterObjetivo(casinha);
        string backup = CriarBackup();
        if (backup == null)
        {
            EditorUtility.DisplayDialog("Etapa 38E", "Falha ao criar backup. Nada foi modificado.", "OK");
            return;
        }

        Transform spawn = ObterPontoSpawn(objetivo);
        if (spawn == null) spawn = ProcurarPorNome(casinha, "Spawn_Scooby");
        bool legado = objetivo.GetType().Name == "CasinhaScoobyObjetivo";

        if (spawn == null)
        {
            GameObject go = new GameObject("Spawn_Scooby");
            Undo.RegisterCreatedObjectUndo(go, "38E Criar spawn da casinha");
            spawn = go.transform;
            Undo.SetTransformParent(spawn, casinha, "38E Ancorar spawn na casinha");
            spawn.localPosition = legado ? new Vector3(0f, 0.10f, -0.29f) : new Vector3(0f, 0.12f, 0.05f);
            spawn.localRotation = Quaternion.identity;
            spawn.localScale = Vector3.one;
        }
        else if (!FilhaDe(spawn, casinha) || !SpawnNoInterior(spawn, casinha, objetivo))
        {
            // A referencia antiga pode ter sido deixada no mundo quando a casinha mudou.
            // Reancorar no espaco interno local preserva a area de spawn da casinha.
            Undo.SetTransformParent(spawn, casinha, "38E Reancorar spawn na casinha");
            Undo.RecordObject(spawn, "38E Ajustar posicao local de spawn");
            spawn.localPosition = legado ? new Vector3(0f, 0.10f, -0.29f) : new Vector3(0f, 0.12f, 0.05f);
            spawn.localRotation = Quaternion.identity;
            spawn.localScale = Vector3.one;
        }

        Undo.RecordObject(objetivo, "38E Vincular spawn e area de vitoria");
        FieldInfo spawnField = Campo(objetivo, "pontoSpawn");
        if (spawnField != null && spawnField.FieldType == typeof(Transform))
            spawnField.SetValue(objetivo, spawn);

        string campoTamanho = NomeZona(objetivo, false);
        FieldInfo tamanhoField = Campo(objetivo, campoTamanho);
        Vector3 tamanho = LerVetor(objetivo, campoTamanho, new Vector3(1.05f, 0.90f, 1.22f));
        if (tamanhoField != null && (!TodosPositivos(tamanho)))
            tamanhoField.SetValue(objetivo, legado ? new Vector3(1.05f, 0.90f, 1.22f) : new Vector3(1.06f, 0.73f, 1.20f));

        // Mantem a condicao de vitoria somente na casinha; nao modifica as outras mecanicas.
        foreach (MonoBehaviour componente in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (componente == null || componente.GetType().Name != "SausageRunGameManager" ||
                !componente.gameObject.scene.IsValid()) continue;
            FieldInfo exigir = Campo(componente, "exigirCasinhaParaVencer");
            if (exigir != null && exigir.FieldType == typeof(bool))
            {
                Undo.RecordObject(componente, "38E Exigir entrega na casinha");
                exigir.SetValue(componente, true);
                if (legado)
                {
                    FieldInfo campoCasinha = Campo(componente, "casinhaScooby");
                    if (campoCasinha != null && campoCasinha.FieldType.IsAssignableFrom(objetivo.GetType()))
                        campoCasinha.SetValue(componente, objetivo);
                }
                EditorUtility.SetDirty(componente);
            }
            break;
        }

        EditorUtility.SetDirty(objetivo);
        EditorUtility.SetDirty(spawn);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeTransform = casinha;
        SceneView.RepaintAll();
        EditorUtility.DisplayDialog("38E - Vinculos corrigidos",
            "Spawn vinculado a raiz da casinha. Area de vitoria mantida em coordenadas locais.\n" +
            "Mover, girar ou redimensionar a raiz agora leva os dois pontos junto.\n\nBackup: " + backup +
            "\n\nSalve a cena com Ctrl+S.", "OK");
        CopiarTransform();
    }
}
#endif
