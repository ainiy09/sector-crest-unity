using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Unity.Netcode;

namespace SectorCrest.FullGame
{
    // Fictional survival-game items. The host owns stock, cost, targeting and effects.
    // Generic rings/line cues are temporary visual placeholders, not approved final art.
    public partial class CrestPlayer
    {
        static readonly string[] throwableNames={"Разрыв","Абсолют","Прометей","Сингулярность","Приманка","Импульс"};
        static readonly int[] throwablePrices={150,250,250,400,200,300};
        static readonly int[] throwableColors={0xffa64f,0x82e8ff,0xff682f,0xad83ff,0xf5d760,0x74ffce};
        static readonly float[] throwableRadius={6,7,5,10,12,6};
        // 0 = free slot. Otherwise ((kind+1)*4)+count (1..3).
        public NetworkVariable<int> ThrowableSlotA=new NetworkVariable<int>();
        public NetworkVariable<int> ThrowableSlotB=new NetworkVariable<int>();
        int throwableSelection;
        bool throwableHeld;
        float throwableHoldAt,throwableNext;
        struct ThrowableField { public int kind; public Vector3 at; public float end,next; }
        struct ThrowablePending { public int kind; public Vector3 at; public float due;public CrestTalentEventLedger.Token token; }
        readonly List<ThrowableField> throwableFields=new List<ThrowableField>();
        readonly List<ThrowablePending> throwablePending=new List<ThrowablePending>();
        static int ThrowableKind(int packed)=>packed==0?-1:packed/4-1;
        static int ThrowableCount(int packed)=>packed%4;
        static int ThrowablePack(int kind,int count)=>count<=0?0:(kind+1)*4+count;
        int ThrowablePrice(int kind)=>Mathf.RoundToInt(throwablePrices[kind]*(Role.Value==5?Mathf.Max(.5f,1-.05f*Talent(2,0)):1f));
        int ThrowableAt(int slot)=>slot==0?ThrowableSlotA.Value:ThrowableSlotB.Value;
        void ThrowableSet(int slot,int packed){if(slot==0)ThrowableSlotA.Value=packed;else ThrowableSlotB.Value=packed;}
        int ThrowableSpace(int kind){
            for(int i=0;i<2;i++)if(ThrowableKind(ThrowableAt(i))==kind)return ThrowableCount(ThrowableAt(i))<3?i:-1;
            for(int i=0;i<2;i++)if(ThrowableAt(i)==0)return i;
            return -1;
        }
        bool ThrowableCanBuy(int kind)=>IsSpawned&&Alive&&Trading&&kind>=0&&kind<throwableNames.Length&&ThrowableSpace(kind)>=0&&Credits.Value>=ThrowablePrice(kind);
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        void TalentBuyThrowableRpc(int kind){
            if(!IsServer||!ThrowableCanBuy(kind))return;
            int slot=ThrowableSpace(kind);int packed=ThrowableAt(slot);
            Credits.Value-=ThrowablePrice(kind);ThrowableSet(slot,ThrowablePack(kind,ThrowableCount(packed)+1));
        }
        // Call whenever local input is interrupted (shop/cursor/escape/death).
        public void TalentCancelThrowableInput(){throwableHeld=false;}
        // H switches slots. G press begins aiming; release sends a single host-validated request.
        // Returns true while aiming/releasing so the caller may suppress primary/secondary presentation.
        public bool TalentThrowableInput(Keyboard k,Mouse m){
            if(!IsOwner||!Alive||!TalentBattle||IsHookCaptured||InStore||!view||k==null||m==null){TalentCancelThrowableInput();return false;}
            if(k.hKey.wasPressedThisFrame){throwableSelection=1-throwableSelection;throwableHeld=false;}
            if(ThrowableAt(throwableSelection)==0&&ThrowableAt(1-throwableSelection)!=0)throwableSelection=1-throwableSelection;
            if(k.gKey.wasPressedThisFrame&&ThrowableAt(throwableSelection)!=0){throwableHeld=true;throwableHoldAt=Time.unscaledTime;}
            if(!throwableHeld)return false;
            if(m.rightButton.wasPressedThisFrame){throwableHeld=false;return true;}
            if(k.gKey.wasReleasedThisFrame){
                throwableHeld=false;
                float charge=Mathf.Clamp01((Time.unscaledTime-throwableHoldAt)/.6f);
                TalentThrowRpc(throwableSelection,ThrowableKind(ThrowableAt(throwableSelection)),view.transform.forward,charge);
                return true;
            }
            if(!k.gKey.isPressed){throwableHeld=false;return false;}
            return true;
        }
        // Owner cannot submit a landing point; use the authoritative avatar and trace a bounded game-space aim.
        [Rpc(SendTo.Server,InvokePermission=RpcInvokePermission.Owner)]
        void TalentThrowRpc(int slot,int expectedKind,Vector3 direction,float charge){
            if(!IsServer||!Alive||!TalentBattle||IsHookCaptured||slot<0||slot>1||Time.time<throwableNext||throwablePending.Count>=2||throwableFields.Count+throwablePending.Count>=4)return;
            int packed=ThrowableAt(slot),kind=ThrowableKind(packed);
            if(kind<0||kind>=throwableNames.Length||kind!=expectedKind||ThrowableCount(packed)<1)return;
            if(!float.IsFinite(direction.x)||!float.IsFinite(direction.y)||!float.IsFinite(direction.z)||!float.IsFinite(charge)||direction.sqrMagnitude<.5f||direction.sqrMagnitude>2f)return;
            direction.Normalize();
            // The ray originates from the host avatar, not a supplied client coordinate.
            Vector3 from=transform.position+Vector3.up*.45f;
            float range=Mathf.Lerp(6,16,Mathf.Clamp01(charge));
            Vector3 at=from+direction*range;
            var hits=Physics.RaycastAll(from,direction,range,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            foreach(var h in hits){
                if(!h.collider||h.collider.GetComponentInParent<CrestPlayer>()||h.collider.GetComponentInParent<CrestEnemy>())continue;
                at=h.point+h.normal*.13f;break;
            }
            Vector3 floor=CrestSecondaryZone.GroundPoint(at);
            // Do not cross world geometry via the ground projection; deny unsafe/unsupported targets.
            if(floor==at||Mathf.Abs(floor.y-from.y)>3.5f||!CrestCombat.Visible(at,floor+Vector3.up*.1f,transform))return;
            if(!CrestCombat.Visible(from,at,transform))return;
            ThrowableSet(slot,ThrowablePack(kind,ThrowableCount(packed)-1));
            throwableNext=Time.time+.75f;
            throwablePending.Add(new ThrowablePending{kind=kind,at=floor,due=Time.time+.28f,token=CrestTalentEventLedger.New(CrestTalentEventLedger.Kind.Throwable,NetworkObjectId)});
            CrestSession.Instance.Effect(CrestItemArt.FlightCue,from,floor+Vector3.up*.13f,kind,.28f,0);
        }
        public void TalentThrowableReset(bool loseInventory){
            TalentCancelThrowableInput();
            if(!IsServer)return;
            throwableFields.Clear();throwablePending.Clear();
            if(loseInventory){ThrowableSlotA.Value=0;ThrowableSlotB.Value=0;}
        }
        public void TalentThrowableTick(){
            if(!IsServer)return;
            if(!Alive||!TalentBattle){throwablePending.Clear();throwableFields.Clear();return;}
            float now=Time.time;
            for(int i=throwablePending.Count-1;i>=0;i--){
                var p=throwablePending[i];if(now<p.due)continue;
                throwablePending.RemoveAt(i);using(var scope=CrestTalentEventLedger.Enter(p.token)){ThrowableActivate(p.kind,p.at,now);}
            }
            for(int i=throwableFields.Count-1;i>=0;i--){
                var f=throwableFields[i];if(now>=f.end){throwableFields.RemoveAt(i);continue;}
                if(now<f.next)continue;
                f.next=now+.5f;throwableFields[i]=f;
                if(f.kind==4)continue; // AI target, no damage.
                var targets=CrestTalentCombat.Near(f.at+Vector3.up*.55f,throwableRadius[f.kind],transform);
                CrestTalentCombat.Proc(()=>{
                    for(int j=0;j<Mathf.Min(24,targets.Count);j++){
                        var enemy=targets[j];if(!enemy||!enemy.Alive)continue;
                        if(f.kind==2)enemy.Hurt(enemy.Boss?12:24,(enemy.transform.position-f.at).normalized,false,false,source:this);
                        else if(f.kind==3&&!enemy.Boss)enemy.Push(Vector3.ProjectOnPlane(f.at-enemy.transform.position,Vector3.up).normalized*1.6f);
                    }
                },true);
            }
        }
        void ThrowableActivate(int kind,Vector3 at,float now){
            if(kind<0||kind>=throwableNames.Length)return;
            float radius=throwableRadius[kind];float impactDamage=300;if(kind==0&&Role.Value==5){radius*=Mathf.Min(1.75f,1.15f*(1+.04f*Talent(0,1)));impactDamage*=1.20f*(1+.06f*Talent(0,0));}float duration=kind==2?10:kind==3?4:kind==4?8:.5f;
            CrestSession.Instance.Effect(3,at,Vector3.zero,throwableColors[kind],.45f,radius);
            if(kind>=2&&kind<=4){
                if(throwableFields.Count>=4)return;
                throwableFields.Add(new ThrowableField{kind=kind,at=at,end=now+duration,next=now});
                CrestSession.Instance.Effect(CrestItemArt.GroundCue,at,Vector3.zero,kind,duration,0);
                CrestSession.Instance.Effect(6,at,Vector3.zero,throwableColors[kind],duration,radius);return;
            }
            var targets=CrestTalentCombat.Near(at+Vector3.up*.55f,radius,transform);
            CrestTalentCombat.Proc(()=>{
                for(int i=0;i<Mathf.Min(24,targets.Count);i++){
                    var enemy=targets[i];if(!enemy||!enemy.Alive)continue;
                    if(kind==0)enemy.Hurt(enemy.Boss?impactDamage*.5f:impactDamage,(enemy.transform.position-at).normalized,true,false,source:this);
                    else if(kind==1){enemy.Freeze(enemy.Boss?.65f:5);if(!enemy.Boss)enemy.TalentStun(5);}
                    else if(kind==5){if(!enemy.Boss){enemy.TalentStun(1.25f);if(enemy.Id=="hook")enemy.BreakHookAt(enemy.HookPoint.Value);}if(enemy.Shield.Value>0)enemy.Shield.Value=Mathf.Max(0,enemy.Shield.Value-200);}
                }
            });
            if(kind==0&&Role.Value==5)TalentExplosionTriggered(at,radius,impactDamage,throwableColors[kind]);
        }
        // This is a lure, not a turret actor: callers pass owner=null, slot=0, token=0.
        internal static bool TryThrowableDecoy(Vector3 from,out Vector3 decoy){
            decoy=Vector3.zero;float best=12*12;bool found=false;
            foreach(var p in All){
                if(!p||!p.IsServer||!p.Alive||!p.TalentBattle)continue;
                foreach(var f in p.throwableFields){
                    if(f.kind!=4||Time.time>=f.end||Mathf.Abs(f.at.y-from.y)>2.5f)continue;
                    float sq=(from-f.at).sqrMagnitude;
                    if(sq>=best||!CrestCombat.Visible(from,f.at+Vector3.up*.55f))continue;
                    best=sq;decoy=f.at+Vector3.up*.5f;found=true;
                }
            }
            return found;
        }
        public void TalentDrawThrowableShop(float x,float y,float width){
            bool prev=GUI.enabled;
            GUI.Label(new Rect(x,y,width,27),"МЕТАТЕЛЬНЫЕ ПРЕДМЕТЫ · 2 типа / 3 каждого");
            for(int i=0;i<throwableNames.Length;i++){
                GUI.enabled=prev&&ThrowableCanBuy(i);
                if(GUI.Button(new Rect(x+(i%2)*(width*.5f),y+30+(i/2)*36,width*.5f-7,33),throwableNames[i]+"  •  "+ThrowablePrice(i)+" кр."))TalentBuyThrowableRpc(i);
            }
            GUI.enabled=prev;
        }
        public float TalentDrawThrowableHud(float x,float y,float width){
            if(!Survival||!Alive)return y;
            int a=ThrowableSlotA.Value,b=ThrowableSlotB.Value;
            string first=a==0?"—":throwableNames[ThrowableKind(a)]+" х"+ThrowableCount(a);
            string second=b==0?"—":throwableNames[ThrowableKind(b)]+" х"+ThrowableCount(b);
            float column=(width-4)*.5f;
            Color selected=new Color32(255,192,83,255),normal=new Color32(174,199,208,255);
            CrestHud.FieldPanel(new Rect(x,y,column,42),"[G]"+(throwableSelection==0?"  •  ВЫБРАН":"")+"\n"+first,throwableSelection==0?selected:normal,13);
            CrestHud.FieldPanel(new Rect(x+column+4,y,column,42),"[H]"+(throwableSelection==1?"  •  ВЫБРАН":"")+"\n"+second,throwableSelection==1?selected:normal,13);
            y+=46;
            // Keep the hold/release feedback adjacent to the inventory, never over the crosshair,
            // objectives or revive prompt. The throw input/authority and fuse are unchanged.
            if(throwableHeld&&view){
                CrestHud.FieldPanel(new Rect(x,y,width,30),"Отпустите G  •  "+Mathf.RoundToInt(Mathf.Clamp01((Time.unscaledTime-throwableHoldAt)/.6f)*100)+"%",selected,14);
                y+=34;
            }
            return y;
        }
    }
}
