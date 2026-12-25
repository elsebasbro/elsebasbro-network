using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.ComponentModel;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using System.Security.Principal;
namespace Elsebasbro {
static class Win {
    static string Sys(string name){return Path.Combine(Environment.SystemDirectory,name);}
    static string App {get{return Assembly.GetExecutingAssembly().Location;}}
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern SafeFileHandle CreateFile(string name,uint access,uint share,IntPtr sec,uint creation,uint flags,IntPtr template);
    public static void Mark(string path){
        using(var handle=CreateFile(path+":Zone.Identifier",0x40000000,0,IntPtr.Zero,2,0x80,IntPtr.Zero)){
            if(handle.IsInvalid)throw new IOException("No se pudo marcar el archivo recibido. Usa una carpeta NTFS. "+new Win32Exception(Marshal.GetLastWin32Error()).Message);
            using(var f=new FileStream(handle,FileAccess.Write)){
                byte[] b=Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n");f.Write(b,0,b.Length);
            }
        }
    }
    // Los datos de formularios solo se insertan como literales base64. Ningún par remoto ejecuta estas operaciones.
    static string Arg(string s){return "([Text.Encoding]::UTF8.GetString([Convert]::FromBase64String('"+Convert.ToBase64String(Encoding.UTF8.GetBytes(s))+"')))";}
    static string PS(string code,bool elevated=false,bool show=false){
        string start="$ErrorActionPreference='Stop';$ProgressPreference='SilentlyContinue';";
        string body=elevated?start+"try{"+code+";exit 0}catch{Add-Type -AssemblyName System.Windows.Forms;[void][Windows.Forms.MessageBox]::Show($_.Exception.Message,'Elsebasbro Network');exit 1}":
            start+"[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false);"+code;
        var info=new ProcessStartInfo(Sys(@"WindowsPowerShell\v1.0\powershell.exe"),"-NoProfile -NonInteractive -Command \""+body+"\""){
            UseShellExecute=elevated,WindowStyle=show?ProcessWindowStyle.Normal:ProcessWindowStyle.Hidden,CreateNoWindow=!show,RedirectStandardOutput=!elevated,RedirectStandardError=!elevated,WorkingDirectory=Environment.SystemDirectory};
        if(elevated)info.Verb="runas";else{info.StandardOutputEncoding=Encoding.UTF8;info.StandardErrorEncoding=Encoding.UTF8;}
        using(var p=Process.Start(info)){
            if(show)return "Consulta la ventana de Windows.";
            var data=elevated?null:p.StandardOutput.ReadToEndAsync();var err=elevated?null:p.StandardError.ReadToEndAsync();
            if(!p.WaitForExit(60000)){if(!elevated)try{p.Kill();}catch{}throw new IOException("Windows tardó demasiado. Verifica el resultado antes de repetir.");}
            U.Require(p.ExitCode==0,elevated?"Windows no aplicó todos los cambios. Consulta el mensaje del sistema.":err==null?"":err.Result.Trim().SubstringSafe(550));
            return elevated?"Operación completada.":data.Result.Trim();
        }
    }
    static string Profile(string addr){
        return "$ix=(Get-NetIPAddress -AddressFamily IPv4 -IPAddress "+Arg(addr)+" | Select-Object -First 1).InterfaceIndex;if(!$ix){throw 'La interfaz no está disponible.'};$net=Get-NetConnectionProfile -InterfaceIndex $ix -ErrorAction Stop | Select-Object -First 1;";
    }
    public static string CheckNetwork(string addr){
        var profile=PS(Profile(addr)+"[string]$net.NetworkCategory");
        U.Require(profile=="Private"||profile=="DomainAuthenticated","Esta conexión no es privada o de dominio. Si confías en la red, revisa Configuración de Windows → Red e Internet → Propiedades. En redes institucionales consulta al administrador.");
        return profile;
    }
    public static void Firewall(bool enable,bool smb){
        string code="";
        foreach(var name in smb?new[]{"SMB"}:new[]{"TCP","UDP"}){
            string id="ElsebasbroNetwork-v1-"+name;
            string exe=smb?"":" -Program "+Arg(App);
            string proto=name=="UDP"?"UDP":"TCP";
            int port=smb?445:name=="UDP"?Hub.Beacon:Hub.Port;
            code+="$r=Get-NetFirewallRule -Name '"+id+"' -ErrorAction SilentlyContinue;if($r){if($r.Group -ne 'Elsebasbro Network'){throw 'Ya existe una regla ajena con el mismo nombre.'};$r|Remove-NetFirewallRule};";
            if(enable)code+="New-NetFirewallRule -Name '"+id+"' -Group 'Elsebasbro Network' -DisplayName 'Elsebasbro Network "+name+"' -Direction Inbound -Action Allow -Profile Private -RemoteAddress LocalSubnet -Protocol "+proto+" -LocalPort "+port+exe+"|Out-Null;";
        }
        PS(code,true);
    }
    public static void Repair(){
        PS("foreach($n in 'LanmanServer','LanmanWorkstation'){$s=Get-Service -Name $n;if($s.Status -eq 'Stopped'){Start-Service -Name $n}}",true);
    }
    public static string[] Accounts(){return PS("Get-LocalUser | Where-Object Enabled | ForEach-Object {$env:COMPUTERNAME+'\\'+$_.Name}").Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);}
    public static void Share(Resource x,bool remove){
        U.Require(Regex.IsMatch(x.Name,@"\A[\p{L}\p{N} _-]{1,60}\z")&&!Regex.IsMatch(x.Name,@"^(ADMIN|IPC|PRINT|SYSVOL|NETLOGON)$",RegexOptions.IgnoreCase),"Nombre no válido. Usa letras, números, espacios o guiones.");
        string args="$n="+Arg(x.Name)+";$path="+Arg(x.Path)+";$u="+Arg(x.User)+";$s=Get-SmbShare -Name $n -ErrorAction SilentlyContinue;";
        if(remove){
            PS(args+"if($s){if($s.Description -ne 'Elsebasbro Network v1' -or $s.Path -ne $path){throw 'La carpeta ha cambiado. No se modificó.'};Remove-SmbShare -Name $n -Confirm:$false}",true);return;
        }
        U.Local(x.Path);U.Require(Directory.Exists(x.Path),"La carpeta no existe.");
        U.Require(Regex.IsMatch(x.User,@"\A[\p{L}\p{N}._-]+\\[\p{L}\p{N} ._@\-]+\z"),@"Escribe una cuenta concreta, por ejemplo EQUIPO\Usuario.");
        PS(args+@"if($s){throw 'Ya existe ese recurso.'};$acct=[System.Security.Principal.NTAccount]::new($u);$sid=$acct.Translate([Security.Principal.SecurityIdentifier]).Value;if($sid -notmatch '^S-1-5-21-' -or $sid -match '-501$'){throw 'Selecciona un usuario local o de dominio válido.'};if((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'No se permiten enlaces.'};New-SmbShare -Name $n -Path $path -Description 'Elsebasbro Network v1' -FolderEnumerationMode AccessBased -EncryptData $true -"+(x.Level=="Lectura"?"Read":"Change")+"Access $u|Out-Null",true);
    }
    public static string Permissions(Resource x){
        return PS("$p="+Arg(x.Path)+";$n="+Arg(x.Name)+";Get-SmbShareAccess -Name $n|Format-Table AccountName,AccessControlType,AccessRight -AutoSize|Out-String -Width 175;(Get-Acl -LiteralPath $p).Access|Format-Table IdentityReference,FileSystemRights,AccessControlType,IsInherited -AutoSize|Out-String -Width 175");
    }
    public static void Monitor(bool audit){
        string data=audit?@"Get-WinEvent -FilterHashtable @{LogName='Security';Id=5145,4663,4660;StartTime=(Get-Date).AddDays(-1)} -MaxEvents 500 | Select-Object TimeCreated,Id,Message":
           @"& {Get-SmbSession|Select-Object ClientComputerName,ClientUserName,SessionId,@{n='Archivo';e={'Sesión'}},NumOpens;Get-SmbOpenFile|Select-Object ClientComputerName,ClientUserName,SessionId,@{n='Archivo';e={$_.Path}},@{n='NumOpens';e={''}}}";
        PS(data+" | Out-GridView -Title 'Elsebasbro Network · "+(audit?"Eventos de Windows":"Sesiones y archivos abiertos")+" · Instantánea' -Wait",true,true);
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]class NetResource{
        public int Scope=0,Type=1,DisplayType=0,Usage=0;
        public string Local,Remote,Comment=null,Provider=null;
    }
    [DllImport("mpr.dll",CharSet=CharSet.Unicode)]static extern int WNetAddConnection3(IntPtr owner,NetResource resource,string pass,string user,int flags);
    [DllImport("mpr.dll",CharSet=CharSet.Unicode)]static extern int WNetGetConnection(string local,StringBuilder remote,ref int size);
    [DllImport("mpr.dll",CharSet=CharSet.Unicode)]static extern int WNetCancelConnection2(string target,int flags,bool force);
    public static void Map(IntPtr hwnd,string drive,string unc,bool remove){
        U.Require(Regex.IsMatch(drive,@"\A[D-Z]:\z"),"Selecciona una unidad entre D y Z.");
        U.Require(Regex.IsMatch(unc,@"\A\\\\[a-zA-Z0-9._-]+\\[\p{L}\p{N} _.\-]+\z"),@"Usa una ruta como \\PC-01\Documentos");
        if(remove){
            int size=1024;var remote=new StringBuilder(size);
            int get=WNetGetConnection(drive,remote,ref size);
            if(get==2250)return;
            U.Require(get==0&&remote.ToString().Equals(unc,StringComparison.OrdinalIgnoreCase),"La asignación cambió o está desconectada. Revisa la unidad en el Explorador.");
        }
        int rc=remove?WNetCancelConnection2(drive,1,false):WNetAddConnection3(hwnd,new NetResource{Local=drive,Remote=unc},null,null,9);
        if(rc!=0&&!(remove&&rc==2250))throw new IOException("Windows "+rc+" · "+new Win32Exception(rc).Message+(rc==1219?" Revisa las sesiones con otras credenciales para ese servidor.":""));
    }
    public static bool Startup(bool? set=null){
        using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
            const string key="ElsebasbroNetwork";
            if(set==true)k.SetValue(key,"\""+App+"\"");if(set==false)k.DeleteValue(key,false);
            return k.GetValue(key)!=null;
        }
    }
    public static string Diagnosis(Hub h,Peer peer){
        var sb=new StringBuilder();
        Action<string> line=x=>sb.AppendLine(x);
        line(Environment.MachineName+"   ·   "+DateTime.Now);line("Aplicación   "+h.Status+"  "+h.IP);
        foreach(var a in Hub.Interfaces())line("IPv4   "+a.Address+"   ·   máscara "+a.IPv4Mask);
        try{if(h.Running)line("Perfil   "+CheckNetwork(h.IP));}catch(Exception e){line(U.Reason(e));}
        try{line("Destino   "+h.C.Inbox+"   ·   "+U.Fmt(U.Free(h.C.Inbox))+" libres");
            U.Local(h.C.Inbox);Directory.CreateDirectory(h.C.Inbox);
            string f=Path.Combine(h.C.Inbox,".ebn-"+U.Random(8)+".tmp");
            using(var stream=new FileStream(f,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose)){stream.WriteByte(1);}
            line("Escritura local   OK");
        }catch(Exception e){line("Revisa el destino y sus permisos. "+U.Reason(e));}
        if(peer!=null){
            line("\r\nDestino   "+peer.Name+"   ·   "+peer.IP);
            try{line(h.Ping(peer));}catch(Exception e){line("Aplicación sin respuesta. "+U.Reason(e));}
            if(h.InLan(peer.IP))using(var c=new TcpClient())try{
                var ar=c.BeginConnect(peer.IP,445,null,null);if(ar.AsyncWaitHandle.WaitOne(2200))c.EndConnect(ar);
                line("SMB TCP 445   "+(c.Connected?"accesible":"sin respuesta. Comprueba el servicio y las reglas privadas del equipo que comparte."));
            }catch{line("SMB 445 sin conexión. Solo es necesario para carpetas de Windows.");}
        }
        try{line(PS(@"Get-NetConnectionProfile|Select-Object Name,NetworkCategory,IPv4Connectivity|Format-Table|Out-String;Get-Service LanmanServer,LanmanWorkstation,FDResPub,fdPHost -ErrorAction SilentlyContinue | Select-Object Name,Status|Format-Table|Out-String;Get-NetFirewallRule -Name 'ElsebasbroNetwork-v1-*' -ErrorAction SilentlyContinue | Select-Object DisplayName,Enabled,Profile|Format-Table|Out-String"));}catch(Exception e){line(U.Reason(e));}
        line("LanmanServer comparte carpetas SMB. LanmanWorkstation permite abrirlas. FDResPub y fdPHost intervienen en la detección de Windows.");
        line("Si solo falla la detección, prueba por IP y revisa UDP 47732. Para envíos, revisa TCP 47731 y el aislamiento de clientes del router.");
        line("Error 5 · Revisa usuario y permisos SMB y NTFS. 53 · Comprueba la ruta y el equipo. 67 · Verifica el nombre compartido. 1219 · Revisa las credenciales en uso.");
        return sb.ToString();
    }
}
}
