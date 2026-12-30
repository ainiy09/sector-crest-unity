using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;
using System.Collections.Generic;

namespace SectorCrest.FullGame {
public partial class CrestPlayer {
    public NetworkVariable<int> Credits=new NetworkVariable<int>(500);
    public NetworkVariable<int> Kits=new NetworkVariable<int>();
    public NetworkVariable<int> Role=new NetworkVariable<int>();
    public NetworkVariable<Vector3> FallenAt=new NetworkVariable<Vector3>();
    public NetworkVariable<double> SkillReady=new NetworkVariable<double>();
    public NetworkVariable<double> BoostUntil=new NetworkVariable<double>();
    public NetworkVariable<Vector3> Device=new NetworkVariable<Vector3>();
    public NetworkVariable<double> DeviceEnd=new NetworkVariable<double>();
    static readonly string[] roles={"Штурмовик","Бастион","Медик","Инженер","Призрак","Подрывник"};
    static readonly string[] skills={"Форсаж","Таран","Биополе","Турель","Сдвиг","Кассета"};
    static readonly int[] healthBase={110,150,100,100,80,120},armorMax={125,200,100,125,75,125},initialArmor={25,75,20,40,15,40},cool={30,22,25,40,12,28};
    static readonly float[] pace={1,.85f,1.05f,.95f,1.2f,.95f};
    double Now=>NetworkManager.ServerTime.Time;
    public bool Survival=>CrestSession.Instance && !CrestSession.Instance.Campaign && !CrestAILab.Current && !CrestPhysicsLab.Current;
    public bool Defeated=>Survival && CrestSession.Instance.Phase.Value==9;
    bool Trading=>Survival && (CrestSession.Instance.Phase.Value==8 || CrestSession.Instance.Phase.Value==3);
    bool Boosted=>Survival && IsSpawned && BoostUntil.Value>Now;
    public bool InStore{get;private set;}
    float bloom,lastBurst=-10;
    int previousGun=-1;
    public float SpreadFactor{get;private set;}=1;
    public float FlameCone(float dot)=>Mathf.Clamp(1-(1-dot)*SpreadFactor,.82f,.9999f);
    void Bloom(bool ads){
        string id=WeaponId(Selected.Value);
        float max=id=="vihr"?2.1f:id=="shmel"?2.45f:id=="impuls"?2.8f:id=="razlom"?2.35f:
            id=="kriostaz"?2:id=="grozovoy-kontur"?1.8f:id=="plazmator"?1.6f:id=="peklo"?1.24f:1;
        float scatter=(ads && AdsWeapon(id)?.6f*TalentRecoilFactor:1)*(Boosted?.5f:1);
        SpreadFactor=scatter;
        if(max==1){previousGun=-1;return;}
        float delay=Time.time-lastBurst-Gun["shotInterval"].F(.15f);
        bloom=previousGun==Selected.Value?Mathf.Max(0,bloom-Mathf.Max(0,delay-.055f)*2.5f):0;
        SpreadFactor=Mathf.Lerp(1,max,bloom)*scatter;
        previousGun=Selected.Value;lastBurst=Time.time;bloom=Mathf.Min(1,bloom+.135f);
    }
    void InitRole(int id){
        Role.Value=id;TalentValidate();HP.Value=MaxHP;Armor.Value=initialArmor[id];
    }
    public static void KillPay(CrestEnemy enemy){
        if(!enemy||!enemy.TalentRewardEligible)return;
        int n=All.FindAll(x=>x && x.IsSpawned).Count;
        int pay=enemy.Boss?550:enemy.Id=="grunt"?10:enemy.Id=="brute"?40:enemy.Data["special"].B()?35:18;
        foreach(var p in All)if(p && p.IsSpawned && p.Survival && !p.Defeated)
            p.Credits.Value+=Mathf.RoundToInt(pay/(1+.25f*Mathf.Max(0,n-1)));
    }
    public void WavePay(int wave){
        if(!IsServer || !Survival || Defeated || wave<=talentWaveRewarded)return;
        Credits.Value+=150+25*wave;
        TalentGrantXp(100+wave*20);TalentWaveCharge(wave);
    }
    [Rpc(SendTo.Owner,InvokePermission=RpcInvokePermission.Server)]
    void EarnRpc(int amount,int role){
        CrestTalentProfile.AddXp(role,amount);
    }
    internal static int Rank(int id){
        return CrestTalentProfile.Rank(id);
    }
    void Down(){
        Vector3 p=transform.position;
        FallenAt.Value=p.y< -8?CrestMap.Start-Vector3.up:CrestSecondaryZone.GroundPoint(p);
        talentEnemyHpDebt=0;ramUntil=0;BoostUntil.Value=0;TalentTempHP.Value=0;TalentShield.Value=0;TalentMomentum.Value=0;TalentResetAttackSequence();if(!TalentTryArmSoloRevive())TalentTryArmUltSolo();
    }
    float lootAfter;
    public bool CanTakeLoot=>Time.time>=lootAfter;
    public void Stand(bool wave){
        if(!IsServer || Alive || !Survival || Defeated)return;
        HookCaptor.Value=ulong.MaxValue;TalentThrowableReset(wave);
        HP.Value=wave?MaxHP:MaxHP*.5f;Armor.Value=0;
        if(wave){
            RespawnProtectedUntil.Value=Unity.Netcode.NetworkManager.Singleton.ServerTime.Time+2.5;
            // Full loss only on wave respawn. Revive leaves the inventory untouched.
            lootAfter=Time.time+1;CancelServerSecondary();secondaryReadyAt.Clear();
            Reloading.Value=false;AmmoMode.Value=0;previousGun=-1;
            int starter=Mathf.Max(0,System.Array.IndexOf(CrestData.WeaponIds,CrestData.Player["startWeapon"].S("iskra")));
            Owned.Value=1<<starter;
            Selected.Value=starter;
            for(int i=0;i<Magazines.Count;i++){
                Magazines[i]=i==starter?Capacity(i):0;
                Reserves[i]=i==starter?CrestData.Weapon(i)["reserve"].I():0;
            }
        }
        TeleportRpc(wave?CrestMap.Start+Vector3.right*(OwnerClientId%4)*1.1f:FallenAt.Value+Vector3.up*.99f);
    }
    CrestPlayer Patient(){
        if(!Alive || !Survival || Defeated || IsHookCaptured)return null;
        CrestPlayer best=null;float d=2.65f;
        foreach(var p in All)if(p && p!=this && p.IsSpawned && !p.Alive){
            var goal=p.FallenAt.Value+Vector3.up*.36f;
            float dist=Vector3.Distance(transform.position,goal);
            if(dist<d && CrestCombat.Visible(transform.position,goal,transform)){best=p;d=dist;}
        }
        return best;
    }
    // Resolve E on the server: a valid patient with a kit takes priority;
    // without a kit or a reachable patient the map interaction remains available.
    internal bool CanFieldRevive=>Survival && CrestSession.Instance.Phase.Value!=4 &&
        Kits.Value>0 && Patient()!=null;
    internal bool TryFieldRevive(){
        if(!IsServer || !Survival || Defeated || Kits.Value<=0 || CrestSession.Instance.Phase.Value==4)return false;
        if(TalentReviveUntil.Value>0)return true;var p=Patient();return BeginTalentRevive(p);
    }
    static readonly int[] prices={350,100,100,100,180,180,300,300,350,400};
    static readonly string[] names={"Реанимационный набор","Аптечка  +35 HP","Броня  +40","Запас  +3 магазина","Толкающие патроны","Взрывные патроны","Макс. здоровье","Ёмкость магазина","Перезарядка","Урон оружия"};
    static readonly int[] mods={0,2,3,5};
    int Price(int i){
        // Engineer passive: the existing unambiguously defensive shop item is armor.
        // Control/utility throwables are not tagged defensive until their category is specified.
        if(i==2&&Role.Value==3)return Mathf.RoundToInt(prices[i]*.80f);
        if(i<10)return prices[i]+(i>=6?Level(mods[i-6])*180:0);
        switch(WeaponId(i-10)){
            case "iskra":return 200;case "shmel":return 500;case "impuls":return 750;case "grom":return 900;
            case "razlom":return 1100;case "vihr":return 1500;case "kriostaz":return 1700;case "peklo":return 1800;
            case "relsa":return 2000;case "granit":return 2200;case "plazmator":return 2400;default:return 2800;
        }
    }
    bool Available(int i){
        if(i==0)return Kits.Value<2 && All.Count>1;
        if(!Alive)return false;
        if(i>=10)return (Owned.Value&(1<<(i-10)))==0;
        if(i>=6)return Level(mods[i-6])<CrestData.Upgrade(mods[i-6])["max"].I();
        if(i==3)return Reserves[Selected.Value]<Gun["reserve"].I()*2;
        if(i==4)return PushCharges.Value<CrestData.Load("config/ammo/push.json")["maxCharges"].I(36);
        if(i==5)return BlastCharges.Value<CrestData.Load("config/ammo/blast.json")["maxCharges"].I(24);
        return Alive && (i==1?(HP.Value<MaxHP||Role.Value==2&&Talent(2,3)>0&&TalentTempHP.Value<10*Talent(2,3)):Armor.Value<MaxArmor);
    }
    [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
    void OrderRpc(int i){
        if(!Trading || i<0 || i>=10+CrestData.WeaponIds.Length || !Available(i))return;
        int price=Price(i);if(Credits.Value<price)return;
        if(i==0){Kits.Value++;PickupSoundRpc(1);}
        else {
            int kind=i>=10?4:i>=6?5:i>=4?i+2:i;
            int item=i>=10?i-10:i>=6?mods[i-6]:0;
            if(!Collect(kind,item))return;
            PickupSoundRpc(kind);
        }
        Credits.Value-=price;
    }
    [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
    void TalentMineOrderRpc(){if(IsServer&&Trading&&TalentCanBuyMine)TalentBuyMine();}
    void Store(bool show){
        InStore=show;Cursor.lockState=show?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=show;
    }
    bool ShopInput(Keyboard k){
        if(InStore && (!Trading || k.escapeKey.wasPressedThisFrame || k.bKey.wasPressedThisFrame)){Store(false);return true;}
        if(!InStore && Trading && Cursor.lockState==CursorLockMode.Locked && k.bKey.wasPressedThisFrame)Store(true);
        return InStore;
    }
    Vector2 scroll;
    public void DrawField(){
        if(!Survival)return;
        var matrix=GUI.matrix;var old=GUI.color;var content=GUI.contentColor;var background=GUI.backgroundColor;
        float scale=CrestHud.HudScale;
        GUI.matrix=matrix*Matrix4x4.Scale(new Vector3(scale,scale,1));
        float w=Screen.width/scale,h=Screen.height/scale,x=w*.5f;
        try{
        GUI.color=GUI.contentColor=GUI.backgroundColor=Color.white;
        int id=Mathf.Clamp(Role.Value,0,roles.Length-1);
        // All left-side widgets share one compact, dynamically stacked column.
        float left=CrestHud.HudLeft,top=CrestHud.HudTop,width=CrestHud.HudColumn;
        void Row(string value,float height=30,int size=15,Color? tint=null){
            CrestHud.FieldPanel(new Rect(left,top,width,height),value,tint??Color.white,size);
            top+=height+4;
        }
        Row(roles[id]+"   •   "+Credits.Value+" кр.\nНаборы "+Kits.Value+"/2   [V] "+skills[id]+"   "+(SkillReady.Value>Now?Mathf.CeilToInt((float)(SkillReady.Value-Now))+" с":TalentSkillCharges.Value+"/"+SkillMaxCharges),52,14);
        Row("Ур. "+TalentLevel.Value+"  •  +"+TalentMatchXP.Value+" XP за матч"+(TalentTempHP.Value>0?"  •  +"+Mathf.CeilToInt(TalentTempHP.Value)+" врем. HP":""),36,14);
        if(TalentLevel.Value>=8)Row("[X] Ульта  "+(TalentUltActive?"активна":Mathf.RoundToInt(TalentUltCharge.Value)+"%"+(TalentUltReadyAt.Value>Now?" · КД "+Mathf.CeilToInt((float)(TalentUltReadyAt.Value-Now))+" с":"")));
        if(Role.Value==1&&(Talent(2,0)>0||TalentShield.Value>0))Row("Реактор "+Mathf.RoundToInt(TalentEnergy.Value)+" / "+Mathf.RoundToInt(TalentEnergyCapacity)+(TalentShield.Value>0?" · щит "+Mathf.RoundToInt(TalentShield.Value):""));
        if(Role.Value==3)Row("Лом "+TalentScrap.Value+" / 100  [T] дрон  [Y] ремонт");
        if(Role.Value==5&&Talent(2,0)>0)Row("[M] Мины "+TalentMines.Value+" / 3");
        top=TalentDrawThrowableHud(left,top,width);
        if(CrestSession.Instance.MapMechanics){
            string mapStatus=CrestSession.Instance.MapMechanics.Status(CrestSession.Instance,out bool danger);
            if(!string.IsNullOrEmpty(mapStatus))
                Row(mapStatus,44,14,danger?(Color)new Color32(255,192,83,255):(Color)new Color32(174,199,208,255));
        }
        if(!Defeated && CrestSession.Instance.Phase.Value!=4){
            foreach(var p in All)if(p && p.IsSpawned && !p.Alive && p!=this && view){
                var pos=view.WorldToScreenPoint(p.FallenAt.Value+Vector3.up*.9f);
                if(pos.z>0)GUI.Box(new Rect(pos.x/scale-42,h-pos.y/scale-12,84,24),"+  "+Mathf.RoundToInt(pos.z)+" м");
            }
            if(!IsHookCaptured && TalentReviveUntil.Value>Now)GUI.Box(new Rect(x-145,h*.56f,290,31),"Реанимация • "+Mathf.Max(0,(float)(TalentReviveUntil.Value-Now)).ToString("F1")+" с");
            else if(Patient())GUI.Box(new Rect(x-145,h*(Kits.Value>0?.56f:.67f),290,31),Kits.Value>0?"[E]  Реанимировать":"Нужен реанимационный набор");
        }
        if(!Alive && !Defeated && CrestSession.Instance.Phase.Value!=4)GUI.Box(new Rect(x-265,h*.68f,530,32),"Без реанимации в следующей волне останется только стартовое оружие");
        if(Trading && !InStore){
            float hintWidth=CrestHud.CentreWidth(w,270);
            CrestHud.FieldPanel(new Rect(x-hintWidth*.5f,176,hintWidth,32),"[B]  СНАБЖЕНИЕ   /   "+Credits.Value+" кр.",Color.white,15);
        }
        if(InStore && Trading){
            GUI.color=new Color(.035f,.07f,.095f,.99f);
            GUI.DrawTexture(new Rect(x-422,35,844,571),Texture2D.whiteTexture);GUI.color=Color.white;
            GUI.Label(new Rect(x-393,52,640,30),"СЕКТОР КРЕСТ   /   СНАБЖЕНИЕ        "+Credits.Value+" кр.       "+CrestSession.Instance.Hold.Value+" с       Уровень "+TalentLevel.Value);
            if(GUI.Button(new Rect(x+277,47,122,32),"Закрыть [B]"))Store(false);
            GUI.Label(new Rect(x-393,100,700,25),"До следующей волны  •  "+roles[id]+"  /  "+skills[id]+"  ·  класс зафиксирован");
            bool prev=GUI.enabled;
            scroll=GUI.BeginScrollView(new Rect(x-394,150,795,435),scroll,new Rect(0,0,765,Mathf.Max(11,CrestData.WeaponIds.Length)*36+150));
            for(int i=0;i<10+CrestData.WeaponIds.Length;i++){
                int price=Price(i);int row=i<10?i:i-10;
                GUI.enabled=prev && Credits.Value>=price && Available(i);
                string title=i<10?names[i]:CrestData.Weapon(row)["name"].S(WeaponId(row));
                if(GUI.Button(new Rect(i<10?0:388,row*36,375,33),title+"    •    "+price+" кр."))OrderRpc(i);
            }
            if(Role.Value==5&&Talent(2,0)>0){GUI.enabled=prev&&TalentCanBuyMine&&Credits.Value>=TalentMinePrice;if(GUI.Button(new Rect(0,360,375,33),"Мина    •    "+TalentMinePrice+" кр."))TalentMineOrderRpc();}
            TalentDrawThrowableShop(0,Mathf.Max(11,CrestData.WeaponIds.Length)*36,765);
            GUI.enabled=prev;GUI.EndScrollView();
        }
        TalentDrawWeakpoint(scale,h);
        }finally{GUI.matrix=matrix;GUI.color=old;GUI.contentColor=content;GUI.backgroundColor=background;}
    }
}
}
