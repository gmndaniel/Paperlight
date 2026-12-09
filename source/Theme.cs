using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace PaperlightNative {
 static class Theme {
  public static readonly Color Ink=Color.FromArgb(32,54,66),Muted=Color.FromArgb(113,129,138),Accent=Color.FromArgb(8,127,120),Border=Color.FromArgb(224,231,233),Canvas=Color.FromArgb(237,241,243),Tint=Color.FromArgb(226,242,237);
  public static GraphicsPath Round(RectangleF r,float radius){var p=new GraphicsPath();float d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
  public static void Icon(Graphics g,string name,RectangleF r,Color color){var s=g.Save();g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/24,r.Height/24);using(var p=new Pen(color,1.65f)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
   switch(name){
    case "Rotate left":
    case "Rotate right":
     if(name=="Rotate left"){g.TranslateTransform(24,0);g.ScaleTransform(-1,1);}
     g.DrawArc(p,4,4,16,16,30,300);
     g.DrawLines(p,new[]{new PointF(19,3),new PointF(19,8),new PointF(14,8)});
     break;
    case "About":g.DrawEllipse(p,3,3,18,18);g.DrawLine(p,12,11,12,17);g.DrawLine(p,12,7,12,7.6f);break;
    case "Close":g.DrawLine(p,6,6,18,18);g.DrawLine(p,18,6,6,18);break;
    case "Select":g.DrawPolygon(p,new[]{new PointF(5,3),new PointF(19,13),new PointF(12,14),new PointF(9,21)});break;
    case "Text":g.DrawLine(p,4,5,20,5);g.DrawLine(p,12,5,12,20);g.DrawLine(p,8,20,16,20);g.DrawLine(p,4,5,4,8);g.DrawLine(p,20,5,20,8);break;
    case "Check":g.DrawLines(p,new[]{new PointF(4,12),new PointF(10,18),new PointF(21,5)});break;
    case "Line":g.DrawLine(p,4,18,20,6);g.DrawEllipse(p,2,16,3,3);g.DrawEllipse(p,19,4,3,3);break;
    case "Rectangle":g.DrawRectangle(p,3,5,18,14);break;
    case "Ellipse":g.DrawEllipse(p,3,4,18,16);break;
    case "Image":g.DrawRectangle(p,3,3,18,18);g.DrawEllipse(p,6,6,4,4);g.DrawLines(p,new[]{new PointF(4,18),new PointF(10,12),new PointF(14,16),new PointF(18,10),new PointF(21,14)});break;
    case "Signature":g.DrawBezier(p,3,16,17,-3,17,7,8,16);g.DrawBezier(p,8,16,3,23,17,6,16,15);g.DrawBezier(p,16,15,18,21,18,12,22,14);g.DrawLine(p,3,21,21,21);break;
    case "Open":g.DrawLines(p,new[]{new PointF(3,9),new PointF(3,5),new PointF(9,5),new PointF(12,8),new PointF(20,8),new PointF(20,10)});g.DrawPolygon(p,new[]{new PointF(3,10),new PointF(22,10),new PointF(18,20),new PointF(3,20)});break;
    case "Update":
     g.DrawArc(p,4,4,16,16,20,305);
     g.DrawLines(p,new[]{new PointF(20,3),new PointF(20,8),new PointF(15,8)});
     break;
    case "Print":
     g.DrawRectangle(p,7,3,10,5);
     g.DrawLines(p,new[]{new PointF(6,16),new PointF(3,16),new PointF(3,8),new PointF(21,8),new PointF(21,16),new PointF(18,16)});
     g.DrawRectangle(p,6,13,12,8);
     g.DrawLine(p,16,10.5f,18,10.5f);
     break;
    case "Save":g.DrawPolygon(p,new[]{new PointF(4,3),new PointF(18,3),new PointF(21,6),new PointF(21,21),new PointF(3,21),new PointF(3,3)});g.DrawRectangle(p,7,3,9,6);g.DrawRectangle(p,7,14,10,7);break;
    case "Save as…":g.DrawLine(p,12,3,12,15);g.DrawLines(p,new[]{new PointF(7,10),new PointF(12,15),new PointF(17,10)});g.DrawLines(p,new[]{new PointF(4,16),new PointF(4,21),new PointF(20,21),new PointF(20,16)});break;
    case "Undo":g.DrawLines(p,new[]{new PointF(7,4),new PointF(3,9),new PointF(8,13)});g.DrawBezier(p,4,9,24,4,23,22,10,20);break;
    case "Redo":g.TranslateTransform(24,0);g.ScaleTransform(-1,1);g.DrawLines(p,new[]{new PointF(7,4),new PointF(3,9),new PointF(8,13)});g.DrawBezier(p,4,9,24,4,23,22,10,20);break;
    case "◀":g.DrawLines(p,new[]{new PointF(15,5),new PointF(8,12),new PointF(15,19)});break;
    case "▶":g.DrawLines(p,new[]{new PointF(9,5),new PointF(16,12),new PointF(9,19)});break;
    case "−":g.DrawLine(p,5,12,19,12);break;
    case "+":g.DrawLine(p,5,12,19,12);g.DrawLine(p,12,5,12,19);break;
    case "Fit":g.DrawLines(p,new[]{new PointF(9,4),new PointF(4,4),new PointF(4,9)});g.DrawLines(p,new[]{new PointF(15,4),new PointF(20,4),new PointF(20,9)});g.DrawLines(p,new[]{new PointF(4,15),new PointF(4,20),new PointF(9,20)});g.DrawLines(p,new[]{new PointF(15,20),new PointF(20,20),new PointF(20,15)});break;
    case "Pages…":g.DrawRectangle(p,7,3,13,16);g.DrawLines(p,new[]{new PointF(4,7),new PointF(3,7),new PointF(3,22),new PointF(16,22)});break;
    case "Duplicate":g.DrawRectangle(p,8,8,13,13);g.DrawLines(p,new[]{new PointF(5,16),new PointF(3,16),new PointF(3,3),new PointF(16,3),new PointF(16,5)});break;
    case "Delete element":g.DrawLine(p,3,6,21,6);g.DrawLine(p,8,3,16,3);g.DrawLines(p,new[]{new PointF(5,7),new PointF(6,21),new PointF(18,21),new PointF(19,7)});g.DrawLine(p,10,10,10,17);g.DrawLine(p,14,10,14,17);break;
    default:g.DrawEllipse(p,5,5,14,14);break;
   }
  }g.Restore(s);}
 }
 sealed class ModernButton:Button {
  public bool Tool,Primary,Quiet,Selected,Swatch;public string Glyph;bool hover,down;
  public ModernButton(){SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);AutoSize=false;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;BackColor=Color.White;ForeColor=Theme.Ink;Font=new Font("Segoe UI",9);Size=new Size(110,38);Margin=new Padding(4);}
  protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=down=false;Invalidate();base.OnMouseLeave(e);}protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.Clear(Parent==null?Color.White:Parent.BackColor);g.SmoothingMode=SmoothingMode.AntiAlias;var bg=Primary?Theme.Accent:Selected?Theme.Tint:hover?Color.FromArgb(240,246,246):Color.White;if(down)bg=Primary?Color.FromArgb(6,109,103):Theme.Tint;var fg=Primary?Color.White:Selected?Theme.Accent:Text=="Delete element"?Color.FromArgb(183,81,81):Theme.Ink;if(!Enabled)fg=Color.FromArgb(170,184,190);using(var path=Theme.Round(new RectangleF(1,1,Width-3,Height-3),7))using(var b=new SolidBrush(bg)){g.FillPath(b,path);if(!Tool&&!Quiet&&!Primary)using(var p=new Pen(Theme.Border))g.DrawPath(p,path);if(Focused&&ShowFocusCues)using(var p=new Pen(Theme.Accent)){p.DashStyle=DashStyle.Dot;g.DrawPath(p,path);}}
   if(Tool){Theme.Icon(g,Glyph??Text,new RectangleF((Width-23)/2,10,23,23),fg);using(var f=new Font("Segoe UI",8))TextRenderer.DrawText(g,Text,f,new Rectangle(0,39,Width,20),fg,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);}
   else if(Quiet){Theme.Icon(g,Glyph??Text,new RectangleF((Width-19)/2,(Height-19)/2,19,19),fg);}
   else if(Swatch){using(var b=new SolidBrush(BackColor))g.FillEllipse(b,Width-33,(Height-18)/2,18,18);TextRenderer.DrawText(g,Text,Font,new Rectangle(12,0,Width-46,Height),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);}
   else {Theme.Icon(g,Glyph??Text,new RectangleF(12,(Height-18)/2,18,18),fg);TextRenderer.DrawText(g,Text,Font,new Rectangle(38,0,Width-42,Height),fg,TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);}
  }
 }
 sealed class Brand:Control {
  public Brand(){Size=new Size(205,54);Margin=new Padding(4,5,12,0);DoubleBuffered=true;}
  protected override void OnPaint(PaintEventArgs e){var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;using(var p=Theme.Round(new RectangleF(1,5,37,41),9))using(var b=new SolidBrush(Theme.Accent))g.FillPath(b,p);using(var f=new Font("Georgia",25))g.DrawString("P",f,Brushes.White,3,3);using(var b=new SolidBrush(Color.FromArgb(179,237,198)))g.FillEllipse(b,28,35,7,7);using(var f=new Font("Segoe UI",15,FontStyle.Bold))using(var b=new SolidBrush(Theme.Ink))g.DrawString("Paperlight",f,b,49,5);using(var f=new Font("Segoe UI",7))using(var b=new SolidBrush(Theme.Muted))g.DrawString("YOUR PDF, MADE SIMPLE",f,b,51,33);}
 }
 sealed class Welcome:Panel {
  public event EventHandler OpenRequested;
  ModernButton open;
  public Welcome(){DoubleBuffered=true;BackColor=Theme.Canvas;open=new ModernButton{Text="Open a PDF",Glyph="Open",Primary=true,Width=165,Height=44};Controls.Add(open);open.Click+=delegate{if(OpenRequested!=null)OpenRequested(this,EventArgs.Empty);};Resize+=delegate{open.Location=new Point(54,290);Invalidate();};}
  protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
   using(var f=new Font("Segoe UI",9,FontStyle.Bold))using(var b=new SolidBrush(Theme.Accent))g.DrawString("A LITTLE LIGHTER. A LOT SIMPLER.",f,b,54,62);
   using(var f=new Font("Segoe UI",32,FontStyle.Bold))using(var b=new SolidBrush(Theme.Ink))g.DrawString("Make it yours.",f,b,49,102);
   using(var f=new Font("Segoe UI",12))using(var b=new SolidBrush(Theme.Muted))g.DrawString("Add a note. Make your mark. Sign it off.\nEverything you need for the finishing touches.",f,b,new RectangleF(54,174,Math.Max(250,Width-100),90));
   using(var f=new Font("Segoe UI",9))using(var b=new SolidBrush(Theme.Muted))g.DrawString("Private by design   ·   Fast to open   ·   Easy to save",f,b,54,355);
   if(Height>540){var state=g.Save();g.TranslateTransform(Width*.53f,Height>650?510:455);g.RotateTransform(-6);using(var b=new SolidBrush(Color.FromArgb(18,40,70,80)))g.FillRectangle(b,-132,-18,265,170);g.FillRectangle(Brushes.White,-136,-24,265,170);using(var p=new Pen(Theme.Border,4)){g.DrawLine(p,-108,4,90,4);g.DrawLine(p,-108,20,25,20);g.DrawLine(p,-108,36,70,36);}Theme.Icon(g,"Check",new RectangleF(-105,58,25,25),Theme.Accent);using(var f=new Font("Segoe UI",10))using(var b=new SolidBrush(Theme.Ink))g.DrawString("Ready when you are.",f,b,-67,62);Theme.Icon(g,"Signature",new RectangleF(30,93,65,35),Theme.Accent);g.Restore(state);}
  }
 }

}
