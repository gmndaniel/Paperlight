using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace PaperlightNative {
 sealed class AboutDialog : Form {
  public AboutDialog(Icon appIcon) {
   Text = "About Paperlight";
   Icon = appIcon;
   ClientSize = new Size(405, 243);
   AutoScaleMode = AutoScaleMode.Font;
   BackColor = Color.White;
   ForeColor = Theme.Ink;
   Font = new Font("Segoe UI", 10);
   FormBorderStyle = FormBorderStyle.FixedDialog;
   StartPosition = FormStartPosition.CenterParent;
   MaximizeBox = MinimizeBox = ShowInTaskbar = false;

   Controls.Add(new Brand { Location = new Point(23, 18) });
   Controls.Add(new Label {
    Text = "Daniel Gomon", Location = new Point(24, 83),
    Width = 345, Height = 28, Font = new Font("Segoe UI", 12, FontStyle.Bold)
   });
   AddProfile("GitHub  ·  github.com/gmndaniel", "https://github.com/gmndaniel", 119);
   AddProfile("LinkedIn  ·  linkedin.com/in/gmndaniel", "https://www.linkedin.com/in/gmndaniel/", 150);
   var close = new ModernButton {
    Text = "Close", Glyph = "Close", Primary = true,
    Location = new Point(283, 186), DialogResult = DialogResult.OK
   };
   Controls.Add(close);
   AcceptButton = CancelButton = close;
  }

  void AddProfile(string text, string url, int top) {
   var link = new LinkLabel {
    Text = text, AutoSize = true, Location = new Point(24, top),
    LinkColor = Theme.Accent, ActiveLinkColor = Theme.Ink, TabStop = true
   };
   link.Links.Add(0, text.Length, url);
   link.LinkClicked += delegate(object sender, LinkLabelLinkClickedEventArgs e) {
    try {
     Process.Start(new ProcessStartInfo((string)e.Link.LinkData) { UseShellExecute = true });
    } catch (Exception ex) {
     MessageBox.Show(this, ex.Message, "Unable to open link", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
   };
   Controls.Add(link);
  }
 }
}
