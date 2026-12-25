using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
namespace Elsebasbro {
partial class Window {
    Peer SelectPeer(bool optional=false){
        var peers=cfg.Peers.ToArray();
        if(optional&&peers.Length==0)return null;
        U.Require(peers.Length!=0,"Primero vincula otro equipo desde Dispositivos.");
        var labels=peers.Select(p=>p.Name+"  ·  "+p.IP+"  ·  "+U.Short(p.Id)).ToList();
        if(optional)labels.Add("Solo este PC");
        int index=labels.IndexOf(Choose("Equipo de destino","Elige un equipo vinculado.",labels.ToArray()));
        return index<peers.Length?peers[index]:null;
    }
    async Task Link(string ip){
        var r=await Work("Consultando identidad del equipo…",()=>hub.Hello(ip));
        var old=hub.Find(r.Id);
        if(old!=null){old.IP=ip;hub.Save();Inform("Este equipo ya está vinculado. Se actualizó su IP.");return;}
        string code=Dialog("Vincular con "+r.Name,"Compara la huella "+U.Short(r.Id)+" en el otro PC. Solo si coincide, introduce su código de 6 dígitos.");
        U.Require(code.Length==6&&code.All(char.IsDigit),"Se necesitan seis dígitos.");
        await Work("Aprueba en el otro PC. Tu huella es "+U.Short(hub.Id),()=>{hub.Pair(r,code);return true;});
        Notice("Equipo vinculado. Ya puedes compartir.");
    }
    void Sharing(bool publish){
        string[] files=v.Paths.ToArray();Peer[] recipients=cfg.Peers.Where(p=>v.Selected.Contains(p.Id)).ToArray();
        U.Require(files.Length>0&&recipients.Length>0,"Selecciona el contenido y al menos un equipo.");
        U.Require(hub.Running,"Activa la red local.");
        foreach(string x in files){U.Local(x);U.Require(!U.Under(x,cfg.Inbox)&&!U.Under(cfg.Inbox,x),"No publiques tu bandeja de recibidos.");}
        string title=Path.GetFileName(files[0]);long expiry=0;
        if(publish){
            title=U.Clean(Dialog("Publicar para descargar","Título que aparecerá en los otros equipos.",title));U.Require(title!="","Escribe un título.");
            var duration=Choose("Duración del acceso","Las carpetas incluyen sus archivos visibles actuales y futuros.",new[]{"1 hora","24 horas","7 días","Fecha y hora","Sin vencimiento"});
            if(duration=="Fecha y hora"){
                DateTime when;U.Require(DateTime.TryParse(Dialog("Vencimiento","Fecha y hora local según la configuración de Windows.",DateTime.Now.AddDays(1).ToString("g")),out when)&&when>DateTime.Now,"Introduce una fecha futura.");
                expiry=when.ToUniversalTime().Ticks;
            }else if(duration!="Sin vencimiento")expiry=DateTime.UtcNow.AddHours(duration=="1 hora"?1:duration=="24 horas"?24:168).Ticks;
        }
        Review(publish?"Revisar publicación":"Revisar envío",publish?"Solo lectura hasta "+U.Time(expiry)+". Se incluyen los cambios futuros en las carpetas.":"Cada equipo recibirá una copia. Los archivos originales no se modificarán.",
            "DESTINATARIOS\r\n"+String.Join("\r\n",recipients.Select(p=>p.Name+"   "+p.IP+"   "+U.Short(p.Id)))+"\r\n\r\nCONTENIDO\r\n"+String.Join("\r\n",files),publish?"Publicar":"Enviar");
        if(publish){
            lock(hub.Sync)cfg.Pubs.Add(new Publication{Id=U.Random(12),Title=title,Paths=files,Allow=recipients.Select(p=>p.Id).ToArray(),Until=expiry});
            hub.Log("Publicado · "+title+" · "+recipients.Length+" equipos");Notice("Publicado. Gestiona el acceso en Mis publicaciones.");
        }else{foreach(var p in recipients)hub.Launch(p,files);Go("Monitoreo");}
        v.Paths.Clear();v.Selected.Clear();
    }
    async Task ShareWindows(){
        string path=v.Paths.Count==1&&Directory.Exists(v.Paths[0])&&Confirm("¿Usar la carpeta seleccionada?\r\n"+v.Paths[0])?v.Paths[0]:Folder();
        U.Local(path);U.Require(!U.Under(path,cfg.Inbox)&&!U.Under(cfg.Inbox,path),"Usa una carpeta independiente de tu bandeja.");
        bool fresh=Choose("Tipo de carpeta SMB","Puedes compartir la carpeta elegida o crear dentro de ella una nueva con permisos NTFS separados.",new[]{"Compartir la carpeta elegida","Crear una subcarpeta privada"})=="Crear una subcarpeta privada";
        string name=Dialog("Nombre del recurso","Nombre que aparecerá en el Explorador.",fresh?"Compartidos":U.Clean(Path.GetFileName(path)));
        if(fresh){U.SafeName(name);U.Require(!name.Contains("/")&&System.Text.RegularExpressions.Regex.IsMatch(name,@"\A[\p{L}\p{N} _-]{1,60}\z"),"Usa solo letras, números, espacios y guiones.");path=U.Child(path,name);}
        string[] accounts;
        try{accounts=await Work("Consultando cuentas locales…",Win.Accounts);}catch{accounts=new string[0];}
        string me=Environment.UserDomainName+"\\"+Environment.UserName;
        string user=Dialog("Cuenta autorizada","Usa una cuenta local del PC que comparte o una de dominio. Debe disponer de contraseña y permisos NTFS.",fresh?accounts.FirstOrDefault(a=>!a.Equals(me,StringComparison.OrdinalIgnoreCase))??"":me,accounts,true);
        string level=Choose("Permisos de Windows",fresh?"Colaborador permite leer y escribir sin conceder eliminación. Cambio también permite eliminar.":"Cambio permite escribir, modificar y borrar según los permisos NTFS existentes.",fresh?new[]{"Lectura","Colaborador","Cambio"}:new[]{"Lectura","Cambio"});
        string unc=@"\\"+Environment.MachineName+@"\"+name;
        Review("Revisar carpeta SMB","El acceso persistirá al cerrar la app. Este permiso es independiente de los vínculos y la recepción automática.",
            path+"\r\n"+unc+"\r\n"+user+"   ·   "+level+"\r\n\r\n"+(fresh?"Se creará una carpeta local nueva. Acceso NTFS para tu cuenta, SYSTEM, administradores y la cuenta indicada. La carpeta quedará en disco al retirar el recurso o si falla la publicación.":"Recurso cifrado. Revisa que las subcarpetas sean aptas para esa cuenta. Se mantienen los permisos NTFS actuales."),"Crear recurso");
        var x=new Resource{Name=name,User=user,Level=level,Path=path};
        if(fresh){NewWorkspace(x);hub.Log("Nueva subcarpeta NTFS · "+path+" · "+level+" · "+user);}
        await Work("Creando el recurso de Windows…",()=>{Win.Share(x,false);return true;});
        lock(hub.Sync)cfg.Shares.Add(x);hub.Log("Carpeta SMB · "+unc+" · "+level+" · "+user);
        Inform("Windows creó "+unc+"\r\n\r\nUsa Conectar unidad en el otro PC. Si no conecta, revisa el firewall SMB, los permisos NTFS y el usuario autorizado. El acceso remoto aún no se ha verificado.");
    }
    async void ClickHit(Hit hit){
        if(v.Busy!="")return;
        try{
            string k=hit.Key;int pos=k.IndexOf(':');string id=pos<0?"":k.Substring(pos+1);
            string action=pos<0?k:k.Substring(0,pos);v.FocusKey="";
            Peer peer=hub.Find(id);
            switch(action){
                case "page":Go(id);break;
                case "clear":search.Clear();search.Hide();break;
                case "search":FindInPage();break;
                case "refresh":RefreshInfo();Notice("Vista actualizada.");break;
                case "start":await StartNet();break;
                case "off":
                    if(Confirm("¿Desconectar la aplicación? Se interrumpirán los envíos activos. Las carpetas SMB de Windows seguirán disponibles.")){hub.Close();cfg.Online=false;hub.Log("Red desconectada.");}break;
                case "profile":Profile(Choose("Función del equipo","Todos los roles permiten compartir y recibir archivos.",new[]{"Principal","Usuario","Independiente"},cfg.Role));break;
                case "role":Profile(id);if(id=="Principal"){cfg.Auto=Choose("Recepción del equipo principal","Puedes cambiar esta opción en Recibir y definir excepciones por equipo.",new[]{"Manual","Automática"},cfg.Auto?"Automática":"Manual")=="Automática";hub.Save();}await StartNet();break;
                case "code":hub.NewCode();v.Scroll=0;break;
                case "ip":case "connect":await Link(action=="ip"?id:Dialog("Dirección del equipo","Introduce la IPv4 privada que aparece en el otro PC."));break;
                case "browse":{
                    var titles=await Work("Consultando publicaciones permitidas…",()=>hub.List(peer));
                    U.Require(titles!=null&&titles.Length>0,"Este equipo no tiene publicaciones activas para ti.");
                    var names=titles.Select((a,i)=>(i+1)+". "+a.Substring(a.IndexOf('|')+1)).ToArray();
                    int n=Array.IndexOf(names,Choose("Descargar de "+peer.Name,"Elige una publicación completa. Se guardará en tu carpeta de recibidos.",names));
                    string refid=titles[n].Split('|')[0];hub.Launch(peer,null,refid,names[n]);Go("Monitoreo");break;
                }
                case "peer":{
                    string can=Choose(peer.Name,peer.IP+"    ·    "+U.Short(peer.Id)+"\r\nEstas reglas solo afectan a las entregas por la aplicación.",new[]{"Seleccionar para enviar","Probar conexión","Usar recepción general","Exigir aprobación manual","Bloquear entregas","Desvincular"});
                    if(can=="Seleccionar para enviar"){v.Selected.Add(id);Go("Compartir");}
                    else if(can=="Probar conexión")Inform(await Work("Verificando vínculo…",()=>hub.Ping(peer)));
                    else if(can=="Desvincular"){
                        if(Confirm("¿Revocar el vínculo y el acceso a las publicaciones de la app? No elimina copias ni accesos SMB.")){v.Selected.Remove(id);hub.Revoke(id);}
                    }else{peer.Manual=can=="Exigir aprobación manual";peer.Block=can=="Bloquear entregas";hub.Log(can+" · "+peer.Name);}
                    break;
                }
                case "files":using(var d=new OpenFileDialog{Multiselect=true,Title="Elegir archivos para compartir",RestoreDirectory=true,CheckFileExists=true})if(d.ShowDialog(this)==DialogResult.OK)AddPaths(d.FileNames);break;
                case "folder":AddPaths(new[]{Folder()});break;
                case "remove":v.Paths.RemoveAt(int.Parse(id));break;
                case "clearpaths":v.Paths.Clear();break;
                case "pick":if(!v.Selected.Add(id))v.Selected.Remove(id);break;
                case "all":if(v.Selected.Count==cfg.Peers.Count)v.Selected.Clear();else foreach(var q in cfg.Peers)v.Selected.Add(q.Id);break;
                case "send":case "publish":Sharing(action=="publish");break;
                case "pub":case "unpub":{
                    var pub=cfg.Pubs.First(a=>a.Id==id);
                    if(action=="pub"){
                        string[] labels=cfg.Peers.Select(p=>(pub.Allow.Contains(p.Id)?"Retirar  ·  ":"Autorizar  ·  ")+p.Name+"  ·  "+U.Short(p.Id)).ToArray();
                        U.Require(labels.Length>0,"No hay equipos vinculados.");
                        string selected=Choose(pub.Title,"Modifica el acceso de un equipo. Los cambios afectan las próximas descargas.",labels);
                        var x=cfg.Peers[Array.IndexOf(labels,selected)];
                        Review("Actualizar permiso",selected,String.Join("\r\n",pub.Paths));
                        lock(hub.Sync)pub.Allow=pub.Allow.Contains(x.Id)?pub.Allow.Where(s=>s!=x.Id).ToArray():pub.Allow.Concat(new[]{x.Id}).ToArray();
                        hub.Log(pub.Title+" · "+selected);
                    }else if(Confirm("¿Retirar esta publicación? Los archivos originales se conservarán.")){
                        lock(hub.Sync){cfg.Pubs.Remove(pub);foreach(var j in hub.Jobs.Where(j=>!j.Initiator&&j.Pub==pub.Id))j.Stop=true;}
                        hub.Log("Publicación retirada · "+pub.Title);
                    }break;
                }
                case "answer":case "deny":{
                    Pending w;lock(hub.Sync)w=hub.Waiting.FirstOrDefault(a=>a.Id==id);
                    U.Require(w!=null,"La solicitud ya terminó.");
                    if(action=="answer")Review(w.Title,w.Info,w.Details,"Aceptar");
                    U.Require(DateTime.Now<w.Expire,"La solicitud venció.");
                    w.Answer=action=="deny"?-1:1;hub.Log((w.Answer==1?"Aceptada · ":"Rechazada · ")+w.Title);break;
                }
                case "job":case "retry":case "stop":{
                    Job j;lock(hub.Sync)j=hub.Jobs.First(a=>a.Id==id);
                    if(action=="retry"){hub.Launch(hub.Find(j.PeerId),j.Paths,j.Pub,j.Title,j.Batch);break;}
                    if(action=="stop"){
                        string method=Choose("Detener transferencia","El equipo que inició el envío o la descarga podrá reintentarlo. Se conservarán las partes verificables.",new[]{"Pausar","Cancelar"});
                        j.Pause=method=="Pausar";j.Stop=true;break;
                    }
                    Inform(j.Peer+"\r\n"+j.State+" · "+j.Count+" archivo(s)"+j.Estimate()+"\r\n"+j.File+"\r\n"+U.Fmt(j.Done)+" / "+U.Fmt(j.Total)+"\r\n"+j.Error+"\r\n"+j.Folder);break;
                }
                case "clearjobs":lock(hub.Sync)hub.Jobs.RemoveAll(j=>j.Finished);break;
                case "manual":{
                    bool mode=Choose("Recepción de archivos","El modo automático solo acepta equipos vinculados. Los formatos de mayor riesgo requieren revisión.",new[]{"Manual","Automática"},cfg.Auto?"Automática":"Manual")=="Automática";
                    cfg.Auto=mode;hub.Log("Recepción "+(mode?"automática":"manual"));break;
                }
                case "destination":{
                    string x=Folder();
                    U.Require(new DriveInfo(Path.GetPathRoot(x)).DriveFormat=="NTFS","Usa una carpeta en una unidad NTFS.");
                    U.Require(!cfg.Pubs.SelectMany(q=>q.Paths).Concat(cfg.Shares.Select(r=>r.Path)).Any(q=>U.Under(x,q)||U.Under(q,x)),"Elige una carpeta fuera de tus publicaciones.");
                    cfg.Inbox=x;hub.Log("Nuevo destino · "+x);RefreshInfo();break;
                }
                case "inbox":U.Local(cfg.Inbox);Directory.CreateDirectory(cfg.Inbox);OpenFolder(cfg.Inbox);break;
                case "settings":Go("Configuración");break;
                case "showfile":case "trash":case "restore":{
                    Receipt r;lock(hub.Sync)r=cfg.Receipts.First(a=>a.Id==id);
                    if(action=="showfile")OpenFolder(Path.GetDirectoryName(r.Path));
                    else if(Confirm((action=="trash"?"¿Mover a la papelera de la aplicación?":"¿Recuperar este archivo?")+"\r\n"+r.Path))await Work("Verificando archivo…",()=>{hub.Trash(r,action=="restore");return true;});break;
                }
                case "newshare":await ShareWindows();break;
                case "acl":case "unshare":{
                    Resource x=cfg.Shares.First(a=>a.Name==id);
                    if(action=="acl"){
                        string text=await Work("Leyendo los permisos de Windows…",()=>Win.Permissions(x));
                        Review("Permisos SMB y NTFS",x.Path+"   ·   "+x.User+"   ·   "+x.Level,text,"Cerrar");
                    }else if(Confirm("¿Dejar de compartir "+x.Path+"?\r\nSe cerrará el acceso SMB a este recurso. Confirma que nadie está trabajando en él.")){
                        await Work("Retirando el acceso SMB…",()=>{Win.Share(x,true);return true;});
                        lock(hub.Sync)cfg.Shares.Remove(x);hub.Log("Carpeta retirada · "+x.Path);
                    }break;
                }
                case "mount":{
                    string unc=Dialog("Conectar unidad de red",@"Escribe el nombre del PC y la carpeta. Ejemplo   \\PC-01\Material");
                    var used=DriveInfo.GetDrives().Select(d=>d.Name.Substring(0,2)).Concat(cfg.Drives.Select(d=>d.Substring(0,2))).ToList();
                    var letters=Enumerable.Range(68,23).Reverse().Select(i=>((char)i)+":").Where(a=>!used.Contains(a)).ToArray();
                    U.Require(letters.Length>0,"No hay letras libres.");
                    string letter=Choose("Asignar unidad","Se intentará volver a conectar al iniciar sesión.",letters);
                    if(Confirm("¿Conectar "+letter+" a "+unc+"?\r\nUsa solo servidores de confianza. Windows administrará las credenciales.")){
                        Win.Map(Handle,letter,unc,false);lock(hub.Sync)cfg.Drives.Add(letter+"|"+unc);hub.Log("Conectada · "+letter+" "+unc);
                    }break;
                }
                case "drive":OpenFolder(id+@":\");break;
                case "unmap":{
                    string drive=cfg.Drives.First(x=>x.StartsWith(id+":"));
                    if(Confirm("¿Desconectar la unidad "+drive+"?")){Win.Map(Handle,id+":",drive.Substring(3),true);lock(hub.Sync)cfg.Drives.Remove(drive);hub.Log("Desconectada · "+drive);}break;
                }
                case "sessions":case "audit":Win.Monitor(action=="audit");break;
                case "manager":Process.Start(Path.Combine(Environment.SystemDirectory,"fsmgmt.msc"));break;
                case "explore":Process.Start("explorer.exe","shell:NetworkPlacesFolder");break;
                case "repair":
                    if(Confirm("¿Intentar iniciar LanmanServer y LanmanWorkstation si están detenidos? Esto puede reactivar recursos SMB de Windows existentes. No cambia su tipo de inicio.")){
                        await Work("Iniciando servicios SMB…",()=>{Win.Repair();return true;});
                        hub.Log("Se solicitó iniciar los servicios de archivos SMB.");v.Diagnosis=await Work("Verificando los servicios…",()=>Win.Diagnosis(hub,null));
                    }break;
                case "network":Process.Start("ms-settings:network-status");break;
                case "rules":case "smbfire":case "undofs":case "undorules":await Firewall(action=="rules"||action=="smbfire",action=="smbfire"||action=="undofs");break;
                case "diag":{
                    Peer target=SelectPeer(true);v.Diagnosis=await Work("Comprobando red, servicios, permisos y destino…",()=>Win.Diagnosis(hub,target));hub.Log("Diagnóstico · "+(target==null?"Local":target.Name));break;
                }
                case "speed":{
                    var dest=SelectPeer();string result=await Work("Prueba de 4 MB por sentido…",()=>hub.TestSpeed(dest));
                    v.Diagnosis=dest.Name+"\r\n"+result;hub.Log("Velocidad · "+dest.Name+" · "+result);Inform(result);break;
                }
                case "diagexport":U.Require(v.Diagnosis!="","Primero ejecuta una prueba.");Export("Diagnostico",v.Diagnosis);break;
                case "export":case "receiptexport":{
                    bool receipts=action=="receiptexport";string data;
                    lock(hub.Sync)data=receipts?"Fecha\tEquipo\tBytes\tEstado\tArchivo\r\n"+String.Join("\r\n",cfg.Receipts.Select(r=>r.Date+"\t"+r.From+"\t"+r.Bytes+"\t"+(r.Deleted==0?"Recibido":"Papelera")+"\t"+r.Path)):String.Join("\r\n",cfg.Events);
                    Export(receipts?"Entregas":"Historial",data);break;
                }
                case "duplicates":cfg.Duplicate=Choose("Archivos duplicados","Reemplazar exige aprobación y solo afecta entregas registradas.",new[]{"Conservar ambos","Omitir","Comparar contenido","Preguntar","Reemplazar con permiso"},cfg.Duplicate);hub.Save();break;
                case "organize":cfg.Organize=Choose("Organización","La separación por equipo siempre se conserva.",new[]{"Por equipo","Por fecha"},cfg.Organize);hub.Save();break;
                case "limits":{
                    int limit=Number("Tamaño máximo","Límite en MB por archivo, hasta 102400.",cfg.MaxMB,102400);
                    int concurrent=Number("Concurrencia","Transferencias por sentido. Entre 1 y 20. Se recomiendan 4.",cfg.Limit,20);
                    cfg.MaxMB=limit;cfg.Limit=concurrent;hub.Save();break;
                }
                case "days":cfg.Days=int.Parse(Choose("Papelera","Al arrancar se eliminarán únicamente los elementos vencidos de la papelera de la app.",new[]{"7","15","30"},cfg.Days.ToString()));hub.Save();break;
                case "startup":Win.Startup(!v.Startup);RefreshInfo();break;
                case "tray":cfg.Tray=!cfg.Tray;tray.Visible=cfg.Tray;hub.Save();break;
                case "theme":cfg.Light=!cfg.Light;hub.Save();break;
                case "identity":Inform(cfg.Name+"\r\nHuella de este equipo   "+U.Short(hub.Id)+"\r\n\r\n"+hub.Id);break;
            }
        }catch(OperationCanceledException){}catch(Exception ex){Inform(U.Reason(ex));}
        finally{if(!IsDisposed)Invalidate();}
    }
}
}
