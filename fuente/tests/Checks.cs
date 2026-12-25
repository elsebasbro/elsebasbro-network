using System;
using System.Linq;
using System.IO;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Collections.Generic;
using System.Threading;
namespace Elsebasbro {
static class Checks {
 static void Check(bool ok,string name){if(!ok)throw new Exception("FALLO "+name);Console.WriteLine("OK  "+name);}
 static void Wait(Func<bool> fn,int secs=20){var end=DateTime.Now.AddSeconds(secs);while(!fn()){if(DateTime.Now>end)throw new Exception("Tiempo de espera");Thread.Sleep(20);}}
 static void Denied(Action fn,string name){bool failed=false;try{fn();}catch{failed=true;}Check(failed,name);}
 static void Until(Job j,bool ok=true){Wait(()=>j.Ended,60);Check(j.OK==ok,j.State+"  "+j.Title+"  "+j.Error);}
 static Pending Pending(Hub h){Pending x=null;Wait(()=>{lock(h.Sync)x=h.Waiting.FirstOrDefault(y=>y.Answer==0);return x!=null;});return x;}
 static int Main(string[] args){
    var root=Path.Combine(Path.GetTempPath(),"ebtest"+U.Random(5));
    var list=new List<Hub>();
    try{
        foreach(var n in new[]{"../bad","/etc","a\\b","C:/Windows","file.txt:evil","NUL.txt","A/COM1.log","a/.","aux.test","folder/a.lnk","x\u202Etxt.exe","a//b","abc. "})Denied(()=>U.SafeName(n),"ruta bloqueada "+n);
        for(int i=1;i<=20;i++){
            var cert=new X509Certificate2(Path.Combine(args[0],i+".pfx"),"test");
            var h=new Hub(Path.Combine(root,"pc"+i),cert);
            h.C.Name="EQUIPO-"+i;h.C.Role=i==1?"Principal":"Usuario";
            h.C.Inbox=Path.Combine(h.Home,"recepcion");
            h.Start(IPAddress.Parse("127.0.0."+i),IPAddress.Parse("255.0.0.0"),false);
            list.Add(h);
        }
        var admin=list[0];var user=list[1];var r=user.Hello(admin.IP);Check(r.Id==admin.Id,"identidad TLS");
        admin.NewCode();Denied(()=>user.Pair(r,"000000"),"código incorrecto");
        Exception failure=null;
        Hub.Run(delegate{try{user.Pair(r,admin.Code);}catch(Exception e){failure=e;Console.WriteLine(e);}});
        Pending(admin).Answer=1;Wait(()=>user.Find(admin.Id)!=null||failure!=null);
        Check(failure==null&&admin.Find(user.Id)!=null,"aprobación de vínculo en ambos extremos");
        var p=user.Find(admin.Id);Console.WriteLine(user.TestSpeed(p));
        var dir=Path.Combine(root,"material");Directory.CreateDirectory(dir);
        var path=Path.Combine(dir,"guía número 1.txt");File.WriteAllText(path,"una prueba en español");
        string[] single={path};
        var job=user.Launch(p,single);
        Pending(admin).Answer=-1;Until(job,false);Check(!admin.C.Receipts.Any(),"rechazo sin escribir el archivo");
        job=user.Launch(p,single);
        Pending(admin).Answer=1;Until(job);Check(File.ReadAllText(admin.C.Receipts[0].Path)==File.ReadAllText(path),"recepción manual e integridad");
        admin.C.Auto=true;
        Until(user.Launch(p,single));Check(admin.C.Receipts.Count==2,"automática y conservar ambos");
        admin.C.Duplicate="Comparar contenido";Until(user.Launch(p,single));Check(admin.C.Receipts.Count==2,"duplicado omitido");
        var rc=admin.C.Receipts[0];admin.Trash(rc,false);Check(!File.Exists(rc.Path)&&File.Exists(rc.Trash),"papelera");admin.Trash(rc,true);Check(File.Exists(rc.Path),"restauración");
        var danger=Path.Combine(dir,"programa.exe");File.WriteAllText(danger,"inert");job=user.Launch(p,new[]{danger});Pending(admin).Answer=-1;Until(job,false);File.Delete(danger);
        var pub=new Publication{Id=U.Random(12),Paths=new[]{dir},Allow=new[]{admin.Id},Title="Guías"};
        lock(user.Sync)user.C.Pubs.Add(pub);
        var other=admin.Find(user.Id);Check(admin.List(other).Length==1,"catálogo autorizado");Until(admin.Launch(other,null,pub.Id,pub.Title));
        pub.Until=DateTime.UtcNow.AddMinutes(-1).Ticks;Check(admin.List(other).Length==0,"caducidad");Until(admin.Launch(other,null,pub.Id,pub.Title),false);
        for(int i=2;i<list.Count;i++){
            var h=list[i];string key=U.Random(32);
            h.C.Peers.Add(new Peer{Id=admin.Id,IP=admin.IP,Key=key,Name=admin.C.Name});
            admin.C.Peers.Add(new Peer{Id=h.Id,IP=h.IP,Key=key,Name=h.C.Name});
        }
        admin.C.Duplicate="Conservar ambos";
        var data=new byte[1048576];new Random(19).NextBytes(data);var binary=Path.Combine(dir,"archivo.bin");File.WriteAllBytes(binary,data);
        File.WriteAllBytes(Path.Combine(dir,"vacío.txt"),new byte[0]);
        var jobs=list.Skip(1).Select(h=>h.Launch(h.Find(admin.Id),new[]{dir})).ToArray();
        Wait(()=>jobs.All(x=>x.Ended),55);foreach(var j in jobs.Where(x=>!x.OK))Console.WriteLine(j.Error);
        Check(jobs.All(x=>x.OK)&&admin.C.Receipts.Count(x=>x.Path.EndsWith("archivo.bin")&&U.HashFile(x.Path)==U.HashFile(binary))==19,"20 instancias · 19 envíos concurrentes con 3 archivos cada uno · límite entrante 4");
        Check(admin.C.Receipts.Count(x=>x.Path.EndsWith("vacío.txt"))==19,"19 archivos vacíos");
        var big=Path.Combine(dir,"largo.bin");using(var f=File.Create(big))for(int n=0;n<32;n++)f.Write(data,0,data.Length);
        job=user.Launch(p,new[]{big});Wait(()=>job.Done>0||job.Ended);job.Pause=job.Stop=true;Until(job,false);
        Thread.Sleep(600);Check(Directory.EnumerateFiles(admin.C.Inbox,"*.part",SearchOption.AllDirectories).Any(),"se conserva la parte incompleta");
        Until(user.Launch(p,new[]{big},"","",job.Batch));Check(U.HashFile(admin.C.Receipts[0].Path)==U.HashFile(big),"reanudación íntegra");
        var already=admin.C.Receipts.Count;
        Until(user.Launch(p,new[]{big},"","",job.Batch));Check(admin.C.Receipts.Count==already,"reintento de lote sin duplicar el archivo ya confirmado");
        admin.C.MaxMB=1;Until(user.Launch(p,new[]{big}),false);admin.C.MaxMB=4096;
        var first=admin.Find(user.Id);first.Manual=true;job=user.Launch(p,single);Pending(admin).Answer=-1;Until(job,false);first.Manual=false;
        first.Block=true;Until(user.Launch(p,single),false);first.Block=false;
        var newer=admin.C.Receipts[0];File.AppendAllText(newer.Path,"modificado externamente");
        Denied(()=>admin.Trash(newer,false),"papelera no mueve archivos sustituidos fuera de la app");
        admin.Save();var reloaded=new Hub(admin.Home,admin.Cert);Check(reloaded.C.Peers.Count==19,"persistencia de vínculos");
        var orig=p.Key;p.Key=U.Random(32);Denied(()=>user.List(p),"clave incorrecta");p.Key=orig;
        admin.Revoke(user.Id);Denied(()=>user.List(p),"revocación");
        Console.WriteLine("PRUEBAS COMPLETAS");return 0;
    }catch(Exception e){Console.WriteLine(e);foreach(var h in list.Take(2))Console.WriteLine(String.Join("\n",h.C.Events.Take(5)));return 1;}
    finally{foreach(var h in list)h.Close();Thread.Sleep(200);if(Directory.Exists(root))Directory.Delete(root,true);}
 }
}
}
