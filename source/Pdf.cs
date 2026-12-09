using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace PaperlightNative {
 static class Pdf {
  const string D="pdfium.dll";
  [DllImport(D)] public static extern void FPDF_InitLibrary();
  [DllImport(D)] public static extern IntPtr FPDF_LoadMemDocument64(IntPtr data,UIntPtr size,string password);
  [DllImport(D)] public static extern uint FPDF_GetLastError();
  [DllImport(D)] public static extern int FPDF_GetPageCount(IntPtr doc);
  [DllImport(D)] public static extern uint FPDF_GetDocUserPermissions(IntPtr doc);
  [DllImport(D)] public static extern int FPDF_GetSecurityHandlerRevision(IntPtr doc);
  [DllImport(D)] public static extern int FPDF_GetFormType(IntPtr doc);
  [DllImport(D)] public static extern IntPtr FPDF_CreateNewDocument();
  [DllImport(D)] public static extern IntPtr FPDFDOC_InitFormFillEnvironment(IntPtr doc,IntPtr info);
  [DllImport(D)] public static extern void FPDFDOC_ExitFormFillEnvironment(IntPtr form);
  [DllImport(D)] public static extern void FORM_OnAfterLoadPage(IntPtr page,IntPtr form);
  [DllImport(D)] public static extern void FORM_OnBeforeClosePage(IntPtr page,IntPtr form);
  [DllImport(D)] public static extern void FPDF_FFLDraw(IntPtr form,IntPtr bitmap,IntPtr page,int x,int y,int w,int h,int rotation,int flags);
  [DllImport(D)] public static extern IntPtr FPDF_LoadPage(IntPtr doc,int index);
  [DllImport(D)] public static extern void FPDF_ClosePage(IntPtr page);
  [DllImport(D)] public static extern void FPDF_CloseDocument(IntPtr doc);
  [DllImport(D)] public static extern float FPDF_GetPageWidthF(IntPtr page);
  [DllImport(D)] public static extern float FPDF_GetPageHeightF(IntPtr page);
  [DllImport(D)] public static extern int FPDFPage_GetRotation(IntPtr page);
  [DllImport(D)] public static extern void FPDFPage_SetRotation(IntPtr page,int rotation);
  [DllImport(D)] public static extern IntPtr FPDFBitmap_CreateEx(int w,int h,int format,IntPtr data,int stride);
  [DllImport(D)] public static extern void FPDFBitmap_Destroy(IntPtr bitmap);
  [DllImport(D)] public static extern void FPDF_RenderPageBitmap(IntPtr bitmap,IntPtr page,int x,int y,int w,int h,int rotate,int flags);
  [DllImport(D)] public static extern int FPDF_DeviceToPage(IntPtr page,int sx,int sy,int w,int h,int rotate,int x,int y,out double px,out double py);
  [DllImport(D)] public static extern int FPDF_PageToDevice(IntPtr page,int sx,int sy,int w,int h,int rotate,double px,double py,out int x,out int y);
  [DllImport(D)] public static extern IntPtr FPDFText_LoadPage(IntPtr page);
  [DllImport(D)] public static extern void FPDFText_ClosePage(IntPtr text);
  [DllImport(D)] public static extern int FPDFText_CountChars(IntPtr text);
  [DllImport(D)] public static extern int FPDFText_GetCharIndexAtPos(IntPtr text,double x,double y,double tx,double ty);
  [DllImport(D)] public static extern uint FPDFText_GetUnicode(IntPtr text,int index);
  [DllImport(D)] public static extern int FPDFText_GetCharBox(IntPtr text,int index,out double left,out double right,out double bottom,out double top);
  [DllImport(D)] public static extern int FPDFText_GetText(IntPtr text,int start,int count,[Out] byte[] buffer);
  [DllImport(D)] public static extern int FPDF_ImportPagesByIndex(IntPtr dest,IntPtr src,int[] pages,UIntPtr length,int index);
  [DllImport(D)] public static extern void FPDFPage_Delete(IntPtr doc,int index);
  [DllImport(D)] public static extern IntPtr FPDFPageObj_NewImageObj(IntPtr doc);
  [DllImport(D)] public static extern int FPDFImageObj_SetBitmap(IntPtr pages,int count,IntPtr obj,IntPtr bitmap);
  [DllImport(D)] public static extern int FPDFImageObj_SetMatrix(IntPtr obj,double a,double b,double c,double d,double e,double f);
  [DllImport(D)] public static extern void FPDFPage_InsertObject(IntPtr page,IntPtr obj);
  [DllImport(D)] public static extern int FPDFPage_GenerateContent(IntPtr page);
  [UnmanagedFunctionPointer(CallingConvention.Cdecl)] public delegate int WriteBlock(IntPtr self,IntPtr data,uint size);
  [StructLayout(LayoutKind.Sequential)] public struct Writer {public int version;public IntPtr callback;}
  [DllImport(D)] public static extern int FPDF_SaveAsCopy(IntPtr doc,ref Writer writer,uint flags);
  static Pdf(){FPDF_InitLibrary();}
  public static IntPtr CreateForm(IntPtr document,out IntPtr info) {
   info=Marshal.AllocHGlobal(512);
   Marshal.Copy(new byte[512],0,info,512);
   Marshal.WriteInt32(info,1);
   return FPDFDOC_InitFormFillEnvironment(document,info);
  }
  public static Bitmap Render(IntPtr page,int rotation,int width,int height,IntPtr form=default(IntPtr),bool printing=false) {
   const int Printing=0x800;
   int flags=printing?1|Printing:1|2;
   var image=new Bitmap(width,height,PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(image))g.Clear(Color.White);
   var bits=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
   var native=FPDFBitmap_CreateEx(width,height,4,bits.Scan0,bits.Stride);
   try{FPDF_RenderPageBitmap(native,page,0,0,width,height,rotation,flags);if(form!=IntPtr.Zero)FPDF_FFLDraw(form,native,page,0,0,width,height,rotation,flags);}finally{FPDFBitmap_Destroy(native);image.UnlockBits(bits);}return image;
  }
  public static byte[] Save(IntPtr doc){using(var stream=new MemoryStream()){
   WriteBlock callback=delegate(IntPtr self,IntPtr data,uint size){try{var bytes=new byte[size];Marshal.Copy(data,bytes,0,(int)size);stream.Write(bytes,0,bytes.Length);return 1;}catch{return 0;}};
   var writer=new Writer{version=1,callback=Marshal.GetFunctionPointerForDelegate(callback)};
   if(FPDF_SaveAsCopy(doc,ref writer,2)==0)throw new IOException("PDF export failed.");GC.KeepAlive(callback);return stream.ToArray();
  }}
 }
 sealed class PdfSource:IDisposable {
  public byte[] Bytes; public IntPtr Handle;GCHandle pin;public int Count; public bool ReadOnly { get; private set; }
  public int PrintDpi { get; private set; }
  public PdfSource(byte[] bytes){Bytes=bytes;pin=GCHandle.Alloc(bytes,GCHandleType.Pinned);Handle=Pdf.FPDF_LoadMemDocument64(pin.AddrOfPinnedObject(),(UIntPtr)bytes.Length,null);if(Handle==IntPtr.Zero){
    pin.Free();
    uint error=Pdf.FPDF_GetLastError();
    if(error==4)throw new IOException("This PDF requires a password. Open an unlocked copy in Paperlight.");
    throw new IOException("Cannot open PDF (error "+error+").");
   }
   int revision=Pdf.FPDF_GetSecurityHandlerRevision(Handle);
   ReadOnly=revision>=0;
   const uint PrintAllowed=1u<<2, HighQualityPrintAllowed=1u<<11;
   uint permissions=Pdf.FPDF_GetDocUserPermissions(Handle);
   if(!ReadOnly||(permissions&PrintAllowed)!=0)
    PrintDpi=revision>=3&&(permissions&HighQualityPrintAllowed)==0?150:300;if(Pdf.FPDF_GetFormType(Handle)>1){Dispose();throw new IOException("XFA forms are not supported. Export a standard PDF first.");}Count=Pdf.FPDF_GetPageCount(Handle);}
  public void Dispose(){if(Handle!=IntPtr.Zero){Pdf.FPDF_CloseDocument(Handle);Handle=IntPtr.Zero;pin.Free();}}
 }
}
