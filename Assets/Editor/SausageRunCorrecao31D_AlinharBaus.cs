#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao 31D: NORMALIZA APENAS as pecas visuais dos baus da Etapa 31.
/// Corpo, tampa e ferragens usam coordenadas locais e dimensoes compartilhadas.
/// Preserva posicao/rotacao/escala do bau, seu script e pontos de entrada/saida.
/// Compativel com BauTesouroEsconderijo da Correcao 31C.
/// </summary>
public static class SausageRunCorrecao31D_AlinharBaus
{
    private const string Menu = "Sausage Run/31D - Alinhar design dos baus de tesouro";

    // Dimensoes comuns (unidades Unity). Todas as pecas derivam destes valores.
    private const float Largura = 1.40f;
    private const float Profundidade = 0.90f;
    private const float EspParede = 0.08f;
    private const float EspFundo = 0.12f;
    private const float AlturaCorpo = 0.70f;
    private const float EspTampa = 0.08f;
    private const float RebaixoTampa = 0.03f;
    private const float SalienciaTampa = 0.02f;

    [MenuItem(Menu)]
    private static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 31D", "Saia do Play Mode antes de reparar os baus.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || string.IsNullOrEmpty(scene.path))
        {
            EditorUtility.DisplayDialog("Correcao 31D", "Abra e salve a cena Sala antes de aplicar.", "OK");
            return;
        }

        var baus = new List<BauTesouroEsconderijo>();
        foreach (GameObject root in scene.GetRootGameObjects())
            baus.AddRange(root.GetComponentsInChildren<BauTesouroEsconderijo>(true));

        if (baus.Count == 0)
        {
            EditorUtility.DisplayDialog("Correcao 31D", "Nenhum BauTesouroEsconderijo foi encontrado nesta cena.", "OK");
            return;
        }

        // Evita normalizar um prefab completamente diferente pelo mesmo componente.
        foreach (var bau in baus)
        {
            if (bau == null || bau.tampaPivo == null || bau.transform.Find("Parede_Frente") == null)
            {
                EditorUtility.DisplayDialog("Correcao 31D",
                    "O baú '" + (bau != null ? bau.name : "?") + "' nao tem a hierarquia esperada da Etapa 31.\n" +
                    "Nada foi alterado. Verifique as referencias do componente.", "OK");
                return;
            }
        }

        if (!EditorUtility.DisplayDialog("Correcao 31D - Design dos baus",
            "Alinhar geometricamente todas as pecas de " + baus.Count + " bau(s)?\n\n" +
            "• Tampa na dobradica traseira\n" +
            "• Corpo com paredes e cantos nivelados\n" +
            "• Ferragens simetricas, sem chapas sobrepostas\n" +
            "• Posicao dos baus e mecanica preservadas\n\n" +
            "Sera criado um backup da cena antes das alteracoes.",
            "Criar backup e alinhar", "Cancelar")) return;

        GarantirPasta("Assets/_SausageRun3D/Scenes");
        string backup = AssetDatabase.GenerateUniqueAssetPath("Assets/_SausageRun3D/Scenes/Sala_BACKUP_Antes31D.unity");
        if (!EditorSceneManager.SaveScene(scene, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 31D", "Falha ao salvar o backup. Nenhuma alteracao foi feita.", "OK");
            return;
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Sausage Run 31D - Alinhar componentes dos baus");
        try
        {
            foreach (var bau in baus)
                NormalizarBau(bau);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Undo.CollapseUndoOperations(undoGroup);
            EditorUtility.DisplayDialog("Correcao 31D aplicada",
                baus.Count + " bau(s) alinhado(s).\n\n" +
                "As peças estão centralizadas no mesmo sistema local, com medidas e bordas consistentes.\n" +
                "Posicoes da sala, camera, IA e esconderijo preservados.\n\n" +
                "Backup: " + backup + "\n\n" +
                "Teste: abrir tampa (F) -> entrar (Espaco) -> fechar/espiar (F).",
                "OK");
        }
        catch (Exception ex)
        {
            Debug.LogError("Correcao 31D: " + ex);
            Undo.RevertAllDownToGroup(undoGroup);
            EditorUtility.DisplayDialog("Correcao 31D", "Falha na correcao; mudancas desfeitas.\nBackup: " + backup + "\nConsulte o Console.", "OK");
        }
    }

    private static void NormalizarBau(BauTesouroEsconderijo bau)
    {
        Transform root = bau.transform;
        Transform tampa = bau.tampaPivo;

        // Recicla os materiais originais, sem alterar materiais do resto da cena.
        Material madeira = MaterialDe(root, "Parede_Frente");
        Material interior = MaterialDe(root, "Fundo_Bau");
        Material madeiraTampa = MaterialDe(tampa, "Tampa_Madeira");
        Material metal = MaterialDe(root, "Friso_Superior");
        if (metal == null) metal = MaterialDe(tampa, "Tampa_Borda_Dourada");

        float meiaW = Largura * 0.5f;
        float meiaD = Profundidade * 0.5f;
        float centroParedeY = EspFundo + (AlturaCorpo - EspFundo) * 0.5f;
        float alturaParede = AlturaCorpo - EspFundo;
        float zParede = meiaD - EspParede * 0.5f;
        float xParede = meiaW - EspParede * 0.5f;

        // Corpo: todos os encontros sao calculados pelas mesmas dimensoes.
        AtualizarOuCriar(root, "Fundo_Bau", new Vector3(0f, EspFundo * 0.5f, 0f),
            new Vector3(Largura, EspFundo, Profundidade), interior, true);
        AtualizarOuCriar(root, "Parede_Frente", new Vector3(0f, centroParedeY, -zParede),
            new Vector3(Largura, alturaParede, EspParede), madeira, true);
        AtualizarOuCriar(root, "Parede_Tras", new Vector3(0f, centroParedeY, zParede),
            new Vector3(Largura, alturaParede, EspParede), madeira, true);
        AtualizarOuCriar(root, "Parede_Esquerda", new Vector3(-xParede, centroParedeY, 0f),
            new Vector3(EspParede, alturaParede, Profundidade - 2f * EspParede), madeira, true);
        AtualizarOuCriar(root, "Parede_Direita", new Vector3(xParede, centroParedeY, 0f),
            new Vector3(EspParede, alturaParede, Profundidade - 2f * EspParede), madeira, true);

        // Frisos na mesma face frontal, metal separado da madeira por 0.001 unidade
        // para nao haver z-fighting. Sem barras que atravessem a caixa.
        float frenteExterna = -meiaD;
        float zMetal = frenteExterna - 0.011f;
        AtualizarOuCriar(root, "Friso_Inferior", new Vector3(0f, 0.14f, zMetal),
            new Vector3(Largura + 0.04f, 0.045f, 0.020f), metal, false);
        AtualizarOuCriar(root, "Friso_Superior", new Vector3(0f, AlturaCorpo - 0.055f, zMetal),
            new Vector3(Largura + 0.04f, 0.045f, 0.020f), metal, false);
        AtualizarOuCriar(root, "Cinta_Esquerda", new Vector3(-0.50f, 0.39f, zMetal - 0.001f),
            new Vector3(0.075f, 0.44f, 0.018f), metal, false);
        AtualizarOuCriar(root, "Cinta_Direita", new Vector3(0.50f, 0.39f, zMetal - 0.001f),
            new Vector3(0.075f, 0.44f, 0.018f), metal, false);
        AtualizarOuCriar(root, "Fivela_ParteBaixa", new Vector3(0f, 0.44f, zMetal - 0.018f),
            new Vector3(0.16f, 0.20f, 0.020f), metal, false);
        AtualizarOuCriar(root, "Fechadura", new Vector3(0f, 0.44f, zMetal - 0.031f),
            new Vector3(0.055f, 0.075f, 0.012f), interior, false);

        // Detalhes adicionais nas laterais: simetria exata por espelhamento de X.
        AtualizarOuCriar(root, "Friso_LateralE_Inferior", new Vector3(-meiaW - 0.011f, 0.14f, 0f),
            new Vector3(0.020f, 0.045f, Profundidade + 0.02f), metal, false);
        AtualizarOuCriar(root, "Friso_LateralD_Inferior", new Vector3(meiaW + 0.011f, 0.14f, 0f),
            new Vector3(0.020f, 0.045f, Profundidade + 0.02f), metal, false);
        AtualizarOuCriar(root, "Friso_LateralE_Superior", new Vector3(-meiaW - 0.011f, AlturaCorpo - 0.055f, 0f),
            new Vector3(0.020f, 0.045f, Profundidade + 0.02f), metal, false);
        AtualizarOuCriar(root, "Friso_LateralD_Superior", new Vector3(meiaW + 0.011f, AlturaCorpo - 0.055f, 0f),
            new Vector3(0.020f, 0.045f, Profundidade + 0.02f), metal, false);

        // Dobradiça atrás do baú: no mesmo nível do tampo fechado.
        // A chapa mede 0.08 de altura, e sua face inferior toca Y=AlturaCorpo.
        float tampaExtW = Largura + 2f * SalienciaTampa;
        float tampaExtD = Profundidade + 2f * SalienciaTampa;
        float dobradicaY = AlturaCorpo + EspTampa * 0.5f;
        float dobradicaZ = meiaD + SalienciaTampa;

        Undo.RecordObject(tampa, "Alinhar pivo da tampa");
        tampa.localPosition = new Vector3(0f, dobradicaY, dobradicaZ);
        tampa.localRotation = Quaternion.identity;
        tampa.localScale = Vector3.one;
        EditorUtility.SetDirty(tampa);

        float zCentro = -dobradicaZ;
        Transform placa = AtualizarOuCriar(tampa, "Tampa_Madeira", new Vector3(0f, 0f, zCentro),
            new Vector3(tampaExtW, EspTampa, tampaExtD), madeiraTampa, true);

        // A antiga "Tampa_Borda_Dourada" era uma placa quase tao grande quanto a madeira.
        // Ela gerava sobreposicoes. Agora e apenas o friso da borda frontal.
        const float alturaFriso = 0.026f;
        float yFriso = EspTampa * 0.5f + alturaFriso * 0.5f;
        float meiaExtW = tampaExtW * 0.5f;
        float meiaExtD = tampaExtD * 0.5f;
        float frenteTampa = zCentro - meiaExtD;
        float trasTampa = zCentro + meiaExtD;
        AtualizarOuCriar(tampa, "Tampa_Borda_Dourada", new Vector3(0f, yFriso, frenteTampa + 0.027f),
            new Vector3(tampaExtW, alturaFriso, 0.052f), metal, false);
        AtualizarOuCriar(tampa, "Tampa_Borda_Tras", new Vector3(0f, yFriso, trasTampa - 0.027f),
            new Vector3(tampaExtW, alturaFriso, 0.052f), metal, false);
        AtualizarOuCriar(tampa, "Tampa_Borda_Esquerda", new Vector3(-meiaExtW + 0.027f, yFriso, zCentro),
            new Vector3(0.052f, alturaFriso, tampaExtD - 0.104f), metal, false);
        AtualizarOuCriar(tampa, "Tampa_Borda_Direita", new Vector3(meiaExtW - 0.027f, yFriso, zCentro),
            new Vector3(0.052f, alturaFriso, tampaExtD - 0.104f), metal, false);

        // Duas cintas simetricas entre as bordas, nao em cima delas.
        float interiorComprimento = tampaExtD - 0.108f;
        AtualizarOuCriar(tampa, "Tampa_Cinta_1", new Vector3(-0.50f, yFriso, zCentro),
            new Vector3(0.075f, alturaFriso, interiorComprimento), metal, false);
        AtualizarOuCriar(tampa, "Tampa_Cinta_2", new Vector3(0.50f, yFriso, zCentro),
            new Vector3(0.075f, alturaFriso, interiorComprimento), metal, false);

        // Fecho na extremidade livre. Tem ligeiro encaixe na face frontal da tampa.
        AtualizarOuCriar(tampa, "Tampa_Fecho", new Vector3(0f, -0.035f, frenteTampa - 0.012f),
            new Vector3(0.17f, 0.16f, 0.028f), metal, false);

        // Pequenos reforcos da dobradica: apoiados na borda traseira da tampa.
        AtualizarOuCriar(tampa, "Tampa_Dobradica_E", new Vector3(-0.50f, 0.002f, trasTampa - 0.012f),
            new Vector3(0.14f, 0.044f, 0.052f), metal, false);
        AtualizarOuCriar(tampa, "Tampa_Dobradica_D", new Vector3(0.50f, 0.002f, trasTampa - 0.012f),
            new Vector3(0.14f, 0.044f, 0.052f), metal, false);

        // Mantem o collider da placa referenciado pelo componente existente.
        Collider col = placa.GetComponent<Collider>();
        Undo.RecordObject(bau, "Preservar mecanica do bau e impedir reset visual da 31C");
        bau.tampaPivo = tampa;
        bau.collidersTampa = col != null ? new Collider[] { col } : new Collider[0];
        // Impede que Awake() da Etapa 31C sobrescreva o novo alinhamento.
        bau.corrigirDobradicaDaEtapa31 = false;
        EditorUtility.SetDirty(bau);
    }

    private static Material MaterialDe(Transform root, string nome)
    {
        Transform child = root.Find(nome);
        if (child == null) return null;
        Renderer renderer = child.GetComponent<Renderer>();
        return renderer != null ? renderer.sharedMaterial : null;
    }

    private static Transform AtualizarOuCriar(Transform parent, string nome,
        Vector3 localPos, Vector3 localScale, Material material, bool colliderAtivo)
    {
        Transform parte = parent.Find(nome);
        if (parte == null)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Undo.RegisterCreatedObjectUndo(go, "Criar acabamento " + nome);
            go.name = nome;
            go.transform.SetParent(parent, false);
            parte = go.transform;
        }
        else
        {
            Undo.RecordObject(parte, "Alinhar " + nome);
        }

        parte.localPosition = localPos;
        parte.localRotation = Quaternion.identity;
        parte.localScale = localScale;
        Renderer renderer = parte.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            Undo.RecordObject(renderer, "Reusar material original");
            renderer.sharedMaterial = material;
        }
        Collider collider = parte.GetComponent<Collider>();
        if (collider != null)
        {
            Undo.RecordObject(collider, "Configurar colisao de acabamento");
            collider.enabled = colliderAtivo;
        }
        EditorUtility.SetDirty(parte);
        return parte;
    }

    private static void GarantirPasta(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int corte = path.LastIndexOf('/');
        string parent = path.Substring(0, corte);
        if (!AssetDatabase.IsValidFolder(parent)) GarantirPasta(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(corte + 1));
    }
}
#endif
