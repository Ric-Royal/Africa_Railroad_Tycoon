using AfricaSim;
using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Round each corner in a local metric frame. Each tangent consumes less than
// half the shorter incident leg so adjoining fillets cannot overlap. Return
// the sampled route for the same survey, dispatch and save paths as normal.
internal static class BendGeometry
{
    internal readonly record struct Bend(Vector2 Point,int Style);
    static readonly double[] fractions={0,.12,.29,.47};
    internal static List<double[]> Sample(Vector2 a,Vector2 b,IReadOnlyList<Bend> bends,double[] radii)
    {
        var result=new List<double[]>(bends.Count*6);
        void Add(double lon,double y){
            if(result.Count==0||result[^1][0]!=lon||result[^1][1]!=-y)
                result.Add(new[]{lon,-y});
        }
        for(int i=0;i<bends.Count;i++){
            var p=bends[i].Point;
            var before=i>0?bends[i-1].Point:a;
            var after=i+1<bends.Count?bends[i+1].Point:b;
            double sx=111.195*Math.Cos(p.Y*Math.PI/180),sy=111.195;
            double ux=(p.X-before.X)*sx,uy=(p.Y-before.Y)*sy;
            double vx=(after.X-p.X)*sx,vy=(after.Y-p.Y)*sy;
            double u=Math.Sqrt(ux*ux+uy*uy),v=Math.Sqrt(vx*vx+vy*vy);
            radii[i]=0;
            int style=Math.Clamp(bends[i].Style,0,3);
            if(style==0||Math.Min(u,v)<.001||sx<1){Add(p.X,p.Y);continue;}
            double angle=Math.Atan2(ux*vy-uy*vx,ux*vx+uy*vy);
            double turn=Math.Abs(angle);
            if(turn<.001||turn>Math.PI-.01){Add(p.X,p.Y);continue;}
            double trim=fractions[style]*Math.Min(u,v);
            double radius=trim/Math.Tan(turn*.5);
            radii[i]=radius;
            ux/=u;uy/=u;
            // Sample both for turn angle and chord error. A flat, sweeping bend
            // can span hundreds of kilometres even when it changes course little.
            double stepAngle=Math.Min(Math.PI/40,Math.Sqrt(8*.025/radius));
            int steps=Math.Clamp((int)Math.Ceiling(turn/stepAngle),4,128);
            for(int j=0;j<=steps;j++){
                double t=turn*j/steps;
                // Offsets along and normal to the incoming tangent.
                double forward=radius*Math.Sin(t)-trim;
                double side=Math.Sign(angle)*radius*(1-Math.Cos(t));
                Add(p.X+(ux*forward-uy*side)/sx,p.Y+(uy*forward+ux*side)/sy);
            }
        }
        return result;
    }
}

public partial class Main
{
    const int MaxBends=256;
    static readonly string[] CurveNames={"Angular","Tight","Round","Wide"};
    sealed record BendState(BendGeometry.Bend[] Points,int Width,int Selected);
    sealed class ShapeSession
    {
        public readonly List<BendGeometry.Bend> Points=new();
        public readonly Stack<BendState> Undo=new(),Redo=new();
        public List<double[]> Original;
        public BendState Initial,BeforeDrag;
        public int Selected=-1,Width=2,Handle=-1;
        public bool Captured,Moved;
        public Vector2 Last,Down,Offset;
        public Survey Survey;
        public Quote Quote;
        public string Warning="";
        public double[] Radii;
        public BendState Snapshot()=>new(Points.ToArray(),Width,Selected);
        public bool Unmodified=>Initial.Points.SequenceEqual(Points);
        public void Restore(BendState s){
            Points.Clear();Points.AddRange(s.Points);Width=s.Width;Selected=s.Selected;
        }
        public void Record(){Undo.Push(Snapshot());Redo.Clear();}
        public void Release(){Captured=Moved=false;Handle=-1;BeforeDrag=null;}
    }
    ShapeSession shapeEditor;
    BendState savedBends;

