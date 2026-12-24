using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
namespace SectorCrest.DrummerKit
{
    [DisallowMultipleComponent]
    public sealed class DrummerHitboxes : MonoBehaviour
    {
        [Serializable] sealed class Shape {public string bone,label,kind;public float[] vertices;public int[] triangles;}
        [Serializable] sealed class Profile {public int variant;public float sourceHeight;public Shape[] shapes;}
        [SerializeField] int variant;
        [SerializeField] bool mirrorX=true;
        [SerializeField] List<DrummerHitZone> zones=new List<DrummerHitZone>();
        public int Variant=>variant;
        public IReadOnlyList<DrummerHitZone> Zones=>zones;
        public static string Canonical(string name)
        {
            var s=new StringBuilder();foreach(char c in name??string.Empty)if(char.IsLetterOrDigit(c))s.Append(char.ToLowerInvariant(c));return s.ToString();
        }
        public static Transform FindBone(Transform root,string name)
        {
            string key=Canonical(name);Transform found=null;
            foreach(var x in root.GetComponentsInChildren<Transform>(true))
            {
                if(x.name==name)return x;
                if(Canonical(x.name)==key){if(found)throw new InvalidOperationException("Ambiguous rig bone "+name);found=x;}
            }
            return found;
        }
        // Called before starting animation. This is a damage-zone shell only; movement collider separately remains on the host actor.
        public static DrummerHitboxes Build(GameObject model,int variant,bool mirrorX=true)
        {
            if(!model || variant<1 || variant>2)throw new ArgumentException("Expected model and variant 1 or 2");
            var data=Resources.Load<TextAsset>("DrummerKit/DrummerVariant"+variant);
            if(!data)throw new InvalidOperationException("Hitbox profile missing for variant "+variant);
            var p=JsonUtility.FromJson<Profile>(data.text);
            if(p==null || p.variant!=variant || p.shapes==null || p.shapes.Length==0)throw new InvalidOperationException("Invalid Drummer profile");
            var handles=new Dictionary<string,Transform>();var kinds=new Dictionary<string,DrummerHitKind>();
            foreach(var s in p.shapes)
            {
                if(s.vertices==null || s.vertices.Length<12 || s.vertices.Length%3!=0 || s.triangles==null || s.triangles.Length<12 || s.triangles.Length%3!=0 || s.triangles.Length/3>255)throw new InvalidOperationException("Invalid shape "+s.label);
                foreach(int i in s.triangles)if(i<0||i>=s.vertices.Length/3)throw new InvalidOperationException("Invalid index "+s.label);
                var bone=FindBone(model.transform,s.bone);
                if(!bone)throw new InvalidOperationException("Bone missing: "+s.bone);
                handles[s.label]=bone;
                if(!Enum.TryParse<DrummerHitKind>(s.kind,out var kind))throw new InvalidOperationException("Unknown Drummer zone "+s.kind);
                kinds[s.label]=kind;
            }
            var result=model.GetComponent<DrummerHitboxes>();if(!result)result=model.AddComponent<DrummerHitboxes>();
            var old=new Dictionary<string,DrummerHitZone>();foreach(var z in model.GetComponentsInChildren<DrummerHitZone>(true))if(!old.ContainsKey(z.Label??""))old.Add(z.Label??"",z);
            result.zones.Clear();bool sameHand=result.mirrorX==mirrorX;result.variant=variant;result.mirrorX=mirrorX;
            foreach(var s in p.shapes)
            {
                if(!old.TryGetValue(s.label,out var zone)||!zone)
                {
                    var child=new GameObject("HB_"+s.label);zone=child.AddComponent<DrummerHitZone>();
                }
                zone.transform.SetParent(handles[s.label],false);zone.gameObject.layer=model.layer;zone.gameObject.SetActive(true);
                var mc=zone.GetComponent<MeshCollider>();if(!mc)mc=zone.gameObject.AddComponent<MeshCollider>();
                string meshName=$"Drummer{variant}_{s.label}_{(mirrorX?"LH":"RH")}";
                if(!sameHand || !mc.sharedMesh || mc.sharedMesh.name!=meshName)
                {
                    var m=new Mesh{name=meshName};var pts=new Vector3[s.vertices.Length/3];
                    for(int i=0;i<pts.Length;i++)pts[i]=new Vector3((mirrorX?-1:1)*s.vertices[i*3],s.vertices[i*3+1],s.vertices[i*3+2]);
                    int[] tris=(int[])s.triangles.Clone();if(mirrorX)for(int i=0;i<tris.Length;i+=3){int a=tris[i];tris[i]=tris[i+1];tris[i+1]=a;}
                    m.vertices=pts;m.triangles=tris;m.RecalculateNormals();m.RecalculateBounds();mc.sharedMesh=m;
                }
                mc.convex=true;mc.isTrigger=true;
                zone.Bind(s.label,kinds[s.label],mc);result.zones.Add(zone);old.Remove(s.label);
            }
            foreach(var z in old.Values)if(z){z.gameObject.SetActive(false);if(Application.isPlaying)Destroy(z.gameObject);else DestroyImmediate(z.gameObject);}
            return result;
        }
        // Contact anchor is the lowest surface of the moving ram shell, not the midpoint of the head or body.
        public Vector3 ContactPoint(Vector3 fallback)
        {
            float low=float.PositiveInfinity;Vector3 sum=Vector3.zero;int count=0;
            foreach(var z in zones)
            {
                if(!z || !z.HitCollider || !z.HitCollider.sharedMesh)continue;
                if(variant==1&&!Canonical(z.Label).Contains("righthand"))continue;
                if(variant==2&&!Canonical(z.Label).StartsWith("bone027"))continue;
                foreach(var v in z.HitCollider.sharedMesh.vertices)
                {
                    var p=z.transform.TransformPoint(v);
                    if(p.y<low-.015f){low=p.y;sum=p;count=1;}
                    else if(Mathf.Abs(p.y-low)<.015f){sum+=p;count++;}
                }
            }
            return count>0?sum/count:fallback;
        }
    }
}
