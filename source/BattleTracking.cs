using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;

namespace BiasHudStudio {
    // The map cache contains only the static map image, never object overlays.
    static class MapCache {
        public static string Hash(byte[] bytes){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(bytes)).Replace("-","");}
        public static bool ValidId(string id){return id!=null&&Regex.IsMatch(id,"^[A-F0-9]{64}$");}
        public static bool ValidImage(byte[] b){
            if(b==null||b.Length<16||b.Length>4000000||!((b[0]==255&&b[1]==216)||(b[0]==137&&b[1]==80&&b[2]==78&&b[3]==71)))return false;
            try{using(var ms=new MemoryStream(b))using(var img=Image.FromStream(ms,false,true)){return img.Width>0&&img.Height>0&&img.Width<=8192&&img.Height<=8192;}}catch{return false;}
        }
        public static string Save(string dir,byte[] b){if(!ValidImage(b))return null;string id=Hash(b);if(dir==null)return id;Directory.CreateDirectory(dir);string p=Path.Combine(dir,id+".img");if(!File.Exists(p)){string t=p+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(t,FileMode.CreateNew,FileAccess.Write)){f.Write(b,0,b.Length);f.Flush(true);}File.Move(t,p);}finally{if(File.Exists(t))File.Delete(t);}}return id;}
        public static Image Open(string dir,string id){
            if(!ValidId(id)||String.IsNullOrEmpty(dir))return null;
            try{var p=Path.Combine(dir,id+".img");var f=new FileInfo(p);if(!f.Exists||f.Length>4000000)return null;var b=File.ReadAllBytes(p);if(Hash(b)!=id||!ValidImage(b))return null;using(var m=new MemoryStream(b))using(var im=Image.FromStream(m))return new Bitmap(im);}catch{return null;}
        }
    }
    public sealed class BattleRecord {
        public string Id{get;set;}public string StartUtc{get;set;}public string EndUtc{get;set;}public string MapId{get;set;}
        public int? Generation{get;set;}public string Reason{get;set;}public string MissionStatus{get;set;}public string Outcome{get;set;}public string Note{get;set;}
        public DateTime Start{get{return DateTime.Parse(StartUtc,null,System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();}}
        public DateTime? End{get{return String.IsNullOrEmpty(EndUtc)?(DateTime?)null:DateTime.Parse(EndUtc,null,System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime();}}
    }
    // Local inferred session id. No scoreboard or winner inference.
    sealed class BattleTracker {
        public readonly string Folder; BattleRecord active; DateTime? mapGone, noSignal, terminalSince; string terminal; bool sawRunning, suppressed, sawInvalid;
        int? endedGeneration;string endedMap; public string CurrentId{get{return active==null?null:active.Id;}} public bool Active{get{return active!=null;}}
        public string LastReason{get;private set;} public string Status{get;private set;} public bool Suppressed{get{return suppressed;}}
        public BattleTracker(string dir){
            Folder=dir;Directory.CreateDirectory(dir);
            foreach(var p in Directory.GetFiles(dir,"*.battle.json"))try{var r=Json.Read<BattleRecord>(File.ReadAllText(p));if(r!=null&&r.EndUtc==null){r.EndUtc=File.GetLastWriteTimeUtc(p).ToString("o");r.Reason="interrupted";Json.Atomic(p,r);}}catch{}
        }
        string PathFor(string id){return Path.Combine(Folder,id+".battle.json");}
        void Save(){if(active!=null)Json.Atomic(PathFor(active.Id),active);}
        static bool Terminal(string s){return s=="finished"||s=="ended"||s=="completed"||s=="failed"||s=="success"||s=="aborted";}
        public void Finish(DateTime now,string reason){
            if(active!=null){active.EndUtc=now.ToString("o");active.Reason=reason;active.Outcome=active.Outcome??"unknown";endedGeneration=active.Generation;endedMap=active.MapId;Save();active=null;}
            LastReason=reason;suppressed=true;sawInvalid=false;mapGone=noSignal=terminalSince=null;terminal=null;sawRunning=false;
        }
        public void Resume(){suppressed=false;sawInvalid=false;mapGone=noSignal=terminalSince=null;terminal=null;sawRunning=false;}
        public bool Accept(FlightFrame f,bool enabled){
            DateTime now=f.State.Timestamp;Status=f.MissionStatus;bool identified=FlightStore.IsAircraft(f);
            if(!enabled){if(Active)Finish(now,"recording_disabled");return false;}
            if(f.MapValid==false||!f.State.Connected)sawInvalid=true;
            bool newMap=(endedGeneration.HasValue&&f.Generation.HasValue&&endedGeneration!=f.Generation)||(!String.IsNullOrEmpty(endedMap)&&!String.IsNullOrEmpty(f.MapId)&&endedMap!=f.MapId);
            if(suppressed){
                if(identified&&f.MapValid!=false&&!Terminal(f.MissionStatus)&&(newMap||(LastReason=="mission_terminal"&&f.MissionStatus=="running")||(sawInvalid&&(f.MapValid==true||(!f.MapValid.HasValue&&f.State.Connected))))){Resume();}else return false;
            }
            if(active!=null){
                bool changed=(active.Generation.HasValue&&f.Generation.HasValue&&active.Generation!=f.Generation)||(!String.IsNullOrEmpty(active.MapId)&&!String.IsNullOrEmpty(f.MapId)&&active.MapId!=f.MapId);
                if(changed){Finish(now,"map_changed");Resume();}
            }
            if(active!=null){
                if(f.MissionStatus=="running")sawRunning=true;
                if(sawRunning&&Terminal(f.MissionStatus)){
                    if(terminal!=f.MissionStatus){terminal=f.MissionStatus;terminalSince=now;}
                    if(terminalSince.HasValue&&(now-terminalSince.Value).TotalSeconds>=3){active.MissionStatus=f.MissionStatus;Finish(now,"mission_terminal");return false;}
                }else{terminal=null;terminalSince=null;}
                if(f.MapValid==false){if(!mapGone.HasValue)mapGone=now;if((now-mapGone.Value).TotalSeconds>=5){Finish(now,"map_unavailable");return false;}}else mapGone=null;
                if(!identified&&f.MapValid!=true&&f.MissionStatus!="running"){
                    if(!noSignal.HasValue)noSignal=now;if((now-noSignal.Value).TotalSeconds>=10){Finish(now,f.State.Connected?"state_unavailable":"disconnected");return false;}
                }else noSignal=null;
            }
            if(active==null&&identified&&f.MapValid!=false&&!Terminal(f.MissionStatus)){
                active=new BattleRecord{Id=Guid.NewGuid().ToString("N"),StartUtc=now.ToString("o"),MapId=f.MapId,Generation=f.Generation,Outcome="unknown",MissionStatus=f.MissionStatus};
                sawRunning=f.MissionStatus=="running";Save();
            }
            if(active!=null){
                bool changed=false;if(active.Generation==null&&f.Generation.HasValue){active.Generation=f.Generation;changed=true;}if(active.MapId==null&&f.MapId!=null){active.MapId=f.MapId;changed=true;}
                if(changed)Save();f.BattleId=active.Id;
            }
            return active!=null&&f.MapValid!=false&&!Terminal(f.MissionStatus);
        }
        public List<BattleRecord> Records(){var r=new List<BattleRecord>();foreach(var p in Directory.GetFiles(Folder,"*.battle.json"))try{var b=Json.Read<BattleRecord>(File.ReadAllText(p));if(b!=null&&b.End.HasValue){var start=b.Start;r.Add(b);}}catch{}return r.OrderByDescending(x=>x.Start).ToList();}
        public void Annotate(BattleRecord b,string outcome,string note){if(b==null||!Regex.IsMatch(b.Id??"","^[a-f0-9]{32}$"))return;b.Outcome=outcome;b.Note=note;Json.Atomic(PathFor(b.Id),b);}
    }
}
