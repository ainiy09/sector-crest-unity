using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SectorCrest.PlayerKit
{
    // Pure presentation. Role is read from the existing server-owned actor NetworkVariable;
    // no extra network objects, physics, collision, talents or damage paths.
    [DisallowMultipleComponent]
    public sealed class CrestClassModuleVisual : MonoBehaviour
    {
        const string ResourcePath="SectorCrest/PlayerKit/ClassModules";
        [Serializable] sealed class Part
        {
            public string name;
            public float[] color;
            public float metallic,smoothness;
            public bool accent;
            public int[] indices;
        }
        [Serializable] sealed class RoleModel { public string name;public float[] vertices,normals;public Part[] parts; }
        [Serializable] sealed class Catalog {public int version;public string bone;public RoleModel[] roles;}
        sealed class Cached
        {
            public Mesh mesh;
            public Material[] materials;
        }
        static readonly string[] Names={"assault","bastion","medic","engineer","ghost","demolisher"};
        static Catalog catalog;
        static Cached[] cache=new Cached[6];
        static bool attempted;
        Transform anchor;
        GameObject equipment;
        MeshRenderer equipmentRenderer;
        int role=-2;
        bool shadow;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCache()
        {
            foreach(var c in cache)if(c!=null)
            {
                if(c.mesh)Destroy(c.mesh);
                if(c.materials!=null)foreach(var m in c.materials)if(m)Destroy(m);
            }
            cache=new Cached[6];catalog=null;attempted=false;
        }

        public void Bind(GameObject model)
        {
            if(!model)return;
            anchor=PlayerPhysicalSkeleton.Find(model.transform,"Spine2");
        }
        public void Apply(int classRole,bool shadowOnly)
        {
            if(!anchor)return;
            if(classRole!=role)
            {
                if(equipment)
                {
                    equipment.SetActive(false);Destroy(equipment);
                }
                role=classRole;equipment=null;equipmentRenderer=null;
                if(role>=0&&role<Names.Length)
                {
                    var c=Get(role);
                    if(c!=null)
                    {
                        equipment=new GameObject("ClassModule_"+Names[role]);
                        equipment.layer=anchor.gameObject.layer;
                        equipment.transform.SetParent(anchor,false);
                        equipment.AddComponent<MeshFilter>().sharedMesh=c.mesh;
                        equipmentRenderer=equipment.AddComponent<MeshRenderer>();
                        equipmentRenderer.sharedMaterials=c.materials;
                        equipmentRenderer.receiveShadows=true;
                    }
                }
                shadow=!shadowOnly;
            }
            if(equipmentRenderer&&shadow!=shadowOnly)
            {
                shadow=shadowOnly;
                equipmentRenderer.shadowCastingMode=shadowOnly?ShadowCastingMode.ShadowsOnly:ShadowCastingMode.On;
            }
        }
        static Cached Get(int index)
        {
            if(cache[index]!=null)return cache[index];
            if(!attempted)
            {
                attempted=true;
                var text=Resources.Load<TextAsset>(ResourcePath);
                try{if(text)catalog=JsonUtility.FromJson<Catalog>(text.text);}
                catch(Exception e){Debug.LogWarning("Class modules: invalid catalogue "+e.Message);}
                if(catalog==null||catalog.version!=1||catalog.bone!="Spine2"||catalog.roles==null||catalog.roles.Length!=Names.Length)
                {
                    Debug.LogWarning("Class modules: visual catalogue missing or incompatible; actor remains unchanged.");
                    catalog=null;
                }
            }
            if(catalog==null)return null;
            var r=catalog.roles[index];
            if(r==null||r.name!=Names[index]||r.vertices==null||r.normals==null||r.vertices.Length%3!=0||r.vertices.Length!=r.normals.Length||r.vertices.Length<9||r.parts==null||r.parts.Length<1)return null;
            int n=r.vertices.Length/3;
            var vs=new Vector3[n];var ns=new Vector3[n];
            for(int i=0;i<n;i++)
            {
                vs[i]=new Vector3(r.vertices[i*3],r.vertices[i*3+1],r.vertices[i*3+2]);
                ns[i]=new Vector3(r.normals[i*3],r.normals[i*3+1],r.normals[i*3+2]);
            }
            foreach(var p in r.parts)
            {
                if(p==null||p.color==null||p.color.Length!=3||p.indices==null||p.indices.Length%3!=0)return null;
                foreach(int i in p.indices)if(i<0||i>=n)return null;
            }
            Shader shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)shader=Shader.Find("Standard");
            if(!shader){Debug.LogWarning("Class modules: no supported lit shader.");return null;}
            var mesh=new Mesh{name="CrestClassModule_"+r.name};
            if(n>65535)mesh.indexFormat=IndexFormat.UInt32;
            mesh.vertices=vs;mesh.normals=ns;mesh.subMeshCount=r.parts.Length;
            var materials=new Material[r.parts.Length];
            for(int i=0;i<r.parts.Length;i++)
            {
                var p=r.parts[i];mesh.SetTriangles(p.indices,i,false);
                var m=new Material(shader){name="ClassModule_"+p.name};
                var c=new Color(p.color[0],p.color[1],p.color[2],1);
                if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",c);
                if(m.HasProperty("_Color"))m.SetColor("_Color",c);
                if(m.HasProperty("_Metallic"))m.SetFloat("_Metallic",p.metallic);
                if(m.HasProperty("_Smoothness"))m.SetFloat("_Smoothness",p.smoothness);
                if(m.HasProperty("_Glossiness"))m.SetFloat("_Glossiness",p.smoothness);
                if(p.accent&&m.HasProperty("_EmissionColor"))
                {
                    m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*.18f);
                }
                materials[i]=m;
            }
            mesh.RecalculateBounds();mesh.UploadMeshData(true);
            cache[index]=new Cached{mesh=mesh,materials=materials};
            return cache[index];
        }
        void OnDestroy(){if(equipment)Destroy(equipment);}
    }
}
