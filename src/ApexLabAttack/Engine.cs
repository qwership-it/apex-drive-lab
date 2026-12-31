using System.Collections.Generic;
using System;using OpenTK;using OpenTK.Graphics.OpenGL;using V=OpenTK.Vector2;
class Accelerator{
const string code=@"#version 430
layout(local_size_x=128) in;
layout(std430,binding=0) buffer State {vec4 v[];};
layout(std430,binding=1) readonly buffer Genes {float w[];};
layout(std430,binding=2) readonly buffer Road {vec4 road[];};
uniform int size,steps,baseTick,boost;
uniform float grip,power;
const int N=10000;
vec2 rightOf(vec2 a){return vec2(a.y,-a.x);}
vec2 direction(float y){return vec2(sin(y),cos(y));}
float tyre(float f,float m){float u=f/m;return f*inversesqrt(1.+u*u);}
float sig(float a){return a/(1.+abs(a));}
float hit(vec2 a,vec2 b,vec2 d,float t){
 vec2 e=b-a;
 float det=dot(d,rightOf(e));
 float h=dot(a,rightOf(e))/det;
 float u=dot(a,rightOf(d))/det;
 return u>=0.&&u<=1.&&h>=0.&&h<t?h:t;
}
const float angles[7]=float[7](-1.42,-.79,-.34,0.,.34,.79,1.42);
void main(){
 int i=int(gl_GlobalInvocationID.x);if(i>=N)return;
 vec4 end=v[4*N+i];
 if(end.x>0.||end.y>0.)return;
 vec4 pose=v[i],motion=v[N+i],ctrl=v[2*N+i],route=v[3*N+i];
 vec2 p=pose.xy,vel=motion.xy;
 float yaw=pose.z,speed=pose.w,spin=motion.z,side=motion.w;
 float steer=ctrl.x,angle=ctrl.y,pedal=ctrl.z,drift=ctrl.w;
 float progress=route.x,best=route.y;
 int seg=int(route.z),stall=int(route.w);
 for(int k=1;k<=steps;k++){
 int tick=baseTick+k;
 vec2 f=direction(yaw),r=rightOf(f);
 if(tick==1||tick%6==0){
 float x[11];float h[7];
 int lo=max(seg-36,0),hi=min(size,seg+36);
 for(int j=0;j<7;j++){
 vec2 b=direction(angles[j]),d=f*b.y+r*b.x;
 float t=62.;
 vec4 line=road[lo];vec2 left=line.xy-p-11.*line.zw,right=line.xy-p+11.*line.zw;
 for(int q=lo;q<hi;q+=3){
 line=road[min(hi,q+3)];
 vec2 l=line.xy-p-11.*line.zw,rr=line.xy-p+11.*line.zw;
 t=hit(left,l,d,t);t=hit(right,rr,d,t);left=l;right=rr;
 }
 x[j]=t/31.-1.;
 }
 x[7]=speed/45.;x[8]=side/12.;x[9]=spin;x[10]=1.;
 int wi=i;
 for(int j=0;j<6;j++){float u=0.;for(int z=0;z<11;z++){u+=x[z]*w[wi];wi+=N;}h[j]=sig(u);}
 h[6]=1.;
 vec3 outp=vec3(0);
 for(int j=0;j<3;j++){float u=0.;for(int z=0;z<7;z++){u+=h[z]*w[wi];wi+=N;}outp[j]=u;}
 vec2 lane=road[seg].zw;
float off=dot(p-road[seg].xy,lane)/11.,hd=dot(f,lane);
float c1=dot(road[min(size,seg+7)].zw,rightOf(lane)),c2=dot(road[min(size,seg+17)].zw,rightOf(lane)),c3=dot(road[min(size,seg+33)].zw,rightOf(lane));
float load=abs(c2)*x[7]*x[7];
#define W(j) w[i+N*j]
float u=outp.x*.62+W(87)*off+W(88)*hd*2.+W(89)*c1+W(90)*c2+W(91)*c3+W(92)*x[8]+W(93)*x[9]*.4+W(94)*(x[4]-x[2])+W(95)*steer*.3;
float at=clamp(progress*12./float(size),0.,23.);
int block=108+2*int(at),next=min(block+2,154);
float turnBias=mix(w[i+N*block],w[i+N*next],fract(at));
float gasBias=mix(w[i+N*(block+1)],w[i+N*(next+1)],fract(at));
angle=clamp(sig(u*1.6)+turnBias,-1.,1.);
u=outp.y+W(96)*load+W(97)*abs(hd)+W(98)*abs(off)+W(99)*abs(c3)+W(100)*x[7]+W(101)*abs(x[8])+W(102)*(x[3]+1.);
pedal=clamp(.68+.62*u+gasBias,clamp((18.-speed)/4.,-1.,1.),1.);
u=outp.z+W(103)*load+W(104)*abs(x[8])+W(105)*abs(hd)+W(106)*abs(c1)+W(107)*x[7];
drift=speed>22.&&sig(u*1.6)>.83?1.:0.;
 v[5*N+i]=vec4(x[0],x[1],x[2],x[3]);
 v[6*N+i]=vec4(x[4],x[5],x[6],x[7]);
 v[7*N+i]=vec4(x[8],x[9],h[0],h[1]);
 v[8*N+i]=vec4(h[2],h[3],h[4],h[5]);
 v[9*N+i]=vec4(p,yaw,0.);
 }
 float forward=dot(vel,f);side=dot(vel,r);
 float turnRate=(steer*angle<=0.?6.2:3.85)/60.;
 steer+=clamp(angle-steer,-turnRate,turnRate);
 float wheel=steer*.42/(1.+.00122*forward*forward);
 float engine=pedal>=0.?pedal*(forward< -1.?29.:19.*power):pedal*32.;
 float mu=grip*(24.+.0135*forward*forward);
 float load=clamp(engine*.0035,-.13,.10);
 float frontMax=mu*(.52-load)*max(.64,1.-.105*abs(pedal));
 float rearMax=mu*(.48+load)*(1.-.12*abs(pedal))*(1.-.76*drift);
 float den=max(8.,abs(forward));
 float sa=(forward*wheel-side-1.42*spin)/den,sb=(1.54*spin-side)/den;
 float front=tyre(sa*220.,frontMax),rear=tyre(sb*235.,rearMax);
 float moment=(front*1.42-rear*1.54)/1.98;
 spin=clamp(spin+(moment-spin*(1.15+max(0.,7.-abs(forward))))/60.,-3.4,3.4);
 float drive=clamp(engine,-mu*.94,mu*.84);
 float resist=.00375*forward*abs(forward)+.078*forward+(drift*8.+.28)*clamp(forward*3.,-1.,1.);
 forward=clamp(forward+(drive-resist-front*wheel)/60.,0.,82.);
 side+=(front+rear)/60.;
 vel=f*forward+r*side;yaw+=spin/60.;p+=vel/60.;speed=length(vel);
 int n=seg;float nearest=1e20;
 for(int j=-2;j<=2;j++){int b=clamp(seg+j,0,size);vec2 dv=p-road[b].xy;float ds=dot(dv,dv);if(ds<nearest){nearest=ds;n=b;}}
 seg=n;vec4 path=road[n];vec2 delta=p-path.xy;float off=dot(delta,path.zw);
 progress=float(n*2)+dot(path.zw,rightOf(delta));
 if(boost==1&&progress>=40.&&progress<42.&&best<40.&&abs(off+3.)<2.)vel*=1.24;
 best=max(best,progress);
 end.w=max(end.w,abs(off));if(abs(off)>11.||progress< -13.){end.y=float(tick);end.z=1.;break;}
 if(progress>=float(size*2)){end.x=float(tick);break;}
 if(progress<best-1.5||speed<2.)stall++;else stall=0;
 if(stall>36||tick>60*(12+size/6)||best-progress>3.){end.y=float(tick);break;}
 }
 v[i]=vec4(p,yaw,speed);v[N+i]=vec4(vel,spin,side);v[2*N+i]=vec4(steer,angle,pedal,drift);v[3*N+i]=vec4(progress,best,seg,stall);v[4*N+i]=end;
}";
public static int Shader(ShaderType kind,string src){
int sh=GL.CreateShader(kind);GL.ShaderSource(sh,src);GL.CompileShader(sh);int success;GL.GetShader(sh,ShaderParameter.CompileStatus,out success);if(success==0)throw new Exception(GL.GetShaderInfoLog(sh));return sh;}
public static int Program(params int[] shaders){int p=GL.CreateProgram();foreach(int sh in shaders)GL.AttachShader(p,sh);GL.LinkProgram(p);int success;GL.GetProgram(p,GetProgramParameterName.LinkStatus,out success);if(success==0)throw new Exception(GL.GetProgramInfoLog(p));foreach(int sh in shaders)GL.DeleteShader(sh);return p;}
const int N=Sim.N,S=4*N;
int program;
int[] buffers=new int[3];
float[] data=new float[S*10],dna=new float[N*156];
OpenTK.NativeWindow window;
OpenTK.Graphics.GraphicsContext context;
public Accelerator(){
window=new OpenTK.NativeWindow(1,1,"APEX Compute",GameWindowFlags.Default,OpenTK.Graphics.GraphicsMode.Default,DisplayDevice.Default);
context=new OpenTK.Graphics.GraphicsContext(OpenTK.Graphics.GraphicsMode.Default,window.WindowInfo,4,3,OpenTK.Graphics.GraphicsContextFlags.Default);
context.MakeCurrent(window.WindowInfo);context.LoadAll();
program=Program(Shader(ShaderType.ComputeShader,code));GL.UseProgram(program);GL.GenBuffers(3,buffers);}
public void Close(){context.Dispose();window.Dispose();}
void Upload(int index,float[] values){
GL.BindBuffer(BufferTarget.ShaderStorageBuffer,buffers[index]);GL.BufferData(BufferTarget.ShaderStorageBuffer,new IntPtr(values.Length*4),values,BufferUsageHint.DynamicCopy);GL.BindBufferBase(BufferRangeTarget.ShaderStorageBuffer,index,buffers[index]);}
void Reset(Sim sim){
Array.Clear(data,0,data.Length);
for(int i=0;i<N;i++){Car a=sim.cars[i];data[4*i]=a.pos.X;data[4*i+1]=a.pos.Y;
for(int j=0;j<156;j++)dna[i+N*j]=a.w[j];}
float[] track=new float[(sim.len+1)*4];for(int j=0;j<=sim.len;j++){track[j*4]=sim.path[j].X;track[j*4+1]=sim.path[j].Y;track[j*4+2]=sim.normal[j].X;track[j*4+3]=sim.normal[j].Y;}
Upload(2,track);Upload(1,dna);Upload(0,data);GL.Uniform1(GL.GetUniformLocation(program,"size"),sim.len);}
public void Run(Sim sim,int count){
if(sim.tick==0)Reset(sim);
GL.Uniform1(GL.GetUniformLocation(program,"baseTick"),sim.tick);GL.Uniform1(GL.GetUniformLocation(program,"steps"),count);
GL.Uniform1(GL.GetUniformLocation(program,"grip"),sim.grip);GL.Uniform1(GL.GetUniformLocation(program,"power"),sim.power);GL.Uniform1(GL.GetUniformLocation(program,"boost"),sim.bugs?1:0);
GL.DispatchCompute((N+127)/128,1,1);
GL.MemoryBarrier(MemoryBarrierFlags.BufferUpdateBarrierBit|MemoryBarrierFlags.ShaderStorageBarrierBit);
GL.GetBufferSubData(BufferTarget.ShaderStorageBuffer,IntPtr.Zero,new IntPtr(data.Length*4),data);
for(int i=0;i<N;i++){
var a=sim.cars[i];if(a.finish!=0||a.dead!=0)continue;int j=i*4;
a.pos.X=data[j];a.pos.Y=data[j+1];a.yaw=data[j+2];a.v=data[j+3];
a.vel.X=data[j+S];a.vel.Y=data[j+S+1];a.spin=data[j+S+2];a.side=data[j+S+3];
a.steer=data[j+2*S];a.angle=data[j+2*S+1];a.pedal=data[j+2*S+2];a.drift=data[j+2*S+3];
a.progress=data[j+3*S];a.best=data[j+3*S+1];a.seg=(int)data[j+3*S+2];a.stall=(int)data[j+3*S+3];
a.finish=(int)data[j+4*S];a.dead=(int)data[j+4*S+1];a.off=data[j+4*S+2]!=0;a.edgeRisk=data[j+4*S+3];
for(int b=0;b<4;b++){a.input[b]=data[j+5*S+b];a.input[4+b]=data[j+6*S+b];a.h[2+b]=data[j+8*S+b];}
a.input[8]=data[j+7*S];a.input[9]=data[j+7*S+1];a.h[0]=data[j+7*S+2];a.h[1]=data[j+7*S+3];
a.source=new V(data[j+9*S],data[j+9*S+1]);a.heading=data[j+9*S+2];
}
sim.Advance(count);}
public static void Test(){
var sim=new Sim();sim.Track(0,false);var gpu=new Accelerator();var sw=System.Diagnostics.Stopwatch.StartNew();
for(int i=0;i<8;i++){sw.Restart();int calls=0;while(!sim.over){gpu.Run(sim,96);calls++;if(calls>100)throw new Exception("timeout");}
int ticks=sim.tick;Console.Write("generation "+sim.gen+" finish "+sim.done+" time "+sim.record+" ticks "+ticks+" GPU ms "+sw.ElapsedMilliseconds);sim.Breed();Console.WriteLine(" total "+sw.ElapsedMilliseconds+" x"+(ticks*1000.0/60/sw.ElapsedMilliseconds).ToString("F1"));}
gpu.Close();}
}
class Trainer{
public volatile bool quit,run,auto=true,human,boost=true,qualify=true,preparing;public volatile int warm;
public volatile int rate=1,request,track;
public volatile float gas,turn,drift,grip=1,power=1,elite=.03f,spread=.14f,mutation=.22f,actual;
public volatile string status="...";

public int revision,visible,stamp=-1;public volatile int epoch;
object guard=new object();
Sim stage=new Sim();
System.Threading.Thread worker;
public void Init(){worker=new System.Threading.Thread(Work);worker.IsBackground=true;worker.Name="Apex training";worker.Start();}
public void Stop(){quit=true;if(worker!=null)worker.Join(1000);}
public void Command(int t,bool manual,int op){
lock(guard){track=t;human=manual;request=op;warm=0;preparing=manual&&qualify;epoch++;visible=revision;actual=0;}}
static void Pose(Car a,Car b){
b.dead=a.dead;b.finish=a.finish;b.off=a.off;b.v=a.v;b.yaw=a.yaw;b.pos=a.pos;b.vel=a.vel;
b.steer=a.steer;b.drift=a.drift;b.side=a.side;b.progress=a.progress;b.best=a.best;b.pedal=a.pedal;b.spin=a.spin;b.source=a.source;b.heading=a.heading;}
static float[] angles={-1.42f,-.79f,-.34f,0,.34f,.79f,1.42f};
static void Mirror(Sim s,Sim d){
bool genes=s.gen!=d.gen||s.track!=d.track||d.tick==0;
d.gen=s.gen;d.track=s.track;d.tick=s.tick;d.alive=s.alive;d.done=s.done;d.over=s.over;d.manual=s.manual;d.record=s.record;d.topDist=s.topDist;d.playerTime=s.playerTime;
d.history.Clear();d.history.AddRange(s.history);
d.first=d.cars[s.first.id];d.second=d.cars[s.second.id];Pose(s.player,d.player);
for(int i=0;i<Sim.N;i++){var a=s.cars[i];var b=d.cars[i];Pose(a,b);
if(genes)System.Buffer.BlockCopy(a.w,0,b.w,0,624);
Array.Copy(a.h,b.h,6);Array.Copy(a.input,b.input,10);}}
public bool Read(Sim d){
lock(guard){if(visible==revision||stamp!=epoch)return false;Mirror(stage,d);visible=revision;}
return true;}
public void Beams(Car c){for(int i=0;i<7;i++)c.rays[i]=c.source+Sim.Dir(c.heading+angles[i])*((c.input[i]+1)*31);}
void Work(){
Accelerator gpu=null;
try{gpu=new Accelerator();status="GPU";}catch{status="CPU";}
Sim s=new Sim();int current=-1;var sw=System.Diagnostics.Stopwatch.StartNew();double last=0,due=0,ended=0,measure=0,savedAt=0,published=0;int lastRate=0;int steps=0;bool dirty=false,waiting=false;
try{
while(!quit){
int op=0,t=0;bool manual=false;
lock(guard){if(epoch!=current){op=request;current=epoch;t=track;manual=human;}}
double now=sw.Elapsed.TotalSeconds;
if(op!=0){
if(op==1||op==3){if(dirty&&op==1)s.Save();s.Track(t,op==1);dirty=false;if(op==3)s.Save();}
else{
if(s.path==null||s.track!=t){if(dirty)s.Save();s.Track(t,true);dirty=false;}
if(s.over){s.Breed();dirty=true;}
if(manual&&preparing&&gpu!=null){
s.grip=grip;s.power=power;s.bugs=boost;s.elite=elite;s.mutation=mutation;s.spread=spread;
double limit=sw.Elapsed.TotalSeconds+1.85;
int rounds=Math.Min(12,Math.Max(2,13-s.gen));
s.Start(false);
for(int train=0;train<rounds&&!quit&&current==epoch;train++){
while(!s.over&&!quit&&current==epoch&&sw.Elapsed.TotalSeconds<limit){
int batch=s.done==0?180:Math.Min(180,Math.Max(1,s.first.finish+286-s.tick));
gpu.Run(s,batch);}
if(!s.over)break;
s.Breed();dirty=true;lock(guard){if(current==epoch)warm=train+1;}}
}
s.Start(manual);lock(guard){if(current==epoch)preparing=false;}}
due=0;steps=0;measure=last=sw.Elapsed.TotalSeconds;waiting=false;now=last;
lock(guard){if(epoch==current){stage.gen=-1;Mirror(s,stage);stamp=current;revision++;}}}
if(current<0||!run||s.over&&(!auto||s.manual)){
if(current>=0&&steps>0){lock(guard){if(current==epoch){Mirror(s,stage);stamp=current;revision++;}}}
if(dirty&&now-savedAt>.6){s.Save();savedAt=now;dirty=false;}
last=measure=now;steps=0;due=0;System.Threading.Thread.Sleep(3);continue;}
s.grip=grip;s.power=power;s.bugs=boost;s.elite=elite;s.mutation=mutation;s.spread=spread;
if(s.over){
if(!waiting){waiting=true;ended=now;}
if(rate<20&&now-ended<.75/rate){measure=last=now;steps=0;System.Threading.Thread.Sleep(2);continue;}
s.Breed();waiting=false;dirty=true;
if(now-savedAt>12){s.Save();dirty=false;savedAt=now;}}
int factor=s.manual?1:rate;
bool turbo=factor==10000;
if(lastRate!=factor){lastRate=factor;due=0;steps=0;measure=now;actual=0;last=now;}
due=Math.Min(turbo?600:240,due+Math.Max(0,now-last)*60*factor);last=now;
int count=Math.Min(gpu!=null?(turbo?240:120):6,(int)due);
if(count<Math.Min(gpu==null?6:60,factor)){System.Threading.Thread.Sleep(1);continue;}
if(s.done>0&&!s.manual)count=Math.Min(count,Math.Max(1,s.first.finish+286-s.tick));
s.player.angle=turn;s.player.pedal=gas;s.player.drift=drift;
if(gpu!=null)gpu.Run(s,count);
else{int baseTick=s.tick;System.Threading.Tasks.Parallel.For(0,Sim.N,new System.Threading.Tasks.ParallelOptions{MaxDegreeOfParallelism=Math.Min(8,Math.Max(1,Environment.ProcessorCount-2))},i=>{for(int j=1;j<=count;j++)s.Move(s.cars[i],false,baseTick+j);});s.Advance(count);}
due-=count;steps+=count;if(s.over)dirty=true;
now=sw.Elapsed.TotalSeconds;
if(now-measure>.55){actual=(float)(steps/(60*(now-measure)));steps=0;measure=now;}
if((s.over&&(!turbo||!auto))||now-published>(turbo?.06:.012)||!run){
lock(guard){if(current==epoch){Mirror(s,stage);stamp=current;revision++;}}published=now;}
}
if(dirty)s.Save();
}catch(Exception ex){status="ERR";System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"ApexWorker.log"),ex.ToString());}
finally{if(gpu!=null)gpu.Close();}}
}
class Fleet{
const string vs=@"#version 330 compatibility
layout(location=0) in vec4 shape;
layout(location=1) in vec4 pose;
layout(location=2) in vec4 paint;
out vec4 col;
void main(){
 float a=pose.w,b=paint.w;
 vec3 p=shape.xyz;
 p.yz=mat2(cos(b),sin(b),-sin(b),cos(b))*p.yz;
 p.xz=mat2(cos(a),sin(a),-sin(a),cos(a))*p.xz;
 gl_Position=gl_ModelViewProjectionMatrix*vec4(pose.xyz+p,1.);
 vec3 c=shape.w<0.?vec3(.055,.086,.165)*(-shape.w):paint.xyz*shape.w;
 col=vec4(c,.365);
}";
const string fs=@"#version 330 compatibility
in vec4 col;out vec4 frag;
void main(){frag=col;}";
int mesh,indices,instances,program,vertexCount;
float[] poses=new float[Sim.N*8];
List<float> verts=new List<float>();
void Point(Vector3 a,float shade){verts.Add(a.X);verts.Add(a.Y);verts.Add(a.Z);verts.Add(shade);}
void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float k){Point(a,k);Point(b,k);Point(c,k);Point(c,k);Point(d,k);Point(a,k);}
void Block(float x,float y,float z,float w,float h,float d,float col){
var p=new Vector3(x-w/2,y-h/2,z-d/2);var l=Vector3.UnitX*w;var r=Vector3.UnitZ*d;var t=Vector3.UnitY*h;
Quad(p+t,p+l+t,p+l+r+t,p+r+t,col*1.12f);
Quad(p,p+l,p+l+t,p+t,col*.86f);Quad(p+r,p+r+l,p+r+l+t,p+r+t,col*.78f);
Quad(p,p+r,p+r+t,p+t,col*.93f);Quad(p+l,p+l+r,p+l+r+t,p+l+t,col*.66f);}
void Wheel(float x,float z,float rad,float w){
var mid=new Vector3(x,rad,z);var axis=Vector3.UnitX*(w/2);
for(int i=0;i<8;i++){var a=Sim.Dir(i*Sim.pi/4)*rad;var b=Sim.Dir((i+1)*Sim.pi/4)*rad;
var p=mid+new Vector3(0,a.Y,a.X);var q=mid+new Vector3(0,b.Y,b.X);
Quad(p-axis,p+axis,q+axis,q-axis,-1-a.Y);
var outer=axis*Math.Sign(x);Point(mid+outer,-1);Point(p+outer,-1);Point(q+outer,-1);}}
public Fleet(){
program=Accelerator.Program(Accelerator.Shader(ShaderType.VertexShader,vs),Accelerator.Shader(ShaderType.FragmentShader,fs));
Block(0,.37f,.47f,1.66f,.44f,2.25f,1);Block(0,.22f,-2.36f,2.12f,.135f,.46f,1);
Block(0,1.14f,2.11f,1.98f,.17f,.49f,1);
Block(0,.7f,2.1f,.33f,.82f,.16f,-1);
Block(0,.85f,-.2f,.4f,.42f,.41f,-2);
for(int s=-1;s<=1;s+=2){
Wheel(s*1.04f,-1.57f,.396f,.42f);Wheel(s*1.04f,1.58f,.45f,.53f);
Block(s*.96f,1,2.11f,.07f,.54f,.66f,1);
Quad(new Vector3(0,.4f,-2.58f),new Vector3(s*.23f,.29f,-2.58f),new Vector3(s*.62f,.35f,-.54f),new Vector3(0,.8f,-.44f),.93f);
Quad(new Vector3(0,1.18f,.22f),new Vector3(s*.53f,.52f,.16f),new Vector3(s*.2f,.34f,1.93f),new Vector3(0,.58f,1.95f),1.04f);}
var lookup=new System.Collections.Generic.Dictionary<Vector4,ushort>();var unique=new List<float>();var ix=new List<ushort>();
for(int i=0;i<verts.Count;i+=4){var key=new Vector4(verts[i],verts[i+1],verts[i+2],verts[i+3]);ushort v;if(!lookup.TryGetValue(key,out v)){lookup.Add(key,v=(ushort)lookup.Count);for(int j=0;j<4;j++)unique.Add(verts[i+j]);}ix.Add(v);}
indices=GL.GenBuffer();GL.BindBuffer(BufferTarget.ElementArrayBuffer,indices);GL.BufferData(BufferTarget.ElementArrayBuffer,(IntPtr)(ix.Count*2),ix.ToArray(),BufferUsageHint.StaticDraw);GL.BindBuffer(BufferTarget.ElementArrayBuffer,0);
mesh=GL.GenBuffer();instances=GL.GenBuffer();
GL.BindBuffer(BufferTarget.ArrayBuffer,mesh);GL.BufferData(BufferTarget.ArrayBuffer,(IntPtr)(unique.Count*4),unique.ToArray(),BufferUsageHint.StaticDraw);vertexCount=verts.Count/4;GL.BindBuffer(BufferTarget.ArrayBuffer,0);}
public void Draw(Sim sim,System.Drawing.Color[] colors,Matrix4 view,Matrix4 proj){
int n=0;Matrix4 clip=view*proj;
foreach(var a in sim.cars){
if(a==sim.first||sim.tick==0)continue;
float t=a.off?Math.Min(4,(sim.tick-a.dead)*Sim.dt):0;
float x=a.pos.X+t*a.vel.X,y=.035f-10*t*t,z=-a.pos.Y-a.vel.Y*t;
float w=x*clip.M14+y*clip.M24+z*clip.M34+clip.M44;
if(w< -3||Math.Abs(x*clip.M11+y*clip.M21+z*clip.M31+clip.M41)>w+8||Math.Abs(x*clip.M12+y*clip.M22+z*clip.M32+clip.M42)>w+8)continue;
int i=n*8;poses[i]=x;poses[i+1]=y;poses[i+2]=z;poses[i+3]=a.yaw;
var c=colors[a.id%8];poses[i+4]=c.R/255f;poses[i+5]=c.G/255f;poses[i+6]=c.B/255f;poses[i+7]=t*2.15f;n++;}
if(n==0)return;
GL.UseProgram(program);
GL.BindBuffer(BufferTarget.ArrayBuffer,mesh);GL.EnableVertexAttribArray(0);GL.VertexAttribPointer(0,4,VertexAttribPointerType.Float,false,16,0);
GL.BindBuffer(BufferTarget.ArrayBuffer,instances);GL.BufferData(BufferTarget.ArrayBuffer,(IntPtr)(n*32),poses,BufferUsageHint.StreamDraw);
for(int j=1;j<=2;j++){GL.EnableVertexAttribArray(j);GL.VertexAttribPointer(j,4,VertexAttribPointerType.Float,false,32,(j-1)*16);GL.VertexAttribDivisor(j,1);}
GL.BindBuffer(BufferTarget.ElementArrayBuffer,indices);GL.DrawElementsInstanced(PrimitiveType.Triangles,vertexCount,DrawElementsType.UnsignedShort,IntPtr.Zero,n);GL.BindBuffer(BufferTarget.ElementArrayBuffer,0);
for(int j=0;j<=2;j++){GL.DisableVertexAttribArray(j);GL.VertexAttribDivisor(j,0);}GL.BindBuffer(BufferTarget.ArrayBuffer,0);GL.UseProgram(0);}
}
class Atmosphere{
int sky,track,paint;
public void Body(){GL.UseProgram(paint);}
const string screen=@"#version 330 compatibility
uniform vec3 forward,up,horiz;
out vec3 ray;
void main(){
gl_Position=gl_Vertex;ray=forward+up*gl_Vertex.y+horiz*gl_Vertex.x;
}";
const string skySource=@"#version 330 compatibility
in vec3 ray;
out vec4 frag;
uniform vec3 origin,zenith,tint;
uniform sampler2D grain;
uniform int theme;
float n(vec2 p){return (textureLod(grain,p/512.,0.).r-.52)*2.1;}
float fbm(vec2 p){
mat2 m=mat2(1.71,-1.23,1.23,1.71);
float f=.53*n(p);p=m*p;f+=.27*n(p);p=m*p;f+=.13*n(p);p=m*p;return f+.07*n(p);}
void main(){
vec3 d=normalize(ray);
vec3 sun=normalize(vec3(-.44,.19,-.87));
float s=max(dot(d,sun),0.);
vec3 sunCol=theme==3?vec3(.82,.83,1.):vec3(1.,.88,.59);
vec3 lightCol=theme==3?vec3(.96,.51,.73):mix(vec3(.87,.968,1.),sunCol,s*.42);
float high=clamp(d.y*2.+.025,0.,1.);
vec3 col=mix(lightCol,zenith,pow(high,.62));
vec2 p=d.xz/max(.015,d.y+.085)*1.8+origin.xz*.001;
float wisps=fbm(p*vec2(.75,1.3));
col=mix(col,mix(lightCol,vec3(1.),.65),smoothstep(.48,.71,wisps)*smoothstep(-.04,.105,d.y)*.86);
float h=pow(s,14.)*.24+pow(s,380.)*.46+smoothstep(.99945,.99975,s);
col+=h*sunCol;
if(theme==3&&d.y>.025){float f=n(floor(d.xz/(d.y+.4)*640.));col+=smoothstep(.967,1.,f)*.7;}
if(d.y<.14){
vec2 v=d.xz*4.5+origin.xz*.0005;
float hills=fbm(v)*.23-.112;
vec3 ridge=mix(tint,zenith,.45);
col=mix(col,mix(lightCol,ridge,.53),1.-smoothstep(hills-.004,hills+.002,d.y));
float nearHills=fbm(v*1.72+16.)*.215-.166;
col=mix(col,mix(ridge,lightCol,.26),1.-smoothstep(nearHills-.003,nearHills+.002,d.y));}
if(d.y<-.025){
vec2 ground=(d.xz*(215.+origin.y)/max(-d.y,.025)+origin.xz)*.005;
float cm=fbm(ground*.65);
vec3 sea=mix(tint*.78,tint*1.12,cm);
float banks=smoothstep(.525,.75,cm);
sea=mix(sea,mix(tint,lightCol,.76),banks*.89);
col=mix(col,sea,smoothstep(.025,.184,-d.y));}
frag=vec4(col,1.);
}";
const string roadVert=@"#version 330 compatibility
out vec2 uv;out vec3 pos;
void main(){pos=gl_Vertex.xyz;uv=gl_MultiTexCoord0.xy;
gl_Position=gl_ModelViewProjectionMatrix*gl_Vertex;}";
const string roadFrag=@"#version 330 compatibility
uniform vec3 eye;
uniform sampler2D grain;
in vec2 uv;in vec3 pos;out vec4 frag;
void main(){
vec3 D=normalize(eye-pos);
float dist=length(eye-pos);
float coarse=texture(grain,uv*.083).r-.75;
float fine=texture(grain,uv*1.23).r-.75;
float rib=texture(grain,uv*vec2(.74,.04)).r-.75;
float x=abs(uv.x*9.);
float track=exp(-pow(abs(x-3.)*.52,2.));
float wear=exp(-pow(abs(x-7.7)*1.4,2.));
float cut=1.-smoothstep(.0,.012+fwidth(x),abs(x-5.62));
vec3 base=vec3(.248,.301,.367)+.13*coarse+.25*fine+.058*rib;
base-=.050*track+.022*wear+.036*cut;
float rim=pow(1.-clamp(D.y,0.,1.),3.);
float sun=pow(max(dot(D,normalize(vec3(.44,.19,.87))),0.),14.);
vec3 light=mix(vec3(.50,.75,.95),vec3(1.,.83,.57),sun);
base+=light*rim*(.13+.28*sun)*(1.+rib+fine);
base=mix(base,vec3(.56,.73,.85),smoothstep(75.,330.,dist)*.48);
frag=vec4(base,1.);
}";
const string bodyVert=@"#version 330 compatibility
out vec3 localView;out vec4 pigment;
void main(){
vec4 p=gl_ModelViewMatrix*gl_Vertex;localView=p.xyz;gl_Position=gl_ProjectionMatrix*p;pigment=gl_Color;
}";
const string bodyFrag=@"#version 330 compatibility
in vec3 localView;in vec4 pigment;out vec4 frag;
void main(){
vec3 n=normalize(cross(dFdx(localView),dFdy(localView)));
vec3 viewDir=normalize(-localView);
if(dot(n,viewDir)<0.)n=-n;
vec3 reflectDir=reflect(-viewDir,n);
float fresnel=pow(1.-clamp(dot(n,viewDir),0.,1.),3.);
float coat=smoothstep(.15,.43,max(pigment.r,pigment.g));
float strip=exp(-pow(abs(reflectDir.y-.36)*13.,2.));
float gloss=pow(max(0.,dot(reflectDir,normalize(vec3(-.44,.65,.6)))),36.);
vec3 env=mix(vec3(.09,.15,.23),vec3(.62,.85,1.),smoothstep(-.4,.85,reflectDir.y));
vec3 base=pigment.rgb*(.82+.24*max(0.,dot(n,normalize(vec3(-.52,.72,.44)))));
base=mix(base,env,(.045+.32*fresnel)*(.32+.68*coat));
base+=vec3(.83,.94,1.)*(strip*.13+gloss*.49)*(.42+coat*.58);
frag=vec4(base,pigment.a);
}";
public Atmosphere(){
paint=Accelerator.Program(Accelerator.Shader(ShaderType.VertexShader,bodyVert),Accelerator.Shader(ShaderType.FragmentShader,bodyFrag));
sky=Accelerator.Program(Accelerator.Shader(ShaderType.VertexShader,screen),Accelerator.Shader(ShaderType.FragmentShader,skySource));
track=Accelerator.Program(Accelerator.Shader(ShaderType.VertexShader,roadVert),Accelerator.Shader(ShaderType.FragmentShader,roadFrag));}
void Vec(int shader,string name,Vector3 data){GL.Uniform3(GL.GetUniformLocation(shader,name),data);}
public void Draw(Vector3 from,Vector3 at,float aspect,float lens,int texture,int theme,System.Drawing.Color z,System.Drawing.Color fog){
Vector3 fw=(at-from).Normalized(),rt=Vector3.Cross(fw,Vector3.UnitY).Normalized(),up=Vector3.Cross(rt,fw);
float size=(float)Math.Tan(lens*.5);
GL.BindTexture(TextureTarget.Texture2D,texture);
GL.UseProgram(sky);
Vec(sky,"forward",fw);Vec(sky,"horiz",rt*aspect*size);Vec(sky,"up",up*size);
Vec(sky,"origin",from);Vec(sky,"zenith",new Vector3(z.R,z.G,z.B)/255f);
Vec(sky,"tint",new Vector3(fog.R,fog.G,fog.B)/255f);
GL.Uniform1(GL.GetUniformLocation(sky,"theme"),theme);
GL.Begin(PrimitiveType.Quads);GL.Vertex2(-1,-1);GL.Vertex2(1,-1);GL.Vertex2(1,1);GL.Vertex2(-1,1);GL.End();
GL.UseProgram(track);Vec(track,"eye",from);GL.UseProgram(0);}
public void Pavement(){GL.UseProgram(track);}
}
