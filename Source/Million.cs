using System;
using System.Linq;
using System.Collections.Generic;

// All balances in this engine are thousands of virtual dollars.
class Million {
    public static readonly int[] Windows={5,10,20,50,100,0};
    public static readonly string[] Names={"Hot trio","Cold trio","Wheel cluster","Transition","Color streak","Alternation","Dozen","Column","High / low","Flat red","Progressive","Random trio","Hybrid"};
    public static readonly int[] Wheel={0,32,15,19,4,21,2,25,17,34,6,27,13,36,11,30,8,23,10,5,24,16,33,1,20,14,31,9,22,18,29,7,28,12,35,3,26};
    public static readonly int[] Pockets=Enumerable.Range(0,37).ToArray();
    public static int Side(int n){return n==0?2:Array.IndexOf(Wheel,n)%2==1?0:1;}
    static int[][] Groups(Func<int,int> group,int size){
        return Enumerable.Range(0,size).Select(j=>Pockets.Where(n=>n>0 && group(n)==j).ToArray()).ToArray();
    }
    static int[][] colors=Groups(Side,2),dozens=Groups(n=>(n-1)/12,3),cols=Groups(n=>(n-1)%3,3),halves=Groups(n=>(n-1)/18,2);
    static int[][] arcs=Pockets.Select(i=>new[]{Wheel[i],Wheel[(i+1)%37],Wheel[(i+2)%37]}).ToArray();
    public static string Window(int w){return w==0?"All":w.ToString();}
    public static string Money(int k){return "$"+(k*1000L).ToString("N0");}
    public struct Entry {
        public int Before,Stake,End;
        public string Pick;
        public bool Hit;
    }
    public class Track {
        public int Id,W,Bank=100,Success,Resets,Net,Losses,Age,WonLength;
        public Analytics.Score Score=new Analytics.Score();
        public List<Entry> Log=new List<Entry>();
        public int[] Set;
        public int Size{get{return Id<=3 || Id>=11?3:Id==6 || Id==7?12:18;}}
        public string Name{get{return Names[Id];}}
        public string Pick{
            get{
                if(Set==null)return "Pass";
                if(Size==3)return string.Join(", ",Set);
                if(Id==6)return Set.First()+"-"+Set.Last();
                if(Id==7)return "Column "+Set[0];
                if(Id==8)return Set[0]==1?"Low":"High";
                return Set[0]==1?"Red":"Black";
            }
        }
        public int Stake(int bank,int losses,int style=0){
            if(bank<1)return 0;
            if(style==1)return Size==3?Math.Min(bank/3,10)*3:Math.Min(bank,10);
            if(style==2)return Size==3?Math.Min(200,bank/3)*3:Math.Min(200,bank);
            if(Id==9)return Math.Min(20,bank);
            if(Id==10)return Math.Min(bank,5<<Math.Min(5,losses));
            int units=Size==3?3:1;
            int needed=(int)Math.Ceiling((1000-bank)/(36.0/Size-1)/units);
            return Math.Min(200,Math.Min(bank/units,Math.Max(1,needed)))*units;
        }
        public void Settle(int n){
            var e=new Entry{Before=Bank,End=Bank,Pick=Pick};
            if(Set!=null){
                e.Stake=Stake(Bank,Losses);
                e.Hit=Set.Contains(n);
                Score.Add(e.Hit,Size);
                e.End=Bank-e.Stake+(e.Hit?e.Stake*36/Size:0);
                Net+=e.End-Bank;
                Bank=e.End;Losses=e.Hit?0:Losses+1;
            }
            Log.Add(e);
            if(++Age>=200 || Bank>=1000 || Bank<(Size==3?3:1)){
                if(Bank>=1000){Success++;WonLength+=Age;}else Resets++;
                Age=Losses=0;Bank=100;
            }
        }
        // Shrink small samples toward the fair-wheel baseline, with recent trials weighted twice.
        public double Rank(){
            int hits=0,trials=0;
            for(int i=Math.Max(0,Log.Count-20);i<Log.Count;i++)if(Log[i].Stake>0){trials++;if(Log[i].Hit)hits++;}
            double rate=(Score.H+hits+100*Size/37.0)/(100+Score.N+trials);
            return (Success+2+rate*36/Size)/(Log.Count+37.0);
        }
    }
    public List<Track> Tracks=new List<Track>();
    public List<int> Spins=new List<int>();
    public Track Choice;
    public Million(){
        foreach(int w in Windows)for(int id=0;id<Names.Length;id++)Tracks.Add(new Track{W=w,Id=id});
    }
    public void Push(int n){
        foreach(var t in Tracks)t.Settle(n);
        Spins.Add(n);
        int count=Spins.Count;
        if(count<5)return;
        int side=Side(n),prev=Side(Spins[count-2]),third=Side(Spins[count-3]);
        Random rng=new Random(unchecked(31*count+1979));
        int[] random=Pockets.OrderBy(i=>rng.Next()).Take(3).ToArray();
        int k=0;
        foreach(int w in Windows){
            int start=w==0?0:Math.Max(0,count-w);
            int[] freq=new int[37],after=new int[37];
            for(int i=start;i<count;i++){
                freq[Spins[i]]++;
                if(i>start && Spins[i-1]==n)after[Spins[i]]++;
            }
            var hot=Pockets.OrderByDescending(i=>freq[i]).Take(3).ToArray();
            var cold=Pockets.OrderBy(i=>freq[i]).Take(3).ToArray();
            Func<int[][],int[]> leading=g=>g.OrderByDescending(set=>set.Sum(i=>freq[i])).First();
            var cluster=leading(arcs);
            var trans=after.Sum()==0?null:Pockets.OrderByDescending(i=>after[i]).ThenByDescending(i=>freq[i]).Take(3).ToArray();
            var hybrid=Pockets.OrderByDescending(i=>freq[i]+after[i]*3+(cluster.Contains(i)?2:0)).Take(3).ToArray();
            int[][] picks={hot,cold,cluster,trans,side<2 && side==prev?colors[side]:null,
                side<2 && prev<2 && side!=prev && third==side?colors[prev]:null,
                leading(dozens),leading(cols),leading(halves),colors[0],colors[0],random,hybrid};
            foreach(var pick in picks)Tracks[k++].Set=pick;
        }
        if(count>=100)Choice=Tracks.Where(t=>t.Set!=null && t.Score.N>=20)
            .OrderByDescending(t=>t.Rank()).ThenBy(t=>t.W==20?0:1).First();
    }
    public class Simulation {
        public string Name;
        public int Wins,Length,WinLength,Attempts;
        public double Cost{get{return Wins==0?double.PositiveInfinity:Length/(double)Wins;}}
    }
    public static Simulation Simulate(Track t,Entry[] data,bool fair,int style,int seed,int attempts,int limit=200){
        var r=new Simulation{Name=t.Name,Attempts=attempts};
        var rng=new Random(seed);
        int first=Math.Min(5,data.Length);
        if(!data.Any(e=>e.Stake>0)){r.Length=limit*attempts;return r;}
        // Sample contiguous blocks of previously scored decisions. For a fair wheel
        // redraw the hit for every actual bet, preserving each rule's pass cadence.
        for(int a=0;a<attempts;a++){
            int bank=100,loss=0,pos=rng.Next(first,data.Length);
            for(int step=1;step<=limit;step++){
                if(step>1 && (step-1)%20==0)pos=rng.Next(first,data.Length);
                r.Length++;
                var e=data[pos++];
                if(pos==data.Length)pos=first;
                if(e.Stake==0)continue;
                int bet=t.Stake(bank,loss,style);
                bool hit=fair?rng.Next(37)<t.Size:e.Hit;
                bank+=hit?bet*36/t.Size-bet:-bet;
                loss=hit?0:loss+1;
                if(bank>=1000){r.Wins++;r.WinLength+=step;break;}
                if(bank<(t.Size==3?3:1))break;
            }
        }
        return r;
    }
    public static void Test(){
        var m=new Million();
        for(int i=0;i<99;i++)m.Push(i%37);
        if(m.Choice!=null)throw new Exception("early choice");
        m.Push(6);
        if(m.Choice==null || m.Tracks.Count!=78)throw new Exception("warmup");
        var t=m.Tracks[0];t.Bank=100;t.Set=new[]{1,3,5};t.Settle(3);
        if(t.Log.Last().End!=1024 || t.Bank!=100)throw new Exception("payout");
        var data=Enumerable.Repeat(new Entry{Stake=84,Hit=true},100).ToArray();
        var a=Simulate(t,data,true,2,42,10000);
        var b=Simulate(t,data,false,0,42,10000);
        if(a.Wins<650 || a.Wins>950 || b.Wins!=10000 || b.Length!=10000)throw new Exception("simulation "+a.Wins+" "+b.Wins);
        foreach(var track in m.Tracks)if(track.Set!=null && track.Set.Distinct().Count()!=track.Size)throw new Exception("coverage");
    }
}



