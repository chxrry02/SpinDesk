using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;

class Gate {
    string last, candidate;
    int count;
    public bool Accept(string s,int required=3) {
        if(candidate!=s){candidate=s; count=0;}
        count++;
        if(s==null){if(count>=4)last=null;return false;}
        if(count<required || last==s)return false;
        last=s;
        return true;
    }
    public void Mark(string s){last=s;count=0;}
}

partial class SpinDesk : Form {
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    static OcrEngine engine;
    // Windows permits only one active recognition per engine. A badge timeout
    // stops waiting for the result, but the native operation still owns the slot.
    static readonly System.Threading.SemaphoreSlim ocrSlot=new System.Threading.SemaphoreSlim(1,1);
    static async Task<OcrResult> Recognize(SoftwareBitmap image){
        await ocrSlot.WaitAsync();
        try{return await engine.RecognizeAsync(image);}
        finally{ocrSlot.Release();}
    }
    static string Parse(string s){
        s=s.Trim().Replace(" ","");
        int n;
        return s=="00" || (int.TryParse(s,out n)&&n>=0&&n<=36&&s==n.ToString()) ? s:null;
    }
    static async Task<string> Read(Bitmap b,bool countMode=false){
        int w=Math.Max(24,Math.Min(720,b.Width*76/b.Height)), h=76;
        using(var scaled=new Bitmap(w,h)){
            using(var g=Graphics.FromImage(scaled))g.DrawImage(b,0,0,w,h);
            int width=(w+148)*4;
            var data=Enumerable.Repeat((byte)255,width*(h+48)*4).ToArray();
            for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                var c=scaled.GetPixel(x,y);
                int i=((y+24)*width+x+24)*4;
                data[i]=data[i+1]=data[i+2]=(byte)(255-(c.R*3+c.G*6+c.B)/10);
            }
            // An out-of-range reference helps OCR resolve isolated digits.
            using(var anchor=new Bitmap(100,h))using(var font=new Font("Arial",34,FontStyle.Bold)) {
                using(var g=Graphics.FromImage(anchor)){g.Clear(Color.White);g.DrawString("88",font,Brushes.Black,0,7);}
                for(int y=0;y<h;y++)for(int x=0;x<100;x++){
                    int i=((y+24)*width+w+48+x)*4;
                    data[i]=data[i+1]=data[i+2]=anchor.GetPixel(x,y).R;
                }
            }
            for(int pass=0;pass<2;pass++){
                for(int row=0;row<h+48;row++)for(int k=1;k<4;k++)Buffer.BlockCopy(data,row*width*4,data,(row*width+k*(w+148))*4,(w+148)*4);
                using(var sb=SoftwareBitmap.CreateCopyFromBuffer(data.AsBuffer(),BitmapPixelFormat.Bgra8,width,h+48,BitmapAlphaMode.Ignore)){
                    var raw=(await Recognize(sb)).Text;  var result=raw.ToUpperInvariant().Replace("O","0").Replace("I","1").Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Select(Parse).Where(v=>v!=null).GroupBy(v=>v).Where(g=>g.Count()>=3).Select(g=>g.Key).FirstOrDefault();
                    if(countMode){
                        var parts=raw.ToUpperInvariant().Replace("O","0").Replace("I","1").Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                        result=parts.Length==8 && parts.Where((v,index)=>index%2==1).All(v=>v=="88") && parts.Where((v,index)=>index%2==0).All(v=>v==parts[0]) && System.Text.RegularExpressions.Regex.IsMatch(parts[0],@"^[0-9]{1,3}$")?parts[0]:null;
                    }
                    if(result!=null)return result;
                }
                for(int y=24;y<h+24;y++)for(int x=24;x<w+24;x++)
                    for(int j=0;j<3;j++){int i=(y*width+x)*4+j; data[i]=(byte)(255-data[i]);}
            }
        }
        return null;
    }

    static readonly int[] reds={1,3,5,7,9,12,14,16,18,19,21,23,25,27,30,32,34,36};
    static int Group(string s){return int.Parse(s)==0?2:reds.Contains(int.Parse(s))?0:1;}

    Label TextAt(string s,int x,int y,int w,int h,float size,Color color){
        var l=new Label{Text=s,ForeColor=color,Bounds=new Rectangle(x,y,w,h),Font=Face(size,size>=18),TextAlign=ContentAlignment.MiddleLeft};
        Controls.Add(l); return l;
    }
    Button Btn(string s,int x,int y,int w,Action action,bool accent=false){
        var b=new SoftButton{Font=Face(14,true),Text=s,Bounds=new Rectangle(x,y,w,36),FlatStyle=FlatStyle.Flat,BackColor=accent?purple:tile,ForeColor=white,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0;b.Click+=(o,e)=>action(); Controls.Add(b);return b;
    }
    List<string> spins=new List<string>();
    string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data","spins.csv");
    Rectangle area;

    Label status,tip,detail;

    PictureBox preview;
    Button toggle;
    TextBox input;
    Timer timer=new Timer{Interval=140};
    int generation;
    bool busy;

    static string ResultLine(string text){
        var m=System.Text.RegularExpressions.Regex.Match(text.ToLowerInvariant().Trim(),
            @"^(?:(?:winning|winner|last|latest)\s*(?:number|spin|result)|(?:spin|roulette|round)\s*result|result|winner|(?:the\s+)?ball\s+(?:lands|landed)\s+on|landed\s+on|rolled)\s*(?:is\b)?[\s:#=!-]*(?:(?:red|black|green)\s+)?(\d{1,2})(?:\s*[-,|]?\s*(?:red|black|green))?[!.\s]*$");
        return m.Success?Parse(m.Groups[1].Value):null;
    }
    static async Task<string> Scan(Bitmap frame){
        double scale=Math.Min(1.0,Math.Min(1920.0/frame.Width,1500.0/frame.Height));
        int w=(int)(frame.Width*scale),h=(int)(frame.Height*scale);
        using(var small=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
            using(var g=Graphics.FromImage(small))g.DrawImage(frame,0,0,w,h);
            var bits=small.LockBits(new Rectangle(0,0,w,h),System.Drawing.Imaging.ImageLockMode.ReadOnly,small.PixelFormat);
            byte[] bytes=new byte[w*h*4];
            try{Marshal.Copy(bits.Scan0,bytes,0,bytes.Length);}finally{small.UnlockBits(bits);}
            using(var sb=SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(),BitmapPixelFormat.Bgra8,w,h,BitmapAlphaMode.Ignore)){
                var lines=(await Recognize(sb)).Lines;
                var hits=new HashSet<string>();
                foreach(var line in lines){
                    string s=ResultLine(line.Text);
                    if(s!=null)hits.Add(s);
                    if(ResultLine(line.Text+" 17")==null)continue;
                    var first=line.Words.First().BoundingRect;
                    var end=line.Words.Last().BoundingRect;
                    foreach(var other in lines){
                        var box=other.Words.First().BoundingRect;
                        double gap=box.Y-first.Y;
                        if(gap>first.Height*.7 && gap<first.Height*3.5 &&
                           box.X>=first.X-first.Height && box.X<=end.Right+first.Height){
                            s=ResultLine(line.Text+" "+other.Text);
                            if(s!=null)hits.Add(s);
                        }
                    }
                }
                return hits.Count==1?hits.First():null;
            }
        }
    }

    Panel strip;
    Label stripText;
    Label stripPlay;
    Button stripMode;
    ContextMenuStrip styleMenu;
    Rectangle previousBounds;
    bool previousPin;
    void AutoStart(){
        if(!timer.Enabled)Run(true);
    }
    void InitStrip(){
        var overlayButton=Btn("Show overlay",828,13,156,OpenStrip,true);
        overlayButton.Font=new Font("Segoe UI",14,FontStyle.Bold,GraphicsUnit.Pixel);
        overlayButton.Height=39;
        top.Controls.Add(overlayButton);
        top.Controls.Add(Btn("Background",679,14,136,BackgroundMode));
        
        strip=new Surface{Visible=false,BackColor=panel,Bounds=new Rectangle(0,0,832,80)};
        Controls.Add(strip);
        strip.Paint+=(o,e)=>{
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(purple);
            Box(g,panel,3,3,strip.Width-6,strip.Height-6,18);
            string number=spins.LastOrDefault();
            Box(g,number==null?tile:chip[Group(number)],17,16,48,48,15);
            Txt(g,number??"-",17,16,48,48,16,white,true,true);
        };
        styleMenu=new ContextMenuStrip{Font=Font,ShowImageMargin=false,ShowCheckMargin=true};
        stripMode=Btn("",77,6,145,()=>styleMenu.Show(stripMode,new Point(0,stripMode.Height)));
        stripMode.Height=27;
        stripMode.Disposed+=(o,e)=>styleMenu.Dispose();
        strip.Controls.Add(stripMode);
        for(int j=0;j<modes.Length;j++){
            int choice=j;
            styleMenu.Items.Add(modes[j],null,(o,e)=>{SelectMode(choice);Render();});
        }
        var settings=new ToolStripMenuItem("Starting bet");
        styleMenu.Items.Add(settings);
        styleMenu.Opening+=(o,e)=>{
            settings.Visible=Doubling;
            while(settings.DropDownItems.Count>0)settings.DropDownItems[0].Dispose();
            if(!Doubling)return;
            var options=DoubleOptions;
            for(int j=0;j<options.Length;j++){
                int choice=j;
                var item=new ToolStripMenuItem(options[j]){Checked=j==DoubleIndex};
                item.Click+=(sender,args)=>{ChooseDouble(choice);Render();};
                settings.DropDownItems.Add(item);
            }
        };
        stripText=TextAt("",232,6,382,27,14,mint);
        stripText.AutoEllipsis=true;
        stripPlay=TextAt("",80,33,534,41,15,mint);
        strip.Controls.Add(stripPlay);
        strip.Controls.Add(stripText);
        strip.Controls.Add(Btn("Minimize",620,22,94,BackgroundMode));
        strip.Controls.Add(Btn("Expand",722,22,90,CloseStrip,true));
        strip.BringToFront();
        status.TextChanged+=(o,e)=>UpdateStrip();
    }
    bool? priorFresh;
    void UpdateStrip(){
        bool fresh=FreshFunds;
        if(priorFresh!=fresh){priorFresh=fresh;Recommendation();body.Invalidate();}
        strip.Invalidate();
        stripMode.Text=modes[modeIndex]+"   \u25be";
        for(int i=0;i<modes.Length;i++)((ToolStripMenuItem)styleMenu.Items[i]).Checked=i==modeIndex;
        stripText.Text=spins.Count+" spins   /   "+OverlayFunds()+"   /   "+(!timer.Enabled?"Paused":readerAlert!=""?readerAlert:warning==""?(lastCash==""?"Goal "+GoalText:lastCash):warning);
        stripPlay.Text=overlayLine;
    }
    void OpenStrip(){
        previousBounds=Bounds;previousPin=TopMost;
        AutoStart();strip.Visible=true;strip.BringToFront();
        AcceptButton=null;FormBorderStyle=FormBorderStyle.None;
        var screen=Screen.PrimaryScreen.Bounds;
        Bounds=new Rectangle(screen.Left+(screen.Width-strip.Width)/2,screen.Top+6,strip.Width,strip.Height);
        using(var outline=new System.Drawing.Drawing2D.GraphicsPath()){
            const int d=42;
            outline.AddArc(0,0,d,d,180,90);
            outline.AddArc(Width-d,0,d,d,270,90);
            outline.AddArc(Width-d,Height-d,d,d,0,90);
            outline.AddArc(0,Height-d,d,d,90,90);
            outline.CloseFigure();
            Region=new Region(outline);
        }
        TopMost=true;UpdateStrip();
    }
    void CloseStrip(){
        Region=null;strip.Visible=false;TopMost=previousPin;FormBorderStyle=FormBorderStyle.FixedSingle;
        Bounds=previousBounds;AcceptButton=addButton;
    }
    void BackgroundMode(){
        if(strip.Visible)CloseStrip();
        AutoStart();WindowState=FormWindowState.Minimized;
    }
    Button addButton;

    public SpinDesk(){
        Text="SpinDesk   /   Roulette"; ClientSize=new Size(1200,668); AutoScaleMode=AutoScaleMode.None;
        FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;
        BackColor=ink; ForeColor=Color.White; Font=new Font("Segoe UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
        Shell();
        InitDashboard();InitStrip();LoadScores();
        
        RefreshStats();
        timer.Tick+=Tick;FormClosed+=(o,e)=>{timer.Stop();tip.Dispose();detail.Dispose();};
        Shown+=(o,e)=>{AutoStart();RunSimulation();};
        if(engine==null)status.Text="Marker tracking only. OCR unavailable.";
    }
    void RefreshStats(){
        DrawScores();UpdateStrip();
    }
    void Save(){
        RefreshStats();
        try{StoreScores();}
        catch(IOException){Run(false);status.Text="Save failed. Close spins.csv and retry.";}
        catch(UnauthorizedAccessException){Run(false);status.Text="Folder is read-only. Spins held in memory.";}
    }
    void Add(){
        var s=Parse(input.Text);
        if(s==null || s=="00"){status.Text="Enter 0 through 36.";return;}
        rounds.Suppress();spins.Add(s);PushResult(int.Parse(s),true);warning="";input.Clear();Save();
    }
    void Run(bool on){
        generation++;timer.Enabled=on;UpdateStrip();top.Invalidate();toggle.Text=on?"Pause":"Resume";
        status.Text=on?"Auto screen active":"Paused";
    }
    DateTime payoutCheck;
    int onTable,awayFrames;
    bool pendingPayout;
    static int BalanceValue(string text){
        var match=System.Text.RegularExpressions.Regex.Match(text,@"^\s*(?:balance|bankroll|cash|wallet)\s*[:=-]?\s*\$\s*([0-9]{1,3}(?:[., ][0-9]{3})+|[0-9]{4,8})\s*$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        int amount;
        if(!match.Success || !int.TryParse(System.Text.RegularExpressions.Regex.Replace(match.Groups[1].Value,"[^0-9]",""),out amount))return 0;
        return amount>=1000 && amount<=10000000?amount/1000:0;
    }
    RoundReader rounds=new RoundReader();
    static async Task<string> Banner(Bitmap b){
        if(engine==null)return null;
        // Normalize the result badge, isolate neutral white text and straighten its slant.
        int cy=(int)Math.Round(b.Height*234.5/1440);
        int radius=(int)Math.Round(b.Height*36.0/1440);
        using(var digits=new Bitmap(144,72)){
            using(var g=Graphics.FromImage(digits))g.Clear(Color.Black);
            int count=0,minY=72,maxY=0;
            for(int y=0;y<72;y++)for(int x=0;x<144;x++){
                double dx=(x-72)*.60+(36-y)*.17;
                var c=b.GetPixel(b.Width/2+(int)Math.Round(dx*radius/36),cy+(y-36)*radius/36);
                if(Math.Abs(dx)+Math.Abs(y-36)>64 || c.R<175 || c.G<175 || c.B<175 || Math.Abs(c.R-c.B)>35)continue;
                digits.SetPixel(x,y,Color.White);
                minY=Math.Min(y,minY);maxY=Math.Max(y,maxY);count++;
            }
            if(count<340 || count>4000 || minY>18 || maxY<54)return null;
            try{return await Read(digits);}catch(Exception){return null;}
        }
    }
    bool trayBusy,payoutBusy;
    DateTime retryAt;
    string readerAlert="";
    // Both tasks copy their region before the first await. They never hold a frame
    // across ticks, and their completion cannot delay or cancel a spin.
    async void PollTray(Bitmap frame,int id){
        trayBusy=true;
        int epoch=trayEpoch;
        try{
            var counts=await Counts(frame);
            if(id==generation && epoch==trayEpoch && !IsDisposed && LiveGame())ProcessTray(counts);
        }catch(Exception ex){ReaderError("Chips",ex);}
        finally{trayBusy=false;}
    }
    async void PollPayout(Bitmap frame,int id){
        payoutBusy=true;
        try{
            var text=await PayoutText(frame);
            if(id==generation && !IsDisposed && LiveGame())ProcessPayout(ParsePayout(text));
        }catch(Exception ex){ReaderError("Payout",ex);}
        finally{payoutBusy=false;}
    }
    void ReaderError(string source,Exception ex){
        if(IsDisposed)return;
        readerAlert=source+" retry";
        try{File.WriteAllText(Path.Combine(Path.GetDirectoryName(path),"reader-error.txt"),DateTime.Now.ToString("s")+" "+source+" "+ex.ToString());}catch(IOException){}catch(UnauthorizedAccessException){}
        UpdateStrip();
    }
    static async Task<string> TimedBadge(Bitmap b){
        var read=Banner(b);
        if(read.IsCompleted || await Task.WhenAny(read,Task.Delay(450))==read)return await read;
        return null;
    }
    async void Tick(object sender,EventArgs e){
        if(busy || DateTime.UtcNow<retryAt)return;
        if(!LiveGame()){
            readerAlert="Focus Rob Run";status.Text="Waiting for Rob Run in front";
            payoutHits=0;UpdateStrip();return;
        }
        area=Screen.PrimaryScreen.Bounds;

        busy=true;int id=generation;
        try{
            using(var b=new Bitmap(area.Width,area.Height)){
                using(var g=Graphics.FromImage(b)){
                    g.CopyFromScreen(area.Location,Point.Empty,area.Size);
                    if(Visible && WindowState!=FormWindowState.Minimized)
                        g.FillRectangle(Brushes.Black,Left-area.Left,Top-area.Top,Width,Height);
                }
                var old=preview.Image;preview.Image=null;if(old!=null)old.Dispose();
                bool table=false; int score=0;
                rounds.Expire(DateTime.UtcNow);
                string early=engine==null?null:await TimedBadge(b);
                if(id!=generation || IsDisposed)return;
                string s=RobTable.Find(b,out table,out score);
                if(early!=null)s=null;
                if(!LiveGame())return;
                if(readerAlert!=""){readerAlert="";UpdateStrip();}
                if(engine!=null){
                    if(autoBalance && NeedTray(CountdownVisible(b),DateTime.UtcNow) && !trayBusy)PollTray(b,id);
                    if(!payoutBusy && DateTime.UtcNow>=payoutCheck){
                        payoutCheck=DateTime.UtcNow.AddMilliseconds(380);
                        PollPayout(b,id);
                    }
                }
                // A long camera cut followed by the stable table suggests a payout.
                if(!table){awayFrames++;onTable=0;}
                else{
                    if(awayFrames>=25)pendingPayout=true;
                    awayFrames=0;onTable++;
                    if(s!=null || rounds.Locked)pendingPayout=false;
                    if(pendingPayout && onTable>=30){
                        warning="Possible miss - check History";UpdateStrip();pendingPayout=false;
                    }
                }

                if(early!=null){
                    int side=b.Height/10;
                    preview.Image=b.Clone(new Rectangle((b.Width-side)/2,(int)(b.Height*.163)-side/2,side,side),b.PixelFormat);
                }
                if(s!=null){
                    var p=RobTable.Center(int.Parse(s));
                    var crop=new Rectangle((p.X-30)*b.Width/854,(p.Y-36)*b.Height/480,60*b.Width/854,60*b.Height/480);
                    preview.Image=b.Clone(crop,b.PixelFormat);
                }
                if(id!=generation || IsDisposed)return;
                status.Text=s==null?(table?"Table visible  /  awaiting marker":"Waiting for payout table"):"Watching  /  reading "+s;
                {
                    string result=rounds.Read(s,early,DateTime.UtcNow);
                    if(result==null){if(rounds.Locked)status.Text="Recorded / waiting for next spin";else if(early!=null)status.Text="Diamond  /  reading "+early;return;}
                    Settlement();UpdateStrip();
                    s=result;
                }
                spins.Add(s);PushResult(int.Parse(s),true);warning="";status.Text="Recorded "+s+(early!=null?" from diamond":" from marker");Save();
            }
        }catch(Exception ex){
            retryAt=DateTime.UtcNow.AddMilliseconds(700);
            ReaderError("Screen",ex);
            status.Text="Retrying capture / "+ex.Message;
        }
        finally{busy=false;}
    }
    [STAThread] static void Main(string[] args){
        SetProcessDPIAware();
        try{engine=OcrEngine.TryCreateFromUserProfileLanguages();}catch(Exception){}
        if(args.Length>1 && args[0]=="hud-test"){HudTest(args.Skip(1).ToArray());return;}
        if(args.Length==2 && args[0]=="strip-preview"){
            Application.EnableVisualStyles();
            using(var form=new SpinDesk()){
                form.OpenStrip();
                var mask=form.Region.Clone();
                var bar=form.strip;
                form.Controls.Remove(bar);bar.Visible=true;bar.CreateControl();
                using(mask)using(var img=new Bitmap(bar.Width,bar.Height)){
                    bar.DrawToBitmap(img,bar.ClientRectangle);
                    using(var g=Graphics.FromImage(img)){
                        g.ExcludeClip(mask);g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                        g.FillRectangle(Brushes.Transparent,bar.ClientRectangle);
                    }
                    img.Save(args[1],System.Drawing.Imaging.ImageFormat.Png);
                }
                form.Controls.Add(bar);form.CloseStrip();form.Run(false);
                if(form.Region!=null || form.ClientSize.Width!=1200)throw new Exception("Expand failed");
            }
            return;
        }
        if(args.Length>0 && args[0]=="preview"){
            Application.EnableVisualStyles();
            using(var form=new SpinDesk())using(var img=new Bitmap(form.ClientSize.Width,form.ClientSize.Height)){
                if(args.Length>1){form.page=int.Parse(args[1]);form.Render();}
                var canvas=new Panel{Size=form.ClientSize,BackColor=ink};
                while(form.Controls.Count>0)canvas.Controls.Add(form.Controls[0]);
                canvas.CreateControl();canvas.DrawToBitmap(img,canvas.ClientRectangle);
                img.Save("dashboard.png");
            }
            return;
        }
        if(args.Length>0 && args[0]=="replay"){
            var replay=new RoundReader();int tick=0;var results=new List<string>();
            foreach(string f in Directory.GetFiles("session","*.jpg").OrderBy(x=>x)){
                using(var b=new Bitmap(f)){
                    using(var g=Graphics.FromImage(b))g.FillRectangle(Brushes.Black,(b.Width-524)/2,6,524,66);
                    bool table;int score;string n=RobTable.Find(b,out table,out score);
                    string result=replay.Read(n,n==null?Banner(b).GetAwaiter().GetResult():null,DateTime.MinValue.AddMilliseconds(550*(++tick)));
                    if(result!=null)results.Add(f+" => "+result);
                }
            }
            File.WriteAllLines("replay.log",results);return;
        }
        if(args.Length>0 && args[0]=="test"){
            var gate=new Gate();
            var seq=new[]{"7","7","7","7",null,null,null,null,"7","7","7","00","00","00"};
            var log=new List<string>{string.Join(",",seq.Where(x=>gate.Accept(x)))};
            foreach(bool dark in new[]{false,true})foreach(string n in Enumerable.Range(0,37).Select(i=>i.ToString()).Concat(new[]{"00",""})){
                using(var b=new Bitmap(90,66)){
                    using(var g=Graphics.FromImage(b)){
                        g.Clear(dark?Color.White:Color.DarkRed);
                        g.DrawString(n,new Font("Arial",36,FontStyle.Bold),dark?Brushes.Black:Brushes.White,3,3);
                    }
                    try{log.Add(n+" => "+Read(b).GetAwaiter().GetResult());}catch(Exception ex){log.Add(ex.ToString());break;}
                }
            }
            using(var frame=new Bitmap(1920,1080)){
                using(var g=Graphics.FromImage(frame)){
                    g.Clear(Color.DarkSlateGray);
                    g.DrawString("Winning number: 17",new Font("Arial",32),Brushes.White,600,200);
                    g.DrawString("1 2 3 4 5 6 7 8 9",new Font("Arial",24),Brushes.White,500,600);
                }
                log.Add("Screen => "+Scan(frame).GetAwaiter().GetResult());
            }
            try{
                if(args.Length>1)using(var shot=new Bitmap(args[1])){
                    log.Add("Native => "+Banner(shot).GetAwaiter().GetResult());
                    foreach(int width in new[]{2560,1920,1280}){
                        using(var sample=new Bitmap(shot,width,width*9/16))
                            log.Add("Diamond "+width+" => "+Banner(sample).GetAwaiter().GetResult());
                    }
                }
                Analytics.Test();RoundReader.Test();Million.Test();TestBalanced();log.Add("100 continuous marker rounds and rearm PASS");log.Add(balancedSummary);
                using(var test=new SpinDesk()){
                    test.path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".csv");
                    int before=test.spins.Count;
                    if(test.overlayLine.Contains("Hit "))throw new Exception("Unknown balance");
                    test.autoBalance=false;test.bank=100;test.RefreshStats();
                    if(before<100){
                        test.ToggleWarmup();
                        log.Add("Bypass: "+test.tip.Text+" "+test.overlayLine);
                        if(test.tip.Text.StartsWith("Learning") || test.spins.Count!=before)throw new Exception("bypass");
                        test.ToggleWarmup();
                        if(!test.tip.Text.StartsWith("Learning"))throw new Exception("resume");
                    }
                    if(BalanceValue("Total Bet $401.000")!=0 || BalanceValue("Balance $100,000")!=100)throw new Exception("balance");
                    for(int i=0;i<5;i++){test.page=i;test.Render();}
                    test.page=0;
                    test.RunSimulation();
                    var wait=System.Diagnostics.Stopwatch.StartNew();
                    while(test.simBusy && wait.ElapsedMilliseconds<45000){Application.DoEvents();System.Threading.Thread.Sleep(15);}
                    if(test.spins.Count>=6 && (test.sims.Count!=36 || test.sims.Values.Any(rows=>rows.Length!=13 || rows.Any(x=>x.Attempts!=10000))))throw new Exception("simulation sweep "+test.simError);
                    log.Add("Simulation sets "+test.sims.Count+" in "+wait.ElapsedMilliseconds+"ms");
                    if(test.sims.Count>0)foreach(var row in test.sims["20/0/0"])log.Add(row.Name+" "+row.Wins+" wins, "+row.Length+" spins");
                    test.page=2;test.Render();
                    if(args.Length>2)using(var capture=new Bitmap(test.body.Width,test.body.Height)){
                        test.Controls.Remove(test.body);test.body.CreateControl();test.body.DrawToBitmap(capture,test.body.ClientRectangle);capture.Save(args[2]);test.Controls.Add(test.body);
                    }
                    test.page=0;
                    test.input.Text="32";test.Add();
                    test.spins.Clear();test.historical=0;test.LoadScores();
                    if(test.engineStats.Count!=before+1 || test.spins.Last()!="32" || test.engineStats.NewCount<1)throw new Exception("restore");
                    test.spins.RemoveAt(before);test.Rebuild();test.StoreScores();
                    if(test.engineStats.Count!=before)throw new Exception("undo");
                    File.Delete(test.path);
                    using(var cashTest=new SpinDesk())cashTest.TestCash();
                    using(var boards=new SpinDesk())boards.CheckBoards();
                    log.Add("Competition and boards PASS");
                    while(test.spins.Count<101){
                        int number=(test.spins.Count*19)%37;
                        test.spins.Add(number.ToString());test.PushResult(number,true);
                    }
                    for(int m=0;m<test.modes.Length;m++){
                        test.styleMenu.Items[m].PerformClick();
                        if(test.modeIndex!=m || !test.stripMode.Text.StartsWith(test.modes[m]) || test.stripPlay.Text!=test.overlayLine)throw new Exception("Overlay style mismatch");
                        if(m<5 && !test.overlayLine.Contains(m==3?"Both ":"Hit "))throw new Exception("No overlay recommendation");
                        log.Add(test.overlayLine);
                    }
                    if(SprintStake(25,0,"5,4,0,0,0")!=22 || SprintStake(25,0,"0,0,1,0,0")!=25 || SprintStake(25,25,null)!=0 || SprintStake(200,0,null)!=0 || SprintStake(3,0,null)!=3)throw new Exception("Sprint stakes");
                    test.reserve=0;test.bank=25;test.SelectMode(SprintMode);test.Render();
                    if(!test.overlayLine.Contains("Hit $201,000") || !test.overlayLine.Contains("Miss $3,000"))throw new Exception("Sprint payout");
                    test.StoreScores();test.reserve=50;test.spins.Clear();test.pastBoards.Clear();test.LoadScores();File.Delete(test.path);
                    if(test.reserve!=0)throw new Exception("Zero reserve restore");
                    log.Add("Corner Sprint and zero reserve PASS");
                    test.bank=100;test.SelectMode(HotTrioMode);
                    if(!test.overlayLine.Contains("$5,000 each") || !test.overlayLine.Contains(test.combined.Rows[0].Next(test.lab,100,test.reserve).Label))throw new Exception("Hot Trio mismatch");
                    test.bank=test.reserve+2;test.Recommendation();
                    if(test.tip.Text!="Skip")throw new Exception("Hot Trio reserve");
                    log.Add("Overlay styles and Hot Trio PASS");
                    test.spins.Clear();test.Rebuild();test.reserve=0;test.bank=500;
                    test.SelectMode(ColorMode);
                    Action<int> spin=n=>{test.spins.Add(n.ToString());test.PushResult(n,true);test.Recommendation();};
                    if(test.pendingSide!=0 || test.doubleStake!=1)throw new Exception("Initial color");
                    spin(2);spin(4);spin(6);
                    if(test.pendingSide!=0 || test.doubleStake!=8)throw new Exception("Loss progression");
                    spin(1);spin(3);spin(5);
                    if(test.pendingSide!=1 || test.doubleStake!=1)throw new Exception("Red streak");
                    spin(0);
                    if(test.pendingSide!=1 || test.doubleStake!=2)throw new Exception("Zero");
                    spin(2);spin(4);spin(6);
                    if(test.pendingSide!=0 || test.doubleStake!=1)throw new Exception("Black streak");
                    for(int i=0;i<8;i++)spin(0);
                    if(test.pendingSide!=-1 || test.doubleStake!=256)throw new Exception("Tile cap");
                    test.bank=25;test.reserve=25;test.Rebuild();test.Recommendation();spin(1);
                    if(test.pendingSide!=-1 || test.doubleStake!=1)throw new Exception("Reserve or replay");
                    log.Add("Color Double PASS");
                    test.bank=500;test.reserve=0;
                    test.SelectMode(MartingaleMode);
                    for(int i=0;i<8;i++){
                        test.ChooseDouble(i);test.Render();
                        int start=new[]{1,2,3,5}[i%4],side=i/4;
                        if(test.DoubleIndex!=i || !test.DoubleOptions[i].Contains("$"+start+"K"))throw new Exception("Martingale menu");
                        if(test.doubleStake!=start || test.pendingSide!=side)throw new Exception("Starting bet");
                        spin(0);spin(side==0?2:1);
                        if(test.doubleStake!=4*start)throw new Exception("Double loss");
                        for(int j=0;j<3;j++)spin(side==0?1:2);
                        if(test.doubleStake!=start || test.pendingSide!=side)throw new Exception("Fixed color reset");
                        int expected=start;
                        while(expected<=200){spin(0);expected*=2;}
                        if(test.pendingSide!=-1 || test.doubleStake!=expected)throw new Exception("Martingale tile cap");
                    }
                    test.SelectMode(ColorMode);
                    if(test.doubleStake!=1)throw new Exception("Color Double inherited Martingale stake");
                    for(int i=0;i<3;i++){
                        test.ChooseDouble(i);spin(0);
                        if(test.doubleStake!=2*(i+1))throw new Exception("Color base stake");
                        spin(test.pendingSide==0?1:2);
                        if(test.doubleStake!=i+1)throw new Exception("Color reset");
                    }
                    log.Add("Martingale and variable starts PASS");
                }
                log.Add("Analytics and storage PASS");
            }catch(Exception ex){log.Add(ex.ToString());}
            File.WriteAllLines("test.log",log);return;
        }
        Application.EnableVisualStyles(); Application.Run(new SpinDesk());
    }
}









































