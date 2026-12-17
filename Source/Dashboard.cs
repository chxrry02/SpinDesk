using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
partial class SpinDesk {
    Analytics engineStats=new Analytics();
    Million lab=new Million();
    int historical,page,historyId,windowIndex=2,style,model,modeIndex;
    int bank=0;
    string bankLabel="Manual",overlayLine="",warning="";
    Button[] tabs=new Button[5];
    Panel body;
    readonly string[] styles={"Strategy stakes","Flat $10K per pick","Max stake"};
    const int HotTrioMode=10;
    const int SprintMode=11;
    const int ColorMode=12;
    const int MartingaleMode=13;
    readonly string[] modes={"Balanced","Adaptive","Steady Growth","Two bets","Corner","Contrarian","D'Alembert","Paroli","Coverage","Random color","Hot Trio","Corner Sprint","Color Double","Martingale"};
    bool Doubling {get{return modeIndex==ColorMode || modeIndex==MartingaleMode;}}
    static readonly int[] martingaleStarts={1,2,3,5};
    int colorBase=1,martingaleBase=1,fixedSide;
    int baseStake {get{return modeIndex==MartingaleMode?martingaleBase:colorBase;}}
    string BaseText {get{return "$"+baseStake+"K";}}
    string[] DoubleOptions {get{return modeIndex==MartingaleMode?
        new[]{"Red","Black"}.SelectMany(side=>martingaleStarts.Select(k=>side+" / $"+k+"K start")).ToArray():
        new[]{"$1K start","$2K start","$3K start"};}}
    int DoubleIndex {get{return modeIndex==MartingaleMode?fixedSide*martingaleStarts.Length+Array.IndexOf(martingaleStarts,martingaleBase):colorBase-1;}}
    void ChooseDouble(int i){
        if(modeIndex==MartingaleMode){
            martingaleBase=martingaleStarts[i%martingaleStarts.Length];
            fixedSide=i/martingaleStarts.Length;
        }else colorBase=i+1;
        ResetDouble();Recommendation();UpdateStrip();
    }
    void SelectMode(int index){
        if(index!=modeIndex){modeIndex=index;ResetDouble();}
        Recommendation();UpdateStrip();
    }
    int doubleStake=1,chosenSide=-1,pendingSide=-1;
    void ResetDouble(){doubleStake=baseStake;chosenSide=pendingSide=-1;}
    void SettleDouble(int n){
        if(pendingSide<0)return;
        doubleStake=Million.Side(n)==pendingSide?baseStake:doubleStake*2;
        pendingSide=-1;
    }
    void ColorDouble(){
        var recent=lab.Spins.Skip(Math.Max(0,lab.Spins.Count-10)).Select(Million.Side).ToArray();
        int reds=recent.Count(x=>x==0),blacks=recent.Count(x=>x==1);
        int last=recent.Length==0?2:recent.Last();
        int run=last==2?0:recent.Reverse().TakeWhile(x=>x==last).Count();
        if(modeIndex==MartingaleMode)chosenSide=fixedSide;
        else if(run>=3)chosenSide=1-last;
        else if(chosenSide<0)chosenSide=reds>blacks?1:0;
        string color=chosenSide==0?"Red":"Black";
        string reason=run>=3?run+" "+(last==0?"reds":"blacks")+" in a row":reds+" red / "+blacks+" black in last "+recent.Length;
        string stop=doubleStake>200?"Tile limit reached":doubleStake>bank-reserve?"Above available balance after reserve":"";
        if(stop=="" && autoBalance){
            int left=doubleStake;
            int[] values={1,5,25,50,100},counts=lastCounts.Split(',').Select(int.Parse).ToArray();
            for(int i=4;i>=0;i--)left-=Math.Min(counts[i],left/values[i])*values[i];
            if(left!=0)stop="Need exact chips";
        }
        pendingSide=stop==""?chosenSide:-1;
        tip.Text=stop==""?color+"   "+Dollar(doubleStake):"Skip   "+Dollar(doubleStake);
        string note=stop==""?reason:stop;
        if(modeIndex==MartingaleMode && stop=="")note="Fixed "+color+"   /   "+BaseText+" start";
        detail.Text=note+"\nVirtual bets   /   "+(modeIndex==MartingaleMode?"Fixed "+color:"Switch after 3 in a row")+"\nWin resets to "+BaseText+"   /   Loss doubles";
        overlayLine=tip.Text+"    /    "+note+"\nVirtual   /   "+(stop==""?"Win "+BaseText+" next   /   Loss "+(doubleStake>100?"stops":Dollar(doubleStake*2)+" next"):"Reset in Overview or wait for funds");
    }
    Dictionary<string,Million.Simulation[]> ranking=new Dictionary<string,Million.Simulation[]>();
    Dictionary<string,Million.Simulation[]> sims=new Dictionary<string,Million.Simulation[]>();
    int cap=200,completedCap=200;
    int simulationId,simCount,seed=871;
    bool simBusy;
    string simError="";
    void InitDashboard(){
        string[] titles={"Overview","Strategies","Simulator","Analytics","History"};
        for(int i=0;i<5;i++){
            int j=i;
            tabs[i]=Btn(titles[i],12,116+49*i,168,()=>{page=j;Render();});
            tabs[i].Height=43;
            ((SoftButton)tabs[i]).IconCode=new[]{"\uE80F","\uE9D2","\uE768","\uE9D9","\uE81C"}[i];
            rail.Controls.Add(tabs[i]);
        }
        body=new Surface{Bounds=new Rectangle(216,79,960,580),BackColor=ink};
        body.Paint+=PaintPage;
        Controls.Add(body);
    }
    Label Caption(string text,int y,int h=30,int size=14,int x=0,int w=748,bool accent=false){
        var l=TextAt(text,x,y,w,h,size,accent?mint:Color.White);
        body.Controls.Add(l);return l;
    }
    void ActionAt(string text,int x,int y,int w,Action a,bool accent=false){
        body.Controls.Add(Btn(text,x,y,w,a,accent));
    }
    void OptionMenu(string[] names,int current,int x,int y,int w,Action<int> change){
        var pop=new ContextMenuStrip{Font=Font,ShowImageMargin=false};
        var button=Btn(names[current]+"   \u25be",x,y,w,()=>{});
        button.Height=30;
        body.Controls.Add(button);
        for(int j=0;j<names.Length;j++){
            int choice=j;
            pop.Items.Add(names[j],null,(o,e)=>BeginInvoke(new Action(()=>{change(choice);Render();})));
        }
        button.Click+=(o,e)=>pop.Show(button,new Point(0,button.Height));
        button.Disposed+=(o,e)=>pop.Dispose();
    }
    void WindowOptionMenu(int x,int y){
        OptionMenu(Million.Windows.Select(w=>w==0?"All spins":"Last "+w).ToArray(),windowIndex,x,y,126,i=>windowIndex=i);
    }
    ListView Grid(string[] labels,int[] widths,int y,int h){
        var g=new DarkList{View=View.Details,Bounds=new Rectangle(0,y,748,h),Font=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel),FullRowSelect=true,MultiSelect=false,BackColor=ink,ForeColor=Color.White,BorderStyle=BorderStyle.None,HeaderStyle=ColumnHeaderStyle.Nonclickable,HideSelection=false};
        for(int i=0;i<labels.Length;i++)g.Columns.Add(labels[i],widths[i]);
        body.Controls.Add(g);return g;
    }
    void Row(ListView g,params string[] data){
        var row=new ListViewItem(data){BackColor=g.Items.Count%2==0?panel:Hex(0x242435)};
        g.Items.Add(row);
    }
    IEnumerable<Million.Track> Current(){return lab.Tracks.Where(t=>t.W==Million.Windows[windowIndex]);}
    string Ratio(int n,int d){return d==0?"-":(n/(double)d).ToString("0.0");}
    string Dollar(int k){return Million.Money(k);}
    bool skipWarmup;
    void ToggleWarmup(){
        skipWarmup=!skipWarmup;
        Recommendation();UpdateStrip();Render();
    }
    int Goal {get{return modeIndex==SprintMode?200:(modeIndex==0 || modeIndex>=3)?(bank<200?200:bank<300?300:bank<500?500:1000):1000;}}
    string GoalText {get{return Goal==1000?"$1M":"$"+Goal+"K";}}
    static int BalancedStake(int funds,int recorded){
        int cap=funds>=500?100:funds>=200?50:25;
        int phase=recorded%5;
        int stake=Math.Min(cap,funds*(phase==0?25:15)/100);
        if(phase==4 && funds>=20)return Math.Min(cap,funds/10)/2*2;
        return stake;
    }
    void BalancedPlay(){
        int stake=BalancedStake(bank,spins.Count);
        if(bank>=1000 || stake==0 || spins.Count<5){
            tip.Text=bank>=1000?"Target reached":"Skip";
            detail.Text=bank>=1000?"$1M milestone reached. No further bet suggested.":stake==0?"The current stake limit is below one $1K chip.":"Waiting for five recorded spins.";
            overlayLine=tip.Text+"    /    "+Dollar(bank)+" "+bankLabel;
            return;
        }
        bool pair=spins.Count%5==4 && bank>=20;
        int id=pair?0:6;
        var rule=lab.Tracks.First(x=>x.W==20 && x.Id==id);
        string pick=pair?string.Join(" + ",rule.Set.Take(2)):rule.Pick;
        string kind=pair?"Two numbers":"Dozen";
        int multiplier=pair?18:3;
        string amount=pair?Dollar(stake/2)+" each ($"+stake+"K total)":Dollar(stake)+" total";
        string payout=multiplier+"x return";
        string chance=((pair?2:12)/37.0).ToString("P1");
        int end=bank+stake*(multiplier-1);
        tip.Text=kind+"   "+pick;
        detail.Text=amount+"   /   "+payout+"\nHit "+Dollar(end)+"    Miss "+Dollar(bank-stake)+"\nExperimental   /   "+chance+" fair hit rate";
        overlayLine=kind+" "+pick+"    "+amount+"    "+payout+"\nHit "+Dollar(end)+"    Miss "+Dollar(bank-stake)+"    "+chance+" fair    "+bankLabel;
    }
    static readonly string balancedSummary=BalancedSimulation();
    static string BalancedSimulation(){
        var random=new Random(307);
        int doubles=0,triples=0,stops=0;
        for(int attempt=0;attempt<10000;attempt++){
            int funds=100;
            bool doubled=false,tripled=false;
            for(int i=0;i<200;i++){
                int stake=BalancedStake(funds,i);
                if(stake==0)break;
                bool pair=i%5==4 && funds>=20;
                funds-=stake;
                if(random.Next(37)<(pair?2:12))funds+=stake*(pair?18:3);
                if(!doubled && funds>=200){doubled=true;doubles++;}
                if(!tripled && funds>=300){triples++;tripled=true;}if(funds>=1000)break;
            }
            if(funds<7)stops++;
        }
        return string.Format("Reached $200K   {0:P1}       Reached $300K   {1:P1}       Below $7K   {2:P1}",doubles/10000.0,triples/10000.0,stops/10000.0);
    }
    static void TestBalanced(){
        if(corners.Length!=22 || corners.Any(a=>a.Last()>36) || ComboPaid(1,10,2)!=25 || ComboPaid(1,10,1)!=15 || ComboPaid(1,10,13)!=10 || ComboPaid(1,10,0)!=0)throw new Exception("Table bets");
        for(int start=0;start<5;start++){
            int funds=100;
            for(int i=0;i<4;i++)funds-=BalancedStake(funds,start+i);
            if(funds<=0)throw new Exception("Four-spin exposure");
        }
        for(int funds=1;funds<=1000;funds++)for(int n=0;n<5;n++){
            int stake=BalancedStake(funds,n);
            if(stake>(funds>=500?100:funds>=200?50:25) || stake*4>funds)throw new Exception("Bet cap");
        }
        if(BalancedStake(100,4)!=10 || BalancedStake(100,0)!=25 || BalancedStake(199,0)!=25 || BalancedStake(200,0)!=50 || BalancedStake(499,0)!=50 || BalancedStake(500,0)!=100)throw new Exception("Bet schedule");
    }
    int pairChoice;
    static readonly string[] pairs={"Auto combination","Black + 1st 12","Black + 2nd 12","Black + 3rd 12","Red + 1st 12","Red + 2nd 12","Red + 3rd 12"};
    static readonly int[][] corners=Enumerable.Range(1,32).Where(i=>i%3!=0).Select(i=>new[]{i,i+1,i+3,i+4}).ToArray();
    static int ComboPaid(int choice,int stake,int n){
        bool color=n!=0 && Million.Side(n)==(choice<=3?1:0);
        bool dozen=n!=0 && (n-1)/12==(choice-1)%3;
        return (color?2*((stake+1)/2):0)+(dozen?3*(stake/2):0);
    }
    void TablePlay(){
        bool corner=modeIndex==4;
        int stake=BalancedStake(bank,spins.Count);
        if(spins.Count<5 || stake<(corner?1:2) || bank>=1000){
            tip.Text=bank>=1000?"Target reached":"Skip";
            detail.Text=bank>=1000?"$1M milestone reached.":spins.Count<5?"Waiting for five results.":"Stake limit is too low for this play.";
            overlayLine=tip.Text;return;
        }
        var recent=lab.Spins.Skip(Math.Max(0,spins.Count-20)).ToArray();
        int remaining=bank-stake;
        if(corner){
            var set=corners.OrderByDescending(a=>recent.Count(n=>a.Contains(n))).First();
            tip.Text=string.Join(" / ",set);
            detail.Text="One "+Dollar(stake)+" chip stack at the shared corner\nHit "+Dollar(remaining+9*stake)+"   Miss "+Dollar(remaining)+"\n9x standard return   /   4 of 37 pockets";
            overlayLine="Corner "+string.Join(", ",set)+"    "+Dollar(stake)+" total at intersection\nHit "+Dollar(remaining+9*stake)+"    Miss "+Dollar(remaining)+"    9x assumed";
        }else{
            int choice=pairChoice==0?Enumerable.Range(1,6).OrderByDescending(i=>recent.Sum(n=>ComboPaid(i,stake,n))).First():pairChoice;
            string color=choice<=3?"Black":"Red";
            string dozen=pairs[choice].Split('+')[1].Trim();
            int a=(stake+1)/2,b=stake/2;
            string split=color+" "+Dollar(a)+"   +   "+dozen+" "+Dollar(b);
            string amounts=color+" only "+Dollar(remaining+2*a)+"   Dozen only "+Dollar(remaining+3*b);
            string both="Both "+Dollar(remaining+2*a+3*b)+"   Miss "+Dollar(remaining);
            tip.Text=pairs[choice];
            detail.Text=split+"\n"+amounts+"\n"+both;
            overlayLine=split+"    Total "+Dollar(stake)+"\n"+amounts+"   "+both;
        }
    }
    static int SprintStake(int funds,int floor,string counts){
        if(funds>=200 || funds<=floor)return 0;
        int target=(200-funds+7)/8;
        int[] chips=counts==null?new[]{funds,0,0,0,0}:counts.Split(',').Select(int.Parse).ToArray();
        int[] values={1,5,25,50,100};
        int best=0;
        for(int stake=1;stake<=funds-floor;stake++){
            int left=stake;
            for(int i=4;i>=0;i--)left-=Math.Min(chips[i],left/values[i])*values[i];
            if(left!=0)continue;
            best=stake;
            if(best>=target)break;
        }
        return best;
    }
    void SprintPlay(){
        int amount=SprintStake(bank,reserve,autoBalance?lastCounts:null);
        if(amount==0){
            tip.Text=bank>=200?"Target reached":"Skip";
            detail.Text=bank>=200?"Reached $200K. Sprint stopped.":"No chip fits above the "+Dollar(reserve)+" reserve.";
            overlayLine=tip.Text+"    "+detail.Text;return;
        }
        var recent=lab.Spins.Skip(Math.Max(0,lab.Spins.Count-20)).ToArray();
        var box=corners.OrderByDescending(a=>recent.Count(n=>a.Contains(n))).First();
        tip.Text="Corner "+string.Join(", ",box);
        string wager=Dollar(amount)+(amount==bank?" ALL IN":"")+" at intersection";
        string outcomes="Hit "+Dollar(bank+8*amount)+"    Miss "+Dollar(bank-amount)+"    4/37 fair";
        detail.Text=wager+"\n"+outcomes+"\n9x assumed   /   "+Dollar(reserve)+" reserve";
        overlayLine=tip.Text+"    "+wager+"\n"+outcomes;
    }
    void Recommendation(){
        if(!FreshFunds || bank<=0){
            tip.Text=FreshFunds?"No chips available":"Checking balance";
            detail.Text=FreshFunds?"Your chip tray is empty. Suggestions are paused.":"Suggestions are paused until the chip tray is confirmed. You can also set a manual balance in Edit.";
            overlayLine="Skip   /   "+tip.Text;
            return;
        }
        bool early=skipWarmup && spins.Count<100;
        if(Doubling){ColorDouble();return;}
        if(modeIndex==SprintMode){SprintPlay();return;}
        if(modeIndex>=5){
            bool trio=modeIndex==HotTrioMode;
            var rTest=combined.Rows[trio?0:modeIndex+8];
            if(combined.Age==100 || rTest.Frozen)rTest=new Runner{Id=rTest.Id};
            var plan=rTest.Next(lab,bank,reserve);
            tip.Text=plan.Stake==0?"Skip":plan.Label;
            if(trio){
                detail.Text=plan.Stake==0?(lab.Spins.Count<5?"Waiting for 5 spins":"Need "+Dollar(reserve+3)+" including reserve"):
                    Dollar(plan.Stake/3)+" each   /   "+Dollar(plan.Stake)+" total\nLast "+Math.Min(20,lab.Spins.Count)+" spins   /   "+Dollar(reserve)+" reserve";
                overlayLine=tip.Text+"    "+detail.Text;
                return;
            }
            detail.Text=plan.Stake==0?"No qualifying bet above the reserve.":Dollar(plan.Stake)+" total   /   "+Dollar(reserve)+" reserve\nExperimental   /   Virtual progression";
            overlayLine=tip.Text+"    "+detail.Text;
            return;
        }
        if(modeIndex>=3 && (spins.Count>=100 || early)){TablePlay();return;}
        var t=lab.Choice;
        if(early){
            t=lab.Tracks.Where(x=>x.Score.N>=20).OrderByDescending(x=>x.Rank())
                .ThenBy(x=>x.W==20?0:1).FirstOrDefault();
            if(t!=null && t.Set==null)t=null;
        }
        var r=engineStats.Selected;
        string play="",source="",evidence="Experimental";
        int size=0,stake=0;
        if(modeIndex==0 && (spins.Count>=100 || early)){
            BalancedPlay();return;
        }
        if(spins.Count>=100 || (early && t!=null)){
            if(modeIndex==1 && r!=null){
                source=r.Name;play=r.Pick;size=r.Size;evidence="Supported by past trials";
                stake=Math.Min(3,bank*3/100);stake-=stake% (size<=5?size:1);
            }else if(modeIndex==2){
                t=lab.Tracks.Where(x=>x.W==20 && x.Size==18 && x.Set!=null).OrderByDescending(x=>x.Rank()).First();
                source=t.Name;play=t.Pick;size=18;stake=Math.Min(bank,Math.Max(1,bank/20));
            }else if(t!=null){
                source=t.Name+" / "+Million.Window(t.W);play=t.Pick;size=t.Size;
                stake=Math.Min(3,bank*3/100);if(size==3)stake-=stake%3;
            }
        }
        if(size==0 || stake==0 || bank>=1000){
            tip.Text=bank>=1000?"Target reached":size==0?"Learning   "+spins.Count+" / 100":"Check bankroll";
            detail.Text=bank>=1000?"Set the next starting balance in Overview.":size==0?"Simulations are running. Suggestions start at 100 recorded spins.\nIndependent spins have no predictable pattern.":"Balance is below the simulated minimum.";
            if(early && size==0 && bank<1000){
                tip.Text="Skip";
                detail.Text=lab.Tracks.Any(x=>x.Score.N>=20)?"The leading strategy has no pick this round. Checking again after the next spin.":"No strategy has 20 scored bets yet. Checking again after the next spin.";
            }
            overlayLine=tip.Text+"    /    "+Dollar(bank)+"    /    "+bankLabel;
            return;
        }
        int end=bank-stake+stake*36/size;
        string amount=size<=5?Dollar(stake/size)+" each":Dollar(stake);
        tip.Text=play;
        detail.Text=source+"   /   "+evidence+"\n"+amount+"   /   If hit "+Dollar(end)+"\nFair hit rate "+(size/37.0).ToString("P1")+"   /   "+(stake==bank?"Full balance at risk":Dollar(bank)+" available");
        overlayLine=source+"   "+play+"    "+amount+"    Hit "+Dollar(end)+"\n"+evidence+"    /    "+Dollar(bank)+" "+bankLabel;
    }
    void DrawScores(){
        Recommendation();Render();
        if(Visible && spins.Count>=6 && !simBusy && (simCount==0 || spins.Count-simCount>=20 || simCount>spins.Count))RunSimulation();
    }
    void Render(){
        body.SuspendLayout();
        while(body.Controls.Count>0)body.Controls[0].Dispose();
        for(int i=0;i<tabs.Length;i++){tabs[i].BackColor=i==page?Hex(0x26314b):panel;tabs[i].ForeColor=i==page?blue:muted;}
        body.Bounds=page==0?new Rectangle(216,79,960,580):new Rectangle(216,91,960,552);
        if(page==0)Overview();
        if(page==1)Strategies();
        if(page==2)Simulator();
        if(page==3)AnalyticsPage();
        if(page==4)HistoryPage();
        if(page!=0){
            foreach(Control control in body.Controls){
                var list=control as ListView;
                if(list!=null){
                    list.Width=960;
                    int space=960-(list.Items.Count>14?SystemInformation.VerticalScrollBarWidth:0);
                    int sum=list.Columns.Cast<ColumnHeader>().Sum(h=>h.Width);
                    int used=0;
                    foreach(ColumnHeader header in list.Columns){
                        header.Width=header.Index==list.Columns.Count-1?space-used:header.Width*space/sum;
                        used+=header.Width;
                    }
                }else if(control.Left>0 && control.Left>=600)control.Left+=210;
                else if(control.Width>690)control.Width=956;
                else if(page==3 && control.Width==70){control.Left=control.Left/74*96;control.Width=90;}
            }
        }
        body.ResumeLayout();body.Invalidate();
    }
    void Overview(){
        if(modeIndex==SprintMode || Doubling)ReserveMenu(544,10);
        if(Doubling){
            OptionMenu(DoubleOptions,DoubleIndex,345,10,186,ChooseDouble);
            ActionAt("Reset "+BaseText,791,83,151,()=>{ResetDouble();Recommendation();UpdateStrip();body.Invalidate();});
        }
        if(spins.Count<100 && !Doubling)ActionAt(skipWarmup?"Resume warm-up":"Skip warm-up",791,83,151,ToggleWarmup,!skipWarmup);
        if(modeIndex==3)OptionMenu(pairs,pairChoice,544,10,199,i=>{pairChoice=i;Recommendation();UpdateStrip();});
        OptionMenu(modes,modeIndex,754,10,206,SelectMode);
        ActionAt("Edit",215,85,69,EditBalance);
        ActionAt("View all",252,377,89,()=>{page=1;oldStats=false;Render();});
        OptionMenu(new[]{"Double","Triple"},byTriple?1:0,354,377,126,i=>byTriple=i==1);
        ActionAt("New board",Doubling?197:386,8,135,NewBoard);
        OptionMenu(Million.Names,plotted,768,377,174,i=>plotted=i);
        ActionAt("History  \u203a",834,252,108,()=>{page=4;Render();});
        foreach(Control ctl in body.Controls){
            if(ctl.Top>70){ctl.Height=30;((SoftButton)ctl).OnCard=true;}
        }
    }
    void FullBoard(){
        using(var d=new Form{Text="Virtual leaderboard",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(814,460),BackColor=ink,ForeColor=white,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            d.Controls.Add(new Label{Text="Virtual leaderboard    /    "+(windowIndex==5?"All spins":"Last "+Million.Windows[windowIndex]+" window"),Font=Face(21,true),Bounds=new Rectangle(24,20,760,39)});
            var list=new DarkList{View=View.Details,Bounds=new Rectangle(24,67,766,310),BackColor=ink,ForeColor=white,FullRowSelect=true,BorderStyle=BorderStyle.None,HeaderStyle=ColumnHeaderStyle.Nonclickable,Font=Face(13)};
            string[] heads={"Strategy","Bankroll","$1M runs","Resets","Spins / win","Won in","Net $K"};
            int[] widths={155,125,95,86,105,90,110};
            for(int i=0;i<heads.Length;i++)list.Columns.Add(heads[i],widths[i]);
            foreach(var t in Current().OrderByDescending(x=>x.Success).ThenByDescending(x=>x.Bank))
                Row(list,t.Name,Dollar(t.Bank),t.Success+"",t.Resets+"",Ratio(t.Log.Count,t.Success),Ratio(t.WonLength,t.Success),t.Net.ToString("+#;-#;0"));
            d.Controls.Add(list);
            d.Controls.Add(new Label{Text="Each attempt starts at $100K and resets at $1M, insufficient funds or 200 spins.\nSpins per win includes failed attempts. Won in counts successful attempts only.",Bounds=new Rectangle(24,391,765,59),ForeColor=muted});
            d.ShowDialog(this);
        }
    }
    void EditBalance(){
        using(var d=new Form{Text="Bankroll",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(364,214),BackColor=panel,ForeColor=white,Font=Font,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var amount=new NumericUpDown{Bounds=new Rectangle(22,61,316,33),Font=Face(18),Minimum=0,Maximum=1000000,ThousandsSeparator=true,Value=bank,BackColor=tile,ForeColor=white};
            var read=new CheckBox{Bounds=new Rectangle(22,103,322,32),Text="Read available chips from screen",Checked=autoBalance};
            amount.ValueChanged+=(o,e)=>read.Checked=false;
            d.Controls.Add(new Label{Text="Balance in thousands of dollars",Bounds=new Rectangle(22,23,322,30)});
            d.Controls.Add(amount);d.Controls.Add(read);
            d.Controls.Add(Btn("Reset to $100K",22,152,151,()=>{amount.Value=100;read.Checked=false;}));
            var save=Btn("Save",189,152,149,()=>d.DialogResult=DialogResult.OK,true);
            d.Controls.Add(save);d.AcceptButton=save;
            if(d.ShowDialog(this)==DialogResult.OK){
                bank=(int)amount.Value;autoBalance=read.Checked;bankLabel="Manual";ResetTray();opening=null;lastCounts=null;
                DrawScores();UpdateStrip();
            }
        }
    }
    void Strategies(){
        if(!oldStats){RacePage();return;}
        ActionAt("Competition",307,0,140,()=>{oldStats=false;Render();});
        ActionAt("$1M runs",457,0,118,FullBoard);
        Caption("Strategy comparison",0,40,23,0,300);WindowOptionMenu(618,7);
        Caption("Legacy $1M simulations use separate stakes. New counts exclude the original history.",43);
        var g=Grid(new[]{"Rule","Next","Bets","Hit %","Fair","95% range","New","Net $K"},new[]{116,125,55,67,68,116,85,85},83,319);
        foreach(var t in Current()){
            var fresh=t.Log.Skip(historical).Where(e=>e.Stake>0).ToArray();
            Row(g,t.Name,t.Pick,t.Score.N+"",t.Score.Rate,(t.Size/37.0).ToString("P1"),t.Score.Range,fresh.Count(e=>e.Hit)+"/"+fresh.Length,t.Net+"");
        }
        Caption("Adaptive evidence   /   "+(engineStats.Selected==null?"No rule qualifies":engineStats.Selected.Name),408,30,16,0,745,true);
        Caption("Hot, cold and wheel picks cover three pockets. Hybrid combines frequency, wheel clusters and transitions. Flat and progressive test red with different stakes. Random is a seeded baseline.\nRanges describe past accuracy. A leading strategy can still lose on an independent wheel.",442,80);
    }
    bool autoBalance=true;
    async void RunSimulation(){
        if(simBusy || spins.Count<6)return;
        simBusy=true;simError="";
        int id=++simulationId,n=spins.Count,s=seed,limit=cap;
        var tracks=lab.Tracks.ToArray();
        var snapshots=tracks.Select(t=>t.Log.ToArray()).ToArray();
        if(page==2)Render();
        try{
            var results=await Task.Run(()=>{
                var output=new Dictionary<string,Million.Simulation[]>();
                foreach(int w in Million.Windows)for(int m=0;m<2;m++)for(int st=0;st<3;st++){
                    var rows=new List<Million.Simulation>();
                    for(int j=0;j<tracks.Length;j++)if(tracks[j].W==w)
                        rows.Add(Million.Simulate(tracks[j],snapshots[j],m==0,st,s+tracks[j].Size,10000,limit));
                    output[w+"/"+m+"/"+st]=rows.OrderBy(r=>r.Cost).ToArray();
                }
                return output;
            });
            if(IsDisposed || id!=simulationId)return;
            sims=results;simCount=n;completedCap=limit;if(limit==200)ranking=results;Recommendation();UpdateStrip();body.Invalidate();
        }catch(Exception ex){simError=ex.Message;}
        finally{if(id==simulationId){simBusy=false;if(!IsDisposed && page==2)Render();}}
    }
    bool legacySims;
    void Simulator(){
        ActionAt(legacySims?"Balanced":"$1M runs",473,2,123,()=>{legacySims=!legacySims;Render();});
        if(!legacySims){
            Caption("Balanced simulation",0,40,23,0,450);
            Caption("10,000 attempts starting at $100K on a fair single-zero wheel",60,35,16);
            Caption(balancedSummary,114,58,18,0,748,true);
            Caption("Up to 200 spins, ending at $1M or a skip. Caps are $25K below $200K, $50K from $200K and $100K from $500K. Milestones count even if funds later fall.",186,78,15);
            Caption("Four spins out of five",284,34,18,0,745,true);
            Caption("One dozen returns 3x. Stakes cycle through 25%, 15%, 15%, 15%, subject to the cap.",325);
            Caption("Every fifth spin",380,34,18,0,745,true);
            Caption("At $20K or more, split up to 10% across two numbers for an 18x combined return. Below $20K stay with a dozen. Amounts round down to $1K chips. The per-tile limit is $200K.",422,66);
            return;
        }
        Caption("$1M runs   /   10,000 attempts per rule",0,39,21,0,450);
        ActionAt(simBusy?"Running...":"Run again",608,2,138,()=>{if(!simBusy){seed++;RunSimulation();}},true);
        OptionMenu(new[]{"Fair wheel","Historical blocks"},model,0,53,195,i=>model=i);
        OptionMenu(styles,style,211,53,227,i=>style=i);WindowOptionMenu(454,53);
        ActionAt(cap+" spins",596,49,151,()=>{if(!simBusy && spins.Count>=6){cap=cap==200?20:200;RunSimulation();}});
        Caption(simError!=""?simError:spins.Count<6?"Need six recorded spins":(simBusy?"Computing   /   ":"")+"Simulation through spin "+simCount+"    /    $100K start    /    "+completedCap+"-spin cap    /    Standard payouts",84,34,14,0,744,true);
        var g=Grid(new[]{"Strategy","$1M rate","Wins","Spins / win","Won in","Resets / win"},new[]{155,105,89,126,90,147},126,305);
        Million.Simulation[] rows;
        if(sims.TryGetValue(Million.Windows[windowIndex]+"/"+model+"/"+style,out rows))
            foreach(var x in rows)Row(g,x.Name,(x.Wins/(double)x.Attempts).ToString("P2"),x.Wins+"",Ratio(x.Length,x.Wins),Ratio(x.WinLength,x.Wins),Ratio(x.Attempts-x.Wins,x.Wins));
        Caption(model==0?"Fair wheel redraws each bet at its coverage odds. Same coverage and staking can tie.":"Historical blocks replay recorded virtual hits and misses from random starts, wrapping at the end.",433,42);
        Caption("Both preserve passes and count failed spins. Rates are per attempt. Reusing short histories can exaggerate results. Use the spins button to switch between 20 and 200.",476,50);
    }
    void AnalyticsPage(){
        Caption("Pocket frequency",0,42,24);WindowOptionMenu(618,7);
        int w=Million.Windows[windowIndex];var numbers=lab.Spins.Skip(w==0?0:Math.Max(0,spins.Count-w)).ToArray();
        var counts=Million.Pockets.Select(i=>numbers.Count(x=>x==i)).ToArray();
        Caption("Wheel order clockwise from zero    /    Brighter cells indicate more hits",46);
        for(int i=0;i<37;i++){
            int num=Million.Wheel[i],v=counts[num];
            var l=Caption(num+"\n"+v+(v==1?" hit":" hits"),86+i/10*60,55,13,i%10*74,70);
            l.TextAlign=ContentAlignment.MiddleCenter;
            l.BackColor=Color.FromArgb(28,43+95*v/Math.Max(1,counts.Max()),60+44*v/Math.Max(1,counts.Max()));
        }
        int[] follows=numbers.Skip(1).Where((x,i)=>numbers[i]==numbers.Last()).ToArray();
        Caption("After "+(spins.LastOrDefault()??"-")+"   /   "+(follows.Length==0?"No transitions yet":string.Join("     ",follows.GroupBy(x=>x).OrderByDescending(x=>x.Count()).Take(7).Select(x=>x.Key+"  x"+x.Count()))),330,43,16,0,747,true);
        Caption("All spins   /   "+engineStats.Bias(),379,48);
        Caption("Strongest recent pocket counts    "+string.Join("     ",Million.Pockets.OrderByDescending(i=>counts[i]).Take(5).Select(i=>i+" ("+counts[i]+")")),435);
        Caption("Uneven counts alone do not establish a repeatable bias.",476);
    }
    void HistoryPage(){
        Caption("Spin ledger",0,38,23,0,170);
        ActionAt("My payouts",180,1,145,ShowPayouts,true);
        OptionMenu(Million.Names,historyId,350,6,230,i=>historyId=i);WindowOptionMenu(618,6);
        var t=Current().ElementAt(historyId);
        var g=Grid(new[]{"Spin","Result","Virtual bet","Before","Staked","End","Outcome"},new[]{67,69,131,112,97,115,115},53,365);
        for(int i=spins.Count-1;i>=0;i--){
            var e=t.Log[i];
            Row(g,(i+1)+"",spins[i],e.Pick,Dollar(e.Before),Dollar(e.Stake),Dollar(e.End),e.Stake==0?"Pass":e.Hit?"Hit":"Miss");
        }
        Caption("Select a row and enter the corrected or missing number.",421,30,14,0,490);
        ActionAt("Board history",608,415,138,BoardHistory);
        var edit=new NumericUpDown{BackColor=tile,ForeColor=white,Minimum=0,Maximum=36,Bounds=new Rectangle(0,469,78,30)};
        body.Controls.Add(edit);
        g.SelectedIndexChanged+=(o,e)=>{if(g.SelectedIndices.Count==1)edit.Value=int.Parse(spins[spins.Count-1-g.SelectedIndices[0]]);};
        Action<bool> change=insert=>{
            if(g.SelectedIndices.Count!=1)return;
            int i=spins.Count-1-g.SelectedIndices[0];
            if(insert){spins.Insert(i,edit.Value.ToString());if(i<historical)historical++;}
            else spins[i]=edit.Value.ToString();
            rounds.Suppress();warning="";Rebuild();Save();
        };
        ActionAt("Replace",96,463,121,()=>change(false));
        ActionAt("Insert before",228,463,151,()=>change(true));
        Caption("All virtual bets recalculate after edits.",463,36,14,400,340,true);
    }
    void LoadScores(){
        pastBoards.Clear();spins.Clear();historical=0;
        if(File.Exists(path))foreach(var row in File.ReadAllLines(path)){
            var parts=row.Split(',');
            if(parts[0]=="reserve"){reserve=parts.Length>1 && parts[1]=="0"?0:parts.Length>1 && parts[1]=="25"?25:50;continue;}
            if(parts[0]=="board"){pastBoards.Add(spins.ToArray());spins.Clear();historical=0;continue;}
            var n=Parse(parts[0]);
            if(n==null || n=="00")continue;
            spins.Add(n);
            if(parts.Length==1 || parts[1]!="new")historical++;
        }
        Rebuild();
    }
    void Rebuild(){
        ResetDouble();
        if(spins.Count==0)skipWarmup=false;
        historical=Math.Min(historical,spins.Count);
        engineStats=new Analytics();
        simulationId++;simBusy=false;simCount=0;sims.Clear();ranking.Clear();cap=200;
        lab=new Million();RebuildContests();
        for(int i=0;i<spins.Count;i++){PushResult(int.Parse(spins[i]),i>=historical);}
    }
    void StoreScores(){
        string temp=path+".tmp";
        var rows=new List<string>{"number,period"};
        if(reserve!=50)rows.Add("reserve,"+reserve);
        foreach(var board in pastBoards){rows.AddRange(board.Select(n=>n+",history"));rows.Add("board,start");}
        File.WriteAllLines(temp,rows.Concat(spins.Select((n,i)=>n+(i<historical?",history":",new"))));
        if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
    }
}



