    void ShapeBar(){
        Btn(A,532,164,40,currentPlan==null?"Compare routes":currentPlan.Reuse?"2020 corridor":"Terrain detour",
            CompareCorridors,2,"Compare your draft, mapped infrastructure and terrain alternatives",16);
        Btn(1348,532,132,40,"Shape route",BeginShape,1,"Place and move bends, set curve widths and preview the cost",16);
        Btn(1488,532,86,40,"Reset",()=>BeginBuild(buildMode),0,"Start a new route",16);
    }
    void BeginShape(){
        if(buildA==null||buildB==null||found||buildMode is not ("Rail" or "Road" or "Pipe"))return;
        var e=shapeEditor=new(){Original=via.ToList()};
        if(savedBends!=null&&currentPlan==null)e.Restore(savedBends);
        else foreach(var p in via)e.Points.Add(new(new((float)p[0],(float)-p[1]),currentPlan==null?2:0));
        e.Initial=e.Snapshot();
        focus="";dragging=dragged=false;toastUntil=0;
        ShapeReprice();
        ShapeFit();
    }
    void ShapeFit(){
        var box=new Rect2(L(buildA),Vector2.Zero).Expand(L(buildB));
        foreach(var p in shapeEditor.Points)box=box.Expand(p.Point);
        zoom=Math.Clamp(Math.Min(742/(.002f+box.Size.X),473/(.002f+box.Size.Y)),4.3f,10000);
        pan=new Vector2(644,454)-box.GetCenter()*zoom;ClampPan();
    }
    void EndShape(bool keep){
        var e=shapeEditor;
        if(e==null)return;
        if(!keep||(currentPlan!=null&&e.Unmodified)){
            via.Clear();via.AddRange(e.Original);
        }else{
            savedBends=e.Snapshot();
            currentPlan=null;originalDraft=null;comparisons.Clear();
        }
        shapeEditor=null;
        dragging=dragged=false;
    }
    // Called after the original plan is restored when changing mode or terminals.
    // Retain the user's control points rather than every tessellation sample.
    void ForgetShape(){
        if(savedBends!=null){
            via.Clear();
            foreach(var p in savedBends.Points)via.Add(new[]{(double)p.Point.X,(double)-p.Point.Y});
        }
        savedBends=null;
    }
    void ShapeReprice(){
        var e=shapeEditor;
        if(e==null)return;
        e.Radii=new double[e.Points.Count];
        var points=BendGeometry.Sample(L(buildA),L(buildB),e.Points,e.Radii);
        bool keepPlan=currentPlan!=null&&e.Unmodified;
        via.Clear();via.AddRange(keepPlan||editingTrack!=null&&e.Unmodified?e.Original:points);
        e.Quote=editingTrack==null?sim.Build(buildA.Name,buildB.Name,buildMode,via,false,keepPlan&&currentPlan.Reuse):
            sim.Realign(editingTrack.Id,via);
        e.Survey=Survey.For(buildA,buildB,via,buildMode);
        e.Warning=CrossCheck();
        if(e.Warning==""&&e.Quote.Km<=0)e.Warning=e.Quote.Message;
    }
    void ShapeUndo(bool redo){
        var e=shapeEditor;
        var source=redo?e.Redo:e.Undo;
        if(!source.TryPop(out var state))return;
        (redo?e.Undo:e.Redo).Push(e.Snapshot());e.Restore(state);
        ShapeReprice();
    }
    void SetCurve(int style){
        var e=shapeEditor;
        e.Record();e.Width=style;
        for(int i=0;i<e.Points.Count;i++)if(e.Selected<0||e.Selected==i)
            e.Points[i]=new(e.Points[i].Point,style);
        ShapeReprice();
    }
    void RemoveKnot(){
        var e=shapeEditor;
        if(e.Selected<0)return;
        e.Record();e.Points.RemoveAt(e.Selected);e.Selected=-1;
        ShapeReprice();
    }
    void Straighten(){
        var e=shapeEditor;
        e.Record();e.Points.Clear();e.Selected=-1;
        ShapeReprice();
    }
    int HandleAt(Vector2 pos){
        int index=-1;float best=15*15;
        var points=shapeEditor.Points;
        for(int i=0;i<points.Count;i++){
            float d=pos.DistanceSquaredTo(P(points[i].Point));
            if(d<best){index=i;best=d;}
        }
        return index;
    }
    bool EndpointAt(Vector2 pos)=>pos.DistanceSquaredTo(P(L(buildA)))<14*14||pos.DistanceSquaredTo(P(L(buildB)))<14*14;
    int InsertAt(Vector2 pos){
        var knots=shapeEditor.Points;
        float best=float.PositiveInfinity;int k=0;
        var a=P(L(buildA));
        for(int i=0;i<=knots.Count;i++){
            var b=P(i==knots.Count?L(buildB):knots[i].Point);
            var delta=b-a;
            float t=Math.Clamp((pos-a).Dot(delta)/Math.Max(.00001f,delta.LengthSquared()),0,1);
            float d=pos.DistanceSquaredTo(a+delta*t);
            if(d<best){k=i;best=d;}
            a=b;
        }
        return k;
    }
    bool AllowedBend(Vector2 v,int ignore=-1){
        if(v.X< -30||v.X>65||v.Y< -40||v.Y>40)return false;
        const float tiny=.00005f;
        if(v.DistanceTo(L(buildA))<tiny||v.DistanceTo(L(buildB))<tiny)return false;
        var points=shapeEditor.Points;
        for(int i=0;i<points.Count;i++)if(i!=ignore&&points[i].Point.DistanceTo(v)<tiny)return false;
        return true;
    }
    void InsertBend(Vector2 pos){
        var e=shapeEditor;
        if(e.Points.Count>=MaxBends){Toast("Bend limit reached. Remove a bend before adding another.");return;}
        var v=Inv(pos);
        if(!AllowedBend(v)){Toast("Choose a distinct point in the African survey area.");return;}
        e.Record();e.Selected=InsertAt(pos);
        e.Points.Insert(e.Selected,new(v,e.Width));
        ShapeReprice();
    }
    bool ShapeKey(InputEventKey key){
        if(shapeEditor==null||modal!=""||view!=null||panel!="Build")return false;
        var k=key.Keycode;
        if(k==Key.Escape){RequestShape(false);return true;}
        if(shapeEditor.Captured)return true;
        if(k is Key.Enter or Key.KpEnter){RequestShape(true);return true;}
        if(k is Key.Delete or Key.Backspace){if(!key.Echo)RemoveKnot();return true;}
        if(key.CtrlPressed&&k is Key.Z or Key.Y){ShapeUndo(k==Key.Y||key.ShiftPressed);return true;}
        return false;
    }
    bool ShapeInput(InputEvent input,Vector2 pos){
        var e=shapeEditor;
        if(e==null||modal!=""||view!=null||panel!="Build")return false;
        if(input is InputEventMouseMotion&&e.Captured){
            if(!e.Moved&&pos.DistanceTo(e.Down)>3)e.Moved=true;
            if(e.Moved){
                if(e.Handle<0){pan+=pos-e.Last;ClampPan();}
                else if(IsMap(pos)){
                    var v=Inv(pos+e.Offset);
                    if(AllowedBend(v,e.Handle)){
                        e.Points[e.Handle]=new(v,e.Points[e.Handle].Style);
                        ShapeReprice();
                    }
                }
                e.Last=pos;
            }
            return true;
        }
        if(input is not InputEventMouseButton m)return false;
        if(m.ButtonIndex==MouseButton.Right&&m.Pressed){
            int i=HandleAt(pos);
            if(i>=0&&!e.Captured){e.Selected=i;RemoveKnot();}
            else RequestShape(false);
            return true;
        }
        if(m.ButtonIndex!=MouseButton.Left)return e.Captured;
        if(m.Pressed){
            if(!IsMap(pos)||targets.Any(t=>t.Box.HasPoint(pos)))return false;
            e.Down=e.Last=pos;e.Captured=true;e.Moved=false;
            e.Handle=HandleAt(pos);
            if(e.Handle>=0){
                e.Selected=e.Handle;e.BeforeDrag=e.Snapshot();
                e.Offset=P(e.Points[e.Handle].Point)-pos;
            }
            return true;
        }
        if(!e.Captured)return false;
        if(e.Handle>=0){
            if(e.Moved&&!e.BeforeDrag.Points.SequenceEqual(e.Points)){
                e.Undo.Push(e.BeforeDrag);e.Redo.Clear();
            }
        }else if(!e.Moved&&IsMap(pos)){
            if(EndpointAt(pos)){RequestShape(false);return true;}
            InsertBend(pos);
        }
        e.Release();
        return true;
    }

