using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Web.Script.Serialization;

namespace BiasHudStudio
{
    sealed class FlightSample
    {
        public readonly bool Connected, Valid;
        public readonly Dictionary<string,double> Values;
        public readonly DateTime Timestamp;
        public FlightSample(bool connected, bool valid, Dictionary<string,double> values, DateTime timestamp)
        { Connected=connected; Valid=valid; Values=values; Timestamp=timestamp; }
        public static FlightSample Offline(){return new FlightSample(false,false,new Dictionary<string,double>(),DateTime.UtcNow);}
        public static FlightSample Parse(string json,DateTime timestamp)
        {
            var data=new JavaScriptSerializer{MaxJsonLength=65536}.DeserializeObject(json) as Dictionary<string,object>;
            if(data==null)throw new FormatException("Unexpected state");
            object flag;bool valid=data.TryGetValue("valid",out flag)&&flag is bool&&(bool)flag;
            var values=new Dictionary<string,double>(StringComparer.OrdinalIgnoreCase);
            if(valid)foreach(var pair in data)
            {
                if(pair.Value is bool||pair.Value==null)continue;
                double n; if(Double.TryParse(Convert.ToString(pair.Value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!Double.IsNaN(n)&&!Double.IsInfinity(n))values[pair.Key.Trim()]=n;
            }
            return new FlightSample(true,valid,values,timestamp);
        }
        public static FlightSample Fetch(){return Fetch(new Uri("http://127.0.0.1:8111/state"));}
        internal static FlightSample Fetch(Uri endpoint)
        {
            try
            {
                if(!endpoint.IsLoopback||endpoint.Scheme!="http")return Offline();
                var req=(HttpWebRequest)WebRequest.Create(endpoint);
                req.Timeout=600;req.ReadWriteTimeout=600;req.Proxy=null;req.AllowAutoRedirect=false;
                using(var response=(HttpWebResponse)req.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream()))
                {
                    if(response.StatusCode!=HttpStatusCode.OK)return Offline();
                    var chars=new char[65537];int total=0,n;
                    while(total<chars.Length&&(n=reader.Read(chars,total,chars.Length-total))>0)total+=n;
                    if(total>65536)return Offline();
                    return Parse(new string(chars,0,total),DateTime.UtcNow);
                }
            }
            catch {return Offline();}
        }
        public double? Get(string key){double n;return Valid&&Values.TryGetValue(key,out n)?(double?)n:null;}
    }

