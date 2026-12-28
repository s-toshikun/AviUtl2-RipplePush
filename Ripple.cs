// RipplePush - Windows x64 / AviUtl ExEdit2 2.1.24, .NET Framework 4.8
// See README for ABI references. No disk writes or network calls in this plugin.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using P=System.IntPtr;

public static class RipplePush {
 const string Title="RipplePush";
 static void Check(bool ok,string msg){if(!ok)throw new InvalidOperationException(msg);}
 // x64 SDK ABI: tables of 8-byte pointers, bool returns one byte.
 [StructLayout(LayoutKind.Sequential)]
 public struct Pos {public int layer,start,end;}
 public delegate P Ptr();
 public delegate void Menu(P arg);
 public delegate void Add(P title,P arg,Menu callback);
 public delegate int Num();
 public delegate byte Section(Menu cb);
 public delegate P Pick(int i);
 public delegate P LayerName(int layer);
 public delegate P Find(int layer,int frame);
 public delegate Pos Where(P o);
 public delegate byte Locked(int layer);
 public delegate int Count(P o);
 public delegate int PointAt(P o,int section);
 public delegate byte Move(P o,int layerOrSection,int frame);
 public delegate void Info(P buf,int size);
 public delegate P ObjectName(P obj);
 public delegate long Identity(P o);
 static T Slot<T>(P table,int slot) where T:class {
  Check(table!=P.Zero,"編集用テーブルが取得できません。");
  P fn=Marshal.ReadIntPtr(table,slot*8);
  Check(fn!=P.Zero,"必要な編集APIがありません。AviUtl2のバージョンを確認してください。");
  return (T)(object)Marshal.GetDelegateForFunctionPointer(fn,typeof(T));
 }
 public delegate void Window(P name,P hwnd);
 static P handle,caption;
 static ToolPanel panel;
 const string QuickTitle=Title;
 static readonly string[] choices={"時間に合わせて比例移動","開始点からの距離を維持","終了点からの距離を維持","収まらない点だけ左詰め"};
 static readonly string[] menuNames={"中間点は時間に合わせて比例移動","中間点は開始点からの距離を維持","中間点は終了点からの距離を維持","収まらない中間点だけ左詰め"};
 // Keep the host-facing UTF-16 strings and callback alive for the lifetime of the plugin.
 static readonly P[] menuTitles=new P[menuNames.Length];
 static bool quickOpen;
 static readonly Menu menu=arg=>{
  long index=arg.ToInt64()-1;
  if(index>=0&&index<menuNames.Length)OpenSelection((Mode)index);
 };
 class Owner:IWin32Window {public P Handle {get;set;}}

