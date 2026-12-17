using System;
using System.IO;
using System.Collections.Generic;
using UnityEngine;
namespace SectorCrest.FullGame
{
    [Serializable] public class CrestPlayerSave
    {public string client;public float hp,armor;public int selected,owned,push,blast,ammoMode;public int[] magazines,reserves,levels;public Vector3 position;}
    [Serializable] public class CrestCheckpoint
    {public int version=3,mission,task,phase,kills;public float hold,elapsed;public List<CrestPlayerSave> players=new List<CrestPlayerSave>();}
    public static class CrestCampaignSave
    {
        public static CrestCheckpoint Pending;
        static string PathName=>Path.Combine(Application.persistentDataPath,"SectorCrestCampaign.json");
        public static void Load()
        {
            Pending=null;if(!File.Exists(PathName))return;
            try{var data=JsonUtility.FromJson<CrestCheckpoint>(File.ReadAllText(PathName));if(data!=null && data.version==3)Pending=data;}
            catch(Exception e){Debug.LogWarning("Campaign checkpoint could not be loaded: "+e.Message);}
        }
        public static void Write(CrestSession world,bool resetPositions=false)
        {
            if(!world.IsServer || !world.Campaign)return;
            var data=new CrestCheckpoint{mission=world.Mission.Value,task=world.Task.Value,phase=world.Phase.Value,hold=world.Hold.Value,kills=world.Kills.Value,elapsed=world.Clock.Value};
            foreach(var p in CrestPlayer.All)if(p.IsSpawned)
            {
                var save=new CrestPlayerSave{client=p.OwnerClientId.ToString(),hp=p.HP.Value,armor=p.Armor.Value,selected=p.Selected.Value,owned=p.Owned.Value,push=p.PushCharges.Value,blast=p.BlastCharges.Value,ammoMode=p.AmmoMode.Value,position=resetPositions?CrestMap.Start+Vector3.right*(p.OwnerClientId%4)*1.1f:p.transform.position,magazines=new int[p.Magazines.Count],reserves=new int[p.Reserves.Count],levels=new int[p.Levels.Count]};
                for(int i=0;i<save.magazines.Length;i++)save.magazines[i]=p.Magazines[i];for(int i=0;i<save.reserves.Length;i++)save.reserves[i]=p.Reserves[i];for(int i=0;i<save.levels.Length;i++)save.levels[i]=p.Levels[i];data.players.Add(save);
            }
            try{Directory.CreateDirectory(Application.persistentDataPath);string temp=PathName+".tmp";File.WriteAllText(temp,JsonUtility.ToJson(data,true));if(File.Exists(PathName))File.Copy(PathName,PathName+".bak",true);File.Copy(temp,PathName,true);File.Delete(temp);Pending=data;}
            catch(Exception e){Debug.LogWarning("Campaign checkpoint could not be saved: "+e.Message);}
        }
        public static void RestorePlayer(CrestPlayer player)
        {
            if(Pending==null || !player.IsServer)return;
            foreach(var s in Pending.players)if(s.client==player.OwnerClientId.ToString())
            {
                if(s.magazines==null || s.reserves==null || s.levels==null)return;
                for(int i=0;i<player.Levels.Count && i<s.levels.Length;i++)player.Levels[i]=Mathf.Clamp(s.levels[i],0,CrestData.Upgrade(i)["max"].I());
                for(int i=0;i<player.Magazines.Count && i<s.magazines.Length && i<s.reserves.Length;i++){player.Magazines[i]=Mathf.Clamp(s.magazines[i],0,player.Capacity(i));player.Reserves[i]=Mathf.Clamp(s.reserves[i],0,CrestData.Weapon(i)["reserve"].I()*2);}
                player.Selected.Value=Mathf.Clamp(s.selected,0,CrestData.WeaponIds.Length-1);player.Owned.Value=s.owned|1<<player.Selected.Value;player.HP.Value=Mathf.Clamp(s.hp,1,player.MaxHP);player.Armor.Value=Mathf.Clamp(s.armor,0,player.MaxArmor);player.PushCharges.Value=s.push;player.BlastCharges.Value=s.blast;player.AmmoMode.Value=Mathf.Clamp(s.ammoMode,0,2);player.TeleportRpc(s.position);return;
            }
        }
        public static void Complete(){Pending=null;try{if(File.Exists(PathName))File.Delete(PathName);}catch(Exception e){Debug.LogWarning(e.Message);}}
    }
}
