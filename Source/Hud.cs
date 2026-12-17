using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using System.Windows.Forms;
partial class SpinDesk {
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,System.Text.StringBuilder s,int n);
    static bool LiveGame(){
        var title=new System.Text.StringBuilder(256);
        GetWindowText(GetForegroundWindow(),title,256);
        return title.ToString().Trim().Equals("ROB RUN",StringComparison.OrdinalIgnoreCase);
    }
    static async Task<string> OcrText(Bitmap b){
        var data=b.LockBits(new Rectangle(Point.Empty,b.Size),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        byte[] bytes=new byte[b.Width*b.Height*4];
        try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}finally{b.UnlockBits(data);}
        using(var sb=SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(),BitmapPixelFormat.Bgra8,b.Width,b.Height,BitmapAlphaMode.Ignore))
            return (await Recognize(sb)).Text;
    }
    static Bitmap Patch(Bitmap b,int x,int y,int w,int h){
        var crop=new Bitmap(w,h);
        using(var g=Graphics.FromImage(crop))g.DrawImage(b,new Rectangle(0,0,w,h),b.Width/2+x*b.Width/2545,y*b.Height/1438,Math.Max(1,w*b.Width/2545),Math.Max(1,h*b.Height/1438),GraphicsUnit.Pixel);
        return crop;
    }
    static bool Yellow(Color c){return c.R>156 && c.G>126 && c.B+46<c.G && c.R>=c.G-10;}
    static async Task<string> PayoutText(Bitmap frame){
        using(var band=Patch(frame,-191,270,382,145)){
            int best=0,y0=0;
            for(int y=10;y<band.Height-10;y+=2){
                int count=0;
                for(int x=94;x<288;x+=2)if(Yellow(band.GetPixel(x,y)))count++;
                if(count>best && count<68){best=count;y0=y;}
            }
            if(best<9)return "";
            using(var line=new Bitmap(320,34)){
                using(var g=Graphics.FromImage(line))g.Clear(Color.White);
                for(int y=0;y<34;y++)for(int x=0;x<320;x++){
                    int sy=y+y0-17;
                    if(sy>=0 && sy<band.Height){
                            Color c=band.GetPixel(x+31,sy);
                            int a=Math.Max(0,Math.Min(255, (c.G-50)*2));
                            if(c.R>c.G-10 && c.G-c.B>24)line.SetPixel(x,y,Color.FromArgb(255-a,255-a,255-a));
                        }
                }
                using(var large=new Bitmap(line,800,85))return await OcrText(large);
            }
        }
    }
    static int ParsePayout(string s){
        var m=Regex.Match(s,@"^\s*you\s*[-–—:]?\s*\$\s*([0-9]+(?:[., ]\d{3})*)\s*$",RegexOptions.IgnoreCase);
        int dollars;
        return m.Success && int.TryParse(Regex.Replace(m.Groups[1].Value,"[^0-9]",""),out dollars) && dollars>=1000 && dollars%1000==0?dollars/1000:0;
    }
    static readonly System.Collections.Generic.Dictionary<string,int> digitCache=new System.Collections.Generic.Dictionary<string,int>();
    static async Task<string> Counts(Bitmap b){
        // Use the selected tile as a horizontal landmark, even in cropped captures.
        using(var row=new Bitmap(1000,110)){
            double scale=b.Height/1438.0;
            using(var g=Graphics.FromImage(row))
                g.DrawImage(b,new Rectangle(0,0,1000,110),(int)(b.Width/2-500*scale),(int)(1210*scale),(int)(1000*scale),(int)(110*scale),GraphicsUnit.Pixel);
            int selected=-2,origin=0,run=0;
            for(int x=0;x<1000;x++){
                Color c=row.GetPixel(x,26),d=row.GetPixel(x,88);
                if(c.G>190 && c.R>135 && c.B<100 && d.G>190 && d.R>135 && d.B<100){run++;continue;}
                if(run>=53 && run<=151){
                    int middle=x-run/2;
                    if(run<75){selected=-1;origin=middle+152;}
                    else{
                        selected=(int)Math.Round((middle-225)/157.0);
                        origin=middle+33-selected*157;
                    }
                    break;
                }
                run=0;
            }
            if(selected< -1 || selected>4 || Math.Abs(origin-257)>64)return null;
            int[] counts=new int[5];
            for(int i=0;i<5;i++){
                int center=origin+157*i;
                // Empty slots still show a faded zero over wood of varying brightness.
                // Only active, unselected counts use bright neutral text.
                if(i!=selected){
                    int bright=0;
                    for(int y=40;y<74;y++)for(int x=center-23;x<=center+23;x++){
                        var c=row.GetPixel(x,y);
                        if(c.B>=174 && c.G>=174 && c.R>=174 && Math.Abs(c.R-c.B)<36)bright++;
                    }
                    if(bright<4)continue;
                }
                using(var glyph=new Bitmap(98,44)){
                    using(var g=Graphics.FromImage(glyph))g.Clear(Color.Black);
                    var mask=new byte[44*7];
                    int left=98,right=-1;
                    for(int y=0;y<44;y++)for(int x=0;x<52;x++){
                        var c=row.GetPixel(center-26+x,y+35);
                        if(i==selected ? c.G<178 && c.R<160 : c.R>148 && c.G>148 && c.B>140 && Math.Abs(c.R-c.B)<46){
                            mask[y*7+x/8]|=(byte)(1<<(x%8));
                            left=Math.Min(left,2*x*9/10);right=Math.Max(right,2*x*9/10+1);
                            glyph.SetPixel(2*x*9/10,y,Color.White);
                            glyph.SetPixel(2*x*9/10+1,y,Color.White);
                        }
                    }
                    string value;
                    string key=Convert.ToBase64String(mask);
                    if(digitCache.TryGetValue(key,out counts[i]))continue;
                    if(right<left)return null;
                    int width=Math.Min(98,Math.Max(60,right-left+15));
                    int start=Math.Min(98-width,Math.Max(0,(left+right-width)/2));
                    using(var trimmed=glyph.Clone(new Rectangle(start,0,width,44),glyph.PixelFormat))value=await Read(trimmed,true);
                    if(!int.TryParse(value,out counts[i]) || counts[i]<=0)return null;
                    if(digitCache.Count>=256)digitCache.Clear();
                    digitCache[key]=counts[i];
                }
            }
            return string.Join(",",counts);
        }
    }
    static int Funds(string row){
        int[] values={1,5,25,50,100};
        return row.Split(',').Select((s,i)=>int.Parse(s)*values[i]).Sum();
    }
    // Sample the lower part of the white countdown, below the masked overlay.
    static bool CountdownVisible(Bitmap b){
        int rows=0;
        for(int y=104;y<138;y+=2){
            int whitePixels=0;
            for(int x=-51;x<=51;x+=2){
                var c=b.GetPixel(b.Width/2+x*b.Height/1440,y*b.Height/1440);
                if(c.R>198 && c.G>198 && c.B>198 && Math.Abs(c.R-c.B)<30)whitePixels++;
            }
            if(whitePixels>=4 && whitePixels<=33)rows++;
        }
        if(rows>=10)return true;
        // When the overlay or another HUD element covers the timer, the selected
        // chip or eye tile is also visible only during the betting phase.
        int run=0;
        for(int x=-440;x<440;x+=4){
            int px=b.Width/2+x*b.Height/1438;
            var a=b.GetPixel(px,1236*b.Height/1438);
            var d=b.GetPixel(px,1298*b.Height/1438);
            if(a.G>190 && a.R>135 && a.B<100 && d.G>190 && d.R>135 && d.B<100){
                if(++run>=12)return true;
            }else run=0;
        }
        return false;
    }
    int trayEpoch;
    DateTime lastCountdown;
    void ResetTray(){
        trayEpoch++;chipHits=0;lastCountdown=DateTime.MinValue;
    }
    bool NeedTray(bool visible,DateTime now){
        if(!visible){
            if(lastCountdown!=DateTime.MinValue && (now-lastCountdown).TotalSeconds>=2){
                ResetTray();UpdateStrip();
            }
            return false;
        }
        // Recover if an entire spin was missed while the game was unfocused.
        if(chipHits>=2 && (now-lastTray).TotalSeconds>32){
            ResetTray();UpdateStrip();
        }
        lastCountdown=now;
        return chipHits<2;
    }
    bool FreshFunds {get{return !autoBalance || (bankLabel=="Chips" && chipHits>=2 && lastCounts==chipCandidate && !waitingForTray);}}
    string OverlayFunds(){
        if(!autoBalance)return "Manual "+Dollar(bank);
        if(bankLabel!="Chips")return "Waiting for chips";
        bool current=FreshFunds;
        return (current?"Round start ":"Last ")+Dollar(bank);
    }
    static void HudTest(string[] files){
        var log=new System.Collections.Generic.List<string>();
        using(var reader=new SpinDesk()){
        System.Threading.SynchronizationContext.SetSynchronizationContext(null);
        if(files.Length==7 && files[0]=="--stress"){
            files=files.Skip(1).ToArray();
            using(var tray=new Bitmap(files[0]))
            using(var payout=new Bitmap(files[4]))
            using(var diamond=new Bitmap(files[5])){
                for(int i=0;i<12;i++){
                    digitCache.Clear();
                    var values=Task.WhenAll(Counts(tray),PayoutText(payout),Banner(diamond)).GetAwaiter().GetResult();
                    if(values[0]==null || Funds(values[0])!=31 || ParsePayout(values[1])!=210 || values[2]!="6")
                        throw new Exception("Concurrent HUD recognition failed: "+string.Join("/",values));
                }
                log.Add("Concurrent chips, payout and diamond PASS x12");
            }
        }
        foreach(var file in files)using(var b=new Bitmap(file)){
            log.Add("countdown="+CountdownVisible(b)+" badge "+Banner(b).GetAwaiter().GetResult());
            using(var small=new Bitmap(b,1280,720)){
                using(var g=Graphics.FromImage(small))g.FillRectangle(Brushes.Black,224,6,832,80);
                log.Add("720p betting="+CountdownVisible(small));
            }
            reader.ResetTray();
            string p=PayoutText(b).GetAwaiter().GetResult();
            string chips=Counts(b).GetAwaiter().GetResult();
            reader.ProcessHud(chips,0);
            var watch=System.Diagnostics.Stopwatch.StartNew();
            string again=Counts(b).GetAwaiter().GetResult();
            if(chips!=again)throw new Exception("Cache mismatch");
            log.Add("Repeat tray ms "+watch.ElapsedMilliseconds);
            reader.ProcessHud(again,0);
            log.Add(reader.stripText.Text+"\n"+reader.stripPlay.Text);
            log.Add(reader.OverlayFunds()+" text="+p+" payout="+ParsePayout(p)+" counts="+chips+" balance="+(chips==null?-1:Funds(chips)));
        }
        }
        File.WriteAllLines("hud.log",log);
    }

    string cashFile=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data","payouts.csv");
    string chipCandidate,lastCash="",lastCounts;
    int chipHits,payoutCandidate,payoutHits,payoutBlanks;
    bool payoutLocked,waitingForTray;
    int? opening;
    int sessionWins,sessionDelta;
    DateTime lastTray,settledAt;
    void CashEvent(string kind,int amount,string counts){
        string line=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+","+kind+","+(amount*1000L)+","+(counts??"").Replace(","," ");
        if(!File.Exists(cashFile))File.WriteAllText(cashFile,"Time,Event,Dollars,Chip_counts_1_5_25_50_100"+Environment.NewLine);
        File.AppendAllText(cashFile,line+Environment.NewLine);
    }
    void Settlement(){
        if(!waitingForTray){
            waitingForTray=true;ResetTray();settledAt=DateTime.UtcNow;lastCash="";
            if((settledAt-lastTray).TotalSeconds>90)opening=null;
        }
    }
    void ProcessHud(string counts,int payout){ProcessPayout(payout);ProcessTray(counts);}
    void ProcessPayout(int payout){
        if(payout==0){
            payoutHits=0;
            if(++payoutBlanks>=5)payoutLocked=false;
        }else{
            payoutBlanks=0;
            if(payoutCandidate!=payout){payoutCandidate=payout;payoutHits=0;}
            if(++payoutHits>=2 && !payoutLocked){
                payoutLocked=true;Settlement();
                CashEvent("Payout",payout,null);
                sessionWins++;lastCash="Paid "+Dollar(payout);UpdateStrip();body.Invalidate();
            }
        }
    }
    void ProcessTray(string counts){
        if(FreshFunds)return;
        if(counts==null || !autoBalance){chipHits=0;UpdateStrip();return;}
        if(counts!=chipCandidate){chipCandidate=counts;chipHits=0;}
        if(++chipHits<2){UpdateStrip();return;}
        int funds=Funds(counts);
        var now=DateTime.UtcNow;
        
        if(waitingForTray){
            if(opening.HasValue && (now-settledAt).TotalSeconds<45){
                int delta=funds-opening.Value;
                CashEvent("Balance change",delta,counts);
                sessionDelta+=delta;
                if(lastCash=="" || !lastCash.StartsWith("Paid "))lastCash="Change "+(delta>0?"+":"")+Dollar(delta);
            }
            opening=funds;waitingForTray=false;
        }else if(!opening.HasValue || (now-lastTray).TotalSeconds>90)opening=funds;
        lastTray=now;
        if(bank!=funds || bankLabel!="Chips" || lastCounts!=counts){
            bank=funds;bankLabel="Chips";lastCounts=counts;Recommendation();
        }
        UpdateStrip();body.Invalidate();
    }
    void ShowPayouts(){
        using(var dialog=new Form{Text="My payouts",ClientSize=new Size(760,465),StartPosition=FormStartPosition.CenterParent,BackColor=ink,ForeColor=white,Font=Font}){
            dialog.Controls.Add(new Label{Bounds=new Rectangle(20,17,722,39),Font=Face(17,true),Text="This session   /   "+sessionWins+" payouts   /   Observed change "+Dollar(sessionDelta)});
            var list=new DarkList{Bounds=new Rectangle(20,62,720,282),View=View.Details,BackColor=ink,ForeColor=white,BorderStyle=BorderStyle.None,FullRowSelect=true,HeaderStyle=ColumnHeaderStyle.Nonclickable};
            list.Columns.Add("Local time",185);list.Columns.Add("Event",155);list.Columns.Add("Amount",130);list.Columns.Add("Chips (1 / 5 / 25 / 50 / 100K)",225);
            if(File.Exists(cashFile))foreach(var line in File.ReadAllLines(cashFile).Skip(1).Reverse()){
                var cols=line.Split(',');long dollars;
                if(cols.Length==4 && long.TryParse(cols[2],out dollars))Row(list,cols[0],cols[1],"$"+dollars.ToString("N0"),cols[3]);
            }
            dialog.Controls.Add(list);
            dialog.Controls.Add(new Label{Bounds=new Rectangle(20,353,721,103),ForeColor=muted,Text="Current chip counts    "+(lastCounts??"Waiting for the tray").Replace(",","  /  ")+"\nPayouts copy the yellow You line. Balance changes compare the first stable chip tray before and after a result. Exchanges and missed frames can affect the difference. These are separate measures. Do not add them together."});
            dialog.ShowDialog(this);
        }
    }
    void TestCash(){
        cashFile=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".csv");
        ProcessHud("1,1,0,0,0",0);ProcessHud("1,1,0,0,0",0);
        if(bank!=6)throw new Exception("Chip total");
        for(int i=0;i<6;i++)ProcessHud(null,210);
        settledAt=DateTime.UtcNow.AddSeconds(-4);
        for(int i=0;i<6;i++)ProcessHud("2,1,0,0,0",0);
        if(sessionWins!=1 || sessionDelta!=1 || File.ReadAllLines(cashFile).Length!=3)throw new Exception("Duplicate payout or balance error");
        var t=lastTray;
        for(int i=0;i<30;i++)if(NeedTray(true,t.AddSeconds(i)))throw new Exception("Repeated tray scan");
        ProcessHud("0,0,0,0,0",0);
        if(bank!=7 || !FreshFunds)throw new Exception("Mid-round change");
        NeedTray(false,t.AddSeconds(30));
        if(!FreshFunds)throw new Exception("Timer flicker");
        NeedTray(false,t.AddSeconds(32));
        if(!NeedTray(true,t.AddSeconds(36)))throw new Exception("New countdown");
        ProcessHud("0,0,0,0,0",0);
        if(FreshFunds || overlayLine.Contains("Hit "))throw new Exception("Unconfirmed balance");
        ProcessHud("0,0,0,0,0",0);
        if(bank!=0 || !FreshFunds || !stripText.Text.Contains("Round start $0") || !overlayLine.Contains("No chips available"))throw new Exception("Empty tray");
        Settlement();
        ProcessHud(null,0);
        if(FreshFunds || !overlayLine.Contains("Checking balance"))throw new Exception("Tray hidden");
        File.Delete(cashFile);
    }
}












