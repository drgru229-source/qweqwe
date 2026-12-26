using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
class LogoTool{
 static void Main(){
  using var src=Image.FromFile(@"Assets\Logo.png");
  var sizes=new[]{16,20,24,32,40,48,64,96,128,256};
  using var file=new BinaryWriter(File.Create("Ghost.ico"));
  file.Write((short)0);file.Write((short)1);file.Write((short)sizes.Length);
  using var data=new MemoryStream();
  foreach(int n in sizes){
   using var b=new Bitmap(n,n,PixelFormat.Format32bppArgb);
   using(var g=Graphics.FromImage(b)){
    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
    g.PixelOffsetMode=PixelOffsetMode.HighQuality;
    g.DrawImage(src,new Rectangle(0,0,n,n),29,37,1175,1175,GraphicsUnit.Pixel);
   }
   using var png=new MemoryStream();b.Save(png,ImageFormat.Png);
   file.Write((byte)n);file.Write((byte)n);file.Write((short)0);file.Write((short)1);file.Write((short)32);
   file.Write((int)png.Length);file.Write(6+16*sizes.Length+(int)data.Length);
   png.WriteTo(data);
  }
  file.Write(data.ToArray());
 }
}
