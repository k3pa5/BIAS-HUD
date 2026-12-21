using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace BiasHudStudio
{
    static class Json
    {
        public static string Write(object x){return new JavaScriptSerializer{MaxJsonLength=8000000}.Serialize(x);}
        public static T Read<T>(string s){return new JavaScriptSerializer{MaxJsonLength=8000000}.Deserialize<T>(s);}
        public static Dictionary<string,object> Obj(string s){return new JavaScriptSerializer{MaxJsonLength=8000000}.DeserializeObject(s) as Dictionary<string,object>;}
        public static string Text(Dictionary<string,object> o,string k){object v;return o!=null&&o.TryGetValue(k,out v)&&v is string?(string)v:null;}
        public static bool Flag(Dictionary<string,object> o,string k){object v;return o!=null&&o.TryGetValue(k,out v)&&v is bool&&(bool)v;}
        public static double? Number(Dictionary<string,object> o,string k){object v;double n;return o!=null&&o.TryGetValue(k,out v)&&v!=null&&!(v is string)&&!(v is bool)&&Double.TryParse(Convert.ToString(v,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!Double.IsNaN(n)&&!Double.IsInfinity(n)?(double?)n:null;}
        public static void Atomic(string path,object value){string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write)){var b=new UTF8Encoding(false).GetBytes(Write(value));f.Write(b,0,b.Length);f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
    }
    sealed class FlightFrame
    {
        public FlightSample State; public string Aircraft,MapId,BattleId,MissionStatus; public bool? MapValid;public int? Generation;public double? X,Y;
        public static readonly string[] Fields={"IAS, km/h","TAS, km/h","H, m","Ny","Vy, m/s","AoA, deg","AoS, deg","M","Mfuel, kg","Mfuel0, kg","Wx, deg/s"};
    }
    sealed class FlightApi
    {
        readonly Uri root; int? generation;string mapId;public string MapFolder; DateTime lastMeta; bool? mapValid; string missionStatus;
        public FlightApi(Uri endpoint){if(!endpoint.IsLoopback||endpoint.Scheme!="http")throw new ArgumentException("Local HTTP only");root=endpoint;}
        byte[] Read(string endpoint,int limit)
        {
            try{
                var r=(HttpWebRequest)WebRequest.Create(new Uri(root,endpoint));r.Proxy=null;r.AllowAutoRedirect=false;r.Timeout=500;r.ReadWriteTimeout=500;
                using(var response=(HttpWebResponse)r.GetResponse())using(var stream=response.GetResponseStream())using(var buffer=new MemoryStream()){
                    if(response.StatusCode!=HttpStatusCode.OK)return null;
                    byte[] data=new byte[8192];int n;while((n=stream.Read(data,0,data.Length))>0){if(buffer.Length+n>limit)return null;buffer.Write(data,0,n);}return buffer.ToArray();}
            }catch{return null;}
        }
        Dictionary<string,object> Object(string path){try{var b=Read(path,256000);return b==null?null:Json.Obj(Encoding.UTF8.GetString(b));}catch{return null;}}
        public static Tuple<double,double> OwnPosition(string json)
        {
            try{
                var list=new JavaScriptSerializer{MaxJsonLength=2000000}.DeserializeObject(json) as object[];if(list==null)return null;
                var own=list.OfType<Dictionary<string,object>>().Where(o=>Json.Text(o,"icon")=="Player").ToArray();
                if(own.Length!=1)return null;var x=Json.Number(own[0],"x");var y=Json.Number(own[0],"y");
                if(!x.HasValue||!y.HasValue||x<0||x>1||y<0||y>1)return null;
                return Tuple.Create(x.Value,y.Value);
            }catch{return null;}
        }
        public FlightFrame ReadFrame(bool analytics)
        {
            var f=new FlightFrame{State=FlightSample.Fetch(new Uri(root,"state"))};
            if(!f.State.Connected){generation=null;mapId=null;mapValid=null;missionStatus=null;lastMeta=default(DateTime);return f;}
            // Mission state and static map validity are independent of aircraft telemetry.
            if((DateTime.UtcNow-lastMeta).TotalSeconds>=1){
                var mission=Object("mission.json");string status=Json.Text(mission,"status");missionStatus=String.IsNullOrEmpty(status)||status.Length>40?null:status.ToLowerInvariant();
                var m=Object("map_info.json");object flag;mapValid=m!=null&&m.TryGetValue("valid",out flag)&&flag is bool?(bool?)flag:null;
                var gen=Json.Number(m,"map_generation");
                int? next=mapValid==true&&gen.HasValue&&gen>=0&&gen<=Int32.MaxValue&&gen==Math.Truncate(gen.Value)?(int?)gen.Value:null;
                if(next!=generation||mapValid==false){generation=next;mapId=null;}
                if(analytics&&mapValid==true&&generation.HasValue&&mapId==null){
                    var b=Read("map.img?gen="+generation.Value.ToString(CultureInfo.InvariantCulture),4000000);
                    if(b==null)b=Read("map.img",4000000);
                    try{mapId=MapCache.Save(MapFolder,b);}catch{mapId=null;}
                }
                lastMeta=DateTime.UtcNow;
            }
            f.MapValid=mapValid;f.MissionStatus=missionStatus;f.Generation=generation;f.MapId=mapId;
            if(!f.State.Valid)return f;
            var i=Object("indicators");
            if(Json.Flag(i,"valid")&&Json.Text(i,"army")=="air")f.Aircraft=Json.Text(i,"type");
            if(!analytics||!FlightStore.IsAircraft(f))return f;
            if(f.MapValid==true&&f.Generation.HasValue)
            {
                // Only retain the unique self marker; never persist or present any other object.
                var objects=Read("map_obj.json",2000000);
                var p=objects==null?null:OwnPosition(Encoding.UTF8.GetString(objects));
                if(p!=null){f.X=p.Item1;f.Y=p.Item2;}
            }
            return f;
        }
    }
    public sealed class LogRow
    {
        public string Kind{get;set;}public string Id{get;set;}public string Utc{get;set;}public string Aircraft{get;set;}public string BattleId{get;set;}public string MapId{get;set;}public string MapName{get;set;}public int? Generation{get;set;}
        public double? X{get;set;}public double? Y{get;set;}public Dictionary<string,double> Values{get;set;}public string Reason{get;set;}public bool Demo{get;set;}
        public DateTime Time{get{return DateTime.Parse(Utc,CultureInfo.InvariantCulture,DateTimeStyles.RoundtripKind).ToUniversalTime();}}
    }
    public sealed class Annotation
    {
        public string Outcome{get;set;}public string Note{get;set;}public string MapLabel{get;set;}public string LossUtc{get;set;}public string Source{get;set;}public string UpdatedUtc{get;set;}
        public Annotation(){Outcome="unknown";Note="";MapLabel="";}
    }
    sealed class FlightRecord
    {
        public string Path;public LogRow Header,End;public List<LogRow> Samples=new List<LogRow>();public Annotation Mark=new Annotation();
        public string Aircraft{get{return Samples.Select(s=>s.Aircraft).FirstOrDefault(s=>!String.IsNullOrEmpty(s))??Header.Aircraft;}}
        public string MapId{get{return Samples.Select(s=>s.MapId).FirstOrDefault(s=>!String.IsNullOrEmpty(s))??Header.MapId;}}
        public string MapLabel{get{return !String.IsNullOrWhiteSpace(Mark.MapLabel)?Mark.MapLabel:!String.IsNullOrEmpty(MapId)?"#"+MapId.Substring(0,Math.Min(8,MapId.Length)):L.T("Unknown");}}
        public DateTime Start{get{return Header.Time;}}public DateTime Finish{get{return Samples.Count>0?Samples.Last().Time:Start;}}
        public double Duration{get{return Math.Max(0,(Finish-Start).TotalSeconds);}}
        public bool Demo{get{return Header.Demo;}} public string BattleId{get{return Header.BattleId??Samples.Select(x=>x.BattleId).FirstOrDefault(x=>!String.IsNullOrEmpty(x));}}
        public LogRow LossPoint{get{return Mark.Outcome=="loss"&&Mark.LossUtc!=null?Samples.FirstOrDefault(x=>x.Utc==Mark.LossUtc&&x.X.HasValue&&x.Y.HasValue&&x.MapId==MapId):null;}}
        public static FlightRecord Read(string path)
        {
            var f=new FlightRecord{Path=path};foreach(string line in File.ReadLines(path,Encoding.UTF8))try{
                var row=Json.Read<LogRow>(line);if(row==null||String.IsNullOrEmpty(row.Utc))continue;var t=row.Time;
                if(row.Kind=="start"&&f.Header==null)f.Header=row;
                else if(row.Kind=="sample"&&f.Header!=null&&(f.Samples.Count==0||t>=f.Samples.Last().Time))f.Samples.Add(row);
                else if(row.Kind=="end")f.End=row;
            }catch{}
            if(f.Header==null)return null;
            try{if(File.Exists(path+".annotation"))f.Mark=Json.Read<Annotation>(File.ReadAllText(path+".annotation",Encoding.UTF8))??new Annotation();}catch{}
            return f;
        }
        public void SaveMark(){Mark.Source="manual";Mark.UpdatedUtc=DateTime.UtcNow.ToString("o");Json.Atomic(Path+".annotation",Mark);}
        public override string ToString(){return Start.ToLocalTime().ToString("g")+"  •  "+(Aircraft??L.T("Unknown"));}
    }
    sealed class FlightStore
    {
        public readonly string Folder;readonly Dictionary<string,Tuple<long,DateTime,FlightRecord>> cache=new Dictionary<string,Tuple<long,DateTime,FlightRecord>>();string active;FileStream stream;StreamWriter writer;LogRow previous;string aircraft;int? generation;string mapId;DateTime last,lastAircraftEvidence;
        public bool Active{get{return active!=null;}}
        public FlightStore(string folder){Folder=folder;Directory.CreateDirectory(folder);Recover();}
        void Recover()
        {
            foreach(string path in Directory.GetFiles(Folder,"*.active"))try{
                using(var lockFile=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}
                var f=FlightRecord.Read(path);if(f==null)continue;AppendClosed(path,f.Finish,"interrupted");File.Move(path,Path.ChangeExtension(path,".jsonl"));
            }catch{}
        }
        static void AppendClosed(string path,DateTime time,string reason)
        {
            using(var f=new FileStream(path,FileMode.Append,FileAccess.Write,FileShare.Read)){var b=Encoding.UTF8.GetBytes("\n"+Json.Write(new LogRow{Kind="end",Utc=time.ToString("o"),Reason=reason})+"\n");f.Write(b,0,b.Length);f.Flush(true);}
        }
        void Write(LogRow row){writer.WriteLine(Json.Write(row));writer.Flush();stream.Flush(true);}
        void Start(FlightFrame f)
        {
            string id=Guid.NewGuid().ToString("N"),p=Path.Combine(Folder,id+".active");
            stream=new FileStream(p,FileMode.CreateNew,FileAccess.Write,FileShare.Read);writer=new StreamWriter(stream,new UTF8Encoding(false));active=p;
            previous=null;aircraft=f.Aircraft;generation=f.Generation;mapId=f.MapId;
            try{Write(new LogRow{Kind="start",Id=id,Utc=f.State.Timestamp.ToString("o"),Aircraft=aircraft,BattleId=f.BattleId,MapId=mapId,Generation=generation});}catch{writer.Dispose();stream.Dispose();writer=null;stream=null;active=null;throw;}
        }
        public static bool IsAircraft(FlightFrame f){return f.State.Valid&&!String.IsNullOrWhiteSpace(f.Aircraft)&&!f.Aircraft.StartsWith("dummy",StringComparison.OrdinalIgnoreCase)&&FlightFrame.Fields.Any(k=>f.State.Get(k).HasValue);}
        public void Accept(FlightFrame frame,bool enabled)
        {
            if(!enabled){Finish("disabled");return;}DateTime now=frame.State.Timestamp;
            bool identified=IsAircraft(frame);if(identified)lastAircraftEvidence=now;bool usable=identified||(Active&&String.IsNullOrEmpty(frame.Aircraft)&&frame.State.Valid&&(now-lastAircraftEvidence).TotalSeconds<5&&FlightFrame.Fields.Any(k=>frame.State.Get(k).HasValue));
            if(!String.IsNullOrEmpty(frame.Aircraft)&&frame.Aircraft.StartsWith("dummy",StringComparison.OrdinalIgnoreCase)){Finish("technical_object");return;}
            if(!usable){if(Active&&frame.State.Valid&&String.IsNullOrEmpty(frame.Aircraft)&&(now-lastAircraftEvidence).TotalSeconds>=5)Finish("identity_unavailable");else if(Active&&(now-last).TotalSeconds>=5)Finish(frame.State.Connected?"state_unavailable":"disconnected");return;}
            if(Active&&((now-last).TotalSeconds>=5||(generation.HasValue&&frame.Generation.HasValue&&generation!=frame.Generation)||(!String.IsNullOrEmpty(aircraft)&&!String.IsNullOrEmpty(frame.Aircraft)&&aircraft!=frame.Aircraft)||(!String.IsNullOrEmpty(mapId)&&!String.IsNullOrEmpty(frame.MapId)&&mapId!=frame.MapId)))Finish("session_changed");
            if(!Active)Start(frame);
            if(frame.Generation.HasValue)generation=frame.Generation;if(!String.IsNullOrEmpty(frame.Aircraft))aircraft=frame.Aircraft;if(!String.IsNullOrEmpty(frame.MapId))mapId=frame.MapId;
            var values=new Dictionary<string,double>();foreach(var key in FlightFrame.Fields){var v=frame.State.Get(key);if(v.HasValue)values[key]=v.Value;}
            previous=new LogRow{Kind="sample",Utc=now.ToString("o"),Aircraft=frame.Aircraft,BattleId=frame.BattleId,Generation=frame.Generation,MapId=frame.MapId,X=frame.X,Y=frame.Y,Values=values};Write(previous);last=now;
        }
        public void Finish(string reason)
        {
            if(!Active)return;string path=active;try{Write(new LogRow{Kind="end",Utc=(previous==null?DateTime.UtcNow:last).ToString("o"),Reason=reason});}finally{writer.Dispose();stream.Dispose();active=null;writer=null;stream=null;}File.Move(path,Path.ChangeExtension(path,".jsonl"));
        }
        public List<FlightRecord> Records(){var result=new List<FlightRecord>();var files=Directory.GetFiles(Folder,"*.jsonl");foreach(var key in cache.Keys.Except(files).ToArray())cache.Remove(key);foreach(string f in files)try{var fi=new FileInfo(f);DateTime updated=fi.LastWriteTimeUtc;var ann=new FileInfo(f+".annotation");if(ann.Exists&&ann.LastWriteTimeUtc>updated)updated=ann.LastWriteTimeUtc;Tuple<long,DateTime,FlightRecord> v;if(!cache.TryGetValue(f,out v)||v.Item1!=fi.Length||v.Item2!=updated){var rr=FlightRecord.Read(f);v=Tuple.Create(fi.Length,updated,rr);cache[f]=v;}var r=v.Item3;if(r!=null&&(r.Demo||String.IsNullOrEmpty(r.Aircraft)||!r.Aircraft.StartsWith("dummy",StringComparison.OrdinalIgnoreCase)))result.Add(r);}catch{}return result.OrderByDescending(x=>x.Start).ToList();}
        public void AddDemo()
        {
            string id=Guid.NewGuid().ToString("N"),p=Path.Combine(Folder,id+".jsonl");DateTime t=DateTime.UtcNow;var rows=new List<LogRow>{new LogRow{Kind="start",Id=id,Utc=t.ToString("o"),Aircraft="DEMO AIRCRAFT",MapId="DEMO-MAP",Demo=true}};
            for(int j=0;j<=90;j++)rows.Add(new LogRow{Kind="sample",Utc=t.AddSeconds(j).ToString("o"),Aircraft="DEMO AIRCRAFT",MapId="DEMO-MAP",X=.15+j*.006,Y=.3+Math.Sin(j/20.0)*.15,Values=new Dictionary<string,double>{{"IAS, km/h",300+j*3},{"H, m",800+j*20},{"Ny",1+Math.Sin(j/10.0)},{"Vy, m/s",20},{"AoA, deg",3+Math.Sin(j/8.0)}}});
            rows.Add(new LogRow{Kind="end",Utc=t.AddSeconds(90).ToString("o"),Reason="demo"});File.WriteAllLines(p,rows.Select(Json.Write),new UTF8Encoding(false));
        }
    }
}
