using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // Convenient one-line hooks for original gameplay scripts.
    // Call only AFTER confirming an actual successful action in gameplay.
    public static class SRAudioSignalsV237
    {
        private static SRGameplayAudioDirectorV237 Director
        { get { return Object.FindFirstObjectByType<SRGameplayAudioDirectorV237>(); } }
        public static void CookieCollected() { var d = Director; if (d) d.OnCookieCollected(); }
        public static void BallPickedUp() { var d = Director; if (d) d.OnBallPickedUp(); }
        public static void BallDeliveredToHouse() { var d = Director; if (d) d.OnBallDeliveredToHouse(); }
        public static void CaughtByMaria() { var d = Director; if (d) d.OnCaughtByMaria(); }
        public static void PlayerRespawned() { var d = Director; if (d) d.OnPlayerRespawned(); }
        public static void JumpEffort() { var d = Director; if (d) d.OnJumpEffort(); }
        public static void HangingMove() { var d = Director; if (d) d.OnHangingMoveEffort(); }
        public static void HangingStopped() { var d = Director; if (d) d.OnHangingEnded(); }
        public static void ChestOpened(Transform chest) { var d = Director; if (d) d.OnChestLidOpened(chest); }
        public static void ChestClosed(Transform chest) { var d = Director; if (d) d.OnChestLidClosed(chest); }
        public static void EnteredChest(Transform chest)
        {
            var d = Director;
            var c = chest ? chest.GetComponentInParent<SRChestAudioV237>() : null;
            if (d && c) d.OnEnterChest(c);
        }
        public static void ExitedChest(Transform chest)
        {
            var d = Director;
            var c = chest ? chest.GetComponentInParent<SRChestAudioV237>() : null;
            if (d && c) d.OnExitChest(c);
        }
    }
}
