using System;
using System.Windows.Automation;

// The account menu can open a profile without changing the saved conversation.
// Match both actions in the page header, never the menu item or text in a chat.
internal sealed class ProfilePage {
    static Condition Button(string chinese,string english){
        return new AndCondition(
            new PropertyCondition(AutomationElement.ControlTypeProperty,ControlType.Button),
            new OrCondition(new PropertyCondition(AutomationElement.NameProperty,chinese),
                new PropertyCondition(AutomationElement.NameProperty,english,PropertyConditionFlags.IgnoreCase)));
    }
    static readonly Condition edit=Button("编辑个人资料","Edit profile");
    static readonly Condition share=Button("分享个人资料","Share profile");
    // Transient file previews can leave topology.right.open false throughout.
    // Only trust the desktop shell's own tabs toggle, never a tab title or document text.
    static readonly Condition hideTabs=Button("隐藏标签页","Hide tabs");
    static readonly Condition toggle=new OrCondition(hideTabs,Button("显示标签页","Show tabs"));
    static readonly Condition action=new OrCondition(toggle,edit,Button("分享","Share"));
    AutomationElement header;
    DateTime next;
    IntPtr previous;
    bool visible;
    internal bool PanelOpen {get;private set;}
    internal bool Check(IntPtr window,bool active){
        var now=DateTime.UtcNow;
        if(previous==window && !active && now<next)return visible;
        if(previous!=window){header=null;visible=false;PanelOpen=false;}
        previous=window;
        next=now.AddSeconds(1);
        try{
            if(header==null || header.Current.IsOffscreen){
                header=null;
                var root=AutomationElement.FromHandle(window);
                var item=root.FindFirst(TreeScope.Descendants,action);
                var walker=TreeWalker.RawViewWalker;
                for(int depth=0;item!=null && depth<8;depth++){
                    item=walker.GetParent(item);
                    if(item==null || item.Current.ControlType==ControlType.Document)break;
                    if(!item.Current.ClassName.StartsWith("shell-header-controls",StringComparison.Ordinal))continue;
                    header=item;
                    break;
                }
            }
            var tabs=header==null?null:header.FindFirst(TreeScope.Descendants,hideTabs);
            PanelOpen=tabs!=null && !tabs.Current.IsOffscreen;
            var button=header==null || PanelOpen?null:header.FindFirst(TreeScope.Descendants,edit);
            visible=button!=null && !button.Current.IsOffscreen &&
                header.FindFirst(TreeScope.Descendants,share)!=null;
        }catch(Exception){header=null;next=DateTime.MinValue;}
        return visible;
    }
}
