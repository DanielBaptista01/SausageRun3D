using UnityEngine;

namespace SausageRun3D.InGameV27
{
    /// <summary>
    /// Funções públicas que podem ser ligadas por UnityEvents/scripts de gameplay.
    /// Nenhuma função executa interações: só mostra o resultado na HUD.
    /// </summary>
    public sealed class SRHUDV27EventRelay : MonoBehaviour
    {
        public void ShowEatOrDrink() { Show("G", "Comer / Beber"); }
        public void ShowGrab() { Show("G", "Agarrar"); }
        public void ShowDrag() { Show("G", "Arrastar objeto"); }
        public void ShowEnterChest() { Show("G", "Entrar no baú"); }
        public void ShowExitChest() { Show("G", "Sair do baú"); }
        public void ShowOpenLid() { Show("G", "Abrir tampa"); }
        public void ShowCloseLid() { Show("G", "Fechar tampa"); }
        public void ShowCollectCookie() { Show("G", "Coletar biscoito"); }
        public void ShowPickBall() { Show("G", "Pegar bolinha"); }
        public void ShowInteraction(string action) { Show("G", action); }
        public void HideInteraction() { if (SRHUDV27.Instance) SRHUDV27.Instance.HidePrompt(this); }

        public void CookieCollected()
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.ShowNotification("Biscoito encontrado!");
        }
        public void BallCollected()
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.ShowNotification("Bolinha recuperada!");
        }
        public void FullHealthRestored()
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.ShowNotification("Energia recuperada!");
        }
        public void Win()
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.ShowNotification("Missão cumprida!", 4f);
        }
        public void Lose()
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.ShowNotification("Maria encontrou o Scooby!", 3f);
        }
        public void PublishHearts(int value, int maximum)
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.SetHealth(value, maximum);
        }
        public void PublishCookies(int value, int maximum)
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.SetBiscuits(value, maximum);
        }
        public void PublishBall(bool unlocked, bool carrying)
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.SetBallState(unlocked, carrying);
        }
        private void Show(string key, string action)
        {
            if (SRHUDV27.Instance) SRHUDV27.Instance.ShowPersistentPrompt(this, key, action, 100);
        }
    }
}
