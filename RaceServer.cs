using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

public class RaceTeam {
    public string token {get;set;}
    public string name {get;set;}
    public string college {get;set;}
    public int size {get;set;}
    public int solved {get;set;}
    public int wrong {get;set;}
    public long lastSolved {get;set;}
    public long retryAt {get;set;}
}
public class RaceData {
    public string phase {get;set;}
    public int minutes {get;set;}
    public long start {get;set;}
    public long end {get;set;}
    public List<RaceTeam> teams {get;set;}
}
public class RaceQuestion {
    public string round, prompt, hint, image;
    public string[] answers;
    public RaceQuestion(string r,string p,string h,string img,params string[] a) {round=r;prompt=p;hint=h;image=img;answers=a;}
}
public class RaceServer {
    static string root, dataPath, admin;
    static RaceData game;
    static readonly object gate=new object();
    static readonly JavaScriptSerializer json=new JavaScriptSerializer(){MaxJsonLength=4194304};
    static readonly RaceQuestion[] questions={
      new RaceQuestion("Search Sprint","Which country has the only national flag that is not quadrilateral?","Enter the country name.",null,"Nepal"),
      new RaceQuestion("Search Sprint","What was the original name of the web search project that became Google?","One word.",null,"BackRub","Back Rub"),
      new RaceQuestion("Search Sprint","Which element has the chemical symbol W?","Enter the English element name.",null,"Tungsten","Wolfram"),
      new RaceQuestion("Search Sprint","In which year was the first public website launched at CERN?","Enter a four-digit year.",null,"1991"),
      new RaceQuestion("Search Sprint","What is the name of the Japanese art of repairing broken pottery with gold?","Enter the name of the technique.",null,"Kintsugi","Kintsukuroi"),
      new RaceQuestion("Image Detective","Identify the building shown in this photograph.","Enter its commonly used name.","/assets/clue-1.jpg","Lotus Temple","Bahai Lotus Temple","Baha'i House of Worship","Lotus Temple Delhi"),
      new RaceQuestion("Image Detective","Identify this famous performing arts building.","Enter its full name.","/assets/clue-2.jpg","Sydney Opera House","Opera House Sydney"),
      new RaceQuestion("Image Detective","What is the name of this monument?","Enter the name of the monument, not its city.","/assets/clue-3.jpg","Atomium","The Atomium"),
      new RaceQuestion("Digital Treasure Hunt","Find the search engine founded by Larry Page and Sergey Brin.","Remember the first letter of your answer for the final lock.",null,"Google"),
      new RaceQuestion("Digital Treasure Hunt","Which web browser did that company release in 2008?","Remember the first letter of the browser's short name.",null,"Chrome","Google Chrome"),
      new RaceQuestion("Digital Treasure Hunt","That browser has an offline game featuring a dinosaur. What dinosaur is it?","Remember the first letter of its name, not the word dinosaur.",null,"T-Rex","T rex","Tyrannosaurus Rex","Tyrannosaurus","Tyrannosaurus rex dinosaur"),
      new RaceQuestion("Digital Treasure Hunt","Open the final lock: combine the first letters of your previous three answers in order.","Use the short browser name and the dinosaur's species name.",null,"GCT")
    };
    static long Now(){return (long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;}
    static string Secret(int n) { var b=new byte[n]; using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b); return BitConverter.ToString(b).Replace("-","").ToLowerInvariant(); }
    static RaceData Fresh(){return new RaceData{phase="lobby",minutes=25,teams=new List<RaceTeam>()};}
    static void Save(){var tmp=dataPath+".tmp";File.WriteAllText(tmp,json.Serialize(game),Encoding.UTF8);if(File.Exists(dataPath))File.Replace(tmp,dataPath,null);else File.Move(tmp,dataPath);}
    static void Update(){if(game.phase=="running" && Now()>=game.end){game.phase="finished";Save();}}
    static string Norm(string val){return new string((val??"").Trim().ToLowerInvariant().Where(Char.IsLetterOrDigit).ToArray());}
    static string Get(Dictionary<string,object> d,string k){object v;return d.TryGetValue(k,out v)&&v!=null?Convert.ToString(v):"";}
    static string Header(Dictionary<string,string> d,string k){string v;return d.TryGetValue(k,out v)?v:"";}
    static string Clean(string v,int max){v=(v??"").Trim();v=new string(v.Where(c=>!Char.IsControl(c)).ToArray());return v.Length>max?v.Substring(0,max):v;}
    static RaceTeam FindTeam(string t){return String.IsNullOrEmpty(t)?null:game.teams.FirstOrDefault(x=>x.token==t);}
    static object[] Board(){return game.teams.OrderByDescending(x=>x.solved).ThenBy(x=>x.solved==0?long.MaxValue:x.lastSolved).ThenBy(x=>x.wrong).ThenBy(x=>x.name).Select((x,i)=>(object)new {rank=i+1,name=x.name,college=x.college,score=x.solved*10,solved=x.solved,wrong=x.wrong,elapsed=x.lastSolved==0?0:Math.Max(0,(x.lastSolved-game.start)/1000),complete=x.solved==questions.Length}).ToArray();}
    static object Snapshot(RaceTeam t){
      object q=null;
      if(t!=null && game.phase=="running" && t.solved<questions.Length){
        var x=questions[t.solved];q=new {index=t.solved,round=x.round,prompt=x.prompt,hint=x.hint,image=x.image};
      }
      return new {phase=game.phase,minutes=game.minutes,serverNow=Now(),start=game.start,end=game.end,total=questions.Length,teamCount=game.teams.Count,board=Board(),team=t==null?null:(object)new {name=t.name,college=t.college,solved=t.solved,wrong=t.wrong,score=t.solved*10,complete=t.solved==questions.Length,retryAt=t.retryAt},question=q};
    }
    static void Reply(Stream s,int status,string type,byte[] bytes){
      string label=status==200?"OK":status==400?"Bad Request":status==401?"Unauthorized":status==404?"Not Found":status==409?"Conflict":status==429?"Too Many Requests":"Server Error";
      byte[] head=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" "+label+"\r\nContent-Type: "+type+"\r\nContent-Length: "+bytes.Length+"\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\nConnection: close\r\n\r\n");s.Write(head,0,head.Length);s.Write(bytes,0,bytes.Length);
    }
    static void Json(Stream s,int status,object o){Reply(s,status,"application/json; charset=utf-8",Encoding.UTF8.GetBytes(json.Serialize(o)));}
    static void Error(Stream s,int status,string e){Json(s,status,new{error=e});}
    static string Line(Stream s){var b=new List<byte>();while(b.Count<16384){int c=s.ReadByte();if(c<0)break;if(c==10)break;if(c!=13)b.Add((byte)c);}return Encoding.ASCII.GetString(b.ToArray());}
    static void Handle(object obj){
      using(var client=(TcpClient)obj){client.ReceiveTimeout=5000;client.SendTimeout=5000;try{
      using(var s=client.GetStream()){HandleRequest(s);}
      }catch(Exception e){Console.Error.WriteLine("Request: "+e.Message);}}
    }
    static void HandleRequest(Stream s){
        string first=Line(s);if(first.Length==0)return;var req=first.Split(' ');if(req.Length<2)return;
        string method=req[0],path=req[1].Split('?')[0];
        var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);for(int i=0;i<100;i++){string l=Line(s);if(l.Length==0)break;int c=l.IndexOf(':');if(c>0)headers[l.Substring(0,c)]=l.Substring(c+1).Trim();}
        int len=0;int.TryParse(Header(headers,"Content-Length"),out len);if(len<0||len>65536){Error(s,400,"Request too large.");return;}
        byte[] body=new byte[len];int pos=0;while(pos<len){int n=s.Read(body,pos,len-pos);if(n<=0)return;pos+=n;}
        if(!path.StartsWith("/api/")){
          if(method!="GET"){Error(s,404,"Not found.");return;}
          string file=null,type=null;
          if(path=="/"||path=="/index.html"){file="index.html";type="text/html; charset=utf-8";}
          else if(path=="/style.css"){file="style.css";type="text/css; charset=utf-8";}
          else if(path=="/app.js"){file="app.js";type="text/javascript; charset=utf-8";}
          else if(path=="/credits.html"){file="credits.html";type="text/html; charset=utf-8";}
          else if(path=="/assets/clue-1.jpg"||path=="/assets/clue-2.jpg"||path=="/assets/clue-3.jpg"){file=path.Substring(1);type="image/jpeg";}
          if(file==null){Error(s,404,"Not found.");return;}
          Reply(s,200,type,File.ReadAllBytes(Path.Combine(root,file)));return;
        }
        lock(gate){
          Update();
          var t=FindTeam(Header(headers,"X-Team-Token"));
          if(path=="/api/state"&&method=="GET"){Json(s,200,Snapshot(t));return;}
          if(method!="POST"){Error(s,404,"Not found.");return;}
          Dictionary<string,object> d;
          try{d=len==0?new Dictionary<string,object>():json.Deserialize<Dictionary<string,object>>(Encoding.UTF8.GetString(body));}catch{Error(s,400,"Invalid data.");return;}
          if(d==null){Error(s,400,"Invalid data.");return;}
          if(path=="/api/register"){
            if(game.phase!="lobby"){Error(s,409,"Registration is closed.");return;}
            if(game.teams.Count>=500){Error(s,409,"Event is full.");return;}
            string name=Clean(Get(d,"name"),36),college=Clean(Get(d,"college"),48);int size;
            if(name.Length<2||college.Length<2||!int.TryParse(Get(d,"size"),out size)||size<1||size>2){Error(s,400,"Enter a team name, college and team size.");return;}
            if(game.teams.Any(x=>String.Equals(x.name,name,StringComparison.OrdinalIgnoreCase))){Error(s,409,"Choose a unique team name.");return;}
            t=new RaceTeam{token=Secret(24),name=name,college=college,size=size};game.teams.Add(t);Save();Json(s,200,new{token=t.token,state=Snapshot(t)});return;
          }
          if(path=="/api/answer"){
            if(t==null){Error(s,401,"Register or reconnect to your team.");return;}
            if(game.phase!="running"||t.solved>=questions.Length){Error(s,409,"The race is not active.");return;}
            int index;if(!int.TryParse(Get(d,"index"),out index)||index!=t.solved){Error(s,409,"Question already changed. Refreshing.");return;}
            if(Now()<t.retryAt){Error(s,429,"Wait three seconds before trying again.");return;}
            string ans=Norm(Clean(Get(d,"answer"),160));if(ans.Length==0){Error(s,400,"Enter an answer.");return;}
            bool correct=questions[t.solved].answers.Any(x=>Norm(x)==ans);
            if(correct){t.solved++;t.lastSolved=Now();t.retryAt=0;}else{t.wrong++;t.retryAt=Now()+3000;}
            Save();Json(s,200,new{correct=correct,state=Snapshot(t)});return;
          }
          if(path.StartsWith("/api/admin/")){
            if(Header(headers,"X-Admin-Key")!=admin){Error(s,401,"Incorrect organizer key.");return;}
            if(path=="/api/admin/check"){Json(s,200,Snapshot(null));return;}
            if(path=="/api/admin/start"){
              int m;if(game.phase!="lobby"||!int.TryParse(Get(d,"minutes"),out m)||m<5||m>60||game.teams.Count==0){Error(s,409,"Register at least one team and set 5 to 60 minutes.");return;}
              game.minutes=m;game.start=Now();game.end=game.start+m*60000L;game.phase="running";Save();Json(s,200,Snapshot(null));return;
            }
            if(path=="/api/admin/end"){
              if(game.phase!="running"){Error(s,409,"Race is not running.");return;}
              game.end=Now();game.phase="finished";Save();Json(s,200,Snapshot(null));return;
            }
            if(path=="/api/admin/reset"){
              if(Get(d,"confirm")!="RESET"){Error(s,400,"Confirmation required.");return;}
              game=Fresh();Save();Json(s,200,Snapshot(null));return;
            }
          }
          Error(s,404,"Not found.");
        }
    }
    class TestStream:Stream{
      MemoryStream input,output=new MemoryStream();
      public TestStream(byte[] req){input=new MemoryStream(req);}
      public byte[] Result(){return output.ToArray();}
      public override bool CanRead{get{return true;}}
      public override bool CanWrite{get{return true;}}
      public override bool CanSeek{get{return false;}}
      public override long Length{get{return input.Length;}}
      public override long Position{get{return input.Position;}set{throw new NotSupportedException();}}
      public override int Read(byte[] b,int o,int c){return input.Read(b,o,c);}
      public override int ReadByte(){return input.ReadByte();}
      public override void Write(byte[] b,int o,int c){output.Write(b,o,c);}
      public override void Flush(){}
      public override long Seek(long p,SeekOrigin o){throw new NotSupportedException();}
      public override void SetLength(long p){throw new NotSupportedException();}
    }
    static Dictionary<string,object> TestCall(string method,string path,object data,string token,string key,int status){
      var body=data==null?"":json.Serialize(data);
      var req=method+" "+path+" HTTP/1.1\r\nHost: localhost\r\nX-Team-Token: "+token+"\r\nX-Admin-Key: "+key+"\r\nContent-Length: "+Encoding.UTF8.GetByteCount(body)+"\r\n\r\n"+body;
      var stream=new TestStream(Encoding.UTF8.GetBytes(req));HandleRequest(stream);
      string res=Encoding.UTF8.GetString(stream.Result());
      if(!res.StartsWith("HTTP/1.1 "+status+" "))throw new Exception("Expected "+status+" from "+path+"; got "+res.Substring(0,Math.Min(res.Length,400)));
      var content=res.Substring(res.IndexOf("\r\n\r\n")+4);
      if(!path.StartsWith("/api/"))return null;
      return json.Deserialize<Dictionary<string,object>>(content);
    }
    public static void SelfTest(string dir){
      root=dir;dataPath=Path.Combine(dir,"qa-"+Secret(5)+".json");game=Fresh();admin=Secret(12);
      try{
        TestCall("GET","/",null,"","",200);TestCall("GET","/style.css",null,"","",200);TestCall("GET","/app.js",null,"","",200);
        for(int i=1;i<=3;i++)TestCall("GET","/assets/clue-"+i+".jpg",null,"","",200);
        TestCall("GET","/RaceServer.cs",null,"","",404);
        TestCall("POST","/api/admin/start",new{minutes=25},"","bad",401);
        string a=Get(TestCall("POST","/api/register",new{name="QA Alpha",college="Test College",size=2},"","",200),"token");
        string b=Get(TestCall("POST","/api/register",new{name="QA Beta",college="Test College",size=1},"","",200),"token");
        TestCall("POST","/api/register",new{name="QA Alpha",college="Test College",size=1},"","",409);
        TestCall("POST","/api/admin/start",new{minutes=25},"",admin,200);
        TestCall("POST","/api/register",new{name="Late team",college="Test College",size=1},"","",409);
        var bad=TestCall("POST","/api/answer",new{index=0,answer="wrong"},a,"",200);
        if((bool)bad["correct"]||FindTeam(a).wrong!=1)throw new Exception("Wrong answer handling failed");
        TestCall("POST","/api/answer",new{index=0,answer="Nepal"},a,"",429);
        FindTeam(a).retryAt=0;
        for(int i=0;i<questions.Length;i++){
          var result=TestCall("POST","/api/answer",new{index=i,answer=questions[i].answers[0]},a,"",200);
          if(!(bool)result["correct"]||FindTeam(a).solved!=i+1)throw new Exception("Wrong question progress");
          TestCall("POST","/api/answer",new{index=i,answer=questions[i].answers[0]},a,"",409);
        }
        if(FindTeam(a).solved!=12||FindTeam(b).solved!=0)throw new Exception("Score isolation failed");
        TestCall("GET","/api/state",null,b,"",200);
        TestCall("POST","/api/admin/end",new{},"",admin,200);
        TestCall("POST","/api/answer",new{index=0,answer="Nepal"},b,"",409);
        TestCall("POST","/api/admin/reset",new{confirm="RESET"},"",admin,200);
        if(game.phase!="lobby"||game.teams.Count!=0)throw new Exception("Reset failed");
        Console.WriteLine("PASS: page and photo delivery; answer-key protection; organizer authorization; team registration and duplicate rejection; start; registration lock; wrong-answer cooldown; all 12 sequential answers; replay rejection; team score isolation; finish; reset.");
      }finally{if(File.Exists(dataPath))File.Delete(dataPath);if(File.Exists(dataPath+".tmp"))File.Delete(dataPath+".tmp");}
    }
    public static void Run(string dir,int port,bool localOnly){
      root=dir;dataPath=Path.Combine(dir,"race-data.json");
      game=File.Exists(dataPath)?json.Deserialize<RaceData>(File.ReadAllText(dataPath)):Fresh();
      admin=Secret(12);
      var server=new TcpListener(localOnly?IPAddress.Loopback:IPAddress.Any,port);
      server.Start(128);
      Console.WriteLine("\nTHE GOOGLE RACE is running\nHost: http://localhost:"+port+"\nOrganizer key: "+admin+"\nKeep the key private. Keep this window open.");
      if(!localOnly){foreach(var ip in Dns.GetHostAddresses(Dns.GetHostName()).Where(x=>x.AddressFamily==AddressFamily.InterNetwork&&!IPAddress.IsLoopback(x)))Console.WriteLine("Participant link (same Wi-Fi): http://"+ip+":"+port);}
      while(true){var client=server.AcceptTcpClient();ThreadPool.QueueUserWorkItem(Handle,client);}
    }
}
