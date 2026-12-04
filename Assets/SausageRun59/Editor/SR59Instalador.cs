#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun59;

/// <summary>
/// Etapa 59: instalador de uma UNICA barreira visual para camera ocular.
/// Nao altera controllers, geometria, materiais, collider de gameplay nem mecanicas.
/// </summary>
public sealed class SR59Instalador : EditorWindow
{
    private Transform scooby;
    private Camera olhos;
    private bool desativarGuardsAntigos = true;
    private bool diagnosticoEmJogo = true;
    private float margem = .035f;
    private float alcance = 3.5f;
    private int limite = 400;
    private int detectados, candidatos, meshNaoLegivel, jaComCollider;
    private readonly List<Transform> pontosBaus = new List<Transform>();
    private readonly List<MonoBehaviour> guardas = new List<MonoBehaviour>();
    private string diagnostico = "Clique em DETECTAR antes de aplicar.";

    [MenuItem("Sausage Run/59 - IMPEDIR camera atravessar paredes e objetos", false, 590)]
    public static void Abrir() => GetWindow<SR59Instalador>("Sausage Run 59");
    [MenuItem("Tools/Scooby/59 - Barreira de superficies externas", false, 590)]
    public static void AbrirAlternativo() => Abrir();
    [MenuItem("Assets/Sausage Run/59 - Abrir protecao contra atravessar objetos", false, 590)]
    public static void AbrirAssets() => Abrir();

