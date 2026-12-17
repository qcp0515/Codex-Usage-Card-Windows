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
   var now=DateTime.Now;
   var target=new Border();
   var data=new[]{new Quota.Window{Minutes=300,Remaining=30},new Quota.Window{Minutes=10080,Remaining=51}};
   foreach(bool dark in new[]{false,true}){
    var popup=new DetailPopup(dark){PlacementTarget=target};
    foreach(double scale in new[]{1,1.35,1,1.35,.8,2}){
     target.Arrange(new Rect(0,0,40*scale,199*scale));
     foreach(int window in new[]{258400,0,258400,1000000}){
      var ctx=window==0?null:new ContextReading{Used=194000,Window=window};
      popup.Render(data,false,"",now,scale==1?0:1,now,true,ctx);
      var child=popup.Child;
      child.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
      child.Arrange(new Rect(child.DesiredSize));child.UpdateLayout();
      if(window>0){visible=0;Check(child);if(visible!=3)throw new Exception("missing");}
     }
    }
   }
   Console.WriteLine("PASS 36 visible guide layouts");return 0;
  }catch(Exception e){Console.WriteLine(e.Message);return 1;}
 }
}
