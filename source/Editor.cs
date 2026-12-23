using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
namespace PaperlightNative {
 sealed class Canvas:Control {
  public Editor Owner; public Canvas(){DoubleBuffered=true;SetStyle(ControlStyles.StandardClick|ControlStyles.StandardDoubleClick,true);SetStyle(ControlStyles.Selectable,true);TabStop=true;BackColor=Color.White;}
  protected override void OnPaint(PaintEventArgs e){Owner.PaintPage(e.Graphics);}
  protected override void OnMouseDown(MouseEventArgs e){Focus();Owner.PointerDown(e);}
  protected override void OnMouseMove(MouseEventArgs e){Owner.PointerMove(e);}
  protected override void OnMouseUp(MouseEventArgs e){Owner.PointerUp(e);}
  protected override void OnMouseDoubleClick(MouseEventArgs e){Owner.DoubleClickAt(e);}
  protected override void OnMouseWheel(MouseEventArgs e){if((ModifierKeys&Keys.Control)!=0)Owner.ZoomAt(e.Delta>0?1.15f:1/1.15f,e.Location);else base.OnMouseWheel(e);}
 }
 sealed class Editor:Form {
  internal void Smoke(string path,string dir){
   var timer=System.Diagnostics.Stopwatch.StartNew();Open(path);timer.Stop();
   if(raster==null||raster.Width<20)throw new Exception("Native page render failed.");
   raster.Save(Path.Combine(dir,"native-render.png"));
   tool="Text";PointerDown(new MouseEventArgs(MouseButtons.Left,1,80,120,0));edit.Text="Hello שלום";CommitText();
   if(doc.Pages[0].Marks.Count!=1)throw new Exception("Text insertion failed.");Undo(false);if(doc.Pages[0].Marks.Count!=0)throw new Exception("Text undo failed.");Undo(true);if(doc.Pages[0].Marks.Count!=1)throw new Exception("Text redo failed.");
   tool="Rectangle";PointerDown(new MouseEventArgs(MouseButtons.Left,1,100,170,0));PointerMove(new MouseEventArgs(MouseButtons.Left,0,180,220,0));PointerUp(new MouseEventArgs(MouseButtons.Left,1,180,220,0));
   if(doc.Pages[0].Marks.Count!=2||selected.W<50)throw new Exception("Shape drawing failed.");
   var before=doc.Size(0);doc.Rotate(0,1);LoadPage();if(Math.Abs(doc.Size(0).Width-before.Height)>1)throw new Exception("Rotation failed.");
   fit=false;zoom=2;LayoutPage(true);viewport.AutoScrollPosition=new Point(120,140);
   var anchor=new Point(400,450);var oldClient=viewport.PointToClient(canvas.PointToScreen(anchor));float logicalX=anchor.X/zoom,logicalY=anchor.Y/zoom;
   ZoomAt(1.2f,anchor);var newClient=viewport.PointToClient(canvas.PointToScreen(new Point((int)(logicalX*zoom),(int)(logicalY*zoom))));
   if(Math.Abs(oldClient.X-newClient.X)>2||Math.Abs(oldClient.Y-newClient.Y)>2)throw new Exception("Mouse zoom anchor moved: "+oldClient+" -> "+newClient);Render();
   selected=doc.Pages[0].Marks[0];textStart=textEnd=-1;Copy();Paste();if(doc.Pages[0].Marks.Count!=3)throw new Exception("Element clipboard copy/paste failed.");
   Undo(false);if(doc.Pages[0].Marks.Count!=2)throw new Exception("Paste undo failed.");Undo(true);if(doc.Pages[0].Marks.Count!=3)throw new Exception("Paste redo failed.");
   doc.Export(Path.Combine(dir,"ui-export.pdf"),Enumerable.Range(0,doc.Pages.Count).ToArray());doc.Saved=doc.Snapshot();
   File.WriteAllText(Path.Combine(dir,"ui-passed.txt"),"First page rendered in "+timer.Elapsed.TotalMilliseconds.ToString("F1")+" ms. Text creation/edit, drawing, undo/redo, rotation, zoom and export passed.");
  }
  bool restartingForUpdate;
  Document doc;int current;IntPtr page,textPage,form,formInfo;Bitmap raster;float zoom=1;bool fit=true;
  Panel viewport;Welcome welcome;Canvas canvas;FlowLayoutPanel toolbar,tools,properties;Label status,documentTitle,pageLabel,inspectorTitle;FlowLayoutPanel documentBar;Button saveButton,saveAsButton,printButton,rotateLeftButton,rotateRightButton,pagesButton;ToolTip tips=new ToolTip();ComboBox fontSize,alignment,direction;CheckBox bold,transparent;Button ink,fill;NumericUpDown stroke;
  TextBox edit;Mark selected;string tool="Select",pendingImage="",clipboard="";PointF origin,last;bool dragging,resizing,rotating,drawing,selecting,changed,loading;float rotationStart;int textStart=-1,textEnd=-1;Timer renderTimer;
  public Editor(string path){Text="Paperlight Native";Width=1200;Height=850;MinimumSize=new Size(1050,720);StartPosition=FormStartPosition.CenterScreen;KeyPreview=true;Font=new Font("Segoe UI",9);BackColor=Color.White;ForeColor=Theme.Ink;Icon=new Icon(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Paperlight.ico"));
   toolbar=new FlowLayoutPanel{Width=212,Height=186,Margin=new Padding(0),BackColor=Color.White};
   toolbar.Controls.Add(new Brand{Margin=new Padding(0)});Add(toolbar,"Open",delegate{OpenDialog();});saveButton=Add(toolbar,"Save",delegate{Save(false);});saveAsButton=Add(toolbar,"Save as…",delegate{Save(true);});printButton=Add(toolbar,"Print",Print);
   Add(toolbar,"About",ShowAbout);
   documentTitle=new Label{Text="No PDF open",AutoEllipsis=true,Width=208,Height=27,TextAlign=ContentAlignment.MiddleLeft,ForeColor=Theme.Muted,Margin=new Padding(2,0,0,0)};toolbar.Controls.Add(documentTitle);
   documentBar=new FlowLayoutPanel{Width=212,Height=108,Margin=new Padding(0,0,0,8),BackColor=Color.FromArgb(250,252,252)};
   Add(documentBar,"Undo",delegate{Undo(false);});Add(documentBar,"Redo",delegate{Undo(true);});
   Add(documentBar,"−",delegate{ZoomAt(1/1.2f,new Point(canvas.Width/2,canvas.Height/2));});Add(documentBar,"+",delegate{ZoomAt(1.2f,new Point(canvas.Width/2,canvas.Height/2));});
   documentBar.SetFlowBreak(Add(documentBar,"Fit",delegate{CommitText();fit=true;LayoutPage(true);}),true);
   Add(documentBar,"◀",delegate{Go(current-1);});
   pageLabel=new Label{Text="No document",Width=126,Height=34,TextAlign=ContentAlignment.MiddleCenter,ForeColor=Theme.Muted,Margin=new Padding(1)};documentBar.Controls.Add(pageLabel);
   documentBar.SetFlowBreak(Add(documentBar,"▶",delegate{Go(current+1);}),true);
   rotateLeftButton=Add(documentBar,"Rotate left",delegate{RotatePage(-1);});
   rotateRightButton=Add(documentBar,"Rotate right",delegate{RotatePage(1);});
   pagesButton=Add(documentBar,"Pages…",delegate{PageMenu();});
   tools=new FlowLayoutPanel{Dock=DockStyle.Left,Width=88,FlowDirection=FlowDirection.TopDown,Padding=new Padding(8,14,8,8),WrapContents=false,AutoScroll=true,BackColor=Color.White};
   foreach(string name in new[]{"Select","Text","Check","Line","Rectangle","Ellipse","Image","Signature"}){string n=name;var b=Add(tools,n,delegate{ChooseTool(n);});b.Width=68;}
   properties=new FlowLayoutPanel{Dock=DockStyle.Right,Width=256,FlowDirection=FlowDirection.TopDown,Padding=new Padding(14,9,10,12),WrapContents=false,AutoScroll=true,BackColor=Color.White};
   properties.Controls.Add(toolbar);
   properties.Controls.Add(documentBar);
   inspectorTitle=new Label{Text="Document tools",Font=new Font("Segoe UI",16,FontStyle.Bold),Width=202,Height=38,Margin=new Padding(0,4,0,0)};properties.Controls.Add(inspectorTitle);
   LabelAt("Text size");fontSize=new ComboBox{Width=198,Text="16",FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",10),BackColor=Color.FromArgb(248,250,251)};fontSize.Items.AddRange(new object[]{"8","10","12","14","16","18","24","32","48","72"});properties.Controls.Add(fontSize);
   bold=new CheckBox{Text="Bold text",AutoSize=true,FlatStyle=FlatStyle.Flat,ForeColor=Theme.Ink,Margin=new Padding(3,10,3,3)};properties.Controls.Add(bold);LabelAt("Text direction");direction=Combo(new[]{"English · LTR","Hebrew · RTL"});LabelAt("Alignment");alignment=Combo(new[]{"Left","Center","Right"});
   ink=Add(properties,"Text / outline color",delegate{PickColor(ink);});ink.BackColor=Color.FromArgb(23,46,56);ink.ForeColor=Color.White;fill=Add(properties,"Fill color",delegate{PickColor(fill);});fill.BackColor=Color.FromArgb(184,233,217);
   transparent=new CheckBox{Text="Transparent fill",Checked=true,AutoSize=true,FlatStyle=FlatStyle.Flat,Margin=new Padding(3,7,3,3)};properties.Controls.Add(transparent);LabelAt("Outline width");stroke=new NumericUpDown{Minimum=1,Maximum=20,Value=2,Width=198,BorderStyle=BorderStyle.FixedSingle,Font=new Font("Segoe UI",10)};properties.Controls.Add(stroke);
   Add(properties,"Duplicate",delegate{if(selected==null)return;CommitText();doc.Before();var copy=selected.Copy();copy.X+=15;copy.Y+=15;doc.Pages[current].Marks.Add(copy);selected=copy;textStart=textEnd=-1;canvas.Invalidate();UpdateStatus();});Add(properties,"Delete element",delegate{DeleteMark();});var note=new Label{Text="QUICK TIPS\n\nCtrl + scroll to zoom\nDouble-click to select a word\nEsc to finish typing",ForeColor=Theme.Muted,Font=new Font("Segoe UI",8),AutoSize=false,Width=200,Height=105,Margin=new Padding(0,20,0,0)};properties.Controls.Add(note);
   viewport=new Panel{Dock=DockStyle.Fill,AutoScroll=true,BackColor=Theme.Canvas};canvas=new Canvas{Owner=this,Visible=false,Location=new Point(16,16),Size=new Size(600,780)};viewport.Controls.Add(canvas);welcome=new Welcome{Dock=DockStyle.Fill};welcome.OpenRequested+=delegate{Try(OpenDialog);};viewport.Controls.Add(welcome);welcome.BringToFront();
   viewport.Paint+=delegate(object sender,PaintEventArgs e){if(doc==null)return;var r=canvas.Bounds;for(int n=8;n>=1;n--)using(var shadow=new SolidBrush(Color.FromArgb(3,30,60,70)))e.Graphics.FillRectangle(shadow,r.X-n,r.Y-n+3,r.Width+n*2,r.Height+n*2);};
   status=new Label{Width=208,Height=32,AutoEllipsis=true,ForeColor=Theme.Muted,Font=new Font("Segoe UI",8),Text="PDFs stay on your computer."};
   properties.Controls.Add(status);
   properties.Controls.SetChildIndex(status,2);
   Controls.Add(viewport);Controls.Add(properties);Controls.Add(tools);
   renderTimer=new Timer{Interval=100};renderTimer.Tick+=delegate{renderTimer.Stop();Render();};viewport.Resize+=delegate{if(fit&&doc!=null){CommitText();LayoutPage(false);}};
   fontSize.TextChanged+=delegate{UpdateMarkStyle();};alignment.SelectedIndexChanged+=delegate{UpdateMarkStyle();};direction.SelectedIndexChanged+=delegate{UpdateMarkStyle();};bold.CheckedChanged+=delegate{UpdateMarkStyle();};transparent.CheckedChanged+=delegate{UpdateMarkStyle();};stroke.ValueChanged+=delegate{UpdateMarkStyle();};
   UpdateStatus();
   FormClosing+=delegate(object s,FormClosingEventArgs e){if(!restartingForUpdate&&!MayClose())e.Cancel=true;};FormClosed+=delegate{ClosePage();if(doc!=null)doc.Dispose();};Shown+=delegate{if(!string.IsNullOrEmpty(path))Try(delegate{Open(path);});};
  }
  Button Add(Control parent,string text,Action action){var b=new ModernButton{Text=text,Glyph=text};
   if(parent==tools){b.Tool=true;b.Size=new Size(68,62);b.Margin=new Padding(0,0,0,5);b.Selected=text=="Select";}
   else if(parent==toolbar){b.Size=new Size(102,32);b.Margin=new Padding(1);b.Primary=text=="Save";}
   else if(parent==documentBar){b.Quiet=text!="Pages…";b.Size=new Size(b.Quiet?32:104,34);b.Margin=new Padding(1);}
   else{b.Size=new Size(198,36);b.Margin=new Padding(0,7,0,0);b.Swatch=text.Contains("color");}
   tips.SetToolTip(b,text=="◀"?"Previous page":text=="▶"?"Next page":text=="Fit"?"Fit page":text=="Print"?"Print · Ctrl+P":text=="Save"?"Save · Ctrl+S":text=="Undo"?"Undo · Ctrl+Z":text=="Redo"?"Redo · Ctrl+Shift+Z":text);
   b.Click+=delegate{Try(action);};parent.Controls.Add(b);return b;}

  void LabelAt(string text){properties.Controls.Add(new Label{Text=text,AutoSize=true,ForeColor=Color.FromArgb(84,112,125),Font=new Font("Segoe UI",8,FontStyle.Bold),Margin=new Padding(0,14,0,7)});}
  ComboBox Combo(string[] items){var c=new ComboBox{Width=198,DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",10),BackColor=Color.FromArgb(248,250,251)};c.Items.AddRange(items);c.SelectedIndex=0;properties.Controls.Add(c);return c;}
  void Try(Action a){try{a();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Paperlight",MessageBoxButtons.OK,MessageBoxIcon.Error);}}
  void PickColor(Button button){using(var d=new ColorDialog{Color=button.BackColor,FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK){button.BackColor=d.Color;UpdateMarkStyle();}}
  void UpdateMarkStyle(){if(loading||selected==null||doc==null)return;if(edit==null)doc.Before();ApplyStyle(selected);if(selected.Kind=="Text")Painting.Measure(selected);if(edit!=null)PositionEditor();canvas.Invalidate();UpdateStatus();}
  void ApplyStyle(Mark m){float size;if(float.TryParse(fontSize.Text,out size))m.Font=Math.Max(6,Math.Min(200,size));m.Bold=bold.Checked;m.Rtl=direction.SelectedIndex==1;m.Align=alignment.Text;m.Color=ColorTranslator.ToHtml(ink.BackColor);m.Fill=ColorTranslator.ToHtml(fill.BackColor);m.Transparent=transparent.Checked;m.Stroke=(float)stroke.Value;}
  void ReadStyle(){if(selected==null)return;loading=true;try{fontSize.Text=selected.Font.ToString();bold.Checked=selected.Bold;direction.SelectedIndex=selected.Rtl?1:0;alignment.SelectedItem=selected.Align;ink.BackColor=Painting.ColorOf(selected.Color);fill.BackColor=Painting.ColorOf(selected.Fill);transparent.Checked=selected.Transparent;stroke.Value=(decimal)Math.Max(1,Math.Min(20,selected.Stroke));}finally{loading=false;}}
  void ShowAbout(){
   using(var about=new AboutDialog(Icon)) {
    if(about.ShowDialog(this)!=DialogResult.OK||about.StagedUpdate==null)return;
    try {
     if(!MayClose())return;
     Updater.Start(about.StagedUpdate,doc==null?null:doc.Output??doc.Input);
     restartingForUpdate=true;
     Close();
    } finally {
     if(!restartingForUpdate)Updater.Discard(about.StagedUpdate);
    }
   }
  }
  void OpenDialog(){if(!MayClose())return;using(var d=new OpenFileDialog{Filter="PDF documents|*.pdf"})if(d.ShowDialog(this)==DialogResult.OK)Open(d.FileName);}
  void Open(string path){var next=new Document(path);CommitText();ClosePage();if(doc!=null)doc.Dispose();doc=next;tool="Select";canvas.Cursor=Cursors.Default;welcome.Visible=false;canvas.Visible=true;current=0;selected=null;fit=true;LoadPage();}
  void ClosePage(){if(textPage!=IntPtr.Zero){Pdf.FPDFText_ClosePage(textPage);textPage=IntPtr.Zero;}if(page!=IntPtr.Zero){if(form!=IntPtr.Zero)Pdf.FORM_OnBeforeClosePage(page,form);Pdf.FPDF_ClosePage(page);page=IntPtr.Zero;}if(form!=IntPtr.Zero){Pdf.FPDFDOC_ExitFormFillEnvironment(form);form=IntPtr.Zero;}if(formInfo!=IntPtr.Zero){Marshal.FreeHGlobal(formInfo);formInfo=IntPtr.Zero;}if(raster!=null){raster.Dispose();raster=null;}}
  void LoadPage(){ClosePage();selected=null;textStart=textEnd=-1;if(doc==null)return;current=Math.Max(0,Math.Min(current,doc.Pages.Count-1));var s=doc.Pages[current];var src=doc.Sources[s.Source];form=Pdf.CreateForm(src.Handle,out formInfo);page=Pdf.FPDF_LoadPage(src.Handle,s.Index);if(page==IntPtr.Zero)throw new IOException("Could not load this page.");if(form!=IntPtr.Zero)Pdf.FORM_OnAfterLoadPage(page,form);textPage=Pdf.FPDFText_LoadPage(page);LayoutPage(true);}
  void LayoutPage(bool immediate){if(doc==null)return;var size=doc.Size(current);if(fit)zoom=Math.Max(.1f,Math.Min((viewport.ClientSize.Width-50)/size.Width,(viewport.ClientSize.Height-56)/size.Height));canvas.Size=new Size(Math.Max(1,(int)(size.Width*zoom)),Math.Max(1,(int)(size.Height*zoom)));canvas.Location=new Point(PageLeft()+viewport.AutoScrollPosition.X,24+viewport.AutoScrollPosition.Y);if(immediate)Render();else{renderTimer.Stop();renderTimer.Start();}canvas.Invalidate();viewport.Invalidate();UpdateStatus();}
  int PageLeft(){return Math.Max(24,(viewport.ClientSize.Width-canvas.Width)/2);}
  void Render(){if(page==IntPtr.Zero)return;var next=Pdf.Render(page,doc.Pages[current].Rotation,Math.Min(8192,canvas.Width),Math.Min(8192,canvas.Height),form);if(raster!=null)raster.Dispose();raster=next;canvas.Invalidate();}
  void Go(int index){if(doc==null||index<0||index>=doc.Pages.Count)return;CommitText();current=index;viewport.AutoScrollPosition=Point.Empty;LoadPage();}
  void UpdateStatus(){
   bool hasDocument=doc!=null;
   bool editable=hasDocument&&!doc.ReadOnly;
   saveButton.Enabled=saveAsButton.Enabled=pagesButton.Enabled=properties.Enabled=editable;
   rotateLeftButton.Enabled=rotateRightButton.Enabled=hasDocument;
   printButton.Enabled=hasDocument&&doc.Sources[0].PrintDpi>0;
   foreach(ModernButton b in tools.Controls.OfType<ModernButton>()){
    b.Enabled=editable||(hasDocument&&b.Text=="Select");
    b.Selected=b.Text==tool;
    b.Invalidate();
   }
   if(!hasDocument)return;
   documentTitle.Text=Path.GetFileName(doc.Output??doc.Input)+(doc.ReadOnly?"   •   Read-only":doc.Dirty?"   •   Unsaved changes":"");pageLabel.Text=(current+1)+" / "+doc.Pages.Count+"    ·    "+Math.Round(zoom*100)+"%";inspectorTitle.Text=selected!=null?selected.Kind=="Image"?"Image & signature":selected.Kind+" properties":tool=="Select"?"Document tools":tool+" tool";status.Text="Page "+(current+1)+" / "+doc.Pages.Count+"   ·   "+Math.Round(zoom*100)+"%   ·   "+tool+(doc.ReadOnly?"   ·   Protected PDF · Read-only":doc.Dirty?"   ·   Unsaved changes":"");Text=Path.GetFileName(doc.Output??doc.Input)+(doc.Dirty?" *":"")+" — Paperlight Native";}
  public void ZoomAt(float factor,Point mouse){if(doc==null)return;CommitText();var at=viewport.PointToClient(canvas.PointToScreen(mouse));float px=mouse.X/zoom,py=mouse.Y/zoom;fit=false;zoom=Math.Max(.1f,Math.Min(4,zoom*factor));LayoutPage(false);viewport.AutoScrollPosition=new Point(Math.Max(0,(int)(px*zoom+PageLeft()-at.X)),Math.Max(0,(int)(py*zoom+24-at.Y)));}
  PointF PointOf(Point p){return new PointF(p.X/zoom,p.Y/zoom);}
  static bool CanRotate(Mark mark) {
   return mark!=null&&(mark.Kind=="Image"||mark.Kind=="Rectangle"||mark.Kind=="Ellipse"||mark.Kind=="Line");
  }
  float RotationHandleY(Mark mark) {
   float distance=mark.H/2+24/zoom;
   double angle=mark.Angle*Math.PI/180;
   double x=mark.X+mark.W/2+distance*Math.Sin(angle),y=mark.Y+mark.H/2-distance*Math.Cos(angle);
   float radius=7/zoom;
   return x<radius||y<radius||x>canvas.Width/zoom-radius||y>canvas.Height/zoom-radius?mark.H+24/zoom:-24/zoom;
  }
  public void PaintPage(Graphics g){if(raster!=null)g.DrawImage(raster,new Rectangle(0,0,canvas.Width,canvas.Height));if(doc==null)return;
   if(textStart>=0&&textEnd>=0){using(var b=new SolidBrush(Color.FromArgb(85,30,130,230)))for(int i=Math.Min(textStart,textEnd);i<=Math.Max(textStart,textEnd);i++){double l,r,bottom,t;if(Pdf.FPDFText_GetCharBox(textPage,i,out l,out r,out bottom,out t)==0)continue;int x1,y1,x2,y2;Pdf.FPDF_PageToDevice(page,0,0,canvas.Width,canvas.Height,doc.Pages[current].Rotation,l,t,out x1,out y1);Pdf.FPDF_PageToDevice(page,0,0,canvas.Width,canvas.Height,doc.Pages[current].Rotation,r,bottom,out x2,out y2);g.FillRectangle(b,Math.Min(x1,x2),Math.Min(y1,y2),Math.Max(1,Math.Abs(x2-x1)),Math.Max(1,Math.Abs(y2-y1)));}}
   g.ScaleTransform(zoom,zoom);foreach(var m in doc.Pages[current].Marks)if(edit==null||m!=selected)Painting.Draw(g,m);
   if(selected!=null&&edit==null){var state=g.Save();g.TranslateTransform(selected.X+selected.W/2,selected.Y+selected.H/2);g.RotateTransform(selected.Angle);g.TranslateTransform(-selected.W/2,-selected.H/2);using(var p=new Pen(Color.Teal,1/zoom)){p.DashStyle=DashStyle.Dash;g.DrawRectangle(p,-2,-2,selected.W+4,selected.H+4);}g.FillRectangle(Brushes.Teal,selected.W-4/zoom,selected.H-4/zoom,8/zoom,8/zoom);
    if(CanRotate(selected)) {
     float x=selected.W/2,y=RotationHandleY(selected),radius=6/zoom;
     using(var pen=new Pen(Color.Teal,1/zoom))g.DrawLine(pen,x,y,x,y<0?0:selected.H);
     g.FillEllipse(Brushes.White,x-radius,y-radius,2*radius,2*radius);
     float inset=1/zoom;
     g.FillEllipse(Brushes.Teal,x-radius+inset,y-radius+inset,2*(radius-inset),2*(radius-inset));
    }
    g.Restore(state);
   }
  }
  void ChooseTool(string value){CommitText();if(doc==null||(doc.ReadOnly&&value!="Select"))return;if(value=="Image"){using(var d=new OpenFileDialog{Filter="Images|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff"}){if(d.ShowDialog(this)!=DialogResult.OK)return;using(var img=new Bitmap(d.FileName))pendingImage=Painting.Encode(img);}tool="Image";}
   else if(value=="Signature"){using(var d=new Signatures()){if(d.ShowDialog(this)!=DialogResult.OK)return;pendingImage=d.Chosen;}tool="Image";}else tool=value;selected=null;textStart=textEnd=-1;canvas.Cursor=tool=="Select"?Cursors.Default:Cursors.Cross;canvas.Invalidate();UpdateStatus();}
  int CharAt(Point p,bool nearest){if(textPage==IntPtr.Zero)return -1;double x,y;Pdf.FPDF_DeviceToPage(page,0,0,canvas.Width,canvas.Height,doc.Pages[current].Rotation,p.X,p.Y,out x,out y);int index=Pdf.FPDFText_GetCharIndexAtPos(textPage,x,y,3/zoom,3/zoom);if(index>=0||!nearest)return index;double best=double.MaxValue;int n=Pdf.FPDFText_CountChars(textPage);for(int i=0;i<n;i++){double l,r,b,t;if(Pdf.FPDFText_GetCharBox(textPage,i,out l,out r,out b,out t)==0)continue;double dx=Math.Max(l-x,Math.Max(0,x-r)),dy=Math.Max(b-y,Math.Max(0,y-t)),dist=dx*dx+dy*dy;if(dist<best){best=dist;index=i;}}return index;}
  public void PointerDown(MouseEventArgs e){if(e.Button!=MouseButtons.Left||doc==null)return;CommitText();origin=last=PointOf(e.Location);changed=false;textStart=textEnd=-1;
   if(tool=="Select"&&CanRotate(selected)) {
    var point=selected.Local(origin);
    float dx=point.X-selected.W/2,dy=point.Y-RotationHandleY(selected);
    if(dx*dx+dy*dy<100/(zoom*zoom)) {
     rotating=true;
     rotationStart=selected.Angle;
     canvas.Capture=true;
     return;
    }
   }
   if(tool=="Select"){selected=doc.Pages[current].Marks.LastOrDefault(m=>m.Hit(origin));if(selected!=null){var q=selected.Local(origin);resizing=Math.Abs(q.X-selected.W)<10/zoom&&Math.Abs(q.Y-selected.H)<10/zoom;dragging=!resizing;ReadStyle();}else{textStart=textEnd=CharAt(e.Location,false);selecting=textStart>=0;}}
   else {doc.Before();selected=new Mark{Kind=tool,X=origin.X,Y=origin.Y};ApplyStyle(selected);
    if(tool=="Text"){Painting.Measure(selected);doc.Pages[current].Marks.Add(selected);BeginText();tool="Select";return;}
    if(tool=="Check"){selected.W=selected.H=24;}
    else if(tool=="Image"){selected.Image=pendingImage;var b=Painting.ImageOf(pendingImage);selected.W=Math.Min(180,b.Width);selected.H=selected.W*b.Height/b.Width;}
    else {selected.W=selected.H=1;drawing=true;}
    doc.Pages[current].Marks.Add(selected);if(!drawing)tool="Select";
   }canvas.Capture=true;canvas.Invalidate();UpdateStatus();
  }
  public void PointerMove(MouseEventArgs e){if(doc==null)return;var p=PointOf(e.Location);if(selecting){textEnd=CharAt(e.Location,true);canvas.Invalidate();return;}if(selected==null)return;
   if(rotating) {
    var cx=selected.X+selected.W/2;
    var cy=selected.Y+selected.H/2;
    if(Math.Abs(p.X-cx)+Math.Abs(p.Y-cy)<2/zoom)return;
    if(!changed) {
     if(Math.Abs(p.X-origin.X)+Math.Abs(p.Y-origin.Y)<1/zoom)return;
     doc.Before();
     changed=true;
    }
    double angle=rotationStart+(Math.Atan2(p.Y-cy,p.X-cx)-Math.Atan2(origin.Y-cy,origin.X-cx))*180/Math.PI;
    if((ModifierKeys&Keys.Shift)!=0)angle=Math.Round(angle/15)*15;
    selected.Angle=(float)((angle+720)%360);
    canvas.Invalidate();
    return;
   }
   if(dragging||resizing){if(!changed&&(Math.Abs(p.X-origin.X)+Math.Abs(p.Y-origin.Y)>1)){doc.Before();changed=true;}if(changed){if(dragging){selected.X+=p.X-last.X;selected.Y+=p.Y-last.Y;}else {var q=selected.Local(p);float oldW=selected.W,oldH=selected.H;double angle=selected.Angle*Math.PI/180;float ax=selected.X+oldW/2-(float)(oldW/2*Math.Cos(angle)-oldH/2*Math.Sin(angle)),ay=selected.Y+oldH/2-(float)(oldW/2*Math.Sin(angle)+oldH/2*Math.Cos(angle));selected.W=Math.Max(4,q.X);selected.H=Math.Max(4,q.Y);if(selected.Kind=="Text"){selected.Font*=selected.H/oldH;Painting.Measure(selected);}else if((ModifierKeys&Keys.Shift)!=0||selected.Kind=="Image")selected.H=selected.W*oldH/oldW;selected.X=ax+(float)(selected.W/2*Math.Cos(angle)-selected.H/2*Math.Sin(angle))-selected.W/2;selected.Y=ay+(float)(selected.W/2*Math.Sin(angle)+selected.H/2*Math.Cos(angle))-selected.H/2;}}}
   if(drawing){float dx=p.X-origin.X,dy=p.Y-origin.Y;if((ModifierKeys&Keys.Shift)!=0){if(tool=="Line")dy=0;else dy=Math.Sign(dy==0?1:dy)*Math.Abs(dx);}selected.X=Math.Min(origin.X,origin.X+dx);selected.Y=Math.Min(origin.Y,origin.Y+dy);selected.W=Math.Max(1,Math.Abs(dx));selected.H=Math.Max(tool=="Line"?0:1,Math.Abs(dy));if(tool=="Line")selected.Text=dx*dy<0?"up":"";}
   last=p;canvas.Invalidate();
  }
  public void PointerUp(MouseEventArgs e){if(drawing)tool="Select";dragging=resizing=rotating=drawing=selecting=false;canvas.Capture=false;UpdateStatus();}
  public void DoubleClickAt(MouseEventArgs e){if(doc==null)return;var p=PointOf(e.Location);selected=doc.Pages[current].Marks.LastOrDefault(m=>m.Hit(p));if(selected!=null&&selected.Kind=="Text"){doc.Before();BeginText();return;}int index=CharAt(e.Location,false);if(index<0)return;textStart=textEnd=index;while(textStart>0&&Word(textStart-1))textStart--;while(textEnd+1<Pdf.FPDFText_CountChars(textPage)&&Word(textEnd+1))textEnd++;canvas.Invalidate();}
  bool Word(int i){uint c=Pdf.FPDFText_GetUnicode(textPage,i);return c<=65535&&(char.IsLetterOrDigit((char)c)||c=='_'||c=='\''||c>=0x590&&c<=0x5ff);}
  void BeginText(){edit=new TextBox{BorderStyle=BorderStyle.None,Multiline=true,Text=selected.Text,AcceptsReturn=true,AcceptsTab=false};canvas.Controls.Add(edit);PositionEditor();edit.TextChanged+=delegate{selected.Text=edit.Text;Painting.Measure(selected);PositionEditor();canvas.Invalidate();UpdateStatus();};edit.KeyDown+=delegate(object s,KeyEventArgs e){if(e.KeyCode==Keys.Escape){e.SuppressKeyPress=true;CommitText();canvas.Focus();}};edit.Focus();edit.SelectionStart=edit.TextLength;}
  void PositionEditor(){if(edit==null)return;edit.Location=new Point((int)(selected.X*zoom),(int)(selected.Y*zoom));var old=edit.Font;edit.Font=new Font("Arial",selected.Font*zoom,selected.Bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);if(old!=Font)old.Dispose();edit.ForeColor=Painting.ColorOf(selected.Color);edit.RightToLeft=selected.Rtl?RightToLeft.Yes:RightToLeft.No;edit.TextAlign=selected.Align=="Right"?HorizontalAlignment.Right:selected.Align=="Center"?HorizontalAlignment.Center:HorizontalAlignment.Left;edit.Size=new Size(Math.Max(10,(int)(selected.W*zoom)+5),Math.Max(18,(int)(selected.H*zoom)+3));}
  void CommitText(){if(edit==null)return;selected.Text=edit.Text;edit.Dispose();edit=null;if(string.IsNullOrEmpty(selected.Text))doc.Pages[current].Marks.Remove(selected);canvas.Invalidate();UpdateStatus();}
  void Copy(){if(doc!=null&&doc.ReadOnly)return;if(edit!=null){edit.Copy();return;}if(textStart>=0&&textEnd>=0){int a=Math.Min(textStart,textEnd),count=Math.Abs(textEnd-textStart)+1;var bytes=new byte[(count+1)*2];int n=Pdf.FPDFText_GetText(textPage,a,count,bytes);if(n>1)Clipboard.SetText(Encoding.Unicode.GetString(bytes,0,(n-1)*2));return;}if(selected!=null){clipboard=Json.Write(selected);var data=new DataObject();data.SetData("Paperlight.Element.v1",clipboard);Clipboard.SetDataObject(data,true);}}
  void Paste(){if(edit!=null){edit.Paste();return;}if(doc==null||doc.ReadOnly)return;string value=Clipboard.ContainsData("Paperlight.Element.v1")?Clipboard.GetData("Paperlight.Element.v1") as string:null;if(string.IsNullOrEmpty(value)){if(Clipboard.ContainsText()){doc.Before();selected=new Mark{Text=Clipboard.GetText(),X=35,Y=35};ApplyStyle(selected);Painting.Measure(selected);doc.Pages[current].Marks.Add(selected);textStart=textEnd=-1;canvas.Invalidate();UpdateStatus();}return;}var m=Json.Read<Mark>(value);doc.Before();m.X+=15;m.Y+=15;doc.Pages[current].Marks.Add(m);selected=m;textStart=textEnd=-1;canvas.Invalidate();UpdateStatus();}
  void DeleteMark(){if(doc==null||selected==null)return;CommitText();doc.Before();doc.Pages[current].Marks.Remove(selected);selected=null;canvas.Invalidate();UpdateStatus();}
  void Undo(bool forward){if(doc==null)return;CommitText();if(doc.Undo(forward))LoadPage();}
  bool Save(bool saveAs){CommitText();if(doc==null||doc.ReadOnly)return false;string path=doc.Output??doc.Input;if(saveAs){using(var d=new SaveFileDialog{Filter="PDF documents|*.pdf",DefaultExt="pdf",FileName=Path.GetFileNameWithoutExtension(path)+ (doc.Output==null?"_edited":"")+".pdf",InitialDirectory=Path.GetDirectoryName(path)}){if(d.ShowDialog(this)!=DialogResult.OK)return false;path=d.FileName;}}
   UseWaitCursor=true;try{doc.Export(path,Enumerable.Range(0,doc.Pages.Count).ToArray());doc.Output=path;doc.Saved=doc.Snapshot();UpdateStatus();return true;}finally{UseWaitCursor=false;}}
  bool MayClose(){CommitText();if(doc==null||!doc.Dirty)return true;var answer=MessageBox.Show(this,"Save changes to this PDF?","Paperlight",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question);if(answer==DialogResult.Cancel)return false;if(answer==DialogResult.No)return true;try{return Save(false);}catch(Exception ex){MessageBox.Show(this,ex.Message);return false;}}
  void Print(){
   if(doc==null)return;
   if(doc.Sources[0].PrintDpi==0)throw new IOException("This PDF does not allow printing.");
   CommitText();
   PdfPrinting.ShowDialog(this,doc,current);
  }
  void RotatePage(int direction){
   if(doc==null)return;
   CommitText();
   doc.Rotate(current,direction);
   LoadPage();
  }
  void PageMenu(){if(doc==null||doc.ReadOnly)return;CommitText();var menu=new ContextMenuStrip();menu.Items.Add("Rotate clockwise",null,delegate{Try(delegate{RotatePage(1);});});menu.Items.Add("Rotate counterclockwise",null,delegate{Try(delegate{RotatePage(-1);});});menu.Items.Add("Merge PDF after this page…",null,delegate{Try(delegate{using(var d=new OpenFileDialog{Filter="PDF documents|*.pdf"})if(d.ShowDialog(this)==DialogResult.OK){doc.Merge(d.FileName,current+1);LoadPage();}});});menu.Items.Add("Delete pages…",null,delegate{Try(delegate{string range=Prompt("Delete pages (e.g. 1,3-5)",(current+1).ToString());if(range==null)return;doc.Delete(Document.Ranges(range,doc.Pages.Count));LoadPage();});});menu.Items.Add("Extract / split pages…",null,delegate{Try(delegate{string range=Prompt("Extract pages (e.g. 1,3-5)",(current+1).ToString());if(range==null)return;var indexes=Document.Ranges(range,doc.Pages.Count);using(var d=new SaveFileDialog{Filter="PDF documents|*.pdf",FileName="extracted.pdf"}){if(d.ShowDialog(this)!=DialogResult.OK)return;doc.Export(d.FileName,indexes);}if(indexes.Length<doc.Pages.Count&&MessageBox.Show(this,"Remove the extracted pages from the current document?","Split PDF",MessageBoxButtons.YesNo)==DialogResult.Yes){doc.Delete(indexes);LoadPage();}});});menu.Show(Cursor.Position);}
  string Prompt(string title,string initial){using(var d=new Form{Text=title,Width=400,Height=150,StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){var t=new TextBox{Text=initial,Left=15,Top=20,Width=350};var ok=new Button{Text="OK",Left=285,Top=60,DialogResult=DialogResult.OK};d.Controls.Add(t);d.Controls.Add(ok);d.AcceptButton=ok;return d.ShowDialog(this)==DialogResult.OK?t.Text:null;}}
  protected override bool ProcessCmdKey(ref Message msg,Keys key){
   if(key==(Keys.Control|Keys.P)){Try(Print);return true;}
   if(edit!=null&&key!= (Keys.Control|Keys.S)&&key!=(Keys.Control|Keys.Shift|Keys.S)&&key!=(Keys.Control|Keys.Z)&&key!=(Keys.Control|Keys.Shift|Keys.Z)&&key!=(Keys.Control|Keys.Y))return base.ProcessCmdKey(ref msg,key);Action action=null;
   if(key==(Keys.Control|Keys.O))action=OpenDialog;else if(key==(Keys.Control|Keys.S))action=delegate{Save(false);};else if(key==(Keys.Control|Keys.Shift|Keys.S))action=delegate{Save(true);};else if(key==(Keys.Control|Keys.Z))action=delegate{Undo(false);};else if(key==(Keys.Control|Keys.Shift|Keys.Z)||key==(Keys.Control|Keys.Y))action=delegate{Undo(true);};else if(key==(Keys.Control|Keys.C))action=Copy;else if(key==(Keys.Control|Keys.V))action=Paste;else if(key==Keys.Delete&&canvas.Focused)action=DeleteMark;else if(key==Keys.Escape)action=delegate{CommitText();selected=null;tool="Select";canvas.Invalidate();};if(action!=null){Try(action);return true;}return base.ProcessCmdKey(ref msg,key);}
 }
}
