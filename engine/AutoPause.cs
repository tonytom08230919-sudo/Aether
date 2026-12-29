using Aether.Physics;
using Godot;

namespace Aether;

public partial class Main
{
    private static readonly string[] Stops=["指定步","指定时刻","接触","近遇","近心点","远心点","公转","捕获","逃逸"];
    private sealed record StopRule(int Kind,long Step,double Time,int Group)
    {
        public string Label=>Kind switch{0=>"第 "+Step+" 步",1=>"t ≥ "+Num(Time,4)+" T",_=>"下次"+Stops[Kind]};
        public bool Match(World[] worlds,out string reason)
        {
            reason=Label;
            if(Kind==0)return worlds[0].Steps>=Step;
            if(Kind==1)return worlds[0].Time>=Time;
            for(int i=0;i<worlds.Length;i++){
                if(Group!=-1&&i!=Group)continue;
                var w=worlds[i];
                for(int j=w.Events.Count-1;j>=0&&w.Events[j].Step==w.Steps;j--){
                    var item=w.Events[j];
                    if(Kind==2?!item.ContactEvent:item.Kind!=Stops[Kind])continue;
                    reason=(worlds.Length>1?w.Name+" 组 · ":"")+item.Kind;return true;
                }
            }
            return false;
        }
    }
    private StopRule? _alarm;
    private int _alarmMode,_alarmGroup;
    private double _alarmTime;
    private long _alarmStep;
    private void OpenAlarm(){Modal("timeline");_historyTab=3;}
    private void ResetAlarmForm()
    {
        _alarmMode=_alarm?.Kind??0;
        _alarmStep=_alarm?.Step??W.Steps+1000;
        _alarmTime=_alarm?.Time??W.Time+1000*W.Dt;
        _alarmGroup=_alarm?.Group??_sim.Active;
    }
    private void Arm()
    {
        if(_creating!=null)throw new SimulationFault("请先完成或取消放置。");
        if(_alarmMode==0&&_alarmStep<=W.Steps||_alarmMode==1&&_alarmTime<=W.Time)
            throw new SimulationFault("请选择当前时刻之后的目标。");
        if(_sim.Reviewing&&(_alarmMode==0&&_alarmStep>History.Steps||_alarmMode==1&&_alarmTime>History.Time))
            throw new SimulationFault("目标超过回放终点。请先回到最新，再设置自动暂停。");
        Dismiss(false);CancelTarget();TogglePlay();
        if(!_paused)_alarm=new(_alarmMode,_alarmStep,_alarmTime,_alarmGroup);
    }
    private bool CheckAlarm()
    {
        if(_alarm==null||!_alarm.Match(_sim.Worlds,out var reason))return false;
        Pause();CancelTarget();
        Notice($"自动暂停   ·   {reason}     第 {W.Steps} 步    {Clock(W.Time,8)}",5);
        return true;
    }
    private void AlarmPanel(float x,float y,float w)
    {
        Txt("在下一次满足条件时停下",x,y+21,18,TextInk,w,HorizontalAlignment.Left,_bold);
        if(_alarm!=null)Right("已启用  ·  "+_alarm.Label,x+w,y+21,14,Blue,342);
        float width=(w+9)/5;
        for(int i=0;i<Stops.Length;i++){
            var n=i;
            Button(R(x+(i%5)*width,y+52+(i/5)*51,width-9,42),"stopKind"+i,Stops[i],()=>_alarmMode=n,n==_alarmMode);
        }
        Box(R(x,y+169,w,169),Sheet,14,Edge);
        float col=x+24;float max=w-48;
        if(_alarmMode==0){
            Row(col,y+205,max,"暂停步号",_alarmStep.ToString(),"stopStep",()=>Numeric("暂停步号",_alarmStep,n=>{
                if(n!=Math.Truncate(n))throw new ArgumentException("请输入整数步号。");
                _alarmStep=(long)n;
            },W.Steps+1,9e15,"步号是从实验开始累计的计算步数。"));
        }else if(_alarmMode==1){
            Row(col,y+205,max,"暂停时刻",Clock(_alarmTime,10),"stopTime",()=>Numeric("暂停时刻  ·  "+Units.Time,
                _alarmTime*Units.TimeFactor,n=>_alarmTime=n/Units.TimeFactor,Math.BitIncrement(W.Time)*Units.TimeFactor,1e32,
                "将在达到或超过此时刻的第一个完整步暂停。"));
        }else if(Multi){
            Txt("触发范围",col,y+205,15,Soft);
            Segments(R(col+max-418,y+185,418,40),"stopGroup",["任意组",.._sim.Worlds.Select(g=>g.Name+" 组")],_alarmGroup+1,n=>_alarmGroup=n-1);
        }else Txt("触发事件   ·   "+Stops[_alarmMode],col,y+205,16,Blue);
        Stroke(col,y+237,col+max,y+237,Line);
        string hint=_alarmMode switch{
            0=>"当前为第 "+W.Steps+" 步。即使高速连续运行，也会停在指定的计算步。",
            1=>"当前为 "+Clock(W.Time,9)+"。将在达到或超过目标的第一个完整步暂停。",
            2=>"在记录弹性碰撞、非弹性碰撞、合并或破碎后停下。忽略碰撞的组不会触发接触暂停。",
            3=>"当球心距进入近遇范围，且模拟记录了近遇时暂停。",
            _=>"使用实验的轨道事件。请先确认所跟踪的天体和轨道条件。"
        };
        TextBlock(hint+"  若事件一直没有发生，可按空格手动暂停。",col,y+268,max,15,Soft,25,2);
        Txt(_sim.Reviewing?"回放到最新记录时也会暂停。":"本次生效，切换时间线、回溯或修改实验时取消。",x,y+396,14,Dim,w-379);
        if(_alarm!=null)Button(R(x+w-359,y+374,160,44),"stopClear","取消自动暂停",()=>{_alarm=null;Dismiss();});
        Button(R(x+w-186,y+374,186,44),"armStop","设置并播放",Arm,icon:"play",primary:true);
    }
}
