using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text;
using System.Text.RegularExpressions;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using Microsoft.Win32;

public class BoardEntry {
    public int place {get;set;}
    public string name {get;set;}
    public int questions {get;set;}
    public int answers {get;set;}
}
public class Totals {
    public int questions {get;set;}
    public int answers {get;set;}
    public BoardEntry[] leaders {get;set;}
}

partial class Pull {
    static readonly string ledger=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PullOverlay","receipts.txt");
    readonly HashSet<string> receipts=new HashSet<string>();
    string nickname="";
    static string Code(string seed,string id){
        using(var mac=new HMACSHA256(Encoding.ASCII.GetBytes(seed)))
            return Hex(mac.ComputeHash(Encoding.ASCII.GetBytes(id)));
    }
    static string PlayerKey(string seed){return Code(seed,"pull-leaderboard-v1");}
    static string Receipt(string seed,string q,string answer){
        return QuestionId(q)+Code(seed,"answer|"+QuestionId(q)+"|"+ResultBook.Key(answer));
    }
    string[] SubmittedQuestions(){
        return receipts.Select(x=>x.Substring(0,64)).Distinct().ToArray();
    }
    void InitStats(){
        if(testing)return;
        try{
            using(var reg=Registry.CurrentUser.OpenSubKey(storePath))
            {
                object saved=reg==null?null:reg.GetValue("LeaderboardName");
                pendingName=NeedsName(saved);
                nickname=saved as string??"";
            }
            if(File.Exists(ledger))foreach(string line in File.ReadLines(ledger))
                if(Regex.IsMatch(line,"^[a-f0-9]{128}$"))receipts.Add(line);
        }catch{syncInfo.Text="Cannot load contribution stats";}
    }
    void RecordReceipt(string id){
        if(testing||!receipts.Add(id))return;
        try{
            Directory.CreateDirectory(Path.GetDirectoryName(ledger));
            File.AppendAllText(ledger,id+Environment.NewLine);
        }catch{syncInfo.Text="Count saved for this session only";}
    }
    static async Task<Totals> GetTotals(){
        using(var client=new HttpClient{Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=65536}){
            var raw=await client.GetStringAsync(Service+"/stats");
            var data=new JavaScriptSerializer().Deserialize<Totals>(raw);
            if(data==null||data.leaders==null||data.leaders.Length>100)throw new InvalidDataException();
            return data;
        }
    }
    readonly TextBox playerField=new TextBox();
    Button savePlayer;
    bool pendingName;
    string proposed="";
    Task profileTask=Task.FromResult(0);
    static bool NeedsName(object saved){return saved==null;}
    static bool ValidName(string name){return Regex.IsMatch(name,@"\A[A-Za-z0-9_]{3,18}\z");}
    static string RandomNick(){
        string[] adjectives={"Sunny","Lunar","Swift","Tiny","Neon","Blue","Lucky","Bold","Calm","Wild","Turbo","Aqua","Wavy","Star","Icy","Ruby"};
        string[] sea={"Ray","Orca","Otter","Tuna","Seal","Shark","Squid","Prawn","Krill","Clam","Fin","Puffer","Crab","Eel","Koi","Whale"};
        byte[] bits=Guid.NewGuid().ToByteArray();
        return adjectives[bits[0]%16]+sea[bits[1]%16]+(BitConverter.ToUInt32(bits,2)%100000).ToString("D5");
    }
    void ShowNickname(){
        playerField.Text=nickname!=""?nickname:proposed;
        savePlayer.Text=nickname!=""||pendingName?"Save":"Rejoin";
    }
    void SetupNickname(){
        Place(new Label(),"Public nickname",16,690,166,28).ForeColor=muted;
        Field(playerField,186,683,310);playerField.MaxLength=18;
        savePlayer=ActionButton("Save",504,683,116,true);
        proposed=RandomNick();
        ShowNickname();
        playerField.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;savePlayer.PerformClick();}};
        savePlayer.Click+=async(s,e)=>{
            if(!profileTask.IsCompleted)return;
            string name=playerField.Text.Trim();
            if(!ValidName(name)){status.Text="Use 3–18 letters, digits or underscores.";return;}
            if(!pendingName&&nickname==""&&MessageBox.Show(this,"Rejoin the public leaderboard under this nickname? Your rank and counts will be public.","Rejoin",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            profileTask=ApplyNickname(name,false);
            await profileTask;
        };
        Shown+=async(s,e)=>await EnsureNickname();
    }
    Task EnsureNickname(){
        if(!testing&&pendingName&&profileTask.IsCompleted)profileTask=ApplyNickname(proposed,true);
        return profileTask;
    }
    async Task ApplyNickname(string name,bool automatic){
        playerField.Enabled=savePlayer.Enabled=false;
        try{
            for(int tries=0;tries<5;tries++){
                try{await ChangeProfile(name);break;}
                catch(ArgumentException){
                    if(!automatic||tries==4)throw;
                    name=proposed=RandomNick();
                }
            }
            if(!IsDisposed){
                ShowNickname();
                if(automatic)syncInfo.Text="Playing as "+nickname;
                else status.Text="Saved nickname: "+nickname;
            }
        }catch(ArgumentException ex){if(!IsDisposed)status.Text=ex.Message;}
        catch{if(!IsDisposed)status.Text=automatic?"Offline. Nickname pending.":"Nickname not saved. Please retry.";}
        finally{if(!IsDisposed)playerField.Enabled=savePlayer.Enabled=true;}
    }
    async Task ChangeProfile(string name){
        string seed=ReadSeed();
        var payload=json.Serialize(new{token=PlayerKey(seed),name=name,leave=name=="",futureOnly=true,proofs=new string[0]});
        using(var body=new StringContent(payload,Encoding.UTF8,"application/json"))
        using(var reply=await reports.PostAsync(Service+"/profile",body)){
            if((int)reply.StatusCode==409)throw new ArgumentException("Nickname taken. Try another.");
            reply.EnsureSuccessStatusCode();
            if(!(await reply.Content.ReadAsStringAsync()).Contains("\"ok\":true"))throw new InvalidDataException();
        }
        nickname=name;pendingName=false;
        using(var reg=Registry.CurrentUser.CreateSubKey(storePath))reg.SetValue("LeaderboardName",name);
    }
    class Scores : Form {
        readonly Pull pull;
        Label totals,mine,info;
        ListView table;
        TextBox nameBox;
        Button join,leave,refresh;
        bool changing;
        Label Caption(string text,int x,int y,int w,int h,Color color){
            var label=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),ForeColor=color,TextAlign=ContentAlignment.MiddleLeft};
            Controls.Add(label);return label;
        }
        Button Btn(string text,int x,int y,int width){
            var b=new Button{Text=text,Bounds=new Rectangle(x,y,width,33),FlatStyle=FlatStyle.Flat,BackColor=pull.panel,ForeColor=ForeColor,Cursor=Cursors.Hand};
            b.FlatAppearance.BorderSize=0;Controls.Add(b);return b;
        }
        public Scores(Pull owner){
            pull=owner;Text="Pull   /   Community stats";Icon=pull.Icon;StartPosition=FormStartPosition.CenterParent;
            BackColor=pull.BackColor;ForeColor=pull.ForeColor;Font=GameFont();ClientSize=new Size(560,493);
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;TopMost=true;
            Caption("Community",16,14,130,28,pull.mint);
            Caption("Your votes",16,46,130,28,Color.FromArgb(255,209,102));
            totals=Caption("Loading…",151,14,397,28,ForeColor);
            mine=Caption("",151,46,397,28,ForeColor);
            Caption("Leaderboard",16,91,260,33,pull.mint);
            refresh=Btn("Refresh",430,90,114);
            table=new ListView{Bounds=new Rectangle(16,132,528,224),BackColor=pull.panel,ForeColor=ForeColor,View=View.Details,FullRowSelect=true,BorderStyle=BorderStyle.None,HeaderStyle=ColumnHeaderStyle.Nonclickable};
            table.Columns.Add("Rank",62);table.Columns.Add("Player",207);
            table.Columns.Add("Questions",120,HorizontalAlignment.Right);table.Columns.Add("Answers",110,HorizontalAlignment.Right);
            table.OwnerDraw=true;
            table.DrawColumnHeader+=(s,e)=>{
                using(var brush=new SolidBrush(Color.FromArgb(27,44,71)))e.Graphics.FillRectangle(brush,e.Bounds);
                var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|
                    (e.ColumnIndex>=2?TextFormatFlags.Right:TextFormatFlags.Left);
                TextRenderer.DrawText(e.Graphics,e.Header.Text,table.Font,e.Bounds,pull.mint,flags);
            };
            table.DrawItem+=(s,e)=>{if(table.View!=View.Details)e.DrawDefault=true;};
            table.DrawSubItem+=(s,e)=>e.DrawDefault=true;
            Controls.Add(table);
            Caption("Public nickname",16,369,175,26,pull.muted);
            nameBox=new TextBox{Bounds=new Rectangle(16,399,249,32),BackColor=pull.panel,ForeColor=ForeColor,MaxLength=18,Text=pull.nickname!=""?pull.nickname:pull.proposed};
            Controls.Add(nameBox);
            join=Btn("Join",276,396,128);leave=Btn("Leave",416,396,128);
            info=Caption("",16,438,528,48,pull.muted);
            refresh.Click+=async(s,e)=>await RefreshBoard();
            join.Click+=async(s,e)=>await Change(false);
            leave.Click+=async(s,e)=>await Change(true);
            FormClosing+=(s,e)=>{if(changing&&e.CloseReason==CloseReason.UserClosing)e.Cancel=true;};
            Shown+=async(s,e)=>{if(!testing)await RefreshBoard();};
            Buttons(true);ShowMine();
        }
        static string Counts(int q,int a){
            return q.ToString("N0")+(q==1?" question":" questions")+"     "+a.ToString("N0")+(a==1?" answer":" answers");
        }
        void ShowMine(){mine.Text=Counts(pull.SubmittedQuestions().Length,pull.receipts.Count);}
        void Buttons(bool ready){
            join.Text=pull.nickname==""?"Join":"Save";
            join.Enabled=refresh.Enabled=nameBox.Enabled=ready;
            leave.Enabled=ready&&pull.nickname!="";
        }
        public void Render(Totals data){
            ShowMine();totals.Text=Counts(data.questions,data.answers);
            table.Items.Clear();
            foreach(var r in data.leaders){
                bool self=r.name==pull.nickname;
                var row=new ListViewItem(new[]{r.place.ToString(),r.name+(self?" (you)":""),r.questions.ToString("N0"),r.answers.ToString("N0")});
                if(self)row.ForeColor=pull.mint;
                else if(r.place==1)row.ForeColor=Color.FromArgb(255,209,102);
                table.Items.Add(row);
            }
            if(data.leaders.Length==0)table.Items.Add(new ListViewItem(new[]{"","No ranked players yet","",""}));
            info.Text=pull.nickname==""?"Your counts are private. Join to appear after your first vote.":"Joined as "+pull.nickname+". Top 100 by distinct answers.";
        }
        async Task RefreshBoard(){
            Buttons(false);info.Text="Refreshing…";ShowMine();
            try{var data=await GetTotals();if(!IsDisposed)Render(data);}
            catch{if(!IsDisposed){if(totals.Text=="Loading…")totals.Text="Unavailable";info.Text="Offline. Your saved counts are still available.";}}
            finally{if(!IsDisposed)Buttons(true);}
        }
        async Task Change(bool leaving){
            string name=leaving?"":nameBox.Text.Trim();
            if(!leaving&&!ValidName(name)){info.Text="Use 3–18 letters, digits or underscores.";return;}
            if(!leaving&&pull.nickname==""&&MessageBox.Show(this,"Your nickname, rank and counts will be public. Future contributions count toward your rank. You can leave without deleting those votes.","Join leaderboard",MessageBoxButtons.OKCancel,MessageBoxIcon.Information)!=DialogResult.OK)return;
            changing=true;Buttons(false);info.Text="Saving…";
            try{await pull.ChangeProfile(name);pull.ShowNickname();if(!IsDisposed)await RefreshBoard();}
            catch(ArgumentException ex){info.Text=ex.Message;}
            catch{info.Text="Unable to finish syncing. Please retry.";}
            finally{changing=false;if(!IsDisposed)Buttons(true);}
        }
    }
    async void ShowStats(){
        if(paused)return;
        await profileTask;
        if(IsDisposed||paused)return;
        paused=true;
        try{using(var f=new Scores(this))f.ShowDialog(this);}finally{paused=false;}
    }
}
