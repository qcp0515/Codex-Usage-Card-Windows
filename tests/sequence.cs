using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Reflection;
class Sequence{
 static string E(string t,string id){return "{\"type\":\"event_msg\",\"payload\":{\"type\":\""+t+"\",\"turn_id\":\""+id+"\"}}\n";}
 static int Main(string[] args){
 var dir=Path.Combine("work/dynamic",Guid.NewGuid().ToString());Directory.CreateDirectory(dir);
 string a=dir+"/a.jsonl",b=dir+"/b.jsonl";var p=new PollPlan();var s=new Quota.Session();
 File.WriteAllText(a,E("task_started","A"));int phase=0,hits=0,pid=0;double start=0,finished=0;
 using(var m=new TurnMonitor(dir)){
 var clock=Stopwatch.StartNew();
 while(clock.Elapsed.TotalSeconds<33){
 var now=DateTime.UtcNow;double t=clock.Elapsed.TotalSeconds;
 if(t>2 && phase==0){File.WriteAllText(b,E("task_started","B"));phase++;}
 if(t>5 && phase==1){File.AppendAllText(a,E("turn_aborted","A"));phase++;}
 if(t>12 && phase==2){File.AppendAllText(b,E("task_complete","B"));phase++;}
 int n=m.Count;
 if(n!=-2 && n!=p.Active){p.Observe(n,now);if(n==0)finished=t;Console.WriteLine("{0:F1}s count={1}",t,n);}
 if(n!=-2 && p.Due(now,true)){
 p.Begin(now);hits++;
 var w=s.ReadAsync(Path.GetFullPath("work/quota/looptest.exe")).GetAwaiter().GetResult();
 var proc=(Process)typeof(Quota.Session).GetField("child",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(s);
 if(pid!=0 && pid!=proc.Id)return 2;
 pid=proc.Id;Console.WriteLine("{0:F1}s query {1} pid {2}",t,hits,pid);
 if(hits==1)start=t;
 if(hits==2 && Math.Abs(t-start-10)>1.5)return 3;
 if(hits==3 && (!p.KeepSession||finished==0||t-finished<4.99||t-finished>6.5))return 4;
 if(hits==4){
 if(p.KeepSession||finished==0||t-finished<14.99||t-finished>16.5)return 6;
 var check=Process.GetProcessById(pid);s.Dispose();Console.WriteLine("released="+check.WaitForExit(2600));return check.HasExited?0:5;
 }
 }
 Thread.Sleep(60);
 }
 }
 s.Dispose();return 1;}
}

