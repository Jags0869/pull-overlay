using System;
using System.IO;
using System.Linq;

partial class Pull {
    void TestResults(){
        if(!NeedsName(null)||NeedsName("")||NeedsName("Existing")||ValidName("x")||ValidName("bad name")||
           !Enumerable.Range(0,256).Select(i=>RandomNick()).All(ValidName))throw new Exception("Nickname checks");
        if(!DefaultSharing(null,null)||!DefaultSharing(null,1)||!DefaultSharing(1,1)||
           DefaultSharing(null,0)||DefaultSharing(0,null)||DefaultSharing(0,1)||DefaultSharing(1,0)||
           DefaultSharing(0,0)||DefaultSharing("invalid",1))throw new Exception("Sharing default failed");
        string q="Name a country";
        ResetRound(q,false);
        PlacePick("Tuvalu",2,50);PlacePick("New Zealand",0,10);PlacePick("India",0,11);
        Observe(new[]{"Emma: Tuvalu Deep Cut 85","You: New Zealand","Indiana","Player: Belize Rare 60","Denmark 85"});
        Observe(new[]{"You: New Zealand","Indiana","Player: Belize Rare 60","Denmark 85"});
        if(book.Lookup(q,"Tuvalu").Tier!=4||book.Lookup(q,"Belize").Tier!=3||book.For(q).Count()!=2||
           !played.Contains("new zealand")||played.Contains("india"))throw new Exception("History matching");
        PlacePick("Belize",3,50);
        if(slots.Any(l=>l.Text=="Belize"))throw new Exception("Played result returned");
        SaveResult(q,"Tuvalu",5,true);
        SaveResult(q,"Tuvalu",0,false);
        ResetRound("Name a city",false);
        if(slots.Any(l=>l.Tag!=null))throw new Exception("Mixed questions");
        ResetRound("Name a country?",false);
        if(slots[29].Text!="Tuvalu"||markers[29].Text!="100"||!slots[29].Enabled)throw new Exception("Recall");
        var sample=new[]{
            new SharedRow{question=QuestionId(q),answer="Tuvalu",tier=1,votes=1,total=1},
            new SharedRow{question=QuestionId(q),answer="Fiji",tier=4,votes=3,total=4},
            new SharedRow{question=QuestionId("Name a planet"),answer="Mars",tier=0,votes=1,total=1}
        };
        community=DecodeCommunity(json.Serialize(sample));
        ResetRound(q,false);
        if(slots[29].Text!="Tuvalu"||markers[29].Text!="100"||slots.Count(l=>l.Text=="Fiji")!=1||
           slots.Any(l=>l.Text=="Mars")||book.Lookup(q,"Fiji")!=null)throw new Exception("Community merge");
        HidePlayed("Fiji");IncludeCommunity();
        if(slots.Any(l=>l.Text=="Fiji"))throw new Exception("Community play filter");
        ResetRound("Name a planet",false);
        if(!slots.Any(l=>l.Text=="Mars"))throw new Exception("Community lookup");
        string vote=VoteBody("private-seed",q,"Tuvalu",4);
        if(vote.Contains(q)||vote.Contains("private-seed")||!vote.Contains("Tuvalu")||vote!=VoteBody("private-seed",q,"Tuvalu",4)||AllowedWord("name@example.com"))throw new Exception("Contribution privacy");
        string receipt=Receipt("test",q,"Tuvalu");
        receipts.Add(receipt);
        receipts.Add(Receipt("test","NAME A COUNTRY?","tuvalu"));
        receipts.Add(Receipt("test",q,"Belize"));
        if(receipts.Count!=2||SubmittedQuestions().Length!=1)throw new Exception("Distinct contribution count");
        if(vote.Contains("player")||!VoteBody("private-seed",q,"Tuvalu",4,true).Contains("player"))throw new Exception("Profile privacy");
        using(var f=new Scores(this)){
            f.StartPosition=System.Windows.Forms.FormStartPosition.Manual;
            f.Location=new System.Drawing.Point(-20000,-20000);
            f.Show();f.Render(new Totals{questions=1,answers=2,leaders=new[]{new BoardEntry{place=1,name="Example",questions=1,answers=2}}});
            f.Update();
            using(var shot=new System.Drawing.Bitmap(f.Width,f.Height)){
                f.DrawToBitmap(shot,new System.Drawing.Rectangle(System.Drawing.Point.Empty,f.Size));shot.Save("work/stats.png");
            }
        }
        receipts.Clear();
        sample[0].total=2;
        try{DecodeCommunity(json.Serialize(sample));throw new Exception("Tie accepted");}catch(InvalidDataException){}
        community.Clear();
        string file=Path.GetFullPath("work/test-"+Guid.NewGuid().ToString("N")+".dat");
        try{
            var db=new ResultBook(file);
            for(int t=0;t<6;t++)db.Set(q,"test"+t,t,true);
            var loaded=new ResultBook(file);
            if(loaded.For(q).Count()!=6||loaded.Lookup(q,"test2").Tier!=2)throw new Exception("Persistence");
            loaded.Set(q,"test2",-1,true);
            if(new ResultBook(file).For(q).Count()!=5)throw new Exception("Forget");
        }finally{if(File.Exists(file))File.Delete(file);}
    }
}
