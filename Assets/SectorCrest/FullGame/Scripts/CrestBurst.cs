using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    public sealed class CrestBurst:MonoBehaviour
    {
        static CrestBurst instance;
        static AudioClip boom;
        static Shader shader;
        struct Jet {public int id;public Vector3 from,v;public float age,end;}
        readonly List<Jet> jets=new List<Jet>(24);
        readonly System.Random rng=new System.Random(354);
        readonly AudioSource[] voices=new AudioSource[6];
        readonly Light[] flash=new Light[3];
        int sequence;
        ParticleSystem mist,drops;
        Material haze,fluid;
        float R()=> (float)rng.NextDouble();
        Vector3 Scatter()=>new Vector3(R()*2-1,R()*2-1,R()*2-1).normalized;
        public static void Warm()
        {
            if(!boom)boom=Resources.Load<AudioClip>("SectorCrest/FullGame/CrestBlast65");
            if(!shader)shader=Resources.Load<Shader>("SectorCrest/FullGame/CrestSpray65");
        }
        public static void Prepare(){
            if(!CrestMap.Root || (instance && instance.transform.parent==CrestMap.Root.transform))return;
            var go=new GameObject("Crest pooled VFX");go.transform.SetParent(CrestMap.Root.transform,false);instance=go.AddComponent<CrestBurst>();
        }
        public static void Show(int kind,Vector3 at,Vector3 v,int code,float life,float radius)
        {
            if(!CrestMap.Root)return;
            if(!instance || instance.transform.parent!=CrestMap.Root.transform){
                var root=new GameObject("Crest pooled VFX");root.transform.SetParent(CrestMap.Root.transform,false);
                instance=root.AddComponent<CrestBurst>();
            }
            if(kind==1 || kind==181)instance.Blast(at,radius,code==0x9cff22,kind==181);
            if(kind==65){
                instance.jets.Add(new Jet{id=code,from=at,v=v,end=life});
                instance.Spray(at,v,.7f,15);
            }
            if(kind==66){
                instance.jets.RemoveAll(j=>j.id==code);
                instance.Spray(at,-v,1,33);
            }
        }
        void Awake()
        {
            Warm();
            var fallback=shader?shader:Shader.Find("Sprites/Default");
            haze=new Material(fallback);fluid=new Material(fallback);
            if(shader)fluid.SetFloat("_Liquid",1);
            mist=MakeSystem("Smoke and fire",haze,620,false);
            drops=MakeSystem("Directed spray",fluid,1700,true);
            for(int i=0;i<voices.Length;i++){
                var child=new GameObject("Blast sound");child.transform.SetParent(transform,false);
                var a=voices[i]=child.AddComponent<AudioSource>();a.spatialBlend=1;a.rolloffMode=AudioRolloffMode.Linear;
                a.minDistance=5;a.maxDistance=58;a.playOnAwake=false;a.dopplerLevel=0;
                if(i<flash.Length){var light=flash[i]=child.AddComponent<Light>();light.type=LightType.Point;light.shadows=LightShadows.None;light.enabled=false;}
            }
        }
        ParticleSystem MakeSystem(string title,Material mat,int cap,bool stretch)
        {
            var obj=new GameObject(title);obj.transform.SetParent(transform,false);
            var ps=obj.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=ps.main;main.loop=true;main.maxParticles=cap;main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.gravityModifier=stretch?.62f:0;main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            var emission=ps.emission;emission.enabled=false;var shape=ps.shape;shape.enabled=false;
            var col=ps.colorOverLifetime;col.enabled=true;var g=new Gradient();
            g.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
                      new[]{new GradientAlphaKey(1,0),new GradientAlphaKey(.85f,.38f),new GradientAlphaKey(0,1)});
            col.color=g;
            var size=ps.sizeOverLifetime;size.enabled=true;
            size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,stretch?1:.32f,1,stretch?.2f:1.55f));
            var renderer=obj.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=mat;
            renderer.renderMode=stretch?ParticleSystemRenderMode.Stretch:ParticleSystemRenderMode.Billboard;
            renderer.lengthScale=1.6f;renderer.velocityScale=.029f;renderer.maxParticleSize=.82f;
            ps.Play();return ps;
        }
        void Emit(ParticleSystem ps,Vector3 pos,Vector3 speed,Color color,float diameter,float duration)
        {
            var e=new ParticleSystem.EmitParams{position=pos,velocity=speed,startColor=color,startSize=diameter,startLifetime=duration,rotation=ps==mist?R()*360:0};
            ps.Emit(e,1);
        }
        // Preserve the established explosion sound for the new dedicated visual without
        // emitting the old smoke/flash/particles a second time.
        public static void PlayBlastAudio(Vector3 at)
        {
            Prepare();if(!instance || !CrestMap.Root)return;
            instance.BlastAudio(at);instance.sequence++;
        }
        void BlastAudio(Vector3 at)
        {
            var a=voices[sequence%voices.Length];a.transform.position=at;a.pitch=.9f+R()*.17f;
            if(boom){a.clip=boom;a.volume=.82f;a.Play();}
        }
        void Blast(Vector3 at,float radius,bool acid,bool grenade)
        {
            float r=Mathf.Clamp(radius,2.4f,8);
            if(!grenade || !CrestSoundBank.Play("granit_explosion",at,.55f))BlastAudio(at);
            var l=flash[sequence%flash.Length];sequence++;
            l.transform.position=at;l.color=acid?Color.green:new Color(1,.38f,.06f);l.range=r*1.9f;l.intensity=4.5f;l.enabled=true;
            Color hot=acid?new Color(.78f,1,.28f):new Color(1,.91f,.52f);
            Color flame=acid?new Color(.24f,.89f,.04f):new Color(1,.24f,.018f);
            hot.a=.65f;flame.a=.75f;Emit(mist,at,Vector3.up,hot,r*1.1f,.10f);
            for(int i=0;i<22;i++){
                var d=Scatter();d.y=Mathf.Max(-.17f,d.y);
                Emit(mist,at+d*(r*.14f),d*r*(.8f+R()*1.25f),i%3==0?hot:flame,r*(.39f+.55f*R()),.23f+.29f*R());
            }
            for(int i=0;i<14;i++){
                var d=Scatter();d.y=Mathf.Abs(d.y);
                Emit(mist,at+d*r*.28f,d*r*.5f+Vector3.up*1.5f,acid?new Color(.14f,.38f,.04f,.47f):new Color(.12f,.09f,.08f,.58f),r*.65f,.68f+.68f*R());
            }
            for(int i=0;i<72;i++){
                var d=Scatter();d.y=Mathf.Abs(d.y)*.8f;
                Emit(drops,at,d*(5+14*R()),i%2==0?flame:hot,.025f+.07f*R(),.25f+.57f*R());
            }
            for(int i=0;i<36;i++){
                var d=Quaternion.Euler(0,i*10,0)*Vector3.forward;
                Emit(mist,at+d*.35f,d*r*3,new Color(.83f,.65f,.4f,.34f),r*.22f,.33f);
            }
        }
        void Spray(Vector3 pos,Vector3 v,float scale,int count)
        {
            for(int i=0;i<count;i++){
                var dir=Scatter()+Vector3.up*.63f+v.normalized*.65f;
                Emit(drops,pos,dir*(1+R()*4)*scale,new Color(.5f+R()*.34f,.94f,.035f),.045f+R()*.12f,.18f+R()*.36f);
            }
            Emit(mist,pos,Vector3.up*.7f,new Color(.45f,.86f,.03f,.64f),scale*1.4f,.44f);
        }
        static Vector3 Arc(Jet j,float t)=>j.from+j.v*t+Vector3.down*(4.905f*t*t);
        void Update()
        {
            foreach(var l in flash)if(l.enabled){l.intensity*=Mathf.Exp(-23*Time.deltaTime);if(l.intensity<.08f)l.enabled=false;}
            if(Time.deltaTime<=0)return;
            for(int i=jets.Count-1;i>=0;i--){
                var j=jets[i];float t=Mathf.Min(j.end,j.age+Time.deltaTime);
                var start=Arc(j,j.age);var end=Arc(j,t);
                int n=Mathf.Clamp(Mathf.CeilToInt((end-start).magnitude/.09f),1,18);
                for(int k=0;k<n;k++){
                    var pos=Vector3.Lerp(start,end,(k+.5f)/n);
                    var v=j.v+Vector3.down*(9.81f*t);
                    Emit(drops,pos,v*.32f,new Color(.36f,.81f,.018f),.14f+R()*.13f,.19f);
                    Emit(drops,pos+Scatter()*.09f,v*.25f+Scatter()*1.9f,new Color(.77f,1,.095f),.035f+R()*.085f,.18f+R()*.2f);
                }
                if(t>=j.end)jets.RemoveAt(i);else{j.age=t;jets[i]=j;}
            }
        }
        void OnDestroy(){if(haze)Destroy(haze);if(fluid)Destroy(fluid);if(instance==this)instance=null;}
    }
}
