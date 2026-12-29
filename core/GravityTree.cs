using System.Diagnostics;
using System.Text.Json.Serialization;
namespace Aether.Physics;

// Depth-first octree. Accepting a cell skips its entire contiguous subtree.
// The offset correction also guarantees the target is outside every accepted cell.
internal sealed class GravityTree
{
    private struct Cell
    {
        public V CenterOfMass;
        public double Mass,Threshold2;
        public int First,Count,Next;
    }
    // Unreduced second central moment. The trace term matters with Plummer
    // softening, even for a spherically symmetric distribution.
    private struct Moment
    {
        public double XX,YY,ZZ,XY,XZ,YZ;
        public void Add(V r,double mass)
        {
            V t=r*mass;
            XX+=t.X*r.X;YY+=t.Y*r.Y;ZZ+=t.Z*r.Z;
            XY+=t.X*r.Y;XZ+=t.X*r.Z;YZ+=t.Y*r.Z;
        }
        public readonly V Correction(V d,double inv2)
        {
            var v=new V(XX*d.X+XY*d.Y+XZ*d.Z,XY*d.X+YY*d.Y+YZ*d.Z,XZ*d.X+YZ*d.Y+ZZ*d.Z);
            return (d*(2.5*inv2*d.Dot(v)-.5*(XX+YY+ZZ))-v)*(3*inv2);
        }
    }
    private Cell[] _cells=[];
    private Moment[] _moments=[];
    private struct Source
    {
        public int Index;
        public V R;
        public double Mass;
    }
    private Source[] _leaves=[];
    private int[] _order=[],_temporary=[];
    private int _used;
    private V[] _positions=[];
    private List<Body> _bodies=[];
    private double _theta,_epsilon2,_g;
    private bool _planar,_quadrupole;
    private static int Side(V pos,V mid)=>(pos.X>=mid.X?1:0)|(pos.Y>=mid.Y?2:0)|(pos.Z>=mid.Z?4:0);
    private void Build(int start,int count,V middle,double half,int depth)
    {
        if(_used>=_cells.Length)Array.Resize(ref _cells,Math.Max(16,_cells.Length*2));
        if(_quadrupole&&_used>=_moments.Length)Array.Resize(ref _moments,_cells.Length);
        int parent=_used++;
        V weighted=default;double mass=0;
        Span<int> counts=stackalloc int[8];counts.Clear();
        for(int i=start;i<start+count;i++){
            int j=_order[i];
            var pos=_positions[j];double m=_bodies[j].Mass;
            weighted+=(pos-middle)*m;mass+=m;
            counts[Side(pos,middle)]++;
        }
        V offset=weighted/mass;
        double threshold=2*half/_theta+offset.Length;
        Cell cell=new(){CenterOfMass=middle+offset,Mass=mass,First=start,Count=count,Threshold2=threshold*threshold};
        if(count>6&&depth<38&&half>1e-24){
            Span<int> offsets=stackalloc int[8];
            int ptr=start;
            for(int s=0;s<8;s++){offsets[s]=ptr;ptr+=counts[s];}
            Moment sum=default;
            for(int k=start;k<start+count;k++){
                int j=_order[k];
                if(_quadrupole)sum.Add(_positions[j]-cell.CenterOfMass,_bodies[j].Mass);
                _temporary[offsets[Side(_positions[j],middle)]++]=j;
            }
            if(_quadrupole)_moments[parent]=sum;
            Array.Copy(_temporary,start,_order,start,count);
            double child=half*.5;
            cell.Count=0;
            for(int s=0;s<8;s++){
                if(counts[s]==0)continue;
                var shift=new V((s&1)!=0?child:-child,(s&2)!=0?child:-child,_planar?0:(s&4)!=0?child:-child);
                Build(offsets[s]-counts[s],counts[s],middle+shift,child,depth+1);
            }
        }else for(int k=start;k<start+count;k++){
            int j=_order[k];
            _leaves[k]=new(){Index=j,R=_positions[j],Mass=_bodies[j].Mass};
        }
        cell.Next=_used;_cells[parent]=cell;
    }
    public void Construct(List<Body> bodies,V[] positions,ReadOnlySpan<int> sources,Law law,double theta,bool planar,bool quadrupole)
    {
        _bodies=bodies;_positions=positions;_used=0;_g=law.G;_epsilon2=law.Soft*law.Soft;_theta=theta;_planar=planar;
        _quadrupole=quadrupole;
        if(sources.Length==0||_g==0)return;
        if(_order.Length<sources.Length){_order=new int[sources.Length];_temporary=new int[sources.Length];_leaves=new Source[sources.Length];}
        sources.CopyTo(_order);
        V min=positions[sources[0]],max=min;
        foreach(int i in sources){
            var p=positions[i];
            min=new(Math.Min(min.X,p.X),Math.Min(min.Y,p.Y),Math.Min(min.Z,p.Z));
            max=new(Math.Max(max.X,p.X),Math.Max(max.Y,p.Y),Math.Max(max.Z,p.Z));
        }
        var span=max-min;
        double half=Math.Max(span.X,Math.Max(span.Y,span.Z))*.50000001;
        Build(0,sources.Length,min+span*.5,half,0);
    }
    public V Evaluate(int index)=>Evaluate(index,out _,out _);
    public V Evaluate(int index,out V first,out int refinement)
    {
        // Nearly cancelling forces amplify relative truncation errors. Compare
        // a scalar sum over approximated cells to the vector sum, both without
        // G. Exact leaf interactions add no multipole error. This is a trigger,
        // not an error bound, and does not change h or rebuild the tree.
        V acc=Walk(index,1,out double cells);
        first=acc*_g;refinement=1;
        if(cells>0&&cells*cells>25*acc.L2){
            refinement=cells*cells>100*acc.L2?4:2;
            return Walk(index,refinement*refinement,out _)*_g;
        }
        return first;
    }
    private V Walk(int index,double radiusMultiplier2,out double cells)
    {
        V acc=default;cells=0;
        if(_bodies[index].Mode==Gravity.None)return acc;
        V target=_positions[index];
        int node=0;
        while(node<_used){
            ref var cell=ref _cells[node];
            V d=cell.CenterOfMass-target;
            double r2=d.L2;
            if(r2>cell.Threshold2*radiusMultiplier2&&cell.Count==0){
                r2+=_epsilon2;
                if(_quadrupole){
                    double inv=1/r2;
                    cells+=cell.Mass*inv;
                    acc+=(d*cell.Mass+_moments[node].Correction(d,inv))/(r2*Math.Sqrt(r2));
                }else acc+=d*(cell.Mass/(r2*Math.Sqrt(r2)));
                node=cell.Next;
            }else{
                for(int j=cell.First;j<cell.First+cell.Count;j++){
                    ref var b=ref _leaves[j];if(b.Index==index)continue;
                    d=b.R-target;r2=d.L2+_epsilon2;
                    if(r2<=0)throw new SimulationFault("树近似遇到重合位置，请检查软化长度。");
                    acc+=d*(b.Mass/(r2*Math.Sqrt(r2)));
                }
                node++;
            }
        }
        return acc;
    }
}

