using System;
using System.IO;
using System.Text;
using System.Globalization;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace SectorCrest.FullGame {
    public sealed class CrestWeaponBalance:EditorWindow {
        const string Dir="Assets/SectorCrest/FullGame/Resources/SectorCrest/FullGame/config/weapons/";
        int index=-1;
        string original,notice;
        J draft;
        Vector2 scroll;
        bool dirty;
        static readonly Dictionary<string,string> labels=new Dictionary<string,string>{
            {"damage","Урон"},{"magazine","Магазин"},{"reserve","Запас"},
            {"reloadTime","Перезарядка, с"},{"shotInterval","Между выстрелами, с"},
            {"scatter","Разброс"},{"range","Дальность, м"},{"pellets","Дробин"},
            {"blastRadius","Базовый радиус, м"},{"projectileSpeed","Скорость снаряда"},
            {"penetration","Пробитие"},{"burnDamage","Урон горения"},{"chainJumps","Переходы молнии"}
        };
        [MenuItem("Tools/Sector Crest/Weapon Lab - Balance")]
        public static void ShowPanel(){GetWindow<CrestWeaponBalance>("Баланс оружия");}
        string FilePath=>Dir+CrestData.WeaponIds[index]+".json";
        void Read(int i){
            index=i;draft=null;notice="";dirty=false;
            try{original=File.ReadAllText(FilePath);draft=J.Parse(original);}
            catch(Exception e){notice=e.Message;}
        }
        void OnInspectorUpdate(){Repaint();}
        static string Quote(string s){
            var b=new StringBuilder();b.Append('"');
            foreach(char c in s){
                if(c=='"'||c=='\\')b.Append('\\').Append(c);
                else if(c<32)b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.Append('"').ToString();
        }
        static string Json(J j,int depth=0){
            string pad=new string(' ',depth*2);
            if(j.Value is Dictionary<string,J> d){
                var fields=new List<string>();
                foreach(var pair in d)fields.Add(pad+"  "+Quote(pair.Key)+": "+Json(pair.Value,depth+1));
                return "{\n"+string.Join(",\n",fields)+"\n"+pad+"}";
            }
            if(j.Value is List<J> a)return "["+string.Join(", ",a.ConvertAll(v=>Json(v,depth+1)))+"]";
            if(j.Value is string v0)return Quote(v0);
            if(j.Value is double n)return n.ToString("R",CultureInfo.InvariantCulture);
            if(j.Value is bool flag)return flag?"true":"false";
            return "null";
        }
        void Fields(J j,string key){
            if(j.Value is Dictionary<string,J> d){
                if(key!=""){EditorGUILayout.LabelField(key,EditorStyles.boldLabel);EditorGUI.indentLevel++;}
                foreach(var pair in d)Fields(pair.Value,pair.Key);
                if(key!="")EditorGUI.indentLevel--;
            }else if(j.Value is List<J> a){
                for(int i=0;i<a.Count;i++)Fields(a[i],key+" ["+i+"]");
            }else if(j.Value is bool flag)j.Value=EditorGUILayout.Toggle(key,flag);
            else if(j.Value is string str){
                using(new EditorGUI.DisabledScope(key=="id"))j.Value=EditorGUILayout.TextField(key,str);
            }else if(j.Value is double n){
                string title=labels.TryGetValue(key,out var text)?text:key;
                var field=new GUIContent(title,key);
                double v=EditorGUILayout.DoubleField(field,n);
                if(double.IsNaN(v)||double.IsInfinity(v))return;
                switch(key){
                    case "magazine":v=Mathf.Clamp((int)v,1,10000);break;
                    case "reserve":v=Mathf.Clamp((int)v,0,100000);break;
                    case "pellets":v=Mathf.Clamp((int)v,1,64);break;
                    case "chainJumps":case "penetration":v=Mathf.Clamp((int)v,0,64);break;
                    case "shotInterval":case "burnInterval":case "reloadTime":case "projectileLifetime":
                    case "blastRadius":case "splashRadius":case "viewScale":v=Math.Max(.01,v);break;
                    case "flameOpacity":case "coneDot":v=Mathf.Clamp01((float)v);break;
                    default:if(!key.StartsWith("viewOffset") && key!="projectileLift" && key!="slideTravel" && EditorGUI.indentLevel==0)v=Math.Max(0,v);break;
                }
                if(v!=n && GUI.changed)j.Value=v;
            }
        }
        void Save(){
            try{
                if(File.ReadAllText(FilePath)!=original)throw new IOException("JSON изменён снаружи. Перечитайте файл.");
                var data=Json(draft);var verified=J.Parse(data);
                string temp=FilePath+".tmp";
                File.WriteAllText(temp,data,new UTF8Encoding(false));
                File.Replace(temp,FilePath,null);
                original=data;dirty=false;
                CrestData.Weapon(index).Value=verified.Value;
                AssetDatabase.ImportAsset(FilePath);
                notice="Сохранено — "+FilePath;
            }catch(Exception e){notice=e.Message;}
        }
        void OnGUI(){
            var lab=CrestWeaponLab.Current;
            if(index<0)Read(lab?lab.index:0);
            if(lab && lab.index!=index && !dirty)Read(lab.index);
            if(!string.IsNullOrEmpty(notice))EditorGUILayout.HelpBox(notice,MessageType.Info);
            if(lab && lab.index!=index)EditorGUILayout.HelpBox("Сначала запишите или отмените правки предыдущего оружия.",MessageType.Warning);
            EditorGUILayout.LabelField(CrestData.WeaponIds[index]+(dirty?"  •  черновик":""),EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            using(new EditorGUI.DisabledScope(dirty)){
                if(GUILayout.Button("◀")){Read((index+CrestData.WeaponIds.Length-1)%CrestData.WeaponIds.Length);if(lab)lab.SelectGun(index);}
                if(GUILayout.Button("▶")){Read((index+1)%CrestData.WeaponIds.Length);if(lab)lab.SelectGun(index);}
            }
            if(GUILayout.Button("Сбросить правки"))Read(index);
            if(GUILayout.Button("В игру") && draft!=null)Save();
            EditorGUILayout.EndHorizontal();
            if(draft==null)return;
            scroll=EditorGUILayout.BeginScrollView(scroll);
            EditorGUI.BeginChangeCheck();Fields(draft,"");
            if(EditorGUI.EndChangeCheck()){dirty=true;notice="";}
            EditorGUILayout.EndScrollView();
        }
    }
}
