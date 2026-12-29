using System.Diagnostics;

namespace Aether;

// One timestamp per callback. The first callback establishes the origin.
// A second clock read during setup may equal the origin on a fast machine.
internal sealed class FrameIntervals
{
    internal readonly record struct Pause(int frame,double milliseconds);
    private TimeSpan _lastPause;
    public List<Pause> Pauses {get;}=new(16);
    private long? _origin;
    private long _last;
    public List<double> Milliseconds {get;}=new(8192);
    public long ElapsedTicks=>_last-_origin.GetValueOrDefault();
    public double Record()
    {
        long now=Stopwatch.GetTimestamp();
        // The runtime's cumulative value is sampled only in verification
        // modes. Correlation with a slow frame does not establish its cause.
        var pause=GC.GetTotalPauseDuration();
        if(_origin==null)_origin=now;
        else{
            Milliseconds.Add((now-_last)*1000.0/Stopwatch.Frequency);
            if(pause>_lastPause)Pauses.Add(new(Milliseconds.Count,(pause-_lastPause).TotalMilliseconds));
        }
        _lastPause=pause;
        _last=now;
        return (double)ElapsedTicks/Stopwatch.Frequency;
    }
    public bool Complete=>Milliseconds.Count>0&&Milliseconds.TrueForAll(t=>t>0&&double.IsFinite(t))&&
        Math.Abs(Milliseconds.Sum()-ElapsedTicks*1000.0/Stopwatch.Frequency)<1e-5;
}
