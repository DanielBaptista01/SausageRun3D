using System;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Menu V40: corrige APENAS o botao JOGAR do Menu V24.
// Nao depende de SceneAsset (UnityEditor) dentro do executavel.
[DefaultExecutionOrder(30000)]
[DisallowMultipleComponent]
public sealed class SRMenuPlayFixV40 : MonoBehaviour
{
    [SerializeField] private string gameplayScenePath = "";
    [SerializeField] private bool repairDisabledPlayButton = true;
    [SerializeField] private bool replaceOnlyPlayClickEvent = true;

    private Button playButton;
    private float nextScan;
    private bool sceneErrorLogged;
    private bool buttonErrorLogged;
    private bool loading;

    // Usado pelo instalador. Define o caminho completo de um SceneAsset do projeto.
    public void Configure(string gameSceneAssetPath)
    {
        gameplayScenePath = gameSceneAssetPath;
    }

    private void Start()
    {
        TryConnect();
    }

    private void LateUpdate()
    {
        if (loading) return;
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.4f;
            if (!playButton || !playButton.gameObject.activeInHierarchy) TryConnect();
        }

        // O Menu V24 desabilita JOGAR quando sua antiga referencia de cena nao esta atribuida.
        // V40 tem uma referencia serializada de caminho que FUNCIONA no Windows Player.
        if (repairDisabledPlayButton && playButton && !playButton.interactable && TryGetBuildIndex(out _))
            playButton.interactable = true;
    }

    private bool TryGetBuildIndex(out int buildIndex)
    {
        buildIndex = -1;
        string target = (gameplayScenePath ?? "").Replace('\\', '/').Trim();
        if (target.Length == 0) return false;
        string targetWithoutExtension = target.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
            ? target.Substring(0, target.Length - 6) : target;
        for (int i = 0; i < SceneManager.sceneCountInBuildSettings; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i).Replace('\\', '/');
            string stripped = path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)
                ? path.Substring(0, path.Length - 6) : path;
            if (string.Equals(stripped, targetWithoutExtension, StringComparison.OrdinalIgnoreCase))
            {
                buildIndex = i;
                return true;
            }
        }
        return false;
    }

    private void TryConnect()
    {
        if (!TryGetBuildIndex(out _))
        {
            if (!sceneErrorLogged)
            {
                sceneErrorLogged = true;
                Debug.LogError("[SR Menu V40] A cena jogavel '" + gameplayScenePath +
                    "' nao esta habilitada na Scene List do Build Profiles. " +
                    "Reabra o instalador V40 e selecione a cena do jogo.", this);
            }
            return;
        }

        // Os botoes do Menu V24 sao criados em runtime, portanto procuramos por nome/texto
        // apenas no Scene atual, inclusive apos o Start do controlador original.
        Button selected = null;
        int best = 0;
        Button[] buttons = FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < buttons.Length; i++)
        {
            Button candidate = buttons[i];
            if (!candidate || candidate.gameObject.scene != gameObject.scene) continue;
            int score = ScorePlayButton(candidate);
            if (candidate.gameObject.activeInHierarchy && score > 0) score += 5;
            if (score > best) { best = score; selected = candidate; }
        }
        if (!selected)
        {
            if (!buttonErrorLogged && Time.unscaledTime > 4f)
            {
                buttonErrorLogged = true;
                Debug.LogWarning("[SR Menu V40] Nao foi encontrado um UnityEngine.UI.Button com nome/texto JOGAR. " +
                    "Verifique se o Menu V24 foi criado e se existe um EventSystem ativo.", this);
            }
            return;
        }
        if (playButton == selected) return;
        playButton = selected;
        if (replaceOnlyPlayClickEvent)
        {
            // Substitui o callback quebrado SOMENTE de JOGAR, nao os dos outros botoes.
            // Isso evita que V24 tente acessar uma SceneAsset que nao existe no Player.
            playButton.onClick = new Button.ButtonClickedEvent();
        }
        playButton.onClick.AddListener(LaunchGame);
        if (repairDisabledPlayButton) playButton.interactable = true;
        Graphic graphic = playButton.targetGraphic;
        if (graphic) graphic.raycastTarget = true;
        Debug.Log("[SR Menu V40] JOGAR conectado: " + playButton.name +
            " -> " + gameplayScenePath, playButton);
    }

    private static int ScorePlayButton(Button b)
    {
        int score = 0;
        string name = Normalize(b.name);
        if (name == "JOGAR" || name == "BTN_JOGAR" || name == "BUTTON_JOGAR") score = 200;
        else if (name.Contains("JOGAR")) score = 130;
        else if (name == "PLAY" || name.Contains("PLAYBUTTON")) score = 80;

        Text[] texts = b.GetComponentsInChildren<Text>(true);
        for (int i = 0; i < texts.Length; i++)
        {
            string label = Normalize(texts[i].text);
            if (label == "JOGAR") score = Math.Max(score, 250);
            else if (label.Contains("JOGAR")) score = Math.Max(score, 140);
        }
        // Suporte ao TextMeshPro sem exigir dependencia de assembly no pacote.
        Component[] components = b.GetComponentsInChildren<Component>(true);
        for (int i = 0; i < components.Length; i++)
        {
            Component c = components[i];
            if (!c) continue;
            Type type = c.GetType();
            if (!type.Name.Contains("TextMeshPro")) continue;
            PropertyInfo prop = type.GetProperty("text", BindingFlags.Public | BindingFlags.Instance);
            if (prop == null || prop.PropertyType != typeof(string)) continue;
            try
            {
                string label = Normalize((string)prop.GetValue(c, null));
                if (label == "JOGAR") score = Math.Max(score, 250);
            }
            catch (Exception) { /* ignorar componente não compatível */ }
        }
        return score;
    }

    private static string Normalize(string value)
    {
        if (string.IsNullOrEmpty(value)) return "";
        string normalized = value.Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD);
        StringBuilder sb = new StringBuilder(normalized.Length);
        foreach (char ch in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(ch);
        return sb.ToString();
    }

    private void LaunchGame()
    {
        if (loading) return;
        if (!TryGetBuildIndex(out int index))
        {
            Debug.LogError("[SR Menu V40] Cena do jogo ausente na Scene List: " + gameplayScenePath, this);
            return;
        }
        loading = true;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Debug.Log("[SR Menu V40] Abrindo jogo: " + SceneUtility.GetScenePathByBuildIndex(index), this);
        // O indice e resolvido da lista REAL embutida no executavel.
        SceneManager.LoadScene(index, LoadSceneMode.Single);
    }
}
