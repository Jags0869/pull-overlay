using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public sealed class SharedRow {
    public string question {get;set;}
    public string answer {get;set;}
    public int tier {get;set;}
    public int votes {get;set;}
    public int total {get;set;}
}

partial class Pull {
    static readonly string sharedFile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PullOverlay","community.json");
    Dictionary<string,List<SharedRow>> community=new Dictionary<string,List<SharedRow>>();
    readonly Label syncInfo=new Label();
    bool syncing;
    static bool Shareable(string s,int limit){
        return !string.IsNullOrWhiteSpace(s)&&s.Length<=limit&&ResultBook.Key(s)!=""&&
            !Regex.IsMatch(s,@"[\p{C}<>@|`\\]|https?:|www\.|sk-[\w-]{8}|github_pat_|ghp_|\d{9}",RegexOptions.IgnoreCase);
    }
    static Dictionary<string,List<SharedRow>> DecodeCommunity(string text){
        var data=new JavaScriptSerializer{MaxJsonLength=8100000,RecursionLimit=8}.Deserialize<SharedRow[]>(text);
        if(data==null||data.Any(r=>r==null||!Shareable(r.question,240)||!Shareable(r.answer,100)||
            r.tier<0||r.tier>5||r.votes<1||r.total<r.votes||r.votes<=r.total/2))throw new InvalidDataException();
        return data.GroupBy(r=>ResultBook.Key(r.question)).ToDictionary(g=>g.Key,g=>g.OrderByDescending(r=>r.votes>=2)
            .ThenByDescending(r=>r.tier).ThenByDescending(r=>r.votes).ToList());
    }
    IEnumerable<SharedRow> Shared(string q){
        List<SharedRow> rows;
        return community.TryGetValue(ResultBook.Key(q),out rows)?rows:Enumerable.Empty<SharedRow>();
    }
    SharedRow PublicAnswer(string q,string a){
        return Shared(q).FirstOrDefault(r=>ResultBook.Key(r.answer)==ResultBook.Key(a));
    }
    Color AnswerColor(string answer){
        if(question==""||answer==null)return panel;
        if(book.Lookup(question,answer)!=null)return Color.FromArgb(24,61,75);
        return PublicAnswer(question,answer)!=null?Color.FromArgb(47,36,78):panel;
    }
    static async Task<string> DownloadCommunity(){
        using(var client=new HttpClient{Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=8000000}){
            client.DefaultRequestHeaders.UserAgent.ParseAdd("PullOverlay/"+AppVersion);

            return await client.GetStringAsync("https://raw.githubusercontent.com/Jags0869/pull-overlay/community/answers.json").ConfigureAwait(false);
        }
    }
    void IncludeCommunity(){
        foreach(var row in Shared(question).Take(30)){
            if(book.Lookup(question,row.answer)!=null)continue;
            int slot=Array.FindIndex(slots,l=>l.Tag!=null&&ResultBook.Key((string)l.Tag)==ResultBook.Key(row.answer));
            if(slot<0)PlacePick(row.answer,row.tier,Points[row.tier]);
            else if(slots[slot].Enabled)Put(slot,(string)slots[slot].Tag,row.tier);
        }
    }
    async Task SyncAnswers(){
        if(testing||syncing)return;
        syncing=true;
        syncInfo.Text="Syncing community…";
        try{
            var data=await Task.Run(async()=>{
                string text=await DownloadCommunity();
                var parsed=DecodeCommunity(text);
                try{
                    Directory.CreateDirectory(Path.GetDirectoryName(sharedFile));
                    var temp=sharedFile+"."+Guid.NewGuid().ToString("N");
                    File.WriteAllText(temp,text);
                    if(File.Exists(sharedFile))File.Replace(temp,sharedFile,null);else File.Move(temp,sharedFile);
                }catch(IOException){}catch(UnauthorizedAccessException){}
                return parsed;
            });
            if(IsDisposed)return;
            community=data;
            syncInfo.Text=community.Values.Sum(rows=>rows.Count)+" community answers";
            if(question!=""&&watch){IncludeCommunity();UpdateSummary();}
        }catch{if(!IsDisposed)syncInfo.Text="Offline · "+community.Values.Sum(rows=>rows.Count)+" cached";}
        finally{syncing=false;}
    }
    void StartCommunity(){
        if(testing)return;
        try{if(File.Exists(sharedFile))community=DecodeCommunity(File.ReadAllText(sharedFile));}catch{}
        var poll=new System.Windows.Forms.Timer{Interval=600000};
        poll.Tick+=async(s,e)=>await SyncAnswers();
        Shown+=async(s,e)=>{poll.Start();await SyncAnswers();};
        FormClosed+=(s,e)=>poll.Dispose();
    }
    static string Report(ResultRow[] rows){
        if(rows.Length<1||rows.Length>10)throw new ArgumentException("Select 1 to 10 saved results.");
        if(rows.Any(r=>!Shareable(r.Question,240)||!Shareable(r.Answer,100)))throw new ArgumentException("Check for private data, links, long text or unsupported characters.");
        return "```text\n"+string.Join("\n",rows.Select(r=>r.Question+" | "+r.Answer+" | "+TierNames[r.Tier]))+"\n```";
    }
    static void Contribute(Form owner,ResultRow[] rows){
        try{
            string report=Report(rows);
            string message="Copy these results and open GitHub? Paste into the issue description and submit to publish under your GitHub username. Public copies can persist. Only share real game results.\n\n"+report;
            if(MessageBox.Show(owner,message,"Review public contribution",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
            Clipboard.SetText(report);
            System.Diagnostics.Process.Start("https://github.com/Jags0869/pull-overlay/issues/new?title=%5BPull%5D%20Answer%20report");
        }catch(ArgumentException ex){MessageBox.Show(owner,ex.Message);}
        catch{MessageBox.Show(owner,"Could not copy and open GitHub. Check your clipboard and browser.");}
    }
}
