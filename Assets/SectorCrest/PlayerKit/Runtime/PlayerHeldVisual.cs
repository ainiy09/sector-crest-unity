using System.Collections.Generic;
using UnityEngine;
using SectorCrest.FullGame;
namespace SectorCrest.PlayerKit
{
    internal sealed class PlayerHeldVisual
    {
        readonly Transform root,leftArm,leftElbow,leftHand,rightArm,rightElbow,rightHand;
        readonly Vector3 rightPalm,leftPalm;readonly Quaternion rightPalmRot,leftPalmRot;
        Transform mount,part;Vector3 partHome,contact;Quaternion partRot;
        readonly List<Mesh> owned=new List<Mesh>();CrestReloadMotion motion;CrestWeaponAppearance.Tuning tuning;
        bool hinged,empty;float reload=-1;public float LeftError{get;private set;}public bool Detachable=>part;
        public PlayerHeldVisual(Transform model)
        {
            root=model;leftArm=Bone("LeftArm");leftElbow=Bone("LeftForeArm");leftHand=Bone("LeftHand");rightArm=Bone("RightArm");rightElbow=Bone("RightForeArm");rightHand=Bone("RightHand");
            Palm(leftHand,"Left",out leftPalm,out leftPalmRot);Palm(rightHand,"Right",out rightPalm,out rightPalmRot);
        }
        Transform Bone(string name)=>PlayerPhysicalSkeleton.Find(root,name);
        void Palm(Transform hand,string side,out Vector3 p,out Quaternion q)
        {
            var index=Bone(side+"HandIndex1");var middle=Bone(side+"HandMiddle1");var pinky=Bone(side+"HandPinky1");
            if(!index||!middle||!pinky){p=Vector3.zero;q=Quaternion.identity;return;}
            Vector3 toward=(middle.position-hand.position).normalized;Vector3 across=(index.position-pinky.position).normalized;
            Vector3 normal=Vector3.Cross(toward,across).normalized;
            p=hand.InverseTransformPoint(Vector3.Lerp(hand.position,(middle.position+index.position+pinky.position)/3,.65f));
            q=Quaternion.Inverse(hand.rotation)*Quaternion.LookRotation(toward,normal);
        }
        public void Attach(Transform value,int index)
        {
            if(value==mount)return;Release();mount=value;string id=CrestData.WeaponIds[index];motion=CrestReloadMotion.For(id);tuning=CrestWeaponAppearance.Tuning.Defaults(index);contact=motion.Contact;
            Transform model=null;foreach(Transform child in mount)if(child.name.StartsWith("Weapon_")){model=child;break;}
            if(!model && mount.childCount>0) model=mount.GetChild(0);
            if(!model)return;
            bool custom=CrestVisualFactory.CustomGun(index)!=null;
            part=mount.Find("CrestReloadModule");if(!part)part=CrestVisualLibrary.Bone(model,"CrestReloadModule");
            if(!part)part=CrestVisualLibrary.Bone(model,"ReloadModule");
            if(!part)part=custom?CrestSplitWeaponMesh.TryBind(id,model):null;hinged=part&&id=="grom";
            if(!part)part=motion.Bind(model,mount,owned,custom);
            if(owned.Count>0){var tracker=mount.GetComponent<PlayerVisualMeshOwner>();if(!tracker)tracker=mount.gameObject.AddComponent<PlayerVisualMeshOwner>();tracker.meshes.AddRange(owned);owned.Clear();}
            if(!part && id=="iskra")part=CrestVisualLibrary.Bone(model,"IskraMagazine");
            if(part)
            {
                partHome=mount.InverseTransformPoint(part.position);partRot=Quaternion.Inverse(mount.rotation)*part.rotation;
                if(!hinged&&part.name!="CrestReloadModule"&&Vector3.Distance(partHome,contact)>.045f)contact=partHome+Vector3.left*.025f;
            }
        }
        public void Release(){if(part&&mount){part.SetPositionAndRotation(mount.TransformPoint(partHome),mount.rotation*partRot);part.gameObject.SetActive(true);}foreach(var m in owned)if(m)Object.Destroy(m);owned.Clear();mount=null;part=null;reload=-1;}
        public void SetReload(float t,bool wasEmpty){reload=t;empty=wasEmpty;}
        public void Tick(Quaternion actorRotation,float pitch,float fire)
        {
            if(!mount||tuning==null||motion==null||!rightHand||!leftHand)return;
            var frame=motion.Sample(Mathf.Clamp01(reload),empty,tuning.gripLeft,contact,part&&!hinged);
            bool active=reload>=0&&reload<1;
            Quaternion world=actorRotation*Quaternion.Euler(Mathf.Clamp(pitch,-55,55)-fire*4,0,0);
            if(active)world*=Quaternion.Euler(frame.GunEuler);
            Vector3 palm=rightHand.TransformPoint(rightPalm);
            mount.SetPositionAndRotation(palm,world);
            mount.position+=palm-mount.TransformPoint(tuning.gripRight);
            if(part)
            {
                Vector3 travel=active&&!hinged?frame.Part:Vector3.zero;
                part.SetPositionAndRotation(mount.TransformPoint(partHome+travel),mount.rotation*Quaternion.Euler(active?frame.PartEuler:Vector3.zero)*partRot);
                if(hinged&&active){float h=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.34f,reload))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.81f,reload)));part.rotation=mount.rotation*Quaternion.Euler(31*h,0,0)*partRot;}
                part.gameObject.SetActive(!active||frame.ShowPart||hinged);
            }
            Quaternion rightPose=world*Quaternion.LookRotation(Vector3.forward,Vector3.right);
            Quaternion leftPose=world*Quaternion.LookRotation(Vector3.forward,Vector3.down);
            Solve(rightArm,rightElbow,rightHand,palm,rightPalm,rightPose*Quaternion.Inverse(rightPalmRot));
            Vector3 target=mount.TransformPoint(active?frame.Hand:tuning.gripLeft);
            Solve(leftArm,leftElbow,leftHand,target,leftPalm,leftPose*Quaternion.Inverse(leftPalmRot));
            LeftError=Vector3.Distance(leftHand.TransformPoint(leftPalm),target);
        }
        static void Solve(Transform shoulder,Transform elbow,Transform wrist,Vector3 contact,Vector3 localPalm,Quaternion wristRot)
        {
            if(!shoulder||!elbow||!wrist)return;
            // Pose-only two-link solver. Preserve current elbow bend plane and segment lengths.
            Vector3 target=contact-wristRot*Vector3.Scale(localPalm,wrist.lossyScale);
            Vector3 a=shoulder.position,b=elbow.position,c=wrist.position;float l1=Vector3.Distance(a,b),l2=Vector3.Distance(b,c);
            Vector3 axis=target-a;float distance=axis.magnitude;if(distance<.001f || l1<.001f || l2<.001f)return;axis/=distance;
            float d=Mathf.Clamp(distance,Mathf.Abs(l1-l2)+.001f,l1+l2-.001f);
            Vector3 pole=Vector3.ProjectOnPlane(b-a,axis).normalized;
            if(pole.sqrMagnitude<.1f)pole=Vector3.ProjectOnPlane(Vector3.down,axis).normalized;
            if(pole.sqrMagnitude<.1f)pole=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;
            float x=(l1*l1-l2*l2+d*d)/(2*d);float y=Mathf.Sqrt(Mathf.Max(0,l1*l1-x*x));Vector3 bNew=a+axis*x+pole*y;
            shoulder.rotation=Quaternion.FromToRotation(b-a,bNew-a)*shoulder.rotation;
            elbow.rotation=Quaternion.FromToRotation(wrist.position-elbow.position,a+axis*d-elbow.position)*elbow.rotation;
            wrist.rotation=wristRot;
        }
    }
}
