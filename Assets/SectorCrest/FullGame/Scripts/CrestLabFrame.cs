using UnityEngine;
namespace SectorCrest.FullGame {
    public static class CrestLabFrame {
        public static float X=>Mathf.Ceil(Screen.width*.06f)+3;
        public static float Y=>Mathf.Ceil(Screen.height*.06f)+3;
        public static float Height=>Mathf.Max(1,Screen.height-2*Y);
        public static float Space=>Mathf.Max(1,Screen.width-2*X);
        public static Rect Panel(float width,bool stand=false)=>new Rect(X,Y,Mathf.Min(width,Space),Mathf.Max(1,Height-(stand && CrestPhysicsLab.Current?68:0)));
        public static float Edge(float width)=>Panel(width).xMax+6;
    }
}
