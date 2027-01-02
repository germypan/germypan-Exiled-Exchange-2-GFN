using System.Diagnostics;

namespace Gfn;

internal sealed partial class BridgeWindow
{
    readonly System.Windows.Forms.Timer updateTimer=new() { Interval=6*60*60*1000 };
    readonly Button updates=new() { Text="Updates ▾" };
    GitHubUpdate.Pending? preparedUpdate;
    CancellationTokenSource? updateCancel;
    Task? updateTask;
    bool manualUpdate;
    bool requestRestart;
    internal string? RestartTarget { get; private set; }
    string updateState="Not checked yet";
    const string ChannelFile="rolling-updates.json";
    internal static bool RollingEnabled=>LocalData.Load<bool>(ChannelFile);
    internal static bool TrayUpdatesEnabled=>RollingEnabled && Preferences.Load(SettingsPath).AutoUpdate;
    bool rolling=RollingEnabled;

    void InitUpdates()
    {
        if(rolling) updateTimer.Interval=15*60*1000;
        long nextCatalog=Environment.TickCount64+6*60*60*1000;
        updateTimer.Tick+=(_,_)=>{
            CheckRelease(false);
            if(Environment.TickCount64<nextCatalog) return;
            nextCatalog=Environment.TickCount64+6*60*60*1000;
            _=CatalogRefresh.Refresh();
        };
        Shown+=(_,_)=>{
            if(selfTest) return;
            updateTimer.Start();
            _=CatalogRefresh.Refresh();
            CheckRelease(false);
        };
        updates.Click+=(_,_)=>{
            var menu=new ContextMenuStrip{BackColor=Skin.Panel,ForeColor=Skin.Text};
            menu.Items.Add(new ToolStripMenuItem(updateState){Enabled=false});
            var channel=new ToolStripMenuItem("Include tested builds between releases"){
                Checked=rolling,Enabled=updateCancel==null && preparedUpdate==null
            };
            channel.Click+=(_,_)=>{
                if(updateCancel!=null || preparedUpdate!=null) return;
                LocalData.Save(ChannelFile,!rolling);
                if(LocalData.Load<bool>(ChannelFile)==rolling) { notice.Text="Could not save update channel."; return; }
                rolling=!rolling;
                updateTimer.Interval=rolling?15*60*1000:6*60*60*1000;
                updateState=rolling?"Stable + tested builds":"Stable releases only";
                CheckRelease(false);
            };
            menu.Items.Add(channel);
            menu.Items.Add("Check and download now",null,(_,_)=>CheckRelease(true)).Enabled=updateCancel==null && preparedUpdate==null;
            menu.Items.Add(CatalogRefresh.Status+" · Refresh",null,async (_,_)=>{
                await CatalogRefresh.Refresh(true);
                if(!IsDisposed) notice.Text=CatalogRefresh.Status;
            });
            menu.Items.Add("GitHub releases",null,(_,_)=>OpenUpdates());
            if(preparedUpdate!=null)
                menu.Items.Add("Install and restart",null,(_,_)=>{
                    if(closing || preparedUpdate==null) return;
                    requestRestart=true;
                    Close();
                });
            menu.Closed+=(_,_)=>{if(!IsDisposed && IsHandleCreated) BeginInvoke(new Action(menu.Dispose));};
            menu.Show(updates,new Point(0,updates.Height));
        };
    }

    void ChangeUpdates()
    {
        if(preferences.AutoUpdate) { CheckRelease(false); return; }
        if(manualUpdate) return;
        updateCancel?.Cancel();
        if(preparedUpdate!=null)
        {
            GitHubUpdate.Discard(preparedUpdate.FileName);
            preparedUpdate=null;
        }
        updates.Text="Updates ▾";
        updateState="Automatic updates off";
    }

    void CheckRelease(bool manual)
    {
        if(selfTest || closing || updateCancel!=null || preparedUpdate!=null ||
           (!manual && !preferences.AutoUpdate)) return;
        manualUpdate=manual;
        updateCancel=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token);
        updateTask=DownloadUpdate(updateCancel.Token);
    }

    async Task DownloadUpdate(CancellationToken token)
    {
        updateState="Checking GitHub…";
        updates.Text="Checking…";
        try
        {
            string target=Environment.ProcessPath!;
            var current=typeof(Program).Assembly.GetName().Version!;
            var next=await Task.Run(()=>GitHubUpdate.Prepare(target,current,token,rolling),token);
            if(token.IsCancellationRequested)
            {
                if(next!=null) GitHubUpdate.Discard(next.FileName);
                return;
            }
            preparedUpdate=next;
            updateState=next==null ? $"Up to date · {current.ToString(current.Revision>0?4:3)}" : $"v{next.Version} ready · installs on exit";
            updates.Text=next==null ? "Updates ▾" : "Update ready ▾";
            if(manualUpdate || next!=null) notice.Text=updateState;
        }
        catch(Exception ex)
        {
            if(token.IsCancellationRequested) return;
            updates.Text="Updates ▾";
            updateState=ex switch {
                UnauthorizedAccessException=>"Update folder not writable",
                InvalidDataException=>"Release verification failed",
                IOException=>"Could not save update",
                _=>"GitHub unavailable · retry later"
            };
            if(manualUpdate) notice.Text=updateState;
        }
        finally
        {
            updateCancel?.Dispose();
            updateCancel=null;
        }
    }

    async Task FinishUpdates()
    {
        updateTimer.Dispose();
        if(updateTask!=null) await updateTask;
        if(preparedUpdate is not {} next) return;
        try
        {
            var target=Environment.ProcessPath!;
            await Task.Run(()=>GitHubUpdate.Apply(target,next));
            if(requestRestart) RestartTarget=target;
        }
        catch(Exception ex)
        {
            GitHubUpdate.Discard(next.FileName);
            MessageBox.Show($"Update v{next.Version} failed. Check the installation folder.\n{ex.Message}","OrbScope");
        }
    }
}
