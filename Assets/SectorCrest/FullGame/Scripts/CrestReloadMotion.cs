using System;
using System.Collections.Generic;
using UnityEngine;
using Object=UnityEngine.Object;

namespace SectorCrest.FullGame
{
    // Cosmetic timeline, driven by the server reload duration. Data is in the Arsenal prefab's
    // normalized viewmodel frame (+Z forward) before scale/FOV/recoil are applied.
    internal sealed class CrestReloadMotion
    {
        internal readonly Vector3 Muzzle, Contact, Travel, Service;
        readonly Vector3 tilt, partTurn;
        readonly float seize, outAt, inAt, seat, check, recovery;
        readonly Vector4[] shells; // median-free bounds signature: center Y/Z, width X, height Y.
        CrestReloadMotion(Vector3 muzzle, Vector3 contact, Vector3 travel, Vector3 service,
            Vector3 tilt, Vector3 partTurn, float seize, float outAt, float inAt,
            float seat, float check, float recovery, params Vector4[] shells)
        {
            Muzzle=muzzle; Contact=contact; Travel=travel; Service=service;
            this.tilt=tilt; this.partTurn=partTurn; this.seize=seize;this.outAt=outAt;
            this.inAt=inAt;this.seat=seat;this.check=check;this.recovery=recovery;
            this.shells=shells;
        }
        static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
        internal float[] AudioMarks()=>new[]{seize,outAt,seat,check};
        internal static CrestReloadMotion For(string id)
        {
            switch(id)
            {
                case "iskra": return new CrestReloadMotion(V(0,.046f,.165f),V(-.022f,-.099f,-.094f),V(-.045f,-.130f,-.051f),V(-.021f,.064f,-.052f),V(8,-6,20),V(-10,9,-12),.16f,.31f,.53f,.70f,.84f,.92f);
                case "shmel": return new CrestReloadMotion(V(0,.044f,.289f),V(-.018f,-.071f,.023f),V(-.065f,-.165f,-.038f),V(-.031f,.033f,-.019f),V(10,-6,23),V(-17,5,-12),.18f,.34f,.51f,.72f,.82f,.92f,new Vector4(-.063f,.024f,.028f,.101f));
                case "grom": return new CrestReloadMotion(V(0,.034f,.384f),V(-.036f,-.020f,.107f),V(-.045f,-.090f,-.029f),V(-.029f,.011f,.095f),V(22,-6,21),V(17,0,-13),.18f,.34f,.50f,.69f,.82f,.90f);
                case "impuls": return new CrestReloadMotion(V(0,.040f,.379f),V(-.027f,-.086f,.009f),V(-.064f,-.152f,-.035f),V(-.025f,.012f,-.080f),V(12,-5,20),V(-18,10,-10),.17f,.34f,.52f,.71f,.81f,.91f);
                case "razlom": return new CrestReloadMotion(V(0,.026f,.402f),V(-.034f,-.021f,.090f),V(-.122f,-.031f,.020f),V(-.018f,.062f,.111f),V(14,-10,31),V(0,0,-30),.22f,.39f,.53f,.74f,.85f,.93f);
                case "relsa": return new CrestReloadMotion(V(0,.029f,.437f),V(-.033f,-.030f,-.155f),V(-.047f,-.125f,-.033f),V(-.019f,.019f,-.126f),V(16,-9,24),V(12,-18,-21),.21f,.36f,.51f,.76f,.84f,.93f);
                case "vihr": return new CrestReloadMotion(V(0,-.001f,.400f),V(-.084f,-.091f,.081f),V(-.080f,-.162f,-.027f),V(-.046f,.010f,.023f),V(12,-6,13),V(-7,0,-12),.25f,.40f,.54f,.75f,.86f,.94f,new Vector4(-.0705f,.0815f,.202f,.095f));
                case "granit": return new CrestReloadMotion(V(0,.008f,.351f),V(-.079f,-.014f,.093f),V(-.130f,-.040f,0),V(-.058f,.037f,.041f),V(16,-11,32),V(6,0,-40),.21f,.37f,.54f,.73f,.84f,.94f);
                case "peklo": return new CrestReloadMotion(V(0,.024f,.382f),V(-.041f,-.077f,-.106f),V(-.082f,-.115f,-.010f),V(-.046f,.023f,.002f),V(20,-3,19),V(0,0,-25),.22f,.39f,.53f,.74f,.85f,.93f);
                case "plazmator": return new CrestReloadMotion(V(0,.014f,.367f),V(-.039f,-.055f,.137f),V(-.090f,-.125f,.030f),V(-.031f,-.010f,.099f),V(11,-8,28),V(-12,10,-25),.21f,.40f,.55f,.76f,.88f,.95f,new Vector4(-.050f,.139f,.042f,.040f));
                case "kriostaz": return new CrestReloadMotion(V(0,.028f,.365f),V(-.034f,-.025f,.045f),V(-.115f,-.049f,.026f),V(-.032f,.001f,.086f),V(9,-10,29),V(12,0,-31),.20f,.38f,.51f,.73f,.87f,.95f,new Vector4(-.016f,.0455f,.046f,.064f),new Vector4(-.0105f,.0455f,.034f,.053f));
                case "grozovoy-kontur": return new CrestReloadMotion(V(0,.021f,.370f),V(-.048f,.031f,.076f),V(-.104f,-.062f,.096f),V(-.011f,.045f,.177f),V(15,-13,27),V(3,18,-23),.19f,.35f,.48f,.69f,.84f,.94f);
                default: return new CrestReloadMotion(V(0,.05f,.4f),V(-.04f,-.07f,.04f),V(-.07f,-.12f,0),V(-.03f,.02f,0),V(12,-8,20),V(0,0,-20),.19f,.34f,.51f,.72f,.84f,.94f);
            }
        }
        static float Rise(float t,float a,float b)=>Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(a,b,t));
        internal readonly struct Frame
        {
            internal readonly Vector3 Hand, Part, PartEuler, GunEuler;
            internal readonly float Clench, Roll, Dip;
            internal readonly bool ShowPart;
            internal Frame(Vector3 hand,Vector3 part,Vector3 partEuler,Vector3 gunEuler,float clench,float roll,float dip,bool show)
            {Hand=hand;Part=part;PartEuler=partEuler;GunEuler=gunEuler;Clench=clench;Roll=roll;Dip=dip;ShowPart=show;}
        }
        internal Frame Sample(float t,bool empty,Vector3 idle,Vector3 contact,bool detachable)
        {
            float reach=Rise(t,.03f,seize), withdraw=Rise(t,seize,outAt);
            float returnWithPart=Rise(t,inAt,seat), removal=withdraw*(1-returnWithPart);
            float recoveryMix=Rise(t,recovery,1);
            float service=Rise(t,seat,check)*(1-recoveryMix);
            Vector3 hand=Vector3.Lerp(idle,contact,reach);
            var part=Travel*removal;
            part.x-=.023f*Mathf.Sin(removal*Mathf.PI);
            // With a real loose part, the support hand follows it along exactly the same path.
            if(detachable)hand+=part;
            else hand+=part*.56f;
            hand=Vector3.Lerp(hand,Service+(empty?Vector3.back*.025f:Vector3.zero),service*(empty?1f:.72f));
            hand=Vector3.Lerp(hand,idle,recoveryMix);
            float dip=Rise(t,0,seize)*(1-Rise(t,seat,1));
            return new Frame(hand,part,partTurn*removal,tilt*dip,
                Mathf.Lerp(1f,detachable?.86f:.65f,reach*(1-recoveryMix)),dip*16,.075f*dip,
                !detachable || t<outAt+.015f || t>=inAt-.01f);
        }

