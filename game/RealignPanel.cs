using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using AfricaSim;

public partial class Main
{
    Link editingTrack;
    static List<double[]> StoreLayout(BendState state)=>state?.Points.Select(b=>new[]{(double)b.Point.X,(double)-b.Point.Y,(double)b.Style}).ToList();
    static List<double[]> StoreLayout(ShapeSession session)=>StoreLayout(session.Snapshot());
    void RememberShape(Link l){
        if(l.Mode=="Rail"&&!l.TracedRoute)l.LayoutControls=StoreLayout(savedBends);
    }
    void StartRealignment(Link l){
        if(l.Mode!="Rail"||!l.Owned||l.ReadyDays!=0||l.PendingVia!=null){Toast("Select an open railway you own.");return;}
        BeginBuild("Rail",cities[l.A]);
        editingTrack=l;
        buildB=cities[l.B];
        via.AddRange(l.Via);
        if(l.LayoutControls!=null){
            var bends=l.LayoutControls.Select(b=>new BendGeometry.Bend(new Vector2((float)b[0],-(float)b[1]),(int)b[2])).ToArray();
            savedBends=new BendState(bends,2,-1);
        }else if(via.Count>24){
            // An imported track can have thousands of samples. Use the largest
            // deviations as editable handles. Keep the original line and price
            // untouched until the player actually changes the alignment.
            var input=new List<Vector2>{L(buildA)};
            input.AddRange(via.Select(p=>new Vector2((float)p[0],-(float)p[1])));
            input.Add(L(buildB));
            var selected=new SortedSet<int>{0,input.Count-1};
            while(selected.Count<22){
                int best=-1;float max=.0025f;
                int prev=0;
                foreach(var finish in selected){
                    if(finish==0)continue;
                    for(int i=prev+1;i<finish;i++){
                        float d=input[i].DistanceTo(Geometry2D.GetClosestPointToSegment(input[i],input[prev],input[finish]));
                        if(d>max){best=i;max=d;}
                    }
                    prev=finish;
                }
                if(best==-1)break;
                selected.Add(best);
            }
            savedBends=new BendState(selected.Skip(1).SkipLast(1).Select(i=>new BendGeometry.Bend(input[i],0)).ToArray(),2,-1);
        }
        BeginShape();
    }
    void RequestShape(bool apply){
        var l=editingTrack;
        if(l==null){EndShape(apply);return;}
        if(!apply){ShowLink(l);return;}
        var session=shapeEditor;
        if(session==null||session.Unmodified){Toast("Move, add or remove a bend before ordering works.");return;}
        if(session.Warning!=""){Toast(session.Warning);return;}
        var drawing=StoreLayout(session);
        var alignment=via.Select(p=>p.ToArray()).ToList();
        Order("Realign "+Names(l),yes=>sim.Realign(l.Id,alignment,yes),done=>{
            l.LayoutControls=drawing;
            ShowLink(l);
        });
    }
    void CheckRouteChanges(){
        if(paths.Count!=sim.Links.Count||sim.Links.Any(l=>!ReferenceEquals(l.Via,paths[l.Id].Source))){
            PrepareRoutes();layerId=0;
        }
    }
}
