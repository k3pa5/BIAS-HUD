using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BiasHudStudio
{
    // Independent desktop window. No game-process access, injection, hooks or game-input simulation.
    sealed class HudWindow : Form
    {
        static readonly Color KeyColor=Color.FromArgb(255,0,255);
        static readonly Color Accent=Color.FromArgb(69,205,185);
        readonly Func<Config> config; readonly Func<FlightSample> sample; readonly Func<bool> demo;
        readonly DisplayMotion values=new DisplayMotion();readonly FluidScale fluid=new FluidScale();readonly System.Windows.Forms.Timer fluidTimer=new System.Windows.Forms.Timer{Interval=16};
        readonly FuelEstimate fuel; readonly Func<string,string> label; readonly Action<Config> apply;
        readonly Dictionary<string,RectangleF> boxes=new Dictionary<string,RectangleF>();readonly Dictionary<string,RectangleF> rows=new Dictionary<string,RectangleF>();
        readonly FlowLayoutPanel controls=new FlowLayoutPanel();
        readonly Stack<byte[]> undo=new Stack<byte[]>(); readonly HashSet<string> selected=new HashSet<string>(); readonly Dictionary<string,Point> origins=new Dictionary<string,Point>();
        Config draft; string active; bool resize; Point start; float oldScale; int oldX,oldY; float sx,sy,fs;
        public bool Editing{get{return draft!=null;}}
        public HudWindow(Func<Config> cfg,Func<FlightSample> s,Func<bool> d,FuelEstimate f,Func<string,string> name,Action<Config> commit,Screen screen)
        {
            config=cfg;sample=s;demo=d;fuel=f;label=name;apply=commit;
            FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;Bounds=screen.Bounds;
            ShowInTaskbar=false;TopMost=true;BackColor=KeyColor;TransparencyKey=KeyColor;DoubleBuffered=true;KeyPreview=true;
            controls.AutoSize=true;controls.BackColor=Color.FromArgb(20,29,39);controls.Padding=new Padding(8);controls.WrapContents=false;controls.Location=new Point(12,12);
            AddButton("Apply HUD layout",()=>EndEdit(true));AddButton("Cancel HUD layout",()=>EndEdit(false));AddButton("Undo HUD move",UndoMove);
            controls.Controls.Add(new Label{Text=L.T("Drag groups; resize using corner"),ForeColor=Color.White,AutoSize=true,Margin=new Padding(6,9,6,0)});
            Controls.Add(controls);controls.Visible=false;UpdateOpacity();fluidTimer.Tick+=(a,b)=>{if(Visible){foreach(var r in boxes.Values)Invalidate(Rectangle.Ceiling(RectangleF.Inflate(r,3,3)));if(!fluid.Active&&!values.Active)fluidTimer.Stop();}else fluidTimer.Stop();};Disposed+=(a,b)=>fluidTimer.Dispose();
        }
        void AddButton(string title,Action action){var b=new Button{Text=L.T(title),AutoSize=true,Height=32,BackColor=Color.FromArgb(44,59,76),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};b.Click+=(s,e)=>action();controls.Controls.Add(b);}
        protected override bool ShowWithoutActivation{get{return !Editing;}}
        protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x80;if(!Editing)p.ExStyle|=0x20|0x08000000;return p;}}
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int i,int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        void SetInput(bool edit){if(!IsHandleCreated)return;int v=GetWindowLong(Handle,-20);v=edit?v&~(0x20|0x08000000):v|0x20|0x08000000;SetWindowLong(Handle,-20,v);SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x1|0x2|0x10|0x20);if(edit){Activate();Focus();}}
        protected override void WndProc(ref Message m){if(m.Msg==0x84&&!Editing){m.Result=new IntPtr(-1);return;}base.WndProc(ref m);}
        public void UpdateOpacity(){var c=draft??config();if(c!=null)Opacity=Editing?1:Clamp(c.Num("Settings","bias_hud_opacity",1),.2f,1);}
        public void BeginEdit(){if(Editing||config()==null)return;draft=new Config(config().Bytes());undo.Clear();selected.Clear();controls.Visible=true;UpdateOpacity();SetInput(true);Invalidate();}
        public void EndEdit(bool save){if(!Editing)return;var c=draft;draft=null;active=null;Capture=false;controls.Visible=false;SetInput(false);if(save)apply(c);selected.Clear();UpdateOpacity();Invalidate();}
        public void UndoMove(){if(Editing&&undo.Count>0){draft=new Config(undo.Pop());active=null;Invalidate();}}
        protected override bool ProcessCmdKey(ref Message msg,Keys k){if(Editing){if(k==Keys.Escape){EndEdit(false);return true;}if(k==Keys.Enter){EndEdit(true);return true;}if(k==(Keys.Control|Keys.Z)){UndoMove();return true;}}return base.ProcessCmdKey(ref msg,k);}
        static float Clamp(float v,float lo,float hi){return Math.Max(lo,Math.Min(hi,v));}
        public static Point ProfilePoint(Point screen,float xScale,float yScale){return new Point((int)Math.Round(screen.X/xScale),(int)Math.Round(screen.Y/yScale));}
        public static float Resized(float start,float ratio){return Clamp(start*ratio,.1f,8f);}
        static Color ColorSlot(Config c,string group,string id,string key){
            var palette=c.Get("Settings","colors","DBFFFFFF|A8FFFFFF").Split('|');
            int i=c.Int("Settings",key,0);if(c.Int("Settings","color_scheme_style",0)!=0)i=c.Int(id,key,i);
            uint n; if(i>=0&&i<palette.Length&&UInt32.TryParse(palette[i],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out n)){var col=Color.FromArgb(unchecked((int)n));return Color.FromArgb(col.R,col.G,col.B);}
            return Color.White;
        }
        // Approximate reservations from a typical 16:9 interface; not game detection.
        public static IEnumerable<RectangleF> Reserved(RectangleF screen){
            float[,] zones={{0f,0f,.26f,.37f},{0f,.38f,.17f,.25f},{.34f,0f,.32f,.08f},{.86f,0f,.14f,.22f},{.75f,.41f,.25f,.40f},{.31f,.88f,.38f,.12f},{.38f,.32f,.24f,.35f}};
            for(int i=0;i<zones.GetLength(0);i++)yield return new RectangleF(screen.X+screen.Width*zones[i,0],screen.Y+screen.Height*zones[i,1],screen.Width*zones[i,2],screen.Height*zones[i,3]);
        }
        public static void DrawReserved(Graphics g,RectangleF screen,IEnumerable<RectangleF> widgets){
            var areas=Reserved(screen).ToArray();
            if(widgets==null){using(var fill=new SolidBrush(Color.FromArgb(46,235,154,73)))using(var edge=new Pen(Color.FromArgb(160,235,154,73),1)){edge.DashStyle=DashStyle.Dash;foreach(var r in areas){g.FillRectangle(fill,r);g.DrawRectangle(edge,r.X,r.Y,r.Width,r.Height);}}}
            else using(var warning=new Pen(Color.FromArgb(255,176,77),2)){foreach(var r in widgets)if(!screen.Contains(r)||areas.Any(z=>z.IntersectsWith(r)))g.DrawRectangle(warning,r.X,r.Y,r.Width,r.Height);}
        }
        public static bool Supported(string id){return TelemetryValues.Supported(id);}
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);boxes.Clear();rows.Clear();var c=draft??config();if(c==null)return;var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.SingleBitPerPixelGridFit;
            sx=Width/(float)Math.Max(1,c.Int("Settings","screen_width",1920));sy=Height/(float)Math.Max(1,c.Int("Settings","screen_height",1080));fs=Math.Min(sx,sy);
            bool showDemo=demo(),showExample=Editing||showDemo;string style=c.Get("Settings","bias_hud_style","glass");
            if(Editing){using(var pen=new Pen(Color.FromArgb(72,113,127))){pen.DashStyle=DashStyle.Dash;g.DrawLine(pen,Width/2,0,Width/2,Height);g.DrawLine(pen,0,Height/2,Width,Height/2);}}
            if(Editing&&c.Int("Settings","bias_safe_zones",1)!=0)DrawReserved(g,ClientRectangle,null);
            foreach(string group in c.Groups()){
                float x=c.Int(group,"osd_x",0)*sx,y=c.Int(group,"osd_y",0)*sy;
                float px=Clamp(20*c.Num(group,"osd_font_scale",1)*fs,8,180);
                var entries=c.Indicators().Where(i=>"Group"+c.Get(i,"group_id","0")==group&&c.Int(i,"in_osd",1)!=0).ToArray();
                var rendered=new List<Tuple<string,string>>();
                foreach(var id in entries){string value=values.Render(c,id,c.Int(id,"precision",1),sample(),fuel,showExample);if(!TelemetryValues.ShouldDraw(c,id,value,showExample))continue;rendered.Add(Tuple.Create(id,value));}
                if(rendered.Count==0&&!Editing)continue;
                if(style=="glass"||style=="avionics"){boxes[group]=GlassWidgets.Draw(g,c,group,rendered,x,y,fs,label,Editing,selected.Contains(group),null,rows,true,c.Int("Settings","bias_smooth_values",1)!=0?null:fluid,id=>c.Int(id,"bias_bar_smooth",1)!=0?values.Render(c,id,6,sample(),fuel,showExample):TelemetryValues.Render(id,6,sample(),fuel,showExample));if((fluid.Active||values.Active)&&!fluidTimer.Enabled)fluidTimer.Start();continue;}
                using(var font=new Font("Segoe UI",px,GraphicsUnit.Pixel))using(var fmt=StringFormat.GenericTypographic){
                    int cols=Math.Max(1,Math.Min(16,c.Int(group,"num_columns",1)));float gap=Math.Max(2,c.Int(group,"value_gap",9)*fs),h=px*1.35f+gap+(rendered.Any(r=>c.Int(r.Item1,"bias_bar",0)!=0)?px*.55f:0);
                    float cell=Math.Max(px*5,rendered.Count==0?px*9:rendered.Max(r=>g.MeasureString(label(r.Item1)+"  "+r.Item2,font,Int32.MaxValue,fmt).Width)+30)+(rendered.Any(r=>c.Int(r.Item1,"bias_bar",0)!=0&&FluidScale.Orientation(c,r.Item1)=="radial")?px*2.5f:0);
                    bool title=Editing||c.Int(group,"show_name",0)!=0;float th=title?px*1.4f:0;
                    var bounds=new RectangleF(x,y,cell*cols+12,Math.Max(h,(float)Math.Ceiling(rendered.Count/(double)cols)*h+th+12));boxes[group]=bounds;
                    if(Editing||style=="glass"||(style!="minimal"&&c.Int(group,"frame",0)!=0)){using(var b=new SolidBrush(style=="glass"?Color.FromArgb(20,33,43):Color.FromArgb(22,31,42)))g.FillRectangle(b,bounds);using(var p=new Pen(Editing?(selected.Contains(group)?Color.Gold:Accent):style=="glass"?Color.FromArgb(55,102,105):Color.White,Editing?2:1))g.DrawRectangle(p,bounds.X,bounds.Y,bounds.Width,bounds.Height);if(style=="glass"&&!Editing)using(var a=new SolidBrush(Accent))g.FillRectangle(a,bounds.X+1,bounds.Y+1,3,Math.Max(1,bounds.Height-2));}
                    if(title)using(var b=new SolidBrush(Accent))g.DrawString(c.Get(group,"name",group),font,b,x+5,y+3);
                    for(int i=0;i<rendered.Count;i++){var r=rendered[i];float xx=x+6+(i%cols)*cell, yy=y+5+th+(i/cols)*h;rows[r.Item1]=new RectangleF(xx,yy,cell-5,h);string n=c.Int(r.Item1,"bias_show_label",1)==0?"":label(r.Item1);float nw=g.MeasureString(n,font,Int32.MaxValue,fmt).Width;using(var shadow=new SolidBrush(Color.Black)){g.DrawString(n,font,shadow,xx+1,yy+1,fmt);g.DrawString(r.Item2,font,shadow,xx+nw+9,yy+1,fmt);}using(var b=new SolidBrush(ColorSlot(c,group,r.Item1,"name_color")))g.DrawString(n,font,b,xx,yy,fmt);using(var b=new SolidBrush(ColorSlot(c,group,r.Item1,"value_color")))g.DrawString(r.Item2,font,b,xx+nw+8,yy,fmt);if(c.Int(r.Item1,"bias_bar",0)!=0)FluidScale.Draw(g,c,r.Item1,c.Int(r.Item1,"bias_bar_smooth",1)!=0?values.Render(c,r.Item1,6,sample(),fuel,showExample):TelemetryValues.Render(r.Item1,6,sample(),fuel,showExample),new RectangleF(xx,yy,cell-5,h),px,c.Int("Settings","bias_smooth_values",1)!=0?null:fluid);}
                    if((fluid.Active||values.Active)&&!fluidTimer.Enabled)fluidTimer.Start();
                    if(Editing){using(var b=new SolidBrush(Accent))g.FillRectangle(b,bounds.Right-12,bounds.Bottom-12,12,12);}
                }
            }
            if(Editing&&c.Int("Settings","bias_safe_zones",1)!=0)DrawReserved(g,ClientRectangle,boxes.Values);
            if(showDemo||Editing){using(var f=new Font("Segoe UI Semibold",12))using(var b=new SolidBrush(Accent))g.DrawString(L.T("DEMO / layout preview"),f,b,12,Math.Max(55,Height-35));}
        }
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(!Editing||e.Button!=MouseButtons.Left)return;
            if((ModifierKeys&Keys.Alt)!=0){foreach(var row in rows){if(!row.Value.Contains(e.Location))continue;string g="Group"+draft.Get(row.Key,"group_id","0");if(draft.Indicators().Count(i=>"Group"+draft.Get(i,"group_id","0")==g)>1){undo.Push(draft.Bytes());var pos=ProfilePoint(Point.Round(row.Value.Location),sx,sy);GroupEditing.Detach(draft,row.Key,pos.X,pos.Y);Invalidate();return;}}}
            foreach(var pair in boxes.Reverse())if(pair.Value.Contains(e.Location)){active=pair.Key;if((ModifierKeys&Keys.Control)!=0){if(!selected.Add(active)){selected.Remove(active);active=null;Invalidate();return;}}else if(!selected.Contains(active)){selected.Clear();selected.Add(active);}origins.Clear();foreach(var id in selected)origins[id]=new Point(draft.Int(id,"osd_x",0),draft.Int(id,"osd_y",0));start=e.Location;oldX=draft.Int(active,"osd_x",0);oldY=draft.Int(active,"osd_y",0);oldScale=draft.Num(active,"osd_font_scale",1);resize=e.X>=pair.Value.Right-16&&e.Y>=pair.Value.Bottom-16;undo.Push(draft.Bytes());Capture=true;Invalidate();break;}}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(!Editing||active==null)return;
            if(resize){float ratio=(float)Math.Exp((e.X-start.X+e.Y-start.Y)/250.0);draft.Set(active,"osd_font_scale",Resized(oldScale,ratio).ToString("0.00",CultureInfo.InvariantCulture));}
            else{var d=ProfilePoint(new Point(e.X-start.X,e.Y-start.Y),sx,sy);foreach(var o in origins){int x=(int)Clamp(o.Value.X+d.X,0,Math.Max(0,draft.Int("Settings","screen_width",1920)-30));int y=(int)Clamp(o.Value.Y+d.Y,0,Math.Max(0,draft.Int("Settings","screen_height",1080)-30));if((ModifierKeys&Keys.Shift)!=0){x=(int)Math.Round(x/10.0)*10;y=(int)Math.Round(y/10.0)*10;}draft.Set(o.Key,"osd_x",x.ToString(CultureInfo.InvariantCulture));draft.Set(o.Key,"osd_y",y.ToString(CultureInfo.InvariantCulture));}}Invalidate();}
        public void RenderAvionicsPreview(string dest){Size=new Size(1280,720);using(var b=new Bitmap(Width,Height))using(var g=Graphics.FromImage(b)){g.Clear(Color.FromArgb(24,43,56));using(var im=AssetLibrary.Embedded(true)){if(im!=null)g.DrawImage(im,0,0,Width,Height);}OnPaint(new PaintEventArgs(g,ClientRectangle));b.Save(dest,System.Drawing.Imaging.ImageFormat.Png);}}
        public void RenderDemo(string dest){Size=new Size(960,540);using(var b=new Bitmap(Width,Height))using(var g=Graphics.FromImage(b)){g.Clear(KeyColor);OnPaint(new PaintEventArgs(g,ClientRectangle));b.Save(dest);}}
        public void TestLayout(string dest){Size=new Size(960,540);BeginEdit();using(var b=new Bitmap(Width,Height))using(var g=Graphics.FromImage(b)){g.Clear(KeyColor);OnPaint(new PaintEventArgs(g,ClientRectangle));var r=boxes.First();var id=r.Key;int x=(int)r.Value.X+4,y=(int)r.Value.Y+4;int prior=draft.Int(id,"osd_x",0);OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,x+40,y+20,0));OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x+40,y+20,0));if(draft.Int(id,"osd_x",0)<=prior)throw new Exception("HUD move");UndoMove();if(draft.Int(id,"osd_x",0)!=prior)throw new Exception("HUD undo");OnPaint(new PaintEventArgs(g,ClientRectangle));r=boxes.First();x=(int)r.Value.Right-3;y=(int)r.Value.Bottom-3;float old=draft.Num(id,"osd_font_scale",1);OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,x+50,y+30,0));OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,x+50,y+30,0));if(draft.Num(id,"osd_font_scale",1)<=old)throw new Exception("HUD resize");g.Clear(KeyColor);OnPaint(new PaintEventArgs(g,ClientRectangle));b.Save(dest);EndEdit(true);}}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);active=null;Capture=false;}
        protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)active=null;}
    }
}


