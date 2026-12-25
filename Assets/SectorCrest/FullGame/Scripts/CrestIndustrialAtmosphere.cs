using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    public static partial class CrestMap
    {
        static void BuildAtmosphereV6()
        {
            BuildDressing("DressingAtmosphereV6");
            var asset=Resources.Load<TextAsset>("SectorCrest/Industrial/DressingAtmosphereV6");
            if(!asset)return;
            CrestIndustrialAtmosphere.Pack pack=null;
            try{pack=JsonUtility.FromJson<CrestIndustrialAtmosphere.Pack>(asset.text);}
            catch(Exception e){Debug.LogWarning("Sector Crest atmosphere: "+e.Message);return;}
            if(pack==null||pack.maps==null)return;
            foreach(var map in pack.maps)
            {
                if(map==null||map.id!=MapId||map.steam==null||map.steam.Length==0)continue;
                var go=new GameObject("Local industrial steam V6");
                go.transform.SetParent(geo,false);
                go.AddComponent<CrestIndustrialAtmosphere>().Initialize(map.steam);
                break;
            }
        }
    }

    // Local non-interactive atmosphere. Six persistent slots, each with a hard eight-particle cap.
    // No collision, physics, noise event, damage, gameplay RPC, lights or navmesh effects.
    public sealed class CrestIndustrialAtmosphere : MonoBehaviour
    {
        [Serializable] public sealed class Pack { public Map[] maps; }
        [Serializable] public sealed class Map { public int id; public Source[] steam; }
        [Serializable] public sealed class Source
        { public Vector3 p,dir;public int color,tier;public float size; }

        const int Capacity=6;
        const float Range=34f;
        Source[] sources;
        ParticleSystem[] pool;
        int[] assigned,selected;
        float[] distances;
        float nextScan;
        bool initialized;

        internal void Initialize(Source[] input)
        {
            var material=Resources.Load<Material>("SectorCrest/Industrial/AtmosphereSteamV6");
            if(!material||!material.shader||!material.shader.isSupported)return;
            sources=input;
            pool=new ParticleSystem[Capacity];
            assigned=new int[Capacity];selected=new int[Capacity];distances=new float[Capacity];
            for(int i=0;i<Capacity;i++)
            {
                assigned[i]=-1;selected[i]=-1;
                var go=new GameObject("Steam pooled "+i);
                go.transform.SetParent(transform,false);
                var ps=go.AddComponent<ParticleSystem>();
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.useAutoRandomSeed=false;ps.randomSeed=(uint)(511+31*i);
                var main=ps.main;
                main.loop=true;main.playOnAwake=false;
                main.simulationSpace=ParticleSystemSimulationSpace.World;
                main.maxParticles=8;
                main.startLifetime=new ParticleSystem.MinMaxCurve(1.7f,2.4f);
                main.startSpeed=new ParticleSystem.MinMaxCurve(.25f,.53f);
                main.startRotation=new ParticleSystem.MinMaxCurve(-Mathf.PI,Mathf.PI);
                main.gravityModifier=0f;
                var emission=ps.emission;
                emission.enabled=true;emission.rateOverTime=2.7f;
                var shape=ps.shape;
                shape.enabled=true;shape.shapeType=ParticleSystemShapeType.Cone;
                shape.angle=17f;shape.radius=.055f;
                var velocity=ps.velocityOverLifetime;
                velocity.enabled=true;velocity.space=ParticleSystemSimulationSpace.World;
                velocity.x=new ParticleSystem.MinMaxCurve(-.045f,.045f);
                velocity.y=new ParticleSystem.MinMaxCurve(.19f,.43f);
                velocity.z=new ParticleSystem.MinMaxCurve(-.045f,.045f);
                var size=ps.sizeOverLifetime;
                size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1f,new AnimationCurve(
                    new Keyframe(0,.35f),new Keyframe(.45f,.85f),new Keyframe(1,1.4f)));
                var color=ps.colorOverLifetime;
                var fade=new Gradient();
                fade.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                    new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.72f,.24f),
                        new GradientAlphaKey(.44f,.60f),new GradientAlphaKey(0,1)});
                color.enabled=true;color.color=new ParticleSystem.MinMaxGradient(fade);
                var renderer=ps.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial=material;
                renderer.renderMode=ParticleSystemRenderMode.Billboard;
                renderer.alignment=ParticleSystemRenderSpace.View;renderer.maxParticleSize=.04f;
                renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.receiveShadows=false;
                pool[i]=ps;go.SetActive(false);
            }
            initialized=true;
        }

        bool Retained(int id)
        {for(int i=0;i<Capacity;i++)if(assigned[i]==id)return true;return false;}
        bool Selected(int id)
        {if(id<0)return false;for(int i=0;i<Capacity;i++)if(selected[i]==id)return true;return false;}

        void ClearSlot(int i)
        {
            if(assigned[i]<0)return;
            assigned[i]=-1;var ps=pool[i];
            if(ps){ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);ps.gameObject.SetActive(false);}
        }

        void SetSlot(int i,int id)
        {
            var src=sources[id];var ps=pool[i];
            var forward=src.dir.normalized;if(forward.sqrMagnitude<.5f)forward=Vector3.up;
            ps.transform.SetPositionAndRotation(src.p,Quaternion.LookRotation(forward,
                Mathf.Abs(Vector3.Dot(forward,Vector3.up))>.98f?Vector3.forward:Vector3.up));
            var main=ps.main;
            var col=new Color(((src.color>>16)&255)/255f,((src.color>>8)&255)/255f,(src.color&255)/255f,.66f);
            main.startColor=new ParticleSystem.MinMaxGradient(col);
            main.startSize=new ParticleSystem.MinMaxCurve(.23f*src.size,.50f*src.size);
            assigned[i]=id;
            ps.gameObject.SetActive(true);ps.Play(true);
        }

        void LateUpdate()
        {
            if(!initialized||Time.unscaledTime<nextScan)return;
            nextScan=Time.unscaledTime+.30f;
            var player=CrestPlayer.Local;
            var camera=player&&player.view&&player.view.isActiveAndEnabled?player.view:Camera.main;
            if(!camera){for(int i=0;i<Capacity;i++)ClearSlot(i);return;}
            var eye=camera.transform.position;
            for(int i=0;i<Capacity;i++){ selected[i]=-1;distances[i]=float.MaxValue; }
            for(int j=0;j<sources.Length;j++)
            {
                var src=sources[j];if(src==null||src.size<=0||(eye.y< -1.6f)!=(src.tier<0))continue;
                float d=(src.p-eye).sqrMagnitude;if(d>Range*Range)continue;
                if(Retained(j))d*=.88f;
                for(int i=0;i<Capacity;i++)
                {
                    if(d>=distances[i])continue;
                    for(int k=Capacity-1;k>i;k--){selected[k]=selected[k-1];distances[k]=distances[k-1];}
                    selected[i]=j;distances[i]=d;break;
                }
            }
            for(int i=0;i<Capacity;i++)if(!Selected(assigned[i]))ClearSlot(i);
            for(int i=0;i<Capacity;i++)
            {
                int id=selected[i];if(id<0||Retained(id))continue;
                for(int k=0;k<Capacity;k++)if(assigned[k]<0){SetSlot(k,id);break;}
            }
        }
        void OnDisable(){if(initialized)for(int i=0;i<Capacity;i++)ClearSlot(i);}
    }
}
