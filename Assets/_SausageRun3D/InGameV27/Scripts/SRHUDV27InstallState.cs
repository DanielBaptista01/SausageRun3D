using System.Collections.Generic;
using UnityEngine;

namespace SausageRun3D.InGameV27
{
    /// <summary>Registrado pelo instalador para reversão de componentes de HUD antigos.</summary>
    [AddComponentMenu("")]
    public sealed class SRHUDV27InstallState : MonoBehaviour
    {
        public List<MonoBehaviour> legacyHudDisabled = new List<MonoBehaviour>();
    }
}
