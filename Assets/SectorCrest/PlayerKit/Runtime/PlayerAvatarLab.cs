using UnityEngine;
using SectorCrest.FullGame;
namespace SectorCrest.PlayerKit
{
    public sealed class PlayerAvatarLab : MonoBehaviour
    {
        public PlayerMotionAssets assets;public Camera view;
        PlayerAvatar avatar;Transform mount;int selected;string mode="Idle";bool wire=true,empty,pause;float speed=1,angle=28,pitch;float reload=-1;
        void Start(){Rebuild();}
        void Select(int i)
        {
            if(!avatar||avatar.IsDead)return;if(mount)Destroy(mount.gameObject);selected=i;
            mount=new GameObject("LabWeaponMount").transform;mount.SetParent(transform,false);mount.localScale=Vector3.one*.85f;
            CrestVisualFactory.Weapon(i,mount,false);avatar.AttachWeapon(mount,i);reload=-1;
        }
        void Rebuild()
        {
            if(avatar)Destroy(avatar.gameObject);if(mount)Destroy(mount.gameObject);
            var go=new GameObject("LabAvatar");go.transform.SetParent(transform,false);avatar=go.AddComponent<PlayerAvatar>();avatar.Build(assets,1.90f);avatar.ShowHitboxes(wire);mode="Idle";Select(selected);
        }
        void Update()
        {
            if(!avatar)return;float dt=pause?0:Time.deltaTime*speed;
            if(reload>=0)reload+=dt/Mathf.Max(.1f,CrestData.Weapon(selected)["reloadTime"].F(1));
            if(reload>=1)reload=-1;avatar.SetReload(reload,empty);
            bool crouch=mode.StartsWith("Crouch"),air=mode=="Jump",sprint=mode=="Sprint";
            Vector3 v=Vector3.zero;if(mode.Contains("Forward"))v.z=mode.StartsWith("Run")?5:2;if(mode.Contains("Backward"))v.z=-2;if(mode.Contains("Left"))v.x=-2;if(mode.Contains("Right"))v.x=2;if(sprint)v.z=7;
            avatar.Tick(new PlayerAvatar.PoseState{localVelocity=v,pitch=pitch,grounded=!air,sprint=sprint,crouch=crouch},dt);
            if(view){view.transform.position=transform.position+new Vector3(Mathf.Sin(angle*Mathf.Deg2Rad)*3.25f,1.48f,Mathf.Cos(angle*Mathf.Deg2Rad)*3.25f);view.transform.LookAt(transform.position+Vector3.up*.92f);}
        }
        void OnGUI()
        {
            if(!avatar)return;GUILayout.BeginArea(new Rect(12,12,270,Screen.height-24),GUI.skin.box);
            GUILayout.Label("SECTOR CREST / PLAYER LAB");GUILayout.Label("Clip: "+avatar.CurrentClip);GUILayout.Label("Hull count: "+avatar.PhysicsRig.Count+" | bodies: "+avatar.PhysicsRig.Bodies);
            GUILayout.Label("Left grip residual: "+avatar.LeftGripError.ToString("F3")+" m / detachable: "+avatar.Detachable);
            GUILayout.BeginHorizontal();for(int i=0;i<CrestData.WeaponIds.Length;i++){if(i>0&&i%3==0){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}if(GUILayout.Button(CrestData.WeaponIds[i]))Select(i);}GUILayout.EndHorizontal();
            string[] modes={"Idle","WalkForward","WalkBackward","WalkLeft","WalkRight","RunForward","Sprint","CrouchIdle","CrouchForward","CrouchBackward","CrouchLeft","CrouchRight","Jump"};
            GUILayout.BeginHorizontal();for(int i=0;i<modes.Length;i++){if(i>0&&i%2==0){GUILayout.EndHorizontal();GUILayout.BeginHorizontal();}if(GUILayout.Button(modes[i]))mode=modes[i];}GUILayout.EndHorizontal();
            if(GUILayout.Button("Reload")){empty=false;reload=0;avatar.DoAction("Reload",CrestData.Weapon(selected)["reloadTime"].F(1));}
            if(GUILayout.Button("Reload empty")){empty=true;reload=0;avatar.DoAction("Reload",CrestData.Weapon(selected)["reloadTime"].F(1));}
            if(GUILayout.Button("Fire (visual only)"))avatar.DoAction("Fire",.16f);
            if(GUILayout.Button("Hit visual"))avatar.DoAction("HitFront",.3f);
            if(GUILayout.Button("Death front + ragdoll")){if(mount)mount.gameObject.SetActive(false);avatar.Kill(transform.forward*1.1f);}
            if(GUILayout.Button("Death back + ragdoll")){if(mount)mount.gameObject.SetActive(false);avatar.Kill(-transform.forward*1.1f,true);}
            if(GUILayout.Button("Respawn"))Rebuild();wire=GUILayout.Toggle(wire,"Show physical zones");avatar.ShowHitboxes(wire);pause=GUILayout.Toggle(pause,"Pause pose");
            GUILayout.Label("Pose speed "+speed.ToString("F2"));speed=GUILayout.HorizontalSlider(speed,.15f,1.5f);
            GUILayout.Label("Orbit / aim pitch");angle=GUILayout.HorizontalSlider(angle,-180,180);pitch=GUILayout.HorizontalSlider(pitch,-55,55);
            GUILayout.EndArea();
        }
    }
}
