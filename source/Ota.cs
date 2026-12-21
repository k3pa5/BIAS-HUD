using System;
using System.IO;
using System.Net;
using System.Text;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Drawing;

namespace BiasHudStudio {
    public sealed class OtaConfig { public string Feed{get;set;} public string PublicKey{get;set;} }
    public sealed class OtaEnvelope { public string Payload{get;set;} public string Signature{get;set;} }
    public sealed class OtaRelease { public string Version{get;set;} public string Url{get;set;} public string Sha256{get;set;} public long Size{get;set;} public string Notes{get;set;} }
    static class Ota {
        public const int MaxPackage=64*1024*1024;
        public static Version Current{get{return Assembly.GetExecutingAssembly().GetName().Version;}}
        public static string AutoPath{get{return Path.Combine(L.DataFolder,"ota-auto.txt");}}
        public static string ConfigPath{get{return Path.Combine(L.DataFolder,"ota-config.json");}}
        public static bool Https(string s){Uri u;return Uri.TryCreate(s,UriKind.Absolute,out u)&&u.Scheme=="https"&&String.IsNullOrEmpty(u.UserInfo)&&String.IsNullOrEmpty(u.Fragment)&&!u.IsLoopback;}
        public static byte[] GetHttps(string url,int limit) {
            for(int redirect=0;redirect<6;redirect++){
                if(!Https(url))throw new InvalidDataException("HTTPS only");
                var req=(HttpWebRequest)WebRequest.Create(url);req.AllowAutoRedirect=false;req.Timeout=15000;req.ReadWriteTimeout=15000;req.UserAgent="BIAS-HUD/0.8.0";
                using(var res=(HttpWebResponse)req.GetResponse()){
                    int code=(int)res.StatusCode;
                    if(code>=300&&code<400){var loc=res.Headers["Location"];if(String.IsNullOrEmpty(loc))throw new IOException();url=new Uri(new Uri(url),loc).AbsoluteUri;continue;}
                    if(code!=200||res.ContentLength>limit)throw new IOException();
                    using(var input=res.GetResponseStream())using(var buf=new MemoryStream()){byte[] b=new byte[32768];int n;while((n=input.Read(b,0,b.Length))>0){if(buf.Length+n>limit)throw new IOException("Size limit");buf.Write(b,0,n);}return buf.ToArray();}
                }
            }throw new IOException("Redirect limit");
        }
        public static void ValidateConfig(OtaConfig c){if(c==null||!Https(c.Feed)||String.IsNullOrEmpty(c.PublicKey)||c.PublicKey.Length>4096||c.PublicKey.Contains("<D>"))throw new InvalidDataException("Invalid update configuration");using(var r=new RSACryptoServiceProvider()){r.PersistKeyInCsp=false;r.FromXmlString(c.PublicKey);if(r.KeySize<2048||!r.PublicOnly)throw new InvalidDataException("Public RSA key required");}}
        public static bool AutoEnabled{get{try{if(File.Exists(AutoPath))return File.ReadAllText(AutoPath).Trim()=="on";}catch{return false;}return Assembly.GetExecutingAssembly().GetManifestResourceInfo("ota-config.json")!=null;}} public static OtaConfig Load(){string content;var p=ConfigPath;if(File.Exists(p)){if(new FileInfo(p).Length>16384)throw new InvalidDataException();content=File.ReadAllText(p);}else{using(var r=Assembly.GetExecutingAssembly().GetManifestResourceStream("ota-config.json")){if(r==null)return null;using(var reader=new StreamReader(r))content=reader.ReadToEnd();}}var c=Json.Read<OtaConfig>(content);ValidateConfig(c);return c;}
        public static OtaRelease Verify(OtaConfig c,byte[] envelope,Version installed){
            ValidateConfig(c);if(envelope==null||envelope.Length>262144)throw new InvalidDataException();
            var e=Json.Read<OtaEnvelope>(Encoding.UTF8.GetString(envelope));if(e==null)throw new InvalidDataException();
            var body=Convert.FromBase64String(e.Payload);var sig=Convert.FromBase64String(e.Signature);
            using(var rsa=new RSACryptoServiceProvider()){rsa.PersistKeyInCsp=false;rsa.FromXmlString(c.PublicKey);if(!rsa.VerifyData(body,CryptoConfig.MapNameToOID("SHA256"),sig))throw new InvalidDataException("Invalid signature");}
            var m=Json.Read<OtaRelease>(Encoding.UTF8.GetString(body));Version v;
            if(m==null||!Version.TryParse(m.Version,out v)||v.Revision<0||!Https(m.Url)||!Regex.IsMatch(m.Sha256??"","^[A-Fa-f0-9]{64}$")||m.Size<=0||m.Size>MaxPackage||(m.Notes??"").Length>12000)throw new InvalidDataException("Invalid release");
            return v>installed?m:null;
        }
        public static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","");}
        public static void VerifyFile(OtaRelease m,byte[] b){if(b==null||b.LongLength!=m.Size||!String.Equals(Hash(b),m.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Package hash mismatch");}
        public static string Stage(OtaRelease m,byte[] b,string dir){
            VerifyFile(m,b);Directory.CreateDirectory(dir);string p=Path.Combine(dir,"BIAS-HUD-"+m.Version+".exe"),tmp=p+"."+Guid.NewGuid().ToString("N")+".download";
            try{File.WriteAllBytes(tmp,b);if(AssemblyName.GetAssemblyName(tmp).Version!=new Version(m.Version)||FileVersionInfo.GetVersionInfo(tmp).ProductName!="BIAS HUD")throw new InvalidDataException("Package version mismatch");
                if(File.Exists(p)){VerifyFile(m,File.ReadAllBytes(p));return p;}File.Move(tmp,p);return p;
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
        }
        public static void Test(){
            using(var key=new RSACryptoServiceProvider(2048)){key.PersistKeyInCsp=false;
                var c=new OtaConfig{Feed="https://example.com/update.json",PublicKey=key.ToXmlString(false)};
                var b=new byte[]{1,2,3};var m=new OtaRelease{Version="99.0.0.0",Url="https://example.com/update.exe",Size=b.Length,Sha256=Hash(b),Notes="Test"};
                byte[] payload=Encoding.UTF8.GetBytes(Json.Write(m));var e=new OtaEnvelope{Payload=Convert.ToBase64String(payload),Signature=Convert.ToBase64String(key.SignData(payload,CryptoConfig.MapNameToOID("SHA256")))};
                var data=Encoding.UTF8.GetBytes(Json.Write(e));var v=Verify(c,data,Current);if(v==null||Verify(c,data,new Version("99.0.0.0"))!=null)throw new Exception("version");VerifyFile(v,b);
                try{VerifyFile(v,new byte[]{4,5,6});throw new Exception("hash accepted");}catch(InvalidDataException){}
                e.Payload=Convert.ToBase64String(Encoding.UTF8.GetBytes(Json.Write(new OtaRelease{Version="99.0.0.1",Url=m.Url,Size=m.Size,Sha256=m.Sha256})));try{Verify(c,Encoding.UTF8.GetBytes(Json.Write(e)),Current);throw new Exception("signature accepted");}catch(InvalidDataException){}
                if(Https("http://example.com/a")||Https("https://user:pass@example.com")||Https("https://localhost/a"))throw new Exception("transport");
            }
        }
        public static void Show(Form owner,Func<bool> busy){
            using(var d=AppTheme.Dialog(new Form{Text=L.T("Update center"),Size=new Size(650,400),StartPosition=FormStartPosition.CenterParent,BackColor=Color.FromArgb(22,27,36),ForeColor=Color.White,Font=new Font("Segoe UI",10)})){
                var p=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,Padding=new Padding(16),AutoScroll=true};d.Controls.Add(p);
                var info=new Label{Width=570,Height=90,Text=L.T("Installed version")+": "+Current+"\n"+L.T("Configure a trusted update feed")};p.Controls.Add(info);
                var auto=new CheckBox{Text=L.T("Check for updates at launch"),AutoSize=true,Checked=AutoEnabled};auto.CheckedChanged+=(s,e)=>{try{Directory.CreateDirectory(L.DataFolder);File.WriteAllText(AutoPath,auto.Checked?"on":"off");}catch{info.Text=L.T("Operation failed. Check the local files.");}};p.Controls.Add(auto);
                var notes=new TextBox{ReadOnly=true,Multiline=true,Width=570,Height=95,ScrollBars=ScrollBars.Vertical};p.Controls.Add(notes);
                var configure=new Button{Text=L.T("Import update configuration"),AutoSize=true};var check=new Button{Text=L.T("Check for updates"),AutoSize=true};var download=new Button{Text=L.T("Download verified update"),AutoSize=true,Enabled=false};p.Controls.Add(configure);p.Controls.Add(check);p.Controls.Add(download);
                OtaRelease release=null;bool running=false;d.FormClosing+=(s,e)=>{if(running)e.Cancel=true;};
                configure.Click+=(s,e)=>{try{using(var f=new OpenFileDialog{Filter="JSON|*.json"})if(f.ShowDialog(d)==DialogResult.OK){if(new FileInfo(f.FileName).Length>16384)throw new IOException();var conf=Json.Read<OtaConfig>(File.ReadAllText(f.FileName));ValidateConfig(conf);if(MessageBox.Show(d,L.T("Trust this publisher?")+"\n"+conf.Feed+"\nSHA-256: "+Hash(Encoding.UTF8.GetBytes(conf.PublicKey)),"BIAS HUD",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;Directory.CreateDirectory(L.DataFolder);Json.Atomic(ConfigPath,conf);release=null;download.Enabled=false;info.Text=L.T("Update feed configured");}}catch{info.Text=L.T("Invalid update configuration");}};
                Action<bool> setBusy=x=>{running=x;configure.Enabled=check.Enabled=!x;download.Enabled=!x&&release!=null;};
                check.Click+=async(s,e)=>{try{var c=Load();if(c==null){info.Text=L.T("Configure a trusted update feed");return;}release=null;notes.Clear();setBusy(true);info.Text=L.T("Checking for updates");release=await Task.Run(()=>Verify(c,GetHttps(c.Feed,262144),Current));info.Text=release==null?L.T("No newer version"):L.T("New version")+": "+release.Version;notes.Text=release==null?"":release.Notes;}catch{release=null;info.Text=L.T("Update verification failed");}finally{setBusy(false);}};
                download.Click+=async(s,e)=>{if(release==null)return;if(busy()){info.Text=L.T("Available after the flight ends");return;}try{var m=release;setBusy(true);info.Text=L.T("Downloading update");var path=await Task.Run(()=>Stage(m,GetHttps(m.Url,MaxPackage),Path.Combine(L.DataFolder,"Updates")));info.Text=L.T("Verified download ready")+"\n"+path;MessageBox.Show(d,L.T("Close BIAS HUD before launching the new version")+"\n"+path,"BIAS HUD");Process.Start("explorer.exe","/select,\""+path+"\"");}catch{info.Text=L.T("Update verification failed");}finally{setBusy(false);}};
                try{var c=Load();if(c!=null)info.Text=L.T("Installed version")+": "+Current+"\n"+c.Feed;}catch{info.Text=L.T("Invalid update configuration");}
                d.ShowDialog(owner);
            }
        }
    }
}

