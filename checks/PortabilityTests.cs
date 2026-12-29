using Aether.Physics;
using System.Text.Json.Nodes;

static class PortabilityTests
{
    public static void Check(string folder)
    {
        string temp=Path.Combine(folder,"negative");
        Directory.CreateDirectory(temp);
        var bytes=File.ReadAllBytes(Path.Combine(folder,"continuation.aether"));
        string broken=Path.Combine(temp,"continuation.aether");
        for(int i=1;i<=9;i++){
            File.WriteAllBytes(broken,bytes[..^i]);
            try{ProjectFile.Read(broken);throw new Exception("accepted a truncated gzip footer");}
            catch(InvalidDataException){}
        }
        string json=Path.Combine(temp,"reference.json");
        File.Copy(Path.Combine(folder,"reference.json"),json);
        if(Portability.Verify(temp,Path.Combine(temp,"truncated")))throw new Exception("accepted a mismatched digest");
        File.WriteAllBytes(broken,bytes);
        var root=JsonNode.Parse(File.ReadAllText(json))!;
        root["Stops"]!.AsArray()[^1]![1]!["RelativeR"]!["X"]=.38;
        File.WriteAllText(json,root.ToJsonString());
        if(Portability.Verify(temp,Path.Combine(temp,"drift")))throw new Exception("accepted injected numerical drift");
        Console.WriteLine("PASS truncated file, mismatched digest, injected numerical drift");
    }
}
