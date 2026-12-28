using UnityEngine;
namespace SectorCrest.FullGame
{
    public partial class CrestLauncher
    {
        // Real career builds and a completely separate rank-30 preview sandbox.
        // Rank-30 preview data is never read by JoinPayload.
        readonly int[,,,] trialRanks=new int[6,3,3,5];
        readonly int[] previewSlot=new int[6];
        readonly int[] liveSlot=new int[6];
        readonly ulong[,] liveRanks=new ulong[6,3];
        static readonly int[] maxRanks={5,5,5,4,1},gates={0,4,8,12,16};
        int selectedTalent;
        bool maxPreview,previewLoaded; // default to real career, even if an old preview opens at max
        string draftNotice="";
        float draftNoticeUntil;
        static readonly Vector2 corePosition=new Vector2(728,570);
        static readonly Vector2[,] nodePositions={
            {new Vector2(616,570),new Vector2(511,570),new Vector2(406,570),new Vector2(301,570),new Vector2(196,570)},
            {new Vector2(810,489),new Vector2(893,423),new Vector2(976,357),new Vector2(1059,291),new Vector2(1142,252)},
            {new Vector2(812,650),new Vector2(895,708),new Vector2(978,768),new Vector2(1061,828),new Vector2(1144,888)}
        };
        // Same icon grammar across all trees; Assault uses the approved concept's 15 symbols.
        static readonly int[,] talentIcons={
            {0,1,2,3,4,5,6,7,8,9,10,11,12,13,14},
            {13,10,14,2,13,9,6,8,1,9,5,13,8,11,3},
            {10,13,6,1,10,3,7,12,14,3,12,10,11,13,14},
            {13,6,5,10,13,0,5,1,8,9,8,7,9,6,8},
            {0,2,1,9,4,6,9,5,14,8,0,13,12,1,4},
            {8,3,9,1,8,11,3,1,12,11,5,7,6,2,8}
        };
        static string DraftKey(int role,int slot)=>"SC.Preview.v1."+role+"."+slot;
        int CurrentSlot(int role)=>maxPreview?previewSlot[role]:liveSlot[role];
        int RankAt(int role,int b,int t)=>maxPreview?trialRanks[role,previewSlot[role],b,t]:CrestTalentProfile.Talent(liveRanks[role,liveSlot[role]],b,t);
        void SetRank(int role,int b,int t,int rank){
            if(maxPreview)trialRanks[role,previewSlot[role],b,t]=rank;
            else liveRanks[role,liveSlot[role]]=CrestTalentProfile.WithRank(liveRanks[role,liveSlot[role]],b,t,rank);
        }
        int PreviewBudget(int role)=>maxPreview?30:CrestTalentProfile.Rank(role);
        int LiveSpent(int role)=>CrestTalentProfile.Spent(CrestTalentProfile.Selected(role));
        int LiveFree(int role)=>Mathf.Max(0,CrestTalentProfile.Rank(role)-LiveSpent(role));
        void SelectTalentSlot(int role,int slot){
            if(maxPreview){previewSlot[role]=slot;PlayerPrefs.SetInt("SC.Preview.v1.Slot."+role,slot);PlayerPrefs.Save();}
            else{liveSlot[role]=slot;CrestTalentProfile.SelectSlot(role,slot);}
        }
        void PersistCurrent(int role){
            if(maxPreview){
                int slot=previewSlot[role];if(!ValidDraft(role,slot))return;
                var ranks=new char[15];for(int i=0;i<15;i++)ranks[i]=(char)('0'+trialRanks[role,slot,i/5,i%5]);
                PlayerPrefs.SetString(DraftKey(role,slot),new string(ranks));PlayerPrefs.Save();
            }else CrestTalentProfile.SaveSlot(role,liveSlot[role],liveRanks[role,liveSlot[role]]);
        }
        int Spent(int role){int n=0;for(int b=0;b<3;b++)for(int t=0;t<5;t++)n+=RankAt(role,b,t);return n;}
        int BranchSpent(int role,int branch){int n=0;for(int t=0;t<5;t++)n+=RankAt(role,branch,t);return n;}
        int LowerSpent(int role,int branch,int tier){int n=0;for(int t=0;t<tier;t++)n+=RankAt(role,branch,t);return n;}
        bool ValidDraft(int role,int slot)
        {
            int total=0;
            for(int b=0;b<3;b++){
                int lower=0;
                for(int t=0;t<5;t++){
                    int rank=trialRanks[role,slot,b,t];
                    if(rank<0 || rank>maxRanks[t] || (rank>0 && lower<gates[t]))return false;
                    lower+=rank;total+=rank;
                }
            }
            return total<=30;
        }
        void EnsurePreviewDrafts()
        {
            if(previewLoaded)return;previewLoaded=true;
            maxPreview=false;
            for(int r=0;r<6;r++){
                liveSlot[r]=CrestTalentProfile.SelectedSlot(r);
                for(int slot=0;slot<3;slot++)liveRanks[r,slot]=CrestTalentProfile.ReadSlot(r,slot);
                previewSlot[r]=Mathf.Clamp(PlayerPrefs.GetInt("SC.Preview.v1.Slot."+r,0),0,2);
                for(int s=0;s<3;s++){
                    string saved=PlayerPrefs.GetString(DraftKey(r,s),"");
                    if(saved.Length!=15)continue;
                    bool digits=true;
                    for(int i=0;i<15;i++)if(saved[i]<'0' || saved[i]>'5'){digits=false;break;}
                    if(digits)for(int i=0;i<15;i++)trialRanks[r,s,i/5,i%5]=saved[i]-'0';
                    if(!digits || !ValidDraft(r,s))for(int b=0;b<3;b++)for(int t=0;t<5;t++)trialRanks[r,s,b,t]=0;
                }
            }
        }
        void SavePreviewDrafts()
        {
            PersistCurrent(roleChoice);
            if(!maxPreview)CrestTalentProfile.SelectSlot(roleChoice,liveSlot[roleChoice]);
            draftNotice=maxPreview?"Примерка сохранена · не влияет на бой":"Боевой билд сохранён";draftNoticeUntil=Time.unscaledTime+2.5f;
        }
        void ClearPreview(int role){for(int b=0;b<3;b++)for(int t=0;t<5;t++)SetRank(role,b,t,0);PersistCurrent(role);}
        bool CanPreviewChange(int role,int b,int t,int delta,int budget)
        {
            int old=RankAt(role,b,t);
            if(delta>0 && (Spent(role)>=budget || old>=maxRanks[t]))return false;
            if(delta<0 && old<=0)return false;
            SetRank(role,b,t,old+delta);
            bool valid=maxPreview?ValidDraft(role,CurrentSlot(role)):CrestTalentProfile.Valid(role,budget,liveRanks[role,CurrentSlot(role)]);
            SetRank(role,b,t,old);
            return valid;
        }
        void PreviewChange(int b,int t,int delta,int budget)
        {
            if(CanPreviewChange(roleChoice,b,t,delta,budget)){
                SetRank(roleChoice,b,t,RankAt(roleChoice,b,t)+delta);PersistCurrent(roleChoice);
            }
        }
        int NodeState(int b,int t,int budget)
        {
            if(RankAt(roleChoice,b,t)>0)return 2;
            return CanPreviewChange(roleChoice,b,t,1,budget)?1:0;
        }
        void SelectOperative(int r)
        {
            if(roleChoice==r)return;roleChoice=r;branchChoice=0;selectedTalent=0;
            PlayerPrefs.SetInt(RoleKey,r);PlayerPrefs.Save();
        }
        void OperatorPanel()
        {
            var data=CrestData.Load("config/operatives-draft.json")["classes"][roleChoice]["branches"];
            int budget=PreviewBudget(roleChoice);
            ArenaPlate(new Rect(0,0,1920,141));ArenaImage(new Rect(0,0,1920,8),arenaHazard,Color.white);
            ArenaLogo(40,25,66);
            ArenaTextAt(new Rect(120,12,400,58),"СЕКТОР КРЕСТ",31,ArenaText,true);
            ArenaTextAt(new Rect(555,15,610,58),RoleNames[roleChoice].ToUpperInvariant(),34,ArenaText,true);
            ArenaTextAt(new Rect(560,70,420,29),"УРОВЕНЬ "+CrestTalentProfile.Rank(roleChoice)+"  •  "+(CrestTalentProfile.XpForNext(roleChoice)==0?"МАКСИМУМ":CrestTalentProfile.XpIntoRank(roleChoice)+" / "+CrestTalentProfile.XpForNext(roleChoice)+" XP"),17,ArenaSoft,true);
            // Preview switch is explicit and never activates its ranks in actual matches.
            if(ArenaButton(new Rect(915,65,257,35),maxPreview?"ПРИМЕРКА · ур. 30":"БОЕВОЙ БИЛД",false,maxPreview,true,16)){
                maxPreview=!maxPreview;budget=PreviewBudget(roleChoice);draftNotice="";draftNoticeUntil=0;
            }
            ArenaTextAt(new Rect(1193,12,244,30),"ОЧКИ НАВЫКОВ",14,ArenaSoft,true);
            ArenaTextAt(new Rect(1190,41,108,58),Mathf.Max(0,budget-Spent(roleChoice)).ToString("00"),46,ArenaGold,true);
            ArenaTextAt(new Rect(1285,62,165,33),"СВОБОДНО",17,ArenaSoft,true);
            ArenaTextAt(new Rect(1460,25,410,25),maxPreview?"БИЛДЫ ПРИМЕРКИ":"БОЕВЫЕ БИЛДЫ",14,ArenaSoft,true);
            for(int s=0;s<3;s++)if(ArenaButton(new Rect(1460+s*140,56,132,40),"Билд "+(s+1),false,CurrentSlot(roleChoice)==s,true,17)){SelectTalentSlot(roleChoice,s);branchChoice=0;selectedTalent=0;}
            for(int r=0;r<6;r++)if(ArenaButton(new Rect(145+r*206,103,198,36),RoleNames[r].ToUpperInvariant(),false,r==roleChoice,true,14)){
                SelectOperative(r);data=CrestData.Load("config/operatives-draft.json")["classes"][roleChoice]["branches"];budget=PreviewBudget(roleChoice);
            }
            ArenaTextAt(new Rect(48,151,650,47),"ДЕРЕВО НАВЫКОВ",23,ArenaText,true);
            ArenaTextAt(new Rect(1100,153,770,42),maxPreview?"Примерка · эти ранги не действуют в бою":"Активен в следующем матче · сохраняется автоматически",15,ArenaSoft,false,TextAnchor.MiddleRight);
            Rect board=new Rect(40,202,1350,748);
            ArenaPlate(board);ArenaPlate(new Rect(1410,202,470,748));
            ArenaImage(new Rect(58,214,220,12),arenaHazard,Color.white);ArenaImage(new Rect(1150,924,220,12),arenaHazard,Color.white);
            ArenaImage(new Rect(50,223,180,90),arenaStain,new Color(1,1,1,.75f));ArenaImage(new Rect(1208,851,165,86),arenaStain,new Color(1,1,1,.75f));
            ArenaImage(new Rect(143,725,110,110),arenaBio,new Color32(120,89,44,125));
            // Clip the large concentric circles to the actual tree panel.
            GUI.BeginGroup(board);
            try{
                Vector2 center=corePosition-board.position;
                foreach(float radius in new[]{106f,205f,304f,403f,502f})
                    ArenaImage(new Rect(center.x-radius,center.y-radius,radius*2,radius*2),arenaRing,new Color32(109,86,47,45));
            }finally{GUI.EndGroup();}
            // Behind the nodes, colored links identify invested paths; locked paths are muted.
            for(int b=0;b<3;b++){
                Vector2 prev=corePosition;
                for(int t=0;t<5;t++){
                    Vector2 at=nodePositions[b,t];int state=NodeState(b,t,budget);
                    ArenaCable(prev,at,ArenaInk,9);
                    ArenaCable(prev,at,state==2?ArenaBranches[b]:Color.Lerp(ArenaBorder,ArenaBranches[b],.2f),state==2?4:2);
                    prev=at;
                }
            }
            // Branch headings, intentionally only names and total invested.
            Vector2[] headers={new Vector2(87,272),new Vector2(694,242),new Vector2(470,832)};
            for(int b=0;b<3;b++){
                Rect h=new Rect(headers[b].x,headers[b].y,252,64);
                ArenaSolid(h,Color.Lerp(ArenaPlateColor,ArenaBranches[b],.12f));ArenaStroke(h,ArenaBranches[b]);ArenaSolid(new Rect(h.x+3,h.y+6,3,52),ArenaBranches[b]);
                ArenaTextAt(new Rect(h.x+15,h.y+5,222,31),data[b]["name"].S().ToUpperInvariant(),22,ArenaBranches[b],true);
                ArenaTextAt(new Rect(h.x+15,h.y+37,222,25),BranchSpent(roleChoice,b)+"/20",15,ArenaSoft,true);
            }
            ArenaBadge(corePosition,71,ArenaClassIcons[roleChoice],ArenaGold);
            ArenaImage(new Rect(corePosition.x-38,corePosition.y-38,76,76),arenaBio,new Color32(214,181,114,50));
            int hoverB=-1,hoverT=-1;
            for(int b=0;b<3;b++)for(int t=0;t<5;t++){
                var at=nodePositions[b,t];int state=NodeState(b,t,budget);var col=state==2?ArenaBranches[b]:Color.Lerp(ArenaDim,ArenaBranches[b],state==1?.5f:0);
                bool selected=b==branchChoice && t==selectedTalent;
                if(selected){ArenaImage(new Rect(at.x-48,at.y-48,96,96),arenaRing,ArenaGold);}
                ArenaBadge(at,36,talentIcons[roleChoice,b*5+t],col,state==2);
                if(state==0)ArenaImage(new Rect(at.x-27,at.y+3,54,54),arenaLock,ArenaDim);
                string name=data[b]["nodes"][t]["name"].S();
                Rect text=b==0?new Rect(at.x-104,at.y+(t%2==0?-96:42),208,45):new Rect(at.x+45,at.y-22,176,43);
                ArenaTextAt(text,name,16,state!=0?ArenaText:ArenaDim,true,b==0?TextAnchor.UpperCenter:TextAnchor.UpperLeft,true);
                float captionHeight=Mathf.Clamp(arenaLabel.CalcHeight(new GUIContent(name),text.width),19,40);
                Rect rank=new Rect(text.x,text.y+captionHeight+2,text.width,22);
                ArenaTextAt(rank,RankAt(roleChoice,b,t)+"/"+maxRanks[t],14,col,true,b==0?TextAnchor.UpperCenter:TextAnchor.UpperLeft);
                Rect hit=new Rect(at.x-40,at.y-40,80,80);
                if(hit.Contains(Event.current.mousePosition)){
                    hoverB=b;hoverT=t;
                    if(Event.current.type==EventType.MouseDown && Event.current.button==1){branchChoice=b;selectedTalent=t;PreviewChange(b,t,-1,budget);Event.current.Use();}
                }
                if(GUI.Button(hit,GUIContent.none,GUIStyle.none)){branchChoice=b;selectedTalent=t;}
            }
            ArenaTalentDetail(data,budget);
            ArenaPlate(new Rect(40,969,1840,78));
            if(Time.unscaledTime<draftNoticeUntil)ArenaTextAt(new Rect(67,980,1100,52),draftNotice,19,ArenaGold,true);
            else if(Spent(roleChoice)>budget)ArenaTextAt(new Rect(67,980,1100,52),"Недостаточно очков. Уменьшите ранги.",19,ArenaSoft,true);
            if(ArenaButton(new Rect(1210,986,198,44),"СБРОСИТЬ",false,false,Spent(roleChoice)>0,17))ClearPreview(roleChoice);
            if(ArenaButton(new Rect(1422,986,210,44),"НАЗАД",false,false,true,17))operatorMenu=false;
            if(ArenaButton(new Rect(1647,986,215,44),"СОХРАНИТЬ",true,false,true,17))SavePreviewDrafts();
            // The very short hover info is drawn last, no always-visible duplicate.
            if(hoverB>=0 && Event.current.type==EventType.Repaint){
                var p=Event.current.mousePosition;
                var r=new Rect(Mathf.Clamp(p.x+18,60,1010),Mathf.Clamp(p.y+22,220,844),355,83);
                int open=LowerSpent(roleChoice,hoverB,hoverT);
                string sub=RankAt(roleChoice,hoverB,hoverT)>0?"Прокачано · ранг "+RankAt(roleChoice,hoverB,hoverT)+"/"+maxRanks[hoverT]:
                    open<gates[hoverT]?"Ещё "+(gates[hoverT]-open)+" очков в ветке":Spent(roleChoice)>=budget?"Нет свободных очков":"Доступно";
                ArenaPlate(r,false);
                ArenaTextAt(new Rect(r.x+15,r.y+8,r.width-30,32),data[hoverB]["nodes"][hoverT]["name"].S(),18,ArenaBranches[hoverB],true);
                ArenaTextAt(new Rect(r.x+15,r.y+44,r.width-30,29),sub,15,ArenaText);
            }
        }
        void ArenaTalentDetail(J branches,int budget)
        {
            int b=branchChoice,t=selectedTalent;int rank=RankAt(roleChoice,b,t);
            var n=branches[b]["nodes"][t];var col=ArenaBranches[b];
            ArenaBadge(new Vector2(1491,287),42,talentIcons[roleChoice,b*5+t],col);
            ArenaTextAt(new Rect(1550,235,305,64),n["name"].S().ToUpperInvariant(),28,ArenaText,true,TextAnchor.MiddleLeft,true);
            if(t==4)ArenaTextAt(new Rect(1550,303,305,28),"КЛЮЧЕВОЙ ТАЛАНТ",14,col,true);
            ArenaSolid(new Rect(1442,347,410,1.5f),ArenaBorder);
            ArenaTextAt(new Rect(1442,380,410,275),n["effect"].S().Replace("≤","до ").Replace("≥","от ").Replace("−","-"),22,ArenaText,false,TextAnchor.UpperLeft,true);
            int lower=LowerSpent(roleChoice,b,t);
            if(rank==0 && lower<gates[t]){
                ArenaTextAt(new Rect(1442,680,410,65),"Чтобы открыть: ещё "+(gates[t]-lower)+" очков в ветке.",18,ArenaSoft,true,TextAnchor.UpperLeft,true);
            }
            bool canMinus=CanPreviewChange(roleChoice,b,t,-1,budget),canPlus=CanPreviewChange(roleChoice,b,t,1,budget);
            if(rank>0 && !canMinus)ArenaTextAt(new Rect(1442,727,410,50),"Сначала уберите зависимые ранги.",16,ArenaSoft,false,TextAnchor.UpperLeft,true);
            ArenaSolid(new Rect(1442,799,410,1.5f),ArenaBorder);
            ArenaTextAt(new Rect(1442,815,100,44),"РАНГ",15,ArenaSoft,true);
            ArenaTextAt(new Rect(1536,815,120,44),rank+" / "+maxRanks[t],24,col,true);
            if(ArenaButton(new Rect(1702,814,68,46),"-",false,false,canMinus,25))PreviewChange(b,t,-1,budget);
            if(ArenaButton(new Rect(1780,814,68,46),"+",false,false,canPlus,25))PreviewChange(b,t,1,budget);
            ArenaTextAt(new Rect(1442,877,410,45),rank>0?"Прокачано":canPlus?"Доступно":"Недоступно",18,rank>0?col:canPlus?ArenaText:ArenaDim,true);
        }
    }
}
