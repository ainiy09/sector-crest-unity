using System;
using System.Globalization;
using UnityEngine;

namespace SectorCrest.FullGame
{
    // Per-role offline career and real presets. Legacy XP keys intentionally retained.
    // Preview presets use a separate namespace and never enter a connection payload.
    public static class CrestTalentProfile
    {
        public const int RoleCount=6, Slots=3, Branches=3, Tiers=5, MaxLevel=30;
        public const int PackedBits=Branches*Tiers*3;
        public const int PayloadBytes=10; // role, level, little-endian 64-bit build
        static readonly int[] maxRanks={5,5,5,4,1},gates={0,4,8,12,16};
        static string XpKey(int role)=>"SC.Role.XP."+role;
        static string BuildKey(int role,int slot)=>"SC.Talent.v1.Build."+role+"."+slot;
        static string SlotKey(int role)=>"SC.Talent.v1.Slot."+role;
        static bool RoleOk(int role)=>role>=0 && role<RoleCount;
        static bool SlotOk(int slot)=>slot>=0 && slot<Slots;
        public static int MaxRank(int tier)=>tier>=0 && tier<Tiers?maxRanks[tier]:0;
        public static int Required(int tier)=>tier>=0 && tier<Tiers?gates[tier]:int.MaxValue;
        public static int Threshold(int level)
        {
            int xp=0;for(int i=0;i<Mathf.Clamp(level,1,MaxLevel)-1;i++)xp+=300+100*i+10*i*i;
            return xp;
        }
        public static int XP(int role)=>RoleOk(role)?Mathf.Clamp(PlayerPrefs.GetInt(XpKey(role),0),0,Threshold(MaxLevel)):0;
        public static int RankFromXp(int xp)
        {
            xp=Mathf.Clamp(xp,0,Threshold(MaxLevel));int level=1;
            while(level<MaxLevel && xp>=Threshold(level+1))level++;
            return level;
        }
        public static int Rank(int role)=>RankFromXp(XP(role));
        public static void AddXp(int role,int amount)
        {
            if(CrestClassLab.Active || !RoleOk(role) || amount<=0)return;
            int next=(int)Math.Min(Threshold(MaxLevel),(long)XP(role)+amount);
            if(next==XP(role))return;
            PlayerPrefs.SetInt(XpKey(role),next);PlayerPrefs.Save();
        }
        public static int XpIntoRank(int role)=>XP(role)-Threshold(Rank(role));
        public static int XpForNext(int role)
        {
            int rank=Rank(role);return rank>=MaxLevel?0:Threshold(rank+1)-Threshold(rank);
        }
        public static int Talent(ulong packed,int branch,int tier)
        {
            if(branch<0 || branch>=Branches || tier<0 || tier>=Tiers)return 0;
            return (int)((packed>>((branch*Tiers+tier)*3))&7UL);
        }
        public static ulong WithRank(ulong packed,int branch,int tier,int value)
        {
            if(branch<0 || branch>=Branches || tier<0 || tier>=Tiers || value<0 || value>7)return packed;
            int shift=(branch*Tiers+tier)*3;return (packed&~(7UL<<shift))|((ulong)value<<shift);
        }
        public static int Spent(ulong packed)
        {
            int n=0;for(int b=0;b<Branches;b++)for(int t=0;t<Tiers;t++)n+=Talent(packed,b,t);return n;
        }
        // Network and local saves share the same validator. Non-canonical high bits cannot slip through.
        public static bool Valid(int role,int rank,ulong packed)
        {
            if(!RoleOk(role) || rank<1 || rank>MaxLevel || (packed>>PackedBits)!=0)return false;
            int total=0;
            for(int b=0;b<Branches;b++){
                int lower=0;
                for(int t=0;t<Tiers;t++){
                    int n=Talent(packed,b,t);
                    if(n>maxRanks[t] || (n>0 && lower<gates[t]))return false;
                    lower+=n;total+=n;
                }
            }
            return total<=rank;
        }
        // New careers never inherit arbitrary max-level preview ranks.
        public static int SelectedSlot(int role)=>RoleOk(role)?Mathf.Clamp(PlayerPrefs.GetInt(SlotKey(role),0),0,Slots-1):0;
        public static bool SelectSlot(int role,int slot)
        {
            if(!RoleOk(role) || !SlotOk(slot))return false;
            PlayerPrefs.SetInt(SlotKey(role),slot);PlayerPrefs.Save();return true;
        }
        public static ulong ReadSlot(int role,int slot)
        {
            if(!RoleOk(role) || !SlotOk(slot))return 0;
            string saved=PlayerPrefs.GetString(BuildKey(role,slot),"0");
            if(!ulong.TryParse(saved,NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out ulong packed) || !Valid(role,Rank(role),packed))return 0;
            return packed;
        }
        public static bool SaveSlot(int role,int slot,ulong packed)
        {
            if(!SlotOk(slot) || !Valid(role,Rank(role),packed))return false;
            PlayerPrefs.SetString(BuildKey(role,slot),packed.ToString("X12",CultureInfo.InvariantCulture));PlayerPrefs.Save();return true;
        }
        public static ulong Selected(int role)=>ReadSlot(role,SelectedSlot(role));
        // Payload helpers avoid machine-dependent BitConverter byte order.
        public static void WritePayload(byte[] bytes,int offset,int role,int rank,ulong packed)
        {
            if(bytes==null || offset<0 || bytes.Length-offset<PayloadBytes || !Valid(role,rank,packed))throw new ArgumentException("Invalid class build payload");
            bytes[offset]=(byte)role;bytes[offset+1]=(byte)rank;
            for(int i=0;i<8;i++)bytes[offset+2+i]=(byte)((packed>>(i*8))&255UL);
        }
        public static bool TryReadPayload(byte[] bytes,int offset,out int role,out int rank,out ulong packed)
        {
            role=-1;rank=0;packed=0;
            if(bytes==null || offset<0 || bytes.Length-offset!=PayloadBytes)return false;
            role=bytes[offset];rank=bytes[offset+1];
            for(int i=0;i<8;i++)packed|=(ulong)bytes[offset+2+i]<<(i*8);
            return Valid(role,rank,packed);
        }
    }
}
