using System;
using System.IO;
using System.Text;

class TestContextReader {
    static string Event(long used){
        return "{\"timestamp\":\"today\",\"ordinal\":4,\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":99999},\"last_token_usage\":{\"total_tokens\":"+used+"},\"model_context_window\":1000}}}\n";
    }
    static void Expect(ContextReader reader,string file,long used){
        var r=reader.Read(file);
        if(used<0?r!=null:r==null || r.Used!=used || r.Window!=1000)
            throw new Exception("Expected "+used);
    }
    static void Main(){
        string dir=Path.Combine("work","ctxread",Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string a=Path.Combine(dir,"a.jsonl"),b=Path.Combine(dir,"b.jsonl");
        var reader=new ContextReader();
        Expect(reader,a,-1);
        File.WriteAllText(a,Event(37));
        Expect(reader,a,37);
        File.WriteAllText(b,Event(11));
        Expect(reader,b,11);
        File.AppendAllText(a,Event(81));
        Expect(reader,b,11);
        Expect(reader,a,81);
        File.AppendAllText(a,Event(45).TrimEnd());
        Expect(reader,a,81);
        File.AppendAllText(a,"\n");
        Expect(reader,a,45);
        File.AppendAllText(a,"{\"type\":\"token_usage_record\",\"payload\":{\"usage\":{\"total_tokens\":888}}}\n");
        Expect(reader,a,45);
        File.AppendAllText(a,"{\"type\":\"compacted\",\"payload\":{}}\n");
        Expect(reader,a,-1);
        File.AppendAllText(a,Event(25));
        Expect(reader,a,25);
        File.WriteAllText(a,Event(9));
        Expect(reader,a,9);
        File.AppendAllText(a,"{\"type\":\"event_msg\",\"payload\":{\"type\":\"context_compacted\"}}\n");
        Expect(reader,a,-1);
        using(var f=File.Create(b)){
            f.SetLength(3000000);
            f.Position=3000000;
            var bytes=Encoding.UTF8.GetBytes("\n"+Event(999));
            f.Write(bytes,0,bytes.Length);
        }
        Expect(reader,b,999);
        Console.WriteLine("PASS selection, background append, partial record, compaction, truncation and bounded tail");
    }
}
