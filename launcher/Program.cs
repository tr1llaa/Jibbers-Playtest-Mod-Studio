using System.Drawing;
using System.Windows.Forms;
using System.Text.Json;

namespace PlaytestLauncher;
internal static class Program
{
    [STAThread] static int Main(string[] args) {
        if(args.Length==1 && args[0]=="--probe") { try { _=Release.PublicKey(); _=Steam.Detect().ToArray(); return 0; } catch { return 1; } }
        ApplicationConfiguration.Initialize();
        Application.Run(new LauncherForm()); return 0;
    }
}
internal sealed class LauncherForm : Form
{
    readonly TextBox game=new(){Dock=DockStyle.Fill,ReadOnly=true};
    readonly ComboBox channel=new(){DropDownStyle=ComboBoxStyle.DropDownList,Dock=DockStyle.Fill};
    readonly TextBox player=new(){Dock=DockStyle.Fill,Text="Friend",MaxLength=24};
    readonly Label status=new(){Dock=DockStyle.Fill,AutoSize=false,ForeColor=Color.WhiteSmoke};
    readonly FlowLayoutPanel actions=new(){Dock=DockStyle.Fill,WrapContents=true,AutoScroll=true};
    readonly List<Button> buttons=new();
    bool busy;
    internal LauncherForm() {
        Text="Jibbers Playtest Mod Studio • Launcher 0.1.0";
        MinimumSize=new(680,420); Size=new(760,500); StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(20,25,36); ForeColor=Color.White; Font=new("Segoe UI",11);
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24),ColumnCount=2,RowCount=7};
        grid.ColumnStyles.Add(new(SizeType.Absolute,135)); grid.ColumnStyles.Add(new(SizeType.Percent,100));
        foreach(var h in new[]{65,42,42,42,85,80}) grid.RowStyles.Add(new(SizeType.Absolute,h));
        grid.RowStyles.Add(new(SizeType.Percent,100));
        var heading=new Label{Text="JIBBERS  /  PLAYTEST MOD STUDIO",Font=new("Segoe UI",18,FontStyle.Bold),Dock=DockStyle.Fill};
        grid.Controls.Add(heading,0,0); grid.SetColumnSpan(heading,2);
        grid.Controls.Add(new Label{Text="Steam install",Dock=DockStyle.Fill},0,1);
        var pathBox=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2};
        pathBox.ColumnStyles.Add(new(SizeType.Percent,100)); pathBox.ColumnStyles.Add(new(SizeType.Absolute,90));
        pathBox.Controls.Add(game,0,0); var browse=new Button{Text="Browse",Dock=DockStyle.Fill,ForeColor=Color.Black};
        browse.Click+=(_,_)=>{using var d=new FolderBrowserDialog(); if(d.ShowDialog()==DialogResult.OK){game.Text=d.SelectedPath;RefreshStatus();}};
        pathBox.Controls.Add(browse,1,0); buttons.Add(browse); grid.Controls.Add(pathBox,1,1);
        grid.Controls.Add(new Label{Text="Release channel",Dock=DockStyle.Fill},0,2);
        channel.Items.AddRange(new object[]{"stable","beta"}); channel.SelectedIndex=0; grid.Controls.Add(channel,1,2);
        grid.Controls.Add(new Label{Text="New player name",Dock=DockStyle.Fill},0,3); grid.Controls.Add(player,1,3);
        grid.Controls.Add(actions,0,4); grid.SetColumnSpan(actions,2);
        Add("Install / update / repair",async()=>{
            var root=Root(); var current=Installed(root);
            if(current!=null && current.Channel!=channel.Text &&
                MessageBox.Show("Switch installed channel from "+current.Channel+" to "+channel.Text+"?",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
            await Release.Apply(root,channel.Text,player.Text,CancellationToken.None);
        });
        Add("Play via Steam",()=>{ Steam.Launch(Root()); return Task.CompletedTask; });
        Add("Rollback",()=>Change(t=>t.Rollback(),"Restore the previous installed version?"));
        Add("Uninstall",()=>Change(t=>t.Uninstall(),"Restore the pre-launcher installation? Settings and unrelated mods will be kept."));
        Add("Export diagnostics",Export);
        grid.Controls.Add(status,0,5); grid.SetColumnSpan(status,2);
        var note=new Label{Text="Unofficial Playtest tools • Steam authentication required.\nClose the game before updating. First launch generates interop locally.",Dock=DockStyle.Fill,ForeColor=Color.LightSteelBlue};
        grid.Controls.Add(note,0,6); grid.SetColumnSpan(note,2); Controls.Add(grid);
        FormClosing+=(_,e)=>{if(busy){e.Cancel=true;MessageBox.Show("An operation is in progress.");}};
        Shown+=async(_,_)=>{try{game.Text=Steam.Detect().FirstOrDefault()??"";}catch(Exception){} RefreshStatus(); await AutoUpdate();};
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
    void Add(string text,Func<Task> operation) {
        var b=new Button{Text=text,AutoSize=true,Height=36,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(43,60,86),ForeColor=Color.White};
        buttons.Add(b); actions.Controls.Add(b);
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
            var version=j==null?"Not managed by this launcher (existing beta may be installed)":j.Version+" ("+j.Channel+")";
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
        var data=new {launcher="0.1.0",appId=Steam.AppId,build=Steam.BuildId,channel=channel.Text,
            loader=Release.Anchors.ToDictionary(a=>a,a=>File.Exists(Paths.Safe(root,a))),
            plugins=new[]{"BepInEx/plugins/JibbersPlaytestDemoPort.dll","BepInEx/plugins/JibbersPlaytestSkybox.dll"}.ToDictionary(a=>a,a=>File.Exists(Paths.Safe(root,a))?Paths.Hash(Paths.Safe(root,a)):null),
            interop=File.Exists(Paths.Safe(root,"BepInEx/interop/Assembly-CSharp.dll")),
            os=Environment.OSVersion.VersionString};
        File.WriteAllText(d.FileName,JsonSerializer.Serialize(data,Release.Json)); return Task.CompletedTask;
    }
}