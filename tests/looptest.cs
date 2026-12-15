using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
class LoopTest {
 static int Main(string[] args) {
  if(args.Length>0 && args[0]=="app-server") {
    Console.ReadLine();
    Console.WriteLine(@"{""id"":1,""result"":{}}");Console.ReadLine();
    for(int i=2; ;i++){
     var l=Console.ReadLine(); if(l==null)return 0;
     if(!l.Contains("\"id\":"+i+","))return 1;
     var mode=Environment.GetEnvironmentVariable("MOCK");
     if(mode=="hang"){Thread.Sleep(10000);return 1;}
     if(mode=="retry" && i%2==0){Console.WriteLine(@"{""id"":"+i+@",""error"":{""message"":""error sending request""}}");continue;}
     if(mode=="unauth"){Console.WriteLine(@"{""id"":"+i+@",""error"":{""message"":""401""}}");continue;}
     Console.WriteLine(@"{""id"":"+i+@",""result"":{""rateLimits"":{""primary"":{""usedPercent"":25,""windowDurationMins"":300}}}}");
    }
  }
  string exe=Assembly.GetExecutingAssembly().Location;
  var s=new Quota.Session(); var f=typeof(Quota.Session).GetField("child",BindingFlags.Instance|BindingFlags.NonPublic);
  Environment.SetEnvironmentVariable("MOCK","unauth");
  try{ s.ReadAsync(exe).GetAwaiter().GetResult();return 1;} catch(Exception e){Console.WriteLine(Quota.Describe(e));}
  if(f.GetValue(s)!=null)return 2;
  Environment.SetEnvironmentVariable("MOCK","retry");
  for(int i=0;i<2;i++){if(s.ReadAsync(exe).GetAwaiter().GetResult()[0].Remaining!=75)return 3;}
  s.Dispose();Console.WriteLine("restart, retry and unique ids passed");
  s=new Quota.Session();
  Environment.SetEnvironmentVariable("MOCK","hang");
  var task=s.ReadAsync(exe);Thread.Sleep(350);
  int pid=((Process)f.GetValue(s)).Id;
  var sw=Stopwatch.StartNew();s.Dispose();Console.WriteLine("dispose ms="+sw.ElapsedMilliseconds);
  try{task.GetAwaiter().GetResult();return 4;}catch(OperationCanceledException){Console.WriteLine("cancel ms="+sw.ElapsedMilliseconds);}
  try{Process.GetProcessById(pid);return 5;}catch(ArgumentException){Console.WriteLine("child closed");}
  return 0;
 }
}

