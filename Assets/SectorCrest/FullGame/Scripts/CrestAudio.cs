using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public static class CrestAudio
    {
        static readonly Dictionary<int,AudioClip> generated=new Dictionary<int,AudioClip>();
        public static AudioClip Shot(int index)
        {
            if(index==0){var recorded=Resources.Load<AudioClip>("SectorCrest/IskraV4/IskraShot");return recorded?recorded:Resources.Load<AudioClip>("SectorCrest/FullGame/Audio/weapons/iskra/v611-shot");}
            if(generated.TryGetValue(index,out var clip))return clip;
            const int rate=22050;float length=CrestData.Weapon(index)["type"].S()=="flame"?0.11f:0.18f;int count=Mathf.CeilToInt(length*rate);var data=new float[count];float pitch=CrestData.Weapon(index)["soundPitch"].F(100);var random=new System.Random(index+19);
            for(int i=0;i<count;i++){float t=i/(float)rate;float envelope=Mathf.Exp(-t*28);float noise=(float)(random.NextDouble()*2-1);data[i]=(Mathf.Sin(2*Mathf.PI*pitch*t*(1-t*2))*0.5f+noise*0.4f)*envelope*0.65f;}
            clip=AudioClip.Create("Crest shot "+index,count,1,rate,false);clip.SetData(data,0);generated[index]=clip;return clip;
        }
        public static AudioClip Enemy(string id,string action)
        {
            var clip=Resources.Load<AudioClip>("SectorCrest/FullGame/Audio/enemies/"+id+"/"+action+"-0");
            return clip?clip:Resources.Load<AudioClip>("SectorCrest/FullGame/Audio/enemies/grunt/"+action+"-0");
        }
    }
}
