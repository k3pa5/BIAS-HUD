using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

namespace BiasHudStudio
{
    static class L
    {
        public static readonly string[] Codes={"en-US","ru-RU","zh-CN","de-DE","fr-FR","es-ES","pt-BR","pl-PL"};
        public static readonly string[] Names={"English (EN)","Русский (RU)","简体中文 (ZH-CN)","Deutsch (DE)","Français (FR)","Español (ES)","Português do Brasil (PT-BR)","Polski (PL)"};
        public static string Code="en-US";
        static Dictionary<string,string[]> rows=new Dictionary<string,string[]>(StringComparer.Ordinal);
        static int index=0;
        public static string DataFolder{get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"AeroLog Studio");}}
        public static bool Recording{get{try{return !File.Exists(Path.Combine(DataFolder,"recording.txt"))||File.ReadAllText(Path.Combine(DataFolder,"recording.txt"))!="off";}catch{return false;}}set{try{Directory.CreateDirectory(DataFolder);File.WriteAllText(Path.Combine(DataFolder,"recording.txt"),value?"on":"off");}catch{}}}
        public static void Initialize()
        {
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("locales.tsv"))
            using(var reader=new StreamReader(stream,Encoding.UTF8))
            {
                string line;while((line=reader.ReadLine())!=null){if(line.Length==0||line.StartsWith("#"))continue;var cells=line.Split('\t');if(cells.Length!=9)throw new FormatException("Locale row: "+cells[0]);rows.Add(cells[0],cells.Skip(1).ToArray());}
            }
            foreach(var value in rows.Values.ToArray())if(!rows.ContainsKey(value[0]))rows.Add(value[0],value);
            string requested=ChooseLanguage(CultureInfo.CurrentUICulture.Name);try{string p=Path.Combine(DataFolder,"language.txt");if(File.Exists(p))requested=File.ReadAllText(p).Trim();}catch{}Set(requested);
        }
        internal static string ChooseLanguage(string code){if(Codes.Contains(code))return code;string lang=(code??"").Split('-')[0];return Codes.FirstOrDefault(x=>x.StartsWith(lang+"-",StringComparison.OrdinalIgnoreCase))??"en-US";}
        public static void Set(string code){index=Array.IndexOf(Codes,code);if(index<0)index=0;Code=Codes[index];var c=CultureInfo.GetCultureInfo(Code);Thread.CurrentThread.CurrentCulture=c;Thread.CurrentThread.CurrentUICulture=c;}
        public static void SaveLanguage(string code){Directory.CreateDirectory(DataFolder);File.WriteAllText(Path.Combine(DataFolder,"language.txt"),code);}
        public static string T(string key){if(key==null)return "";string[] value;if(rows.TryGetValue(key,out value))return value[index];return key;}
        public static int Count{get{return rows.Count;}}
        public static void Check(){foreach(var r in rows)if(r.Value.Any(String.IsNullOrWhiteSpace))throw new Exception("Missing translation "+r.Key);}
    }
}
