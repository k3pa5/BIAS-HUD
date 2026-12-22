using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
namespace BiasHudStudio {
    static class GlassWidgets {
        static readonly Color Accent=Color.FromArgb(74,226,194), Border=Color.FromArgb(68,95,107);
        public static GraphicsPath Round(RectangleF r,float radius) {
            var p=new GraphicsPath(); float d=Math.Min(Math.Min(r.Width,r.Height),radius*2);
            if(d<=1){p.AddRectangle(r);return p;}
            p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
        }
        static Color Slot(Config c,string id,string key,Color fallback){
            string[] colors=c.Get("Settings","colors","FFFFFFFF|A8FFFFFF").Split('|');
            int i=c.Int("Settings",key,0);if(c.Int("Settings","color_scheme_style",0)!=0)i=c.Int(id,key,i);
            uint n;if(i>=0&&i<colors.Length&&UInt32.TryParse(colors[i],NumberStyles.HexNumber,CultureInfo.InvariantCulture,out n)){var color=Color.FromArgb(unchecked((int)n));return Color.FromArgb(color.R,color.G,color.B);}
            return fallback;
        }
        public static string Caption(string id,Func<string,string> label){
            string n=label(id);int comma=n.LastIndexOf(", ",StringComparison.Ordinal);if(comma>0)n=n.Substring(0,comma);
            return n.ToUpper(CultureInfo.CurrentCulture);
        }
        static string Units(string id){switch(id){case "IAS, km/h":case "TAS, km/h":return L.T("km/h");case "H, m":return L.T("m");case "IAS, m/s":case "TAS, m/s":case "Vy, m/s":case "Climb, m/s":return L.T("m/s");case "Ny":return "G";case "AoA, deg":case "AoS, deg":return "°";case "Mfuel, kg":case "Mfuel0, kg":return L.T("kg");case "Fuel flow, kg/s":return "kg/s";case "Fuel flow, kg/min":return "kg/min";case "Fuel remaining, %":case "Critical G, %":return "%";case "Wx, deg/s":return "°/s";default:return id.Contains(", %")?"%":id.EndsWith(", C")?"°C":id.EndsWith(", hp")?"hp":"";}}
        static void DrawInk(Graphics g,string text,Font font,Color color,float x,float y,StringFormat fmt,bool shadow){
            if(shadow)using(var b=new SolidBrush(Color.FromArgb(14,22,18))){g.DrawString(text,font,b,x-1,y,fmt);g.DrawString(text,font,b,x+1,y+1,fmt);}
            using(var b=new SolidBrush(color))g.DrawString(text,font,b,x,y,fmt);
        }
        public static RectangleF Draw(Graphics g,Config c,string group,IList<Tuple<string,string>> entries,float x,float y,float scale,Func<string,string> label,bool editor,bool selected,string selectedId,Dictionary<string,RectangleF> rows,bool overlay,FluidScale motion=null,Func<string,string> raw=null){
            bool avionics=c.Get("Settings","bias_hud_style","glass")=="avionics"; Color tone=FluidScale.AvionicsColor(c);
            float px=Math.Max(6,Math.Min(180,28*c.Num(group,"osd_font_scale",1)*scale));float pad=px*.44f, gap=Math.Max(px*.12f,c.Int(group,"value_gap",9)*scale);
            int cols=Math.Max(1,Math.Min(16,c.Int(group,"num_columns",1)));
            bool title=c.Int(group,"show_name",0)!=0, bars=entries.Any(r=>c.Int(r.Item1,"bias_bar",0)!=0);
            float head=title?px*.85f:0, cardH=px*(bars?2.65f:2.05f),cardW=px*7.5f;
            using(var nameFont=new Font("Segoe UI Semibold",px*.47f,GraphicsUnit.Pixel))
            using(var valueFont=new Font(avionics?"Consolas":"Segoe UI Semibold",px,GraphicsUnit.Pixel))
            using(var unitFont=new Font("Segoe UI",Math.Max(4,Math.Min(px,px*.76f*c.Num(group,"osd_font_units_scale",.75f))),GraphicsUnit.Pixel))
            using(var fmt=(StringFormat)StringFormat.GenericTypographic.Clone()){
                fmt.FormatFlags|=StringFormatFlags.NoWrap;
                foreach(var e in entries){cardW=Math.Max(cardW,g.MeasureString(Caption(e.Item1,label),nameFont,Int32.MaxValue,fmt).Width+pad*4);cardW=Math.Max(cardW,g.MeasureString("~999:59",valueFont,Int32.MaxValue,fmt).Width+pad*4);cardW=Math.Max(cardW,g.MeasureString(e.Item2,valueFont,Int32.MaxValue,fmt).Width+g.MeasureString(Units(e.Item1),unitFont,Int32.MaxValue,fmt).Width+pad*4);}
                if(entries.Any(e=>c.Int(e.Item1,"bias_bar",0)!=0&&FluidScale.Orientation(c,e.Item1)=="radial")){cardH=Math.Max(cardH,px*4.8f);cardW=Math.Max(cardW,px*8f);}
                var bounds=new RectangleF(x,y,cols*cardW+Math.Max(0,cols-1)*gap,head+Math.Max(cardH,(float)Math.Ceiling(entries.Count/(double)cols)*(cardH+gap)-gap));
                if(title)using(var b=new SolidBrush(Accent))g.DrawString(c.Get(group,"name",group),nameFont,b,x,y,fmt);
                for(int i=0;i<entries.Count;i++){
                    var e=entries[i];var r=new RectangleF(x+(i%cols)*(cardW+gap),y+head+(i/cols)*(cardH+gap),cardW,cardH);rows[e.Item1]=r;
                    bool itemSelected=editor&&(selectedId==e.Item1||selected&&entries.Count==1);
                    var state=g.Save();if(overlay)g.SmoothingMode=SmoothingMode.None;
                    if(avionics){
                        float edge=px*.65f;using(var shadow=new Pen(Color.FromArgb(13,23,20),3))using(var line=new Pen(itemSelected?Accent:tone,Math.Max(1,scale))){
                            var points=new[]{new PointF(r.X+pad,r.Bottom-pad-edge),new PointF(r.X+pad,r.Bottom-pad),new PointF(r.Right-pad,r.Bottom-pad),new PointF(r.Right-pad,r.Bottom-pad-edge)};g.DrawLines(shadow,points);g.DrawLines(line,points);
                        }
                    }else using(var path=Round(r,px*.19f)){
                        using(var fill=new SolidBrush(overlay?Color.FromArgb(24,36,45):Color.FromArgb((int)(220*Math.Max(.2f,Math.Min(1,c.Num("Settings","bias_hud_opacity",1)))),24,36,45)))g.FillPath(fill,path);
                        using(var pen=new Pen(itemSelected?Accent:Border,itemSelected?1.6f:Math.Max(.7f,scale)))g.DrawPath(pen,path);
                    }
                    if(!avionics&&(c.Int(e.Item1,"bias_bar",0)==0||FluidScale.Orientation(c,e.Item1)=="horizontal"))using(var a=new SolidBrush(Accent))g.FillRectangle(a,r.X+pad*.65f,r.Y+pad*.7f,Math.Max(1.5f,px*.10f),r.Height-pad*1.4f);
                    g.Restore(state);
                    if(c.Int(e.Item1,"bias_bar",0)!=0&&FluidScale.Orientation(c,e.Item1)=="radial"){
                        float center=r.X+r.Width/2, d=Math.Min(r.Height-px*.65f,r.Width-px), left=center-d/2, top=r.Y+px*.30f;
                        FluidScale.DrawCentered(g,c,e.Item1,raw==null?e.Item2:raw(e.Item1),new RectangleF(left,top,d,d),px,motion);
                        float vw=g.MeasureString(e.Item2,valueFont,Int32.MaxValue,fmt).Width,uw=g.MeasureString(Units(e.Item1),unitFont,Int32.MaxValue,fmt).Width;
                        float vx=center-(vw+uw+px*.12f)/2,vy=top+d*.38f;
                        DrawInk(g,e.Item2,valueFont,avionics?tone:Slot(c,e.Item1,"value_color",Color.White),vx,vy,fmt,avionics);
                        DrawInk(g,Units(e.Item1),unitFont,avionics?tone:Slot(c,e.Item1,"units_color",Color.LightGray),vx+vw+px*.12f,vy+px*.40f,fmt,avionics);
                        if(c.Int(e.Item1,"bias_show_label",1)!=0){string caption=Caption(e.Item1,label);float cw=g.MeasureString(caption,nameFont,Int32.MaxValue,fmt).Width;DrawInk(g,caption,nameFont,avionics?tone:Slot(c,e.Item1,"name_color",Color.LightGray),center-cw/2,r.Bottom-px*.71f,fmt,avionics);}
                        continue;
                    }
                    float tx=r.X+pad*1.65f,ty=r.Y+pad*.35f;
                    if(c.Int(e.Item1,"bias_show_label",1)!=0)DrawInk(g,Caption(e.Item1,label),nameFont,avionics?tone:Slot(c,e.Item1,"name_color",Color.LightGray),tx,ty,fmt,avionics);
                    ty+=c.Int(e.Item1,"bias_show_label",1)!=0?px*.65f:px*.35f;DrawInk(g,e.Item2,valueFont,avionics?tone:Slot(c,e.Item1,"value_color",Color.White),tx,ty,fmt,avionics);
                    float ux=tx+g.MeasureString(e.Item2,valueFont,Int32.MaxValue,fmt).Width+px*.18f;
                    DrawInk(g,Units(e.Item1),unitFont,avionics?tone:Slot(c,e.Item1,"units_color",Color.LightGray),ux,ty+px*.40f,fmt,avionics);
                    FluidScale.Draw(g,c,e.Item1,raw==null?e.Item2:raw(e.Item1),r,px,motion);
                }
                if(editor&&selected){using(var p=new Pen(Accent,1)){p.DashStyle=DashStyle.Dash;g.DrawRectangle(p,bounds.X,bounds.Y,bounds.Width,bounds.Height);}float d=Math.Max(5,Math.Min(12,px*.35f));using(var b=new SolidBrush(Accent)){g.FillRectangle(b,bounds.X-d/2,bounds.Y-d/2,d,d);g.FillRectangle(b,bounds.Right-d/2,bounds.Y-d/2,d,d);g.FillRectangle(b,bounds.X-d/2,bounds.Bottom-d/2,d,d);g.FillRectangle(b,bounds.Right-d,bounds.Bottom-d,d,d);}}
                return bounds;
            }
        }
    }

