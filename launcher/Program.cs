using System.Drawing;
using System.Windows.Forms;
using System.Text.Json;

namespace PlaytestLauncher;
internal static class Program
{
    [STAThread] static int Main(string[] args) {
        if(args.Length==1 && args[0]=="--probe") { try { _=Release.PublicKey(); _=Steam.Detect().ToArray(); return 0; } catch { return 1; } }
        if(args.Length==3 && args[0]=="--verify-bundle"){try{Release.VerifyBundle(args[1],args[2]);return 0;}catch{return 2;}} if(args.Length==2 && args[0]=="--verify-channel"){try{Release.VerifyChannel(args[1],CancellationToken.None).GetAwaiter().GetResult();return 0;}catch{return 2;}} ApplicationConfiguration.Initialize();
        if(args.Length==2 && args[0]=="--preview") { using var form=new LauncherForm(); form.Preview(args[1]); return 0; }
        Application.Run(new LauncherForm()); return 0;
    }
}
internal sealed partial class LauncherForm : Form
{
    readonly TextBox game=new(){Dock=DockStyle.Fill,ReadOnly=true};
    readonly StudioCombo channel=new();
    readonly TextBox player=new(){Dock=DockStyle.Fill,Text="Friend",MaxLength=24};
    readonly Label status=new StudioStatus();

