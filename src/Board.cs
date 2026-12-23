using System;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Media.Ocr;

partial class Pull {
    static readonly Regex speaker=new Regex(@"^(?:[\w@.\-]{1,25}(?:\s*[:>]\s*|\s+(?:played|guessed|said)\s+))",RegexOptions.IgnoreCase);
    const string tierWords=@"one\s+in\s+a\s+krillion|too\s+clever|schooler|deep\s+cut|plankton|rare";
    const string values=@"100|85|60|30|15|10";
    const string sep=@"[\s|:·•,\-–—]+";
    static readonly Regex endTier=new Regex(@"^(?<answer>.+?)"+sep+@"(?<tier>"+tierWords+@")(?:"+sep+@"\+?(?<score>"+values+@")(?:\s*(?:pts?|points?))?)?$",RegexOptions.IgnoreCase);
    static readonly Regex startTier=new Regex(@"^(?<tier>"+tierWords+@")"+sep+@"(?<answer>.+?)$",RegexOptions.IgnoreCase);
    static readonly Regex endScore=new Regex(@"^(?<answer>.+?)"+sep+@"\+?(?<score>"+values+@")\s*(?:pts?|points?)?$",RegexOptions.IgnoreCase);

    static int FindTier(string s){
        return Array.FindIndex(TierNames,t=>ResultBook.Key(t)==ResultBook.Key(s));
    }
    static bool ParseRow(string raw,HashSet<string> known,out string answer,out int tier){
        answer="";tier=-1;
        if(raw.Length>160)return false;
        var text=Regex.Replace(raw.Trim(),@"\s+"," ").Trim(' ','"','“','”');
        bool player=speaker.IsMatch(text)&&!TierNames.Any(t=>text.StartsWith(t+":",StringComparison.OrdinalIgnoreCase));
        if(player)text=speaker.Replace(text,"",1);
        if(known.Contains(ResultBook.Key(text))){answer=text;return true;}
        var m=endTier.Match(text);
        if(!m.Success)m=startTier.Match(text);
        if(!m.Success)m=endScore.Match(text);
        if(!m.Success){
            if(!player)return false;
            answer=text;
        }else{
            answer=m.Groups["answer"].Value.Trim(' ','"','“','”');
            string name=m.Groups["tier"].Value;
            string score=m.Groups["score"].Value;
            if(name!="")tier=FindTier(name);
            if(score!=""){
                int index=Array.IndexOf(Points,int.Parse(score));
                if(tier>=0&&index!=tier)return false;
                if(name!=""||player||Regex.IsMatch(text,@"(points?|pts?)$",RegexOptions.IgnoreCase))tier=index;
            }
            if(!known.Contains(ResultBook.Key(answer))&&!player&&(name==""||(score==""&&tier!=4&&tier!=5&&tier!=1)))return false;
        }
        return answer.Length>0&&answer.Length<=70&&answer.Split(' ').Length<=8&&
            Regex.IsMatch(answer,@"^[\p{L}\p{N} .&'’#+,\-]+$")&&FindTier(answer)<0;
    }
    void Observe(IEnumerable<string> lines){
        var known=new HashSet<string>(slots.Where(l=>l.Tag!=null).Select(l=>ResultBook.Key((string)l.Tag)));
        var hits=new HashSet<string>();
        foreach(var line in lines){
            string a;int t;
            if(!ParseRow(line,known,out a,out t))continue;
            string key=ResultBook.Key(a);
            if(key==""||key==ResultBook.Key(question)||ignored.Contains(key))continue;
            int slot=Array.FindIndex(slots,l=>l.Tag!=null&&ResultBook.Key((string)l.Tag)==key);
            if(slot>=0)a=(string)slots[slot].Tag;
            string signature=key+"|"+t;
            if(!hits.Add(signature))continue;
            // Plain words and new results must persist across two frames.
            if(!priorHits.Contains(signature)&&(t<0||slot<0))continue;
            if(t>=0)SaveResult(question,a,t,false);
            if(t>=0&&slot>=0&&priorHits.Contains(signature))OfferVote(a,t);
            HidePlayed(a);
        }
        priorHits=hits;
    }
    static IEnumerable<string> Rows(OcrResult screen){
        var pieces=screen.Lines.Where(l=>l.Words.Count>0).Select(l=>new{
            Text=l.Text,Left=l.Words.First().BoundingRect.Left,Right=l.Words.Last().BoundingRect.Right,
            Y=l.Words.First().BoundingRect.Y+l.Words.First().BoundingRect.Height/2,
            H=l.Words.First().BoundingRect.Height}).OrderBy(l=>l.Left).ToArray();
        foreach(var part in pieces){
            yield return part.Text;
            var right=pieces.FirstOrDefault(p=>p.Left>part.Right&&p.Left-part.Right<part.H*10&&Math.Abs(p.Y-part.Y)<part.H*.55);
            if(right!=null&&(FindTier(right.Text)>=0||FindTier(part.Text)>=0||Regex.IsMatch(right.Text,@"^\+?\d+\s*pts?$",RegexOptions.IgnoreCase)))
                {
                yield return part.Text+" "+right.Text;
                var pts=pieces.FirstOrDefault(p=>p.Left>right.Right&&p.Left-right.Right<part.H*6&&Math.Abs(p.Y-part.Y)<part.H*.55);
                if(pts!=null&&FindTier(right.Text)>=0&&Regex.IsMatch(pts.Text,@"^\+?\d+(?:\s*pts?)?$"))
                    yield return part.Text+" "+right.Text+" "+pts.Text;
            }
        }
    }
    static void Mask(Graphics g,Rectangle monitor,Rectangle rect){
        if(rect.IsEmpty)return;
        rect.Inflate(5,5);rect.Offset(-monitor.Left,-monitor.Top);
        g.FillRectangle(Brushes.Black,rect);
    }
    async Task ScanBoard(){
        if(testing||readingBoard||!watch||!filter.Checked||paused||settingsOpen||!Visible||!Enabled||question=="")return;
        int id=round;readingBoard=true;
        try{
            var monitor=area.IsEmpty?Screen.FromControl(this).Bounds:Screen.FromRectangle(area).Bounds;
            using(var frame=new Bitmap(monitor.Width,monitor.Height)){
                using(var g=Graphics.FromImage(frame)){
                    g.CopyFromScreen(monitor.Location,Point.Empty,monitor.Size);
                    Mask(g,monitor,Bounds);Mask(g,monitor,area);
                }
                if(boardScan){
                    if(!monitor.Contains(area))return;
                    using(var q=new Bitmap(area.Width,area.Height)){
                        using(var g=Graphics.FromImage(q))g.CopyFromScreen(area.Location,Point.Empty,area.Size);
                        if(!Same(Clean(await Read(q)),Clean(question)))return;
                    }
                }
                double scale=Math.Min(1,Math.Min(2560,(int)OcrEngine.MaxImageDimension)/(double)Math.Max(frame.Width,frame.Height));
                using(var small=scale<1?new Bitmap(frame,(int)(frame.Width*scale),(int)(frame.Height*scale)):null){
                    var result=await Task.Run(()=>Recognize(small??frame));
                    if(id==round&&watch&&filter.Checked&&!paused&&!settingsOpen&&Visible&&!IsDisposed)Observe(Rows(result));
                }
            }
        }catch{if(!IsDisposed)status.Text="Screen read failed. Check the game monitor.";}
        finally{readingBoard=false;}
    }
}
