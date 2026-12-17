using System;
using UnityEngine;
namespace SectorCrest
{
    [Serializable] public class PlayerSettings { public int hp=100; public float speed=5.5f, sprint=8, jumpHeight=1.6f, gravity=22, sensitivity=0.1f, respawnSeconds=4; }
    [Serializable] public class WeaponSettings { public int damage=39, magazine=12, reserve=60; public float interval=0.27f, reloadSeconds=0.92f, range=65; }
    [Serializable] public class ZombieSettings { public int hp=100, damage=12, maxAlive=14; public float speed=2.2f, attackRange=1.65f, attackInterval=1.2f, spawnInterval=2.5f; }
    public static class Settings
    {
        public static readonly PlayerSettings Player=Load<PlayerSettings>("player");
        public static readonly WeaponSettings Iskra=Load<WeaponSettings>("weapons/iskra");
        public static readonly ZombieSettings Grunt=Load<ZombieSettings>("mobs/grunt");
        static T Load<T>(string name) where T:new()
        {
            var asset=Resources.Load<TextAsset>("SectorCrest/Config/"+name);
            if (!asset) { Debug.LogWarning("Missing config: "+name); return new T(); }
            return JsonUtility.FromJson<T>(asset.text);
        }
    }
}
