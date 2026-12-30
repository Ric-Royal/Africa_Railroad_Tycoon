using Godot;
using System;
using System.Linq;
using System.IO;
using AfricaSim;
using System.Collections.Generic;

public partial class Main
{
    bool auditing;
    string auditRoot;
    int frame,stage;
    List<(string,Action)> checks;
    // Exercise the real installed save path without using a player slot.
    void CheckStorage(){
        int id=Random.Shared.Next(1_000_000,int.MaxValue);
        var slot=Slot(id);
        string[] files={slot,slot+".bak",slot+".tmp"};
        if(files.Any(File.Exists))throw new IOException("Storage check slot in use");
        try{
            sim=Campaign.New(json,"Nairobi",2020);
            var original=sim.Save();
            if(!SaveGame(id,false))throw new IOException("First write failed");
            sim.Advance(1);
            var current=sim.Save();
            if(current==original||!SaveGame(id,false))throw new IOException("Replacement failed");
            if(ReadSave(slot).Save()!=current||ReadSave(slot+".bak").Save()!=original)
                throw new InvalidDataException("Storage readback differed");
            GD.Print("STORAGE VERIFIED ",saveRoot," - write, replace, reload and backup");
        }finally{
            sim=null;
            foreach(var f in files)if(File.Exists(f))File.Delete(f);
        }
    }
    void InitAudit(){
        if(OS.GetCmdlineUserArgs().Contains("--verify-storage")){
            try{CheckStorage();GetTree().Quit();}
            catch(Exception ex){GD.PushError(ex.ToString());GetTree().Quit(2);}
            return;
        }
        if(!OS.GetCmdlineUserArgs().Contains("--audit-game"))return;
        auditing=true;
        var work=Path.GetFullPath(Path.Combine(InstallDirectory,"..",".build"));
        auditRoot=Directory.Exists(work)?Path.Combine(work,"qa"):Path.Combine(saveRoot,"QA");
        bool terminals=OS.GetCmdlineUserArgs().Contains("--terminals");
        if(terminals)auditRoot=Path.Combine(auditRoot,"harbours");
        Directory.CreateDirectory(auditRoot);
        saveRoot=auditRoot;
        summaries.Clear();
        checks=new(){
            ("title",()=>{}),
            ("setup",()=>{if(Latest()<0)Press(291,545);else Press(174,615);}),
            ("map",()=>{Press(1150,781);toastUntil=0;}),
            ("elevation",()=>{Press(787,125);PanTo(city,175);if(Survey.Ground==null)throw new Exception("No terrain");}),
            ("cover",()=>Press(787,125)),
            ("cost",()=>Press(787,125)),
            ("historical",()=>{Press(787,125);Press(914,125);PanTo(city,4700);if(!archiveOn||roadTiles.Count==0)throw new Exception("Missing historical atlas");}),
            ("district",()=>{Press(1050,125);if(district==null||district.Footprints==0)throw new Exception("No buildings");}),
            ("bird",()=>Press(1450,128)),
            ("places",()=>{Leave3D();Open("search");query="Nairobi";modalTab=1;}),
            ("village",()=>{Close();OpenDistrict(new Vector2(36.632f, .995f));}),
            ("signal",()=>{Leave3D();archiveOn=false;InspectDispatch(sim.Links.First(x=>x.Owned));var t=CurrentTrain(link);selectedBlock=t?.From==link.A?1:link.BlockCount-2;}),
            ("hold",()=>{Press(1390,550);toastUntil=0;if(!link.HeldBlocks.Contains(selectedBlock))throw new Exception("Hold failed");}),
            ("stop",()=>{frac=.17;Follow(link);SetSpeed(0);}),
            ("returnSignal",()=>Leave3D()),
            ("restored",()=>{Press(1390,550);toastUntil=0;if(link.HeldBlocks.Count!=0)throw new Exception("Release failed");CenterHome();}),
            ("contracts",()=>Press(65,362)),
            ("terms",()=>Press(1225,317)),
            ("accepted",()=>{Press(900,580);toastUntil=0;if(sim.ActiveContract==null)throw new Exception("Tender not accepted");}),
            ("manifest",()=>Press(1162,693)),
            ("cargo",()=>Press(560,332)),
            ("returns",()=>{Close();CenterHome();}),
            ("africa",()=>{Panel("");Continent();}),
            ("satellite",()=>{Press(665,121);if(!satelliteOn||satellite==null)throw new Exception("Satellite layer unavailable");}),
            ("line",()=>{Press(665,121);ShowLink(sim.Links.First(x=>x.Owned));}),
            ("train",()=>Follow(link)),
            ("overhead",()=>{Press(1440,124);if(!journey.Overhead)throw new Exception("No overhead view");}),
            ("side",()=>{Press(1440,124);if(journey.Overhead)throw new Exception("No side view");}),
            ("ship",()=>{var l=sim.Links.First(x=>x.Mode=="Sea"&&(x.A=="Mombasa"||x.B=="Mombasa"));ShowLink(l);Follow(l);}),
            ("harbour",()=>Press(1440,124)),
            ("city",()=>{Leave3D();rate=0;ShowCity(cities["Nairobi"]);detail=2;}),
            ("build",()=>{BeginBuild("Rail",city);buildB=sim.Cities.Where(c=>c.Country=="Kenya").First(x=>x!=city&&!sim.Links.Any(r=>r.Mode=="Rail"&&Names(r).Contains(x.Name)&&Names(r).Contains(city.Name)));}),
            ("compare",()=>Press(1300,551)),
            ("reuse",()=>{Press(870,375);if(chosen!=1)throw new Exception("Route trace failed");}),
            ("traced",()=>{Press(1155,788);toastUntil=0;if(currentPlan?.Reuse!=true)throw new Exception("Draft was not applied");}),
            ("choice",()=>{if(Survey.Terrain==null)throw new Exception("Missing terrain grid");Press(1330,777);}),
            ("commission",()=>{Press(898,575);if(sim.OwnedCount<2||!sim.Links.Last().TracedRoute)throw new Exception("Route did not open");}),
            ("news",()=>{Close();sim.Advance(460);Open("news");}),
            ("goals",()=>Open("goals")),("markets",()=>Open("markets")),("network",()=>Open("network")),
            ("finance",()=>Open("money")),("policy",()=>Open("policy")),("risk",()=>modalTab=1),
            ("guide",()=>{Open("guide");guide=2;}),
            ("saves",()=>{
                if(!SaveGame(6,false))throw new Exception("Save failed");
                var again=ReadSave(Slot(6));
                if(Math.Abs(frac-restoredFraction)>1e-9)throw new Exception("Sub-day position lost");
                if(sim.Save()!=again.Save())throw new Exception("Mismatch after binary save");
                Open("load");
            }),
            ("resume",()=>{LoadGame(6);toastUntil=0;Open("search");}),
            ("clock",()=>{Close();SetSpeed(1);}),
            ("fast",()=>SetSpeed(5)),
            ("after",()=>{SetSpeed(0);Open("money");modalTab=2;})
        };
        if(terminals){CheckTerminals(work);return;}
        if(OS.GetCmdlineUserArgs().Contains("--regions")){
            int i=checks.FindIndex(c=>c.Item1=="village");
            foreach(string place in new[]{"Cairo","Lagos","Kinshasa","Johannesburg","Port Louis","Accra"}){
                var local=place;
                checks.Insert(i++,(place.Replace(" ",""),()=>{
                    var c=cities[local];
                    OpenDistrict(L(c));
                    if(modal!=""||district==null||district.Streets<1||district.Footprints<1)
                        throw new Exception("Missing or obscured district data for "+local);
                }));
            }
            checks.Insert(i++,("allroads",()=>{Leave3D();Panel("");archiveOn=true;Continent();}));
            checks.Insert(i++,("west",()=>PanTo(cities["Kumasi"],190)));
        }
    }
    void Press(int x,int y){
        var t=targets.LastOrDefault(t=>t.Box.HasPoint(new Vector2(x,y)));
        if(t==null)throw new InvalidOperationException($"No control at {x},{y}");
        t.Do();
    }
    void AuditStep(){
        if(frame==0){
            GD.Print("AUDIT ",checks[stage].Item1);
            try{checks[stage].Item2();}
            catch(Exception e){GD.PushError("Audit stopped at "+checks[stage].Item1+" "+e);auditing=false;GetTree().Quit(2);return;}
        }
        frame++;
        int length=checks[stage].Item1 switch{"clock"=>160,"fast"=>85,"train" or "ship"=>25,_=>5};
        if(frame<length)return;
        var viewImage=GetViewport().GetTexture().GetImage();
        var result=viewImage.SavePng(Path.Combine(auditRoot,checks[stage].Item1+".png"));
        GD.Print($"Captured {checks[stage].Item1} {result} {Engine.GetFramesPerSecond()} fps");
        viewImage.Dispose();
        frame=0;
        if(++stage==checks.Count){GD.Print("AUDIT SUCCESS");GetTree().Quit();}
    }
}
