using Aether.Physics;

internal static class HistoryChecks
{
    internal static void Require(bool value,string description="断言失败")
    {
        if(!value)throw new Exception(description);
    }
    internal static void Throws<T>(Action action) where T:Exception
    {
        try{action();}catch(T){return;}
        throw new Exception("expected "+typeof(T).Name);
    }
    internal static void Go(Experiment e,int count)
    {
        for(int i=0;i<count;i++)e.Advance();
    }
    internal static void Same(World a,World b)
    {
        Require(a.Time==b.Time&&a.Steps==b.Steps&&a.Dt==b.Dt&&a.Seed==b.Seed&&a.NextId==b.NextId);
        Require(a.Bodies.Count==b.Bodies.Count);
        for(int k=0;k<a.Bodies.Count;k++){
            var p=a.Bodies[k];var q=b.Bodies[k];
            Require(p.Id==q.Id&&p.R==q.R&&p.U==q.U&&p.Spin==q.Spin&&p.Phase==q.Phase&&p.Axis==q.Axis&&
                p.Mass==q.Mass&&p.Radius==q.Radius&&p.Kind==q.Kind&&p.Mode==q.Mode&&p.Color==q.Color,"不同的天体状态 "+p.Id);
        }
    }
    public static void Register(Action<string,Action> test)
    {
        test("same-clock changes have exact before and after states across four groups and reload",()=>{
            var e=Presets.Make("precession");Go(e,137);
            var route=new List<World[]>();
            void Record()=>route.Add(e.Worlds.Select(w=>w.Copy()).ToArray());
            Record();e.Active=2;
            e.Edit(w=>w.Bodies[1].Mass*=1.1,"调质量");Record();
            e.Active=1;e.Edit(w=>w.Bodies[0].Radius*=.9,"调半径");Record();
            e.Active=2;
            var draft=e.Main.Bodies[1].Copy();draft.Color="05ccbd";e.UpdateBody(draft,"改颜色");Record();
            e.ChangeStep(.002);Record();
            e.Edit(w=>w.Bodies[1].Spin=4,"自转",true);Record();
            Go(e,500);
            const string path="artifacts/check-files/serial.aether";
            ProjectFile.Save(path,e);e=ProjectFile.Read(path);
            int[] which=[2,1,2,0,3];
            for(int i=0;i<which.Length;i++){
                int index=which[i];
                var item=e.Worlds[index].Events.Single(s=>s.Serial==route[i+1][index].EventNumber);
                Require(item.Step==137&&item.EditEvent&&item.After==item.Before);
                var a=e.Now.Visit(index,item,true);var b=e.Now.Visit(index,item,false);
                for(int j=0;j<4;j++){
                    Same(a[j],route[i][j]);Same(b[j],route[i+1][j]);
                    Require(a[j].EventNumber==route[i][j].EventNumber&&b[j].EventNumber==route[i+1][j].EventNumber);
                }
                Require(!a[index].Events.Contains(item)&&b[index].Events.Contains(item));
            }
            var old=e.Main.Events.Count;e.UndoEdit();
            Require(e.Main.Events.Count==old-1&&old>=4);
            e.Validate();
        });
        test("post-event navigation precedes edits made on that same step",()=>{
            var e=Presets.Make("ellipse");
            while(e.Main.Steps<15000&&!e.Main.Events.Any(x=>x.Kind=="远心点"))e.Advance();
            var item=e.Main.Events.Single(x=>x.Kind=="远心点");
            var issued=e.Main.Copy();e.ChangeStep(.023);e.Edit(w=>w.Bodies[1].Mass*=.5,"改变质量");
            Go(e,3);
            Same(e.Now.Visit(0,item,false)[0],issued);
            for(int i=0;i<53;i++)e.ChangeStep(.0003+.0001*i);
            Require(e.Now.BeforeEdits.Count==48&&!e.Now.CanVisit(0,e.Main.Events.First(x=>x.Kind=="步长")));
        });
        test("decimal clocks, changed dt and previous-step navigation",()=>{
            var e=Presets.Make("ellipse");
            e.Now.MaxFrames=7;e.ChangeStep(.003);
            Go(e,513);var checkpoint=e.Main.Copy();Go(e,1);
            var time=e.Main.Time;e.ChangeStep(.35);Go(e,2);
            Same(e.Preview(Math.BitDecrement(time))[0],checkpoint);
            Same(e.Now.SeekStep(513)[0],checkpoint);
            Require(e.Preview(time)[0].Dt==.35&&e.Preview(time)[0].Steps==514);
            Throws<SimulationFault>(()=>e.Preview(double.NaN));
            Throws<SimulationFault>(()=>e.Now.SeekStep(517));
        });
        test("interpolated apses restore adjacent steps after changing dt",()=>{
            var e=Presets.Make("ellipse",true);
            e.ChangeStep(.003);Go(e,5500);
            var a=e.Main.Events.First(s=>s.Kind=="远心点");
            Require(a.Before<a.Time&&a.Time<a.After&&a.Step>0);
            var before=e.Now.Visit(0,a,true)[0];
            var after=e.Now.Visit(0,a,false)[0];
            Require(before.Steps+1==a.Step&&after.Steps==a.Step);
            Require(!before.Events.Contains(a)&&after.Events.Contains(a));
            e.ChangeStep(.0001875);Go(e,157);
            e.BranchOn(0,a,true);Same(before,e.Main);e.Advance();Same(after,e.Main);
            Require(e.Main.Events.Contains(a));
        });
        test("committed fault in one universe, duplicate stop suppressed, speculative replay isolated",()=>{
            var e=Presets.Make("precession");
            e.Active=2;e.Edit(w=>{w.Bodies[1].Radius=1.2;w.Contact=Contact.Stop;},"接触暂停");
            var count=e.Main.Events.Count;
            Throws<SimulationFault>(()=>Timeline.Advance(e.Worlds));
            Require(e.Main.Events.Count==count);
            Throws<SimulationFault>(e.Advance);Throws<SimulationFault>(e.Advance);
            var stop=e.Main.Events.Last();
            Require(e.Main.Events.Count==count+1&&stop.Kind=="接触暂停"&&stop.A==1&&stop.B==2&&stop.Step==0);
            Require(e.Worlds.All(w=>w.Steps==0&&w.Events.Count==(w.Name=="C"?count+1:0)));
            e.Edit(w=>w.Contact=Contact.Ignore,"关闭碰撞");e.Advance();
            var failed=e.Worlds[1];
            failed.Law.Formula="sqrt(-1)";failed.Invalidate();
            Throws<SimulationFault>(e.Advance);
            Require(failed.Events.Last().Kind=="失稳"&&e.Worlds.All(w=>w.Steps==1));
        });
        test("stable lineage, viewport and group restored independently after save",()=>{
            var e=Presets.Make("precession");e.Active=2;
            e.View.Span=9;e.View.Frame=5;e.View.Selected=1;e.View.Visible[0]=false;
            Go(e,600);int parent=e.Now.Line;
            e.BranchAt(e.Main.Time/2,"另一条");int child=e.Now.Line;
            e.Active=3;e.View.Selected=2;e.View.Visible[1]=false;e.View.Span=.8;e.View.Frame=0;
            Require(e.Now.ParentLine==parent&&child>parent);
            const string path="artifacts/check-files/lineage.aether";
            ProjectFile.Save(path,e);e=ProjectFile.Read(path);
            e.SwitchTimeline(0);
            Require(e.Now.Line==parent&&e.Active==2&&e.View.Span==9&&e.View.Frame==5&&e.View.Selected==1&&!e.View.Visible[0]);
            e.SwitchTimeline(0);
            Require(e.Now.Line==child&&e.Active==3&&e.View.Span==.8&&e.View.Frame==0&&e.View.Selected==2&&!e.View.Visible[1]);
            e.BranchAt(e.Main.Time,"新副本");Require(e.Now.Line>child&&e.Now.ParentLine==child);
            e.Now.Line=child;Throws<ArgumentException>(e.Validate);
        });
        test("one near-approach entry per pair, fast sweep even in ignore mode",()=>{
            var w=Presets.Binary(2,true);w.Contact=Contact.Ignore;w.Law.G=0;w.Dt=.25;
            foreach(var b in w.Bodies)b.Radius=.025;
            w.Bodies[0].U=default;
            w.Bodies[1].U=-V.I*9;w.Bodies[1].R+=V.J*.07;
            var e=Experiment.Create(w,"近遇");Go(e,3);
            var near=w.Events.Single(x=>x.Kind=="近遇");
            Require(near.A==1&&near.B==2&&near.Step==1&&near.Time>0&&near.Time<w.Dt);
            Require(!w.Events.Any(x=>x.ContactEvent));
            w=Presets.Binary();w.Bodies[1].Radius=.45;w.RestartSegment();
            e=Experiment.Create(w,"近遇");Go(e,4000);
            Require(w.Events.Count(x=>x.Kind=="近遇")==1);
        });
        test("radial escape without a definable orbital plane, no non-Newtonian claim",()=>{
            foreach(double p in new[]{2,2.01}){
                var w=Presets.Binary(p,true);
                w.Bodies[0].U=default;w.Bodies[1].U=V.I*3;
                var e=Experiment.Create(w,"径向逃逸");Go(e,5200);
                Require(!w.Orbit.Available&&w.Orbit.Escaped==(p==2));
                Require(w.Events.Count(x=>x.Kind=="逃逸")== (p==2?1:0));
            }
        });
        test("third-body temporary capture across restart, no sign chatter",()=>{
            var w=new World{Dt=.0005};
            var sun=Presets.NewBody(Kind.Star);w.Add(sun);
            var b=Presets.NewBody(Kind.Probe);b.R=V.I;b.U=1.43*V.J;w.Add(b);
            var c=Presets.NewBody(Kind.Gas);c.Mass=.08;c.R=new(1,-.3);c.U=V.J;w.Add(c);
            var e=Experiment.Create(w,"暂时捕获");
            while(e.Main.Steps<500&&e.Main.Bindings[0].Consecutive!=2)e.Advance();
            Require(e.Main.Bindings[0].Consecutive==2,"跨越滞回带");
            const string path="artifacts/check-files/capture.aether";ProjectFile.Save(path,e);
            var re=ProjectFile.Read(path);
            Go(e,30);Go(re,30);Same(e.Main,re.Main);
            var hit=w.Events.Single(x=>x.Kind=="捕获");
            Require(hit.A==sun.Id&&hit.B==b.Id&&re.Main.Events.Contains(hit)&&!w.Orbit.Escaped);
        });
        test("bounded event retention and rejected malformed anchors",()=>{
            var e=Presets.Make("haven");var w=e.Main;
            w.Event("合并",1,2,"较早事件");
            for(int i=0;i<8400;i++)w.Event("公转",1,2,"测试 "+i);
            Require(w.Events.Count<=4096&&w.Events[0].Kind=="合并"&&w.Events[^1].Serial==8401);
            e.Validate();
            w.Events.Add(w.Events[0] with{Before=2});
            Throws<ArgumentException>(e.Validate);
        });
    }
}
