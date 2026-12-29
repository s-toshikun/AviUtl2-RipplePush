using System;
using System.Runtime.InteropServices;
using System.Linq;
using System.Linq.Expressions;
using System.Windows.Forms;
using System.Collections.Generic;
using P=System.IntPtr;
using R=RipplePush;
class Test{
 [DllImport("kernel32",CharSet=CharSet.Unicode)] static extern P LoadLibrary(string file);
 [DllImport("kernel32",ExactSpelling=true)] static extern P GetProcAddress(P mod,string name);
 delegate void Entry(P host);
 static Delegate get,reg,add,menu;
 static Dictionary<string,P> entries=new Dictionary<string,P>();
 public static void RegisterMenu(P caption,P arg,Delegate fn){
  entries.Add(Marshal.PtrToStringUni(caption),arg);menu=fn;
 }
 static readonly string[] labels={"中間点は時間に合わせて比例移動","中間点は開始点からの距離を維持","中間点は終了点からの距離を維持","収まらない中間点だけ左詰め"};
 public static P Handle(){return new P(5);}
 static bool registered;
 [DllImport("user32")] static extern P SetParent(P h,P parent);
 [DllImport("user32")] static extern int GetWindowLong(P h,int i);
 [DllImport("user32")] static extern int SetWindowLong(P h,int i,int v);
 [DllImport("user32")] static extern bool IsWindowVisible(P h);
 [DllImport("user32")] static extern bool ShowWindow(P h,int how);
 [DllImport("user32")] static extern bool MoveWindow(P h,int x,int y,int w,int height,bool paint);
 static Form host;
 static P client;static bool hiddenAtStart;
 public static void Set(P title,P hwnd){
  client=hwnd;registered=hwnd!=P.Zero&&Marshal.PtrToStringUni(title)=="RipplePush";hiddenAtStart=!IsWindowVisible(hwnd)&&(GetWindowLong(hwnd,-16)&0x40000000)!=0;
  Console.WriteLine("before attach visible="+IsWindowVisible(hwnd)+" style="+GetWindowLong(hwnd,-16).ToString("X"));
  SetWindowLong(hwnd,-16,(GetWindowLong(hwnd,-16)&0x7fffffff)|0x40000000);
  SetParent(hwnd,host.Handle);MoveWindow(hwnd,0,0,580,310,true);
 }
 static void EmbeddedTest(){
  host.Show();host.Update();
  Control c=Control.FromHandle(client);
  Func<int> visible=()=>c.Controls.Cast<Control>().Count(x=>IsWindowVisible(x.Handle));
  Console.WriteLine("embedded: "+IsWindowVisible(client)+" children: "+visible()+"/"+c.Controls.Count);
  Assert(hiddenAtStart&&c.Visible&&IsWindowVisible(client)&&visible()==16);
  ShowWindow(client,0);Assert(!IsWindowVisible(client));ShowWindow(client,5);host.Update();
  Console.WriteLine("explicit ShowWindow: "+visible());
  host.Hide();host.Show();host.Update();Console.WriteLine("reshow: "+visible());Assert(visible()==16&&c.Visible);
  host.Hide();
 }
 static void Assert(bool ok){if(!ok)throw new Exception("Assertion failed");}
 static void ExpectFail(Action fn){try{fn();}catch(Exception){return;}throw new Exception("Expected rejection");}
 class Clip{public int layer;public int[] f;public bool sel;}
 static Dictionary<P,Clip> db;
 static int calls,fail,uid;
 static R.Api Fake(){
  db=new Dictionary<P,Clip>();calls=fail=uid=0;
  Func<P[]> selected=()=>db.Keys.Where(k=>db[k].sel).Reverse().ToArray();
  Func<P,int[],byte> commit=(key,pts)=>{
   if(++calls==fail)return 0;
   if(pts[0]<0||pts.Where((v,i)=>i>0&&v<pts[i-1]).Any())return 0;
   if(db.Any(e=>e.Key!=key&&e.Value.layer==db[key].layer&&e.Value.f[0]<=pts.Last()&&e.Value.f.Last()>=pts[0]))return 0;
   db[key].f=pts;return 1;
  };
  return new R.Api{
   num=()=>selected().Length,pick=i=>selected()[i],locked=l=>0,id=p=>p.ToInt64(),
   count=p=>db[p].f.Length-1,point=(p,i)=>db[p].f[i],
   where=p=>new R.Pos{layer=db[p].layer,start=db[p].f[0],end=db[p].f.Last()},
   find=(l,t)=>db.Keys.Where(p=>db[p].layer==l&&db[p].f.Last()>=t).OrderBy(p=>db[p].f[0]).FirstOrDefault(),
   move=(p,l,t)=>commit(p,db[p].f.Select(x=>x-db[p].f[0]+t).ToArray()),
   edge=(p,i,t)=>commit(p,db[p].f.Select((x,j)=>j==i?t:x).ToArray())
  };
 }
 static void Row(int s,int len,bool select){
  for(int l=0;l<4;l++)db.Add(new P(++uid),new Clip{sel=select,layer=l,f=len>=5?new[]{s,s+len/2,s+len-1}:new[]{s,s+len-1}});
 }
 static void TestRebind(){
  var a=Fake();Row(1500,144,true);Row(1644,158,true);
  var before=R.Capture(a);
  Assert(before.Last-before.First+1==302);
  R.Plan(before,240,true,true,true);
  foreach(var c in db.Values)c.sel=false;
  ExpectFail(()=>R.Capture(a)); // v1.0 fails here after the dialog closed.
  foreach(var x in before.Selected)x.o=P.Zero;
  a.num=()=>{throw new Exception("Selection was queried again");};
  a.pick=i=>{throw new Exception("Old selection used");};
  var current=R.Rebind(a,before);
  R.Apply(a,R.Plan(current,240,true,true,true));
  Assert(db.All(e=>e.Value.f[0]==(e.Key.ToInt32()<=4?1500:1740)&&e.Value.f.Last()==(e.Key.ToInt32()<=4?1739:1979)));
  Console.WriteLine("PASS selection cleared: 2 x 4, 302 -> 480 (+178)");
  a=Fake();int pos=1604;
  foreach(int n in new[]{70,110,150,260,290,85}){Row(pos,n,true);pos+=n+9;}
  Row(pos,32,false);before=R.Capture(a);
  foreach(var c in db.Values)c.sel=false;
  current=R.Rebind(a,before);
  R.Apply(a,R.Plan(current,240,false,true,true));
  for(int i=1;i<=28;i++){
   int first=1604+240*((i-1)/4);
   var f=db[new P(i)].f;
   if(i>24)first+=9;
   Assert(f[0]==first&&f.Last()==first+(i<=24?239:31));
  }
  Console.WriteLine("PASS 6 x 4 contiguous, 1440 frames plus preserved tail gap");
  a=Fake();Row(30,144,true);Row(174,160,false);before=R.Capture(a);
  db[new P(5)].f[1]++;ExpectFail(()=>R.Rebind(a,before));db[new P(5)].f[1]--;
  a.id=p=>1234;ExpectFail(()=>R.Rebind(a,before));
  a.id=p=>p.ToInt64();db.Remove(new P(2));ExpectFail(()=>R.Rebind(a,before));Assert(calls==0);
  Console.WriteLine("PASS changed tail, replacement and deletion refused before writes");
 }
 static P ClipAt(int layer,bool selected,params int[] f){
  var k=new P(++uid);db.Add(k,new Clip{layer=layer,sel=selected,f=f});return k;
 }
 static void Horizontal(){
  var a=Fake();var one=ClipAt(0,true,120,139);var two=ClipAt(0,true,140,189);
  var third=ClipAt(3,true,108,138);var fourth=ClipAt(3,false,139,150);
  ClipAt(8,false,115,270);
  var s=R.Capture(a);
  R.Apply(a,R.Plan(R.Rebind(a,s),40,true,true,R.Mode.Scale,s.ids));
  Assert(db[one].f.SequenceEqual(new[]{120,159})&&db[two].f.SequenceEqual(new[]{160,199}));
  Assert(db[third].f.SequenceEqual(new[]{108,147})&&db[fourth].f.SequenceEqual(new[]{148,159})&&db[new P(5)].f[0]==115);
  a=Fake();one=ClipAt(0,true,10,19);two=ClipAt(0,true,20,30);third=ClipAt(0,true,31,45);fourth=ClipAt(4,true,10,19);
  s=R.Capture(a);var ids=new HashSet<long>{1,3};
  ExpectFail(()=>R.Plan(s,20,true,false,R.Mode.Scale,ids));
  R.Apply(a,R.Plan(s,20,true,true,R.Mode.Scale,ids));
  Assert(db[two].f.SequenceEqual(new[]{30,40})&&db[third].f.SequenceEqual(new[]{41,60})&&db[fourth].f.SequenceEqual(new[]{10,19}));
  Console.WriteLine("PASS independent anchors, ragged layers, excluded and intervening objects");
 }
 static void Points(){
  int[][] want={new[]{10,14,20,26,30},new[]{10,12,15,18,30},new[]{10,22,25,28,30},new[]{10,12,15,18,30}};
  foreach(R.Mode m in Enum.GetValues(typeof(R.Mode))){
   var a=Fake();var p=ClipAt(3,true,10,12,15,18,20);var s=R.Capture(a);
   R.Apply(a,R.Plan(s,21,true,true,m,s.ids));Assert(db[p].f.SequenceEqual(want[(int)m]));
  }
  var api=Fake();var ob=ClipAt(2,true,100,102,110,118,120);var snap=R.Capture(api);
  ExpectFail(()=>R.Plan(snap,7,true,true,R.Mode.Start,snap.ids));
  ExpectFail(()=>R.Plan(snap,7,true,true,R.Mode.End,snap.ids));
  ExpectFail(()=>R.Plan(snap,3,true,true,R.Mode.Pack,snap.ids));
  R.Apply(api,R.Plan(snap,7,true,true,R.Mode.Pack,snap.ids));
  Assert(db[ob].f.SequenceEqual(new[]{100,102,104,105,106}));
  Console.WriteLine("PASS four midpoint modes, ordered packing and bounds");
 }
 static void AlignmentModesTest(){
  var a=Fake();
  var text=ClipAt(1,true,60,90,125);var tail=ClipAt(1,false,166,180);
  var anchor=ClipAt(2,true,100,399);var circle=ClipAt(3,true,390,459);
  var orig=R.Capture(a).Key();
  using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
   f.Poll();
   var box=f.Controls.OfType<CheckBox>().Single(x=>x.Text=="短いオブジェクトは伸縮しない");
   var input=f.Controls.OfType<TextBox>().Single();
   Assert(box.Enabled&&!box.Checked&&input.Text=="300");
   f.Run(0);f.Poll();
   Assert(R.Capture(a).Selected.All(x=>x.Start==100&&x.End==399)&&db[tail].f[0]==440);
   box.Checked=true;f.Run(0);f.Poll();
   Assert(db[text].f.SequenceEqual(new[]{100,130,165})&&db[circle].f.SequenceEqual(new[]{100,169})&&db[anchor].f[1]==399);
   input.Text="333";box.Checked=false;Assert(input.Text=="333");f.Run(0);
   Assert(R.Capture(a).Selected.All(x=>x.Start==100&&x.End==432)&&db[tail].f[0]==473);
   f.Run(2);Assert(orig==R.Capture(a).Key());
  }
  a=Fake();ClipAt(1,true,0,49);ClipAt(2,true,20,119);ClipAt(1,true,200,499);ClipAt(2,true,210,249);
  using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
   f.Poll();var input=f.Controls.OfType<TextBox>().Single();
   Assert(input.Text=="300");f.Run(0);
   Assert(R.Capture(a).Selected.All(x=>x.Len==300&&(x.Start==20||x.Start==400)));
   f.Run(2);foreach(var x in db.Values)x.sel=x.layer==1;
   f.Poll();Assert(input.Text=="300"&&!f.Controls.OfType<CheckBox>().Single(x=>x.Text.StartsWith("短い")).Enabled);
  }
  Console.WriteLine("PASS OFF first, ON restore short offsets, OFF resize with tail push, undo, global maximum, multiple anchors and horizontal reselection");
 }
 static void ApplyButtonTest(){
  var a=Fake();
  var text=ClipAt(1,true,60,90,125);var anchor=ClipAt(3,true,100,399);
  var circle=ClipAt(4,true,390,459);var blocker=ClipAt(1,false,420,500);
  var original=R.Capture(a).Key();
  using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
   var child=f.Handle;f.Show();SetParent(child,host.Handle);host.Show();host.Update();f.Poll();
   var buttons=f.Controls.OfType<Button>().ToArray();
   var apply=buttons.Single(x=>x.Text=="適用");var undo=buttons.Single(x=>x.Text=="取消");
   var align=f.Controls.OfType<CheckBox>().Single(x=>x.Text.StartsWith("短い"));
   var push=f.Controls.OfType<CheckBox>().Single(x=>x.Text.StartsWith("同じ"));
   var input=f.Controls.OfType<TextBox>().Single();
   Assert(apply.Enabled&&!undo.Enabled&&apply.Right<undo.Left&&align.Right<apply.Left);
   align.Checked=true;Assert(input.Text=="300"&&original==R.Capture(a).Key());
   apply.PerformClick();f.Poll();
   Assert(undo.Enabled&&db[text].f.SequenceEqual(new[]{100,130,165})&&db[circle].f.SequenceEqual(new[]{100,169}));
   align.Checked=false;Assert(input.Text=="300"&&db[text].f[2]==165);
   apply.PerformClick();f.Poll();
   Assert(R.Capture(a).Selected.All(x=>x.Start==100&&x.End==399));
   buttons[1].PerformClick();f.Poll();
   Assert(R.Capture(a).Selected.All(x=>x.Start==100&&x.End==400));
   undo.PerformClick();f.Poll();Assert(original==R.Capture(a).Key()&&!undo.Enabled);
   push.Checked=false;align.Checked=true;apply.PerformClick();align.Checked=false;
   input.Text="9999";apply.PerformClick();f.Poll();
   Assert(input.Text=="320"&&db[blocker].f[0]==420&&R.Capture(a).Selected.All(x=>x.Start==100&&x.End==419));
   undo.PerformClick();Assert(original==R.Capture(a).Key());
   align.Checked=true;apply.PerformClick();align.Checked=false;buttons[1].PerformClick();
   Assert(R.Capture(a).Selected.All(x=>x.Start==100&&x.End==400));
   undo.PerformClick();Assert(original==R.Capture(a).Key());
   host.Hide();
  }
  Console.WriteLine("PASS Apply, uncheck, apply, extend, undo incl. midpoint and tail, aligned limit and direct arrow");
 }
 static void PrecisionTest(){
  foreach(int fps in new[]{24,30,60,30000,60000}){
   int k=fps>1000?1001:1;
   var a=Fake();var first=ClipAt(1,true,10,60,109);var tail=ClipAt(1,false,130,169);
   using(var f=new R.ToolPanel{mock=a,mockRate=fps,mockScale=k,TopLevel=false}){
    f.Poll();var unit=f.Controls.OfType<ComboBox>().First();
    var input=f.Controls.OfType<TextBox>().Single();
    for(int i=0;i<1000;i++){
     unit.SelectedIndex=1;unit.SelectedIndex=0;
     Assert(input.Text=="100");
     f.Run(1);Assert(db[tail].f[0]==131);
     f.Run(-1);Assert(db[tail].f[0]==130&&db[first].f.SequenceEqual(new[]{10,60,109}));
    }
    unit.SelectedIndex=1;
    for(int i=0;i<10;i++){f.Run(1);unit.SelectedIndex=0;unit.SelectedIndex=1;}
    Assert(db[tail].f[0]==130+(int)Math.Round((decimal)fps/k));
    Console.WriteLine("rate "+fps+"/"+k+" after 10 x 0.1s: "+(db[tail].f[0]-130)+" frames");
    for(int i=0;i<10;i++)f.Run(-1);
    Assert(db[tail].f[0]==130);
   }
  }
 }
 static void LimitTest(){
  var a=Fake();
  ClipAt(3,true,100,199);ClipAt(3,false,1000,1100);
  ClipAt(4,true,100,199);var blocker=ClipAt(4,false,950,1100);
  ClipAt(5,true,100,199);ClipAt(5,false,1500,1600);
  var original=R.Capture(a).Key();
  using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
   f.Poll();var input=f.Controls.OfType<TextBox>().Single();
   var push=f.Controls.OfType<CheckBox>().Single(x=>x.Text.StartsWith("同じ"));
   push.Checked=false;input.Text="9999";f.Run(0);
   Assert(input.Text=="850"&&db[blocker].f[0]==950&&R.Capture(a).Selected.All(x=>x.End==949));
   Assert(f.Controls.OfType<Label>().Any(x=>x.Text.Contains("制限しました")));
   f.Run(1);Assert(input.Text=="850");f.Run(-1);Assert(input.Text=="849");
   f.Run(2);Assert(R.Capture(a).Key()==original);
   push.Checked=true;input.Text="9999";f.Run(0);
   Assert(db[blocker].f[0]==10849&&input.Text=="9999");f.Run(2);
   Assert(R.Capture(a).Key()==original);
  }
  a=Fake();ClipAt(0,true,50,99);ClipAt(0,true,110,159);ClipAt(0,false,270,290);
  ClipAt(2,true,80,109);ClipAt(2,false,300,340);
  var snap=R.Capture(a);var s=new R.Session(snap);
  Assert(s.Limit(9999,true,snap.ids,false)==105&&s.Limit(9999,false,snap.ids,false)==110);
  Assert(s.Limit(55,true,snap.ids,false)==55);
  a=Fake();var text=ClipAt(1,true,60,125);var anchor=ClipAt(3,true,100,399);
  var circle=ClipAt(4,true,390,459);ClipAt(3,false,600,650);
  snap=R.Capture(a);s=new R.Session(snap);Assert(s.CanAlign);
  Assert(s.Limit(9999,true,snap.ids,true)==500);
  s.Write(a,s.Goal(500,true,false,R.Mode.Scale,snap.ids,true));
  Assert(db[text].f.SequenceEqual(new[]{100,165})&&db[circle].f.SequenceEqual(new[]{100,169})&&db[anchor].f[1]==599);
  s.Write(a,snap);Assert(R.Capture(a).Key()==snap.Key());
  a=Fake();ClipAt(1,true,50,119);ClipAt(1,false,140,170);ClipAt(3,true,100,300);
  snap=R.Capture(a);s=new R.Session(snap);
  ExpectFail(()=>s.Goal(350,true,false,R.Mode.Scale,snap.ids,true));Assert(calls==0);
  Console.WriteLine("PASS stationary blockers, common limit, notice, restore, offset starts, partial overlaps, collision rejection");
 }
 static void ColumnsTest(){
  var a=Fake();
  for(int l=1;l<=3;l++){ClipAt(l,true,100,297);ClipAt(l,true,318,497);}
  var photo=ClipAt(4,true,139,176,246);
  var photo2=ClipAt(4,true,350,457);
  var tail=ClipAt(4,false,510,540);
  var original=R.Capture(a);
  var s=new R.Session(original);
  Assert(s.CanAlign&&s.Seed()==198);
  Func<int,bool,R.Snapshot> plan=(n,gap)=>s.Goal(n,gap,true,R.Mode.Scale,original.ids,true);
  s.Write(a,plan(213,true));
  Assert(db[photo].f.SequenceEqual(new[]{100,137,207})&&db[photo2].f.SequenceEqual(new[]{333,440}));
  Assert(db[tail].f[0]==558&&s.current.Selected.Count(x=>x.Len==213)==6);
  s.Write(a,plan(213,false));Assert(db[photo2].f[0]==313&&db[tail].f[0]==538);
  var before=calls;ExpectFail(()=>plan(107,false));Assert(before==calls);
  s.Write(a,plan(100,true));Assert(db[photo2].f[0]==220);
  s.Write(a,plan(260,false));Assert(db[photo2].f[0]==360&&db[photo].f[1]==137);
  s.Write(a,original);Assert(R.Capture(a).Key()==original.Key());
  using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
   f.Poll();
   var align=f.Controls.OfType<CheckBox>().Single(x=>x.Text.StartsWith("短い"));
   Assert(!align.Checked&&align.Enabled);align.Checked=true;
   f.Controls.OfType<TextBox>().Single().Text="213";f.Run(0);f.Poll();
   Assert(db[photo2].f[0]==333&&db[photo].f[2]==207);
   f.Run(2);Assert(R.Capture(a).Key()==original.Key());
   foreach(var x in db.Values)x.sel=x.layer==1;
   f.Poll();Assert(!align.Enabled&&align.Checked);
   var gapBox=f.Controls.OfType<CheckBox>().Single(x=>x.Text.Contains("空白"));
   Assert(gapBox.Text.StartsWith("選択"));
   f.Controls.OfType<TextBox>().Single().Text="210";f.Run(0);f.Poll();
   Assert(R.Capture(a).Selected.All(x=>x.Len==210)&&align.Checked&&!align.Enabled);
   f.Run(2);
   foreach(var e in db)e.Value.sel=e.Key!=tail;
   f.Poll();Assert(align.Enabled&&align.Checked&&gapBox.Text.StartsWith("組"));
   f.Controls.OfType<TextBox>().Single().Text="213";f.Run(0);
   Assert(db[photo].f[2]==207&&db[photo2].f[0]==333);
   f.Run(2);align.Checked=false;
   foreach(var x in db.Values)x.sel=x.layer==1;
   f.Poll();Assert(!align.Enabled&&!align.Checked);
   foreach(var e in db)e.Value.sel=e.Key!=tail;
   f.Poll();Assert(align.Enabled&&!align.Checked);
  }
  a=Fake();ClipAt(0,true,0,199);ClipAt(1,false,5,20);ClipAt(1,true,40,147);
  original=R.Capture(a);s=new R.Session(original);
  ExpectFail(()=>s.Write(a,plan(300,true)));Assert(calls==0);
  a=Fake();ClipAt(0,true,0,199);ClipAt(1,true,40,147);
  original=R.Capture(a);s=new R.Session(original);
  s.Write(a,plan(60,true));s.Write(a,plan(71,true));
  Assert(s.current.tracks[0][0].Len==71&&s.current.tracks[1][0].Len==108);
  a=Fake();ClipAt(0,true,0,99);ClipAt(1,true,100,199);
  Assert(!new R.Session(R.Capture(a)).CanAlign);
  a=Fake();var ctrl=ClipAt(2,true,100,800);var txt=ClipAt(3,true,270,440);var circle=ClipAt(4,true,460,750);
  using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
   f.Poll();var check=f.Controls.OfType<CheckBox>().Single(x=>x.Text.StartsWith("短い"));
   Assert(check.Enabled);check.Checked=true;
   f.Controls.OfType<TextBox>().Single().Text="750";f.Run(0);
   Assert(db[ctrl].f.SequenceEqual(new[]{100,849})&&db[txt].f.SequenceEqual(new[]{100,270})&&db[circle].f.SequenceEqual(new[]{100,390}));
   f.Run(2);Assert(db[circle].f[0]==460&&db[txt].f[0]==270&&db[ctrl].f[1]==800);
  }
  a=Fake();ClipAt(2,true,100,800);ClipAt(3,true,270,440);ClipAt(3,true,460,750);
  Assert(!new R.Session(R.Capture(a)).CanAlign);
  a=Fake();ClipAt(2,true,100,250);ClipAt(3,true,200,350);ClipAt(4,true,300,450);
  Assert(!new R.Session(R.Capture(a)).CanAlign);
  Console.WriteLine("PASS spanning clip, disjoint children, restore, same layer and chain rejection.");
  Console.WriteLine("PASS column sync: 2 x 4, preserved 108f, gaps, tail, UI, undo, overlap rejection, stable reference.");
 }
 static void RevisionTest(){
  var a=Fake();var id=ClipAt(1,true,0,30,60,90);
  var name=Marshal.StringToHGlobalUni("写真 & 字幕");
  try{
   using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
    var child=f.Handle;f.Show();SetParent(child,host.Handle);host.Show();host.Update();f.Poll();
    var mode=f.Controls.OfType<ComboBox>().Last();
    var input=f.Controls.OfType<TextBox>().Single();
    var undo=f.Controls.OfType<Button>().Last();
    var header=f.Controls.OfType<Label>().First();
    Action<int> write=n=>{input.Text=n.ToString();f.Run(0);f.Poll();};
    Assert(header.Text.Contains("レイヤー2"));
    a.layerName=i=>name;f.Poll();Assert(header.Text.Contains("写真 & 字幕"));
    mode.SelectedIndex=1;write(181);Assert(db[id].f.SequenceEqual(new[]{0,30,60,180}));
    mode.SelectedIndex=0;Assert(db[id].f[1]==30);
    write(361);Assert(db[id].f.SequenceEqual(new[]{0,60,120,360}));
    for(int j=0;j<40;j++){write(135+j);write(361);}
    Assert(db[id].f.SequenceEqual(new[]{0,60,120,360}));
    undo.PerformClick();Assert(db[id].f.SequenceEqual(new[]{0,30,60,90}));
    mode.SelectedIndex=1;write(181);
    db[id].f=new[]{0,20,70,180};f.Poll();Assert(!undo.Enabled);
    mode.SelectedIndex=0;write(361);Assert(db[id].f.SequenceEqual(new[]{0,40,140,360}));
    undo.PerformClick();Assert(db[id].f.SequenceEqual(new[]{0,20,70,180}));
    db[id].f=new[]{0,15,35,70,180};f.Poll();write(361);Assert(db[id].f.SequenceEqual(new[]{0,30,70,140,360}));
    db[id].f=new[]{0,20,120};f.Poll();Assert(input.Text=="121"&&!undo.Enabled);
    write(241);Assert(db[id].f.SequenceEqual(new[]{0,40,240}));
    db[id].f=new[]{0,21,240};f.Run(2);Assert(db[id].f[1]==21);f.Poll();Assert(!undo.Enabled);
    mode.SelectedIndex=2;write(251);Assert(db[id].f[1]==31);
    mode.SelectedIndex=3;write(261);Assert(db[id].f[1]==31);
    ClipAt(1,true,270,310);f.Poll();Assert(header.Text.Contains("1レイヤー選択中"));
    ClipAt(4,true,0,90);f.Poll();Assert(header.Text.Contains("2レイヤー選択中"));
    host.Hide();
   }
  }finally{Marshal.FreeHGlobal(name);}
  Console.WriteLine("PASS layer names, mode transitions, drift, manual moves/add/remove, external undo boundary");
 }
 static void DialogTest(){
  var a=Fake();for(int j=0;j<6;j++)Row(150*j,150,true);Row(900,50,false);
  var key=R.Capture(a).Key();
  using(var f=new R.ToolPanel{mock=a,TopLevel=false}){
   var child=f.Handle;f.Show();SetParent(child,host.Handle);host.Show();host.Update();f.Poll();
   var unit=f.Controls.OfType<ComboBox>().First();var input=f.Controls.OfType<TextBox>().Single();
   Assert(input.Text=="150");unit.SelectedIndex=1;Assert(input.Text=="5");unit.SelectedIndex=0;Assert(input.Text=="150");
   var btn=f.Controls.OfType<Button>().ToArray();
   f.Height+=70;
   var row=f.Controls.Cast<Control>().Where(c=>c.Top==unit.Top).OrderBy(c=>c.Left).ToArray();
   Assert(row.Length==7&&row.All(c=>c.Height==unit.Height)&&row[1]==btn[0]&&row[2]==input&&row[3]==unit&&row[4]==btn[1]);
   for(int i=1;i<7;i++)Assert(row[i-1].Right<=row[i].Left);
   f.Height-=70;
   btn[1].PerformClick();btn[1].PerformClick();Assert(input.Text=="152"&&R.Capture(a).Selected.All(x=>x.Len==152));
   using(var b=new System.Drawing.Bitmap(f.Width,f.Height)){f.DrawToBitmap(b,f.ClientRectangle);b.Save("Panel.png",System.Drawing.Imaging.ImageFormat.Png);}
   btn[3].PerformClick();Assert(R.Capture(a).Key()==key);
   unit.SelectedIndex=1;input.Text="4";f.Run(0);Assert(R.Capture(a).Selected.All(x=>x.Len==120));
   Row(2000,10,false);var external=R.Capture(a).Key();f.Run(2);Assert(R.Capture(a).Key()==external);
   f.Poll();Assert(!btn[3].Enabled);btn[1].PerformClick();Assert(btn[3].Enabled);
   db.Values.First().sel=false;f.Poll();Assert(!btn[3].Enabled);
   foreach(var clip in db.Values)clip.sel=false;f.Poll();Assert(!btn[0].Enabled);
   host.Hide();Console.WriteLine("PASS panel conversion, repeat, restore, external edit guard, selection");
  }
 }
 static void Pump(){
  var start=System.Diagnostics.Stopwatch.StartNew();
  while(start.ElapsedMilliseconds<620){Application.DoEvents();System.Threading.Thread.Sleep(10);}
 }
 static void HostTest(){
  var a=Fake(); Row(0,150,true);Row(150,75,false);
  var initial=R.Capture(a).Key();
  var funcs=new List<Delegate>();
  P api=Marshal.AllocHGlobal(100*8), edit=Marshal.AllocHGlobal(12*8),info=Marshal.AllocHGlobal(512);
  Action<P,int,Delegate> set=(t,i,d)=>{funcs.Add(d);Marshal.WriteIntPtr(t,8*i,Marshal.GetFunctionPointerForDelegate(d));};
  R.Info data=(b,n)=>{Marshal.WriteInt32(b,8,30);Marshal.WriteInt32(b,12,1);Marshal.WriteInt32(b,72,2);};
  data(info,512);Marshal.WriteIntPtr(api,info);
  P focus=P.Zero;set(api,10,new R.Ptr(()=>focus));
  set(api,27,new R.LayerName(i=>P.Zero));set(api,25,new R.ObjectName(o=>P.Zero));set(api,2,a.find);set(api,4,a.where);set(api,8,a.move);
  set(api,13,a.pick);set(api,14,a.num);set(api,36,a.locked);set(api,38,a.count);set(api,40,a.point);set(api,68,a.edge);set(api,81,a.id);
  set(edit,0,new R.Section(cb=>{cb(api);return 1;}));set(edit,8,new R.Section(cb=>{cb(api);return 1;}));
  set(edit,2,data);set(edit,7,new R.Num(()=>0));
  var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
  typeof(R).GetField("handle",flags).SetValue(null,edit);
  using(var floating=new Form{Text="RipplePush",StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-24000,-24000),Size=new System.Drawing.Size(1104,455)})
  using(var f=new R.ToolPanel{TopLevel=false}){
   set(edit,6,new R.Ptr(()=>floating.Handle));
   var child=f.Handle;f.Show();SetParent(child,floating.Handle);MoveWindow(child,0,0,floating.ClientSize.Width,floating.ClientSize.Height,true);
   f.Start();floating.Show();Pump();
   Assert(f.Controls.OfType<TextBox>().Single().Text=="150");
   Assert(floating.ClientSize==f.AutoScrollMinSize);
   Console.WriteLine("PASS WM_TIMER / edit table / floating size "+floating.ClientSize);
   var input=f.Controls.OfType<TextBox>().Single();
   var btn=f.Controls.OfType<Button>().ToArray();
   foreach(var c in db.Values)c.sel=false;
   focus=new P(1);f.Poll();Assert(input.Enabled&&input.Text=="150");
   focus=new P(2);f.Run(1);Assert(db[new P(1)].f.Last()==149);
   f.Poll();btn[1].PerformClick();Assert(db[new P(2)].f.Last()==150&&db[new P(1)].f.Last()==149);
   btn[3].PerformClick();Assert(db[new P(2)].f.Last()==149);
   focus=P.Zero;f.Poll();Assert(!input.Enabled&&input.Text=="");
   foreach(var c in db.Values)c.sel=c.f[0]==0;
   focus=new P(5);f.Poll();Assert(input.Text=="150");
   Assert(R.ToolPanel.DeltaText(-534,24,1)=="-534 f（-22.25秒）"&&R.ToolPanel.DeltaText(178,24,1)=="+178 f（+7.42秒）");
   Console.WriteLine("PASS focus fallback, selection priority, stale focus guard, signed seconds");
   floating.Hide();
   var open=typeof(R).GetField("menu",flags).GetValue(null) as R.Menu;
   for(int pass=0;pass<5;pass++){
    Exception failure=null;bool seen=false;
    using(var timer=new Timer{Interval=45}){
     timer.Tick+=(sender,e)=>{
      var w=Application.OpenForms.OfType<R.QuickDialog>().FirstOrDefault();if(w==null)return;
      timer.Stop();
      try{
       seen=true;Assert(w.Text=="RipplePush"&&w.Modal&&w.sec.Text=="5"&&w.frames.Text=="150"&&w.keep.Checked&&w.push.Checked);
       w.frames.Text="90";Assert(w.sec.Text=="3");w.sec.Text="4";Assert(w.frames.Text=="120");
       {
        using(var full=new System.Drawing.Bitmap(w.Width,w.Height)){
         w.DrawToBitmap(full,new System.Drawing.Rectangle(0,0,w.Width,w.Height));
         full.Save("Quick.png",System.Drawing.Imaging.ImageFormat.Png);
        }
       }
       if(pass==0){
        var key=typeof(R.QuickDialog).GetMethod("ProcessDialogKey",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
        key.Invoke(w,new object[]{Keys.Escape});
       }else{
        foreach(var c in db.Values)c.sel=false;
        if(pass==4)w.frames.Text="60";
        if(pass==1)w.ok.PerformClick();
        else typeof(R.QuickDialog).GetMethod("ProcessDialogKey",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(w,new object[]{Keys.Enter});
       }
      }catch(Exception ex){failure=ex;w.Close();}
     };
     timer.Start();open(entries[@"RipplePush\"+labels[Math.Max(0,pass-1)]]);timer.Stop();
    }
    if(failure!=null)throw failure;Assert(seen);
    if(pass==0)Assert(R.Capture(a).Key()==initial);
    else {int n=pass==4?60:120;
     Assert(db[new P(1)].f.Last()==n-1&&db[new P(5)].f[0]==n&&db[new P(5)].f.Last()==n+74);
     Assert(db[new P(1)].f[1]==new[]{0,60,75,45,58}[pass]);
     if(pass<4){db.Clear();uid=0;Row(0,150,true);Row(150,75,false);}
    }
   }
   // Compare fresh panel edits with actual modal callbacks for both shared options.
   for(int mask=0;mask<4;mask++){
    bool keep=(mask&1)!=0,push=(mask&2)!=0;
    Action reset=()=>{
     db.Clear();uid=0;
     ClipAt(0,true,10,30,59);ClipAt(1,true,20,169);
     ClipAt(0,true,210,259);ClipAt(1,true,220,369);
     ClipAt(0,false,400,419);ClipAt(1,false,450,469);
    };
    reset();
    using(var compare=new R.ToolPanel{mock=a,TopLevel=false}){
     compare.Poll();
     var boxes=compare.Controls.OfType<CheckBox>().ToArray();
     boxes.Single(x=>x.Text.Contains("空白")).Checked=keep;
     boxes.Single(x=>x.Text.Contains("後続")).Checked=push;
     compare.Controls.OfType<TextBox>().Single().Text="210";compare.Run(0);
    }
    var expected=R.Capture(a).Key();
    Assert(db[new P(1)].f[0]==20&&db[new P(1)].f.Last()==19+(push?210:(keep?165:190)));
    reset();bool seen=false;Exception failure=null;
    using(var timer=new Timer{Interval=45}){
     timer.Tick+=(sender,e)=>{
      var w=Application.OpenForms.OfType<R.QuickDialog>().FirstOrDefault();if(w==null)return;
      timer.Stop();
      try{
       seen=true;Assert(w.frames.Text=="150"&&w.sec.Text=="5");
       w.keep.Checked=keep;w.push.Checked=push;w.frames.Text="210";w.ok.PerformClick();
      }catch(Exception ex){failure=ex;w.Close();}
     };
     timer.Start();open(entries[@"RipplePush\"+labels[0]]);
    }
    if(failure!=null)throw failure;Assert(seen&&expected==R.Capture(a).Key());
   }
   Console.WriteLine("PASS modal vs panel: longest seed, vertical anchors, gaps, followers, cap, all four combinations");
   Console.WriteLine("PASS four nested menu entries and midpoint positions, modal quick dialog, conversion, Esc, captured IDs, OK, Enter, tail");
  }
  GC.KeepAlive(funcs);Marshal.FreeHGlobal(api);Marshal.FreeHGlobal(edit);Marshal.FreeHGlobal(info);
 }
 static void LiveTest(){
  var rng=new Random(754);
  for(int u=0;u<65;u++){
   var a=Fake();
   for(int l=0;l<3;l++){
    int p=80+l;
    for(int j=0;j<6;j++){
     int n=rng.Next(18,85);
     ClipAt(l,j!=4&&j!=2,p,p+2,p+n/2,p+n-4,p+n-1);
     p+=n+rng.Next(0,9);
    }
   }
   var origin=R.Capture(a);var session=new R.Session(origin);string initial=origin.Key();
   var g=session.Goal(105,true,true,R.Mode.Scale,origin.ids);
   string expected=g.Key();session.Write(a,g);
   for(int i=0;i<16;i++){
    var mode=(R.Mode)(i%4);int len=i%2==0?120:rng.Next(90,130);
    var ids=new HashSet<long>(origin.ids);if(i%3==0)ids.Remove(1);
    var goal=session.Goal(len,i%4<2,true,mode,ids);
    session.Write(a,goal);Assert(R.Capture(a).Key()==goal.Key());
   }
   session.Write(a,session.Goal(105,true,true,R.Mode.Scale,origin.ids));Assert(R.Capture(a).Key()==expected);
   var current=session.current;fail=calls+3;ExpectFail(()=>session.Write(a,origin));Assert(current==session.current&&R.Capture(a).Key()==expected);
   session.Write(a,origin);Assert(!session.dirty&&R.Capture(a).Key()==initial);
  }
  Console.WriteLine("PASS 65 mixed live timelines, no drift, partial failure and retry, exact cancel");
 }
 [STAThread]
 static void Main(){
  host=new Form{StartPosition=FormStartPosition.Manual,Location=new System.Drawing.Point(-24000,-24000),Width=620,Height=350};var h=LoadLibrary(System.IO.Path.GetFullPath("RipplePush.aux2"));Assert(h!=P.Zero);
  var p=GetProcAddress(h,"RegisterPlugin");Assert(p!=P.Zero);
  var table=Marshal.AllocHGlobal(32*8);
  AppDomain.CurrentDomain.AssemblyLoad+=(sender,evt)=>{
   if(evt.LoadedAssembly.GetName().Name!="RipplePushCore")return;
   Type type=evt.LoadedAssembly.GetType("RipplePush");
   get=Delegate.CreateDelegate(type.GetNestedType("Ptr"),typeof(Test).GetMethod("Handle"));
   var x=Expression.Parameter(typeof(P));var y=Expression.Parameter(typeof(P));
   var z=Expression.Parameter(type.GetNestedType("Menu"));
   add=Expression.Lambda(type.GetNestedType("Add"),Expression.Call(typeof(Test).GetMethod("RegisterMenu"),x,y,z),x,y,z).Compile();
   Marshal.WriteIntPtr(table,20*8,Marshal.GetFunctionPointerForDelegate(add));
   reg=Expression.Lambda(type.GetNestedType("Window"),Expression.Call(typeof(Test).GetMethod("Set"),x,y),x,y).Compile();
   Marshal.WriteIntPtr(table,8*8,Marshal.GetFunctionPointerForDelegate(get));
   Marshal.WriteIntPtr(table,7*8,Marshal.GetFunctionPointerForDelegate(reg));
  };
  ((Entry)Marshal.GetDelegateForFunctionPointer(p,typeof(Entry)))(table);
  Assert(registered&&menu!=null&&entries.Count==4&&entries.Values.Distinct().Count()==4);EmbeddedTest();
  AlignmentModesTest();ApplyButtonTest();PrecisionTest();LimitTest();ColumnsTest();TestRebind(); Horizontal();Points();try{LiveTest();DialogTest();RevisionTest();HostTest();}catch(Exception e){Console.WriteLine(e.GetType().Name+" "+e.Message+" "+e.StackTrace);Environment.Exit(1);}
  GC.KeepAlive(get);GC.KeepAlive(reg);Marshal.FreeHGlobal(table);
  var a=Fake();Row(30,144,true);Row(174,180,true);Row(354,75,true);Row(459,180,true);Row(639,90,true);Row(849,144,true);Row(1100,15,false);
  var s=R.Capture(a);var list=R.Plan(s,300,true,true,true);
  Assert(s.tracks[0].Take(6).Select(x=>x.dest[0]).SequenceEqual(new[]{30,330,630,960,1260,1680}));
  Assert(s.tail.First().dest[0]==2087);
  R.Apply(a,list);Assert(R.Plan(R.Capture(a),300,true,true,true).Count==0);
  for(int i=1;i<=12;i++){
   a=Fake();Row(0,10,true);Row(10,30,true);Row(40,10,false);
   s=R.Capture(a);var key=s.Key();fail=i;
   ExpectFail(()=>R.Apply(a,R.Plan(s,25,true,true,true)));Assert(R.Capture(a).Key()==key);
  }
  a=Fake();Row(0,20,true);Row(22,20,false);s=R.Capture(a);
  ExpectFail(()=>R.Plan(s,30,true,false,true));ExpectFail(()=>R.Plan(s,1,true,true,true));
  Row(50,5,true);Assert(R.Capture(a).Selected.Count()==8);
  a=Fake();Row(0,20,true);db[new P(1)].f[2]++;Assert(R.Capture(a).Selected.Count()==4);
  a=Fake();Row(0,10,true);a.locked=i=>1;ExpectFail(()=>R.Capture(a));
  var rng=new Random(284);for(int iter=0;iter<250;iter++){
   a=Fake();int start=25,len=rng.Next(5,500),k=rng.Next(1,13);bool keep=iter%2==0;
   var want=new List<int>();int pos=start;
   for(int j=0;j<k;j++){
    int size=rng.Next(5,400),gap=rng.Next(0,50);
    Row(start,size,true);want.Add(pos);pos+=len+(keep||j==k-1?gap:0);start+=size+gap;
   }
   Row(start,20,false);var preview=R.Capture(a);R.Apply(a,R.Plan(R.Rebind(a,preview),len,keep,true,true));
   s=R.Capture(a);Assert(s.tracks[0].Take(k).Select(x=>x.Start).SequenceEqual(want)&&s.Selected.All(x=>x.Len==len)&&s.tail.All(x=>x.Start==pos&&x.Len==20));
  }
  Console.WriteLine("PASS x64 load/export, 6 x 4, 12 rollback cases, safety checks and 250 variable timelines.");
 }
}
















