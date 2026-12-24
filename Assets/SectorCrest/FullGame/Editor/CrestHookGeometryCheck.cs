#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace SectorCrest.FullGame
{
    static class CrestHookGeometryCheck
    {
        [MenuItem("Tools/Sector Crest/Hooker - Check chain geometry")]
        public static void Check()
        {
            int ok=0;
            void Hit(string name,Vector3 from,Vector3 dir,Vector3 a,Vector3 b,float radius,float limit,bool expected,float at=-1)
            {
                bool got=CrestEnemy.RayCapsule(from,dir.normalized,a,b,radius,limit,out float d);
                if(got!=expected || (expected && at>=0 && Mathf.Abs(d-at)>.003f))
                    throw new System.Exception("[SC] Hook ray "+name+" failed: "+got+" @"+d+" expected "+expected+" @"+at);
                ok++;
            }
            Vector3 a=Vector3.zero,b=Vector3.right*25;
            Hit("midpoint",new Vector3(12.5f,0,-2),Vector3.forward,a,b,.085f,4,true,1.915f);
            Hit("wall before chain",new Vector3(12.5f,0,-2),Vector3.forward,a,b,.085f,1.90f,false);
            Hit("miss above",new Vector3(12.5f,.2f,-2),Vector3.forward,a,b,.085f,4,false);
            Hit("tangent",new Vector3(12.5f,.085f,-2),Vector3.forward,a,b,.085f,4,true,2);
            Hit("parallel cap",new Vector3(-1,0,0),Vector3.right,a,b,.085f,2,true,.915f);
            Hit("end cap",new Vector3(26,0,0),Vector3.left,a,b,.085f,2,true,.915f);
            Hit("inside",new Vector3(3,.03f,0),Vector3.forward,a,b,.085f,4,true,0);
            Hit("25m flight contact",Vector3.zero,Vector3.right,new Vector3(25,-.55f,0),new Vector3(25,.55f,0),.46f,25,true,24.54f);
            Hit("beyond 25m",Vector3.zero,Vector3.right,new Vector3(25.6f,-.55f,0),new Vector3(25.6f,.55f,0),.46f,25,false);
            Hit("player dodges",Vector3.zero,Vector3.right,new Vector3(24,-.55f,1),new Vector3(24,.55f,1),.46f,25,false);
            Debug.Log("[SC] Hook ray geometry "+ok+"/10: PASS. Physical/network test still required.");
        }
    }
}
#endif
