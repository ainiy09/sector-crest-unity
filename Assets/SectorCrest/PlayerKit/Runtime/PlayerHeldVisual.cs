using System.Collections.Generic;
using UnityEngine;
using SectorCrest.FullGame;
namespace SectorCrest.PlayerKit
{
    internal sealed class PlayerHeldVisual
    {
        readonly Transform root,leftArm,leftElbow,leftHand,rightArm,rightElbow,rightHand,chest;
        readonly Vector3 rightPalm,leftPalm,restChest;readonly Quaternion rightPalmRot,leftPalmRot,restChestRotation;
        readonly Transform[] fingers=new Transform[30]; readonly Quaternion[] fingerRest=new Quaternion[30];
        readonly PlayerEquipMotionR3 equipment;
        public bool AuthoredEquip=>equipment.Available;
        GripProfile calibration; Vector3 smoothOffset; Quaternion smoothRotation=Quaternion.identity; bool settled;
        Transform mount,part;Vector3 partHome,contact;Quaternion partRot;
        readonly List<Mesh> owned=new List<Mesh>();CrestReloadMotion motion;CrestWeaponAppearance.Tuning tuning;
        bool hinged,empty;float reload=-1,aimBlend,carryLower,carryMotion;public float LeftError{get;private set;}public float RightError{get;private set;}public bool Detachable=>part;
        public PlayerHeldVisual(Transform model)
        {
            root=model;equipment=new PlayerEquipMotionR3(model);leftArm=Bone("LeftArm");leftElbow=Bone("LeftForeArm");leftHand=Bone("LeftHand");rightArm=Bone("RightArm");rightElbow=Bone("RightForeArm");rightHand=Bone("RightHand");
            Palm(leftHand,"Left",out leftPalm,out leftPalmRot);Palm(rightHand,"Right",out rightPalm,out rightPalmRot);
            chest=Bone("Spine2");if(!chest)chest=Bone("Spine1");
            restChest=chest?root.InverseTransformPoint(chest.position):Vector3.up*1.35f;
            restChestRotation=chest?Quaternion.Inverse(root.rotation)*chest.rotation:Quaternion.identity;
            string[] digits={"Thumb","Index","Middle","Ring","Pinky"};
            for(int side=0;side<2;side++)for(int finger=0;finger<5;finger++)for(int j=0;j<3;j++)
            {
                int i=side*15+finger*3+j;var b=Bone((side==0?"Right":"Left")+"Hand"+digits[finger]+(j+1));fingers[i]=b;fingerRest[i]=b?b.localRotation:Quaternion.identity;
            }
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
            if(value==mount)return;Release();mount=value;settled=false;string id=CrestData.WeaponIds[index];calibration=GripProfile.Find(id);motion=CrestReloadMotion.For(id);tuning=CrestWeaponAppearance.Tuning.Defaults(index);contact=motion.Contact;
            Transform model=null;foreach(Transform child in mount)if(child.name.StartsWith("Weapon_")){model=child;break;}
            if(!model && mount.childCount>0) model=mount.GetChild(0);
            if(!model)return;
            bool custom=CrestVisualFactory.CustomGun(index)!=null;
            // Do not apply a measured profile to a different fallback mesh.
            if(id=="iskra"?custom:!custom)calibration=null;
            if(calibration!=null)mount.localScale=Vector3.one*calibration.mountScale*root.lossyScale.y/Mathf.Max(.001f,mount.parent?mount.parent.lossyScale.y:1f);
            part=mount.Find("CrestReloadModule");if(!part)part=CrestVisualLibrary.Bone(model,"CrestReloadModule");
            if(!part)part=CrestVisualLibrary.Bone(model,"ReloadModule");
            if(!part)part=custom?CrestSplitWeaponMesh.TryBind(id,model):null;hinged=part&&id=="grom";
            if(!part)part=motion.Bind(model,mount,owned,custom);
            if(owned.Count>0){var tracker=mount.GetComponent<PlayerVisualMeshOwner>();if(!tracker)tracker=mount.gameObject.AddComponent<PlayerVisualMeshOwner>();tracker.meshes.AddRange(owned);owned.Clear();}
            if(!part && id=="iskra")part=CrestVisualLibrary.Bone(model,"IskraMagazine");
            equipment.Attach(mount,id,calibration!=null);
            if(part)
            {
                partHome=mount.InverseTransformPoint(part.position);partRot=Quaternion.Inverse(mount.rotation)*part.rotation;
                if(!hinged&&part.name!="CrestReloadModule"&&Vector3.Distance(partHome,contact)>.045f)contact=partHome+Vector3.left*.025f;
            }
        }
        public void Release(){equipment.Release();if(part&&mount){part.SetPositionAndRotation(mount.TransformPoint(partHome),mount.rotation*partRot);part.gameObject.SetActive(true);}foreach(var m in owned)if(m)Object.Destroy(m);owned.Clear();mount=null;part=null;calibration=null;reload=-1;settled=false;hasLocal=false;aimBlend=0;carryLower=0;carryMotion=0;}
        public void SetReload(float t,bool wasEmpty){reload=t;empty=wasEmpty;}
        public void Tick(Quaternion actorRotation,float pitch,float fire,bool aiming,bool sprint,bool climb,bool pulled,string action,float action01,float dt,float gait,float moving)
        {
            if(!mount||tuning==null||motion==null||!rightHand||!leftHand)return;
            bool recovering=action=="GetUp";
            if(!equipment.Prepare(recovering,fire>.08f||(reload>=0&&reload<1),dt))return;
            Vector3 rGrip=calibration!=null?calibration.rightGrip:tuning.gripRight;
            Vector3 lGrip=calibration!=null?calibration.leftGrip:tuning.gripLeft;
            var frame=motion.Sample(Mathf.Clamp01(reload),empty,lGrip,contact,part&&!hinged);
            bool active=reload>=0&&reload<1;
            float lowerTarget=sprint&&!aiming&&!active&&fire<.1f?1:0;
            carryLower=Mathf.Lerp(carryLower,lowerTarget,1-Mathf.Exp(-9*Mathf.Max(0,dt)));
            float lower=carryLower;
            float carryTarget=aiming||active||climb||pulled||action=="GetUp"?0:moving;
            carryMotion=Mathf.Lerp(carryMotion,carryTarget,1-Mathf.Exp(-12*Mathf.Max(0,dt)));
            float cycle=gait*Mathf.PI*2;
            float carryX=Mathf.Sin(cycle)*carryMotion;
            float carryY=Mathf.Sin(cycle*2-.5f)*carryMotion;
            float swing=action=="Switch"||action=="Equip"?1-Mathf.SmoothStep(0,1,action01):0;
            if(equipment.Available)swing=0;
            float factor=1-Mathf.Exp(-19*Mathf.Max(0,dt));
            // Follow animated torso translation and only part of its rotation, not a floating world-space gun.
            Quaternion localChest=chest?Quaternion.Inverse(root.rotation)*chest.rotation*Quaternion.Inverse(restChestRotation):Quaternion.identity;
            aimBlend=Mathf.MoveTowards(aimBlend,aiming||fire>.08f?1:0,Mathf.Max(0,dt)*(aiming||fire>.08f?12:5));
            Quaternion dampChest=Quaternion.Slerp(Quaternion.identity,localChest,Mathf.Lerp(.48f,.10f,aimBlend));
            Quaternion localGun=Quaternion.Euler(Mathf.Clamp(pitch,-53,53)-fire*3+lower*24+swing*24+carryY*.85f,carryX*.65f,lower*-11+swing*-8+carryX*1.1f)
                *(calibration!=null?Quaternion.Slerp(calibration.rotation,Quaternion.identity,aimBlend):Quaternion.identity);
            if(active)localGun*=Quaternion.Euler(frame.GunEuler);
            if(climb||pulled)localGun*=Quaternion.Euler(25,0,-12);
            Quaternion world=actorRotation*dampChest*localGun;
            Vector3 offset;
            if(calibration!=null)
            {
                float bodyScale=root.lossyScale.y;
                // offset is measured in a grounded actor frame at referenceHeight.
                Vector3 chestNow=chest?chest.position:root.TransformPoint(restChest);
                Vector3 restWorld=root.TransformVector(calibration.chest.sqrMagnitude>.1f?calibration.chest:restChest);
                Vector3 delta=chestNow-(root.position+restWorld);
                Vector3 palmAt=(calibration.offset+calibration.rotation*(rGrip*calibration.mountScale))*bodyScale;
                Vector3 targetPalm=root.position+actorRotation*palmAt+delta+actorRotation*Vector3.forward*(aimBlend*.035f);
                offset=targetPalm-world*Vector3.Scale(rGrip,mount.lossyScale);
                offset+=actorRotation*new Vector3(carryX*.009f,-lower*.06f-swing*.11f+carryY*.005f,lower*-.045f-fire*.012f-swing*.03f);
            }
            else
            {
                Vector3 palm=rightHand.TransformPoint(rightPalm);
                offset=palm-(actorRotation*localGun)*Vector3.Scale(rGrip,mount.lossyScale);
            }
            if(!settled){hasLocal=false;settled=true;}
            // smooth only in actor-relative coordinates so fast movement never leaves a prop behind.
            Vector3 actorLocal=root.InverseTransformPoint(offset);
            Quaternion actorLocalRot=Quaternion.Inverse(root.rotation)*world;
            if(dt<=0){smoothOffset=actorLocal;smoothRotation=actorLocalRot;}
            else if(!hasLocal){smoothOffset=actorLocal;smoothRotation=actorLocalRot;hasLocal=true;}
            else{smoothOffset=Vector3.Lerp(smoothOffset,actorLocal,factor);smoothRotation=Quaternion.Slerp(smoothRotation,actorLocalRot,factor);}
            mount.SetPositionAndRotation(root.TransformPoint(smoothOffset),root.rotation*smoothRotation);
            world=mount.rotation;
            if(part)
            {
                Vector3 travel=active&&!hinged?frame.Part:Vector3.zero;
                part.SetPositionAndRotation(mount.TransformPoint(partHome+travel),mount.rotation*Quaternion.Euler(active?frame.PartEuler:Vector3.zero)*partRot);
                if(hinged&&active){float h=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.15f,.34f,reload))*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.62f,.81f,reload)));part.rotation=mount.rotation*Quaternion.Euler(31*h,0,0)*partRot;}
                part.gameObject.SetActive(!active||frame.ShowPart||hinged);
            }
            if(climb||recovering)return;
            Quaternion rightPose=world*(calibration!=null?calibration.rightWrist:Quaternion.LookRotation(Vector3.forward,Vector3.right));
            Quaternion leftPose=world*(calibration!=null?calibration.leftWrist:Quaternion.LookRotation(Vector3.forward,Vector3.down));
            Vector3 rightTarget=mount.TransformPoint(rGrip);
            Vector3 leftTarget=mount.TransformPoint(active?frame.Hand:lGrip);
            Solve(rightArm,rightElbow,rightHand,rightTarget,rightPalm,rightPose*Quaternion.Inverse(rightPalmRot),actorRotation*new Vector3(.9f,-.6f+carryY*.05f,-.4f+carryX*.06f));
            Solve(leftArm,leftElbow,leftHand,leftTarget,leftPalm,leftPose*Quaternion.Inverse(leftPalmRot),actorRotation*new Vector3(-.9f,-.6f-carryY*.05f,-.4f-carryX*.06f));
            if(calibration!=null)
            {
                ApplyFingers(0,calibration.rightFingers,calibration.rightCurl,1);
                ApplyFingers(15,calibration.leftFingers,calibration.leftCurl,active?Mathf.Clamp01(frame.Clench):1);
            }
            float procedural=Mathf.Max(active?1:0,Mathf.Max(lower,Mathf.Max(fire,Mathf.InverseLerp(6,23,Mathf.Abs(pitch)))));
            if(aiming||pulled)procedural=1;
            // Keep the approved carry pose stable; live actions blend back to their R2 solver.
            equipment.Apply(procedural,dt);
            RightError=Vector3.Distance(rightHand.TransformPoint(rightPalm),mount.TransformPoint(rGrip));
            LeftError=Vector3.Distance(leftHand.TransformPoint(leftPalm),mount.TransformPoint(active?frame.Hand:lGrip));
        }
        bool hasLocal;
        void ApplyFingers(int start,Quaternion[] exact,float[] curls,float weight)
        {
            for(int i=0;i<15;i++)
            {
                var b=fingers[start+i];if(!b)continue;
                if(exact!=null&&exact.Length==15)
                {
                    var q=exact[i];if(float.IsFinite(q.x)&&float.IsFinite(q.y)&&float.IsFinite(q.z)&&float.IsFinite(q.w)&&Quaternion.Dot(q,q)>.2f)b.localRotation=Quaternion.Slerp(b.localRotation,q,weight);
                }
                else if(curls!=null&&curls.Length==15)
                {
                    // Local curl is around the geometric across-palm axis. Never accumulate on last frame.
                    var hand=start==0?rightHand:leftHand;
                    var palm=start==0?rightPalmRot:leftPalmRot;
                    Quaternion original=b.localRotation;b.localRotation=fingerRest[start+i];
                    Vector3 axis=b.InverseTransformDirection(hand.rotation*palm*Vector3.right);
                    Quaternion closed=fingerRest[start+i]*Quaternion.AngleAxis(curls[i],axis);
                    b.localRotation=Quaternion.Slerp(original,closed,weight);
                }
            }
        }
        [System.Serializable] sealed class GripProfile
        {
            public string id;
            public float referenceHeight=1.90f,mountScale=.85f;
            public Vector3 offset,rightGrip,leftGrip,chest,pelvis;
            public Quaternion rotation=Quaternion.identity,rightWrist=Quaternion.identity,leftWrist=Quaternion.identity;
            public Quaternion[] rightFingers,leftFingers;
            public float[] rightCurl,leftCurl;
            [System.Serializable] sealed class Table {public GripProfile[] entries;}
            static Dictionary<string,GripProfile> table;
            public static GripProfile Find(string id)
            {
                if(table==null)
                {
                    table=new Dictionary<string,GripProfile>(System.StringComparer.Ordinal);
                    var t=Resources.Load<TextAsset>("SectorCrest/PlayerKit/ThirdPersonGrips");
                    if(t)try
                    {
                        var data=JsonUtility.FromJson<Table>(t.text);
                        if(data?.entries!=null)foreach(var e in data.entries)
                            if(e!=null&&!string.IsNullOrEmpty(e.id)&&e.offset.sqrMagnitude<9&&e.referenceHeight>.5f&&e.mountScale>.4f&&e.mountScale<2)table[e.id]=e;
                    }catch(System.Exception){Debug.LogWarning("Invalid third-person grip profiles.");}
                }
                return table.TryGetValue(id,out var profile)?profile:null;
            }
        }
        static void Solve(Transform shoulder,Transform elbow,Transform wrist,Vector3 contact,Vector3 localPalm,Quaternion wristRot,Vector3 poleHint)
        {
            if(!shoulder||!elbow||!wrist)return;
            // Pose-only two-link solver. Preserve current elbow bend plane and segment lengths.
            Vector3 target=contact-wristRot*Vector3.Scale(localPalm,wrist.lossyScale);
            Vector3 a=shoulder.position,b=elbow.position,c=wrist.position;float l1=Vector3.Distance(a,b),l2=Vector3.Distance(b,c);
            Vector3 axis=target-a;float distance=axis.magnitude;if(distance<.001f || l1<.001f || l2<.001f)return;axis/=distance;
            float d=Mathf.Clamp(distance,Mathf.Abs(l1-l2)+.001f,l1+l2-.001f);
            Vector3 pole=Vector3.ProjectOnPlane(poleHint,axis).normalized;
            if(pole.sqrMagnitude<.1f)pole=Vector3.ProjectOnPlane(Vector3.down,axis).normalized;
            if(pole.sqrMagnitude<.1f)pole=Vector3.ProjectOnPlane(Vector3.right,axis).normalized;
            float x=(l1*l1-l2*l2+d*d)/(2*d);float y=Mathf.Sqrt(Mathf.Max(0,l1*l1-x*x));Vector3 bNew=a+axis*x+pole*y;
            shoulder.rotation=Quaternion.FromToRotation(b-a,bNew-a)*shoulder.rotation;
            elbow.rotation=Quaternion.FromToRotation(wrist.position-elbow.position,a+axis*d-elbow.position)*elbow.rotation;
            wrist.rotation=wristRot;
        }
    }
}
