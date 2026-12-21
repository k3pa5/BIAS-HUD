using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace BiasHudStudio
{
    sealed class AnalyticsUi
    {
        static readonly Color Bg=Color.FromArgb(15,20,27),Card=Color.FromArgb(24,33,43),Ink=Color.FromArgb(237,242,248),Muted=Color.FromArgb(160,177,192),Accent=Color.FromArgb(60,213,183);
        readonly FlightStore store;readonly BattleTracker battleStore;readonly string mapFolder;readonly TabPage battlePage;readonly ListView battleList=new ListView();readonly ListBox battleFlights=new ListBox();readonly Label battleSummary=new Label();readonly Action<bool> toggle;readonly Action<string> changeLanguage;readonly Action finishManual,resumeManual;
        readonly TabControl tabs;readonly TabPage stats,history,replay,settings;
        readonly Label kpiFlights=new Label(),kpiDuration=new Label(),kpiLosses=new Label();readonly Label statsText=new Label(),recordStatus=new Label(),detail=new Label(),timeLabel=new Label(),lockLabel=new Label();
        readonly ListView list=new ListView();readonly TextBox search=new TextBox();readonly ComboBox outcome=new DarkComboBox();readonly CheckBox includeDemo=new ModernCheckBox(),last60=new ModernCheckBox(),sameAircraft=new ModernCheckBox(),allRoutes=new ModernCheckBox();
        readonly ModernSlider timeline=new ModernSlider();readonly Plot plot=new Plot();readonly Route route=new Route();readonly ListBox metrics=new ListBox();
        List<FlightRecord> records=new List<FlightRecord>();FlightRecord selected;bool busy,locked,refreshing;
        public AnalyticsUi(TabControl tabs,FlightStore store,BattleTracker battleStore,string mapFolder,bool enabled,Action<bool> toggle,Action<string> changeLanguage,Action finishManual,Action resumeManual)
        {
            this.tabs=tabs;this.store=store;this.battleStore=battleStore;this.mapFolder=mapFolder;route.MapFolder=mapFolder;this.toggle=toggle;this.changeLanguage=changeLanguage;this.finishManual=finishManual;this.resumeManual=resumeManual;
            battlePage=Page("Battle Results");history=Page("Flight History");replay=Page("Flight Replay");stats=Page("Combat Analytics");settings=Page("Settings");
            BuildBattles();BuildStats();BuildHistory();BuildReplay();BuildSettings(enabled);foreach(var page in new[]{battlePage,history,replay,stats,settings})DecoratePage(page);Refresh();tabs.SelectedIndexChanged+=(s,e)=>{if(!locked&&(tabs.SelectedTab==stats||tabs.SelectedTab==history||tabs.SelectedTab==battlePage))Refresh();};
        }
        TabPage Page(string title){var p=new TabPage(L.T(title)){BackColor=Bg,ForeColor=Ink,Padding=new Padding(20,12,20,12)};tabs.TabPages.Add(p);return p;}
        static Button Button(string text,Action action){var b=new ModernButton{Text=L.T(text),AutoSize=true,MinimumSize=new Size(90,35),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(37,49,62),ForeColor=Ink,Padding=new Padding(8,3,8,3)};b.FlatAppearance.BorderSize=0;b.Font=new Font("Segoe UI Semibold",9);b.Click+=(s,e)=>{try{action();}catch(Exception){MessageBox.Show(L.T("Operation failed. Check the local files."));}};return b;}
        static Label Label(string t){return new Label{Text=L.T(t),ForeColor=Ink,AutoSize=true,Margin=new Padding(5,8,7,5)};}
        static FlowLayoutPanel Bar(){return new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true,Padding=new Padding(3),BackColor=Bg};}
        static TableLayoutPanel Layout(int rows){var p=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=rows};p.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));return p;}
        static void Configure(ListView l){l.Dock=DockStyle.Fill;l.View=View.Details;l.FullRowSelect=true;l.MultiSelect=false;l.BackColor=Card;l.ForeColor=Ink;l.BorderStyle=BorderStyle.None;l.HideSelection=false;int[] weights=null;Action fit=()=>{if(l.Columns.Count==0||l.ClientSize.Width<200)return;if(weights==null||weights.Length!=l.Columns.Count)weights=l.Columns.Cast<ColumnHeader>().Select(c=>c.Width).ToArray();int available=l.ClientSize.Width-3,total=weights.Sum(),used=0;for(int z=0;z<weights.Length;z++){int n=z==weights.Length-1?Math.Max(55,available-used):Math.Max(55,(int)(available*(double)weights[z]/total));if(l.Columns[z].Width!=n)l.Columns[z].Width=n;used+=n;}};l.SizeChanged+=(s,e)=>fit();l.HandleCreated+=(s,e)=>fit();l.OwnerDraw=true;l.DrawColumnHeader+=(s,e)=>{using(var b=new SolidBrush(Color.FromArgb(37,49,62)))e.Graphics.FillRectangle(b,e.Bounds);TextRenderer.DrawText(e.Graphics,e.Header.Text,l.Font,new Rectangle(e.Bounds.X+10,e.Bounds.Y,e.Bounds.Width-14,e.Bounds.Height),Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);};l.DrawItem+=(s,e)=>{};l.DrawSubItem+=(s,e)=>{Color bg=e.Item.Selected?Color.FromArgb(34,66,71):e.ItemIndex%2==0?Card:Color.FromArgb(27,37,48);using(var b=new SolidBrush(bg))e.Graphics.FillRectangle(b,e.Bounds);TextRenderer.DrawText(e.Graphics,e.SubItem.Text,l.Font,new Rectangle(e.Bounds.X+10,e.Bounds.Y,e.Bounds.Width-14,e.Bounds.Height),e.Item.Selected?Accent:Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);};}
        void DecoratePage(TabPage page){
            var old=page.Controls.Cast<Control>().ToArray();page.Controls.Clear();var shell=Layout(2);shell.Margin=new Padding(0);shell.RowStyles.Add(new RowStyle(SizeType.Absolute,58));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            shell.Controls.Add(new Label{Text=page.Text,Font=new Font("Segoe UI Semibold",24),ForeColor=Ink,Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleLeft,Margin=new Padding(3,0,0,7)},0,0);
            var body=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};foreach(var c in old)body.Controls.Add(c);shell.Controls.Add(body,0,1);page.Controls.Add(shell);
        }
        Control Kpi(string text,Label value){
            var p=Layout(2);p.BackColor=Card;p.Padding=new Padding(14,7,10,7);p.Margin=new Padding(4);p.RowStyles.Add(new RowStyle(SizeType.Absolute,25));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));
            p.Controls.Add(new Label{Text=L.T(text),Dock=DockStyle.Fill,ForeColor=Muted,Font=new Font("Segoe UI Semibold",10),AutoEllipsis=true},0,0);value.Dock=DockStyle.Fill;value.ForeColor=Ink;value.Font=new Font("Segoe UI Semibold",22);value.TextAlign=ContentAlignment.MiddleLeft;p.Controls.Add(value,0,1);return p;
        }
        Label Section(string text){return new Label{Text=L.T(text),Width=650,Height=37,ForeColor=Ink,Font=new Font("Segoe UI Semibold",15),Margin=new Padding(4,16,0,0)};}
        void BuildBattles(){
            var p=Layout(4);p.RowStyles.Add(new RowStyle(SizeType.Absolute,45));p.RowStyles.Add(new RowStyle(SizeType.Percent,58));p.RowStyles.Add(new RowStyle(SizeType.Absolute,72));p.RowStyles.Add(new RowStyle(SizeType.Percent,42));battlePage.Controls.Add(p);
            var bar=Bar();bar.Controls.Add(Button("Refresh",Refresh));bar.Controls.Add(Button("Edit battle result",()=>EditBattle()));bar.Controls.Add(Button("Open replay",()=>OpenBattleFlight()));p.Controls.Add(bar,0,0);
            Configure(battleList);foreach(var kv in new[]{Tuple.Create("Date",170),Tuple.Create("Duration",95),Tuple.Create("Map",125),Tuple.Create("Flights",80),Tuple.Create("Outcome",140),Tuple.Create("End reason",145)})battleList.Columns.Add(L.T(kv.Item1),kv.Item2);
            battleList.SelectedIndexChanged+=(s,e)=>FillBattleFlights();p.Controls.Add(battleList,0,1);battleSummary.Dock=DockStyle.Fill;battleSummary.ForeColor=Muted;p.Controls.Add(battleSummary,0,2);
            battleFlights.Dock=DockStyle.Fill;battleFlights.BackColor=Card;battleFlights.ForeColor=Ink;battleFlights.DoubleClick+=(s,e)=>OpenBattleFlight();p.Controls.Add(battleFlights,0,3);
        }
        BattleRecord SelectedBattle(){return battleList.SelectedItems.Count==0?null:battleList.SelectedItems[0].Tag as BattleRecord;}
        string BattleOutcome(string v){return L.T(v=="victory"?"Battle victory":v=="defeat"?"Battle defeat":v=="draw"?"Battle draw":"Unknown");}
        void FillBattles(){if(locked)return;string id=SelectedBattle()==null?null:SelectedBattle().Id;battleList.BeginUpdate();battleList.Items.Clear();foreach(var b in battleStore.Records()){var r=records.Where(f=>f.BattleId==b.Id&&!f.Demo).ToList();var item=new ListViewItem(new[]{b.Start.ToLocalTime().ToString("g"),Duration(Math.Max(0,(b.End.Value-b.Start).TotalSeconds)),b.MapId==null?L.T("Unknown"):"#"+b.MapId.Substring(0,Math.Min(8,b.MapId.Length)),r.Count.ToString(),BattleOutcome(b.Outcome),L.T(b.Reason??"unknown")}){Tag=b};battleList.Items.Add(item);if(b.Id==id)item.Selected=true;}if(battleList.SelectedItems.Count==0&&battleList.Items.Count>0)battleList.Items[0].Selected=true;battleList.EndUpdate();FillBattleFlights();}
        void FillBattleFlights(){var b=SelectedBattle();battleFlights.Items.Clear();if(b!=null){foreach(var r in records.Where(f=>f.BattleId==b.Id))battleFlights.Items.Add(r);if(battleFlights.Items.Count>0)battleFlights.SelectedIndex=0;battleSummary.Text=L.T("Mission status")+": "+(b.MissionStatus??"—")+"  •  "+L.T("Outcome")+": "+BattleOutcome(b.Outcome)+"\n"+(b.Note??"");}else battleSummary.Text=L.T("No completed battles");}
        void OpenBattleFlight(){if(locked)return;var r=battleFlights.SelectedItem as FlightRecord;if(r!=null){Select(r);tabs.SelectedTab=replay;}}
        void EditBattle(){var b=SelectedBattle();if(locked||b==null)return;using(var d=AppTheme.Dialog(new Form{Text=L.T("Edit battle result"),Size=new Size(460,260),StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink})){var p=Bar();p.FlowDirection=FlowDirection.TopDown;p.WrapContents=false;var cb=new DarkComboBox{Width=350,DropDownStyle=ComboBoxStyle.DropDownList};var choices=new[]{"unknown","victory","defeat","draw"};foreach(var v in choices)cb.Items.Add(BattleOutcome(v));cb.SelectedIndex=Math.Max(0,Array.IndexOf(choices,b.Outcome));var note=new TextBox{Width=360,Text=b.Note??""};p.Controls.Add(cb);p.Controls.Add(note);p.Controls.Add(Button("Save",()=>{battleStore.Annotate(b,choices[cb.SelectedIndex],note.Text);d.Close();Refresh();}));d.Controls.Add(p);d.ShowDialog();}}
        void BuildStats()
        {
            var p=Layout(4);p.RowStyles.Add(new RowStyle(SizeType.Absolute,78));p.RowStyles.Add(new RowStyle(SizeType.Absolute,88));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.Absolute,44));stats.Controls.Add(p);var tiles=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1,Margin=new Padding(0)};for(int j=0;j<3;j++)tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.33f));tiles.Controls.Add(Kpi("Flights",kpiFlights),0,0);tiles.Controls.Add(Kpi("Total duration",kpiDuration),1,0);tiles.Controls.Add(Kpi("Confirmed losses",kpiLosses),2,0);p.Controls.Add(tiles,0,1);
            var bar=Bar();bar.Controls.Add(Button("Refresh",Refresh));includeDemo.Text=L.T("Include demo data");includeDemo.AutoSize=true;includeDemo.ForeColor=Ink;includeDemo.CheckedChanged+=(s,e)=>Refresh();bar.Controls.Add(includeDemo);bar.Controls.Add(Button("Export statistics CSV",()=>ExportStats(false)));bar.Controls.Add(Button("Export statistics JSON",()=>ExportStats(true)));p.Controls.Add(bar,0,0);
            statsText.Dock=DockStyle.Fill;statsText.ForeColor=Ink;statsText.BackColor=Card;statsText.Padding=new Padding(14);statsText.AutoEllipsis=false;
            var scroll=new Panel{Dock=DockStyle.Fill,AutoScroll=true};statsText.Dock=DockStyle.Top;statsText.AutoSize=false;scroll.Controls.Add(statsText);Action resize=()=>{int width=Math.Max(100,scroll.ClientSize.Width-30);var size=TextRenderer.MeasureText(statsText.Text,statsText.Font,new Size(width,100000),TextFormatFlags.WordBreak);statsText.Height=Math.Max(scroll.ClientSize.Height,size.Height+32);};scroll.SizeChanged+=(a,b)=>resize();statsText.TextChanged+=(a,b)=>resize();p.Controls.Add(scroll,0,2);
            lockLabel.Dock=DockStyle.Fill;lockLabel.ForeColor=Muted;lockLabel.Text=L.T("Recorded own-aircraft data only. Review after flight.");p.Controls.Add(lockLabel,0,3);
        }
        void BuildHistory()
        {
            var p=Layout(3);p.RowStyles.Add(new RowStyle(SizeType.Absolute,96));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.Absolute,80));history.Controls.Add(p);
            var bar=Bar();bar.Controls.Add(Label("Search"));search.Width=180;search.BackColor=Card;search.ForeColor=Ink;search.BorderStyle=BorderStyle.FixedSingle;search.TextChanged+=(s,e)=>FillList();bar.Controls.Add(search);
            outcome.DropDownStyle=ComboBoxStyle.DropDownList;outcome.Width=165;outcome.BackColor=Card;outcome.ForeColor=Ink;outcome.FlatStyle=FlatStyle.Flat;AppTheme.Combo(outcome);foreach(var x in new[]{"All outcomes","Unknown","Confirmed loss","Normal completion","Exit"})outcome.Items.Add(L.T(x));outcome.SelectedIndex=0;outcome.SelectedIndexChanged+=(s,e)=>FillList();bar.Controls.Add(outcome);
            bar.Controls.Add(Button("Refresh",Refresh));bar.Controls.Add(Button("Compare flights",CompareFlights));bar.Controls.Add(Button("Flight overview",ShowOverview));bar.Controls.Add(Button("Open replay",()=>{if(selected!=null)tabs.SelectedTab=replay;}));bar.Controls.Add(Button("Edit outcome",Annotate));bar.Controls.Add(Button("Export CSV",()=>Export(false)));bar.Controls.Add(Button("Export JSON",()=>Export(true)));p.Controls.Add(bar,0,0);
            Configure(list);foreach(var x in new[]{Tuple.Create("Date",185),Tuple.Create("Duration",95),Tuple.Create("Aircraft",190),Tuple.Create("Map",160),Tuple.Create("Outcome",175),Tuple.Create("Type",100)})list.Columns.Add(L.T(x.Item1),x.Item2);
            list.SelectedIndexChanged+=(s,e)=>{if(refreshing)return;if(list.SelectedItems.Count>0)Select((FlightRecord)list.SelectedItems[0].Tag);else Select(null);};
            list.DoubleClick+=(s,e)=>{if(selected!=null)tabs.SelectedTab=replay;};p.Controls.Add(list,0,1);detail.Dock=DockStyle.Fill;detail.ForeColor=Muted;p.Controls.Add(detail,0,2);
        }
        void BuildReplay()
        {
            var p=Layout(4);p.RowStyles.Add(new RowStyle(SizeType.Absolute,99));p.RowStyles.Add(new RowStyle(SizeType.Percent,100));p.RowStyles.Add(new RowStyle(SizeType.Absolute,62));p.RowStyles.Add(new RowStyle(SizeType.Absolute,50));replay.Controls.Add(p);
            var bar=Bar();last60.Text=L.T("Last 60 seconds");last60.ForeColor=Ink;last60.AutoSize=true;last60.CheckedChanged+=(s,e)=>ResetTimeline();bar.Controls.Add(last60);allRoutes.Text=L.T("Show routes on same map");allRoutes.ForeColor=Ink;allRoutes.AutoSize=true;allRoutes.CheckedChanged+=(s,e)=>DrawReplay();bar.Controls.Add(allRoutes);sameAircraft.Text=L.T("Same aircraft only");sameAircraft.ForeColor=Ink;sameAircraft.AutoSize=true;sameAircraft.CheckedChanged+=(s,e)=>DrawReplay();bar.Controls.Add(sameAircraft);bar.Controls.Add(Button("Flight overview",ShowOverview));bar.Controls.Add(Button("Mark loss at selected point",MarkPoint));bar.Controls.Add(Button("Edit outcome",Annotate));bar.Controls.Add(Button("Export CSV",()=>Export(false)));p.Controls.Add(bar,0,0);
            var split=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,210));split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,58));split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,42));
            metrics.Dock=DockStyle.Fill;metrics.BackColor=Card;metrics.ForeColor=Ink;metrics.SelectionMode=SelectionMode.MultiSimple;metrics.HorizontalScrollbar=true;
            foreach(var key in FlightFrame.Fields)metrics.Items.Add(new Metric(key));foreach(int i in new[]{0,2,3,4,5})metrics.SetSelected(i,true);metrics.SelectedIndexChanged+=(s,e)=>DrawReplay();split.Controls.Add(metrics,0,0);plot.Dock=DockStyle.Fill;split.Controls.Add(plot,1,0);route.Dock=DockStyle.Fill;split.Controls.Add(route,2,0);p.Controls.Add(split,0,1);
            timeline.BackColor=Bg;timeline.Dock=DockStyle.Fill;timeline.TickStyle=TickStyle.None;timeline.Minimum=0;timeline.Maximum=1;timeline.ValueChanged+=(s,e)=>DrawReplay();plot.Seek=t=>{timeline.Value=Math.Max(timeline.Minimum,Math.Min(timeline.Maximum,(int)Math.Round(t-plot.From)));};p.Controls.Add(timeline,0,2);
            timeLabel.Dock=DockStyle.Fill;timeLabel.ForeColor=Ink;p.Controls.Add(timeLabel,0,3);
        }
        void BuildSettings(bool enabled)
        {
            var body=new FlowLayoutPanel{Dock=DockStyle.None,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,BackColor=Bg,Padding=new Padding(10)};settings.Controls.Add(new InspectorScroll(body,null){Dock=DockStyle.Fill,BackColor=Bg});
            body.Controls.Add(Section("Recording"));recordStatus.AutoSize=true;recordStatus.ForeColor=Accent;body.Controls.Add(recordStatus);
            var cb=new ModernCheckBox{Text=L.T("Automatically record flights"),Checked=enabled,ForeColor=Ink,AutoSize=true};cb.CheckedChanged+=(s,e)=>toggle(cb.Checked);body.Controls.Add(cb);body.Controls.Add(Button("Finish flight recording",finishManual));body.Controls.Add(Button("Resume recording",resumeManual));
            body.Controls.Add(Section("Language"));var langs=new DarkComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=320,BackColor=Card,ForeColor=Ink,FlatStyle=FlatStyle.Flat};foreach(var n in L.Names)langs.Items.Add(n);AppTheme.Combo(langs);langs.SelectedIndex=Array.IndexOf(L.Codes,L.Code);body.Controls.Add(langs);body.Controls.Add(Button("Apply language (restart)",()=>{if(langs.SelectedIndex>=0)changeLanguage(L.Codes[langs.SelectedIndex]);}));
            body.Controls.Add(Section("Local flight storage"));var loc=new TextBox{ReadOnly=true,Width=650,Text=store.Folder,BackColor=Card,ForeColor=Ink,BorderStyle=BorderStyle.FixedSingle};body.Controls.Add(loc);body.Controls.Add(Button("Open folder",()=>System.Diagnostics.Process.Start("explorer.exe",store.Folder)));
            body.Controls.Add(Button("Create demo flight",()=>{if(locked)return;store.AddDemo();Refresh();}));body.Controls.Add(Label("Demo flights are separate from real statistics by default."));
            body.Controls.Add(Label("No enemy data, game memory or control automation."));
        }
        public void SetStatus(bool inFlight,bool recording,bool active)
        {
            recordStatus.Text=active?L.T("Recording in progress"):recording?L.T("Recording enabled • waiting for aircraft"):L.T("Recording disabled");
            bool next=inFlight||active;if(next==locked)return;locked=next;
            foreach(var p in new[]{stats,history,replay,battlePage})foreach(Control c in p.Controls)c.Visible=!locked;
            if(locked){foreach(var p in new[]{stats,history,replay,battlePage}){var label=new Label{Dock=DockStyle.Fill,Text=L.T("Available after the flight ends"),ForeColor=Muted,TextAlign=ContentAlignment.MiddleCenter,Tag="lock"};p.Controls.Add(label);label.BringToFront();}}
            else{foreach(var p in new[]{stats,history,replay,battlePage})foreach(Control c in p.Controls.Cast<Control>().Where(c=>Equals(c.Tag,"lock")).ToArray())c.Dispose();Refresh();}
        }
        sealed class Metric{public readonly string Key;public Metric(string key){Key=key;}public override string ToString(){return L.T(Key);}}
        static string Outcome(string value){return L.T(value=="loss"?"Confirmed loss":value=="normal"?"Normal completion":value=="exit"?"Exit":"Unknown");}
        static string Duration(double value){var t=TimeSpan.FromSeconds(Math.Max(0,value));return ((long)t.TotalHours).ToString("00")+":"+t.Minutes.ToString("00")+":"+t.Seconds.ToString("00");}
        public void Refresh(){if(locked)return;records=store.Records();FillList();FillStats();FillBattles();}
        void FillList()
        {
            if(locked)return;refreshing=true;string id=selected==null?null:selected.Header.Id;list.BeginUpdate();list.Items.Clear();
            var q=search.Text;string key=outcome.SelectedIndex==1?"unknown":outcome.SelectedIndex==2?"loss":outcome.SelectedIndex==3?"normal":outcome.SelectedIndex==4?"exit":null;
            foreach(var r in records.Where(r=>(key==null||r.Mark.Outcome==key)&&(String.IsNullOrWhiteSpace(q)||((r.Aircraft??"")+" "+r.MapLabel+" "+r.Mark.Note+" "+r.Start.ToLocalTime().ToString("g")).IndexOf(q,StringComparison.CurrentCultureIgnoreCase)>=0)))
            {
                var item=new ListViewItem(new[]{r.Start.ToLocalTime().ToString("g"),Duration(r.Duration),r.Aircraft??L.T("Unknown"),r.MapLabel,Outcome(r.Mark.Outcome),L.T(r.Demo?"Demo":"Recorded")}){Tag=r};list.Items.Add(item);if(r.Header.Id==id)item.Selected=true;
            }
            list.EndUpdate();refreshing=false;if(list.SelectedItems.Count>0)Select((FlightRecord)list.SelectedItems[0].Tag);else if(list.Items.Count>0){list.Items[0].Selected=true;Select((FlightRecord)list.Items[0].Tag);}else Select(null);
        }
        IEnumerable<FlightRecord> StatsRecords(){return records.Where(r=>includeDemo.Checked||!r.Demo);}
        void FillStats()
        {
            var all=StatsRecords().ToList();var known=all.Count(r=>r.Mark.Outcome!="unknown");var losses=all.Count(r=>r.Mark.Outcome=="loss");
            kpiFlights.Text=all.Count.ToString("N0");kpiDuration.Text=Duration(all.Sum(r=>r.Duration));kpiLosses.Text=losses.ToString("N0");var text=new StringBuilder();
            text.AppendLine(L.T("Known outcomes")+": "+known+"  •  "+(known==0?"—":((double)losses/known).ToString("P1")));
            text.AppendLine(L.T("By aircraft"));foreach(var g in all.GroupBy(r=>r.Aircraft??L.T("Unknown")).OrderByDescending(g=>g.Count()))text.AppendLine("  "+g.Key+"  •  "+g.Count()+"  •  "+Duration(g.Sum(r=>r.Duration))+"  •  "+L.T("Confirmed losses")+": "+g.Count(r=>r.Mark.Outcome=="loss"));
            text.AppendLine(L.T("By map"));foreach(var g in all.GroupBy(r=>r.MapId??"unknown").OrderByDescending(g=>g.Count()))text.AppendLine("  "+(g.Key=="unknown"?L.T("Unknown"):g.First().MapLabel)+"  •  "+g.Count()+"  •  "+Duration(g.Sum(r=>r.Duration))+"  •  "+L.T("Confirmed losses")+": "+g.Count(r=>r.Mark.Outcome=="loss"));
            text.AppendLine(L.T("Telemetry • sample mean / min / max"));foreach(string field in FlightFrame.Fields){var values=all.SelectMany(r=>r.Samples).Where(s=>s.Values!=null&&s.Values.ContainsKey(field)).Select(s=>s.Values[field]).ToArray();if(values.Length>0)text.AppendLine("  "+L.T(field)+": "+values.Average().ToString("N2")+" / "+values.Min().ToString("N2")+" / "+values.Max().ToString("N2"));}
            statsText.Text=text.ToString();
        }
        void Select(FlightRecord r){selected=r;detail.Text=r==null?L.T("No completed flights"):L.T("Outcome")+": "+Outcome(r.Mark.Outcome)+"  •  "+L.T("Samples")+": "+r.Samples.Count+"  •  "+L.T("End reason")+": "+L.T(r.End==null?"interrupted":r.End.Reason??"unknown")+"\n"+r.Mark.Note;ResetTimeline();}
        void ResetTimeline(){busy=true;timeline.Maximum=Math.Max(1,selected==null?1:(int)Math.Ceiling(last60.Checked?Math.Min(60,selected.Duration):selected.Duration));timeline.Value=0;busy=false;DrawReplay();}
        double CursorTime(){return selected==null?0:(last60.Checked?Math.Max(0,selected.Duration-60):0)+timeline.Value;}
        void DrawReplay()
        {
            if(busy||locked)return;double from=selected==null||!last60.Checked?0:Math.Max(0,selected.Duration-60);
            plot.Record=selected;plot.From=from;plot.CursorSeconds=CursorTime();plot.Fields=metrics.SelectedItems.Cast<Metric>().Select(m=>m.Key).ToArray();plot.Invalidate();
            route.SetRecord(selected);route.CursorSeconds=CursorTime();var related=selected==null||String.IsNullOrEmpty(selected.MapId)?new List<FlightRecord>():records.Where(r=>r.Demo==selected.Demo&&r.MapId==selected.MapId&&(!sameAircraft.Checked||r.Aircraft==selected.Aircraft)).ToList();route.Losses=related.Select(r=>r.LossPoint).Where(p=>p!=null).ToList();route.Other=allRoutes.Checked?related.Where(r=>r!=selected).ToList():new List<FlightRecord>();route.Invalidate();
            var sample=SelectedSample();timeLabel.Text=selected==null?L.T("Select a flight in Flight History"):(selected.Demo?L.T("Demo").ToUpper()+"  •  ":"")+(selected.Aircraft??L.T("Unknown"))+"  •  "+Duration(CursorTime())+" / "+Duration(selected.Duration)+"\n"+(sample==null?L.T("No data"):String.Join("  |  ",metrics.SelectedItems.Cast<Metric>().Select(m=>m.Key).Where(k=>sample.Values!=null&&sample.Values.ContainsKey(k)).Select(k=>L.T(k)+": "+sample.Values[k].ToString("N2"))));
        }
        LogRow SelectedSample(){if(selected==null)return null;double t=CursorTime();var p=selected.Samples.OrderBy(s=>Math.Abs((s.Time-selected.Start).TotalSeconds-t)).FirstOrDefault();return p!=null&&Math.Abs((p.Time-selected.Start).TotalSeconds-t)<=2?p:null;}
        static bool HasValue(LogRow row,string field){return row.Values!=null&&row.Values.ContainsKey(field)&&!Double.IsNaN(row.Values[field])&&!Double.IsInfinity(row.Values[field]);}
        static string Peak(FlightRecord r,string field){var v=r.Samples.Where(a=>HasValue(a,field)).Select(a=>a.Values[field]).ToArray();return v.Length==0?"\u2014":v.Max().ToString("N0");}
        static readonly string[] CoreFields={"IAS, km/h","H, m","Ny","Vy, m/s","AoA, deg"};
        static double? Coverage(FlightRecord r){if(r.Samples.Count==0)return null;return r.Samples.Sum(a=>CoreFields.Count(k=>HasValue(a,k)))/(double)(r.Samples.Count*CoreFields.Length);}
        void ShowOverview(){if(locked||selected==null)return;using(var d=AppTheme.Dialog(new Form{Text=L.T("Flight overview"),Size=new Size(850,570),MinimumSize=new Size(650,480),StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink})){
            var r=selected;var shell=Layout(4);shell.Padding=new Padding(12);shell.RowStyles.Add(new RowStyle(SizeType.Absolute,42));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,90));shell.RowStyles.Add(new RowStyle(SizeType.Percent,100));shell.RowStyles.Add(new RowStyle(SizeType.Absolute,62));
            shell.Controls.Add(new Label{Text=(r.Demo?L.T("Demo")+" | ":"")+(r.Aircraft??L.T("Unknown"))+" | "+r.MapLabel+" | "+Outcome(r.Mark.Outcome),Dock=DockStyle.Fill,ForeColor=Ink,Font=new Font("Segoe UI Semibold",12),AutoEllipsis=true},0,0);
            var tiles=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=3,RowCount=1};for(int i=0;i<3;i++)tiles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,33.33f));
            tiles.Controls.Add(Kpi("Duration",new Label{Text=Duration(r.Duration)}),0,0);tiles.Controls.Add(Kpi("Maximum IAS",new Label{Text=Peak(r,"IAS, km/h")+" "+L.T("km/h")}),1,0);tiles.Controls.Add(Kpi("Maximum altitude",new Label{Text=Peak(r,"H, m")+" "+L.T("m")}),2,0);shell.Controls.Add(tiles,0,1);
            var chart=new Plot{Dock=DockStyle.Fill,Record=r,Fields=new[]{"H, m"},CursorSeconds=r.Duration};chart.Seek=t=>{chart.CursorSeconds=t;chart.Invalidate();};shell.Controls.Add(chart,0,2);
            double? cover=Coverage(r);var footer=new Label{Dock=DockStyle.Fill,ForeColor=Muted,Text=L.T("Core field coverage (recorded samples)")+": "+(cover.HasValue?cover.Value.ToString("P1"):"\u2014")+" | "+L.T("Samples")+": "+r.Samples.Count+"\n"+L.T("Missing samples are excluded from calculations.")};shell.Controls.Add(footer,0,3);d.Controls.Add(shell);d.ShowDialog();}}
        void CompareFlights(){if(locked)return;using(var d=AppTheme.Dialog(new Form{Text=L.T("Compare flights"),Width=1000,Height=690,MinimumSize=new Size(730,540),BackColor=Bg,ForeColor=Ink,StartPosition=FormStartPosition.CenterParent})){
            var split=new SplitContainer{Dock=DockStyle.Fill,Width=970,Height=610,SplitterDistance=270};var choices=new CheckedListBox{Dock=DockStyle.Fill,BackColor=Card,ForeColor=Ink,CheckOnClick=true};foreach(var r in records)choices.Items.Add(r,false);split.Panel1.Controls.Add(choices);
            var panel=Layout(3);panel.RowStyles.Add(new RowStyle(SizeType.Absolute,38));panel.RowStyles.Add(new RowStyle(SizeType.Percent,65));panel.RowStyles.Add(new RowStyle(SizeType.Percent,35));var field=new DarkComboBox{Dock=DockStyle.Fill};foreach(var key in FlightFrame.Fields)field.Items.Add(new Metric(key));field.SelectedIndex=0;panel.Controls.Add(field,0,0);
            var chart=new ComparisonPlot{Dock=DockStyle.Fill};panel.Controls.Add(chart,0,1);var output=new TextBox{Dock=DockStyle.Fill,Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,BackColor=Card,ForeColor=Ink};panel.Controls.Add(output,0,2);split.Panel2.Controls.Add(panel);
            Action show=()=>{var chosen=choices.CheckedItems.Cast<FlightRecord>().Take(6).ToArray();chart.Records=chosen;chart.Field=((Metric)field.SelectedItem).Key;chart.Invalidate();var b=new StringBuilder();foreach(var r in chosen){var v=r.Samples.Where(a=>HasValue(a,chart.Field)).Select(a=>a.Values[chart.Field]).ToArray();b.AppendLine((r.Demo?L.T("Demo")+" | ":"")+r.ToString()+" | "+Duration(r.Duration));if(v.Length>0)b.AppendLine(L.T(chart.Field)+": "+v.Average().ToString("N2")+" / "+v.Min().ToString("N2")+" / "+v.Max().ToString("N2"));}output.Text=b.ToString();};
            choices.ItemCheck+=(s,e)=>{if(e.NewValue==CheckState.Checked&&choices.CheckedItems.Count>=6)e.NewValue=CheckState.Unchecked;d.BeginInvoke(show);};field.SelectedIndexChanged+=(s,e)=>show();d.Controls.Add(split);d.ShowDialog();}}
        sealed class ComparisonPlot:Control{
            public FlightRecord[] Records=new FlightRecord[0];public string Field="IAS, km/h";
            static readonly Color[] Colors={Color.FromArgb(74,226,194),Color.CornflowerBlue,Color.Gold,Color.Orange,Color.Violet,Color.LightGreen};
            public ComparisonPlot(){DoubleBuffered=true;BackColor=Card;}
            protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Card);g.SmoothingMode=SmoothingMode.AntiAlias;var data=Records.SelectMany(r=>r.Samples).Where(a=>HasValue(a,Field)).Select(a=>a.Values[Field]).ToArray();if(data.Length==0){g.DrawString(L.T("No data"),Font,Brushes.LightGray,10,10);return;}double min=data.Min(),max=data.Max(),span=Math.Max(1,Records.Max(r=>r.Duration));if(max==min){min-=1;max+=1;}float x=66,y=20+Records.Length*17,w=Math.Max(1,Width-x-15),h=Math.Max(1,Height-y-26);using(var grid=new Pen(Color.FromArgb(49,65,77)))using(var b=new SolidBrush(Muted)){
                for(int j=0;j<=4;j++){float yy=y+h*j/4;g.DrawLine(grid,x,yy,x+w,yy);g.DrawString((max-(max-min)*j/4).ToString("0.#"),Font,b,3,yy-7);float xx=x+w*j/4;g.DrawLine(grid,xx,y,xx,y+h);var time=TimeSpan.FromSeconds(span*j/4);g.DrawString(((int)time.TotalMinutes).ToString("00")+":"+time.Seconds.ToString("00"),Font,b,Math.Min(Width-39,xx-10),Height-21);}
                for(int k=0;k<Records.Length;k++){var r=Records[k];using(var pen=new Pen(Colors[k],1.6f))using(var ink=new SolidBrush(Colors[k])){g.DrawString((k+1)+". "+(r.Demo?L.T("Demo")+" | ":"")+r.ToString(),Font,ink,8,2+k*17);LogRow prev=null;PointF p=PointF.Empty;foreach(var a in r.Samples){if(!HasValue(a,Field)){prev=null;continue;}var pt=new PointF(x+(float)((a.Time-r.Start).TotalSeconds/span)*w,y+(float)((max-a.Values[Field])/(max-min))*h);if(prev!=null&&prev.Generation==a.Generation&&(a.Time-prev.Time).TotalSeconds<=2&&a.Time>=prev.Time)g.DrawLine(pen,p,pt);else g.FillEllipse(ink,pt.X-1,pt.Y-1,2,2);prev=a;p=pt;}}}
            }}
        }
        void MarkPoint()
        {
            if(locked||selected==null)return;var p=SelectedSample();if(p==null||!p.X.HasValue||!p.Y.HasValue||String.IsNullOrEmpty(p.MapId)){MessageBox.Show(L.T("No verified position at this time."));return;}
            if(MessageBox.Show(L.T("Confirm that the loss occurred at this recorded point?"),L.T("Confirmed loss"),MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            selected.Mark.Outcome="loss";selected.Mark.LossUtc=p.Utc;selected.SaveMark();Refresh();
        }
        void Annotate()
        {
            if(locked||selected==null)return;
            var r=selected;using(var d=AppTheme.Dialog(new Form{Text=L.T("Edit outcome"),Size=new Size(490,400),StartPosition=FormStartPosition.CenterParent,BackColor=Bg,ForeColor=Ink}))
            {
                var f=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(12)};d.Controls.Add(f);
                var box=new DarkComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=430};var keys=new[]{"unknown","loss","normal","exit"};foreach(var k in keys)box.Items.Add(Outcome(k));box.SelectedIndex=Math.Max(0,Array.IndexOf(keys,r.Mark.Outcome));f.Controls.Add(Label("Manual assessment"));f.Controls.Add(box);
                f.Controls.Add(Label("Map name (manual, optional)"));var map=new TextBox{Width=430,Text=r.Mark.MapLabel};f.Controls.Add(map);
                f.Controls.Add(Label("Notes / circumstances"));var note=new TextBox{Multiline=true,Width=430,Height=100,Text=r.Mark.Note};f.Controls.Add(note);
                f.Controls.Add(Button("Save",()=>{r.Mark.Outcome=keys[box.SelectedIndex];r.Mark.MapLabel=map.Text;r.Mark.Note=note.Text;if(r.Mark.Outcome!="loss")r.Mark.LossUtc=null;r.SaveMark();d.Close();Refresh();}));d.ShowDialog();
            }
        }
        static string Cell(string s){s=s??"";if(s.Length>0&&"=+-@\t\r".Contains(s[0]))s="'"+s;return "\""+s.Replace("\"","\"\"")+"\"";}
        void Export(bool json)
        {
            if(locked||selected==null)return;using(var d=new SaveFileDialog{Filter=json?"JSON|*.json":"CSV|*.csv",FileName="flight-"+selected.Header.Id+(json?".json":".csv")})if(d.ShowDialog()==DialogResult.OK)
            {
                if(json)File.WriteAllText(d.FileName,Json.Write(new{schema=1,header=selected.Header,end=selected.End,annotation=selected.Mark,samples=selected.Samples}),new UTF8Encoding(false));
                else using(var w=new StreamWriter(d.FileName,false,new UTF8Encoding(true))){w.WriteLine("utc,demo,aircraft,map_id,outcome,x,y,"+String.Join(",",FlightFrame.Fields.Select(Cell)));foreach(var s in selected.Samples)w.WriteLine(String.Join(",",new[]{Cell(s.Utc),selected.Demo?"true":"false",Cell(s.Aircraft),Cell(s.MapId),Cell(selected.Mark.Outcome),s.X.HasValue?s.X.Value.ToString(CultureInfo.InvariantCulture):"",s.Y.HasValue?s.Y.Value.ToString(CultureInfo.InvariantCulture):""}.Concat(FlightFrame.Fields.Select(k=>s.Values!=null&&s.Values.ContainsKey(k)?s.Values[k].ToString(CultureInfo.InvariantCulture):""))));}
            }
        }
        sealed class StatRow
        {
            public string GroupType{get;set;}public string GroupId{get;set;}public int Flights{get;set;}public int DemoFlights{get;set;}public int Known{get;set;}public int Losses{get;set;}public double Duration{get;set;}public string Field{get;set;}public int Count{get;set;}public double? Mean{get;set;}public double? Min{get;set;}public double? Max{get;set;}
        }
        static IEnumerable<StatRow> Aggregate(string type,string id,IEnumerable<FlightRecord> source)
        {
            var group=source.ToList();foreach(var key in new[]{""}.Concat(FlightFrame.Fields))
            {
                var v=group.SelectMany(r=>r.Samples).Where(s=>s.Values!=null&&s.Values.ContainsKey(key)).Select(s=>s.Values[key]).ToArray();
                if(key!=""&&v.Length==0)continue;
                yield return new StatRow{GroupType=type,GroupId=id,Flights=group.Count,DemoFlights=group.Count(r=>r.Demo),Known=group.Count(r=>r.Mark.Outcome!="unknown"),Losses=group.Count(r=>r.Mark.Outcome=="loss"),Duration=group.Sum(r=>r.Duration),Field=key,Count=v.Length,Mean=v.Length==0?(double?)null:v.Average(),Min=v.Length==0?(double?)null:v.Min(),Max=v.Length==0?(double?)null:v.Max()};
            }
        }
        void ExportStats(bool json)
        {
            if(locked)return;var flights=StatsRecords().ToList();var rows=Aggregate("all","all",flights).Concat(flights.GroupBy(r=>r.Aircraft??"unknown").SelectMany(g=>Aggregate("aircraft",g.Key,g))).Concat(flights.GroupBy(r=>r.MapId??"unknown").SelectMany(g=>Aggregate("map",g.Key,g))).ToList();
            using(var d=new SaveFileDialog{Filter=json?"JSON|*.json":"CSV|*.csv",FileName="flight-statistics."+(json?"json":"csv")})if(d.ShowDialog()==DialogResult.OK)
            {
                if(json)File.WriteAllText(d.FileName,Json.Write(new{schema=1,includesDemo=includeDemo.Checked,rows=rows}),new UTF8Encoding(false));
                else using(var w=new StreamWriter(d.FileName,false,new UTF8Encoding(true))){w.WriteLine("group_type,group_id,flights,demo_flights,known_outcomes,confirmed_losses,duration_seconds,field,sample_count,mean,min,max");foreach(var r in rows)w.WriteLine(String.Join(",",new[]{Cell(r.GroupType),Cell(r.GroupId),r.Flights.ToString(),r.DemoFlights.ToString(),r.Known.ToString(),r.Losses.ToString(),r.Duration.ToString(CultureInfo.InvariantCulture),Cell(r.Field),r.Count.ToString(),r.Mean.HasValue?r.Mean.Value.ToString(CultureInfo.InvariantCulture):"",r.Min.HasValue?r.Min.Value.ToString(CultureInfo.InvariantCulture):"",r.Max.HasValue?r.Max.Value.ToString(CultureInfo.InvariantCulture):""}));}
            }
        }
        internal static void PreviewPlot(string dest){
            DateTime t=DateTime.UtcNow;var r=new FlightRecord{Header=new LogRow{Utc=t.ToString("o"),Demo=true}};
            for(int j=0;j<=120;j++){
                if(j>=48&&j<=56)continue;
                r.Samples.Add(new LogRow{Utc=t.AddSeconds(j).ToString("o"),Generation=j<48?1:2,Values=new Dictionary<string,double>{{"IAS, km/h",620+1.6*j+24*Math.Sin(j/9.0)},{"H, m",920+10*j+80*Math.Sin(j/14.0)},{"Ny",1+.8*Math.Sin(j/7.0)},{"Vy, m/s",10+8*Math.Cos(j/14.0)},{"AoA, deg",3+2*Math.Sin(j/11.0)}}});
            }
            using(var control=new Plot{Width=1040,Height=560,Record=r,Fields=new[]{"IAS, km/h","H, m","Ny","Vy, m/s","AoA, deg"},CursorSeconds=78})using(var bmp=new Bitmap(control.Width,control.Height)){control.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(dest,System.Drawing.Imaging.ImageFormat.Png);}
            if(Coverage(r)!=1||Peak(r,"IAS, km/h")=="\u2014")throw new Exception("Overview data");
            var incomplete=new FlightRecord{Header=new LogRow{Utc=t.ToString("o"),Demo=true}};incomplete.Samples.Add(new LogRow{Utc=t.ToString("o"),Values=new Dictionary<string,double>{{"IAS, km/h",200}}});if(Math.Abs(Coverage(incomplete).Value-.2)>1e-8||Peak(incomplete,"H, m")!="\u2014")throw new Exception("Missing overview data");
            var other=new FlightRecord{Header=new LogRow{Utc=t.AddDays(-1).ToString("o"),Demo=true}};foreach(var a in r.Samples)other.Samples.Add(new LogRow{Utc=a.Time.AddDays(-1).ToString("o"),Generation=a.Generation,Values=new Dictionary<string,double>{{"IAS, km/h",a.Values["IAS, km/h"]*.82}}});
            using(var control=new ComparisonPlot{Width=1040,Height=440,Records=new[]{r,other},Field="IAS, km/h"})using(var bmp=new Bitmap(control.Width,control.Height)){control.DrawToBitmap(bmp,new Rectangle(0,0,bmp.Width,bmp.Height));bmp.Save(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(dest),"BIAS-Flight-Comparison.png"),System.Drawing.Imaging.ImageFormat.Png);}
        }
        sealed class Plot:Control
        {
            public FlightRecord Record;public string[] Fields=new string[0];public double From,CursorSeconds;
            public Action<double> Seek;int offset;
            static readonly Color[] Colors={Color.FromArgb(74,226,194),Color.FromArgb(117,178,255),Color.Gold,Color.Orange,Color.Violet,Color.LightGreen};
            const float AxisLeft=60,AxisRight=12,AxisBottom=24,Header=24;
            public Plot(){DoubleBuffered=true;BackColor=Card;Cursor=Cursors.Cross;}
            static string Clock(double t){var d=TimeSpan.FromSeconds(Math.Max(0,t));return ((int)d.TotalMinutes).ToString("00")+":"+d.Seconds.ToString("00");}
            static bool Valid(LogRow row,string key){return row.Values!=null&&row.Values.ContainsKey(key)&&!Double.IsNaN(row.Values[key])&&!Double.IsInfinity(row.Values[key]);}
            static bool Connected(LogRow a,LogRow b){return a!=null&&b.Generation==a.Generation&&(b.Time-a.Time).TotalSeconds<=2&&(b.Time-a.Time).TotalSeconds>=0;}
            int VisibleRows{get{return Math.Max(1,(Height-(int)AxisBottom-(int)Header)/62);}}
            protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);offset=Math.Max(0,Math.Min(Math.Max(0,Fields.Length-VisibleRows),offset-Math.Sign(e.Delta)));Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button==MouseButtons.Left&&Record!=null&&Seek!=null){double norm=Math.Max(0,Math.Min(1,(e.X-AxisLeft)/Math.Max(1,Width-AxisLeft-AxisRight)));Seek(From+norm*Math.Max(0,Record.Duration-From));}}
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Card);
                if(Record==null||Fields.Length==0){g.DrawString(L.T("No data"),Font,Brushes.LightGray,10,10);return;}
                float width=Math.Max(1,Width-AxisLeft-AxisRight);double span=Math.Max(1,Record.Duration-From);int count=Math.Min(VisibleRows,Fields.Length);offset=Math.Max(0,Math.Min(Fields.Length-count,offset));float row=Math.Max(15,(Height-Header-AxisBottom)/count);
                float cx=AxisLeft+(float)(Math.Max(0,Math.Min(1,(CursorSeconds-From)/span))*width);
                using(var small=new Font("Segoe UI",8))using(var bold=new Font("Segoe UI Semibold",9))using(var grid=new Pen(Color.FromArgb(49,65,77)))using(var text=new SolidBrush(Ink))using(var muted=new SolidBrush(Muted)){
                    g.DrawString((Record.Demo?"DEMO  |  ":"")+Clock(CursorSeconds)+"    "+(offset+1)+"-"+(offset+count)+" / "+Fields.Length,bold,text,8,4);
                    for(int i=0;i<count;i++){
                        int k=offset+i;string key=Fields[k];Color color=Colors[k%Colors.Length];float top=Header+i*row,y0=top+20,h=Math.Max(1,row-26);
                        using(var bg=new SolidBrush(i%2==0?Color.FromArgb(19,29,39):Color.FromArgb(22,32,43)))g.FillRectangle(bg,0,top,Width,row-2);
                        var samples=Record.Samples.Where(a=>(a.Time-Record.Start).TotalSeconds>=From).ToArray();var data=samples.Where(a=>Valid(a,key)).ToArray();
                        var nearest=data.OrderBy(a=>Math.Abs((a.Time-Record.Start).TotalSeconds-CursorSeconds)).FirstOrDefault();bool has=nearest!=null&&Math.Abs((nearest.Time-Record.Start).TotalSeconds-CursorSeconds)<=1.0;
                        string reading=has?nearest.Values[key].ToString("N1"):"\u2014";using(var pen=new Pen(color,1.7f))using(var ink=new SolidBrush(color)){
                            var valWidth=g.MeasureString(reading,bold).Width;g.DrawString(reading,bold,ink,Math.Max(4,Width-valWidth-9),top+2);
                            using(var fmt=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap})g.DrawString(L.T(key),bold,ink,new RectangleF(8,top+2,Math.Max(2,Width-valWidth-23),18),fmt);
                            if(data.Length==0){g.DrawString(L.T("No data"),small,muted,AxisLeft,y0);continue;}
                            double min=data.Min(a=>a.Values[key]),max=data.Max(a=>a.Values[key]);if(max==min){double pad=Math.Max(1,Math.Abs(min)*.05);min-=pad;max+=pad;}
                            Func<double,float> py=v=>y0+(float)((max-v)/(max-min))*h;
                            for(int j=0;j<=2;j++){float yy=y0+j*h/2;g.DrawLine(grid,AxisLeft,yy,AxisLeft+width,yy);string scale=(max-(max-min)*j/2).ToString("0.#");if(j!=1)g.DrawString(scale,small,muted,3,yy-6);}
                            for(int j=0;j<=4;j++){float xx=AxisLeft+j*width/4;g.DrawLine(grid,xx,y0,xx,y0+h);}
                            if(min<0&&max>0){using(var zero=new Pen(Color.FromArgb(121,136,146))){zero.DashStyle=DashStyle.Dash;g.DrawLine(zero,AxisLeft,py(0),AxisLeft+width,py(0));}}
                            LogRow prior=null;PointF prev=PointF.Empty;
                            foreach(var a in samples){if(!Valid(a,key)){prior=null;continue;}float x=AxisLeft+(float)((a.Time-Record.Start).TotalSeconds-From)/(float)span*width;var pt=new PointF(x,py(a.Values[key]));if(Connected(prior,a))g.DrawLine(pen,prev,pt);else g.FillEllipse(ink,pt.X-1.5f,pt.Y-1.5f,3,3);prev=pt;prior=a;}
                            if(has){float xx=AxisLeft+(float)((nearest.Time-Record.Start).TotalSeconds-From)/(float)span*width;float yy=py(nearest.Values[key]);g.FillEllipse(ink,xx-3,yy-3,6,6);}
                        }
                    }
                    using(var cursor=new Pen(Color.FromArgb(183,225,222))){cursor.DashStyle=DashStyle.Dot;g.DrawLine(cursor,cx,Header,cx,Height-AxisBottom);}
                    for(int j=0;j<=4;j++){string t=Clock(From+span*j/4);float x=AxisLeft+j*width/4-g.MeasureString(t,small).Width/2;g.DrawString(t,small,muted,Math.Max(0,Math.Min(Width-35,x)),Height-AxisBottom+5);}
                }
            }
        }
        sealed class Route:Control
        {
            public FlightRecord Record;public string MapFolder;Image mapImage;string loadedMap;float zoom=1,panX,panY;Point drag;bool dragging;public void SetRecord(FlightRecord r){Record=r;string id=r==null?null:r.MapId;if(id!=loadedMap){if(mapImage!=null)mapImage.Dispose();mapImage=MapCache.Open(MapFolder,id);loadedMap=id;zoom=1;panX=panY=0;} }
            public List<FlightRecord> Other=new List<FlightRecord>();public List<LogRow> Losses=new List<LogRow>();public double CursorSeconds;
            public Route(){DoubleBuffered=true;BackColor=Card;SetStyle(ControlStyles.Selectable,true);TabStop=true;MouseDown+=(s,e)=>{if(e.Button==MouseButtons.Left){Focus();dragging=true;drag=e.Location;Capture=true;}};MouseMove+=(s,e)=>{if(dragging){panX+=e.X-drag.X;panY+=e.Y-drag.Y;drag=e.Location;Invalidate();}};MouseUp+=(s,e)=>{dragging=false;Capture=false;};MouseCaptureChanged+=(s,e)=>{if(!Capture)dragging=false;};MouseDoubleClick+=(s,e)=>{zoom=1;panX=panY=0;Invalidate();};MouseWheel+=(s,e)=>{float next=Math.Max(1,Math.Min(5,zoom*(e.Delta>0?1.2f:1/1.2f)));float ratio=next/zoom;float cx=Width/2f,cy=(Height+39)/2f;panX=(panX+cx-e.X)*ratio+e.X-cx;panY=(panY+cy-e.Y)*ratio+e.Y-cy;zoom=next;if(zoom==1)panX=panY=0;Invalidate();};}
            protected override void Dispose(bool disposing){if(disposing&&mapImage!=null){mapImage.Dispose();mapImage=null;}base.Dispose(disposing);}
            protected override void OnPaint(PaintEventArgs e)
            {
                var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawString(L.T("Route / loss heatmap"),Font,Brushes.LightGray,10,10);
                if(Record==null){g.DrawString(L.T("No verified coordinates"),Font,Brushes.LightGray,10,45);return;}
                float aspect=mapImage==null?1f:(float)mapImage.Width/mapImage.Height;float bh=Math.Max(1,Math.Min((Width-25)/aspect,Height-95)),sh=bh*zoom,sw=sh*aspect,x0=(Width-sw)/2+panX,y0=39+(Math.Max(1,Height-95)-sh)/2+panY;var state=g.Save();g.SetClip(new RectangleF(0,38,Width,Math.Max(1,Height-91)));if(mapImage!=null){g.DrawImage(mapImage,new RectangleF(x0,y0,sw,sh));}else using(var p=new Pen(Color.FromArgb(63,80,99))){for(int j=0;j<=8;j++){float x=x0+j*sw/8,y=y0+j*sh/8;g.DrawLine(p,x,y0,x,y0+sh);g.DrawLine(p,x0,y,x0+sw,y);}}
                Func<LogRow,PointF> point=s=>new PointF(x0+(float)s.X.Value*sw,y0+(float)s.Y.Value*sh);
                foreach(var group in Losses.GroupBy(p=>Tuple.Create((int)(p.X.Value*20),(int)(p.Y.Value*20)))){float x=x0+(group.Key.Item1+.5f)*sw/20,y=y0+(group.Key.Item2+.5f)*sh/20,r=Math.Min(40,8+group.Count()*4);using(var b=new SolidBrush(Color.FromArgb(Math.Min(220,65+group.Count()*25),255,85,40)))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
                using(var pen=new Pen(Color.FromArgb(110,130,165,190),1))foreach(var r in Other){LogRow prior=null;foreach(var s in r.Samples){if(!s.X.HasValue||!s.Y.HasValue){prior=null;continue;}if(prior!=null&&s.Generation==prior.Generation&&(s.Time-prior.Time).TotalSeconds<=2)g.DrawLine(pen,point(prior),point(s));prior=s;}}
                LogRow prev=null;using(var pen=new Pen(Accent,2))foreach(var p in Record.Samples){if(!p.X.HasValue||!p.Y.HasValue){prev=null;continue;}if(prev!=null&&p.Generation==prev.Generation&&(p.Time-prev.Time).TotalSeconds<=2)g.DrawLine(pen,point(prev),point(p));prev=p;}
                var nearest=Record.Samples.Where(s=>s.X.HasValue&&s.Y.HasValue).OrderBy(s=>Math.Abs((s.Time-Record.Start).TotalSeconds-CursorSeconds)).FirstOrDefault();if(nearest!=null&&Math.Abs((nearest.Time-Record.Start).TotalSeconds-CursorSeconds)<=2){var p=point(nearest);g.FillEllipse(Brushes.White,p.X-4,p.Y-4,8,8);}
                g.Restore(state);if(!Record.Samples.Any(s=>s.X.HasValue&&s.Y.HasValue))g.DrawString(L.T("No verified coordinates"),Font,Brushes.LightGray,10,40);g.DrawString(L.T("Confirmed loss points")+": "+Losses.Count,Font,Brushes.LightGray,10,Height-43);g.DrawString(L.T(mapImage==null?"Map image unavailable":"Map image cached"),Font,Brushes.LightGray,new RectangleF(10,Height-25,Math.Max(10,Width-15),25));
            }
        }
    }
}

