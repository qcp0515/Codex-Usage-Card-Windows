using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

internal sealed class ContextReading {
    public long Used,Window;
}

// One background consumer, one selected rollout. Never follow unrelated writes.
internal sealed class ContextReader {
    const int Tail=2*1024*1024;
    readonly byte[] buffer=new byte[32768],header=new byte[2048];
    static readonly Regex Event=new Regex(@"^\{(?:\s*""(?:timestamp|ordinal)""\s*:\s*(?:""[^""]*""|\d+)\s*,)*\s*""type""\s*:\s*(?:""compacted""|""event_msg""\s*,\s*""payload""\s*:\s*\{\s*""type""\s*:\s*""(?:(token_count)|context_compacted)"")");
    static readonly Regex Last=new Regex(@"""last_token_usage""\s*:\s*\{[^{}]*?""total_tokens""\s*:\s*(\d+)\s*[,}]");
    static readonly Regex Size=new Regex(@"""model_context_window""\s*:\s*(\d+)\s*[,}]");
    string selected;
    long offset;
    DateTime written,created;
    int used;
    bool skip;
    ContextReading reading;

    public ContextReading Read(string path){
        if(String.IsNullOrEmpty(path))return null;
        try{
            var file=new FileInfo(path);
            if(!file.Exists){selected=null;return null;}
            long end=file.Length;
            if(path!=selected || created!=file.CreationTimeUtc || end<offset ||
               (end==offset && written!=file.LastWriteTimeUtc) || end-offset>Tail){
                selected=path;created=file.CreationTimeUtc;
                reading=null;used=0;
                offset=Math.Max(0,end-Tail);
                skip=offset!=0;
            }
            if(offset==end)return reading;
            using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                input.Position=offset;
                while(offset<end){
                    int n=input.Read(buffer,0,(int)Math.Min(buffer.Length,end-offset));
                    if(n==0){selected=null;return null;}
                    for(int i=0;i<n;){
                        int newline=Array.IndexOf(buffer,(byte)10,i,n-i);
                        int count=Math.Min(header.Length-used,(newline<0?n:newline)-i);
                        if(!skip && count>0){Buffer.BlockCopy(buffer,i,header,used,count);used+=count;}
                        if(newline<0)break;
                        if(used>0 && header[0]=='{')Parse();
                        used=0;skip=false;i=newline+1;
                    }
                    offset+=n;
                }
                written=file.LastWriteTimeUtc;
            }
            return reading;
        }catch(IOException){selected=null;return null;}
        catch(UnauthorizedAccessException){selected=null;return null;}
        finally{
            Array.Clear(buffer,0,buffer.Length);
            Array.Clear(header,used,header.Length-used);
        }
    }

    void Parse(){
        // token_usage_record lacks a window and can precede compaction.
        // Only token_count pairs the effective last usage with its window.
        Match evt=Event.Match(Encoding.ASCII.GetString(header,0,Math.Min(used,256)));
        if(!evt.Success)return;
        if(!evt.Groups[1].Success){reading=null;return;}
        string line=Encoding.ASCII.GetString(header,0,used);
        long tokens,window;
        if(long.TryParse(Last.Match(line).Groups[1].Value,out tokens) &&
           long.TryParse(Size.Match(line).Groups[1].Value,out window) && window>0)
            reading=new ContextReading{Used=tokens,Window=window};
    }
}
