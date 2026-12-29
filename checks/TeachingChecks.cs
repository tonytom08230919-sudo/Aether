using Aether.Physics;
using System.Text.Json;

static class TeachingChecks
{
    const string Evidence="artifacts/evidence/";
    static void Require(bool ok,string message="observation outside the expected interval"){
        if(!ok)throw new InvalidDataException(message);
    }
    public static void Register(Action<string,Action> test)
    {
        var runs=new List<object>();
        test("ten classical topics and three law exercises, with usable choices and methods",()=>{
            var all=Laboratory.Cards;
            Require(all.Where(c=>!c.IsLaw).Select(c=>c.Group).Distinct().Order().SequenceEqual(Enumerable.Range(1,10)));
            Require(all.Count(c=>c.Group==4)==2&&all.Count(c=>c.IsLaw)==3&&all.Select(c=>c.Id).Distinct().Count()==14);
            foreach(var c in all){
                Require(new[]{c.Question,c.Principle,c.First,c.Second,c.Third,c.Watch,c.Caution}.All(s=>s.Length>=9),c.Id);
                Require(c.Values.Length==3&&c.Choices.Length==3&&c.Quantities.Length==3&&c.Units.Length==3);
            }
        });
        test("42 reading definitions and 14 retryable reasoning questions",()=>{
            var guides=Laboratory.Cards.Select(c=>c.Guide).ToList();
            Require(guides.Count==14&&guides.Distinct().Count()==14&&guides.Sum(g=>g.Meanings.Length)==42);
            foreach(var g in guides){
                Require(g.Meanings.Length==3&&g.Meanings.Distinct().Count()==3&&g.Meanings.All(s=>s.Length>=16));
                Require(g.Answers.Length==2&&g.Answers.Distinct().Count()==2&&g.Correct is 0 or 1);
                Require(g.Explanation.Length>=20&&g.Prompt.EndsWith('？'));
            }
        });
        foreach(var card in Laboratory.Cards){
            test("teaching / "+card.Id+" / 2D and 3D, three choices, checkpoint and resumed readings",()=>{
                foreach(bool planar in new[]{true,false})for(int choice=0;choice<3;choice++){
                    var e=Laboratory.Create(card.Id,choice,planar);
                    var session=e.Lab!;
                    if(card.IsLaw){
                        e.Validate();
                        var law=e.Main.Law.Copy();
                        Require(Laboratory.CheckSetup(e,law)!=null);
                        Laboratory.SetExample(law,card,session.Value);
                        Laboratory.Apply(e,law);
                        Require(e.Worlds[0].Law.Standard&&session.Ready&&e.Active==1);
                    }
                    e.Validate();
                    var seed=Timeline.Snapshot(e.Worlds);
                    var stops=new List<object>();
                    var paths=new List<double[]>();
                    long interval=card.Id=="resonance"?session.Target/2048:session.Stride;
                    void CapturePath(){
                        if(e.Main.Steps!=session.Target&&e.Main.Steps%interval!=0)return;
                        var basis=ReferenceFrame.Resolve(e.Worlds[0],e.View);
                        var row=new List<double>{e.Main.Time};
                        foreach(var world in e.Worlds)foreach(var body in world.Bodies){
                            var p=basis.Point(body.R);
                            row.Add(p.X);row.Add(p.Y);row.Add(p.Z);
                        }
                        paths.Add(row.ToArray());
                    }
                    CapturePath();
                    int[] indices=Enumerable.Range(0,e.Main.Bodies.Count).ToArray();
                    void Record(){
                        stops.Add(new{e.Main.Steps,e.Main.Time,values=session.Read(e),
                            states=e.Worlds.Select(w=>indices.Select(i=>new{w.Bodies[i].Id,w.Bodies[i].R,w.Bodies[i].U}).ToArray()).ToArray()});
                    }
                    Record();
                    var dt=e.Main.Dt;
                    while(e.Main.Steps<session.Target-71){
                        e.Advance();CapturePath();
                        if(e.Main.Steps%(session.Target/8)==0)Record();
                    }
                    string path="artifacts/check-files/lesson-"+card.Id+".aether";
                    ProjectFile.Save(path,e);
                    var reopened=ProjectFile.Read(path);
                    while(e.Main.Steps<session.Target){e.Advance();CapturePath();reopened.Advance();}
                    Record();e.Validate();reopened.Validate();
                    Require(session.Samples.Count is >=240 and <=514&&session.Samples[^1].Time==e.Main.Time);
                    Require(reopened.Lab!.Samples.SequenceEqual(session.Samples)&&e.Worlds.Zip(reopened.Worlds).All(s=>
                        s.First.Bodies.Zip(s.Second.Bodies).All(p=>p.First.R==p.Second.R&&p.First.U==p.Second.U)));
                    var points=session.Samples;var end=points[^1];var first=points[0];
                    Console.WriteLine($"    {card.Id} {choice} {(planar?"2D":"3D")}  t={end.Time:G8}  {end.A:G8}  {end.B:G8}  {end.C:G8}");
                    Require(paths.Count>=points.Count&&paths[^1][0]==end.Time&&paths.All(row=>row.All(double.IsFinite)));
                    string conclusion=Laboratory.Interpret(session);
                    Require(conclusion.Length>=18&&!conclusion.Contains("NaN"));
                    runs.Add(new{card.Id,choice,planar,dt,session.Target,seed,stops,points,paths,e.View.Frame,conclusion});
                    bool ok=card.Id switch{
                        "ellipse"=>points.Max(p=>Math.Abs(p.C-first.C))<1e-12&&points.Max(p=>p.A)>first.A*1.1&&
                            Math.Abs(end.A-first.A)<2e-6&&points.Min(p=>p.B)<first.B*.9,
                        "launch"=>choice switch{0=>Math.Abs(first.B)<1e-13&&Math.Abs(end.C-1)<3e-6,
                            1=>first.A<0&&Math.Abs(first.B-.44)<1e-12,_=>first.A>0&&first.B>1&&end.C>3},
                        "binary"=>Math.Abs(end.A-session.Value)<1e-7&&Math.Abs(end.B+end.A-1)<1e-7&&points.Max(p=>p.C)<1e-12,
                        "eight"=>(choice==0?end.A<2e-5:end.A>1e-3)&&points.Min(p=>p.B)>.3,
                        "triangle"=>choice==0?end.A<1e-9:end.A>session.Value*5,
                        "lagrange"=>choice==1?end.A<1e-4&&end.B<1e-5:end.A>end.B*10&&end.A>session.Value*10,
                        "slingshot"=>choice==1?end.C<-.2&&end.A<1:end.C>.1&&end.A>1.4,
                        "resonance"=>Math.Abs(first.B-session.Value)<1e-10&&(choice==2?end.A< -360:
                            points.Min(p=>p.A)< -2&&points.Max(p=>p.A)>2&&points.Max(p=>Math.Abs(p.A))<30),
                        "precession"=>end.B>=10&&(choice==0?end.A is >1.7 and <1.9:choice==1?end.A==0:end.A< -15),
                        "solar"=>end.B>4000&&end.A is >290 and <500&&Math.Abs(end.C-360/Math.Pow(session.Value,1.5))<.5,
                        "chaos"=>choice==1?end.A==0&&end.B==0:end.A>5*session.Value&&end.B>end.A&&end.C<.12,
                        "formula"=>points.Max(p=>Math.Max(p.A,p.B))<1e-11,
                        "brush"=>Math.Abs(first.A-session.Value)<1e-14&&end.B>1e-3,
                        "damping"=>end.A<0&&end.B>0&&Math.Abs(end.C)<1e-6&&points.Zip(points.Skip(1)).All(pair=>pair.First.B<=pair.Second.B),
                        _=>false
                    };
                    Require(ok,$"{card.Id} choice {choice}: {end}");
                }
            });
        }
        File.WriteAllText(Evidence+"lab-catalog.json",JsonSerializer.Serialize(new{cards=Laboratory.Cards,runs}));
    }
}