    bool DrawShapePane(){
        var e=shapeEditor;if(e==null)return false;
        StartPane("Engineering   /   "+buildMode,editingTrack==null?"Shape route":"Reshape track");
        T(A,214,buildA.Name+"   →   "+buildB.Name,20,White,bold,0,398);
        Para(A,246,397,"Click the map to add a bend. Drag a handle to move it, or drag the map to pan.",18,Pale,3,5);
        bool selected=e.Selected>=0;
        int style=selected?e.Points[e.Selected].Style:
            e.Points.Count==0?e.Width:e.Points.All(x=>x.Style==e.Points[0].Style)?e.Points[0].Style:-1;
        Cap(A,317,selected?$"Bend {e.Selected+1} of {e.Points.Count}":"All bends   /   "+e.Points.Count,Gold);
        if(selected)Btn(1420,289,154,36,"Select all",()=>e.Selected=-1,3,"Set the width of all curves at once",16);
        for(int i=0;i<4;i++){
            int s=i;
            Btn(A+i*101,335,95,41,CurveNames[i],()=>SetCurve(s),style==i?2:0,
                i==0?"Use straight segments through the marked points":"Round the corner with a circular curve",16);
        }
        Btn(A,387,125,42,"Undo",e.Undo.Count>0?()=>ShapeUndo(false):null,0,"Ctrl + Z");
        Btn(1310,387,125,42,"Redo",e.Redo.Count>0?()=>ShapeUndo(true):null,0,"Ctrl + Y");
        Btn(1444,387,130,42,"Remove",selected?RemoveKnot:null,0,"Delete or right-click a bend");
        Btn(A,441,194,42,"Fit route",ShapeFit,3,"Frame both terminals and the guide points");
        Btn(1379,441,195,42,"Straighten",e.Points.Count>0?Straighten:null,3,"Clear every bend and return to a direct line");
        double radius=selected&&e.Radii.Length>e.Selected?e.Radii[e.Selected]:0;
        string note=radius>0?"Curve radius   •   "+(radius<1?$"{radius*1000:N0} m":$"{radius:N1} km"):
            selected?"Right-click the handle to remove it.":"Select a handle to adjust a single bend.";
        T(A,515,note,17,Dust,null,0,398);
        Line(A,535,R,535,Edge);
        var q=e.Quote;var s0=e.Survey;
        bool current=editingTrack!=null&&e.Unmodified;
        T(A,573,current?"Current track":Money(q.Cost),current?19:25,q.Cost>sim.Cash?Red:Mint,bold);
        T(R,572,current?$"{editingTrack.Km:N1} km":q.Km.ToString("N1")+" km   /   "+q.Days+" days",18,White,bold,2,235);
        var profile=s0.Profile;
        if(profile.Count>0){
            float high=Math.Max(90,profile.Max());
            for(int i=0;i<132;i++){
                float h=Math.Clamp(profile[(profile.Count-1)*i/131]/high,0,1)*53;
                Fill(A+3*i,646-h,3,Math.Max(1,h),h>40?Gold:Mint);
            }
        }
        T(A,674,$"Peak {s0.High:N0} m   /   {s0.SteepKm:N0} km steep   /   {s0.Crossings} crossings",16,Pale,null,0,398);
        string summary=editingTrack!=null&&e.Unmodified?"Move a handle or add a bend. The old line remains until the works are complete.":
            e.Warning.Length>0?e.Warning:q.Cost>sim.Cash?q.Message:
            currentPlan?.Reuse==true?(e.Unmodified?"Editing a mapped route switches to new construction.":"New construction. The corridor discount no longer applies."):
            $"Terrain premium   +{Percent(s0.Factor-1)}   •   Review before building";
        Para(A,708,397,summary,16,!current&&(e.Warning.Length>0||q.Cost>sim.Cash)?Red:Dust,2,4);
        Btn(A,757,145,52,"Cancel",()=>RequestShape(false),3,"Discard changes   /   Esc");
        Btn(1331,757,243,52,editingTrack==null?"Apply shape":"Review works",()=>RequestShape(true),1,"Review this alignment before payment   /   Enter");
        return true;
    }