    // Custom closed selector surface, preserving the accessible native list and keyboard selection.
    sealed class DarkComboBox:ComboBox {
        static readonly Color Field=Color.FromArgb(31,43,54),Ink=Color.FromArgb(227,235,239),Accent=Color.FromArgb(74,226,194);
        public DarkComboBox(){FlatStyle=FlatStyle.Flat;BackColor=Field;ForeColor=Ink;DropDownStyle=ComboBoxStyle.DropDownList;SelectedIndexChanged+=(s,e)=>Invalidate();GotFocus+=(s,e)=>Invalidate();LostFocus+=(s,e)=>Invalidate();}
        protected override void OnMouseWheel(MouseEventArgs e){if(DroppedDown)base.OnMouseWheel(e);else {var handled=e as HandledMouseEventArgs;if(handled!=null)handled.Handled=true;Control p=Parent;while(p!=null&&!(p is InspectorScroll))p=p.Parent;if(p is InspectorScroll)((InspectorScroll)p).ScrollWheel(e.Delta);}}
        void PaintClosed(Graphics g){
            g.SmoothingMode=SmoothingMode.AntiAlias;using(var bg=new SolidBrush(Field))g.FillRectangle(bg,0,0,Width,Height);
            using(var p=GlassWidgets.Round(new RectangleF(.5f,.5f,Width-1,Height-1),5))using(var border=new Pen(Focused?Accent:Color.FromArgb(68,82,94)))g.DrawPath(border,p);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(8,0,Math.Max(1,Width-35),Height),Enabled?Ink:Color.Gray,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
            using(var pen=new Pen(Focused?Accent:Ink,1.5f)){float x=Width-15,y=Height/2f;g.DrawLines(pen,new[]{new PointF(x-4,y-2),new PointF(x,y+2),new PointF(x+4,y-2)});}
        }
        protected override void WndProc(ref Message m){
            if(m.Msg==0x20A&&!DroppedDown){int delta=unchecked((short)((m.WParam.ToInt64()>>16)&0xffff));OnMouseWheel(new HandledMouseEventArgs(MouseButtons.None,0,0,0,delta));m.Result=IntPtr.Zero;return;}
            if((m.Msg==0x318||m.Msg==0x317)&&m.WParam!=IntPtr.Zero&&Width>8&&Height>8){using(var g=Graphics.FromHdc(m.WParam))PaintClosed(g);m.Result=IntPtr.Zero;return;}
            base.WndProc(ref m);
            if(m.Msg==0xF&&IsHandleCreated&&Width>8&&Height>8){using(var g=Graphics.FromHwnd(Handle))PaintClosed(g);}
        }
    }
    sealed class ModernButton:Button {
        bool over,pressed;
        public ModernButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;MouseEnter+=(s,e)=>{over=true;Invalidate();};MouseLeave+=(s,e)=>{over=pressed=false;Invalidate();};MouseDown+=(s,e)=>{pressed=true;Invalidate();};MouseUp+=(s,e)=>{pressed=false;Invalidate();};}
        protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(var bg=new SolidBrush(Parent==null?Color.FromArgb(15,20,27):Parent.BackColor))g.FillRectangle(bg,ClientRectangle);g.SmoothingMode=SmoothingMode.AntiAlias;
            Color fill=Enabled?(pressed?ControlPaint.Dark(BackColor,.07f):over?ControlPaint.Light(BackColor,.12f):BackColor):Color.FromArgb(32,41,49);
            using(var p=GlassWidgets.Round(new RectangleF(.5f,.5f,Width-1,Height-1),6)){using(var b=new SolidBrush(fill))g.FillPath(b,p);using(var pen=new Pen(Focused?Color.FromArgb(74,226,194):Color.FromArgb(46,63,75)))g.DrawPath(pen,p);}
            TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.FromArgb(118,135,145),TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
    }
    sealed class ModernCheckBox:CheckBox {
        public ModernCheckBox(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;CheckedChanged+=(s,e)=>Invalidate();}
        protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(var bg=new SolidBrush(Parent==null?BackColor:Parent.BackColor))g.FillRectangle(bg,ClientRectangle);g.SmoothingMode=SmoothingMode.AntiAlias;float cy=Height/2f;var r=new RectangleF(1,cy-7,14,14);
            using(var p=GlassWidgets.Round(r,3)){using(var b=new SolidBrush(Checked?Color.FromArgb(65,216,185):Color.FromArgb(36,48,59)))g.FillPath(b,p);using(var pen=new Pen(Color.FromArgb(75,102,111)))g.DrawPath(pen,p);}
            if(Checked)using(var pen=new Pen(Color.FromArgb(15,28,33),1.8f))g.DrawLines(pen,new[]{new PointF(4,cy),new PointF(7,cy+3),new PointF(12,cy-3)});
            TextRenderer.DrawText(g,Text,Font,new Rectangle(22,0,Math.Max(1,Width-22),Height),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);
        }
        public override Size GetPreferredSize(Size proposedSize){var s=TextRenderer.MeasureText(Text,Font);return new Size(s.Width+24,Math.Max(24,s.Height+4));}
    }
    // A real custom scroll rail: no standard white WinForms scrollbars in the widget inspector.
    sealed class InspectorScroll:Panel {
        readonly FlowLayoutPanel body;public FlowLayoutPanel Content{get{return body.Controls.Count==0?null:body.Controls[0] as FlowLayoutPanel;}}readonly ScrollRail rail;int offset;bool layout;
        public InspectorScroll(FlowLayoutPanel first,FlowLayoutPanel second){
            DoubleBuffered=true;BackColor=Color.FromArgb(24,33,43);
            body=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0),Padding=new Padding(0),BackColor=BackColor};
            body.Controls.Add(first);if(second!=null)body.Controls.Add(second);Controls.Add(body);
            rail=new ScrollRail(this){Dock=DockStyle.Right,Width=12};Controls.Add(rail);rail.BringToFront();
            body.SizeChanged+=(s,e)=>Reflow();Resize+=(s,e)=>Reflow();
            body.ControlAdded+=(s,e)=>Wire(e.Control);Wire(first);if(second!=null)Wire(second);
        }
        void Wire(Control c){if(c is DarkComboBox)return;c.MouseWheel+=(s,e)=>ScrollBy(-e.Delta/2);c.ControlAdded+=(s,e)=>Wire(e.Control);foreach(Control child in c.Controls)Wire(child);}
        protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);ScrollBy(-e.Delta/2);}
        int MaxOffset{get{return Math.Max(0,body.Height-ClientSize.Height);}}
        void Reflow(){if(layout||rail==null)return;layout=true;offset=Math.Max(0,Math.Min(MaxOffset,offset));body.Location=new Point(0,-offset);rail.Visible=MaxOffset>0;rail.Invalidate();layout=false;}
        public void ScrollWheel(int delta){ScrollBy(-delta/2);}
        void ScrollBy(int d){offset=Math.Max(0,Math.Min(MaxOffset,offset+d));Reflow();}
        sealed class ScrollRail:Control{
            readonly InspectorScroll host;public ScrollRail(InspectorScroll h){host=h;DoubleBuffered=true;Cursor=Cursors.Hand;}
            protected override void OnPaint(PaintEventArgs e){using(var bg=new SolidBrush(host.BackColor))e.Graphics.FillRectangle(bg,ClientRectangle);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;float h=Math.Max(20,Height*Height/(float)Math.Max(Height,host.body.Height));float y=(Height-h)*host.offset/Math.Max(1,host.MaxOffset);using(var p=GlassWidgets.Round(new RectangleF(4,y,5,h),3))using(var b=new SolidBrush(Color.FromArgb(76,110,117)))e.Graphics.FillPath(b,p);}
            void Position(int y){host.offset=(int)(host.MaxOffset*Math.Max(0,Math.Min(1,y/(float)Math.Max(1,Height))));host.Reflow();}
            protected override void OnMouseDown(MouseEventArgs e){Capture=true;Position(e.Y);}
            protected override void OnMouseMove(MouseEventArgs e){if(Capture)Position(e.Y);}
            protected override void OnMouseUp(MouseEventArgs e){Capture=false;}
        }
    }
    sealed class ModernNumber:Panel {
        readonly TextBox edit;readonly decimal min,max,step;readonly int decimals;decimal value;public decimal Value{get{return value;}}public event EventHandler ValueChanged;
        public ModernNumber(decimal initial,decimal min,decimal max,int decimals,decimal step){
            this.min=min;this.max=max;this.decimals=decimals;this.step=step;value=initial;BackColor=Color.FromArgb(31,43,54);
            edit=new TextBox{BorderStyle=BorderStyle.None,ForeColor=Color.White,BackColor=BackColor,TextAlign=HorizontalAlignment.Center,Text=initial.ToString("F"+decimals,CultureInfo.CurrentCulture)};
            var minus=new ModernButton{Text="−",Width=19,Dock=DockStyle.Left,BackColor=BackColor,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,TabStop=false};var plus=new ModernButton{Text="+",Width=19,Dock=DockStyle.Right,BackColor=BackColor,ForeColor=Color.White,FlatStyle=FlatStyle.Flat,TabStop=false};
            Controls.Add(edit);Controls.Add(minus);Controls.Add(plus);
            Resize+=(s,e)=>edit.SetBounds(20,Math.Max(1,(Height-edit.PreferredHeight)/2),Math.Max(1,Width-40),edit.PreferredHeight);
            minus.Click+=(s,e)=>Set(value-step);plus.Click+=(s,e)=>Set(value+step);edit.Validated+=(s,e)=>Commit();edit.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){Commit();e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Up){Set(value+step);e.SuppressKeyPress=true;}else if(e.KeyCode==Keys.Down){Set(value-step);e.SuppressKeyPress=true;}};
        }
        void Commit(){decimal d;if(Decimal.TryParse(edit.Text,NumberStyles.Float,CultureInfo.CurrentCulture,out d))Set(d);else edit.Text=value.ToString("F"+decimals,CultureInfo.CurrentCulture);}
        void Set(decimal d){d=Math.Max(min,Math.Min(max,d));bool changed=d!=value;value=d;edit.Text=value.ToString("F"+decimals,CultureInfo.CurrentCulture);if(changed&&ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}
    }
    sealed class ModernSlider:Control {
        int min=0,max=100,value=0;public event EventHandler ValueChanged;
        public int Minimum{get{return min;}set{min=value;Invalidate();}}
        public int Maximum{get{return max;}set{max=value;Invalidate();}}
        public int Value{get{return value;}set{int n=Math.Max(min,Math.Min(max,value));if(n==this.value)return;this.value=n;Invalidate();if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}}
        public TickStyle TickStyle{get;set;}public int SmallChange{get;set;}public int LargeChange{get;set;}
        public ModernSlider(){SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);Height=28;TabStop=true;SmallChange=1;LargeChange=10;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.Slider;}
        protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;using(var bg=new SolidBrush(BackColor))g.FillRectangle(bg,ClientRectangle);g.SmoothingMode=SmoothingMode.AntiAlias;float x=8,y=Height/2f,w=Math.Max(1,Width-16),pos=x+w*(Value-Minimum)/(float)Math.Max(1,Maximum-Minimum);
            using(var track=new Pen(Color.FromArgb(65,81,91),4)){track.StartCap=track.EndCap=LineCap.Round;g.DrawLine(track,x,y,x+w,y);}
            using(var filled=new Pen(Color.FromArgb(66,220,186),4)){filled.StartCap=filled.EndCap=LineCap.Round;g.DrawLine(filled,x,y,pos,y);}
            using(var b=new SolidBrush(Color.FromArgb(225,251,244)))g.FillEllipse(b,pos-5,y-5,10,10);
            if(Focused&&ShowFocusCues)using(var p=new Pen(Color.FromArgb(66,220,186)))g.DrawEllipse(p,pos-7,y-7,14,14);
        }
        void FromX(int x){Value=Minimum+(int)Math.Round((Maximum-Minimum)*Math.Max(0,Math.Min(1,(x-8)/(double)Math.Max(1,Width-16))));}
        protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left){Focus();Capture=true;FromX(e.X);}}
        protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(Capture)FromX(e.X);}
        protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);Capture=false;}
        protected override bool IsInputKey(Keys k){return k==Keys.Left||k==Keys.Right||k==Keys.Home||k==Keys.End||base.IsInputKey(k);}
        protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Left)Value-=SmallChange;else if(e.KeyCode==Keys.Right)Value+=SmallChange;else if(e.KeyCode==Keys.Home)Value=Minimum;else if(e.KeyCode==Keys.End)Value=Maximum;Invalidate();}
        protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    }
}

