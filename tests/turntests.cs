using System;
using System.IO;
using System.Threading;
class Tests {
 static TurnMonitor m;
 static void Expect(int n,string msg){
    for(int i=0;i<50 && m.Count!=n;i++) Thread.Sleep(100);
    if(m.Count!=n){Console.WriteLine("FAILED "+msg+" count "+m.Count);Environment.Exit(2);}
    Console.WriteLine(msg+" "+n);
 }
 static string E(string type,string id){return "{\"timestamp\":\"2026\",\"ordinal\":1,\"type\":\"event_msg\",\"payload\":{\"type\":\""+type+"\",\"turn_id\":\""+id+"\"}}\n";}
 static void Main(){
    string d="work/dynamic/"+Guid.NewGuid();Directory.CreateDirectory(d);
    string a=d+"/a.jsonl",b=d+"/b.jsonl";
    File.WriteAllText(a,E("task_started","aa")+new string('x',2500000)+"\n");
    using(m=new TurnMonitor(d)){
     Expect(1,"start midtask");
     File.WriteAllText(b,E("task_started","bb"));Expect(2,"parallel");
     File.AppendAllText(a,E("turn_aborted","aa"));Expect(1,"abort one");
     File.AppendAllText(a,E("task_started","cc")+E("task_complete","aa"));Expect(2,"late complete");
     File.AppendAllText(b,E("task_complete","bb"));Expect(1,"finish one");
     var e=E("turn_aborted","cc");File.AppendAllText(a,e.Substring(0,38));Thread.Sleep(800);Expect(1,"partial");
     File.AppendAllText(a,e.Substring(38));Expect(0,"all stopped");
     File.AppendAllText(a,E("task_started","dd"));Expect(1,"restart");File.WriteAllText(a,E("task_complete","dd"));Expect(0,"truncate");
    }
 }
}