    bool DrawShapeSurvey(){
        var e=shapeEditor;
        if(found||buildA==null||buildB==null||(e==null&&(savedBends==null||currentPlan!=null)))return false;
        var start=P(L(buildA));var finish=P(L(buildB));
        var pts=new Vector2[via.Count+2];
        pts[0]=start;pts[^1]=finish;
        for(int i=0;i<via.Count;i++)pts[i+1]=P(new((float)via[i][0],(float)-via[i][1]));
        if(e!=null){
            // Construction tangents make the guide handles easy to find even
            // when a large radius carries the actual track inside the bend.
            var v=start;
            for(int i=0;i<=e.Points.Count;i++){
                var p=i==e.Points.Count?finish:P(e.Points[i].Point);
                bool selected=e.Selected>=0&&(e.Selected==i||e.Selected==i-1);
                DrawLine(v,p,Shade(Dark,.65f),3.3f,true);
                DrawLine(v,p,selected?White:Shade(White,.71f),1.4f,true);
                v=p;
            }
        }
        DrawPolyline(pts,Shade(Dark,.95f),8,true);
        DrawPolyline(pts,e==null?Mint:Gold,3.6f,true);
        if(buildMode=="Rail"){
            // Keep sleeper density stable across both lines and sampled arcs.
            float next=8;
            for(int i=1;i<pts.Length;i++){
                var a=pts[i-1];var d=pts[i]-a;float len=d.Length();
                if(len<.001f)continue;
                var unit=d/len;var n=new Vector2(-unit.Y,unit.X)*5;
                float begin=Math.Max(0,(a-new Vector2(WidthMap/2,452)).Length()-725);
                float end=Math.Min(len,begin+1450);
                for(float t=next+Math.Max(0,MathF.Ceiling((begin-next)/15))*15;t<end;t+=15){
                    var p=a+unit*t;
                    if(IsMap(p))DrawLine(p-n,p+n,Dark,1.7f,true);
                }
                next=(next-len)%15;if(next<0)next+=15;
            }
        }
        void Terminal(Vector2 v){
            DrawCircle(v,13,Dark);DrawCircle(v,10,Mint);DrawCircle(v,6,Dark);
        }
        Terminal(start);Terminal(finish);
        if(e==null)return true;
        int hovered=HandleAt(pointer);
        void Mark(int j){
            var p=P(e.Points[j].Point);if(!IsMap(p))return;
            bool active=e.Selected==j,hot=hovered==j;
            float r=active||hot?11:e.Points.Count>26?5:8;
            if(active)DrawArc(p,r+5,0,Mathf.Tau,32,White,2,true);
            DrawCircle(p,r+2,Dark);DrawCircle(p,r,active?Mint:hot?White:Gold);
            DrawCircle(p,Math.Max(2,r-4),Dark);
        }
        for(int i=0;i<e.Points.Count;i++)if(i!=e.Selected)Mark(i);
        if(e.Selected>=0)Mark(e.Selected);
        if(!e.Captured&&IsMap(pointer)&&modal==""){
            if(EndpointAt(pointer))hint="Return to original draft";
            else if(hovered>=0)hint="Drag to move   •   Right-click to remove";
            else if(pointer.X>144&&pointer.Y>154&&pointer.Y<800){
                DrawCircle(pointer,8,Shade(Dark,.87f));
                DrawLine(pointer-Vector2.Right*5,pointer+Vector2.Right*5,Mint,2);
                DrawLine(pointer-Vector2.Down*5,pointer+Vector2.Down*5,Mint,2);
            }
        }
        return true;
    }
}
