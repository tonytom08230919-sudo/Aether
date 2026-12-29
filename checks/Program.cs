using Aether.Physics;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
if(args is ["--scale",var scaleFolder]){ScaleChecks.Evidence(scaleFolder);return;}
if(args is ["--horizon",var horizonFolder]){HorizonChecks.Run(horizonFolder);return;}
if(args is ["--direct",var directFolder,var profile]){DirectChecks.Run(directFolder,profile);return;}
if(args is ["--openings",var openingsFolder]){OpeningChecks.Run(openingsFolder);return;}
if(args is ["--transfer",var role,var incoming,var outgoing]){TransferChecks.Run(role,incoming,outgoing);return;}
if(args.FirstOrDefault() is "--prepare-portability" or "--verify-portability"){
    try{
        switch(args){
            case ["--prepare-portability",var folder]:
                Portability.Prepare(folder);
                PortabilityTests.Check(folder);
                break;
            case ["--verify-portability",var fixture,var output]:
                if(!Portability.Verify(fixture,output))throw new InvalidDataException("续算结果不符，请查看 result.json。");
                break;
            default:throw new ArgumentException("Use --prepare-portability <folder> or --verify-portability <fixture> <output>");
        }
        Console.WriteLine("PASS "+args[0]);
    }catch(Exception ex){Console.Error.WriteLine("FAIL "+ex.Message);Environment.ExitCode=1;}
    return;
}
if(args.Contains("--test"))Suite.Run();
if(args.Contains("--bench")){
    var watch=Stopwatch.StartNew();
    var cases=new List<object>();
    foreach(var p in new double[]{2,2.001,2.01,2.1}){
        foreach(var h in new double[]{1.0/128,1.0/256,1.0/512,1.0/1024}){
            var w=Presets.Binary(p,true);
            w.Dt=h;
            while(w.Orbit.Peri.Count<=100&&w.Time<900)w.Step(false);
            var last=w.Orbit.Peri.Last();
            var m=w.Measure();
            Console.WriteLine($"{p,6:F3}  {h:G10}  n={last.N}  t={last.Time:F8}  θ={last.Angle*180/Math.PI,14:F9}°  ΔE={w.Orbit.RelativeError(m):E3}");
            cases.Add(new{p,h,w.Steps,periods=last.N,angle=last.Angle,time=last.Time,energyError=w.Orbit.RelativeError(m),angularError=(m.Angular-w.Orbit.Angular0).Length,momentumError=(m.Momentum-w.Orbit.Momentum0).Length,events=w.Orbit.Peri});
        }
    }
    Directory.CreateDirectory("artifacts/evidence");
    File.WriteAllText("artifacts/evidence/numerical.json",JsonSerializer.Serialize(cases));
    Console.WriteLine($"integration time {watch.Elapsed.TotalSeconds:F2}s");
}
