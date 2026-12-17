using UnityEngine;
namespace SectorCrest
{
    public class ZombieVisual : MonoBehaviour
    {
        public ClipPlayer clips;
        public AudioSource audioSource;
        public AudioClip[] attacks, hits, deaths, ambients;
        ZombieActor actor;
        int sequence=-1;
        byte lastMode=255;
        float ambientAt, hitAt=-100;
        Transform chest;
        void Start()
        {
            actor=GetComponentInParent<ZombieActor>();ambientAt=Time.time+Random.Range(3,8);
            foreach(var bone in clips.animationPlayer.GetComponentsInChildren<Transform>())
                if(bone.name.EndsWith("Spine2")){chest=bone;break;}
        }
        void Update()
        {
            if(!actor || !actor.IsSpawned)return;
            byte mode=actor.Motion.Value;
            if(sequence!=actor.ActionSequence.Value || lastMode!=mode)
            {
                sequence=actor.ActionSequence.Value;lastMode=mode;
                switch(mode)
                {
                    case 0:clips.Play("Sector_Idle",true);break;
                    case 1:clips.Play("Walking",true,1.03f/Mathf.Max(0.5f,Settings.Grunt.speed/2.2f));break;
                    case 2:clips.Play(sequence%2==0?"Attack":"Left_Hook_from_Guard",false,0.8f,true);Sound(attacks);break;
                    case 3:clips.Play("Sector_Idle",true);hitAt=Time.time;Sound(hits);break;
                    case 4:clips.Play("Knock_Down_1",false,0,true);Sound(deaths);break;
                    case 5:clips.Play("Shot_and_Blown_Back",false,0,true);Sound(deaths);break;
                }
            }
            if(mode<2 && Time.time>=ambientAt) { Sound(ambients,0.3f);ambientAt=Time.time+Random.Range(6,12); }
        }
        void LateUpdate()
        {
            if(!actor || !actor.IsSpawned || actor.Health.Value<=0 || !chest)return;
            float phase=(Time.time-hitAt)/0.28f;
            if(phase<0 || phase>=1)return;
            // An additive chest recoil on top of the freshly evaluated baked pose.
            // Attack clips are reserved for the server's melee state (2).
            float bend=Mathf.Sin(phase*Mathf.PI)*-9;
            chest.localRotation=chest.localRotation*Quaternion.Euler(bend,0,bend*0.15f);
        }
        void Sound(AudioClip[] bank,float volume=0.6f)
        { if(audioSource && bank!=null && bank.Length>0)audioSource.PlayOneShot(bank[Random.Range(0,bank.Length)],volume); }
    }
}
