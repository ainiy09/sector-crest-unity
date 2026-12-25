using UnityEngine;
namespace SectorCrest.FullGame
{
    public static partial class CrestMap
    {
        public static float OutdoorCenterZ => MapDepth>0 ? -34f : 0f;
        // Two separate 10m doors in the southern facade are ordinary, ungated player routes.
        // Enemy-only doors still use the unchanged bent spawn tunnels and post-bake player gates.
        static void OutdoorDoor(Vector3 o)
        {
            foreach(float sign in new[]{-1f,1f})
                IBox("Loading door steel jamb",o+new Vector3(sign*5.04f,3.10f,0),new Vector3(.26f,6.20f,.75f),DarkSteel,false,"metal");
            IBox("Loading door header",o+Vector3.up*6.28f,new Vector3(10.55f,.34f,.78f),DarkSteel,false,"metal");
            for(int i=0;i<5;i++) IBox("Raised shutter slat",o+new Vector3(0,6.54f+i*.17f,-.35f),new Vector3(10.28f,.15f,.14f),Iron,false,"rust");
            IBox("Loading warning stripe",o+new Vector3(0,.015f,-1.05f),new Vector3(10,.024f,.30f),Brass,false,"hazard");
            CrestIndustrialLook.Fixture(o+new Vector3(0,6.5f,-1.25f),0xe6b77c,17,1.35f,true);
            AirNodes.Add(o+new Vector3(0,2.7f,-3));AirNodes.Add(o+new Vector3(0,2.7f,3));
        }
        static void OutdoorPavement(Rect area)
        {
            IBox("Outdoor asphalt",new Vector3(area.center.x,-.18f,area.center.y),new Vector3(area.width,.36f,area.height),0x55595d,true,"asphalt");Ground.Add(area);
        }
        static void BuildOutdoor(Rect factory)
        {
            float s=factory.yMin,front=s-68f,neck=s-19f;
            Rect connector=R(-14.5f,neck,14.5f,s),yard=R(-62,front,62,neck);
            OutdoorPavement(connector);OutdoorPavement(yard);
            // Both wings sit beyond the existing hall spawn tunnels (16m deep). The 29m
            // connector fits between their extents without joining player and enemy-only paths.
            WallLine("Outdoor corridor boundary",-14.5f,s,-14.5f,neck,0,5);
            WallLine("Outdoor corridor boundary",14.5f,s,14.5f,neck,0,5);
            WallLine("Outdoor north boundary",-62,neck,-14.5f,neck,0,5);
            WallLine("Outdoor north boundary",14.5f,neck,62,neck,0,5);
            WallLine("Sealed outer fence",-62,front,62,front,0,5);
            for(int side=-1;side<=1;side+=2)
            {
                float x=side*62,z=s-42,w=IngressWidth(side>0),h=IngressHeight(side>0,0);
                const float wallHeight=8f;
                WallLine("Outdoor side boundary",x,front,x,z-w*.5f,0,wallHeight);
                WallLine("Outdoor side boundary",x,z+w*.5f,x,neck,0,wallHeight);
                Unwalkable(IBox("Outdoor ingress lintel",new Vector3(x,(h+wallHeight)*.5f,z),new Vector3(.42f,wallHeight-h,w),Concrete,true,"wall"));
                GateTunnel(new Vector3(x,0,z),side*Vector3.right,w,h,side>0);
            }
            BuildDressing("DressingOutdoorV3",3.2f);
            // Four additional ordinary pickups plus two supply points; indices 28..31
            // remain the existing upgrade slots, so the survival loot type logic is unchanged.
            foreach(var p in new[]{(-50f,-30f),(50f,-30f),(-19f,-38f),(19f,-38f),(-19f,-59f),(19f,-59f)})
                LootAt(p.Item1,s+p.Item2);
            OpenAt(-10,s-30,0,true);OpenAt(10,s-58,0,true);
            OpenAt(-50,s-57);OpenAt(50,s-57);
            AirGrid(connector,0,6);AirGrid(yard,0,10);
            MapDepth=factory.height+68;
            RadarExtent=new Vector2(factory.width*.5f+20,Mathf.Abs(front)+22).magnitude+2;
            Debug.Log($"Sector Crest outdoor {MapId}: 124x49m courtyard + 29x19m connector, 2 player doors, 2 enemy tunnels");
        }
    }
}
