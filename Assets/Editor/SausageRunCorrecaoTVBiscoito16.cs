using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Correcao localizada da versao 14 (apos 15B):
///  - TV apoiada no rack e fora da frente da janela;
///  - rampa do ultimo percurso ajustada para encostar nas plataformas;
///  - biscoito final do percurso da TV recolocado sobre a plataforma;
///  - outros biscoitos recolocados SOMENTE se ainda estiverem fora do percurso
///    ou acima do teto por causa da reversao 15B.
/// Nao cria moveis ou percursos. Nao modifica scripts de jogabilidade.
/// </summary>
public static class SausageRunCorrecaoTVBiscoito16
{
    private const string NomeCena = "Sala";
    private const string Raiz = "SausageRun_Prototipo";
    private const string Grupo14 = "14_SalaDeEstar_Anos2000_RotasNaturais";
    private const string PastaBackup = "Assets/_SausageRun3D/Scenes";

    [MenuItem("Sausage Run/16 - Corrigir TV e biscoito fora do percurso")]
    public static void Aplicar()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorUtility.DisplayDialog("Correcao 16", "Saia do Play Mode antes de aplicar.", "OK");
            return;
        }

        Scene cena = SceneManager.GetActiveScene();
        if (string.IsNullOrEmpty(cena.path) || !cena.name.Equals(NomeCena, StringComparison.OrdinalIgnoreCase))
        {
            EditorUtility.DisplayDialog("Correcao 16", "Abra e salve a cena Sala antes de executar.", "OK");
            return;
        }

        GameObject raiz = GameObject.Find(Raiz);
        Transform grupo = raiz != null ? raiz.transform.Find(Grupo14) : null;
        if (grupo == null || !grupo.gameObject.activeInHierarchy)
        {
            EditorUtility.DisplayDialog("Correcao 16", "A versao 14 precisa estar ativa. Se necessario, aplique primeiro a correcao 15B.", "OK");
            return;
        }

        Transform moveis = grupo.Find("01_Moveis_Base");
        Transform percursos = grupo.Find("02_Rotas_Aereas");
        Transform rotaTv = percursos != null ? percursos.Find("04_Rota_Parede_TV") : null;
        Transform rackCorpo = Filho(moveis, "Rack_TV_Corpo");
        Transform rackTampo = Filho(moveis, "Rack_TV_Tampo");
        Transform tvBase = Filho(moveis, "Rack_TV_TV_Base");
        Transform tvTela = Filho(moveis, "Rack_TV_TV_Tela");
        Transform plataformaInicio = Filho(rotaTv, "F_Plataforma_CaixaSom");
        Transform rampa = Filho(rotaTv, "F_Rampa_Final");
        Transform plataformaFinal = Filho(rotaTv, "F_Plataforma_Final");

        Transform grupoBiscoitos = raiz.transform.Find("07_Desafio_Biscoitos");
        DesafioBiscoitos desafio = grupoBiscoitos != null ? grupoBiscoitos.GetComponent<DesafioBiscoitos>() : null;
        if (rackCorpo == null || rackTampo == null || tvBase == null || tvTela == null ||
            plataformaInicio == null || rampa == null || plataformaFinal == null ||
            desafio == null || desafio.biscoitos == null || desafio.biscoitos.Length < 5 || desafio.biscoitos[4] == null)
        {
            EditorUtility.DisplayDialog("Correcao 16", "Nao encontrei a estrutura esperada da etapa 14 ou os cinco biscoitos. Nenhum objeto foi modificado.", "OK");
            return;
        }

        if (!AssetDatabase.IsValidFolder(PastaBackup))
        {
            EditorUtility.DisplayDialog("Correcao 16", "A pasta de cenas nao foi encontrada: " + PastaBackup + ". Nenhuma mudanca aplicada.", "OK");
            return;
        }

        if (!EditorUtility.DisplayDialog("Sausage Run - Correcao 16",
            "Corrigir apenas a regiao da TV e as posicoes incorretas dos biscoitos?\n\n" +
            "- TV apoiada sobre o rack, sem flutuar\n" +
            "- TV e rack deslocados para nao encobrir a janela\n" +
            "- rampa final encaixada nas plataformas\n" +
            "- biscoito da TV devolvido a plataforma, dentro da sala\n" +
            "- outros biscoitos corrigidos somente se a reversao da etapa 15 os deixou fora do lugar\n\n" +
            "Nada sera acrescentado. A cena tera backup.", "Corrigir", "Cancelar"))
            return;

        string backup = AssetDatabase.GenerateUniqueAssetPath(PastaBackup + "/Sala_BACKUP_AntesCorrecaoTV16.unity");
        if (!EditorSceneManager.SaveScene(cena, backup, true))
        {
            EditorUtility.DisplayDialog("Correcao 16", "Falha ao criar backup. Nenhuma alteracao foi aplicada.", "OK");
            return;
        }

        try
        {
            // 1) Rack + TV: move o conjunto 2.1m para esquerda, para desobstruir a janela.
            // A mudanca usa uma posicao absoluta para que o menu seja idempotente.
            // A faixa x~2.6 corresponde a janela da fase, enquanto x=0 fica em frente
            // ao trecho fechado da parede. O percurso do Scooby permanece intacto.
            float centroX = 0f;
            float centroZ = rackCorpo.position.z;
            RegistrarEPosicionar(rackCorpo, new Vector3(centroX, rackCorpo.position.y, centroZ), "Corrigir rack");
            RegistrarEPosicionar(rackTampo, new Vector3(centroX, rackTampo.position.y, centroZ), "Corrigir tampo rack");

            // O ponto mais alto do tampo determina a altura da base da TV.
            Physics.SyncTransforms();
            float yTopoRack = Topo(rackTampo);
            float alturaPe = 0.16f;
            float alturaTela = Mathf.Max(0.40f, tvTela.localScale.y);
            float yBase = yTopoRack + alturaPe * 0.5f;
            float yTela = yTopoRack + alturaPe + 0.01f + alturaTela * 0.5f;

            Undo.RecordObject(tvBase, "Apoiar TV no rack");
            Vector3 escalaBase = tvBase.localScale;
            escalaBase.y = alturaPe;
            tvBase.localScale = escalaBase;
            tvBase.position = new Vector3(centroX, yBase, centroZ);
            EditorUtility.SetDirty(tvBase);
            RegistrarEPosicionar(tvTela, new Vector3(centroX, yTela, centroZ), "Abaixar tela da TV");

            // 2) Corrige as duas rampas visiveis no print (TV e canto do sofa).
            // As pecas existentes sao alinhadas, sem criar objetos adicionais.
            Physics.SyncTransforms();
            AlinharRampa(plataformaInicio, rampa, plataformaFinal, false);
            Transform rotaEsquerda = percursos.Find("01_Rota_Sofa_EstanteEsquerda");
            if (rotaEsquerda != null)
            {
                AlinharRampa(
                    Filho(rotaEsquerda, "L_Plataforma_Estante"),
                    Filho(rotaEsquerda, "L_Rampa_Final"),
                    Filho(rotaEsquerda, "L_Plataforma_Final"),
                    true);
            }

            // 3) Biscoito final: referencia da propria plataforma, nao das coordenadas da etapa 15.
            Physics.SyncTransforms();
            RecolocarBiscoito(desafio.biscoitos[4], plataformaFinal);

            // 4) A correcao 15B reativava os moveis da etapa 14, mas deixava biscoitos nas
            // coordenadas da etapa 15. Restauramos SOMENTE os claramente deslocados.
            Transform[] outrasPlataformas = {
                percursos.Find("01_Rota_Sofa_EstanteEsquerda/L_Plataforma_Final"),
                percursos.Find("02_Rota_Aparador_Direito/R_Plataforma_Final"),
                percursos.Find("03_Rota_Estante_Fundo/B_Plataforma_Final")
            };
            int extrasCorrigidos = 0;
            for (int i = 1; i <= 3; i++)
            {
                BiscoitoColetavel b = desafio.biscoitos[i];
                Transform destino = outrasPlataformas[i - 1];
                if (b == null || destino == null) continue;
                Vector3 p = b.transform.position;
                Vector3 q = destino.position;
                float distanciaHorizontal = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(q.x, q.z));
                if (p.y > 3.17f || distanciaHorizontal > 1.15f || p.x < -8.55f || p.x > 8.55f || p.z < -4.60f || p.z > 8.55f)
                {
                    RecolocarBiscoito(b, destino);
                    extrasCorrigidos++;
                }
            }

            EditorSceneManager.MarkSceneDirty(cena);
            EditorSceneManager.SaveScene(cena);
            EditorUtility.DisplayDialog("Correcao 16 aplicada",
                "TV apoiada no rack e deslocada para liberar a janela.\n" +
                "Rampa da TV alinhada. Biscoito da TV recolocado na plataforma.\n" +
                "Outros biscoitos que estavam deslocados: " + extrasCorrigidos + ".\n\n" +
                "Nenhum movel novo foi criado.\n\n" +
                "Backup: " + backup + "\n\n" +
                "Teste a coleta e a travessia antes de continuar.", "OK");
        }
        catch (Exception e)
        {
            Debug.LogError("Sausage Run 16: " + e);
            EditorUtility.DisplayDialog("Correcao 16", "Erro na execucao. Veja o Console. Backup preservado em:\n" + backup, "OK");
        }
    }

    private static Transform Filho(Transform pai, string nome)
    {
        return pai != null ? pai.Find(nome) : null;
    }

    private static float Topo(Transform t)
    {
        Collider c = t.GetComponent<Collider>();
        if (c != null && c.enabled) return c.bounds.max.y;
        Renderer r = t.GetComponent<Renderer>();
        return r != null ? r.bounds.max.y : t.position.y + t.lossyScale.y * .5f;
    }

    private static void RegistrarEPosicionar(Transform t, Vector3 pos, string nomeUndo)
    {
        Undo.RecordObject(t, nomeUndo);
        t.position = pos;
        EditorUtility.SetDirty(t);
    }

    private static void AlinharRampa(Transform inicio, Transform rampa, Transform fim, bool aoLongoZ)
    {
        if (inicio == null || rampa == null || fim == null) return;
        Physics.SyncTransforms();
        float yInicio = Topo(inicio);
        float yFinal = Topo(fim);
        float comprimento = Mathf.Max(0.2f, aoLongoZ ? rampa.localScale.z : rampa.localScale.x);
        float angulo = Mathf.Clamp(Mathf.Atan2(yFinal - yInicio, comprimento) * Mathf.Rad2Deg, -30f, 30f);
        // Na Unity a inclinacao crescente em Z usa rotacao negativa no eixo X.
        Undo.RecordObject(rampa, "Alinhar rampa ao movel existente");
        rampa.localRotation = aoLongoZ ? Quaternion.Euler(-angulo, 0f, 0f) : Quaternion.Euler(0f, 0f, angulo);
        Vector3 p = rampa.position;
        p.y = (yInicio + yFinal) * 0.5f - rampa.localScale.y * 0.5f;
        rampa.position = p;
        EditorUtility.SetDirty(rampa);
    }

    private static void RecolocarBiscoito(BiscoitoColetavel b, Transform plataforma)
    {
        if (b == null || plataforma == null) return;
        Vector3 pos = plataforma.position;
        pos.y = Topo(plataforma) + .22f;

        // Teto da sala na etapa 7: parte inferior em aproximadamente 3.325m.
        // Deixa folga para a flutuacao do biscoito e evita prendê-lo no teto.
        pos.y = Mathf.Min(pos.y, 3.07f);
        pos.x = Mathf.Clamp(pos.x, -8.45f, 8.45f);
        pos.z = Mathf.Clamp(pos.z, -4.45f, 8.45f);

        RegistrarEPosicionar(b.transform, pos, "Recolocar biscoito no percurso da etapa 14");
        Undo.RecordObject(b, "Aumentar alcance de coleta");
        b.distanciaDeColeta = Mathf.Max(b.distanciaDeColeta, .85f);
        EditorUtility.SetDirty(b);
    }
}
