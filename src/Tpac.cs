using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

sealed class CursorData(byte[] bytes) {
 public int P;
 public int Left=>bytes.Length-P;
 public ReadOnlySpan<byte> Take(int n){
  if(n<0||n>Left)throw new InvalidDataException("Invalid TPAC range");
  var s=bytes.AsSpan(P,n);P+=n;return s;
 }
 public byte U()=>Take(1)[0];
 public int I()=>BitConverter.ToInt32(Take(4));
 public float F()=>BitConverter.ToSingle(Take(4));
 public Guid G()=>new(Take(16));
 public int Count(int limit=65536){int n=I();if(n<0||n>limit)throw new InvalidDataException("Invalid TPAC count");return n;}
 public string Text()=>Encoding.UTF8.GetString(Take(Count(1048576)));
 public List<string> Strings(){int n=Count(4096);var result=new List<string>();while(n-->0)result.Add(Text());return result;}
}
record Block(string Path,long Offset,long Raw,long Size,Guid Owner,Guid TypeGuid,byte Codec){
 public byte[] Load(){
  if(Raw>268435456||Size>280000000||Codec>1||Codec==0&&Size!=Raw)throw new InvalidDataException("Unsupported data block");
  using var f=File.OpenRead(Path);f.Position=Offset;byte[] src=new byte[(int)Size];f.ReadExactly(src);
  return Codec==0?src:Decode(src,(int)Raw);
 }
 public static byte[] Decode(byte[] src,int size){
  if(size<0||size>268435456)throw new InvalidDataException();
  byte[] dst=new byte[size];int i=0,j=0;
  int Length(int n){
   if(n==15){int b;do{if(i>=src.Length)throw new InvalidDataException();b=src[i++];n=checked(n+b);}while(b==255);}
   return n;
  }
  while(i<src.Length){
   byte code=src[i++];int n=Length(code>>4);
   if(n>src.Length-i||n>size-j)throw new InvalidDataException("Invalid literal length");
   src.AsSpan(i,n).CopyTo(dst.AsSpan(j));i+=n;j+=n;
   if(i==src.Length)break;
   if(src.Length-i<2)throw new InvalidDataException();
   int delta=src[i]|src[i+1]<<8;i+=2;
   int k=checked(Length(code&15)+4);
   if(delta==0||delta>j||k>size-j)throw new InvalidDataException("Invalid match");
   for(int end=j+k;j<end;j++)dst[j]=dst[j-delta];
  }
  if(j!=size)throw new InvalidDataException("Short block");return dst;
 }
}
record Link(Guid Guid);
class AssetItem {
 public string SourcePackage;public Guid Guid,Type;public int Version;public string Name{get;set;}
 public bool Removed=>Guid==Guid.Empty;
 public List<Block> TypelessDataSegments=new();
 public virtual void Parse(CursorData r){}
}
sealed class Shader:AssetItem{}
sealed class Surface:AssetItem {
 public List<string> Flags,VertexLayoutFlags,ShaderMaterialFlags;
 public string BlendMode; public Link Shader;public float AlphaTest;
 public Dictionary<int,Link> Textures=new();
 public override void Parse(CursorData r){
  r.Take(28);Flags=r.Strings();r.I();VertexLayoutFlags=r.Strings();BlendMode=r.Text();Shader=new(r.G());
  int count=r.Count(512);while(count-->0)Textures[r.I()]=new(r.G());
  AlphaTest=r.F();ShaderMaterialFlags=r.Strings();
  
 }
}
sealed class AssetPackage {
 public int Unsupported {get;private set;}
 public List<AssetItem> Items=new();
 public AssetPackage(string path,bool header=true,bool load=false){
  using var f=File.OpenRead(path);using var r=new BinaryReader(f);
  if(r.ReadInt32()!=0x43415054)throw new InvalidDataException("TPAC");
  int v=r.ReadInt32();if(v is not (1 or 2))throw new NotSupportedException("TPAC "+v);
  f.Position=24;int count=r.ReadInt32();long end=checked(36+r.ReadInt64());
  if(count<0||count>200000||end>f.Length||end<36||end>536870912)throw new InvalidDataException("TPAC index");
  byte[] Bytes(long n){if(n<0||n>64000000||n>end-f.Position)throw new InvalidDataException("TPAC metadata");var b=new byte[(int)n];f.ReadExactly(b);return b;}
  for(int i=0;i<count;i++){
   byte[] id=Bytes(16);
   AssetItem a=Convert.ToHexString(id) switch{
    "978B8FA07C19EA4BB95B53846CAE834E"=>new Metamesh(),
    "9313B01D0269194F83BAB37A39830717"=>new Surface(),
    "CBCB74C91C5FF6499A322B5B6C92C2E8"=>new Texture(),
    _=>new AssetItem()};
   a.Type=new(id);a.Guid=new(Bytes(16));a.Version=v==2?r.ReadInt32():0;
   a.Name=Encoding.UTF8.GetString(Bytes(r.ReadInt32()));long n=r.ReadInt64();
   byte[] meta=Bytes(n);r.ReadUInt64();int blocks=r.ReadInt32();
   if(blocks<0||blocks>100000||blocks*69L>end-f.Position)throw new InvalidDataException("TPAC blocks");
   for(int j=0;j<blocks;j++){
    long pos=r.ReadInt64(),raw=r.ReadInt64(),size=r.ReadInt64();
    var owner=new Guid(Bytes(16));var type=new Guid(Bytes(16));f.Position+=12;byte codec=r.ReadByte();
    if(pos<end||raw<0||size<0||size>f.Length-pos)throw new InvalidDataException("Invalid data offset");
    a.TypelessDataSegments.Add(new(path,pos,raw,size,owner,type,codec));
   }
   long skip=48L*r.ReadInt32();if(skip<0||skip>end-f.Position)throw new InvalidDataException("Invalid dependency table");f.Position+=skip;
   try{if(meta.Length>0)a.Parse(new(meta));else continue;}
   catch(Exception ex)when(ex is InvalidDataException or ArgumentException or OverflowException){
    Unsupported++;a=new AssetItem{Guid=a.Guid,Name=a.Name,Type=a.Type,Version=a.Version,TypelessDataSegments=a.TypelessDataSegments};
   }
   a.SourcePackage=path;Items.Add(a);
  }
  if(f.Position!=end)throw new InvalidDataException("TPAC index size");
 }
}




