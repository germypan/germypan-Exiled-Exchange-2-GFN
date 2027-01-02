using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO.Compression;
using System.Runtime.InteropServices;

namespace Gfn;

sealed class FeedbackPanel : Panel
{
    const string Issues="https://github.com/germypan/germypan-Exiled-Exchange-2-GFN/issues/new";
    readonly ComboBox kind=new() {DropDownStyle=ComboBoxStyle.DropDownList};
    readonly TextBox details=new() {Multiline=true,ScrollBars=ScrollBars.Vertical,MaxLength=12000,
        PlaceholderText="Describe your idea, or what happened and how to reproduce it."};
    readonly Label status=new() {Tag="muted",TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true};
    readonly List<Bitmap> shots=[];
    readonly PictureBox[] tiles=new PictureBox[3];
    readonly Button paste=new(){Text="Paste image"};
    readonly string version;
    internal bool HasDraft=>shots.Count>0 || details.TextLength>0;
    internal FeedbackPanel(string version)
    {
        this.version=version;
        void Add(Control control,int x,int y,int w,int h)
        {
            control.SetBounds(x,y,w,h);
            Controls.Add(control);
        }
        Add(new Label {Text="Reports & suggestions",Tag="gold",TextAlign=ContentAlignment.MiddleLeft,
            Font=new Font("Georgia",12)},0,0,234,32);
        kind.Items.AddRange(["Bug report","Suggestion"]);
        kind.SelectedIndex=0;
        Add(kind,238,3,155,28);
        Add(paste,405,0,127,32);
        var clear=new Button {Text="Clear"};
        Add(clear,540,0,80,32);
        Add(details,0,40,393,77);
        for(int i=0;i<tiles.Length;i++)
        {
            var tile=tiles[i]=new PictureBox {SizeMode=PictureBoxSizeMode.Zoom,BorderStyle=BorderStyle.FixedSingle,
                AccessibleName=$"Screenshot {i+1}",Cursor=Cursors.Hand};
            int index=i;
            tile.Click+=(_,_)=>{ if(index<shots.Count) Review(index); else PasteImage(); };
            tile.Paint+=(_,e)=>{
                if(tile.Image==null) TextRenderer.DrawText(e.Graphics,"+",Font,tile.ClientRectangle,Skin.Muted,
                    TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            };
            Add(tile,405+index*74,40,67,77);
        }
        Add(status,0,123,340,36);
        var save=new Button {Text="Save ZIP"};
        var github=new Button {Text="Open GitHub",Tag=true};
        Add(save,345,124,112,34);
        Add(github,465,124,155,34);
        paste.Click+=(_,_)=>PasteImage();
        clear.Click+=(_,_)=>{
            if(!HasDraft || MessageBox.Show(this,"Discard the text and all screenshots?","OrbScope",
                MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) return;
            details.Clear();
            ClearImages();
            RefreshTiles();
        };
        save.Click+=(_,_)=>SaveDraft();
        github.Click+=(_,_)=>OpenIssue();
        RefreshTiles();
    }

    void RefreshTiles()
    {
        for(int i=0;i<tiles.Length;i++) tiles[i].Image=i<shots.Count?shots[i]:null;
        paste.Enabled=shots.Count<tiles.Length;
        status.Text=shots.Count==0?"Ctrl+V to paste screenshots · up to 3":$"{shots.Count}/3 · Click an image to view, copy or remove";
    }

    protected override bool ProcessCmdKey(ref Message msg,Keys keyData)
    {
        if(keyData==(Keys.Control|Keys.V))
        {
            try { if(Clipboard.ContainsImage()){ PasteImage(); return true; } }
            catch(ExternalException){ status.Text="Clipboard busy. Try again."; return true; }
        }
        return base.ProcessCmdKey(ref msg,keyData);
    }

    void PasteImage()
    {
        if(shots.Count>=tiles.Length){status.Text="Remove an image before adding another.";return;}
        try
        {
            using var image=Clipboard.GetImage();
            if(image==null){status.Text="Copy a screenshot first.";return;}
            if((long)image.Width*image.Height>20000000){status.Text="Image too large. Crop it and try again.";return;}
            shots.Add(new Bitmap(image));
            RefreshTiles();
        }
        catch(Exception e) when(e is ExternalException or ArgumentException or OutOfMemoryException)
        { status.Text="Cannot paste this image. Try copying it again."; }
    }

    void Review(int index)
    {
        using var dialog=new Form {Text=$"Screenshot {index+1}",StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(780,480),Font=Font,MinimizeBox=false};
        var image=new PictureBox {Image=shots[index],Dock=DockStyle.Fill,SizeMode=PictureBoxSizeMode.Zoom};
        var actions=new FlowLayoutPanel {Dock=DockStyle.Bottom,Height=46};
        var copy=new Button {Text="Copy for GitHub",Width=175,Height=35,Tag=true};
        var remove=new Button {Text="Remove",Width=110,Height=35};
        actions.Controls.AddRange([copy,remove]);
        dialog.Controls.AddRange([image,actions]);
        copy.Click+=(_,_)=>{
            try { Clipboard.SetImage(shots[index]);status.Text="Copied. Paste into the GitHub issue with Ctrl+V.";dialog.Close(); }
            catch(ExternalException){copy.Text="Busy · retry";}
        };
        remove.Click+=(_,_)=>dialog.DialogResult=DialogResult.OK;
        Skin.Apply(dialog);
        if(dialog.ShowDialog(this)==DialogResult.OK)
        {
            image.Image=null;
            var removed=shots[index]; shots.RemoveAt(index); RefreshTiles(); removed.Dispose();
        }
    }

    string Report=>$"OrbScope {version} · {kind.Text}\r\n\r\n{details.Text.Trim()}";
    bool Valid()
    {
        if(!string.IsNullOrWhiteSpace(details.Text)) return true;
        status.Text="Write a description first.";details.Focus();return false;
    }

    void OpenIssue()
    {
        if(!Valid()) return;
        if(MessageBox.Show(this,"GitHub issues are public. Check your text and images for private information.\n\n"+
            "Copy the report text to the clipboard and open GitHub? Paste it with Ctrl+V. Click each screenshot here to copy it separately. You decide when to submit.",
            "OrbScope · GitHub",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK) return;
        try
        {
            Clipboard.SetText(Report);
            Process.Start(new ProcessStartInfo(Issues){UseShellExecute=true})?.Dispose();
            status.Text="Text copied. Paste into GitHub with Ctrl+V.";
        }
        catch(Exception e) when(e is ExternalException or InvalidOperationException)
        { status.Text="Could not open GitHub or copy. Try Save ZIP."; }
    }

    internal static void WriteZip(Stream stream,string text,IReadOnlyList<Bitmap> images)
    {
        using var zip=new ZipArchive(stream,ZipArchiveMode.Create,true);
        using(var writer=new StreamWriter(zip.CreateEntry("report.txt").Open())) writer.Write(text);
        for(int i=0;i<images.Count;i++)
        {
            using var output=zip.CreateEntry($"screenshot-{i+1}.png",CompressionLevel.NoCompression).Open();
            images[i].Save(output,ImageFormat.Png);
        }
    }
    void SaveDraft()
    {
        if(!Valid()) return;
        using var dialog=new SaveFileDialog {Filter="ZIP archive|*.zip",FileName=$"OrbScope-feedback-{DateTime.Now:yyyyMMdd-HHmmss}.zip"};
        if(dialog.ShowDialog(this)!=DialogResult.OK) return;
        try
        {
            using var output=dialog.OpenFile();
            WriteZip(output,Report,shots);
            status.Text="Saved locally. Nothing was sent.";
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ExternalException)
        { status.Text="Cannot save. Try another location."; }
    }
    internal bool ConfirmDiscard()=>!HasDraft || MessageBox.Show(this,
        "Close OrbScope and discard the current report? Choose No to keep editing or save a ZIP.",
        "Reports & suggestions",MessageBoxButtons.YesNo,MessageBoxIcon.Question,
        MessageBoxDefaultButton.Button2)==DialogResult.Yes;
    void ClearImages(){foreach(var image in shots) image.Dispose();shots.Clear();}
    protected override void Dispose(bool disposing)
    {
        if(disposing) ClearImages();
        base.Dispose(disposing);
    }
}
