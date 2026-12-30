using Godot;
using AfricaSim;
using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Globalization;
using System.Text.Json;
using System.IO.Compression;
using System.Text;
using GFile=Godot.FileAccess;

public partial class Main : Control
{
    const int W=1600,H=900,X=1150;
    Campaign sim;
    string json;
    City city,home;
    Link link;
    readonly Dictionary<string,City> cities=new();
    List<City> starts;
    string page="title",panel="",modal="",confirmTitle="",confirmText="",focus="",query="",company="Meridian Railway",difficulty="Standard",draftName="",notice="",hint="";
    bool af=true, sound=true, musicOn=true, showTraffic=true, labels=true, autoSave=true;
    int row,modalRow,modalTab,detail,guide,rate=0,previousRate=1,scenarioSeed=2020;
    double clock,frac,notifyTime;
    float toastUntil;
    readonly double[] speeds={0,.32,2,12,60,240};
    readonly string[] speedNames={"Paused","1×","6×","36×","180×","720×"};
    bool freeze => page!="play" || modal!="" || sim.Ended || focus!="";
    Action confirmed;
    Vector2 pointer,pressed,last;
    bool dragging,dragged;
    double refresh;
    record Target(Rect2 Box,Action Do,string Hint);
    readonly List<Target> targets=new();
    Texture2D coast,land,earth,logo,satellite;
    bool satelliteOn;
    Font sans,bold,mono,serif;
    // Keep all slots, atomic replacements, backups and preferences together
    // next to the installed executable, regardless of the working directory.
    static string InstallDirectory=>OS.HasFeature("editor")
        ?Path.GetFullPath(Path.Combine(ProjectSettings.GlobalizePath("res://"),"..","play"))
        :Path.GetDirectoryName(Path.GetFullPath(OS.GetExecutablePath()));
    string saveRoot;
    public override void _Ready()
    {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        GetTree().AutoAcceptQuit=false;
        sans=Sys("Segoe UI",400);bold=Sys("Segoe UI",700);mono=Sys("Consolas",700);serif=Sys("Georgia",700);
        coast=GD.Load<Texture2D>("res://art/coast.png"); land=GD.Load<Texture2D>("res://art/lands.png");
        logo=GD.Load<Texture2D>("res://art/train.svg");earth=GD.Load<Texture2D>("res://art/earth.jpg");
        satellite=GD.Load<Texture2D>("res://art/satellite.jpg");
        saveRoot=Path.Combine(InstallDirectory,"Saves");
        json=GFile.GetFileAsString("res://data/world.json");
        LoadGeography();
        seaPlanner=new SeaPlanner(json);
        Campaign.CheckCoast=seaPlanner.NearCoast;
        Preferences(false);
        InitSound();
        InitAudit();
    }
    static SystemFont Sys(string name,int weight)=>new(){FontNames=new[]{name,"Segoe UI"},FontWeight=weight,MultichannelSignedDistanceField=false};
    public override void _Notification(int what)
    {
        if(what==NotificationWMCloseRequest)QuitGame();
        if(what==NotificationWMWindowFocusOut&&page=="play"&&!auditing)rate=0;
    }
    public override void _Process(double d)
    {
        clock+=d;
        pointer=GetLocalMousePosition();
        if(page=="play" && !freeze)
        {
            if(view==null)
            {
                float f=(float)d*600;
                if(Input.IsKeyPressed(Key.Left))pan.X+=f;
                if(Input.IsKeyPressed(Key.Right))pan.X-=f;
                if(Input.IsKeyPressed(Key.Up))pan.Y+=f;
                if(Input.IsKeyPressed(Key.Down))pan.Y-=f;
                ClampPan();
            }
            if(rate!=0)
            {
                frac+=Math.Min(.1,d)*(SlowRail?1.0/240:speeds[rate]);
                int days=(int)frac;
                if(days>0){
                    frac-=days;
                    int month=sim.Date.Month;
                    int year=sim.Date.Year;
                    var news=sim.News.FirstOrDefault();
                    sim.Advance(days);
                    CheckRouteChanges();
                    if(month!=sim.Date.Month && autoSave && !auditing && (rate<4||year!=sim.Date.Year)&&clock-notifyTime>25){SaveGame(0,false);notifyTime=clock;}
                    if(sim.Ended){rate=0;Open("result");}
                    else if(sim.News.FirstOrDefault()!=news && sim.News.Count>0)Toast(sim.News[0].Title);
                }
            }
        }
        if(journey!=null){
            journey.Speed=freeze||rate==0?0:rate;
            if(link.Mode=="Rail"){
                var t=CurrentTrain(link);
                var reading=t==null?null:sim.TrainState(t.Id,frac);
                bool held=link.HeldBlocks.Count>0;
                journey.SetSignal(reading?.Aspect??(held?"Red":"Green"),reading==null?(held?0:double.PositiveInfinity):reading.DistanceKm*1000,reading!=null&&reading.SpeedKph==0);
            }
        }
        TickAudio();
        if(auditing)AuditStep();
        if(district!=null)district.Paused=freeze||rate==0;
        if(page=="play" && view==null)RefreshMapLayer();
        if(auditing||view!=null||(!freeze&&rate>0)||clock>=refresh){
            refresh=clock+.17;QueueRedraw();
        }
    }
    void Start(string selected)
    {
        try {
            sim=Campaign.New(json,selected,scenarioSeed,company.Trim().Length==0?"Meridian Railway":company.Trim(),difficulty,af);
            EnterGame(); PanTo(city,28);
            Toast("Select a route or open Build to expand. Space starts the clock.");
            Chime(2);
        } catch(Exception ex){Problem(ex);}
    }
    void EnterGame()
    {
        Leave3D();
        dispatchClock=false;trackedTrain=-1;
        page="play";modal="";focus="";rate=0;previousRate=1;frac=0;detail=0;row=0;query="";toastUntil=0;
        Reindex();city=cities[sim.Home];link=null;panel="Home";ResetDraft();ResetFilters();
        PanTo(city,25); if(sim.Ended)Open("result");
    }
    void Reindex(){cities.Clear();foreach(var c in sim.Cities)cities[c.Name]=c;PrepareRoutes();}
    void Problem(Exception ex){GD.PushError(ex.ToString());Toast("Could not complete that action. "+ex.Message);}
    void Toast(string t){notice=t;toastUntil=(float)clock+5;}
    void SetSpeed(int v){rate=Math.Clamp(v,0,5);if(rate>0)previousRate=rate;}
    void Pause()=>SetSpeed(rate==0?previousRate:0);
    void Panel(string name){if(view!=null)Leave3D();panel=name;modal="";focus="";row=0;detail=0;query="";if(name!="Build")ResetDraft();}
    void Open(string name){modal=name;modalRow=0;modalTab=0;focus="";query="";confirmed=null;}
    void Close(){modal="";focus="";query="";confirmed=null;}
    void Back(){
        if(focus!=""){focus="";return;}
        if(modal!=""){Close();return;}
        if(page!="play"){page="title";return;}
        if(view!=null){Leave3D();return;}
        if(panel!=""){Panel("");return;}
        Open("pause");
    }
    void MainMenu(){
        if(sim!=null&&autoSave&&!auditing && !SaveGame(0,false))return;
        Leave3D();Close();page="title";sim=null;rate=0;toastUntil=0;
    }
    void QuitGame(){
        if(sim!=null&&autoSave&&!auditing&&!SaveGame(0,false)){autoSave=false;Toast("Autosave failed. Save manually or close again to exit.");return;}
        GetTree().Quit();
    }
    string Slot(int i)=>Path.Combine(saveRoot,"campaign-"+i+".abr");
    string SlotName(int i)=>i==0?"Autosave":i==1?"Quick save":"Save "+i;
    readonly Dictionary<int,string> summaries=new();
    string Summary(int i)
    {
        if(summaries.TryGetValue(i,out string text))return text;
        try{
            if(!File.Exists(Slot(i)))return summaries[i]="";
            using var f=File.OpenRead(Slot(i));using var reader=new BinaryReader(f);
            if(reader.ReadInt32() is not (20202220 or 20202221))throw new InvalidDataException();
            return summaries[i]=reader.ReadString();
        }catch{return summaries[i]="Unreadable save • try backup";}
    }
    bool SaveGame(int i,bool feedback=true){
        try {
            var slot=Slot(i);Directory.CreateDirectory(saveRoot);
            string info=$"{sim.Company}   /   {sim.Home}   /   {sim.Date:dd MMM yyyy}   /   {Money(sim.Cash)}";
            using(var f=File.Create(slot+".tmp")){
                using var writer=new BinaryWriter(f,Encoding.UTF8,true);
                writer.Write(20202221);writer.Write(info);writer.Write(frac);writer.Flush();
                using var gz=new GZipStream(f,CompressionLevel.Fastest,true);
                gz.Write(Encoding.UTF8.GetBytes(sim.Save()));
            }
            if(File.Exists(slot))File.Replace(slot+".tmp",slot,slot+".bak");
            else File.Move(slot+".tmp",slot);
            summaries[i]=info;
            if(feedback)Toast("Saved • "+info);
            return true;
        }catch(Exception ex){Problem(ex);return false;}
    }
    double restoredFraction;
    Campaign ReadSave(string file){
        using var f=File.OpenRead(file);using var reader=new BinaryReader(f);
        int version=reader.ReadInt32();
        if(version is not (20202220 or 20202221))throw new InvalidDataException("Unknown save version.");
        reader.ReadString();restoredFraction=version==20202221?reader.ReadDouble():0;
        if(!double.IsFinite(restoredFraction)||restoredFraction<0||restoredFraction>=1)throw new InvalidDataException("Invalid clock.");
        using var gz=new GZipStream(f,CompressionMode.Decompress);using var data=new StreamReader(gz);
        return Campaign.Load(data.ReadToEnd());
    }
    void LoadGame(int i,bool backup=false){
        try{
            var slot=Slot(i);var game=ReadSave(slot+(backup?".bak":""));
            sim=game;EnterGame();frac=restoredFraction;Toast(backup?"Restored earlier save":"Campaign loaded • Space to resume");
        }catch(Exception ex){Problem(ex);}
    }
    int Latest()=>Enumerable.Range(0,7).Where(i=>Summary(i)!="").OrderByDescending(i=>File.GetLastWriteTimeUtc(Slot(i))).DefaultIfEmpty(-1).First();
    void Preferences(bool save){
        try{
            string path=Path.Combine(saveRoot,"preferences.txt");
            if(save){Directory.CreateDirectory(saveRoot);File.WriteAllLines(path,new[]{sound,musicOn,showTraffic,labels,autoSave}.Select(v=>v.ToString()));}
            else if(File.Exists(path)){var p=File.ReadAllLines(path).Select(bool.Parse).ToArray();if(p.Length==5){sound=p[0];musicOn=p[1];showTraffic=p[2];labels=p[3];autoSave=p[4];}}
        }catch(Exception e){GD.Print(e.Message);}
    }
    void Confirm(string head,string text,Action ok){
        Open("confirm");confirmTitle=head;confirmText=text;confirmed=ok;
    }
    void Order(string head,Func<bool,Quote> request,Action<Quote> then=null){
        var q=request(false);if(!q.Ok){Toast(q.Message);Chime(-1);return;}
        Confirm(head,q.Message+"\n\n"+(q.Cost==0?"":$"Amount    {Money(q.Cost)}     ")+(q.Days>0?$"Delivery    {q.Days:N0} days":""),()=>{
            var done=request(true);Toast(done.Message);if(done.Ok){Chime(2);then?.Invoke(done);}else Chime(-1);
        });
    }
    void OnKey(InputEventKey e){
        var k=e.Keycode;
        if(ShapeKey(e))return;
        if(k==Key.Escape){Back();return;}
        if(focus!=""){
            string s=focus=="company"?company:focus=="draft"?draftName:query;
            if(k==Key.Enter||k==Key.KpEnter){focus="";return;}
            if(k==Key.Backspace)s=s.Length>0?s[..^1]:"";
            else if(e.Unicode>=32&&e.Unicode<65535&&s.Length<28)s+=(char)e.Unicode;
            if(focus=="company")company=s;else if(focus=="draft")draftName=s;else{query=s;modalRow=row=0;}
            return;
        }
        if(e.Echo)return;
        if(k==Key.F11){Fullscreen();return;}
        if(modal!=""){if(k==Key.Enter&&confirmed!=null){var run=confirmed;Close();run();}return;}
        if(page!="play")return;
        if(k==Key.Space)Pause();
        if(k>=Key.Key1&&k<=Key.Key5)SetSpeed((int)k-(int)Key.Key1+1);
        if(k==Key.F5)SaveGame(1);
        if(k==Key.F9&&Summary(1)!="")Confirm("Load quick save?","Current unsaved changes will be lost.",()=>LoadGame(1));
        if(k==Key.F1)Open("guide");
        if(district!=null){if(k==Key.V)district.Overhead=!district.Overhead;return;}
        if(k==Key.S){
            var rail=link?.Mode=="Rail"?link:sim.Links.FirstOrDefault(l=>l.Owned&&l.Mode=="Rail");
            if(rail!=null)InspectDispatch(rail);else Toast("Select a railway to inspect its signals.");
            return;
        }
        if(k==Key.V){if(journey!=null)journey.ToggleOverhead();else satelliteOn=!satelliteOn;}
        if(journey!=null)return;
        if(k==Key.T)CycleGround();
        if(k==Key.H)ToggleHistory();
        if(k==Key.D)OpenDistrict(Inv(new Vector2(WidthMap*.54f,442)));
        if(k==Key.B)BeginBuild("Rail",city);
        if(k==Key.P){BeginBuild("Sea");StartSite(true);}
        if(k==Key.Home)CenterHome();
        if(k==Key.F){Open("search");focus="query";}
        if(k==Key.M)Open("markets");
        if(k==Key.Tab)Open("network");
        if(k==Key.Minus)Zoom(.8f,new(650,450));
        if(k==Key.Equal)Zoom(1.25f,new(650,450));
    }
    public override void _Input(InputEvent e){
        QueueRedraw();
        if(e is InputEventKey key&&key.Pressed){OnKey(key);return;}
        if(e is not InputEventMouse)return;
        if(journey!=null&&modal=="")journey.CameraInput(e);
        if(district!=null&&modal=="")district.CameraInput(e);
        var pos=GetLocalMousePosition();
        if(ShapeInput(e,pos))return;
        if(e is InputEventMouseMotion&&dragging){
            if(pressed.DistanceTo(pos)>4)dragged=true;
            if(dragged&&view==null){pan+=pos-last;ClampPan();}
            last=pos;
        }
        if(e is not InputEventMouseButton m)return;
        if(m.ButtonIndex==MouseButton.Right&&m.Pressed){Back();return;}
        if(m.ButtonIndex==MouseButton.WheelDown||m.ButtonIndex==MouseButton.WheelUp){
            if(!m.Pressed)return;
            int step=m.ButtonIndex==MouseButton.WheelDown?1:-1;
            if(modal!=""||page=="setup"){Scroll(step);return;}
            if(page=="play"&&view==null){
                if(panel!=""&&pos.X>=X)ScrollPanel(step);else Zoom(step>0?.8f:1.25f,pos);
            }
            return;
        }
        if(m.ButtonIndex!=MouseButton.Left)return;
        if(m.Pressed){
            pressed=last=pos;dragged=false;
            dragging=page=="play"&&modal==""&&view==null&&IsMap(pos)&&!targets.Any(r=>r.Box.HasPoint(pos));
            return;
        }
        bool wasDrag=dragging;dragging=false;
        if(dragged||pressed.DistanceTo(pos)>12)return;
        var target=targets.LastOrDefault(r=>r.Box.HasPoint(pos));
        focus="";
        if(target!=null){Chime(0);target.Do();return;}
        if(wasDrag&&modal=="")MapClick(pos);
    }
    void Fullscreen(){
        var w=GetWindow();
        w.Mode=w.Mode==Window.ModeEnum.Fullscreen?Window.ModeEnum.Maximized:Window.ModeEnum.Fullscreen;
    }
    public override void _Draw(){
        targets.Clear();hint="";
        if(page=="title")TitleScreen();
        else if(page=="setup")SetupScreen();
        else{
            if(view==null){MapDraw();Bar();RailPanel();}else{if(district!=null)DrawDistrict();else DrawJourney();Bar();}
        }
        if(modal!=""){targets.Clear();hint="";Overlay();}
        if(toastUntil>clock&&notice!=""){
            float len=Math.Min(1130,TextWidth(notice,18,bold)+44);
            Box(800-len/2,795,len,46,Dark,8,Gold);
            T(800,824,notice,18,White,bold,1,len-26);
        }else if(hint!=""){
            float len=Math.Min(TextWidth(hint,16)+28,660);
            float x=Math.Clamp(pointer.X+14,5,W-len-4),y=pointer.Y>815?pointer.Y-52:pointer.Y+19;
            Box(x,y,len,35,Dark,5,Edge);T(x+14,y+23,hint,16,White,null,0,len-25);
        }
        MouseDefaultCursorShape=targets.Any(r=>r.Box.HasPoint(pointer))?CursorShape.PointingHand:dragging?CursorShape.Drag:CursorShape.Arrow;
    }
}
