using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Windows.Forms;
namespace Elsebasbro {
partial class Window {
    // IFileDialog ocupa los primeros métodos de IFileOpenDialog. Se declara hasta GetResult.
    [ComImport,Guid("D57C7288-D4AD-4768-BE02-9D969532D960"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IOpen {
        [PreserveSig]int Show(IntPtr parent);
        void SetFileTypes(uint cnt,IntPtr spec);void SetFileTypeIndex(uint i);void GetFileTypeIndex(out uint i);
        void Advise(IntPtr events,out uint cookie);void Unadvise(uint cookie);
        void SetOptions(uint opts);void GetOptions(out uint opts);
        void SetDefaultFolder(IntPtr folder);void SetFolder(IntPtr folder);void GetFolder(out IntPtr folder);void GetCurrentSelection(out IntPtr item);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)]string name);void GetFileName(out IntPtr name);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)]string title);void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)]string text);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)]string text);void GetResult(out IShellItem result);
    }
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(IntPtr ctx,ref Guid handler,ref Guid iid,out IntPtr obj);
        void GetParent(out IShellItem parent);
        void GetDisplayName(uint format,out IntPtr name);
    }
    string Folder(){
        IOpen picker=null;IShellItem item=null;IntPtr ptr=IntPtr.Zero;
        try{
            var type=Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7"));
            picker=(IOpen)Activator.CreateInstance(type);
            uint opts;picker.GetOptions(out opts);
            picker.SetOptions(opts|0x20u|0x40u|0x800u|8u);
            picker.SetTitle("Elegir carpeta local");picker.SetOkButtonLabel("Seleccionar carpeta");
            int hr=picker.Show(Handle);
            if(hr==unchecked((int)0x800704C7))throw new OperationCanceledException();
            Marshal.ThrowExceptionForHR(hr);picker.GetResult(out item);
            item.GetDisplayName(0x80058000u,out ptr);
            string path=Marshal.PtrToStringUni(ptr);U.Local(path);return U.Full(path);
        }catch(COMException){return ClassicFolder();}
        finally{
            if(ptr!=IntPtr.Zero)Marshal.FreeCoTaskMem(ptr);
            if(item!=null)Marshal.ReleaseComObject(item);if(picker!=null)Marshal.ReleaseComObject(picker);
        }
    }
    static void NewWorkspace(Resource x){
        U.Local(x.Path);U.Require(!Directory.Exists(x.Path)&&!File.Exists(x.Path),"Ya existe este nombre en el destino. Elige otro.");
        U.Require(new DriveInfo(Path.GetPathRoot(x.Path)).DriveFormat=="NTFS","Se requiere una unidad NTFS para los permisos.");
        var user=(SecurityIdentifier)new NTAccount(x.User).Translate(typeof(SecurityIdentifier));
        var me=WindowsIdentity.GetCurrent().User;
        U.Require(user.IsAccountSid()&&!user.Value.EndsWith("-501")&&user!=me,"Elige otra cuenta de usuario para la carpeta privada. Tu cuenta local conservará el control.");
        var acl=new DirectorySecurity();
        acl.SetAccessRuleProtection(true,false);
        var inherit=InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit;
        foreach(var sid in new[]{me,new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null)})
            acl.AddAccessRule(new FileSystemAccessRule(sid,FileSystemRights.FullControl,inherit,PropagationFlags.None,AccessControlType.Allow));
        var rights=x.Level=="Lectura"?FileSystemRights.ReadAndExecute:x.Level=="Colaborador"?FileSystemRights.ReadAndExecute|FileSystemRights.Write:FileSystemRights.Modify;
        acl.AddAccessRule(new FileSystemAccessRule(user,rights,inherit,PropagationFlags.None,AccessControlType.Allow));
        Directory.CreateDirectory(x.Path,acl);
    }
}
}
