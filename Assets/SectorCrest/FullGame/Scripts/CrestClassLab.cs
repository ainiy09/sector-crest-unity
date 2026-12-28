using UnityEngine;
namespace SectorCrest.FullGame
{
    // Disposable editor-only fixture, using SessionState instead of permanent career PlayerPrefs.
    // A built player cannot enable it, and the launcher only accepts the local host in this mode.
    public static class CrestClassLab
    {
#if UNITY_EDITOR
        const string Prefix="SC.ClassLab.v1.";
        public static bool Active=>UnityEditor.SessionState.GetBool(Prefix+"Active",false);
        public static int Role=>Mathf.Clamp(UnityEditor.SessionState.GetInt(Prefix+"Role",0),0,5);
        public static int Level=>Mathf.Clamp(UnityEditor.SessionState.GetInt(Prefix+"Level",30),1,30);
        public static ulong Build
        {
            get{string s=UnityEditor.SessionState.GetString(Prefix+"Build","0");return ulong.TryParse(s,System.Globalization.NumberStyles.AllowHexSpecifier,System.Globalization.CultureInfo.InvariantCulture,out ulong b)&&CrestTalentProfile.Valid(Role,Level,b)?b:0;}
        }
        public static bool Configure(int role,int level,ulong build)
        {
            if(Application.isPlaying||!CrestTalentProfile.Valid(role,level,build))return false;
            UnityEditor.SessionState.SetInt(Prefix+"Role",role);UnityEditor.SessionState.SetInt(Prefix+"Level",level);
            UnityEditor.SessionState.SetString(Prefix+"Build",build.ToString("X12",System.Globalization.CultureInfo.InvariantCulture));UnityEditor.SessionState.SetBool(Prefix+"Active",true);return true;
        }
        public static void Disable(){if(!Application.isPlaying)UnityEditor.SessionState.SetBool(Prefix+"Active",false);}
#else
        public static bool Active=>false;
        public static int Role=>0;
        public static int Level=>1;
        public static ulong Build=>0;
#endif
    }
}
