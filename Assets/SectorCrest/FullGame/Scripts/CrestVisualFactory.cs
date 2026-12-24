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
    }
}
