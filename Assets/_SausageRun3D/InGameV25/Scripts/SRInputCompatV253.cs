using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace SausageRun3D.InGameV25
{
    /// <summary>
    /// Mapeia as teclas serializadas como KeyCode para o sistema de entrada ativo.
    /// Evita acessar UnityEngine.Input quando o projeto usa somente o Input System novo.
    /// </summary>
    public static class SRInputCompatV253
    {
        public static bool WasPressedThisFrame(KeyCode keyCode)
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null) return false;

            switch (keyCode)
            {
                case KeyCode.Escape: return keyboard.escapeKey.wasPressedThisFrame;
                case KeyCode.G: return keyboard.gKey.wasPressedThisFrame;
                case KeyCode.C: return keyboard.cKey.wasPressedThisFrame;
                case KeyCode.Space: return keyboard.spaceKey.wasPressedThisFrame;
                case KeyCode.LeftControl: return keyboard.leftCtrlKey.wasPressedThisFrame;
                case KeyCode.RightControl: return keyboard.rightCtrlKey.wasPressedThisFrame;
                case KeyCode.W: return keyboard.wKey.wasPressedThisFrame;
                case KeyCode.A: return keyboard.aKey.wasPressedThisFrame;
                case KeyCode.S: return keyboard.sKey.wasPressedThisFrame;
                case KeyCode.D: return keyboard.dKey.wasPressedThisFrame;
                default:
                    Key mapped;
                    if (System.Enum.TryParse(keyCode.ToString(), true, out mapped) && mapped != Key.None)
                    {
                        var control = keyboard[mapped];
                        return control != null && control.wasPressedThisFrame;
                    }
                    return false;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(keyCode);
#else
            return false;
#endif
        }
    }
}
