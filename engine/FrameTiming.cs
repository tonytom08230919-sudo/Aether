using Godot;
using System.Runtime.InteropServices;

namespace Aether;

// On Windows 11 a covered window can lose the timer resolution already
// requested by Godot. During active rendering honor that request in this
// process only. Do not change other QoS flags, the system clock or physics.
internal sealed class FrameTiming
{
    private const int PowerThrottling=4;
    private const uint IgnoreTimerResolution=4;
    [StructLayout(LayoutKind.Sequential)]
    private struct Policy
    {
        public uint Version,ControlMask,StateMask;
    }
    [DllImport("kernel32.dll",ExactSpelling=true)]
    private static extern bool GetProcessInformation(nint process,int kind,ref Policy policy,uint length);
    [DllImport("kernel32.dll",ExactSpelling=true)]
    private static extern bool SetProcessInformation(nint process,int kind,in Policy policy,uint length);

    private Policy _prior;
    internal bool Honored {get;private set;}
    internal void SetActive(bool active)
    {
        Engine.MaxFps=active?120:24;
        if(!active){Restore();return;}
        if(Honored||!OperatingSystem.IsWindowsVersionAtLeast(10,0,22000))return;
        _prior=new Policy{Version=1};
        var size=(uint)Marshal.SizeOf<Policy>();
        if(!GetProcessInformation(-1,PowerThrottling,ref _prior,size))return;
        var adjusted=_prior;
        adjusted.ControlMask|=IgnoreTimerResolution;
        adjusted.StateMask&=~IgnoreTimerResolution;
        Honored=SetProcessInformation(-1,PowerThrottling,in adjusted,size);
    }
    internal void Restore()
    {
        if(!Honored)return;
        if(SetProcessInformation(-1,PowerThrottling,in _prior,(uint)Marshal.SizeOf<Policy>()))Honored=false;
    }
}
