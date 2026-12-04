#if UNITY_EDITOR
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using SausageRun66;

/// <summary>
/// Corrige SOMENTE os dois comandos de agachamento na ponte SR66 ja existente.
/// Sem copiar AnimatorController e sem adicionar outro componente de Input.
/// </summary>
public sealed class SR66BDuasTeclas : EditorWindow
{
    private Transform scooby;
    private SR66AgachamentoAnimado ponte;
    private Animator animator;
    private string relatorio;
    private Vector2 rolagem;

    [MenuItem("Sausage Run/66B - AGACHAR: CTRL segurar + C alternar", false, 67)]
    public static void Abrir() { GetWindow<SR66BDuasTeclas>("Scooby 66B - Ctrl e C"); }

    [MenuItem("Tools/Scooby/66B - Ctrl segurar, C alternar", false, 67)]
    public static void AbrirAlternativo() { Abrir(); }

    private void OnEnable() { Detectar(); }

    private void Detectar()
    {
        scooby = null;
        ponte = null;
        animator = null;
        Scene cena = SceneManager.GetActiveScene();
        if (cena.IsValid() && cena.isLoaded)
        {
            foreach (GameObject raiz in cena.GetRootGameObjects())
            {
                foreach (Transform t in raiz.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Scooby") { scooby = t; break; }
                }
                if (scooby) break;
            }
        }
        if (scooby)
        {
            ponte = scooby.GetComponent<SR66AgachamentoAnimado>();
            animator = scooby.GetComponentInChildren<Animator>(true);
        }
        GerarRelatorio();
    }

    private bool AnimacaoValida()
    {
        if (!animator || !animator.runtimeAnimatorController) return false;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.name == "SR66_Agachado" && p.type == AnimatorControllerParameterType.Bool)
                return true;
        return false;
    }

    private void GerarRelatorio()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Cena: " + SceneManager.GetActiveScene().path);
        sb.AppendLine("Scooby: " + (scooby ? "OK" : "NAO ENCONTRADO"));
        sb.AppendLine("Ponte de animacao 66: " + (ponte ? "OK" : "NAO ENCONTRADA"));
        sb.AppendLine("Animator: " + (animator ? animator.name : "NAO ENCONTRADO"));
        sb.AppendLine("Parametro SR66_Agachado: " + (AnimacaoValida() ? "OK" : "NAO ENCONTRADO"));
        if (ponte)
        {
            sb.AppendLine("Controle duplo ativo: " + ponte.usarControlesDuplos);
            sb.AppendLine("Ponte habilitada: " + ponte.enabled);
            sb.AppendLine("Ajuste de capsula: " + ponte.ajustarCapsulaExistente + " (preservado)");
        }
        sb.AppendLine("REGRA: agachado = Ctrl esquerdo/direito pressionado OU C alternado.");
        sb.AppendLine("Atencao: o codigo-fonte ScoobyAgachar.cs nao esta incluido nesta ferramenta. Ela corrige a animacao via SR66, sem substituir a fisica ou a velocidade do script original.");
        relatorio = sb.ToString();
        Repaint();
    }

    private void OnGUI()
    {
        GUILayout.Label("CORRECAO 66B | CTRL SEGURAR / C ALTERNAR", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("Ctrl esquerdo/direito: agacha SOMENTE enquanto esta pressionado. C: um toque agacha, outro toque levanta. Ambos sao independentes: se C estiver ligado, soltar Ctrl NAO levanta. Preserva os controles e o Animator existentes.", MessageType.Info);
        if (GUILayout.Button("1. DETECTAR SCOOBY E PONTE 66", GUILayout.Height(32))) Detectar();
        EditorGUILayout.ObjectField("Scooby", scooby, typeof(Transform), true);
        EditorGUILayout.ObjectField("SR66 Agachamento", ponte, typeof(SR66AgachamentoAnimado), true);
        EditorGUILayout.ObjectField("Animator real", animator, typeof(Animator), true);
        bool pronto = !EditorApplication.isPlaying && !EditorApplication.isCompiling &&
                      scooby && ponte && animator && AnimacaoValida() &&
                      !string.IsNullOrEmpty(SceneManager.GetActiveScene().path);
        if (!pronto)
            EditorGUILayout.HelpBox("Nao foi possivel aplicar. Precisa da Etapa 66A instalada e do parametro Animator SR66_Agachado. Saia do Play Mode e clique em detectar.", MessageType.Warning);
        using (new EditorGUI.DisabledScope(!pronto))
        {
            if (GUILayout.Button("2. BACKUP + ATIVAR CTRL SEGURAR E C ALTERNAR", GUILayout.Height(44))) Aplicar();
        }
        EditorGUILayout.HelpBox("Teste: Ctrl pressionado = agachado; soltar Ctrl = em pe. C uma vez = agachado mesmo depois de soltar; C novamente = em pe. Ctrl + C = continua agachado ate ambos ficarem desligados.", MessageType.None);
        if (GUILayout.Button("COPIAR DIAGNOSTICO")) EditorGUIUtility.systemCopyBuffer = relatorio;
        rolagem = EditorGUILayout.BeginScrollView(rolagem);
        EditorGUILayout.SelectableLabel(relatorio, EditorStyles.textArea, GUILayout.MinHeight(200));
        EditorGUILayout.EndScrollView();
    }

    private void Aplicar()
    {
        if (!ponte || !animator || !AnimacaoValida() || EditorApplication.isPlaying) return;
        Scene cena = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(cena.path)) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string pasta = "Assets/SausageRun66/Backups";
        if (!Directory.Exists(pasta)) Directory.CreateDirectory(pasta);
        string backup = AssetDatabase.GenerateUniqueAssetPath(pasta + "/" +
            Path.GetFileNameWithoutExtension(cena.path) + "_antes66B.unity");
        if (!AssetDatabase.CopyAsset(cena.path, backup))
        {
            EditorUtility.DisplayDialog("66B", "Backup falhou. Nenhuma alteracao aplicada.", "OK");
            return;
        }
        Undo.RecordObject(ponte, "SR66B - Ctrl hold, C toggle");
        ponte.usarControlesDuplos = true;
        ponte.permitirTeclaAlternativa = true;
        ponte.forcarAgachamentoParaTeste = false;
        ponte.diagnosticoEmTela = true;
        // As opcoes legadas de tecla unica deixam de atuar quando usarControlesDuplos=true.
        ponte.enabled = true;
        EditorUtility.SetDirty(ponte);
        EditorSceneManager.MarkSceneDirty(cena);
        if (!EditorSceneManager.SaveScene(cena))
        {
            EditorUtility.DisplayDialog("66B", "Nao foi possivel salvar a cena. Backup: " + backup, "OK");
            return;
        }
        Debug.Log("[SR66B] Dois comandos ativos (animacao): CTRL segurar, C alternar. Backup: " + backup);
        EditorUtility.DisplayDialog("66B - Pronto para teste", "Controlador 66 existente atualizado. Nenhum novo Animator ou objeto criado. Backup: " + backup + "\nTeste no Play Mode: Ctrl segurar/soltar, C ligar/desligar e combinacao Ctrl + C.", "OK");
        GerarRelatorio();
    }
}
#endif
