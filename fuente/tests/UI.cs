using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;
namespace Elsebasbro {
class UI {
 static void Shot(View v,string path,string name,int w=1140,int h=780){
    using(var b=new Bitmap(w,h))using(var g=Graphics.FromImage(b)){
        v.Draw(g,w,h);
        foreach(var r in v.Hits)if(r.Box.X<0||r.Box.Right>w||r.Box.Bottom>h)throw new Exception(name+" hit "+r.Key);
        b.Save(Path.Combine(path,name+".png"));
    }
 }
 [STAThread]static void Main(string[] args){
    var hub=new Hub(Path.Combine(Path.GetTempPath(),"ebui"+U.Random(4)),new X509Certificate2(args[0],"test"));
    var c=hub.C;c.Name="PC-PRINCIPAL";c.Inbox=@"D:\Red local\Entregas";
    var v=new View{Hub=hub,Free=387432333312};
    string folder=args[1];
    Shot(v,folder,"Primer-inicio");
    c.Role="Principal";hub.Running=true;hub.Status="Red activa";hub.IP="192.168.1.14";
    var names=new[]{"PC-DISEÑO","PORTÁTIL-02","RECEPCIÓN","PC-OFICINA","PC-VENTAS","ARCHIVO","PC-07","PC-08","PC-09","PC-10","PC-11","PC-12"};
    for(int i=0;i<names.Length;i++){
        var p=new Peer{Name=names[i],IP="192.168.1."+(30+i),Id=U.Random(32),Role="Usuario"};
        c.Peers.Add(p);
        if(i<8)hub.Seen.Add(new Entry{Id=p.Id,IP=p.IP,Name=p.Name,Seen=DateTime.Now});
        if(i==0||i==2)v.Selected.Add(p.Id);
    }
    hub.Waiting.Add(new Pending{Title="Recibir de  PC-DISEÑO",Info="3 archivos · 64 MB  ·  Manual de marca.pdf"});
    hub.Waiting.Add(new Pending{Title="Recibir de  PC-OFICINA",Info="1 archivo · 1.2 MB  ·  Inventario.xlsx"});
    v.Paths.Add(@"D:\Proyectos\Guías de trabajo");v.Paths.Add(@"D:\Proyectos\Cronograma.pdf");
    for(int i=0;i<4;i++){
        var file=new[]{"Presentación.pptx","Informe semanal.pdf","Diseño editorial.zip","Material de apoyo.zip"}[i];
        hub.Jobs.Add(new Job{Peer=names[i],Title=file,Total=128000000,Done=i>1?128000000:(i+1)*43000000,State=i>1?"Completada":"Recibiendo",OK=i>1,Speed=i>1?0:12630000});
        c.Receipts.Add(new Receipt{From=names[i],Path=file,Bytes=1099511,Date=DateTime.Now.ToString("dd/MM/yy HH:mm")});
    }
    foreach(var page in v.Pages){
        v.Page=page;Shot(v,folder,page);
        v.Scroll=0;
        Shot(v,folder,"small-"+page,930,575);v.Scroll=v.Maximum;Shot(v,folder,"last-"+page,930,575);v.Scroll=0;
        Console.WriteLine("OK  "+page);
    }
    c.Light=true;v.Page="Inicio";Shot(v,folder,"Claro");
    if(args.Length>2){
        hub.Jobs.Clear();hub.Waiting.Clear();Application.EnableVisualStyles();
        using(var win=new Window(hub)){
            var timer=new Timer{Interval=600};timer.Tick+=(o,e)=>{timer.Stop();win.Close();};
            timer.Start();Application.Run(win);
        }
        Console.WriteLine("OK  Ciclo de ventana de Windows Forms en Mono");
    }
 }
}
}
