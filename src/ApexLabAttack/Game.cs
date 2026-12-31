using System;
using System.IO;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using OpenTK;
using OpenTK.Input;
using OpenTK.Graphics.OpenGL;
using V=OpenTK.Vector2;
using V3=OpenTK.Vector3;
using PF=OpenTK.Graphics.OpenGL.PixelFormat;
class Boot{
[System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool SetProcessDPIAware();
[STAThread] static void Main(string[] args){SetProcessDPIAware();
AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{if(!e.Name.StartsWith("OpenTK,"))return null;using(var r=Assembly.GetExecutingAssembly().GetManifestResourceStream("tk")){byte[] b=new byte[r.Length];r.Read(b,0,b.Length);return Assembly.Load(b);}};
try{Run(args);}catch(Exception e){File.WriteAllText(Path.Combine(Path.GetTempPath(),"ApexError.txt"),e.ToString());System.Windows.Forms.MessageBox.Show(e.Message,"APEX");}}
[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
static void Run(string[] args){if(args.Length>0&&args[0]=="test"){Accelerator.Test();return;}using(var app=new Race())app.Run(60,90);}
}
class Car{
public float edgeRisk;public V source;public float heading;public bool off;
public int id,seg,finish,dead,stall;
public float yaw,steer,v,side,spin,progress,best,pedal,drift,fall,score,angle;
public V pos,vel;
public float[] w=new float[156],input=new float[11],h=new float[7];
public V[] rays=new V[7];
public Car(int n){id=n;}
public void Reset(V p){
off=false;edgeRisk=0;pos=p;vel=V.Zero;seg=dead=stall=finish=0;yaw=steer=v=side=spin=progress=best=pedal=drift=fall=angle=score=0;
Array.Clear(h,0,7);Array.Clear(input,0,11);for(int i=0;i<7;i++)rays[i]=p;}
}
class Sim{
public const int N=10000;
public const float dt=1f/60,pi=(float)Math.PI;
public Random rng=new Random(98745);
public float R(){return (float)(rng.NextDouble()*2-1);}
public static V Dir(float a){return new V((float)Math.Sin(a),(float)Math.Cos(a));}
public static V Right(V d){return new V(d.Y,-d.X);}
public static float Clamp(float v,float a,float b){return Math.Max(a,Math.Min(b,v));}
public static float Sig(float a){return a/(1+Math.Abs(a));}
public static float Cross(V a,V b){return a.X*b.Y-a.Y*b.X;}
public int track,gen=1,tick,alive,done,len,topDist,record,playerTime,roundEnd;
public float width=11,mutation=.22f,elite=.03f,spread=.14f,grip=1,power=1;
public bool manual,over,bugs=true;
public V[] path,normal,edgeA,edgeB;
public Car[] cars=new Car[N],order=new Car[N];
public Car player=new Car(-1),first,second;
public List<float> history=new List<float>();
public string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ApexDriveLab");
public string SaveFile{get{return Path.Combine(folder,"attack1-"+track+".dat");}}
public string[] names={"Первая дуга","Правый крюк","Змейка","Двойной апекс","Разворот","Облачный перевал","Молния","Виражи","Шпилька","Северный мост","Лазурный зигзаг","Бумеранг","Дельта","Кобра","Три вершины","Длинная волна","Спираль","Горный слалом","Шторм","Последний рубеж"};
public Sim(){for(int i=0;i<N;i++)cars[i]=new Car(i);}
public void Track(int n,bool restore){
track=n;gen=1;tick=record=topDist=playerTime=0;history.Clear();
var pts=new List<V>();V p=V.Zero;float yaw=0;
Action<int,float> section=(m,a)=>{for(int j=0;j<m;j++){pts.Add(p);yaw+=a*pi/180/m;p+=Dir(yaw)*2;}};
section(32,0);
float[][] curves={new float[]{95},new float[]{-132},new float[]{67,-86},new float[]{45,71,-53},new float[]{173},new float[]{-66,104,-77},new float[]{92,-146,73},new float[]{-55,102,-110,52},new float[]{163,-75},new float[]{-90,90,90,-90},new float[]{69,-113,110,-92},new float[]{-168,132},new float[]{111,110,-65},new float[]{85,-152,125,-55},new float[]{-65,105,-112,96,-45},new float[]{91,-121,98,-118,82},new float[]{103,106,82,-95},new float[]{64,-127,129,-113,78,-46},new float[]{-107,140,-84,116,-135},new float[]{61,-135,121,-90,105,-118,72}};
int turn=0;foreach(float a in curves[n]){float radius=n==0?62:39+(n*17+turn*13)%26;section((int)(Math.Abs(a)*pi*radius/360),a);section(17+(n+turn*11)%23,0);turn++;}
section(15,0);pts.Add(p);path=pts.ToArray();len=path.Length-1;normal=new V[len+1];edgeA=new V[len+1];edgeB=new V[len+1];
for(int j=0;j<=len;j++){normal[j]=Right((path[Math.Min(len,j+1)]-path[Math.Max(0,j-1)]).Normalized());edgeA[j]=path[j]-width*normal[j];edgeB[j]=path[j]+width*normal[j];}
rng=new Random(8203+n);
foreach(var a in cars)Randomize(a.w);
string file=File.Exists(SaveFile)?SaveFile:Path.Combine(folder,"p2-"+track+".dat");if(restore&&File.Exists(file))try{using(var r=new BinaryReader(File.OpenRead(file))){gen=r.ReadInt32();record=r.ReadInt32();topDist=r.ReadInt32();playerTime=r.ReadInt32();int k=r.ReadInt32();for(int i=0;i<k;i++)history.Add(r.ReadSingle());int stride=file==SaveFile?624:432;byte[] bytes=r.ReadBytes(stride*N);for(int i=0;i<bytes.Length/stride;i++){System.Buffer.BlockCopy(bytes,i*stride,cars[i].w,0,stride);if(stride==432)Array.Clear(cars[i].w,108,48);}if(file!=SaveFile){record=topDist=0;history.Clear();}}}catch{Track(n,false);return;}
Start(false);}
public void Save(){try{Directory.CreateDirectory(folder);using(var w=new BinaryWriter(File.Create(SaveFile+".tmp"))){w.Write(gen);w.Write(record);w.Write(topDist);w.Write(playerTime);w.Write(history.Count);foreach(var x in history)w.Write(x);byte[] bytes=new byte[624*N];for(int i=0;i<N;i++)System.Buffer.BlockCopy(cars[i].w,0,bytes,i*624,624);w.Write(bytes);}File.Copy(SaveFile+".tmp",SaveFile,true);File.Delete(SaveFile+".tmp");}catch{}}
void Randomize(float[] w){for(int j=0;j<108;j++)w[j]=R()*(j<66?1.4f:1.15f);Array.Clear(w,108,48);}
public void Start(bool human){
manual=human;tick=done=roundEnd=0;alive=N;over=false;
V grid=new V(0f,4f);foreach(var a in cars)a.Reset(grid);
player.Reset(grid);first=cars[0];second=cars[1];}
static float[] angles={-1.42f,-.79f,-.34f,0,.34f,.79f,1.42f};
static V[] beams=angles.Select(q=>Dir(q)).ToArray();
static float Hit(V p,V d,V a,V b,float limit){
float ex=b.X-a.X,ey=b.Y-a.Y,det=d.X*ey-d.Y*ex;if(Math.Abs(det)<.00001f)return limit;
float ax=a.X-p.X,ay=a.Y-p.Y,t=(ax*ey-ay*ex)/det;
if(t<0||t>=limit)return limit;
float u=(ax*d.Y-ay*d.X)/det;return u>=0&&u<=1?t:limit;}
public void Think(Car a){
a.source=a.pos;a.heading=a.yaw;V f=Dir(a.yaw),r=Right(f);int lo=Math.Max(0,a.seg-36),hi=Math.Min(len,a.seg+36);
var x=a.input;var h=a.h;var w=a.w;
for(int j=0;j<7;j++){
V d=f*beams[j].Y+r*beams[j].X;float t=62;
for(int k=lo;k<hi;k+=3){int end=Math.Min(hi,k+3);t=Hit(a.pos,d,edgeA[k],edgeA[end],t);t=Hit(a.pos,d,edgeB[k],edgeB[end],t);}
x[j]=t/31-1;a.rays[j]=a.pos+t*d;}
x[7]=a.v/45;x[8]=a.side/12;x[9]=a.spin;x[10]=1;
int wi=0;
for(int i=0;i<6;i++){float u=0;for(int j=0;j<11;j++)u+=x[j]*w[wi++];h[i]=Sig(u);}
h[6]=1;
int n=a.seg;V lane=normal[n];float offset=V.Dot(a.pos-path[n],lane)/11f;
float hd=V.Dot(f,lane),c1=Cross(normal[Math.Min(len,n+7)],lane),c2=Cross(normal[Math.Min(len,n+17)],lane),c3=Cross(normal[Math.Min(len,n+33)],lane);
float load=Math.Abs(c2)*x[7]*x[7];
float at=Clamp(a.progress*12f/len,0,23);int block=108+2*(int)at;float frac=at-(int)at;int next=Math.Min(block+2,154);
float turnBias=w[block]*(1-frac)+w[next]*frac,gasBias=w[block+1]*(1-frac)+w[next+1]*frac;
for(int i=0;i<3;i++){float u=0;for(int j=0;j<7;j++)u+=h[j]*w[wi++];if(i==0)u=u*.62f+w[87]*offset+w[88]*hd*2+w[89]*c1+w[90]*c2+w[91]*c3+w[92]*x[8]+w[93]*x[9]*.4f+w[94]*(x[4]-x[2])+w[95]*a.steer*.3f;
if(i==1)u+=w[96]*load+w[97]*Math.Abs(hd)+w[98]*Math.Abs(offset)+w[99]*Math.Abs(c3)+w[100]*x[7]+w[101]*Math.Abs(x[8])+w[102]*(x[3]+1);
if(i==2)u+=w[103]*load+w[104]*Math.Abs(x[8])+w[105]*Math.Abs(hd)+w[106]*Math.Abs(c1)+w[107]*x[7];
if(i==0)a.angle=Clamp(Sig(u*1.6f)+turnBias,-1,1);
else if(i==1)a.pedal=Clamp(.68f+.62f*u+gasBias,Clamp((18-a.v)/4,-1,1),1);
else a.drift=a.v>22&&Sig(u*1.6f)>.83f?1:0;}}
static float Tyre(float f,float max){float u=f/max;return f/(float)Math.Sqrt(1+u*u);}
public void Move(Car a,bool human,int at=0){int tick=at==0?this.tick:at;
if(a.dead!=0||a.finish!=0)return;
if(!human&&(tick==1||tick%6==0))Think(a);
V f=Dir(a.yaw),r=Right(f);float v=V.Dot(a.vel,f),side=V.Dot(a.vel,r),speed=Math.Abs(v);
float turnRate=a.steer*a.angle<=0?6.2f:3.85f;
a.steer+=Clamp(a.angle-a.steer,-turnRate*dt,turnRate*dt);
float wheel=a.steer*.42f/(1+.00122f*v*v);
float engine=a.pedal>=0?a.pedal*(v< -1?29:19*power):a.pedal*(human?(v>0?32:9):32);
float mu=grip*(24+.0135f*v*v);
float load=Clamp(engine*.0035f,-.13f,.10f);
float frontMax=mu*(.52f-load)*Math.Max(.64f,1-.105f*Math.Abs(a.pedal));
float rearMax=mu*(.48f+load)*(1-.12f*Math.Abs(a.pedal))*(1-.76f*a.drift);
float den=Math.Max(8,speed);
float sa=(v*wheel-side-1.42f*a.spin)/den,sb=(1.54f*a.spin-side)/den;
float front=Tyre(sa*220,frontMax),rear=Tyre(sb*235,rearMax);
float moment=(front*1.42f-rear*1.54f)/1.98f;
a.spin=Clamp(a.spin+dt*(moment-a.spin*(1.15f+Math.Max(0,7-speed))),-3.4f,3.4f);
float drive=Clamp(engine,-mu*.94f,mu*.84f);
float resist=.00375f*v*speed+.078f*v+(a.drift*8+.28f)*Clamp(v*3,-1,1);
v=Clamp(v+dt*(drive-resist-front*wheel),human?-13:0,82);
side+=dt*(front+rear);
a.vel=f*v+r*side;a.yaw+=a.spin*dt;a.pos+=a.vel*dt;
a.side=side;a.v=a.vel.Length;
int n=a.seg;float nearest=float.MaxValue;
for(int j=Math.Max(0,a.seg-2);j<=Math.Min(len,a.seg+2);j++){float dist=(path[j]-a.pos).LengthSquared;if(dist<nearest){nearest=dist;n=j;}}
a.seg=n;V delta=a.pos-path[n];float offset=V.Dot(delta,normal[n]);
a.progress=n*2+Cross(normal[n],delta);
if(bugs&&a.progress>=40&&a.progress<42&&a.best<40&&Math.Abs(offset+3)<2)a.vel*=1.24f;
a.best=Math.Max(a.best,a.progress);
a.edgeRisk=Math.Max(a.edgeRisk,Math.Abs(offset));if(Math.Abs(offset)>width||a.progress< -13){a.off=true;a.dead=tick;return;}
if(a.progress>=len*2){a.finish=tick;return;}
if(!human){if(a.progress<a.best-1.5f||a.v<2)a.stall++;else a.stall=0;
if(a.stall>36||tick>60*(12+len/6)||a.best-a.progress>3)a.dead=tick;}
}
public float Fitness(Car a){return a.finish>0?10000-a.finish+Clamp((a.progress-len*2)*60/Math.Max(1,a.v),0,.99f):a.best-.45f*(a.best-a.progress)-.002f*(a.dead>0?a.dead:tick);}
public void Step(){if(over)return;for(int i=0;i<N;i++)Move(cars[i],false);Advance(1);}
public void Advance(int count){
for(int z=0;z<count;z++){tick++;if(manual)Move(player,true);}
alive=done=0;Car one=null,two=null;
for(int i=0;i<N;i++){
Car a=cars[i];if(a.finish>0)done++;else if(a.dead==0)alive++;
a.score=Fitness(a);order[i]=a;
float rank=a.finish>0?100000-a.finish:a.dead>0?-50000+a.best:a.progress;
a.fall=rank;
if(one==null||rank>one.fall){two=one;one=a;}else if(two==null||rank>two.fall)two=a;}
first=one;second=two;
if(alive==0||done>0&&tick>one.finish+240){
if(roundEnd==0)roundEnd=done>0?Math.Min(tick,one.finish+241):tick;
if(tick-roundEnd>45&&(!manual||player.dead!=0||player.finish!=0)){over=true;Array.Sort(order,(a,b)=>b.score.CompareTo(a.score));topDist=Math.Max(topDist,(int)order[0].best);if(one.finish>0&&(record==0||one.finish<record))record=one.finish;
if(player.finish>0&&(playerTime==0||player.finish<playerTime))playerTime=player.finish;
history.Add(done/(float)N);if(history.Count>80)history.RemoveAt(0);}}
}
uint state=451597;
uint NextBits(){uint v=state;v^=v<<13;v^=v>>17;v^=v<<5;return state=v;}
static byte[] skips=MakeSkips();
static byte[] MakeSkips(){var a=new byte[65536];for(int i=0;i<a.Length;i++)a[i]=(byte)(Math.Log((i+.5)/65536)/Math.Log(.73));return a;}
public void Breed(){
int m=Math.Max(8,(int)(N*elite));if(done>0)m=Math.Min(m,done);float[][] parents=order.Take(m).Select(a=>(float[])a.w.Clone()).ToArray();
float[][] clean=done==0?parents:order.Take(done).OrderBy(a=>a.finish+Math.Max(0,a.edgeRisk-6)*20).Take(Math.Min(96,m)).Select(a=>(float[])a.w.Clone()).ToArray();
for(int i=0;i<N;i++){
var w=cars[i].w;
if(i<Math.Min(8,m)){Array.Copy(parents[i],w,w.Length);continue;}
bool safe=done>0&&i%2==0;var family=safe?clean:parents;
double k=rng.NextDouble();var parent=family[(int)(k*k*family.Length)];var other=parents[rng.Next(m)];
float scale=mutation*(safe?.04f:done>0?.20f:1f)*(i%5==0?.06f:i%5==1?.18f:i%5==2?.4f:i%5==3?.88f:2f);
if(i%5==1)parent=parents[rng.Next(Math.Min(5,parents.Length))];
System.Buffer.BlockCopy(parent,0,w,0,624);
if(i>=N*(1-spread)){
int a=rng.Next(24);int stop=Math.Min(24,a+1+rng.Next(4));
for(int idx=a;idx<stop;idx++){int p=108+2*idx;w[p]=Clamp(w[p]+R()*mutation*.8f,-.8f,.8f);w[p+1]=Clamp(w[p+1]+R()*mutation*3,-2,2);}
continue;}
if(i%5==1||i%5==2){
int t=108+2*rng.Next(24);bool brake=rng.Next(5)==0;if(brake)t++;
float step=mutation*(brake?1.6f:.22f)*(i%5==1?.3f:1);
w[t]=Clamp(w[t]+R()*step,brake?-2:-.8f,brake?2:.8f);continue;}
if(i%20==1){int ch=(int)(NextBits()%3);int start=66+ch*7;Array.Copy(other,start,w,start,7);int start2=ch==0?87:ch==1?96:103;Array.Copy(other,start2,w,start2,ch==0?9:ch==1?7:5);}
if(i%4==2||i%4==3){
int j=NextBits()%2==0?87+(int)(NextBits()%21):(int)(NextBits()%108);w[j]=Clamp(w[j]+R()*mutation*(i%4==2?.07f:.55f),-5,5);continue;}
for(int j=skips[NextBits()&65535];j<108;j+=1+skips[NextBits()&65535])w[j]=Clamp(w[j]+(int)NextBits()*(scale/2147483648f),-5,5);}
gen++;Start(false);}
public static void Test(){
var sim=new Sim();sim.Track(0,false);
var sw=System.Diagnostics.Stopwatch.StartNew();
for(int i=0;i<10;i++){while(!sim.over)sim.Step();Console.WriteLine("{0} {1}/{2} {3} finish={4} ms={5}",sim.gen,sim.order[0].best,sim.len*2,sim.tick,sim.done,sw.ElapsedMilliseconds);sim.Breed();}
sim.Start(true);sim.player.pedal=1;while(sim.player.dead==0&&sim.tick<800)sim.Step();Console.WriteLine("straight "+sim.player.pos+" dead "+sim.player.dead);sim.Start(true);sim.player.pedal=1;for(int j=0;j<118;j++)sim.Step();sim.player.angle=1;sim.player.drift=1;for(int j=0;j<24;j++)sim.Step();Console.WriteLine("drift lateral speed="+sim.player.side+" yaw="+sim.player.yaw);
}}

class Race:GameWindow{
Fleet fleet; Trainer trainer=new Trainer();Sim sim=new Sim();
HashSet<Key> held=new HashSet<Key>();
int menu=0,cam=0,id=0,rate=1,pre=0;
bool Turbo{get{return rate==10000&&!sim.manual;}}
bool Wide{get{return !sim.manual&&rate>=20&&cam==0;}}
V3 smoothEye,smoothLook;bool hasCam;float frameSeconds;
bool minimal=false;bool follow=true,pause=true,auto=true,rays=true,typing=false,reset=false;
double debt,hudTime;
string digits="";
const int W=1440,H=810;
Bitmap hud=new Bitmap(W,H,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
int tw,th;
Atmosphere air;int tex,asphalt,trackList,pavement,models,wheels;
Matrix4 view,proj;
Car target{get{return sim.manual?sim.player:follow?sim.first:sim.cars[id];}}
Random rnd=new Random(25);
Color[] paint={C(0xff5634),C(0x12e58e),C(0x18b6ff),C(0xffcf1b),C(0xad53ff),C(0xff2e66),C(0x22f73d),C(0x00d7fa),C(0xffe11b),C(0xff531e)};
static Color C(int rgb,int alpha=255){return Color.FromArgb(alpha,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
static Color Shade(Color c,float b){return Color.FromArgb(c.A,(int)Math.Min(255,c.R*b),(int)Math.Min(255,c.G*b),(int)Math.Min(255,c.B*b));}
static Color Fade(Color c,int a){return Color.FromArgb(a,c);}
public Race():base(Math.Min(1728,DisplayDevice.Default.Width-96),Math.Min(972,DisplayDevice.Default.Height-124),new OpenTK.Graphics.GraphicsMode(32,24,8,8),"APEX  /  Drive Lab  •  10K ATTACK"){VSync=VSyncMode.Adaptive;}
protected override void OnLoad(EventArgs e){
base.OnLoad(e);GL.Enable(EnableCap.Multisample);GL.Enable(EnableCap.Blend);GL.BlendFunc(BlendingFactor.SrcAlpha,BlendingFactor.OneMinusSrcAlpha);
tex=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2D,tex);
GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.Linear);
GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMagFilter,(int)TextureMagFilter.Linear);

asphalt=GL.GenTexture();GL.BindTexture(TextureTarget.Texture2D,asphalt);
var pixels=new byte[512*512*3];for(int i=0;i<pixels.Length;i+=3){byte v=(byte)rnd.Next(132,252);for(int j=0;j<3;j++)pixels[i+j]=v;}
GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgb,512,512,0,PF.Rgb,PixelType.UnsignedByte,pixels);GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
GL.TexParameter(TextureTarget.Texture2D,TextureParameterName.TextureMinFilter,(int)TextureMinFilter.LinearMipmapLinear);GL.TexParameter(TextureTarget.Texture2D,(TextureParameterName)0x84FE,8f);
try{air=new Atmosphere();}catch{air=null;}
wheels=GL.GenLists(8);
for(int i=0;i<8;i++){GL.NewList(wheels+i,ListMode.Compile);bool front=(i%2)==0;int side=(i%4)<2?-1:1;
Wheel(side*.001f,0,front?.396f:.45f,front?.21f:.264f,paint[8+i/4],false);GL.EndList();}
pavement=GL.GenLists(1);
models=GL.GenLists(18);for(int i=0;i<18;i++){GL.NewList(models+i,ListMode.Compile);Model(paint[i%10],i>=10);GL.EndList();}
try{fleet=new Fleet();}catch{fleet=null;}trackList=GL.GenLists(1);LoadTrack(0,true);trainer.Init();
}
void LoadTrack(int n,bool restore){trainer.run=false;sim.Track(n,restore);trainer.Command(n,false,restore?1:3);menu=0;reset=false;id=0;follow=true;debt=0;pre=0;pause=true;
GL.NewList(pavement,ListMode.Compile);Road();GL.EndList();}
static void Vert(V v,float y){GL.Vertex3(v.X,y,-v.Y);}
void Strip(int i,float l,float r,float a,float b,Color c){
var p=sim.path;var n=sim.normal;GL.Color4(c);
GL.TexCoord2(l/9,i*2f/9);Vert(p[i]+n[i]*l,a);GL.TexCoord2(r/9,i*2f/9);Vert(p[i]+n[i]*r,b);
GL.TexCoord2(r/9,(i+1)*2f/9);Vert(p[i+1]+n[i+1]*r,b);GL.TexCoord2(l/9,(i+1)*2f/9);Vert(p[i+1]+n[i+1]*l,a);}
void Road(){
int len=sim.len;int[] accents={0x03eaff,0xffbb39,0x2dffaf,0xff6ce9,0x9b70ff};Color edge=C(accents[sim.track%5]);
GL.Enable(EnableCap.Texture2D);GL.BindTexture(TextureTarget.Texture2D,asphalt);
GL.Begin(PrimitiveType.Quads);
for(int i=0;i<2;i++){
int q=i*len;V d=sim.normal[q],p=sim.path[q],f=new V(-d.Y,d.X)*(i==0?-19:30);
GL.Color4(C(0x67768d));GL.TexCoord2(0,0);Vert(p-d*11,0);GL.TexCoord2(2,0);Vert(p+d*11,0);GL.TexCoord2(2,3);Vert(p+d*11+f,0);GL.TexCoord2(0,3);Vert(p-d*11+f,0);}
for(int i=0;i<len;i++)Strip(i,-8.5f,8.5f,0,0,C(0x67768d));
GL.End();GL.Disable(EnableCap.Texture2D);GL.EndList();GL.NewList(trackList,ListMode.Compile);
GL.Begin(PrimitiveType.Quads);
for(int i=0;i<2;i++)for(int s=-1;s<=1;s+=2){
int q=i*len;V d=sim.normal[q]*s,p=sim.path[q],f=new V(-d.Y,d.X)*s*(i==0?-19:30);
GL.Color4(C(0xb7d6ef));Vert(p+d*8.6f,.016f);Vert(p+d*11,.016f);Vert(p+d*11+f,.016f);Vert(p+d*8.6f+f,.016f);
GL.Color4(edge);Vert(p+d*10.75f,.025f);Vert(p+d*11,.025f);Vert(p+d*11+f,.025f);Vert(p+d*10.75f+f,.025f);}
for(int i=0;i<len;i++){
for(int t=-1;t<=1;t+=2){
Strip(i,8.38f*t,8.56f*t,.012f,.012f,Color.White);Strip(i,8.56f*t,9.37f*t,0,.03f,i%2==0?C(0xff3759):C(0xfffbf4));
Strip(i,9.37f*t,10.76f*t,.03f,.03f,C(0xb7d6ef));Strip(i,10.76f*t,11*t,.03f,.03f,edge);
Strip(i,11*t,11*t,.03f,-.45f,C(0x385783));Strip(i,11*t,11*t,-.45f,-.57f,edge);Strip(i,11*t,11*t,-.57f,-1.34f,C(0x183665));
Strip(i,0,11*t,-1.33f,-1.33f,C(0x1e4167));}}
for(int k=0;k<2;k++){
int q=k==0?3:len-1;
for(int j=0;j<24;j++)for(int z=0;z<3;z++){
float x=(j-12)*.7f;V p=sim.path[q]+sim.normal[q]*x,n=sim.normal[q]*.7f,d=(sim.path[q+1]-sim.path[q])*.33f;
GL.Color4((j+z)%2==0?Color.White:C(0x142543));Vert(p+d*z,.02f);Vert(p+n+d*z,.02f);Vert(p+n+d*(z+1),.02f);Vert(p+d*(z+1),.02f);}}
if(sim.bugs)for(int z=0;z<3;z++)for(int s=-1;s<=1;s+=2){GL.Color4(C(0x38faff));float t=36+z*2;GL.Vertex3(-3,.03,-t);GL.Vertex3(-3+s*2,.03,-t+1.3);GL.Vertex3(-3+s*2,.03,-t+2.25);GL.Vertex3(-3,.03,-t+.95);}
GL.End();
var last=sim.path[len];GL.PushMatrix();GL.Translate(last.X,0,-last.Y);GL.Rotate(-Math.Atan2(-sim.normal[len].Y,sim.normal[len].X)*180/Math.PI,0,1,0);
for(int j=-1;j<=1;j+=2){Box(j*10.4f,3,0,.44f,6,.47f,C(0x152950));Box(j*10.4f,3,.25f,.18f,6,.06f,edge);}
Box(0,6.35f,0,21.2f,1.35f,.48f,C(0x172948));
for(int j=0;j<46;j++)for(int l=0;l<3;l++)if((j+l)%2==0)Box((j-22.5f)*.45f,5.9f+.45f*l,.25f,.45f,.45f,.03f,Color.White);
Box(0,5.64f,0,21,.14f,.5f,edge);GL.PopMatrix();
for(int i=7;i<len-7;i+=6){
var normal=sim.normal[i];
float bend=Sim.Cross(sim.normal[i+6],sim.normal[i-6]);
float yaw=(float)Math.Atan2(normal.Y,normal.X)*57.29578f;
for(int s=-1;s<=1;s+=2){
V p=sim.path[i]+normal*s*10.86f;
GL.PushMatrix();GL.Translate(p.X,0,-p.Y);GL.Rotate(yaw,0f,1f,0f);
Box(0,.13f,0,.2f,.19f,1.45f,C(0x244160));Box(0,.255f,0,.22f,.07f,1.31f,edge);
if(s*bend<-.16f&&i%12==7){
Box(0,1,0,.14f,1.94f,.18f,C(0x192a46));
Box(0,1.66f,0,2.72f,1.48f,.17f,C(0x11223b));
Box(0,2.405f,0,2.77f,.063f,.18f,edge);
for(int n=-1;n<=1;n+=2)for(int k=-1;k<=1;k+=2){
GL.PushMatrix();GL.Translate(n*.53f,1.66f+k*.263f,.116f);
GL.Rotate(s*k*43f,0f,0f,1f);Box(0,0,0,.85f,.2f,.038f,k==1?white:edge);GL.PopMatrix();}}
GL.PopMatrix();}}

}
static void Face(Color color,V3 a,V3 b,V3 c,V3 d){GL.Color4(color);GL.Vertex3(a);GL.Vertex3(b);GL.Vertex3(c);GL.Vertex3(d);}
static void Box(float x,float y,float z,float w,float h,float d,Color c){
float u=w/2,v=h/2,t=d/2;
V3 a=new V3(x-u,y-v,z-t),b=new V3(x+u,y-v,z-t),f=new V3(x+u,y-v,z+t),g=new V3(x-u,y-v,z+t),up=new V3(0,h,0);
GL.Begin(PrimitiveType.Quads);Face(Shade(c,1.1f),a+up,b+up,f+up,g+up);Face(Shade(c,.72f),a,b,b+up,a+up);Face(Shade(c,.58f),b,f,f+up,b+up);Face(Shade(c,.8f),g,a,a+up,g+up);Face(Shade(c,.87f),f,g,g+up,f+up);Face(Shade(c,.38f),a,b,f,g);GL.End();}
static void Wheel(float x,float z,float rad,float w,Color c,bool low){
Color tire=Fade(C(0x11182d),c.A);int steps=low?10:48;float y=rad;
GL.Begin(PrimitiveType.Quads);
for(int i=0;i<steps;i++){
V a=Sim.Dir(i*2*Sim.pi/steps)*rad,b=Sim.Dir((i+1)*2*Sim.pi/steps)*rad;
V3 l=new V3(x-w,y+a.Y,z+a.X),r=new V3(x-w,y+b.Y,z+b.X),t=new V3(2*w,0,0);
Face(Shade(tire,1+a.Y/rad*.5f),l,r,r+t,l+t);
for(int j=-1;j<=1;j+=2){
V3 u=new V3(x+j*w,y,z),p=new V3(0,a.Y,a.X),q=new V3(0,b.Y,b.X);
Face(tire,u+p,u+q,u,u);
if(!low&&j==Math.Sign(x)){u.X+=j*.008f;Face(Shade(tire,1.52f),u+p*.98f,u+q*.98f,u+q*.93f,u+p*.93f);Face(c,u+p*.72f,u+q*.72f,u+q*.67f,u+p*.67f);Face(Shade(tire,2.1f),u+p*.67f,u+q*.67f,u+q*.64f,u+p*.64f);
Face(Shade(tire,2),u+p*.31f,u+q*.31f,u,u);if(i%4==0)Face(Shade(tire,2.4f),u+p*.6f,u+q*.6f,u,u);}}}
GL.End();}
static void RoundPart(float x,float y,float z,float w,float h,float depth,Color c,int sides=24,int bands=12){
GL.Begin(PrimitiveType.QuadStrip);
for(int b=0;b<bands;b++){
if(b>0){GL.End();GL.Begin(PrimitiveType.QuadStrip);}
for(int j=0;j<=sides;j++){
double a=j*2*Math.PI/sides;
for(int t=0;t<2;t++){
double lat=(b+t)*Math.PI/bands-Math.PI*.5,cs=Math.Cos(lat);
float nx=(float)(cs*Math.Cos(a)),ny=(float)Math.Sin(lat),nz=(float)(cs*Math.Sin(a));
float sun=Math.Max(0,-nx*.44f+ny*.81f+nz*.38f);
float spec=(float)Math.Pow(Math.Max(0,-nx*.38f+ny*.78f+nz*.49f),24);
float rim=(float)Math.Pow(1-Math.Abs(ny*.4f+nz*.6f),3)*.14f;
float l=.55f+.55f*sun+rim,k=spec*132+rim*70;
GL.Color4(Color.FromArgb(c.A,(int)Math.Min(255,c.R*l+k),(int)Math.Min(255,c.G*l+k),(int)Math.Min(255,c.B*l+k)));
GL.Vertex3(x+w*nx,y+h*ny,z+depth*nz);
}}}
GL.End();}
static void Hull(Color c,float[,] rows){
V3[] prev=null;GL.Begin(PrimitiveType.Quads);
for(int i=0;i<rows.GetLength(0);i++){float z=rows[i,0],w=rows[i,1],y=rows[i,2],b=rows[i,3];
V3[] p={new V3(-w,b,z),new V3(-w,y*.82f,z),new V3(-w*.5f,y,z),new V3(w*.5f,y,z),new V3(w,y*.82f,z),new V3(w,b,z)};
if(prev!=null)for(int j=0;j<6;j++){int k=(j+1)%6;Face(Shade(c,j==2?1.15f:j==1?.96f:j==3?.88f:.63f),prev[j],prev[k],p[k],p[j]);}
if(i==0||i==rows.GetLength(0)-1){Face(c,p[0],p[1],p[4],p[5]);Face(c,p[1],p[2],p[3],p[4]);}prev=p;}
GL.End();}
void Model(Color color,bool low){
int alpha=low?87:255;Color c=Fade(color,alpha),black=Fade(C(0x121c32),alpha),white=Fade(Color.White,alpha);
Hull(c,new float[,]{{-2.72f,.13f,.35f,.16f},{-1.42f,.29f,.51f,.19f},{-.46f,.44f,.74f,.14f},{.3f,.53f,.82f,.16f},{1.78f,.24f,.55f,.15f}});
Hull(c,new float[,]{{.21f,.19f,1.16f,.48f},{.47f,.24f,1.2f,.5f},{1.89f,.09f,.59f,.24f}});
if(low)Box(0,.35f,.4f,1.65f,.4f,2.08f,c);Box(0,.15f,-2.46f,2.15f,.14f,.54f,c);
Box(0,1.16f,2.14f,1.96f,.18f,.48f,c);
if(low)RoundPart(0,.88f,-.21f,.22f,.215f,.23f,white,8,4);
else{
RoundPart(0,.90f,-.205f,.236f,.237f,.257f,white);
RoundPart(0,.923f,-.30f,.245f,.105f,.205f,C(0x10213e));
RoundPart(0,1.105f,.32f,.205f,.153f,.24f,c);
RoundPart(0,1.124f,.154f,.159f,.109f,.121f,black);
RoundPart(0,.62f,.98f,.38f,.37f,.966f,c);
RoundPart(0,.541f,-.96f,.32f,.144f,.84f,c);
Box(0,.35f,-2.16f,.06f,.045f,.85f,white);
Box(0,.332f,-2.55f,1.65f,.052f,.114f,black);
Box(0,.291f,-2.39f,1.9f,.055f,.118f,c);
Box(0,.978f,2.29f,1.88f,.045f,.19f,c);
Box(0,1.249f,2.34f,1.91f,.025f,.098f,black);
Box(0,.7f,1.86f,.21f,.16f,.31f,C(0x323d51));
}
for(int s=-1;s<=1;s+=2){
if(low){Wheel(s*1.04f,-1.57f,.396f,.21f,c,true);Wheel(s*1.04f,1.58f,.45f,.264f,c,true);}
Box(s*.44f,.72f,2.09f,.08f,.84f,.14f,black);Box(s*.96f,1,2.08f,.07f,.54f,.66f,c);
if(!low){
Box(s*.58f,.3f,-1.55f,.94f,.065f,.12f,black);Box(s*.58f,.34f,1.55f,.94f,.12f,.18f,black);
RoundPart(s*.554f,.465f,.384f,.325f,.319f,1.14f,c);RoundPart(s*.594f,.529f,-.54f,.232f,.133f,.177f,black);
Box(s*.84f,.24f,.34f,.035f,.055f,1.82f,white);
RoundPart(s*.45f,.69f,-.12f,.098f,.12f,.621f,c);
for(int k=0;k<4;k++)Box(s*.652f,.735f,.23f+.108f*k,.205f,.02f,.042f,black);
for(int k=-1;k<=1;k+=2){GL.PushMatrix();GL.Translate(s*.61f,.41f,-1.57f+k*.16f);GL.Rotate(s*k*23f,0f,1f,0f);Box(0,0,0,.73f,.044f,.058f,black);GL.PopMatrix();}
Box(s*.946f,.984f,2.13f,.12f,.055f,.61f,white);
Box(s*1.04f,.29f,-2.45f,.06f,.34f,.59f,c);
Box(s*.54f,.68f,-.66f,.23f,.1f,.14f,c);
}}
if(!low){Box(0,.13f,.52f,1.77f,.1f,2.14f,black);
RoundPart(0,.744f,-.215f,.335f,.082f,.42f,black);
Box(0,.93f,2.07f,1.89f,.08f,.39f,black);Box(0,.3f,1.94f,1.48f,.19f,.46f,black);
Box(0,.47f,2.14f,.25f,.13f,.15f,C(0xff2138));
for(int i=-2;i<=2;i++)Box(i*.045f,.47f,2.227f,.021f,.088f,.024f,C(0xff939e));
Box(0,1.16f,2.39f,.92f,.02f,.02f,white);
for(int i=-1;i<=1;i+=2)for(int j=0;j<3;j++){GL.PushMatrix();GL.Translate(i*(.55f+.08f*j),1.16f,2.392f);GL.Rotate(-21f,0f,0f,1f);Box(0,0,0,.041f,.12f,.018f,white);GL.PopMatrix();}
for(int i=-3;i<=3;i++)Box(.195f*i,.22f,2.07f,.05f,.24f,.42f,black);}}

V3 World(Car a){
float t=!a.off?0:Math.Min(4,(sim.tick-a.dead)*Sim.dt);
V p=a.pos+a.vel*t;
return new V3(p.X,.035f-10*t*t,-p.Y);}
void Shadow(float x,float z,float w,float h,int alpha){
GL.Begin(PrimitiveType.TriangleFan);GL.Color4(C(0x031028,alpha));GL.Vertex3(x,.033,z);GL.Color4(C(0x031028,0));
for(int i=0;i<=40;i++)GL.Vertex3(x+w*Math.Cos(i*Math.PI/20),.033,z+h*Math.Sin(i*Math.PI/20));GL.End();}
void DrawCar(Car a,bool ghost){
V3 p=World(a);GL.PushMatrix();GL.Translate(p);GL.Rotate(-a.yaw*57.29578f,0f,1f,0f);
if(a.off)GL.Rotate((sim.tick-a.dead)*2.1f,1f,.4f,.1f);
if((!ghost||sim.tick==0&&a.id<5)&&a.dead==0){
Shadow(0,.13f,1.7f,3.2f,176);for(int s=-1;s<=1;s+=2){Shadow(s*1.04f,1.58f,.52f,.7f,175);Shadow(s*1.04f,-1.57f,.44f,.56f,175);}}
if(!ghost){if(air!=null)air.Body();
for(int j=0;j<4;j++){
float x=j<2?-1.04f:1.04f;
bool front=j%2==0;float r=front?.396f:.45f;
GL.PushMatrix();GL.Translate(x,r,front?-1.57f:1.58f);
if(front)GL.Rotate(-a.steer*.42f/(1+.00122f*a.v*a.v)*57.29578f,0f,1f,0f);
GL.Rotate(-a.progress*57.29578f/r,1f,0f,0f);GL.Translate(0,-r,0);
GL.CallList(wheels+j+(a.id<0?4:0));GL.PopMatrix();}
GL.Rotate(Sim.Clamp(-a.spin*a.v*.052f,-3.3f,3.3f),0f,0f,1f);
GL.Rotate(-a.pedal*.76f,1f,0f,0f);
if(a.pedal<-.08f||a.drift>0){Box(0,.47f,2.25f,.31f,.16f,.05f,C(0xff002a));Box(0,.47f,2.29f,.19f,.065f,.02f,C(0xffe6cc));}}
GL.CallList(models+(ghost?10+a.id%8:a.id<0?9:8));GL.UseProgram(0);GL.PopMatrix();}
void Line(V p,V q,float y,Color c){GL.Color4(c);Vert(p,y);Vert(q,y);}
List<V[]> skid=new List<V[]>();
void Scene(){
GL.Viewport(0,0,Width,Height);GL.ClearColor(.34f,.72f,.94f,1);GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);
GL.MatrixMode(MatrixMode.Projection);GL.LoadIdentity();GL.MatrixMode(MatrixMode.Modelview);GL.LoadIdentity();GL.Disable(EnableCap.DepthTest);
int[] top={0x248be3,0xff8250,0x457acf,0x202157,0x7349ca},bottom={0x64c9f8,0xffba70,0x85e2fd,0x6751b9,0x9a8bff};int theme=sim.track%5;
GL.Begin(PrimitiveType.QuadStrip);
for(int i=0;i<4;i++){float y=new float[]{1,.81f,.52f,-1}[i];GL.Color4(i==0?C(top[theme]):i==1?C(0xaedefb):C(bottom[theme]));GL.Vertex2(-1,y);GL.Vertex2(1,y);}GL.End();
Car a=target;V3 focus=World(a);V f=Sim.Dir(a.yaw);V3 fw=new V3(f.X,0,-f.Y),right=new V3(f.Y,0,f.X);
float back=cam==0?16.8f:cam==1?8.3f:cam==2?26:6,up=cam==0?8.2f:cam==1?2.45f:cam==2?43:3;
if(a.v>4&&a.dead==0&&cam<=1){V3 forwardVelocity=new V3(a.vel.X,0,-a.vel.Y)/a.v;fw=Vector3.Lerp(fw,forwardVelocity,.29f).Normalized();}
if(sim.tick==0&&cam==0){back=14;up=6.9f;}
V3 eye=focus-fw*back+V3.UnitY*up+(cam==3?right*7:V3.Zero);
V3 look=focus+fw*(cam==3?1:cam==2?8:cam==0?(sim.tick==0?4:2.5f):7)+V3.UnitY*.42f;
if(Wide){
float minX=sim.path.Min(p=>p.X),maxX=sim.path.Max(p=>p.X),minY=sim.path.Min(p=>p.Y),maxY=sim.path.Max(p=>p.Y);
look=new V3((minX+maxX)*.5f,0,-(minY+maxY)*.5f);
float h=Math.Max((maxX-minX+44)*Height/Width*1.48f,(maxY-minY+45)*1.32f);
eye=look+new V3(0,h,h*.22f);}
float ease=1-(float)Math.Exp(-frameSeconds*(sim.manual?16:9));
if(!hasCam||(eye-smoothEye).Length>35||pause||cam==3){smoothEye=eye;smoothLook=look;hasCam=true;}
else{smoothEye+=(eye-smoothEye)*ease;smoothLook+=(look-smoothLook)*ease;}
eye=smoothEye;look=smoothLook;
float lens=Wide?.98f:.922f+.13f*Sim.Clamp(a.v/62f,0,1);if(air!=null)air.Draw(eye,look,Width/(float)Height,lens,asphalt,theme,C(top[theme]),C(bottom[theme]));
proj=Matrix4.CreatePerspectiveFieldOfView(lens,Width/(float)Height,.15f,1400);view=Matrix4.LookAt(eye,look,V3.UnitY);
GL.MatrixMode(MatrixMode.Projection);GL.LoadMatrix(ref proj);GL.MatrixMode(MatrixMode.Modelview);GL.LoadMatrix(ref view);
GL.Enable(EnableCap.DepthTest);GL.DepthMask(true);if(air!=null)air.Pavement();GL.CallList(pavement);GL.UseProgram(0);GL.CallList(trackList);
GL.Begin(PrimitiveType.Lines);
foreach(V[] s in skid){Line(s[0],s[2],.062f,C(0x111726,160));Line(s[1],s[3],.062f,C(0x111726,160));}GL.End();
GL.DepthMask(true);
if(fleet!=null)fleet.Draw(sim,paint,view,proj);else foreach(Car b in sim.cars)if(b!=sim.first)DrawCar(b,true);
GL.Clear(ClearBufferMask.DepthBufferBit);
if(!minimal&&rays&&!Wide&&!sim.manual&&a.dead==0&&a.finish==0&&sim.tick>0){trainer.Beams(a);
GL.LineWidth(1.35f);GL.Begin(PrimitiveType.Lines);
for(int i=0;i<7;i++)Line(a.pos,a.rays[i],.42f,C(0xfffada,157));GL.End();
for(int i=0;i<4;i++){GL.PointSize(14-i*3.5f);GL.Begin(PrimitiveType.Points);GL.Color4(C(0xfff9d1,i==3?252:20+i*20));foreach(V v in a.rays)Vert(v,.48f);GL.End();}}
DrawCar(sim.first,false);if(sim.manual){if((sim.first.pos-sim.player.pos).LengthSquared<42)GL.Clear(ClearBufferMask.DepthBufferBit);DrawCar(sim.player,false);}
GL.Disable(EnableCap.DepthTest);}
PointF Screen(V3 p){Vector4 u=Vector4.Transform(Vector4.Transform(new Vector4(p,1),view),proj);if(u.W<=0)return new PointF(-900,-900);return new PointF(W*(1+u.X/u.W)*.5f,H*(1-u.Y/u.W)*.5f);}
void Overlay(){
GL.MatrixMode(MatrixMode.Projection);GL.LoadIdentity();GL.Ortho(0,W,H,0,-1,1);GL.MatrixMode(MatrixMode.Modelview);GL.LoadIdentity();
GL.Enable(EnableCap.Texture2D);GL.BindTexture(TextureTarget.Texture2D,tex);
if(tw!=Width||th!=Height){tw=Math.Max(1,Width);th=Math.Max(1,Height);hud.Dispose();hud=new Bitmap(tw,th,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
GL.TexImage2D(TextureTarget.Texture2D,0,PixelInternalFormat.Rgba,tw,th,0,PF.Bgra,PixelType.UnsignedByte,IntPtr.Zero);hudTime=0;}
if(hudTime<=0){HUD();hudTime=Turbo?.066:Wide?.046:.033;
var data=hud.LockBits(new Rectangle(0,0,tw,th),ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppArgb);
GL.TexSubImage2D(TextureTarget.Texture2D,0,0,0,tw,th,PF.Bgra,PixelType.UnsignedByte,data.Scan0);hud.UnlockBits(data);}
GL.Color4(Color.White);GL.Begin(PrimitiveType.Quads);
GL.TexCoord2(0,0);GL.Vertex2(0,0);GL.TexCoord2(1,0);GL.Vertex2(W,0);GL.TexCoord2(1,1);GL.Vertex2(W,H);GL.TexCoord2(0,1);GL.Vertex2(0,H);GL.End();GL.Disable(EnableCap.Texture2D);}
double turboFrame;
protected override void OnRenderFrame(FrameEventArgs e){base.OnRenderFrame(e);hudTime-=e.Time;turboFrame+=e.Time;if(Turbo&&menu==0&&!pause&&turboFrame<.066&&hudTime>0)return;
frameSeconds=(float)Math.Min(.15,turboFrame);turboFrame=0;Scene();Overlay();
SwapBuffers();}
Graphics g;
Color ink=C(0x0b254b,213),light=C(0xc3e0f9),mint=C(0x58ffcc),gold=C(0xffda49),orange=C(0xff582a),white=Color.White;
Dictionary<int,Font> fonts=new Dictionary<int,Font>();
void Text(string s,float x,float y,int size,Color c,bool center=false){
if(!fonts.ContainsKey(size))fonts[size]=new Font("Segoe UI",size,FontStyle.Bold,GraphicsUnit.Pixel);
using(var b=new SolidBrush(c)){if(center)x-=g.MeasureString(s,fonts[size]).Width*.5f;g.DrawString(s,fonts[size],b,x,y);}}
void Rect(float x,float y,float w,float h,Color c){using(var b=new SolidBrush(c))g.FillRectangle(b,x,y,w,h);}
void Dot(float x,float y,float r,Color c){using(var b=new SolidBrush(c))g.FillEllipse(b,x-r,y-r,2*r,2*r);}
void Stroke(float x,float y,float X,float Y,Color c,float w){using(var p=new Pen(c,w))g.DrawLine(p,x,y,X,Y);}
void Panel(int x,int y,int w,int h){
Rect(x,y,w,h,ink);Rect(x,y,w,2,C(0x9cdfff,150));Rect(x,y,4,13,white);Rect(x+w-4,y+h-13,4,13,white);}
Dictionary<Rectangle,Action> actions=new Dictionary<Rectangle,Action>();
void Btn(int x,int y,int w,int h,string t,Action act,bool active=false,int size=16){
Rect(x,y,w,h,active?orange:C(0x183961,237));if(active)Rect(x,y+h-4,w,4,C(0xc73618));
Text(t,x+w/2,y+(h-size)/2-3,size,white,true);actions[new Rectangle(x,y,w,h)]=act;}
string Time(int t){return t==0?"—":(t/60f).ToString("0.00")+" с";}
string Label(Car c){return c.id<0?"Игрок":"ИИ "+(c.id+1);}
string Speed(Car a){return Math.Round(a.v*3.6f)+" км/ч";}
byte[] dots=new byte[130*148];void Map(){
Panel(18,493,235,295);Text(sim.names[sim.track],33,505,17,white);
float lx=sim.path.Min(p=>p.X),ly=sim.path.Min(p=>p.Y),rx=sim.path.Max(p=>p.X),ry=sim.path.Max(p=>p.Y);
float z=Math.Min(186/(rx-lx),150/(ry-ly));Func<V,PointF> pt=p=>new PointF(135+(p.X-(lx+rx)/2)*z,618-(p.Y-(ly+ry)/2)*z);
PointF[] road=sim.path.Select(pt).ToArray();
using(var pen=new Pen(white,10))g.DrawLines(pen,road);using(var pen=new Pen(C(0x315379),5))g.DrawLines(pen,road);
Array.Clear(dots,0,dots.Length);foreach(Car a in sim.cars){var p=pt(a.pos);int ix=(int)p.X/2,iy=((int)p.Y-493)/2;if(ix<0||ix>=130||iy<0||iy>=148)continue;int key=ix+iy*130;byte mark=(byte)(a.dead!=0?1:2);if(dots[key]>=mark)continue;dots[key]=mark;Dot(p.X,p.Y,1.8f,a.dead!=0?C(0xef505e,96):C(0x29f7cc,164));}
PointF t=pt(target.pos),leader=pt(sim.first.pos);Dot(leader.X,leader.Y,7,gold);Dot(t.X,t.Y,7,white);Dot(t.X,t.Y,5,orange);
Text("ДИСТАНЦИЯ   /   ДОЛЯ ФИНИШЕЙ",32,710,11,light);
Text(Math.Min(sim.len*2,Math.Max(sim.topDist,(int)sim.first.best))+" / "+sim.len*2+" м",32,728,18,mint);
for(int i=0;i<sim.history.Count;i++){float height=sim.history[i]*23;Rect(33+2.55f*i,777-height,2,height,mint);}}
void Compare(){
Car a=sim.first,b=sim.second;Panel(1090,16,332,150);
Text("ПОЗИЦИЯ",1107,29,12,light);Text("СКОРОСТЬ",1290,29,12,light);
Text("1   "+Label(a),1107,50,21,gold);Text(Speed(a),1290,50,21,gold);
Text("2   "+Label(b),1107,81,20,white);Text(Speed(b),1290,81,20,white);
Rect(1106,115,300,1,C(0xcceeff,100));
string gap=a.finish>0&&b.finish>0?((b.finish-a.finish)/60f).ToString("0.00")+" с":Math.Abs(a.progress-b.progress).ToString("0.0")+" м";
Text("Отрыв  "+gap,1106,126,16,white);Text("Δ "+((a.v-b.v)*3.6f).ToString("+0.0;-0.0;0")+" км/ч",1260,126,16,mint);}
void Brain(Car a){
int x=1037,y=477;Panel(x,y,385,225);Text(Label(a)+"    /    "+Speed(a),x+14,y+11,18,white);
Text(a.finish!=0?"ФИНИШ":a.dead!=0?(a.off?"ВЫЛЕТ":"ВЫБЫЛ"):a.drift>0?"ДРИФТ":"В ЗАЕЗДЕ",x+274,y+14,13,a.dead>0?orange:mint);
if(!sim.manual){
Text("ДАТЧИКИ",x+13,y+44,11,light);Text("СЕТЬ",x+122,y+44,11,light);
for(int i=0;i<10;i++)for(int j=0;j<6;j++){
float val=a.input[i]*a.w[j*11+i];Stroke(x+38,y+69+i*15,x+135,y+76+j*24,Fade(val>0?mint:C(0xff76ba),(int)Math.Min(190,18+Math.Abs(val)*85)),1.3f);}
for(int j=0;j<6;j++)for(int i=0;i<3;i++){
float val=a.h[j]*a.w[66+7*i+j];Stroke(x+135,y+76+j*24,x+207,y+91+i*44,Fade(val>0?mint:C(0xff76ba),(int)Math.Min(235,28+Math.Abs(val)*125)),2);}
for(int i=0;i<10;i++)Dot(x+38,y+69+i*15,3+Math.Abs(a.input[i])*2,i<7?gold:orange);
for(int j=0;j<6;j++)Dot(x+135,y+76+j*24,5+Math.Abs(a.h[j])*5,a.h[j]>0?mint:C(0xff88bb));
for(int i=0;i<3;i++)Dot(x+207,y+91+i*44,6,i==0?white:i==1?mint:orange);
}else{
Text("W / S    Газ и тормоз",x+17,y+61,17,light);Text("A / D    Поворот колёс",x+17,y+94,17,light);Text("Пробел    Ручник",x+17,y+127,17,light);
Text("Занос   "+Math.Round(Math.Asin(Math.Min(1,Math.Abs(a.side)/Math.Max(.1,a.v)))*57.3)+"°",x+17,y+171,19,mint);}
float cx=x+298,cy=y+101;
using(var p=new Pen(white,4))g.DrawEllipse(p,cx-35,cy-35,70,70);
for(int i=0;i<3;i++){V r=Sim.Dir(a.steer*2.7f+(i==0?1.57f:i==1?-1.57f:Sim.pi));Stroke(cx,cy,cx+r.X*35,cy-r.Y*35,white,5);}
V dot=Sim.Dir(a.steer*2.7f);Dot(cx+dot.X*35,cy-dot.Y*35,5,mint);
Text("ГАЗ  /  ТОРМОЗ",x+243,y+151,12,light);
Rect(x+242,y+176,114,9,C(0x88afde,110));Rect(x+242,y+176,114*Math.Abs(a.pedal),9,a.pedal>0?mint:orange);Text("Ручник "+(a.drift>0?"ВКЛ":"выкл"),x+242,y+191,13,white);}

void HUD(){
using(g=Graphics.FromImage(hud)){
g.Clear(Color.Transparent);g.ScaleTransform(tw/(float)W,th/(float)H);g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;g.SmoothingMode=SmoothingMode.HighQuality;actions.Clear();
if(minimal&&menu==0){
Panel(514,739,412,49);Text(Speed(target),531,747,22,white);Text("ПОК. "+sim.gen,681,752,15,mint);Text(pause?"ПАУЗА":Time(sim.tick),792,749,18,gold);
Text("H   /   Панели",1324,765,15,white);
if(pre>0)Text(((pre+59)/60).ToString(),720,180,69,white,true);
if(target.dead>0)Text("Вылет    /    R",720,231,25,white,true);
else if(target.finish>0)Text("Финиш   "+Time(target.finish),720,231,25,gold,true);return;}
Panel(18,16,1048,74);Text("APEX",37,29,30,white);Text("LAB",126,30,29,mint);
string[] labels={"ПОКОЛЕНИЕ","ВРЕМЯ","РЕКОРД ИИ","НА ТРАССЕ","ФИНИШ"};
string[] vals={sim.gen.ToString(),Time(sim.tick),Time(sim.record),sim.alive+" / 10 000",sim.done.ToString()};
for(int i=0;i<5;i++){int x=212+i*173;Rect(x-14,32,1,39,C(0xeeffff,94));Text(labels[i],x,26,13,light);Text(vals[i],x,42,i==3?19:24,i==2?gold:white);}
Compare();Map();Brain(target);Panel(18,103,206,35);Text(trainer.status+"   /   "+(pause?"Пауза":"Факт. ×"+trainer.actual.ToString("0.0")),32,109,16,mint);
PointF tag=Screen(World(sim.first)+V3.UnitY*2.35f);
if((!sim.manual||(sim.first.pos-sim.player.pos).LengthSquared>28)&&tag.X>70&&tag.X<1360&&tag.Y>101&&tag.Y<660){Rect(tag.X-76,tag.Y-24,62,24,gold);Text("ЛИДЕР",tag.X-72,tag.Y-22,13,C(0x102045));Rect(tag.X-14,tag.Y-24,88,24,ink);Text(Label(sim.first),tag.X-9,tag.Y-22,14,white);}
if(!sim.manual&&!follow&&target!=sim.first){var p=Screen(World(target));Text("▼ "+Label(target),p.X,p.Y-82,16,white,true);}
if(!pause&&sim.manual&&sim.player.dead>0&&!sim.over){Text("ВЫЛЕТ   /   R — повтор",720,249,32,white,true);}
if(pre>0)Text(((pre+59)/60).ToString(),720,180,69,white,true);
if(sim.manual&&sim.tick>0&&sim.record>0){Panel(18,144,234,64);
Text("ТВОЙ РЕКОРД     "+Time(sim.playerTime),29,151,15,white);
Text(sim.playerTime==0?"Цель   "+Time(sim.record):"К ИИ   "+((sim.playerTime-sim.record)/60f).ToString("+0.00;-0.00;0.00")+" с",29,175,16,sim.playerTime>0&&sim.playerTime<=sim.record?mint:gold);}
if(sim.tick>0&&!Wide){
Car watched=target;int seg=Math.Max(0,Math.Min(sim.len,(int)(watched.progress/2)));
float bend=Sim.Cross(sim.normal[Math.Min(sim.len,seg+17)],sim.normal[seg]);
Panel(1037,414,385,54);
Text("ЧЕРЕЗ 34 М",1051,421,11,light);Text(Math.Abs(bend)<.045?"ПРЯМО":(bend>0?"ВПРАВО ":"ВЛЕВО ")+Math.Round(Math.Asin(Math.Abs(bend))*57.2958)+"°",1051,437,15,white);
Text("СКОЛЬЖЕНИЕ",1185,421,11,light);Text(Math.Abs(watched.side).ToString("0.0")+" м/с",1185,437,15,Math.Abs(watched.side)>4?orange:mint);
Text("ПЕДАЛЬ",1312,421,11,light);Text(watched.pedal<-.08f?"ТОРМОЗ":watched.pedal>.08f?"ГАЗ":"НАКАТ",1312,437,15,watched.pedal<-.08f?orange:mint);}
if(sim.tick==0&&menu==0){Panel(462,sim.manual?144:164,516,37);Text(sim.manual&&trainer.qualify&&trainer.status!="CPU"?"Квалификация ИИ    /    поколений пройдено: "+trainer.warm:"Общий старт  •  Все 10 000 пилотов в одной точке",720,sim.manual?150:170,16,mint,true);}
if((pause||sim.over)&&menu==0){
string msg=pause?(sim.tick==0?"Старт — обучение с нуля     /     F — сесть за руль":"Пауза   /   P — продолжить"):sim.manual?(sim.player.finish>0?"Место "+(1+sim.cars.Count(a=>a.finish>0&&a.finish<sim.player.finish))+"   •   "+Time(sim.player.finish)+"   /   R — ещё раз":"Вылет   /   R — повтор   •   F — наблюдать"):"Финишировали "+sim.done+" из 10000    •    "+Time(sim.first.finish);
if(sim.gen>1&&sim.tick==0&&pause)msg="Старт — продолжить обучение     /     F — сесть за руль";
Panel(438,112,564,42);Text(msg,720,121,17,white,true);}
Panel(271,723,1151,65);
Btn(279,731,103,49,"Трассы",()=>menu=1);
Btn(386,731,97,49,Wide?"Обзор":"Кам. "+(cam+1),()=>cam=(cam+1)%4);
Btn(487,731,85,49,"Лидер",()=>{follow=true;if(sim.manual)Start(false);},follow&&!sim.manual);
Btn(576,731,111,49,typing?digits+"_":"№ "+(id+1),()=>{typing=true;digits="";},typing);
Btn(691,731,76,49,"Лучи",()=>rays=!rays,rays);
Btn(771,731,62,49,"×"+(sim.manual?1:rate),()=>{if(sim.manual)return;rate=rate==1?2:rate==2?5:rate==5?10:rate==10?20:rate==20?50:rate==50?100:rate==100?10000:1;if(Turbo)cam=0;},Turbo,Turbo?13:16);
if(!sim.manual)Btn(18,144,206,38,Turbo?"ТУРБО   ×10 000   [T]":"×10 000   [T]",TurboSwitch,Turbo,15);
Btn(837,731,101,49,sim.over?"Дальше":pause?"Старт":"Пауза",Toggle,pause);
Btn(942,731,77,49,"ИИ",()=>menu=2);Btn(1023,731,48,49,"?",()=>menu=3);
Btn(1075,731,97,49,"Рестарт",()=>Start(sim.manual));
Btn(1176,731,238,49,sim.manual?"Наблюдать    F":"За руль    F",()=>Start(!sim.manual),true,20);
if(menu!=0){actions.Clear();Rect(0,0,W,H,C(0x071831,146));Panel(349,93,742,625);
Btn(1024,111,48,42,"×",()=>menu=0,false,25);
Text(menu==1?"Выбор трассы":menu==2?"Обучение и физика":"Управление",380,114,27,white);
if(menu==1)for(int i=0;i<20;i++){int k=i;Btn(378+(i/10)*344,171+(i%10)*51,335,45,(i+1).ToString("00")+"    "+sim.names[i],()=>LoadTrack(k,true),i==sim.track);}
if(menu==2){
Option(180,"Сила мутации",sim.mutation,.02f,1,.05f,v=>sim.mutation=v);
Option(236,"Отбор лучших",sim.elite,.01f,.25f,.01f,v=>sim.elite=v);
Option(292,"Поиск новых траекторий",sim.spread,0,.7f,.05f,v=>sim.spread=v);
Option(348,"Сцепление",sim.grip,.5f,1.5f,.1f,v=>sim.grip=v);
Option(404,"Мощность мотора",sim.power,.5f,1.6f,.1f,v=>sim.power=v);
Btn(383,475,315,47,"Автостарт  "+(auto?"ВКЛ":"ВЫКЛ"),()=>auto=!auto,auto);
Btn(714,475,327,47,"Буст на старте  "+(sim.bugs?"ВКЛ":"ВЫКЛ"),()=>{sim.bugs=!sim.bugs;GL.NewList(pavement,ListMode.Compile);Road();GL.EndList();},sim.bugs);
Btn(383,532,658,38,"Тренировка во время обратного отсчёта (GPU)   "+(trainer.qualify?"ВКЛ":"ВЫКЛ"),()=>trainer.qualify=!trainer.qualify,trainer.qualify);
Text("У каждой трассы свой прогресс. Пилоты стартуют без подсказок.",384,571,16,light);
Btn(382,625,325,51,reset?"Точно сбросить?":"Обнулить эту трассу",()=>{if(reset){LoadTrack(sim.track,false);}else reset=true;});
Btn(718,625,325,51,"Продолжить",()=>menu=0,true);}
if(menu==3){
string[] help={"F   Гонка с ИИ или возврат к наблюдению","W / S   Газ, торможение и задний ход     •     A / D   Руль","Пробел   Ручник для дрифта     •     R   Новый старт","P   Пауза   •   C   Камера   •   X   ×100   •   T   ×10 000   •   F11   Экран","H   Скрыть панели    •    ← / →   Сменить ИИ    •    L   Лидер","Нажми № и введи 1–10000, затем Enter. Можно щёлкнуть по авто.","Жёлтый болид — лидер ИИ, оранжевый — твой.","Датчики и 24 участка трассы помогают ИИ выбирать руль и газ.","Выходы управляют рулём, тягой и ручником. Побеждает время,","до первого финиша — пройденное расстояние. Лучшие сети","передают веса потомкам. Зелёные связи усиливают сигнал,","розовые ослабляют. Синяя полоса на дороге даёт ускорение.","Машины проходят друг сквозь друга. За краем трассы — вылет."};
for(int i=0;i<help.Length;i++)Text(help[i],382,170+i*39,17,i<6?white:light);}
}}}
void Option(int y,string label,float val,float min,float max,float step,Action<float> apply){
Text(label,387,y+7,20,white);Btn(772,y,55,43,"−",()=>apply(Sim.Clamp(val-step,min,max)));Text(Math.Round(100*val)+"%",902,y+6,21,mint,true);Btn(985,y,55,43,"+",()=>apply(Sim.Clamp(val+step,min,max)));}
void Start(bool human){
trainer.run=false;trainer.Command(sim.track,human,2);
sim.Start(human);pause=false;debt=0;pre=human?150:0;typing=false;skid.Clear();menu=0;}
void TurboSwitch(){if(sim.manual)return;rate=Turbo?1:10000;if(Turbo){cam=0;if(pause||sim.over)Toggle();}hudTime=0;}
void Toggle(){if(sim.over)Start(sim.manual);else pause=!pause;}
void Select(int k){id=(k+10000)%10000;follow=false;typing=false;if(sim.manual)Start(false);}
protected override void OnMouseDown(MouseButtonEventArgs e){
base.OnMouseDown(e);int x=e.X*W/Width,y=e.Y*H/Height;hudTime=0;
foreach(var pair in actions)if(pair.Key.Contains(x,y)){pair.Value();return;}
if(menu!=0||sim.manual)return;
float nearest=2400;int selected=-1;
foreach(var a in sim.cars){var p=Screen(World(a));float d=(p.X-x)*(p.X-x)+(p.Y-y)*(p.Y-y);if(d<nearest){nearest=d;selected=a.id;}}if(selected>=0)Select(selected);}
protected override void OnKeyDown(KeyboardKeyEventArgs e){
base.OnKeyDown(e);held.Add(e.Key);if(e.IsRepeat)return;var k=e.Key;hudTime=0;
if(k==Key.Escape){if(typing)typing=false;else menu=menu==0?3:0;return;}
if(menu!=0)return;
if(typing){if(k==Key.Enter){int n;if(int.TryParse(digits,out n)&&n>=1&&n<=10000)Select(n-1);typing=false;}
else if(k==Key.BackSpace&&digits.Length>0)digits=digits.Substring(0,digits.Length-1);
else if(k>=Key.Number0&&k<=Key.Number9&&digits.Length<5)digits+=(int)k-(int)Key.Number0;
else if(k>=Key.Keypad0&&k<=Key.Keypad9&&digits.Length<5)digits+=(int)k-(int)Key.Keypad0;return;}
if(k==Key.H){minimal=!minimal;hudTime=0;}if(k==Key.T)TurboSwitch();if(k==Key.X&&!sim.manual){rate=rate==100?1:100;if(rate==100)cam=0;}if(k==Key.F)Start(!sim.manual);if(k==Key.R)Start(sim.manual);if(k==Key.P||k==Key.Enter)Toggle();
if(k==Key.C)cam=(cam+1)%4;
if(k==Key.L){follow=true;if(sim.manual)Start(false);}
if(k==Key.F11)WindowState=WindowState==WindowState.Fullscreen?WindowState.Normal:WindowState.Fullscreen;
if(!sim.manual){if(k==Key.Left)Select(target.id-1);if(k==Key.Right)Select(target.id+1);}}
protected override void OnKeyUp(KeyboardKeyEventArgs e){held.Remove(e.Key);base.OnKeyUp(e);}
protected override void OnFocusedChanged(EventArgs e){if(held!=null)held.Clear();base.OnFocusedChanged(e);}
protected override void OnUnload(EventArgs e){trainer.Stop();base.OnUnload(e);}
protected override void OnUpdateFrame(FrameEventArgs e){
base.OnUpdateFrame(e);
if(sim.manual&&!Focused)pause=true;
bool active=menu==0&&!pause;
if(active&&pre>0){debt+=Math.Min(e.Time,.1)*60;int n=(int)debt;pre=Math.Max(trainer.preparing?60:0,pre-n);debt-=n;}
trainer.turn=(held.Contains(Key.D)||held.Contains(Key.Right)?1:0)-(held.Contains(Key.A)||held.Contains(Key.Left)?1:0);
trainer.gas=(held.Contains(Key.W)||held.Contains(Key.Up)?1:0)-(held.Contains(Key.S)||held.Contains(Key.Down)?1:0);
trainer.drift=held.Contains(Key.Space)?1:0;
trainer.grip=sim.grip;trainer.power=sim.power;trainer.elite=sim.elite;trainer.mutation=sim.mutation;trainer.spread=sim.spread;trainer.boost=sim.bugs;
trainer.rate=sim.manual?1:rate;trainer.auto=auto;trainer.run=active&&pre==0;
var c=target;V axis=Sim.Right(Sim.Dir(c.yaw)),pos=c.pos;int before=sim.gen;
if(trainer.Read(sim)){
if(before!=sim.gen){skid.Clear();hasCam=false;}
else if(c==target&&c.dead==0&&c.finish==0&&c.drift>0&&c.v>5&&(pos-c.pos).LengthSquared<64){V end=Sim.Right(Sim.Dir(c.yaw));skid.Add(new V[]{pos-axis,pos+axis,c.pos-end,c.pos+end});if(skid.Count>550)skid.RemoveAt(0);}}
}}