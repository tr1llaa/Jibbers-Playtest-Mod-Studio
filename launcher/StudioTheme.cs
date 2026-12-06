using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace PlaytestLauncher;

internal static class StudioTheme
{
    internal static readonly Color Ink=Color.FromArgb(231,244,251), Muted=Color.FromArgb(167,202,221), Cyan=Color.FromArgb(36,219,250);
    internal static Color C(int r,int g,int b)=>Color.FromArgb(r,g,b);
    internal static GraphicsPath Round(RectangleF r,float radius) {
        var p=new GraphicsPath(); float d=Math.Min(radius*2,Math.Min(r.Width,r.Height));
        p.AddArc(r.X,r.Y,d,d,180,90); p.AddArc(r.Right-d,r.Y,d,d,270,90);
        p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90); p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    internal static void Panel(Graphics g,RectangleF r,float radius,Color top,Color bottom,Color edge) {
        using var path=Round(r,radius); using var fill=new LinearGradientBrush(r,top,bottom,LinearGradientMode.Vertical);
        using var pen=new Pen(edge,1);g.FillPath(fill,path);g.DrawPath(pen,path);
    }
    internal static void Text(Graphics g,string value,float x,float y,float size,Color color,FontStyle style=FontStyle.Regular) {
        using var f=new Font("Segoe UI",size,style,GraphicsUnit.Pixel);using var b=new SolidBrush(color);
        g.DrawString(value,f,b,x,y,StringFormat.GenericTypographic);
    }
    internal static void Glyph(Graphics g,string id,RectangleF r,Color color,float thickness=1.8f) {
        var saved=g.Save();g.TranslateTransform(r.X,r.Y);g.ScaleTransform(r.Width/24,r.Height/24);
        using var pen=new Pen(color,thickness){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round};
        void L(params PointF[] a)=>g.DrawLines(pen,a);
        PointF P(float x,float y)=>new(x,y);
        switch(id){
            case "download": L(P(12,2),P(12,15));L(P(7,10),P(12,15),P(17,10));L(P(3,15),P(3,21),P(21,21),P(21,15));break;
            case "play":L(P(5,3),P(21,12),P(5,21),P(5,3));break;
            case "rollback":g.DrawArc(pen,4,4,16,16,225,300);L(P(3,3),P(3,10),P(10,10));break;
            case "trash":L(P(3,6),P(21,6));L(P(7,6),P(8,21),P(16,21),P(17,6));L(P(9,6),P(9,3),P(15,3),P(15,6));L(P(11,10),P(11,17));L(P(14,10),P(14,17));break;
            case "file":L(P(5,2),P(14,2),P(20,8),P(20,22),P(5,22),P(5,2));L(P(14,2),P(14,8),P(20,8));L(P(8,12),P(17,12));L(P(8,16),P(17,16));break;
            case "folder":L(P(2,5),P(10,5),P(13,8),P(22,8),P(22,20),P(2,20),P(2,5));break;
            case "user":g.DrawEllipse(pen,8,2,8,8);g.DrawArc(pen,3,12,18,15,180,180);L(P(3,20),P(21,20));break;
            case "layers":L(P(2,7),P(12,2),P(22,7),P(12,12),P(2,7));L(P(2,12),P(12,17),P(22,12));L(P(2,17),P(12,22),P(22,17));break;
            case "steam":g.DrawEllipse(pen,2,2,20,20);g.DrawEllipse(pen,13,5,6,6);g.DrawEllipse(pen,4,13,6,6);L(P(8,14),P(14,8));L(P(9,18),P(18,11));break;
            case "shield":L(P(12,2),P(21,6),P(20,15),P(16,20),P(12,23),P(8,20),P(4,15),P(3,6),P(12,2));L(P(8,12),P(11,15),P(16,9));break;
            case "check":L(P(5,12),P(10,17),P(19,7));break;
            case "warning":L(P(12,3),P(22,21),P(2,21),P(12,3));L(P(12,9),P(12,14));L(P(12,17),P(12,17.3f));break;
            case "chevron":L(P(6,9),P(12,15),P(18,9));break;
        }
        g.Restore(saved);
    }
}
internal sealed class StudioButton : Button
{
    readonly string glyph; readonly bool primary; bool hover,down;
    internal StudioButton(string text,string glyph,bool primary=false){
        Text=text;this.glyph=glyph;this.primary=primary;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;
        ForeColor=StudioTheme.Ink;Font=new Font("Segoe UI Semibold",12,FontStyle.Regular);
    }
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=down=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){down=true;Invalidate();base.OnMouseDown(e);}
    protected override void OnMouseUp(MouseEventArgs e){down=false;Invalidate();base.OnMouseUp(e);}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        var rect=new RectangleF(1,1,Width-2,Height-2);
        var top=primary?StudioTheme.C(0,190,229):StudioTheme.C(29,54,75);
        var bottom=primary?StudioTheme.C(0,98,181):StudioTheme.C(13,30,47);
        if(hover){top=ControlPaint.Light(top,.22f);bottom=ControlPaint.Light(bottom,.13f);}
        if(down){top=ControlPaint.Dark(top,.18f);bottom=ControlPaint.Dark(bottom,.15f);}
        if(!Enabled){top=StudioTheme.C(28,43,55);bottom=StudioTheme.C(19,32,43);}
        var edge=primary||Focused?StudioTheme.Cyan:StudioTheme.C(66,108,142);
        StudioTheme.Panel(g,rect,9,top,bottom,edge);
        var iconColor=Enabled?StudioTheme.C(192,237,252):StudioTheme.C(104,126,139);
        var textColor=Enabled?Color.White:StudioTheme.C(132,153,164);
        float icon=Math.Min(24,Height*.48f);var size=TextRenderer.MeasureText(Text,Font,Size.Empty,TextFormatFlags.NoPadding);
        float left=Math.Max(8,(Width-(icon+9+size.Width))/2);
        StudioTheme.Glyph(g,glyph,new RectangleF(left,(Height-icon)/2,icon,icon),iconColor);
        TextRenderer.DrawText(g,Text,Font,new Rectangle((int)(left+icon+9),0,Math.Max(1,Width-(int)(left+icon+12)),Height),textColor,
            TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
        if(Focused&&ShowFocusCues){using var p=new Pen(Color.FromArgb(180,StudioTheme.Cyan)){DashStyle=DashStyle.Dot};using var path=StudioTheme.Round(new RectangleF(4,4,Width-8,Height-8),6);g.DrawPath(p,path);}
    }
}
internal sealed class StudioField : Panel
{
    internal StudioField(Control child) {
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
        BackColor=Color.Transparent;Controls.Add(child);child.GotFocus+=(_,_)=>Invalidate();child.LostFocus+=(_,_)=>Invalidate();
        child.BackColor=StudioTheme.C(25,46,64);child.ForeColor=StudioTheme.Ink;child.Font=new Font("Segoe UI",12);
    }
    protected override void OnLayout(LayoutEventArgs e){
        base.OnLayout(e);if(Controls.Count==0)return;var c=Controls[0];
        c.SetBounds(12,Math.Max(4,(Height-c.PreferredSize.Height)/2),Math.Max(1,Width-24),c.PreferredSize.Height);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        StudioTheme.Panel(g,new RectangleF(1,1,Width-2,Height-2),8,StudioTheme.C(25,46,64),StudioTheme.C(25,46,64),ContainsFocus?StudioTheme.Cyan:StudioTheme.C(64,103,136));
    }
}
internal sealed class StudioStatus : Label
{
    internal StudioStatus(){AutoSize=false;BackColor=Color.Transparent;ForeColor=StudioTheme.Ink;SetStyle(ControlStyles.UserPaint|ControlStyles.SupportsTransparentBackColor|ControlStyles.OptimizedDoubleBuffer,true);}
    protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();Parent?.Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        float y=5;using var bold=new Font("Segoe UI Semibold",13);using var normal=new Font("Segoe UI",12);
        foreach(var line in Text.Split('\n')){
            int colon=line.IndexOf(':');
            if(colon>=0&&line.Length<150){
                var prefix=line[..(colon+1)];var rest=line[(colon+1)..].TrimStart();
                int w=TextRenderer.MeasureText(prefix,bold,Size.Empty,TextFormatFlags.NoPadding).Width+8;
                TextRenderer.DrawText(g,prefix,bold,new Point(0,(int)y),StudioTheme.Ink,TextFormatFlags.NoPadding);
                var color=prefix.StartsWith("Steam build")?StudioTheme.Cyan:prefix.StartsWith("Development")?StudioTheme.C(255,206,125):StudioTheme.Muted;
                var h=TextRenderer.MeasureText(rest,normal,new Size(Math.Max(1,Width-w),Height),TextFormatFlags.WordBreak|TextFormatFlags.NoPadding).Height;
                TextRenderer.DrawText(g,rest,normal,new Rectangle(w,(int)y,Math.Max(1,Width-w),Math.Max(1,Height-(int)y)),color,TextFormatFlags.WordBreak|TextFormatFlags.NoPadding);
                y+=Math.Max(26,h+5);
            }else{
                var h=TextRenderer.MeasureText(line,normal,new Size(Width,Height),TextFormatFlags.WordBreak|TextFormatFlags.NoPadding).Height;
                TextRenderer.DrawText(g,line,normal,new Rectangle(0,(int)y,Width,Math.Max(1,Height-(int)y)),StudioTheme.Ink,TextFormatFlags.WordBreak|TextFormatFlags.NoPadding);
                y+=h+5;
            }
        }
    }
}
internal sealed class StudioCombo : Control
{
    readonly ContextMenuStrip menu=new(){BackColor=StudioTheme.C(19,40,57),ForeColor=StudioTheme.Ink,ShowImageMargin=false,ShowCheckMargin=false,Renderer=new StudioMenuRenderer()};
    internal List<object> Items {get;}=new();
    int selected=-1;bool hover;
    internal StudioCombo(){
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.Selectable,true);
        TabStop=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.ComboBox;
    }
    internal int SelectedIndex{
        get=>selected;
        set{if(value<0||value>=Items.Count)return;selected=value;Text=Items[value].ToString()??"";Invalidate();}
    }
    internal object? SelectedItem{get=>selected<0?null:Items[selected];set{int i=Items.IndexOf(value!);if(i>=0)SelectedIndex=i;}}
    public override Size GetPreferredSize(Size proposedSize)=>new(180,31);
    void OpenMenu(){
        if(!Enabled)return;
        menu.Items.Clear();
        for(int i=0;i<Items.Count;i++){int index=i;var item=new ToolStripMenuItem(Items[i].ToString()){ForeColor=StudioTheme.Ink};item.Click+=(_,_)=>SelectedIndex=index;menu.Items.Add(item);}
        menu.MinimumSize=new Size(Width,0);menu.Show(this,new Point(0,Height));
    }
    protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseClick(MouseEventArgs e){base.OnMouseClick(e);if(e.Button==MouseButtons.Left){Focus();OpenMenu();}}
    protected override bool IsInputKey(Keys keyData)=>(keyData&Keys.KeyCode) is Keys.Up or Keys.Down || base.IsInputKey(keyData);
    protected override void OnKeyDown(KeyEventArgs e){
        if(e.KeyCode is Keys.Space or Keys.Enter or Keys.F4 || (e.Alt&&e.KeyCode==Keys.Down)){OpenMenu();e.Handled=true;e.SuppressKeyPress=true;}
        else if(e.KeyCode==Keys.Up||e.KeyCode==Keys.Down){SelectedIndex=Math.Clamp(selected+(e.KeyCode==Keys.Up?-1:1),0,Items.Count-1);e.Handled=true;}
        base.OnKeyDown(e);
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    protected override void OnEnabledChanged(EventArgs e){base.OnEnabledChanged(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(StudioTheme.C(25,46,64));g.SmoothingMode=SmoothingMode.AntiAlias;
        TextRenderer.DrawText(g,Text,Font,new Rectangle(0,0,Math.Max(1,Width-32),Height),Enabled?StudioTheme.Ink:StudioTheme.Muted,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPadding);
        StudioTheme.Glyph(g,"chevron",new RectangleF(Width-25,(Height-20)/2,20,20),hover||Focused?Color.White:StudioTheme.Cyan,2.2f);
    }
    protected override void Dispose(bool disposing){if(disposing)menu.Dispose();base.Dispose(disposing);}
}
internal sealed class StudioMenuRenderer : ToolStripProfessionalRenderer
{
    internal StudioMenuRenderer():base(new StudioMenuColors()){RoundedEdges=false;}
}
internal sealed class StudioMenuColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground=>StudioTheme.C(19,40,57);
    public override Color MenuItemSelected=>StudioTheme.C(25,81,106);
    public override Color MenuItemSelectedGradientBegin=>MenuItemSelected;
    public override Color MenuItemSelectedGradientEnd=>MenuItemSelected;
    public override Color MenuItemBorder=>StudioTheme.Cyan;
    public override Color MenuBorder=>StudioTheme.C(64,103,136);
}

