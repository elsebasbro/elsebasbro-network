using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Elsebasbro {
class Hit {
    public Rectangle Box;
    public string Key,Label;
}
partial class View : IDisposable {
    public Hub Hub;
    Config Cfg {get{return Hub.C;}}
    public List<Hit> Hits=new List<Hit>();
    public List<string> Paths=new List<string>();
    public HashSet<string> Selected=new HashSet<string>();
    public string Page="Inicio",Hover="",FocusKey="",Search="",Busy="",Pinned="",Diagnosis="",DiagName="",Notice="";
    public int Scroll,Maximum;
    public bool Startup;
    public long Free;
    public string[] Pages={"Inicio","Dispositivos","Compartir","Recibir","Monitoreo","Carpetas SMB","Diagnóstico","Historial","Configuración"};
    public Rectangle SearchBox;
    public bool Searchable {get{return new[]{"Dispositivos","Recibir","Historial","Monitoreo"}.Contains(Page);}}
    public bool Find(string text){return String.IsNullOrEmpty(Search)||(text??"").IndexOf(Search,StringComparison.OrdinalIgnoreCase)>=0;}
    static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    public static Color Bg=C(0x1C1C1C),Cream=C(0xFFF2E5),Ink=C(0xE8E8E8),Gray=C(0xB7B7B7),Dim=C(0xA7A7A7),
        Edge=C(0x3D3D3D),Tile=C(0x252525),Over=C(0x333333),Tone=C(0x39332F),Warm=C(0xE8BF99),Warn=C(0xFFBE93);
    const string Typeface="Segoe UI";
    static Font FontAt(int size,bool bold){
        return new Font(Environment.OSVersion.Platform==PlatformID.Win32NT?Typeface:"Inter",size,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);
    }
    int W,H,X,B,Y,top,bottom,rail;
    Graphics g;
    static GraphicsPath Shape(RectangleF r,float radius){
        var p=new GraphicsPath();
        float d=radius*2;
        p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    void Box(int x,int y,int w,int h,Color fill,int r=8,bool edge=false){
        using(var b=new SolidBrush(fill)){
            if(r<=0){g.FillRectangle(b,x,y,w,h);return;}
            using(var p=Shape(new RectangleF(x+.5f,y+.5f,w-1,h-1),r)){
                g.FillPath(b,p);
                if(edge)using(var pen=new Pen(Edge))g.DrawPath(pen,p);
            }
        }
    }
    void Txt(string text,int x,int y,int w,int h,int size,Color color,bool bold=false,bool center=false){
        if(w<=0)return;
        using(var f=FontAt(size,bold))
        using(var b=new SolidBrush(color))
        using(var fmt=new StringFormat{Trimming=StringTrimming.EllipsisCharacter,FormatFlags=StringFormatFlags.NoWrap,LineAlignment=StringAlignment.Center,Alignment=center?StringAlignment.Center:StringAlignment.Near})
            g.DrawString(text,f,b,new RectangleF(x,y,w,h),fmt);
    }
    void Icon(string id,int x,int y,Color c){
        var saved=g.Save();g.TranslateTransform(x,y);
        using(var p=new Pen(c,1.65f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
            switch(id){
                case "Dispositivos":g.DrawRectangle(p,1,3,15,11);g.DrawLine(p,4,18,10,18);g.DrawLine(p,7,14,7,18);using(var b=new SolidBrush(Tile))g.FillRectangle(b,13,8,8,12);g.DrawRectangle(p,13,8,8,12);g.DrawLine(p,16,17,18,17);break;
                case "Compartir":g.DrawEllipse(p,1,8,6,6);g.DrawEllipse(p,15,1,6,6);g.DrawEllipse(p,15,15,6,6);g.DrawLine(p,7,9,15,5);g.DrawLine(p,7,13,15,17);break;
                case "Carpetas SMB":g.DrawPolygon(p,new[]{new Point(1,4),new Point(8,4),new Point(11,7),new Point(21,7),new Point(21,19),new Point(1,19)});g.DrawLine(p,1,9,21,9);break;
                case "Recibir":g.DrawLine(p,11,1,11,14);g.DrawLine(p,5,9,11,15);g.DrawLine(p,11,15,17,9);g.DrawLines(p,new[]{new Point(2,15),new Point(2,20),new Point(20,20),new Point(20,15)});break;
                case "Monitoreo":g.DrawLines(p,new[]{new Point(1,12),new Point(6,12),new Point(9,3),new Point(13,19),new Point(16,10),new Point(21,10)});break;
                case "Diagnóstico":g.DrawEllipse(p,2,2,14,14);g.DrawLine(p,14,14,21,21);g.DrawLine(p,6,9,12,9);g.DrawLine(p,9,6,9,12);break;
                case "add":g.DrawLine(p,11,3,11,19);g.DrawLine(p,3,11,19,11);break;
                case "Inicio":g.DrawLines(p,new[]{new Point(1,10),new Point(11,1),new Point(21,10),new Point(20,20),new Point(14,20),new Point(14,13),new Point(8,13),new Point(8,20),new Point(2,20),new Point(2,10)});break;
                case "Aplicaciones":for(int i=0;i<4;i++)using(var path=Shape(new RectangleF(2+11*(i%2),2+11*(i/2),7,7),1.5f))g.DrawPath(p,path);break;
                case "Limpieza":g.DrawLine(p,14,8,20,1);g.DrawPolygon(p,new[]{new Point(11,6),new Point(17,12),new Point(12,21),new Point(1,17)});g.DrawLine(p,8,10,14,15);break;
                case "Privacidad":g.DrawLines(p,new[]{new Point(2,5),new Point(11,1),new Point(20,5),new Point(19,14),new Point(16,18),new Point(11,21),new Point(6,18),new Point(3,14),new Point(2,5)});g.DrawLine(p,7,10,10,13);g.DrawLine(p,10,13,15,8);break;
                case "Historial":g.DrawArc(p,2,2,18,18,201,310);g.DrawLine(p,2,2,2,8);g.DrawLine(p,2,8,7,8);g.DrawLine(p,11,6,11,11);g.DrawLine(p,11,11,15,13);break;
                case "Servicios":for(int i=0;i<3;i++){int t=4+i*7,a=i==1?15:6;g.DrawLine(p,1,t,a-3,t);g.DrawLine(p,a+3,t,21,t);g.DrawEllipse(p,a-2.5f,t-2.5f,5,5);}break;
                case "Efectos":g.DrawRectangle(p,1,3,20,14);g.DrawLine(p,11,17,11,21);g.DrawLine(p,7,21,15,21);break;
                case "buscar":g.DrawEllipse(p,2,2,13,13);g.DrawLine(p,14,14,20,20);break;
                case "volver":g.DrawArc(p,5,6,15,13,-90,180);g.DrawLine(p,2,6,13,6);g.DrawLine(p,2,6,7,1);g.DrawLine(p,2,6,7,11);g.DrawLine(p,6,19,13,19);break;
                case "down":g.DrawLine(p,5,9,11,15);g.DrawLine(p,11,15,17,9);break;
                case "ads":g.DrawPolygon(p,new[]{new Point(2,8),new Point(9,8),new Point(19,3),new Point(19,18),new Point(9,13),new Point(2,13)});g.DrawLine(p,6,14,8,20);break;
                case "Arranque":g.DrawArc(p,2,2,18,18,-52,284);g.DrawLine(p,11,1,11,11);break;
                case "info":g.DrawEllipse(p,2,2,18,18);g.DrawLine(p,11,10,11,15);g.DrawLine(p,11,6.5f,11,7);break;
                case "rayo":g.DrawPolygon(p,new[]{new Point(13,1),new Point(3,13),new Point(10,13),new Point(9,21),new Point(19,9),new Point(12,9)});break;
                case "go":g.DrawLine(p,3,11,19,11);g.DrawLine(p,13,5,19,11);g.DrawLine(p,13,17,19,11);break;
                case "refresh":g.DrawArc(p,3,3,16,16,8,322);g.DrawLine(p,18,1,18,7);g.DrawLine(p,12,7,18,7);break;
                case "ram":g.DrawRectangle(p,1,5,20,12);for(int i=0;i<4;i++){g.DrawLine(p,5+4*i,9,5+4*i,12);g.DrawLine(p,5+4*i,17,5+4*i,19);}break;
                case "disk":g.DrawPolygon(p,new[]{new Point(2,12),new Point(5,4),new Point(17,4),new Point(20,12),new Point(20,18),new Point(2,18)});g.DrawLine(p,2,12,20,12);g.DrawLine(p,15,15,16,15);break;
                case "check":g.DrawLine(p,3,11,9,17);g.DrawLine(p,9,17,20,5);break;
                case "windows":using(var b=new SolidBrush(c))for(int i=0;i<4;i++)g.FillRectangle(b,1+(i%2)*11,1+(i/2)*11,9,9);break;
                case "close":g.DrawLine(p,5,5,17,17);g.DrawLine(p,5,17,17,5);break;
                default:g.DrawEllipse(p,3,3,16,16);g.DrawEllipse(p,8,8,6,6);for(int i=0;i<8;i++){g.DrawLine(p,11,1,11,3);g.TranslateTransform(11,11);g.RotateTransform(45);g.TranslateTransform(-11,-11);}break;
            }
        }
        g.Restore(saved);
    }
    bool body;
    void Add(string id,string label,int x,int y,int w,int h){
        var rect=new Rectangle(x,y,w,h);
        if(body)rect.Intersect(new Rectangle(X,top,B,bottom-top));
        if(rect.Height<6||rect.Width<4)return;
        Hits.Add(new Hit{Key=id,Box=rect,Label=label});
        if(id==FocusKey)using(var p=new Pen(Warm,1.5f){DashStyle=DashStyle.Dot})g.DrawRectangle(p,rect.X+2,rect.Y+2,rect.Width-4,rect.Height-4);
    }

    public void Dispose(){}
    void Glyph(string id,int x,int y,int side,Color color){
        var st=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(side/22f,side/22f);Icon(id,0,0,color);g.Restore(st);
    }
    void Button(string id,string label,int x,int y,int w,int h,bool primary=false,bool enabled=true,string glyph=""){
        Color fg=!enabled?Dim:primary?Bg:Cream;
        Box(x,y,w,h,!enabled?Over:primary?(id==Hover?Warm:Cream):id==Hover?Over:Tile,9,!primary);
        if(id=="custom"){
            using(var shape=Shape(new RectangleF(x+.5f,y+.5f,w-1,h-1),9))
            using(var pen=new Pen(Cream,1.1f))g.DrawPath(pen,shape);
        }
        int gap=glyph==""?0:25;
        if(gap>0)Glyph(glyph,x+15,y+(h-19)/2,19,fg);
        Txt(label,x+gap,y-1,w-gap,h,w>150?14:13,fg,true,true);
        if(enabled)Add(id,label,x,y,w,h);
    }
    void Heading(string t){
        Txt(t,X,Y,B,36,18,Cream,true);Y+=43;
    }
    string[] Wrap(string text,int w,int size,bool bold=false){
        List<string> rows=new List<string>();
        using(var f=FontAt(size,bold)){
            string line="";
            foreach(string word in text.Split(new char[]{' ','\r','\n'},StringSplitOptions.RemoveEmptyEntries)){
                string t=line.Length>0?line+" "+word:word;
                if(g.MeasureString(t,f).Width<=w-3){line=t;continue;}
                if(line!="")rows.Add(line);
                line=word;
                while(line.Length>1&&g.MeasureString(line,f).Width>w-3){
                    int n=Math.Min(line.Length-1,Math.Max(1,w/size));
                    rows.Add(line.Substring(0,n));line=line.Substring(n);
                }
            }
            if(line!="")rows.Add(line);
        }
        return rows.ToArray();
    }
    void Note(string desc,bool warn=false){
        foreach(var l in Wrap(desc,B-4,14)){Txt(l,X,Y,B,23,14,warn?Warn:Gray);Y+=23;}
        Y+=9;
    }
    void Line(string title,string desc,string key="",string action="",string icon="",Color? color=null){
        int right=key==""?16:184,a=icon==""?17:56;
        int w=B-right-a;
        var lines=Wrap(desc,w,13);
        int h=52+20*lines.Length;
        Box(X,Y,B,h,Tile,11,true);
        if(icon!="")Glyph(icon,X+17,Y+h/2-11,22,Cream);
        Txt(title,X+a,Y+10,w,25,15,Ink,true);
        for(int i=0;i<lines.Length;i++)Txt(lines[i],X+a,Y+36+20*i,w,21,13,color??Gray);
        if(key!="")Button(key,action,X+B-168,Y+h/2-19,154,38);
        Y+=h+8;
    }
    void Sidebar(){
        Box(rail-1,0,1,H,Edge,0);
        int lx=rail>190?22:15;
        Box(lx,26,36,36,Cream,10);
        using(var b=new SolidBrush(Bg))for(int i=0;i<3;i++){
            int a=lx+6,y=34+8*i,z=i==1?16:20;
            g.FillPolygon(b,new[]{new Point(a+4,y),new Point(a+4+z,y),new Point(a+z,y+5),new Point(a,y+5)});
        }
        Txt("Elsebasbro",lx+46,21,rail-lx-49,29,rail>190?19:17,Cream,true);
        Txt("Network  1.0",lx+47,46,rail-lx-47,20,12,Gray);
        int py=H<620?75:94;
        int step=Math.Min(49,(H-py-69)/9);
        foreach(string p in Pages){
            if(p=="Dispositivos"){
                py+=H<620?7:16;
                Txt("RED LOCAL",lx+4,py,rail-34,20,11,Dim,true);
                py+=30;
            }
            if(p=="Historial"){
                py=H-2*step-18;
                Box(lx,py-15,rail-2*lx,1,Edge,0);
            }
            int h=step-4;
            string k="page:"+p;
            bool active=p==Page;
            if(active||Hover==k)Box(12,py,rail-24,h,active?Tone:Tile,9);
            if(active)Box(12,py+10,3,h-20,Cream,1);
            if(p=="Recibir"&&Hub.Waiting.Count>0){Box(rail-38,py+h/2-9,20,18,Cream,8);Txt(Hub.Waiting.Count.ToString(),rail-38,py+h/2-10,20,19,11,Bg,true,true);}
            Glyph(p,lx+5,py+(h-19)/2,19,active?Cream:Gray);
            Txt(p,lx+37,py-1,rail-lx-47,h,rail>190?15:14,active?Cream:Ink,active);
            Add(k,p,12,py,rail-24,h);
            py+=step;
        }
    }
    void SearchField(){
        int sw=B>=760?270:220,sx=X+B-sw;
        Box(sx,27,sw,41,Tile,10,true);
        Glyph("buscar",sx+13,39,17,Gray);
        SearchBox=new Rectangle(sx+40,35,sw-76,25);
        if(Search==""){
            Txt("Buscar",sx+40,27,sw-91,40,14,Gray);
            Txt("Ctrl+F",sx+sw-58,27,51,40,11,Dim);
        }else{
            Glyph("close",sx+sw-27,38,18,Hover=="clear"?Cream:Gray);
            Add("clear","Borrar búsqueda",sx+sw-33,27,33,41);
        }
        Add("search","Buscar",sx,27,sw-33,41);
    }
    void Footer(){
        Box(rail,bottom,W-rail,H-bottom,Tile,0);Box(rail,bottom,W-rail,1,Edge,0);
        int pend=Page=="Recibir"?0:Hub.Waiting.Count;
        string title=pend>0?pend+" solicitudes pendientes":Hub.Running?Cfg.Name+"   ·   "+Hub.IP:"Sin conexión local";
        string desc=Notice!=""?Notice:pend>0?"Revisa los detalles antes de aceptar.":Hub.Running?"Vínculos cifrados   ·   "+(Cfg.Auto?"Recepción automática":"Recepción manual"):"Elige tu rol y activa una red privada.";
        bool showPub=pend==0&&Page=="Compartir"&&Hub.Running;
        if(showPub)Button("publish","Publicar",X+B-319,bottom+17,112,44,false,Paths.Count>0&&Selected.Count>0);
        int right=showPub?365:245;
        Glyph(pend>0?"Recibir":"Privacidad",X,bottom+27,22,Cream);
        Txt(title,X+34,bottom+13,B-right,26,15,Cream,true);
        Txt(desc,X+34,bottom+39,B-right,22,13,Gray);
        string key=pend>0?"page:Recibir":!Hub.Running?"start":Page=="Compartir"?"send":Page=="Recibir"?"inbox":Page=="Dispositivos"?"code":Page=="Diagnóstico"?"diag":"page:Compartir";
        string label=pend>0?"Revisar solicitudes":!Hub.Running?"Activar red":Page=="Compartir"?"Revisar envío":Page=="Recibir"?"Abrir destino":Page=="Dispositivos"?"Generar código":Page=="Diagnóstico"?"Diagnosticar":"Compartir";
        Button(key,label,X+B-194,bottom+17,194,44,true,key!="send"||Paths.Count>0&&Selected.Count>0,"go");
    }
    void Theme(bool day){
        Bg=C(day?0xF9F8F6:0x1C1C1C);Cream=C(day?0x32261F:0xFFF2E5);Ink=C(day?0x2C2B2A:0xE8E8E8);Gray=C(day?0x625D59:0xB7B7B7);
        Dim=C(day?0x706861:0xA7A7A7);Edge=C(day?0xDED9D3:0x3D3D3D);Tile=C(day?0xFFFFFF:0x252525);Over=C(day?0xE9E5E0:0x333333);
        Tone=C(day?0xEFE3D6:0x39332F);Warm=C(day?0x724225:0xE8BF99);Warn=C(day?0x984600:0xFFBE93);
    }
    public void Draw(Graphics canvas,int width,int height){
        g=canvas; W=width;H=height;
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        Hits.Clear();SearchBox=Rectangle.Empty;Theme(Cfg.Light);
        rail=W>=1020?210:178; X=rail+(W>=1020?34:23); B=W-X-(W>=1020?34:26);
        Box(0,0,W,H,Bg,0);
        Sidebar();
        Txt(Page=="Inicio"?"Panel de control":Page,X,20,B-250,54,W>990?29:25,Cream,true);
        if(Searchable)SearchField();
        else {
            int end=X+B;
            string role=Cfg.Role==""?"Configuración inicial":Cfg.Role;
            Glyph("Efectos",end-217,38,19,Ink);Txt(role,end-188,27,139,41,14,Gray);
            Box(end-40,27,40,40,Hover=="refresh"?Over:Tile,10,true);Glyph("refresh",end-30,37,20,Cream);
            Add("refresh","Actualizar",end-40,27,40,40);
        }
        top=90;bottom=H-79;
        var saved=g.Save();g.SetClip(new Rectangle(X,top,B,bottom-top));
        body=true;Y=top-Scroll;Body();body=false;g.Restore(saved);
        Maximum=Math.Max(0,Y+Scroll-bottom+7);
        if(Maximum>0){
            int len=bottom-top;
            Box(W-13,top,5,len,Tile,2);
            int thumb=Math.Max(32,len*len/(len+Maximum));
            Box(W-13,top+(len-thumb)*Math.Min(Scroll,Maximum)/Maximum,5,thumb,Gray,2);
            Add("scroll","Desplazar",W-20,top,18,len);
        }
        Footer();
        if(Busy!=""){
            using(var br=new SolidBrush(Color.FromArgb(192,15,15,15)))g.FillRectangle(br,0,0,W,H);
            Hits.Clear();
            Box((W-540)/2,H/2-48,540,96,Tile,12,true);Txt(Busy,(W-520)/2,H/2-36,520,72,15,Cream,true,true);
        }
        g=null;
    }
}
}
