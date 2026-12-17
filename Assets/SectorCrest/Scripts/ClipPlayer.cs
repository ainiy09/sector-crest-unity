using UnityEngine;
namespace SectorCrest
{
    // Clips imported as Legacy because these GLBs contain arbitrary bone/object rigs.
    // This preserves the source animations without requiring a Humanoid avatar.
    public class ClipPlayer : MonoBehaviour
    {
        public Animation animationPlayer;
        public AnimationClip[] clips;
        string current;
        void Awake()
        {
            foreach(var clip in clips) if(clip) animationPlayer.AddClip(clip,clip.name);
            animationPlayer.playAutomatically=false;
        }
        public bool Has(string clip) => animationPlayer && animationPlayer[clip]!=null;
        public void Play(string clip, bool loop=false, float seconds=0, bool restart=false)
        {
            if(!Has(clip) || current==clip && !restart) return;
            current=clip; var state=animationPlayer[clip];
            state.wrapMode=loop?WrapMode.Loop:WrapMode.ClampForever;
            state.speed=seconds>0?state.length/seconds:1;
            if(restart) { animationPlayer.Stop(); state.time=0; }
            animationPlayer.CrossFade(clip,0.10f);
        }
        public void Sample(string clip,float normalized)
        {
            if(!Has(clip)) return;
            current=clip;animationPlayer.Stop();var s=animationPlayer[clip];
            s.enabled=true;s.weight=1;s.speed=0;s.normalizedTime=Mathf.Clamp01(normalized);
            animationPlayer.Sample();s.enabled=false;
        }
    }
}
