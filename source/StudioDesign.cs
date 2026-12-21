using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading.Tasks;

namespace BiasHudStudio {
    sealed partial class Studio {
        Image heroPhoto,cockpitPhoto;
        bool catalogOpen, usePreviewPhoto=true;
        PhotoPanel heroVisual;
        Label apiValue,recordValue,hudValue,fuelValue,profileValue;
        Button startMain,stopMain;
        static readonly Color Line=Color.FromArgb(43,58,71);
        static readonly Color RailBg=Color.FromArgb(19,26,34);
        static readonly string[] Glyphs={"\uE80F","\uE7F4","\uE9D9","\uE81C","\uE768","\uE9D2","\uE713","\uE9F9"};
        static Font Ui(float size,bool bold=false){return new Font(bold?"Segoe UI Semibold":"Segoe UI",size);}
        static Label DesignLabel(string text,float size,Color color,bool bold=false){return new Label{Text=text,Font=Ui(size,bold),ForeColor=color,Dock=DockStyle.Fill,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(0),BackColor=Color.Transparent};}
        static TableLayoutPanel Stack(int rows,Color bg,Padding pad){var t=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=rows,Margin=new Padding(0),Padding=pad,BackColor=bg};t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return t;}
        static Panel CardFrame(Control contents,Color bg){var p=new Panel{Dock=DockStyle.Fill,BackColor=Line,Padding=new Padding(1),Margin=new Padding(5)};contents.BackColor=bg;p.Controls.Add(contents);return p;}
        static FlowLayoutPanel ActionRow(){return new FlowLayoutPanel{Dock=DockStyle.Fill,Margin=new Padding(0),WrapContents=true,AutoScroll=true,BackColor=Color.Transparent,Padding=new Padding(0,3,0,0)};}
        TabPage FindPage(TabControl tabs,string key){return tabs.TabPages.Cast<TabPage>().FirstOrDefault(t=>t.Text==L.T(key));}
        void OpenPage(TabControl tabs,string key){var p=FindPage(tabs,key);if(p!=null)tabs.SelectedTab=p;}
        static void SetLabel(Label label,string text,Color color){if(label==null)return;if(label.Text!=text)label.Text=text;if(label.ForeColor!=color)label.ForeColor=color;}
        void BuildNavigation(TabControl tabs) {
            var rail=Stack(3,RailBg,new Padding(10,16,10,10));rail.RowStyles.Add(new RowStyle(SizeType.Absolute,76));rail.RowStyles.Add(new RowStyle(SizeType.Percent,100));rail.RowStyles.Add(new RowStyle(SizeType.Absolute,44));
            var brand=Stack(2,RailBg,new Padding(9,0,0,4));brand.RowStyles.Add(new RowStyle(SizeType.Absolute,36));brand.RowStyles.Add(new RowStyle(SizeType.Absolute,24));
            brand.Controls.Add(DesignLabel("BIAS HUD",20,Accent,true),0,0);brand.Controls.Add(DesignLabel("0.8.0  BETA",9,Muted,true),0,1);rail.Controls.Add(brand,0,0);
            var menu=new FlowLayoutPanel{Dock=DockStyle.Fill,Margin=new Padding(0),Padding=new Padding(0),WrapContents=false,FlowDirection=FlowDirection.TopDown,AutoScroll=true,BackColor=RailBg};
            var nav=new Dictionary<TabPage,NavButton>();int i=0;
            foreach(TabPage page in tabs.TabPages){int k=i++;var target=page;var b=new NavButton(page.Text,Glyphs[Math.Min(k,Glyphs.Length-1)]){Width=196,Height=46,Margin=new Padding(0,k==6?18:2,0,2)};b.Click+=(s,e)=>tabs.SelectedTab=target;menu.Controls.Add(b);nav[page]=b;}
            rail.Controls.Add(menu,0,1);
            var update=new NavButton(L.T("Update center"),"\uE895"){Dock=DockStyle.Fill,Margin=new Padding(0)};update.Click+=(s,e)=>Ota.Show(this,()=>store.Active||battles.Active||inFlight);rail.Controls.Add(update,0,2);
            Action select=()=>{foreach(var pair in nav){pair.Value.Selected=pair.Key==tabs.SelectedTab;pair.Value.Invalidate();}UpdateDashboard();};
            tabs.SelectedIndexChanged+=(s,e)=>select();
            var layout=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0),Padding=new Padding(0),BackColor=Bg};
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,216));layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));layout.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            Controls.Remove(tabs);rail.Margin=new Padding(0);tabs.Margin=new Padding(0);layout.Controls.Add(rail,0,0);layout.Controls.Add(tabs,1,0);
            var shell=Stack(2,Line,new Padding(1));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,42));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.Controls.Add(WindowHeader(),0,0);shell.Controls.Add(layout,0,1);Controls.Add(shell);shell.BringToFront();select();
        }
        sealed class NavButton:Button {
            readonly string glyph;bool hover;public bool Selected;
            public NavButton(string text,string icon){Text=text;AccessibleName=text;glyph=icon;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;MouseEnter+=(s,e)=>{hover=true;Invalidate();};MouseLeave+=(s,e)=>{hover=false;Invalidate();};}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Selected?Color.FromArgb(33,53,61):hover?Field:RailBg);if(Selected)using(var b=new SolidBrush(Accent))g.FillRectangle(b,0,7,3,Height-14);using(var f=new Font("Segoe MDL2 Assets",15))TextRenderer.DrawText(g,glyph,f,new Rectangle(13,0,30,Height),Selected?Accent:Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);using(var f=Ui(10,true))TextRenderer.DrawText(g,Text,f,new Rectangle(49,0,Width-55,Height),Selected?Ink:Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak|TextFormatFlags.EndEllipsis);if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,2,Width-10,Height-4));}
        }
        void BuildDashboard(TabPage home,TabPage hud,TabControl tabs){
            string dir=Path.Combine(Path.GetDirectoryName(store.Folder),"Assets");heroPhoto=AssetLibrary.OpenPhoto(dir);cockpitPhoto=AssetLibrary.OpenPhoto(dir,true);
            var page=Stack(4,Bg,new Padding(22,12,22,12));page.RowStyles.Add(new RowStyle(SizeType.Absolute,56));page.RowStyles.Add(new RowStyle(SizeType.Percent,56));page.RowStyles.Add(new RowStyle(SizeType.Percent,44));page.RowStyles.Add(new RowStyle(SizeType.Absolute,82));home.Controls.Add(page);
            var head=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(5,0,5,0),BackColor=Bg};head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,60));head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,40));
            head.Controls.Add(DesignLabel(L.T("Dashboard"),25,Ink,true),0,0);profileValue=DesignLabel(L.T("Profile")+" —",10,Muted);profileValue.TextAlign=ContentAlignment.MiddleRight;head.Controls.Add(profileValue,1,0);page.Controls.Add(head,0,0);
            var hero=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,48));hero.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,52));
            var introduction=Stack(5,PanelBg,new Padding(20,14,12,10));introduction.RowStyles.Add(new RowStyle(SizeType.Absolute,51));introduction.RowStyles.Add(new RowStyle(SizeType.Absolute,48));introduction.RowStyles.Add(new RowStyle(SizeType.Percent,100));introduction.RowStyles.Add(new RowStyle(SizeType.Absolute,43));introduction.RowStyles.Add(new RowStyle(SizeType.Absolute,38));
            introduction.Controls.Add(DesignLabel("HUD Studio",26,Ink,true),0,0);var desc=DesignLabel(L.T("Configure your own aircraft telemetry overlay"),12,Muted);desc.AutoEllipsis=false;introduction.Controls.Add(desc,0,1);
            introduction.Controls.Add(new Panel{Dock=DockStyle.Fill,BackColor=Color.Transparent},0,2);
            var mainActions=ActionRow();startMain=Btn(L.T("Start HUD"),()=>{StartHud();UpdateDashboard();},true);startMain.Height=38;mainActions.Controls.Add(startMain);stopMain=Btn(L.T("Stop HUD"),()=>{autoHudSuppressed=true;StopHud();UpdateDashboard();});mainActions.Controls.Add(stopMain);introduction.Controls.Add(mainActions,0,3);
            var other=ActionRow();other.Controls.Add(Btn(L.T("Edit HUD on screen"),EditHud));introduction.Controls.Add(other,0,4);hero.Controls.Add(introduction,0,0);
            heroVisual=new PhotoPanel(()=>heroPhoto);heroVisual.Dock=DockStyle.Fill;heroVisual.Margin=new Padding(0);
            var photoButton=Btn(L.T("Download aircraft photo"),()=>{});photoButton.Anchor=AnchorStyles.Bottom|AnchorStyles.Right;photoButton.Click+=async(s,e)=>await DownloadPhoto(dir,photoButton);
            heroVisual.Controls.Add(photoButton);Action positionPhoto=()=>{photoButton.Location=new Point(Math.Max(6,heroVisual.Width-photoButton.Width-12),Math.Max(6,heroVisual.Height-photoButton.Height-12));photoButton.Visible=heroPhoto==null;};heroVisual.Resize+=(s,e)=>positionPhoto();heroVisual.Tag=positionPhoto;positionPhoto();
            hero.Controls.Add(heroVisual,1,0);page.Controls.Add(CardFrame(hero,PanelBg),0,1);
            var cards=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=1,Margin=new Padding(0)};cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            var edit=FeatureCard(L.T("HUD Studio"),L.T("Arrange indicators and adjust size and opacity"),"\uE7F4",Btn(L.T("Open editor"),()=>tabs.SelectedTab=hud,true));
            var history=FeatureCard(L.T("Flight History"),L.T("Review recorded flights, routes and graphs"),"\uE9D2",Btn(L.T("Flight History"),()=>OpenPage(tabs,"Flight History"),true),Btn(L.T("Battle Results"),()=>OpenPage(tabs,"Battle Results")));
            cards.Controls.Add(edit,0,0);cards.Controls.Add(history,1,0);page.Controls.Add(cards,0,2);
            var bottom=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=4,RowCount=1,Margin=new Padding(0)};for(int j=0;j<4;j++)bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,25));
            bottom.Controls.Add(StatusTile(L.T("API status"),out apiValue),0,0);bottom.Controls.Add(StatusTile(L.T("Battle session"),out recordValue),1,0);bottom.Controls.Add(StatusTile("HUD",out hudValue),2,0);bottom.Controls.Add(StatusTile(L.T("Fuel estimate"),out fuelValue),3,0);page.Controls.Add(bottom,0,3);
            AddDesignSettings(tabs,dir);UpdateDashboard();
        }
        Panel FeatureCard(string caption,string desc,string glyph,params Button[] actions){
            var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=3,Padding=new Padding(18,12,14,10),Margin=new Padding(0)};
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,74));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,26));
            grid.RowStyles.Add(new RowStyle(SizeType.Absolute,42));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,47));
            grid.Controls.Add(DesignLabel(caption,19,Ink,true),0,0);var label=DesignLabel(desc,11,Muted);label.AutoEllipsis=false;grid.Controls.Add(label,0,1);
            var icon=new GlyphIllustration(glyph){Dock=DockStyle.Fill,Margin=new Padding(4)};grid.Controls.Add(icon,1,0);grid.SetRowSpan(icon,2);
            var row=ActionRow();foreach(var a in actions)row.Controls.Add(a);grid.Controls.Add(row,0,2);grid.SetColumnSpan(row,2);return CardFrame(grid,PanelBg);
        }
        Panel StatusTile(string caption,out Label value){
            var grid=Stack(2,PanelBg,new Padding(13,7,8,7));grid.RowStyles.Add(new RowStyle(SizeType.Absolute,24));grid.RowStyles.Add(new RowStyle(SizeType.Percent,100));grid.Controls.Add(DesignLabel(caption,9,Muted,true),0,0);
            value=DesignLabel("—",11,Ink,true);grid.Controls.Add(value,0,1);return CardFrame(grid,PanelBg);
        }
        void UpdateDashboard(){
            if(apiValue==null)return;
            SetLabel(apiValue,sample.Connected?L.T("Connected"):L.T("Disconnected"),sample.Connected?Accent:Muted);
            bool rec=store!=null&&store.Active;SetLabel(recordValue,rec?L.T("Recording in progress"):L.T("Recording stopped"),rec?Accent:Muted);
            SetLabel(hudValue,overlay!=null?L.T("Active"):L.T("Inactive"),overlay!=null?Accent:Muted);
            SetLabel(fuelValue,L.T(fuel.Status??"fuel_waiting"),fuel.Seconds.HasValue?Accent:Muted);
            SetLabel(profileValue,L.T("Profile")+": "+(String.IsNullOrEmpty(path)?"—":Path.GetFileNameWithoutExtension(path)),Muted);
            if(startMain!=null){startMain.Enabled=overlay==null;stopMain.Enabled=overlay!=null;}
        }
        void AddDesignSettings(TabControl tabs,string dir){
            var tab=FindPage(tabs,"Settings");if(tab==null)return;var flow=FindFlow(tab);if(flow==null)return;AddAssetSection(flow,dir);
            flow.Controls.Add(new Label{Text=L.T("Background mode"),Font=Ui(15,true),ForeColor=Ink,Width=540,Height=37,Margin=new Padding(4,12,0,0)});
            var closeTray=new ModernCheckBox{Text=L.T("Close to tray"),Width=620,Height=28,ForeColor=Ink,Checked=ReadTrayPreference()};
            closeTray.CheckedChanged+=(a,b)=>SetTrayOnClose(closeTray.Checked);flow.Controls.Add(closeTray);flow.Controls.Add(Btn(L.T("Minimize to tray"),HideToTray));
        }
        static FlowLayoutPanel FindFlow(Control root){foreach(Control c in root.Controls){var custom=c as InspectorScroll;if(custom!=null)return custom.Content;var f=c as FlowLayoutPanel;if(f!=null)return f;var nested=FindFlow(c);if(nested!=null)return nested;}return null;}
        void AddAssetSection(FlowLayoutPanel flow,string dir){
            flow.Controls.Add(new Label{Text=L.T("Appearance"),Font=Ui(15,true),ForeColor=Ink,Width=540,Height=37,Margin=new Padding(4,17,0,0)});
            var row=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Width=690,BackColor=PanelBg,Padding=new Padding(10),Margin=new Padding(0,6,0,8)};
            var download=Btn(L.T("Download aircraft photo"),()=>{});download.Click+=async(s,e)=>await DownloadPhoto(dir,download);row.Controls.Add(download);
            row.Controls.Add(Btn(L.T("Import aircraft photo"),()=>{using(var f=new OpenFileDialog{Filter="Images|*.jpg;*.jpeg;*.png"})if(f.ShowDialog(this)==DialogResult.OK){if(new FileInfo(f.FileName).Length>4000000)throw new IOException();AssetLibrary.SavePhoto(dir,File.ReadAllBytes(f.FileName));ReloadPhoto(dir);}}));
            row.Controls.Add(Btn(L.T("Import cockpit photo"),()=>{using(var f=new OpenFileDialog{Filter="Images|*.jpg;*.jpeg;*.png"})if(f.ShowDialog(this)==DialogResult.OK){if(new FileInfo(f.FileName).Length>4000000)throw new IOException();AssetLibrary.SavePhoto(dir,File.ReadAllBytes(f.FileName),true);var old=cockpitPhoto;cockpitPhoto=AssetLibrary.OpenPhoto(dir,true);if(old!=null)old.Dispose();canvas.Invalidate();}}));
            row.Controls.Add(Btn(L.T("Photo source"),()=>Process.Start(AssetLibrary.PhotoPage)));flow.Controls.Add(row);
            flow.Controls.Add(new Label{Text=L.T("Offline data and updates"),Font=Ui(15,true),ForeColor=Ink,Width=540,Height=37,Margin=new Padding(4,12,0,0)});
            var tools=new FlowLayoutPanel{AutoSize=true,WrapContents=true,Width=690,BackColor=PanelBg,Padding=new Padding(10),Margin=new Padding(0,6,0,8)};
            tools.Controls.Add(Btn(L.T("Import offline maps"),ImportMapFolder));tools.Controls.Add(Btn(L.T("Update center"),()=>Ota.Show(this,()=>store.Active||battles.Active||inFlight)));flow.Controls.Add(tools);
        }
        async Task DownloadPhoto(string dir,Button button){button.Enabled=false;try{await Task.Run(()=>AssetLibrary.SavePhoto(dir,Ota.GetHttps(AssetLibrary.PhotoUrl,4000000)));if(!IsDisposed)ReloadPhoto(dir);}catch{if(!IsDisposed)MessageBox.Show(this,L.T("Photo unavailable. Import a local image."));}finally{if(!button.IsDisposed)button.Enabled=true;}}
        void ReloadPhoto(string dir){var image=AssetLibrary.OpenPhoto(dir);var old=heroPhoto;heroPhoto=image;if(heroVisual!=null){heroVisual.Invalidate();var fn=heroVisual.Tag as Action;if(fn!=null)fn();}if(canvas!=null)canvas.Invalidate();if(old!=null)old.Dispose();}
        internal static void DrawCover(Graphics g,Image image,RectangleF rect){if(image==null||rect.Width<=0||rect.Height<=0)return;float factor=Math.Max(rect.Width/image.Width,rect.Height/image.Height);float w=image.Width*factor,h=image.Height*factor;var old=g.Save();g.SetClip(rect);g.InterpolationMode=InterpolationMode.HighQualityBicubic;g.DrawImage(image,rect.X+(rect.Width-w)/2,rect.Y+(rect.Height-h)/2,w,h);g.Restore(old);}
        sealed class PhotoPanel:Panel {
            readonly Func<Image> photo;
            public PhotoPanel(Func<Image> f){photo=f;DoubleBuffered=true;ResizeRedraw=true;BackColor=PanelBg;}
            protected override void OnPaintBackground(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;var b=ClientRectangle;if(b.Width<=1||b.Height<=1)return;var img=photo();if(img!=null){DrawCover(g,img,b);using(var shade=new LinearGradientBrush(b,Color.FromArgb(175,24,33,43),Color.FromArgb(14,15,20,27),0f))g.FillRectangle(shade,b);}else{
                using(var brush=new LinearGradientBrush(b,Color.FromArgb(24,33,43),Color.FromArgb(26,57,65),45f))g.FillRectangle(brush,b);
                using(var pen=new Pen(Color.FromArgb(40,120,155,167))){for(int x=0;x<Width;x+=30)g.DrawLine(pen,x,0,x,Height);for(int y=0;y<Height;y+=30)g.DrawLine(pen,0,y,Width,y);}
                var cx=Width*.55f;var cy=Height*.43f;float r=Math.Min(Width,Height)*.28f;using(var pen=new Pen(Color.FromArgb(115,60,213,183),2)){g.DrawEllipse(pen,cx-r,cy-r,r*2,r*2);}using(var pen=new Pen(Color.FromArgb(70,60,213,183)))g.DrawEllipse(pen,cx-r*.72f,cy-r*.72f,r*1.44f,r*1.44f);using(var f=new Font("Segoe MDL2 Assets",28))TextRenderer.DrawText(g,"\uE722",f,new Rectangle((int)cx-30,(int)cy-30,60,60),Accent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            }}
        }
        sealed class GlyphIllustration:Control {
            readonly string glyph;public GlyphIllustration(string g){glyph=g;DoubleBuffered=true;ResizeRedraw=true;BackColor=PanelBg;}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(PanelBg);int size=Math.Max(1,Math.Min(Width,Height)-10);var r=new Rectangle((Width-size)/2,(Height-size)/2,size,size);using(var b=new SolidBrush(Color.FromArgb(33,59,65)))g.FillEllipse(b,r);using(var p=new Pen(Color.FromArgb(50,108,109),1))g.DrawEllipse(p,r);using(var f=new Font("Segoe MDL2 Assets",Math.Max(14,Math.Min(34,size*.38f))))TextRenderer.DrawText(g,glyph,f,r,Accent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
        }
    }
}
