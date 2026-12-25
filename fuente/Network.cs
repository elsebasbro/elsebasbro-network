using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
namespace Elsebasbro {
partial class Hub {
    public const int Port=47731,Beacon=47732;
    TcpListener listener;
    UdpClient udp;
    public volatile bool Running;
    int cycle,attempts;
    readonly SemaphoreSlim sockets=new SemaphoreSlim(48);
    readonly HashSet<TcpClient> open=new HashSet<TcpClient>();
    IPAddress local,mask;
    public static void Run(Action f){new Thread(new ThreadStart(f)){IsBackground=true}.Start();}
    static bool Private(byte[] b){
#if TESTING
        if(!U.Windows&&b.Length==4&&b[0]==127)return true;
#endif
        return b.Length==4&&(b[0]==10||(b[0]==172&&b[1]>=16&&b[1]<=31)||(b[0]==192&&b[1]==168));}
    public bool InLan(string ip){
        IPAddress a;if(!IPAddress.TryParse(ip,out a)||local==null||mask==null)return false;
        var b=a.GetAddressBytes();var h=local.GetAddressBytes();var m=mask.GetAddressBytes();
        if(!Private(b)||a.Equals(local))return false;
        for(int i=0;i<4;i++)if((b[i]&m[i])!=(h[i]&m[i]))return false;
        return true;
    }
    public static List<UnicastIPAddressInformation> Interfaces(){
        return NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==OperationalStatus.Up&&n.NetworkInterfaceType!=NetworkInterfaceType.Loopback)
        .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Where(a=>a.Address.AddressFamily==AddressFamily.InterNetwork&&Private(a.Address.GetAddressBytes())&&a.IPv4Mask!=null).ToList();
    }
    public void Start(IPAddress addr,IPAddress subnet,bool discover=true){
        Close();
        U.Require(Private(addr.GetAddressBytes()),"Elige una dirección IPv4 de red local.");
        local=addr;mask=subnet;IP=local.ToString();
        listener=new TcpListener(addr,Port);listener.Start(64);
        var socket=listener;int era=++cycle;Running=true;Status="Red activa";
        Run(delegate{
            while(Running&&era==cycle){
                try{
                    var t=socket.AcceptTcpClient();
                    string remote=((IPEndPoint)t.Client.RemoteEndPoint).Address.ToString();
                    if(!InLan(remote)||!sockets.Wait(0)){t.Close();continue;}
                    lock(Sync)open.Add(t);
                    Run(delegate{try{using(t){if(era==cycle)Handle(t,remote);}}catch{}finally{lock(Sync)open.Remove(t);sockets.Release();}});
                }catch{if(era==cycle)Thread.Sleep(150);}
            }
        });
        if(discover)try{
            udp=new UdpClient(AddressFamily.InterNetwork);udp.EnableBroadcast=true;
            udp.Client.Bind(new IPEndPoint(IPAddress.Any,Beacon));var u=udp;
            Run(delegate{
                var source=new IPEndPoint(IPAddress.Any,0);
                while(Running&&era==cycle)try{
                    var b=u.Receive(ref source);if(b.Length>420||!InLan(source.Address.ToString()))continue;
                    var w=Encoding.UTF8.GetString(b).Split('|');
                    if(w.Length!=4||w[0]!="EBN1"||!U.Valid(w[1])||w[1]==Id)continue;
                    lock(Sync){
                        Seen.RemoveAll(z=>z.Id==w[1]||z.Seen<DateTime.Now.AddSeconds(-30));
                        if(Seen.Count<80)Seen.Add(new Entry{Id=w[1],IP=source.Address.ToString(),Name=U.Clean(w[2]),Role=U.Clean(w[3]),Seen=DateTime.Now});
                    }
                }catch{if(era==cycle)Thread.Sleep(200);}
            });
            Run(delegate{while(Running&&era==cycle){Announce();Thread.Sleep(4000);}});
        }catch{Status="Conexión por IP disponible. Anuncios UDP bloqueados.";}
        Log("Red activa en "+IP+" · "+C.Role);
    }
    public void Announce(){
        if(!Running||udp==null)return;
        try{
            var b=local.GetAddressBytes();var m=mask.GetAddressBytes();
            for(int i=0;i<4;i++)b[i]=(byte)(b[i]|(~m[i]&255));
            var msg=Encoding.UTF8.GetBytes("EBN1|"+Id+"|"+U.Clean(C.Name)+"|"+C.Role);
            using(var u=new UdpClient(new IPEndPoint(local,0))){u.EnableBroadcast=true;u.Send(msg,msg.Length,new IPEndPoint(new IPAddress(b),Beacon));}
        }catch{Status="Anuncio no disponible. Usa la IP.";}
    }
    public void Close(){
        Running=false;cycle++;IP="";Status="Red desconectada";
        try{if(listener!=null)listener.Stop();if(udp!=null)udp.Close();}catch{}udp=null;
        lock(Sync){
            Code="";Seen.Clear();
            foreach(var j in Jobs.Where(j=>!j.Finished))j.Stop=true;
            foreach(var w in Waiting)w.Answer=-1;
            foreach(var t in open.ToArray())try{t.Close();}catch{}
        }
    }
    public void NewCode(){
        U.Require(Running,"Activa la red antes de vincular.");
        lock(Sync){
            Code=(100000+Convert.ToUInt32(U.Random(4),16)%900000).ToString();
            CodeUntil=DateTime.Now.AddMinutes(5);attempts=0;
        }
    }
    static void Exact(Stream s,byte[] b,int n){
        for(int p=0;p<n;){int k=s.Read(b,p,n-p);if(k<1)throw new EndOfStreamException("Conexión interrumpida. Puedes reintentar.");p+=k;}
    }
    static void Write(Stream s,Message x){
        var b=U.Json(x);U.Require(b.Length<=2000000,"La lista de archivos excede el límite.");
        var len=BitConverter.GetBytes(b.Length);s.Write(len,0,4);s.Write(b,0,b.Length);s.Flush();
    }
    static Message Read(Stream s,int max=2000000){
        var h=new byte[4];Exact(s,h,4);int len=BitConverter.ToInt32(h,0);
        U.Require(len>=2&&len<=max,"Mensaje no válido.");
        byte[] b=new byte[len];Exact(s,b,len);
        var m=U.Read<Message>(b);U.Require(m!=null,"Respuesta vacía.");
        if(!String.IsNullOrEmpty(m.Error))throw new IOException(m.Error.SubstringSafe(240));return m;
    }
    static void Confirmed(Stream s){U.Require(Read(s,4096).Op=="ok","El otro equipo no confirmó la operación.");}
    static void Ok(Stream s){Write(s,new Message{Op="ok"});}
    bool Approve(Pending w,int seconds,Job job=null){
        w.Expire=DateTime.Now.AddSeconds(seconds);
        lock(Sync){U.Require(Waiting.Count<32&&Waiting.Count(x=>x.Who==w.Who)<4,"Demasiadas solicitudes pendientes.");Waiting.Add(w);}
        try{
            while(Running&&w.Answer==0&&DateTime.Now<w.Expire){if(job!=null)job.Check();Thread.Sleep(150);}
            return Running&&w.Answer==1;
        }finally{lock(Sync)Waiting.Remove(w);}
    }
    public void Connect(string ip,string pin,Action<SslStream,string> action){
        U.Require(Running&&InLan(ip),"La IP debe pertenecer a la subred activa. Revisa la dirección del otro PC.");
        using(var tcp=new TcpClient(new IPEndPoint(local,0))){
            lock(Sync)open.Add(tcp);
            try{
                var ar=tcp.BeginConnect(IPAddress.Parse(ip),Port,null,null);
                using(ar.AsyncWaitHandle)U.Require(ar.AsyncWaitHandle.WaitOne(4500),"El equipo no responde. Revisa la IP, la aplicación y el firewall privado.");
                tcp.EndConnect(ar);tcp.NoDelay=true;tcp.ReceiveTimeout=15000;tcp.SendTimeout=15000;
                string actual="";
                using(var s=new SslStream(tcp.GetStream(),false,(sender,cert,chain,err)=>{
                    if(cert==null)return false;
                    actual=U.Hash(cert.GetRawCertData());
                    // Sin vínculo solo se permite consultar la identidad, jamás enviar credenciales.
                    return pin==null||U.Same(pin,actual);
                })){
                    s.AuthenticateAsClient("elsebasbro.local",null,SslProtocols.Tls12,false);
                    U.Require(U.Valid(actual)&&(pin==null||U.Same(pin,actual)),"La identidad del equipo cambió.");
                    s.ReadTimeout=330000;s.WriteTimeout=40000;action(s,actual);
                }
            }finally{lock(Sync)open.Remove(tcp);}
        }
    }
    public Entry Hello(string ip){
        Entry item=null;
        Connect(ip,null,(s,actual)=>{
            Write(s,new Message{Op="hello"});var m=Read(s,4096);
            item=new Entry{Id=actual,Name=U.Clean(m.Name),Role=U.Clean(m.Role),IP=ip,Seen=DateTime.Now};
        });return item;
    }
    public void Pair(Entry remote,string code){
        U.Require(Find(remote.Id)==null&&remote.Id!=Id,"Equipo ya vinculado. Verifica su identidad en Dispositivos.");
        Connect(remote.IP,remote.Id,(s,pin)=>{
            string key=U.Random(32);
            Write(s,new Message{Op="pair",Id=Id,Code=code,Key=key,Name=C.Name,Role=C.Role});
            Confirmed(s);
            lock(Sync){
                C.Peers.Add(new Peer{Id=pin,Key=key,IP=remote.IP,Name=remote.Name,Role=remote.Role});
                Log("Vínculo confirmado con "+remote.Name+" · "+remote.IP);
            }
        });
    }
    void Handle(TcpClient t,string ip){
        t.NoDelay=true;t.ReceiveTimeout=15000;t.SendTimeout=20000;
        using(var s=new SslStream(t.GetStream(),false)){
            s.AuthenticateAsServer(Cert,false,SslProtocols.Tls12,false);
            Peer p=null;
            try{
                var m=Read(s,4096);
                if(m.Op=="hello"){Write(s,new Message{Name=C.Name,Role=C.Role});return;}
                U.Require(U.Valid(m.Id)&&U.Valid(m.Key)&&m.Id!=Id,"Identidad no válida.");
                s.ReadTimeout=330000;s.WriteTimeout=40000;
                if(m.Op=="pair"){
                    lock(Sync){
                        U.Require(!string.IsNullOrEmpty(Code)&&CodeUntil>DateTime.Now&&++attempts<=6&&m.Code==Code&&Find(m.Id)==null,"Código vencido, incorrecto o vínculo ya existente. Genera uno nuevo.");
                        Code="";
                    }
                    string who=U.Clean(m.Name);
                    U.Require(Approve(new Pending{Title="Vincular  ·  "+who,Who=m.Id,Info=ip+"   ·   Huella "+U.Short(m.Id),Details="Comprueba que la huella coincide con la que aparece en el otro PC. Vincular permite solicitar envíos. Tú eliges qué publicar."},150),"Vinculación rechazada o vencida.");
                    lock(Sync){
                        U.Require(Find(m.Id)==null,"Ya existe el vínculo.");
                        C.Peers.Add(new Peer{Id=m.Id,Name=who,IP=ip,Key=m.Key,Role=U.Clean(m.Role)});
                        Log("Vínculo aprobado con "+who+" · "+ip);
                    }
                    Ok(s);return;
                }
                p=Find(m.Id);
                U.Require(p!=null&&U.Same(p.Key,m.Key),"Vínculo no válido. Vincula los dos equipos de nuevo.");
                lock(Sync){if(p.IP!=ip){p.IP=ip;Save();}}
                if(m.Op=="list"){
                    string[] titles;
                    lock(Sync)titles=C.Pubs.Where(a=>a.Live&&a.Allow.Contains(p.Id)).Select(a=>a.Id+"|"+a.Title+" · "+U.Time(a.Until)).ToArray();
                    Write(s,new Message{Titles=titles});return;
                }
                if(m.Op=="speed"){SpeedServer(s);return;}
                if(m.Op=="ping"){Ok(s);return;}
                U.Require(m.Op=="offer"||m.Op=="get","Operación no reconocida.");
                Job job=new Job{PeerId=p.Id,Peer=p.Name,Title=m.Op=="get"?"Descarga solicitada":"Envío entrante",Out=m.Op=="get",Pub=m.Ref};
                Track(job);
                try{
                    if(m.Op=="get"){
                        var pub=PublicationFor(p.Id,m.Ref);
                        job.Title=pub.Title;job.State="Preparando";
                        SendFiles(s,job,U.Manifest(pub.Paths,job));
                    }else{
                        U.Require(!p.Block,"Este equipo ha desactivado la recepción para tu vínculo.");
                        Ok(s);Receive(s,job,p,false);
                    }
                    Finish(job,null);
                }catch(Exception ex){Finish(job,ex);throw;}
            }catch(Exception ex){try{Write(s,new Message{Error=ex is IOException&&!(ex is FileNotFoundException)&&!(ex is DirectoryNotFoundException)?U.Reason(ex):"No se pudo completar la operación. Revisa el historial del receptor."});}catch{}}
        }
    }
    Publication PublicationFor(string who,string id){
        lock(Sync){var r=C.Pubs.FirstOrDefault(x=>x.Id==id&&x.Live&&x.Allow.Contains(who));U.Require(r!=null,"Publicación vencida o sin permiso.");return r;}
    }
    void Request(Peer p,string op,string reference,Action<SslStream> body){
        U.Require(p!=null&&Find(p.Id)==p,"Vínculo revocado.");
        string address=p.IP;
        lock(Sync){var hint=Seen.FirstOrDefault(e=>e.Id==p.Id&&e.Seen>DateTime.Now.AddSeconds(-15));if(hint!=null)address=hint.IP;}
        Connect(address,p.Id,(s,pin)=>{
            Write(s,new Message{Op=op,Ref=reference,Id=Id,Key=p.Key});
            body(s);
        });
    }
    public string[] List(Peer p){string[] titles=null;Request(p,"list",null,s=>titles=Read(s).Titles);return titles;}
    public string Ping(Peer p){
        var time=Stopwatch.StartNew();Request(p,"ping",null,s=>Confirmed(s));return time.ElapsedMilliseconds+" ms · conexión TLS verificada";
    }
    const int Buf=65536;
    void SpeedServer(Stream s){
        var b=new byte[Buf];Ok(s);for(int i=0;i<64;i++)Exact(s,b,Buf);Ok(s);for(int i=0;i<64;i++)s.Write(b,0,Buf);
    }
    public string TestSpeed(Peer p){
        var latencies=new List<long>();
        for(int i=0;i<4;i++){
            var t=Stopwatch.StartNew();Ping(p);latencies.Add(t.ElapsedMilliseconds);
        }
        string report="4 conexiones TLS · media "+latencies.Average().ToString("0.#")+" ms · rango "+latencies.Min()+"–"+latencies.Max()+" ms";
        Request(p,"speed",null,s=>{
            Confirmed(s);
            var b=new byte[Buf];var sw=Stopwatch.StartNew();for(int i=0;i<64;i++)s.Write(b,0,Buf);Confirmed(s);
            report+="\r\nSubida   "+U.Fmt((long)(4194304/Math.Max(.001,sw.Elapsed.TotalSeconds)))+"/s";
            sw.Restart();for(int i=0;i<64;i++)Exact(s,b,Buf);
            report+="\r\nDescarga   "+U.Fmt((long)(4194304/Math.Max(.001,sw.Elapsed.TotalSeconds)))+"/s";
        });return report;
    }
}
}
