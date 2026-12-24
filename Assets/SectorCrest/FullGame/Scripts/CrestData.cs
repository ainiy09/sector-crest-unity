using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Small JSON reader to retain the browser's nested, independently editable configs.
    public sealed class J
    {
        public object Value;
        public J(object value=null){Value=value;}
        public J this[string key]=>Value is Dictionary<string,J> map && map.TryGetValue(key,out var v)?v:new J();
        public J this[int index]=>Value is List<J> list && index>=0 && index<list.Count?list[index]:new J();
        public string S(string fallback="")=>Value is string s?s:fallback;
        public float F(float fallback=0)=>Value is double d?(float)d:fallback;
        public int I(int fallback=0)=>Mathf.RoundToInt(F(fallback));
        public bool B(bool fallback=false)=>Value is bool b?b:fallback;
        public List<J> Items=>Value as List<J>??new List<J>();
        public bool Exists=>Value!=null;
        public Vector3 Point(float y=0)=>new Vector3(this[0].F(),y,this[1].F());
        public static J Parse(string text){int pos=0;return Read(text,ref pos);}
        static void White(string t,ref int p){while(p<t.Length && char.IsWhiteSpace(t[p]))p++;}
        static string String(string t,ref int p)
        {
            p++;var b=new System.Text.StringBuilder();
            while(p<t.Length){char c=t[p++];if(c=='"')return b.ToString();if(c!='\\'){b.Append(c);continue;}c=t[p++];switch(c){case 'n':b.Append('\n');break;case 'r':b.Append('\r');break;case 't':b.Append('\t');break;case 'b':b.Append('\b');break;case 'f':b.Append('\f');break;case 'u':b.Append((char)int.Parse(t.Substring(p,4),NumberStyles.HexNumber));p+=4;break;default:b.Append(c);break;}}
            throw new FormatException("Unclosed JSON string");
        }
        static J Read(string t,ref int p)
        {
            White(t,ref p);if(p>=t.Length)throw new FormatException("Empty JSON");char c=t[p];
            if(c=='"')return new J(String(t,ref p));
            if(c=='{' || c=='[')
            {
                bool map=c=='{';p++;var dict=new Dictionary<string,J>();var list=new List<J>();White(t,ref p);
                while(p<t.Length && t[p]!=(map?'}':']'))
                {
                    if(map){White(t,ref p);string key=String(t,ref p);White(t,ref p);if(t[p++]!=':')throw new FormatException("Expected colon");dict[key]=Read(t,ref p);}
                    else list.Add(Read(t,ref p));
                    White(t,ref p);if(t[p]==','){p++;continue;}break;
                }
                if(p>=t.Length || t[p++]!=(map?'}':']'))throw new FormatException("JSON closing bracket");
                return new J(map?(object)dict:list);
            }
            int start=p;while(p<t.Length && ",]} \t\r\n".IndexOf(t[p])<0)p++;
            string token=t.Substring(start,p-start);
            if(token=="null")return new J();if(token=="true")return new J(true);if(token=="false")return new J(false);
            return new J(double.Parse(token,CultureInfo.InvariantCulture));
        }
    }
    public static class CrestData
    {
        static readonly Dictionary<string,J> cache=new Dictionary<string,J>();
        public static J Load(string path)
        {
            if(cache.TryGetValue(path,out var data))return data;
            var asset=Resources.Load<TextAsset>("SectorCrest/FullGame/"+path.Replace(".json",""));
            if(!asset)throw new InvalidOperationException("Missing game data: "+path);
            return cache[path]=J.Parse(asset.text.TrimStart('\uFEFF'));
        }
        static string[] Ids(string group)
        {
            var ids=new List<string>();foreach(var path in Load("config/catalog.json")[group].Items)ids.Add(Load(path.S())["id"].S());return ids.ToArray();
        }
        static string[] AllEnemies(){var ids=new List<string>(Ids("mobs"));ids.AddRange(Ids("bosses"));return ids.ToArray();}
        public static readonly string[] WeaponIds=Ids("weapons");
        public static readonly int MobCount=Load("config/catalog.json")["mobs"].Items.Count;
        public static readonly string[] MobIds=AllEnemies();
        public static readonly string[] UpgradeIds={"health","armor","mag","reload","drone","damage","mobility","resist"};
        public static J Weapon(int index)=>Load("config/weapons/"+WeaponIds[Mathf.Clamp(index,0,WeaponIds.Length-1)]+".json");
        public static J Enemy(int index)=>Load("config/"+(index>=MobCount?"bosses/":"mobs/")+MobIds[Mathf.Clamp(index,0,MobIds.Length-1)]+".json");
        public static J Player=>Load("config/player.json");
        public static J Upgrade(int index)=>Load("config/upgrades/"+UpgradeIds[index]+".json");
        public static Color Color(int rgb,float alpha=1)=>new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f,alpha);
        public static Vector3 CampaignPoint(J point,float y=0)=>new Vector3(point[0].F()*4+2,y,point[1].F()*4+2);
    }
}
