using UnityEngine;
namespace SectorCrest.FullGame {
    internal static class CrestRoster {
        public static int Slot(string id)=>id=="crusher"?8:id=="phantom"?10:id=="oracle"?11:id=="titan"?12:0;
        public static CrestVisualLibrary.Entry Entry(int slot){
            if(slot<1)return null;
            var bank=CrestReinforcements.Bank;
            if(!bank || bank.entries==null || slot>bank.entries.Length)return null;
            var e=bank.entries[slot-1];
            return Valid(e)?e:null;
        }
        static bool Valid(CrestVisualLibrary.Entry e)=>e!=null && e.prefab && !string.IsNullOrEmpty(e.source) &&
            e.source.EndsWith(".glb",System.StringComparison.OrdinalIgnoreCase) && e.prefab.GetComponentInChildren<Renderer>(true);
        public static int Next(int current,int dir){
            var ids=CrestData.MobIds;
            for(int j=1;j<=ids.Length;j++){
                int k=(current+dir*j+ids.Length)%ids.Length;
                if(Has(ids[k]))return k;
            }
            return current;
        }
        static bool Model(string key){
            var e=CrestAnimationBank.Resolve(key)??(CrestVisualLibrary.Current?CrestVisualLibrary.Current.Find(key):null);
            return Valid(e);
        }
        public static bool Has(string id){
            if(!CrestVisualLibrary.Current)return false;
            if(id=="hook")return Entry(5)!=null;
            if(id=="drummer")return Entry(6)!=null || Entry(7)!=null;
            if(id=="venom" && !Model("enemy/venom-phase-2"))return false;
            if(id=="phantom" && Entry(9)==null)return false;
            int slot=Slot(id);
            return slot>0?Entry(slot)!=null:Model("enemy/"+id);
        }
        public static bool Voice(AudioClip c){
            if(!c)return true;
            var n=c.name.ToLowerInvariant();
            return n.Contains("zombie-growls") || n.Contains("zombie_atack") || n.Contains("zombie_attack") || n.Contains("звуки зомби") || n.Contains("атака зомби");
        }
        static AudioClip[] attacks; static float nextAttack;
        static AudioClip[] calls;
        static int previous=-1;
        static float next;
        public static AudioClip Attack{
            get{
                if(Time.time<nextAttack)return null;
                if(attacks==null)attacks=System.Array.FindAll(Resources.LoadAll<AudioClip>("CrestVoices"),c=>c.name.StartsWith("attack"));
                nextAttack=Time.time+.22f;
                return attacks.Length==0?null:attacks[Random.Range(0,attacks.Length)];
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){nextAttack=next=0;calls=attacks=null;previous=-1;}
        public static void Growl(AudioSource speaker){
            if(Time.time<next || speaker.isPlaying || (CrestPlayer.Local && (speaker.transform.position-CrestPlayer.Local.transform.position).sqrMagnitude>400))return;
            if(calls==null)calls=System.Array.FindAll(Resources.LoadAll<AudioClip>("CrestVoices"),c=>c.name.StartsWith("growl"));
            if(calls.Length==0)return;
            int i=Random.Range(0,calls.Length);
            if(i==previous)i=(i+1)%calls.Length;
            previous=i;next=Time.time+.62f;speaker.PlayOneShot(calls[i],.44f);
        }
    }
}
