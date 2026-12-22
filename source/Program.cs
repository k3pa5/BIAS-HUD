using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BiasHudStudio
{
    static class Program
    {
        [STAThread] static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch {}
            L.Initialize();
            if(args.Length>1&&args[0]=="--avionics-plus"){
                L.Set("en-US");Directory.CreateDirectory(args[1]);var c=PresetLibrary.Create("pilot");c.Set("Settings","bias_hud_style","avionics");
                c.Set("Group0","osd_x","420");c.Set("Group0","osd_y","140");c.Set("Group1","osd_x","1240");c.Set("Group1","osd_y","140");c.Set("Group2","osd_x","420");c.Set("Group2","osd_y","840");
                foreach(var id in c.Indicators())c.Set(id,"bias_bar","1");c.Set("Ny","bias_bar_direction","radial");if(args.Length>2)c.Set("Settings","bias_avionics_color",args[2]);
                using(var w=new HudWindow(()=>c,()=>FlightSample.Offline(),()=>true,new FuelEstimate(),x=>L.T(x),z=>{},Screen.PrimaryScreen))w.RenderAvionicsPreview(Path.Combine(args[1],"BIAS-Avionics-HUD.png"));
                AnalyticsUi.PreviewPlot(Path.Combine(args[1],"BIAS-Flight-Graphs.png"));File.WriteAllBytes(Path.Combine(args[1],"BIAS-Avionics.cfg"),c.Bytes());return;
            }
            if(args.Length>0&&args[0]=="--hud-test"){Application.EnableVisualStyles();var cfg=new Config(args[1]);Config result=null;using(var w=new HudWindow(()=>cfg,()=>FlightSample.Offline(),()=>true,new FuelEstimate(),x=>x,c=>result=c,Screen.PrimaryScreen)){w.TestLayout(args[2]);}if(result==null||result.Num(result.Groups()[0],"osd_font_scale",1)<=cfg.Num(cfg.Groups()[0],"osd_font_scale",1))throw new Exception("HUD apply");return;}
            if(args.Length>0&&args[0]=="--ota-test"){Ota.Test();return;}if(args.Length==5&&args[0]=="--ota-manifest-test"){var c=Json.Read<OtaConfig>(File.ReadAllText(args[1]));var m=Ota.Verify(c,File.ReadAllBytes(args[2]),new Version("0.0.0.0"));var p=Ota.Stage(m,File.ReadAllBytes(args[3]),args[4]);if(!File.Exists(p))throw new Exception("Staging failed");return;} if(args.Length>0&&args[0]=="--hud-styles-test"){Directory.CreateDirectory(args[2]);foreach(var style in new[]{"classic","minimal","glass","avionics"}){var c=new Config(args[1]);c.Set("Settings","bias_hud_style",style);using(var w=new HudWindow(()=>c,()=>FlightSample.Offline(),()=>true,new FuelEstimate(),x=>x,z=>{},Screen.PrimaryScreen))w.RenderDemo(Path.Combine(args[2],style+".png"));}return;}if(args.Length>0&&args[0]=="--flight-test"){FlightTests.Run(args[1]);return;}
            if(args.Length>0&&args[0]=="--flight-http-test"){FlightTests.Http(args[1]);return;}
            if(args.Length>3&&(args[0]=="--ui-test"||args[0]=="--pages-test"||args[0]=="--compact-pages-test"))L.Set(args[3]);
            if(args.Length>1&&args[0]=="--tray-test"){Application.EnableVisualStyles();using(var f=new Studio(args[1]))f.TestTray();return;}
            if(args.Length>0&&args[0]=="--motion-test"){DisplayMotion.Test();return;}
            if(args.Length>1&&args[0]=="--preset-suite"){PresetLibrary.Test(args[1]);return;}
            if(args.Length>1&&args[0]=="--preset-test"){var c=Studio.GlassPreset();if(c.Groups().Count!=4||c.Indicators().Count!=4)throw new Exception("Glass preset");File.WriteAllBytes(args[1],c.Bytes());return;}
            if (args.Length > 0 && args[0] == "--test") { Test(args[1]); return; }
            if (args.Length > 0 && args[0] == "--http-test") { var s=FlightSample.Fetch(new Uri(args[1])); if(!s.Valid||s.Get("M")!=0.76)Environment.Exit(1);return; }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length>0&&(args[0]=="--pages-test"||args[0]=="--compact-pages-test")){using(var form=new Studio(args[1])){if(args[0]=="--compact-pages-test")form.Size=form.MinimumSize;form.ShowInTaskbar=false;form.StartPosition=FormStartPosition.Manual;form.Location=new Point(-16000,-16000);form.Show();Application.DoEvents();form.TestPages(args[2]);}return;}
            if (args.Length > 0 && args[0] == "--ui-test") { using(var form=new Studio(args[1])) { form.ShowInTaskbar=false; form.StartPosition=FormStartPosition.Manual; form.Location=new Point(-16000,-16000); form.Show(); Application.DoEvents(); form.PerformLayout(); using(var bmp=new Bitmap(form.Width,form.Height)) { form.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height)); bmp.Save(args[2]); } form.TestEditing(); } return; }
            bool instanceOwner;using(var mutex=new System.Threading.Mutex(true,@"Local\BIAS-HUD-Desktop",out instanceOwner)){
                if(!instanceOwner){MessageBox.Show(L.T("BIAS HUD already running"),"BIAS HUD",MessageBoxButtons.OK,MessageBoxIcon.Information);return;}
                try{Application.Run(new Studio());}finally{mutex.ReleaseMutex();}
            }
        }
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        static void Test(string path)
        {
            var c = new Config(path);
            if (!c.Bytes().SequenceEqual(File.ReadAllBytes(path))) throw new Exception("round trip");
            string g = c.Groups().First(), i = c.Indicators().First();
            c.Set(g, "osd_x", "713"); c.Set(i, "in_osd", "0");
            var copy = new Config(c.Bytes());
            if (copy.Get(g,"osd_x","") != "713" || copy.Get(i,"in_osd","") != "0") throw new Exception("edit");
            if (copy.Indicators().Count != c.Indicators().Count) throw new Exception("list");
            string next=GroupEditing.Detach(copy,i,500,700);
            if(copy.Get(i,"group_id","")!=next.Substring(5)||copy.Int(next,"osd_x",0)!=500||copy.Get(next,"osd_font_scale","")!=copy.Get(g,"osd_font_scale",""))throw new Exception("detach");
            var sample=FlightSample.Parse("{\"valid\":true,\"M\":0.83,\"AoA, deg\":3.4,\"Vy, m/s\":12.5,\"Mfuel, kg\":500}",DateTime.UtcNow);
            var fuel=new FuelEstimate();
            if(TelemetryValues.Render("Mach number",2,sample,fuel,false)!=0.83.ToString("F2")||TelemetryValues.Render("Climb, m/s",1,sample,fuel,false)!=12.5.ToString("F1")||TelemetryValues.Render("Critical G, %",0,sample,fuel,false)!="—")throw new Exception("telemetry map");
            if(FlightSample.Parse("{\"valid\":false,\"M\":1}",DateTime.UtcNow).Get("M").HasValue)throw new Exception("invalid data");
            var t=DateTime.UtcNow;fuel.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":500}",t));fuel.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":495}",t.AddSeconds(2)));fuel.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":490}",t.AddSeconds(4)));fuel.Update(FlightSample.Parse("{\"valid\":true,\"Mfuel, kg\":485}",t.AddSeconds(6)));
            if(!fuel.Seconds.HasValue||Math.Abs(fuel.Seconds.Value-194)>0.01)throw new Exception("fuel estimate");
            File.WriteAllText(path + ".test-result", "PASS");
        }
    }

    sealed class Config
    {
        readonly List<string> lines;
        readonly Encoding enc;
        readonly byte[] preamble;
        readonly string newline;
        public readonly byte[] Original;
        public Config(string path) : this(File.ReadAllBytes(path)) {}
        public Config(byte[] bytes)
        {
            Original=bytes;
            if(bytes.Length>=3 && bytes[0]==239 && bytes[1]==187 && bytes[2]==191) { enc=new UTF8Encoding(true); preamble=enc.GetPreamble(); }
            else if(bytes.Length>=2 && bytes[0]==255 && bytes[1]==254) {enc=Encoding.Unicode; preamble=enc.GetPreamble();}
            else if(bytes.Length>=2 && bytes[0]==254 && bytes[1]==255) {enc=Encoding.BigEndianUnicode; preamble=enc.GetPreamble();}
            else { preamble=new byte[0]; try { new UTF8Encoding(false,true).GetString(bytes); enc=new UTF8Encoding(false); } catch {enc=Encoding.GetEncoding(1251);} }
            string s=enc.GetString(bytes,preamble.Length,bytes.Length-preamble.Length);
            newline=s.Contains("\r\n")?"\r\n":"\n";
            lines=new List<string>(s.Split(new[]{"\r\n","\n"},StringSplitOptions.None));
        }
        public byte[] Bytes() {return preamble.Concat(enc.GetBytes(String.Join(newline,lines))).ToArray();}
        static string Section(string s) {s=s.Trim(); return s.StartsWith("[") && s.EndsWith("]") ? s.Substring(1,s.Length-2) : null;}
        int Start(string section) {return lines.FindIndex(x=>String.Equals(Section(x),section,StringComparison.OrdinalIgnoreCase));}
        int End(int start) {int i=start+1;while(i<lines.Count && Section(lines[i])==null)i++;return i;}
        int Key(string section,string key)
        {
            int s=Start(section); if(s<0)return -1;
            for(int i=s+1;i<End(s);i++){int eq=lines[i].IndexOf('=');if(eq>=0 && String.Equals(lines[i].Substring(0,eq).Trim(),key,StringComparison.OrdinalIgnoreCase))return i;}
            return -1;
        }
        public string Get(string section,string key,string def)
        {int i=Key(section,key);return i<0?def:lines[i].Substring(lines[i].IndexOf('=')+1);}
        public void Set(string section,string key,string value)
        {
            if(value.IndexOfAny(new[]{'\r','\n'})>=0)throw new ArgumentException(L.T("Недопустимый перевод строки"));
            int i=Key(section,key); if(i>=0){lines[i]=lines[i].Substring(0,lines[i].IndexOf('=')+1)+value;return;}
            int s=Start(section);if(s<0){if(lines.Count>0 && lines[lines.Count-1]=="")lines.Insert(lines.Count-1,"["+section+"]");else lines.Add("["+section+"]");s=Start(section);}
            int end=End(s);while(end>s+1 && lines[end-1]=="")end--;lines.Insert(end,key+"="+value);
        }
        public void RemoveSection(string section){int s=Start(section);if(s>=0)lines.RemoveRange(s,End(s)-s);}
        public void CopySection(string source,string destination)
        {
            int s=Start(source);if(s<0||Start(destination)>=0)throw new ArgumentException("Section");
            var content=lines.GetRange(s,End(s)-s);content[0]="["+destination+"]";
            int pos=lines.Count;while(pos>0&&lines[pos-1]=="")pos--;
            lines.InsertRange(pos,content);
        }
        public List<string> Groups(){return lines.Select(Section).Where(x=>x!=null && Regex.IsMatch(x,@"^Group\d+$",RegexOptions.IgnoreCase)).ToList();}
        public List<string> Indicators(){return Get("Settings","indicators","").Split('|').Where(x=>x.Length>0).ToList();}
        public void SetIndicators(IEnumerable<string> names){Set("Settings","indicators",String.Join("|",names));}
        public int Int(string s,string k,int d){int n;return Int32.TryParse(Get(s,k,""),NumberStyles.Integer,CultureInfo.InvariantCulture,out n)?n:d;}
        public float Num(string s,string k,float d){float n;return Single.TryParse(Get(s,k,""),NumberStyles.Float,CultureInfo.InvariantCulture,out n)&&!Single.IsNaN(n)&&!Single.IsInfinity(n)?n:d;}
    }

    static class GroupEditing
    {
        public static string Detach(Config cfg,string indicator,int x,int y)
        {
            string old="Group"+cfg.Get(indicator,"group_id","0");
            int n=0;while(cfg.Groups().Contains("Group"+n))n++;string g="Group"+n;
            cfg.CopySection(old,g);cfg.Set(g,"name",indicator);cfg.Set(g,"show_name","0");
            cfg.Set(g,"num_columns","1");cfg.Set(g,"osd_x",x.ToString(CultureInfo.InvariantCulture));cfg.Set(g,"osd_y",y.ToString(CultureInfo.InvariantCulture));
            cfg.Set(indicator,"group_id",n.ToString(CultureInfo.InvariantCulture));return g;
        }
    }

    sealed partial class Studio : Form
    {
        static readonly Color Bg=Color.FromArgb(15,20,27), PanelBg=Color.FromArgb(24,33,43), Field=Color.FromArgb(37,49,62), Ink=Color.FromArgb(237,242,248), Muted=Color.FromArgb(160,177,192), Accent=Color.FromArgb(60,213,183);
        static readonly Dictionary<string,string> Labels=new Dictionary<string,string>{{"AoA, deg",L.T("Угол атаки, °")},{"Mach number",L.T("Число Маха")},{"Critical G, %",L.T("Критическая перегрузка, %")},{"Climb, m/s",L.T("Скороподъёмность, м/с")},{"Fuel, m:s",L.T("Топливо, мин:сек")}};
        readonly ComboBox profiles=new DarkComboBox(), groups=new DarkComboBox();
        readonly ListBox indicators=new ListBox();
        readonly Label status=new Label(), folderLabel=new Label(), previewLabel=new Label(), telemetryLabel=new Label();
        readonly Canvas canvas;
        readonly FlowLayoutPanel groupFields=new FlowLayoutPanel(), indicatorFields=new FlowLayoutPanel();
        readonly Button save, undo, redo; bool hotkeyRegistered;
        readonly CheckBox snap=new ModernCheckBox(), demo=new ModernCheckBox();
        readonly System.Windows.Forms.Timer telemetryTimer=new System.Windows.Forms.Timer();
        readonly System.Windows.Forms.Timer hudPollTimer=new System.Windows.Forms.Timer{Interval=100};
        FlightSample hudSample=FlightSample.Offline(); bool hudFetching; NotifyIcon tray; ContextMenuStrip trayMenu; bool trayOnClose,exitRequested;
        FlightSample sample=FlightSample.Offline(); readonly FuelEstimate fuel=new FuelEstimate(); bool fetching; string fuelAircraft; int? fuelGeneration;
        readonly FlightApi flightApi=new FlightApi(new Uri("http://127.0.0.1:8111/"));
        readonly FlightStore store;readonly BattleTracker battles;readonly AnalyticsUi analytics;bool recordEnabled; bool manualPause, inFlight; HudWindow overlay; Screen hudScreen; bool autoHud, autoHudSuppressed; DateTime? quietSince; string autoHudPref; long frameCount, invalidCount; DiagnosticLog log; bool? previousConnected, previousActive; DateTime lastFrame; double avgMs;
        readonly Stack<byte[]> history=new Stack<byte[]>(), future=new Stack<byte[]>();
        byte[] diskBytes,lastBytes;
        Config cfg; string root, path, selectedGroup, selectedIndicator; bool updating, dirty,advanced,inspectorAdvanced; TabControl navigation;
        static string Pref {get{return Path.Combine(L.DataFolder,"bias-profile-folder.txt");}}

        public Studio(string testFolder=null)
        {
            FormBorderStyle=FormBorderStyle.None;Text="BIAS HUD 0.8.3 ClearSpace";Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath); BackColor=Bg; ForeColor=Color.White; Font=new Font("Segoe UI",10); Size=new Size(1400,850); MinimumSize=new Size(1100,680); StartPosition=FormStartPosition.CenterScreen;
            var outer=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3,Padding=new Padding(20,12,20,12),BackColor=Bg};
            outer.RowStyles.Add(new RowStyle(SizeType.Absolute,150));outer.RowStyles.Add(new RowStyle(SizeType.Percent,100));outer.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
            var tabs=new ContentTabs{Dock=DockStyle.Fill,Font=new Font("Segoe UI",10)};navigation=tabs;
            
            var home=new TabPage(L.T("Dashboard")){BackColor=Bg};tabs.TabPages.Add(home);var hud=new TabPage(L.T("HUD Studio")){BackColor=Bg};hud.Controls.Add(outer);tabs.TabPages.Add(hud);Controls.Add(tabs);
            var header=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=3};
            header.RowStyles.Add(new RowStyle(SizeType.Absolute,34));header.RowStyles.Add(new RowStyle(SizeType.Absolute,26));header.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            header.Controls.Add(new Label{Text=L.T("HUD Studio"),Font=new Font("Segoe UI Semibold",19),ForeColor=Accent,Dock=DockStyle.Fill},0,0);
            folderLabel.Dock=DockStyle.Fill;folderLabel.ForeColor=Muted;folderLabel.AutoEllipsis=true;header.Controls.Add(folderLabel,0,1);
            var toolbar=new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true}; header.Controls.Add(toolbar,0,2);
            var extra=new List<Control>();Action<Control> addExtra=c=>{extra.Add(c);toolbar.Controls.Add(c);};StyleCombo(profiles,185);toolbar.Controls.Add(profiles);
            addExtra(Btn(L.T("Обновить"),()=>{if(ConfirmDiscard())LoadProfiles(null);}));
            save=Btn(L.T("Сохранить"),Save,true);toolbar.Controls.Add(save); toolbar.Controls.Add(Btn(L.T("Start HUD"),StartHud,true));toolbar.Controls.Add(Btn(L.T("Stop HUD"),()=>{autoHudSuppressed=true;StopHud();}));toolbar.Controls.Add(Btn(L.T("Edit HUD on screen"),EditHud));toolbar.Controls.Add(Btn(L.T("HUD monitor"),ChooseHudScreen));toolbar.Controls.Add(Btn(L.T("Import profile"),ImportProfile));addExtra(Btn(L.T("Export profile"),ExportProfile));addExtra(Btn(L.T("Local profiles"),()=>{if(ConfirmDiscard())SetRoot(StandaloneRoot());}));addExtra(Btn(L.T("Duplicate profile"),DuplicateProfile));
            addExtra(Btn(L.T("Экран"),ScreenSize));addExtra(Btn(L.T("Монитор"),AutoScreen));undo=Btn(L.T("Отменить"),Undo);redo=Btn(L.T("Повторить"),Redo);addExtra(undo);addExtra(redo);
            addExtra(Btn(L.T("Профили ↗"),()=>{if(root!=null){string p=Path.Combine(root,"Profiles");if(Directory.Exists(p))Process.Start("explorer.exe",p);}}));
            var advancedButton=Btn(L.T("Advanced settings"),()=>{});advancedButton.Click+=(s,e)=>{advanced=!advanced;foreach(var c in extra)c.Visible=advanced;advancedButton.Text=L.T(advanced?"Basic settings":"Advanced settings");outer.RowStyles[0].Height=advanced?220:150;RefreshEditors();};toolbar.Controls.Add(advancedButton);toolbar.Controls.SetChildIndex(advancedButton,1);foreach(var c in extra)c.Visible=false;outer.Controls.Add(header,0,0);
            var main=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};
            main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,0));main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));main.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,304));
            var left=Card();left.RowCount=5;left.RowStyles.Add(new RowStyle(SizeType.Absolute,30));left.RowStyles.Add(new RowStyle(SizeType.Absolute,34));left.RowStyles.Add(new RowStyle(SizeType.Absolute,42));left.RowStyles.Add(new RowStyle(SizeType.Percent,100));left.RowStyles.Add(new RowStyle(SizeType.Absolute,92));
            left.Controls.Add(Title(L.T("ГРУППЫ")),0,0);StyleCombo(groups,210);groups.Dock=DockStyle.Fill;left.Controls.Add(groups,0,1);
            var groupBtns=Bar();groupBtns.Controls.Add(Btn(L.T("+ Группа"),AddGroup));groupBtns.Controls.Add(Btn("−",RemoveGroup));left.Controls.Add(groupBtns,0,2);
            indicators.Dock=DockStyle.Fill;indicators.BackColor=Field;indicators.ForeColor=Ink;indicators.BorderStyle=BorderStyle.None;indicators.ItemHeight=28;indicators.DrawMode=DrawMode.OwnerDrawFixed;indicators.DrawItem+=DrawIndicator;left.Controls.Add(indicators,0,3);
            var editBtns=Bar();editBtns.WrapContents=true;editBtns.Controls.Add(Btn(L.T("+ Индикатор"),AddIndicator));editBtns.Controls.Add(Btn(L.T("Удалить"),RemoveIndicator));editBtns.Controls.Add(Btn("↑",()=>MoveIndicator(-1)));editBtns.Controls.Add(Btn("↓",()=>MoveIndicator(1)));left.Controls.Add(editBtns,0,4);main.Controls.Add(left,0,0);left.Visible=false;var catalog=Btn(L.T("Indicator catalog"),()=>{});catalog.Click+=(o,e)=>{catalogOpen=!catalogOpen;main.ColumnStyles[0].Width=catalogOpen?200:0;left.Visible=catalogOpen;canvas.Fit();};toolbar.Controls.Add(catalog);toolbar.Controls.SetChildIndex(catalog,2);toolbar.Controls.Add(Btn(L.T("Preset gallery"),AddGlassPreset));toolbar.Controls.Add(Btn(L.T("+ Индикатор"),AddIndicator));toolbar.Controls.Add(Btn(L.T("Show / hide widget"),ToggleIndicator));toolbar.Controls.Add(Btn(L.T("Удалить"),RemoveIndicator));
            Action fitTools=()=>{if(toolbar.Width<100||!hud.Visible)return;int line=0,rows=1,maxH=0;foreach(Control c in toolbar.Controls){if(!c.Visible)continue;int w=c.Width+c.Margin.Horizontal;maxH=Math.Max(maxH,c.Height+c.Margin.Vertical);if(line>0&&line+w>toolbar.Width-5){rows++;line=0;}line+=w;}int target=60+rows*Math.Max(38,maxH)+8;if(Math.Abs(outer.RowStyles[0].Height-target)>1)outer.RowStyles[0].Height=target;};
            toolbar.SizeChanged+=(o,e)=>fitTools();hud.VisibleChanged+=(o,e)=>fitTools();advancedButton.Click+=(o,e)=>fitTools();toolbar.AutoScroll=false;
            var center=Card();center.RowCount=4;center.RowStyles.Add(new RowStyle(SizeType.Absolute,36));center.RowStyles.Add(new RowStyle(SizeType.Percent,100));center.RowStyles.Add(new RowStyle(SizeType.Absolute,27));center.RowStyles.Add(new RowStyle(SizeType.Absolute,30));
            var centerBar=Bar();centerBar.WrapContents=true;
            snap.Text=L.T("Сетка 10 px");snap.Checked=true;snap.ForeColor=Ink;snap.Width=113;snap.Height=30;centerBar.Controls.Add(snap);
            demo.Text=L.T("Демо");demo.ForeColor=Ink;demo.Width=75;demo.Height=30;centerBar.Controls.Add(demo);
            centerBar.Controls.Add(Btn(L.T("Вписать"),()=>canvas.Fit()));
            var previewPhoto=new ModernCheckBox{Text=L.T("Preview photo"),AutoSize=true,ForeColor=Ink,Margin=new Padding(5,9,0,0),Checked=true};previewPhoto.CheckedChanged+=(o,e)=>{usePreviewPhoto=previewPhoto.Checked;canvas.Invalidate();};centerBar.Controls.Add(previewPhoto);center.Controls.Add(centerBar,0,0);canvas=new Canvas(this){Dock=DockStyle.Fill};center.Controls.Add(canvas,0,1);previewLabel.Dock=DockStyle.Fill;previewLabel.ForeColor=Muted;center.Controls.Add(previewLabel,0,2);
            telemetryLabel.Dock=DockStyle.Fill;telemetryLabel.ForeColor=Muted;telemetryLabel.Text=L.T("Ожидание War Thunder");center.Controls.Add(telemetryLabel,0,3);main.Controls.Add(center,1,0);
            demo.CheckedChanged+=(s,e)=>{UpdateTelemetryLabel();canvas.Invalidate();if(overlay!=null){overlay.UpdateOpacity();overlay.Invalidate();}};
            var right=Card();right.RowCount=2;right.RowStyles.Add(new RowStyle(SizeType.Absolute,34));right.RowStyles.Add(new RowStyle(SizeType.Percent,100));right.Controls.Add(new Label{Text=L.T("Widget properties"),Dock=DockStyle.Fill,Font=new Font("Segoe UI Semibold",12),ForeColor=Ink},0,0);
            SetupFields(groupFields);SetupFields(indicatorFields);var inspector=new InspectorScroll(indicatorFields,groupFields){Dock=DockStyle.Fill,Margin=new Padding(0)};right.Controls.Add(inspector,0,1);main.Controls.Add(right,2,0);
            outer.Controls.Add(main,0,1);status.Dock=DockStyle.Fill;status.ForeColor=Muted;status.TextAlign=ContentAlignment.MiddleLeft;outer.Controls.Add(status,0,2);
            profiles.SelectedIndexChanged+=(s,e)=>{if(updating)return;string target=profiles.SelectedItem as string;if(target!=null){if(!ConfirmDiscard()){SelectProfile(path);return;}OpenProfile(target);}};
            groups.SelectedIndexChanged+=(s,e)=>{if(updating)return;var item=groups.SelectedItem as GroupItem;if(item!=null){selectedGroup=item.Id;RefreshEditors();canvas.Invalidate();}};
            indicators.SelectedIndexChanged+=(s,e)=>{if(updating)return;var item=indicators.SelectedItem as IndicatorItem;if(item!=null){selectedIndicator=item.Id;string g="Group"+cfg.Get(item.Id,"group_id","0");if(cfg.Groups().Contains(g))selectedGroup=g;RefreshEditors();canvas.Invalidate();}};
            string dataFolder=testFolder!=null?Path.Combine(testFolder,"analytics"):L.DataFolder;
            log=new DiagnosticLog(Path.Combine(dataFolder,"diagnostics.log"));autoHudPref=Path.Combine(dataFolder,"auto-hud.txt");try{autoHud=File.Exists(autoHudPref)&&File.ReadAllText(autoHudPref)=="on";}catch{}store=new FlightStore(Path.Combine(dataFolder,"Flights"));battles=new BattleTracker(Path.Combine(dataFolder,"Battles"));flightApi.MapFolder=Path.Combine(dataFolder,"Maps");recordEnabled=testFolder==null&&L.Recording;
            analytics=new AnalyticsUi(tabs,store,battles,flightApi.MapFolder,recordEnabled,v=>{recordEnabled=v;L.Recording=v;if(!v)try{store.Finish("disabled");battles.Finish(DateTime.UtcNow,"recording_disabled");}catch{SetStatus(L.T("Operation failed. Check the local files."));}analytics.SetStatus((battles.Active||inFlight)&&!manualPause,recordEnabled&&!manualPause,store.Active);},code=>{
                if(code==L.Code)return;if(store.Active||battles.Active||(inFlight&&!manualPause)){MessageBox.Show(L.T("Available after the flight ends"));return;}if(!ConfirmDiscard())return;
                L.SaveLanguage(code);dirty=false;Application.Restart();},FinishManual,ResumeManual); AddDiagnostics(tabs);BuildDashboard(home,hud,tabs);BuildNavigation(tabs);
            analytics.SetStatus(false,recordEnabled,false);if(testFolder==null)Shown+=async(s,e)=>{try{if(!Ota.AutoEnabled)return;var c=Ota.Load();if(c==null)return;var m=await Task.Run(()=>Ota.Verify(c,Ota.GetHttps(c.Feed,262144),Ota.Current));if(m!=null&&!IsDisposed&&!inFlight&&!store.Active&&!battles.Active){if(MessageBox.Show(this,L.T("New version")+": "+m.Version+"\n"+L.T("Update center")+"?","BIAS HUD",MessageBoxButtons.YesNo)==DialogResult.Yes)Ota.Show(this,()=>store.Active||battles.Active||inFlight);}}catch{}};
            FormClosing+=(s,e)=>{if(testFolder==null&&e.CloseReason==CloseReason.UserClosing&&trayOnClose&&!exitRequested){e.Cancel=true;HideToTray();return;}if(!ConfirmDiscard()){e.Cancel=true;exitRequested=false;}};
            FormClosed+=(s,e)=>{if(tray!=null){tray.Visible=false;tray.Dispose();tray=null;}if(trayMenu!=null){trayMenu.Dispose();trayMenu=null;}hudPollTimer.Stop();hudPollTimer.Dispose();if(heroPhoto!=null){heroPhoto.Dispose();heroPhoto=null;}if(cockpitPhoto!=null){cockpitPhoto.Dispose();cockpitPhoto=null;}if(hotkeyRegistered)UnregisterHotKey(Handle,401);StopHud();telemetryTimer.Stop();telemetryTimer.Dispose();try{store.Finish("app_closed");if(battles.Active)battles.Finish(DateTime.UtcNow,"app_closed");}catch{}};
            KeyPreview=true;KeyDown+=(s,e)=>{if(e.Control&&e.KeyCode==Keys.Z){Undo();e.Handled=true;e.SuppressKeyPress=true;}else if(e.Control&&e.KeyCode==Keys.Y){Redo();e.Handled=true;e.SuppressKeyPress=true;}};
            if(testFolder!=null){root=testFolder;folderLabel.Text=L.T("Profile");LoadProfiles(null);tabs.SelectedTab=hud;return;}
            Shown+=(s,e)=>{hotkeyRegistered=RegisterHotKey(Handle,401,0x0001|0x0002|0x4000,(uint)Keys.H);};
            SetupTray();telemetryTimer.Interval=500;telemetryTimer.Tick+=(s,e)=>FetchTelemetry();telemetryTimer.Start();hudPollTimer.Tick+=(s,e)=>FetchHud();hudPollTimer.Start();
            SetRoot(StandaloneRoot());UpdateState();
        }
        static string NeutralName(string filename){
            return Regex.Replace(Path.GetFileName(filename),"(?i)W"+"TRTI","BIAS-Legacy");
        }
        string StandaloneRoot(){
            string p=Path.Combine(L.DataFolder,"BIAS HUD 0.7 Profiles"),dir=Path.Combine(p,"Profiles");
            Directory.CreateDirectory(dir);
            string marker=Path.Combine(p,"migration-complete.txt");
            if(!File.Exists(marker)){
                string old=null;try{if(File.Exists(Pref))old=File.ReadAllText(Pref).Trim();}catch{}
                foreach(var source in new[]{old,Path.Combine(L.DataFolder,"BIAS HUD Profiles")}){
                    if(String.IsNullOrWhiteSpace(source)||String.Equals(source,p,StringComparison.OrdinalIgnoreCase))continue;
                    MigrateProfiles(Path.Combine(source,"Profiles"),dir);
                }
                File.WriteAllText(marker,"0.7");
            }
            if(!Directory.GetFiles(dir,"*.cfg").Any())File.WriteAllBytes(Path.Combine(dir,"BIAS.cfg"),PresetLibrary.Create("essential").Bytes());
            return p;
        }
        internal static void MigrateProfiles(string source,string dest){
            if(!Directory.Exists(source))return;
            Directory.CreateDirectory(dest);
            foreach(string old in Directory.GetFiles(source,"*.cfg")){
                var c=new Config(old);if(!c.Groups().Any()||!c.Indicators().Any())continue;
                string target=Path.Combine(dest,NeutralName(old));
                if(File.Exists(target)&&File.ReadAllBytes(target).SequenceEqual(c.Original))continue;
                if(File.Exists(target))target=Path.Combine(dest,Path.GetFileNameWithoutExtension(target)+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".cfg");
                File.WriteAllBytes(target,c.Original);
            }
        }
        internal static Config GlassPreset(){
            var c=new Config(Encoding.UTF8.GetBytes("[Settings]\n")); 
            foreach(var kv in new[]{"screen_width=1920","screen_height=1080","bias_hud_style=glass","bias_hud_opacity=0.85","colors=FFFFFFFF|A8FFFFFF","name_color=1","value_color=0","units_color=1"}){int k=kv.IndexOf('=');c.Set("Settings",kv.Substring(0,k),kv.Substring(k+1));}
            string[] ids={"IAS, km/h","H, m","Fuel, m:s","Ny"};
            int[] xs={95,1450,95,1450},ys={90,90,850,850};
            for(int j=0;j<ids.Length;j++){string group="Group"+j;c.Set(group,"name",ids[j]);c.Set(group,"osd_x",xs[j].ToString());c.Set(group,"osd_y",ys[j].ToString());c.Set(group,"osd_font_scale","1.7");c.Set(group,"num_columns","1");c.Set(ids[j],"group_id",j.ToString());c.Set(ids[j],"in_osd","1");c.Set(ids[j],"precision",j==3?"1":"0");c.Set(ids[j],"bias_bar","1");}
            c.SetIndicators(ids);return c;
        }
        void AddGlassPreset(){if(!ConfirmDiscard())return;string preset=PresetLibrary.Choose(this,NameOf);if(preset==null)return;string dir=StandaloneRoot();string name="BIAS-"+preset+".cfg";string filepath=Path.Combine(dir,"Profiles",name);if(File.Exists(filepath)){name="BIAS-"+preset+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".cfg";filepath=Path.Combine(dir,"Profiles",name);}File.WriteAllBytes(filepath,PresetLibrary.Create(preset).Bytes());SetRoot(dir);LoadProfiles(name);}
        void DuplicateProfile(){if(cfg==null)return;string p=StandaloneRoot();string name=Path.GetFileNameWithoutExtension(path)+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".cfg";File.WriteAllBytes(Path.Combine(p,"Profiles",name),cfg.Bytes());SetRoot(p);LoadProfiles(name);}
        void ExportProfile(){if(cfg==null)return;using(var d=new SaveFileDialog{Filter="HUD profile (*.cfg)|*.cfg",FileName="BIAS-theme.cfg"})if(d.ShowDialog(this)==DialogResult.OK)File.WriteAllBytes(d.FileName,cfg.Bytes());}
        void ImportProfile(){if(!ConfirmDiscard())return;using(var d=new OpenFileDialog{Filter="HUD profile (*.cfg)|*.cfg"})if(d.ShowDialog(this)==DialogResult.OK){var c=new Config(d.FileName);if(!c.Groups().Any()||!c.Indicators().Any())throw new InvalidDataException(L.T("Invalid HUD profile."));string p=StandaloneRoot();string dest=Path.Combine(p,"Profiles",NeutralName(d.FileName));if(File.Exists(dest))dest=Path.Combine(p,"Profiles",Path.GetFileNameWithoutExtension(NeutralName(d.FileName))+"-"+Guid.NewGuid().ToString("N").Substring(0,6)+".cfg");File.WriteAllBytes(dest,c.Bytes());SetRoot(p);LoadProfiles(Path.GetFileName(dest));}}
        void StartHud(){if(cfg==null)return;if(overlay!=null&&!overlay.IsDisposed)return;hudScreen=hudScreen??Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==cfg.Get("Settings","bias_monitor",""))??Screen.FromControl(this);overlay=new HudWindow(()=>cfg,()=>CurrentHud(),()=>demo.Checked,fuel,NameOf,c=>{cfg=c;Changed();RefreshEditors();},hudScreen);overlay.FormClosed+=(s,e)=>overlay=null;overlay.Show();}
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
        protected override void WndProc(ref Message m){if(m.Msg==0x84&&WindowState==FormWindowState.Normal){long a=m.LParam.ToInt64();var pos=PointToClient(new Point((short)(a&65535),(short)((a>>16)&65535)));int edge=7;bool left=pos.X<edge,right=pos.X>=ClientSize.Width-edge,top=pos.Y<edge,bottom=pos.Y>=ClientSize.Height-edge;if(left||right||top||bottom){m.Result=(IntPtr)(top?(left?13:right?14:12):bottom?(left?16:right?17:15):left?10:11);return;}}if(m.Msg==0x312&&m.WParam.ToInt32()==401){if(overlay!=null&&overlay.Editing)overlay.EndEdit(true);else EditHud();return;}base.WndProc(ref m);}
        void StopHud(){var o=overlay;overlay=null;if(o!=null&&!o.IsDisposed){o.EndEdit(false);o.Close();o.Dispose();}}
        void EditHud(){StartHud();if(overlay!=null)overlay.BeginEdit();}
        void ChooseHudScreen(){using(var d=AppTheme.Dialog(new Form{Text=L.T("HUD monitor"),Size=new Size(480,220),StartPosition=FormStartPosition.CenterParent,BackColor=PanelBg})){var p=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,Padding=new Padding(10)};var c=new DarkComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=420};var ss=Screen.AllScreens;foreach(var s in ss)c.Items.Add(s.DeviceName+"  "+s.Bounds.Width+" × "+s.Bounds.Height);c.SelectedIndex=Math.Max(0,Array.IndexOf(ss,hudScreen??Screen.FromControl(this)));p.Controls.Add(c);p.Controls.Add(Btn(L.T("Применить"),()=>{bool running=overlay!=null;StopHud();hudScreen=ss[c.SelectedIndex];if(cfg!=null){cfg.Set("Settings","bias_monitor",hudScreen.DeviceName);Changed();}if(running)StartHud();d.Close();},true));d.Controls.Add(p);d.ShowDialog(this);}}
        void FinishManual(){if(MessageBox.Show(this,L.T("Confirm flight ended before reviewing"),"BIAS HUD",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;manualPause=true;store.Finish("manual_end");battles.Finish(DateTime.UtcNow,"manual_end");log.Add("manual_end");analytics.SetStatus(false,false,false);analytics.Refresh();}
        void ResumeManual(){manualPause=false;battles.Resume();analytics.SetStatus(battles.Active||inFlight,recordEnabled,store.Active);}
        void AddDiagnostics(TabControl tabs){var d=new TabPage(L.T("Diagnostics")){BackColor=Bg};tabs.TabPages.Add(d);var p=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true,Padding=new Padding(12)};d.Controls.Add(p);
            p.Controls.Add(new Label{Text=L.T("Diagnostics"),Font=new Font("Segoe UI Semibold",24),ForeColor=Ink,Width=690,Height=50});
            var cb=new ModernCheckBox{Text=L.T("Automatically start HUD"),ForeColor=Ink,AutoSize=true,Checked=autoHud};cb.CheckedChanged+=(s,e)=>{autoHud=cb.Checked;autoHudSuppressed=false;try{File.WriteAllText(autoHudPref,autoHud?"on":"off");}catch{SetStatus(L.T("Operation failed. Check the local files."));}};p.Controls.Add(cb);
            var info=new TextBox{Multiline=true,ReadOnly=true,Width=700,Height=310,BackColor=Field,ForeColor=Ink,ScrollBars=ScrollBars.Vertical};p.Controls.Add(info);
            Func<string> report=()=>L.T("Edit HUD on screen")+": Ctrl+Alt+H ("+(hotkeyRegistered?"OK":"—")+")\r\n"+L.T("API status")+": "+(sample.Connected?"OK":"—")+"\r\n"+L.T("Aircraft state")+": "+(inFlight?"OK":"—")+"\r\n"+L.T("Recording in progress")+": "+store.Active+"\r\n"+L.T("Samples checked")+": "+frameCount+"\r\n"+L.T("Unavailable samples")+": "+invalidCount+"\r\n"+L.T("Mean interval (ms)")+": "+avgMs.ToString("F0")+"\r\n"+L.T("Mission status")+": "+(battles.Status??"—")+"\r\n"+L.T("Battle session")+": "+(battles.Active?"OK":"—")+"\r\n"+L.T("Fuel estimate")+": "+L.T(fuel.Status??"fuel_waiting")+"\r\n"+L.T("Available fields")+": "+String.Join(", ",TelemetryValues.Catalog.Where(k=>TelemetryValues.Render(k,2,sample,fuel,false)!="—"))+"\r\n"+L.T("HUD indicator availability")+":\r\n"+String.Join("\r\n",cfg==null?new string[0]:cfg.Indicators().Select(k=>k+": "+TelemetryValues.Render(k,2,sample,fuel,false)))+"\r\n"+L.T("Local flight storage")+": "+store.Folder+"\r\n"+String.Join("\r\n",Screen.AllScreens.Select(s=>s.DeviceName+" "+s.Bounds))+"\r\n\r\n"+L.T("Recent diagnostic log")+":\r\n"+log.Tail();
            p.Controls.Add(Btn(L.T("Refresh"),()=>info.Text=report()));p.Controls.Add(Btn(L.T("Данные ↗"),ShowTelemetry));p.Controls.Add(Btn(L.T("Export diagnostic report"),()=>{using(var f=new SaveFileDialog{Filter="Text|*.txt",FileName="bias-hud-diagnostics.txt"})if(f.ShowDialog(this)==DialogResult.OK)File.WriteAllText(f.FileName,report(),Encoding.UTF8);}));tabs.SelectedIndexChanged+=(s,e)=>{if(tabs.SelectedTab==d)info.Text=report();};info.Text=report();
        }
        sealed class ContentTabs:TabControl{protected override void WndProc(ref Message m){if(m.Msg==0x1328&&!DesignMode){m.Result=(IntPtr)1;return;}base.WndProc(ref m);}}
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr wp,IntPtr lp);
        void ToggleMax(){if(WindowState==FormWindowState.Maximized)WindowState=FormWindowState.Normal;else{MaximizedBounds=Screen.FromControl(this).WorkingArea;WindowState=FormWindowState.Maximized;}}
        Control WindowHeader(){
            var bar=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=new Padding(0),Padding=new Padding(0),BackColor=Color.FromArgb(22,28,37)};
            bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));for(int i=0;i<3;i++)bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,50));
            var title=new Label{Dock=DockStyle.Fill,Text="BIAS HUD   0.8.3 PREVIEW",ForeColor=Ink,Font=new Font("Segoe UI Semibold",11),Padding=new Padding(12,0,0,0),TextAlign=ContentAlignment.MiddleLeft};
            title.MouseDown+=(o,e)=>{if(e.Button==MouseButtons.Left&&e.Clicks==1){ReleaseCapture();SendMessage(Handle,0xA1,(IntPtr)2,IntPtr.Zero);}};title.DoubleClick+=(o,e)=>ToggleMax();bar.Controls.Add(title,0,0);
            string[] labels={"−","□","×"};Action[] actions={ ()=>WindowState=FormWindowState.Minimized,ToggleMax,Close };
            for(int i=0;i<3;i++){var a=actions[i];var b=new Button{Text=labels[i],Dock=DockStyle.Fill,Margin=new Padding(0),FlatStyle=FlatStyle.Flat,ForeColor=Ink,BackColor=bar.BackColor,Font=new Font("Segoe UI",13),TabStop=false};b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=i==2?Color.FromArgb(150,45,56):Field;b.Click+=(o,e)=>a();bar.Controls.Add(b,i+1,0);}return bar;
        }
        void ImportMapFolder(){using(var d=new FolderBrowserDialog{Description=L.T("Import offline maps")})if(d.ShowDialog(this)==DialogResult.OK){int n=AssetLibrary.ImportMaps(d.SelectedPath,flightApi.MapFolder);MessageBox.Show(this,L.T("Map images imported")+": "+n);analytics.Refresh();}}

        Button Btn(string caption,Action action,bool primary=false){var b=new ModernButton{Text=caption,AutoSize=true,MinimumSize=new Size(0,34),Height=34,FlatStyle=FlatStyle.Flat,BackColor=primary?Accent:Field,ForeColor=primary?Bg:Ink,Margin=new Padding(0,1,6,3),Padding=new Padding(9,1,9,1),Font=new Font("Segoe UI Semibold",9)};b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(this,ex.Message,"BIAS HUD",MessageBoxButtons.OK,MessageBoxIcon.Warning);}};return b;}
        static FlowLayoutPanel Bar(){return new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0),Padding=new Padding(0)};}
        static TableLayoutPanel Card(){return new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,BackColor=PanelBg,Padding=new Padding(12),Margin=new Padding(4)};}
        static Label Title(string s){return new Label{Text=s,Dock=DockStyle.Fill,ForeColor=Muted,Font=new Font("Segoe UI Semibold",10),TextAlign=ContentAlignment.MiddleLeft};}
        static void StyleCombo(ComboBox c,int w){c.DropDownStyle=ComboBoxStyle.DropDownList;c.Width=w;c.BackColor=Field;c.ForeColor=Ink;c.FlatStyle=FlatStyle.Flat;c.DrawMode=DrawMode.OwnerDrawFixed;c.DrawItem+=(sender,e)=>{if(e.Index<0)return;using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(46,85,91):Field))e.Graphics.FillRectangle(b,e.Bounds);TextRenderer.DrawText(e.Graphics,c.Items[e.Index].ToString(),c.Font,e.Bounds,Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);};}
        static void SetupFields(FlowLayoutPanel p){p.Dock=DockStyle.None;p.Width=244;p.MinimumSize=new Size(244,0);p.AutoSize=true;p.AutoSizeMode=AutoSizeMode.GrowAndShrink;p.FlowDirection=FlowDirection.TopDown;p.WrapContents=false;p.AutoScroll=false;p.Padding=new Padding(0,0,0,8);p.Margin=new Padding(0);}
        void SetStatus(string s){status.Text=s;}
        void UpdateState(){save.Enabled=cfg!=null&&dirty;profiles.Enabled=root!=null;undo.Enabled=cfg!=null&&history.Count>0;redo.Enabled=cfg!=null&&future.Count>0;previewLabel.Text=cfg==null?L.T("Откройте профиль"):cfg.Int("Settings","screen_width",1920)+" × "+cfg.Int("Settings","screen_height",1080)+L.T("  •  колесо: масштаб, средняя кнопка: панорама");}
        void Changed(bool commit=true)
        {
            var bytes=cfg.Bytes();if(commit&&!bytes.SequenceEqual(lastBytes)){history.Push(lastBytes);future.Clear();lastBytes=bytes;}
            dirty=!bytes.SequenceEqual(diskBytes);SetStatus(dirty?L.T("Есть несохранённые изменения"):L.T("Нет изменений"));UpdateState();canvas.Invalidate();indicators.Invalidate();if(overlay!=null){overlay.UpdateOpacity();overlay.Invalidate();}
        }
        void Restore(byte[] bytes)
        {
            cfg=new Config(bytes);lastBytes=bytes;dirty=!bytes.SequenceEqual(diskBytes);
            if(!cfg.Indicators().Contains(selectedIndicator))selectedIndicator=cfg.Indicators().FirstOrDefault();
            if(selectedIndicator!=null)selectedGroup="Group"+cfg.Get(selectedIndicator,"group_id","0");
            if(!cfg.Groups().Contains(selectedGroup))selectedGroup=cfg.Groups().FirstOrDefault();
            RefreshEditors();UpdateState();SetStatus(dirty?L.T("Есть несохранённые изменения"):L.T("Нет изменений"));
        }
        void Undo(){if(cfg==null||history.Count==0)return;future.Push(cfg.Bytes());Restore(history.Pop());}
        void Redo(){if(cfg==null||future.Count==0)return;history.Push(cfg.Bytes());Restore(future.Pop());}
        FlightSample CurrentHud(){return (DateTime.UtcNow-hudSample.Timestamp).TotalSeconds>1.0?FlightSample.Offline():hudSample;}
        void FetchHud(){
            if(IsDisposed||hudFetching)return;
            // Avoid extra requests when no live visual surface is shown.
            if(overlay==null&&(!Visible||!canvas.Visible||demo.Checked))return;
            hudFetching=true;
            Task.Factory.StartNew(()=>FlightSample.Fetch()).ContinueWith(t=>{
                if(IsDisposed||!IsHandleCreated)return;
                try{BeginInvoke((Action)(()=>{hudFetching=false;hudSample=t.Status==TaskStatus.RanToCompletion?t.Result:FlightSample.Offline();hudPollTimer.Interval=hudSample.Connected?100:350;
                    if(Visible&&canvas.Visible)canvas.Invalidate();if(overlay!=null)overlay.Invalidate();
                }));}catch(InvalidOperationException){}
            });
        }
        string TrayPref{get{return Path.Combine(L.DataFolder,"tray-on-close.txt");}}
        bool ReadTrayPreference(){try{return File.Exists(TrayPref)&&File.ReadAllText(TrayPref).Trim()=="1";}catch{return false;}}
        void SetupTray(){
            try{trayOnClose=ReadTrayPreference();
                trayMenu=new ContextMenuStrip();
                trayMenu.Items.Add(L.T("Open BIAS HUD"),null,(a,b)=>RestoreFromTray());
                trayMenu.Items.Add(L.T("Start HUD"),null,(a,b)=>{autoHudSuppressed=false;StartHud();});
                trayMenu.Items.Add(L.T("Stop HUD"),null,(a,b)=>{autoHudSuppressed=true;StopHud();});
                trayMenu.Items.Add(new ToolStripSeparator());
                trayMenu.Items.Add(L.T("Exit application"),null,(a,b)=>{exitRequested=true;RestoreFromTray();Close();});
                tray=new NotifyIcon{Icon=Icon,Text="BIAS HUD 0.8 Beta",ContextMenuStrip=trayMenu,Visible=true};
                tray.DoubleClick+=(a,b)=>RestoreFromTray();
            }catch{trayOnClose=false;if(tray!=null){tray.Dispose();tray=null;}}
        }
        internal void TestTray(){SetupTray();if(tray==null||trayMenu.Items.Count!=5)throw new Exception("Tray setup");StartPosition=FormStartPosition.Manual;Location=new Point(-16000,-16000);ShowInTaskbar=false;Show();HideToTray();if(Visible||ShowInTaskbar)throw new Exception("Tray hide");RestoreFromTray();if(!Visible||!ShowInTaskbar)throw new Exception("Tray restore");Hide();Close();}
        void HideToTray(){if(tray==null)return;ShowInTaskbar=false;Hide();}
        void RestoreFromTray(){ShowInTaskbar=true;Show();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();}
        void SetTrayOnClose(bool enabled){trayOnClose=enabled&&tray!=null;try{Directory.CreateDirectory(L.DataFolder);File.WriteAllText(TrayPref,trayOnClose?"1":"0");}catch{}}
        void FetchTelemetry()
        {
            if(fetching||IsDisposed)return;fetching=true;
            bool capture=recordEnabled&&!manualPause;
            Task.Factory.StartNew(()=>flightApi.ReadFrame(capture)).ContinueWith(t=>{
                if(IsDisposed||!IsHandleCreated)return;
                try{BeginInvoke((Action)(()=>{fetching=false;var frame=t.Status==TaskStatus.RanToCompletion?t.Result:new FlightFrame{State=FlightSample.Offline()};sample=frame.State;string oldBattle=battles.CurrentId;bool allow=false;try{allow=battles.Accept(frame,recordEnabled&&capture&&!manualPause);}catch(Exception ex){log.Add("battle_error "+ex.GetType().Name);recordEnabled=false;SetStatus(L.T("Operation failed. Check the local files."));}inFlight=FlightStore.IsAircraft(frame)&&frame.MapValid!=false&&(!battles.Suppressed||!recordEnabled);frameCount++;if(!inFlight){invalidCount++;if(!quietSince.HasValue)quietSince=sample.Timestamp;if((sample.Timestamp-quietSince.Value).TotalSeconds>=5){manualPause=false;autoHudSuppressed=false;}}else quietSince=null;if(lastFrame!=default(DateTime)){double ms=(sample.Timestamp-lastFrame).TotalMilliseconds;if(ms>0)avgMs=avgMs==0?ms:avgMs*.9+ms*.1;}lastFrame=sample.Timestamp;if((frame.Aircraft!=null&&fuelAircraft!=null&&frame.Aircraft!=fuelAircraft)||(frame.Generation.HasValue&&fuelGeneration.HasValue&&frame.Generation!=fuelGeneration))fuel.Reset();if(frame.Aircraft!=null)fuelAircraft=frame.Aircraft;if(frame.Generation.HasValue)fuelGeneration=frame.Generation;fuel.Update(sample);UpdateTelemetryLabel();if(Visible)UpdateDashboard();if(autoHud&&!autoHudSuppressed&&overlay==null&&inFlight&&!manualPause&&cfg!=null)StartHud();if(overlay!=null){overlay.UpdateOpacity();overlay.Invalidate();}
                    try{if(oldBattle!=battles.CurrentId&&store.Active)store.Finish(battles.LastReason??"session_changed");if(!recordEnabled||manualPause||!battles.Active){if(store.Active)store.Finish(battles.LastReason??"disabled");}else if(allow)store.Accept(frame,true);}catch(Exception ex){log.Add("storage_error "+ex.GetType().Name);recordEnabled=false;SetStatus(L.T("Operation failed. Check the local files."));try{store.Finish("storage_error");}catch{}}
                    analytics.SetStatus((battles.Active||inFlight)&&!manualPause,recordEnabled&&!manualPause,store.Active);if(previousConnected!=sample.Connected){log.Add(sample.Connected?"api_connected":"api_disconnected");previousConnected=sample.Connected;}if(previousActive!=store.Active){log.Add(store.Active?"recording_started":"recording_stopped");previousActive=store.Active;}
                }));}catch(InvalidOperationException){}
            });
        }
        void UpdateTelemetryLabel()
        {
            telemetryLabel.ForeColor=demo.Checked?Muted:sample.Valid?Accent:Muted;
            telemetryLabel.Text=demo.Checked?L.T("ДЕМО • условные значения"):sample.Valid?L.T("● LIVE • данные самолёта"):sample.Connected?L.T("● War Thunder • ожидаю полёт"):L.T("○ War Thunder • нет соединения");
        }
        void ShowTelemetry()
        {
            using(var d=AppTheme.Dialog(new Form{Text=L.T("Данные War Thunder"),Size=new Size(450,480),StartPosition=FormStartPosition.CenterParent,BackColor=PanelBg,ForeColor=Ink}))
            {
                var list=new ListView{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,BackColor=Field,ForeColor=Ink};list.Columns.Add(L.T("Поле"),245);list.Columns.Add(L.T("Значение"),140);d.Controls.Add(list);
                using(var timer=new System.Windows.Forms.Timer{Interval=500})
                {
                    Action update=()=>{list.BeginUpdate();list.Items.Clear();if(sample.Valid)foreach(var pair in sample.Values.OrderBy(k=>k.Key))list.Items.Add(new ListViewItem(new[]{pair.Key,pair.Value.ToString("0.###",CultureInfo.InvariantCulture)}));else list.Items.Add(new ListViewItem(new[]{L.T("Нет данных"),""}));list.EndUpdate();};
                    timer.Tick+=(s,e)=>update();update();timer.Start();d.ShowDialog(this);timer.Stop();
                }
            }
        }
        bool ConfirmDiscard(){return !dirty||MessageBox.Show(this,L.T("Отменить несохранённые изменения?"),"BIAS HUD",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;}

        void SetRoot(string p){root=p;folderLabel.Text=L.T("Profile");try{Directory.CreateDirectory(Path.GetDirectoryName(Pref));File.WriteAllText(Pref,p);}catch{}LoadProfiles(null);}
        void LoadProfiles(string preferred)
        {
            updating=true;profiles.Items.Clear();string dir=Path.Combine(root,"Profiles");
            if(Directory.Exists(dir))foreach(string file in Directory.GetFiles(dir,"*.cfg").OrderBy(x=>Path.GetFileName(x),StringComparer.OrdinalIgnoreCase))profiles.Items.Add(Path.GetFileName(file));
            if(profiles.Items.Contains(preferred??"BIAS.cfg"))profiles.SelectedItem=preferred??"BIAS.cfg";else if(profiles.Items.Count>0)profiles.SelectedIndex=0;
            updating=false;string selection=profiles.SelectedItem as string;
            if(selection!=null)OpenProfile(selection);else{cfg=null;path=null;dirty=false;RefreshEditors();SetStatus(L.T("No profiles found."));UpdateState();}
        }
        void SelectProfile(string file){updating=true;profiles.SelectedItem=file==null?null:Path.GetFileName(file);updating=false;}
        void OpenProfile(string name)
        {
            StopHud();hudScreen=null;
            string file=Path.Combine(root,"Profiles",name);var loaded=new Config(file);
            if(!loaded.Groups().Any() && loaded.Get("Settings","indicators",null)==null)throw new InvalidDataException(L.T("Invalid HUD profile."));
            cfg=loaded;path=file;diskBytes=loaded.Original;lastBytes=diskBytes;history.Clear();future.Clear();dirty=false;selectedIndicator=cfg.Indicators().FirstOrDefault();selectedGroup=selectedIndicator==null?cfg.Groups().FirstOrDefault():"Group"+cfg.Get(selectedIndicator,"group_id","0");if(!cfg.Groups().Contains(selectedGroup))selectedGroup=cfg.Groups().FirstOrDefault();RefreshEditors();SetStatus(L.T("Профиль загружен: ")+name);folderLabel.Text=L.T("Profile")+": "+name;UpdateDashboard();UpdateState();canvas.Fit();
        }
        public void TestEditing()
        {
            var original=cfg.Bytes();int w=cfg.Int("Settings","screen_width",1920),h=cfg.Int("Settings","screen_height",1080);
            string group=cfg.Groups().First();int x=cfg.Int(group,"osd_x",0);
            ApplyScreen(w/2,h/2,true);
            if(cfg.Int("Settings","screen_width",0)!=w/2||cfg.Int(group,"osd_x",0)!=(int)Math.Round(x/2.0))throw new Exception("screen scaling");
            Undo();if(!cfg.Bytes().SequenceEqual(original)||dirty)throw new Exception("undo screen");
            Redo();if(cfg.Int("Settings","screen_width",0)!=w/2)throw new Exception("redo screen");
            Undo();canvas.Refresh();Application.DoEvents();
            int count=cfg.Groups().Count;canvas.TestDrag();
            if(cfg.Groups().Count!=count+1||!dirty)throw new Exception("drag detach");
            Undo();if(!cfg.Bytes().SequenceEqual(original)||dirty)throw new Exception("undo drag");
            if(!File.ReadAllBytes(path).SequenceEqual(original))throw new Exception("unexpected disk write");
        }
        public void TestPages(string dest)
        {demo.Checked=true;
            Directory.CreateDirectory(dest);
            if(!store.Records().Any(r=>r.Demo))store.AddDemo();analytics.Refresh();
            var tabs=navigation;
            for(int page=0;page<tabs.TabCount;page++){tabs.SelectedIndex=page;Application.DoEvents();tabs.Refresh();using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dest,L.Code+"-"+page+".png"));}}
            tabs.SelectedIndex=1;inspectorAdvanced=true;RefreshEditors();Application.DoEvents();using(var bmp=new Bitmap(Width,Height)){DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(Path.Combine(dest,L.Code+"-advanced.png"));}inspectorAdvanced=false;tabs.SelectedIndex=0;
        }
        internal static string NameOf(string id){string x;if(Labels.TryGetValue(id,out x))return x;return TelemetryValues.DisplayName(id);}
        public sealed class GroupItem{public string Id,Name;public override string ToString(){return Name;}}
        sealed class IndicatorItem{public string Id,Status;public override string ToString(){return NameOf(Id)+(Status!=null?" · "+L.T(Status):TelemetryValues.Supported(Id)?"":" · "+L.T("Data unavailable"));}}
        void RefreshEditors()
        {
            updating=true;groups.BeginUpdate();indicators.BeginUpdate();groupFields.SuspendLayout();indicatorFields.SuspendLayout();groups.Items.Clear();indicators.Items.Clear();while(groupFields.Controls.Count>0)groupFields.Controls[0].Dispose();while(indicatorFields.Controls.Count>0)indicatorFields.Controls[0].Dispose();
            if(cfg!=null){
                foreach(string id in cfg.Groups()){var item=new GroupItem{Id=id,Name=cfg.Get(id,"name",id)};groups.Items.Add(item);if(id==selectedGroup)groups.SelectedItem=item;}
                foreach(string id in cfg.Indicators()){var item=new IndicatorItem{Id=id};indicators.Items.Add(item);if(id==selectedIndicator)indicators.SelectedItem=item;}
                BuildGroup();BuildIndicator();
            }groupFields.ResumeLayout(true);indicatorFields.ResumeLayout(true);groups.EndUpdate();indicators.EndUpdate();updating=false;canvas.Invalidate();
        }
        void DrawIndicator(object sender,DrawItemEventArgs e)
        {
            if(e.Index<0)return;var item=(IndicatorItem)indicators.Items[e.Index];bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var br=new SolidBrush(selected?Color.FromArgb(46,85,91):Field))e.Graphics.FillRectangle(br,e.Bounds);
            bool visible=cfg!=null&&cfg.Int(item.Id,"in_osd",1)!=0;
            using(var br=new SolidBrush(visible?Accent:Muted))e.Graphics.FillEllipse(br,e.Bounds.X+8,e.Bounds.Y+11,7,7);
            TextRenderer.DrawText(e.Graphics,item.ToString(),Font,new Rectangle(e.Bounds.X+21,e.Bounds.Y,e.Bounds.Width-23,e.Bounds.Height),visible?Ink:Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
        }
        void LabelField(FlowLayoutPanel p,string label){p.Controls.Add(new Label{Text=label,ForeColor=Muted,Width=235,Height=22,Margin=new Padding(0,3,0,0)});}
        void Heading(FlowLayoutPanel p,string label){p.Controls.Add(new Label{Text=label,ForeColor=Accent,Width=235,Height=27,Font=new Font("Segoe UI Semibold",11)});}
        void NumField(FlowLayoutPanel p,string s,string k,string label,decimal min,decimal max,decimal def,int decimals=0,decimal step=1)
        {
            var row=Bar();row.Dock=DockStyle.None;row.Width=238;row.Height=31;row.Controls.Add(new Label{Text=label,Width=142,Height=26,ForeColor=Muted,TextAlign=ContentAlignment.MiddleLeft});
            decimal v; if(!Decimal.TryParse(cfg.Get(s,k,""),NumberStyles.Float,CultureInfo.InvariantCulture,out v))v=def;
            var n=new ModernNumber(v,Math.Min(min,v),Math.Max(max,v),decimals,step){Width=87,Height=27};
            n.ValueChanged+=(a,b)=>{if(!updating){cfg.Set(s,k,n.Value.ToString(CultureInfo.InvariantCulture));Changed();}};row.Controls.Add(n);p.Controls.Add(row);
        }
        void Flag(FlowLayoutPanel p,string s,string key,string label,bool def)
        {var cb=new ModernCheckBox{Text=label,Checked=cfg.Int(s,key,def?1:0)!=0,ForeColor=Ink,Width=240,Height=25};cb.CheckedChanged+=(a,b)=>{if(!updating){cfg.Set(s,key,cb.Checked?"1":"0");Changed();}};p.Controls.Add(cb);}
        void SliderField(FlowLayoutPanel p,string section,string key,string text,int minimum,int maximum,int fallback){
            var shell=new TableLayoutPanel{Width=238,Height=58,ColumnCount=2,RowCount=2,Margin=new Padding(0,3,0,1)};
            shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,72));shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,28));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,24));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            float raw=cfg.Num(section,key,fallback/100f);int current=Single.IsNaN(raw)||Single.IsInfinity(raw)?fallback:(int)Math.Round(Math.Max(minimum,Math.Min(800,raw*100)));var label=DesignLabel(text,9,Muted);shell.Controls.Add(label,0,0);
            var pct=DesignLabel(current+"%",9,Ink,true);pct.TextAlign=ContentAlignment.MiddleRight;shell.Controls.Add(pct,1,0);
            var track=new ModernSlider{Minimum=Math.Min(current,minimum),Maximum=Math.Max(current,maximum),Value=current,TickStyle=TickStyle.None,Dock=DockStyle.Fill,SmallChange=5,LargeChange=10,Margin=new Padding(0),BackColor=PanelBg};
            shell.Controls.Add(track,0,1);shell.SetColumnSpan(track,2);track.ValueChanged+=(a,b)=>{pct.Text=track.Value+"%";if(!updating){cfg.Set(section,key,(track.Value/100.0).ToString("0.00",CultureInfo.InvariantCulture));Changed();}};p.Controls.Add(shell);
        }
        void BuildGroup()
        {
            if(selectedGroup==null)return;string section=selectedGroup;
            LabelField(groupFields,L.T("HUD style"));var styleBox=new DarkComboBox();StyleCombo(styleBox,230);
            string[] keys={"classic","minimal","glass","avionics"};foreach(var n in new[]{"Classic","Minimal","Glass","BIAS Avionics"})styleBox.Items.Add(L.T(n));
            styleBox.SelectedIndex=Math.Max(0,Array.IndexOf(keys,cfg.Get("Settings","bias_hud_style","glass")));
            styleBox.SelectedIndexChanged+=(a,b)=>{if(!updating&&styleBox.SelectedIndex>=0){cfg.Set("Settings","bias_hud_style",keys[styleBox.SelectedIndex]);Changed();}};groupFields.Controls.Add(styleBox);
            LabelField(groupFields,L.T("Avionics color"));var themeColor=new DarkComboBox();StyleCombo(themeColor,230);
            string[] tones={"green","amber","white"};foreach(var tone in new[]{"Green","Amber","White"})themeColor.Items.Add(L.T(tone));
            themeColor.SelectedIndex=Math.Max(0,Array.IndexOf(tones,cfg.Get("Settings","bias_avionics_color","green")));themeColor.Enabled=styleBox.SelectedIndex==3;styleBox.SelectedIndexChanged+=(a,b)=>themeColor.Enabled=styleBox.SelectedIndex==3;
            themeColor.SelectedIndexChanged+=(a,b)=>{if(!updating&&themeColor.SelectedIndex>=0){cfg.Set("Settings","bias_avionics_color",tones[themeColor.SelectedIndex]);Changed();}};groupFields.Controls.Add(themeColor);
            SliderField(groupFields,section,"osd_font_scale",L.T("Widget size"),10,300,100);
            SliderField(groupFields,"Settings","bias_hud_opacity",L.T("HUD opacity"),20,100,100);Flag(groupFields,"Settings","bias_smooth_values",L.T("Smooth values"),true);SliderField(groupFields,"Settings","bias_smoothing_seconds",L.T("Smoothing time (seconds × 100)"),4,40,13);Flag(groupFields,"Settings","bias_adaptive",L.T("Adaptive HUD"),true);Flag(groupFields,"Settings","bias_safe_zones",L.T("Reserved game areas"),true);
            var expand=Btn((inspectorAdvanced?"−  ":"+  ")+L.T("Advanced settings"),()=>{inspectorAdvanced=!inspectorAdvanced;BeginInvoke((Action)RefreshEditors);});expand.Width=230;groupFields.Controls.Add(expand);
            if(!inspectorAdvanced)return;
            Heading(groupFields,L.T("Group settings"));
            LabelField(groupFields,L.T("Group name"));var tb=new TextBox{Width=230,Text=cfg.Get(section,"name",section),BackColor=Field,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};
            tb.TextChanged+=(a,b)=>{if(!updating){cfg.Set(section,"name",tb.Text);var item=groups.SelectedItem as GroupItem;if(item!=null)item.Name=tb.Text;Changed();}};groupFields.Controls.Add(tb);
            NumField(groupFields,section,"osd_x","X",0,16000,0);NumField(groupFields,section,"osd_y","Y",0,16000,0);
            NumField(groupFields,section,"osd_font_scale",L.T("Widget size"),0.1m,8,1,2,0.05m);
            NumField(groupFields,"Settings","bias_hud_opacity",L.T("HUD opacity"),0.2m,1,1,2,0.05m);
            NumField(groupFields,section,"osd_font_units_scale",L.T("Unit scale"),0.1m,8,0.75m,2,0.05m);
            NumField(groupFields,section,"value_gap",L.T("Widget gap"),0,100,9);
            NumField(groupFields,section,"num_columns",L.T("Columns"),1,16,1);
            Flag(groupFields,section,"show_name",L.T("Show group name"),false);Flag(groupFields,section,"frame",L.T("Classic frame"),false);
            groupFields.Controls.Add(Btn(L.T("Color palette"),Palette));groupFields.Controls.Add(Btn(L.T("HUD text colors"),()=>ColorAssignment("Settings")));
            if(selectedIndicator==null)return;string id=selectedIndicator;
            Heading(groupFields,L.T("Indicator settings"));Flag(groupFields,id,"in_log",L.T("Record in log"),true);Flag(groupFields,id,"hide_if_unavailable",L.T("Hide unavailable"),false);
            NumField(groupFields,id,"precision",L.T("Precision"),0,6,0);
            NumField(groupFields,id,"bias_bar_min",L.T("Bar minimum"),-100000,100000,(decimal)FluidScale.Min(id),1);NumField(groupFields,id,"bias_bar_max",L.T("Bar maximum"),-100000,100000,(decimal)FluidScale.Max(id),1);
            LabelField(groupFields,L.T("Group settings"));var groupBox=new DarkComboBox();StyleCombo(groupBox,230);
            foreach(string g in cfg.Groups()){var item=new GroupItem{Id=g,Name=cfg.Get(g,"name",g)};groupBox.Items.Add(item);if(g=="Group"+cfg.Get(id,"group_id","0"))groupBox.SelectedItem=item;}
            groupBox.SelectedIndexChanged+=(a,b)=>{if(!updating&&groupBox.SelectedItem!=null){var g=(GroupItem)groupBox.SelectedItem;cfg.Set(id,"group_id",g.Id.Substring(5));selectedGroup=g.Id;Changed();BeginInvoke((Action)RefreshEditors);}};groupFields.Controls.Add(groupBox);
            groupFields.Controls.Add(Btn(L.T("Separate widget"),()=>{string old="Group"+cfg.Get(id,"group_id","0");selectedGroup=GroupEditing.Detach(cfg,id,cfg.Int(old,"osd_x",0)+30,cfg.Int(old,"osd_y",0)+30);Changed();RefreshEditors();}));
            if(cfg.Int("Settings","color_scheme_style",0)!=0)groupFields.Controls.Add(Btn(L.T("Indicator colors"),()=>ColorAssignment(id)));
        }
        void BuildIndicator()
        {
            if(selectedIndicator==null)return;string s=selectedIndicator;
            var label=new Label{Text=GlassWidgets.Caption(s,NameOf),Width=235,Height=47,ForeColor=Ink,Font=new Font("Segoe UI Semibold",13),TextAlign=ContentAlignment.MiddleLeft};indicatorFields.Controls.Add(label);
            if(s=="Critical G, %"||!HudWindow.Supported(s)||s=="Fuel remaining, %"){string reason=s=="Critical G, %"?L.T("Aircraft limit unavailable") : s=="Fuel remaining, %"?L.T("Relative to API initial fuel"):L.T("Data unavailable");indicatorFields.Controls.Add(new Label{Text=reason,Width=235,Height=41,ForeColor=Muted,Font=Ui(9)});}
            if(!demo.Checked){string availability=TelemetryValues.Availability(s,sample,fuel);indicatorFields.Controls.Add(new Label{Text=L.T(availability)+" · "+L.T(TelemetryValues.Explanation(s,availability)),Width=235,Height=65,ForeColor=Muted,Font=Ui(9)});}
            Flag(indicatorFields,s,"in_osd",L.T("Widget visible"),true);Flag(indicatorFields,s,"bias_show_label",L.T("Show label"),true);Flag(indicatorFields,s,"bias_bar",L.T("Graphic bar"),false);
            LabelField(indicatorFields,L.T("Scale orientation"));var orientation=new DarkComboBox();StyleCombo(orientation,230);string[] modes={"auto","horizontal","vertical","dual","radial"};foreach(string text in new[]{"Automatic","Horizontal","Vertical","Double vertical","Radial"})orientation.Items.Add(L.T(text));orientation.SelectedIndex=Math.Max(0,Array.IndexOf(modes,cfg.Get(s,"bias_bar_direction","auto")));orientation.SelectedIndexChanged+=(a,b)=>{if(!updating&&orientation.SelectedIndex>=0){cfg.Set(s,"bias_bar_direction",modes[orientation.SelectedIndex]);Changed();}};indicatorFields.Controls.Add(orientation);
            Flag(indicatorFields,s,"bias_bar_smooth",L.T("Smooth scale"),true);
            LabelField(indicatorFields,L.T("Scale color"));var color=new DarkComboBox();StyleCombo(color,230);string[] colors={"teal","blue","amber","white"};foreach(string text in new[]{"Turquoise","Blue","Amber","White"})color.Items.Add(L.T(text));color.SelectedIndex=Math.Max(0,Array.IndexOf(colors,cfg.Get(s,"bias_bar_color","teal")));color.SelectedIndexChanged+=(a,b)=>{if(!updating&&color.SelectedIndex>=0){cfg.Set(s,"bias_bar_color",colors[color.SelectedIndex]);Changed();}};indicatorFields.Controls.Add(color);
        }
        void ApplyScreen(int width,int height,bool relative)
        {
            if(cfg==null)return;
            int oldW=Math.Max(1,cfg.Int("Settings","screen_width",1920)),oldH=Math.Max(1,cfg.Int("Settings","screen_height",1080));
            if(relative)foreach(string g in cfg.Groups())
            {
                cfg.Set(g,"osd_x",((int)Math.Round(cfg.Int(g,"osd_x",0)*(double)width/oldW)).ToString(CultureInfo.InvariantCulture));
                cfg.Set(g,"osd_y",((int)Math.Round(cfg.Int(g,"osd_y",0)*(double)height/oldH)).ToString(CultureInfo.InvariantCulture));
            }
            cfg.Set("Settings","screen_width",width.ToString(CultureInfo.InvariantCulture));cfg.Set("Settings","screen_height",height.ToString(CultureInfo.InvariantCulture));Changed();RefreshEditors();
        }
        void AutoScreen()
        {
            if(cfg==null)return;
            var monitor=Screen.FromControl(this);
            ApplyScreen(monitor.Bounds.Width,monitor.Bounds.Height,true);
            SetStatus(L.T("Разрешение монитора: ")+monitor.Bounds.Width+" × "+monitor.Bounds.Height+(dirty?L.T(" • сохраните профиль"):""));
        }
        void ScreenSize()
        {
            if(cfg==null)return;
            using(var d=AppTheme.Dialog(new Form{Text=L.T("Разрешение HUD"),Size=new Size(430,300),StartPosition=FormStartPosition.CenterParent,BackColor=PanelBg,ForeColor=Ink})){
                var panel=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(12),FlowDirection=FlowDirection.TopDown,WrapContents=false};d.Controls.Add(panel);
                var w=new NumericUpDown{Minimum=320,Maximum=16000,Width=100,Value=Math.Max(320,Math.Min(16000,cfg.Int("Settings","screen_width",1920)))};
                var h=new NumericUpDown{Minimum=200,Maximum=16000,Width=100,Value=Math.Max(200,Math.Min(16000,cfg.Int("Settings","screen_height",1080)))};
                var monitors=new DarkComboBox();StyleCombo(monitors,360);
                var screens=Screen.AllScreens;for(int i=0;i<screens.Length;i++)monitors.Items.Add(L.T("Монитор ")+(i+1)+"  •  "+screens[i].Bounds.Width+" × "+screens[i].Bounds.Height+(screens[i].Primary?L.T(" (основной)"):""));
                monitors.SelectedIndexChanged+=(s,e)=>{var bounds=screens[monitors.SelectedIndex].Bounds;w.Value=Math.Min(w.Maximum,Math.Max(w.Minimum,bounds.Width));h.Value=Math.Min(h.Maximum,Math.Max(h.Minimum,bounds.Height));};
                panel.Controls.Add(new Label{Text=L.T("Выбрать обнаруженный монитор"),ForeColor=Muted,Width=360,Height=24});panel.Controls.Add(monitors);
                panel.Controls.Add(new Label{Text=L.T("Или ввести вручную (ширина × высота)"),ForeColor=Muted,Width=360,Height=24});
                var row=Bar();row.Dock=DockStyle.None;row.Width=290;row.Height=34;row.Controls.Add(w);row.Controls.Add(new Label{Text="×",Width=20});row.Controls.Add(h);panel.Controls.Add(row);
                var relative=new ModernCheckBox{Text=L.T("Сохранить относительное положение групп"),Checked=true,ForeColor=Ink,Width=360,Height=30};panel.Controls.Add(relative);
                panel.Controls.Add(Btn(L.T("Применить"),()=>{ApplyScreen((int)w.Value,(int)h.Value,relative.Checked);d.Close();},true));d.ShowDialog(this);
            }
        }
        void Palette()
        {
            if(cfg==null)return;var colors=cfg.Get("Settings","colors","DBFFFFFF|A8FFFFFF").Split('|').ToList();
            using(var dialog=AppTheme.Dialog(new Form{Text=L.T("Палитра профиля"),BackColor=PanelBg,ForeColor=Ink,Size=new Size(410,430),StartPosition=FormStartPosition.CenterParent})){
                var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(12)};dialog.Controls.Add(flow);
                for(int i=0;i<colors.Count;i++){int index=i;var b=Btn(L.T("Цвет ")+i,()=>{});b.Width=105;b.Height=40;Color color=ParseColor(colors[i]);b.BackColor=Color.FromArgb(color.R,color.G,color.B);b.ForeColor=color.GetBrightness()>.5?Color.Black:Color.White;b.Click+=(a,e)=>{using(var cd=new ColorDialog{Color=b.BackColor,FullOpen=true})if(cd.ShowDialog()==DialogResult.OK){Color z=cd.Color;colors[index]=ParseColor(colors[index]).A.ToString("X2")+z.R.ToString("X2")+z.G.ToString("X2")+z.B.ToString("X2");b.BackColor=z;b.ForeColor=z.GetBrightness()>.5?Color.Black:Color.White;}};flow.Controls.Add(b);}
                var apply=Btn(L.T("Применить"),()=>{cfg.Set("Settings","colors",String.Join("|",colors));Changed();dialog.Close();},true);flow.Controls.Add(apply);dialog.ShowDialog(this);
            }
        }
        void ColorAssignment(string section)
        {
            if(cfg==null)return;string[] palette=cfg.Get("Settings","colors","DBFFFFFF|A8FFFFFF").Split('|');
            using(var d=AppTheme.Dialog(new Form{Text=section=="Settings"?L.T("Цветовая схема HUD"):L.T("Цвета индикатора"),Size=new Size(390,335),StartPosition=FormStartPosition.CenterParent,BackColor=PanelBg,ForeColor=Ink}))
            {
                var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};d.Controls.Add(flow);
                var separate=new ModernCheckBox{Text=L.T("Отдельные цвета для индикаторов"),Width=340,Height=30,Checked=cfg.Int("Settings","color_scheme_style",0)!=0,ForeColor=Ink};
                if(section=="Settings")flow.Controls.Add(separate);
                var selections=new Dictionary<string,ComboBox>();
                foreach(var field in new[]{Tuple.Create("name_color",L.T("Название")),Tuple.Create("value_color",L.T("Значение")),Tuple.Create("units_color",L.T("Единицы"))})
                {
                    var row=Bar();row.Dock=DockStyle.None;row.Width=335;row.Height=34;row.Controls.Add(new Label{Text=field.Item2,Width=100,Height=30,ForeColor=Ink,TextAlign=ContentAlignment.MiddleLeft});
                    var combo=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=210,DrawMode=DrawMode.OwnerDrawFixed};
                    for(int i=0;i<palette.Length;i++)combo.Items.Add(L.T("Цвет ")+i);
                    combo.SelectedIndex=Math.Max(0,Math.Min(palette.Length-1,cfg.Int(section,field.Item1,0)));
                    combo.DrawItem+=(s,e)=>{if(e.Index<0)return;Color z=ParseColor(palette[e.Index]);using(var b=new SolidBrush(Field))e.Graphics.FillRectangle(b,e.Bounds);using(var b=new SolidBrush(Color.FromArgb(z.R,z.G,z.B)))e.Graphics.FillRectangle(b,e.Bounds.X+4,e.Bounds.Y+3,24,e.Bounds.Height-6);TextRenderer.DrawText(e.Graphics,combo.Items[e.Index].ToString(),combo.Font,new Rectangle(e.Bounds.X+35,e.Bounds.Y,e.Bounds.Width-35,e.Bounds.Height),Ink,TextFormatFlags.VerticalCenter);};
                    selections.Add(field.Item1,combo);row.Controls.Add(combo);flow.Controls.Add(row);
                }
                flow.Controls.Add(Btn(L.T("Применить"),()=>{if(section=="Settings")cfg.Set("Settings","color_scheme_style",separate.Checked?"1":"0");foreach(var selection in selections)cfg.Set(section,selection.Key,selection.Value.SelectedIndex.ToString(CultureInfo.InvariantCulture));Changed();RefreshEditors();d.Close();},true));
                d.ShowDialog(this);
            }
        }
        static Color ParseColor(string s){uint n;return UInt32.TryParse(s,NumberStyles.HexNumber,CultureInfo.InvariantCulture,out n)?Color.FromArgb(unchecked((int)n)):Color.White;}
        void AddGroup()
        {
            if(cfg==null)return;int n=0;while(cfg.Groups().Contains("Group"+n))n++;string g="Group"+n;
            foreach(var pair in new[]{"name=Group "+(n+1),"show_name=0","show_sub_group_number=0","osd_x=100","osd_y=100","osd_font_scale=1","osd_font_units_scale=0.75","layout=0","num_columns=1","column_gap=1","value_gap=9","frame=0","frame_line_width=0","color=0"}){int idx=pair.IndexOf('=');cfg.Set(g,pair.Substring(0,idx),pair.Substring(idx+1));}
            selectedGroup=g;Changed();RefreshEditors();
        }
        void RemoveGroup(){if(cfg==null||selectedGroup==null)return;if(cfg.Groups().Count<=1)throw new Exception(L.T("Оставьте хотя бы одну группу."));if(selectedGroup!=cfg.Groups().OrderBy(x=>Int32.Parse(x.Substring(5))).Last())throw new Exception(L.T("Можно удалить последнюю пустую группу, чтобы сохранить порядок идентификаторов групп."));if(cfg.Indicators().Any(i=>"Group"+cfg.Get(i,"group_id","0")==selectedGroup))throw new Exception(L.T("Сначала перенесите индикаторы в другую группу."));if(MessageBox.Show(this,L.T("Удалить пустую группу?"),"BIAS HUD",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;cfg.RemoveSection(selectedGroup);selectedGroup=cfg.Groups().FirstOrDefault();Changed();RefreshEditors();}
        void AddIndicator()
        {
            if(cfg==null||selectedGroup==null)return;
            var available=new HashSet<string>(Labels.Keys.Concat(TelemetryValues.Catalog));foreach(string f in Directory.GetFiles(Path.Combine(root,"Profiles"),"*.cfg"))try{foreach(string x in new Config(f).Indicators())available.Add(x);}catch{}
            using(var d=AppTheme.Dialog(new Form{Text=L.T("Каталог индикаторов"),Size=new Size(720,520),StartPosition=FormStartPosition.CenterParent,BackColor=PanelBg,ForeColor=Ink})){
                var list=new ListBox{Dock=DockStyle.Fill,BackColor=Field,ForeColor=Ink,BorderStyle=BorderStyle.None};
                var search=new TextBox{Dock=DockStyle.Top,BackColor=Field,ForeColor=Ink};var label=new Label{Text=L.T("Telemetry availability snapshot"),Dock=DockStyle.Top,ForeColor=Muted,Height=28};
                var only=new ModernCheckBox{Text=L.T("Available only"),Dock=DockStyle.Top,Height=28,ForeColor=Ink};var details=new Label{Dock=DockStyle.Bottom,Height=52,ForeColor=Muted,Padding=new Padding(8,3,8,3)}; Action filter=()=>{list.Items.Clear();foreach(string id in available.Except(cfg.Indicators()).Where(i=>i.IndexOf(search.Text,StringComparison.OrdinalIgnoreCase)>=0||NameOf(i).IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0).OrderBy(NameOf)){string status=TelemetryValues.Availability(id,sample,fuel);if(!only.Checked||status=="Live data")list.Items.Add(new IndicatorItem{Id=id,Status=status});}};
                search.TextChanged+=(s,e)=>filter();only.CheckedChanged+=(s,e)=>filter();list.SelectedIndexChanged+=(a,b)=>{var item=list.SelectedItem as IndicatorItem;details.Text=item==null?"":L.T(TelemetryValues.Explanation(item.Id,item.Status));};filter();
                var button=Btn(L.T("Добавить выбранный"),()=>{if(list.SelectedItem!=null){string id=((IndicatorItem)list.SelectedItem).Id;var names=cfg.Indicators();names.Add(id);cfg.SetIndicators(names);cfg.Set(id,"in_osd","1");cfg.Set(id,"in_log","1");cfg.Set(id,"group_id",selectedGroup.Substring(5));cfg.Set(id,"hide_if_unavailable","0");foreach(string key in new[]{"name_color","value_color","units_color"})cfg.Set(id,key,"0");selectedIndicator=id;Changed();RefreshEditors();d.Close();}},true);button.Dock=DockStyle.Bottom;d.Controls.Add(list);d.Controls.Add(details);d.Controls.Add(button);d.Controls.Add(only);d.Controls.Add(search);d.Controls.Add(label);d.ShowDialog(this);
            }
        }
        void ToggleIndicator(){if(cfg==null||selectedIndicator==null)return;cfg.Set(selectedIndicator,"in_osd",cfg.Int(selectedIndicator,"in_osd",1)==0?"1":"0");Changed();RefreshEditors();}
        void RemoveIndicator(){if(cfg==null||selectedIndicator==null)return;if(MessageBox.Show(this,L.T("Удалить ")+NameOf(selectedIndicator)+L.T(" из профиля?"),"BIAS HUD",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;var names=cfg.Indicators();names.Remove(selectedIndicator);cfg.SetIndicators(names);cfg.RemoveSection(selectedIndicator);selectedIndicator=names.FirstOrDefault();Changed();RefreshEditors();}
        void MoveIndicator(int delta){if(cfg==null||selectedIndicator==null)return;var names=cfg.Indicators();int i=names.IndexOf(selectedIndicator),j=i+delta;if(i<0||j<0||j>=names.Count)return;names.RemoveAt(i);names.Insert(j,selectedIndicator);cfg.SetIndicators(names);Changed();RefreshEditors();}

        void Save()
        {
            if(cfg==null||!dirty)return;
            if(!File.ReadAllBytes(path).SequenceEqual(diskBytes))throw new Exception(L.T("Файл изменился после загрузки. Обновите профиль перед сохранением."));
            string backup=path+".backup-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");string temp=path+".studio-"+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllBytes(temp,cfg.Bytes());File.Replace(temp,path,backup);cfg=new Config(path);diskBytes=cfg.Original;lastBytes=diskBytes;dirty=false;SetStatus(L.T("Сохранено. Резервная копия: ")+Path.GetFileName(backup));UpdateState();}finally{if(File.Exists(temp))File.Delete(temp);}
        }

        sealed class Canvas : Control
        {
            readonly DisplayMotion values=new DisplayMotion(); readonly FluidScale fluid=new FluidScale(); readonly System.Windows.Forms.Timer fluidTimer=new System.Windows.Forms.Timer{Interval=16};
            readonly Studio owner; readonly Dictionary<string,RectangleF> boxes=new Dictionary<string,RectangleF>();
            readonly Dictionary<string,RectangleF> rows=new Dictionary<string,RectangleF>();
            RectangleF screen;float scale,zoom=1f,panX,panY;string dragging,dragIndicator;PointF delta;Point start,lastPan;bool moved,panning,resizing;float dragScale;
            public Canvas(Studio o){owner=o;DoubleBuffered=true;BackColor=Color.FromArgb(13,18,26);Cursor=Cursors.Default;SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);TabStop=true;fluidTimer.Tick+=(a,b)=>{if(Visible){foreach(var r in boxes.Values)Invalidate(Rectangle.Ceiling(RectangleF.Inflate(r,3,3)));if(!fluid.Active&&!values.Active)fluidTimer.Stop();}else fluidTimer.Stop();};Disposed+=(a,b)=>fluidTimer.Dispose();}
            static Color Slot(Config c,string[] palette,string id,string key)
            {
                int ci=c.Int("Settings",key,0);if(c.Int("Settings","color_scheme_style",0)!=0)ci=c.Int(id,key,ci);
                return ci>=0&&ci<palette.Length?ParseColor(palette[ci]):Color.White;
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;boxes.Clear();rows.Clear();var c=owner.cfg;if(c==null)return;
                int sw=Math.Max(1,c.Int("Settings","screen_width",1920)),sh=Math.Max(1,c.Int("Settings","screen_height",1080));
                scale=Math.Max(.01f,Math.Min((Width-24f)/sw,(Height-24f)/sh))*zoom;screen=new RectangleF((Width-sw*scale)/2+panX,(Height-sh*scale)/2+panY,sw*scale,sh*scale);
                using(var brush=new LinearGradientBrush(screen,Color.FromArgb(33,48,62),Color.FromArgb(14,22,32),90))g.FillRectangle(brush,screen);
                if(owner.usePreviewPhoto&&owner.cockpitPhoto!=null){var gsPhoto=g.Save();g.SetClip(screen);Studio.DrawCover(g,owner.cockpitPhoto,screen);using(var dark=new SolidBrush(Color.FromArgb(92,9,14,20)))g.FillRectangle(dark,screen);g.Restore(gsPhoto);}if(owner.snap.Checked||owner.cockpitPhoto==null||!owner.usePreviewPhoto)using(var pen=new Pen(Color.FromArgb(45,65,84))){for(int i=1;i<8;i++){float x=screen.X+i*screen.Width/8;g.DrawLine(pen,x,screen.Y,x,screen.Bottom);}for(int i=1;i<5;i++){float y=screen.Y+i*screen.Height/5;g.DrawLine(pen,screen.X,y,screen.Right,y);}g.DrawRectangle(pen,screen.X,screen.Y,screen.Width,screen.Height);}
                var palette=c.Get("Settings","colors","DBFFFFFF|A8FFFFFF").Split('|');var names=c.Indicators();
                var gs=g.Save();g.SetClip(screen);if(c.Int("Settings","bias_safe_zones",1)!=0)HudWindow.DrawReserved(g,screen,null);
                foreach(string group in c.Groups()){
                    float x=screen.X+c.Int(group,"osd_x",0)*scale,y=screen.Y+c.Int(group,"osd_y",0)*scale;
                    int columns=Math.Max(1,Math.Min(16,c.Int(group,"num_columns",1)));
                    float font=Math.Max(10,Math.Min(36,c.Num(group,"osd_font_scale",1)*20*scale)),row=font*1.4f+Math.Max(2,c.Int(group,"value_gap",9)*scale);
                    var entries=names.Where(i=>"Group"+c.Get(i,"group_id","0")==group&&c.Int(i,"in_osd",1)!=0).ToList();
                    if((c.Get("Settings","bias_hud_style","glass")=="glass"||c.Get("Settings","bias_hud_style","glass")=="avionics")){
                        var cardValues=entries.Select(id=>Tuple.Create(id,values.Render(c,id,c.Int(id,"precision",1),owner.CurrentHud(),owner.fuel,owner.demo.Checked))).ToList();
                        boxes[group]=GlassWidgets.Draw(g,c,group,cardValues,x,y,scale,NameOf,true,group==owner.selectedGroup,owner.selectedIndicator,rows,false,c.Int("Settings","bias_smooth_values",1)!=0?null:fluid,id=>c.Int(id,"bias_bar_smooth",1)!=0?values.Render(c,id,6,owner.CurrentHud(),owner.fuel,owner.demo.Checked):TelemetryValues.Render(id,6,owner.CurrentHud(),owner.fuel,owner.demo.Checked));if((fluid.Active||values.Active)&&!fluidTimer.Enabled&&!owner.IsDisposed)fluidTimer.Start();continue;
                    }
                    if(entries.Any(i=>c.Int(i,"bias_bar",0)!=0))row+=font*.55f;
                    float cell=Math.Max(100,font*(entries.Count==0?16:Math.Max(16,entries.Max(i=>NameOf(i).Length)*0.66f+9)))+(entries.Any(i=>c.Int(i,"bias_bar",0)!=0&&FluidScale.Orientation(c,i)=="radial")?font*2.5f:0),w=cell*columns+12,h=Math.Max(32,(float)Math.Ceiling(entries.Count/(double)columns)*row+29);
                    var r=new RectangleF(x,y,w,h);boxes[group]=r;bool selected=group==owner.selectedGroup;
                    string style=c.Get("Settings","bias_hud_style","glass");if(style!="minimal"||selected)using(var fill=new SolidBrush(style=="glass"?Color.FromArgb(220,20,33,43):Color.FromArgb(180,14,21,30)))g.FillRectangle(fill,r);if(style=="glass")using(var a=new SolidBrush(Accent))g.FillRectangle(a,r.X+1,r.Y+1,3,Math.Max(1,r.Height-2));
                    using(var pen=new Pen(selected?Accent:Color.FromArgb(92,112,137),selected?2:1))g.DrawRectangle(pen,r.X,r.Y,r.Width,r.Height);
                    using(var title=new Font("Segoe UI Semibold",9))using(var br=new SolidBrush(selected?Accent:Muted))g.DrawString(c.Get(group,"name",group),title,br,x+6,y+4);
                    using(var f=new Font("Segoe UI",font,GraphicsUnit.Pixel))using(var unitFont=new Font("Segoe UI",Math.Max(7,Math.Min(40,font*c.Num(group,"osd_font_units_scale",0.75f))),GraphicsUnit.Pixel))using(var fmt=StringFormat.GenericTypographic){
                        for(int j=0;j<entries.Count;j++){
                            int col=j%columns,rr=j/columns;string id=entries[j];RectangleF hit=new RectangleF(x+6+col*cell,y+23+rr*row,cell-5,row);rows[id]=hit;
                            Color nameColor=Slot(c,palette,id,"name_color"),valueColor=Slot(c,palette,id,"value_color"),unitColor=Slot(c,palette,id,"units_color");
                            string value=values.Render(c,id,c.Int(id,"precision",1),owner.CurrentHud(),owner.fuel,owner.demo.Checked);
                            if(id==owner.selectedIndicator){using(var sel=new SolidBrush(Color.FromArgb(75,69,205,185)))g.FillRectangle(sel,hit);}
                            string name=NameOf(id),units="";int comma=name.LastIndexOf(", ",StringComparison.Ordinal);if(comma>0){units=name.Substring(comma+2);name=name.Substring(0,comma);}
                            if(c.Int(id,"bias_show_label",1)==0)name="";float xx=hit.X;using(var br=new SolidBrush(nameColor))g.DrawString(name,f,br,new PointF(xx,hit.Y),fmt);
                            xx+=g.MeasureString(name,f,Int32.MaxValue,fmt).Width+5;
                            using(var br=new SolidBrush(valueColor))g.DrawString(value,f,br,new PointF(xx,hit.Y),fmt);
                            xx+=g.MeasureString(value,f,Int32.MaxValue,fmt).Width+4;
                            using(var br=new SolidBrush(unitColor))g.DrawString(units,unitFont,br,new PointF(xx,hit.Y+(font-unitFont.Size)*0.4f),fmt);
                            FluidScale.Draw(g,c,id,c.Int(id,"bias_bar_smooth",1)!=0?values.Render(c,id,6,owner.CurrentHud(),owner.fuel,owner.demo.Checked):TelemetryValues.Render(id,6,owner.CurrentHud(),owner.fuel,owner.demo.Checked),hit,font,c.Int("Settings","bias_smooth_values",1)!=0?null:fluid);if((fluid.Active||values.Active)&&!fluidTimer.Enabled)fluidTimer.Start();
                        }
                    }
                }if(c.Int("Settings","bias_safe_zones",1)!=0)HudWindow.DrawReserved(g,screen,boxes.Values);if(values.Active&&!fluidTimer.Enabled)fluidTimer.Start();g.Restore(gs);
            }
            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);if(owner.cfg==null)return;Focus();
                if(e.Button==MouseButtons.Middle){panning=true;lastPan=e.Location;Capture=true;Cursor=Cursors.Hand;return;}
                if(e.Button!=MouseButtons.Left||!screen.Contains(e.Location))return;
                start=e.Location;moved=false;dragIndicator=null;resizing=false;
                foreach(var pair in boxes.Reverse())if(pair.Value.Contains(e.Location))
                {
                    dragging=pair.Key;resizing=(owner.cfg.Get("Settings","bias_hud_style","glass")=="glass"||owner.cfg.Get("Settings","bias_hud_style","glass")=="avionics")&&Math.Abs(e.X-pair.Value.Right)<9&&Math.Abs(e.Y-pair.Value.Bottom)<9;dragScale=owner.cfg.Num(dragging,"osd_font_scale",1);delta=new PointF(e.X-pair.Value.X,e.Y-pair.Value.Y);owner.selectedGroup=dragging;
                    foreach(var item in rows.Reverse())if("Group"+owner.cfg.Get(item.Key,"group_id","0")==dragging&&item.Value.Contains(e.Location))
                    {
                        owner.selectedIndicator=item.Key;
                        if((ModifierKeys&Keys.Shift)==0)
                        {
                            int count=owner.cfg.Indicators().Count(i=>"Group"+owner.cfg.Get(i,"group_id","0")==dragging);
                            if(count>1&&!resizing){dragIndicator=item.Key;delta=new PointF(e.X-item.Value.X+6,e.Y-item.Value.Y+23);}
                        }
                        break;
                    }
                    owner.RefreshEditors();Capture=true;Cursor=Cursors.SizeAll;break;
                }
            }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);if(panning){panX+=e.X-lastPan.X;panY+=e.Y-lastPan.Y;lastPan=e.Location;Invalidate();return;}if(dragging==null||scale<=0)return;
                if(!moved&&Math.Abs(e.X-start.X)+Math.Abs(e.Y-start.Y)<5)return;
                var c=owner.cfg;if(resizing){float factor=(float)Math.Exp((e.X-start.X+e.Y-start.Y)/160.0);c.Set(dragging,"osd_font_scale",HudWindow.Resized(dragScale,factor).ToString("0.00",CultureInfo.InvariantCulture));moved=true;owner.Changed(false);return;}int x=(int)Math.Round((e.X-delta.X-screen.X)/scale),y=(int)Math.Round((e.Y-delta.Y-screen.Y)/scale);
                if(owner.snap.Checked){x=(int)Math.Round(x/10.0)*10;y=(int)Math.Round(y/10.0)*10;}
                x=Math.Max(0,Math.Min(c.Int("Settings","screen_width",1920)-1,x));y=Math.Max(0,Math.Min(c.Int("Settings","screen_height",1080)-1,y));
                if(!moved&&dragIndicator!=null)dragging=GroupEditing.Detach(c,dragIndicator,x,y);
                moved=true;owner.selectedGroup=dragging;c.Set(dragging,"osd_x",x.ToString(CultureInfo.InvariantCulture));c.Set(dragging,"osd_y",y.ToString(CultureInfo.InvariantCulture));owner.Changed(false);
            }
            void FinishDrag()
            {
                if(dragging==null)return;dragging=null;dragIndicator=null;resizing=false;Cursor=Cursors.Default;
                if(moved)owner.Changed();owner.RefreshEditors();moved=false;
            }
            protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);panning=false;FinishDrag();Capture=false;Cursor=Cursors.Default;}
            protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture){panning=false;FinishDrag();}}
            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);if(owner.cfg==null||dragging!=null)return;
                float next=Math.Max(0.75f,Math.Min(3f,zoom*(e.Delta>0?1.2f:1f/1.2f))),ratio=next/zoom;
                panX=e.X-Width/2f-(e.X-Width/2f-panX)*ratio;panY=e.Y-Height/2f-(e.Y-Height/2f-panY)*ratio;zoom=next;Invalidate();
            }
            public void Fit(){zoom=1;panX=panY=0;Invalidate();}
            public void TestDrag()
            {
                var target=rows.First(p=>owner.cfg.Indicators().Count(i=>owner.cfg.Get(i,"group_id","0")==owner.cfg.Get(p.Key,"group_id","0"))>1);
                int x=(int)(target.Value.X+4),y=(int)(target.Value.Y+4);
                OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
                OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,x+60,y+40,0));
                OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x+60,y+40,0));
            }
        }
    }
}


