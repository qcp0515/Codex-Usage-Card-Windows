using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Isolated SQLite fixtures only. Never touch the user's actual databases.
static class ContextRouteTests {
    [DllImport("winsqlite3.dll")] static extern int sqlite3_open16([MarshalAs(UnmanagedType.LPWStr)]string path,out IntPtr db);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr callback,IntPtr arg,IntPtr error);
    [DllImport("winsqlite3.dll")] static extern int sqlite3_close(IntPtr db);
    static void Exec(IntPtr db,string sql){
        if(sqlite3_exec(db,Encoding.UTF8.GetBytes(sql+"\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)!=0)
            throw new Exception("Fixture setup failed");
    }
    static void Expect(ContextRoute reader,string expected,string scenario){
        if(reader.CurrentPath()!=expected)throw new Exception(scenario);
        Console.WriteLine("PASS "+scenario);
    }
    static void Main(){
        string home=Path.GetFullPath(Path.Combine("work","ctxroute","test-"+Guid.NewGuid().ToString("N")));
        string logs=Directory.CreateDirectory(Path.Combine(home,"sessions")).FullName;
        string a=Guid.NewGuid().ToString(),b=Guid.NewGuid().ToString();
        string first=Path.Combine(logs,"rollout-"+a+".jsonl");
        string second=Path.Combine(logs,"rollout-"+b+".jsonl");
        var reader=new ContextRoute(home);
        Expect(reader,null,"missing databases");
        if(Directory.GetFiles(home).Length!=0)throw new Exception("Reader created a database");
        IntPtr settings=IntPtr.Zero,state=IntPtr.Zero;
        try{
            if(sqlite3_open16(Path.Combine(home,".codex-global-state.sqlite"),out settings)!=0 ||
               sqlite3_open16(Path.Combine(home,"state_5.sqlite"),out state)!=0)throw new Exception("Fixture open failed");
            Exec(settings,"CREATE TABLE settings(scope,key,value); INSERT INTO settings VALUES('a','desktop-last-route-v1','{}')");
            Exec(state,"CREATE TABLE threads(id,rollout_path)");
            foreach(string id in new[]{a,b}){
                string path=Path.Combine(logs,"rollout-"+id+".jsonl");
                Exec(state,"INSERT INTO threads VALUES('"+id+"','\\\\?\\"+path.Replace("'","''")+"')");
            }
            Action<string> select=route=>Exec(settings,"UPDATE settings SET value='{\"route\":\""+route+"\"}'");
            select("/local/"+a);
            Expect(reader,null,"rollout pending");
            File.WriteAllText(first,"");File.WriteAllText(second,"");
            Expect(reader,first,"A");
            Action<bool,string,string> panel=(open,active,kind)=>{
                Exec(settings,"DELETE FROM settings WHERE key LIKE 'thread-tab-routes-v1:%'");
                string tabs=@"{""topology"":{""right"":{""open"":"+ (open?"true":"false") +@", ""activeTabId"":"""+active+@"""}},""routes"":[{""tabId"":""1"",""kind"":"""+kind+@"""},{""tabId"":""2"",""kind"":""browser""}]}";
                Exec(settings,"INSERT INTO settings VALUES('a','thread-tab-routes-v1:"+a+"','"+tabs+"')");
            };
            panel(true,"1","local-side-chat");
            if(reader.RightPanelOpen(reader.CurrentId())!=true || reader.RightPanelOpen(b)!=false)throw new Exception("side");
            panel(true,"2","local-side-chat");
            if(reader.RightPanelOpen(a)!=true)throw new Exception("browser");
            foreach(string kind in new[]{"file","subagents","future-tab"}){
                panel(true,"1",kind);
                if(reader.RightPanelOpen(a)!=true)throw new Exception(kind);
            }
            panel(true,"","unknown");
            if(reader.RightPanelOpen(a)!=true)throw new Exception("no active tab");
            panel(false,"1","local-side-chat");
            if(reader.RightPanelOpen(a)!=false)throw new Exception("closed");
            panel(true,"1","workspace-new-tab");
            if(reader.RightPanelOpen(a)!=true)throw new Exception("empty");
            Exec(settings,"DELETE FROM settings WHERE key LIKE 'thread-tab-routes-v1:%'");
            Console.WriteLine("PASS side chat, browser, file, subagents, unknown, closed and blank panels");
            // Stay on the new chat from creation through the first usage event.
            Action<string> direct=route=>Exec(settings,"UPDATE settings SET value='\""+route+"\"'");
            direct("/local/client-new-thread:"+b);
            Expect(reader,null,"temporary route never reuses A");
            direct("/local/"+b);
            Expect(reader,second,"new chat before first usage");
            var counts=new ContextReader();
            if(counts.Read(reader.CurrentPath())!=null)throw new Exception("expected no data yet");
            File.AppendAllText(second,"{\"type\":\"event_msg\",\"payload\":{\"type\":\"token_count\",\"info\":{\"last_token_usage\":{\"total_tokens\":26539},\"model_context_window\":258400}}}\n");
            File.AppendAllText(first,"background write");
            var usage=counts.Read(reader.CurrentPath());
            if(usage==null || usage.Used!=26539 || usage.Window!=258400)throw new Exception("first usage");
            Console.WriteLine("PASS first usage without sidebar navigation");
            direct("/new");
            Expect(reader,null,"blank chat");
            select("/local/"+b);
            File.AppendAllText(first,"background activity");
            Expect(reader,second,"B while A is writing");
            select("/local/"+a);
            Expect(reader,first,"return to A");
            Exec(settings,"BEGIN EXCLUSIVE");
            Expect(reader,null,"database busy");
            Exec(settings,"ROLLBACK");
            select("/new");
            Expect(reader,null,"new thread");
            select("/local/"+b);
            Exec(settings,"INSERT INTO settings VALUES('b','desktop-last-route-v1','{}')");
            Expect(reader,null,"multiple profiles");
        }finally{
            if(settings!=IntPtr.Zero)sqlite3_close(settings);
            if(state!=IntPtr.Zero)sqlite3_close(state);
        }
    }
}
