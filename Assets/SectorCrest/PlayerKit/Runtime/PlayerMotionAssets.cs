using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.PlayerKit
{
    public sealed class PlayerMotionAssets : ScriptableObject
    {
        public GameObject model;
        public AnimationClip[] clips=Array.Empty<AnimationClip>();
        public TextAsset hitboxes;
        public string animationRootPath="";
        public float modelHeight=1.83f;
        public string sourceSignature="";
        public const string ResourceKey="SectorCrest/PlayerKit/PlayerMotionAssets";
        Dictionary<string,AnimationClip> byName;
        public static PlayerMotionAssets Load()=>Resources.Load<PlayerMotionAssets>(ResourceKey);
        public AnimationClip Find(string name)
        {
            if(string.IsNullOrEmpty(name))return null;
            if(byName==null){byName=new Dictionary<string,AnimationClip>(StringComparer.Ordinal);foreach(var c in clips)if(c)byName[c.name]=c;}
            if(!name.StartsWith("SC_Player_",StringComparison.Ordinal))name="SC_Player_"+name;
            return byName.TryGetValue(name,out var clip)?clip:null;
        }
        public float Length(string name){var c=Find(name);return c?c.length:.2f;}
        [Serializable] public sealed class StrideEntry {public string clip;public float distance,stance;}
        [Serializable] sealed class StrideTable {public StrideEntry[] strides;}
        static Dictionary<string,float> strides,stances;
        public float Stance(string name){Stride(name);return stances.TryGetValue(name,out float f)?f:.5f;}
        public float Stride(string name)
        {
            if(strides==null)
            {
                strides=new Dictionary<string,float>(StringComparer.Ordinal);stances=new Dictionary<string,float>(StringComparer.Ordinal);
                var t=Resources.Load<TextAsset>("SectorCrest/PlayerKit/StrideTable");
                if(t)try{var table=JsonUtility.FromJson<StrideTable>(t.text);if(table?.strides!=null)foreach(var e in table.strides)if(e!=null&&e.distance>.1f&&float.IsFinite(e.distance)){strides[e.clip]=e.distance;stances[e.clip]=Mathf.Clamp(e.stance,.3f,.8f);}}catch(Exception){}
            }
            if(strides.TryGetValue(name,out float m))return m;
            return Length(name)*(name=="Sprint"?6.4f:name.StartsWith("Run")?4.6f:name.StartsWith("Crouch")?1.7f:2.2f);
        }
    }
}
