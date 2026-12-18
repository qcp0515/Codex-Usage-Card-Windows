using System;
using System.IO;
class PageTest {
 static int Main(string[] args){
    var page=new SettingsPage();
    string header=DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffZ",System.Globalization.CultureInfo.InvariantCulture)+" info [browser-session-registry] IAB_LIFECYCLE ";
    Func<string,string,string> turn=(kind,id)=>header+kind+" local Work session route conversationId=local-chatgpt:"+id+" ownerWebContentsId=1 windowId=1";
    string a=Guid.NewGuid().ToString(),b=Guid.NewGuid().ToString();
    page.Observe(turn("prepared",a));page.Observe(turn("prepared",a));page.Observe(turn("prepared",b));
    if(page.ChatCount!=2)return 10;
    page.Observe(turn("canceled",a));page.Observe(turn("canceled",a));
    if(page.ChatCount!=1)return 11;
    page.Observe(turn("canceled",b));
    if(page.ChatCount!=0)return 12;
    page.Observe("2000-01-01T00:00:00.000Z"+turn("prepared",a).Substring(24));
    if(page.ChatCount!=0)return 13;
    Console.WriteLine("PASS Chat concurrent, duplicate, stopped and expired");
    const string prefix="2026-01-01T00:00:00.000Z info [electron-message-handler] IAB_LIFECYCLE received browser sidebar owner sync browserTabId=null conversationId=test originWebContentsId=1 ownerRoutePath=";
    foreach(string route in new[]{"/settings/account","/settings/personalization","/profile","/local/test","/"}){
        page.Observe(prefix+route+" windowId=1");
        if(page.Active!=(route.StartsWith("/settings")||route=="/profile"))return 1;
    }
    page.Observe(prefix+"/settings/account windowId=2");
    if(page.Active)return 2;
    Console.WriteLine("PASS settings, profile, return and unrelated window");
    string folder=Directory.CreateDirectory(Path.Combine("work","dynamic")).FullName;
    string file=Path.Combine(folder,Guid.NewGuid().ToString("N")+".log");
    File.WriteAllText(file,prefix+"/local/example windowId=1\n"+new string('x',8300)+"\n");
    if(page.Read(file))return 3;
    File.AppendAllText(file,prefix+"/settings/acc");
    if(page.Read(file))return 4;
    File.AppendAllText(file,"ount windowId=1\r\n");
    if(!page.Read(file) || !page.Read(file))return 5;
    File.AppendAllText(file,prefix+"/local/other windowId=2\n");
    if(!page.Read(file))return 6;
    File.AppendAllText(file,prefix+"/local/example windowId=1\n");
    if(page.Read(file))return 7;
    File.WriteAllText(file,prefix+"/profile windowId=1\n");
    if(!page.Read(file))return 8;
    File.WriteAllText(file,"");
    if(page.Read(file))return 9;
    File.AppendAllText(file,turn("prepared",a)+"\n"+turn("prepared",b)+"\n"+turn("canceled",a)+"\n");
    page.Read(file);
    if(page.ChatCount!=1)return 14;
    File.AppendAllText(file,turn("canceled",b)+"\n");
    page.Read(file);
    if(page.ChatCount!=0)return 15;
    Console.WriteLine("PASS partial writes, unrelated windows, return and truncation");
    return 0;
 }
}