    readonly List<Button> buttons=new();
    bool busy, previewMode;
    internal LauncherForm() {
        Text="Jibbers Playtest Mod Studio • Launcher 0.3.0";
        AutoScaleMode=AutoScaleMode.Dpi; StartPosition=FormStartPosition.CenterScreen;
        ClientSize=new(1120,665); MinimumSize=new(1050,650); MaximizeBox=true;
        BackColor=StudioTheme.C(5,15,25); ForeColor=StudioTheme.Ink; Font=new("Segoe UI",11);
        SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw|ControlStyles.UserPaint,true);
        game.BorderStyle=BorderStyle.None;game.Dock=DockStyle.None;game.AccessibleName="Steam installation path";
        player.BorderStyle=BorderStyle.None;player.Dock=DockStyle.None;player.AccessibleName="New player name";
        channel.Dock=DockStyle.None;channel.AccessibleName="Release channel";
        channel.Items.AddRange(new object[]{"beta","stable"}); channel.SelectedIndex=0;
        pathField=new StudioField(game);channelField=new StudioField(channel);playerField=new StudioField(player);
        Place(pathField,300,136,640,43);Place(channelField,300,190,775,43);Place(playerField,300,244,775,43);
        var browse=new StudioButton("Browse","folder");browse.AccessibleName="Browse Steam installation";
        browse.Click+=(_,_)=>{using var d=new FolderBrowserDialog(); if(d.ShowDialog()==DialogResult.OK){game.Text=d.SelectedPath;RefreshStatus();}};
        buttons.Add(browse);Place(browse,952,136,123,43);
        Add("Install / update / repair",async()=>{
            var root=Root(); var current=Installed(root);
            if(current!=null && current.Channel!=channel.Text &&
                MessageBox.Show("Switch installed channel from "+current.Channel+" to "+channel.Text+"?",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            await Release.Apply(root,channel.Text,player.Text,CancellationToken.None);
        },"download",45,284,true);
        Add("Play via Steam",()=>{ Steam.Launch(Root()); return Task.CompletedTask; },"play",342,188);
        Add("Rollback",()=>Change(t=>t.Rollback(),"Restore the previous installed version?"),"rollback",543,143);
        Add("Uninstall",()=>Change(t=>t.Uninstall(),"Restore the pre-launcher installation? Settings and unrelated mods will be kept."),"trash",699,143);
        Add("Export diagnostics",Export,"file",855,220);
        status.AccessibleName="Launcher status";Place(status,216,408,837,108);
        FormClosing+=(_,e)=>{if(busy){e.Cancel=true;MessageBox.Show("An operation is in progress.");}};
        Shown+=async(_,_)=>{try{game.Text=Steam.Detect().FirstOrDefault()??"";}catch(Exception){} RefreshStatus(); if(!previewMode)await AutoUpdate();};
    }
    internal void Preview(string filename){
        previewMode=true;Show();Application.DoEvents();Refresh();
        using var bitmap=new Bitmap(Width,Height);
        DrawToBitmap(bitmap,new Rectangle(Point.Empty,Size));bitmap.Save(filename,System.Drawing.Imaging.ImageFormat.Png);
        Close();
    }

    string Root()=>Steam.Validate(game.Text);
    async Task AutoUpdate() {
        // Existing managed installations opt into updates on their installed channel.
        // A fresh install always requires an explicit button click.
        if(!Release.PublicKey().Contains("BEGIN PUBLIC KEY"))return;
        try {
            var root=Root(); var j=Installed(root);
            if(j?.Channel is not ("stable" or "beta"))return;
            channel.SelectedItem=j.Channel;
            if(Transactions.UpdatesPaused(root))return;
            Steam.Idle();
            busy=true;foreach(var b in buttons)b.Enabled=false;channel.Enabled=false;player.Enabled=false;
            status.Text="Checking signed "+j.Channel+" updates...";
            await Release.Apply(root,j.Channel,player.Text,CancellationToken.None);
            RefreshStatus();
        } catch(Exception) { RefreshStatus(); status.Text+="\nAutomatic update skipped or unavailable; use repair to retry."; }
        finally {busy=false;foreach(var b in buttons)b.Enabled=true;channel.Enabled=true;player.Enabled=true;}
    }
    void Add(string text,Func<Task> operation,string glyph,int x,int width,bool primary=false) {
        var b=new StudioButton(text,glyph,primary); buttons.Add(b); Place(b,x,316,width,53);
        b.Click+=async(_,_)=>{
            if(busy)return;
            busy=true; foreach(var control in buttons)control.Enabled=false; channel.Enabled=false;player.Enabled=false;
            status.Text="Working: "+text;
            string? error=null;
            try{await operation();}
            catch(Exception ex){error=ex.Message;MessageBox.Show(ex.Message,"Operation failed",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
            finally{busy=false;foreach(var control in buttons)control.Enabled=true;channel.Enabled=true;player.Enabled=true;RefreshStatus();if(error!=null)status.Text="Operation failed. "+error;}
        };
    }
    static Journal? Installed(string root) {
        var current=Paths.Safe(root,".jibbers-playtest-studio/current");
        if(!File.Exists(current))return null;
        var id=File.ReadAllText(current).Trim();
        if(!Guid.TryParseExact(id,"N",out _))throw new InvalidDataException("Invalid transaction pointer.");
        return JsonSerializer.Deserialize<Journal>(File.ReadAllText(Paths.Safe(root,".jibbers-playtest-studio/"+id+"/journal.json")),Release.Json);
    }
    void RefreshStatus() {
        try {
            var root=Root();
            var j=Installed(root);
            var version=j==null?"Existing beta: click Install / update to enable auto-updates":j.Version+" ("+j.Channel+")";
            if(Transactions.UpdatesPaused(root))version+=" • Auto-update paused until explicit update.";
            player.ReadOnly=PlayerConfig.Exists(root);
            if(player.ReadOnly)player.Text="Existing name preserved"; else if(player.Text=="Existing name preserved")player.Text="Friend";
            var configured=Release.PublicKey().Contains("BEGIN PUBLIC KEY");
            status.Text="Steam build verified: "+Steam.BuildId+"\nInstalled: "+version+(configured?"":"\nDevelopment build: release signing not configured.");
        } catch(Exception ex){status.Text="Select a compatible Steam Playtest install. "+ex.Message;}
    }
    Task Change(Action<Transactions> action,string question) {
        if(MessageBox.Show(question,Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return Task.CompletedTask;
        using var tx=new Transactions(Root()); action(tx); return Task.CompletedTask;
    }
    Task Export() {
        using var d=new SaveFileDialog{FileName="JibbersPlaytest-diagnostics.json",Filter="JSON|*.json"};
        if(d.ShowDialog()!=DialogResult.OK)return Task.CompletedTask;
        var root=Root();
        var data=new {launcher="0.3.0",appId=Steam.AppId,build=Steam.BuildId,channel=channel.Text,
            loader=Release.Anchors.ToDictionary(a=>a,a=>File.Exists(Paths.Safe(root,a))),
            plugins=new[]{"BepInEx/plugins/JibbersPlaytestDemoPort.dll","BepInEx/plugins/JibbersPlaytestSkybox.dll"}.ToDictionary(a=>a,a=>File.Exists(Paths.Safe(root,a))?Paths.Hash(Paths.Safe(root,a)):null),
            interop=File.Exists(Paths.Safe(root,"BepInEx/interop/Assembly-CSharp.dll")),
            os=Environment.OSVersion.VersionString};
        File.WriteAllText(d.FileName,JsonSerializer.Serialize(data,Release.Json)); return Task.CompletedTask;
    }
}