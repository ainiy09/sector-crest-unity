using UnityEditor;
using UnityEngine;
namespace SectorCrest.FullGame.Editor
{
    public sealed class CrestClassLabWindow:EditorWindow
    {
        static readonly string[] Names={"Штурмовик","Бастион","Медик","Инженер","Призрак","Подрывник"};
        int role,level=30,branch,enemyKind;
        ulong build;Vector2 scroll;
        [MenuItem("Tools/Sector Crest/Class Progression/Class Lab (local only)")]
        static void Open(){GetWindow<CrestClassLabWindow>("Class Lab");}
        void OnEnable(){if(CrestClassLab.Active){role=CrestClassLab.Role;level=CrestClassLab.Level;build=CrestClassLab.Build;}}
        void OnInspectorUpdate(){if(Application.isPlaying)Repaint();}
        void FillBranch(int b)
        {
            build=0;int left=level;
            // Fixed deterministic loadout. Fill sequentially; level 17 reaches one legal capstone (4/4/4/4/1).
            if(level>=17&&level<20){for(int t=0;t<4;t++){build=CrestTalentProfile.WithRank(build,b,t,4);left-=4;}build=CrestTalentProfile.WithRank(build,b,4,1);left--;for(int t=0;t<3&&left>0;t++,left--)build=CrestTalentProfile.WithRank(build,b,t,5);}
            else for(int t=0;t<5&&left>0;t++){int n=Mathf.Min(left,CrestTalentProfile.MaxRank(t));build=CrestTalentProfile.WithRank(build,b,t,n);left-=n;}
            int second=(b+1)%3;
            for(int t=0;t<5&&left>0;t++){int n=Mathf.Min(left,CrestTalentProfile.MaxRank(t));build=CrestTalentProfile.WithRank(build,second,t,n);left-=n;}
        }
        void OnGUI()
        {
            EditorGUILayout.HelpBox("Локальная лаборатория в редакторе. Реальные карьеры и билды не изменяются. Внешние подключения запрещены. В режиме Play открывайте обычное лобби и запускайте карту; автоматические волны не идут.",MessageType.Info);
            scroll=EditorGUILayout.BeginScrollView(scroll);
            if(!Application.isPlaying){
                int next=EditorGUILayout.Popup("Класс",role,Names);if(next!=role){role=next;build=0;}
                int l=EditorGUILayout.IntSlider("Уровень",level,1,30);if(l!=level){level=l;if(!CrestTalentProfile.Valid(role,level,build))build=0;}
                var branches=CrestData.Load("config/operatives-draft.json")["classes"][role]["branches"];
                string[] branchNames={branches[0]["name"].S(),branches[1]["name"].S(),branches[2]["name"].S()};
                branch=EditorGUILayout.Popup("Ветка для примерки",branch,branchNames);
                EditorGUILayout.BeginHorizontal();if(GUILayout.Button("Заполнить ветку"))FillBranch(branch);if(GUILayout.Button("Сброс"))build=0;EditorGUILayout.EndHorizontal();
                for(int b=0;b<3;b++){
                    EditorGUILayout.LabelField(branchNames[b],EditorStyles.boldLabel);
                    for(int t=0;t<5;t++){
                        int old=CrestTalentProfile.Talent(build,b,t),n=EditorGUILayout.IntSlider(branches[b]["nodes"][t]["name"].S(),old,0,CrestTalentProfile.MaxRank(t));
                        ulong candidate=CrestTalentProfile.WithRank(build,b,t,n);if(CrestTalentProfile.Valid(role,level,candidate))build=candidate;
                    }
                }
                EditorGUILayout.LabelField("Очки",CrestTalentProfile.Spent(build)+" / "+level);
                GUI.enabled=CrestTalentProfile.Valid(role,level,build);if(GUILayout.Button("Активировать тестовый профиль"))CrestClassLab.Configure(role,level,build);GUI.enabled=true;
                EditorGUILayout.HelpBox(CrestClassLab.Active?"Тестовый профиль активен. После завершения отключите лабораторию кнопкой ниже.":"Обычный профиль активен.",MessageType.None);
                if(GUILayout.Button("Отключить и вернуться к обычной игре"))CrestClassLab.Disable();
            }else if(CrestClassLab.Active){
                EditorGUILayout.LabelField("ТЕСТ · XP НЕ СОХРАНЯЕТСЯ",EditorStyles.boldLabel);
                var p=CrestPlayer.Local;var session=CrestSession.Instance;
                if(!p||!p.IsSpawned||!p.IsServer||!session||!session.Ready){EditorGUILayout.LabelField("Запустите локальное лобби и матч.");}
                else{
                    EditorGUILayout.LabelField("Класс",Names[Mathf.Clamp(p.Role.Value,0,5)]);EditorGUILayout.LabelField("HP / броня",p.HP.Value.ToString("F1")+" / "+p.MaxHP.ToString("F1")+"   |   "+p.Armor.Value.ToString("F1")+" / "+p.MaxArmor.ToString("F1"));
                    if(GUILayout.Button("Восстановить игрока")){if(!p.Alive)p.Stand(false);if(p.Alive){p.HP.Value=p.MaxHP;p.Armor.Value=p.MaxArmor;}}
                    if(GUILayout.Button("Ранить до 25% HP (тестовый контроль)")){if(p.Alive)p.HP.Value=p.MaxHP*.25f;}
                    if(GUILayout.Button("Проверить смертельное попадание"))p.Hurt(100000,false);
                    if(GUILayout.Button("Заполнить заряд X и V")){p.TalentResetUltimateForLab();p.TalentSkillCharges.Value=p.SkillMaxCharges;p.SkillReady.Value=0;}
                    if(GUILayout.Button("Заполнить ресурсы теста")){p.Credits.Value=10000;p.TalentScrap.Value=100;p.Kits.Value=2;p.TalentMines.Value=3;p.TalentEnergy.Value=p.TalentEnergyCapacity;}
                    enemyKind=EditorGUILayout.Popup("Противник",Mathf.Clamp(enemyKind,0,CrestData.MobIds.Length-1),CrestData.MobIds);
                    if(GUILayout.Button("Создать противника"))session.SpawnClassLab(enemyKind);
                    if(GUILayout.Button("Экспорт последних событий (CSV)")){string path=EditorUtility.SaveFilePanel("Class Lab events","","SectorCrest-ClassLab-events.csv","csv");if(!string.IsNullOrEmpty(path))System.IO.File.WriteAllText(path,CrestTalentEventLedger.Csv());}
                }
            }else EditorGUILayout.LabelField("Остановите Play Mode, чтобы включить Class Lab.");
            EditorGUILayout.EndScrollView();
        }
    }
}
