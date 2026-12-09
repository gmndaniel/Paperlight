using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace PaperlightNative {
 sealed class UpdateRelease {
  public Version Version;
  public Uri Download;
  public string Digest;
  public int Size;
 }

 static class Updater {
  const string Repository="https://github.com/gmndaniel/Paperlight";
  const string Latest="https://api.github.com/repos/gmndaniel/Paperlight/releases/latest";
  const string StagePrefix=".paperlight-update-";
  const int MaxDownload=50*1024*1024;
  const int MaxExpanded=128*1024*1024;
  static readonly string[] Required={"Paperlight.exe","Paperlight.exe.config","Paperlight.ico","pdfium.dll"};
  public static Version Current { get { return typeof(Updater).Assembly.GetName().Version; } }
  public static string VersionLabel { get { return Current.ToString(3); } }

  public sealed class ReleaseMetadata {
   public string tag_name { get; set; }
   public bool draft { get; set; }
   public bool prerelease { get; set; }
   public AssetMetadata[] assets { get; set; }
  }
  public sealed class AssetMetadata {
   public string name { get; set; }
   public string state { get; set; }
   public string digest { get; set; }
   public int size { get; set; }
   public string browser_download_url { get; set; }
  }

  public static UpdateRelease Check() {
   var json=Encoding.UTF8.GetString(Read(new Uri(Latest),1024*1024));
   return FindUpdate(new JavaScriptSerializer().Deserialize<ReleaseMetadata>(json),Current);
  }

  internal static UpdateRelease FindUpdate(ReleaseMetadata release,Version installed) {
   if(release==null||release.draft||release.prerelease||release.tag_name==null||
    !Regex.IsMatch(release.tag_name,@"^v\d+\.\d+\.\d+\z"))
    throw new IOException("GitHub did not return a stable Paperlight release.");
   var version=Version.Parse(release.tag_name.Substring(1)+".0");
   if(version<=installed)return null;
   string name="Paperlight-"+version.ToString(3)+"-Windows-x64.zip";
   var asset=(release.assets??new AssetMetadata[0]).FirstOrDefault(a=>a.name==name&&a.state=="uploaded");
   if(asset==null)throw new IOException("This GitHub release has no Windows x64 update package.");
   string url=Repository+"/releases/download/"+release.tag_name+"/"+name;
   if(asset.browser_download_url!=url||asset.size<=0||asset.size>MaxDownload||
    asset.digest==null||!Regex.IsMatch(asset.digest,@"^sha256:[0-9a-fA-F]{64}\z"))
    throw new IOException("The release package could not be verified.");
   return new UpdateRelease{Version=version,Download=new Uri(url),Size=asset.size,Digest=asset.digest.Substring(7)};
  }

  static byte[] Read(Uri uri,int limit) {
   for(int attempt=0;attempt<5;attempt++) {
    if(!uri.IsDefaultPort||uri.Scheme!="https"||uri.UserInfo.Length!=0||
     !new[]{"api.github.com","github.com","release-assets.githubusercontent.com","objects.githubusercontent.com"}.Contains(uri.Host))
     throw new IOException("GitHub redirected the update to an unexpected address.");
    var request=(HttpWebRequest)WebRequest.Create(uri);
    request.UserAgent="Paperlight/"+VersionLabel;
    request.Accept="application/vnd.github+json, application/octet-stream, */*";
    request.AllowAutoRedirect=false;
    request.Timeout=20000;
    request.ReadWriteTimeout=20000;
    using(var response=(HttpWebResponse)request.GetResponse()) {
     int code=(int)response.StatusCode;
     if(code>=300&&code<400&&response.Headers["Location"]!=null) {
      uri=new Uri(uri,response.Headers["Location"]);
      continue;
     }
     if(code!=200||response.ContentLength>limit)throw new IOException("Unexpected response from GitHub.");
     using(var input=response.GetResponseStream())
     using(var output=new MemoryStream()) {
      CopyLimited(input,output,limit);
      return output.ToArray();
     }
    }
   }
   throw new IOException("Too many GitHub redirects.");
  }

  static void CopyLimited(Stream input,Stream output,long limit) {
   var buffer=new byte[65536];
   int count;
   while((count=input.Read(buffer,0,buffer.Length))!=0) {
    if(output.Length+count>limit)throw new IOException("The update package is too large.");
    output.Write(buffer,0,count);
   }
  }

  public static string Prepare(UpdateRelease release,string install) {
   if(Path.GetFileName(Application.ExecutablePath)!="Paperlight.exe")
    throw new IOException("Rename this application to Paperlight.exe before updating.");
   string stage=Path.Combine(install,StagePrefix+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(stage);
   try {
    StagePackage(release,Read(release.Download,release.Size),stage);
    return stage;
   } catch {
    Discard(stage);
    throw;
   }
  }

  internal static void StagePackage(UpdateRelease release,byte[] package,string stage) {
   string digest;
   using(var sha=SHA256.Create())digest=BitConverter.ToString(sha.ComputeHash(package)).Replace("-","");
   if(package.Length!=release.Size||!string.Equals(digest,release.Digest,StringComparison.OrdinalIgnoreCase))
    throw new IOException("The download failed its SHA-256 check.");
   string files=Path.Combine(stage,"files");
   Directory.CreateDirectory(files);
   var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   long expanded=0;
   using(var zip=new ZipArchive(new MemoryStream(package),ZipArchiveMode.Read)) {
    if(zip.Entries.Count>200)throw new IOException("The update package has too many entries.");
    foreach(var entry in zip.Entries) {
     const string root="Paperlight/";
     if(entry.FullName==root||entry.FullName==root+"licenses/")continue;
     if(!entry.FullName.StartsWith(root,StringComparison.Ordinal))throw new IOException("Unexpected path in update package.");
     string relative=entry.FullName.Substring(root.Length);
     if(!Allowed(relative)||!seen.Add(relative))throw new IOException("Unexpected or duplicate file in update package.");
     expanded+=entry.Length;
     if(expanded>MaxExpanded)throw new IOException("The expanded update package is too large.");
     string destination=Path.Combine(files,relative.Replace('/',Path.DirectorySeparatorChar));
     Directory.CreateDirectory(Path.GetDirectoryName(destination));
     using(var input=entry.Open())
     using(var output=new FileStream(destination,FileMode.CreateNew,FileAccess.Write))
      CopyLimited(input,output,entry.Length);
    }
   }
   if(!Required.All(seen.Contains)||!seen.Contains("LICENSE")||!seen.Contains("licenses/pdfium.txt"))
    throw new IOException("The update package is missing required files.");
   var version=AssemblyName.GetAssemblyName(Path.Combine(files,"Paperlight.exe")).Version;
   if(version!=release.Version)throw new IOException("The downloaded program version does not match the GitHub release.");
  }

  static bool Allowed(string name) {
   return Required.Contains(name)||name=="README.md"||name=="LICENSE"||
    Regex.IsMatch(name,@"^licenses/[A-Za-z0-9][A-Za-z0-9._-]{0,80}\z");
  }

  public static void Start(string stage,string reopen) {
   if(IsRunning(Application.ExecutablePath,Process.GetCurrentProcess().Id))
    throw new IOException("Close the other Paperlight windows in this installation before updating.");
   string helper=Path.Combine(stage,"UpdateHelper.exe");
   File.Copy(Application.ExecutablePath,helper);
   using(var parent=Process.GetCurrentProcess()) {
    File.WriteAllText(Path.Combine(stage,"reopen.txt"),reopen??"");
    using(var process=Process.Start(new ProcessStartInfo(helper,"--apply-update "+parent.Id+" "+parent.StartTime.ToUniversalTime().Ticks) {
     WorkingDirectory=stage,UseShellExecute=false,CreateNoWindow=true
    }))if(process==null)throw new IOException("The update helper did not start.");
   }
  }

  public static void RunHelper(int parentId,long started) {
   string stage=Path.GetDirectoryName(Application.ExecutablePath);
   if(!IsStage(stage)||Path.GetFileName(Application.ExecutablePath)!="UpdateHelper.exe")
    throw new IOException("Invalid update staging folder.");
   string install=Path.GetDirectoryName(stage);
   string executable=Path.Combine(install,"Paperlight.exe");
   try {
    if(!WaitForExit(parentId,started,45000))throw new IOException("Close Paperlight before applying the update.");
    using(var mutex=new Mutex(false,MutexName(install))) {
     bool held;
     try { held=mutex.WaitOne(0); } catch(AbandonedMutexException) { held=true; }
     if(!held)throw new IOException("Another Paperlight update is already running.");
     try {
      if(IsRunning(executable,0))throw new IOException("Close the other Paperlight windows before updating.");
      ReplaceFiles(stage,install);
     }
     finally { mutex.ReleaseMutex(); }
    }
   } catch(UpdateRollbackException ex) {
    MessageBox.Show(ex.Message,"Paperlight update",MessageBoxButtons.OK,MessageBoxIcon.Error);
    return;
   } catch(Exception ex) {
    MessageBox.Show(ex.Message,"Paperlight update",MessageBoxButtons.OK,MessageBoxIcon.Error);
    if(!WaitForExit(parentId,started,0)||IsRunning(executable,0))return;
   }
   using(var helper=Process.GetCurrentProcess())
   using(var restarted=Process.Start(new ProcessStartInfo(executable,"--finish-update "+
    Path.GetFileName(stage)+" "+helper.Id+" "+helper.StartTime.ToUniversalTime().Ticks) {
     WorkingDirectory=install,UseShellExecute=false
    }))if(restarted==null)throw new IOException("Paperlight could not restart.");
  }

  static string MutexName(string install) {
   using(var sha=SHA256.Create())return "Paperlight.Update."+BitConverter.ToString(
    sha.ComputeHash(Encoding.UTF8.GetBytes(install.ToUpperInvariant()))).Replace("-","");
  }

  static bool IsRunning(string executable,int exceptId) {
   var matching=Process.GetProcessesByName("Paperlight");
   try {
    foreach(var process in matching) {
     if(process.Id==exceptId)continue;
     try {
      if(string.Equals(process.MainModule.FileName,executable,StringComparison.OrdinalIgnoreCase))return true;
     } catch(System.ComponentModel.Win32Exception) { }
     catch(InvalidOperationException) { }
    }
    return false;
   } finally { foreach(var process in matching)process.Dispose(); }
  }

  static bool WaitForExit(int id,long started,int timeout) {
   try {
    using(var process=Process.GetProcessById(id))
     return process.HasExited||process.StartTime.ToUniversalTime().Ticks!=started||process.WaitForExit(timeout);
   } catch(ArgumentException) { return true; }
   catch(InvalidOperationException) { return true; }
  }

  internal static void ReplaceFiles(string stage,string install) {
   string files=Path.Combine(stage,"files");
   string backups=Path.Combine(stage,"backups");
   string current=Path.Combine(install,"Paperlight.exe");
   string replacement=Path.Combine(files,"Paperlight.exe");
   if(AssemblyName.GetAssemblyName(replacement).Version<=AssemblyName.GetAssemblyName(current).Version)
    throw new IOException("This package is not newer than the installed version.");
   var changes=new List<string>();
   var candidates=Directory.GetFiles(files).Concat(Directory.Exists(Path.Combine(files,"licenses"))?
    Directory.GetFiles(Path.Combine(files,"licenses")):new string[0]);
   // Replace the executable first so another running instance prevents any other changes.
   try {
    foreach(string candidate in candidates.OrderBy(path=>path==replacement?0:1)) {
     string relative=candidate.Substring(files.Length+1).Replace('\\','/');
     if(!Allowed(relative))throw new IOException("Unexpected staged file.");
     string target=Path.Combine(install,relative);
     string backup=Path.Combine(backups,relative);
     string targetFolder=Path.GetDirectoryName(target);
     Directory.CreateDirectory(targetFolder);
     Directory.CreateDirectory(Path.GetDirectoryName(backup));
     if((File.GetAttributes(targetFolder)&FileAttributes.ReparsePoint)!=0)
      throw new IOException("Cannot update through a redirected installation folder.");
     if(File.Exists(target)) {
      if((File.GetAttributes(target)&FileAttributes.ReparsePoint)!=0)
       throw new IOException("Cannot replace a redirected application file.");
      File.Replace(candidate,target,backup);
     } else File.Move(candidate,target);
     changes.Add(relative);
    }
   } catch(Exception installError) {
    var failures=new List<Exception>();
    foreach(string relative in Enumerable.Reverse(changes)) {
     string target=Path.Combine(install,relative),backup=Path.Combine(backups,relative);
     try {
      if(File.Exists(backup))File.Replace(backup,target,null);
      else File.Delete(target);
     } catch(Exception error) { failures.Add(error); }
    }
    if(failures.Count>0)throw new UpdateRollbackException(
     "The update failed and some files could not be restored. Backups: "+backups,installError);
    throw new IOException("The update failed. Your previous version was restored. "+installError.Message,installError);
   }
  }

  public static string Finish(string stageName,int helperId,long started) {
   if(!IsStage(stageName)||stageName!=Path.GetFileName(stageName))return null;
   string stage=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,stageName);
   if(!WaitForExit(helperId,started,5000))return null;
   string reopen=Path.Combine(stage,"reopen.txt");
   string path=File.Exists(reopen)?File.ReadAllText(reopen):null;
   Discard(stage);
   return File.Exists(path)?path:null;
  }

  static bool IsStage(string path) {
   return Regex.IsMatch(Path.GetFileName(path),@"^"+Regex.Escape(StagePrefix)+@"[0-9a-f]{32}\z");
  }

  public static void Discard(string stage) {
   if(!IsStage(stage)||!Directory.Exists(stage))return;
   try {
    if((File.GetAttributes(stage)&FileAttributes.ReparsePoint)==0)Directory.Delete(stage,true);
   } catch(IOException) { } catch(UnauthorizedAccessException) { }
  }

  sealed class UpdateRollbackException : IOException {
   public UpdateRollbackException(string message,Exception inner) : base(message,inner) { }
  }
 }
}
