using UnityEngine;
using UnityEngine.InputSystem;
using Tune=SectorCrest.FullGame.CrestWeaponAppearance.Tuning;

namespace SectorCrest.FullGame
{
    [DefaultExecutionOrder(-100)]
    public sealed class CrestWeaponLab : MonoBehaviour
    {
        public Camera cam;
        public static CrestWeaponLab Current;
        public int index {get;private set;}
        public bool empty;
        public bool IsAiming {get;private set;}
        float nextSecondary,chargeStart;
        bool heldSecondary;
        public float speed;
        public CrestWeaponAppearance rig;
        float until, nextFire, previewSpeed=1;
        Tune[] drafts;
        string[] saved;
        public Tune Draft=>drafts[index];
        public bool Dirty=>JsonUtility.ToJson(Draft)!=saved[index];
        public float Duration=>Mathf.Max(.1f,CrestData.Weapon(index)["reloadTime"].F(1))/previewSpeed;
        public bool Reloading=>Time.time<until;
        public void MarkSaved()=>saved[index]=JsonUtility.ToJson(Draft);
        public void Restore(bool defaults)
        {
            JsonUtility.FromJsonOverwrite(defaults?JsonUtility.ToJson(Tune.Defaults(index)):saved[index],Draft);
        }
        void Awake()
        {
            drafts=new Tune[CrestData.WeaponIds.Length];
            saved=new string[drafts.Length];
            for(int i=0;i<drafts.Length;i++)
            {
                drafts[i]=Tune.Read(i);
                saved[i]=JsonUtility.ToJson(drafts[i]);
            }
            Cursor.visible=true; Cursor.lockState=CursorLockMode.None;
            rig=gameObject.AddComponent<CrestWeaponAppearance>();
            rig.lab=this;
            Current=this;
        }
        public void SelectGun(int id)
        {
            index=(id+drafts.Length)%drafts.Length;
            empty=false; until=nextFire=0; heldSecondary=false; IsAiming=false; chargeStart=0;
        }
        public void Reload(bool dry)
        {
            if(Reloading)return;
            empty=dry;until=Time.time+Duration;
        }
        public void Shoot()
        {
            if(!rig.Ready || Reloading || Time.time<nextFire)return;
            nextFire=Time.time+CrestData.Weapon(index)["shotInterval"].F(.15f);
            if(rig.TryShotMuzzle(index,out var muzzle))
            {
                CrestShotFx.Burst(index,muzzle,muzzle.forward,transform);
                string type=CrestData.Weapon(index)["type"].S();
                if(type=="grenade")
                    CrestGranitVisual.Show(muzzle.position,muzzle.forward*13f,0xff7152,.65f,true,Vector3.zero,0);
                else
                    CrestShotFx.Trace(index,muzzle,muzzle.position+muzzle.forward*10f);
            }
            rig.Fire(false);
        }
        static bool AimMode(string id)=>id=="iskra"||id=="shmel"||id=="impuls"||id=="razlom"||id=="vihr"||id=="relsa";
        void PreviewSecondary(bool held,bool pressed,bool released)
        {
            string id=CrestData.WeaponIds[index];IsAiming=held && !Reloading && AimMode(id);
            if(!rig.Ready||Reloading){heldSecondary=false;chargeStart=0;return;}
            if(!rig.TryShotMuzzle(index,out var muzzle) || !muzzle)return;
            Vector3 at=muzzle.position,dir=muzzle.forward;
            if(id=="relsa"){
                if(pressed){chargeStart=Time.time;heldSecondary=true;}
                if(held && Time.time>=nextSecondary){nextSecondary=Time.time+.09f;CrestShotFx.Secondary(196,at,dir,0x90f7d0,.14f,.35f);}
                if(released&&heldSecondary){heldSecondary=false;if(Time.time-chargeStart>=CrestData.Weapon(index)["secondary"]["chargeSeconds"].F(.65f)){CrestShotFx.Burst(index,muzzle,dir,transform);CrestShotFx.Secondary(191,at,at+dir*10,0x90f7d0,.22f,.04f);rig.Fire(false);}}
                return;
            }
            if(id=="plazmator"&&held&&Time.time>=nextSecondary){nextSecondary=Time.time+.09f;CrestShotFx.Secondary(194,at,at+dir*10,-1000,.16f,.04f);if(pressed)CrestShotFx.Burst(index,muzzle,dir,transform);return;}
            if(!pressed||Time.time<nextSecondary)return;
            nextSecondary=Time.time+.6f;
            if(id=="grom"){
                CrestShotFx.Burst(index,muzzle,dir,transform);CrestShotFx.Trace(index,muzzle,at+dir*10);
                if(rig.TryOtherShotMuzzle(index,out var second)&&second){CrestShotFx.Burst(index,second,dir,transform);CrestShotFx.Trace(index,second,second.position+dir*10);}
                rig.Fire(false);
            }
            else if(id=="kriostaz")CrestShotFx.Secondary(192,at+dir*2.7f-Vector3.up*.5f,Vector3.zero,0x5be4ff,2.4f,2.7f);
            else if(id=="grozovoy-kontur"){CrestShotFx.Secondary(193,at,at+dir*4+Vector3.right,0x7cffac,.24f,.025f);CrestShotFx.Secondary(193,at,at+dir*3-Vector3.right,0x7cffac,.24f,.025f);}
            else if(id=="granit"){
                const float flight=.65f;Vector3 v=dir*13f;CrestGranitVisual.Show(at,v,0xff7152,flight,true,Vector3.zero,0);
                Vector3 contact=at+v*flight+Vector3.down*(4.905f*flight*flight);StartCoroutine(PreviewGranitZone(contact,flight));
            }
        }
        System.Collections.IEnumerator PreviewGranitZone(Vector3 contact,float flight)
        {
            yield return new WaitForSeconds(flight);
            if(!this)yield break;
            var cfg=CrestData.Weapon(System.Array.IndexOf(CrestData.WeaponIds,"granit"))["secondary"];
            CrestShotFx.Secondary(195,contact,Vector3.zero,0xff7152,cfg["duration"].F(3f),cfg["radius"].F(3.2f));
        }
        void Update()
        {
            if(!Reloading)empty=false;
            var k=Keyboard.current;
            if(k!=null)
            {
                if(k.f6Key.wasPressedThisFrame && !Reloading)previewSpeed=previewSpeed>.5f?.25f:1f;
                if(k.rKey.wasPressedThisFrame)Reload(k.shiftKey.isPressed);
                if(k.leftArrowKey.wasPressedThisFrame)SelectGun(index-1);
                if(k.rightArrowKey.wasPressedThisFrame)SelectGun(index+1);
            }
            if(Mouse.current!=null){var mouse=Mouse.current;PreviewSecondary(mouse.rightButton.isPressed,mouse.rightButton.wasPressedThisFrame,mouse.rightButton.wasReleasedThisFrame);}
            if(Mouse.current!=null && Mouse.current.leftButton.isPressed && !(Mouse.current.rightButton.isPressed && (CrestData.WeaponIds[index]=="relsa" || !AimMode(CrestData.WeaponIds[index])))){
                var pos=Mouse.current.position.ReadValue();
                if(pos.x>CrestLabFrame.X+230||pos.y<Screen.height-CrestLabFrame.Y-104)Shoot();
            }
        }
        void OnGUI()
        {
#if UNITY_EDITOR
            if(GUI.Button(new Rect(CrestLabFrame.X,CrestLabFrame.Y+71,Mathf.Min(224,CrestLabFrame.Space),29),"Баланс оружия • JSON"))
                UnityEditor.EditorApplication.delayCall+=()=>UnityEditor.EditorApplication.ExecuteMenuItem("Tools/Sector Crest/Weapon Lab - Balance");
#endif
            float x=Screen.width*.5f,y=Screen.height*.5f;
            GUI.Box(new Rect(CrestLabFrame.X,CrestLabFrame.Y,Mathf.Min(425,CrestLabFrame.Space),66),CrestData.Weapon(index)["name"].S()+"   /   "+(index+1)+" из "+drafts.Length+
                "\nЛКМ: выстрел  ПКМ: режим  R/Shift+R: перезарядка\n← →: новое оружие   F6: скорость перезарядки "+previewSpeed.ToString("0.##")+"×");
            GUI.DrawTexture(new Rect(x-7,y,15,1),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x,y-7,1,15),Texture2D.whiteTexture);
        }
        void OnDestroy(){if(Current==this)Current=null;}
    }
}
