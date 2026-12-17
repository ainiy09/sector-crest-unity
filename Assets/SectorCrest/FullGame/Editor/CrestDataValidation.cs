using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace SectorCrest.FullGame.Editor
{
    public static class CrestDataValidation
    {
        [MenuItem("Tools/Sector Crest/10 - Validate full game configs")]
        public static void Validate()
        {
            var ids=new HashSet<string>();
            if(CrestData.WeaponIds.Length>31)throw new InvalidOperationException("Inventory bit mask supports up to 31 weapons.");
            foreach(var group in new[]{"weapons","mobs","bosses","upgrades","ammo"})foreach(var path in CrestData.Load("config/catalog.json")[group].Items)
            {
                var data=CrestData.Load(path.S());string key=group+":"+data["id"].S();if(!ids.Add(key))throw new InvalidOperationException("Duplicate ID: "+key);
                if(group=="weapons" && (data["magazine"].I()<1 || data["shotInterval"].F()<=0 || data["reloadTime"].F()<=0))throw new InvalidOperationException("Invalid weapon timings/ammo: "+key);
                if((group=="mobs" || group=="bosses") && (data["hp"].F()<=0 || data["speed"].F()<=0 || data["jumpHeight"].F()<0))throw new InvalidOperationException("Invalid enemy stats: "+key);
            }
            var campaign=CrestData.Load("config/modes/campaign.json");foreach(var mission in campaign.Items)if(mission["terminals"].Items.Count!=mission["counts"].Items.Count)throw new InvalidOperationException("Mission terminal/wave count mismatch: "+mission["title"].S());
            Debug.Log("Full game configs validated: "+CrestData.WeaponIds.Length+" weapons, "+CrestData.MobCount+" mobs, "+(CrestData.MobIds.Length-CrestData.MobCount)+" bosses, "+campaign.Items.Count+" missions.");
        }
    }
}
