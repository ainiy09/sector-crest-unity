using System;
using System.Collections.Generic;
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
        static CrestVisualLibrary overhaul;static bool overhaulSearched;
        static readonly Dictionary<string,CrestVisualLibrary.Entry> authoredEntries=new Dictionary<string,CrestVisualLibrary.Entry>();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBank(){bank=null;overhaul=null;overhaulSearched=false;authoredEntries.Clear();}
        public static CrestVisualLibrary.Entry Overhaul(string key)
        {
            if(!overhaulSearched){
                overhaul=Resources.Load<CrestVisualLibrary>("SectorCrest/FullGame/MotionOverhaul");overhaulSearched=true;
                if(overhaul && overhaul.entries!=null)foreach(var e in overhaul.entries)if(Usable(e))authoredEntries[e.key]=e;
            }
            return authoredEntries.TryGetValue(key,out var entry)?entry:null;
        }
        public static CrestVisualLibrary.Entry Resolve(string key)
        {
            if(!key.StartsWith("enemy/",StringComparison.Ordinal))return null;
            var authored=Overhaul(key);if(authored!=null)return authored;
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
