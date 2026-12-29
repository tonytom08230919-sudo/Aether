namespace Aether.Physics;

public readonly record struct Separation(double Time,double Position,double Velocity);

public static class ComparisonSeries
{
    // Independent decimation and a restarted log after an edit may produce
    // different populations of samples. Only exact clock matches are comparable.
    public static IEnumerable<Separation> Aligned(IReadOnlyList<Sample> a,IReadOnlyList<Sample> b)
    {
        int i=0,j=0;
        while(i<a.Count&&j<b.Count){
            var p=a[i];var q=b[j];
            if(p.Time<q.Time){i++;continue;}
            if(p.Time>q.Time){j++;continue;}
            yield return new(p.Time,(q.R-p.R).Length,(q.U-p.U).Length);
            i++;j++;
        }
    }
}
