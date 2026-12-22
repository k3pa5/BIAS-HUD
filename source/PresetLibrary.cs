using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BiasHudStudio {
    static class PresetLibrary {
        static readonly string[] Keys={"essential","competitive","pilot","engineering","avionics-green","avionics-amber","avionics-white","diagnostics"};
        static readonly string[] Names={"Essential","Competitive","Pilot","Engineering","Avionics Green","Avionics Amber","Avionics White","Diagnostics: all indicators"};
        static readonly string[] Summaries={"Speed, altitude, estimated fuel","Speed, Mach, estimated fuel, G, AoA","Flight instruments and estimated fuel","Flight and available engine indicators","Flight instruments and estimated fuel","Flight instruments and estimated fuel","Flight instruments and estimated fuel","All fields for testing"};
        public static Config Create(string key){
            if(key.StartsWith("avionics-")){var av=Create("pilot");av.Set("Settings","bias_hud_style","avionics");av.Set("Settings","bias_avionics_color",key.Substring(9));av.Set("Ny","bias_bar_direction","radial");string fuel="Fuel remaining, %";av.SetIndicators(av.Indicators().Concat(new[]{fuel}).ToList());av.Set(fuel,"group_id",av.Get("Fuel, m:s","group_id","2"));av.Set(fuel,"in_osd","1");av.Set(fuel,"in_log","1");av.Set(fuel,"precision","0");av.Set(fuel,"bias_bar","1");return av;}
            var c=new Config(Encoding.UTF8.GetBytes("[Settings]\n"));
            foreach(var kv in new[]{"screen_width=1920","screen_height=1080","bias_hud_style=glass","bias_hud_opacity=0.85","bias_adaptive=1","colors=FFFFFFFF|A8FFFFFF","name_color=1","value_color=0","units_color=1"}){int k=kv.IndexOf('=');c.Set("Settings",kv.Substring(0,k),kv.Substring(k+1));}
            var ids=new List<string>();int idx=0;
            Action<int,int,string,string[]> add=(x,y,scale,items)=>{
                string gr="Group"+idx;c.Set(gr,"name","Group "+(idx+1));c.Set(gr,"osd_x",x.ToString());c.Set(gr,"osd_y",y.ToString());c.Set(gr,"osd_font_scale",scale);c.Set(gr,"num_columns","1");c.Set(gr,"value_gap","7");
                foreach(string id in items){ids.Add(id);c.Set(id,"group_id",idx.ToString());c.Set(id,"in_osd","1");c.Set(id,"in_log","1");c.Set(id,"precision",id=="Mach number"?"2":id=="Ny"||id=="AoA, deg"||id=="Climb, m/s"||id.StartsWith("Fuel flow")?"1":"0");c.Set(id,"bias_bar",id=="Fuel, m:s"||id=="Ny"||id=="AoA, deg"||id.StartsWith("throttle ")?"1":"0");}
                idx++;
            };
            if(key=="diagnostics"){
                c.Set("Settings","bias_adaptive","0");c.Set("Settings","bias_safe_zones","0");
                var all=TelemetryValues.Catalog.Concat(new[]{"Critical G, %"}).Distinct().ToArray();
                for(int i=0;i<all.Length;i++){int col=i/11,row=i%11;add(355+col*295,235+row*53,".60",new[]{all[i]});c.Set(all[i],"hide_if_unavailable","0");}
            }else if(key=="essential"){
                add(530,115,"1.05",new[]{"IAS, km/h"});add(1340,115,"1.05",new[]{"H, m"});add(65,875,"1.05",new[]{"Fuel, m:s"});
            }else if(key=="competitive"){
                add(530,115,"1.05",new[]{"IAS, km/h","Mach number"});add(1340,115,"1.05",new[]{"Ny","AoA, deg"});add(65,875,"1.05",new[]{"Fuel, m:s"});
            }else if(key=="pilot"){
                add(530,115,".95",new[]{"IAS, km/h","Mach number","H, m"});add(1340,115,".95",new[]{"Ny","AoA, deg","Climb, m/s"});add(65,875,".95",new[]{"Fuel, m:s"});
            }else if(key=="engineering"){
                add(65,55,"1.02",new[]{"IAS, km/h","H, m","Fuel, m:s","Mfuel, kg","Fuel flow, kg/s","Fuel remaining, %"});
                for(int i=1;i<=6;i++){int n=i;add(1290+(i%2==0?285:0),35+((i-1)/2)*350,".65",new[]{"RPM "+n,"throttle "+n+", %","oil temp "+n+", C","water temp "+n+", C","power "+n+", hp","RPM throttle "+n+", %"});}
            }else throw new ArgumentException("Unknown preset");
            c.SetIndicators(ids);return c;
        }
        static Bitmap Preview(string key,Func<string,string> label){
            var c=Create(key);var bitmap=new Bitmap(440,248);
            using(var g=Graphics.FromImage(bitmap)){g.SmoothingMode=SmoothingMode.AntiAlias;using(var im=AssetLibrary.Embedded(true)){if(im!=null)g.DrawImage(im,0,0,440,248);else g.Clear(Color.FromArgb(22,39,50));}
                using(var dark=new SolidBrush(Color.FromArgb(100,10,16,24)))g.FillRectangle(dark,0,0,440,248);
                float scale=440f/1920;var sample=FlightSample.Offline();var fuel=new FuelEstimate();
                foreach(string group in c.Groups()){
                    var entries=c.Indicators().Where(id=>"Group"+c.Get(id,"group_id","0")==group).Where(id=>key!="engineering"||!Enumerable.Range(3,4).Any(n=>id.EndsWith(" "+n)||id.Contains(" "+n+", "))).Select(id=>Tuple.Create(id,TelemetryValues.Render(id,c.Int(id,"precision",1),sample,fuel,true))).ToList();
                    if(entries.Count==0)continue;
                    GlassWidgets.Draw(g,c,group,entries,c.Int(group,"osd_x",0)*scale,c.Int(group,"osd_y",0)*scale,scale,label,false,false,null,new Dictionary<string,RectangleF>(),false);
                }
                using(var f=new Font("Segoe UI",8,FontStyle.Bold))using(var b=new SolidBrush(Color.White))g.DrawString(L.T("Demo"),f,b,185,225);
            }
            return bitmap;
        }
        public static string Choose(Form owner,Func<string,string> label){
            string choice=null;
            using(var dialog=AppTheme.Dialog(new Form{Text=L.T("Preset gallery"),Size=new Size(940,720),MinimumSize=new Size(680,600),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(15,23,31),ForeColor=Color.White})){
                var table=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=4,Padding=new Padding(8),AutoScroll=true};
                for(int i=0;i<2;i++)table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));for(int i=0;i<4;i++)table.RowStyles.Add(new RowStyle(SizeType.Absolute,305));
                var images=new List<Bitmap>();
                for(int i=0;i<Keys.Length;i++){
                    string key=Keys[i];var bmp=Preview(key,label);images.Add(bmp);
                    var cell=new Panel{Dock=DockStyle.Fill,Padding=new Padding(10),Margin=new Padding(7),BackColor=Color.FromArgb(25,36,46)};
                    var title=new Label{Dock=DockStyle.Top,Height=29,Text=L.T(Names[i]),Font=new Font("Segoe UI Semibold",13),ForeColor=Color.FromArgb(74,226,194)};
                    var summary=new Label{Dock=DockStyle.Bottom,Height=36,Text=L.T(Summaries[i]),ForeColor=Color.Gainsboro};
                    var pick=new ModernButton{Dock=DockStyle.Bottom,Height=34,Text=L.T("Create profile"),BackColor=Color.FromArgb(49,153,132),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
                    pick.Click+=(a,b)=>{choice=key;dialog.DialogResult=DialogResult.OK;dialog.Close();};
                    var pic=new PictureBox{Dock=DockStyle.Fill,Image=bmp,SizeMode=PictureBoxSizeMode.Zoom};
                    cell.Controls.Add(pic);cell.Controls.Add(summary);cell.Controls.Add(pick);cell.Controls.Add(title);table.Controls.Add(cell,i%2,i/2);
                }
                dialog.Controls.Add(table);try{dialog.ShowDialog(owner);}finally{foreach(var bmp in images)bmp.Dispose();}
            }
            return choice;
        }
        public static void Test(string dir){
            Directory.CreateDirectory(dir);var fuel=new FuelEstimate();
            var sample=FlightSample.Parse("{\"valid\":true,\"RPM 1\":13628,\"RPM 2\":13628,\"power 1, hp\":0,\"Mfuel, kg\":2000,\"IAS, m/s\":300}",DateTime.UtcNow);
            foreach(var key in Keys){var c=Create(key);if(c.Indicators().Count!=c.Indicators().Distinct().Count()||(key!="diagnostics"&&!c.Indicators().All(TelemetryValues.Supported)))throw new Exception("Preset ids");
                string file=Path.Combine(dir,key+".cfg");File.WriteAllBytes(file,c.Bytes());if(!new Config(file).Indicators().SequenceEqual(c.Indicators()))throw new Exception("Preset roundtrip");
                using(var bmp=Preview(key,Studio.NameOf))bmp.Save(Path.Combine(dir,key+".png"));
            }
            var cfg=Create("engineering");
            if(TelemetryValues.Availability("RPM 1",sample,fuel)!="Live data"||TelemetryValues.Availability("RPM 3",sample,fuel)!="Not reported"||TelemetryValues.Availability("Fuel remaining, %",sample,fuel)!="Not reported"||TelemetryValues.Availability("Critical G, %",sample,fuel)!="Not supported"||TelemetryValues.Availability("Fuel, m:s",sample,fuel)!="Calculating"||TelemetryValues.Availability("IAS, km/h",sample,fuel)!="Live data"||TelemetryValues.Availability("power 1, hp",sample,fuel)!="Live data")throw new Exception("Availability");
            if(TelemetryValues.ShouldDraw(cfg,"RPM 3","—",false)||!TelemetryValues.ShouldDraw(cfg,"RPM 3","—",true)||!TelemetryValues.ShouldDraw(cfg,"power 1, hp","0",false))throw new Exception("Adaptive layout");
            cfg.Set("Settings","bias_adaptive","0");if(!TelemetryValues.ShouldDraw(cfg,"RPM 3","—",false))throw new Exception("Adaptive toggle");
            var old=Path.Combine(dir,"old");var dest=Path.Combine(dir,"new");Directory.CreateDirectory(old);var original=Create("pilot").Bytes();File.WriteAllBytes(Path.Combine(old,"old.cfg"),original);Studio.MigrateProfiles(old,dest);Studio.MigrateProfiles(old,dest);if(Directory.GetFiles(dest).Length!=1||!File.ReadAllBytes(Path.Combine(dest,"old.cfg")).SequenceEqual(original)||!File.ReadAllBytes(Path.Combine(old,"old.cfg")).SequenceEqual(original))throw new Exception("Migration");
        }
    }
}

