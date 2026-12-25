using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
sealed class Payload<T>(Block block,Func<byte[],T> factory) where T:class {
 WeakReference<T> cached;
 public Guid TypeGuid=>block.TypeGuid;
 public T Data {get{lock(this){if(cached!=null&&cached.TryGetTarget(out var value))return value;var result=factory(block.Load());cached=new(result);return result;}}}
}
record struct Weights(byte W1,byte W2,byte W3,byte W4);
record struct Bones(byte B1,byte B2,byte B3,byte B4);
record struct Tint(byte R,byte G,byte B,byte A);
record struct Bone(float W0,float W1,float W2,float W3,byte B0,byte B1,byte B2,byte B3);
record struct Corner(int PositionIndex,Tint Color);
sealed class Geometry{
 public int[] Indices;public Tint[] Colors1;public Vector2[] Uv1,Uv2;public Vector3[] Positions,Normals;public Weights[] BoneWeights;public Bones[] BoneIndices;
 public Geometry(byte[] b,Mesh m){
  var r=new CursorData(b);int n=r.Count(16000000);
  if(n!=3L*m.FaceCount)throw new InvalidDataException("Index count");
  Indices=m.VertexCount>=65536?MemoryMarshal.Cast<byte,int>(r.Take(n*4)).ToArray():MemoryMarshal.Cast<byte,ushort>(r.Take(n*2)).ToArray().Select(x=>(int)x).ToArray();
  int start=r.P;
  T[] Read<T>(int index) where T:unmanaged{
   int p=start+index*16;
   if(p>b.Length-16)throw new InvalidDataException("Missing stream");
   long off=BitConverter.ToInt64(b,p),size=BitConverter.ToInt64(b,p+8);
   if(size==0)return [];
   if(off<160||size<0||off>b.Length-start-size||size!=(long)Marshal.SizeOf<T>()*m.VertexCount)throw new InvalidDataException("Invalid vertex buffer "+index);
   return MemoryMarshal.Cast<byte,T>(b.AsSpan(start+(int)off,(int)size)).ToArray();
  }
  Colors1=Read<Tint>(0);Uv1=Read<Vector2>(2);Uv2=Read<Vector2>(3);
  Positions=Read<Vector3>(4);Normals=Read<Vector3>(6);BoneWeights=Read<Weights>(8);BoneIndices=Read<Bones>(9);
  if(Positions.Length!=m.VertexCount||Indices.Any(x=>x<0||x>=Positions.Length))throw new InvalidDataException("Invalid geometry");
 }
}
sealed class Editable {
 public Vector3[] Positions;public Bone[] Bones;public Corner[] Vertices;
 readonly byte[] source;readonly int offset;
 public Editable(byte[] b,Mesh m){
  source=b;var r=new CursorData(b);int n=r.Count(2000000);
  if(n!=m.PositionCount||r.Left<n*16)throw new InvalidDataException("Edit positions");
  Positions=new Vector3[n];
  for(int i=0;i<n;i++){Positions[i]=new(r.F(),r.F(),r.F());r.I();}
  r.I();int v=r.Count(3000000);
  if(r.Left<v*92||v!=m.VertexCount)throw new InvalidDataException("Edit vertices");
  Vertices=new Corner[v];
  for(int i=0;i<v;i++){int id=r.Count(n-1);r.Take(80);Vertices[i]=new(id,MemoryMarshal.Read<Tint>(r.Take(4)));r.Take(4);}
  offset=b.Length-4-m.SkinDataSize*20;
  if(offset<r.P+4||BitConverter.ToInt32(b,offset-4)!=m.SkinDataSize)throw new InvalidDataException("Edit bones");
  Bones=MemoryMarshal.Cast<byte,Bone>(b.AsSpan(offset,m.SkinDataSize*20)).ToArray();
 }
 public void WriteData(BinaryWriter w){w.Write(source,0,offset);w.Write(MemoryMarshal.AsBytes(Bones.AsSpan()));w.Write(source.AsSpan(source.Length-4));}
}
sealed class FabricSettings {
 public string Name;public float BendingStiffness,ShearingStiffness,StretchingStiffness,AnchorStiffness,Damping;
 public FabricSettings(CursorData r){Name=r.Text();BendingStiffness=r.F();ShearingStiffness=r.F();StretchingStiffness=r.F();AnchorStiffness=r.F();Damping=r.F();}
 public void WritePrimaryData(BinaryWriter w){var name=Encoding.UTF8.GetBytes(Name);w.Write(name.Length);w.Write(name);w.Write(BendingStiffness);w.Write(ShearingStiffness);w.Write(StretchingStiffness);w.Write(AnchorStiffness);w.Write(Damping);}
}
sealed class Mesh{
 public Guid Guid;public Link Material,SecondMaterial;public string Name;public int Lod,PositionCount,FaceCount,VertexCount,SkinDataSize;
 public List<string> Flags;public Payload<Geometry> VertexStream;public Payload<Editable> EditData;public FabricSettings ClothingMaterial;
}
sealed class Metamesh:AssetItem{
 public Guid Material,ClothMetamesh;public string UnknownString;public List<Mesh> Meshes=new();
 static readonly Guid GeometryId=new("bb1df897-584f-4770-abf2-663fe449f247"),EditId=new("3d41985f-24d2-4fc1-82e4-6a6e0da3f4e2");
 public override void Parse(CursorData r){
  r.I();Material=r.G();r.F();UnknownString=r.Text();ClothMetamesh=r.G();r.I();r.Strings();int count=r.Count(4096);
  var streams=TypelessDataSegments.Where(x=>x.TypeGuid==GeometryId).ToDictionary(x=>x.Owner);
  var edit=TypelessDataSegments.Where(x=>x.TypeGuid==EditId).ToDictionary(x=>x.Owner);
  if(count>streams.Count)throw new InvalidDataException("Mesh stream count");
  r.U();
  for(int i=0;i<count;i++){
   var m=new Mesh();m.Lod=r.Count(128);r.I();m.SecondMaterial=new(r.G());r.I();m.Guid=r.G();
   if(!streams.TryGetValue(m.Guid,out var data))throw new InvalidDataException("Mesh link");
   m.Name=r.Text();r.I();m.Flags=r.Strings();m.Material=new(r.G());r.Take(64);r.I();
   m.PositionCount=r.Count(2000000);m.FaceCount=r.Count(5000000);m.VertexCount=r.Count(3000000);m.SkinDataSize=r.Count(2000000);
   r.Take(60);r.Strings();r.F();m.ClothingMaterial=new(r);r.Take(32);
   m.VertexStream=new(data,b=>new Geometry(b,m));
   if(edit.TryGetValue(m.Guid,out var editor))m.EditData=new(editor,b=>new Editable(b,m));
   Meshes.Add(m);
  }
 }
}


