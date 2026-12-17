using System;
using System.IO;
class PageTest {
 static int Main(string[] args){
    var page=new SettingsPage();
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
    Console.WriteLine("PASS partial writes, unrelated windows, return and truncation");
    return 0;
 }
}
