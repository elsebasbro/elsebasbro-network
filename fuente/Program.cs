using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Threading;
using System.Net;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Reflection;
using System.Diagnostics;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8",FrameworkDisplayName=".NET Framework 4.8")]
[assembly:AssemblyTitle("Elsebasbro Network 1.0")]
[assembly:AssemblyProduct("Elsebasbro Network")]
[assembly:AssemblyVersion("1.0.0.0")]
[assembly:AssemblyFileVersion("1.0.0.0")]
namespace Elsebasbro {
static class Program {
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [STAThread]static void Main(){
        try{
            if(U.Windows)SetProcessDPIAware();
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            bool first;using(var mutex=new Mutex(true,@"Local\ElsebasbroNetworkV1",out first)){
                if(!first){MessageBox.Show("La aplicación ya está abierta. Revisa la bandeja del sistema.","Elsebasbro Network");return;}
                var hub=new Hub(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ElsebasbroNetwork"));
                Application.Run(new Window(hub));GC.KeepAlive(mutex);
            }
        }catch(Exception ex){MessageBox.Show("No se pudo iniciar. Comprueba .NET Framework 4.8 y tu perfil de Windows.\r\n"+U.Reason(ex),"Elsebasbro Network",MessageBoxButtons.OK,MessageBoxIcon.Error);}
    }
}
partial class Window:Form {
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr window,int attr,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        if(U.Windows)try{int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,4);}catch{}
    }
    Hub hub;
    Config cfg{get{return hub.C;}}
    View v=new View();
    TextBox search=new TextBox();
    float scale;
    bool dragging,exiting,rechecking;
    NotifyIcon tray;
    const string AppName="Elsebasbro Network";
    DateTime notifyUntil;
    public Window(Hub network){
        hub=network;v.Hub=hub;
        BackColor=View.Bg;Text=AppName+"   ·   1.0";AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterScreen;
        if(U.Windows)Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var area=Screen.PrimaryScreen.WorkingArea;
        using(var g=CreateGraphics())scale=Math.Min(g.DpiX/96f,Math.Min((area.Width-26)/932f,(area.Height-68)/585f));
        scale=Math.Max(.60f,scale);
        MinimumSize=new Size(Px(920)+16,Px(570)+40);
        ClientSize=new Size(Math.Min(area.Width-40,Px(1140)),Math.Min(area.Height-79,Px(780)));
        DoubleBuffered=true;ResizeRedraw=true;KeyPreview=true;
        search.Visible=false;search.BorderStyle=BorderStyle.None;
        search.Font=new Font("Segoe UI",14*scale,FontStyle.Regular,GraphicsUnit.Pixel);
        search.TextChanged+=(o,e)=>{v.Search=search.Text;v.Scroll=0;Invalidate();};
        search.LostFocus+=(o,e)=>{if(search.Text=="")search.Hide();};Controls.Add(search);
        AllowDrop=true;DragEnter+=(o,e)=>{if(v.Busy==""&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
        DragDrop+=(o,e)=>{try{AddPaths((string[])e.Data.GetData(DataFormats.FileDrop));}catch(Exception er){Inform(U.Reason(er));}};
        tray=new NotifyIcon{Icon=Icon,Text=AppName};
        var menu=new ContextMenuStrip();menu.Items.Add("Abrir",null,(o,e)=>Restore());menu.Items.Add("Salir",null,(o,e)=>{exiting=true;Close();});tray.ContextMenuStrip=menu;
        tray.DoubleClick+=(o,e)=>Restore();tray.BalloonTipClicked+=(o,e)=>{Restore();Go("Recibir");};
        int ticks=0;string previous="",lastFinished="";
        var timer=new System.Windows.Forms.Timer{Interval=750};
        timer.Tick+=(o,e)=>{
            ticks++;
            if(DateTime.Now>notifyUntil)v.Notice="";
            string id="";lock(hub.Sync)if(hub.Waiting.Count>0)id=hub.Waiting[0].Id;
            if(id!=""&&previous!=id){
                tray.Visible=true;tray.ShowBalloonTip(5000,AppName,"Hay una solicitud para revisar en Recibir.",ToolTipIcon.Info);
            }
            previous=id;
            if(cfg.Tray&&!Visible&&id==""){
                Job last;
                lock(hub.Sync)last=hub.Jobs.FirstOrDefault(z=>z.Finished);
                if(last!=null&&last.Id!=lastFinished){
                    lastFinished=last.Id;tray.Visible=true;
                    tray.ShowBalloonTip(4200,AppName,(last.Peer+" · "+last.State).SubstringSafe(118),last.OK?ToolTipIcon.Info:ToolTipIcon.Warning);
                }
            }
            if(ticks%15==0)RefreshInfo();
            if(ticks%80==0&&hub.Running&&!rechecking)CheckAgain();
            if(Visible&&WindowState!=FormWindowState.Minimized)Invalidate();
        };
        Shown+=async(o,e)=>{
            timer.Start();RefreshInfo();
            if(U.Windows){
                Hub.Run(()=>{try{hub.Purge();}catch{}});
                if(cfg.Online&&cfg.Address!=""&&cfg.Role!="")try{await StartNet(true);}catch(Exception er){hub.Close();Inform(U.Reason(er));}
            }
        };
        FormClosing+=(o,e)=>{
            if(e.CloseReason==CloseReason.UserClosing&&!exiting&&cfg.Tray){e.Cancel=true;tray.Visible=true;Hide();return;}
            if(e.CloseReason==CloseReason.UserClosing){
                bool active;lock(hub.Sync)active=hub.Jobs.Any(j=>!j.Finished);
                if(active&&!Confirm("Hay transferencias en curso. ¿Salir e interrumpirlas?")){e.Cancel=true;exiting=false;return;}
            }
            timer.Stop();hub.Close();tray.Visible=false;tray.Dispose();
        };
        FormClosed+=(o,e)=>{timer.Dispose();v.Dispose();};
    }
    void Restore(){Show();WindowState=FormWindowState.Normal;Activate();tray.Visible=cfg.Tray;}
    void RefreshInfo(){
        try{v.Free=U.Free(cfg.Inbox);}catch{v.Free=0;}
        if(U.Windows)try{v.Startup=Win.Startup();}catch{}
        hub.Announce();Invalidate();
    }
    async void CheckAgain(){
        rechecking=true;string ip=hub.IP;
        try{await Task.Run(()=>Win.CheckNetwork(ip));}
        catch{if(ip==hub.IP){hub.Close();hub.Log("Conexión detenida por cambio de red o perfil no comprobable.");Notice("Cambió la red. Vuelve a conectar.");}}
        finally{rechecking=false;}
    }
    async Task<T> Work<T>(string t,Func<T> f){
        v.Busy=t;Invalidate();
        try{return await Task.Run(f);}finally{v.Busy="";if(!IsDisposed)Invalidate();}
    }
    void Notice(string t){v.Notice=t;notifyUntil=DateTime.Now.AddSeconds(8);Invalidate();}
    void Go(string page){v.Page=page;v.Pinned=v.Hover=v.FocusKey="";v.Scroll=0;search.Clear();search.Hide();Invalidate();}
    void AddPaths(string[] paths){
        foreach(string x in paths){
            U.Local(x);U.Require(!U.Under(cfg.Inbox,x)&&!U.Under(x,cfg.Inbox),"Evita publicar la bandeja de recibidos. Copia los archivos elegidos a otra carpeta.");
            string path=U.Full(x);
            if(!v.Paths.Contains(path,StringComparer.OrdinalIgnoreCase))v.Paths.Add(path);
        }
        Go("Compartir");
    }
    string Dialog(string title,string question,string value="",string[] choices=null,bool editable=false,string details=null,string action="Continuar"){
        int w=560,h=details==null?227:432;
        using(var f=new Form{Text=AppName,ShowInTaskbar=false,AutoScaleMode=AutoScaleMode.None,FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,MaximizeBox=false,MinimizeBox=false,BackColor=View.Bg,ForeColor=View.Cream,ClientSize=new Size(Px(w),Px(h))}){
            Func<int,Font> font=n=>new Font("Segoe UI",n*scale,FontStyle.Regular,GraphicsUnit.Pixel);
            f.Font=font(14);
            f.Controls.Add(new Label{Text=title,ForeColor=View.Cream,Font=new Font("Segoe UI",20*scale,FontStyle.Bold,GraphicsUnit.Pixel),Bounds=new Rectangle(Px(21),Px(15),Px(520),Px(30)),UseMnemonic=false});
            f.Controls.Add(new Label{Text=question,ForeColor=View.Ink,Bounds=new Rectangle(Px(22),Px(55),Px(518),Px(56)),UseMnemonic=false});
            Control control;
            if(details!=null)control=new TextBox{Text=details,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,BorderStyle=BorderStyle.FixedSingle};
            else if(choices!=null){
                var list=new ComboBox{DropDownStyle=editable?ComboBoxStyle.DropDown:ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,DropDownWidth=Px(520)};
                list.Items.AddRange(choices);if(choices.Length>0)list.SelectedIndex=Math.Max(0,Array.IndexOf(choices,value));if(editable)list.Text=value;control=list;
            }else control=new TextBox{Text=value,MaxLength=250,BorderStyle=BorderStyle.FixedSingle};
            control.Bounds=new Rectangle(Px(23),Px(110),Px(514),Px(details==null?35:239));control.ForeColor=View.Cream;control.BackColor=View.Tile;
            f.Controls.Add(control);
            var yes=new Button{Text=action,DialogResult=DialogResult.OK,Bounds=new Rectangle(Px(367),Px(h-60),Px(170),Px(39)),BackColor=View.Cream,ForeColor=View.Bg,FlatStyle=FlatStyle.Flat};
            var no=new Button{Text="Cancelar",DialogResult=DialogResult.Cancel,Bounds=new Rectangle(Px(222),Px(h-60),Px(135),Px(39)),BackColor=View.Tile,ForeColor=View.Ink,FlatStyle=FlatStyle.Flat};
            f.Controls.AddRange(new Control[]{yes,no});f.AcceptButton=yes;f.CancelButton=no;
            var result=f.ShowDialog(this);
            if(result!=DialogResult.OK)throw new OperationCanceledException();
            return control.Text.Trim();
        }
    }
    string Choose(string t,string prompt,string[] choices,string current=""){return Dialog(t,prompt,current,choices);}
    int Number(string t,string prompt,int initial,int max){
        int n;U.Require(int.TryParse(Dialog(t,prompt,initial.ToString()),out n)&&n>0&&n<=max,"Elige un valor entre 1 y "+max+".");return n;
    }
    void Review(string title,string text,string content,string ok="Confirmar"){Dialog(title,text,"",null,false,content,ok);}
    string ClassicFolder(){
        using(var f=new FolderBrowserDialog{Description="Selecciona una carpeta local",ShowNewFolderButton=true}){
            if(f.ShowDialog(this)!=DialogResult.OK)throw new OperationCanceledException();U.Local(f.SelectedPath);return U.Full(f.SelectedPath);
        }
    }
    void Profile(string role){
        string name=U.Clean(Dialog("Identifica este PC","Nombre que verán los demás equipos de la red.",cfg.Name));
        U.Require(name!="","Escribe un nombre.");
        cfg.Name=name;cfg.Role=role;hub.Log("Perfil · "+name+" · "+role);hub.Announce();
    }
    async Task StartNet(bool saved=false){
        if(cfg.Role=="")Profile(Choose("Función del equipo","Puedes cambiarla más adelante.",new[]{"Principal","Usuario","Independiente"}));
        var available=Hub.Interfaces();U.Require(available.Count>0,"No hay una IPv4 privada disponible. Revisa Wi-Fi o Ethernet.");
        string addr=saved?cfg.Address:Choose("Conectar a una red privada","Elige la IP local de este equipo. Se anunciará su nombre y escuchará solicitudes en esta red.",available.Select(a=>a.Address.ToString()).ToArray(),cfg.Address);
        var a1=available.FirstOrDefault(a=>a.Address.ToString()==addr);
        U.Require(a1!=null,"La IP guardada cambió. Activa la red de nuevo.");
        string kind=await Work("Verificando el perfil de Windows…",()=>Win.CheckNetwork(addr));
        hub.Start(a1.Address,a1.IPv4Mask);cfg.Address=addr;cfg.Online=true;hub.Save();
        if(!saved){
            Go("Dispositivos");
            if(kind=="Private"&&Confirm("Red activa. ¿Autorizar este ejecutable en el firewall privado para recibir conexiones de la subred local?\r\n\r\nTCP 47731 y UDP 47732. Windows pedirá permisos de administrador. Puedes retirar estas reglas desde Configuración."))await Firewall(true,false,false);
            if(kind!="Private")Inform("Red administrada por dominio. El administrador debe autorizar el tráfico de la aplicación de acuerdo con sus políticas.");
        }
    }
    async Task Firewall(bool enable,bool smb,bool confirm=true){
        string prompt=(enable?"Crear o actualizar":"Retirar")+(smb?" la regla privada de entrada TCP 445. Afecta al servicio SMB de Windows y a todos sus recursos.":" las dos reglas privadas de esta app para la subred local.");
        if(confirm&&!Confirm(prompt+"\r\n\r\n¿Continuar?"))return;
        await Work("Esperando autorización de Windows…",()=>{Win.Firewall(enable,smb);return true;});
        hub.Log(prompt);Notice("Reglas de firewall actualizadas.");
    }
    void OpenFolder(string path){
        U.Require(Directory.Exists(path),"La carpeta ya no está disponible.");Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=false});
    }
    void Export(string title,string content){
        using(var d=new SaveFileDialog{FileName=title+".txt",Filter="Texto UTF-8|*.txt",OverwritePrompt=true}){
            if(d.ShowDialog(this)==DialogResult.OK){File.WriteAllText(d.FileName,content,new UTF8Encoding(true));Notice("Informe guardado.");}
        }
    }
    int Px(int i){return (int)Math.Round(i*scale);}
    void Inform(string msg){MessageBox.Show(this,msg,AppName,MessageBoxButtons.OK,MessageBoxIcon.Information);}
    bool Confirm(string msg){return MessageBox.Show(this,msg,AppName,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;}
    protected override void OnPaint(PaintEventArgs e){
        if(scale<=0)return;
        e.Graphics.ScaleTransform(scale,scale);
        int width=(int)(ClientSize.Width/scale),height=(int)(ClientSize.Height/scale);
        lock(hub.Sync){v.Draw(e.Graphics,width,height);
        if(v.Scroll>v.Maximum){v.Scroll=v.Maximum;v.Draw(e.Graphics,width,height);}
        }
        search.ForeColor=View.Ink;search.BackColor=View.Tile;var r=v.SearchBox;
        if(r.IsEmpty||v.Busy!="")search.Visible=false;
        else{
            search.Bounds=new Rectangle(Px(r.X),Px(r.Y+2),Px(r.Width),Px(r.Height));
            if(search.Text.Length>0)search.Visible=true;
        }
    }
    Hit At(Point pt){return v.Hits.LastOrDefault(h=>h.Box.Contains((int)(pt.X/scale),(int)(pt.Y/scale)));}
    void MoveScroll(int n){v.Scroll=Math.Max(0,Math.Min(n,v.Maximum));v.Pinned=v.Hover=v.FocusKey="";Invalidate();}
    void ScrollTo(int y){
        var bar=v.Hits.FirstOrDefault(i=>i.Key=="scroll");if(bar==null)return;
        MoveScroll((int)((y/scale-bar.Box.Top)*v.Maximum/bar.Box.Height));
    }
    protected override void OnMouseMove(MouseEventArgs e){
        base.OnMouseMove(e);
        if(dragging){ScrollTo(e.Y);return;}
        Hit hit=At(e.Location);string k=hit==null?"":hit.Key;
        if(k!=v.Hover){v.Hover=k;Cursor=k==""?Cursors.Default:Cursors.Hand;Invalidate();}
    }
    protected override void OnMouseLeave(EventArgs e){
        base.OnMouseLeave(e);v.Hover="";Invalidate();
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;
        if(v.Busy!="")return;
        var h=At(e.Location);
        if(v.Pinned!=""&&(h==null||h.Key!=v.Pinned)){v.Pinned=v.Hover=v.FocusKey="";Invalidate();return;}
        if(h==null||h.Key!="search")ActiveControl=null;
        if(h==null)return;
        if(h.Key=="scroll"){dragging=true;Capture=true;ScrollTo(e.Y);}
        else ClickHit(h);
    }
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);dragging=false;Capture=false;}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)dragging=false;}
    protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);if(v.Busy=="")MoveScroll(v.Scroll-e.Delta*3/4);}
    protected override bool ProcessCmdKey(ref System.Windows.Forms.Message msg,Keys key){
        if(v.Busy!="")return true;
        if(key==Keys.Escape){
            if(v.Pinned!=""||v.Hover.StartsWith("info:")||v.FocusKey.StartsWith("info:")){v.Pinned=v.Hover=v.FocusKey="";Invalidate();}
            else if(search.Focused||search.Text!=""){search.Clear();ActiveControl=null;search.Hide();}
            return true;
        }
        if(key==(Keys.Control|Keys.F)&&v.Searchable){FindInPage();return true;}
        if(search.Focused&&(key==Keys.Enter||key==Keys.Tab)){ActiveControl=null;return true;}
        if(search.Focused)return base.ProcessCmdKey(ref msg,key);
        if(key==Keys.PageDown||key==Keys.PageUp){MoveScroll(v.Scroll+(key==Keys.PageDown?250:-250));return true;}
        var hits=v.Hits.Where(h=>h.Key!="scroll"&&!h.Key.StartsWith("toggle:")).ToList();
        int at=hits.FindIndex(h=>h.Key==v.FocusKey);
        if(hits.Count>0&&(key==Keys.Tab||key==(Keys.Shift|Keys.Tab)||key==Keys.Down||key==Keys.Up)){
            int dir=key==Keys.Up||key==(Keys.Shift|Keys.Tab)?-1:1;
            v.Pinned=v.Hover="";
            v.FocusKey=hits[(at+dir+hits.Count)%hits.Count].Key;Invalidate();return true;
        }
        if((key==Keys.Space||key==Keys.Enter)&&at>=0){ClickHit(hits[at]);return true;}
        return base.ProcessCmdKey(ref msg,key);
    }
    void FindInPage(){v.Pinned=v.Hover=v.FocusKey="";search.Show();search.Focus();search.SelectAll();}
}
}
