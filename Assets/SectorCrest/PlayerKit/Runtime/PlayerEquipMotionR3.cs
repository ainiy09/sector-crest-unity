using System;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.PlayerKit
{
    // Third-person presentation only. Original models, root motion and network gameplay are unchanged.
    internal sealed class PlayerEquipMotionR3
    {
        [Serializable] internal sealed class Key { public float t; public bool visible; public Quaternion[] q; public Vector3 p; public Quaternion r; }
        [Serializable] internal sealed class Track { public string id; public float duration; public Key[] frames; }
        [Serializable] sealed class Table { public string[] bones; public Track[] entries; }
        static Table table;static bool loaded;
        readonly Transform root,right;
        readonly Transform[] bones;
        readonly Quaternion[] referenceLocal,parentReference,fromPose;
        readonly Quaternion rightReference;
        readonly Dictionary<Renderer,bool> visibility = new Dictionary<Renderer,bool>();
        Track track; Transform mount;
        float phase=1,blend;bool recovery,hidden,hasFrom;
        public bool Available=>track!=null;
        public bool Drawing=>Available&&phase<1;
        public PlayerEquipMotionR3(Transform model)
        {
            root=model;right=PlayerPhysicalSkeleton.Find(root,"RightHand");
            if(!loaded)
            {
                loaded=true;var src=Resources.Load<TextAsset>("SectorCrest/PlayerKit/EquipMotionR3");
                if(src)try{table=JsonUtility.FromJson<Table>(src.text);}catch(Exception){Debug.LogWarning("Invalid R3 presentation tracks; using R2.");}
            }
            var names=table?.bones??Array.Empty<string>();
            bones=new Transform[names.Length];referenceLocal=new Quaternion[names.Length];parentReference=new Quaternion[names.Length];fromPose=new Quaternion[names.Length];
            Quaternion inv=Quaternion.Inverse(root.rotation);
            for(int i=0;i<names.Length;i++)
            {
                var b=PlayerPhysicalSkeleton.Find(root,names[i]);bones[i]=b;
                if(b){referenceLocal[i]=b.localRotation;parentReference[i]=inv*b.parent.rotation;}
            }
            rightReference=right?inv*right.rotation:Quaternion.identity;
        }
        public void Attach(Transform value,string id,bool calibrated)
        {
            RestoreVisibility();mount=value;track=null;phase=0;blend=1;recovery=false;hasFrom=false;
            if(calibrated&&right&&bones.Length==38&&Array.TrueForAll(bones,b=>b!=null)&&table?.entries!=null)
                foreach(var e in table.entries)if(e!=null&&e.id==id&&e.frames!=null&&e.frames.Length>=2&&e.duration>.1f&&Array.TrueForAll(e.frames,k=>k!=null&&k.q!=null&&k.q.Length==bones.Length)){track=e;break;}
            CaptureFrom();if(Available)Show(false);
        }
        void CaptureFrom(){for(int i=0;i<bones.Length;i++)if(bones[i])fromPose[i]=bones[i].localRotation;hasFrom=true;}
        public void Release(){RestoreVisibility();track=null;mount=null;recovery=false;phase=1;hasFrom=false;blend=0;}
        void RestoreVisibility()
        {
            foreach(var pair in visibility)if(pair.Key)pair.Key.forceRenderingOff=pair.Value;
            visibility.Clear();hidden=false;
        }
        void Show(bool show)
        {
            if(show){if(hidden)RestoreVisibility();return;}
            if(!mount)return;
            if(!hidden){foreach(var r in mount.GetComponentsInChildren<Renderer>(true))if(r){visibility[r]=r.forceRenderingOff;r.forceRenderingOff=true;}hidden=true;}
        }
        public bool Prepare(bool recovering,bool urgent,float dt)
        {
            if(recovering){recovery=true;phase=0;Show(false);return false;}
            if(recovery){recovery=false;phase=0;blend=1;CaptureFrom();}
            if(!Available){Show(true);return true;}
            phase=Mathf.Min(1,phase+Mathf.Max(0,dt)*(urgent?2.0f:1f)/track.duration);
            Show(phase>=.20f);return true;
        }
        public void Apply(float procedural,float dt)
        {
            if(!Available||!mount||!right||recovery)return;
            // Fade to live reload/aim/run pose without changing the clip clock or suppressing inputs.
            float desired=Drawing?1:1-Mathf.Clamp01(procedural);
            blend=Mathf.Lerp(blend,desired,1-Mathf.Exp(-9*Mathf.Max(0,dt)));
            if(Drawing)blend=1;
            if(blend<.002f)return;
            var keys=track.frames;float f=phase*(keys.Length-1);int i=Mathf.Min(keys.Length-2,Mathf.FloorToInt(f));float u=Mathf.Clamp01(f-i);
            Key a=keys[i],b=keys[i+1];
            // Original preview deltas are in actor reference axes, not Blender's arbitrary bone basis.
            // Conjugating into the imported parent reference preserves local joint orientations.
            float entry=hasFrom?Mathf.SmoothStep(0,1,Mathf.Clamp01(phase/.15f)):1;
            Vector3 oldP=mount.position;Quaternion oldR=mount.rotation;
            for(int k=0;k<bones.Length;k++)
            {
                var bone=bones[k];if(!bone)continue;
                Quaternion d=Quaternion.Slerp(a.q[k],b.q[k],u);
                Quaternion target=Quaternion.Inverse(parentReference[k])*d*parentReference[k]*referenceLocal[k];
                if(entry<1)target=Quaternion.Slerp(fromPose[k],target,entry);
                bone.localRotation=Quaternion.Slerp(bone.localRotation,target,blend);
            }
            // Prop stays in the already posed wrist's local frame, including crouch and locomotion.
            Quaternion wristFrame=right.rotation*Quaternion.Inverse(rightReference);
            Vector3 wantedP=right.position+wristFrame*(Vector3.Lerp(a.p,b.p,u)*root.lossyScale.y);
            Quaternion wantedR=wristFrame*Quaternion.Slerp(a.r,b.r,u);
            mount.SetPositionAndRotation(Vector3.Lerp(oldP,wantedP,blend),Quaternion.Slerp(oldR,wantedR,blend));
        }
    }
}
