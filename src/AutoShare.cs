using System.Drawing;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Pull {
    const string Service="https://pull-community-answers.dosanjhjagsharn872.chatgpt.site/api/v1";
    readonly CheckBox contribute=new CheckBox();
    readonly HashSet<string> sentVotes=new HashSet<string>();
    static readonly HttpClient reports=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){
        Timeout=TimeSpan.FromSeconds(10),MaxResponseContentBufferSize=4096
    };
    static string Hex(byte[] data){return BitConverter.ToString(data).Replace("-","").ToLowerInvariant();}
    static string QuestionId(string question){
        using(var sha=SHA256.Create())return Hex(sha.ComputeHash(Encoding.UTF8.GetBytes("pull-v1:"+ResultBook.Key(question))));
    }
    static string ReadSeed(){
        using(var reg=Registry.CurrentUser.CreateSubKey(storePath)){
            var data=reg.GetValue("VoteSeed") as byte[];
            if(data!=null)return Hex(ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser));
            var bytes=new byte[32];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
            reg.SetValue("VoteSeed",ProtectedData.Protect(bytes,null,DataProtectionScope.CurrentUser));
            return Hex(bytes);
        }
    }
    static string VoteBody(string seed,string q,string answer,int tier,bool joined=false){
        string id=QuestionId(q);
        var data=new Dictionary<string,object>{{"question",id},{"answer",answer},{"tier",tier},{"voter",Code(seed,id)}};
        if(joined)data.Add("player",PlayerKey(seed));
        return json.Serialize(data);
    }
    static bool AllowedWord(string answer){
        return Shareable(answer,72)&&Regex.IsMatch(answer,@"^[\p{L}\p{M}\p{N} .&'’#+,\-]+$")&&
            Regex.IsMatch(answer,@"\p{L}")&&!Regex.IsMatch(answer,@"sk-|ghp|github_pat|www\.|\d{6}|[a-z\d]{30}",RegexOptions.IgnoreCase)&&
            answer.Split(' ').Length<=8;
    }
    // A missing preference is different from a saved opt-out. Never turn the
    // screen reader back on behind someone's back after they disabled it.
    static bool DefaultSharing(object sharing,object reader){
        return (sharing==null||object.Equals(sharing,1))&&(reader==null||object.Equals(reader,1));
    }
    bool ReviewSharing(){
        using(var form=new Form{Text="Pull community",StartPosition=FormStartPosition.CenterParent,
            FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,
            BackColor=BackColor,ForeColor=ForeColor,Font=new Font("Segoe UI",15,GraphicsUnit.Pixel),
            ClientSize=new Size(492,305),TopMost=true,Icon=Icon}){
            var choice=new CheckBox{Text="Auto-contribute game results",Checked=true,ForeColor=mint,
                Font=new Font("Segoe UI Semibold",18,GraphicsUnit.Pixel),Bounds=new Rectangle(22,15,450,34)};
            var info=new Label{Bounds=new Rectangle(23,58,445,184),Text=
                "Pull reads the game monitor locally to detect played words. Matching answers and their tiers become public.\r\n\r\n"+
                "Each vote includes a question fingerprint and a random ID specific to that question. Screenshots, API keys and past history stay on this PC.\r\n\r\n"+
                "Your nickname and counts are public. Rename in Settings or leave in Stats. Uncheck to disable sharing."};
            var next=new Button{Text="Continue",DialogResult=DialogResult.OK,Bounds=new Rectangle(336,248,132,37),
                FlatStyle=FlatStyle.Flat,BackColor=mint,ForeColor=BackColor};
            form.Controls.AddRange(new Control[]{choice,info,next});
            form.AcceptButton=next;
            return form.ShowDialog(this)==DialogResult.OK&&choice.Checked;
        }
    }
    void RememberSharing(){
        try{using(var reg=Registry.CurrentUser.CreateSubKey(storePath))reg.SetValue("AutoContribute",contribute.Checked?1:0);}
        catch{status.Text="Could not save sharing preference.";}
    }
    void SetupSharing(){
        Place(contribute,"Auto-contribute",272,601,247,34);
        if(testing)return;
        object sharing,reader;
        try{using(var reg=Registry.CurrentUser.OpenSubKey(storePath)){
            sharing=reg==null?null:reg.GetValue("AutoContribute");
            reader=reg==null?null:reg.GetValue("FilterPlayed");
        }}catch{sharing=0;reader=0;}
        bool enabled=DefaultSharing(sharing,reader);
        bool reviewing=enabled&&sharing==null;
        if(reviewing){
            paused=true;
            Shown+=(s,e)=>{
                try{
                    bool selected=ReviewSharing();
                    if(selected)filter.Checked=true;
                    contribute.Checked=selected;
                    RememberSharing();
                }finally{reviewing=false;paused=false;}
            };
        }else if(enabled){
            filter.Checked=true;
            contribute.Checked=true;
        }
        contribute.CheckedChanged+=(s,e)=>{
            if(reviewing)return;
            if(contribute.Checked){
                if(MessageBox.Show(this,"Share new matching answers and tiers publicly? Pull reads the game monitor locally and sends a question fingerprint and random ID per question. No screenshots, API keys or past history are uploaded.","Pull community",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                    contribute.Checked=false;return;
                }
                filter.Checked=true;
            }
            priorHits.Clear();
            RememberSharing();
        };
        filter.CheckedChanged+=(s,e)=>{if(!filter.Checked)contribute.Checked=false;};
    }
    async void OfferVote(string answer,int tier){
        if(testing||!contribute.Checked||!watch||!filter.Checked||!boardScan||tier<0||tier>5||
           !AllowedWord(answer)||!Shareable(question,240))return;
        var saved=book.Lookup(question,answer);
        if(saved==null||saved.Manual||saved.Tier!=tier)return;
        string signature=QuestionId(question)+"|"+ResultBook.Key(answer);
        if(!sentVotes.Add(signature))return;
        try{
            string seed=ReadSeed(),original=question;
            string receipt=Receipt(seed,original,answer);
            await EnsureNickname();
            for(int attempt=0;attempt<3;attempt++){
                if(IsDisposed||!contribute.Checked||!watch)return;
                try{
                    string payload=VoteBody(seed,original,answer,tier,nickname!="");
                    using(var body=new StringContent(payload,Encoding.UTF8,"application/json"))
                    using(var reply=await reports.PostAsync(Service+"/vote",body)){
                        if(reply.IsSuccessStatusCode && (await reply.Content.ReadAsStringAsync()).Contains("\"accepted\":true")){
                            if(!IsDisposed)syncInfo.Text="Community vote saved";
                            RecordReceipt(receipt);
                            return;
                        }
                        if((int)reply.StatusCode==400)break;
                    }
                }catch(HttpRequestException){}catch(TaskCanceledException){}
                if(attempt<2)await Task.Delay(attempt==0?3000:15000);
            }
            if(!IsDisposed)syncInfo.Text="Vote kept locally";
        }catch{if(!IsDisposed)syncInfo.Text="Vote kept locally";}
    }
}
