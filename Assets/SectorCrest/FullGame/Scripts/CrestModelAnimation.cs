using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
namespace SectorCrest.FullGame
{
    // One animation driver per imported hierarchy; works without Animator Controllers.
    public class CrestModelAnimation : MonoBehaviour
    {
        AnimationClip[] clips=Array.Empty<AnimationClip>();Animation legacy;Animator animator;
        PlayableGraph graph;AnimationMixerPlayable mixer;AnimationClipPlayable current,previous;
        string playing;bool looping;float elapsed,length,speed,blend;
        float evaluationInterval,evaluationElapsed;
        bool natural,keptCycle;Transform[] poseNodes;Vector3[] fadeP,fadeS;Quaternion[] fadeR;
        float naturalFade=1,naturalDuration=.22f;
        public bool KeptCycleOnPlay=>keptCycle;
        // Opt-in from enemy presentation only. Other users of this player (weapon previews etc.) keep their old playback.
        public void EnableNaturalTransitions()
        {
            natural=true;
            var all=GetComponentsInChildren<Transform>(true);
            poseNodes=Array.FindAll(all,t=>t && t!=transform);
            fadeP=new Vector3[poseNodes.Length];fadeS=new Vector3[poseNodes.Length];fadeR=new Quaternion[poseNodes.Length];
        }
        static bool Gait(string value)
        {
            if(string.IsNullOrEmpty(value))return false;
            string n=Normal(value);
            // Preserve phase between compatible movement cycles, not idle, attacks or traversal actions.
            if(n.Contains("attack")||n.Contains("lunge")||n.Contains("charge")||n.Contains("jump")||n.Contains("fall")||
                n.Contains("cast")||n.Contains("hit")&&!n.Contains("hurtwalk")||n.Contains("climb")||n.Contains("ladder")||
                n.Contains("melee")||n.Contains("slam")||n.Contains("idle")||n.Contains("death"))return false;
            return n.Contains("walk")||n.Contains("run")||n.Contains("move")||n.Contains("crawl")||n.Contains("flight")||n.Contains("fly")||n.Contains("hover");
        }
        static bool Locomotion(string value)=>Gait(value)||!string.IsNullOrEmpty(value)&&Normal(value).Contains("idle");
        // A short entry blend makes attacks start from the actually rendered pose,
        // but must finish strictly before the first normal contact/telegraph phase.
        static bool SoftAction(string value)
        {
            if(string.IsNullOrEmpty(value))return false;
            string n=Normal(value);
            if(n.Contains("death")||n.Contains("dying")||n.Contains("phase")||n.Contains("transition")||
                n.Contains("hookrelease")||n.Contains("hookpull")||n.Contains("hookrecover")||
                n.Contains("relaycast")||n.Contains("relaypulse")||n.Contains("relaydualpulse")||
                n.Contains("laycocoon")||n.Contains("multispawn")||n.Contains("hatch"))return false;
            return n.Contains("melee")||n.Contains("bite")||n.Contains("slam")||n.Contains("cast")||
                n.Contains("scream")||n.Contains("hit")||n.Contains("hurt")||n.Contains("lunge")||
                n.Contains("jump")||n.Contains("vault")||n.Contains("climb")||n.Contains("ladder")||
                n.Contains("fuse")||n.Contains("charge")||n.Contains("reveal")||n.Contains("hookwindup")||
                n.Contains("pull")||n.Contains("push")||n.Contains("field")||n.Contains("clearance");
        }
        static bool ImmediateSocketOrSpawn(string value)
        {
            if(string.IsNullOrEmpty(value))return false;string n=Normal(value);
            return n.Contains("hookrelease")||n.Contains("hookpull")||n.Contains("relaypulse")||
                n.Contains("relaydualpulse")||n.Contains("laycocoon")||n.Contains("multispawn");
        }
        void CaptureFade()
        {
            if(poseNodes==null)return;
            for(int i=0;i<poseNodes.Length;i++)if(poseNodes[i])
            {var t=poseNodes[i];fadeP[i]=t.localPosition;fadeR[i]=t.localRotation;fadeS[i]=t.localScale;}
        }
        void ApplyNaturalFade(float delta)
        {
            if(!natural||naturalFade>=1||poseNodes==null)return;
            naturalFade=Mathf.Min(1,naturalFade+Mathf.Max(0,delta)/naturalDuration);
            float k=Mathf.SmoothStep(0,1,naturalFade);
            for(int i=0;i<poseNodes.Length;i++)if(poseNodes[i])
            {
                var t=poseNodes[i];t.localPosition=Vector3.Lerp(fadeP[i],t.localPosition,k);
                t.localRotation=Quaternion.Slerp(fadeR[i],t.localRotation,k);
                t.localScale=Vector3.Lerp(fadeS[i],t.localScale,k);
            }
        }
        public string Playing=>playing; public bool Finished=>playing!=null && !looping && elapsed>=length;
        public float CurrentLength=>length;
        public float NormalizedPhase=>length>.001f?(looping?Mathf.Repeat(elapsed/length,1):Mathf.Clamp01(elapsed/length)):0;
        public string Exact(string name){if(string.IsNullOrEmpty(name))return null;foreach(var clip in clips)if(clip && Normal(clip.name)==Normal(name))return clip.name;return null;}
        public float ClipLength(string name,float fallback=0){var c=Array.Find(clips,x=>x && x.name==name);return c?c.length:fallback;}
        public void SetEvaluationInterval(float interval){evaluationInterval=Mathf.Clamp(interval,0,.05f);}
        public void SeekRealTime(float seconds)
        {
            if(playing==null)return;elapsed=Mathf.Max(0,seconds*speed);if(!looping)elapsed=Mathf.Min(elapsed,length);
            // Late snapshots may already be at a contact frame; never drag an entry fade past the server age.
            if(natural&&!looping&&naturalFade<1)naturalFade=Mathf.Max(naturalFade,Mathf.Clamp01(seconds/naturalDuration));
            evaluationElapsed=evaluationInterval;
        }
        public bool Available=>clips.Length>0;
        public void Bind(AnimationClip[] source)
        {
            clips=source??Array.Empty<AnimationClip>();
            foreach(var clip in clips)if(clip && clip.legacy){legacy=GetComponentInChildren<Animation>(true)??gameObject.AddComponent<Animation>();legacy.enabled=true;legacy.playAutomatically=false;break;}
            if(!legacy && clips.Length>0)
            {
                animator=GetComponentInChildren<Animator>(true)??gameObject.AddComponent<Animator>();animator.enabled=true;animator.runtimeAnimatorController=null;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
                graph=PlayableGraph.Create("Crest model "+name);graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);mixer=AnimationMixerPlayable.Create(graph,2);
                AnimationPlayableOutput.Create(graph,"Model",animator).SetSourcePlayable(mixer);graph.Play();
            }
        }
        static string Normal(string text)=>text.ToLowerInvariant().Replace("_","").Replace(" ","").Replace("-","");
        public string Match(params string[] names)
        {
            foreach(var name in names)if(!string.IsNullOrEmpty(name))foreach(var clip in clips)if(clip && Normal(clip.name)==Normal(name))return clip.name;
            foreach(var name in names)if(!string.IsNullOrEmpty(name))foreach(var clip in clips)if(clip && Normal(clip.name).Contains(Normal(name)))return clip.name;
            return null;
        }
        public bool Play(string name,bool loop,float seconds=0,bool restart=false)
        {
            keptCycle=false;
            if(string.IsNullOrEmpty(name))return false;
            if(playing==name && looping==loop && !restart)
            {
                if(!natural||!loop||seconds>0)speed=seconds>0?length/seconds:1;
                return true;
            }
            AnimationClip clip=Array.Find(clips,c=>c && c.name==name);if(!clip)return false;
            string from=playing;float fromPhase=NormalizedPhase,fromSpeed=speed;
            keptCycle=natural&&looping&&loop&&Gait(from)&&Gait(name);
            bool fadeLocomotion=natural&&from!=null&&loop&&Locomotion(name);
            float realLength=seconds>0?seconds:clip.length;
            bool fadeAction=natural&&from!=null&&!loop&&realLength>=.22f&&SoftAction(name);
            bool manualFade=fadeLocomotion||fadeAction;
            if(manualFade)
            {
                CaptureFade();naturalFade=0;
                // Do not change playback time or subsequent event phases. Maximum 12% of the actual action,
                // bounded to 80 ms. Short actions that would have no readable lead-in are left alone.
                naturalDuration=fadeLocomotion?(keptCycle?.20f:.24f):Mathf.Clamp(realLength*.12f,.025f,.08f);
            }
            else naturalFade=1;
            playing=name;looping=loop;evaluationElapsed=evaluationInterval;length=Mathf.Max(.001f,clip.length);
            elapsed=keptCycle?fromPhase*length:0;
            speed=seconds>0?length/seconds:keptCycle?Mathf.Clamp(fromSpeed,.15f,2.4f):1;
            // When using sampled transform fade there must not be a second mixer fade when it finishes.
            // Instant chain/module deployment uses the current exact clip, not a stale pose.
            blend=manualFade||natural&&ImmediateSocketOrSpawn(name)?1:0;
            if(legacy)
            {if(legacy.GetClip(name)!=clip){if(legacy.GetClip(name))legacy.RemoveClip(name);legacy.AddClip(clip,name);}legacy[name].wrapMode=loop?WrapMode.Loop:WrapMode.ClampForever;legacy[name].speed=0;legacy.Play(name);return true;}
            if(!graph.IsValid())return false;
            if(previous.IsValid()){graph.Disconnect(mixer,1);graph.DestroyPlayable(previous);}
            if(current.IsValid()){graph.Disconnect(mixer,0);previous=current;graph.Connect(previous,0,mixer,1);}
            current=AnimationClipPlayable.Create(graph,clip);current.SetApplyFootIK(false);current.SetApplyPlayableIK(false);current.SetSpeed(0);graph.Connect(current,0,mixer,0);return true;
        }
        // Evaluate immediately before measuring the mesh, rather than one frame after fitting.
        public void SampleNow()
        {
            if(playing==null)return;naturalFade=1;
            float time=looping?Mathf.Repeat(elapsed,length):Mathf.Min(elapsed,length);
            if(legacy){legacy[playing].time=time;legacy.Sample();return;}
            if(current.IsValid()){current.SetTime(time);mixer.SetInputWeight(0,1);mixer.SetInputWeight(1,0);blend=1;graph.Evaluate(0);}
        }
        public void ReleaseToPhysics()
        {
            var nodes=GetComponentsInChildren<Transform>(true);var positions=new Vector3[nodes.Length];var rotations=new Quaternion[nodes.Length];var scales=new Vector3[nodes.Length];
            for(int index=0;index<nodes.Length;index++){positions[index]=nodes[index].localPosition;rotations[index]=nodes[index].localRotation;scales[index]=nodes[index].localScale;}
            if(graph.IsValid())graph.Destroy();
            if(legacy){legacy.Stop();legacy.enabled=false;}
            if(animator)animator.enabled=false;enabled=false;
            // Some animation backends restore the bind pose on stop; the ragdoll keeps the final rendered pose.
            for(int index=0;index<nodes.Length;index++){nodes[index].localPosition=positions[index];nodes[index].localRotation=rotations[index];nodes[index].localScale=scales[index];}
        }
        public void SetCycle(float phase){if(looping)elapsed=length*Mathf.Repeat(phase,1);}
        public void SetStride(float rate)
        {
            if(!looping)return;
            speed=natural?Mathf.Lerp(speed,rate,1-Mathf.Exp(-9*Time.deltaTime)):Mathf.MoveTowards(speed,rate,Time.deltaTime*4);
        }
        public void Hold(bool end=false){speed=0;if(end)elapsed=length;}
        void Update()
        {
            if(playing==null)return;elapsed+=Time.deltaTime*speed;evaluationElapsed+=Time.deltaTime;
            if(evaluationInterval>0 && evaluationElapsed<evaluationInterval)return;float evaluationDelta=evaluationElapsed;evaluationElapsed=0;float time=looping?Mathf.Repeat(elapsed,length):Mathf.Min(elapsed,length);
            if(legacy){legacy[playing].time=time;legacy.Sample();ApplyNaturalFade(evaluationDelta);return;}
            if(!current.IsValid())return;current.SetTime(time);blend=Mathf.MoveTowards(blend,1,evaluationDelta/(looping?.18f:.09f));
            float fade=naturalFade<1?1:Mathf.SmoothStep(0,1,blend);
            mixer.SetInputWeight(0,previous.IsValid()?fade:1);mixer.SetInputWeight(1,previous.IsValid()?1-fade:0);graph.Evaluate(0);
            ApplyNaturalFade(evaluationDelta);
        }
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
