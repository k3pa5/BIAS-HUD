using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Linq;
namespace BiasHudStudio {
    sealed class FluidScale {
        sealed class Motion {public double From,To,Start;}
        readonly Dictionary<string,Motion> tracks=new Dictionary<string,Motion>();
        readonly Stopwatch clock=Stopwatch.StartNew();
        const double Duration=.46;
        readonly Func<double> time;public FluidScale(Func<double> testClock=null){time=testClock??(()=>clock.Elapsed.TotalSeconds);}
        static double Clamp(double x){return Math.Max(0,Math.Min(1,x));}
        static double At(Motion m,double t){double f=Clamp((t-m.Start)/Duration);return m.From+(m.To-m.From)*(f*f*(3-2*f));}
        public bool Active {get{double t=time();return tracks.Values.Any(m=>t-m.Start<Duration&&Math.Abs(m.From-m.To)>.0005);}}
        public double Step(string key,double target,bool smooth){double t=time();Motion m;
            if(!tracks.TryGetValue(key,out m)||!smooth){tracks[key]=new Motion{From=target,To=target,Start=t-Duration};return target;}
            if(Math.Abs(m.To-target)>.000001){m.From=At(m,t);m.To=target;m.Start=t;}return At(m,t);}
        public void Forget(string key){tracks.Remove(key);}
        public static string Orientation(Config c,string id){string v=c.Get(id,"bias_bar_direction","auto");if(v=="horizontal"||v=="vertical"||v=="dual")return v;
            if(id=="AoA, deg"||id=="AoS, deg")return "dual";if(id=="Ny"||id=="H, m"||id=="Vy, m/s"||id=="Climb, m/s"||id=="Wx, deg/s")return "vertical";return "horizontal";}
        public static float Min(string id){return id=="AoA, deg"||id=="AoS, deg"?-30:id=="Vy, m/s"||id=="Climb, m/s"?-100:id=="Ny"?-5:id=="Wx, deg/s"?-180:0;}
        public static float Max(string id){if(id=="AoA, deg"||id=="AoS, deg")return 30;if(id=="Ny")return 10;if(id=="H, m")return 15000;if(id=="Vy, m/s"||id=="Climb, m/s")return 100;if(id=="Wx, deg/s")return 180;if(id=="M"||id=="Mach number")return 2.5f;if(id.Contains("km/h"))return 1800;if(id.Contains("IAS, m/s")||id.Contains("TAS, m/s"))return 500;if(id=="Fuel, m:s")return 3600;if(id.Contains("Mfuel"))return 10000;if(id.StartsWith("RPM ")&&!id.Contains("%"))return 12000;if(id=="Fuel flow, kg/s")return 20;if(id=="Fuel flow, kg/min")return 1200;if(id.StartsWith("throttle "))return 110;if(id.EndsWith(", C"))return 1000;if(id.EndsWith(", hp"))return 3000;if(id.Contains("%"))return 100;return 100;}
        public static double? Number(string value){double n;if(Double.TryParse(value,NumberStyles.Float,CultureInfo.CurrentCulture,out n)&&!Double.IsNaN(n)&&!Double.IsInfinity(n))return n;var parts=value.TrimStart('~').Split(':');int m,s;if(parts.Length==2&&Int32.TryParse(parts[0],out m)&&Int32.TryParse(parts[1],out s)&&m>=0&&s>=0&&s<60)return m*60.0+s;return null;}
        static Color BarColor(Config c,string id){string v=c.Get(id,"bias_bar_color","teal");return v=="blue"?Color.FromArgb(95,165,255):v=="amber"?Color.FromArgb(247,181,70):v=="white"?Color.FromArgb(230,239,244):Color.FromArgb(74,226,194);}
        public static void Draw(Graphics g,Config c,string id,string text,RectangleF r,float px,FluidScale motion){
            if(c.Int(id,"bias_bar",0)==0){if(motion!=null)motion.Forget(id);return;}double? value=Number(text);
            float lo=c.Num(id,"bias_bar_min",Min(id)),hi=c.Num(id,"bias_bar_max",Max(id));if(hi<=lo||!value.HasValue){if(motion!=null)motion.Forget(id);return;}
            double norm=Clamp((value.Value-lo)/(hi-lo)),zero=lo<0&&hi>0?Clamp(-lo/(hi-lo)):0;
            if(motion!=null)norm=motion.Step(id,norm,c.Int(id,"bias_bar_smooth",1)!=0);
            string orientation=Orientation(c,id);float t=Math.Max(2,px*.13f),margin=Math.Max(3,px*.35f);Color color=BarColor(c,id),track=Color.FromArgb(64,84,95);
            if(orientation=="horizontal"){var b=new RectangleF(r.X+margin,r.Bottom-margin-t,Math.Max(1,r.Width-2*margin),t);Track(g,b,norm,zero,false,color,track);}
            else {var b=new RectangleF(r.Right-margin-t,r.Y+margin,t,Math.Max(1,r.Height-2*margin));Track(g,b,norm,zero,true,color,track);if(orientation=="dual"){b.X=r.X+margin;Track(g,b,norm,zero,true,color,track);}}
        }
        static void Track(Graphics g,RectangleF r,double v,double zero,bool vertical,Color color,Color track){
            using(var b=new SolidBrush(track))g.FillRectangle(b,r);
            float a=(float)Math.Min(v,zero),z=(float)Math.Max(v,zero);
            using(var b=new SolidBrush(color)){if(vertical)g.FillRectangle(b,r.X,r.Bottom-r.Height*z,r.Width,Math.Max(0,r.Height*(z-a)));else g.FillRectangle(b,r.X+r.Width*a,r.Y,Math.Max(0,r.Width*(z-a)),r.Height);}
            if(zero>0&&zero<1)using(var p=new Pen(Color.FromArgb(232,240,244),1)){if(vertical){float y=r.Bottom-(float)zero*r.Height;g.DrawLine(p,r.X-1,y,r.Right+1,y);}else{float x=r.X+(float)zero*r.Width;g.DrawLine(p,x,r.Y-1,x,r.Bottom+1);}}
        }
    }
}
