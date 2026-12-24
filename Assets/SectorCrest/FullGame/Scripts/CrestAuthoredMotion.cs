using System;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Existing network Action integer remains the transport. All new values are visual phases.
    public static class CrestAuthoredMotion
    {
        public const int JumpStart=30,JumpAir=31,JumpLand=32,VaultLow=33,ClimbUp=34,ClimbDown=35,
          LadderEnter=36,LadderLoop=37,LadderExit=38,LadderDown=39,PhaseOut=40,PhaseIn=41,
          ChargeStart=42,ChargeBrake=43,SlamTriple=44;
        public static bool MultiLeg(CrestEnemy e) => e.Id=="phantom" || e.Variant.Value==7 || e.Variant.Value==9 || e.Id=="healer-bug" || e.Id=="screecher-support" ||
            e.Id.StartsWith("mimic",StringComparison.Ordinal) || (e.Id=="venom" && e.Phase.Value==2);
        public static bool Humanoid(CrestEnemy e) => !MultiLeg(e) && e.Id!="biohead";
        public static bool Heavy(CrestEnemy e) => e.Boss || e.Id=="brute" || e.Id=="shield-heavy" || e.Id=="shield";
        public static string Key(CrestEnemy e) => "enemy/"+(e.Id=="venom" && e.Phase.Value==2?"venom-phase-2":e.Id);
        public static CrestVisualLibrary.Entry Entry(CrestEnemy e) => e.Extra??CrestAnimationBank.Overhaul(Key(e));
        public static bool Enabled(CrestEnemy e)=> Entry(e)!=null;
        public static bool Has(CrestEnemy e,string name)
        {
            var entry=Entry(e);
            if(entry==null || entry.clips==null)return false;
            foreach(var clip in entry.clips) if(clip && clip.name==name)return true;
            return false;
        }
        public static float Duration(CrestEnemy e,string name,float fallback)
        {
            var entry=Entry(e);
            if(entry!=null && entry.clips!=null)
                foreach(var clip in entry.clips)if(clip && clip.name==name)return Mathf.Max(.06f,clip.length);
            return fallback;
        }
        public static bool IsTraversal(int a)=>a>=JumpStart && a<=LadderDown;
        public static bool IsLoop(int a)=>a==LadderLoop || a==LadderDown;
    }
}
