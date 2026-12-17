using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Linq;
using System.IO;

partial class SpinDesk {
    // One board per uninterrupted table history. All amounts here are thousands.
    readonly List<string[]> pastBoards=new List<string[]>();
    bool oldStats,byTriple,onlyBoard;
    int reserve=50;
    void ReserveMenu(int x,int y){
        OptionMenu(new[]{"$0K reserve","$25K reserve","$50K reserve"},reserve/25,x,y,157,i=>{reserve=i*25;Rebuild();Save();});
    }
    Contest live,combined;
    Contest ViewRace {get{return onlyBoard?live:combined;}}
    static readonly string[] additions={"Contrarian","D'Alembert","Paroli","Coverage","Random color","Balanced","Two bets","Corner"};
    class Plan {
        public string Label;
        public int Stake;
        public Func<int,int> Return;
        public Plan(string name,int stake,Func<int,int> paid){Label=name;Stake=stake;Return=paid;}
        public static Plan Pass(){return new Plan("Pass",0,n=>0);}
    }
    class Runner {
        public int Id,Funds=100,Double,Triple,Half,DoubleTime,TripleTime,First,Last,Step,Wins,Losses;
        public bool Frozen,HalfFirst;
        public string Name {get{return Id<13?Million.Names[Id]:additions[Id-13];}}
        public string LastBet="Pass";
        public void Reset(){
            Funds=100;Frozen=false;HalfFirst=false;First=Last=Step=Wins=Losses=0;
        }
        public Plan Next(Million m,int funds,int floor){
            int cap=Math.Min(funds-floor,Math.Min(funds/4,funds>=500?100:funds>=200?50:25));
            if(cap<1)return Plan.Pass();
            int count=m.Spins.Count;
            if(Id<13){
                var t=m.Tracks[2*Million.Names.Length+Id];
                var set=t.Set;
                if(Id==9 || Id==10)set=Million.Pockets.Where(i=>Million.Side(i)==0).ToArray();
                if(set==null)return Plan.Pass();
                int bet=Math.Min(cap,Id==10?5<<Math.Min(4,Losses):Id==9?5:15);
                if(set.Length==3)bet-=bet%3;
                if(bet==0)return Plan.Pass();
                return new Plan(Id==9 || Id==10?"Red":t.Pick,bet,n=>set.Contains(n)?bet*36/set.Length:0);
            }
            if(Id==16){
                // Cover two non-overlapping dozens at equal stakes.
                int each=Math.Min(5,cap/2);
                return each==0?Plan.Pass():new Plan("1st + 2nd 12",2*each,n=>n>=1 && n<=24?3*each:0);
            }
            if(Id<18){
                int side=0;
                if(Id==13){
                    int last=m.Spins.LastOrDefault();
                    if(last==0)return Plan.Pass();
                    side=1-Million.Side(last);
                }
                if(Id==17)side=new Random(unchecked(1051+count*314159)).Next(2);
                int stake=Math.Min(cap,Id==14?5*(1+Step):Id==15?5<<Wins:5);
                return new Plan(side==0?"Red":"Black",stake,n=>Million.Side(n)==side?stake*2:0);
            }
            if(count<5)return Plan.Pass();
            int stakeSize=Math.Min(cap,BalancedStake(funds,count));
            if(stakeSize==0)return Plan.Pass();
            var recent=m.Spins.Skip(Math.Max(0,count-20)).ToArray();
            if(Id==19){
                if(stakeSize<2)return Plan.Pass();
                int best=Enumerable.Range(1,6).OrderByDescending(i=>recent.Sum(n=>ComboPaid(i,stakeSize,n))).First();
                return new Plan(pairs[best],stakeSize,n=>ComboPaid(best,stakeSize,n));
            }
            if(Id==20){
                var box=corners.OrderByDescending(a=>recent.Count(n=>a.Contains(n))).First();
                return new Plan(string.Join(",",box),stakeSize,n=>box.Contains(n)?9*stakeSize:0);
            }
            bool pair=count%5==4 && funds>=20;
            var rule=m.Tracks[2*Million.Names.Length+(pair?0:6)];
            var numbers=rule.Set.Take(pair?2:12).ToArray();
            if(pair)stakeSize-=stakeSize%2;
            return new Plan(pair?string.Join(",",numbers):rule.Pick,stakeSize,n=>numbers.Contains(n)?stakeSize*(pair?18:3):0);
        }
        public void Settle(Plan p,int number,int age,int floor){
            if(Frozen)return;
            LastBet=p.Label;
            if(p.Stake==0)return;
            int paid=p.Return(number);
            Funds+=paid-p.Stake;
            bool won=paid>p.Stake;
            Losses=won?0:Losses+1;
            if(Id==14)Step=Math.Max(0,Math.Min(19,Step+(won?-1:1)));
            if(Id==15)Wins=won?(Wins+1)%3:0;
            if(First==0 && Funds<=50)HalfFirst=true;
            if(First==0 && Funds>=200)First=age;
            if(Funds>=300){Last=age;Frozen=true;}
            if(Funds<=floor || Funds<4)Frozen=true;
        }
        public void Finish(){
            if(First>0){Double++;DoubleTime+=First;}
            if(Last>0){Triple++;TripleTime+=Last;}
            if(HalfFirst)Half++;
        }
    }
    class Contest {
        public Runner[] Rows=Enumerable.Range(0,13+additions.Length).Select(i=>new Runner{Id=i}).ToArray();
        public int Age,Completed;
        public void Play(Million prior,int number,int floor){
            if(Age==100){Age=0;foreach(var r in Rows)r.Reset();}
            Age++;
            foreach(var r in Rows){
                if(!r.Frozen)r.Settle(r.Next(prior,r.Funds,floor),number,Age,floor);
                if(Age==100)r.Finish();
            }
            if(Age==100)Completed++;
        }
        public IEnumerable<Runner> Order(bool triple){
            return Rows.OrderByDescending(r=>triple?r.Triple:r.Double).ThenBy(r=>r.Half)
                .ThenBy(r=>triple?r.TripleTime:r.DoubleTime).ThenByDescending(r=>r.Funds);
        }
        public string Rate(int hits){return Completed==0?"-":(hits/(double)Completed).ToString("P1");}
    }
    void PushResult(int n,bool fresh){
        SettleDouble(n);
        live.Play(lab,n,reserve);combined.Play(lab,n,reserve);
        engineStats.Push(n,fresh);lab.Push(n);
    }
    void RebuildContests(){
        combined=new Contest();live=new Contest();
        foreach(var board in pastBoards){
            var prior=new Million();
            foreach(var item in board){
                int n=int.Parse(item);combined.Play(prior,n,reserve);prior.Push(n);
            }
        }
    }
    void NewBoard(){
        bool resume=timer.Enabled;Run(false);
        try{
            if(spins.Count==0)return;
            if(MessageBox.Show("Save this board and start fresh? Previous boards stay in History. All-board competitions keep their virtual bankrolls.","New board",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            ArchiveBoard();
            RefreshStats();
        }catch(IOException ex){MessageBox.Show(ex.Message);}
        catch(UnauthorizedAccessException ex){MessageBox.Show(ex.Message);}
        finally{if(resume)Run(true);}
    }
    void ArchiveBoard(){
        int oldHistorical=historical;
        pastBoards.Add(spins.ToArray());spins.Clear();historical=0;
        try{StoreScores();}catch{
            spins.AddRange(pastBoards.Last());pastBoards.RemoveAt(pastBoards.Count-1);historical=oldHistorical;throw;
        }
        rounds=new RoundReader();warning=lastCash="";pendingPayout=waitingForTray=false;awayFrames=onTable=0;
        opening=null;ResetTray();lastCounts=null;pairChoice=0;
        Rebuild();
    }
    void BoardHistory(){
        using(var d=new Form{Text="Board history",StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(790,410),BackColor=ink,ForeColor=white,Font=Font}){
            var picker=new ListBox{Bounds=new Rectangle(18,18,200,370),BackColor=panel,ForeColor=white};
            var results=new TextBox{Bounds=new Rectangle(230,18,540,370),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,BackColor=panel,ForeColor=white};
            var boards=pastBoards.Concat(new[]{spins.ToArray()}).ToArray();
            for(int i=0;i<boards.Length;i++)picker.Items.Add("Board "+(i+1)+(i==boards.Length-1?" (current)":"")+"  /  "+boards[i].Length);
            picker.SelectedIndexChanged+=(o,e)=>{if(picker.SelectedIndex>=0)results.Text="Oldest first\r\n\r\n"+string.Join("   ",boards[picker.SelectedIndex]);};
            picker.SelectedIndex=boards.Length-1;d.Controls.Add(picker);d.Controls.Add(results);d.ShowDialog(this);
        }
    }
    void RacePage(){
        var c=ViewRace;
        Caption("Bankroll competition",0,40,23,0,310);
        OptionMenu(new[]{"Double","Triple"},byTriple?1:0,347,4,106,i=>byTriple=i==1);
        OptionMenu(new[]{"All boards","This board"},onlyBoard?1:0,464,4,134,i=>onlyBoard=i==1);
        ActionAt("Legacy stats",608,1,138,()=>{oldStats=true;Render();});
        Caption(c.Completed+" completed rounds    /    "+c.Age+" of 100 spins    /    $100K start    /    $"+reserve+"K reserve    /    Recorded results only",47,29,14,0,747,true);
        var g=Grid(new[]{"Rule","Bank","Next test","2x","3x","Half first","Avg to 2x","Avg to 3x"},new[]{124,81,147,65,65,84,82,82},86,315);
        foreach(var r in c.Order(byTriple)){
            var p=r.Next(lab,c.Age==100?100:r.Funds,reserve);
            Row(g,r.Name,Dollar(r.Funds),r.Frozen && c.Age!=100?"Stopped":p.Stake==0?"Pass":p.Label+" $"+p.Stake+"K",c.Rate(r.Double),c.Rate(r.Triple),c.Rate(r.Half),Ratio(r.DoubleTime,r.Double),Ratio(r.TripleTime,r.Triple));
        }
        ReserveMenu(0,413);
        ActionAt("Rule guide",170,410,126,RuleGuide);
        ActionAt("Board history",307,410,145,BoardHistory);
        Caption("Counts only finished 100-spin rounds. Half first means reaching $50K before doubling. Averages count spins in successful rounds. Ties favor fewer early losses, then speed. Changing reserve replays recorded spins.\nAll boards carry funds across breaks. New boards reset pattern history.",453,93);
    }
    void CheckBoards(){
        path=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".csv");
        try{
            spins.Clear();pastBoards.Clear();historical=0;reserve=50;Rebuild();
            for(int board=0;board<10;board++){
                if(board>0)ArchiveBoard();
                for(int k=0;k<10;k++){
                    spins.Add("1");PushResult(1,true);
                }
            }
            if(combined.Completed!=1 || live.Completed!=0 || combined.Rows[9].Triple!=1 || combined.Rows[9].DoubleTime!=20 || combined.Rows[9].TripleTime!=40)throw new Exception("Round scoring");
            if(combined.Rows[13].Half!=1 || combined.Rows[13].Funds!=50)throw new Exception("Reserve");
            StoreScores();LoadScores();
            if(pastBoards.Count!=9 || spins.Count!=10 || combined.Rows[9].Triple!=1 || live.Age!=10)throw new Exception("Board restoration");
            ArchiveBoard();
            if(lab.Spins.Count!=0 || live.Age!=0 || combined.Completed!=1)throw new Exception("Pattern reset");
            var paroli=new Runner{Id=15};var dal=new Runner{Id=14};
            foreach(int s in new[]{5,10,20,5}){
                var plan=paroli.Next(lab,paroli.Funds,50);
                if(plan.Stake!=s)throw new Exception("Paroli");
                paroli.Settle(plan,1,1,50);
            }
            dal.Settle(dal.Next(lab,100,50),2,1,50);
            if(dal.Next(lab,95,50).Stake!=10)throw new Exception("D'Alembert");
            var cover=new Runner{Id=16}.Next(lab,100,50);
            if(cover.Return(24)!=15 || cover.Return(25)!=0 || cover.Return(0)!=0)throw new Exception("Coverage");
        }finally{if(File.Exists(path))File.Delete(path);}
    }
    void RuleGuide(){
        MessageBox.Show("Each strategy tests a virtual $100K on the same 100 outcomes. Funds stop at the reserve or $300K. Skips count toward the round. Results are descriptive, with no guarantee of an edge.\n\nContrarian bets $5K against the last nonzero color and passes after zero. D'Alembert adjusts a $5K red stake by one unit after losses or wins. Paroli doubles on red wins and resets after a loss or three wins. Coverage splits up to $10K across two dozens. Random color is a repeatable $5K comparison.\n\nBalanced, Two bets and Corner use the current stake cycle. Other pattern rules use up to $15K with a 20-spin lookback. Flat red bets $5K and Progressive doubles after losses. All respect the selected reserve, tier limits and 25% cap.\n\nVirtual results assume standard single-zero payouts. The competition runs independently of your own bets.","Competition rules");
    }
}


