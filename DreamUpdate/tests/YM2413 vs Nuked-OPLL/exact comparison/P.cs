using System; using System.IO; using System.Linq; using System.Reflection; using System.Collections.Generic; using System.Threading.Tasks;
class P {
  static readonly BindingFlags B = BindingFlags.NonPublic|BindingFlags.Instance;
  static FieldInfo F(string n)=>typeof(Now.Opll).GetField(n,B);
  static FieldInfo fEg=F("egCounter"),fPm=F("pmPhase"),fAm=F("amPhase"),fN=F("noise");
  static uint Seed(byte[] nuk,int at){ uint s=0; for(int k=0;k<23;k++){ int o=nuk[at+k]^(k>=9?nuk[at+k-9]:0); s|=(uint)o<<k; } return s; }
  static (double corr,double exact,double rms,int lag) Cmp(short[] a,short[] b,int from){
    double best=0; int bl=0;
    // correlation at small lags, on a piece, then the whole
    for(int L=-6;L<=6;L++){ double c=Corr(a,b,from,L); if(Math.Abs(c)>Math.Abs(best)){best=c;bl=L;} }
    int sg=best<0?-1:1; var h=new Dictionary<int,int>(); int n=0; double ss=0;
    for(int i=from;i<a.Length-8;i++){ int j=i+bl; if(j<0||j>=b.Length) continue; int d=sg*a[i]/8-b[j]; h[d]=h.GetValueOrDefault(d)+1; n++; }
    var m=h.OrderByDescending(x=>x.Value).First(); foreach(var k in h) ss+=(double)(k.Key-m.Key)*(k.Key-m.Key)*k.Value;
    return (Math.Abs(best),100.0*m.Value/n,Math.Sqrt(ss/n),bl);
  }
  static double Corr(short[] a,short[] b,int from,int L){ double sa=0,sb=0,aa=0,bb=0,ab=0;int n=0; for(int i=Math.Max(from,8);i<a.Length-8;i++){ double x=a[i],y=b[i+L]; sa+=x;sb+=y;aa+=x*x;bb+=y*y;ab+=x*y;n++; } var d=(aa-sa*sa/n)*(bb-sb*sb/n); return d<=0?0:(ab-sa*sb/n)/Math.Sqrt(d); }
  static byte[] NukBits(int n){ var b=new byte[n+64]; uint s=0; for(int i=0;i<b.Length;i++){ b[i]=(byte)(s&1); uint nb=((s^(s>>14))&1)|(s==0?1u:0u); s=(nb<<22)|(s>>1);} return b; }
  static short[][] Run(int[][] w,int len,int dw,int eg,int pm,int am,int ns,byte[] nuk){
    var o=new Now.Opll(); fEg.SetValue(o,(uint)eg); fPm.SetValue(o,(uint)pm); fAm.SetValue(o,(uint)am);
    var M=new short[len]; var R=new short[len]; int p=0;
    for(int i=0;i<len;i++){ if(i==10) fN.SetValue(o,Seed(nuk,18*(10+ns)-1));
      while(p<w.Length&&w[p][0]+dw<=i){ o.WriteRegister(w[p][1],w[p][2]); p++; }
      o.Clock(); int m=0,r=0; for(int k=0;k<9;k++) m+=o.Outputs[k]; for(int k=9;k<14;k++) r+=o.Outputs[k]; M[i]=(short)m; R[i]=(short)r; }
    return new[]{M,R}; }
  static void Where(string t,short[] a,short[] b,int L){ int sg=Corr(a,b,1500,L)<0?-1:1; var h=new Dictionary<int,int>(); for(int i=1500;i<a.Length-8;i++){int d=sg*a[i]/8-b[i+L];h[d]=h.GetValueOrDefault(d)+1;} int m=h.OrderByDescending(x=>x.Value).First().Key; int st=-1,last=-1,cnt=0,mx=0; var o=new List<string>(); for(int i=1500;i<a.Length-8;i++){ int d=sg*a[i]/8-b[i+L]-m; if(d!=0){ if(st<0||i-last>300){ if(st>=0)o.Add($"{st}..{last} n={cnt} max={mx}"); st=i;cnt=0;mx=0;} last=i;cnt++;mx=Math.Max(mx,Math.Abs(d)); } } if(st>=0)o.Add($"{st}..{last} n={cnt} max={mx}"); Console.WriteLine($"   {t} offset {m} : "+string.Join(" | ",o.Take(14))+(o.Count>14?$" ... {o.Count} zones":"")); }
  static void Trace(string dir,string n,int dw,int eg,int ns,int len){ var nuk=NukBits(3000000); var w=File.ReadLines(Path.Combine(dir,n+".log")).Where(l=>l[0]!='#').Select(l=>l.Split(' ').Select(int.Parse).ToArray()).ToArray();
    var o=new Now.Opll(); fEg.SetValue(o,(uint)eg); int p=0; var sl=(Array)F("slots").GetValue(o); using var b=new BinaryWriter(File.Create(Path.Combine(dir,n+".tr"))); var T=sl.GetValue(0).GetType(); var fp=T.GetField("PgPhase"); var fe=T.GetField("EgOut"); var fs=T.GetField("EgState");
    for(int i=0;i<len;i++){ if(i==10) fN.SetValue(o,Seed(nuk,18*(10+ns)-1)); while(p<w.Length&&w[p][0]+dw<=i){ o.WriteRegister(w[p][1],w[p][2]); p++; } o.Clock(); for(int k=0;k<18;k++){ var s=sl.GetValue(k); b.Write((int)fp.GetValue(s)); b.Write((int)fe.GetValue(s)); b.Write((int)fs.GetValue(s)); } } }
  static void Sum(string dir,string n){ var nuk=NukBits(9000000>0?3000000:0); var w=File.ReadLines(Path.Combine(dir,n+".log")).Where(l=>l[0]!='#').Select(l=>l.Split(' ').Select(int.Parse).ToArray()).ToArray(); int len=(int)(new FileInfo(Path.Combine(dir,n+".nk")).Length/4);
    var o=new Now.Opll(); int p=0; using var b=new BinaryWriter(new BufferedStream(File.Create(Path.Combine(dir,n+".sum")),1<<20)); for(int i=0;i<len;i++){ if(i==10) fN.SetValue(o,Seed(nuk,18*10-1)); while(p<w.Length&&w[p][0]<=i){ o.WriteRegister(w[p][1],w[p][2]); p++; } o.Clock(); for(int k=0;k<14;k++) b.Write(o.Outputs[k]); } }
  static void Main(string[] a){
    if(a[0]=="sum"){ Sum(a[1],a[2]); return; }
    if(a[0]=="trace"){ Trace(a[1],a[2],int.Parse(a[3]),int.Parse(a[4]),int.Parse(a[5]),int.Parse(a[6])); return; }
    var dir=a[0]; var names=Directory.GetFiles(dir,"*.log").Select(Path.GetFileNameWithoutExtension).Where(n=>a.Length<2||a[1].Split(',').Any(q=>n.StartsWith(q))).OrderBy(n=>n).ToArray(); var nuk=NukBits(3000000);
    bool search=a.Length>2&&a[2]=="search"; int[] fix=a.Length>2&&!search?a[2].Split(',').Select(int.Parse).ToArray():new[]{0,0,0,0,0};
    foreach(var n in names){ var w=File.ReadLines(Path.Combine(dir,n+".log")).Where(l=>l[0]!='#').Select(l=>l.Split(' ').Select(int.Parse).ToArray()).ToArray(); var raw=File.ReadAllBytes(Path.Combine(dir,n+".nk")); int len=raw.Length/4; var NM=new short[len];var NR=new short[len]; for(int i=0;i<len;i++){NM[i]=BitConverter.ToInt16(raw,i*4);NR[i]=BitConverter.ToInt16(raw,i*4+2);}
      var L=new List<int[]>(); if(!search) L.Add(fix); else { bool dr=n.StartsWith("drum"); foreach(var dw in new[]{0,1,2}) foreach(var eg in Enumerable.Range(-8,17)) if(dr) foreach(var ns in new[]{-3,-2,-1,0,1,2,3}) L.Add(new[]{dw,eg,0,0,ns}); else L.Add(new[]{dw,eg,0,0,0}); }
      var res=new (double corr,double ex,double rms,int lag,int c,int[] p)[L.Count*2];
      Parallel.For(0,L.Count,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{ var q=L[i]; var s=Run(w,len,q[0],q[1],q[2],q[3],q[4],nuk); for(int c=0;c<2;c++){ var z=Cmp(s[c],c==0?NM:NR,1500); res[i*2+c]=(z.corr,z.exact,z.rms,z.lag,c,q);} });
      for(int c=0;c<2;c++){ var N=c==0?NM:NR; if(N.Skip(1500).Distinct().Count()<4) continue; var r=res.Where(x=>x.c==c).OrderByDescending(x=>x.corr).Take(search?2:1); if(Environment.GetEnvironmentVariable("WHERE")!=null){ var q=r.First(); var s=Run(w,len,q.p[0],q.p[1],q.p[2],q.p[3],q.p[4],nuk)[c]; var fr=Environment.GetEnvironmentVariable("DUMP"); /*DumpOut*/ if(fr!=null){ var z=fr.Split('-'); for(int i=int.Parse(z[0]);i<int.Parse(z[1]);i++) Console.Write($"{i}:{s[i]/-8.0}/{N[i+q.lag]-9} "); Console.WriteLine(); } Where(n+" "+"MR"[c],s,N,q.lag); } foreach(var x in r) Console.WriteLine($"{n,-9} {"MR"[c]} corr {x.corr:0.000000}  exact {x.ex,6:0.00}%  rms err {x.rms:0.000}  lag {x.lag}  dw,eg,pm,am,ns = {string.Join(",",x.p)}"); }
    } } }
