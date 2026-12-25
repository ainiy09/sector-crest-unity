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
        static readonly List<Vector2> pendingFissures=new List<Vector2>();
        static readonly Dictionary<Vector3,Vector3> fissureLaunchFeet=new Dictionary<Vector3,Vector3>();
        static Rect FissureRect(float x,float z)=>R(x-3.5f,z-6,x+3.5f,z+6);
        static void AddFissureCuts(float x,float z,List<Rect> cuts)
        {
            for(int i=0;i<FissureBands.Length;i++)
                cuts.Add(R(x+FissureBands[i].x,z-6+i,x+FissureBands[i].y,z-5+i));
        }
        public static bool TryFissureLaunch(Vector3 spawnPoint,out Vector3 launchFeet)
            =>fissureLaunchFeet.TryGetValue(spawnPoint,out launchFeet);
        static float FissureShadeAt(Vector3 position)
        {
            if(position.y< -2.40f||position.y>1.4f)return 1f;
            foreach(var center in pendingFissures)
            {
                float localZ=position.z-center.y;
                if(localZ< -6||localZ>=6)continue;
                int index=Mathf.Clamp(Mathf.FloorToInt(localZ+6),0,FissureBands.Length-1);
                var band=FissureBands[index];float localX=position.x-center.x;
                if(localX<band.x-.10f||localX>band.y+.10f)continue;
                return Mathf.Lerp(.065f,1f,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(-.6f,1.4f,position.y)));
            }
            return 1f;
        }
        static void Fissure(float x,float z)
        {
            bool art=FissureArt(x,z);
            var reserved=FissureRect(x,z);Machinery.Add(reserved);pendingFissures.Add(new Vector2(x,z));
            // No isolated walkable NavMesh island. The dark physical bottom prevents shots
            // and accidental falls into the basement, but enemies launch without a nav agent.
            // Backing walls remain authoritative while the jagged art owns their presentation.
            void Edge(float a,float b,float A,float B)
            {
                float dx=Mathf.Abs(A-a),dz=Mathf.Abs(B-b);
                if(dx+dz<.015f)return;
                var pos=new Vector3(x+(a+A)*.5f,FissureBottom*.5f,z+(b+B)*.5f);
                var size=new Vector3(Mathf.Max(.16f,dx),-FissureBottom,Mathf.Max(.16f,dz));
                var backing=IBox("Fissure structural edge",pos,size,0x353431,true,"PortalDarkInterior");
                Unwalkable(backing);if(art)backing.GetComponent<Renderer>().enabled=false;
                // Player-only rim gates are installed after the bake, so the floor is not
                // a shortcut for the player, and the enemy's scripted jump is unobstructed.
                stops.Add(new Bounds(new Vector3(pos.x,1.6f,pos.z),new Vector3(size.x,3.2f,size.z)));
            }
            for(int i=0;i<FissureBands.Length;i++)
            {
                var band=FissureBands[i];float lo=-6+i,hi=lo+1;
                var bottom=IBox("Fissure dark bottom",new Vector3(x+(band.x+band.y)*.5f,FissureBottom-.07f,z+(lo+hi)*.5f),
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
            AirNodes.Add(new Vector3(x,2.65f,z-7.5f));AirNodes.Add(new Vector3(x,2.65f,z+7.5f));
        }

        // Register a safe landing on the main level AFTER the complete industrial and outdoor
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
                Rect reserved=FissureRect(center.x,center.y);
                int startIndex=Mathf.Abs(Mathf.RoundToInt(center.x+center.y))%2;
                bool found=false;Vector3 landing=Vector3.zero;
                for(int k=0;k<offsets.Length;k++)
                {
                    var target=center+offsets[(k+startIndex)%offsets.Length];
                    var p=new Vector3(target.x,0,target.y);
                    if(!ClearPoint(p,1.40f))continue;
                    var point=p+Vector3.up;
                    if(Spawns.Exists(q=>(q-point).sqrMagnitude<5.5f)||gatedSpawns.Exists(q=>(q-point).sqrMagnitude<5.5f))continue;
                    // Sample the projected jump corridor; ignore its own reserved fracture,
                    // but do not fling a mob through machines, walls or another floor cut.
                    bool clear=true;
                    for(int j=0;j<=8&&clear;j++)
                    {
                        Vector2 q=Vector2.Lerp(center,target,j/8f);
                        foreach(var obstacle in Machinery)
                            if(!obstacle.Equals(reserved)&&Inflate(obstacle,.90f).Contains(q)){clear=false;break;}
                    }
                    if(!clear)continue;
                    landing=point;found=true;break;
                }
                if(!found){Debug.LogWarning($"Sector Crest fissure: no safe landing near {center}");continue;}
                gatedSpawns.Add(landing);fissureLaunchFeet.Add(landing,new Vector3(center.x,FissureBottom+.20f,center.y));
                accepted++;
            }
            Debug.Log($"Sector Crest fissure landings {MapId}: {accepted}/{pendingFissures.Count}");
        }
    }
}
