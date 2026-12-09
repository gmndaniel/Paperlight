using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PaperlightNative {
 sealed class AboutDialog : Form {
  readonly ModernButton update;
  readonly Label updateStatus;
  bool updating;
  public string StagedUpdate { get; private set; }

  public AboutDialog(Icon appIcon) {
   Text = "About Paperlight";
   Icon = appIcon;
   ClientSize = new Size(405, 308);
   AutoScaleMode = AutoScaleMode.Font;
   BackColor = Color.White;
   ForeColor = Theme.Ink;
   Font = new Font("Segoe UI", 10);
   FormBorderStyle = FormBorderStyle.FixedDialog;
   StartPosition = FormStartPosition.CenterParent;
   MaximizeBox = MinimizeBox = ShowInTaskbar = false;

   Controls.Add(new Brand { Location = new Point(23, 18) });
   Controls.Add(new Label {
    Text = "Version " + Updater.VersionLabel, Location = new Point(24, 77),
    Width = 345, Height = 22, ForeColor = Theme.Muted
   });
   Controls.Add(new Label {
    Text = "Daniel Gomon", Location = new Point(24, 109),
    Width = 345, Height = 28, Font = new Font("Segoe UI", 12, FontStyle.Bold)
   });
   AddProfile("GitHub  ·  github.com/gmndaniel", "https://github.com/gmndaniel", 145);
   AddProfile("LinkedIn  ·  linkedin.com/in/gmndaniel", "https://www.linkedin.com/in/gmndaniel/", 176);
   updateStatus = new Label {
    Location = new Point(24, 209), Width = 360, Height = 38, ForeColor = Theme.Muted
   };
   update = new ModernButton {
    Text = "Update", Glyph = "Update", Primary = true, Location = new Point(24, 254)
   };
   var close = new ModernButton {
    Text = "Close", Glyph = "Close",
    Location = new Point(271, 254), DialogResult = DialogResult.Cancel
   };
   Controls.AddRange(new Control[] { updateStatus, update, close });
   update.Click += async delegate { await CheckForUpdate(); };
   FormClosing += delegate(object sender, FormClosingEventArgs e) { if(updating)e.Cancel=true; };
   AcceptButton = CancelButton = close;
  }

  async Task CheckForUpdate() {
   updating=true;
   update.Enabled=false;
   try {
    updateStatus.Text="Checking GitHub for updates…";
    var release=await Task.Run(()=>Updater.Check());
    if(release==null) {
     updateStatus.Text="Paperlight is up to date.";
     return;
    }
    string version=release.Version.ToString(3);
    updateStatus.Text="Version "+version+" is available.";
    var choice=MessageBox.Show(this,"Install Paperlight "+version+" and restart?",
     "Paperlight update",MessageBoxButtons.YesNo,MessageBoxIcon.Question);
    if(choice!=DialogResult.Yes)return;
    updateStatus.Text="Downloading and verifying version "+version+"…";
    string install=Path.GetDirectoryName(Application.ExecutablePath);
    StagedUpdate=await Task.Run(()=>Updater.Prepare(release,install));
   } catch(Exception ex) {
    updateStatus.Text="Update could not be completed.";
    MessageBox.Show(this,ex.Message,"Paperlight update",MessageBoxButtons.OK,MessageBoxIcon.Error);
   } finally {
    updating=false;
    update.Enabled=true;
   }
   if(StagedUpdate!=null)DialogResult=DialogResult.OK;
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
