using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Server resolves the subregion on the actual animated rig. Damage still uses the original surface.
    public partial class CrestEnemyAppearance
    {
        public const int Torso=0,Skull=1,Shoulder=2,Arm=3,Gut=4,Thigh=5,Knee=6,Shin=7,Foot=8,Other=9,Blast=10;
        static readonly string[] labels={"Грудь","Голова","Плечо","Рука","Живот","Бедро","Колено","Голень","Стопа","Придаток","Взрыв"};
        string lastZone="";
        public string HitInfo=>lastZone.Length==0?"":lastZone+"  ×"+(momentumBank.magnitude*BankDecay).ToString("0.00");
        public int Region(int zone,Vector3 point)
        {
            if(zone==1)return Skull;
            if(zone==17)return Arm;
            if(zone>5 || (actor.Id=="venom" && actor.Phase.Value==2 && zone>=2))return Other;
            float h=Mathf.Max(.4f,actor.Height);
            string side=zone==2 || zone==4 || zone==17?"Left":"Right";
            if(zone==4 || zone==5){
                Transform knee=Joint(side+"Leg"),foot=Joint(side+"Foot");
                if(!knee || !foot)return Thigh;
                var axis=foot.position-knee.position;
                float t=Vector3.Dot(point-knee.position,axis)/Mathf.Max(.0001f,axis.sqrMagnitude);
                if(t>.79f || Vector3.Distance(point,foot.position)<h*.078f)return Foot;
                if(Mathf.Abs(t)<.28f)return Knee;
                return t<0?Thigh:Shin;
            }
            if(zone==2 || zone==3){
                var shoulder=Joint(side+"Arm");
                return shoulder && Vector3.Distance(point,shoulder.position)<h*.107f?Shoulder:Arm;
            }
            var hips=Joint("Hips");var chest=Joint("Spine2")??Joint("Spine1");
            if(hips && chest){
                var axis=chest.position-hips.position;
                if(Vector3.Dot(point-hips.position,axis)<.58f*axis.sqrMagnitude)return Gut;
            }
            return Torso;
        }

        // World-space angular velocity impulses. Integrate the exact underdamped solution per bone.
        sealed class Spring
        {
            public Transform joint;
            public Vector3 angle,velocity;
            public float omega,limit;
            public Quaternion before,after;
            public bool applied;
        }
        readonly List<Spring> springs=new List<Spring>(10);
        Vector3 momentumBank;
        float bankAt=-10;
        float BankDecay=>Mathf.Exp(-Mathf.Max(0,Time.time-bankAt)*4.2f);
        void Kick(Transform bone,Vector3 axis,float degrees,float frequency=21,float cap=29)
        {
            if(!bone || axis.sqrMagnitude<.00001f || Mathf.Abs(degrees)<.001f)return;
            Spring s=null;
            foreach(var item in springs)if(item.joint==bone){s=item;break;}
            if(s==null){
                foreach(var item in springs)if(!item.joint){s=item;break;}
                if(s==null){s=new Spring();springs.Add(s);}
                s.joint=bone;s.velocity=s.angle=Vector3.zero;s.applied=false;
            }
            s.omega=frequency;s.limit=cap;
            s.velocity=Vector3.ClampMagnitude(s.velocity+axis.normalized*(degrees*frequency*1.94f),cap*frequency*2.15f);
        }
        void UndoHit()
        {
            for(int i=springs.Count-1;i>=0;i--){
                var s=springs[i];
                if(s.applied && s.joint && Mathf.Abs(Quaternion.Dot(s.after,s.joint.localRotation))>.999999f)
                    s.joint.localRotation=s.before;
                s.applied=false;
            }
        }
        void ApplyHit(bool advance=true)
        {
            float dt=advance?Time.deltaTime:0;
            foreach(var s in springs){
                if(!s.joint)continue;
                if(!s.joint.IsChildOf(motion)){s.joint=null;continue;}
                float a=s.omega*.54f,w=s.omega*.841665f;
                float c=Mathf.Cos(w*dt),k=Mathf.Sin(w*dt)/w,d=Mathf.Exp(-a*dt);
                var x=s.angle;var v=s.velocity;
                s.angle=Vector3.ClampMagnitude(((c+a*k)*x+k*v)*d,s.limit);
                s.velocity=((c-a*k)*v-s.omega*s.omega*k*x)*d;
                if(s.angle.sqrMagnitude<.0001f && s.velocity.sqrMagnitude<.01f){s.joint=null;continue;}
                if(s.angle.sqrMagnitude<.000001f)continue;
                s.before=s.joint.localRotation;
                s.joint.rotation=Quaternion.AngleAxis(s.angle.magnitude,s.angle.normalized)*s.joint.rotation;
                s.after=s.joint.localRotation;s.applied=true;
            }
        }
        public void Impact(int zone,Vector3 direction,Vector3 point,float damage,bool cut,int region,float energy)
        {
            if(!actor || physicsStarted)return;
            impactPoint=point;impactTime=Time.time;impactDamage=damage;
            Vector3 dir=direction.sqrMagnitude>.001f?direction.normalized:-transform.forward;
            momentumBank=Vector3.ClampMagnitude(momentumBank*BankDecay+dir*energy,3.8f);bankAt=Time.time;
            lastZone=labels[region];
            if(cut && actor.Anatomy)actor.Anatomy.Sever(zone,dir,true);
            if(!model || !motion)return;
            float f=Mathf.Clamp(energy,.18f,2.1f)*(actor.Boss?.22f:actor.Id=="brute"?.29f:actor.Id=="runner"?1.22f:1);
            var axis=Vector3.Cross(Vector3.up,dir);
            if(axis.sqrMagnitude<.01f)axis=transform.right;
            Vector3 right=transform.right;
            string side=zone==2 || zone==4 || zone==17?"Left":"Right";
            var chest=Joint("Spine2")??Joint("Spine1")??Joint("Spine")??motion;
            bool matriarch=actor.Id=="venom" && actor.Phase.Value==2;
            var skull=matriarch?Node("Bone_050"):Joint("Head")??Node("sk-part-head");
            if(!skull && region==Skull){
                var headData=actor.Data["skeleton"]["head"];
                string name=headData.S();
                if(string.IsNullOrEmpty(name))name=headData[0].S();
                if(!string.IsNullOrEmpty(name))skull=Node(name);
            }
            bool customBones=actor.Variant.Value==5 || actor.Variant.Value==7 || actor.Variant.Value==9;
            var variantBone=actor.Anatomy && customBones?actor.Anatomy.VariantHitBone(zone,point):null;
            if(!cut && variantBone && zone>0)
                Kick(variantBone,axis,24*f,24,32);
            if(!cut && !variantBone && CrestAnatomy.IsLegZone(zone) && zone>=9 && zone-9<legs.Count){
                var leg=legs[zone-9];
                Transform nearest=null;float best=float.MaxValue;
                foreach(var joint in leg)if(joint && (point-joint.position).sqrMagnitude<best){
                    nearest=joint;best=(point-joint.position).sqrMagnitude;
                }
                Kick(nearest,axis,24*f,24,32);
            }
            if(!cut && actor.Id=="biohead" && (zone==6 || zone==7))
                Kick(Node(zone==6?"Bone_004":"Bone_002"),transform.forward,(zone==6?1:-1)*30*f,26,38);
            if(!cut && matriarch && zone>=2 && zone<=5)
                Kick(Node(zone==2?"Bone_045":zone==3?"Bone_049":zone==4?"Bone_007":"Bone_011"),axis,18*f);
            if(!cut && zone>=2 && zone<=5 && !matriarch && !Joint(side+"UpLeg"))
                Kick(Node("sk-part-"+(zone<4?"arm":"leg")+side),axis,18*f);
            var lever=Vector3.Cross(point-transform.position,dir);
            float twist=Mathf.Clamp(lever.y/Mathf.Max(.08f,actor.Height*.145f),-1,1);
            Kick(chest,Vector3.up,twist*f*(region==Shoulder?25:12),18,31);
            if(region==Skull){
                Kick(chest,axis,8*f);
                Kick(skull??chest,axis,cut?8*f:27*f,31,39);
                Kick(Joint("Neck"),Vector3.up,twist*12*f,25,18);
            }else if(region==Gut){
                Kick(chest,right,21*f,15,34);
                Kick(Joint("Hips"),axis,5*f,17,10);
                Kick(skull,right,-9*f,21,15);
            }else if(region==Arm || region==Shoulder){
                Kick(chest,axis,7*f);
                if(!cut){
                    Kick(Joint(side+"Arm"),Vector3.Cross(-Vector3.up,dir),22*f,23,39);
                    Kick(Joint(side+"ForeArm"),right,-13*f,19,24);
                }
            }else if(region>=Thigh && region<=Foot){
                float sign=zone==4?1:-1;
                Kick(chest,transform.forward,sign*10*f,15,17);
                Kick(chest,right,(region==Foot?17:8)*f,14,24);
                if(!cut && !actor.Crawling){
                    float bend=region==Knee?43:region==Foot?32:21;
                    Kick(Joint(side+"UpLeg"),right,-bend*.59f*f,15,30);
                    Kick(Joint(side+"Leg"),right,bend*f,17,55);
                    Kick(Joint(side+"Foot"),right,(region==Foot?24:-11)*f,22,32);
                }
            }else{
                Kick(chest,axis,(region==Blast?19:12)*f,18,30);
                Kick(skull,axis,-6*f,23,15);
            }
            if(region!=Blast)CrestImpactSpray.Emit(point,dir,energy,cut || region==Skull);
        }
    }
}
