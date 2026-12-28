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
        public string Playing=>playing; public bool Finished=>playing!=null && !looping && elapsed>=length;
        public float CurrentLength=>length;
        public float NormalizedPhase=>length>.001f?(looping?Mathf.Repeat(elapsed/length,1):Mathf.Clamp01(elapsed/length)):0;
        public string Exact(string name){if(string.IsNullOrEmpty(name))return null;foreach(var clip in clips)if(clip && Normal(clip.name)==Normal(name))return clip.name;return null;}
        public float ClipLength(string name,float fallback=0){var c=Array.Find(clips,x=>x && x.name==name);return c?c.length:fallback;}
        public void SetEvaluationInterval(float interval){evaluationInterval=Mathf.Clamp(interval,0,.05f);}
        public void SeekRealTime(float seconds){if(playing==null)return;elapsed=Mathf.Max(0,seconds*speed);if(!looping)elapsed=Mathf.Min(elapsed,length);evaluationElapsed=evaluationInterval;}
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
            if(string.IsNullOrEmpty(name))return false;if(playing==name && looping==loop && !restart){speed=seconds>0?length/seconds:1;return true;}
            AnimationClip clip=Array.Find(clips,c=>c && c.name==name);if(!clip)return false;
            playing=name;looping=loop;elapsed=0;evaluationElapsed=evaluationInterval;length=Mathf.Max(.001f,clip.length);speed=seconds>0?length/seconds:1;blend=0;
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
            if(playing==null)return;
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
        public void SetStride(float rate){if(looping)speed=Mathf.MoveTowards(speed,rate,Time.deltaTime*4);}
        public void Hold(bool end=false){speed=0;if(end)elapsed=length;}
        void Update()
        {
            if(playing==null)return;elapsed+=Time.deltaTime*speed;evaluationElapsed+=Time.deltaTime;
            if(evaluationInterval>0 && evaluationElapsed<evaluationInterval)return;float evaluationDelta=evaluationElapsed;evaluationElapsed=0;float time=looping?Mathf.Repeat(elapsed,length):Mathf.Min(elapsed,length);
            if(legacy){legacy[playing].time=time;legacy.Sample();return;}
            if(!current.IsValid())return;current.SetTime(time);blend=Mathf.MoveTowards(blend,1,evaluationDelta/(looping?.18f:.09f));
            float fade=Mathf.SmoothStep(0,1,blend);mixer.SetInputWeight(0,previous.IsValid()?fade:1);mixer.SetInputWeight(1,previous.IsValid()?1-fade:0);graph.Evaluate(0);
        }
        void OnDestroy(){if(graph.IsValid())graph.Destroy();}
    }
}
