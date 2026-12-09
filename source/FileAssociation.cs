using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Paperlight {
  static class FileAssociation {
    [DllImport("shell32.dll")] static extern void SHChangeNotify(uint eventId, uint flags, IntPtr item1, IntPtr item2);
    static void Set(string path, string name, string value) {
      using(var key=Registry.CurrentUser.CreateSubKey(path)) key.SetValue(name,value,RegistryValueKind.String);
    }
    public static void Register(bool openSettings) {
      string exe=Application.ExecutablePath;
      string icon="\""+Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Paperlight.ico")+"\",0";
      string command="\""+exe+"\" \"%1\"";
      string prog=@"Software\Classes\Paperlight.PDF";
      Set(prog,"","Paperlight PDF document");
      Set(prog+@"\DefaultIcon","",icon);
      Set(prog+@"\shell\open\command","",command);
      Set(prog+@"\Application","ApplicationName","Paperlight PDF");
      Set(prog+@"\Application","ApplicationIcon",icon);
      Set(@"Software\Classes\.pdf\OpenWithProgids","Paperlight.PDF","");
      string app=@"Software\Classes\Applications\Paperlight.exe";
      Set(app,"FriendlyAppName","Paperlight PDF");
      Set(app+@"\DefaultIcon","",icon);
      Set(app+@"\SupportedTypes",".pdf","");
      Set(app+@"\shell\open\command","",command);
      string caps=@"Software\Paperlight\Capabilities";
      Set(caps,"ApplicationName","Paperlight PDF");
      Set(caps,"ApplicationDescription","Edit, sign and organize PDF files locally.");
      Set(caps,"ApplicationIcon",icon);
      Set(caps+@"\FileAssociations",".pdf","Paperlight.PDF");
      Set(@"Software\RegisteredApplications","Paperlight",caps);
      SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
      if(openSettings)Process.Start(new ProcessStartInfo("ms-settings:defaultapps?registeredAppUser=Paperlight"){UseShellExecute=true});
    }
  }
}
