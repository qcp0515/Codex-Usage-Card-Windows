using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Globalization;

// Desktop settings leave desktop-last-route-v1 pointing at the underlying chat.
// Use only main-window navigation events to clear the context reading.
internal sealed class SettingsPage {
    const string Sync=" info [electron-message-handler] IAB_LIFECYCLE received browser sidebar owner sync ";
    const string Field=" ownerRoutePath=";
    readonly byte[] buffer=new byte[8192];
    readonly byte[] line=new byte[1024];
    int processId,used;
    long offset;
    string path;
    DateTime nextSearch;
    bool settings,skip;

    // Work routes are independent of the foreground page. Only retain live IDs.
    const string Registry=" info [browser-session-registry] IAB_LIFECYCLE ";
    const string Start=Registry+"prepared local Work session route conversationId=local-chatgpt:";
    const string End=Registry+"canceled local Work session route conversationId=local-chatgpt:";
    readonly Dictionary<Guid,DateTime> chats=new Dictionary<Guid,DateTime>();
    internal int ChatCount {
        get {
            if(chats.Count==0)return 0;
            var cutoff=DateTime.UtcNow.AddHours(-2);
            // A missing end event must not keep the query process alive indefinitely.
            while(true){
                Guid? expired=null;
                foreach(var pair in chats)if(pair.Value<cutoff){expired=pair.Key;break;}
                if(!expired.HasValue)break;
                chats.Remove(expired.Value);
            }
            return chats.Count;
        }
    }
    internal void Observe(string entry){
        if(entry.IndexOf(Registry,StringComparison.Ordinal)==24){
            bool startChat=entry.IndexOf(Start,StringComparison.Ordinal)==24;
            if(!startChat && entry.IndexOf(End,StringComparison.Ordinal)!=24)return;
            int pos=24+(startChat?Start.Length:End.Length);
            Guid id;
            if(entry.Length<=pos+36 || entry[pos+36]!=' ' ||
               !Guid.TryParseExact(entry.Substring(pos,36),"D",out id))return;
            DateTime time;
            if(!startChat)chats.Remove(id);
            else if(DateTime.TryParseExact(entry.Substring(0,24),"yyyy-MM-dd'T'HH:mm:ss.fff'Z'",
                CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time))
                chats[id]=time;
            return;
        }
        if(entry.IndexOf(Sync,StringComparison.Ordinal)!=24 ||
           !entry.EndsWith(" windowId=1",StringComparison.Ordinal))return;
        int start=entry.IndexOf(Field,StringComparison.Ordinal);
        if(start<0)return;
        start+=Field.Length;
        int end=entry.IndexOf(' ',start);
        if(end<=start || entry[start]!='/')return;
        string page=entry.Substring(start,end-start);
        settings=page=="/settings" || page.StartsWith("/settings/",StringComparison.Ordinal) ||
                 page=="/profile" || page.StartsWith("/profile/",StringComparison.Ordinal);
    }
    internal bool Active {get{return settings;}}
    static string Find(int pid){
        DateTime started;
        using(var process=Process.GetProcessById(pid))started=process.StartTime.ToUniversalTime();
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Local\Codex\Logs");
        string best=null;
        DateTime newest=started.AddSeconds(-10);
        foreach(DateTime day in new[]{started,DateTime.UtcNow,DateTime.Now}){
            string dir=Path.Combine(root,day.ToString("yyyy/MM/dd",CultureInfo.InvariantCulture));
            if(!Directory.Exists(dir))continue;
            foreach(string name in Directory.EnumerateFiles(dir,"codex-desktop-*-"+pid+"-t0-*.log")){
                DateTime stamp=File.GetLastWriteTimeUtc(name);
                if(stamp>newest){best=name;newest=stamp;}
            }
        }
        return best;
    }
    public bool Check(int pid){
        try{
            if(pid!=processId){
                chats.Clear();processId=pid;path=null;settings=false;nextSearch=DateTime.MinValue;
            }
            if(DateTime.UtcNow>=nextSearch){
                nextSearch=DateTime.UtcNow.AddSeconds(15);
                string latest=Find(pid);
                if(latest!=path){path=latest;offset=0;used=0;skip=false;settings=false;}
            }
            if(path==null)return false;
            return Read(path);
        }catch(Exception){return false;}
    }
    // Skip unrelated log traffic before allocating strings.
    bool Matches(string prefix){
        if(used<24+prefix.Length)return false;
        for(int i=0;i<prefix.Length;i++)if(line[24+i]!=prefix[i])return false;
        return true;
    }
    internal bool Read(string file){
        long end=new FileInfo(file).Length;
        if(end==offset)return settings;
        if(end<offset || end-offset>524288){
            offset=Math.Max(0,end-524288);skip=offset>0;used=0;settings=false;
        }
        using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            stream.Position=offset;
            while(offset<end){
                int n=stream.Read(buffer,0,(int)Math.Min(end-offset,buffer.Length));
                if(n==0)break;
                for(int i=0;i<n;i++){
                    byte value=buffer[i];
                    if(value==10){
                        if(!skip && (Matches(Sync)||Matches(Registry)))Observe(Encoding.ASCII.GetString(line,0,used).TrimEnd('\r'));
                        used=0;skip=false;
                    }else if(!skip){
                        if(used<line.Length)line[used++]=value;
                        else skip=true;
                    }
                }
                offset+=n;
            }
        }
        Array.Clear(buffer,0,buffer.Length);
        Array.Clear(line,used,line.Length-used);
        return settings;
    }
}
