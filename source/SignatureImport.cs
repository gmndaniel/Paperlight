using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PaperlightNative {
 sealed class SignatureImport : Form {
  readonly Bitmap original;
  readonly SignaturePreview preview;
  readonly CheckBox remove;
  readonly ModernButton save;
  readonly Label status;
  Bitmap transparent;
  bool processed;
  public string Result { get; private set; }

  public SignatureImport(string path) {
   using(var source=Image.FromFile(path))original=CopyImage(source);
   Text="Import signature";
   ClientSize=new Size(560,345);
   StartPosition=FormStartPosition.CenterParent;
   FormBorderStyle=FormBorderStyle.FixedDialog;
   MaximizeBox=MinimizeBox=ShowInTaskbar=false;
   BackColor=Color.White;
   ForeColor=Theme.Ink;
   Font=new Font("Segoe UI",9);

   remove=new BackgroundSwitch { Text="Remove white background",Left=18,Top=15,Width=295,Height=34 };
   status=new Label {
    Left=18,Top=52,Width=524,Height=24,ForeColor=Theme.Muted,
    Text="Preview the signature before adding it to your library."
   };
   preview=new SignaturePreview { Left=18,Top=82,Width=524,Height=196,Image=original };
   save=new ModernButton { Text="Save signature",Glyph="Check",Primary=true,Left=379,Top=293,Width=164 };
   var cancel=new ModernButton { Text="Cancel",Glyph="Close",Left=261,Top=293,DialogResult=DialogResult.Cancel };
   Controls.AddRange(new Control[] { remove,status,preview,cancel,save });
   remove.CheckedChanged+=delegate { ShowSelection(); };
   save.Click+=delegate {
    if(preview.Image==null)return;
    Result=Painting.Encode(preview.Image);
    DialogResult=DialogResult.OK;
   };
   AcceptButton=save;
   CancelButton=cancel;
  }

  void ShowSelection() {
   if(remove.Checked&&!processed) {
    try {
     transparent=RemoveWhite(original);
     processed=true;
    } catch(Exception ex) {
     remove.Checked=false;
     MessageBox.Show(this,ex.Message,"Could not remove background",MessageBoxButtons.OK,MessageBoxIcon.Error);
     return;
    }
   }
   preview.Image=remove.Checked?transparent:original;
   save.Enabled=preview.Image!=null;
   status.Text=preview.Image==null?"No ink remains. Turn off Remove white background to use the original.":
    remove.Checked?"The checkerboard shows transparent areas.":
    "Preview the signature before adding it to your library.";
   preview.Invalidate();
  }

  static Bitmap CopyImage(Image image) {
   var copy=new Bitmap(image.Width,image.Height,PixelFormat.Format32bppArgb);
   try {
    using(var graphics=Graphics.FromImage(copy)) {
     graphics.CompositingMode=CompositingMode.SourceCopy;
     graphics.DrawImage(image,new Rectangle(0,0,image.Width,image.Height));
    }
    return copy;
   } catch {
    copy.Dispose();
    throw;
   }
  }

  internal static Bitmap RemoveWhite(Image image) {
   using(var bitmap=CopyImage(image)) {
    var area=new Rectangle(0,0,bitmap.Width,bitmap.Height);
    var bits=bitmap.LockBits(area,ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
    int left=bitmap.Width,top=bitmap.Height,right=-1,bottom=-1;
    try {
     var row=new byte[bitmap.Width*4];
     for(int y=0;y<bitmap.Height;y++) {
      IntPtr address=IntPtr.Add(bits.Scan0,y*bits.Stride);
      Marshal.Copy(address,row,0,row.Length);
      for(int x=0;x<bitmap.Width;x++) {
       int i=x*4;
       int white=Math.Min(row[i],Math.Min(row[i+1],row[i+2]));
       if(white>220)row[i+3]=(byte)((row[i+3]*(255-white)+17)/35);
       if(row[i+3]==0)continue;
       left=Math.Min(left,x);
       right=Math.Max(right,x);
       top=Math.Min(top,y);
       bottom=y;
      }
      Marshal.Copy(row,0,address,row.Length);
     }
    } finally { bitmap.UnlockBits(bits); }
    if(right<left)return null;
    var ink=Rectangle.FromLTRB(left,top,right+1,bottom+1);
    ink.Inflate(3,3);
    ink.Intersect(area);
    return bitmap.Clone(ink,PixelFormat.Format32bppArgb);
   }
  }

  protected override void Dispose(bool disposing) {
   if(disposing) {
    if(transparent!=null)transparent.Dispose();
    if(original!=null)original.Dispose();
   }
   base.Dispose(disposing);
  }

  sealed class SignaturePreview : Control {
   public Bitmap Image;
   public SignaturePreview() { DoubleBuffered=true; AccessibleName="Signature preview"; }
   protected override void OnPaint(PaintEventArgs e) {
    using(var light=new SolidBrush(Color.FromArgb(247,249,249)))
    using(var dark=new SolidBrush(Color.FromArgb(225,232,234))) {
     e.Graphics.FillRectangle(light,ClientRectangle);
     for(int y=0;y<Height;y+=12)
      for(int x=y%24;x<Width;x+=24)e.Graphics.FillRectangle(dark,x,y,12,12);
    }
    if(Image!=null) {
     float scale=Math.Min((Width-24f)/Image.Width,(Height-24f)/Image.Height);
     float w=Image.Width*scale,h=Image.Height*scale;
     e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
     e.Graphics.DrawImage(Image,new RectangleF((Width-w)/2,(Height-h)/2,w,h));
    }
   }
  }

  sealed class BackgroundSwitch : CheckBox {
   public BackgroundSwitch() { DoubleBuffered=true; Cursor=Cursors.Hand; }
   protected override void OnPaint(PaintEventArgs e) {
    var graphics=e.Graphics;
    graphics.Clear(BackColor);
    graphics.SmoothingMode=SmoothingMode.AntiAlias;
    using(var track=Theme.Round(new RectangleF(1,8,38,18),9))
    using(var brush=new SolidBrush(Checked?Theme.Accent:Theme.Border))graphics.FillPath(brush,track);
    graphics.FillEllipse(Brushes.White,Checked?22:4,10,14,14);
    var label=new Rectangle(48,0,Width-48,Height);
    TextRenderer.DrawText(graphics,Text,Font,label,ForeColor,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
    if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(graphics,Rectangle.Inflate(label,-1,-5));
   }
  }
 }
}
