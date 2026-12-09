using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace PaperlightNative {
 sealed class PrintPreview : Form {
  readonly Document document;
  readonly PrintDocument job;
  readonly int editorPage;
  readonly Panel sheet;
  readonly Label pageLabel,status;
  readonly ModernButton previous,next,print,close;
  readonly ComboBox printer,paper,orientation,color,duplex,tray,margins,pageMode;
  readonly NumericUpDown copies;
  readonly CheckBox collate,printToFile;
  readonly TextBox pageRange,outputPath;
  readonly Label rangeLabel,outputLabel;
  readonly Panel outputRow;
  readonly Timer rangeTimer=new Timer { Interval=225 };
  int[] pages=new int[0];
  int page;
  Bitmap rendered;
  bool loading;

  public PrintPreview(Document document,PrintDocument job,int currentPage) {
   this.document=document;
   this.job=job;
   editorPage=page=currentPage;
   Text="Print — "+job.DocumentName;
   ClientSize=new Size(990,745);
   MinimumSize=new Size(720,480);
   StartPosition=FormStartPosition.CenterParent;
   ShowInTaskbar=false;
   Font=new Font("Segoe UI",9);
   ForeColor=Theme.Ink;
   BackColor=Color.White;

   var settings=new FlowLayoutPanel {
    Dock=DockStyle.Left,Width=304,FlowDirection=FlowDirection.TopDown,
    WrapContents=false,AutoScroll=true,Padding=new Padding(18,10,10,14)
   };
   printer=AddList(settings,"Printer");
   paper=AddList(settings,"Paper size");
   paper.DisplayMember="PaperName";
   orientation=NewList("Orientation","Portrait","Landscape");
   orientation.SelectedIndex=job.DefaultPageSettings.Landscape?1:0;
   color=NewList("Color mode","Color","Grayscale");
   AddPair(settings,"Orientation",orientation,"Color mode",color);
   copies=new NumericUpDown { Minimum=1,Maximum=1,Value=1,AccessibleName="Copies" };
   collate=new CheckBox { Text="Collate",AutoSize=true,Margin=new Padding(0,4,0,0) };
   AddPair(settings,"Copies",copies,"",collate);
   pageMode=AddList(settings,"Pages","All pages","Current page","Custom range");
   pageMode.SelectedIndex=0;
   rangeLabel=Caption("Page range (e.g. 1,3-5)");
   pageRange=new TextBox { Width=254,AccessibleName="Page range" };
   settings.Controls.Add(rangeLabel);
   settings.Controls.Add(pageRange);
   duplex=NewList("Two-sided","Off","Long edge","Short edge");
   margins=NewList("Margins","Normal (1 in)","Narrow (½ in)","Printer minimum");
   margins.SelectedIndex=0;
   AddPair(settings,"Two-sided",duplex,"Margins",margins);
   tray=AddList(settings,"Paper source");
   tray.DisplayMember="SourceName";
   printToFile=new CheckBox { Text="Print to file",AutoSize=true,Margin=new Padding(0,12,0,0) };
   settings.Controls.Add(printToFile);
   outputLabel=Caption("Output file");
   outputPath=new TextBox { Width=168,Left=0,Top=5,AccessibleName="Output file" };
   var browse=new Button { Text="Browse…",Left=173,Top=3,Width=81 };
   outputRow=new Panel { Width=254,Height=33,Margin=new Padding(0) };
   outputRow.Controls.AddRange(new Control[] { outputPath,browse });
   settings.Controls.Add(outputLabel);
   settings.Controls.Add(outputRow);

   var header=new FlowLayoutPanel {
    Dock=DockStyle.Top,Height=54,WrapContents=false,Padding=new Padding(14,7,8,4)
   };
   previous=new ModernButton { Text="Previous page",Glyph="◀",Quiet=true,Width=34 };
   next=new ModernButton { Text="Next page",Glyph="▶",Quiet=true,Width=34 };
   pageLabel=new Label { Width=170,Height=38,TextAlign=ContentAlignment.MiddleCenter,AccessibleName="Preview page" };
   header.Controls.AddRange(new Control[] { previous,pageLabel,next });

   var footer=new Panel { Dock=DockStyle.Bottom,Height=56 };
   var actions=new FlowLayoutPanel {
    Dock=DockStyle.Right,Width=260,Height=56,WrapContents=false,
    FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(4,4,10,4)
   };
   print=new ModernButton { Text="Print",Glyph="Print",Primary=true };
   close=new ModernButton { Text="Cancel",Glyph="Close",DialogResult=DialogResult.Cancel };
   actions.Controls.AddRange(new Control[] { print,close });
   status=new Label {
    Dock=DockStyle.Fill,ForeColor=Theme.Muted,TextAlign=ContentAlignment.MiddleLeft,Padding=new Padding(16,0,8,0)
   };
   footer.Controls.Add(status);
   footer.Controls.Add(actions);
   CancelButton=close;

   sheet=new PreviewSurface { Dock=DockStyle.Fill,BackColor=Theme.Canvas };
   sheet.Paint+=PaintPreview;
   sheet.Resize+=delegate { sheet.Invalidate(); };
   var preview=new Panel { Dock=DockStyle.Fill };
   preview.Controls.Add(sheet);
   preview.Controls.Add(header);
   Controls.Add(preview);
   Controls.Add(settings);
   Controls.Add(footer);

   previous.Click+=delegate { MovePage(-1); };
   next.Click+=delegate { MovePage(1); };
   printer.SelectedIndexChanged+=delegate { LoadPrinter(); };
   foreach(var choice in new[] { paper,orientation,color,margins,pageMode,tray })
    choice.SelectedIndexChanged+=delegate { if(!loading)RefreshPreview(); };
   rangeTimer.Tick+=delegate { rangeTimer.Stop();RefreshPreview(); };
   pageRange.TextChanged+=delegate { rangeTimer.Stop();rangeTimer.Start();print.Enabled=false; };
   copies.ValueChanged+=delegate { collate.Enabled=copies.Value>1; };
   printToFile.CheckedChanged+=delegate { UpdateOutputFields(); };
   browse.Click+=delegate { BrowseOutput(); };
   print.Click+=delegate { PrintSelectedPages(); };
   Shown+=delegate { LoadInstalledPrinters(); };
  }

  static Label Caption(string label) {
   return new Label {
    Text=label,AutoSize=false,Width=254,Height=21,Margin=new Padding(0,9,0,0),ForeColor=Theme.Muted
   };
  }

  static ComboBox NewList(string label,params string[] choices) {
   var list=new ComboBox {
    Width=254,DropDownStyle=ComboBoxStyle.DropDownList,AccessibleName=label,Margin=new Padding(0)
   };
   list.Items.AddRange(choices);
   return list;
  }

  static ComboBox AddList(FlowLayoutPanel panel,string label,params string[] choices) {
   var list=NewList(label,choices);
   panel.Controls.Add(Caption(label));
   panel.Controls.Add(list);
   return list;
  }

  static void AddPair(FlowLayoutPanel panel,string leftLabel,Control left,string rightLabel,Control right) {
   var row=new TableLayoutPanel {
    ColumnCount=2,RowCount=2,Width=254,Height=51,Margin=new Padding(0,9,0,0)
   };
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
   row.RowStyles.Add(new RowStyle(SizeType.Absolute,21));
   row.RowStyles.Add(new RowStyle(SizeType.Percent,100));
   var leftCaption=Caption(leftLabel);
   var rightCaption=Caption(rightLabel);
   leftCaption.Margin=rightCaption.Margin=Padding.Empty;
   leftCaption.Dock=rightCaption.Dock=DockStyle.Fill;
   left.Width=right.Width=118;
   left.Margin=new Padding(0);
   row.Controls.Add(leftCaption,0,0);
   row.Controls.Add(rightCaption,1,0);
   row.Controls.Add(left,0,1);
   row.Controls.Add(right,1,1);
   panel.Controls.Add(row);
  }

  void LoadInstalledPrinters() {
   string selected=job.PrinterSettings.PrinterName;
   foreach(string name in PrinterSettings.InstalledPrinters)printer.Items.Add(name);
   if(printer.Items.Count==0){RefreshPreview();return;}
   int index=printer.Items.IndexOf(selected);
   printer.SelectedIndex=index<0?0:index;
  }

  void LoadPrinter() {
   if(printer.SelectedItem==null)return;
   loading=true;
   try {
    string name=(string)printer.SelectedItem;
    var device=new PrinterSettings { PrinterName=name };
    job.PrinterSettings=device;
    paper.Items.Clear();
    tray.Items.Clear();
    if(device.IsValid) {
     job.DefaultPageSettings=device.DefaultPageSettings;
     var defaultPaper=job.DefaultPageSettings.PaperSize;
     foreach(PaperSize size in device.PaperSizes) {
      int index=paper.Items.Add(size);
      if(size.RawKind==defaultPaper.RawKind&&size.Width==defaultPaper.Width&&size.Height==defaultPaper.Height)
       paper.SelectedIndex=index;
     }
     var defaultTray=job.DefaultPageSettings.PaperSource;
     foreach(PaperSource source in device.PaperSources) {
      int index=tray.Items.Add(source);
      if(source.RawKind==defaultTray.RawKind)tray.SelectedIndex=index;
     }
     if(paper.SelectedIndex<0&&paper.Items.Count>0)paper.SelectedIndex=0;
     if(tray.SelectedIndex<0&&tray.Items.Count>0)tray.SelectedIndex=0;
    }
    paper.Enabled=paper.Items.Count>0;
    tray.Enabled=tray.Items.Count>1;
    color.Enabled=device.IsValid&&device.SupportsColor;
    color.SelectedIndex=color.Enabled&&job.DefaultPageSettings.Color?0:1;
    duplex.Enabled=device.IsValid&&device.CanDuplex;
    duplex.SelectedIndex=duplex.Enabled&&device.Duplex==Duplex.Vertical?1:
     duplex.Enabled&&device.Duplex==Duplex.Horizontal?2:0;
    copies.Maximum=device.IsValid?Math.Max(1,(int)device.MaximumCopies):1;
    copies.Value=Math.Min(copies.Maximum,Math.Max(1,(int)device.Copies));
    copies.Enabled=copies.Maximum>1;
    collate.Enabled=copies.Value>1;
    collate.Checked=device.Collate;
    printToFile.Checked=IsPdfPrinter(name);
    printToFile.Enabled=!printToFile.Checked;
    outputPath.Text="";
    UpdateOutputFields();
   } catch(Exception ex) {
    print.Enabled=false;
    status.Text="Cannot read printer settings. "+ex.Message;
    return;
   } finally {
    loading=false;
   }
   RefreshPreview();
  }

  static bool IsPdfPrinter(string name) {
   return string.Equals(name,"Microsoft Print to PDF",StringComparison.OrdinalIgnoreCase);
  }

  void UpdateOutputFields() {
   outputLabel.Visible=outputRow.Visible=printToFile.Checked;
  }

  void BrowseOutput() {
   bool pdf=IsPdfPrinter(job.PrinterSettings.PrinterName);
   using(var dialog=new SaveFileDialog {
    Filter=pdf?"PDF files|*.pdf":"Printer files|*.prn",DefaultExt=pdf?"pdf":"prn",
    FileName=Path.GetFileNameWithoutExtension(job.DocumentName)+"_printed",
    InitialDirectory=Path.GetDirectoryName(document.Output??document.Input),OverwritePrompt=false
   }) {
    if(dialog.ShowDialog(this)==DialogResult.OK)outputPath.Text=dialog.FileName;
   }
  }

  void ApplyPageSettings() {
   var settings=job.DefaultPageSettings;
   settings.Landscape=orientation.SelectedIndex==1;
   int margin=margins.SelectedIndex==2?0:margins.SelectedIndex==1?50:100;
   settings.Margins=new Margins(margin,margin,margin,margin);
   if(paper.SelectedItem!=null)settings.PaperSize=(PaperSize)paper.SelectedItem;
   if(tray.SelectedItem!=null)settings.PaperSource=(PaperSource)tray.SelectedItem;
   settings.Color=color.SelectedIndex==0;
  }

  int[] SelectedPages() {
   if(pageMode.SelectedIndex==1)return new[] { editorPage };
   if(pageMode.SelectedIndex==2) {
    try { return Document.Ranges(pageRange.Text,document.Pages.Count); }
    catch(Exception) { throw new FormatException("Enter page numbers from 1 to "+document.Pages.Count+", such as 1,3-5."); }
   }
   return Enumerable.Range(0,document.Pages.Count).ToArray();
  }

  void PrintSelectedPages() {
   rangeTimer.Stop();
   RefreshPreview();
   if(!print.Enabled)return;
   try {
    var device=job.PrinterSettings;
    device.Copies=(short)copies.Value;
    device.Collate=collate.Enabled&&collate.Checked;
    if(duplex.Enabled)device.Duplex=duplex.SelectedIndex==1?Duplex.Vertical:
     duplex.SelectedIndex==2?Duplex.Horizontal:Duplex.Simplex;
    device.PrintToFile=printToFile.Checked;
    if(device.PrintToFile) {
     if(string.IsNullOrWhiteSpace(outputPath.Text)) {
      status.Text="Choose an output file.";
      outputPath.Focus();
      return;
     }
     string path=Path.GetFullPath(outputPath.Text.Trim());
     if(File.Exists(path))throw new IOException("Choose a new filename. That file already exists.");
     device.PrintFileName=path;
    }
    UseWaitCursor=true;
    print.Enabled=false;
    status.Text="Printing…";
    PdfPrinting.PrintPages(job,document,pages);
    DialogResult=DialogResult.OK;
   } catch(Exception ex) {
    status.Text=ex.Message;
    print.Enabled=true;
   } finally {
    UseWaitCursor=false;
   }
  }

  void MovePage(int offset) {
   int index=Array.IndexOf(pages,page)+offset;
   if(index<0||index>=pages.Length)return;
   page=pages[index];
   RefreshPreview();
  }

  void RefreshPreview() {
   rangeLabel.Visible=pageRange.Visible=pageMode.SelectedIndex==2;
   if(rendered!=null){rendered.Dispose();rendered=null;}
   print.Enabled=false;
   try {
    pages=SelectedPages();
    if(Array.IndexOf(pages,page)<0)page=pages[0];
    ApplyPageSettings();
    rendered=RenderSheet(document,job,page);
    print.Enabled=job.PrinterSettings.IsValid;
    status.Text=print.Enabled?"":"Select an available printer to print.";
   } catch(Exception ex) {
    pages=new int[0];
    status.Text=ex.Message;
   }
   int position=Array.IndexOf(pages,page);
   previous.Enabled=position>0;
   next.Enabled=position>=0&&position<pages.Length-1;
   pageLabel.Text=position<0?"Preview":pages.Length==document.Pages.Count?
    (page+1)+" / "+pages.Length:"Page "+(page+1)+" ("+(position+1)+" of "+pages.Length+")";
   sheet.Invalidate();
  }

  internal static Bitmap RenderSheet(Document document,PrintDocument job,int index) {
   var settings=job.DefaultPageSettings;
   var bounds=job.PrinterSettings.IsValid?settings.Bounds:
    settings.Landscape?new Rectangle(0,0,1100,850):new Rectangle(0,0,850,1100);
   var margins=settings.Margins;
   var content=new RectangleF(margins.Left,margins.Top,
    bounds.Width-margins.Left-margins.Right,bounds.Height-margins.Top-margins.Bottom);
   if(job.PrinterSettings.IsValid)content=PdfPrinting.PageArea(content,settings);
   float scale=1200f/Math.Max(bounds.Width,bounds.Height);
   var image=new Bitmap((int)Math.Ceiling(bounds.Width*scale),(int)Math.Ceiling(bounds.Height*scale));
   try {
    using(var graphics=Graphics.FromImage(image)) {
     graphics.Clear(Color.White);
     graphics.ScaleTransform(scale,scale);
     PdfPrinting.DrawPage(document,index,graphics,content,!job.PrinterSettings.IsValid||settings.Color);
    }
    return image;
   } catch {
    image.Dispose();
    throw;
   }
  }

  void PaintPreview(object sender,PaintEventArgs e) {
   if(rendered==null||sheet.Width<=48||sheet.Height<=48)return;
   float scale=Math.Min((sheet.Width-48f)/rendered.Width,(sheet.Height-48f)/rendered.Height);
   float width=rendered.Width*scale,height=rendered.Height*scale;
   var bounds=new RectangleF((sheet.Width-width)/2,(sheet.Height-height)/2,width,height);
   using(var shadow=new SolidBrush(Color.FromArgb(30,32,54,66)))
    e.Graphics.FillRectangle(shadow,bounds.X+3,bounds.Y+4,bounds.Width,bounds.Height);
   e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
   e.Graphics.DrawImage(rendered,bounds);
  }

  protected override void Dispose(bool disposing) {
   if(disposing){rangeTimer.Dispose();if(rendered!=null){rendered.Dispose();rendered=null;}}
   base.Dispose(disposing);
  }

  sealed class PreviewSurface : Panel {
   public PreviewSurface(){DoubleBuffered=true;}
  }
 }
}
