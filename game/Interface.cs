using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using AfricaSim;

public partial class Main
{
    static Color C(string hex)=>Color.FromHtml(hex);
    static readonly Color Dark=C("081F28"), Ink=C("102F39"), Slate=C("1C414B"), Rise=C("26535C"), Edge=C("386069"), Gold=C("FFB94C"), Mint=C("75E5BD"), White=C("FFFBEF"), Pale=C("C2D6D4"), Dust=C("91B2B7"), Red=C("FF926E"), Sky=C("72D7F4");
    static readonly Color[] tones={Gold,Pale,Sky,Mint,C("CEABFF")};
    static readonly string[] modes={"Rail","Road","Sea","Pipe","Air"};
    static Color Shade(Color c,float a)=>new(c,a);
    static Color Tone(string mode)=>tones[Math.Max(0,Array.IndexOf(modes,mode))];
    static Color Sign(double n)=>n>=0?Mint:Red;
    static string N(double amount)=>Math.Abs(amount) switch {>=1e12=>$"{amount/1e12:0.##}T",>=1e9=>$"{amount/1e9:0.##}B",>=1e6=>$"{amount/1e6:0.##}M",>=1e4=>$"{amount/1e3:0.#}k",_=>amount.ToString("#,0")};
    static string Money(double val)=>(val<-.49?"−":"")+"$"+N(Math.Abs(val));
    static string Percent(double val)=>val.ToString("0.#%");
    static string Names(Link l)=>l.A+"  —  "+l.B;
    void Fill(float x,float y,float w,float h,Color c)=>DrawRect(new(x,y,w,h),c);
    void Line(float x,float y,float xx,float yy,Color c,float width=1)=>DrawLine(new(x,y),new(xx,yy),c,width,true);
    void Box(float x,float y,float w,float h,Color c,int r=8,Color? edge=null)
    {
        if(r<=0){Fill(x,y,w,h,c);if(edge.HasValue)DrawRect(new(x,y,w,h),edge.Value,false,1);return;}
        // A rounded primitive cache keeps the per-frame UI allocation rate small.
        var id=(c,r,edge);
        if(!styles.TryGetValue(id,out var style)){
            style=new StyleBoxFlat{BgColor=c,BorderColor=edge??c,AntiAliasing=true};
            style.SetCornerRadiusAll(r); style.SetBorderWidthAll(edge==null?0:1); styles[id]=style;
        }
        DrawStyleBox(style,new(x,y,w,h));
    }
    readonly Dictionary<(Color,int,Color?),StyleBoxFlat> styles=new();
    float TextWidth(string s,int z,Font f=null)=>(f??sans).GetStringSize(s,HorizontalAlignment.Left,-1,z).X;
    string Fit(string text,float w,int z,Font f){
        if(TextWidth(text,z,f)<=w)return text;
        int lo=0,hi=text.Length;
        while(lo+1<hi){int mid=(lo+hi)/2;if(TextWidth(text[..mid]+"…",z,f)<=w)lo=mid;else hi=mid;}
        return text[..lo]+"…";
    }
    void T(float x,float y,string s,int z=19,Color? col=null,Font f=null,int align=0,float width=0)
    {
        if(string.IsNullOrEmpty(s))return;
        f??=sans;
        if(width>0)s=Fit(s,width,z,f);
        if(align>0)x-=TextWidth(s,z,f)*(align==1?.5f:1);
        DrawString(f,new(MathF.Round(x),MathF.Round(y)),s,HorizontalAlignment.Left,-1,z,col??White);
    }
    void Cap(float x,float y,string s,Color? col=null,int z=16,int a=0)=>T(x,y,s.ToUpperInvariant(),z,col??Mint,mono,a);
    float Para(float x,float y,float w,string s,int size=18,Color? col=null,int max=6,int gap=7)
    {
        int n=0;
        foreach(string par in s.Split('\n')){
            string line="";
            foreach(string word in par.Split(' ',StringSplitOptions.RemoveEmptyEntries)){
                string next=line.Length>0?line+" "+word:word;
                if(line.Length>0&&TextWidth(next,size)>w){
                    if(++n>=max){T(x,y,line+"…",size,col??Pale,null,0,w);return y+size+gap;}
                    T(x,y,line,size,col??Pale,null,0,w);y+=size+gap;line=word;
                }else line=next;
            }
            T(x,y,line,size,col??Pale,null,0,w);y+=size+gap;
            if(++n>=max)break;
        }
        return y;
    }
    bool Hit(float x,float y,float w,float h,Action action,string help=""){
        Rect2 r=new(x,y,w,h);
        if(action==null)return false;
        targets.Add(new(r,action,help));
        if(!r.HasPoint(pointer))return false;
        hint=help;return true;
    }
    void Btn(float x,float y,float w,float h,string s,Action action,int kind=0,string help="",int size=17)
    {
        bool over=Hit(x,y,w,h,action,help);
        var bg=kind switch{1=>Gold,2=>Mint,3=>Dark,4=>Red,5=>Rise,_=>Slate};
        var fg=kind is 1 or 2 or 4?Dark:White;
        if(action==null){bg=Ink;fg=Dust;}
        Box(x,y,w,h,over?bg.Lightened(.14f):bg,6,kind==3?Edge:null);
        T(x+w*.5f,y+h*.5f+size*.34f,s,size,fg,bold,1,w-12);
    }
    void Field(float x,float y,float w,string key,string val,string placeholder)
    {
        bool over=Hit(x,y,w,48,()=>focus=key);
        Box(x,y,w,48,Dark,6,focus==key?Gold:over?Mint:Edge);
        string text=val.Length>0?val:focus==key?"":placeholder;
        T(x+15,y+31,text+(focus==key&&clock%1<.5?"|":""),19,val.Length>0||focus==key?White:Dust,null,0,w-26);
    }
    void Meter(float x,float y,float w,double p,Color c,int h=6){
        Fill(x,y,w,h,Edge);if(p>0)Fill(x,y,w*(float)Math.Clamp(p,0,1),h,c);
    }
    void Brand(float x,float y,float size=46){
        DrawTextureRect(logo,new(x,y,size,size),false);
        T(x+size+12,y+size*.72f,"Africa by Rail",26,White,serif);
    }
    void Background(Texture2D tex){
        DrawTextureRect(tex,new(0,0,W,H),false);
        Fill(0,0,W,H,Shade(Dark,.17f));
        for(int i=0;i<100;i++)Fill(i*12,0,12,H,Shade(Dark,.9f*Mathf.Pow(1f-i/100f,1.7f)));
    }
    void TitleScreen(){
        Background(coast);
        Box(58,54,525,790,Shade(Dark,.94f),14,Edge);
        DrawTextureRect(logo,new(94,96,77,77),false);
        Cap(106,220,"Transport & Trade   /   2020 – 2220",Mint,18);
        T(100,310,"Africa",84,White,serif);T(100,395,"by Rail",84,Gold,serif);
        Para(106,447,425,"Build the lines, move the freight and shape two centuries of African trade.",21,Pale,2);
        int lastSave=Latest();
        Btn(105,518,429,60,lastSave<0?"Start a campaign":"Continue campaign",lastSave<0?Setup:()=>LoadGame(lastSave),1,lastSave<0?"":Summary(lastSave),21);
        Btn(105,590,208,52,lastSave<0?"How to play":"New campaign",lastSave<0?()=>Open("guide"):Setup);
        Btn(325,590,209,52,"Load game",lastSave<0?null:()=>Open("load"));
        Btn(105,655,208,50,"Settings",()=>Open("settings"),3);
        Btn(325,655,209,50,"Exit",QuitGame,3);
        Line(106,745,532,745,Edge);Cap(106,788,"Windows  /  Single player",Dust);
        Btn(413,761,120,38,"Credits",()=>Open("credits"),0,"",15);
        Box(1268,796,282,52,Shade(Dark,.9f),7);Cap(1409,829,"Mombasa   /   Kenya",White,17,1);
    }
    void Setup(){page="setup";row=0;query="";focus="";home=starts.FirstOrDefault(c=>c.Name=="Nairobi")??starts[0];}
    static bool Has(string s,string q)=>s?.Contains(q.Trim(),StringComparison.OrdinalIgnoreCase)==true;
    List<City> SearchCities(IEnumerable<City> list)=>list.Where(c=>Has(c.Name,query)||Has(c.Country,query)||c.Goods.Any(g=>Has(g,query))).ToList();
    void SetupScreen(){
        Background(land);
        Box(80,47,1440,806,Shade(Dark,.97f),14,Edge);
        Btn(116,79,116,44,"‹   Back",()=>{page="title";focus="";},3);
        T(261,114,"Choose your home base",37,White,serif);Cap(1478,108,"JAN 2020   /   JAN 2220",Gold,18,2);
        Line(116,148,1484,148,Edge);Line(850,177,850,812,Edge);
        Field(119,176,695,"query",query,"Search country, town or product");
        var list=SearchCities(starts);int offset=StartOf(list.Count,row,9);
        Cap(132,262,"Country",Dust);Cap(377,262,"Home base",Dust);Cap(634,262,"Production",Dust);
        for(int i=0;i<9&&i+offset<list.Count;i++){
            City c=list[offset+i];int y=277+i*51;
            bool over=Hit(119,y,695,48,()=>home=c);
            Box(119,y,695,48,home==c?Rise:over?Slate:i%2==0?Ink:Dark,5);
            if(home==c)Fill(119,y+5,4,38,Gold);
            T(132,y+31,c.Country,18,Pale,null,0,226);T(377,y+31,c.Name,18,home==c?Gold:White,bold,0,244);
            T(634,y+31,string.Join(", ",c.Goods),16,Mint,null,0,170);
        }
        if(list.Count==0)T(134,330,"No matching bases. Try a different name.",19,Dust);
        Pager(119,762,695,list.Count,9,false);
        Cap(889,198,"Your headquarters");T(889,245,home.Name,34,White,serif,0,570);
        T(889,281,home.Country+"   /   "+N(home.Population)+" people   /   "+string.Join("  ",new[]{home.Rail?"Rail":"",home.Port?"Port":"",home.Airport?"Airport":""}),19,Pale,null,0,578);
        Cap(889,335,"Company");Field(889,350,587,"company",company,"Name your company");
        Cap(889,442,"Starting capital & challenge");
        int j=0;foreach(string diff in new[]{"Relaxed","Standard","Hard","Sandbox"}){
            Btn(889+j*149,460,140,48,diff,()=>difficulty=diff,difficulty==diff?2:0);j++;
        }
        T(889,543,difficulty switch{"Relaxed"=>"$65M • lower interest and more room to expand","Hard"=>"$15.5M • higher borrowing costs","Sandbox"=>"$1B • experiment without bankruptcy",_=>"$32.5M • balance investment and loan payments"},18,Pale);
        Btn(889,579,355,49,af?"AfCFTA trading from 2021":"Scenario without AfCFTA",()=>af=!af,af?5:3,"Toggle preferential trading in the simulation");
        Btn(1257,579,219,49,"Seed  "+scenarioSeed+"   ↻",()=>scenarioSeed=Random.Shared.Next(1000,99999),3,"Change future market and event conditions");
        Para(889,674,583,"You start with a freight concession and a home station. Expand across Africa and connect to overseas markets.",19,Pale,3);
        Btn(889,751,587,60,"Begin in "+home.Name+"   ›",()=>Start(home.Name),1,"",21);
    }
    int StartOf(int count,int pageNo,int per)=>Math.Max(0,Math.Min(pageNo,Math.Max(0,(count-1)/per)))*per;
    int maxPages,sidePages;
    void Pager(int x,int y,int w,int count,int per,bool isModal=true){
        int max=Math.Max(0,(count-1)/per);
        if(isModal){maxPages=max;modalRow=Math.Clamp(modalRow,0,max);}else{sidePages=max;row=Math.Clamp(row,0,max);}
        int cur=isModal?modalRow:row;
        void Step(int dir){if(isModal)modalRow=Math.Clamp(modalRow+dir,0,max);else row=Math.Clamp(row+dir,0,max);}
        Btn(x,y,54,38,"‹",cur>0?()=>Step(-1):null,0,"Previous",22);
        Btn(x+w-54,y,54,38,"›",cur<max?()=>Step(1):null,0,"Next",22);
        T(x+w/2,y+25,count==0?"No entries":$"{cur*per+1} – {Math.Min((cur+1)*per,count)}   of   {count}",16,Dust,mono,1);
    }
    void Scroll(int step){if(modal!="")modalRow=Math.Clamp(modalRow+step,0,maxPages);else ScrollPanel(step);}
    void ScrollPanel(int step)=>row=Math.Clamp(row+step,0,sidePages);
}
