using UnityEngine;
using SectorCrest.FullGame;

namespace SectorCrest.PlayerKit
{
    public sealed class PlayerAvatarLab : MonoBehaviour
    {
        public PlayerMotionAssets assets;public Camera view;
        PlayerAvatar avatar;Transform mount;
        int selected;string mode="Idle";bool wire,empty,pause,aiming;
        float speed=1,angle=28,pitch,zoom=3.25f,reload=-1,modeTime;Vector2 scroll;
        void Start(){Rebuild();}
        void Select(int i)
        {
            if(!avatar||avatar.IsDead)return;if(mount)Destroy(mount.gameObject);selected=i;
            mount=new GameObject("LabWeaponMount").transform;mount.SetParent(transform,false);mount.localScale=Vector3.one*.85f;
            CrestVisualFactory.Weapon(i,mount,false);
            if(!CrestVisualFactory.CustomGun(i)&&i>=2&&i<=4&&CrestVisualLibrary.Current&&CrestVisualLibrary.Current.Find("weapon/"+CrestData.WeaponIds[i])?.prefab)
                mount.GetChild(0).localRotation=Quaternion.Euler(0,180,0)*mount.GetChild(0).localRotation;
            avatar.AttachWeapon(mount,i);reload=-1;
        }
        void Rebuild()
        {
            if(avatar)Destroy(avatar.gameObject);if(mount)Destroy(mount.gameObject);
            var go=new GameObject("LabAvatar");go.transform.SetParent(transform,false);avatar=go.AddComponent<PlayerAvatar>();avatar.Build(assets,1.8f);avatar.ShowHitboxes(wire);mode="Idle";Select(selected);
        }
        void Update()
        {
            if(!avatar)return;float dt=pause?0:Time.deltaTime*speed;modeTime+=dt;
            if(reload>=0)reload+=dt/Mathf.Max(.1f,CrestData.Weapon(selected)["reloadTime"].F(1));
            if(reload>=1)reload=-1;avatar.SetReload(reload,empty);
            bool crouch=mode.StartsWith("Crouch"),sprint=mode=="Sprint";
            float p=Mathf.Repeat(modeTime,1.75f);bool air=mode=="Jump"&&p<1.10f;
            Vector3 v=Vector3.zero;float m=mode.StartsWith("Run")?4.3f:crouch?1.55f:2.2f;
            if(mode.Contains("Forward"))v.z=m;if(mode.Contains("Backward"))v.z=-m;
            if(mode.Contains("Left"))v.x=-m;if(mode.Contains("Right"))v.x=m;if(sprint)v.z=6.9f;
            if(mode=="Diagonal")v=new Vector3(3,0,3);
            if(mode=="MotionSequence")
            {
                float t=Mathf.Repeat(modeTime,13f);
                if(t<1.0f)v=Vector3.zero;
                else if(t<3f)v=Vector3.forward*2.2f;
                else if(t<5f)v=Vector3.forward*4.7f;
                else if(t<6.7f){v=Vector3.forward*6.9f;sprint=true;}
                else if(t<7.6f)v=Vector3.zero;
                else if(t<9.0f)v=Vector3.right*4.5f;
                else if(t<10.5f)v=Vector3.back*3.6f;
                else if(t<12f){v=Vector3.forward*1.55f;crouch=true;}
                else v=Vector3.zero;
            }
            if(mode=="Climb")v=new Vector3(0,1.5f,0);
            if(mode.StartsWith("Turn"))v=Vector3.zero;
            if(air)v.y=(1.1f-p*2)*4;
            if(!avatar.IsDead)avatar.transform.localPosition=Vector3.up*(air?Mathf.Sin(Mathf.PI*p/1.1f)*.9f:0);
            avatar.Tick(new PlayerAvatar.PoseState{localVelocity=v,pitch=pitch,grounded=!air,sprint=sprint,crouch=crouch,aiming=aiming,climb=mode=="Climb",turn=mode=="TurnLeft"?-110:mode=="TurnRight"?110:0,preview=true},dt);
            if(view){view.transform.position=transform.position+new Vector3(Mathf.Sin(angle*Mathf.Deg2Rad)*zoom,1.48f,Mathf.Cos(angle*Mathf.Deg2Rad)*zoom);view.transform.LookAt(transform.position+Vector3.up*(zoom<2.1f?1.3f:.92f));}
        }
        void OnGUI()
        {
            if(!avatar)return;
            GUILayout.BeginArea(new Rect(12,12,315,Screen.height-24),GUI.skin.box);scroll=GUILayout.BeginScrollView(scroll);
            GUILayout.Label("SECTOR CREST / PLAYER MOTION R3");
            GUILayout.Label("Clip: "+avatar.CurrentClip);GUILayout.Label("Hull count: "+avatar.PhysicsRig.Count+" | bodies: "+avatar.PhysicsRig.Bodies);
            GUILayout.Label("Palm residual L/R: "+avatar.LeftGripError.ToString("F3")+"/"+avatar.RightGripError.ToString("F3")+" m / detach: "+avatar.Detachable);
            GUILayout.BeginHorizontal();for(int i=0;i<CrestData.WeaponIds.Length;i++){if(i>0&&i%3==0){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}if(GUILayout.Button(CrestData.WeaponIds[i]))Select(i);}GUILayout.EndHorizontal();
            string[] modes={"Idle","WalkForward","WalkBackward","WalkLeft","WalkRight","RunForward","RunBackward","RunLeft","RunRight","Sprint","Diagonal","MotionSequence","CrouchIdle","CrouchForward","CrouchBackward","CrouchLeft","CrouchRight","Jump","TurnLeft","TurnRight","Climb"};
            GUILayout.BeginHorizontal();for(int i=0;i<modes.Length;i++){if(i>0&&i%2==0){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}if(GUILayout.Button(modes[i])){mode=modes[i];modeTime=0;}}GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Reload")){empty=false;reload=0;avatar.DoAction("Reload",CrestData.Weapon(selected)["reloadTime"].F(1));}
            if(GUILayout.Button("Reload empty")){empty=true;reload=0;avatar.DoAction("Reload",CrestData.Weapon(selected)["reloadTime"].F(1));}
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Fire"))avatar.PulseFire();
            if(GUILayout.Button("Interact"))avatar.DoAction("Interact",.92f);
            if(GUILayout.Button("Get up"))avatar.DoAction("GetUp",assets.Length("GetUp"));
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Hit front"))avatar.DoAction("HitFront",.45f);
            if(GUILayout.Button("Hit back"))avatar.DoAction("HitBack",.45f);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if(GUILayout.Button("Death front")){if(mount)mount.gameObject.SetActive(false);avatar.Kill(transform.forward*1.1f);}
            if(GUILayout.Button("Death back")){if(mount)mount.gameObject.SetActive(false);avatar.Kill(-transform.forward*1.1f,true);}
            GUILayout.EndHorizontal();
            if(GUILayout.Button("Respawn"))Rebuild();wire=GUILayout.Toggle(wire,"Physical zones");avatar.ShowHitboxes(wire);
            pause=GUILayout.Toggle(pause,"Pause");aiming=GUILayout.Toggle(aiming,"Aiming");
            GUILayout.Label("Pose speed "+speed.ToString("F2"));speed=GUILayout.HorizontalSlider(speed,.15f,1.5f);
            GUILayout.Label("Orbit / pitch / zoom");angle=GUILayout.HorizontalSlider(angle,-180,180);pitch=GUILayout.HorizontalSlider(pitch,-55,55);zoom=GUILayout.HorizontalSlider(zoom,1.55f,4.2f);
            GUILayout.EndScrollView();GUILayout.EndArea();
        }
    }
}