    sealed class FuelEstimate
    {
        readonly List<Tuple<DateTime,double>> history=new List<Tuple<DateTime,double>>();
        double? rate,display; DateTime lastChange, lastOutput; double? changedFuel;
        int changeVotes; double? lastThrottle;
        public double? Seconds {get;private set;} public string Status{get;private set;} public double? Rate{get;private set;}
        public void Reset(){history.Clear();rate=display=Rate=Seconds=null;changedFuel=null;changeVotes=0;lastChange=lastOutput=default(DateTime);lastThrottle=null;Status="fuel_waiting";}
        // Least squares over actual timestamps: reduced sensitivity to quantized fuel mass and irregular polling.
        static double Slope(List<Tuple<DateTime,double>> points)
        {
            if(points.Count<2)return 0; double origin=points[0].Item2;DateTime start=points[0].Item1;
            double n=points.Count,sx=0,sy=0,sxx=0,sxy=0;
            foreach(var p in points){double x=(p.Item1-start).TotalSeconds,y=p.Item2-origin;sx+=x;sy+=y;sxx+=x*x;sxy+=x*y;}
            double d=n*sxx-sx*sx;return d>1e-8?-(n*sxy-sx*sy)/d:0;
        }
        public void Update(FlightSample s)
        {
            var fuel=s.Get("Mfuel, kg"); if(!fuel.HasValue||fuel.Value<0){Reset();Status="fuel_missing";return;}
            if(fuel.Value==0){Reset();Status="fuel_zero";return;}
            DateTime now=s.Timestamp;double value=fuel.Value;
            if(history.Count>0){var last=history[history.Count-1];double dt=(now-last.Item1).TotalSeconds;
                if(dt<=0||dt>3||value>last.Item2+Math.Max(1.0,last.Item2*.002))Reset();}
            if(!changedFuel.HasValue||Math.Abs(value-changedFuel.Value)>=.05){lastChange=now;changedFuel=value;}
            // Throttle is optional; the mass derivative still works without it. Ignore minor throttle noise.
            var throttleValues=Enumerable.Range(1,6).Select(i=>s.Get("throttle "+i+", %")).Where(x=>x.HasValue).Select(x=>x.Value).ToArray();var throttle=throttleValues.Length>0?(double?)throttleValues.Average():s.Get("RPM throttle 1, %");
            if(throttle.HasValue){if(lastThrottle.HasValue&&Math.Abs(throttle.Value-lastThrottle.Value)>=8){history.Clear();rate=display=Rate=Seconds=null;changeVotes=0;lastOutput=default(DateTime);lastThrottle=throttle;}else if(!lastThrottle.HasValue)lastThrottle=throttle;}
            else lastThrottle=null;
            history.Add(Tuple.Create(now,value));
            bool lowMode=throttle.HasValue&&throttle.Value<=100.5;
            while(history.Count>1&&(now-history[0].Item1).TotalSeconds>(lowMode?22:12))history.RemoveAt(0);
            double age=(now-history[0].Item1).TotalSeconds;
            if(age<1||history.Count<2||(lowMode&&!rate.HasValue&&age<5&&history[0].Item2-value<3)){Status="fuel_waiting";return;}
            // Do not extrapolate stale estimates indefinitely on engine stop or missing updates.
            if((now-lastChange).TotalSeconds>Math.Max(4,Math.Min(lowMode?20:12,rate.HasValue?2.5/Math.Max(.005,rate.Value):(lowMode?10:4)))){history.Clear();history.Add(Tuple.Create(now,value));rate=display=Rate=Seconds=null;Status="fuel_no_change";return;}
            double measured=Slope(history);
            var recent=history.Where(x=>(now-x.Item1).TotalSeconds<=3.5).ToList();
            double shortAge=(now-recent[0].Item1).TotalSeconds,quick=Slope(recent);
            if(rate.HasValue&&shortAge>=2&&quick>0&&(!lowMode||recent[0].Item2-value>=3)&&Math.Abs(quick-rate.Value)>Math.Max(.1,rate.Value*(lowMode?.35:.25)))changeVotes++;else changeVotes=0;
            bool switched=changeVotes>=2;
            if(switched){history.Clear();history.AddRange(recent);measured=quick;changeVotes=0;}
            if(measured<=.005||history[0].Item2-value<.05){if(!rate.HasValue)Status="fuel_no_change";return;}
            double dtOut=lastOutput==default(DateTime)?1:Math.Max(.001,(now-lastOutput).TotalSeconds);
            if(!rate.HasValue||switched)rate=measured;else rate=rate.Value+(measured-rate.Value)*(1-Math.Exp(-dtOut/4));
            double raw=value/rate.Value;if(raw<0||raw>=86400){Rate=Seconds=null;display=null;Status="fuel_no_change";return;}
            // Countdown at normal rate, only correct a sustained forecast difference outside a deadband.
            if(!display.HasValue||switched)display=raw;else{
                double predicted=Math.Max(0,display.Value-dtOut);
                double error=raw-predicted;
                double cap=lowMode?Math.Max(2,Math.Min(30,Math.Abs(error)*.15)):2;display=Math.Abs(error)<=2?predicted:predicted+Math.Max(-dtOut*cap,Math.Min(dtOut*cap,error*(1-Math.Exp(-dtOut/(lowMode?3:5)))));
            }
            lastOutput=now;Rate=rate;Seconds=display;Status="fuel_estimated";
        }
    }

