using System;
using System.Collections.Generic;
using System.Linq;

class Analytics {
    static readonly int[] wheel={0,32,15,19,4,21,2,25,17,34,6,27,13,36,11,30,8,23,10,5,24,16,33,1,20,14,31,9,22,18,29,7,28,12,35,3,26};
    static readonly int[] all=Enumerable.Range(0,37).ToArray();
    static readonly int[][] sectors=all.Select(i=>Enumerable.Range(0,5).Select(j=>wheel[(i+j)%37]).ToArray()).ToArray();
    static readonly string[] names={"Streak","Alternation","Color share","Hot number","Cold number","Dozen","Column","Wheel sector","After last"};
    public class Score {
        public int N,H;
        public double Net,Expected;
        public void Add(bool hit,int size){
            N++;Expected+=size/37.0;
            if(hit)H++;
            Net+=(hit?36.0/size:0)-1;
        }
        public string Rate {get{return N==0?"-":(H/(double)N).ToString("P1");}}
        public string Range {
            get{
                if(N==0)return "-";
                double p=H/(double)N,z=1.96,d=1+z*z/N;
                double mid=(p+z*z/(2*N))/d,r=z*Math.Sqrt((p*(1-p)+z*z/(4*N))/N)/d;
                return string.Format("{0:0.0}-{1:0.0}%",100*(mid-r),100*(mid+r));
            }
        }
    }
    public class Rule {
        public string Name,Pick="-",Reason="Waiting for observations";
        public int[] Set;
        public int Size;
        public Score Total=new Score(),Live=new Score();
        Queue<bool> latest=new Queue<bool>();
        int recentHits;
        public double Evidence{get{return Support(Total.N,Total.H,Size/36.0);}}
        public double RecentEvidence{get{return Support(latest.Count,recentHits,Size/36.0);}}
        public bool Ready{get{return Total.N>=100 && Evidence>=names.Length*20 && Total.Net>0 && recentHits*36>latest.Count*Size && RecentEvidence>=2;}}
        public string State{get{return Total.N<100?"Learning":Ready?"Supported":Total.Net<0?"Inactive":"Watching";}}
        public void Offer(string label,int[] set,string reason){Pick=label;Set=set;Reason=reason;}
        public void Record(int n,bool live){
            if(Set!=null){
                bool hit=Set.Contains(n);
                latest.Enqueue(hit);if(hit)recentHits++;
                if(latest.Count>500 && latest.Dequeue())recentHits--;
                Total.Add(hit,Size);if(live)Live.Add(hit,Size);
            }
            Set=null;Pick="-";Reason="No qualifying pattern";
        }
    }
    // Fixed mixture of likelihood ratios against the break-even hit rate.
    // Under independent uniform outcomes each ratio is a nonnegative supermartingale.
    static readonly double[] shifts={.005,.015,.04,.10,.25,.5};
    static double Support(int n,int hits,double p){
        double sum=0;
        foreach(double f in shifts){
            double q=p+(1-p)*f;
            sum+=Math.Exp(Math.Min(600,hits*Math.Log(q/p)+(n-hits)*Math.Log(1-f)));
        }
        return sum/shifts.Length;
    }
    public Rule[] Rules=names.Select((name,i)=>new Rule{Name=name,Size=new[]{18,18,18,1,1,12,12,5,1}[i]}).ToArray();
    public Score Plays=new Score(),LivePlays=new Score();
    public Rule Selected;
    public int Count,NewCount;
    int[] freq=new int[37],recent=new int[37];
    int[][] following=all.Select(i=>new int[37]).ToArray();
    Queue<int> window=new Queue<int>();
    Queue<int> colors=new Queue<int>();
    int last=-1,run,alt,prior=-1;
    static int ColorOf(int n){return n==0?2:Array.IndexOf(wheel,n)%2==1?0:1;}
    static readonly int[][] sides=new[]{0,1}.Select(c=>all.Where(i=>ColorOf(i)==c).ToArray()).ToArray();
    void Side(int index,int c,string why){Rules[index].Offer(c==0?"Red":"Black",sides[c],why);}
    public void Push(int n,bool live){
        if(Selected!=null){
            bool hit=Selected.Set.Contains(n);
            Plays.Add(hit,Selected.Size);if(live)LivePlays.Add(hit,Selected.Size);
        }
        foreach(var rule in Rules)rule.Record(n,live);
        Count++;if(live)NewCount++;
        freq[n]++;recent[n]++;window.Enqueue(n);
        if(window.Count>100)recent[window.Dequeue()]--;
        if(last>=0)following[last][n]++;
        last=n;
        int c=ColorOf(n);
        run=c==prior?run+1:1;
        alt=c<2 && prior>=0 && prior<2 && c!=prior?alt+1:1;
        prior=c;colors.Enqueue(c);if(colors.Count>20)colors.Dequeue();
        if(Count>=8){
            if(c<2 && run>=4)Side(0,c,run+" consecutive results");
            if(alt>=5)Side(1,1-c,alt+" alternating results");
            for(int k=0;k<2;k++){
                int hits=colors.Count(x=>x==k);
                if(hits*10>=colors.Count*7)Side(2,k,hits+" of last "+colors.Count);
            }
        }
        if(Count>=20){
            int hot=Array.IndexOf(recent,recent.Max()),cold=Array.IndexOf(recent,recent.Min());
            Rules[3].Offer(hot.ToString(),new[]{hot},recent[hot]+" hits in last "+window.Count);
            Rules[4].Offer(cold.ToString(),new[]{cold},recent[cold]+" hits in last "+window.Count);
            for(int j=0;j<2;j++){
                int[] sums=new int[3];
                for(int i=1;i<=36;i++)sums[j==0?(i-1)/12:(i-1)%3]+=recent[i];
                int top=Array.IndexOf(sums,sums.Max());
                var set=all.Where(i=>i>0 && (j==0?(i-1)/12:(i-1)%3)==top).ToArray();
                Rules[5+j].Offer(j==0?set.First()+"-"+set.Last():"Column "+(top+1),set,sums[top]+" hits in last "+window.Count);
            }
            int[] best=null;int max=-1;
            foreach(var sector in sectors){
                int sum=0;foreach(int i in sector)sum+=recent[i];
                if(sum>max){max=sum;best=sector;}
            }
            Rules[7].Offer(string.Join(",",best),best,max+" hits in last "+window.Count);
        }
        int[] row=following[n];int samples=row.Sum();
        if(samples>=5){
            int next=Array.IndexOf(row,row.Max());
            Rules[8].Offer(next.ToString(),new[]{next},row[next]+" of "+samples+" outcomes after "+n);
        }else Rules[8].Reason=samples+" of 5 prior outcomes after "+n;
        Selected=Rules.Where(r=>r.Set!=null && r.Ready).OrderByDescending(r=>r.Evidence).FirstOrDefault();
    }
    public string Bias(){
        int i=Array.IndexOf(freq,freq.Max());
        double e=Support(Count,freq[i],1.0/37);
        return Count==0?"No spins yet":string.Format("Most frequent pocket  {0}   /   {1} of {2}   /   {3}",i,freq[i],Count,e>=740?"Unusually frequent. Check capture accuracy.":"No significant excess detected.");
    }
    public static void Test(){
        var a=new Analytics();
        for(int i=0;i<8;i++)a.Push(1,false);
        if(a.Rules[0].Total.N!=0 || a.Selected!=null)throw new Exception("lookahead");
        a.Push(0,true);
        if(a.Rules[0].Live.Net!=-1 || a.Rules[0].Total.N!=1)throw new Exception("loss");
        var b=new Analytics();
        for(int i=0;i<250;i++)b.Push(32,i>=200);
        if(b.Selected==null || b.Rules[3].Live.N!=50 || b.Rules[3].Total.Net!=230*35 || b.LivePlays.N!=50)throw new Exception("selection");
        var noise=new Random(81);
        for(int i=0;i<20000;i++)b.Push(noise.Next(37),true);
        if(b.Selected!=null)throw new Exception("deactivation");
        var d=new Analytics();var random=new Random(42);
        for(int i=0;i<5000;i++)d.Push(random.Next(37),true);
        if(d.Selected!=null || d.Rules.Any(r=>r.Total.N==0))throw new Exception("uniform");
    }
}