internal sealed partial class LauncherForm
{
    const float DesignW=1120,DesignH=665;
    readonly List<(Control control,RectangleF bounds)> placements=new();
    StudioField? pathField,channelField,playerField;
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);try{int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,4);}catch{}
    }
    void Place(Control c,float x,float y,float w,float h){Controls.Add(c);placements.Add((c,new(x,y,w,h)));LayoutStudio();}
    void LayoutStudio(){
        float sx=ClientSize.Width/DesignW,sy=ClientSize.Height/DesignH;
        foreach(var (c,r) in placements)c.Bounds=new Rectangle((int)Math.Round(r.X*sx),(int)Math.Round(r.Y*sy),(int)Math.Round(r.Width*sx),(int)Math.Round(r.Height*sy));
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);if(placements!=null)LayoutStudio();Invalidate();}
    protected override void OnPaintBackground(PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.Clear(StudioTheme.C(5,15,25));if(ClientSize.Width<1||ClientSize.Height<1)return;
        var save=g.Save();g.ScaleTransform(ClientSize.Width/DesignW,ClientSize.Height/DesignH);
        using(var bg=new LinearGradientBrush(new RectangleF(0,0,DesignW,DesignH),StudioTheme.C(5,13,22),StudioTheme.C(8,28,44),LinearGradientMode.ForwardDiagonal))g.FillRectangle(bg,0,0,DesignW,DesignH);
        // Angular cyan-lit ribbon, drawn as vectors so the header scales cleanly.
        for(int i=0;i<5;i++){
            using var b=new SolidBrush(Color.FromArgb(14+i*6,0,122+i*14,219));
            float x=860+i*53;g.FillPolygon(b,new PointF[]{new(x,0),new(x+67,0),new(x-78,125),new(x-145,125)});
        }
        using(var p=new Pen(Color.FromArgb(110,StudioTheme.Cyan),1.6f))g.DrawLine(p,1018,0,884,123);
        using(var b=new SolidBrush(Color.FromArgb(32,StudioTheme.Cyan)))for(int x=780;x<1100;x+=6)for(int y=8;y<100;y+=6)g.FillEllipse(b,x,y,1,1);
        // Original vector lettermark with orbital swoosh.
        using(var p=new Pen(StudioTheme.C(0,154,226),6)){var st=g.Save();g.TranslateTransform(98,61);g.RotateTransform(-19);g.DrawArc(p,-53,-24,106,48,18,307);g.Restore(st);}
        StudioTheme.Text(g,"J",70,5,83,StudioTheme.Ink,FontStyle.Bold|FontStyle.Italic);
        using(var p=new Pen(StudioTheme.Cyan,1.5f))g.DrawLine(p,187,27,168,91);
        StudioTheme.Text(g,"JIBBERS /",206,34,43,StudioTheme.Ink,FontStyle.Bold|FontStyle.Italic);
        StudioTheme.Text(g,"PLAYTEST MOD STUDIO",431,34,43,StudioTheme.Cyan,FontStyle.Bold|FontStyle.Italic);
        StudioTheme.Panel(g,new RectangleF(22,111,1076,528),18,StudioTheme.C(10,30,46),StudioTheme.C(7,20,32),StudioTheme.C(24,103,157));
        using(var line=new LinearGradientBrush(new RectangleF(38,110,1044,2),StudioTheme.C(15,75,116),StudioTheme.Cyan,LinearGradientMode.Horizontal))g.FillRectangle(line,38,111,1044,1.5f);
        string[] labels={"Steam install","Release channel","New player name"};string[] icons={"steam","layers","user"};
        for(int i=0;i<3;i++){
            float y=138+i*54;StudioTheme.Glyph(g,icons[i],new RectangleF(59,y+6,26,26),StudioTheme.C(139,215,250));
            StudioTheme.Text(g,labels[i],104,y+8,20,StudioTheme.Ink,FontStyle.Bold);
        }
        var sr=new RectangleF(45,394,1030,132);
        StudioTheme.Panel(g,sr,15,StudioTheme.C(16,43,64),StudioTheme.C(6,25,40),StudioTheme.C(23,119,168));
        using(var clip=StudioTheme.Round(sr,15)){
            var st=g.Save();g.SetClip(clip);
            for(int i=0;i<3;i++){using var b=new SolidBrush(Color.FromArgb(22+i*9,0,174,236));float x=1045+i*12;g.FillPolygon(b,new PointF[]{new(x,394),new(x+17,394),new(x-75,526),new(x-92,526)});}
            g.Restore(st);
        }
        bool verified=status.Text.StartsWith("Steam build verified",StringComparison.Ordinal);
        var signal=verified?StudioTheme.C(63,239,207):StudioTheme.C(255,191,103);
        for(int i=12;i>=1;i--){using var glow=new Pen(Color.FromArgb(4,signal),i*3);g.DrawEllipse(glow,100,431,55,55);}
        using(var p=new Pen(signal,3))g.DrawEllipse(p,100,431,55,55);
        StudioTheme.Glyph(g,verified?"check":"warning",new RectangleF(112,442,32,32),signal,2.3f);
        using(var p=new Pen(StudioTheme.C(57,151,194),1))g.DrawLine(p,185,413,185,506);
        using(var p=new Pen(StudioTheme.C(37,77,104),1))g.DrawLine(p,46,552,1074,552);
        StudioTheme.Glyph(g,"shield",new RectangleF(61,573,30,30),StudioTheme.C(139,215,250));
        using(var p=new Pen(StudioTheme.C(72,148,183),1))g.DrawLine(p,111,572,111,613);
        StudioTheme.Text(g,"Unofficial Playtest tools  •  Steam authentication required.",132,570,17,StudioTheme.Muted,FontStyle.Italic);
        StudioTheme.Text(g,"Close the game before updating. First launch generates interop locally.",132,594,16,StudioTheme.Muted,FontStyle.Italic);
        g.Restore(save);
    }
}