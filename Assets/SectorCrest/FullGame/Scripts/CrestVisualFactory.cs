using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Dimensions/colors follow assets-and-loot.js and procedural-models.js from browser 6.11.
    public static class CrestVisualFactory
    {
        static readonly Dictionary<string,GameObject> templates=new Dictionary<string,GameObject>();
        static Transform cache;
        static readonly Dictionary<int,Material> paint=new Dictionary<int,Material>();
        public static Material Paint(int rgb)
        {
            if(paint.TryGetValue(rgb,out var mat) && mat)return mat;
            mat=new Material(Shader.Find("Universal Render Pipeline/Lit")??Shader.Find("Standard"));mat.color=CrestData.Color(rgb);if(mat.HasProperty("_Smoothness"))mat.SetFloat("_Smoothness",.32f);paint[rgb]=mat;return mat;
        }
        public static Transform Group(Transform parent,string name,Vector3 at)
        {var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=at;return t;}
        public static GameObject Box(Transform parent,Vector3 at,Vector3 size,int color,string name="Panel")
        {var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localScale=size;go.GetComponent<Collider>().enabled=false;Object.Destroy(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=Paint(color);return go;}
        public static GameObject Oval(Transform parent,Vector3 at,Vector3 size,int color,string name="Tissue")
        {var go=GameObject.CreatePrimitive(PrimitiveType.Sphere);go.name=name;go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localScale=size;go.GetComponent<Collider>().enabled=false;Object.Destroy(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=Paint(color);return go;}
        public static GameObject Tube(Transform parent,Vector3 at,float radius,float length,int color,bool forward=false)
        {var go=GameObject.CreatePrimitive(PrimitiveType.Cylinder);go.name="Cylinder";go.transform.SetParent(parent,false);go.transform.localPosition=at;go.transform.localScale=new Vector3(radius*2,length/2,radius*2);if(forward)go.transform.localRotation=Quaternion.Euler(90,0,0);go.GetComponent<Collider>().enabled=false;Object.Destroy(go.GetComponent<Collider>());go.GetComponent<Renderer>().sharedMaterial=Paint(color);return go;}
        public static void Bone(Transform parent,Vector3 a,Vector3 b,float radius,int color)
        {var go=Tube(parent,(a+b)*.5f,radius,(b-a).magnitude,color);go.transform.localRotation=Quaternion.FromToRotation(Vector3.up,(b-a).normalized);}
        public static GameObject CustomGun(int index)
        {
            string id=CrestData.WeaponIds[index];
            var library=CrestVisualLibrary.Current;
            if(id=="iskra" && library)
            {
                var old=library.Find("weapon/iskra");
                if(old!=null && old.prefab && old.clips!=null && old.clips.Length>0)return null;
            }
            return Resources.Load<GameObject>("SectorCrest/FullGame/Arsenal/"+id);
        }
        public static GameObject Weapon(int index,Transform parent,bool view=false)
        {
            var root=Group(parent,"Weapon_"+CrestData.WeaponIds[index],Vector3.zero);var custom=CustomGun(index);
            if(custom)
            {
                Object.Instantiate(custom,root,false);
                return root.gameObject;
            }
            var imported=CrestVisualLibrary.Spawn("weapon/"+CrestData.WeaponIds[index],root,out var entry);
            if(imported)
            {
                if(!view || index!=0)foreach(var t in imported.GetComponentsInChildren<Transform>(true))if(t.name=="IskraHands" || t.name=="IskraSpareMagazine")t.gameObject.SetActive(false);
                if(view && index==0){root.localScale*=CrestData.Weapon(index)["viewScale"].F(1.9f);root.localRotation=Quaternion.Euler(0,180,0);}
                else
                {
                    var b=CrestVisualLibrary.BoundsOf(imported);var fitted=CrestVisualLibrary.Fit(imported,root,.47f+.045f*index,false,false);
                    // glTFast mirrors X; reverse the browser yaw when normalizing longitudinal guns.
                    root.localRotation=Quaternion.Euler(0,b.size.x>b.size.z?-90:index==2 || index==3 || index==4?0:180,0);
                }
                if(view){var player=imported.AddComponent<CrestModelAnimation>();player.Bind(entry.clips);}
            }
            else BuildGun(root,index);
            return root.gameObject;
        }
        static void BuildGun(Transform root,int index)
        {
            var data=CrestData.Weapon(index);int color=data["color"].I(0xffaa44);string effect=data["effect"].S();string type=data["type"].S();
            Box(root,Vector3.zero,new Vector3(.19f,.17f,.54f),0x242b2c);Box(root,new Vector3(0,-.095f,-.13f),new Vector3(.10f,.21f,.12f),0x42545b);
            Box(root,new Vector3(0,.08f,-.13f),new Vector3(.19f,.055f,.21f),color);
            if(effect!="")
            {
                Tube(root,new Vector3(0,.018f,.27f),.064f,.36f,0x676c65,true);
                foreach(int side in new[]{-1,1}){Box(root,new Vector3(side*.11f,.015f,.19f),new Vector3(.04f,.12f,.42f),color);if(effect=="ice")Tube(root,new Vector3(side*.11f,.055f,-.06f),.049f,.25f,color,true);if(effect=="chain")Box(root,new Vector3(side*.12f,.07f,.42f),new Vector3(.035f,.07f,.21f),color);}
                for(int n=0;n<3;n++)Tube(root,new Vector3(0,.018f,.22f+n*.09f),effect=="plasma"?.095f:.074f,.04f,color,true);
                Box(root,new Vector3(0,.12f,-.02f),new Vector3(.055f,.045f,.06f),color);
            }
            else if(type=="flame")
            {foreach(int side in new[]{-1,1})Tube(root,new Vector3(side*.095f,-.062f,-.07f),.07f,.28f,color,true);Tube(root,new Vector3(0,.044f,.29f),.047f,.31f,0x676c65,true);Tube(root,new Vector3(0,.044f,.42f),.066f,.06f,color,true);}
            else{Tube(root,new Vector3(0,.053f,.12f),.097f,.56f,0x42545b,true);Tube(root,new Vector3(0,.053f,.39f),.109f,.067f,color,true);Box(root,new Vector3(0,-.035f,-.13f),new Vector3(.2f,.14f,.18f),color);}
        }
        public static GameObject Pickup(int kind,int index,Transform parent)
        {
            if(kind==4){var gun=Weapon(Mathf.Clamp(index,0,CrestData.WeaponIds.Length-1),parent);gun.transform.localScale*=1.63f;return gun;}
            var root=Group(parent,"Pickup_"+kind,Vector3.zero);string key=kind==1?"med":kind==2?"armor":null;
            if(key!=null)
            {
                var model=CrestVisualLibrary.Spawn("pickup/"+key,root,out var entry);
                if(model){CrestVisualLibrary.Fit(model,root,CrestData.Load("config/visuals.json")["pickups"][key]["maxDimension"].F(key=="med"?.82f:.86f),false,false);return root.gameObject;}
            }
            int color=kind==1?0xeeeecc:kind==2?0x478bd9:kind==6?0x66ccff:kind==7?0xff7744:kind==5?CrestData.Upgrade(Mathf.Clamp(index,0,7))["color"].I(0xc477ff):0xffcd6a;
            if(kind==5)
            {
                Box(root,Vector3.zero,new Vector3(.56f,.33f,.44f),0x303a40);Box(root,new Vector3(0,.19f,0),new Vector3(.48f,.08f,.35f),color);
                var core=Box(root,new Vector3(0,.03f,.25f),new Vector3(.17f,.17f,.08f),color);core.transform.localRotation=Quaternion.Euler(0,0,45);
                foreach(int side in new[]{-1,1})Box(root,new Vector3(side*.29f,.01f,0),new Vector3(.035f,.20f,.30f),color);
            }
            else if(kind==3 || kind==6 || kind==7)
            {Box(root,new Vector3(0,-.05f,0),new Vector3(.58f,.23f,.32f),0x303a40);for(int i=0;i<3;i++){float x=(i-1)*.16f;Tube(root,new Vector3(x,.07f,0),.051f,.23f,color);Tube(root,new Vector3(x,.20f,0),.033f,.05f,0x676c65);}}
            else{Box(root,Vector3.zero,new Vector3(.60f,.40f,.25f),color);Box(root,new Vector3(0,0,.135f),new Vector3(.30f,.08f,.03f),0x335533);if(kind==1)Box(root,new Vector3(0,0,.14f),new Vector3(.08f,.28f,.03f),0x335533);}
            return root.gameObject;
        }
        public static GameObject Enemy(string id,J data,Transform parent)
        {
            if(templates.TryGetValue(id,out var template) && template){var clone=Object.Instantiate(template,parent,false);clone.SetActive(true);return clone;}
            if(!cache){cache=new GameObject("ProceduralVisualCache").transform;Object.DontDestroyOnLoad(cache.gameObject);cache.gameObject.SetActive(false);}
            var root=Group(cache,"Procedural_"+id,Vector3.zero);string shape=data["shape"].S(id);
            bool thin=id=="hook" || id=="phantom",heavy=id=="crusher" || id=="titan";
            float w=id=="titan"?1.04f:id=="crusher"?.93f:id=="hook"?.37f:id=="phantom"?.46f:id=="oracle"?.67f:.80f;
            float depth=id=="titan"?.65f:heavy?.52f:thin?.26f:id=="oracle"?.47f:.49f,hipWidth=heavy?.51f:thin?.26f:id=="oracle"?.37f:.49f;
            float leg=thin?.84f:heavy?.71f:id=="oracle"?.72f:.63f,arm=thin?.087f:heavy?.23f:id=="oracle"?.16f:.19f,stance=thin?.135f:heavy?.27f:id=="oracle"?.20f:.24f;
            int skin=data["color"].I(0x779966),coat=id=="crusher"?0x514137:id=="phantom"?0x443b55:id=="oracle"?0x2c5943:id=="titan"?0x5b463b:data["clothes"].I(0x635449);
            Vector3 headSize=thin?new Vector3(.32f,.38f,.32f):heavy?new Vector3(.43f,.36f,.40f):id=="oracle"?new Vector3(.39f,.46f,.40f):new Vector3(.43f,.38f,.39f);
            // Ring sculpt matches the original layered torso silhouette.
            Ring(root,new[]{new Vector3(leg-.01f,hipWidth*.51f,depth*.38f),new Vector3(leg+.09f,hipWidth*.56f,depth*.43f),new Vector3(1.05f,w*.56f,depth*.53f),new Vector3(1.26f,w*.50f,depth*.47f),new Vector3(1.39f,w*.46f,depth*.37f),new Vector3(1.47f,.09f,.10f)},coat);
            var head=Group(root,"sk-part-head",new Vector3(0,1.57f,0));Oval(head,Vector3.zero,headSize,skin);Bone(root,new Vector3(0,1.36f,0),new Vector3(0,1.49f,0),.09f,skin);
            foreach(int side in new[]{-1,1})Oval(head,new Vector3(side*headSize.x*.49f,-.015f,0),new Vector3(.08f,headSize.y*.28f,.09f),skin);
            var library=CrestVisualLibrary.Current;Texture2D face=library?(thin?library.runnerFace:id=="oracle"?library.spitterFace:library.bomberFace):null;
            if(face)Face(head,face,headSize.x,headSize.y,headSize.z,skin);
            for(int side=-1;side<=1;side+=2)
            {
                var hip=Group(root,side<0?"sk-part-legLeft":"sk-part-legRight",new Vector3(side*stance,leg+.05f,0));
                Bone(hip,Vector3.zero,new Vector3(side*.025f,-leg*.47f,0),arm*.65f,0x363d40);
                var knee=Group(hip,"sk-knee",new Vector3(side*.025f,-leg*.47f,0));Bone(knee,Vector3.zero,new Vector3(0,-leg*.53f+.08f,-.025f),arm*.48f,0x363d40);Oval(knee,new Vector3(0,-leg*.53f+.04f,.055f),new Vector3(arm*1.15f,.15f,.24f),0x302a26);
                var shoulder=Group(root,side<0?"sk-part-armLeft":"sk-part-armRight",new Vector3(side*(w*.48f+.045f),1.31f,0));Oval(shoulder,new Vector3(0,-.03f,0),new Vector3(arm*1.70f,.23f,arm*1.6f),coat);Bone(shoulder,new Vector3(0,-.04f,0),new Vector3(side*arm*.43f,-.18f,.12f),arm*.69f,coat);
                var elbow=Group(shoulder,"sk-elbow",new Vector3(side*arm*.43f,-.18f,.12f));Vector3 hand=new Vector3(side*.03f-side*arm*.43f,-.09f,thin?.37f:.21f);Bone(elbow,Vector3.zero,hand,arm*.45f,skin);Oval(elbow,hand+Vector3.forward*.055f,new Vector3(arm*.8f,.09f,.15f),skin);
                for(int finger=0;finger<3;finger++)Bone(elbow,hand+new Vector3((finger-1)*arm*.24f,0,.085f),hand+new Vector3((finger-1)*arm*.24f,-.035f,.14f),.012f,skin);
                if(heavy){Box(shoulder,new Vector3(0,-.015f,.035f),new Vector3(.30f,.25f,.36f),0x676c65);Box(hip,new Vector3(0,-.22f,.08f),new Vector3(.25f,.28f,.16f),0x676c65);}
            }
            if(heavy || id=="drummer")
            {Box(root,new Vector3(0,1.16f,.22f),new Vector3(w*.72f,.42f,.18f),0x676c65);foreach(int side in new[]{-1,1}){Box(root,new Vector3(side*w*.45f,1.37f,0),new Vector3(.26f,.25f,.30f),0x8f4931);Box(root,new Vector3(side*.19f,1.18f,.34f),new Vector3(.05f,.15f,.05f),0xff9634);}}
            if(thin){Box(root,new Vector3(0,.96f,-.12f),new Vector3(w*.84f,.50f,.14f),0x493440);foreach(int side in new[]{-1,1})Box(root,new Vector3(side*.17f,1.28f,.18f),new Vector3(.065f,.18f,.065f),0xa5f852);}
            if(id=="oracle")foreach(int side in new[]{-1,1}){Tube(root,new Vector3(side*.18f,1.15f,-.18f),.10f,.56f,0x676c65);Tube(root,new Vector3(side*.20f,1.12f,-.19f),.095f,.55f,0xa5f852);Box(root,new Vector3(side*.18f,1.15f,.23f),new Vector3(.12f,.18f,.06f),0xa5f852);Bone(root,new Vector3(side*.18f,1.36f,-.14f),new Vector3(side*.27f,1.66f,-.20f),.055f,0x493440);}
            if(id=="drummer")
            {Tube(root,new Vector3(0,1.04f,.36f),.34f,.44f,0x594638,true);Tube(root,new Vector3(0,1.04f,.60f),.345f,.061f,0x676c65,true);Tube(root,new Vector3(0,1.04f,.636f),.29f,.020f,0xff9634,true);foreach(int side in new[]{-1,1})Bone(root,new Vector3(side*.19f,1.34f,.04f),new Vector3(side*.22f,.91f,.37f),.03f,0x171c1d);}
            if(id=="hook")
            {var hand=CrestVisualLibrary.Bone(root,"sk-part-armLeft");Tube(hand,new Vector3(0,-.29f,.22f),.115f,.39f,0x676c65,true);Bone(hand,new Vector3(0,-.29f,.31f),new Vector3(0,-.20f,.61f),.03f,0x676c65);Bone(hand,new Vector3(0,-.20f,.61f),new Vector3(.13f,-.19f,.66f),.025f,0x676c65);Bone(hand,new Vector3(.13f,-.19f,.66f),new Vector3(.16f,-.24f,.59f),.015f,0x676c65);Tube(root,new Vector3(-.20f,1.20f,.23f),.055f,.16f,0xff9634,true);}
            root.gameObject.SetActive(false);templates[id]=root.gameObject;var result=Object.Instantiate(root.gameObject,parent,false);result.SetActive(true);return result;
        }
        static void Ring(Transform root,Vector3[] rings,int color)
        {
            const int n=12;var vertices=new List<Vector3>();var uv=new List<Vector2>();var ix=new List<int>();
            for(int y=0;y<rings.Length;y++)for(int x=0;x<=n;x++){float a=x*Mathf.PI*2/n;vertices.Add(new Vector3(Mathf.Sin(a)*rings[y].y,rings[y].x,Mathf.Cos(a)*rings[y].z));uv.Add(new Vector2(x/(float)n,y/(float)(rings.Length-1)));}
            for(int y=0;y<rings.Length-1;y++)for(int x=0;x<n;x++){int a=y*(n+1)+x,b=a+n+1;ix.AddRange(new[]{a,a+1,b,b,a+1,b+1});}
            var mesh=new Mesh{name="Browser torso"};mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(ix,0);mesh.RecalculateNormals();var go=Group(root,"Sculpt",Vector3.zero);go.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;go.gameObject.AddComponent<MeshRenderer>().sharedMaterial=Paint(color);
        }
        static void Face(Transform parent,Texture2D texture,float w,float h,float d,int skin)
        {
            const int n=12,m=10;var verts=new List<Vector3>();var uvs=new List<Vector2>();var triangles=new List<int>();
            for(int j=0;j<=m;j++)for(int i=0;i<=n;i++){float v=j/(float)m,a=(i/(float)n-.5f)*2.25f,wide=Mathf.Sqrt(Mathf.Max(.18f,1-Mathf.Pow(2*(v-.52f),2)*.86f));verts.Add(new Vector3(Mathf.Sin(a)*w*.51f*wide,(v-.5f)*h*.94f,Mathf.Cos(a)*d*.53f*wide+.018f));uvs.Add(new Vector2(i/(float)n,v));}
            for(int j=0;j<m;j++)for(int i=0;i<n;i++){int a=j*(n+1)+i,b=a+n+1;triangles.AddRange(new[]{a,a+1,b,b,a+1,b+1});}
            var mesh=new Mesh{name="Browser portrait"};mesh.SetVertices(verts);mesh.SetUVs(0,uvs);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();var go=Group(parent,"Portrait",Vector3.zero);go.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;var mat=new Material(Paint(skin));mat.mainTexture=texture;mat.mainTextureScale=new Vector2(.46f,.60f);mat.mainTextureOffset=new Vector2(.27f,.10f);go.gameObject.AddComponent<MeshRenderer>().sharedMaterial=mat;
        }
    }
}
