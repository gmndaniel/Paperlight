using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace PaperlightNative {
 static class Program {
  [STAThread]static void Main(string[] args){var startup=System.Diagnostics.Stopwatch.StartNew();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);try{
   if(args.Length==3&&args[0]=="--apply-update"){Updater.RunHelper(int.Parse(args[1]),long.Parse(args[2]));return;}
   if(args.Length==4&&args[0]=="--finish-update"){Application.Run(new Editor(Updater.Finish(args[1],int.Parse(args[2]),long.Parse(args[3]))));return;}
   if(args.Length>0&&args[0]=="--benchmark"){var editor=new Editor(args[1]);editor.Shown+=delegate{editor.Refresh();File.WriteAllText(args[2],startup.Elapsed.TotalMilliseconds.ToString("F1"));editor.Close();};Application.Run(editor);return;}if(args.Length>0&&args[0]=="--ui-test"){Directory.CreateDirectory(args[2]);using(var editor=new Editor(null)){editor.Show();editor.Smoke(args[1],args[2]);}return;}if(args.Length>0&&args[0]=="--self-test"){SelfTest(args[1],args[2]);return;}if(args.Length>0&&(args[0]=="--register"||args[0]=="--set-default")){Paperlight.FileAssociation.Register(args[0]=="--set-default");return;}Application.Run(new Editor(args.Length>0?args[0]:null));}catch(Exception ex){if(args.Length>0&&(args[0]=="--self-test"||args[0]=="--ui-test")){File.WriteAllText(Path.Combine(args[2],"failure.txt"),ex.ToString());Environment.ExitCode=1;}else MessageBox.Show(ex.Message,"Paperlight",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  static void SelfTest(string input,string dir){Directory.CreateDirectory(dir);Signatures.VerifyStorage(dir);using(var d=new Document(input)){
   using(var image=new Bitmap(100,40)){using(var g=Graphics.FromImage(image)){g.Clear(Color.Transparent);g.DrawLine(Pens.Blue,5,30,90,8);}d.Pages[0].Marks.Add(new Mark{Kind="Image",Image=Painting.Encode(image),X=100,Y=250,W=100,H=40});}
   d.Pages[0].Marks.Add(new Mark{Kind="Ellipse",X=250,Y=250,W=80,H=40,Transparent=true,Color="#0000FF"});
   for(int i=0;i<d.Pages.Count;i++){var m=new Mark{Kind="Rectangle",X=30,Y=30,W=80,H=45,Color="#FF0000",Fill="#00FF00",Transparent=false};d.Pages[i].Marks.Add(m);var text=new Mark{Text="Hello שלום",X=35,Y=100,Font=22};Painting.Measure(text);d.Pages[i].Marks.Add(text);d.Pages[i].Marks.Add(new Mark{Kind="Check",X=150,Y=35,W=28,H=28});}
   d.Export(Path.Combine(dir,"annotated.pdf"),Enumerable.Range(0,d.Pages.Count).ToArray());
   d.Rotate(0,1);d.Export(Path.Combine(dir,"rotated.pdf"),Enumerable.Range(0,d.Pages.Count).ToArray());if(!d.Undo(false)||d.Pages[0].Rotation!=0)throw new Exception("Undo rotation failed");if(!d.Undo(true)||d.Pages[0].Rotation!=1)throw new Exception("Redo rotation failed");
   d.Merge(input,1);d.Delete(new[]{0});d.Export(Path.Combine(dir,"merged.pdf"),Enumerable.Range(0,d.Pages.Count).ToArray());d.Export(Path.Combine(dir,"split.pdf"),new[]{0,2});
   d.Export(Path.Combine(dir,"split.pdf"),new[]{0,2});
  }File.WriteAllText(Path.Combine(dir,"passed.txt"),"Export, rotation, merge, deletion, extraction, overwrite, undo and redo completed.");}
 }
}
