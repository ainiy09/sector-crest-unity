using UnityEngine;
namespace SectorCrest.FullGame
{
    public partial class CrestEnemyAppearance
    {
        readonly Transform[] contactBones=new Transform[4];
        readonly Quaternion[] contactBefore=new Quaternion[4],contactAfter=new Quaternion[4];
        int contactCount;
        static readonly RaycastHit[] contactHits=new RaycastHit[12];
        static int contactFrame=-1,contactQueries;
        void UndoTraversalContact()
        {
            while(contactCount>0){
                int i=--contactCount;var b=contactBones[i];
                if(b && Quaternion.Angle(b.localRotation,contactAfter[i])<.15f)b.localRotation=contactBefore[i];
                contactBones[i]=null;
            }
        }
        void ContactRotation(Transform t,Quaternion world)
        {
            if(contactCount>=contactBones.Length)return;
            int idx=contactCount++;contactBones[idx]=t;contactBefore[idx]=t.localRotation;
            t.rotation=world;contactAfter[idx]=t.localRotation;
        }
        void ApplyTraversalContact()
        {
            if(!actor || !actor.Alive || !AuthPlaying || !CrestAuthoredMotion.Humanoid(actor) || !CrestMap.Root || !animationPlayer)return;
            bool ladder=action==CrestAuthoredMotion.LadderLoop || action==CrestAuthoredMotion.LadderDown || action==CrestAuthoredMotion.LadderEnter || action==CrestAuthoredMotion.LadderExit;
            bool vault=action==CrestAuthoredMotion.ClimbUp || action==CrestAuthoredMotion.ClimbDown || action==CrestAuthoredMotion.VaultLow;
            bool crawl=actor.Crawling && IsAuthoredCrawl && (action==0 || action==1);
            if(!ladder && !vault && !crawl)return;
            // Keep collision queries bounded, matching the existing near-player foot IK.
            bool nearby=false;
            foreach(var p in CrestPlayer.All)if(p && p.Alive && (p.transform.position-transform.position).sqrMagnitude<225){nearby=true;break;}
            if(!nearby)return;
            if(contactFrame!=Time.frameCount){contactFrame=Time.frameCount;contactQueries=0;}
            float phase=animationPlayer.NormalizedPhase,h=actor.Height;
            if(vault && (phase<.12f || phase>.78f))return;
            for(int i=0;i<2;i++)
            {
                if((actor.LostParts.Value&(1<<(i==0?2:3)))!=0)continue;
                // Alternating support, not both hands pulled to the rung while the other reaches.
                float sidePhase=Mathf.Repeat(phase+i*.5f,1);
                if((crawl || ladder) && sidePhase>.60f)continue;
                string side=i==0?"Left":"Right";
                Transform arm=Joint(side+"Arm"),elbow=Joint(side+"ForeArm"),hand=Joint(side+"Hand");
                if(!arm || !elbow || !hand || !elbow.IsChildOf(arm) || !hand.IsChildOf(elbow))continue;
                Vector3 origin=hand.position+(ladder?-transform.forward*.14f:Vector3.up)*h*.18f;
                Vector3 direction=ladder?transform.forward:Vector3.down;
                if(contactQueries>=48)return;contactQueries++;
                int n=Physics.RaycastNonAlloc(origin,direction,contactHits,h*(ladder?.38f:.44f),Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
                float best=float.MaxValue;Vector3 goal=hand.position;
                for(int j=0;j<n;j++)
                {
                    var hit=contactHits[j];
                    if(!hit.transform || !hit.transform.IsChildOf(CrestMap.Root.transform))continue;
                    if(ladder?Mathf.Abs(hit.normal.y)>.65f:hit.normal.y<.55f)continue;
                    Vector3 candidate=hit.point+hit.normal*h*.022f;
                    float d=(candidate-hand.position).sqrMagnitude;
                    if(d<best){best=d;goal=candidate;}
                }
                if(best>h*h*.018f || best==float.MaxValue)continue; // never stretch arm to a distant surface
                Vector3 handTarget=Vector3.Lerp(hand.position,goal,.75f);
                float a=Vector3.Distance(arm.position,elbow.position),b=Vector3.Distance(elbow.position,hand.position);
                if(Mathf.Min(a,b)<.035f*h)continue;
                Vector3 axis=handTarget-arm.position;
                if(axis.sqrMagnitude<.000001f)continue;
                float distance=Mathf.Clamp(axis.magnitude,Mathf.Abs(a-b)+.002f,a+b-.002f);axis.Normalize();
                Vector3 bend=Vector3.ProjectOnPlane(elbow.position-arm.position,axis);
                if(bend.sqrMagnitude<.00001f)bend=Vector3.ProjectOnPlane(transform.right*(i==0?-1:1),axis);
                if(bend.sqrMagnitude<.00001f)continue;
                float x=(a*a-b*b+distance*distance)/(2*distance);
                Vector3 knee=arm.position+axis*x+bend.normalized*Mathf.Sqrt(Mathf.Max(0,a*a-x*x));
                Vector3 target=arm.position+axis*distance;
                ContactRotation(arm,Quaternion.FromToRotation(elbow.position-arm.position,knee-arm.position)*arm.rotation);
                ContactRotation(elbow,Quaternion.FromToRotation(hand.position-elbow.position,target-elbow.position)*elbow.rotation);
            }
        }
    }
}
