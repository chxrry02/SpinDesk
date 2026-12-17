using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Linq;

partial class SpinDesk {
    static Color ink=Hex(0x151520),panel=Hex(0x20202f),tile=Hex(0x2e2e43),muted=Hex(0xaaaac2),mint=Hex(0x27deb1),blue=Hex(0x2bbcff),purple=Hex(0x6961fa),white=Hex(0xf6f6ff);
    static Color Hex(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
    static Font Face(float px,bool strong=false){return new Font(strong?"Segoe UI Semibold":"Segoe UI",px,FontStyle.Regular,GraphicsUnit.Pixel);}
    static void Box(Graphics g,Color c,int x,int y,int w,int h,int r){
        if(w<1 || h<1)return;
        int d=Math.Min(Math.Min(w,h),2*r);
        using(var p=new GraphicsPath())using(var b=new SolidBrush(c)){
            p.AddArc(x,y,d,d,180,90);p.AddArc(x+w-d,y,d,d,270,90);p.AddArc(x+w-d,y+h-d,d,d,0,90);p.AddArc(x,y+h-d,d,d,90,90);p.CloseFigure();
            g.FillPath(b,p);
        }
    }
    static void Txt(Graphics g,string s,int x,int y,int w,int h,int size,Color color,bool strong=false,bool centered=false){
        using(var f=Face(size,strong)){
            var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.WordBreak;
            TextRenderer.DrawText(g,s,f,new Rectangle(x,y,w,h),color,flags|(centered?TextFormatFlags.HorizontalCenter:0));
        }
    }
    class SoftButton:Button {
        public string IconCode;
        public bool OnCard;
        bool hover;
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}
        protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(OnCard?panel:Parent.BackColor);
            var c=hover?ControlPaint.Light(BackColor,.14f):BackColor;
            Box(g,c,0,0,Width-1,Height-1,10);
            int left=IconCode==null?0:47;
            if(IconCode!=null)using(var f=new Font("Segoe MDL2 Assets",17,FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(g,IconCode,f,new Rectangle(12,0,28,Height),ForeColor,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
            TextRenderer.DrawText(g,Text,Font,new Rectangle(left,0,Width-left,Height-1),ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|(left==0?TextFormatFlags.HorizontalCenter:0));
            if(Focused && ShowFocusCues)ControlPaint.DrawFocusRectangle(g,new Rectangle(5,5,Width-10,Height-10));
        }
    }
    class Surface:Panel { public Surface(){DoubleBuffered=true;} }
    class DarkList:ListView {
        public DarkList(){
            DoubleBuffered=true;OwnerDraw=true;
            DrawColumnHeader+=(o,e)=>{
                using(var b=new SolidBrush(tile))e.Graphics.FillRectangle(b,e.Bounds);
                Txt(e.Graphics,e.Header.Text,e.Bounds.X+5,e.Bounds.Y,e.Bounds.Width-5,e.Bounds.Height,12,muted,true);
            };
            DrawItem+=(o,e)=>{};
            DrawSubItem+=(o,e)=>{
                var r=e.Bounds;
                using(var b=new SolidBrush(e.Item.Selected?Hex(0x293f61):e.Item.BackColor))e.Graphics.FillRectangle(b,r);
                TextRenderer.DrawText(e.Graphics,e.SubItem.Text,Font,new Rectangle(r.X+4,r.Y,r.Width-4,r.Height),e.ColumnIndex==0?white:Hex(0xd1d1e4),TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
            };
        }
    }
    Panel rail,top;
    int plotted=0;
    static readonly Color[] chip={Hex(0xea536c),Hex(0x393950),Hex(0x13a480)};
    void Shell(){
        DoubleBuffered=true;
        rail=new Surface{Bounds=new Rectangle(0,0,192,668),BackColor=panel};
        top=new Surface{Bounds=new Rectangle(192,0,1008,64),BackColor=panel};
        Controls.Add(rail);Controls.Add(top);
        rail.Paint+=(o,e)=>{
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            Box(g,purple,20,15,34,34,17);
            using(var pen=new Pen(white,3)){g.DrawArc(pen,27,22,19,19,35,275);g.DrawEllipse(pen,35,30,3,3);}
            Txt(g,"SpinDesk",65,10,120,42,21,white,true);
            Txt(g,"WORKSPACE",22,83,140,22,11,muted,true);
            Txt(g,"MANUAL ENTRY",22,393,150,21,11,muted,true);
            Box(g,tile,18,423,70,36,9);
            using(var line=new Pen(tile)){g.DrawLine(line,19,377,172,377);g.DrawLine(line,19,520,172,520);}
            Txt(g,"Primary display",20,534,155,26,14,white,true);
            Txt(g,"Auto screen",20,558,150,22,13,muted);
        };
        top.Paint+=(o,e)=>{
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
            Box(g,timer.Enabled?mint:muted,25,28,9,9,5);
            Txt(g,timer.Enabled?"Tracking":"Standby",44,14,87,35,14,timer.Enabled?mint:muted,true);
        };
        preview=new PictureBox{Bounds=new Rectangle(130,15,60,34),BackColor=tile,SizeMode=PictureBoxSizeMode.Zoom};
        preview.Paint+=(o,e)=>{
            if(preview.Image!=null)return;
            e.Graphics.Clear(panel);
            using(var f=new Font("Segoe MDL2 Assets",18,FontStyle.Regular,GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics,"\uE7F4",f,preview.ClientRectangle,muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
        };
        top.Controls.Add(preview);
        status=TextAt("Ready to track",204,8,315,48,14,muted);top.Controls.Add(status);
        var pin=new CheckBox{Appearance=Appearance.Button,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,ForeColor=muted,Text="Always on top",Bounds=new Rectangle(506,15,160,34)};
        pin.FlatAppearance.BorderSize=0;
        pin.Paint+=(o,e)=>{
            var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(panel);
            Txt(g,"Always on top",4,0,107,34,14,muted);
            Box(g,pin.Checked?purple:Hex(0x404056),112,7,39,20,10);
            Box(g,pin.Checked?white:muted,pin.Checked?133:115,10,14,14,7);
        };
        pin.CheckedChanged+=(o,e)=>TopMost=pin.Checked;top.Controls.Add(pin);
        toggle=Btn("Start",18,595,156,()=>Run(!timer.Enabled));rail.Controls.Add(toggle);
        input=new TextBox{Bounds=new Rectangle(24,429,56,24),TextAlign=HorizontalAlignment.Center,MaxLength=2,Font=Face(17),BorderStyle=BorderStyle.None,BackColor=tile,ForeColor=white};
        rail.Controls.Add(input);
        AcceptButton=addButton=Btn("Add",96,423,78,Add,true);rail.Controls.Add(addButton);
        rail.Controls.Add(Btn("Undo",18,467,74,()=>{if(spins.Count>0){rounds.Suppress();spins.RemoveAt(spins.Count-1);Rebuild();Save();}}));
        rail.Controls.Add(Btn("Clear",100,467,74,()=>{
            bool resume=timer.Enabled;Run(false);
            if(MessageBox.Show("Clear spins on the current board? Archived boards will be kept.","SpinDesk",MessageBoxButtons.YesNo)==DialogResult.Yes){rounds=new RoundReader();spins.Clear();Rebuild();Save();}
            if(resume)AutoStart();
        }));
        tip=new Label();detail=new Label();
    }
    void PaintPage(object sender,PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        if(page!=0)return;
        Txt(g,"Dashboard",0,0,300,37,25,white,true);
        Txt(g,warning==""?"Board "+(pastBoards.Count+1)+"   /   "+spins.Count+" spins":warning,1,36,600,23,13,warning==""?muted:Hex(0xffb652));
        Box(g,panel,0,73,301,162,16);Box(g,panel,315,73,291,162,16);Box(g,panel,620,73,340,162,16);
        Txt(g,"Bankroll",19,85,135,27,15,white,true);
        Txt(g,autoBalance && bankLabel!="Chips"?"Waiting for chips":Dollar(bank),18,114,273,43,autoBalance && bankLabel!="Chips"?22:30,white,true);
        Txt(g,(FreshFunds?bankLabel+" balance":bankLabel=="Chips"?"Last confirmed":"Unconfirmed")+"   /   "+sessionWins+" payouts",19,156,266,20,13,muted);
        if(FreshFunds)Txt(g,(bank*100.0/Goal).ToString("0.#")+"% of "+GoalText,19,183,250,23,13,mint,true);
        Box(g,tile,19,211,262,7,4);if(FreshFunds && bank>0)Box(g,mint,19,211,Math.Max(3,Math.Min(262,bank*262/Goal)),7,4);
        Txt(g,"Spin distribution",333,85,260,27,15,white,true);
        Color[] palette={Hex(0xfa6188),blue,mint};
        float start=-90;
        for(int j=0;j<3;j++){
            int n=spins.Count(x=>Group(x)==j);
            float sweep=360f*n/Math.Max(1,spins.Count);
            using(var pen=new Pen(palette[j],9))if(n>0)g.DrawArc(pen,342,127,84,84,start,Math.Max(1,sweep-2));
            start+=sweep;
            Box(g,palette[j],454,136+j*29,8,8,4);
            Txt(g,new[]{"Red","Black","Green"}[j],472,128+j*29,65,24,14,muted);
            Txt(g,n.ToString(),544,128+j*29,55,24,14,white,true,true);
        }
        Txt(g,spins.Count.ToString(),342,144,84,30,21,white,true,true);
        Txt(g,"spins",342,172,84,20,12,muted,false,true);
        Txt(g,"Next play",638,85,235,27,15,white,true);
        Txt(g,tip.Text,638,114,301,35,22,blue,true);
        Txt(g,detail.Text,638,148,307,79,13,muted);
        Box(g,panel,0,249,960,103,16);
        Txt(g,"Recent spins",19,258,180,27,15,white,true);
        Txt(g,"Newest first",131,258,165,27,13,muted);
        int idx=0;
        foreach(string s in spins.AsEnumerable().Reverse().Take(16)){
            int x=20+58*idx++;
            Box(g,chip[Group(s)],x,293,47,43,15);
            Txt(g,s,x,293,47,43,16,white,true,true);
        }
        if(idx==0)Txt(g,"Waiting for the first spin",20,292,400,42,15,muted);
        Box(g,panel,0,366,497,207,16);Box(g,panel,511,366,449,207,16);
        Txt(g,"2x / 3x competition",18,376,198,32,16,white,true);
        Txt(g,"Strategy",19,413,128,23,13,muted);
        Txt(g,"Bankroll",172,413,110,23,13,muted);
        Txt(g,"2x rate",297,413,94,23,13,muted);
        Txt(g,"3x rate",391,413,102,23,13,muted);
        int row=0;
        foreach(var t in ViewRace.Order(byTriple).Take(4)){
            int y=438+row++*31;
            using(var line=new Pen(tile))g.DrawLine(line,18,y,478,y);
            Txt(g,t.Name,19,y,150,30,14,white);
            Txt(g,Dollar(t.Funds),172,y,121,30,14,white);
            Txt(g,ViewRace.Rate(t.Double),300,y,82,30,14,mint,true);
            Txt(g,ViewRace.Rate(t.Triple),395,y,90,30,14,muted);
        }
        Txt(g,"$1M test profit",530,376,200,32,16,white,true);
        var trend=Current().ElementAt(plotted);
        int total=0;
        var values=trend.Log.Select(l=>total+=l.End-l.Before).ToArray();
        Txt(g,(total>0?"+":"")+Dollar(total),530,409,290,30,21,total>=0?mint:palette[0],true);
        Txt(g,"Net across resets",815,410,132,29,13,muted);
        int min=Math.Min(0,values.DefaultIfEmpty().Min()),max=Math.Max(1,values.DefaultIfEmpty().Max());
        for(int i=0;i<=3;i++){
            int y=452+i*32;
            using(var pen=new Pen(tile)){pen.DashStyle=DashStyle.Dash;g.DrawLine(pen,594,y,941,y);}
            Txt(g,Math.Round(max-(max-min)*i/3.0).ToString("0")+"K",529,y-10,64,20,11,muted);
        }
        if(values.Length==0)return;
        var pts=new PointF[values.Length+1];
        for(int i=0;i<pts.Length;i++)pts[i]=new PointF(594+347f*i/values.Length,452+96f*(max-(i==0?0:values[i-1]))/(max-min));
        using(var fill=new LinearGradientBrush(new Point(0,448),new Point(0,552),Color.FromArgb(77,blue),Color.FromArgb(0,blue)))
            g.FillPolygon(fill,pts.Concat(new[]{new PointF(941,550),new PointF(594,550)}).ToArray());
        using(var p=new Pen(blue,2)){p.LineJoin=LineJoin.Round;g.DrawLines(p,pts);}
    }
}





