using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Net;
using System.Threading;
namespace Elsebasbro {
[Serializable] class Peer {
    public string Id,Name,IP,Key,Role;
    public bool Block,Manual;
}
[Serializable] class Publication {
    public string Id,Title;
    public string[] Paths,Allow;
    public long Until;
    public bool Live {get{return Until==0||Until>DateTime.UtcNow.Ticks;}}
}
[Serializable] class Resource {
    public string Name,Path,User,Level;
}
[Serializable] class Receipt {
    public string Id=U.Random(12),Path,From,Date,Trash,Hash,Delivery;
    public long Bytes,Deleted;
}
[Serializable] class Config {
    public string Name=Environment.MachineName,Role="",Inbox=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Elsebasbro","Recibidos");
    public string Address="",Duplicate="Conservar ambos",Organize="Por equipo";
    public int MaxMB=4096,Days=30,Limit=4;
    public bool Auto,Tray,Light,Online;
    public List<Peer> Peers=new List<Peer>();
    public List<Publication> Pubs=new List<Publication>();
    public List<Resource> Shares=new List<Resource>();
    public List<Receipt> Receipts=new List<Receipt>();
    public List<string> Events=new List<string>();
    public List<string> Drives=new List<string>();
}
[Serializable] class Item {
    public string Name,Hash;
    public long Size;
    [NonSerialized]public string Local;
}
[Serializable] class Message {
    public string Op,Id,Name,Key,Role,Code,Ref,Error,Info;
    public long Offset;
    public Item[] Files;
    public string[] Titles;
}
class Pending {
    public string Id=U.Random(12),Title,Info,Details,Who;
    public volatile int Answer;
    public DateTime Expire;
}
class Job {
    public string Id=U.Random(12),PeerId,Peer,Title,File="",State="En cola",Error="",Folder="",Pub="";
    public volatile bool Stop,Pause,Ended,OK;
    public bool Out,Initiator;
    public string[] Paths;
    public long Total,Done;
    public DateTime Start=DateTime.Now;
    public int Count,Skipped;
    public string Batch=U.Random(32);
    public double Speed;
    public string Estimate(){
        if(Finished||Speed<=0||Done>=Total)return "";
        return " · aprox. "+Math.Ceiling((Total-Done)/Speed)+" s restantes";
    }
    public bool Finished {get{return Ended||OK;}}
    public void Check(){if(Stop)throw new IOException(Pause?"En pausa":"Cancelada");}
}
class Entry {
    public string Id,IP,Name,Role;
    public DateTime Seen;
}
static class U {
    public static bool Windows=Environment.OSVersion.Platform==PlatformID.Win32NT;
    public static byte[] Json<T>(T x){
        using(var s=new MemoryStream()){new DataContractJsonSerializer(typeof(T)).WriteObject(s,x);return s.ToArray();}
    }
    public static T Read<T>(byte[] b){
        using(var s=new MemoryStream(b)){return (T)new DataContractJsonSerializer(typeof(T),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=typeof(T)==typeof(Config)?300000:60000}).ReadObject(s);}
    }
    public static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","");}
    public static string Hash(byte[] b){using(var h=SHA256.Create())return Hex(h.ComputeHash(b));}
    public static string HashFile(string path){using(var h=SHA256.Create())using(var f=File.OpenRead(path))return Hex(h.ComputeHash(f));}
    public static string Random(int n){byte[] b=new byte[n];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return Hex(b);}
    public static bool Valid(string s){return s!=null&&Regex.IsMatch(s,@"\A[0-9A-F]{64}\z");}
    public static bool Same(string a,string b){if(!Valid(a)||!Valid(b))return false;int v=0;for(int k=0;k<64;k++)v|=a[k]^b[k];return v==0;}
    public static string Short(string s){return s.Substring(0,4)+" "+s.Substring(4,4)+" "+s.Substring(8,4);}
    public static string Clean(string s){return Regex.Replace(s??"", @"[^\p{L}\p{Nd} ._()\-]","_").Trim(' ','.').SubstringSafe(42);}
    public static string SubstringSafe(this string s,int n){return s.Length<=n?s:s.Substring(0,n);}
    public static string Fmt(long n){double x=Math.Max(n,0);int i=0;while(x>=1024&&i<4){x/=1024;i++;}return x.ToString(i==0?"0":"0.#")+" "+new[]{"B","KB","MB","GB","TB"}[i];}
    public static string Time(long until){return until==0?"Sin vencimiento":new DateTime(until,DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm");}
    public static string Reason(Exception ex){return ex.GetBaseException().Message.SubstringSafe(460);}
    public static void Require(bool ok,string error){if(!ok)throw new IOException(error);}
    public static string Full(string p){return Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar);}
    public static bool Under(string p,string parent){
        return (Full(p)+Path.DirectorySeparatorChar).StartsWith(Full(parent)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
    }
    public static void Local(string path){
        Require(!string.IsNullOrWhiteSpace(path)&&Path.IsPathRooted(path)&&!path.StartsWith(@"\\")&&Full(path).Length>2,"Selecciona una carpeta local, fuera de la raíz del disco.");
        if(Windows){
            Require(new DriveInfo(Path.GetPathRoot(path)).DriveType==DriveType.Fixed,"Utiliza un disco local fijo.");
            foreach(var v in new[]{Environment.SpecialFolder.Windows,Environment.SpecialFolder.ProgramFiles,Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.CommonApplicationData,Environment.SpecialFolder.ApplicationData,Environment.SpecialFolder.LocalApplicationData}){
                var p=Environment.GetFolderPath(v);
                if(!string.IsNullOrEmpty(p))Require(!Under(path,p),"Ruta protegida. Elige otra carpeta de trabajo.");
            }
            Require(!Under(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),path),"No compartas un perfil completo.");
        }
        for(string x=Full(path);x!=null&&x.Length>2;x=Path.GetDirectoryName(x)){
            if(!File.Exists(x)&&!Directory.Exists(x))continue;
            Require((File.GetAttributes(x)&FileAttributes.ReparsePoint)==0,"Se bloqueó un enlace o punto de unión en "+x);
        }
    }
    public static void SafeName(string name){
        Require(!string.IsNullOrEmpty(name)&&name.Length<=195,"Nombre demasiado largo o vacío.");
        foreach(string n in name.Split('/')){
            Require(n.Length>0&&n.Length<=155&&!n.EndsWith(".")&&!n.EndsWith(" ")&&!Regex.IsMatch(n,@"[\\:*?""<>|\p{Cc}\p{Cf}]")&&!Regex.IsMatch(n,@"^(CON|CONIN\$|CONOUT\$|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(?:\.|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant)&&!Regex.IsMatch(n,@"^(desktop\.ini|autorun\.inf)$|\.(lnk|scf|url|library-ms|search-ms|website|settingcontent-ms)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant),"Nombre o acceso directo bloqueado por seguridad.");
        }
    }
    public static bool Risk(string n){return Regex.IsMatch(n,@"\.(exe|dll|com|bat|scr|cmd|ps1|vbs|hta|pif|reg|msc|msi|msix|js|jar|vbe|jse|wsf|wsh|cpl|iso|img|docm|xlsm|pptm|chm|svg|html?)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
    public static string Child(string root,string name){
        SafeName(name);
        string dest=Full(Path.Combine(root,name.Replace('/',Path.DirectorySeparatorChar)));
        Require(Under(dest,root)&&(!Windows||dest.Length<245),"La ruta es demasiado larga. Usa un destino más corto.");
        Local(dest);return dest;
    }
    public static IEnumerable<string> Walk(string p){
        Local(p);
        if(File.Exists(p)){yield return p;yield break;}
        foreach(string v in Directory.EnumerateFileSystemEntries(p)){
            FileAttributes a=File.GetAttributes(v);
            if((a&(FileAttributes.Hidden|FileAttributes.System|FileAttributes.ReparsePoint))!=0||Path.GetFileName(v).StartsWith("."))continue;
            if((a&FileAttributes.Directory)!=0){foreach(var child in Walk(v))yield return child;}
            else yield return v;
        }
    }
    public static Item[] Manifest(string[] paths,Job job){
        var list=new List<Item>();
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var root in paths){
            string dir=Path.GetDirectoryName(Full(root));
            foreach(var path in Walk(root)){
                job.Check();
                string n=path.Substring(dir.Length).TrimStart(Path.DirectorySeparatorChar).Replace(Path.DirectorySeparatorChar,'/');
                SafeName(n);Require(names.Add(n),"Dos elementos tienen el mismo nombre relativo. Envíalos por separado.");
                Require(list.Count<2000,"Divide la selección en envíos de hasta 2.000 archivos.");
                job.File=n; Local(path);
                list.Add(new Item{Name=n,Size=new FileInfo(path).Length,Hash=HashFile(path),Local=path});
            }
        }
        Require(list.Count>0,"La selección no contiene archivos visibles.");
        return list.ToArray();
    }
#if TESTING
    [System.Runtime.InteropServices.DllImport("libc",EntryPoint="statvfs")]
    static extern int GetFree(string name,[System.Runtime.InteropServices.Out]ulong[] buf);
#endif
    public static long Free(string path){
#if TESTING
        if(!Windows){var buf=new ulong[32];Require(GetFree(path,buf)==0,"No se pudo consultar el volumen.");return (long)(buf[1]*buf[4]);}
#endif
        return new DriveInfo(Path.GetPathRoot(path)).AvailableFreeSpace;
    }
    public static X509Certificate2 Identity(string home){
        string file=Path.Combine(home,"identidad.bin");
        if(!File.Exists(file)){
            using(var rsa=new RSACng(2048)){
                var req=new CertificateRequest("CN=elsebasbro.local",rsa,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
                req.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature|X509KeyUsageFlags.KeyEncipherment,true));
                using(var cert=req.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1),DateTimeOffset.UtcNow.AddYears(8))){
                    File.WriteAllBytes(file+".tmp",ProtectedData.Protect(cert.Export(X509ContentType.Pfx,""),null,DataProtectionScope.CurrentUser));File.Move(file+".tmp",file);
                }
            }
        }
        return new X509Certificate2(ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser),"",X509KeyStorageFlags.UserKeySet);
    }
}
partial class Hub {
    public Config C;
    public readonly object Sync=new object();
    public List<Job> Jobs=new List<Job>();
    public List<Entry> Seen=new List<Entry>();
    public List<Pending> Waiting=new List<Pending>();
    public string Home,Id,Status="Red desconectada",IP="",Code="";
    public DateTime CodeUntil;
    public X509Certificate2 Cert;
    public Hub(string folder,X509Certificate2 cert=null){
        Home=folder;Directory.CreateDirectory(Home);
        Cert=cert??U.Identity(Home);Id=U.Hash(Cert.RawData);
        var path=Path.Combine(Home,"preferencias.dat");
        if(File.Exists(path)){
            byte[] b=File.ReadAllBytes(path);
            #if TESTING
            if(!U.Windows){C=U.Read<Config>(b);return;}
#endif
            C=U.Read<Config>(ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser));
        }else C=new Config();
    }
    public void Save(){
        lock(Sync){
            string p=Path.Combine(Home,"preferencias.dat");
            byte[] b=U.Json(C);
            #if TESTING
            if(U.Windows)
#endif
                b=ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser);
            File.WriteAllBytes(p+".tmp",b);
            if(File.Exists(p))File.Replace(p+".tmp",p,null);else File.Move(p+".tmp",p);
        }
    }
    public void Log(string what){
        lock(Sync){
            C.Events.Insert(0,DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss")+"   ·   "+what.Replace("\n"," ").Replace("\r"," ").SubstringSafe(600));
            if(C.Events.Count>600)C.Events.RemoveRange(600,C.Events.Count-600);
            try{Save();}catch(Exception e){Status="No se pudo guardar el historial. "+e.Message;}
        }
    }
    public Peer Find(string id){lock(Sync)return C.Peers.FirstOrDefault(a=>a.Id==id);}
    public void Revoke(string id){
        lock(Sync){
            C.Peers.RemoveAll(a=>a.Id==id);
            foreach(var s in C.Pubs)s.Allow=s.Allow.Where(x=>x!=id).ToArray();
            foreach(var j in Jobs.Where(j=>j.PeerId==id))j.Stop=true;
            foreach(var w in Waiting.Where(w=>w.Who==id))w.Answer=-1;
            Log("Se quitó el vínculo con "+U.Short(id));
        }
    }
}
}
