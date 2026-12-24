using UnityEngine;
using System.Collections.Generic;
namespace SectorCrest.FullGame {
    public static class CrestPace {
        [System.Serializable] class Row { public string id; public float metres,tempo=1,mass,impulse,live,hp; }
        [System.Serializable] class Table { public List<Row> rows=new List<Row>(); }
        const string Key="SectorCrest/FullGame/config/pace";
        static Table saved;
        static Row draft;
        static string note;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){saved=null;draft=null;note="";}
        static Row Find(string id){
            if(saved==null){
                var data=Resources.Load<TextAsset>(Key);
                saved=data?JsonUtility.FromJson<Table>(data.text):new Table();
            }
            foreach(var r in saved.rows)if(r.id==id)return r;
            return null;
        }
        static Row Current(CrestEnemy e)=>CrestPhysicsLab.Current && draft!=null && draft.id==e.Profile?draft:Find(e.Profile);
        public static float Factor(CrestEnemy e){
            var row=Current(e);
            return row==null?1:row.metres/Mathf.Max(.01f,e.BaseMetres);
        }
        public static float Tempo(CrestEnemy e)=>Current(e)?.tempo??1;
        static Row Get(string id)=>CrestPhysicsLab.Current && draft!=null && draft.id==id?draft:Find(id);
        public static float Weight(string id){
            var cfg=CrestData.Load("config/physics.json");
            return Get(id)?.mass??(id=="runner"?cfg["runnerMass"].F(28):id=="brute"?cfg["bruteMass"].F(180):cfg["mass"].F(55));
        }
        public static float Kick(string id)=>Get(id)?.impulse??(id=="brute"?0:1);
        public static float Live(string id)=>Get(id)?.live??(id=="brute"?0:1);
        public static float Health(CrestEnemy e,float hp){
            var v=Get(e.Profile);
            return v==null?hp:hp*v.hp/Mathf.Max(1,e.NormalHealth);
        }
#if UNITY_EDITOR
        static float Bar(string name,float value,float min,float max){
            GUILayout.Label(name+"   "+value.ToString("0.##"));
            GUILayout.BeginHorizontal();
            float delta=max>10?1:.05f;
            if(GUILayout.Button("−",GUILayout.Width(28)))value-=delta;
            value=GUILayout.HorizontalSlider(value,min,max);
            if(GUILayout.Button("+",GUILayout.Width(28)))value+=delta;
            GUILayout.EndHorizontal();
            return Mathf.Clamp(Mathf.Round(value/delta)*delta,min,max);
        }
        public static void Controls(CrestEnemy e,bool bench){
            if(draft==null||draft.id!=e.Profile){
                draft=null;var r=Find(e.Profile);
                draft=new Row{id=e.Profile,hp=r?.hp??e.NormalHealth,mass=Weight(e.Profile),live=Live(e.Profile),impulse=Kick(e.Profile),metres=r?.metres??e.BaseMetres,tempo=r?.tempo??1};note="";
            }
            GUILayout.Label($"Скорость   {draft.metres:F2} м/с");
            float m=GUILayout.HorizontalSlider(draft.metres,.15f,Mathf.Max(9,e.BaseMetres));
            GUILayout.Label($"Темп шага   ×{draft.tempo:F2}");
            float t=GUILayout.HorizontalSlider(draft.tempo,.4f,2);
            if(m!=draft.metres||t!=draft.tempo){
                draft.metres=Mathf.Round(m*100)/100;draft.tempo=Mathf.Round(t*100)/100;note="Предпросмотр";
            }
            float hp=Bar("Базовые HP",draft.hp,1,Mathf.Max(e.NormalHealth*2,e.Boss?5000:500));
            if(hp!=draft.hp){
                draft.hp=hp;note="Предпросмотр";
                if(e.Alive)e.HP.Value=e.MaxHP.Value=hp*(bench?20:1);
            }
            float priorMass=draft.mass,priorKick=draft.impulse,priorPush=draft.live;
            draft.mass=Bar("Масса тела, кг",draft.mass,10,500);
            draft.impulse=Bar("Импульс при смерти ×",draft.impulse,0,4);
            draft.live=Bar("Толчок живого ×",draft.live,0,4);
            if(hp!=draft.hp || priorMass!=draft.mass || priorKick!=draft.impulse || priorPush!=draft.live)note="Предпросмотр";
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("В игру")){
                var copy=JsonUtility.FromJson<Table>(JsonUtility.ToJson(saved));
                copy.rows.RemoveAll(r=>r.id==draft.id);
                
                    copy.rows.Add(JsonUtility.FromJson<Row>(JsonUtility.ToJson(draft)));
                const string path="Assets/SectorCrest/FullGame/Resources/"+Key+".json";
                try{
                    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                    System.IO.File.WriteAllText(path,JsonUtility.ToJson(copy,true));
                    UnityEditor.AssetDatabase.ImportAsset(path);
                    saved=copy;note="Сохранено • "+draft.id;
                }catch(System.Exception ex){note=ex.Message;}
            }
            if(GUILayout.Button("Заводские")){draft.mass=CrestData.Load("config/physics.json")[e.Id=="runner"?"runnerMass":e.Id=="brute"?"bruteMass":"mass"].F(55);
                draft.live=draft.impulse=e.Id=="brute"?0:1;draft.hp=e.NormalHealth;
                if(e.Alive)e.HP.Value=e.MaxHP.Value=draft.hp*(bench?20:1);
                draft.metres=e.BaseMetres;draft.tempo=1;note="Нажми «В игру» для записи";}
            GUILayout.EndHorizontal();if(!string.IsNullOrEmpty(note))GUILayout.Label(note);
        }
#endif
    }
}
