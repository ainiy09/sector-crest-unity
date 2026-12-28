using System.Collections.Generic;
using UnityEngine;

namespace SectorCrest.FullGame
{
    // Floor fractures are real stepped apertures rather than a rectangular pit and ramp.
    // The cosmetic mesh is generated against these same twelve deterministic bands.
    public static partial class CrestMap
    {
        static readonly Vector2[] FissureBands={
            new Vector2(-.60f,.60f),new Vector2(-1.20f,1f),
            new Vector2(-1.80f,1.20f),new Vector2(-2.20f,1.40f),
            new Vector2(-1.70f,2.10f),new Vector2(-2f,2.30f),
            new Vector2(-2.10f,1.75f),new Vector2(-1.50f,2.10f),
            new Vector2(-2.35f,1.50f),new Vector2(-1.40f,1.70f),
            new Vector2(-.90f,.95f),new Vector2(-.48f,.50f)
        };
        const float FissureBottom=-2.35f;
        static readonly List<Vector3> pendingFissures=new List<Vector3>();
        static readonly Dictionary<Vector3,Vector3> fissureLaunchFeet=new Dictionary<Vector3,Vector3>();
        static Rect FissureRect(float x,float z)=>R(x-3.5f,z-6,x+3.5f,z+6);
        static void AddFissureCuts(float x,float z,List<Rect> cuts)
        {
            for(int i=0;i<FissureBands.Length;i++)
                cuts.Add(R(x+FissureBands[i].x,z-6+i,x+FissureBands[i].y,z-5+i));
        }
        // Same-storey floor filters for weather and decorative floor markings.
        // A slab directly above a cellar pit is solid and remains eligible for dressing.
        internal static bool IsNearFissure(Vector3 point,float margin)
        {
            var q=new Vector2(point.x,point.z);
            foreach(var center in pendingFissures)
                if(Mathf.Abs(point.y-center.y)<1.25f&&Inflate(FissureRect(center.x,center.z),Mathf.Max(0,margin)).Contains(q))return true;
            return false;
        }
        public static bool TryFissureLaunch(Vector3 spawnPoint,out Vector3 launchFeet)
            =>fissureLaunchFeet.TryGetValue(spawnPoint,out launchFeet);
        static float FissureShadeAt(Vector3 position)
        {
            foreach(var center in pendingFissures)
            {
                float localY=position.y-center.y;
                if(localY< -2.40f||localY>1.4f)continue;
                float localZ=position.z-center.z;
                if(localZ< -6||localZ>=6)continue;
                int index=Mathf.Clamp(Mathf.FloorToInt(localZ+6),0,FissureBands.Length-1);
                var band=FissureBands[index];float localX=position.x-center.x;
                if(localX<band.x-.10f||localX>band.y+.10f)continue;
                return Mathf.Lerp(.065f,1f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.6f,1.4f,localY)));
            }
            return 1f;
        }
        static void Fissure(float x,float z,float y)
        {
            bool art=FissureArt(x,z,y);
            var reserved=FissureRect(x,z);Obstacles(y).Add(reserved);pendingFissures.Add(new Vector3(x,y,z));
            // No isolated walkable NavMesh island. The dark physical bottom prevents shots
            // and accidental falls into the pit, but enemies launch without a nav agent.
            // Backing walls remain authoritative while the jagged art owns their presentation.
            void Edge(float a,float b,float A,float B)
            {
                float dx=Mathf.Abs(A-a),dz=Mathf.Abs(B-b);
                if(dx+dz<.015f)return;
                var pos=new Vector3(x+(a+A)*.5f,y+FissureBottom*.5f,z+(b+B)*.5f);
                var size=new Vector3(Mathf.Max(.16f,dx),-FissureBottom,Mathf.Max(.16f,dz));
                var backing=IBox("Fissure structural edge",pos,size,0x353431,true,"PortalDarkInterior");
                Unwalkable(backing);if(art)backing.GetComponent<Renderer>().enabled=false;
                // Player-only rim gates are installed after the bake, so the floor is not
                // a shortcut for the player, and the enemy's scripted jump is unobstructed.
                stops.Add(new Bounds(new Vector3(pos.x,y+1.6f,pos.z),new Vector3(size.x,3.2f,size.z)));
            }
            for(int i=0;i<FissureBands.Length;i++)
            {
                var band=FissureBands[i];float lo=-6+i,hi=lo+1;
                var bottom=IBox("Fissure dark bottom",new Vector3(x+(band.x+band.y)*.5f,y+FissureBottom-.07f,z+(lo+hi)*.5f),
                    new Vector3(band.y-band.x,.14f,1f),0x242522,true,"PortalDarkInterior");
                Unwalkable(bottom);if(art)bottom.GetComponent<Renderer>().enabled=false;
                // The authored mesh has an opaque dark bottom; the backing is for collision.
                Edge(band.x,lo,band.x,hi);Edge(band.y,lo,band.y,hi);
                if(i==0)Edge(band.x,lo,band.y,lo);
                else
                {
                    var previous=FissureBands[i-1];
                    Edge(previous.x,lo,band.x,lo);Edge(previous.y,lo,band.y,lo);
                }
                if(i==FissureBands.Length-1)Edge(band.x,hi,band.y,hi);
            }
            // No ramp and no air node inside: flying/massive mobs use the other entrances.
            foreach(float dz in new[]{-7.5f,7.5f})
                if(ClearPoint(new Vector3(x,y,z+dz),1.1f))AirNodes.Add(new Vector3(x,y+2.65f,z+dz));
        }

        // Register a safe landing on the pit's own level AFTER the complete industrial and outdoor
        // layouts. Spawn distance/path checking uses this reachable destination, not the abyss.
        static void FinalizeFissureSpawns()
        {
            var offsets=new[]{new Vector2(-5.1f,0),new Vector2(5.1f,0),
                new Vector2(-5.2f,-2.5f),new Vector2(5.2f,-2.5f),
                new Vector2(-5.2f,2.5f),new Vector2(5.2f,2.5f),
                new Vector2(0,-7.55f),new Vector2(0,7.55f)};
            int accepted=0;
            foreach(var center in pendingFissures)
            {
                Rect reserved=FissureRect(center.x,center.z);
                Vector2 xz=new Vector2(center.x,center.z);
                int startIndex=Mathf.Abs(Mathf.RoundToInt(center.x+center.z))%2;
                bool found=false;Vector3 landing=Vector3.zero;
                for(int k=0;k<offsets.Length;k++)
                {
                    var target=xz+offsets[(k+startIndex)%offsets.Length];
                    var p=new Vector3(target.x,center.y,target.y);
                    if(!ClearPoint(p,1.40f))continue;
                    var point=p+Vector3.up;
                    if(Spawns.Exists(q=>(q-point).sqrMagnitude<5.5f)||gatedSpawns.Exists(q=>(q-point).sqrMagnitude<5.5f))continue;
                    // Sample the projected jump corridor; ignore its own reserved fracture,
                    // but do not fling a mob through machines, walls or another floor cut.
                    bool clear=true;
                    for(int j=0;j<=8&&clear;j++)
                    {
                        Vector2 q=Vector2.Lerp(xz,target,j/8f);
                        foreach(var obstacle in Obstacles(center.y))
                            if(!obstacle.Equals(reserved)&&Inflate(obstacle,.90f).Contains(q)){clear=false;break;}
                        if(clear&&center.y< -2f)
                            foreach(var cut in basementCuts)if(Inflate(cut,1f).Contains(q)){clear=false;break;}
                    }
                    if(!clear)continue;
                    landing=point;found=true;break;
                }
                if(!found){Debug.LogWarning($"Sector Crest fissure: no safe landing near {center}");continue;}
                gatedSpawns.Add(landing);fissureLaunchFeet.Add(landing,new Vector3(center.x,center.y+FissureBottom+.20f,center.z));
                // The jump arc rises about 1.32 m above the local slab. The cellar
                // underside is 5.64 m above its floor; keep bulky actors below that ceiling.
                // The ordinary spawn picker already excludes boss/biohead fissure launches.
                portalClearance[landing]=new Vector2(1.7f,center.y< -2f?4.05f:4.7f);
                accepted++;
            }
            Debug.Log($"Sector Crest fissure landings {MapId}: {accepted}/{pendingFissures.Count}");
        }
    }
}
