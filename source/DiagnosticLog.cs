using System;
using System.IO;
using System.Linq;
using System.Text;
namespace BiasHudStudio {
 sealed class DiagnosticLog {
  readonly string path; public DiagnosticLog(string path){this.path=path;}
  public void Add(string e){try{Directory.CreateDirectory(Path.GetDirectoryName(path));if(File.Exists(path)&&new FileInfo(path).Length>65536){var lines=File.ReadLines(path).Reverse().Take(150).Reverse().ToArray();File.WriteAllLines(path,lines,Encoding.UTF8);}File.AppendAllText(path,DateTime.UtcNow.ToString("o")+"  "+e+"\n",Encoding.UTF8);}catch{}}
  public string Tail(){try{return File.Exists(path)?String.Join("\r\n",File.ReadLines(path).Reverse().Take(20).Reverse()):"";}catch{return "";}}
 }
}
