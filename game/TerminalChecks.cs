using AfricaSim;
using Godot;
using System;
using System.IO;
using System.Linq;

public partial class Main
{
    // This checks the exported client, including its real hit targets.
    // All writes go to the isolated QA directory set in InitAudit.
    void CheckTerminals(string work){
        const string port="Kilifi Harbour";
        Vector2 bend=default;
        static void Verify(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
        void PressConfirm(){Verify(modal=="confirm","Missing order confirmation");Press(900,581);toastUntil=0;}
        void MouseAt(Vector2 point,bool down){
            using var b=new InputEventMouseButton{ButtonIndex=MouseButton.Left,Pressed=down};
            Verify(ShapeInput(b,point),"Bend event was ignored");
        }
        checks=new(){
            ("terminalStart",()=>{
                string backups=Path.Combine(work,"backups","pre-harbours");
                if(Directory.Exists(backups)){
                    foreach(var file in Directory.GetFiles(backups,"campaign-*.abr*").Where(p=>p.EndsWith(".abr")||p.EndsWith(".bak"))){
                        var restored=ReadSave(file);
                        var oldCity=restored.Cities.First(c=>c.Name==restored.Home);
                        Verify(oldCity.FacilityLevel("Station")>0,"Old home station missing");
                        GD.Print("COMPATIBLE ",Path.GetFileName(file)," ",restored.Date.ToString("yyyy-MM-dd")," ",restored.Links.Count," links");
                    }
                }
                sim=Campaign.New(json,"Mombasa",2020,difficulty:"Sandbox");EnterGame();
                ShowCity(cities["Mombasa"]);toastUntil=0;
            }),
            ("facilities",()=>Press(1520,289)),
            ("stationQuote",()=>Press(1466,343)),
            ("stationPending",()=>{PressConfirm();Verify(sim.Projects.Any(p=>p.Type=="Station"&&p.TargetLevel==2),"Station job not booked");}),
            ("portQuote",()=>Press(1463,412)),
            ("portPending",()=>{PressConfirm();Verify(sim.Projects.Any(p=>p.Type=="Port"&&p.TargetLevel==2),"Port job not booked");}),
            ("upgrades",()=>{
                sim.Advance(110);
                Verify(city.FacilityLevel("Station")==2&&city.FacilityLevel("Port")==2,"Upgrades not active");
                Verify(SaveGame(4,false),"Save after upgrades failed");
            }),
            ("portBuild",()=>{Press(70,192);PanTo(cities["Mombasa"],320);}),
            ("placePort",()=>{Press(1496,225);Verify(portSite,"No port tool");ChooseSite(L(cities["Nairobi"]));Verify(!site.HasValue,"Inland site accepted");toastUntil=0;}),
            ("shore",()=>{
                MapClick(P(new Vector2(39.85f,3.63f)));draftName=port;
                Verify(site!=null&&region=="Kenya","Invalid snapping / "+region+" / "+coastHint);
            }),
            ("coastQuote",()=>Press(1303,778)),
            ("connections",()=>{PressConfirm();Verify(panel=="Connections"&&city.Name==port&&city.Port&&!city.Station,"Port did not open independently");}),
            ("overseas",()=>Press(1447,315)),
            ("pickPort",()=>{Press(1390,677);query="Mumbai";}),
            ("course",()=>{
                Press(335,331);
                Verify(buildA.Name==port&&buildB.Name=="Mumbai"&&via.Count>=1&&CrossCheck()=="","Ocean route "+courseFailure);
                GD.Print("SEA ACCESS ",courseInfo);
            }),
            ("shipQuote",()=>Press(1310,780)),
            ("newSea",()=>{PressConfirm();Verify(link.Mode=="Sea"&&link.Owned,"Missing new ship service");}),
            ("portMenu",()=>Press(1240,780)),
            ("newConnections",()=>Press(1250,781)),
            ("inland",()=>Press(1306,258)),
            ("ownNetwork",()=>Press(1470,316)),
            ("railTerminals",()=>{Press(1302,677);query="Voi";}),
            ("railPlan",()=>{Press(448,333);Verify(buildB.Name=="Voi"&&buildMode=="Rail","Wrong rail target");}),
            ("shape",()=>{Press(1418,552);Verify(shapeEditor!=null,"Shape editor missing");}),
            ("curve",()=>{
                bend=(P(L(buildA))+P(L(buildB)))*.5f+new Vector2(0,-67);
                MouseAt(bend,true);MouseAt(bend,false);Verify(via.Count>2,"Curve not created");
            }),
            ("moved",()=>{
                var old=via.First()[0];var next=bend+new Vector2(-31,14);
                MouseAt(bend,true);using var motion=new InputEventMouseMotion();
                Verify(ShapeInput(motion,next),"Drag not received");MouseAt(next,false);
                Verify(via.First()[0]!=old,"Curve did not move");
            }),
            ("angular",()=>{Press(1219,357);Verify(via.Count==1,"Angular bend missing");}),
            ("wide",()=>{Press(1527,356);Verify(via.Count>2,"Arc missing");}),
            ("undo",()=>{Press(1230,407);Verify(via.Count==1,"Undo failed");}),
            ("redo",()=>{Press(1360,407);Verify(via.Count>2,"Redo failed");}),
            ("applied",()=>{Press(1442,784);Verify(shapeEditor==null&&via.Count>2&&CrossCheck()=="","Cannot use curved route. "+CrossCheck());}),
            ("railOrder",()=>Press(1376,781)),
            ("newLink",()=>{PressConfirm();Verify(link.Mode=="Rail"&&link.PlayerBuilt&&link.Via.Count>2,"Rail not built");}),
            ("pendingStation",()=>{ShowCity(cities[port]);detail=2;Verify(sim.StationDays(city)>0,"Expected station work");}),
            ("portReady",()=>{
                sim.Advance(180);Verify(city.Station&&city.Port,"Interchange not open");
                Verify(sim.Links.Count(l=>l.A==port&&l.ReadyDays==0)==2,"Check both routes");
                Verify(SaveGame(4,false),"Save missing");LoadGame(4);
                Verify(cities["Mombasa"].FacilityLevel("Port")==2&&cities["Mombasa"].FacilityLevel("Station")==2,"Lost upgrade");
                Verify(sim.Links.Any(l=>l.Mode=="Rail"&&l.A==port&&l.Via.Count>2)&&sim.Links.Any(l=>l.Mode=="Sea"&&l.A==port&&l.Via.Count>0),"Saved geometry lost");
                ShowCity(cities[port]);detail=1;toastUntil=0;
                GD.Print("TERMINAL CHECKS PASSED");
            }),
            ("terminalDistrict",()=>{Press(1486,780);Verify(district!=null&&district.Projects>=1,"No new facilities in district");}),
            ("reshapeMenu",()=>{Leave3D();ShowLink(sim.Links.First(l=>l.A==port&&l.Mode=="Rail"));}),
            ("existingTrack",()=>{
                Press(1491,735);
                Verify(shapeEditor!=null&&shapeEditor.Points.Count==1,"Lost original curve handles");
                bend=P(shapeEditor.Points.First().Point);
            }),
            ("newAlignment",()=>{
                MouseAt(bend,true);using var move=new InputEventMouseMotion();
                var next=bend+new Vector2(16,-86);ShapeInput(move,next);MouseAt(next,false);
                Verify(shapeEditor.Quote.Ok,"Realignment rejected. "+shapeEditor.Quote.Message);
            }),
            ("realignQuote",()=>Press(1440,783)),
            ("construction",()=>{
                PressConfirm();
                Verify(link.PendingVia!=null&&link.ReadyDays>0,"Missing railway upgrade");
                Verify(SaveGame(4,false),"Saving track works failed");
                LoadGame(4);toastUntil=0;
            }),
            ("realigned",()=>{
                sim.Advance(220);CheckRouteChanges();
                var rail=sim.Links.First(l=>l.A==port&&l.Mode=="Rail");
                Verify(rail.Realignments==1&&rail.PendingVia==null&&rail.ReadyDays==0&&rail.LayoutControls.Count==1&&rail.Via==paths[rail.Id].Source,"Track update failed");
                ShowLink(rail);FrameLine(rail);
                GD.Print("REALIGNMENT VERIFIED ",rail.Km," km");
            })
        };
    }
    void FrameLine(Link l){
        var bounds=paths[l.Id].Bounds;
        zoom=Math.Clamp(Math.Min(730/(.01f+bounds.Size.X),470/(.01f+bounds.Size.Y)),4.3f,3500f);
        pan=new Vector2(632,460)-bounds.GetCenter()*zoom;ClampPan();
    }
}
