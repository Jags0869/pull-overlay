using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

public sealed class ResultRow {
    public string Question {get;set;}
    public string Answer {get;set;}
    public int Tier {get;set;}
    public bool Manual {get;set;}
}

// Local, per-user results only. No raw OCR frames, player names or model estimates.
sealed class ResultBook {
    readonly string path;
    readonly JavaScriptSerializer codec=new JavaScriptSerializer { MaxJsonLength=32000000 };
    List<ResultRow> rows=new List<ResultRow>();
    public bool Failed;
    public ResultBook(string file) {
        path=file;
        if(file==null||!File.Exists(file))return;
        try {
            var bytes=ProtectedData.Unprotect(File.ReadAllBytes(file),null,DataProtectionScope.CurrentUser);
            var data=codec.Deserialize<List<ResultRow>>(Encoding.UTF8.GetString(bytes));
            if(data==null||data.Any(r=>r==null||r.Tier<0||r.Tier>5||String.IsNullOrEmpty(r.Answer)||String.IsNullOrEmpty(r.Question)))throw new InvalidDataException();
            foreach(var r in data)r.Question=Pull.QuestionText(r.Question);
            rows=data.Where(r=>r.Question.Length>0).ToList();
        }catch{Failed=true;}
    }
    public static string Key(string input){
        return Regex.Replace(input.Normalize().ToLowerInvariant(),@"[^\p{L}\p{N}+#]+"," ").Trim();
    }
    public IEnumerable<ResultRow> All {get{return rows;}}
    public IEnumerable<ResultRow> For(string q){
        string k=Key(q);
        return rows.Where(r=>Key(r.Question)==k).OrderByDescending(r=>r.Tier);
    }
    public ResultRow Lookup(string q,string a){
        string k=Key(a);
        return For(q).FirstOrDefault(r=>Key(r.Answer)==k);
    }
    public bool Set(string q,string a,int tier,bool manual){
        q=Pull.QuestionText(q);
        if(Failed)throw new IOException("History unavailable");
        if(Key(q)==""||Key(a)==""||a.Length>100||q.Length>500||tier>5||tier< -1)return false;
        var old=Lookup(q,a);
        if(old!=null&&!manual&&(old.Manual||old.Tier==tier))return false;
        var next=rows.Where(r=>r!=old).ToList();
        if(tier>=0)next.Add(new ResultRow{Question=q.Trim(),Answer=a.Trim(),Tier=tier,Manual=manual});
        if(path!=null){
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytes=ProtectedData.Protect(Encoding.UTF8.GetBytes(codec.Serialize(next)),null,DataProtectionScope.CurrentUser);
            string temp=path+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllBytes(temp,bytes);
                if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        rows=next;
        return true;
    }
}