 static void OpenSelection(Mode midpoint){
  if(quickOpen)return;
  quickOpen=true;
  try{
   var owner=new Owner{Handle=Slot<Ptr>(handle,6)()};
   Check(Slot<Num>(handle,7)()==0,"再生・出力を止めてください。");
   int[] info=GetInfo();
   Check(info[0]>0&&info[1]>0,"フレームレートを取得できません。");
   Snapshot selected=null;
   WithSection(8,t=>selected=Capture(new Api(t)));
   var session=new Session(selected);
   using(var d=new QuickDialog(info[0],info[1],selected.Selected.OrderBy(x=>x.Start).First().Len,(frames,keep,push)=>{
    Check(Slot<Num>(handle,7)()==0,"再生・出力を止めてください。");
    var goal=session.Goal(frames,keep,push,midpoint,selected.ids);
    WithSection(0,t=>{
     P p=Marshal.ReadIntPtr(t);
     Check(p!=P.Zero&&Marshal.ReadInt32(p,8)==info[0]&&Marshal.ReadInt32(p,12)==info[1]&&Marshal.ReadInt32(p,72)==info[2],"シーンが変わりました。");
     session.Write(new Api(t),goal);
    });
   })){
    if(d.ShowDialog(owner)==DialogResult.OK&&panel!=null&&!panel.IsDisposed)panel.ResetTarget();
   }
  }catch(Exception ex){MessageBox.Show(ex.Message,QuickTitle);}
  finally{quickOpen=false;}
 }
 internal sealed class QuickDialog:Form{
  internal readonly TextBox sec=new TextBox(),frames=new TextBox();
  internal readonly CheckBox keep=new CheckBox(),push=new CheckBox();
  internal readonly Button ok=new Button();
  bool syncing,writing,byFrames=true;
  public QuickDialog(int rate,int scale,int seed,Action<int,bool,bool> apply){
   AutoScaleMode=AutoScaleMode.None;Font=new Font("Yu Gothic UI",9);
   Text=QuickTitle;StartPosition=FormStartPosition.CenterParent;FormBorderStyle=FormBorderStyle.FixedDialog;
   MaximizeBox=MinimizeBox=ShowInTaskbar=ShowIcon=false;ClientSize=new Size(410,158);
   SuspendLayout();
   int i=0;
   foreach(var box in new[]{sec,frames}){
    var label=new Label{Text=i==0?"秒数指定":"フレーム数指定",TextAlign=ContentAlignment.MiddleLeft};
    label.SetBounds(10,11+i*27,85,21);box.SetBounds(96,11+i*27,302,21);box.TabIndex=i++;
    Controls.Add(label);Controls.Add(box);
   }
   keep.Text="選択したオブジェクトどうしの空白を維持する";
   push.Text="同じレイヤーの後続も移動する";
   foreach(var cb in new[]{keep,push}){
    cb.Checked=true;cb.FlatStyle=FlatStyle.System;cb.TabIndex=i;
    cb.SetBounds(96,65+(i++-2)*24,307,22);Controls.Add(cb);
   }
   ok.Text="OK";ok.FlatStyle=FlatStyle.System;ok.SetBounds(314,125,84,22);ok.TabIndex=4;
   Controls.Add(ok);AcceptButton=ok;
   using(var g=CreateGraphics()){float f=g.DpiX/96f;if(f>1.01f)Scale(new SizeF(f,f));}
   ResumeLayout();
   Func<int> read=()=>{
    if(!byFrames)return Frames(Number(sec.Text),rate,scale);
    int n;Check(int.TryParse(frames.Text,out n)&&n>0&&(decimal)n*scale<=86400m*rate,"フレーム数は正の整数で、24 時間以内にしてください。");return n;
   };
   EventHandler sync=(sender,e)=>{
    if(syncing)return;
    syncing=true;byFrames=sender==frames;
    var other=byFrames?sec:frames;
    try{int n=read();other.Text=byFrames?((decimal)n*scale/rate).ToString("0.######",inv):n.ToString(inv);}
    catch(Exception){other.Clear();}
    finally{syncing=false;}
   };
   frames.TextChanged+=sync;sec.TextChanged+=sync;frames.Text=seed.ToString(inv);
   Shown+=(o,e)=>{sec.Focus();sec.SelectAll();};
   ok.Click+=(o,e)=>{
    if(writing)return;writing=true;
    try{apply(read(),keep.Checked,push.Checked);DialogResult=DialogResult.OK;}
    catch(Exception ex){MessageBox.Show(this,ex.Message,QuickTitle,MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    finally{writing=false;}
   };
  }
  protected override bool ProcessDialogKey(Keys key){
   if(key==Keys.Escape){DialogResult=DialogResult.Cancel;return true;}
   return base.ProcessDialogKey(key);
  }
 }
 public static void Register(P host){
  try{
   if(P.Size!=8||host==P.Zero)return;
   handle=Slot<Ptr>(host,8)();
   if(handle==P.Zero)return;
   caption=Marshal.StringToHGlobalUni(Title);
   Application.EnableVisualStyles();
   var add=Slot<Add>(host,20);
   for(int i=0;i<menuNames.Length;i++){
    menuTitles[i]=Marshal.StringToHGlobalUni(Title+@"\"+menuNames[i]);
    add(menuTitles[i],new P(i+1),menu);
   }
   // Never show a standalone window. Create the child on the hidden WinForms parking window first.
   panel=new ToolPanel{TopLevel=false};
   P hwnd=panel.Handle;
   panel.Show();
   Slot<Window>(host,7)(caption,hwnd);
   panel.EnsureChildVisible();
   panel.Start();
  }catch(Exception e){MessageBox.Show(e.Message,Title);}
 }
 public class Api {
  public ObjectName name;public Find find; public Where where; public Move move,edge;
  public Num num; public Pick pick; public Locked locked;public Count count;public PointAt point;public Identity id;
  public LayerName layerName;
  public Ptr focus;
  public Api Targets(out bool single){
   single=false;
   if(num()!=0||focus==null)return this;
   P obj=focus();if(obj==P.Zero)return this;
   single=true;
   var a=(Api)MemberwiseClone();a.num=()=>1;a.pick=i=>i==0?obj:P.Zero;return a;
  }
  public Api(){}
  public Api(P t) {
   name=Slot<ObjectName>(t,25);find=Slot<Find>(t,2);where=Slot<Where>(t,4);move=Slot<Move>(t,8);
   layerName=Slot<LayerName>(t,27);focus=Slot<Ptr>(t,10);pick=Slot<Pick>(t,13);num=Slot<Num>(t,14);locked=Slot<Locked>(t,36);
   count=Slot<Count>(t,38);point=Slot<PointAt>(t,40);edge=Slot<Move>(t,68);id=Slot<Identity>(t,81);
  }
 }
 public class Item {
  public string name;public P o;public long id;public int layer;public int[] orig,dest;
  public int Start {get{return orig[0];}}
  public int End {get{return orig[orig.Length-1];}}
  public int Len {get{return End-Start+1;}}
  public int Delta {get{return dest[0]-Start;}}
  public int NewLen {get{return dest.Last()-dest[0]+1;}}
 }
 static int[] Points(Api a,P o,Pos p){
  int n=a.count(o);Check(n>=1&&n<100000,"区間数を取得できません。");
  int[] f=new int[n+1];f[0]=p.start;f[n]=p.end;
  Check(p.start>=0&&p.end>=p.start&&p.end<int.MaxValue,"不正なフレーム範囲です。");
  for(int j=1;j<n;j++){
   f[j]=a.point(o,j);
   Check(f[j]>f[j-1]&&f[j]<=p.end,"中間点の位置を確認できません。");
  }
  return f;
 }
 static Item Read(Api a,P o){
  Check(o!=P.Zero,"対象が見つかりません。");Pos p=a.where(o);
  Check(p.layer>=0&&a.locked(p.layer)==0,"対象にロック中のレイヤーがあります。");
  var item=new Item{o=o,id=a.id(o),layer=p.layer,orig=Points(a,o,p)};
  Check(item.id!=0,"オブジェクトIDを取得できません。");return item;
 }
 public class Snapshot {
  public List<Item[]> tracks=new List<Item[]>();
  public HashSet<long> ids=new HashSet<long>();
  public IEnumerable<Item> All {get{return tracks.SelectMany(g=>g);}}
  public IEnumerable<Item> Selected {get{return All.Where(x=>ids.Contains(x.id));}}
  public IEnumerable<Item> tail {get{return All.Where(x=>!ids.Contains(x.id));}}
  public int First {get{return Selected.Min(x=>x.Start);}}
  public int Last {get{return Selected.Max(x=>x.End);}}
  public string Key(){return string.Join(";",All.Select(x=>x.id+"/"+x.layer+"/"+string.Join(",",x.orig)));}
 }
 static Item[] Scan(Api a,int layer,int first){
  var list=new List<Item>();int next=first;
  while(true){
   P obj=a.find(layer,next);if(obj==P.Zero)break;
   Item x=Read(a,obj);
   Check(x.layer==layer&&x.Start>=next&&list.Count<100000,"後続の配置を確認できません。");
   list.Add(x);next=x.End+1;
  }
  return list.ToArray();
 }
 public static Snapshot Capture(Api a){
  int n=a.num();
  Check(n>0&&n<=50000,"長さを変えるオブジェクトを選択してください（上限5万個）。");
  var s=new Snapshot();
  var sel=Enumerable.Range(0,n).Select(i=>Read(a,a.pick(i))).ToList();
  foreach(var row in sel.GroupBy(x=>x.layer).OrderBy(g=>g.Key)){
   var list=Scan(a,row.Key,row.Min(x=>x.Start));
   var byId=list.ToDictionary(x=>x.id);
   foreach(var x in row){
    Check(byId.ContainsKey(x.id)&&byId[x.id].orig.SequenceEqual(x.orig),"選択したオブジェクトを確認できません。");
    if(a.name!=null)byId[x.id].name=Marshal.PtrToStringUni(a.name(byId[x.id].o));
    s.ids.Add(x.id);
   }
   s.tracks.Add(list);
  }
  Check(s.ids.Count==n&&s.All.Select(x=>x.id).Distinct().Count()==s.All.Count(),"IDが重複しています。");
  return s;
 }
 class LayoutChanged:InvalidOperationException{public LayoutChanged():base("配置が変わったため、処理を中止しました。"){}}
 public static Snapshot Rebind(Api a,Snapshot preview){
  var fresh=new Snapshot{ids=new HashSet<long>(preview.ids)};
  foreach(var row in preview.tracks)fresh.tracks.Add(Scan(a,row[0].layer,row[0].Start));
  if(preview.Key()!=fresh.Key())throw new LayoutChanged();
  return fresh;
 }
 public enum Mode { Scale, Start, End, Pack }
 static int[] Resize(Item x,int start,int len,Mode mode){
  checked {
   int n=x.orig.Length-1;
   var dst=new int[n+1];dst[0]=start;dst[n]=start+(len-1);
   string why="レイヤー "+(x.layer+1)+"（先頭 "+(x.Start+1)+" f）";
   int minLen=(mode==Mode.Pack&&len<x.Len&&n>1)?n+1:n;
   Check(len>=minLen,why+" の中間点を収めるには最低 "+minLen+" フレーム必要です。");
   for(int k=1;k<n;k++){
    int off=x.orig[k]-x.Start;
    if(mode==Mode.Scale&&len!=x.Len)
     off=(int)Math.Round((decimal)off*(len-1)/(x.Len-1),MidpointRounding.AwayFromZero);
    if(mode==Mode.End)off=len-1-(x.End-x.orig[k]);
    if(mode==Mode.Pack&&len<x.Len){
     // Leave one frame between the last midpoint and the end marker.
     off=Math.Min(off,len-1-(n-k));
    }
    Check(off>dst[k-1]-start&&off<len,why+" の中間点が収まりません。時間を延ばすか「収まらない点だけ左詰め」を選んでください。");
    dst[k]=start+off;
   }
   return dst;
  }
 }
 public static List<Item> Plan(Snapshot s,int len,bool keep,bool push,bool scale){
  return Plan(s,len,keep,push,scale?Mode.Scale:Mode.Start,s.ids);
 }
 public static List<Item> Plan(Snapshot s,int len,bool keep,bool push,Mode mode,HashSet<long> targets,Dictionary<long,Item> basis=null){
  Check(len>=1,"1フレーム以上にしてください。");
  Check(targets.Count>0&&targets.IsSubsetOf(s.ids),"時間を変更する対象を選んでください。");
  var change=new List<Item>();
  checked {
   foreach(var track in s.tracks){
    int next=0,shift=0;bool previousTarget=false;
    foreach(var x in track){
     bool target=targets.Contains(x.id);
     int start=x.Start+shift;
     if(target){
      if(previousTarget&&!keep)start=next;
      x.dest=Resize(basis==null?x:basis[x.id],start,len,mode);
      shift=x.dest.Last()-x.End;
     }else{
      if(!push){start=x.Start;shift=0;}
      x.dest=x.orig.Select(f=>checked(f+shift)).ToArray();
     }
     Check(start>=next,"レイヤー "+(x.layer+1)+" で後続と重なります。後続の移動を有効にしてください。");
     next=x.dest.Last()+1;
     previousTarget=target;
     if(!x.orig.SequenceEqual(x.dest))change.Add(x);
    }
   }
  }
  return change;
 }
 static int[] Now(Api a,Item x){
  Pos p=a.where(x.o);Check(p.layer==x.layer,"レイヤーが変わりました。");return Points(a,x.o,p);
 }
 public static void Apply(Api a,List<Item> change){
  var back=new Stack<Func<bool>>();
  Action<Item,int,int> edge=(x,k,to)=>{
   int from=Now(a,x)[k];if(to==from)return;
   Check(a.edge(x.o,k,to)!=0,"終了点または中間点を移動できませんでした。");
   back.Push(()=>a.edge(x.o,k,from)!=0);
   Check(Now(a,x)[k]==to,"指定した位置に端点を移動できませんでした。");
  };
  Action<Item> move=x=>{
   int from=x.Start;
   Check(a.move(x.o,x.layer,x.dest[0])!=0,"後続の移動に失敗しました。");
   back.Push(()=>a.move(x.o,x.layer,from)!=0);
   Check(a.where(x.o).start==x.dest[0],"移動量が一致しません。");
  };
  try{
   // Move left-going section boundaries in ascending order; right-going in
   // reverse. This also handles a mode change at the same total length.
   Action<Item,int> adjust=(x,delta)=>{
    int last=x.orig.Length-1;
    for(int k=1;k<last;k++)if(x.dest[k]-x.Delta<x.orig[k])edge(x,k,x.dest[k]-delta);
    for(int k=last-1;k>0;k--)if(x.dest[k]-x.Delta>x.orig[k])edge(x,k,x.dest[k]-delta);
   };
   foreach(Item x in change.Where(t=>t.NewLen<t.Len)){
    adjust(x,x.Delta);edge(x,x.dest.Length-1,x.dest.Last()-x.Delta);
   }
   foreach(Item x in change.Where(t=>t.Delta<0).OrderBy(t=>t.Start))move(x);
   foreach(Item x in change.Where(t=>t.Delta>0).OrderByDescending(t=>t.Start))move(x);
   foreach(Item x in change.Where(t=>t.NewLen>=t.Len)){
    if(x.NewLen>x.Len)edge(x,x.dest.Length-1,x.dest.Last());
    adjust(x,0);
   }
   foreach(Item x in change)Check(Now(a,x).SequenceEqual(x.dest),"処理後のフレームが一致しません。");
  }catch(Exception ex){
   bool ok=true;
   while(back.Count>0){try{if(!back.Pop()())ok=false;}catch{ok=false;}}
   try{ok=ok&&change.All(x=>Now(a,x).SequenceEqual(x.orig));}catch{ok=false;}
   throw new Exception(ex.Message+"\n"+(ok?"元のフレーム位置を確認しました。":"復元を確認できません。保存せず、Ctrl+Z または保存済みのコピーを確認してください。"));
  }
 }

 static void WithSection(int slot,Action<P> work){
  Exception failure=null;bool called=false;
  Menu cb=ptr=>{try{called=true;work(ptr);}catch(Exception e){failure=e;}};
  byte ok=Slot<Section>(handle,slot)(cb);GC.KeepAlive(cb);
  if(failure!=null)throw failure;
  Check(ok!=0&&called,"編集できません。再生・出力やドラッグを終了してください。");
 }
 static int[] GetInfo(){
  P buf=Marshal.AllocHGlobal(512);
  try{
   for(int j=0;j<512;j+=4)Marshal.WriteInt32(buf,j,0);
   Slot<Info>(handle,2)(buf,512);
   return new int[]{Marshal.ReadInt32(buf,8),Marshal.ReadInt32(buf,12),Marshal.ReadInt32(buf,72)};
  }finally{Marshal.FreeHGlobal(buf);}
 }
 static HashSet<long> MarkGroups(Form owner,Item[] items,HashSet<long> marked){
  using(var d=new Form()){
   d.Text="グループ所属を指定  |  この操作のみ";d.Font=owner.Font;
   d.AutoScaleMode=AutoScaleMode.None;d.StartPosition=FormStartPosition.CenterParent;
   d.FormBorderStyle=FormBorderStyle.FixedDialog;d.MinimizeBox=d.MaximizeBox=d.ShowInTaskbar=false;
   d.ClientSize=new Size(586,402);
   var hint=new Label{Text="グループ所属として扱うオブジェクトにチェックを付けてください。\nAviUtl2 のグループ化そのものは変更しません。フレームは 1 始まりです。"};
   hint.SetBounds(16,12,555,50);
   var list=new CheckedListBox{CheckOnClick=true,HorizontalScrollbar=true,IntegralHeight=false};
   list.SetBounds(16,68,554,260);
   list.BeginUpdate();
   for(int i=0;i<items.Length;i++){
    Item x=items[i];
    list.Items.Add(string.Format("L{0}　{1} ～ {2} f　（{3} f）　{4}",x.layer+1,x.Start+1,x.End+1,x.Len,x.name),marked.Contains(x.id));
   }
   list.EndUpdate();
   var same=new Button{Text="同じ段を切替"};same.SetBounds(16,348,122,36);
   same.Click+=(o,e)=>{int p=list.SelectedIndex;if(p<0)return;bool mark=!list.GetItemChecked(p);
    list.BeginUpdate();for(int i=0;i<items.Length;i++)if(items[i].layer==items[p].layer)list.SetItemChecked(i,mark);list.EndUpdate();};
   var clear=new Button{Text="全解除"};clear.SetBounds(144,348,82,36);
   clear.Click+=(o,e)=>{list.BeginUpdate();for(int i=0;i<items.Length;i++)list.SetItemChecked(i,false);list.EndUpdate();};
   var ok=new Button{Text="決定",DialogResult=DialogResult.OK};ok.SetBounds(351,348,98,36);
   var no=new Button{Text="キャンセル",DialogResult=DialogResult.Cancel};no.SetBounds(455,348,115,36);
   d.Controls.AddRange(new Control[]{hint,list,same,clear,ok,no});d.AcceptButton=ok;d.CancelButton=no;
   using(var gfx=d.CreateGraphics()){float f=gfx.DpiX/96f;if(f>1.01f)d.Scale(new SizeF(f,f));}
   if(d.ShowDialog(owner)!=DialogResult.OK)return null;
   return new HashSet<long>(list.CheckedIndices.Cast<int>().Select(i=>items[i].id));
  }
 }
 // Initial anchors preserve gap and cancellation semantics. Current is used to
 // verify/reacquire the edit handles and build a collision-free transition.
 public sealed class Session {
  public readonly Snapshot initial;
  public Snapshot current;
  public bool dirty;
  Dictionary<long,Item> basis;
  public Dictionary<long,Item> selected;
  public void RebasePoints(){basis=selected;}
  public Session(Snapshot first){initial=first;current=first;selected=first.Selected.ToDictionary(x=>x.id);RebasePoints();}
  public Snapshot Goal(int frames,bool keep,bool push,Mode mode,HashSet<long> ids){
   Plan(initial,frames,keep,push,mode,ids,basis);
   var goal=new Snapshot{ids=initial.ids};
   foreach(var row in initial.tracks)
    goal.tracks.Add(row.Select(x=>new Item{id=x.id,layer=x.layer,orig=x.dest}).ToArray());
   return goal;
  }
  public void Write(Api a,Snapshot goal){
   Snapshot fresh=Rebind(a,current);
   var change=new List<Item>();
   for(int i=0;i<fresh.tracks.Count;i++){
    var row=fresh.tracks[i];
    for(int j=0;j<row.Length;j++){
     var x=row[j];var y=goal.tracks[i][j];
     Check(y.id==x.id&&x.layer==y.layer&&x.orig.Length==y.orig.Length,"対象が一致しません。");
     x.dest=y.orig;
     if(!x.orig.SequenceEqual(x.dest))change.Add(x);
    }
   }
   bool different=goal!=initial&&goal.Key()!=initial.Key();
   Apply(a,change);
   current=goal;dirty=different;selected=goal.Selected.ToDictionary(x=>x.id);
   if(goal==initial)RebasePoints();
  }
 }
 static readonly System.Globalization.CultureInfo inv=System.Globalization.CultureInfo.InvariantCulture;
 static decimal Number(string value){
  decimal x;
  Check(decimal.TryParse(value.Trim().Replace(',','.'),System.Globalization.NumberStyles.AllowDecimalPoint,inv,out x)&&x>0&&x<=86400,"数値は 0 より大きく、86400 以下にしてください。");
  return x;
 }
 static int Frames(decimal sec,int rate,int scale){
  int n=checked((int)Math.Round(sec*rate/scale,MidpointRounding.AwayFromZero));
  Check(n>0,"1フレーム以上の長さにしてください。");return n;
 }
 internal static decimal Step(decimal sec,int dir,decimal amount,bool inFrames,int rate,int scale){
  Check(amount>0&&(!inFrames||amount==decimal.Truncate(amount)),"フレームの増減幅には正の整数を入力してください。");
  decimal value=inFrames?(Frames(sec,rate,scale)+dir*amount)*scale/rate:sec+dir*amount;
  Check(value>0&&value<=86400,"長さの範囲を超えます。増減幅を小さくしてください。");
  int rounded=Frames(value,rate,scale);
  Check(rounded!=Frames(sec,rate,scale),"この増減幅ではフレームが変わりません。幅を大きくしてください。");
  return value;
 }
 public sealed class ToolPanel:Form {
  [DllImport("user32.dll")] static extern bool IsWindowVisible(P h);
  
  Session s; int rate,scale,scene,unitIndex; bool busy;
  HashSet<long> marked=new HashSet<long>();
  Label header,status; TextBox length; ComboBox unit,width,mode;
  CheckBox keep,push,include; Button undo,left,right;
  string[] steps={"1","0.1"};
  public Api mock;
  T Add<T>(T c,int x,int y,int w,int h) where T:Control{
   c.SetBounds(x,y,w,h);Controls.Add(c);return c;
  }
  Label L(string t,int x,int y,int w,int h){
   return Add(new Label{Text=t,TextAlign=ContentAlignment.MiddleLeft},x,y,w,h);
  }
  Button B(string t,int x,int y,int w,int h){
   return Add(new Button{Text=t,UseVisualStyleBackColor=true,FlatStyle=FlatStyle.System},x,y,w,h);
  }
  // Native host loops may dispatch WM_KEYDOWN without WinForms pre-processing.
  class EntryBox:TextBox {
   protected override bool IsInputKey(Keys key){return key==Keys.Enter||base.IsInputKey(key);}
  }
  public ToolPanel(){
   FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;AutoScaleMode=AutoScaleMode.None;
   Font=new Font("Yu Gothic UI",10);Text=Title;ClientSize=new Size(544,226);
   SuspendLayout();
   header=L("タイムラインでオブジェクトを選択してください",14,6,516,25);header.AutoEllipsis=true;header.UseMnemonic=false;header.ForeColor=Color.FromArgb(0,90,98);
   var lengthLabel=L("オブジェクト長",14,39,105,26);
   left=B("◀",120,39,36,26);
   length=Add(new EntryBox{AutoSize=false,TextAlign=HorizontalAlignment.Center},161,39,86,26);
   unit=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},252,39,89,26);
   unit.Items.AddRange(new object[]{"フレーム","秒"});unit.SelectedIndex=0;
   right=B("▶",346,39,36,26);
   var stepLabel=L("増減幅",398,39,56,26);
   width=Add(new ComboBox(),455,39,75,26);Presets();
   status=L("長さを入力して Enter、または左右の矢印で反映",14,76,516,51);
   status.Padding=new Padding(8,0,4,0);status.BackColor=Color.FromArgb(231,243,244);
   L("中間点の扱い",14,139,105,26);
   mode=Add(new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList},120,139,410,26);
   mode.Items.AddRange(choices);mode.SelectedIndex=0;
   mode.SelectedIndexChanged+=(o,e)=>{if(s!=null)s.RebasePoints();};
   keep=Add(new CheckBox{FlatStyle=FlatStyle.System,Text="選択したオブジェクトどうしの空白を維持する",Checked=true},15,171,374,25);
   push=Add(new CheckBox{FlatStyle=FlatStyle.System,Text="同じレイヤーの後続も移動する（途中の未選択も含む）",Checked=true},15,195,375,25);
   include=Add(new CheckBox{FlatStyle=FlatStyle.System,Text="グループ内のオブジェクトも時間を変更する",Checked=true},15,230,291,26);
   var groups=Add(new LinkLabel{Text="所属を指定",TextAlign=ContentAlignment.MiddleLeft},307,230,86,26);
   include.Visible=groups.Visible=false;
   include.SetBounds(0,0,1,1);groups.SetBounds(0,0,1,1);
   undo=B("変更を取り消す",398,179,132,33);
   EnabledState(false);
   using(var g=CreateGraphics()){float f=g.DpiX/96f;if(f>1.01f)Scale(new SizeF(f,f));}
   Action align=()=>{foreach(Control c in new Control[]{lengthLabel,left,length,right,stepLabel,width}){c.Top=unit.Top;c.Height=unit.Height;}};
   align();unit.SizeChanged+=(o,e)=>align();
   AutoScrollMinSize=ClientSize;AutoScroll=true;ResumeLayout();
   left.Click+=(o,e)=>Run(-1);right.Click+=(o,e)=>Run(1);undo.Click+=(o,e)=>Run(2);
   length.KeyDown+=(o,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Run(0);}};
   unit.SelectedIndexChanged+=(o,e)=>{
    if(unitIndex==unit.SelectedIndex)return;
    try{
     int n=length.Text==""?0:ReadFrames();
     steps[unitIndex]=width.Text;unitIndex=unit.SelectedIndex;Presets();
     if(n>0)Display(n);
    }catch(Exception ex){unit.SelectedIndex=unitIndex;Error(ex);}
   };
   groups.LinkClicked+=(o,e)=>Groups();
   include.Click+=(o,e)=>{if(!include.Checked&&marked.Count==0)Groups();};

  }
  void Groups(){
   if(busy||s==null){include.Checked=true;return;}
   busy=true;
   try{var m=MarkGroups(this,s.initial.Selected.ToArray(),marked);if(m!=null)marked=m;}
   finally{busy=false;if(marked.Count==0)include.Checked=true;}
  }
  void Presets(){
   width.Items.Clear();width.Items.AddRange(unitIndex==0?new object[]{"1","2","5","10","15","30","60"}:new object[]{"0.1","0.25","0.5","1","2","5","10"});
   width.Text=steps[unitIndex];
  }
  void EnabledState(bool active){
   left.Enabled=right.Enabled=length.Enabled=active;undo.Enabled=active&&s.dirty;
  }
  void Error(Exception e){status.ForeColor=Color.DarkRed;status.Text=e.Message;}
  void Note(string t){status.ForeColor=Color.FromArgb(20,66,74);status.Text=t;}
  void Display(int n){length.Text=unitIndex==0?n.ToString():((decimal)n*scale/rate).ToString("0.######",inv);}
  int ReadFrames(){
   if(unitIndex==1)return Frames(Number(length.Text),rate,scale);
   int n;Check(int.TryParse(length.Text,out n)&&n>0&&(decimal)n*scale<=86400m*rate,"フレーム数は正の整数で、24 時間以内にしてください。");return n;
  }
  [DllImport("user32.dll")] static extern int GetWindowLong(P hwnd,int index);
  [DllImport("user32.dll")] static extern bool ShowWindow(P hwnd,int cmd);
  public void EnsureChildVisible(){
   int style=GetWindowLong(Handle,-16);
   if(!TopLevel&&(style&0x50000000)==0x40000000)ShowWindow(Handle,4);
   Invalidate(true);
  }
  const int Clock=0x523;
  [DllImport("user32.dll")] static extern P SetTimer(P hwnd,P id,uint interval,P callback);
  [DllImport("user32.dll")] static extern bool KillTimer(P hwnd,P id);
  [DllImport("user32.dll")] static extern P GetAncestor(P hwnd,uint flag);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(P hwnd,System.Text.StringBuilder text,int size);
  [DllImport("user32.dll")] static extern bool IsZoomed(P hwnd);
  [DllImport("user32.dll")] static extern bool IsIconic(P hwnd);
  [DllImport("user32.dll")] static extern bool GetWindowRect(P hwnd,out BoundsRect rect);
  [DllImport("user32.dll")] static extern bool SetWindowPos(P hwnd,P after,int x,int y,int w,int h,uint flags);
  [StructLayout(LayoutKind.Sequential)] struct BoundsRect{public int left,top,right,bottom;}
  bool fitted,watch;
  void FitFloating(){
   if(fitted||TopLevel||!IsWindowVisible(Handle))return;
   P outer=GetAncestor(Handle,2);
   if(outer==P.Zero||outer==Handle||IsZoomed(outer)||IsIconic(outer))return;
   var title=new System.Text.StringBuilder(256);
   GetWindowText(outer,title,256);
   if(title.ToString()!=Title)return;
   BoundsRect b;if(!GetWindowRect(outer,out b))return;
   int dw=b.right-b.left-Width,dh=b.bottom-b.top-Height;
   if(dw<0||dw>80||dh<0||dh>140)return;
   fitted=true;
   SetWindowPos(outer,P.Zero,0,0,AutoScrollMinSize.Width+dw,AutoScrollMinSize.Height+dh,0x16);
  }
  void ClockStart(){if(SetTimer(Handle,new P(Clock),350,P.Zero)==P.Zero)Error(new Exception("自動更新を開始できません。"));}
  public void Start(){watch=true;ClockStart();}
  protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);if(watch)ClockStart();}
  protected override void OnHandleDestroyed(EventArgs e){if(watch&&IsHandleCreated)KillTimer(Handle,new P(Clock));base.OnHandleDestroyed(e);}
  protected override void WndProc(ref Message m){
   if(m.Msg==0x113&&m.WParam==new P(Clock)&&watch){
    try{
     if(!busy&&IsWindowVisible(m.HWnd)&&Control.MouseButtons==MouseButtons.None){
      FitFloating();Poll();
     }
    }catch(Exception e){Error(e);}
    return;
   }
   base.WndProc(ref m);
  }
  void SectionCall(int slot,Action<Api,int,int,int> action){
   if(mock!=null){action(mock,30,1,0);return;}
   Check(Slot<Num>(handle,7)()==0,"再生・出力を止めてください。");
   if(slot==8){
    int[] info=GetInfo();
    WithSection(8,t=>action(new Api(t),info[0],info[1],info[2]));return;
   }
   WithSection(slot,t=>{
    P p=Marshal.ReadIntPtr(t);Check(p!=P.Zero,"シーン情報を取得できません。");
    action(new Api(t),Marshal.ReadInt32(p,8),Marshal.ReadInt32(p,12),Marshal.ReadInt32(p,72));
   });
  }
  bool Same(Api a,int r,int k,int sc){
   if(s==null||rate!=r||scale!=k||scene!=sc||a.num()!=s.current.ids.Count)return false;
   foreach(int i in Enumerable.Range(0,s.current.ids.Count)){
    P obj=a.pick(i);Item old;
    if(obj==P.Zero||!s.selected.TryGetValue(a.id(obj),out old))return false;
    Pos pos=a.where(obj);
    if(pos.layer!=old.layer||pos.start!=old.Start||pos.end!=old.End||a.count(obj)!=old.orig.Length-1)return false;
    for(int j=1;j<old.orig.Length-1;j++)if(a.point(obj,j)!=old.orig[j])return false;
   }
   return true;
  }
  internal void ResetTarget(){
   if(InvokeRequired){BeginInvoke(new Action(ResetTarget));return;}
   s=null;EnabledState(false);length.Clear();marked.Clear();include.Checked=true;
   header.Text="対象なし";
   Note("TL で選択するか、オブジェクト設定で対象を開いてください。");
  }
  protected override bool ProcessDialogKey(Keys key){
   if(key==Keys.Escape)return true;
   return base.ProcessDialogKey(key);
  }
  public void Poll(){
   if(busy||quickOpen)return;busy=true;
   try{
    Snapshot snap=null;bool same=false,focus=false;string captionText=null;
    int rr=0,kk=0,ss=0;
    SectionCall(8,(a,r,k,sc)=>{
     rr=r;kk=k;ss=sc;
     Check(r>0&&k>0,"フレームレートを取得できません。");
     a=a.Targets(out focus);
     if(a.num()==0)return;
     same=Same(a,r,k,sc);
     if(!same)snap=Capture(a);
     Snapshot view=same?s.current:snap;
     if(view.ids.Count==1){
      int layer=view.Selected.First().layer;
      P raw=a.layerName==null?P.Zero:a.layerName(layer);
      string label=raw==P.Zero?null:Marshal.PtrToStringUni(raw);
      captionText="現在のオブジェクト 1 個　／　"+(string.IsNullOrWhiteSpace(label)?"レイヤー"+(layer+1):label.Replace((char)13,(char)32).Replace((char)10,(char)32));
     }else captionText="オブジェクト "+view.ids.Count+" 個　／　"+view.tracks.Count+"レイヤー選択中　　　初期値は先頭の長さ";
    });
    if(!same&&snap==null){ResetTarget();return;}
    if(!same){
     rate=rr;scale=kk;scene=ss;s=new Session(snap);marked.Clear();include.Checked=true;
     Display(snap.Selected.OrderBy(x=>x.Start).First().Len);EnabledState(true);
     Note("長さを入力して Enter、または左右の矢印で反映");
    }
    if(!length.Enabled){EnabledState(true);Note("長さを入力して Enter、または左右の矢印で反映");}
    header.Text=captionText;
   }catch(Exception e){EnabledState(false);Error(e);}finally{busy=false;}
  }
  internal static string DeltaText(int diff,int r,int k){
   return diff.ToString("+#;-#;0",inv)+" f（"+((decimal)diff*k/r).ToString("+0.##;-0.##;0",inv)+"秒）";
  }
  public void Run(int dir){
   if(busy||s==null||quickOpen)return;busy=true;
   try{
    SectionCall(0,(a,r,k,sc)=>{
     bool focus;a=a.Targets(out focus);
     if(!Same(a,r,k,sc))throw new LayoutChanged();
     Snapshot initial=s.initial;
     if(dir==2){
      s.Write(a,initial);Display(initial.Selected.OrderBy(x=>x.Start).First().Len);
      Note("この選択での変更を取り消しました。");return;
     }
     int n=ReadFrames();
     if(dir!=0)n=Frames(Step((decimal)n*k/r,dir,Number(width.Text),unitIndex==0,r,k),r,k);
     var ids=new HashSet<long>(initial.ids);if(!include.Checked)ids.ExceptWith(marked);
     var goal=s.Goal(n,keep.Checked,push.Checked,(Mode)mode.SelectedIndex,ids);
     s.Write(a,goal);Display(n);
     Note(string.Format(inv,"反映済み　各 {0} f　（{1:0.######} 秒）　対象 {2} 個\n時間変更 {3} 個　位置のみ {4} 個　末尾 {5}",n,(decimal)n*k/r,ids.Count,initial.All.Count(x=>x.Len!=x.NewLen),initial.All.Count(x=>x.Delta!=0&&x.Len==x.NewLen),DeltaText(goal.Last-initial.Last,r,k)));
    });
   }catch(LayoutChanged e){ResetTarget();Error(e);}
   catch(Exception e){Error(e);}finally{EnabledState(s!=null);busy=false;}
  }
 }
}