    static class TelemetryValues
    {
        public static readonly string[] Catalog=FlightFrame.Fields.Concat(new[]{"Mach number","Climb, m/s","Fuel, m:s","Fuel flow, kg/s","Fuel flow, kg/min","Fuel remaining, %","IAS, m/s","TAS, m/s"}).Concat(Enumerable.Range(1,6).Select(i=>"RPM "+i)).Concat(Enumerable.Range(1,6).SelectMany(i=>new[]{"RPM throttle "+i+", %","throttle "+i+", %","oil temp "+i+", C","water temp "+i+", C","power "+i+", hp"})).Distinct().ToArray();
        public static bool Supported(string id){return Catalog.Contains(id);}
        public static string DisplayName(string id){
            foreach(string prefix in new[]{"RPM throttle ","throttle ","oil temp ","water temp ","power ","RPM "})
                if(id.StartsWith(prefix,StringComparison.Ordinal)){string suffix=id.Substring(prefix.Length);return L.T(prefix.Trim())+" "+suffix;}
            return L.T(id);
        }
        public static string Availability(string id,FlightSample sample,FuelEstimate fuel){
            if(!Supported(id)||id=="Critical G, %")return "Not supported";
            if(!sample.Valid)return "Waiting for telemetry";
            var value=Render(id,3,sample,fuel,false);
            if(value!="—")return "Live data";
            if((id=="Fuel, m:s"||id.StartsWith("Fuel flow,"))&&sample.Get("Mfuel, kg").HasValue)return "Calculating";
            return "Not reported";
        }
        public static string Explanation(string id,string status){
            if(id=="Critical G, %")return "Verified aircraft limit required";
            if(id=="Fuel remaining, %"&&status!="Live data")return "Fuel percentage requires current and initial mass";
            if(status=="Calculating")return "Waiting for measurable fuel consumption";
            if(status=="Waiting for telemetry")return "Connect to a flight to check live availability";
            if(status=="Live data")return "Value reported or calculated from observed data";
            return "No reliable value for this indicator";
        }
        public static bool ShouldDraw(Config c,string id,string value,bool example){
            return example||value!="—"||(c.Int("Settings","bias_adaptive",1)==0&&c.Int(id,"hide_if_unavailable",0)==0);
        }
        public static string Render(string id,int precision,FlightSample sample,FuelEstimate fuel,bool demo)
        {
            precision=Math.Max(0,Math.Min(6,precision));if(!Supported(id))return "—";
            if(demo)
            {
                if(id=="Fuel, m:s")return "~12:34";
                if(id=="Fuel flow, kg/min")return 288.0.ToString("F"+precision,CultureInfo.CurrentCulture);
                if(id=="IAS, m/s"||id=="TAS, m/s")return ((id=="IAS, m/s"?540.0:610.0)/3.6).ToString("F"+precision,CultureInfo.CurrentCulture);
                if(id.StartsWith("throttle ")||id.StartsWith("RPM throttle "))return 100.0.ToString("F"+precision,CultureInfo.CurrentCulture);if(id.StartsWith("oil temp "))return 69.0.ToString("F"+precision,CultureInfo.CurrentCulture);if(id.StartsWith("water temp "))return 85.0.ToString("F"+precision,CultureInfo.CurrentCulture);if(id.StartsWith("power "))return 1200.0.ToString("F"+precision,CultureInfo.CurrentCulture);if(id.StartsWith("RPM "))return 2500.0.ToString("F"+precision,CultureInfo.CurrentCulture);
                if(id=="Fuel flow, kg/s")return 4.8.ToString("F"+precision,CultureInfo.CurrentCulture);
                if(id=="Fuel remaining, %")return 60.0.ToString("F"+precision,CultureInfo.CurrentCulture);
                double v=id=="Mach number"||id=="M"?0.82:id=="Critical G, %"?72:id=="Climb, m/s"||id=="Vy, m/s"?18.4:id=="IAS, km/h"?540:id=="TAS, km/h"?610:id=="H, m"?1820:id=="Ny"?1.2:id=="Mfuel, kg"?3600:id=="Mfuel0, kg"?6000:3.6;
                return v.ToString("F"+precision,CultureInfo.CurrentCulture);
            }
            if(!sample.Valid)return "—";
            if(id=="Fuel, m:s")
            {
                if(sample.Get("Mfuel, kg")==0)return "0:00";if(!fuel.Seconds.HasValue)return "—";
                int sec=(int)fuel.Seconds.Value;return "~"+(sec/60)+":"+(sec%60).ToString("00");
            }
            if(id=="Fuel flow, kg/s"||id=="Fuel flow, kg/min")return fuel.Rate.HasValue?(fuel.Rate.Value*(id=="Fuel flow, kg/min"?60:1)).ToString("F"+precision,CultureInfo.CurrentCulture):"—";
            if(id=="Fuel remaining, %"){var m=sample.Get("Mfuel, kg");var initial=sample.Get("Mfuel0, kg");return m.HasValue&&initial.HasValue&&m>=0&&initial>0?(100*m.Value/initial.Value).ToString("F"+precision,CultureInfo.CurrentCulture):"—";}
            string key=id=="Mach number"?"M":id=="Climb, m/s"?"Vy, m/s":id;
            // Critical G requires a verified aircraft limit, not a raw flight-state field.
            if(id=="Critical G, %")return "—";
            double? value=sample.Get(key)??sample.Get(id);if(!value.HasValue&&(id=="IAS, km/h"||id=="TAS, km/h")){var ms=sample.Get(id.Replace("km/h","m/s"));if(ms.HasValue)value=ms.Value*3.6;}if(!value.HasValue&&(id=="IAS, m/s"||id=="TAS, m/s")){var kmh=sample.Get(id.Replace("m/s","km/h"));if(kmh.HasValue)value=kmh.Value/3.6;}
            return value.HasValue?value.Value.ToString("F"+precision,CultureInfo.CurrentCulture):"—";
        }
    }
}
