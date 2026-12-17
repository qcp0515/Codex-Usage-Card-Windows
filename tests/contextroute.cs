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