    private static IEnumerable<Transform> Enumerar(Scene cena)
    {
        if (!cena.IsValid() || !cena.isLoaded) yield break;
        foreach (GameObject raiz in cena.GetRootGameObjects())
            foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true)) yield return t;
    }
    private static Transform Localizar(Scene cena, string n)
    {
        foreach (Transform t in Enumerar(cena)) if (t.name == n) return t;
        return null;
    }
    private static bool GuardAntigo(MonoBehaviour b)
    {
        if (!b) return false;
        string n = b.GetType().Name;
        return n == "SR58CameraContatoSeguro" || n == "SR56ProtecaoProximidade" ||
               n == "SR53CameraExteriorGuard" || n == "SR52CameraGuard" ||
               n == "SR51CameraGuard" || n == "SR51ProtecaoCameraExterna";
    }
    private static Transform PontoBau(MonoBehaviour script)
    {
        if (!script || script.GetType().Name.IndexOf("Bau", StringComparison.OrdinalIgnoreCase) < 0) return null;
        FieldInfo f = script.GetType().GetField("pontoInterior", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (f == null) return null;
        try { return f.GetValue(script) as Transform; } catch { return null; }
    }
    private void OnGUI()
    {
        EditorGUILayout.LabelField("ETAPA 59 | BARREIRA FISICA DA VISAO", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Correcao EXCLUSIVA do problema de enxergar o outro lado de paredes e moveis. " +
            "Ao alcancar uma superficie, limita o AVANCO do Scooby (nao empurra apenas a camera para dentro da cabeca). " +
            "Usa copia dos meshes numa cena fisica privada. Nao fica preto e nao altera mordida/agachar/baus.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR CAMERA, SCOOBY E PROTETORES CONFLITANTES", GUILayout.Height(38))) Detectar();
        scooby = (Transform)EditorGUILayout.ObjectField("Raiz Scooby", scooby, typeof(Transform), true);
        olhos = (Camera)EditorGUILayout.ObjectField("Scooby_Visao_Olhos", olhos, typeof(Camera), true);
        desativarGuardsAntigos = EditorGUILayout.ToggleLeft("Desativar guardas antigos que anulam renderizacao/alteram a camera (necessario)", desativarGuardsAntigos);
        diagnosticoEmJogo = EditorGUILayout.ToggleLeft("Mostrar diagnostico de contatos (teste inicial)", diagnosticoEmJogo);
        margem = EditorGUILayout.Slider("Folga no plano proximo (m)", margem, .01f, .08f);
        alcance = EditorGUILayout.Slider("Raio de descoberta dos objetos (m)", alcance, 2f, 6f);
        limite = EditorGUILayout.IntSlider("Limite de proxies proximos", limite, 100, 750);
        EditorGUILayout.HelpBox("Renderers na cena: " + detectados + " | proximos: " + candidatos +
            " | mesh nao legivel (caixa conservadora): " + meshNaoLegivel +
            " | com Collider de gameplay: " + jaComCollider + "\n" +
            "Pontos interiores de baus encontrados: " + pontosBaus.Count +
            " | Guardas antigos ativos: " + guardas.Count, MessageType.None);
        EditorGUILayout.TextArea(diagnostico, GUILayout.MinHeight(90));
        using (new EditorGUI.DisabledScope(EditorApplication.isPlaying || !scooby || !olhos || !desativarGuardsAntigos))
        {
            if (GUILayout.Button("2. BACKUP E INSTALAR BARREIRA DA CAMERA", GUILayout.Height(43))) Instalar();
        }
        if (Application.isPlaying && olhos)
        {
            SR59BarreiraVisaoExterna b = olhos.GetComponent<SR59BarreiraVisaoExterna>();
            if (b)
            {
                EditorGUILayout.LabelField("Em jogo: " + b.ProxiesAtivos + " objetos protegidos | " + b.RecuosAplicados + " recuos");
                EditorGUILayout.LabelField("Lente segura: " + b.UltimaVerificacaoSegura + " | contato: " + b.UltimoContato);
            }
        }
        EditorGUILayout.HelpBox("Nao execute novamente as Etapas 52/53/56/58 de camera depois desta. " +
            "O instalador faz backup, mas os testes ainda exigem Play Mode. Em malhas abertas, nao-legiveis ou cameras iniciando dentro de uma parede, verifique os avisos do Console.", MessageType.Warning);
    }

    private void Detectar()
    {
        Scene cena = SceneManager.GetActiveScene();
        scooby = Localizar(cena, "Scooby");
        Transform t = Localizar(cena, "Scooby_Visao_Olhos");
        olhos = t ? t.GetComponent<Camera>() : null;
        guardas.Clear(); pontosBaus.Clear();
        int total = 0, perto = 0, ilegivel = 0, comCol = 0;
        if (scooby && olhos)
        {
            foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                if (!r.enabled || !r.gameObject.activeInHierarchy || r.transform.IsChildOf(scooby)) continue;
                total++;
                if (r.bounds.SqrDistance(olhos.transform.position) > (alcance + 1f) * (alcance + 1f)) continue;
                perto++;
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh || !mf.sharedMesh.isReadable) ilegivel++;
                if (r.GetComponent<Collider>()) comCol++;
            }
            foreach (MonoBehaviour s in olhos.GetComponents<MonoBehaviour>())
                if (s && s.enabled && GuardAntigo(s)) guardas.Add(s);
            foreach (Transform tr in Enumerar(cena))
            {
                foreach (MonoBehaviour c in tr.GetComponents<MonoBehaviour>())
                {
                    Transform p = PontoBau(c);
                    if (p && !pontosBaus.Contains(p)) pontosBaus.Add(p);
                }
            }
        }
        detectados = total; candidatos = perto; meshNaoLegivel = ilegivel; jaComCollider = comCol;
        var sb = new StringBuilder();
        sb.AppendLine("Cena: " + cena.path);
        sb.AppendLine("Scooby: " + (scooby ? "OK" : "FALTOU") + " | camera: " + (olhos ? "OK" : "FALTOU"));
        if (olhos) sb.AppendLine("Near=" + olhos.nearClipPlane.ToString("F3") +
            " | FOV=" + olhos.fieldOfView.ToString("F1") + " | mask=" + olhos.cullingMask);
        foreach (MonoBehaviour b in guardas) sb.AppendLine("Sera desativado: " + b.GetType().Name);
        if (candidatos > limite) sb.AppendLine("ATENCAO: demasiados objetos proximos: aumente limite.");
        if (meshNaoLegivel > 0) sb.AppendLine("Meshes nao-legiveis serao protegidos por caixas de limites. Confirme se nao bloqueiam a passagem excessivamente.");
        diagnostico = sb.ToString();
        Repaint();
    }

    private void Instalar()
    {
        if (!scooby || !olhos || EditorApplication.isPlaying || !desativarGuardsAntigos) return;
        Scene cena = SceneManager.GetActiveScene();
        if (!cena.IsValid() || string.IsNullOrEmpty(cena.path))
        { EditorUtility.DisplayDialog("Etapa 59", "Salve a cena antes de instalar.", "OK"); return; }
        if (candidatos > limite)
        { EditorUtility.DisplayDialog("Etapa 59", "Mais objetos proximos que a capacidade configurada. Aumente o limite e DETECTE novamente.", "OK"); return; }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (!EditorUtility.DisplayDialog("Etapa 59 | PROTECAO DE SUPERFICIE",
            "Instalar uma barreira que limita o movimento da RAIZ do Scooby quando os olhos encostam nas paredes?" +
            "\n\nSera criado BACKUP da cena. A fisica normal e os scripts WASD serao preservados. " +
            "Os antigos guards da camera serao desativados para evitar a tela preta.",
            "FAZER BACKUP E APLICAR", "Cancelar")) return;
        try
        {
            string pasta = "Assets/SausageRun59/Backups";
            Directory.CreateDirectory(pasta);
            string copia = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" + Path.GetFileNameWithoutExtension(cena.path) + "_antes59.unity");
            File.Copy(cena.path, copia);
            AssetDatabase.ImportAsset(copia);
            Undo.IncrementCurrentGroup();
            int group = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Sausage Run 59: barreira real para camera");
            foreach (MonoBehaviour guard in guardas)
            {
                if (!guard || !guard.enabled) continue;
                Undo.RecordObject(guard, "59 - Desativar guard de camera antigo");
                guard.enabled = false;
                EditorUtility.SetDirty(guard);
            }
            // Mesmo que um guard antigo nao esteja ativo, os seus componentes nao devem
            // voltar a tomar a camera quando a Unity sair do Play Mode.
            foreach (MonoBehaviour b in olhos.GetComponents<MonoBehaviour>())
            {
                if (!b || !GuardAntigo(b) || !b.enabled) continue;
                Undo.RecordObject(b, "59 - Desativar controlador de camera anterior");
                b.enabled = false;
            }
            SR59BarreiraVisaoExterna novo = olhos.GetComponent<SR59BarreiraVisaoExterna>();
            if (!novo) novo = Undo.AddComponent<SR59BarreiraVisaoExterna>(olhos.gameObject);
            Undo.RecordObject(novo, "59 - Configurar barreira visual");
            novo.scooby = scooby;
            novo.cameraOlhos = olhos;
            novo.folgaDaPele = margem;
            novo.distanciaDescoberta = alcance;
            novo.maximoProxies = limite;
            novo.mostrarDiagnostico = diagnosticoEmJogo;
            novo.pontosInterioresBaus = pontosBaus.ToArray();
            novo.enabled = true;
            if (olhos.cullingMask == 0)
                Debug.LogError("[SR59] A camera ainda possui Culling Mask=0. Restaure as camadas de cena antes de testar!", olhos);
            EditorUtility.SetDirty(novo);
            Undo.CollapseUndoOperations(group);
            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            AssetDatabase.SaveAssets();
            string resultado = "INSTALADO com backup em: " + copia +
                "\nAbra Play Mode e encoste devagar em uma parede e depois em um armario." +
                "\nSe continuar atravessando, ative mostrarDiagnostico no componente SR59 e envie seu contador 'RecuosAplicados'.";
            Debug.Log("[SR59] " + resultado, novo);
            EditorUtility.DisplayDialog("Etapa 59", resultado, "OK");
            Detectar();
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("Etapa 59 falhou", e.Message + "\nRestaure o backup da cena antes de testar.", "OK");
        }
    }
}
#endif
