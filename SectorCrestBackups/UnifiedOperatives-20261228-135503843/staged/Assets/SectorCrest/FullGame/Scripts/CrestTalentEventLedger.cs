using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
namespace SectorCrest.FullGame
{
    // Host-only context; delayed events carry the immutable token instead of inspecting current input.
    // Diagnostic rows are bounded and enabled only in local Class Lab/development builds.
    public static class CrestTalentEventLedger
    {
        public enum Kind:byte { Unknown,Primary,Alternate,Ability,Device,Secondary,Field,Reflection,Throwable,Projectile }
        public readonly struct Token
        {
            public readonly ulong Root,Owner;public readonly Kind Type;
            internal Token(ulong root,ulong owner,Kind type){Root=root;Owner=owner;Type=type;}
        }
        public struct Scope:IDisposable
        {
            readonly Token previous;bool valid;
            internal Scope(Token token){previous=current;current=token;valid=true;}
            public void Dispose(){if(!valid)return;current=previous;valid=false;}
        }
        struct Row{public float time;public ulong root,source,target;public Kind kind;public string action;public float amount;}
        static Token current;static ulong serial;static readonly Queue<Row> rows=new Queue<Row>(1024);
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]static void Reset(){current=default;serial=0;rows.Clear();}
        public static Token New(Kind kind,ulong owner=ulong.MaxValue)=>new Token(++serial,owner,kind);
        public static Token Capture(Kind kind,ulong owner=ulong.MaxValue)=>current.Root!=0?new Token(current.Root,current.Owner==ulong.MaxValue?owner:current.Owner,kind):New(kind,owner);
        public static Scope Enter(Token token)=>new Scope(token.Root==0?New(token.Type,token.Owner):token);
        public static Scope Root(Kind kind,ulong owner=ulong.MaxValue)=>Enter(New(kind,owner));
        public static Scope Child(Kind kind,ulong owner=ulong.MaxValue)=>Enter(Capture(kind,owner));
        public static void Record(ulong source,ulong target,string action,float amount)
        {
            if(!CrestSession.Instance||!CrestSession.Instance.IsServer||(!CrestClassLab.Active&&!Debug.isDebugBuild)||amount<=0||!float.IsFinite(amount))return;
            var t=current.Root==0?New(Kind.Unknown,source):current;
            if(rows.Count>=1024)rows.Dequeue();rows.Enqueue(new Row{time=Time.time,root=t.Root,source=source,target=target,kind=t.Type,action=action,amount=amount});
        }
        public static string Csv()
        {
            var b=new StringBuilder("time,root,kind,source,target,action,amount\n");
            foreach(var r in rows)b.Append(r.time.ToString("F3",CultureInfo.InvariantCulture)).Append(',').Append(r.root).Append(',').Append(r.kind).Append(',').Append(r.source).Append(',').Append(r.target).Append(',').Append(r.action).Append(',').Append(r.amount.ToString("F3",CultureInfo.InvariantCulture)).Append('\n');
            return b.ToString();
        }
    }
}
