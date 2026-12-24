using UnityEngine;
namespace SectorCrest.DrummerKit
{
    // Data contract only. Actual health, movement, cooldown, networking and damage remain in CrestEnemy/host.
    public static class DrummerMotionEvents
    {
        public const float SlamDuration=1.38f, SlamContact=.81f;
        public const float PistonMoveDuration=.72f, PistonMoveContact=.36f;
        public const float SlamRadius=3.1f, PistonRadius=1.8f;
        public static bool TryPulse(string clip,int variant,out float time,out float radius)
        {
            time=0;radius=0;
            if(variant==1 && (clip.StartsWith("SC_DrumSlam",System.StringComparison.Ordinal)||clip.StartsWith("SC_Slam",System.StringComparison.Ordinal))){time=SlamContact;radius=SlamRadius;return true;}
            if(variant==2)
            {
                if(clip.StartsWith("SC_PistonMove",System.StringComparison.Ordinal) || clip.StartsWith("SC_Walk",System.StringComparison.Ordinal)){time=.36f;radius=PistonRadius;return true;}
                if(clip.StartsWith("SC_Run",System.StringComparison.Ordinal)){time=.30f;radius=PistonRadius;return true;}
                if(clip.StartsWith("SC_HurtWalk",System.StringComparison.Ordinal)){time=.48f;radius=PistonRadius;return true;}
                if(clip.StartsWith("SC_CrawlLeft",System.StringComparison.Ordinal)||clip.StartsWith("SC_CrawlRight",System.StringComparison.Ordinal)){time=.51f;radius=PistonRadius;return true;}
                if(clip.StartsWith("SC_CrawlBoth",System.StringComparison.Ordinal)||clip=="SC_Crawl"||clip.StartsWith("SC_Crawl_",System.StringComparison.Ordinal)){time=.6f;radius=PistonRadius;return true;}
                if(clip.StartsWith("SC_Pulse",System.StringComparison.Ordinal)||clip.StartsWith("SC_Slam",System.StringComparison.Ordinal)){time=.325f;radius=PistonRadius;return true;}
            }
            return false;
        }
        public static bool IsLoop(string clip)=>clip.StartsWith("SC_Idle",System.StringComparison.Ordinal)||clip.StartsWith("SC_Walk",System.StringComparison.Ordinal)||clip.StartsWith("SC_Run",System.StringComparison.Ordinal)||clip.StartsWith("SC_HurtWalk",System.StringComparison.Ordinal)||clip.StartsWith("SC_PistonMove",System.StringComparison.Ordinal)||clip.StartsWith("SC_JumpAir",System.StringComparison.Ordinal)||(clip.StartsWith("SC_Crawl",System.StringComparison.Ordinal)&&!clip.StartsWith("SC_CrawlAttack",System.StringComparison.Ordinal));
    }
}
