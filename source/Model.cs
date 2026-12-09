using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace PaperlightNative {
 public class Mark {
  public string Kind="Text", Text="", Image="", Color="#172E38", Fill="#B8E9D9", Align="Left";
  public float X,Y,W=12,H=22,Font=16,Stroke=2,Angle;
  public bool Bold,Rtl,Transparent=true;
  public Mark Copy(){return Json.Read<Mark>(Json.Write(this));}
  public PointF Local(PointF p){double a=-Angle*Math.PI/180;float x=p.X-X-W/2,y=p.Y-Y-H/2;return new PointF((float)(x*Math.Cos(a)-y*Math.Sin(a))+W/2,(float)(x*Math.Sin(a)+y*Math.Cos(a))+H/2);}
  public bool Hit(PointF p){var q=Local(p);return q.X>=-4&&q.Y>=-4&&q.X<=W+4&&q.Y<=H+4;}
 }
 public class Sheet {public int Source,Index,Rotation;public List<Mark> Marks=new List<Mark>();}
 public class Signature {public string id,src,name;}
 static class Json {
  static JavaScriptSerializer Serializer(){return new JavaScriptSerializer{MaxJsonLength=int.MaxValue,RecursionLimit=100};}
  public static string Write(object o){return Serializer().Serialize(o);}
  public static T Read<T>(string s){return Serializer().Deserialize<T>(s);}
 }
 static class Painting {
  static Dictionary<string,Bitmap> images=new Dictionary<string,Bitmap>();
  public static Color ColorOf(string s){try{return ColorTranslator.FromHtml(s);}catch{return Color.Black;}}
  public static Bitmap ImageOf(string s){Bitmap b;if(!images.TryGetValue(s,out b)){using(var ms=new MemoryStream(Convert.FromBase64String(s.Substring(s.IndexOf(',')+1))))using(var i=System.Drawing.Image.FromStream(ms))b=new Bitmap(i);images.Add(s,b);}return b;}
  public static void Clear(){foreach(var i in images.Values)i.Dispose();images.Clear();}
  public static string Encode(Bitmap b){using(var m=new MemoryStream()){b.Save(m,ImageFormat.Png);return "data:image/png;base64,"+Convert.ToBase64String(m.ToArray());}}
  public static StringFormat Format(Mark m){var f=(StringFormat)StringFormat.GenericTypographic.Clone();f.FormatFlags|=StringFormatFlags.MeasureTrailingSpaces;if(m.Rtl)f.FormatFlags|=StringFormatFlags.DirectionRightToLeft;f.Alignment=m.Align=="Center"?StringAlignment.Center:(m.Align=="Right"?!m.Rtl:m.Rtl)?StringAlignment.Far:StringAlignment.Near;return f;}
  public static Font FontOf(Mark m){return new Font("Arial",m.Font,m.Bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
  public static void Measure(Mark m){using(var b=new Bitmap(1,1))using(var g=Graphics.FromImage(b))using(var f=FontOf(m))using(var fmt=Format(m)){var sz=g.MeasureString(string.IsNullOrEmpty(m.Text)?"M":m.Text+" ",f,10000,fmt);m.W=Math.Max(m.Font*.65f,sz.Width+3);m.H=Math.Max(m.Font*1.4f,sz.Height+3);}}
  public static void Draw(Graphics g,Mark m){var state=g.Save();g.TranslateTransform(m.X+m.W/2,m.Y+m.H/2);g.RotateTransform(m.Angle);g.TranslateTransform(-m.W/2,-m.H/2);g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var pen=new Pen(ColorOf(m.Color),m.Stroke))using(var brush=new SolidBrush(ColorOf(m.Color)))using(var fill=new SolidBrush(ColorOf(m.Fill))){
    if(m.Kind=="Text")using(var f=FontOf(m))using(var fmt=Format(m))g.DrawString(m.Text,f,brush,new RectangleF(0,0,m.W+1,m.H+3),fmt);
    else if(m.Kind=="Check"){pen.Width=Math.Max(2,m.W/9);pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLines(pen,new[]{new PointF(m.W*.08f,m.H*.53f),new PointF(m.W*.38f,m.H*.85f),new PointF(m.W*.93f,m.H*.13f)});}
    else if(m.Kind=="Line")g.DrawLine(pen,0,m.Text=="up"?m.H:0,m.W,m.Text=="up"?0:m.H);
    else if(m.Kind=="Rectangle"){if(!m.Transparent)g.FillRectangle(fill,0,0,m.W,m.H);g.DrawRectangle(pen,0,0,m.W,m.H);}
    else if(m.Kind=="Ellipse"){if(!m.Transparent)g.FillEllipse(fill,0,0,m.W,m.H);g.DrawEllipse(pen,0,0,m.W,m.H);}
    else if(m.Kind=="Image")g.DrawImage(ImageOf(m.Image),0,0,m.W,m.H);
   }g.Restore(state);
  }
 }
 sealed class Document:IDisposable {
  public List<PdfSource> Sources=new List<PdfSource>();public List<Sheet> Pages=new List<Sheet>();
  public string Input,Output,Saved="";Stack<string> undo=new Stack<string>(),redo=new Stack<string>();
  public string Snapshot(){return Json.Write(Pages);} public bool ReadOnly{get{return Sources[0].ReadOnly;}} public bool Dirty{get{return !ReadOnly&&Snapshot()!=Saved;}}
  public Document(string path){Input=path;var s=new PdfSource(File.ReadAllBytes(path));Sources.Add(s);for(int i=0;i<s.Count;i++)Pages.Add(new Sheet{Index=i});if(Pages.Count==0)throw new IOException("This PDF has no pages.");Saved=Snapshot();}
  public void Before(){undo.Push(Snapshot());redo.Clear();if(undo.Count>45)undo=new Stack<string>(undo.Take(45).Reverse());}
  public bool Undo(bool forward){var from=forward?redo:undo;var to=forward?undo:redo;if(from.Count==0)return false;to.Push(Snapshot());Pages=Json.Read<List<Sheet>>(from.Pop());return true;}
  public SizeF Size(int index){var s=Pages[index];var p=Pdf.FPDF_LoadPage(Sources[s.Source].Handle,s.Index);try{float w=Pdf.FPDF_GetPageWidthF(p),h=Pdf.FPDF_GetPageHeightF(p);return s.Rotation%2==0?new SizeF(w,h):new SizeF(h,w);}finally{Pdf.FPDF_ClosePage(p);}}
  public void Merge(string path,int at){if(ReadOnly)throw new IOException("This document is read-only.");
   var s=new PdfSource(File.ReadAllBytes(path));
   if(s.ReadOnly){s.Dispose();throw new IOException("Protected PDFs can be viewed in Paperlight but cannot be merged.");}
   Before();int id=Sources.Count;Sources.Add(s);Pages.InsertRange(at,Enumerable.Range(0,s.Count).Select(i=>new Sheet{Source=id,Index=i}));}
  public void Rotate(int index,int dir){Before();var size=Size(index);var sheet=Pages[index];foreach(var m in sheet.Marks){float cx=m.X+m.W/2,cy=m.Y+m.H/2;m.X=(dir>0?size.Height-cy:cy)-m.W/2;m.Y=(dir>0?cx:size.Width-cx)-m.H/2;m.Angle=(m.Angle+(dir>0?90:270))%360;}sheet.Rotation=(sheet.Rotation+(dir>0?1:3))%4;}
  public static int[] Ranges(string s,int count){var result=new SortedSet<int>();foreach(var part in s.Split(',')){var t=part.Trim().Split('-');int a=int.Parse(t[0]),b=t.Length==1?a:int.Parse(t[1]);if(t.Length>2||a<1||b<a||b>count)throw new Exception("Use page numbers from 1 to "+count+", for example 1,3-5.");for(int i=a;i<=b;i++)result.Add(i-1);}if(result.Count==0)throw new Exception("Choose at least one page.");return result.ToArray();}
  public void Delete(int[] indexes){if(indexes.Length>=Pages.Count)throw new Exception("Keep at least one page.");Before();foreach(int i in indexes.OrderByDescending(x=>x))Pages.RemoveAt(i);}
  public void Export(string path,int[] indexes){
   if(ReadOnly)throw new IOException("Protected PDFs are read-only in Paperlight.");
   // Clone the original catalog so original form fields and metadata survive.
   using(var dest=new PdfSource(Sources[0].Bytes)){
    var wanted=indexes.Select(i=>Pages[i]).ToList();var originals=new HashSet<int>(wanted.Where(p=>p.Source==0).Select(p=>p.Index));
    for(int i=dest.Count-1;i>=0;i--)if(!originals.Contains(i))Pdf.FPDFPage_Delete(dest.Handle,i);
    for(int i=0;i<wanted.Count;i++){var s=wanted[i];if(s.Source!=0&&Pdf.FPDF_ImportPagesByIndex(dest.Handle,Sources[s.Source].Handle,new[]{s.Index},(UIntPtr)1,i)==0)throw new IOException("Could not merge page.");
     var page=Pdf.FPDF_LoadPage(dest.Handle,i);try{
      Pdf.FPDFPage_SetRotation(page,(Pdf.FPDFPage_GetRotation(page)+s.Rotation)%4);
      if(s.Marks.Count>0){float w=Pdf.FPDF_GetPageWidthF(page),h=Pdf.FPDF_GetPageHeightF(page);float scale=Math.Min(3,Math.Min(8192/w,8192/h));
       using(var bitmap=new Bitmap(Math.Max(1,(int)Math.Ceiling(w*scale)),Math.Max(1,(int)Math.Ceiling(h*scale)),PixelFormat.Format32bppArgb)){
        using(var g=Graphics.FromImage(bitmap)){g.Clear(Color.Transparent);g.ScaleTransform(bitmap.Width/w,bitmap.Height/h);foreach(var m in s.Marks)Painting.Draw(g,m);}
        var bits=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);IntPtr native=IntPtr.Zero;
        try{native=Pdf.FPDFBitmap_CreateEx(bitmap.Width,bitmap.Height,4,bits.Scan0,bits.Stride);var obj=Pdf.FPDFPageObj_NewImageObj(dest.Handle);if(Pdf.FPDFImageObj_SetBitmap(IntPtr.Zero,0,obj,native)==0)throw new IOException("Image embedding failed.");
         double x0,y0,x1,y1,x2,y2;int dw=bitmap.Width,dh=bitmap.Height;Pdf.FPDF_DeviceToPage(page,0,0,dw,dh,0,0,dh,out x0,out y0);Pdf.FPDF_DeviceToPage(page,0,0,dw,dh,0,dw,dh,out x1,out y1);Pdf.FPDF_DeviceToPage(page,0,0,dw,dh,0,0,0,out x2,out y2);
         if(Pdf.FPDFImageObj_SetMatrix(obj,x1-x0,y1-y0,x2-x0,y2-y0,x0,y0)==0)throw new IOException("Image placement failed.");Pdf.FPDFPage_InsertObject(page,obj);
        }finally{if(native!=IntPtr.Zero)Pdf.FPDFBitmap_Destroy(native);bitmap.UnlockBits(bits);}
       }if(Pdf.FPDFPage_GenerateContent(page)==0)throw new IOException("Could not generate PDF content.");
      }
     }finally{Pdf.FPDF_ClosePage(page);}
    }
    AtomicWrite(path,Pdf.Save(dest.Handle));
   }
  }
  public static void AtomicWrite(string path,byte[] bytes){string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{File.WriteAllBytes(temp,bytes);if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}}
  public void Dispose(){foreach(var s in Sources)s.Dispose();Painting.Clear();}
 }
}
