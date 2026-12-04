using UnityEngine;
using UnityEngine.SceneManagement;

namespace SausageRun3D.MenuV24
{
    /// <summary>Chamada opcional, para um botao "Voltar ao menu" no jogo.</summary>
    public static class SRMenuV24Bridge
    {
        public const string MenuScene = "Assets/_SausageRun3D/MenuV24/Scenes/SR_MenuPrincipal_V24.unity";
        public static bool CanOpenMenu { get { return Application.CanStreamedLevelBeLoaded(MenuScene); } }
        public static void OpenMainMenu()
        {
            if (!CanOpenMenu)
            {
                Debug.LogWarning("[Menu V24] Adicione a cena do menu ao Build Profiles antes de chamar OpenMainMenu().");
                return;
            }
            Time.timeScale = 1f;
            SceneManager.LoadSceneAsync(MenuScene, LoadSceneMode.Single);
        }
    }
}
