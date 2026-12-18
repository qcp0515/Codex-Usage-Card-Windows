using System;
class PlanTests{
 static DateTime T(int n){return new DateTime(2026,12,15).AddSeconds(n);}
 static void Check(bool ok){if(!ok)throw new Exception();}
 static int Main(){
 try{
 var p=new PollPlan();
 p.Observe(0,T(0));Check(p.Due(T(0),false));p.Begin(T(0));
 Check(!p.Due(T(59),false)&&!p.Due(T(60),true)&&p.Due(T(60),false));
 p.Observe(1,T(61));Check(p.Due(T(61),true));p.Begin(T(61));
 p.Observe(2,T(63));p.Observe(1,T(65));Check(!p.Due(T(70),true)&&p.Due(T(71),true)&&p.KeepSession);
 p.Begin(T(71));p.Observe(0,T(72));Check(!p.Due(T(76),true)&&p.Due(T(77),true));p.Begin(T(77));
 Check(p.KeepSession&&!p.Due(T(86),true)&&p.Due(T(87),true));p.Begin(T(87));
 Check(!p.KeepSession&&!p.Due(T(146),false)&&p.Due(T(147),false));
 var q=new PollPlan();q.Observe(1,T(0));q.Observe(0,T(2));q.Begin(T(9));
 Check(!q.Due(T(16),true)&&q.Due(T(17),true));
 q.Observe(1,T(12));q.Begin(T(12));Check(!q.Due(T(17),true)&&q.Due(T(22),true));
 p.Observe(1,T(138));p.Begin(T(138));p.Observe(0,T(139));p.Observe(1,T(140));Check(p.Due(T(140),true));p.Begin(T(140));Check(!p.Due(T(144),true));
 p.Failed(T(230));p.Observe(0,T(147));Check(!p.Due(T(200),false)&&p.Due(T(230),true));p.Begin(T(230));
 p.ResetDue(T(240));Check(p.Due(T(240),true));p.Begin(T(240));p.Observe(-1,T(242));Check(!p.Due(T(271),true)&&p.Due(T(272),true));
 Console.WriteLine("PASS idle active parallel abort resume backoff reset fallback");return 0;
 }catch{return 1;}}
}
