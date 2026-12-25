using System;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
sealed class Texture:AssetItem {
 public string Source,Format;public int Width,Height,MipmapCount,Layers;
 public Payload<byte[]> TexturePixels;
 public bool HasPixelData=>TexturePixels!=null;
 public override void Parse(CursorData r){
  r.Take(24);Source=r.Text();r.Take(13);r.Strings();r.Take(5);Width=r.Count(32768);Height=r.Count(32768);r.I();MipmapCount=r.U();Layers=r.U()+256*r.U();Format=r.Text();
  var px=TypelessDataSegments.FirstOrDefault(x=>x.TypeGuid==new Guid("70ee4e2c-79e4-4b2d-8d54-d53ecd2a559c"));
  if(px!=null&&Width>0&&Height>0&&MipmapCount>0)TexturePixels=new(px,x=>x);
 }
}
sealed class DdsExporter {
 public Texture Texture;
 public void Export(Stream stream){
  var t=Texture;var bytes=t.TexturePixels.Data;int width=t.Width,height=t.Height;
  int dx=t.Format switch{"DXT1"=>71,"DXT3"=>74,"DXT5"=>77,"BC4"=>80,"BC5"=>83,"BC7"=>98,"R8G8B8A8_UNORM"=>28,"B8G8R8A8_UNORM"=>87,"R8_UNORM"=>61,_=>throw new NotSupportedException(t.Format)};
  int unit=dx switch{71 or 80=>8,28 or 87=>4,61=>1,_=>16};bool bc=unit>=8;
  int Size(int w,int h)=>checked(bc?((w+3)/4)*((h+3)/4)*unit:w*h*unit);
  if(t.Layers!=1||t.MipmapCount>16||Enumerable.Range(0,t.MipmapCount).Sum(i=>(long)Size(Math.Max(1,width>>i),Math.Max(1,height>>i)))!=bytes.Length)throw new InvalidDataException("Unsupported texture layout • "+t.Name);
  using var w=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
  w.Write(0x20534444);w.Write(124);w.Write(0x1007|(bc?0x80000:8)|(t.MipmapCount>1?0x20000:0));w.Write(height);w.Write(width);w.Write(bc?Size(width,height):width*unit);w.Write(0);w.Write(t.MipmapCount);
  w.Write(new byte[44]);w.Write(32);w.Write(4);bool legacy=t.Format.StartsWith("DXT");w.Write(System.Text.Encoding.ASCII.GetBytes(legacy?t.Format:"DX10"));w.Write(new byte[20]);w.Write(t.MipmapCount>1?0x401008:0x1000);w.Write(new byte[16]);
  if(!legacy){w.Write(dx);w.Write(3);w.Write(0);w.Write(1);w.Write(0);}w.Write(bytes);
 }
}
static class Pixels {
 static uint RGB(int c)=>(uint)(0xff000000u|((uint)(c>>11)*255/31<<16)|((uint)((c>>5)&63)*255/63<<8)|(uint)(c&31)*255/31);
 static uint Mix(uint a,uint b,uint x,uint y){
  uint z=x+y;return 0xff000000u|((((a>>16&255)*x+(b>>16&255)*y)/z)<<16)|((((a>>8&255)*x+(b>>8&255)*y)/z)<<8)|(((a&255)*x+(b&255)*y)/z);
 }
 static void Channel(ReadOnlySpan<byte> b,Span<byte> result){
  Span<byte> p=stackalloc byte[8];p[0]=b[0];p[1]=b[1];int n=p[0]>p[1]?7:5;
  for(int i=1;i<n;i++)p[i+1]=(byte)(((n-i)*p[0]+i*p[1])/n);
  if(n==5){p[6]=0;p[7]=255;}ulong indices=BitConverter.ToUInt64(b)>>16;
  for(int i=0;i<16;i++){result[i]=p[(int)(indices&7)];indices>>=3;}
 }
 public static byte[] Preview(Texture t){
  int w=t.Width,h=t.Height;var data=t.TexturePixels.Data;
  if(w<=0||h<=0||(long)w*h>33554432)return null;
  uint[] pixels=new uint[w*h];var fmt=t.Format;
  if(fmt is "R8G8B8A8_UNORM" or "B8G8R8A8_UNORM"){
   Buffer.BlockCopy(data,0,pixels,0,pixels.Length*4);
   if(fmt.StartsWith("R"))for(int i=0;i<pixels.Length;i++){uint c=pixels[i];pixels[i]=(c&0xff00ff00)|((c&255)<<16)|((c>>16)&255);}
  }else{
   if(fmt is not ("DXT1" or "DXT3" or "DXT5" or "BC4" or "BC5"))return null;
   int pos=0,len=fmt is "DXT1" or "BC4"?8:16;
   Span<byte> a=stackalloc byte[16],g=stackalloc byte[16];Span<uint> colors=stackalloc uint[4];
   for(int y=0;y<h;y+=4)for(int x=0;x<w;x+=4){
    var block=data.AsSpan(pos,len);pos+=len;bool channel=fmt is "BC4" or "BC5";
    if(channel||fmt=="DXT5")Channel(block,a);
    if(fmt=="BC5")Channel(block[8..],g);
    var b=block[(len-8)..];int s=BitConverter.ToUInt16(b),e=BitConverter.ToUInt16(b[2..]);
    colors[0]=RGB(s);colors[1]=RGB(e);bool cut=fmt=="DXT1"&&s<=e;
    colors[2]=Mix(colors[0],colors[1],cut?1u:2u,1);colors[3]=cut?0:Mix(colors[0],colors[1],1,2);
    uint indices=BitConverter.ToUInt32(b[4..]);
    for(int i=0;i<16;i++){
     int u=x+i%4,v=y+i/4;var c=colors[(int)(indices&3)];indices>>=2;if(u>=w||v>=h)continue;
     if(channel)c=0xff000000u|(uint)a[i]<<16|(fmt=="BC5"?((uint)g[i]<<8)|255u:(uint)a[i]*257);
     if(fmt=="DXT5")c=(c&0xffffff)|((uint)a[i]<<24);
     if(fmt=="DXT3")c=(c&0xffffff)|((uint)((block[i/2]>>(4*(i%2)))&15)*17<<24);
     pixels[v*w+u]=c;
    }
   }
  }
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,pixels,w*4)));using var output=new MemoryStream();encoder.Save(output);return output.ToArray();
 }
}
