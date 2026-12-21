using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace BiasHudStudio
{
    static class FlightTests
    {
        static void Assert(bool b,string message){if(!b)throw new Exception(message);}
        static FlightFrame Frame(DateTime t,bool valid,int? generation=1)
        {
            return new FlightFrame{State=FlightSample.Parse(valid?"{\"valid\":true,\"H, m\":550,\"IAS, km/h\":300,\"Ny\":1.1,\"secret\":123}":"{\"valid\":false}",t),Aircraft=valid?"test-plane":null,MapId=valid?"hash-a":null,Generation=generation,X=valid?(double?)0.25:null,Y=valid?(double?)0.45:null};
        }
        public static void Run(string root)
        {
            string dir=Path.Combine(root,Guid.NewGuid().ToString("N"));var store=new FlightStore(dir);DateTime t=DateTime.UtcNow;
            store.Accept(Frame(t,true),true);store.Accept(Frame(t.AddSeconds(1),true),true);
            store.Accept(Frame(t.AddSeconds(2),false),true);Assert(store.Active,"short gap incorrectly ended");
            store.Accept(Frame(t.AddSeconds(4),true),true);Assert(store.Active,"resume");
            store.Accept(Frame(t.AddSeconds(10),false),true);Assert(!store.Active,"invalid timeout");
            var rs=store.Records();Assert(rs.Count==1&&rs[0].Samples.Count==3,"records");Assert(rs[0].Duration==4&&rs[0].Mark.Outcome=="unknown","unknown outcome");
            Assert(!rs[0].Samples[0].Values.ContainsKey("secret"),"field allowlist");
            rs[0].Mark.Outcome="loss";rs[0].Mark.LossUtc=rs[0].Samples[0].Utc;rs[0].SaveMark();Assert(store.Records()[0].LossPoint!=null,"manual loss");
            store.Accept(Frame(t.AddSeconds(20),true),true);store.Accept(Frame(t.AddSeconds(21),true,2),true);Assert(store.Records().Count==2,"generation changes");
            store.Accept(Frame(t.AddSeconds(22),true),false);Assert(!store.Active,"disabled");
            var dummy=Frame(t.AddSeconds(30),true);dummy.Aircraft="dummy_plane";store.Accept(dummy,true);Assert(!store.Active,"dummy ignored");var missing=Frame(t.AddSeconds(31),true);missing.Aircraft=null;store.Accept(missing,true);Assert(!store.Active,"unknown aircraft cannot start");store.Accept(Frame(t.AddSeconds(32),true),true);store.Finish("manual_end");Assert(!store.Active&&store.Records().Any(r=>r.End.Reason=="manual_end"),"manual end");
            store.AddDemo();Assert(store.Records().Count(r=>r.Demo)==1,"demo mark");
            var part=Path.Combine(dir,"recovery.active");File.WriteAllText(part,Json.Write(new LogRow{Kind="start",Id="recovery",Utc=t.ToString("o")})+"\n"+Json.Write(new LogRow{Kind="sample",Utc=t.ToString("o")})+"\n{partial");
            var recovered=new FlightStore(dir);Assert(recovered.Records().Any(r=>r.Header.Id=="recovery"&&r.End.Reason=="interrupted"),"recover");
            Assert(FlightApi.OwnPosition("[{\"icon\":\"Player\",\"x\":0.2,\"y\":0.5},{\"icon\":\"Enemy\",\"x\":0.9,\"y\":0.1}]").Item1==0.2,"self marker");
            Assert(FlightApi.OwnPosition("[{\"icon\":\"Player\",\"x\":0.2,\"y\":0.5},{\"icon\":\"Player\",\"x\":0.9,\"y\":0.1}]")==null,"ambiguous self");
            Assert(FlightApi.OwnPosition("[{\"icon\":\"Player\",\"x\":2,\"y\":0.1}]")==null,"invalid coords");
            var track=new BattleTracker(Path.Combine(dir,"Battles"));
            var f1=Frame(t.AddSeconds(40),true);f1.MapValid=true;f1.MissionStatus="running";Assert(track.Accept(f1,true)&&track.Active&&f1.BattleId!=null,"battle begins");string bid=f1.BattleId;
            var noPlane=Frame(t.AddSeconds(45),false);noPlane.MapValid=true;noPlane.MissionStatus="running";track.Accept(noPlane,true);Assert(track.Active&&track.CurrentId==bid,"death/spectate not battle end");
            var f2=Frame(t.AddSeconds(60),true);f2.MapValid=true;f2.MissionStatus="running";f2.Aircraft="next-plane";Assert(track.Accept(f2,true)&&f2.BattleId==bid,"respawn same battle");
            var terminal=Frame(t.AddSeconds(70),true);terminal.MapValid=true;terminal.MissionStatus="finished";track.Accept(terminal,true);Assert(track.Active,"debounce terminal");terminal.State=Frame(t.AddSeconds(74),true).State;Assert(!track.Accept(terminal,true)&&!track.Active&&track.Records().Single().Outcome=="unknown","terminal no outcome");Assert(!track.Accept(terminal,true),"stale terminal suppression");
            var sameMap=Frame(t.AddSeconds(74.5),true);sameMap.MapValid=true;sameMap.MissionStatus="running";Assert(track.Accept(sameMap,true)&&sameMap.BattleId!=bid,"same map terminal to running");track.Finish(t.AddSeconds(74.8),"manual_end");
            var gone=Frame(t.AddSeconds(75),false);gone.MapValid=false;track.Accept(gone,true);var again=Frame(t.AddSeconds(80),true);again.MapValid=true;again.MissionStatus="running";Assert(track.Accept(again,true)&&again.BattleId!=bid,"start after hangar");
            var exit=Frame(t.AddSeconds(81),true);exit.MapValid=false;exit.MissionStatus="running";track.Accept(exit,true);Assert(track.Active,"map gap debounce");exit.State=Frame(t.AddSeconds(87),true).State;track.Accept(exit,true);Assert(!track.Active&&track.LastReason=="map_unavailable","stale aircraft, invalid map");
            FuelRegression(Path.Combine(dir,"fuel-regression.csv"));var fuel=new FuelEstimate();fuel.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":0,\"Mfuel0, kg\":9400}",t));Assert(!fuel.Seconds.HasValue&&fuel.Status=="fuel_zero","zero fuel not guessed");for(int i=1;i<=7;i++)fuel.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":"+(100-i)+"}",t.AddSeconds(i)));Assert(fuel.Seconds.HasValue&&fuel.Rate.HasValue&&fuel.Status=="fuel_estimated","fuel history");
            var fast=new FuelEstimate();fast.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":500}",t));fast.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":499}",t.AddSeconds(1)));Assert(fast.Seconds.HasValue,"fast fuel starting");fast.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":510}",t.AddSeconds(2)));Assert(!fast.Seconds.HasValue,"fuel refuel reset");byte[] picture;using(var bmp=new System.Drawing.Bitmap(24,16))using(var ms=new MemoryStream()){using(var g=System.Drawing.Graphics.FromImage(bmp))g.Clear(System.Drawing.Color.CadetBlue);bmp.Save(ms,System.Drawing.Imaging.ImageFormat.Png);picture=ms.ToArray();}
            string maps=Path.Combine(dir,"Maps"),imageId=MapCache.Save(maps,picture);Assert(MapCache.ValidId(imageId)&&File.Exists(Path.Combine(maps,imageId+".img")),"map cached");using(var im=MapCache.Open(maps,imageId)){Assert(im!=null&&im.Width==24&&im.Height==16,"verified map opens");}Assert(MapCache.Open(maps,"../x")==null&&MapCache.Save(maps,new byte[]{1,2})==null,"bad map rejected");
            L.Check();foreach(string code in L.Codes){L.Set(code);Assert(L.T("Combat Analytics")!=""&&CultureInfo.CurrentCulture.Name==code,"locales");}
            string localPack=Path.Combine(dir,"local-map-pack");Directory.CreateDirectory(localPack);File.WriteAllBytes(Path.Combine(localPack,"valid.png"),picture);File.WriteAllText(Path.Combine(localPack,"broken.jpg"),"not image");string imported=Path.Combine(dir,"map-import");Assert(AssetLibrary.ImportMaps(localPack,imported)==1,"map import");using(var im=MapCache.Open(imported,MapCache.Hash(picture)))Assert(im!=null&&im.Width==24,"offline image import");File.WriteAllText(Path.Combine(dir,"PASS.txt"),"Sessions, battle debounce, respawn, stale state, map cache, fuel, locale: PASS");
        }
        static FlightSample Fuel(DateTime t,double mass,double? throttle=null){return FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":"+mass.ToString(System.Globalization.CultureInfo.InvariantCulture)+(throttle.HasValue?",\"throttle 1, %\":"+throttle.Value.ToString(System.Globalization.CultureInfo.InvariantCulture):"")+"}",t);}
        public static void FuelRegression(string dest){
            var t=DateTime.UtcNow;var f=new FuelEstimate();double? previous=null;double maxJump=0,maxError=0;var report=new List<string>{"time_s,mass_kg,forecast_s,actual_s,rate_kg_s"};
            // Quantized and irregular API samples, 5 minute forecast, constant burn.
            for(int i=0;i<100;i++){double elapsed=i*.5+(i%3)*.035,mass=840-2.7*elapsed;var rounded=Math.Round(mass);f.Update(Fuel(t.AddSeconds(elapsed),rounded,110));if(f.Seconds.HasValue){
                report.Add(String.Join(",",new[]{elapsed,rounded,f.Seconds.Value,mass/2.7,f.Rate.Value}.Select(v=>v.ToString("F3",CultureInfo.InvariantCulture))));
                if(elapsed>15){maxError=Math.Max(maxError,Math.Abs(f.Seconds.Value-mass/2.7));if(previous.HasValue)maxJump=Math.Max(maxJump,Math.Abs(f.Seconds.Value-previous.Value));}previous=f.Seconds;
            }}
            Assert(maxJump<2.1&&maxError<5,"quantized fuel stability "+maxJump+" "+maxError);
            for(int i=100;i<120;i++){double elapsed=i*.5;double mass=705-1.0*(elapsed-50);f.Update(Fuel(t.AddSeconds(elapsed),Math.Round(mass),65));}
            Assert(f.Rate.HasValue&&Math.Abs(f.Rate.Value-1)<.25,"throttle regime response "+f.Rate);
            f.Update(Fuel(t.AddSeconds(61),800,65));Assert(!f.Seconds.HasValue,"refuel reset");f.Update(FlightSample.Offline());Assert(!f.Seconds.HasValue,"offline reset");
            f.Reset();for(int i=0;i<30;i++)f.Update(Fuel(t.AddSeconds(i*.5),800-i*.5*2));for(int i=30;i<48;i++)f.Update(Fuel(t.AddSeconds(i*.5),770-(i*.5-15)*4));Assert(f.Rate.HasValue&&Math.Abs(f.Rate.Value-4)<.5,"change without throttle");
            f.Reset();for(int i=0;i<12;i++)f.Update(Fuel(t.AddSeconds(i),700-i));for(int i=12;i<30;i++)f.Update(Fuel(t.AddSeconds(i),689));Assert(!f.Seconds.HasValue,"engine stop stale");
            f.Reset();double slowError=0;for(int i=0;i<180;i++){double elapsed=i*.5,mass=1600-elapsed*.42;f.Update(Fuel(t.AddSeconds(elapsed),Math.Round(mass),100));if(elapsed>50&&f.Seconds.HasValue)slowError=Math.Max(slowError,Math.Abs(f.Seconds.Value-mass/.42));}Assert(f.Seconds.HasValue&&Math.Abs(f.Rate.Value-.42)<.025&&slowError<160,"slow 100 percent quantized "+slowError);
            for(int i=180;i<230;i++){double elapsed=i*.5,mass=1562.2-(elapsed-90)*2.7;f.Update(Fuel(t.AddSeconds(elapsed),Math.Round(mass),110));}Assert(f.Rate.HasValue&&Math.Abs(f.Rate.Value-2.7)<.2,"transition 100 to 110");
            var numeric=FlightSample.Parse("{\"valid\":true,\"throttle 1, %\":\"100\",\"oil temp 1, C\":69,\"IAS, m/s\":150}",t);Assert(TelemetryValues.Render("throttle 1, %",0,numeric,f,false)=="100"&&TelemetryValues.Render("IAS, km/h",0,numeric,f,false)=="540","raw string and reciprocal units");
            Assert(FluidScale.Number("~12:34")==754&&FluidScale.Min("AoA, deg")<0,"scale units");double now=0;var motion=new FluidScale(()=>now);Assert(motion.Step("test",0,true)==0,"initial scale");Assert(motion.Step("test",1,true)==0&&motion.Active,"start easing");now=.23;double mid=motion.Step("test",1,true);Assert(mid>.45&&mid<.55,"mid easing");now=.5;Assert(motion.Step("test",1,true)==1&&!motion.Active,"finish easing");Assert(motion.Step("test",.3,false)==.3,"instant mode");motion.Forget("test");Assert(motion.Step("test",.7,true)==.7,"missing reset");
            using(var h=AssetLibrary.Embedded(false))using(var cockpit=AssetLibrary.Embedded(true)){
#if PUBLIC_BETA
                Assert(h==null&&cockpit==null,"public build excludes unverified visuals");
#else
                Assert(h!=null&&h.Width==940&&cockpit!=null&&cockpit.Width==1920,"embedded backgrounds");
#endif
            }
            File.WriteAllText(dest+".slow","Synthetic 100% quantized 0.42 kg/s: max error after 50 s = "+slowError.ToString("F3",CultureInfo.InvariantCulture)+" seconds");
            var snapshot=FlightSample.Parse("{\"valid\":true,\"IAS, km/h\":540,\"TAS, km/h\":610,\"H, m\":1820,\"Ny\":-1.2,\"Vy, m/s\":18.4,\"AoA, deg\":3.6,\"AoS, deg\":-2,\"M\":0.82,\"Mfuel, kg\":3600,\"Mfuel0, kg\":6000,\"Wx, deg/s\":3}",t);
            foreach(string id in FlightFrame.Fields)Assert(TelemetryValues.Render(id,2,snapshot,f,false)!="—","raw "+id);
            Assert(TelemetryValues.Render("Fuel remaining, %",0,snapshot,f,false)=="60","fuel ratio");Assert(TelemetryValues.Render("IAS, m/s",0,snapshot,f,false)=="150","velocity conversion");Assert(TelemetryValues.Render("RPM 1",0,snapshot,f,false)=="—","missing RPM");
            Assert(TelemetryValues.Render("Critical G, %",0,snapshot,f,false)=="—","critical limit not fabricated");
            Assert(TelemetryValues.Render("Fuel, m:s",0,FlightSample.Offline(),f,false)=="—","invalid fuel display");
            File.WriteAllLines(dest,report);File.WriteAllText(dest+".summary","max_step_s="+maxJump.ToString("F3",CultureInfo.InvariantCulture)+"; max_error_s="+maxError.ToString("F3",CultureInfo.InvariantCulture));
        }
        public static void Http(string endpoint)
        {
            var f=new FlightApi(new Uri(endpoint)).ReadFrame(true);Assert(f.MapValid==true&&f.MissionStatus=="running","mission/map status");
            Assert(f.State.Valid&&f.State.Get("IAS, km/h")==300,"state");
            Assert(f.Aircraft=="test-plane"&&f.Generation==42,"metadata");
            Assert(f.X==0.25&&f.Y==0.45&&!String.IsNullOrEmpty(f.MapId),"position, map");
        }
    }
}
