using System;
using System.Drawing;
class PlacementTest {
 static int Find(Bitmap image){
  foreach(int y in Card.CenterPositions(image.Height,403,1.5)){
   if(y<128)continue;
   if(Native.Blank(image,new Rectangle(image.Width-112,y-6,93,415)).HasValue)return y;
  }
  return -1;
 }
 [STAThread] static void Main(string[] args){
  using(var bmp=new Bitmap(2560,1600)){
   using(var g=Graphics.FromImage(bmp)){
    g.Clear(Color.White);
    if(Find(bmp)!=598)throw new Exception("center");
    g.FillRectangle(Brushes.Black,2470,770,60,60);
    int top=Find(bmp);Console.WriteLine("above "+top);
    if(top<128||top+409>770)throw new Exception("above");
    g.FillRectangle(Brushes.Black,2470,130,60,640);
    int down=Find(bmp);Console.WriteLine("below "+down);
    if(down<836||down+403>1360)throw new Exception("below");
    g.Clear(Color.White);
    if(Find(bmp)!=598)throw new Exception("restore");
    g.Clear(Color.Black);
    if(Find(bmp)!=-1)throw new Exception("black capture");
    g.Clear(Color.FromArgb(4,4,4));
    if(Find(bmp)!=598)throw new Exception("dark viewer margin");
    g.FillRectangle(Brushes.White,2470,770,60,60);
    int shifted=Find(bmp);
    if(shifted<128 || shifted+409>770)throw new Exception("viewer arrow");
    g.FillRectangle(Brushes.White,2470,130,60,1400);
    if(Find(bmp)!=-1)throw new Exception("viewer content");
   }
  }
  if(args.Length>0)using(var img=new Bitmap(args[0])){
   // The screenshot includes the old overlay. Simulate the client-only capture
   // using its surrounding flat background in the overlay rectangle.
   using(var g=Graphics.FromImage(img))
   using(var fill=new SolidBrush(img.GetPixel(2437,900)))
    g.FillRectangle(fill,2441,820,84,266);
   int top=Find(img);
   Console.WriteLine("screen "+img.Width+"x"+img.Height+" top "+top+" bottom "+(top+403));
   if(top<809 || top+403>img.Height*.85)throw new Exception("screenshot");
  }
 }
}
