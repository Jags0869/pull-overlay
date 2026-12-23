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
    static string VoteBody(string seed,string q,string answer,int tier){
        string id=QuestionId(q);
        using(var mac=new HMACSHA256(Encoding.ASCII.GetBytes(seed))){
            string voter=Hex(mac.ComputeHash(Encoding.ASCII.GetBytes(id)));
            return json.Serialize(new {question=id,answer=answer,tier=tier,voter=voter});
        }
    }
    static bool AllowedWord(string answer){
        return Shareable(answer,72)&&Regex.IsMatch(answer,@"^[\p{L}\p{M}\p{N} .&'’#+,\-]+$")&&
            Regex.IsMatch(answer,@"\p{L}")&&!Regex.IsMatch(answer,@"sk-|ghp|github_pat|www\.|\d{6}|[a-z\d]{30}",RegexOptions.IgnoreCase)&&
            answer.Split(' ').Length<=8;
    }
    void SetupSharing(){
        Place(contribute,"Auto-contribute",272,601,247,34);
        if(testing)return;
        try{using(var reg=Registry.CurrentUser.OpenSubKey(storePath))
            contribute.Checked=filter.Checked&&reg!=null&&object.Equals(reg.GetValue("AutoContribute"),1);
        }catch{}
        contribute.CheckedChanged+=(s,e)=>{
            if(contribute.Checked){
                if(MessageBox.Show(this,"Automatically share new screen results? Matching answers and tiers are public. Pull sends a question fingerprint and a random ID per question. It never uploads screenshots, API keys or past history. You can turn this off anytime.","Pull community",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes){
                    contribute.Checked=false;return;
                }
                filter.Checked=true;
            }
            priorHits.Clear();
            try{using(var reg=Registry.CurrentUser.CreateSubKey(storePath))reg.SetValue("AutoContribute",contribute.Checked?1:0);}
            catch{status.Text="Could not save sharing preference.";}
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
            string payload=VoteBody(ReadSeed(),question,answer,tier);
            for(int attempt=0;attempt<3;attempt++){
                if(IsDisposed||!contribute.Checked||!watch)return;
                try{
                    using(var body=new StringContent(payload,Encoding.UTF8,"application/json"))
                    using(var reply=await reports.PostAsync(Service+"/vote",body)){
                        if(reply.IsSuccessStatusCode && (await reply.Content.ReadAsStringAsync()).Contains("\"accepted\":true")){
                            if(!IsDisposed)syncInfo.Text="Community vote saved";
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
