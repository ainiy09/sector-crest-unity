using UnityEngine;
namespace SectorCrest
{
    public class IskraView : MonoBehaviour
    {
        public ClipPlayer clips;
        public AudioSource audioSource;
        public AudioClip shot, magOut, magIn, boltBack, boltRelease;
        public Transform muzzle;
        public Light flash;
        PlayerActor owner;
        float fireUntil,drawUntil,reloadStart;
        bool reloading, emptyReload;
        int cue;
        void Start() { owner=GetComponentInParent<PlayerActor>();drawUntil=Time.time+0.32f; }
        public void Fire(bool lastRound)
        {
            fireUntil=Time.time+0.14f;
            clips.Play(lastRound?"FireEmpty":"Fire",false,0.14f,true);
            if(audioSource && shot)audioSource.PlayOneShot(shot,0.7f);
            if(flash) {flash.enabled=true;CancelInvoke(nameof(EndFlash));Invoke(nameof(EndFlash),0.045f);}
        }
        void EndFlash() { if(flash)flash.enabled=false; }
        public void ResetView()
        { reloading=false;fireUntil=0;drawUntil=Time.time+0.32f;cue=0;if(audioSource)audioSource.Stop(); }
        void Update()
        {
            if(!owner || !owner.IsSpawned) return;
            if(owner.Health.Value<=0) { if(audioSource)audioSource.Stop();return; }
            if(owner.Reloading.Value && !reloading)
            {
                reloading=true;emptyReload=owner.Ammo.Value==0;reloadStart=Time.time;cue=0;
                clips.Play(emptyReload?"ReloadEmpty":"Reload",false,Settings.Iskra.reloadSeconds,true);
            }
            if(reloading)
            {
                float p=(Time.time-reloadStart)/Mathf.Max(0.01f,Settings.Iskra.reloadSeconds);
                float[] times={0.13f,0.76f,0.82f,0.90f};
                AudioClip[] sounds={magOut,magIn,boltBack,boltRelease};
                for(int i=0;i<4;i++)
                { if((cue&(1<<i))!=0 || p<times[i])continue;cue|=1<<i;if(i<2 || emptyReload)if(sounds[i])audioSource.PlayOneShot(sounds[i],0.65f); }
                if(owner.Reloading.Value)return;
                reloading=false;
            }
            if(Time.time<fireUntil)return;
            if(Time.time<drawUntil) {clips.Sample("Draw",1-(drawUntil-Time.time)/0.32f);return;}
            if(owner.Ammo.Value==0)clips.Sample("FireEmpty",1);else clips.Sample("Idle",0);
        }
    }
}
