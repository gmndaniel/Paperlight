using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PaperlightNative {
 static class PdfPrinting {
  public static void ShowDialog(IWin32Window owner,Document document,int currentPage) {
   using(var job=new PrintDocument()) {
    job.DocumentName=Path.GetFileName(document.Output??document.Input);
    job.PrintController=new StandardPrintController();
    var currentSize=document.Size(currentPage);
    job.DefaultPageSettings.Landscape=currentSize.Width>currentSize.Height;
    using(var preview=new PrintPreview(document,job,currentPage)) {
     var ownerForm=owner as Form;
     if(ownerForm!=null)preview.Icon=ownerForm.Icon;
     preview.ShowDialog(owner);
    }
   }
  }

  internal static void PrintPages(PrintDocument job,Document document,int[] pages) {
   if(pages.Length==0)throw new IOException("Choose at least one page to print.");
   int index=0;
   PrintPageEventHandler printPage=delegate(object sender,PrintPageEventArgs e) {
    var area=PageArea(e.MarginBounds,e.PageSettings);
    area.Offset(-e.PageSettings.HardMarginX,-e.PageSettings.HardMarginY);
    DrawPage(document,pages[index],e.Graphics,area,e.PageSettings.Color);
    e.HasMorePages=++index<pages.Length;
   };
   job.PrintPage+=printPage;
   try { job.Print(); }
   finally { job.PrintPage-=printPage; }
  }

  internal static RectangleF PageArea(RectangleF margins,PageSettings settings) {
   return RectangleF.Intersect(margins,settings.PrintableArea);
  }

  // The target area is in hundredths of an inch.
  internal static void DrawPage(Document document,int index,Graphics target,RectangleF area,bool color=true) {
   var sheet=document.Pages[index];
   var source=document.Sources[sheet.Source];
   if(source.PrintDpi==0)throw new IOException("This PDF does not allow printing.");
   if(area.Width<=0||area.Height<=0)throw new IOException("The selected printer has no printable area within these margins.");
   var page=Pdf.FPDF_LoadPage(source.Handle,sheet.Index);
   if(page==IntPtr.Zero)throw new IOException("Could not load a page for printing.");
   IntPtr form=IntPtr.Zero,formInfo=IntPtr.Zero;
   try {
    if(Pdf.FPDF_GetFormType(source.Handle)!=0) {
     form=Pdf.CreateForm(source.Handle,out formInfo);
     if(form!=IntPtr.Zero)Pdf.FORM_OnAfterLoadPage(page,form);
    }
    float width=Pdf.FPDF_GetPageWidthF(page),height=Pdf.FPDF_GetPageHeightF(page);
    if(sheet.Rotation%2!=0){float swap=width;width=height;height=swap;}
    float fit=Math.Min(area.Width/width,area.Height/height);
    float printWidth=width*fit,printHeight=height*fit;
    float scale=Math.Min(source.PrintDpi/100f,6000f/Math.Max(printWidth,printHeight));
    int pixelsWide=Math.Max(1,(int)Math.Floor(printWidth*scale));
    int pixelsHigh=Math.Max(1,(int)Math.Floor(printHeight*scale));
    using(var image=Pdf.Render(page,sheet.Rotation,pixelsWide,pixelsHigh,form,true)) {
     using(var graphics=Graphics.FromImage(image)) {
      graphics.ScaleTransform(pixelsWide/width,pixelsHigh/height);
      foreach(var mark in sheet.Marks)Painting.Draw(graphics,mark);
     }
     var destination=new RectangleF(area.X+(area.Width-printWidth)/2,
      area.Y+(area.Height-printHeight)/2,printWidth,printHeight);
     if(color)target.DrawImage(image,destination);
     else DrawGrayscale(target,image,destination);
    }
   } finally {
    if(form!=IntPtr.Zero)Pdf.FORM_OnBeforeClosePage(page,form);
    Pdf.FPDF_ClosePage(page);
    if(form!=IntPtr.Zero)Pdf.FPDFDOC_ExitFormFillEnvironment(form);
    if(formInfo!=IntPtr.Zero)Marshal.FreeHGlobal(formInfo);
   }
  }

  static void DrawGrayscale(Graphics target,Bitmap image,RectangleF destination) {
   using(var attributes=new ImageAttributes()) {
    attributes.SetColorMatrix(new ColorMatrix(new[] {
     new[]{.299f,.299f,.299f,0,0},
     new[]{.587f,.587f,.587f,0,0},
     new[]{.114f,.114f,.114f,0,0},
     new[]{0f,0,0,1,0},
     new[]{0f,0,0,0,1}
    }));
    target.DrawImage(image,Rectangle.Round(destination),0,0,image.Width,image.Height,GraphicsUnit.Pixel,attributes);
   }
  }
 }
}
