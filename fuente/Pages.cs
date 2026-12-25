using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
namespace Elsebasbro {
partial class View {
    void Row(string name,string desc,string icon,string key="",string text="",string next="",string second="",bool selected=false){
        int h=69;
        if(Y+h<top||Y>bottom){Y+=h+8;return;}
        Box(X,Y,B,h,selected?Tone:Tile,11,true);
        Box(X+14,Y+14,41,41,selected?Tile:Tone,10);
        Glyph(icon,X+24,Y+24,21,Cream);
        int w=key==""?0:Math.Max(96,text.Length*8+34),n=next==""?0:Math.Max(96,second.Length*8+34),a=B-w-n-96;
        Txt(name,X+69,Y+10,a,24,15,Cream,true);
        Txt(desc,X+69,Y+34,a,23,13,Gray);
        if(key!="")Button(key,text,X+B-w-n-13-(n>0?8:0),Y+15,w,39,selected);
        if(next!="")Button(next,second,X+B-n-13,Y+15,n,39);
        Y+=h+8;
    }
    void Strip(params string[] items){
        Box(X,Y,B,60,Tile,11,true);
        int count=items.Length/2,w=(B-12)/count;
        for(int i=0;i<count;i++)Button(items[i*2],items[i*2+1],X+10+i*w,Y+10,w-8,40,i==0);
        Y+=72;
    }
    void Stats(string[] titles,string[] values,string[] icons){
        int w=(B-20)/3;
        for(int i=0;i<3;i++){
            int x=X+i*(w+10);
            Box(x,Y,w,105,Tile,12,true);Glyph(icons[i],x+18,Y+18,20,Warm);
            Txt(titles[i],x+48,Y+12,w-55,31,14,Gray);
            Txt(values[i],x+16,Y+44,w-25,48,w>215?28:24,Cream,true);
        }
        Y+=122;
    }
    void Home(){
        if(Cfg.Role==""){
            Heading("Elige la función de este PC");
            Note("Usa el mismo programa en todos los equipos. Podrás cambiar esta elección en Configuración.");
            Row("Equipo principal","Centraliza entregas, revisa la actividad y autoriza usuarios.","disk","role:Principal","Elegir","","",true);
            Row("Usuario","Conéctate al principal y elige qué archivos compartir.","Dispositivos","role:Usuario","Elegir");
            Row("Independiente","Conecta dos equipos directamente por la red local.","Compartir","role:Independiente","Elegir");
            Y+=10;Heading("Antes de comenzar");
            Line("Tu contenido es privado","Vincular un equipo no publica tus carpetas. La recepción empieza en modo manual. El programa solo se conecta al activar una red de confianza.","","","Privacidad");
            return;
        }
        int online=Cfg.Peers.Count(p=>Hub.Seen.Any(a=>a.Id==p.Id&&a.Seen>DateTime.Now.AddSeconds(-16)));
        var pending=Hub.Waiting.Count;
        Box(X,Y,B,108,Tone,13,true);
        Box(X+19,Y+22,59,61,Tile,13);Glyph("Dispositivos",X+33,Y+37,31,Cream);
        Txt(Cfg.Name,X+95,Y+18,B-267,34,21,Cream,true);
        Box(X+97,Y+64,9,9,Hub.Running?C(0x7CBF95):Warn,4);
        Txt(Hub.Running?Hub.IP+"   ·   "+Hub.Status:"Sin conexión   ·   Activa tu red local",X+115,Y+51,B-280,34,14,Ink);
        Button(Hub.Running?"page:Dispositivos":"start",Hub.Running?"Ver dispositivos":"Activar red",X+B-163,Y+33,145,42,true);
        Y+=122;
        Stats(new[]{"Disponibles","Recibidos hoy","Espacio libre"},new[]{online+" / "+Cfg.Peers.Count,Cfg.Receipts.Count(r=>r.Date.StartsWith(DateTime.Now.ToString("dd/MM/yy"))).ToString(),Free==0?"—":U.Fmt(Free)},new[]{"Dispositivos","Recibir","disk"});
        Heading("Accesos rápidos");
        Row("Archivos y carpetas","Elige el contenido y quién puede recibirlo.","Compartir","page:Compartir","Compartir");
        Row("Recepción "+(Cfg.Auto?"automática":"manual"),pending==0?"Sin solicitudes pendientes":pending+" solicitudes por revisar","Recibir","page:Recibir","Revisar","","",pending>0);
        Row("Actividad de la red",Hub.Jobs.Count(j=>!j.Finished)+" en curso   ·   "+Cfg.Pubs.Count(a=>a.Live)+" publicaciones activas","Monitoreo","page:Monitoreo","Ver actividad");
        if(Cfg.Role=="Principal")Row("Informe de entregas","Guarda la lista de archivos recibidos por equipo.","Historial","receiptexport","Exportar");
        if(Cfg.Peers.Count==0)Note("Para conectar otro PC, abre Dispositivos y genera un código en uno de los dos equipos.");
    }
    void Devices(){
        if(!Hub.Running){Line("Red inactiva","Selecciona una conexión privada y activa el servicio.","start","Activar red","Arranque");}
        else{
            Strip("connect","Vincular por IP","refresh","Actualizar","rules","Revisar firewall");
            bool live=Hub.Code!=""&&Hub.CodeUntil>DateTime.Now;
            Row(live?"Código   "+Hub.Code.Substring(0,3)+" "+Hub.Code.Substring(3):"Vincula otro PC","Huella   "+U.Short(Hub.Id)+(live?"   ·   Hasta "+Hub.CodeUntil.ToString("HH:mm:ss"):"   ·   "+Hub.IP),"Privacidad","code",live?"Renovar":"Crear código","","",live);
            Note("Genera el código en un PC e introdúcelo en el otro. Compara las huellas y aprueba el vínculo en Recibir.");
        }
        Heading("Equipos vinculados  ·  "+Cfg.Peers.Count);
        foreach(var p in Cfg.Peers.Where(p=>Find(p.Name+" "+p.IP))){
            var seen=Hub.Seen.FirstOrDefault(a=>a.Id==p.Id&&a.Seen>DateTime.Now.AddSeconds(-16));
            Row(p.Name+"   ·   "+p.Role,(seen==null?p.IP+"   ·   Sin anuncio":seen.IP+"   ·   Disponible")+(p.Block?"   ·   Bloqueado":p.Manual?"   ·   Manual":""),"Dispositivos","browse:"+p.Id,"Ver archivos","peer:"+p.Id,"Opciones");
        }
        if(Cfg.Peers.Count==0)Note("Aquí aparecerán los equipos que apruebes.");
        Heading("Otros equipos disponibles");
        var others=Hub.Seen.Where(x=>x.Seen>DateTime.Now.AddSeconds(-16)&&Hub.Find(x.Id)==null&&Find(x.Name+" "+x.IP)).ToArray();
        foreach(var d in others)Row(d.Name+"   ·   "+d.Role,d.IP+"   ·   Sin vincular","Efectos","ip:"+d.IP,"Vincular");
        if(others.Length==0)Note("No se detectaron más equipos con la aplicación activa. Si el otro equipo está en tu subred, puedes vincularlo por IP.");
        Row("Red de Windows","Consulta también los recursos visibles desde el Explorador.","Carpetas SMB","explore","Abrir red");
    }
    void Sharing(){
        Strip("files","Elegir archivos","folder","Elegir carpeta","clearpaths","Limpiar lista");
        Note("También puedes arrastrar archivos o carpetas aquí. Los originales permanecerán en tu PC.");
        Heading("1. Contenido  ·  "+Paths.Count+" elementos");
        for(int i=0;i<Paths.Count;i++){
            string path=Paths[i];Row(Path.GetFileName(path.Replace((char)92,Path.DirectorySeparatorChar)),path,"Carpetas SMB","remove:"+i,"Quitar");
        }
        if(Paths.Count==0)Row("Sin contenido seleccionado","Elige solo lo que quieres compartir.","Carpetas SMB","files","Examinar");
        Heading("2. Destinatarios  ·  "+Selected.Count+" de "+Cfg.Peers.Count);
        if(Cfg.Peers.Count==0)Row("Primero vincula otro equipo","Los equipos nuevos necesitan una aprobación.","Dispositivos","page:Dispositivos","Vincular");
        else{
            Button("all",Selected.Count==Cfg.Peers.Count?"Desmarcar todos":"Seleccionar todos",X+B-164,Y-43,164,34);
            foreach(var p in Cfg.Peers.OrderByDescending(p=>p.Role=="Principal")){
                bool yes=Selected.Contains(p.Id);
                Row(p.Name,p.IP+"   ·   "+p.Role,yes?"check":"Efectos","pick:"+p.Id,yes?"Marcado":"Elegir","","",yes);
            }
        }
        Heading("3. Forma de compartir");
        Row("Enviar una copia","Los destinatarios recibirán una solicitud o una entrega automática.","go","send","Revisar envío");
        Row("Publicar para descargar","Solo lectura. Puedes fijar un vencimiento y retirar el acceso.","Historial","publish","Publicar");
        Row("Carpeta de Windows","Usa el Explorador con una cuenta de Windows autorizada.","Carpetas SMB","page:Carpetas SMB","Configurar SMB");
        Heading("Mis publicaciones  ·  "+Cfg.Pubs.Count);
        foreach(var a in Cfg.Pubs)Row(a.Title+"   ·   "+(a.Live?"Activa":"Vencida"),a.Allow.Length+" equipos   ·   "+U.Time(a.Until),"Compartir","pub:"+a.Id,"Permisos","unpub:"+a.Id,"Retirar");
        if(Cfg.Pubs.Count==0)Note("No has publicado contenido para descargar.");
    }
    void Inbox(){
        Strip("manual",Cfg.Auto?"Usar modo manual":"Activar automático","destination","Cambiar destino","inbox","Abrir carpeta");
        Line(Cfg.Auto?"Recepción automática":"Recepción manual",Cfg.Inbox+"\n","settings","Preferencias","Recibir");
        Note(Cfg.Auto?"Solo se aceptan equipos vinculados. Los formatos de mayor riesgo siguen requiriendo aprobación.":"Cada entrega necesita tu autorización. Puedes ver la lista antes de decidir.");
        Heading("Solicitudes  ·  "+Hub.Waiting.Count);
        foreach(var w in Hub.Waiting)Row(w.Title,w.Info,"Privacidad","answer:"+w.Id,"Revisar","deny:"+w.Id,"Rechazar",true);
        if(Hub.Waiting.Count==0)Note("No hay solicitudes pendientes.");
        Heading("Archivos recibidos");
        foreach(var r in Cfg.Receipts.Where(r=>r.Deleted==0&&Find(r.Path+" "+r.From)).Take(300)){
            string ix=r.Id;
            Row(Path.GetFileName(r.Path),r.From+"  ·  "+r.Date+"  ·  "+U.Fmt(r.Bytes),"Recibir","showfile:"+ix,"Ubicar","trash:"+ix,"Papelera");
        }
        if(!Cfg.Receipts.Any(r=>r.Deleted==0))Note("Se organizarán por equipo dentro de tu carpeta de destino.");
        Heading("Papelera  ·  "+Cfg.Days+" días");
        foreach(var r in Cfg.Receipts.Where(r=>r.Deleted!=0&&Find(r.Path)))Row(Path.GetFileName(r.Path),r.From+"   ·   "+r.Date,"Historial","restore:"+r.Id,"Restaurar");
    }
    void Monitor(){
        int active=Hub.Jobs.Count(j=>!j.Finished);
        Stats(new[]{"En curso","Finalizadas","Transferencia"},new[]{active.ToString(),Hub.Jobs.Count(j=>j.OK).ToString(),U.Fmt((long)Hub.Jobs.Where(j=>!j.Finished).Sum(j=>j.Speed))+"/s"},new[]{"Monitoreo","check","rayo"});
        Strip("page:Recibir","Solicitudes ("+Hub.Waiting.Count+")","receiptexport","Informe de entregas","clearjobs","Limpiar lista");
        Heading("Transferencias de esta sesión");
        if(Hub.Jobs.Count==0)Line("Sin transferencias","Aquí verás el equipo, el archivo, la velocidad y el progreso de cada operación.","page:Compartir","Compartir","Monitoreo");
        foreach(var j in Hub.Jobs.Where(j=>Find(j.Peer+" "+j.Title+" "+j.State+" "+j.File))){
            int y=Y;string pct=j.Total>0?(100.0*j.Done/j.Total).ToString("0.#")+" %":j.OK?"100 %":"—";
            Row((j.Out?"A ":"De ")+j.Peer+"   ·   "+j.Title,j.State+"   ·   "+pct+"   ·   "+U.Fmt(j.Done)+" / "+U.Fmt(j.Total)+(j.Speed>0?"   ·   "+U.Fmt((long)j.Speed)+"/s":""),j.OK?"check":j.Out?"go":"Recibir","job:"+j.Id,"Detalles",j.Finished?j.Initiator&&!j.OK?"retry:"+j.Id:"":"stop:"+j.Id,j.Finished?j.Initiator&&!j.OK?"Reintentar":"":"Detener");
            if(j.Total>0&&!j.Finished&&y+63>=top&&y<bottom)Box(X+70,y+60,(int)((B-315)*Math.Min(1.0,(double)j.Done/j.Total))+4,3,Warm,1);
        }
        Heading("Actividad SMB de Windows");
        Row("Sesiones y archivos abiertos","Consulta una instantánea del equipo local con permisos de administrador.","Efectos","sessions","Consultar");
        Row("Auditoría existente","Hasta 500 eventos de las últimas 24 h si Windows ya los registra.","Historial","audit","Consultar");
    }
    void SMB(){
        Strip("newshare","Compartir carpeta","mount","Conectar unidad","smbfire","Firewall SMB");
        Note("Visible en el Explorador. Da acceso solo a una cuenta de Windows. Los permisos NTFS existentes también se aplican.");
        Heading("Carpetas creadas con la aplicación");
        foreach(var s in Cfg.Shares)Row(s.Name+"  ·  "+s.Level,s.User+"  ·  "+s.Path,"Carpetas SMB","acl:"+s.Name,"Permisos","unshare:"+s.Name,"Retirar");
        if(Cfg.Shares.Count==0)Row("Sin carpetas compartidas por la app","Elige una carpeta existente y define una cuenta.","Carpetas SMB","newshare","Crear");
        Heading("Unidades de red");
        foreach(string d in Cfg.Drives)Row(d.Substring(0,2),d.Substring(3),"disk","drive:"+d.Substring(0,1),"Abrir","unmap:"+d.Substring(0,1),"Desconectar");
        if(Cfg.Drives.Count==0)Note("Conecta una carpeta de otro equipo a una letra libre de tu Explorador.");
        Heading("Administración");
        Row("Recursos de Windows","Ver carpetas, sesiones y archivos abiertos en el equipo.","Efectos","manager","Administrar");
        Row("Regla SMB de la aplicación","Elimina solo la regla privada creada desde este apartado.","Privacidad","undofs","Retirar regla");
        Note("Las carpetas SMB permanecen disponibles al cerrar la aplicación. Para acceso temporal, usa Publicar desde Compartir.");
    }
    void Settings(){
        Heading("Este equipo");
        Row(Cfg.Name+"   ·   "+(Cfg.Role==""?"Sin rol":Cfg.Role),"Nombre visible y función en esta red.","Dispositivos","profile","Editar");
        Row(Hub.Status,Hub.Running?Hub.IP:"Escoge tu conexión Wi-Fi o Ethernet.","Arranque",Hub.Running?"off":"start",Hub.Running?"Desconectar":"Activar");
        Row("Firewall privado","Reglas para este ejecutable. TCP 47731 y UDP 47732.","Privacidad","rules","Configurar","undorules","Retirar");
        Heading("Entregas");
        Row(Cfg.Auto?"Recepción automática":"Recepción manual","Puedes elegir excepciones por equipo en Dispositivos.","Recibir","manual","Cambiar");
        Row("Carpeta de destino",Cfg.Inbox,"Carpetas SMB","destination","Elegir");
        Row("Duplicados",Cfg.Duplicate,"Aplicaciones","duplicates","Cambiar");
        Row("Organizar archivos",Cfg.Organize,"Carpetas SMB","organize","Cambiar");
        Row("Límite por archivo",Cfg.MaxMB+" MB   ·   "+Cfg.Limit+" envíos o recepciones en paralelo por sentido","Monitoreo","limits","Ajustar");
        Row("Papelera",Cfg.Days+" días de conservación en este PC.","Historial","days","Cambiar");
        Heading("Aplicación");
        Row("Apariencia",Cfg.Light?"Modo claro":"Modo oscuro","Efectos","theme","Cambiar");
        Row("Seguir en segundo plano",Cfg.Tray?"Al cerrar, minimizar a la bandeja":"Al cerrar, salir de la aplicación","Arranque","tray",Cfg.Tray?"Desactivar":"Activar");
        Row("Inicio con Windows",Startup?"Activo para tu cuenta":"Inicio manual","windows","startup",Startup?"Desactivar":"Activar");
        Row("Datos locales","Vínculos y ajustes protegidos con tu cuenta de Windows.","Privacidad","identity","Ver huella");
    }
    void Body(){
        switch(Page){
            case "Inicio":Home();break;
            case "Dispositivos":Devices();break;
            case "Compartir":Sharing();break;
            case "Recibir":Inbox();break;
            case "Monitoreo":Monitor();break;
            case "Carpetas SMB":SMB();break;
            case "Configuración":Settings();break;
            case "Diagnóstico":
                Strip("diag","Diagnosticar","speed","Probar velocidad","diagexport","Exportar informe");
                Note("Prueba la conexión con un equipo vinculado o revisa únicamente este PC.");
                Row("Permitir la aplicación","Reglas de entrada limitadas a la subred local y al perfil privado.","Privacidad","rules","Configurar");
                Row("Servicios SMB","Intenta iniciar el servidor y cliente SMB detenidos. Requiere autorización.","Servicios","repair","Reparar SMB");
                Row("Configuración de red","Revisa el perfil, el adaptador y la detección de Windows.","Dispositivos","network","Abrir Windows");
                Heading("Resultados");
                if(Diagnosis=="")Note("Todavía no se ha realizado ninguna prueba.");
                foreach(string s in Diagnosis.Split('\n'))if(!String.IsNullOrWhiteSpace(s))Note(s);
                break;
            case "Historial":
                Strip("export","Exportar historial","receiptexport","Exportar entregas","page:Monitoreo","Ver actividad");
                Heading("Actividad reciente  ·  "+Cfg.Events.Count);
                if(Cfg.Events.Count==0)Note("Los eventos guardados en este equipo aparecerán aquí.");
                foreach(string s in Cfg.Events.Where(Find))Line(s.SubstringSafe(19),s.Length>25?s.Substring(24).TrimStart(' ','·'):s,"","","Historial");
                break;
        }
    }
}
}
