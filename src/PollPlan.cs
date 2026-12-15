using System;

internal sealed class PollPlan {
    public int Active {get;private set;}
    public bool KeepSession {get{return Active>0 || final!=DateTime.MaxValue;}}
    DateTime final=DateTime.MaxValue, scheduled=DateTime.MinValue, reset=DateTime.MaxValue;
    DateTime retry=DateTime.MinValue;
    bool forced;
    public PollPlan(){Active=-1;}
    public void Force(){forced=true;}
    public void Observe(int tasks,DateTime now){
        if(tasks==Active)return;
        if(tasks>0){
            final=DateTime.MaxValue;
            if(Active<=0)scheduled=now;
        }else if(tasks==0 && Active>0){
            final=now.AddSeconds(5);
        }else if(tasks<0){
            final=DateTime.MaxValue;
            if(scheduled>now.AddSeconds(30))scheduled=now.AddSeconds(30);
        }
        Active=tasks;
    }
    public bool Due(DateTime now,bool minimized){
        if(forced)return true;
        if(now<retry)return false;
        if(final!=DateTime.MaxValue)return now>=final;
        return now>=reset || ((Active!=0 || !minimized) && now>=scheduled);
    }
    public void Begin(DateTime now){
        forced=false;
        if(now>=final)final=DateTime.MaxValue;
        scheduled=now.AddSeconds(Active>0?10:Active==0?60:30);
        reset=DateTime.MaxValue;
        retry=DateTime.MinValue;
    }
    public void ResetDue(DateTime time){if(time<reset)reset=time;}
    public void Failed(DateTime time){
        retry=scheduled=time;
    }
}
