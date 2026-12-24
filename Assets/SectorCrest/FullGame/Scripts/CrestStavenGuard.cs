using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Geometry fallback for the inspected staven-2 source: high lateral portions of
    // the armored panel are weighted to the shoulder rather than the skull.
    internal static class CrestStavenArmor
    {
        internal static bool HeadPlate(Vector3 point,Bounds bounds)
        {
            float h=bounds.size.y;
            if(h<.01f)return false;
            float y=(point.y-bounds.min.y)/h;
            float x=Mathf.Abs(point.x-bounds.center.x)/h;
            float z=(point.z-bounds.center.z)/h;
            return (y>.675f && x>.145f) || (y>.655f && z>.222f);
        }
    }

    public partial class CrestEnemyAppearance
    {
        struct StavenEdit
        {
            public Transform bone;
            public Quaternion prior,written;
        }
        readonly List<StavenEdit> stavenEdits=new List<StavenEdit>(5);
        Transform stavenUpper,stavenElbow,stavenHand,stavenSpine,stavenHead;
        Quaternion stavenWristRotation;
        Vector3 stavenShieldOffset;
        float stavenGuard;
        int stavenBlendFrame=-1;bool stavenPoseApplied;
        bool StavenShieldVisible=>actor && actor.Alive && actor.Shield.Value>0 && (actor.LostParts.Value&(1<<3))==0;
        void UndoStavenPose()
        {
            stavenPoseApplied=false;
            // The animation driver may already have sampled a new frame: never undo that.
            for(int i=stavenEdits.Count-1;i>=0;i--)
            {
                var e=stavenEdits[i];
                if(e.bone && Mathf.Abs(Quaternion.Dot(e.bone.localRotation,e.written))>.999999f)
                    e.bone.localRotation=e.prior;
            }
            stavenEdits.Clear();
        }
        void StavenRotate(Transform bone,Quaternion world)
        {
            if(!bone)return;
            var prior=bone.localRotation;
            bone.rotation=world;
            stavenEdits.Add(new StavenEdit{bone=bone,prior=prior,written=bone.localRotation});
        }
        void ResetStavenPose()
        {
            stavenGuard=actor.Guarding.Value?1f:0f;stavenBlendFrame=-1;stavenPoseApplied=false;
            stavenUpper=stavenElbow=stavenHand=stavenSpine=stavenHead=null;
            if(actor.Id=="shield-heavy")
            {
                stavenSpine=Joint("Spine")??Joint("Spine1");
                stavenHead=Joint("Head");
            }
        }
        static Vector3 Reciprocal(Vector3 scale)
        {
            return new Vector3(1f/Mathf.Max(.001f,Mathf.Abs(scale.x)),
                1f/Mathf.Max(.001f,Mathf.Abs(scale.y)),1f/Mathf.Max(.001f,Mathf.Abs(scale.z)));
        }
        void BuildStavenShield()
        {
            stavenUpper=Joint("RightArm");stavenElbow=Joint("RightForeArm");stavenHand=Joint("RightHand");
            var middle=Joint("RightHandMiddle1");var index=Joint("RightHandIndex1");var pinky=Joint("RightHandPinky1");
            if(!stavenUpper || !stavenElbow || !stavenHand || !middle || !index || !pinky)
            {
                Debug.LogError("[SC] Staven shield requires the actual right arm, hand and palm bones",this);
                return;
            }
            // Calibrate the actual imported palm frame instead of assuming mixamorig's
            // world axes. Fingers extend inward, index lies above pinky while gripping.
            Vector3 along=stavenHand.InverseTransformDirection(middle.position-stavenHand.position).normalized;
            Vector3 palmUp=Vector3.ProjectOnPlane(stavenHand.InverseTransformDirection(index.position-pinky.position),along).normalized;
            if(palmUp.sqrMagnitude<.01f || along.sqrMagnitude<.01f)return;
            var palmFrame=Quaternion.LookRotation(Vector3.Cross(along,palmUp),palmUp);
            stavenWristRotation=Quaternion.LookRotation(Vector3.back,Vector3.up)*Quaternion.Inverse(palmFrame);
            float h=actor.Ability["shieldHeight"].F(1.53f),w=actor.Ability["shieldWidth"].F(1f);
            float palm=Mathf.Clamp(Vector3.Distance(middle.position,stavenHand.position)*.52f,.025f,.105f);
            // Plate is 0.40156 units thick along source X, 2 high; the rear surface
            // sits against the palm. The fixed offset is in hand-rotation space.
            stavenShieldOffset=Quaternion.Inverse(stavenWristRotation)*(Vector3.left*palm+Vector3.forward*(h*.100391f-.018f));
            shield=CrestVisualFactory.Group(stavenHand,"ShieldMount_RightHand",Vector3.zero);
            shield.localRotation=Quaternion.Inverse(stavenWristRotation);
            shield.localScale=Reciprocal(stavenHand.lossyScale);
            shield.localPosition=Vector3.Scale(stavenShieldOffset,shield.localScale);
            var aligned=CrestVisualFactory.Group(shield,"ShieldFace_Canonical",Vector3.zero);
            // Source shield broad face spans YZ, front faces +X in Blender,
            // glTFast mirrors X. +90 yaw takes the imported front (-X) to +Z.
            aligned.localRotation=Quaternion.Euler(0,90,0);
            var art=CrestVisualLibrary.Spawn("equipment/staven-shield",aligned,out var unused);
            if(!art){Destroy(shield.gameObject);shield=null;return;}
            var modelBounds=CrestVisualLibrary.BoundsOf(art);
            var holder=CrestVisualLibrary.Fit(art,aligned,h,true,false,modelBounds).transform;
            // This plate's default dimensions 2 x 0.917 are too narrow at 1.48m to
            // cover both shoulders. Widen visible art and exact surface together.
            float fittedWidth=modelBounds.size.z*h/Mathf.Max(.001f,modelBounds.size.y);
            float widthFactor=w/Mathf.Max(.001f,fittedWidth);
            holder.localScale=new Vector3(holder.localScale.x,holder.localScale.y,holder.localScale.z*widthFactor);
            holder.localPosition=new Vector3(holder.localPosition.x,holder.localPosition.y,holder.localPosition.z*widthFactor);
        }
        void SolveStavenArm(Vector3 wanted)
        {
            if(!stavenUpper || !stavenElbow || !stavenHand)return;
            Vector3 a=stavenUpper.position,b=stavenElbow.position,c=stavenHand.position;
            float u=(b-a).magnitude,v=(c-b).magnitude;
            Vector3 axis=wanted-a;
            if(u<.02f || v<.02f || axis.sqrMagnitude<.0001f)return;
            axis.Normalize();
            // Right elbow points outward and down, not through the breastplate.
            Vector3 pole=Vector3.ProjectOnPlane(transform.right-transform.up*.55f,axis);
            if(pole.sqrMagnitude<.0001f)pole=Vector3.ProjectOnPlane(transform.forward,axis);
            float d=Mathf.Clamp(Vector3.Distance(wanted,a),Mathf.Abs(u-v)+.003f,u+v-.003f);
            float x=(u*u-v*v+d*d)/(2*d);
            Vector3 joint=a+axis*x+pole.normalized*Mathf.Sqrt(Mathf.Max(0,u*u-x*x));
            StavenRotate(stavenUpper,Quaternion.FromToRotation(b-a,joint-a)*stavenUpper.rotation);
            StavenRotate(stavenElbow,Quaternion.FromToRotation(stavenHand.position-stavenElbow.position,a+axis*d-stavenElbow.position)*stavenElbow.rotation);
            StavenRotate(stavenHand,transform.rotation*stavenWristRotation);
        }
        // Shots can execute between Update (overlay removed) and LateUpdate.
        // Resolve against the visible guard, not a transient un-braced sampled pose.
        internal bool PrepareStavenTrace()
        {
            if(!actor || !actor.Alive || (actor.Id!="shield" && actor.Id!="shield-heavy"))return false;
            bool stale=!stavenPoseApplied || stavenBlendFrame!=Time.frameCount;
            if(!stale)foreach(var e in stavenEdits)
                if(!e.bone || Mathf.Abs(Quaternion.Dot(e.bone.localRotation,e.written))<.999999f){stale=true;break;}
            if(!stale && shield && shield.gameObject.activeSelf!=StavenShieldVisible)stale=true;
            if(!stale)return false;
            bool hadEdits=stavenEdits.Count>0;
            ApplyStavenPose();
            return hadEdits || stavenEdits.Count>0;
        }
        void ApplyStavenPose()
        {
            if(!actor || !actor.Alive || (actor.Id!="shield" && actor.Id!="shield-heavy"))return;
            // On a rebuild this may follow an immediate setup pose. Undo once so
            // the procedural layer never accumulates on a held animation frame.
            if(stavenEdits.Count>0)UndoStavenPose();
            bool canBrace=!actor.Crawling && (action==0 || action==1 || action==2 || action==3 || action==21 || action<0);
            float goal=actor.Guarding.Value && canBrace?1f:0f;
            if(stavenBlendFrame!=Time.frameCount)
            {
                stavenBlendFrame=Time.frameCount;
                stavenGuard=Mathf.MoveTowards(stavenGuard,goal,Time.deltaTime*(goal>stavenGuard?9f:4f));
            }
            stavenPoseApplied=true;
            float blend=Mathf.SmoothStep(0,1,stavenGuard);
            if(actor.Id=="shield")
            {
                if(!shield)return;
                shield.gameObject.SetActive(StavenShieldVisible);
                if(!StavenShieldVisible || !stavenHand)return;
                shield.localScale=Reciprocal(stavenHand.lossyScale);
                shield.localPosition=Vector3.Scale(stavenShieldOffset,shield.localScale);
                if(!canBrace)return; // traversal/crawl: rigidly carried by the actual hand
                float h=actor.Height;
                // Lowered right-hand carry and the raised centerline brace. Keep
                // normal animated footwork; solve the actual two-bone arm chain.
                Vector3 carryAt=new Vector3(.20f,.49f,.12f)*h;
                Vector3 guardAt=new Vector3(.052f,.642f,.226f)*h;
                Vector3 wanted=transform.TransformPoint(FeetAnchor+Vector3.Lerp(carryAt,guardAt,blend));
                SolveStavenArm(wanted);
            }
            else if(actor.Id=="shield-heavy" && blend>.001f && canBrace && stavenSpine && stavenHead)
            {
                // Tilt the upper trunk at the waist, leaving animated pelvis/feet
                // alone. Counter-rotate the armored head: its broad face continues
                // to point toward incoming fire, now in front of chest and belly.
                StavenRotate(stavenSpine,Quaternion.AngleAxis(67f*blend,transform.right)*stavenSpine.rotation);
                StavenRotate(stavenHead,Quaternion.AngleAxis(-60f*blend,transform.right)*stavenHead.rotation);
            }
        }
    }
}
