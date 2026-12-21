using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;
namespace BiasHudStudio {
    static class AssetLibrary {
        public const string PhotoPage="https://commons.wikimedia.org/wiki/File:General_Dynamics_F-16D_Fighting_Falcon_of_the_8th_FS_(USAF)_in_flight_over_the_White_Sands_Missile_Range,_New_Mexico_(USA),_22_August_2023_(230822-F-QP609-9157).JPG";
        public const string PhotoUrl="https://thumb.wikimedia.org/wikipedia/commons/thumb/3/3a/General_Dynamics_F-16D_Fighting_Falcon_of_the_8th_FS_%28USAF%29_in_flight_over_the_White_Sands_Missile_Range%2C_New_Mexico_%28USA%29%2C_22_August_2023_%28230822-F-QP609-9157%29.JPG/1280px-thumbnail.jpg";
        public static string PhotoFile(string dir,bool cockpit=false){return Path.Combine(dir,cockpit?"cockpit-photo.img":"hero-photo.img");}
        public static Image Embedded(bool cockpit){try{using(var st=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream(cockpit?"cockpit.jpg":"home.jpg")){if(st==null)return null;using(var im=Image.FromStream(st))return new Bitmap(im);}}catch{return null;}}
        public static Image OpenPhoto(string dir,bool cockpit=false){try{var path=PhotoFile(dir,cockpit);if(!File.Exists(path)||new FileInfo(path).Length>4000000)return Embedded(cockpit);var bytes=File.ReadAllBytes(path);if(!MapCache.ValidImage(bytes))return Embedded(cockpit);using(var ms=new MemoryStream(bytes))using(var im=Image.FromStream(ms))return new Bitmap(im);}catch{return Embedded(cockpit);}}
        public static void SavePhoto(string dir,byte[] b,bool cockpit=false){if(!MapCache.ValidImage(b))throw new InvalidDataException();Directory.CreateDirectory(dir);var f=PhotoFile(dir,cockpit);var t=f+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllBytes(t,b);if(File.Exists(f))File.Replace(t,f,null);else File.Move(t,f);}finally{if(File.Exists(t))File.Delete(t);}}
        public static int ImportMaps(string source,string target){int n=0;foreach(var f in Directory.GetFiles(source)){try{if(!new[]{".img",".png",".jpg",".jpeg"}.Contains(Path.GetExtension(f).ToLowerInvariant())||new FileInfo(f).Length>4000000)continue;var b=File.ReadAllBytes(f);if(MapCache.Save(target,b)!=null)n++;}catch{}}return n;}
    }
}
