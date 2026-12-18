using System;
using System.IO;
using System.Reflection;
using System.Web.Script.Serialization;

class QuotaWindows
{
    // Exercise the wire format without starting a CLI or touching any account.
    static readonly Func<object, Quota.Window[]> Parse =
        (Func<object, Quota.Window[]>)Delegate.CreateDelegate(typeof(Func<object, Quota.Window[]>),
            typeof(Quota).GetMethod("Parse", BindingFlags.NonPublic | BindingFlags.Static));

    static Quota.Window[] Read(object result)
    {
        var json = new JavaScriptSerializer();
        return Parse(json.DeserializeObject(json.Serialize(result)));
    }

    static void Check(bool condition, string name)
    {
        if (!condition) throw new Exception("FAIL " + name);
        Console.WriteLine("PASS " + name);
    }

    static void Main()
    {
        var week = new { windowDurationMins = 10080, usedPercent = 35, resetsAt = 2000000000 };
        var shortLimit = new { windowDurationMins = 300, usedPercent = 100, resetsAt = 1999999000 };
        var bad = new { windowDurationMins = 0, usedPercent = 0 };
        var single = new { planType = "pro", primary = week, secondary = (object)null };
        var dual = new { planType = "pro", primary = week, secondary = shortLimit };
        var w = Read(new { rateLimits = single });
        Check(w.Length == 1 && w[0].Minutes == 10080 && w[0].Remaining == 65 &&
              w[0].Reset == week.resetsAt, "weekly primary only");

        w = Read(new { rateLimits = new { planType = "plus", secondary = week } });
        Check(w.Length == 1 && w[0].Minutes == 10080, "secondary only, no inferred 5h");

        w = Read(new { rateLimits = dual });
        Check(w.Length == 2 && w[0].Minutes == 300 && w[0].Remaining == 0 &&
              w[1].Minutes == 10080, "same plan, two periods sorted, zero remaining still valid");

        w = Read(new { rateLimits = dual, rateLimitsByLimitId = new { codex = single } });
        Check(w.Length == 1 && w[0].Minutes == 10080, "Codex bucket overrides fallback");

        w = Read(new { rateLimits = new { primary = shortLimit, secondary = bad } });
        Check(w.Length == 1 && w[0].Minutes == 300, "ignore invalid secondary");

        foreach (string plan in new[]{"free","go","plus","pro","business","enterprise","edu","unknown"}) {
            var period=new { windowDurationMins=43200, usedPercent=15, resetsAt=2000000000 };
            w=Read(new { rateLimits=new { planType=plan, primary=period } });
            Check(w[0].Minutes==43200 && w[0].Reset==period.resetsAt &&
                  (plan=="unknown"?w[0].Plan==null:w[0].Plan.ToLowerInvariant()==plan), "plan and independent period "+plan);
        }
        w=Read(new { rateLimits=dual, rateLimitsByLimitId=new { codex=new { primary=week } } });
        Check(w[0].Plan=="Pro" && w.Length==1,"plan fallback without mixing windows");
        try { Read(new { rateLimits = new { primary = bad, secondary = (object)null } }); }
        catch (InvalidDataException) { Console.WriteLine("PASS no valid windows"); return; }
        throw new Exception("FAIL no valid windows");
    }
}
