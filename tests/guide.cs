using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
class GuideTest {
 static int visible;
 static void CheckPlaceholder(Badge badge,bool dark){
  badge.ShowContext=true;
  badge.Surface=dark?Color.FromRgb(32,32,32):Colors.White;
  badge.Context=null;
  if(badge.H!=199 || Badge.UsedPercent(badge.Context)!=-1)throw new Exception("placeholder size");
  var size=new Size(40,199);
  badge.Measure(size);badge.Arrange(new Rect(size));badge.UpdateLayout();
  var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(80,398,192,192,PixelFormats.Pbgra32);
  bitmap.Render(badge);
  byte[] px=new byte[80*398*4];
  bitmap.CopyPixels(px,80*4,0);
  int ring=0,dash=0;
  for(int y=273;y<363;y++)for(int x=7;x<73;x++){
   int i=(y*80+x)*4;
   if(Math.Abs(px[i]-px[i+1])>3 || Math.Abs(px[i]-px[i+2])>3)throw new Exception("stale color");
   if(Math.Abs(px[i]-badge.Surface.R)<25)continue;
   if(y<339)ring++;else dash++;
  }
  if(ring<600 || dash<8)throw new Exception("missing gray ring or dash");
  Console.WriteLine("PASS gray ring and dash, unchanged height");
 }
 static void Check(DependencyObject node){
  var t=node as TextBlock;
  if(t!=null && (t.Text.Contains("建议")||t.Text.Contains("留意"))){
   if(t.ActualWidth<40 || t.ActualHeight<8 || t.ActualWidth>84)throw new Exception(t.Text+" "+t.ActualWidth+"x"+t.ActualHeight);
   visible++;
  }
  for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)Check(VisualTreeHelper.GetChild(node,i));
 }
 [STAThread] static int Main(){
  try{
   foreach(long window in new long[]{128000,258400,366700,475000,1000000}){
    double offset=window<=258400?0:window>=475000?5:2.5;
    for(int i=0;i<3;i++){
     if(Math.Abs(Badge.Threshold(i,window)*100-(new[]{25,40,60}[i]-offset))>.001)throw new Exception("threshold");
    }
   }
   foreach(string plan in new[]{"Free","Go"}){
    foreach(int days in new[]{28,29,30,31}){
     var q=new Quota.Window{Plan=plan,Minutes=days*1440,Reset=2000000000};
     if(Badge.Label(q)!="月额度" || q.Reset!=2000000000 || q.Minutes!=days*1440)throw new Exception("monthly");
    }
   }
   if(Badge.Label(new Quota.Window{Plan="Go",Minutes=10080})!="周额度" ||
      Badge.Label(new Quota.Window{Plan="Plus",Minutes=300})!="5h额度" ||
      Badge.Label(new Quota.Window{Plan="Pro",Minutes=10080})!="周额度" ||
      Badge.Label(new Quota.Window{Minutes=43200})!="月额度" ||
      Badge.Label(new Quota.Window{Minutes=40320})!="28天额度")throw new Exception("period");
   Console.WriteLine("PASS monthly plans and server period fallback");
   var now=DateTime.Now;
   var target=new Border();
   var data=new[]{new Quota.Window{Minutes=300,Remaining=30},new Quota.Window{Minutes=10080,Remaining=51}};
   foreach(bool dark in new[]{false,true}){
    var popup=new DetailPopup(dark){PlacementTarget=target};
    var badge=new Badge{Data=data};
    CheckPlaceholder(badge,dark);
    foreach(bool show in new[]{true,false,true,false,true}){
     badge.ShowContext=show;
     if(badge.H!=(show?199:130))throw new Exception("unexpected card height");
     popup.Render(data,false,"",now,0,now,show,new ContextReading{Used=25000,Window=258400});
     popup.Child.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
     popup.Child.Arrange(new Rect(popup.Child.DesiredSize));popup.Child.UpdateLayout();
     visible=0;Check(popup.Child);
     if(visible!=(show?3:0))throw new Exception("context section");
    }
    Console.WriteLine("PASS quota-only and full card heights and hover transitions");
    foreach(double scale in new[]{1,1.35,1,1.35,.8,2}){
     target.Arrange(new Rect(0,0,40*scale,199*scale));
     foreach(int window in new[]{258400,0,258400,475000,400000,1000000}){
      var ctx=window==0?null:new ContextReading{Used=194000,Window=window};
      popup.Render(data,false,"",now,scale==1?0:1,now,true,ctx);
      var child=popup.Child;
      child.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
      child.Arrange(new Rect(child.DesiredSize));child.UpdateLayout();
      if(window>0){visible=0;Check(child);if(visible!=3)throw new Exception("missing");}
     }
    }
   }
   Console.WriteLine("PASS 60 visible guide layouts");return 0;
  }catch(Exception e){Console.WriteLine(e.Message);return 1;}
 }
}
