using UnityEngine;

namespace SausageRun3D.AudioV23
{
    // Attach to Animator GameObject: Animation Events are sent to this GO, not its parent.
    // This relay forwards events to the root character without touching animation clips.
    [DisallowMultipleComponent]
    public sealed class SRAudioEventRelayV23 : MonoBehaviour
    {
        public SRCharacterAudioV23 audioActor;
        public SRMusicDirectorV23 music;
        private SRCharacterAudioV23 Actor
        {
            get
            {
                if (!audioActor) audioActor = GetComponentInParent<SRCharacterAudioV23>();
                return audioActor;
            }
        }
        public void SFX_Jump() { if (Actor) Actor.ActionJump(); }
        public void SFX_Land() { if (Actor) Actor.ActionLand(); }
        public void SFX_Crouch() { if (Actor) Actor.ActionCrouch(); }
        public void SFX_Bite() { if (Actor) Actor.ActionBite(); }
        public void SFX_Hang() { if (Actor) Actor.ActionHang(); }
        public void SFX_Bark() { if (Actor) Actor.ActionBark(); }
        public void SFX_Growl() { if (Actor) Actor.PlayGrowl(); }
        public void SFX_Sniff() { if (Actor) Actor.ActionSniff(); }
        public void SFX_Pant() { if (Actor) Actor.ActionPant(); }
        public void SFX_Alert() { if (Actor) Actor.ActionAlert(); }
        public void SFX_Search() { if (Actor) Actor.ActionSearch(); }
        public void SFX_Catch() { if (Actor) Actor.ActionCatch(); }
        public void SFX_ChildVoice() { if (Actor) Actor.PlayVoice(); }
        public void SFX_ChildGiggle() { if (Actor) Actor.PlayGiggle(); }
        public void MUSIC_StartChase() { if (music) music.OnMariaChaseStarted(); }
        public void MUSIC_StartInspect() { if (music) music.OnMariaInvestigationStarted(); }
        public void MUSIC_ReturnAmbient() { if (music) music.OnMariaCalmedDown(); }
    }
}
