using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
class Mark {
 static void Main(){
    using(var f=new BinaryWriter(File.Create("work\\RKGameBoost.ico"))){
       int[] sizes={16,24,32,48,64,128,256};int pos=6+16*sizes.Length;
       f.Write((short)0);f.Write((short)1);f.Write((short)sizes.Length);
       var parts=new System.Collections.Generic.List<byte[]>();
       foreach(int size in sizes){
          using(var im=new Bitmap(size,size))
          using(var g=Graphics.FromImage(im))
          using(var ms=new MemoryStream()){
              g.SmoothingMode=SmoothingMode.AntiAlias;
              g.ScaleTransform(size/64f,size/64f);
              using(var brush=new LinearGradientBrush(new Point(10,0),new Point(54,64),Color.FromArgb(125,245,196),Color.FromArgb(56,196,183))){
                  var rounded=new GraphicsPath();
                  rounded.AddArc(1,1,26,26,180,90);rounded.AddArc(37,1,26,26,270,90);rounded.AddArc(37,37,26,26,0,90);rounded.AddArc(1,37,26,26,90,90);rounded.CloseFigure();
                  g.FillPath(brush,rounded);
              }
              using(var ink=new SolidBrush(Color.FromArgb(13,29,40)))
              using(var pen=new Pen(ink,6.5f)){
                  pen.StartCap=pen.EndCap=LineCap.Round;
                  g.DrawArc(pen,11,13,42,42,150,203);
                  g.FillPolygon(ink,new Point[]{new Point(19,45),new Point(42,22),new Point(35,43),new Point(26,49)});
                  g.FillEllipse(ink,20,36,14,14);
              }
              im.Save(ms,ImageFormat.Png);byte[] b=ms.ToArray();parts.Add(b);
              f.Write((byte)size);f.Write((byte)size);f.Write((short)0);f.Write((short)1);f.Write((short)32);f.Write(b.Length);f.Write(pos);pos+=b.Length;
          }
       }
       foreach(var a in parts)f.Write(a);
    }
 }
}
