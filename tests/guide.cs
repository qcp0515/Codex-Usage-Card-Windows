using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
class GuideTest {
 static int visible;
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
   var now=DateTime.Now;
   var target=new Border();
   var data=new[]{new Quota.Window{Minutes=300,Remaining=30},new Quota.Window{Minutes=10080,Remaining=51}};
   foreach(bool dark in new[]{false,true}){
    var popup=new DetailPopup(dark){PlacementTarget=target};
    var badge=new Badge{Data=data};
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
