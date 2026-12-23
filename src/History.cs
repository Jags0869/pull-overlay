using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Microsoft.Win32;
using Windows.Media.Ocr;

partial class Pull {
    const string AppVersion="1.4.0";
    readonly ResultBook book=new ResultBook(testing?null:Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PullOverlay","results.dat"));
    readonly CheckBox filter=new CheckBox();
    readonly HashSet<string> played=new HashSet<string>();
    readonly Dictionary<string,Pick> suppressed=new Dictionary<string,Pick>();
    readonly HashSet<string> ignored=new HashSet<string>();
    HashSet<string> priorHits=new HashSet<string>();
    string question="";
    int round;
    bool readingBoard,paused,watch,boardScan;
    readonly Label updateInfo=new Label();

    async Task CheckNow(Button button){
        button.Enabled=false;updateInfo.Text="Checking…";
        try{
            string msg=await Task.Run(()=>{
                var release=Updates.Latest();
                if(release.Version<=new Version(AppVersion))return "Up to date";
                var bytes=Updates.Fetch(release);
                Updates.Save(Updates.Cache,release,bytes);
                return "Restart for "+release.Version;
            });
            if(!IsDisposed)updateInfo.Text=msg;
        }catch{if(!IsDisposed)updateInfo.Text="Check failed. Try again.";}
        finally{if(!IsDisposed)button.Enabled=true;}
    }
    void SetupExtras(){
        Place(syncInfo,"",16,646,334,29).ForeColor=mint;
        ActionButton("Sync community",385,638,235).Click+=async(s,e)=>await SyncAnswers();
        Place(new Label(),"Pull "+AppVersion,16,567,125,31).ForeColor=mint;
        var update=ActionButton("Check for updates",150,562,196);
        update.Click+=async(s,e)=>await CheckNow(update);
        Place(updateInfo,"",355,566,266,28).ForeColor=muted;
        Place(filter,"Hide played answers",16,601,243,34);
        Place(new Label(),"Reads game screen locally",262,609,356,25).ForeColor=muted;
        if(!testing)try{
            using(var reg=Registry.CurrentUser.OpenSubKey(storePath))
                filter.Checked=reg!=null&&object.Equals(reg.GetValue("FilterPlayed"),1);
        }catch{}
        filter.CheckedChanged+=(s,e)=>{
            if(!testing)try{using(var reg=Registry.CurrentUser.CreateSubKey(storePath))reg.SetValue("FilterPlayed",filter.Checked?1:0);}
            catch{status.Text="Could not save filter preference.";}
            priorHits.Clear();
            if(!filter.Checked)RestorePlayed();
        };
    }
    void ResetRound(string q,bool scan){
        round++;question=q;boardScan=scan;watch=true;
        played.Clear();suppressed.Clear();priorHits.Clear();ignored.Clear();Clear();
        foreach(var r in book.For(q).Take(30))
            PlacePick(r.Answer,r.Tier,Points[r.Tier]);
        IncludeCommunity();
        UpdateSummary();
    }
    void UpdateSummary(){
        int n=slots.Count(l=>l.Tag!=null&&played.Contains(ResultBook.Key((string)l.Tag)));
        int saved=book.For(question).Count();
        int shared=Shared(question).Count(r=>book.Lookup(question,r.answer)==null);
        status.Text=book.Failed?"Cannot open saved results.":(saved+shared==0?"Estimated points":saved+" local   "+shared+" community")+(n>0?"   "+n+" hidden":"");
    }
    void PlacePick(string answer,int tier,double score){
        var k=ResultBook.Key(answer);
        if(played.Contains(k)){suppressed[k]=new Pick{answer=answer,score=score,tier=tier};return;}
        if(k==""||slots.Any(l=>l.Tag!=null&&ResultBook.Key((string)l.Tag)==k))return;
        int slot=Enumerable.Range(0,30).Where(i=>slots[i].Tag==null).OrderBy(i=>Math.Abs(i-score*.29)).DefaultIfEmpty(-1).First();
        if(slot>=0)Put(slot,answer,tier);
    }
    void HidePlayed(string answer){
        string k=ResultBook.Key(answer);
        if(ignored.Contains(k)||!played.Add(k))return;
        for(int i=0;i<slots.Length;i++){
            if(slots[i].Tag==null||ResultBook.Key((string)slots[i].Tag)!=k)continue;
            slots[i].Text="";markers[i].Text="";slots[i].Enabled=markers[i].Enabled=false;
        }
        UpdateSummary();
    }
    void RestorePlayed(){
        foreach(var k in played)ignored.Add(k);
        played.Clear();
        foreach(var pick in suppressed.Values)PlacePick(pick.answer,pick.tier,pick.score);
        suppressed.Clear();
        for(int i=0;i<slots.Length;i++)
            if(slots[i].Tag!=null&&!slots[i].Enabled)Put(i,(string)slots[i].Tag,slotTiers[i]);
        UpdateSummary();
    }
    readonly int[] slotTiers=new int[30];
    void SaveResult(string q,string answer,int tier,bool manual){
        try{
            if(!book.Set(q,answer,tier,manual))return;
            if(ResultBook.Key(q)==ResultBook.Key(question)){
                int i=Array.FindIndex(slots,l=>l.Tag!=null&&ResultBook.Key((string)l.Tag)==ResultBook.Key(answer));
                if(i>=0&&tier>=0){
                    slotTiers[i]=tier;
                    if(!played.Contains(ResultBook.Key(answer)))Put(i,answer,tier);
                }
                if(i<0&&tier>=0&&manual)PlacePick(answer,tier,Points[tier]);
                if(tier<0)ignored.Add(ResultBook.Key(answer));
                if(i>=0&&tier<0){slots[i].Tag=null;slots[i].Text=markers[i].Text="";}
                UpdateSummary();
            }
        }catch{status.Text="Could not save history.";}
    }
    void AnswerMenu(Label l){
        if(l.Tag==null||question=="")return;
        var menu=new ContextMenuStrip();
        string q=question,a=(string)l.Tag;
        menu.Items.Add("Hide this round",null,(s,e)=>HidePlayed(a));
        menu.Items.Add(new ToolStripSeparator());
        for(int j=0;j<6;j++){
            int t=j;
            menu.Items.Add("Save as "+TierNames[j],null,(s,e)=>SaveResult(q,a,t,true));
        }
        if(book.Lookup(q,a)!=null)menu.Items.Add("Forget result",null,(s,e)=>SaveResult(q,a,-1,true));
        menu.Closed+=(s,e)=>{paused=false;menu.Dispose();};paused=true;
        menu.Show(Cursor.Position);
    }
    void History(){
        paused=true;
        try{using(var f=new Form{Text="Answer history",BackColor=BackColor,ForeColor=ForeColor,Font=GameFont(),ClientSize=new Size(650,457),StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,TopMost=true}){
            var list=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=true,HideSelection=false,BackColor=panel,ForeColor=ForeColor,Bounds=new Rectangle(12,12,626,235)};
            list.Columns.Add("Question",255);list.Columns.Add("Answer",145);list.Columns.Add("Tier",142);list.Columns.Add("Source",78);
            var q=new TextBox{Text=question,MaxLength=500,Bounds=new Rectangle(12,260,626,30)};
            var a=new TextBox{MaxLength=100,Bounds=new Rectangle(12,302,240,30)};
            var tier=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Bounds=new Rectangle(260,302,211,30)};
            tier.Items.AddRange(TierNames);tier.SelectedIndex=4;
            var save=new Button{Text="Save result",Bounds=new Rectangle(482,301,156,34)};
            var remove=new Button{Text="Forget selected",Bounds=new Rectangle(12,354,184,34)};
            var undo=new Button{Text="Show hidden words",Bounds=new Rectangle(203,354,213,34)};
            var done=new Button{Text="Done",Bounds=new Rectangle(482,354,156,34)};
            var share=new Button{Text="Share selected",Bounds=new Rectangle(12,408,184,34)};
            var note=new Label{Text="Review up to 10 results before posting publicly.",Bounds=new Rectangle(208,414,430,32)};
            share.Click+=(s,e)=>Contribute(f,list.SelectedItems.Cast<ListViewItem>().Select(i=>(ResultRow)i.Tag).ToArray());
            foreach(Control c in new Control[]{list,q,a,tier,save,remove,undo,done,share,note}){
                c.BackColor=panel;c.ForeColor=ForeColor;f.Controls.Add(c);
            }
            Action refresh=()=>{
                list.Items.Clear();
                foreach(var row in book.All.OrderByDescending(r=>ResultBook.Key(r.Question)==ResultBook.Key(question)).ThenByDescending(r=>r.Tier))
                    list.Items.Add(new ListViewItem(new[]{row.Question,row.Answer,TierNames[row.Tier],row.Manual?"Manual":"Screen"}){Tag=row});
            };
            list.SelectedIndexChanged+=(s,e)=>{
                if(list.SelectedItems.Count!=1)return;
                var r=(ResultRow)list.SelectedItems[0].Tag;q.Text=r.Question;a.Text=r.Answer;tier.SelectedIndex=r.Tier;
            };
            save.Click+=(s,e)=>{
                if(ResultBook.Key(q.Text)==""||ResultBook.Key(a.Text)==""){f.Text="Enter a question and answer";return;}
                SaveResult(q.Text,a.Text,tier.SelectedIndex,true);refresh();a.Clear();
            };
            remove.Click+=(s,e)=>{
                if(list.SelectedItems.Count!=1)return;
                var row=(ResultRow)list.SelectedItems[0].Tag;SaveResult(row.Question,row.Answer,-1,true);refresh();
            };
            undo.Click+=(s,e)=>{RestorePlayed();f.Close();};done.Click+=(s,e)=>f.Close();
            f.Shown+=(s,e)=>{SendMessage(q.Handle,5377,IntPtr.Zero,"Question");SendMessage(a.Handle,5377,IntPtr.Zero,"Answer");};
            refresh();f.ShowDialog(this);
        }}finally{paused=false;}
    }
}
