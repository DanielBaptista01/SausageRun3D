using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // Guarda os valores anteriores para reversao do patch, sem tocar na IA.
    [DisallowMultipleComponent]
    public sealed class SRV236RestoreState : MonoBehaviour
    {
        public bool captured;
        public AudioClip previousAmbient;
        public float previousEnter;
        public float previousExit;
        public SRMusicDirectorV23.MusicMode previousMode;
    }
}
