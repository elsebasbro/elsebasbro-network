using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net.Security;
using System.Threading;
using System.Collections.Generic;
namespace Elsebasbro {
partial class Hub {
    readonly HashSet<string> reserved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly object disk=new object();
    int activeIn,activeOut;
    long reservedBytes;
    void Track(Job j){
        lock(Sync){
            if(Jobs.Count>=120)Jobs.RemoveAll(x=>x.Finished&&x.OK);
            U.Require(Jobs.Count<240,"Limpia las transferencias finalizadas.");
            Jobs.Insert(0,j);
        }
    }
    void Finish(Job j,Exception e){
        j.Speed=0;j.OK=e==null;
        j.State=j.OK?(j.Skipped==0?"Completada":"Con omisiones · "+j.Skipped):j.Pause?"En pausa":j.Stop?"Cancelada":"Interrumpida";
        j.Error=e==null?"":U.Reason(e);j.Ended=true;
        Log(j.State+" · "+j.Peer+" · "+j.Title+" · "+U.Fmt(j.Done)+(j.Error==""?"":" · "+j.Error));
    }
    void Slot(Job j,bool input){
        j.State="En cola";
        var until=DateTime.Now.AddMinutes(4);
        for(;;){
            j.Check();
            lock(Sync){
                if((input?activeIn:activeOut)<C.Limit){if(input)activeIn++;else activeOut++;return;}
            }
            U.Require(DateTime.Now<until,"Cola ocupada. Reintenta cuando finalicen los otros envíos.");Thread.Sleep(200);
        }
    }
    public Job Launch(Peer p,string[] paths,string pub="",string title="",string retry=null){
        U.Require(p!=null&&Running,"Activa la red y elige un equipo vinculado.");
        var j=new Job{Batch=retry??U.Random(32),Initiator=true,Peer=p.Name,PeerId=p.Id,Paths=paths,Pub=pub,Out=paths!=null,Title=paths==null?title:paths.Length==1?Path.GetFileName(paths[0]):paths.Length+" elementos"};
        Track(j);
        Run(delegate{
            try{
                if(j.Out){
                    Slot(j,false);
                    try{
                        j.State="Calculando integridad";var items=U.Manifest(paths,j);
                        j.State="Conectando";j.Check();
                        Request(p,"offer",null,s=>{Confirmed(s);SendFiles(s,j,items);});
                    }finally{lock(Sync)activeOut--;}
                }else Request(p,"get",pub,s=>Receive(s,j,p,true));
                Finish(j,null);
            }catch(Exception e){Finish(j,e);}
        });return j;
    }
    static void Progress(Job j,int count){
        j.Done+=count;j.Speed=j.Done/Math.Max(.15,(DateTime.Now-j.Start).TotalSeconds);
    }
    void SendFiles(SslStream s,Job j,Item[] items){
        j.Total=items.Sum(i=>i.Size);j.Count=items.Length;j.State="Esperando aceptación";
        Write(s,new Message{Op="batch",Files=items,Code=j.Batch});Confirmed(s);
        j.State="Enviando";j.Start=DateTime.Now;
        byte[] buf=new byte[Buf];
        foreach(var item in items){
            j.Check();if(!j.Initiator)PublicationFor(j.PeerId,j.Pub);
            j.File=item.Name;
            Message r=Read(s,4096);
            U.Require(r.Op=="offset"&&r.Offset>=0&&r.Offset<=item.Size,"El receptor envió una posición no válida.");
            j.Done+=r.Offset;
            if(r.Info=="skip"||r.Info=="same"){if(r.Info=="skip")j.Skipped++;j.State="Omitido";continue;}
            j.State="Enviando";
            U.Local(item.Local);
            using(var f=new FileStream(item.Local,FileMode.Open,FileAccess.Read,FileShare.Read)){
                U.Require(f.Length==item.Size,"El archivo cambió. Reintenta.");f.Position=r.Offset;
                long left=item.Size-r.Offset;
                while(left>0){
                    j.Check();if(!j.Initiator)PublicationFor(j.PeerId,j.Pub);int n=f.Read(buf,0,(int)Math.Min(left,Buf));U.Require(n>0,"El archivo cambió durante el envío.");
                    s.Write(buf,0,n);left-=n;Progress(j,n);
                }
            }
            s.Flush();j.State="Verificando";Confirmed(s);
        }
        Confirmed(s);
    }
    public static long Validate(Item[] files,int max){
        U.Require(files!=null&&files.Length>0&&files.Length<=2000,"Número de archivos no válido.");
        var set=new HashSet<string>(StringComparer.OrdinalIgnoreCase);long total=0;
        foreach(var item in files){
            U.Require(item!=null&&U.Valid(item.Hash)&&item.Size>=0&&item.Size<=(long)max*1048576,"Archivo inválido o mayor que el límite de "+max+" MB.");
            U.SafeName(item.Name);U.Require(set.Add(item.Name),"Se repitió un archivo en el envío.");
            total=checked(total+item.Size);
        }
        return total;
    }
    public string DirectoryFor(Peer p){
        string folder=U.Clean(p.Name)+"-"+p.Id.Substring(0,10);
        if(C.Organize=="Por fecha")folder=Path.Combine(DateTime.Today.ToString("yyyy-MM-dd"),folder);
        return Path.Combine(C.Inbox,folder);
    }
    void Receive(SslStream s,Job j,Peer p,bool requested){
        var batch=Read(s);
        U.Require(batch.Op=="batch","Se esperaba una entrega de archivos.");
        var files=batch.Files;
        U.Require(U.Valid(batch.Code),"Entrega sin identificador.");if(!requested)j.Batch=batch.Code;
        long total=Validate(files,C.MaxMB);
        j.Total=total;j.Count=files.Length;
        j.Title=files.Length==1?files[0].Name:files.Length+" archivos · "+files[0].Name;
        bool sensitive=files.Any(i=>U.Risk(i.Name));
        if(sensitive||(!requested&&(!C.Auto||p.Manual))){
            j.State="Pendiente de aprobación";
            string summary=files.Length+" archivo(s) · "+U.Fmt(total)+(sensitive?" · Revisar tipo de archivo":"");
            U.Require(Approve(new Pending{Title=(sensitive?"Revisar  ·  ":"Recibir de  ")+p.Name,Info=summary+"  ·  "+files[0].Name,Who=p.Id,Details=summary+"\r\n"+String.Join("\r\n",files.Select(i=>i.Name+"   "+U.Fmt(i.Size)))},240,j),"Solicitud rechazada o vencida.");
        }
        j.Check();U.Require(Find(p.Id)==p&&(requested||!p.Block),"El vínculo ya no permite recibir.");
        string folder=DirectoryFor(p);U.Local(folder);Directory.CreateDirectory(folder);U.Local(folder);
        j.Folder=folder;
        Slot(j,true);
        bool held=false;
        try{
            lock(Sync){
                U.Require(U.Free(folder)-reservedBytes>=total+33554432,"Espacio insuficiente para la entrega y la reserva de 32 MB.");
                reservedBytes+=total;held=true;
            }
            Ok(s);j.Start=DateTime.Now;
            foreach(var item in files){
                j.Check();
                U.Require(!item.Name.Split('/').Any(n=>n.StartsWith(".ebn-",StringComparison.OrdinalIgnoreCase)),"Nombre reservado.");
                string dest=U.Child(folder,item.Name);
                string key=U.Hash(Encoding.UTF8.GetBytes(p.Id+"|"+item.Name+"|"+item.Hash));
                string temp=U.Child(folder,".ebn-"+key+".part");
                lock(Sync)U.Require(reserved.Add(temp),"Ya hay una copia en curso. Espera antes de reintentar.");
                try{AcceptFile(s,j,item,temp,dest,p);}finally{lock(Sync)reserved.Remove(temp);}
            }
            Ok(s);
        }finally{lock(Sync){activeIn--;if(held)reservedBytes-=total;}}
    }
    static string Available(string dest){
        if(!File.Exists(dest)&&!Directory.Exists(dest))return dest;
        string ext=Path.GetExtension(dest),stem=dest.Substring(0,dest.Length-ext.Length);
        for(int i=2;i<10000;i++){
            string p=stem+" ("+i+")"+ext;if(!File.Exists(p)&&!Directory.Exists(p))return p;
        }
        throw new IOException("Demasiados duplicados.");
    }
    void AcceptFile(SslStream s,Job j,Item item,string temp,string dest,Peer p){
        j.File=item.Name;j.State="Recibiendo";
        string delivery=U.Hash(Encoding.UTF8.GetBytes(p.Id+"|"+j.Batch+"|"+item.Hash+"|"+item.Name));
        Receipt confirmed;
        lock(Sync)confirmed=C.Receipts.FirstOrDefault(x=>x.Delivery==delivery&&x.Deleted==0);
        if(confirmed!=null&&File.Exists(confirmed.Path)){
            U.Local(confirmed.Path);
            if(U.HashFile(confirmed.Path)==item.Hash){
                Write(s,new Message{Op="offset",Offset=item.Size,Info="same"});j.Done+=item.Size;return;
            }
        }
        U.Require(!Path.GetFileName(dest).StartsWith(".ebn-",StringComparison.OrdinalIgnoreCase),"Nombre reservado.");
        Directory.CreateDirectory(Path.GetDirectoryName(dest));U.Local(dest);U.Local(temp);
        bool replace=false;
        if(File.Exists(dest)){
            string mode=C.Duplicate;
            bool skip=mode=="Omitir"||(mode=="Comparar contenido"&&new FileInfo(dest).Length==item.Size&&U.HashFile(dest)==item.Hash);
            if(mode=="Preguntar"){
                j.State="Archivo duplicado";
                skip=!Approve(new Pending{Title="¿Guardar otra copia?",Info=item.Name+"   ·   "+p.Name,Who=p.Id,Details="Aceptar conserva ambos archivos. Rechazar omite este duplicado."},150,j);
            }
            if(skip){
                Write(s,new Message{Op="offset",Offset=item.Size,Info="skip"});j.Done+=item.Size;j.Skipped++;
                Log("Duplicado omitido · "+p.Name+" · "+item.Name);return;
            }
            if(mode=="Reemplazar con permiso"){
                j.State="Autorizar reemplazo";
                replace=Approve(new Pending{Title="¿Reemplazar una entrega?",Info=item.Name+"   ·   "+p.Name,Who=p.Id,Details="Se enviará el anterior a la papelera de la app. Rechazar conserva ambos."},150,j);
            }
        }
        j.State="Recibiendo";
        using(var f=new FileStream(temp,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
            if(f.Length>item.Size)f.SetLength(0);
            if(U.Windows)File.SetAttributes(temp,FileAttributes.Hidden);
            f.Position=f.Length;j.Done+=f.Length;
            Write(s,new Message{Op="offset",Offset=f.Length});
            var buf=new byte[Buf];
            long left=item.Size-f.Length;
            while(left>0){
                j.Check();int n=s.Read(buf,0,(int)Math.Min(Buf,left));
                U.Require(n>0,"Transferencia interrumpida. Reintenta para continuar.");
                f.Write(buf,0,n);left-=n;Progress(j,n);
            }
            f.Flush(true);
        }
        j.Check();j.State="Verificando";
        if(U.HashFile(temp)!=item.Hash){File.Delete(temp);throw new IOException("Contenido distinto del original. Se descartó la copia incompleta.");}
        lock(disk){
            j.Check();U.Local(dest);U.Local(temp);
            if(U.Windows){
                File.SetAttributes(temp,FileAttributes.Normal);
                Win.Mark(temp);
            }
            if(replace&&File.Exists(dest)){
                Receipt previous;
                lock(Sync)previous=C.Receipts.FirstOrDefault(x=>x.Path==dest&&x.Deleted==0);
                if(previous!=null)Trash(previous,false);
            }
            string final=Available(dest);U.Local(final);File.Move(temp,final);
            lock(Sync){
                C.Receipts.Insert(0,new Receipt{Path=final,From=p.Name,Bytes=item.Size,Hash=item.Hash,Delivery=delivery,Date=DateTime.Now.ToString("dd/MM/yy HH:mm")});
                if(C.Receipts.Count>4500){int old=C.Receipts.FindLastIndex(r=>r.Deleted==0);if(old>0)C.Receipts.RemoveAt(old);}
            }
        }
        Ok(s);
    }
    public void Trash(Receipt r,bool restore){
        lock(disk){
            U.Local(r.Path);
            if(restore){
                U.Local(r.Trash);Directory.CreateDirectory(Path.GetDirectoryName(r.Path));
                r.Path=Available(r.Path);File.Move(r.Trash,r.Path);r.Deleted=0;r.Trash=null;
            }else{
                U.Require(File.Exists(r.Path)&&r.Hash==U.HashFile(r.Path),"El archivo original cambió o se movió. Revisa su ubicación en el Explorador.");
                string path=Path.Combine(Path.GetDirectoryName(r.Path),".ebn-"+U.Random(20)+".trash");
                U.Local(path);File.Move(r.Path,path);r.Trash=path;r.Deleted=DateTime.UtcNow.Ticks;
            }
            Log((restore?"Recuperado · ":"A la papelera · ")+r.Path);
        }
    }
    public void Purge(){
        Receipt[] all;
        lock(Sync)all=C.Receipts.Where(r=>r.Deleted>0&&r.Deleted<DateTime.UtcNow.AddDays(-C.Days).Ticks).ToArray();
        lock(disk)foreach(var r in all)try{
            if(r.Deleted==0||r.Trash==null||!Path.GetFileName(r.Trash).StartsWith(".ebn-")||!r.Trash.EndsWith(".trash"))continue;
            U.Local(r.Trash);if(File.Exists(r.Trash)&&U.HashFile(r.Trash)!=r.Hash)continue;File.Delete(r.Trash);lock(Sync)C.Receipts.Remove(r);
        }catch{}
        if(all.Length>0)Save();
    }
}
}
