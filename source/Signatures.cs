using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
namespace PaperlightNative {
 sealed class Signatures:Form {
  internal static void VerifyStorage(string dir){string original=Library;Library=Path.Combine(dir,"signature-test-"+Guid.NewGuid().ToString("N")+".json");try{using(var b=new Bitmap(100,40)){using(var g=Graphics.FromImage(b))g.DrawLine(Pens.Black,5,30,90,8);string src=Painting.Encode(b);using(var dialog=new Signatures()){dialog.Store(src,"Test signature");var saved=Json.Read<List<Signature>>(File.ReadAllText(Library));if(saved.Count!=1||saved[0].src!=src)throw new Exception("Signature persistence failed.");dialog.entries.Clear();dialog.Persist();if(Json.Read<List<Signature>>(File.ReadAllText(Library)).Count!=0)throw new Exception("Signature deletion failed.");}}}finally{Library=original;}}
  public string Chosen;List<Signature> entries;FlowLayoutPanel list;static string Library=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Paperlight","signatures.json");
  public Signatures(){Text="Saved signatures";BackColor=Color.White;ForeColor=Theme.Ink;Width=680;Height=480;StartPosition=FormStartPosition.CenterParent;Font=new Font("Segoe UI",10);entries=File.Exists(Library)?Json.Read<List<Signature>>(File.ReadAllText(Library)):new List<Signature>();var bar=new FlowLayoutPanel{Dock=DockStyle.Top,Height=60,Padding=new Padding(12,8,12,4),BackColor=Color.White};var import=new ModernButton{Text="Import…",Glyph="Open",Width=125};var draw=new ModernButton{Text="Draw…",Glyph="Signature",Width=125,Primary=true};bar.Controls.Add(import);bar.Controls.Add(draw);list=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(10)};Controls.Add(list);Controls.Add(bar);import.Click+=delegate{ImportSignature();};draw.Click+=delegate{using(var d=new DrawSignature())if(d.ShowDialog(this)==DialogResult.OK)Store(d.Result,"Signature");};RefreshCards();}
  void ImportSignature() {
   try {
    using(var picker=new OpenFileDialog { Filter="Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif" }) {
     if(picker.ShowDialog(this)!=DialogResult.OK)return;
     using(var import=new SignatureImport(picker.FileName)) {
      if(import.ShowDialog(this)==DialogResult.OK)
       Store(import.Result,Path.GetFileNameWithoutExtension(picker.FileName));
     }
    }
   } catch(Exception ex) {
    MessageBox.Show(this,ex.Message,"Could not import signature",MessageBoxButtons.OK,MessageBoxIcon.Error);
   }
  }
  void Store(string src,string name){entries.Add(new Signature{id=Guid.NewGuid().ToString("N"),src=src,name=name});Persist();RefreshCards();}
  void Persist(){Directory.CreateDirectory(Path.GetDirectoryName(Library));Document.AtomicWrite(Library,System.Text.Encoding.UTF8.GetBytes(Json.Write(entries)));}
  void RefreshCards(){foreach(Control c in list.Controls.Cast<Control>().ToArray())c.Dispose();foreach(var sig in entries){var item=sig;var panel=new Panel{Width=180,Height=125,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(6)};var pic=new PictureBox{Image=Painting.ImageOf(item.src),SizeMode=PictureBoxSizeMode.Zoom,Left=5,Top=25,Width=168,Height=72,Cursor=Cursors.Hand,BackColor=Color.White};pic.Click+=delegate{Chosen=item.src;DialogResult=DialogResult.OK;Close();};var title=new Label{Text=item.name,Left=5,Top=100,Width=165,Height=20};var remove=new ModernButton{Text="Remove signature",Glyph="Close",Quiet=true,Left=149,Top=0,Width=28,Height=25};remove.Click+=delegate{entries.Remove(item);Persist();RefreshCards();};panel.Controls.Add(pic);panel.Controls.Add(title);panel.Controls.Add(remove);list.Controls.Add(panel);}if(entries.Count==0)list.Controls.Add(new Label{Text="Import or draw a signature. Click a saved signature to place it on the PDF.",Width=550,Height=60});}
 }
 sealed class DrawSignature:Form {
  Bitmap bitmap=new Bitmap(1000,350);PictureBox pad;Point last;bool down;public string Result;
  public DrawSignature(){Text="Draw your signature";BackColor=Color.White;ForeColor=Theme.Ink;Width=740;Height=355;StartPosition=FormStartPosition.CenterParent;pad=new PictureBox{Dock=DockStyle.Fill,BackColor=Color.White,Image=bitmap,SizeMode=PictureBoxSizeMode.StretchImage};var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=60,Padding=new Padding(12,6,12,6),BackColor=Color.White};var save=new ModernButton{Text="Save signature",Glyph="Check",Width=160,Primary=true};var clear=new ModernButton{Text="Clear",Glyph="Close",Width=100};bar.Controls.Add(save);bar.Controls.Add(clear);Controls.Add(pad);Controls.Add(bar);pad.MouseDown+=delegate(object s,MouseEventArgs e){if(e.Button!=MouseButtons.Left)return;last=At(e.Location);down=true;pad.Capture=true;};pad.MouseMove+=delegate(object s,MouseEventArgs e){if(!down)return;var p=At(e.Location);using(var g=Graphics.FromImage(bitmap))using(var pen=new Pen(Color.FromArgb(23,46,56),4)){g.SmoothingMode=SmoothingMode.AntiAlias;pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,last,p);}last=p;pad.Invalidate();};pad.MouseUp+=delegate{down=false;pad.Capture=false;};clear.Click+=delegate{using(var g=Graphics.FromImage(bitmap))g.Clear(Color.Transparent);pad.Invalidate();};save.Click+=delegate{int l=bitmap.Width,t=bitmap.Height,r=0,b=0;for(int y=0;y<bitmap.Height;y++)for(int x=0;x<bitmap.Width;x++)if(bitmap.GetPixel(x,y).A>0){l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x);b=Math.Max(b,y);}if(r<l)return;using(var crop=bitmap.Clone(new Rectangle(Math.Max(0,l-5),Math.Max(0,t-5),Math.Min(bitmap.Width- Math.Max(0,l-5),r-l+11),Math.Min(bitmap.Height-Math.Max(0,t-5),b-t+11)),System.Drawing.Imaging.PixelFormat.Format32bppArgb))Result=Painting.Encode(crop);DialogResult=DialogResult.OK;Close();};FormClosed+=delegate{bitmap.Dispose();};}
  Point At(Point p){return new Point(p.X*bitmap.Width/Math.Max(1,pad.Width),p.Y*bitmap.Height/Math.Max(1,pad.Height));}
 }
}
