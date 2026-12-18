using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

// Called by a single background poller. Only the selected local route is authoritative.
internal sealed class ContextRoute {
    readonly string root;
    readonly byte[] settings,threads;
    readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16384,RecursionLimit=16};
    string cachedId,cachedPath;
    sealed class Location {public string route {get;set;}}

    public ContextRoute(string home){
        root=Path.GetFullPath(Path.Combine(home,"sessions"))+Path.DirectorySeparatorChar;
        settings=Encoding.UTF8.GetBytes(Path.Combine(home,".codex-global-state.sqlite")+"\0");
        threads=Encoding.UTF8.GetBytes(Path.Combine(home,"state_5.sqlite")+"\0");
    }
    sealed class Panel {public bool open {get;set;} public string activeTabId {get;set;}}
    sealed class Layout {public Panel right {get;set;}}
    sealed class Tab {public string kind {get;set;} public string tabId {get;set;}}
    sealed class Tabs {public Layout topology {get;set;} public Tab[] routes {get;set;}}

    internal bool? SideChat(string id){
        Guid key;
        if(!Guid.TryParseExact(id,"D",out key))return false;
        try{
            string raw=Single(settings,"SELECT CASE count(*) WHEN 0 THEN '{}' WHEN 1 THEN value END FROM settings WHERE key='thread-tab-routes-v1:"+key+"'");
            if(raw==null)return null;
            if(raw.IndexOf("local-side-chat",StringComparison.Ordinal)<0 &&
               raw.IndexOf("workspace-new-tab",StringComparison.Ordinal)<0)return false;
            var data=json.Deserialize<Tabs>(raw);
            if(data==null || data.topology==null || data.routes==null)return false;
            var panel=data.topology.right;
            if(panel==null || !panel.open || string.IsNullOrEmpty(panel.activeTabId))return false;
            foreach(var tab in data.routes)
                if(tab!=null && tab.tabId==panel.activeTabId)
                    return tab.kind=="local-side-chat" || tab.kind=="workspace-new-tab";
            return false;
        }catch(Exception){return null;}
    }
    internal string CurrentId(){
        try{
            // No way to disambiguate routes belonging to different accounts. Fail closed.
            string raw=Single(settings,"SELECT value FROM settings WHERE key='desktop-last-route-v1' LIMIT 2");
            if(string.IsNullOrEmpty(raw))return null;
            // A newly created chat stores a JSON string. Sidebar navigation
            // stores an object with the same route and additional row metadata.
            raw=raw.Trim();
            string route;
            if(raw.StartsWith("\"",StringComparison.Ordinal))route=json.Deserialize<string>(raw);
            else if(raw.StartsWith("{",StringComparison.Ordinal))route=json.Deserialize<Location>(raw).route;
            else return null;
            const string prefix="/local/";
            if(route==null || route.Length!=prefix.Length+36 ||
               !route.StartsWith(prefix,StringComparison.Ordinal))return null;
            Guid guid;
            if(!Guid.TryParseExact(route.Substring(prefix.Length),"D",out guid))return null;
            return guid.ToString("D");
        }catch(Exception){return null;}
    }
    public string CurrentPath(){return PathFor(CurrentId());}
    internal string PathFor(string id){
        try{
            Guid parsed;
            if(!Guid.TryParseExact(id,"D",out parsed))return null;
            if(id==cachedId && File.Exists(cachedPath))return cachedPath;
            // Only canonical GUID text can enter this query.
            string path=Single(threads,"SELECT rollout_path FROM threads WHERE id='"+id+"' LIMIT 2");
            if(string.IsNullOrEmpty(path))return null;
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal))path=path.Substring(4);
            path=Path.GetFullPath(path);
            if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase) ||
               !path.EndsWith("-"+id+".jsonl",StringComparison.OrdinalIgnoreCase) || !File.Exists(path))return null;
            cachedId=id;cachedPath=path;
            return path;
        }catch(Exception){return null;}
    }

    // Open read-only without a busy timeout. Never hold a read transaction while reading a rollout.
    static string Single(byte[] file,string sql){
        const int ReadOnly=1,Row=100,Done=101;
        IntPtr db=IntPtr.Zero,statement=IntPtr.Zero;
        try{
            if(sqlite3_open_v2(file,out db,ReadOnly,IntPtr.Zero)!=0)return null;
            if(sqlite3_prepare16_v2(db,sql,-1,out statement,IntPtr.Zero)!=0 || sqlite3_step(statement)!=Row)return null;
            IntPtr text=sqlite3_column_text16(statement,0);
            int bytes=sqlite3_column_bytes16(statement,0);
            if(text==IntPtr.Zero || bytes<=0 || bytes>32768)return null;
            string result=Marshal.PtrToStringUni(text,bytes/2);
            return sqlite3_step(statement)==Done?result:null;
        }finally{
            if(statement!=IntPtr.Zero)sqlite3_finalize(statement);
            if(db!=IntPtr.Zero)sqlite3_close(db);
        }
    }
    const string Library="winsqlite3.dll";
    [DllImport(Library)] static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Library,CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int size,out IntPtr statement,IntPtr tail);
    [DllImport(Library)] static extern int sqlite3_step(IntPtr statement);
    [DllImport(Library)] static extern IntPtr sqlite3_column_text16(IntPtr statement,int column);
    [DllImport(Library)] static extern int sqlite3_column_bytes16(IntPtr statement,int column);
    [DllImport(Library)] static extern int sqlite3_finalize(IntPtr statement);
    [DllImport(Library)] static extern int sqlite3_close(IntPtr db);
}
