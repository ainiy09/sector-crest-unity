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
            if(cam && !cam.GetComponent<AudioListener>())cam.gameObject.AddComponent<AudioListener>();
            Cursor.visible=true; Cursor.lockState=CursorLockMode.None;
            rig=gameObject.AddComponent<CrestWeaponAppearance>();
            rig.lab=this;
            Current=this;
        }
        public void SelectGun(int id)
        {
            index=(id+drafts.Length)%drafts.Length;
            empty=false; until=nextFire=0;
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
                    CrestEffects.Projectile(muzzle.position,muzzle.forward*13f,0xffac60,.65f,true);
                else
                    CrestShotFx.Trace(index,muzzle,muzzle.position+muzzle.forward*10f);
            }
            rig.Fire(false);
            if(CrestData.WeaponIds[index]=="iskra")
            {
                var clip=CrestAudio.Shot(index);var source=GetComponent<AudioSource>();if(!source){source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;}if(clip)source.PlayOneShot(clip,.6f);
            }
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
            if(Mouse.current!=null && Mouse.current.leftButton.isPressed)Shoot();
        }
        void OnGUI()
        {
            float x=Screen.width*.5f,y=Screen.height*.5f;
            GUI.Box(new Rect(10,10,425,66),CrestData.Weapon(index)["name"].S()+"   /   "+(index+1)+" из "+drafts.Length+
                "\nЛКМ: выстрел   R: перезарядка   Shift+R: пустая\n← →: новое оружие   F6: скорость перезарядки "+previewSpeed.ToString("0.##")+"×");
            GUI.DrawTexture(new Rect(x-7,y,15,1),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(x,y-7,1,15),Texture2D.whiteTexture);
        }
        void OnDestroy(){if(Current==this)Current=null;}
    }
}
