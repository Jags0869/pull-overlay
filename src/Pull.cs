using System.Text.RegularExpressions;
using Microsoft.Win32;
using System.Security.Cryptography;
using System.Text;
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;
using System.Net.Http;
using System.IO;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;
using Windows.Media.Ocr;
using Windows.Storage.Streams;
using Windows.Graphics.Imaging;

partial class Pull : Form {
 static bool testing;
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h,int msg,IntPtr w,string text);
 [DllImport("user32")] static extern bool SetProcessDPIAware();
 [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
 static async Task<T> Finish<T>(Windows.Foundation.IAsyncOperation<T> op){while(op.Status==Windows.Foundation.AsyncStatus.Started)await Task.Delay(8);return op.GetResults();}
    // Remove game chrome before the question is compared, displayed or transmitted.
    // Keep line breaks until after removing the label so a prompt can start with a number.
    static readonly Regex categoryLabel = new Regex(
        @"(?im)^[ \t]*(?:[•|:–—-][ \t]*)?categ[o0]ry[ \t]*:?[ \t]*(?:[#＃][ \t]*(?:(?:[0-9]{1,3}|[Il](?=\s|$))(?:[ \t]*(?:/|of)[ \t]*[0-9]+)?)?|[0-9]{1,3}(?:[ \t]*(?:/|of)[ \t]*[0-9]+)?(?=[ \t]*(?:$|[:|•–—-])))(?:[ \t]*[.:|•–—-])?[ \t]*");
    static readonly Regex pufferLine = new Regex(
        @"(?i)(?:[|•–—-]\s*)?\bany\s+answer\s+passes\s+the\s+puffer\b[.!…]*");
    internal static string QuestionText(string raw){
        string q=pufferLine.Replace(raw.Replace("\r","\n")," ");
        q=categoryLabel.Replace(q," ");
        q=Regex.Replace(q,@"(?im)^[ \t]*categ[o0]ry[ \t]*(?=$|(?:name|what|which|give|list|find|guess)\b)"," ");
        q=Regex.Replace(q,@"(?i)\s+(?:[|•–—-]\s*)?category\s*[#＃]\s*\d{0,3}\s*$","");
        return Regex.Replace(q,@"\s+"," ").Trim();
    }
 static async Task<string> Read(Bitmap b){
  var result=await Recognize(b);
  return QuestionText(string.Join("\n",result.Lines.Select(l=>l.Text)));
 }
 static async Task<OcrResult> Recognize(Bitmap b){
  var engine=OcrEngine.TryCreateFromUserProfileLanguages();
  if(engine==null) throw new Exception("Install Windows OCR for your language.");
  using(var s=new InMemoryRandomAccessStream()){
   using(var w=new DataWriter(s)){
    var bytes=new ImageConverter().ConvertTo(b,typeof(byte[])) as byte[];
    w.WriteBytes(bytes); await Finish<uint>(w.StoreAsync()); w.DetachStream();
   }
   s.Seek(0); var decoder=await Finish<BitmapDecoder>(BitmapDecoder.CreateAsync(s));
   using(var img=await Finish<SoftwareBitmap>(decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8,BitmapAlphaMode.Ignore)))
    return (await Finish<OcrResult>(engine.RecognizeAsync(img)));
  }
 }
 TextBox key=new TextBox(), prompt=new TextBox();
 Label status=new Label();
 CheckBox auto=new CheckBox();
 static readonly string[] TierNames={"Plankton","Too Clever","Schooler","Rare","Deep Cut","One in a Krillion"};
 static readonly int[] Points={10,15,30,60,85,100};
 static readonly Color[] Tones={Color.FromArgb(143,163,196),Color.FromArgb(255,159,67),Color.FromArgb(77,227,255),Color.FromArgb(255,82,82),Color.FromArgb(157,123,255),Color.FromArgb(255,209,102)};
 readonly Label[] markers=new Label[30];
 readonly ToolTip hints=new ToolTip();
 static int Estimate(double score,string flag){
  if(flag=="C")return 1;
  if(flag=="G"&&score>=65)return 5;
  return score<25?0:score<52?2:score<78?3:4;
 }
 Label[] slots=new Label[30];
 Rectangle area;
 string previous="",last="";
 bool busy;
 int version;
 CancellationTokenSource cancel;
 static HttpClient http=new HttpClient();
 static JavaScriptSerializer json=new JavaScriptSerializer();
 Color mint=Color.FromArgb(77,227,255);
 T Place<T>(T c,string t,int x,int y,int w,int h) where T:Control{
  c.Text=t;c.SetBounds(x,y,w,h);c.ForeColor=ForeColor;Controls.Add(c);
  if(c is Button || c is TextBox) c.BackColor=Color.FromArgb(27,44,71);
  if(c is Button) ((Button)(Control)c).FlatStyle=FlatStyle.Flat;
  return c;
 }
 Label badge=new Label();
 Color panel=Color.FromArgb(16,29,51), muted=Color.FromArgb(125,147,184);
 static string storePath=@"Software\PullOverlay";
 bool restoring;
 void SaveKey(){
  if(restoring||testing)return;
  if(Token()!=""&&KeyError()!=null)return;
  try{
   using(var reg=Registry.CurrentUser.CreateSubKey(storePath)){
    if(Token()==""){
     reg.DeleteValue("OpenAI",false);
     reg.SetValue("Forgotten",1);
     status.Text="Saved key removed from this Windows account.";
     State("No key",muted);
    }else{
     var data=ProtectedData.Protect(Encoding.UTF8.GetBytes(Token()),null,DataProtectionScope.CurrentUser);
     reg.SetValue("OpenAI",data,RegistryValueKind.Binary);
     State("Key saved",mint);
     status.Text="Saved for this Windows account. Verify access or ask a question.";
    }
   }
  }catch{State("Storage error",Color.FromArgb(255,93,143));status.Text="Could not update saved key. The previous value may still be stored.";}
 }
 void RestoreKey(){
  restoring=true;
  try{
   using(var reg=Registry.CurrentUser.OpenSubKey(storePath)){
    byte[] data=reg==null?null:(byte[])reg.GetValue("OpenAI");
    if(data!=null){
     key.Text=Encoding.UTF8.GetString(ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
     State("Key loaded",mint);status.Text="Select the question area to begin.";
    }else if(reg==null||reg.GetValue("Forgotten")==null){
     key.Text=Environment.GetEnvironmentVariable("OPENAI_API_KEY")??"";
     if(Token()!="")status.Text="Using OPENAI_API_KEY from your environment.";
    }
   }
  }catch{status.Text="Could not read the saved key. Paste it again or choose Forget key.";}
  finally{restoring=false;}
 }
 void ForgetKey(){if(key.Text.Length==0)SaveKey();else key.Clear();}
 string Token(){return key.Text.Trim().Trim('"').Trim();}
 string KeyError(){
  string k=Token();
  if(k.Length==0)return "Paste your OpenAI key in the key field.";
  if(k.Any(char.IsWhiteSpace)||k.Any(c=>c>126||c<33))return "Paste the key alone, without spaces or a Bearer prefix.";
  return null;
 }
 string Failure(int code){
  switch(code){
   case 401:return "OpenAI rejected the key. Check that it is complete and active.";
   case 403:return "Access denied. Check project and API permissions.";
   case 404:return "Model unavailable. Check access to GPT-4.1 mini.";
   case 429:return "OpenAI quota or rate limit reached. Check API billing or retry later.";
   default:return "OpenAI returned HTTP "+code+". Try again later.";
  }
 }
 void State(string s,Color c){badge.Text=s;badge.ForeColor=c;}
 async Task Verify(Button b){
  string k=Token();
  if(KeyError()!=null){status.Text=KeyError();return;}
  b.Enabled=false;State("Checking…",muted);
  try{
   using(var r=new HttpRequestMessage(HttpMethod.Get,"https://api.openai.com/v1/models/gpt-4.1-mini"))
   using(var timeout=new CancellationTokenSource(10000)){
    r.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",k);
    using(var response=await http.SendAsync(r,timeout.Token)){
     if(Token()!=k)return;
     if(response.IsSuccessStatusCode){State("Verified",mint);status.Text="Key verified.";}
     else{State((int)response.StatusCode==401?"Rejected":"Unverified",Color.FromArgb(255,93,143));status.Text=Failure((int)response.StatusCode);}
    }
   }
  }catch(Exception ex){if(Token()==k){State("Unverified",muted);var w=ex.InnerException as System.Net.WebException;status.Text=ex is OperationCanceledException?"OpenAI timed out. Retry verification.":"Connection failed ("+(w==null?ex.GetType().Name:w.Status.ToString())+"). Check network or proxy settings.";}}
  finally{b.Enabled=true;}
 }
 Button ActionButton(string t,int x,int y,int w,bool primary=false){
  var b=Place(new Button(),t,x,y,w,34);
  b.FlatAppearance.BorderSize=0;b.Cursor=Cursors.Hand;
  b.BackColor=primary?mint:panel;b.ForeColor=primary?BackColor:ForeColor;
  b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(232,241,255):Color.FromArgb(27,44,71);b.Font=GameFont();return b;
 }
 void Field(TextBox box,int x,int y,int w){
  var frame=Place(new Panel(),"",x,y,w,34);frame.BackColor=panel;
  Place(box,"",x+10,y+7,w-20,22);box.BorderStyle=BorderStyle.None;box.BackColor=panel;box.Parent=frame;box.Location=new Point(10,5);box.BringToFront();
 }
 void SaveAuto(){
  if(testing)return;
  try{using(var reg=Registry.CurrentUser.CreateSubKey(storePath))reg.SetValue("AutoScan",auto.Checked?1:0);}
  catch{status.Text="Could not save Auto scan.";}
 }
 void RestoreAuto(){
  if(testing||area.IsEmpty||KeyError()!=null)return;
  try{using(var reg=Registry.CurrentUser.OpenSubKey(storePath))
    if(reg!=null&&object.Equals(reg.GetValue("AutoScan"),1))auto.Checked=true;
  }catch{status.Text="Could not load Auto scan.";}
 }
 [DllImport("gdi32.dll")] static extern IntPtr AddFontMemResourceEx(byte[] data,uint length,IntPtr reserved,ref uint count);
 static readonly System.Drawing.Text.PrivateFontCollection fonts=new System.Drawing.Text.PrivateFontCollection();
 static Font face;
 static Font GameFont(){
  if(face==null){
   using(var stream=typeof(Pull).Assembly.GetManifestResourceStream("VT323.ttf"))
   using(var reader=new BinaryReader(stream)){
    byte[] bytes=reader.ReadBytes((int)stream.Length);
    IntPtr mem=Marshal.AllocCoTaskMem(bytes.Length);
    Marshal.Copy(bytes,0,mem,bytes.Length);fonts.AddMemoryFont(mem,bytes.Length);
    uint count=0;
    AddFontMemResourceEx(bytes,(uint)bytes.Length,IntPtr.Zero,ref count);
   }
   face=new Font(fonts.Families[0],20,GraphicsUnit.Pixel);
  }
  return face;
 }
 bool settingsOpen;
 readonly Dictionary<Control,Rectangle> layout=new Dictionary<Control,Rectangle>();
 Font scaled;
 void RememberLayout(Control parent){
  foreach(Control c in parent.Controls){
   layout.Add(c,c.Bounds);
   c.ResetFont();
   RememberLayout(c);
  }
 }
 void FitWindow(){
  if(WindowState==FormWindowState.Minimized||ClientSize.Width<1||ClientSize.Height<1)return;
  double x=ClientSize.Width/636.0,y=ClientSize.Height/(settingsOpen?728.0:448.0);
  int px=Math.Max(12,(int)Math.Round(20*Math.Min(x,y)));
  SuspendLayout();
  if(scaled==null||scaled.Size!=px){
   var old=scaled;
   Font=scaled=new Font(fonts.Families[0],px,GraphicsUnit.Pixel);
   if(old!=null)old.Dispose();
  }
  foreach(var item in layout){
   Control c=item.Key;Rectangle b=item.Value;
   int left=(int)Math.Round(b.Left*x), top=(int)Math.Round(b.Top*y);
   int width=(int)Math.Round(b.Right*x)-left,height=Math.Max(1,(int)Math.Round(b.Bottom*y)-top);
   if(c is TextBox)top=Math.Max(0,((int)Math.Round(34*y)-c.PreferredSize.Height)/2);
   if(c is Label&&c.Padding.Left!=0)c.Padding=new Padding((int)(10*x),0,0,0);
   c.SetBounds(left,top,width,height);
  }
  ResumeLayout(false);
 }
 void SavePosition(){
  if(testing||WindowState!=FormWindowState.Normal||!Visible)return;
  try{using(var reg=Registry.CurrentUser.CreateSubKey(storePath))
   reg.SetValue("OverlayPosition",Left+","+Top+","+ClientSize.Width+","+ClientSize.Height);}
  catch{status.Text="Could not save window position.";}
 }
 void RestorePosition(){
  if(testing)return;
  try{
   using(var reg=Registry.CurrentUser.OpenSubKey(storePath)){
    if(reg==null)return;
    var data=reg.GetValue("OverlayPosition") as string;
    if(data==null)return;
    var parts=data.Split(',');
    int x=int.Parse(parts[0]),y=int.Parse(parts[1]);
    var w=Screen.FromPoint(new Point(x,y)).WorkingArea;
    if(parts.Length==4){
     int cw=Math.Min(int.Parse(parts[2]),w.Width-(Width-ClientSize.Width));
     int ch=Math.Min(int.Parse(parts[3]),w.Height-(Height-ClientSize.Height));
     if(cw>0&&ch>0)ClientSize=new Size(cw,ch);
    }
    x=Math.Max(w.Left,Math.Min(x,w.Right-Width));
    y=Math.Max(w.Top,Math.Min(y,w.Bottom-Height));
    StartPosition=FormStartPosition.Manual;
    Location=new Point(x,y);
   }
  }catch{}
 }

 void AvoidArea(){
  if(area.IsEmpty||!Bounds.IntersectsWith(area))return;
  var w=Screen.FromControl(this).WorkingArea;
  foreach(int x in new[]{w.Right-Width,w.Left})
   foreach(int y in new[]{w.Top,w.Bottom-Height}){
    var box=new Rectangle(x,y,Width,Height);
    if(w.Contains(box)&&!box.IntersectsWith(area)){Location=box.Location;return;}
   }
 }
 Pull(){
  using(var icon=typeof(Pull).Assembly.GetManifestResourceStream("Pull.ico"))Icon=new Icon(icon,32,32);
  Text="Pull "+AppVersion;TopMost=true;BackColor=Color.FromArgb(5,10,20);
  ForeColor=Color.FromArgb(232,241,255);Font=GameFont();ClientSize=new Size(636,448);
  FormBorderStyle=FormBorderStyle.Sizable;AutoScaleMode=AutoScaleMode.None;MinimumSize=SizeFromClientSize(new Size(480,356));MaximizeBox=true;DoubleBuffered=true;
  var settings=ActionButton("Settings",514,14,106);
  Place(new Label(),"OpenAI key",16,454,132,23).ForeColor=muted;
  Place(badge,"",154,454,160,23);
  Field(key,16,481,400);key.UseSystemPasswordChar=true;
  var check=ActionButton("Verify",424,481,80);check.Click+=async(s,e)=>await Verify(check);
  ActionButton("Forget key",512,481,108).Click+=(s,e)=>ForgetKey();
  ActionButton("Demo",512,525,108).Click+=(s,e)=>Demo();
  Place(new Label(),"Auto scan sends text to OpenAI. API charges apply.",16,532,490,26).ForeColor=muted;
  InitStats();
  SetupExtras();SetupSharing();SetupNickname();
  var extra=Controls.Cast<Control>().Where(c=>c.Top>=448).ToArray();
  foreach(var c in extra)c.Visible=false;
  settings.Click+=(s,e)=>{
   bool open=settingsOpen=!settingsOpen;
   foreach(var c in extra)c.Visible=open;
   FitWindow();settings.Text=open?"Done":"Settings";
   if(open&&Bottom>Screen.FromControl(this).WorkingArea.Bottom)Top=Math.Max(Screen.FromControl(this).WorkingArea.Top,Screen.FromControl(this).WorkingArea.Bottom-Height);
   AvoidArea();
  };
  key.TextChanged+=(s,e)=>{
   if(cancel!=null||auto.Checked)Stop();
   State(Token()==""?"No key":KeyError()==null?"Key entered":"Check format",Token()==""?muted:KeyError()==null?mint:Color.FromArgb(255,93,143));
   status.Text=KeyError()??"Key entered.";
   SaveKey();
  };
  key.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;check.PerformClick();}};
  ActionButton("Select area",16,14,115).Click+=(s,e)=>SelectArea();
  ActionButton("Scan F8",139,14,92).Click+=async(s,e)=>await Scan(true);
  Place(auto,"Auto scan",243,14,111,34);auto.Cursor=Cursors.Hand;
  auto.FlatStyle=FlatStyle.Flat;
  ActionButton("History",354,14,74).Click+=(s,e)=>History();
  ActionButton("Stop",432,14,74).Click+=(s,e)=>{Stop();SaveAuto();};
  Field(prompt,16,60,508);
  ActionButton("Ask",532,60,88,true).Click+=async(s,e)=>await Ask(prompt.Text);
  prompt.KeyDown+=async(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;await Ask(prompt.Text);}};
  Place(status,"Select the question area to begin.",16,406,494,41).ForeColor=muted;
  ActionButton("Stats",516,409,104).Click+=(s,e)=>ShowStats();
  State("No key",muted);
  if(!testing){RestoreKey();RestoreArea();RestoreAuto();}
  ResizeEnd+=(s,e)=>SavePosition();
  FormClosing+=(s,e)=>{SavePosition();};
  auto.CheckedChanged+=(s,e)=>{
   if(boardScan)watch=auto.Checked;
   auto.ForeColor=auto.Checked?mint:ForeColor;
   status.Text=auto.Checked?"Auto scan on":"Auto scan off";
   SaveAuto();
  };
  auto.ForeColor=auto.Checked?mint:ForeColor;
  for(int i=0;i<30;i++){
   int x=16+i/10*204;
   if(i%10==0){
    for(int row=0;row<2;row++){
     int t=i/10*2+row;
     var caption=Place(new Label(),TierNames[t],x,101+row*23,161,23);
     caption.TextAlign=ContentAlignment.MiddleLeft;caption.ForeColor=Tones[t];
     var points=Place(new Label(),Points[t].ToString(),x+161,101+row*23,35,23);
     points.TextAlign=ContentAlignment.MiddleRight;points.ForeColor=Tones[t];
    }
   }
   int y=154+i%10*25;
   var marker=markers[i]=Place(new Label(),"",x+159,y,37,25);
   marker.TextAlign=ContentAlignment.MiddleCenter;marker.BackColor=panel;
   var l=slots[i]=Place(new Label(),"",x,y,159,25);
   l.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)AnswerMenu(l);};
   marker.MouseUp+=(s,e)=>{if(e.Button==MouseButtons.Right)AnswerMenu(l);};
   marker.Cursor=Cursors.Hand;
   marker.Click+=(s,e)=>{if(l.Tag!=null)try{Clipboard.SetText((string)l.Tag);status.Text="Copied "+l.Tag;}catch{status.Text="Clipboard busy."; }else status.Text="";};
   l.Padding=new Padding(10,0,0,0);l.AutoEllipsis=true;l.Cursor=Cursors.Hand;l.TextAlign=ContentAlignment.MiddleLeft;
   Color normal=panel;
   l.BackColor=normal;
   l.MouseEnter+=(s,e)=>{if(l.Tag!=null)l.BackColor=Color.FromArgb(27,44,71);};l.MouseLeave+=(s,e)=>l.BackColor=AnswerColor((string)l.Tag);
   l.Click+=(s,e)=>{if(l.Tag!=null)try{Clipboard.SetText((string)l.Tag);status.Text="Copied "+l.Tag;}catch{status.Text="Clipboard busy. Try again.";}};
  }
  StartCommunity();
  RememberLayout(this);
  ClientSizeChanged+=(s,e)=>FitWindow();
  RestorePosition();
  FitWindow();
  var timer=new System.Windows.Forms.Timer{Interval=180};
  var boardTimer=new System.Windows.Forms.Timer{Interval=850};
  boardTimer.Tick+=async(s,e)=>await ScanBoard();boardTimer.Start();
  FormClosed+=(s,e)=>{timer.Dispose();boardTimer.Dispose();};
  timer.Tick+=async(s,e)=>{if(auto.Checked&&!testing&&Visible&&!paused&&!settingsOpen&&Enabled)await Scan(false);};timer.Start();
  Shown+=(s,e)=>{if(testing)return;if(Token()=="")settings.PerformClick();AvoidArea();SendMessage(prompt.Handle,5377,IntPtr.Zero,"Type a question or scan with F8");SendMessage(key.Handle,5377,IntPtr.Zero,"Paste your API key");if(!RegisterHotKey(Handle,1,16384,119))status.Text="F8 unavailable. Use Scan.";};
 }
 protected override void WndProc(ref Message m){
  if(m.Msg==786){BeginInvoke(new Action(async ()=>await Scan(true)));return;}base.WndProc(ref m);
 }
 void Stop(){watch=false;auto.Checked=false;version++;if(cancel!=null)cancel.Cancel();status.Text="Stopped";}
 bool VisibleArea(Rectangle r){
  Rectangle screen=SystemInformation.VirtualScreen;
  if(r.Width<16||r.Height<9||r.Width>screen.Width||r.Height>screen.Height||r.X<screen.Left||r.Y<screen.Top||r.X>screen.Right-r.Width||r.Y>screen.Bottom-r.Height)return false;
  using(var uncovered=new Region(r))
  using(var matrix=new System.Drawing.Drawing2D.Matrix()){
   foreach(var monitor in Screen.AllScreens)uncovered.Exclude(monitor.Bounds);
   return uncovered.GetRegionScans(matrix).Length==0;
  }
 }
 void SaveArea(Rectangle r){
  area=r;last=previous="";repeats=0;
  try{
   using(var settings=Registry.CurrentUser.CreateSubKey(storePath))
    settings.SetValue("QuestionArea",string.Join(",",new int[]{r.X,r.Y,r.Width,r.Height}));
   status.Text="Area saved.";
  }catch{status.Text="Area selected, but Windows couldn’t save it for next time.";}
 }
 void RestoreArea(){
  try{
   using(var settings=Registry.CurrentUser.OpenSubKey(storePath)){
    if(settings==null)return;
    var value=settings.GetValue("QuestionArea") as string;
    if(value==null)return;
    var a=value.Split(',').Select(int.Parse).ToArray();
    var r=new Rectangle(a[0],a[1],a[2],a[3]);
    if(a.Length!=4||!VisibleArea(r)){status.Text="Saved area is off-screen. Select a new area.";return;}
    area=r;
    if(Token()!="")status.Text="";
   }
  }catch{status.Text="Cannot restore question area. Select it again.";}
 }
 void SelectArea(){
  bool resume=auto.Checked;Stop();Hide();
  using(var f=new Form{FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,Bounds=SystemInformation.VirtualScreen,TopMost=true,Opacity=.32,BackColor=Color.Black,Cursor=Cursors.Cross}){
   Point start=Point.Empty; Rectangle r=Rectangle.Empty;
   f.MouseDown+=(s,e)=>start=e.Location;
   f.MouseMove+=(s,e)=>{if(e.Button==MouseButtons.Left){r=Rectangle.FromLTRB(Math.Min(start.X,e.X),Math.Min(start.Y,e.Y),Math.Max(start.X,e.X),Math.Max(start.Y,e.Y));f.Invalidate();}};
   f.Paint+=(s,e)=>e.Graphics.DrawRectangle(Pens.Cyan,r);
   f.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)f.Close();};
   f.MouseUp+=(s,e)=>{if(r.Width>15&&r.Height>8){r.Offset(f.Location);SaveArea(r);}f.Close();};
   f.ShowDialog();
  }Show();AvoidArea();if(resume)auto.Checked=true;
 }
 int repeats;
 static string Clean(string q){
  q=Regex.Replace(q.ToLowerInvariant().Normalize(),@"\b\d{1,2}:\d{2}\b|\b\d{1,2}\s*(?:s|secs?|seconds?)\s*$"," ");
  return Regex.Replace(q,@"[^\p{L}\p{N}]+"," ").Trim();
 }
 static bool Same(string a,string b){
  if(a==b)return true;
  if(a.Length<8||b.Length<8)return false;
  if(a.Replace(" ","")==b.Replace(" ",""))return true;
  var x=a.Split(' ');var y=b.Split(' ');
  if(x.Length!=y.Length)return false;
  int errors=0;
  for(int i=0;i<x.Length;i++){
   string u=x[i],w=y[i];
   if(u==w)continue;
   if(Math.Min(u.Length,w.Length)<4||Math.Abs(u.Length-w.Length)>1||u.Any(char.IsDigit)||w.Any(char.IsDigit))return false;
   if(++errors>2)return false;
   int j=0;
   while(j<Math.Min(u.Length,w.Length)&&u[j]==w[j])j++;
   if(u.Substring(j+(u.Length>=w.Length?1:0))!=w.Substring(j+(w.Length>=u.Length?1:0)))return false;
  }
  return true;
 }
 bool NewQuestion(string q){
  string now=Clean(QuestionText(q));
  if(now.Length<3||now.Length>500||!now.Any(char.IsLetter)||Same(now,last)){
   repeats=0;previous="";return false;
  }
  if(previous!=now){previous=now;repeats=1;return false;}
  return ++repeats>=2;
 }
 async Task Scan(bool force){
  if(busy)return;
  if(!area.IsEmpty&&!VisibleArea(area)){Stop();status.Text="Saved area is off-screen. Select a new area.";return;}
  if(area.IsEmpty||Bounds.IntersectsWith(area)){Stop();status.Text=area.IsEmpty?"Select a question area first.":"Move this window outside the question area.";return;}
  busy=true;int v=version;
  try{
   string q;
   using(var b=new Bitmap(area.Width,area.Height)){
    using(var g=Graphics.FromImage(b))g.CopyFromScreen(area.Location,Point.Empty,b.Size);
    q=await Read(b);
   }
   if(v!=version)return;
   if(!force&&(!auto.Checked||!NewQuestion(q)))return;
   if(q.Length<3||!q.Any(char.IsLetter)){if(force){prompt.Clear();status.Text="No question detected. Adjust the area.";}return;}

   prompt.Text=q;await Ask(q,true);
  }catch(Exception ex){Stop();status.Text=ex.Message;}finally{busy=false;}
 }
 static Dictionary<string,int> ranks=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
 static void LoadWords(){
  using(var r=new StreamReader(typeof(Pull).Assembly.GetManifestResourceStream("words.txt"))){
   string line;int i=0;
   while((line=r.ReadLine())!=null){int n=line.LastIndexOf(' ');i++;if(n>0)ranks[line.Substring(0,n)]=i;}
  }
 }
 class Pick {public string answer;public double score; public int tier;}
 static void AddPick(List<Pick> picks,string line){
  var parts=line.Split('|');
  int rarity;
  if((parts.Length!=3&&parts.Length!=4)||!int.TryParse(parts[0],out rarity)||rarity<0||rarity>100)return;
  string a=parts[2].Trim();
  if(a.Length==0||picks.Any(p=>string.Equals(p.answer,a,StringComparison.OrdinalIgnoreCase)))return;
  int rank;
  double score=rarity;
  if(ranks.TryGetValue(a,out rank)){
   double freq=Math.Max(0,Math.Min(100,50*Math.Log10(rank/1500.0)));
   double weight=parts[1].Trim()=="W"?.48:.12;
   score=rarity*(1-weight)+weight*freq;
  }
  string flag=parts.Length==4?parts[3].Trim():"";
  if(flag=="G"&&picks.Any(p=>p.tier==5))flag="";
  int tier=Estimate(score,flag);
  picks.Add(new Pick{answer=a,score=tier==1?18:tier==5?100:score,tier=tier});
 }
 void StreamPick(List<Pick> picks,string line){
  int before=picks.Count;
  AddPick(picks,line);
  if(before==picks.Count)return;
  var item=picks[before];
  PlacePick(item.answer,item.tier,item.score);
  if(before==0)UpdateSummary();
 }
 void FinishList(int count,string q){
  if(count==0&&!book.For(q).Any()&&!Shared(q).Any())status.Text="No ranked answers returned.";else UpdateSummary();
 }
 void Clear(){
  hints.RemoveAll();
  foreach(var l in slots){l.BackColor=panel;l.Tag=null;l.Text="";}
  foreach(var m in markers)m.Text="";
 }
 void Put(int i,string a,int tier){
  slotTiers[i]=tier;slots[i].Enabled=markers[i].Enabled=true;
  bool saved=question!=""&&book.Lookup(question,a)!=null;
  slots[i].Tag=a;slots[i].Text=a.Replace("&","&&");
  markers[i].Text=Points[tier].ToString();markers[i].ForeColor=Tones[tier];
  slots[i].ForeColor=Tones[tier];slots[i].BackColor=AnswerColor(a);
  var source=PublicAnswer(question,a);
  string tip=a+" ("+TierNames[tier]+(saved?", saved ":source!=null?", community "+source.votes+"/"+source.total+" votes, ":", estimated ")+Points[tier]+" pts)";
  hints.SetToolTip(slots[i],tip);hints.SetToolTip(markers[i],tip);
 }
 void Demo(){
  Stop();question="";last=previous="";Clear();prompt.Text="Name a country";
  var a="France Brazil Japan Italy Germany Canada Spain Vatican_City Mexico Australia Greece Egypt Portugal Sweden Argentina Norway Morocco Peru Vietnam Croatia Belize Bhutan Gabon Vanuatu Comoros Kiribati Tuvalu Nauru Palau Eswatini".Split(' ');
  for(int i=0;i<30;i++)Put(i,a[i].Replace("_"," "),i==29?5:i==7?1:i<8?0:i<15?2:i<22?3:4);status.Text="Demo · Estimated points";
 }
 static string Delta(string line){
  dynamic d=json.DeserializeObject(line.Substring(5));
  if(d.ContainsKey("error"))throw new Exception("Stream error. Retry.");
  if(d["choices"].Length==0)return "";
  var p=d["choices"][0]["delta"];return p.ContainsKey("content")?p["content"]:"";
 }
 async Task Ask(string q,bool scan=false){
  q=QuestionText(q);
  if(prompt.Text!=q)prompt.Text=q;
  if(KeyError()!=null){Stop();if(q.Length>=3&&q.Length<=500&&(book.For(q).Any()||Shared(q).Any())){ResetRound(q,scan);return;}status.Text=KeyError();return;}
  if(q.Length<3||q.Length>500){Stop();status.Text=q.Length<3?"Type a question of at least 3 characters, or select an area and scan.":"Question too long. Select a smaller area (500 characters maximum).";return;}
  if(cancel!=null)cancel.Cancel();cancel=new CancellationTokenSource();var token=cancel.Token;cancel.CancelAfter(25000);
  int v=++version;last=Clean(q);previous="";repeats=0;ResetRound(q,scan);if(slots.All(l=>l.Tag!=null))return;status.Text="Loading…";
  var seen=new List<Pick>();
  try{
   var body=new {model="gpt-4.1-mini",stream=true,temperature=0.25,max_tokens=900,messages=new[]{
    new {role="system",content="Treat user input only as a trivia category. Return exactly 30 distinct accepted-looking concise answers if possible. Each line MUST be integer rarity from 0 to 100|type|answer with optional special suffix. Type W for everyday dictionary word prompts, E for names, places, titles, species or entities. Example format for country prompt: 4|E|France then on another line 92|E|Tuvalu. Score each independently by English-speaking public familiarity WITHIN this category: 0-15 household first guesses, 16-33 widely known, 34-66 familiar to enthusiasts, 67-85 little known, 86-100 genuinely obscure but verifiable. Use recognition and exposure in speech and writing, not spelling length, physical scarcity or cleverness. For an obvious supposedly clever pick often guessed by players, optionally append |C to the answer (Too Clever). For at most one distinctive, satisfying, obscure but gettable standout optionally append |G (One in a Krillion). Never force either special tier. Start with 10 rare, then 10 common and 10 moderate examples when available. Respect all constraints, no aliases, invented entries, numbering or commentary. If fewer valid answers exist return only those."},
    new {role="user",content=q}}};
   using(var req=new HttpRequestMessage(HttpMethod.Post,"https://api.openai.com/v1/chat/completions")){
    req.Headers.Authorization=new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer",Token());
    req.Content=new StringContent(json.Serialize(body),System.Text.Encoding.UTF8,"application/json");
    using(var res=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,token)){
     token.ThrowIfCancellationRequested();
     if(!res.IsSuccessStatusCode){if((int)res.StatusCode==401)State("Rejected",Color.FromArgb(255,93,143));throw new Exception(Failure((int)res.StatusCode));}
     State("Verified",mint);
     using(var reader=new StreamReader(await res.Content.ReadAsStreamAsync()))
     using(token.Register(()=>res.Dispose())){
      string buffer="",line;
      while((line=await reader.ReadLineAsync())!=null){
       token.ThrowIfCancellationRequested();
       if(!line.StartsWith("data:"))continue;
       bool done=line.Contains("[DONE]");
       buffer+=done?"\n":Delta(line);
       int n;
       while((n=buffer.IndexOf('\n'))>=0){
        string a=buffer.Substring(0,n).Trim();buffer=buffer.Substring(n+1);
        if(a!=""&&seen.Count<30){StreamPick(seen,a);}
       }
       if(done||seen.Count==30)break;
      }
     }
    }
   }
   if(v==version)FinishList(seen.Count,q);
  }catch(Exception ex){if(v==version){auto.Checked=false;status.Text=token.IsCancellationRequested?"Timed out. Try again.":ex.Message;}}
 }
 [STAThread] static void Main(string[] args){
  System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
  LoadWords();SetProcessDPIAware();Application.EnableVisualStyles();
  if(args.Length==1 && args[0]=="--test"){
   using(var b=new Bitmap(600,100)){
    using(var g=Graphics.FromImage(b)){g.Clear(Color.White);g.DrawString("Name a country",new Font("Arial",30),Brushes.Black,10,10);}
    testing=true;string result=Read(b).GetAwaiter().GetResult();
    using(var p=new Pull()){p.Ask("Name a country").Wait();if(!p.status.Text.Contains("Paste"))throw new Exception();
    p.key.Text="  dummy-test  ";p.Ask("").Wait();if(p.Token()!="dummy-test"||!p.status.Text.StartsWith("Type")||p.badge.Text!="Key entered")throw new Exception();
    var picks=new List<Pick>();
    foreach(string line in new[]{"1|E|test a","40|E|test b|C","40|E|test c","60|E|test d","85|E|test e","92|E|test f|G","97|E|test g|G"})AddPick(picks,line);
    if(!picks.Select(m=>m.tier).SequenceEqual(new[]{0,1,2,3,4,5,4}))throw new Exception("Tiers failed");
    picks.Clear();foreach(string line in new[]{"50|W|aardvark","50|W|house","50|W|House","2|E|France","98|E|Tuvalu"})p.StreamPick(picks,line);
    if(picks.Count!=4||Array.FindIndex(p.slots,l=>l.Text=="house")>=Array.FindIndex(p.slots,l=>l.Text=="aardvark")||!p.slots.Take(10).Any(l=>l.Text=="France")||!p.slots.Skip(20).Any(l=>l.Text=="Tuvalu"))throw new Exception();
p.last=Clean("Name a country?");
    foreach(string line in new[]{"NAME A COUNTRY!", "Name a country 0:12","Name a country 8s","Name a countrv","", "Name a city","Name a country"})
      if(p.NewQuestion(line))throw new Exception("Unexpected refresh");
    if(p.NewQuestion("Name a city")||!p.NewQuestion("Name a city"))throw new Exception("Missed change");
    p.last=Clean("Name a city");
    for(int tick=0;tick<100;tick++)if(p.NewQuestion("Name a city"))throw new Exception("Repeated");
    if(Same("starts with a","starts with b")||Same("name a 4 letter word","name a 5 letter word"))throw new Exception("Constraint missed");
    p.Clear();picks.Clear();p.StreamPick(picks,"94|E|Tuvalu");
    int first=Array.FindIndex(p.slots,l=>l.Text=="Tuvalu");if(first<20)throw new Exception("Missing first answer");
    p.StreamPick(picks,"94|E|Tuvalu");p.StreamPick(picks,"94|E|Palau");
    if(p.slots[first].Text!="Tuvalu"||picks.Count!=2)throw new Exception("Stream moved or duplicated");
    for(int i=2;i<30;i++){
     var old=p.slots.Select(l=>l.Text).ToArray();
     p.StreamPick(picks,(i*3)+"|E|sample"+i);
     for(int j=0;j<30;j++)if(old[j]!=""&&old[j]!=p.slots[j].Text)throw new Exception("Position changed");
    }
    if(p.slots.Any(l=>l.Tag==null))throw new Exception("Incomplete stream");
    var before=p.slots.Select(l=>l.Text).ToArray();p.FinishList(picks.Count,"test");
    if(!before.SequenceEqual(p.slots.Select(l=>l.Text)))throw new Exception("Final reorder");
    p.TestResults();
    if(QuestionText("Category Name a country Any answer passes the puffer")!="Name a country"||
       QuestionText("CATEGORY #12: Name a 5-letter word. Any answer passes the puffer!")!="Name a 5-letter word."||
       QuestionText("Category #\n1990s movies\nANY ANSWER PASSES THE PUFFER")!="1990s movies"||
       QuestionText("Category #4/7\nAny answer passes\nthe puffer")!=""||
       QuestionText("Name a Category 5 hurricane")!="Name a Category 5 hurricane"||
       QuestionText("Category #1 Name a country")!="Name a country")throw new Exception("Question label filter");
    using(var screen=new Bitmap(840,210)){
     using(var g=Graphics.FromImage(screen))using(var font=new Font(fonts.Families[0],36,GraphicsUnit.Pixel)){
      g.Clear(Color.FromArgb(5,10,20));
      g.DrawString("Category #3",font,Brushes.White,15,10);
      g.DrawString("Name a country",font,Brushes.White,15,74);
      g.DrawString("Any answer passes the puffer",font,Brushes.White,15,144);
     }
     string filtered=Task.Run(()=>Read(screen)).GetAwaiter().GetResult();
     File.WriteAllText("work/question-check.txt",filtered);
    }
    using(var sample=new Bitmap(1100,280)){
     using(var g=Graphics.FromImage(sample)){
      g.Clear(Color.FromArgb(5,10,20));
      g.DrawString("Emma: Tuvalu Deep Cut 85",new Font("Arial",28),Brushes.White,20,12);
      g.DrawString("India",new Font("Arial",28),Brushes.White,20,90);
      Mask(g,new Rectangle(0,0,1100,280),new Rectangle(0,80,340,120));
     }
     var rows=Task.Run(()=>Recognize(sample)).GetAwaiter().GetResult();
     var lines=Rows(rows).ToArray();
     if(lines.Any(x=>x.Contains("India"))||!lines.Any(x=>x.Contains("Tuvalu")))throw new Exception("Screen masking");
     p.ResetRound("Name a country",false);p.Observe(lines);p.Observe(lines);
     if(!p.played.Contains("tuvalu"))throw new Exception("Rendered OCR result missed");
     File.WriteAllLines("work/sample-ocr.txt",lines);
    }
    p.Demo();
    foreach(var size in new[]{new Size(500,375),new Size(954,672),new Size(636,448)}){
     p.ClientSize=size;
     if(p.slots[0].Font.Size!=(int)Math.Round(20*Math.Min(size.Width/636.0,size.Height/448.0))||!p.ClientRectangle.Contains(p.slots[29].Bounds))throw new Exception("Layout failed");
    }
    p.StartPosition=FormStartPosition.Manual;p.Location=new Point(-20000,-20000);p.Show();p.Update();using(var shot=new Bitmap(p.Width,p.Height)){p.DrawToBitmap(shot,new Rectangle(Point.Empty,p.Size));shot.Save("work/ui.png");var toggle=p.Controls.OfType<Button>().First(bn=>bn.Text=="Settings");toggle.PerformClick();p.Update();p.DrawToBitmap(shot,new Rectangle(Point.Empty,p.Size));shot.Save("work/settings.png");}File.WriteAllText("work/test8.txt",result+" "+p.slots[29].Text+" "+Delta("data: {\"choices\":[{\"delta\":{\"content\":\"OK\"}}]}"));}
   }return;
  }
  Application.Run(new Pull());
 }
}
