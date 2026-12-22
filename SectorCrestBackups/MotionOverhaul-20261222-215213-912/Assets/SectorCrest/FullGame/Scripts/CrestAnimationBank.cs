using System;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public sealed class CrestAnimationBank : ScriptableObject
    {
        public const string Resource="SectorCrest/FullGame/AnimationBank";
        [Serializable] public sealed class Slot
        {
            public CrestVisualLibrary.Entry original, candidate;
            public bool useCandidate;
            public string sourceHash, candidateHash, donor;
        }
        public Slot[] slots=Array.Empty<Slot>();
        static CrestAnimationBank bank;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBank(){bank=null;}
        public static CrestVisualLibrary.Entry Resolve(string key)
        {
            if(!key.StartsWith("enemy/",StringComparison.Ordinal))return null;
            if(!bank)bank=Resources.Load<CrestAnimationBank>(Resource);
            if(!bank)return null;
            foreach(var s in bank.slots){
                if(s?.original==null || s.original.key!=key)continue;
                if(s.useCandidate && Usable(s.candidate))return s.candidate;
                if(Usable(s.original))return s.original;
            }
            return null;
        }
        static bool Usable(CrestVisualLibrary.Entry e)
        {
            if(e==null || !e.prefab || e.clips==null)return false;
            foreach(var c in e.clips)if(!c)return false;
            return true;
        }
    }
}