        // Match disconnected islands by calibrated geometric signature, never by file vertex index.
        // Mirroring the importer (X) does not change any component signature. No triangle is cut.
        internal Transform Bind(Transform model,Transform mount,List<Mesh> owned,bool arsenal)
        {
            foreach(var node in model.GetComponentsInChildren<Transform>(true))
            {
                string key=node.name.ToLowerInvariant().Replace(" ","").Replace("_","").Replace("-","");
                if((key=="magazine" || key=="weaponmagazine" || key=="reloadmodule") && node!=model
                    && node.GetComponentInChildren<MeshRenderer>(true))return node;
            }
            if(!arsenal || shells.Length==0)return null;
            var filter=model.GetComponentInChildren<MeshFilter>(true);
            if(!filter || !filter.sharedMesh || !filter.sharedMesh.isReadable)return null;
            var source=filter.sharedMesh;
            var verts=source.vertices;
            if(verts.Length<16)return null;
            int[] p=new int[verts.Length];
            Vector3[] space=new Vector3[verts.Length];
            var weld=new Dictionary<Vector3Int,int>();
            var identity=mount.worldToLocalMatrix*filter.transform.localToWorldMatrix;
            for(int i=0;i<verts.Length;i++)
            {
                p[i]=i;space[i]=identity.MultiplyPoint3x4(verts[i]);
                Vector3 v=space[i]*100000f;
                var k=new Vector3Int(Mathf.RoundToInt(v.x),Mathf.RoundToInt(v.y),Mathf.RoundToInt(v.z));
                if(weld.TryGetValue(k,out int j))Join(p,i,j);else weld.Add(k,i);
            }
            var sub=new int[source.subMeshCount][];
            for(int s=0;s<sub.Length;s++)
            {
                if(source.GetTopology(s)!=MeshTopology.Triangles)return null;
                var tris=source.GetTriangles(s);sub[s]=tris;
                for(int i=0;i<tris.Length;i+=3){Join(p,tris[i],tris[i+1]);Join(p,tris[i],tris[i+2]);}
            }
            var bounds=new Dictionary<int,Bounds>();
            for(int i=0;i<space.Length;i++)
            {
                int root=Root(p,i);
                if(bounds.TryGetValue(root,out Bounds b))b.Encapsulate(space[i]);else b=new Bounds(space[i],Vector3.zero);
                bounds[root]=b;
            }
            var keep=new HashSet<int>();
            foreach(var sig in shells)
            {
                int selected=-1;float score=.012f;
                foreach(var kv in bounds)
                {
                    if(keep.Contains(kv.Key))continue;
                    var b=kv.Value;
                    float dist=Mathf.Abs(b.center.y-sig.x)+Mathf.Abs(b.center.z-sig.y)+Mathf.Abs(b.size.x-sig.z)+Mathf.Abs(b.size.y-sig.w);
                    if(dist<score){selected=kv.Key;score=dist;}
                }
                if(selected==-1)return null; // No partial assembly for a compound module.
                keep.Add(selected);
            }
            List<int>[] fixedTriangles=new List<int>[sub.Length], looseTriangles=new List<int>[sub.Length];
            int looseCount=0,allCount=0;
            for(int s=0;s<sub.Length;s++)
            {
                var a=fixedTriangles[s]=new List<int>(sub[s].Length);var b=looseTriangles[s]=new List<int>();
                for(int i=0;i<sub[s].Length;i+=3)
                {var list=keep.Contains(Root(p,sub[s][i]))?b:a;list.Add(sub[s][i]);list.Add(sub[s][i+1]);list.Add(sub[s][i+2]);}
                looseCount+=b.Count;allCount+=sub[s].Length;
            }
            if(looseCount<24 || looseCount>allCount*.40f)return null;
            var render=filter.GetComponent<MeshRenderer>();
            if(!render)return null;
            var pivot=CrestVisualFactory.Group(mount,"CrestReloadModule",Contact);
            var part=CrestVisualFactory.Group(filter.transform,"CrestReloadModuleMesh",Vector3.zero);
            part.gameObject.layer=render.gameObject.layer;
            part.SetParent(pivot,true);
            var partRender=part.gameObject.AddComponent<MeshRenderer>();
            partRender.sharedMaterials=render.sharedMaterials;
            partRender.shadowCastingMode=render.shadowCastingMode;partRender.receiveShadows=render.receiveShadows;
            var body=Object.Instantiate(source);var module=Object.Instantiate(source);
            body.name=source.name+" Runtime Body";module.name=source.name+" Runtime Module";
            for(int s=0;s<sub.Length;s++){body.SetTriangles(fixedTriangles[s],s,false);module.SetTriangles(looseTriangles[s],s,false);}
            body.bounds=source.bounds;module.bounds=source.bounds;
            owned.Add(body);owned.Add(module);
            filter.sharedMesh=body;part.gameObject.AddComponent<MeshFilter>().sharedMesh=module;
            return pivot;
        }
        static int Root(int[] p,int i){while(i!=p[i]){p[i]=p[p[i]];i=p[i];}return i;}
        static void Join(int[] p,int i,int j){i=Root(p,i);j=Root(p,j);if(i!=j)p[j]=i;}
    }
}
