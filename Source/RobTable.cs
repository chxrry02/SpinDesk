using System;
using System.Drawing;
class RobTable {
    // Centers in the fixed, front-facing payout camera, normalized to 854 x 480.
    public static Point Center(int n){
        if(n==0)return new Point(102,164);
        int col=(n-1)/3;
        switch(n%3){
            case 0:return new Point((int)Math.Round(171+46.45*col),102);
            case 2:return new Point(151+50*col,163);
            default:return new Point((int)Math.Round(128+54.35*col),234);
        }
    }
    public static string Find(Bitmap frame,out bool table,out int best){
        using(var b=new Bitmap(854,480)){
            using(var g=Graphics.FromImage(b))g.DrawImage(frame,0,0,854,480);
            int felt=0;
            foreach(int y in new[]{283,313,330,366})
                for(int x=95;x<765;x+=10){
                    Color c=b.GetPixel(x,y);
                    if(c.G>c.R+12 && c.G>c.B+14)felt++;
                }
            int lines=0;
            foreach(int y in new[]{132,197,274})
                for(int x=150;x<708;x+=9){
                    Color c=b.GetPixel(x,y);
                    if(c.R>135 && c.G>100 && c.R>c.B+40)lines++;
                }
            table=felt>115 && lines>65;
            best=0;
            if(!table)return null;
            int second=0,number=-1;
            for(int n=0;n<=36;n++){
                Point p=Center(n);
                int score=0,glint=0;
                for(int y=-31;y<=6;y++)for(int x=-13;x<=13;x++){
                    Color c=b.GetPixel(p.X+x+(int)((p.X-427)*(-y)*.00195),p.Y+y);
                    if(c.R>=72 && c.R<177 && c.R>c.G+25 && c.G>c.B+32 && c.G*2>=c.R-12 && c.B<51)score++;
                    if(y<-8 && c.R>210 && c.G>152 && c.G>c.B+75)glint++;
                }
                if(glint<2 && score<110)continue;
                if(score>best){second=best;best=score;number=n;}else second=Math.Max(second,score);
            }
            return best>=65 && best>second+35?number.ToString():null;
        }
    }
    public static void Main(){
        foreach(string file in System.IO.Directory.GetFiles("session","*.jpg")){
            using(var b=new Bitmap(file)){
                bool table;int score;string s=Find(b,out table,out score);
                if(table)Console.WriteLine("{0} {1} {2}",file,s,score);
            }
        }
    }
}


// A confirmed diamond owns the round. A marker is only a fallback.
class RoundReader {
    string pending;
    bool fromMarker;
    int hits,misses;
    DateTime seen;
    bool markerHeld;
    int clearFrames;
    public bool Locked {get;private set;}
    public void Suppress(){pending=null;hits=0;}
    public void Expire(DateTime now){
        if(Locked && (now-seen).TotalSeconds>12){Locked=false;Suppress();}
    }
    public string Read(string marker,string banner,DateTime now){
        Expire(now);
        if(banner=="00")banner=null;
        // Never renew a round from a chip or a lingering marker.
        if(marker==null){
            if(++clearFrames>=4)markerHeld=false;
        }else clearFrames=0;
        if(Locked){
            if(marker!=null)markerHeld=true;
            return null;
        }
        string n=banner??(markerHeld?null:marker);
        if(n==null){
            if(++misses>1 || fromMarker)Suppress();
            return null;
        }
        misses=0;
        bool fallback=banner==null;
        if(n!=pending || fromMarker!=fallback){
            pending=n;fromMarker=fallback;hits=0;
        }
        if(++hits<(fallback?4:2))return null;
        seen=now;Locked=true;markerHeld=marker!=null;
        return n;
    }
    public static void Test(){
        var t=DateTime.UtcNow;var r=new RoundReader();
        r.Read(null,"17",t);
        if(r.Read("7","17",t)!="17")throw new Exception("diamond priority");
        for(int i=0;i<10;i++)if(r.Read("7",null,t.AddSeconds(i))!=null)throw new Exception("marker overwrite");
        for(int i=0;i<4;i++)r.Read(null,null,t.AddSeconds(10));
        t=t.AddSeconds(25);
        for(int i=0;i<3;i++)if(r.Read("7",null,t)!=null)throw new Exception("unstable marker");
        if(r.Read("17",null,t)!=null)throw new Exception("changed marker");
        for(int i=0;i<2;i++)r.Read("17",null,t);
        if(r.Read("17",null,t)!="17")throw new Exception("repeat fallback");
        for(int turn=0;turn<100;turn++){
            for(int f=1;f<100;f++){
                if(r.Read("9",null,t.AddMilliseconds(f*150))!=null)throw new Exception("Stuck marker duplicate");
            }
            t=t.AddSeconds(15);
            string n=(turn%37).ToString();
            if(r.Read("9",n,t)!=null || r.Read("9",n,t)!=n)throw new Exception("Diamond starved");
        }
        for(int f=1;f<=5;f++)r.Read(null,null,t.AddSeconds(f));
        for(int f=0;f<4;f++)if((r.Read("6",null,t.AddSeconds(21))=="6")!=(f==3))throw new Exception("Rearm after pause");
    }
}

