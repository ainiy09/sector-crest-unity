using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
namespace SectorCrest.FullGame.Editor
{
    // Tests the real C# validator and shipped tree; does not modify any saved career or start a match.
    public static class CrestClassProgressionValidation
    {
        static void Check(bool success,string detail){if(!success)throw new InvalidOperationException("Class progression: "+detail);}
        [MenuItem("Tools/Sector Crest/Class Progression/Validate trees and payloads")]
        public static void Validate()
        {
            var classes=CrestData.Load("config/operatives-draft.json")["classes"];Check(classes.Items.Count==6,"role count");
            var ids=new HashSet<string>();int valid=0;var rng=new System.Random(850);
            for(int r=0;r<6;r++){
                var branches=classes[r]["branches"];Check(branches.Items.Count==3,"branch count");
                for(int b=0;b<3;b++){var nodes=branches[b]["nodes"];Check(nodes.Items.Count==5,"node count");for(int t=0;t<5;t++){
                    var n=nodes[t];Check(ids.Add(n["id"].S()),"duplicate node id");Check(n["max"].I()==CrestTalentProfile.MaxRank(t)&&n["requires"].I()==CrestTalentProfile.Required(t),"node constraints "+n["id"].S());
                    Check(n["effect"].S().Length>0,"empty effect");
                }}
                for(int level=1;level<=30;level++){
                    int xp=CrestTalentProfile.Threshold(level);Check(CrestTalentProfile.RankFromXp(xp)==level,"XP floor");if(level>1)Check(CrestTalentProfile.RankFromXp(xp-1)==level-1,"XP boundary");
                    for(int iteration=0;iteration<100;iteration++){
                        ulong build=0;for(int k=0;k<level;k++){
                            var options=new List<ulong>();for(int b=0;b<3;b++)for(int t=0;t<5;t++){
                                int n=CrestTalentProfile.Talent(build,b,t);if(n>=CrestTalentProfile.MaxRank(t))continue;
                                ulong value=CrestTalentProfile.WithRank(build,b,t,n+1);if(CrestTalentProfile.Valid(r,level,value))options.Add(value);
                            }if(options.Count==0)break;build=options[rng.Next(options.Count)];
                        }
                        var payload=new byte[42];CrestTalentProfile.WritePayload(payload,32,r,level,build);
                        Check(CrestTalentProfile.TryReadPayload(payload,32,out int actualRole,out int actualLevel,out ulong actualBuild)&&actualRole==r&&actualLevel==level&&actualBuild==build,"payload roundtrip");
                        Check(!CrestTalentProfile.Valid(r,level,build|(1UL<<45)),"noncanonical bits");
                        Check(!CrestTalentProfile.Valid(r,level,CrestTalentProfile.WithRank(build,0,0,7)),"bad rank");
                        Check(CrestTalentProfile.Spent(build)<=level,"overspend");valid++;
                    }
                }
                Check(!CrestTalentProfile.Valid(r,30,CrestTalentProfile.WithRank(0,0,4,1)),"locked capstone");
            }
            Check(ids.Count==90,"90 unique nodes");Check(CrestTalentProfile.Threshold(30)==126440,"level 30 threshold");
            Debug.Log("[SC] Class Progression: 90 nodes / "+valid+" valid builds and payloads; XP thresholds, locked nodes, malformed ranks and high bits checked. No saved career modified. Runtime combat still requires Play Mode/co-op.");
        }
    }
}
