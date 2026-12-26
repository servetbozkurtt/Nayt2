using System; using System.Drawing; using System.Windows.Forms; using System.Collections.Generic;
// kurtar 100: takılma kurtarma | gate 60: sıkışınca ışınlanma | duz 200 0: engelsiz | engelli 80 1: uzun duvar | kutu 60 0: yolda ve doğma yerinin dibinde yapılar; ikinci yürüyüş hafızayı kullanır
public static class Sim {
  static bool Mouse=false; // ilk hareket fareyle (3. değer "fare")
  static List<RectangleF> boxes=new List<RectangleF>();
  static bool Hit(double x,double y){ foreach(var b in boxes) if(b.Contains((float)x,(float)y)) return true; return false; }
  static string Run(double heading,double rate,double speed,Point start,Point target,int wallX,int wallTop,int seed){
    double x=start.X,y=start.Y,h=heading; long ms=0; string last=""; var down=new HashSet<Keys>();
    Action<int> wait=t=>{ for(int i=0;i<t;i+=10){ ms+=10; if(down.Contains(Keys.D))h+=rate*10; if(down.Contains(Keys.A))h-=rate*10; if(down.Contains(Keys.W)||down.Contains(Keys.S)){double v=down.Contains(Keys.W)?speed:-0.0015; double nx=x+Math.Cos(h*Math.PI/180)*v*10,ny=y+Math.Sin(h*Math.PI/180)*v*10; if(wallX>0&&ny<wallTop&&(x-wallX)*(nx-wallX)<=0)continue; if(Hit(nx,ny))continue; x=nx;y=ny;} } };
    var w=new Nayt1.Walker((k,d)=>{ if(d)down.Add(k);else down.Remove(k);},wait,()=>{wait(20);return new Point((int)x,(int)y);},()=>ms,s=>last=s);
    if(Mouse){ double cam=h; bool keys=false; w.ClickGround=a=>{ if(down.Count>0)keys=true; double yaw=cam; double dir=yaw-a; h=dir; double r=Math.Cos(a*Math.PI/180)<0?Math.Min(7,3/-Math.Cos(a*Math.PI/180)):7; down.Add(Keys.W); for(int k=0;k<(int)(r/speed/10)&&k<200;k++){ if(k%7==0){} wait(10);} down.Remove(Keys.W); }; }
    bool ok=w.WalkTo(target,90000); if(down.Count>0)last+=" TUS BASILI KALDI";
    return (ok?"OK ":"KALDI ")+(ms/1000.0).ToString("0.0")+" son=("+x.ToString("0")+","+y.ToString("0")+") "+last; }
  static bool Memory(){ return typeof(Nayt1.Walker).GetField("Known")!=null; }
  static void Forget(){ dynamic k=typeof(Nayt1.Walker).GetField("Known").GetValue(null); k.Clear(); }
  static void Boxes(int n){ var r=new Random(11); int ok1=0,ok2=0; double t1=0,t2=0,len=0,m1=0,m2=0; string bad="";
    for(int i=0;i<n;i++){ if(Memory())Forget(); boxes.Clear(); double g=r.NextDouble()*6.283,d=40+r.NextDouble()*50; var s=new Point(900,500); var t=new Point(900+(int)(Math.Cos(g)*d),500+(int)(Math.Sin(g)*d));
      for(int k=0;k<3;k++){ double f=k==0?0:(k==1?0.4:0.7), w=6+r.NextDouble()*8,h=6+r.NextDouble()*8, cx=900+Math.Cos(g)*(d*f+(k==0?w/2+3:0)),cy=500+Math.Sin(g)*(d*f+(k==0?h/2+3:0)); var b=new RectangleF((float)(cx-w/2),(float)(cy-h/2),(float)w,(float)h); var near=b; near.Inflate(1.5f,1.5f); var end=b; end.Inflate(4,4); if(!near.Contains(900,500)&&!end.Contains(t.X,t.Y)) boxes.Add(b); }
      double rate=-(0.055+r.NextDouble()*0.025),sp=0.0045+r.NextDouble()*0.0025; len+=d/sp/1000;
      for(int k=1;k<=2;k++){ string q=Run(r.NextDouble()*360,rate,sp,s,t,0,0,i); double sec=double.Parse(q.Split(' ')[1]); bool ok=q.StartsWith("OK"); if(k==1){if(ok)ok1++;t1+=sec;m1=Math.Max(m1,sec);}else{if(ok)ok2++;t2+=sec;m2=Math.Max(m2,sec);} if(!ok&&bad.Length<500)bad+="\n  "+k+" hedef="+t+" "+q; } }
    Console.WriteLine("kutu ilk: "+ok1+"/"+n+" ort "+(t1/n).ToString("0.0")+" en uzun "+m1.ToString("0")+" | ikinci: "+ok2+"/"+n+" ort "+(t2/n).ToString("0.0")+" en uzun "+m2.ToString("0")+" | duz gitse "+(len/n).ToString("0.0")+bad); boxes.Clear(); }
  // Takılma kurtarma: karakter üç yanı kapalı bir cebin dibine, duvara dönük yapışmış başlar.
  static void Pocket(int n){ var r=new Random(5); int ok=0; double tot=0,max=0; string bad="";
    for(int i=0;i<n;i++){ boxes.Clear(); double w=5+r.NextDouble()*6, deep=4+r.NextDouble()*6; int open=r.Next(4); double cx=900,cy=500; float L=(float)(cx-w/2),R=(float)(cx+w/2),B=(float)(cy-1),T=(float)(cy-1+deep);
      if(open!=0)boxes.Add(new RectangleF(L-2,T,(float)w+4,2)); if(open!=1)boxes.Add(new RectangleF(R,B-2,2,(float)deep+4)); if(open!=2)boxes.Add(new RectangleF(L-2,B-2,2,(float)deep+4)); if(open!=3)boxes.Add(new RectangleF(L-2,B-2,(float)w+4,2));
      double x=cx,y=cy,h=r.NextDouble()*360,rate=-(0.055+r.NextDouble()*0.025),speed=0.0045+r.NextDouble()*0.0025; long ms=0; string last=""; var down=new HashSet<Keys>();
      Action<int> wait=t=>{ for(int k=0;k<t;k+=10){ ms+=10; if(down.Contains(Keys.D))h+=rate*10; if(down.Contains(Keys.A))h-=rate*10; double v=down.Contains(Keys.W)?speed:down.Contains(Keys.S)?-0.0015:0; double nx=x+Math.Cos(h*Math.PI/180)*v*10,ny=y+Math.Sin(h*Math.PI/180)*v*10; if(!Hit(nx,ny)){x=nx;y=ny;} } };
      var walker=new Nayt1.Walker((k,d)=>{ if(d)down.Add(k);else down.Remove(k);},wait,()=>{wait(20);return new Point((int)x,(int)y);},()=>ms,s=>last=s);
      bool good=false; int tries=0; long begin=ms; while(!good&&tries<3){ good=walker.Escape(8+4*tries,tries); tries++; }
      if(good&&down.Count==0){ok++;tot+=(ms-begin)/1000.0;max=Math.Max(max,(ms-begin)/1000.0);} else if(bad.Length<400)bad+="\n  acik="+open+" "+last; }
    Console.WriteLine("kurtar: "+ok+"/"+n+" ort "+(tot/Math.Max(1,ok)).ToString("0.0")+" en uzun "+max.ToString("0")+bad); boxes.Clear(); }
  // Gate: karakter dört yanı kapalı bir yerde sıkışık başlar; ışınlanınca dışarı çıkar ve hedefe oradan gider. Yanlış öğrenilen engel kalmamalı.
  static void Gate(int n){ var r=new Random(9); int ok=0; double tot=0,max=0; string bad="";
    for(int i=0;i<n;i++){ Forget(); boxes.Clear(); boxes.Add(new RectangleF(894,494,12,4)); boxes.Add(new RectangleF(894,502,12,4)); boxes.Add(new RectangleF(894,494,4,12)); boxes.Add(new RectangleF(902,494,4,12));
      double x=900,y=500,h=r.NextDouble()*360,g=r.NextDouble()*6.283,d=30+r.NextDouble()*40; var target=new Point(900+(int)(Math.Cos(g)*d),500+(int)(Math.Sin(g)*d)); long ms=0; string last=""; int casts=0; var down=new HashSet<Keys>();
      Action<int> wait=t=>{ for(int k=0;k<t;k+=10){ ms+=10; if(down.Contains(Keys.D))h-=0.66; if(down.Contains(Keys.A))h+=0.66; double v=down.Contains(Keys.W)?0.007:down.Contains(Keys.S)?-0.0015:0; double nx=x+Math.Cos(h*Math.PI/180)*v*10,ny=y+Math.Sin(h*Math.PI/180)*v*10; if(!Hit(nx,ny)){x=nx;y=ny;} } };
      var w=new Nayt1.Walker((k,dn)=>{ if(dn)down.Add(k);else down.Remove(k);},wait,()=>{wait(20);return new Point((int)x,(int)y);},()=>ms,s=>last=s); int fail=i%2; // yarısında ilk Gate işlemez
      w.Teleport=()=>{ wait(2500); casts++; if(casts<=fail)return false; x=900+Math.Cos(g)*9; y=500+Math.Sin(g)*9; return true; };
      bool good=w.WalkTo(target,120000); if(good&&down.Count==0&&casts==1+fail){ok++;tot+=ms/1000.0;max=Math.Max(max,ms/1000.0);} else if(bad.Length<400)bad+="\n  gate="+casts+" "+last; }
    Console.WriteLine("gate: "+ok+"/"+n+" ort "+(tot/Math.Max(1,ok)).ToString("0.0")+" en uzun "+max.ToString("0")+bad); boxes.Clear(); }
  public static void Main(string[] a){ int n=int.Parse(a[1]); Mouse=a.Length>3&&a[3]=="fare"; if(a[0]=="kurtar"){Pocket(n);return;} if(a[0]=="gate"){Gate(n);return;} if(a[0]=="kutu"){Boxes(n);return;} bool wall=a[2]=="1"; var r=new Random(7); int ok=0; double tot=0,max=0,len=0; string bad="";
    for(int i=0;i<n;i++){ var s=new Point(900,500); double g=r.NextDouble()*6.283,d=5+r.NextDouble()*80; var t=new Point(900+(int)(Math.Cos(g)*d),500+(int)(Math.Sin(g)*d));
      double rate=-(0.055+r.NextDouble()*0.025),sp=0.0035+r.NextDouble()*0.005,h=r.NextDouble()*360; int wx=wall&&Math.Abs(t.X-900)>12?(900+t.X)/2:0;
      if(Memory())Forget(); string q=Run(h,rate,sp,s,t,wx,506,i); double sec=double.Parse(q.Split(' ')[1]); if(q.StartsWith("OK")&&!q.Contains("TUS")){ok++;tot+=sec;len+=d/sp/1000;max=Math.Max(max,sec);} else if(bad.Length<900)bad+="\n  hedef="+t+" hiz="+sp.ToString("0.0000")+" "+q; }
    Console.WriteLine(a[0]+": "+ok+"/"+n+" vardi, ort "+(tot/Math.Max(1,ok)).ToString("0.0")+" sn (dumduz gitse "+(len/Math.Max(1,ok)).ToString("0.0")+"), en uzun "+max.ToString("0")+bad); } }