public sealed record ForceAudit(int Targets,int Sources,int Count,double Opening,double RelativeRms,double PeakAbsolute,double PeakRelative,
    double DirectMs,double TreeMs,double NetResidual,bool Quadrupole,double P95Relative,int RelativeCount,
    int Refined,int DeepRefined,double InitialPeakRelative,double InitialRelativeRms);

public sealed partial class World
{
    public bool Tree {get;set;}
    // Missing in earlier projects. Continue those with their original monopoles.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool Quadrupole {get;set;}
    public double Opening {get;set;}=.55;
    [JsonIgnore] public bool HasEnergy=>!Tree&&Law.HasPotential;
    [JsonIgnore] public bool CanTree=>Law.Standard&&Law.P==2&&!Law.SignedPairs&&Contact==Contact.Ignore;
    private GravityTree? _tree;
    private void TreeForces(V[] x,V[] output)
    {
        if(!CanTree)throw new SimulationFault("树近似只支持纯平方反比引力、可选软化和忽略接触。");
        var tree=_tree??=new();
        tree.Construct(Bodies,x,_sources.AsSpan(0,_sourceCount),Law,Opening,Planar,Quadrupole);
        // Each target traverses the same immutable tree, in the same order.
        if(Bodies.Count<640||Environment.ProcessorCount<4){
            for(int i=0;i<Bodies.Count;i++)output[i]=tree.Evaluate(i);
            return;
        }
        try{
            Parallel.For(0,(Bodies.Count+63)/64,new ParallelOptions{MaxDegreeOfParallelism=Math.Min(8,Environment.ProcessorCount-1)},block=>{
                int end=Math.Min(Bodies.Count,(block+1)*64);
                for(int i=block*64;i<end;i++)output[i]=tree.Evaluate(i);
            });
        }catch(AggregateException ex)when(ex.Flatten().InnerExceptions.All(e=>e is SimulationFault)){
            throw new SimulationFault(ex.Flatten().InnerExceptions[0].Message);
        }
    }
    // A direct force reference for exactly the same frozen positions and softening length.
    public ForceAudit Audit(double theta,int maxTargets=2048,bool? quadrupole=null,Action<int,V,V>? record=null,CancellationToken stop=default,
        Action<int,V,V,V,int>? trace=null)
        =>Scan([theta],maxTargets,quadrupole,stop,record,trace)[0];
    // All candidates use the same targets and a single direct sum. The time
    // in each row measures a new tree build and serial target traversal.
    public ForceAudit[] Scan(double[] angles,int maxTargets=2048,bool? quadrupole=null,CancellationToken stop=default)
        =>Scan(angles,maxTargets,quadrupole,stop,null,null);
    private ForceAudit[] Scan(double[] angles,int maxTargets,bool? quadrupole,CancellationToken stop,Action<int,V,V>? record,
        Action<int,V,V,V,int>? trace)
    {
        if(!Law.Standard||Law.P!=2||Law.SignedPairs)throw new SimulationFault("误差复核要求平方反比引力，允许非零软化。");
        if(angles.Length is <1 or >32||angles.Any(theta=>!(theta is >=.05 and <=1))||maxTargets<1)throw new ArgumentOutOfRangeException(nameof(angles));
        if(Bodies.Count<2)throw new SimulationFault("至少需要两颗天体。");
        var order=Enumerable.Range(0,Bodies.Count).Where(i=>Bodies[i].Mode==Gravity.Mutual).ToArray();
        if(order.Length==0)throw new SimulationFault("请先选择至少一个双向引力源。");
        var targets=Enumerable.Range(0,Bodies.Count).Where(i=>Bodies[i].Mode!=Gravity.None).ToArray();
        bool higher=quadrupole??Quadrupole;
        var x=Bodies.Select(b=>b.R).ToArray();
        int count=Math.Min(targets.Length,maxTargets);
        var reference=new V[count];
        var time=Stopwatch.GetTimestamp();
        for(int i=0;i<count;i++){
            if((i&15)==0)stop.ThrowIfCancellationRequested();
            int k=targets[(int)((long)i*targets.Length/count)];
            if(Law.G==0)continue;
            foreach(int b in order){
                if(b==k)continue;
                V d=x[b]-x[k];double r2=d.L2+Law.Soft*Law.Soft;
                if(r2<=0)throw new SimulationFault("同位置天体无法定义加速度。");
                reference[i]+=d*(Bodies[b].Mass*(Law.G/(r2*Math.Sqrt(r2))));
            }
        }
        double directMs=Stopwatch.GetElapsedTime(time).TotalMilliseconds;
        return angles.Select(Evaluate).ToArray();
        ForceAudit Evaluate(double theta)
        {
            stop.ThrowIfCancellationRequested();
            var tree=new GravityTree();
            var relative=new double[count];int nr=0;
            double sq=0,norm=0,peak=0,rel=0,total=0;V residual=default;
            var samples=new V[count];var initial=new V[count];var level=new int[count];
            var start=Stopwatch.GetTimestamp();
            tree.Construct(Bodies,x,order,Law,theta,Planar,higher);
            for(int i=0;i<count;i++){
                if((i&63)==0)stop.ThrowIfCancellationRequested();
                samples[i]=tree.Evaluate(targets[(int)((long)i*targets.Length/count)],out initial[i],out level[i]);
            }
            double treeMs=Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            double initialPeak=0,initialSq=0;int refined=0,deep=0;
            for(int i=0;i<count;i++){
                int k=targets[(int)((long)i*targets.Length/count)];
                var test=samples[i];
                record?.Invoke(Bodies[k].Id,reference[i],test);
                trace?.Invoke(Bodies[k].Id,reference[i],test,initial[i],level[i]);
                if(level[i]>1)refined++;
                if(level[i]==4)deep++;
                var prior=initial[i]-reference[i];initialSq+=prior.L2;
                if(reference[i].Length>0)initialPeak=Math.Max(initialPeak,prior.Length/reference[i].Length);
                var err=(test-reference[i]).Length;
                peak=Math.Max(peak,err);norm+=reference[i].L2;sq+=err*err;
                if(reference[i].Length>0){relative[nr]=err/reference[i].Length;rel=Math.Max(rel,relative[nr++]);}
                if(Bodies[k].Mode!=Gravity.Mutual)continue;
                residual+=test*Bodies[k].Mass;total+=test.Length*Bodies[k].Mass;
            }
            if(!double.IsFinite(sq+norm+total+residual.L2+rel+initialSq+initialPeak))throw new SimulationFault("加速度超出可复核范围。");
            Array.Sort(relative,0,nr);
            return new(count,order.Length,Bodies.Count,theta,norm==0?-1:Math.Sqrt(sq/norm),peak,nr>0?rel:-1,directMs,treeMs,
                count==targets.Length&&total>0?residual.Length/total:-1,higher,nr==0?-1:relative[(int)Math.Ceiling(nr*.95)-1],nr,
                refined,deep,nr==0?-1:initialPeak,norm==0?-1:Math.Sqrt(initialSq/norm));
        }
    }
}

public static class OpeningScan
{
    public static double[] Candidates=>[.20,.30,.40,.55,.70,.85];
    public static ForceAudit? Suggest(IEnumerable<ForceAudit> rows,double rms,double p95)
    {
        if(!(rms>=0&&p95>=0&&double.IsFinite(rms+p95)))throw new ArgumentOutOfRangeException(nameof(rms));
        return rows.Where(r=>r.RelativeRms>=0&&r.RelativeRms<=rms&&r.P95Relative>=0&&r.P95Relative<=p95)
            .OrderByDescending(r=>r.Opening).FirstOrDefault();
    }
}
