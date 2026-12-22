using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace BiasHudStudio {
    // Display-only interpolation. It never writes to the sample, fuel estimator or recording.
    sealed class DisplayMotion {
        sealed class Track { public double From, Target, Start, Duration; }
        readonly Dictionary<string,Track> tracks=new Dictionary<string,Track>();
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly Func<double> now;
        public DisplayMotion(Func<double> testClock=null){now=testClock??(()=>clock.Elapsed.TotalSeconds);}
        static double At(Track m,double t){double f=Math.Max(0,Math.Min(1,(t-m.Start)/m.Duration));return m.From+(m.Target-m.From)*f;}
        public bool Active {get{double t=now();return tracks.Values.Any(m=>t-m.Start<m.Duration&&Math.Abs(m.From-m.Target)>1e-8);}}
        public void Clear(){tracks.Clear();}
        public void Forget(string key){tracks.Remove(key);}
        public double Step(string key,double target,bool smooth,double duration=.13){
            double t=now();Track m;
            if(!tracks.TryGetValue(key,out m)||!smooth||Double.IsNaN(target)||Double.IsInfinity(target)){
                tracks[key]=new Track{From=target,Target=target,Start=t-1,Duration=.13};return target;
            }
            if(Math.Abs(m.Target-target)>1e-8){
                m.From=At(m,t);m.Target=target;m.Start=t;m.Duration=Math.Max(.04,Math.Min(.4,duration));
            }
            return At(m,t);
        }
        public string Render(Config c,string id,int precision,FlightSample sample,FuelEstimate fuel,bool demo){
            if(!demo&&(id=="Fuel, m:s"||id.StartsWith("Fuel flow,"))&&!sample.Get("Mfuel, kg").HasValue){Forget(id);return "—";}
            string raw=TelemetryValues.Render(id,6,sample,fuel,demo);
            var value=FluidScale.Number(raw);
            if(!value.HasValue){Forget(id);return raw;}
            bool smooth=!demo&&c.Int("Settings","bias_smooth_values",1)!=0;
            if(id=="Fuel, m:s"){
                if(!demo&&sample.Get("Mfuel, kg")==0){Forget(id);return "0:00";}
                double target=demo?value.Value:fuel.Seconds??value.Value;
                double seconds=Step(id,target,smooth,.30);
                int whole=(int)Math.Max(0,seconds);
                return (raw.StartsWith("~")?"~":"")+(whole/60)+":"+(whole%60).ToString("00",CultureInfo.InvariantCulture);
            }
            double duration=Math.Max(.04,Math.Min(.4,c.Num("Settings","bias_smoothing_seconds",.13f)));
            double n=Step(id,value.Value,smooth,duration);
            return n.ToString("F"+Math.Max(0,Math.Min(6,precision)),CultureInfo.CurrentCulture);
        }
        public static void Test(){
            if(L.ChooseLanguage("ru-UA")!="ru-RU"||L.ChooseLanguage("en-GB")!="en-US"||L.ChooseLanguage("fi-FI")!="en-US")throw new Exception("locale fallback");
            double t=0;var m=new DisplayMotion(()=>t);
            if(m.Step("x",100,true)!=100||m.Step("x",200,true)!=100||!m.Active)throw new Exception("display start");
            t=.065;double v=m.Step("x",200,true);if(Math.Abs(v-150)>1e-5)throw new Exception("display midpoint");
            double retarget=m.Step("x",50,true);if(Math.Abs(retarget-v)>1e-5)throw new Exception("display continuity");
            t=.30;if(m.Step("x",50,true)!=50||m.Active)throw new Exception("display completion");
            m.Forget("x");if(m.Step("x",99,true)!=99||m.Step("x",80,false)!=80)throw new Exception("display reset");
            var c=new Config(System.Text.Encoding.UTF8.GetBytes("[Settings]\n"));var f=new FuelEstimate();
            var s=FlightSample.Parse("{\"valid\":true,\"M\":0.83,\"Ny\":-1.1,\"Mfuel, kg\":0}",DateTime.UtcNow);
            if(m.Render(c,"Mach number",2,s,f,false)!=.83.ToString("F2")||m.Render(c,"Fuel, m:s",1,s,f,false)!="0:00")throw new Exception("display units");
            if(FluidScale.Number(m.Render(c,"Mach number",2,FlightSample.Offline(),f,false)).HasValue)throw new Exception("stale value");
        }
    }
}

