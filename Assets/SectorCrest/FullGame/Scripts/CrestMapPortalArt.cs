using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.FullGame
{
    // Geometry-only dressing for the existing enemy-only ingress and fissure openings.
    // No Collider or navigation input is added. Original aperture, spawn positions,
    // ramps, walls and player-only blockers remain authoritative.
    public static partial class CrestMap
    {
        [Serializable] sealed class PortalArtPack { public PortalArtTemplate[] templates; }
        [Serializable] sealed class PortalArtTemplate
        {
            public string kind; public int variant; public float width,height;
            public PortalArtBatch[] batches;
        }
        [Serializable] sealed class PortalArtBatch
        {
            public string category; public int color;
            public float[] xyz,uv;
            public int[] triangles;
        }

        static GameObject portalArtOwnerRoot;
        static CrestIndustrialDressingResources portalArtOwner;
        static PortalArtPack portalArtData;
        static readonly Dictionary<(string,int),Mesh[]> portalArtMeshes=new Dictionary<(string,int),Mesh[]>();

        static bool LoadPortalArt()
        {
            if(portalArtOwnerRoot==Root) return portalArtData!=null;
            portalArtOwnerRoot=Root; portalArtData=null; portalArtOwner=null; portalArtMeshes.Clear();
            if(!Root) return false;
            var asset=Resources.Load<TextAsset>("SectorCrest/Industrial/PortalArt");
            if(!asset) { Debug.LogWarning("Sector Crest portal art data not found: using base ingress geometry."); return false; }
            try
            {
                portalArtData=JsonUtility.FromJson<PortalArtPack>(asset.text);
                if(portalArtData?.templates==null) { portalArtData=null; return false; }
                portalArtOwner=Root.GetComponent<CrestIndustrialDressingResources>();
                if(!portalArtOwner)portalArtOwner=Root.AddComponent<CrestIndustrialDressingResources>();
                return true;
            }
            catch(Exception e)
            {
                portalArtData=null; Debug.LogWarning("Sector Crest portal art: "+e.Message); return false;
            }
        }

        static Mesh[] PortalArtMeshes(PortalArtTemplate template)
        {
            var key=(template.kind,template.variant);
            if(portalArtMeshes.TryGetValue(key,out var meshes))return meshes;
            var batches=template.batches;if(batches==null||batches.Length==0)return null;
            // Validate every material batch before creating objects. Missing or corrupt artwork
            // leaves the original trim active rather than leaving a partially dressed portal.
            foreach(var b in batches)
            {
                if(b==null||b.xyz==null||b.uv==null||b.triangles==null||
                    b.xyz.Length%3!=0||b.xyz.Length<9||b.uv.Length!=b.xyz.Length/3*2||
                    b.triangles.Length%3!=0||b.triangles.Length<3)return null;
                int count=b.xyz.Length/3;
                foreach(float f in b.xyz)if(!float.IsFinite(f))return null;
                foreach(float f in b.uv)if(!float.IsFinite(f))return null;
                foreach(int i in b.triangles)if(i<0||i>=count)return null;
            }
            meshes=new Mesh[batches.Length];
            for(int j=0;j<batches.Length;j++)
            {
                var b=batches[j];int count=b.xyz.Length/3;
                var vertices=new Vector3[count];var uv=new Vector2[count];
                for(int i=0;i<count;i++)
                {
                    vertices[i]=new Vector3(b.xyz[i*3],b.xyz[i*3+1],b.xyz[i*3+2]);
                    uv[i]=new Vector2(b.uv[i*2],b.uv[i*2+1]);
                }
                var mesh=portalArtOwner.Own(new Mesh{name="SC mapped Portal "+template.kind+" "+template.variant+" "+j,hideFlags=HideFlags.DontSave});
                if(count>65535)mesh.indexFormat=IndexFormat.UInt32;
                mesh.vertices=vertices;mesh.uv=uv;mesh.triangles=b.triangles;
                mesh.RecalculateNormals();mesh.RecalculateBounds();mesh.RecalculateTangents();
                mesh.UploadMeshData(true);meshes[j]=mesh;
            }
            portalArtMeshes.Add(key,meshes);return meshes;
        }

        static bool PlacePortalArt(string kind,Vector3 position,Quaternion rotation,float width,float height)
        {
            if(!LoadPortalArt())return false;
            int variant=Mathf.Abs(Mathf.RoundToInt(position.x+position.y+position.z))%3;
            PortalArtTemplate template=null;
            foreach(var t in portalArtData.templates)
                if(t!=null&&t.kind==kind&&t.variant==variant){template=t;break;}
            if(template==null||template.width<.01f||template.height<.01f)return false;
            var meshes=PortalArtMeshes(template);if(meshes==null)return false;
            // Meshes remain shared for this map, with per-opening transforms handling the
            // reduced basement height. Fissures do not scale: their footprints are 7x12 m.
            var scale=kind=="fissure"?new Vector3(width/template.width,1,height/template.height):
                new Vector3(width/template.width,height/template.height,1);
            for(int j=0;j<meshes.Length;j++)
            {
                var batch=template.batches[j];var go=new GameObject("Portal Art "+kind+" "+variant+" "+j);
                go.transform.SetParent(geo,false);go.transform.SetPositionAndRotation(position,rotation);
                go.transform.localScale=scale;
                go.AddComponent<MeshFilter>().sharedMesh=meshes[j];go.AddComponent<MeshRenderer>();
                CrestIndustrialLook.Apply(go,batch.color,batch.category);
            }
            return true;
        }

        // n points out of the arena; local +Z leads into the original L-shaped tunnel.
        static bool PortalArt(Vector3 origin,Vector3 n,float w,float h,bool broad)
            =>PlacePortalArt(broad?"wall":"vent",origin,Quaternion.LookRotation(n,Vector3.up),w,h);
        static bool FissureArt(float x,float z,float y)
            =>PlacePortalArt("fissure",new Vector3(x,y,z),Quaternion.identity,7f,12f);
    }
}
