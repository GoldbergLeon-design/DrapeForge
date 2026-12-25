using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading;
using System.Collections.Generic;

// Binary FBX 7.4. Offsets are absolute, arrays are uncompressed.
sealed class Fbx(BinaryWriter w,CancellationToken token) {
 record Values(int Count,Func<int,double> At);
 void Property(object value){
  switch(value){
   case int i:w.Write((byte)'I');w.Write(i);break;
   case long l:w.Write((byte)'L');w.Write(l);break;
   case double d:w.Write((byte)'D');w.Write(d);break;
   case string s:var b=Encoding.UTF8.GetBytes(s);w.Write((byte)'S');w.Write(b.Length);w.Write(b);break;
   case Values a:
    w.Write((byte)'d');w.Write(a.Count);w.Write(0);w.Write(checked(a.Count*8));
    for(int k=0;k<a.Count;k++){
     if((k&16383)==0)token.ThrowIfCancellationRequested();
     var v=a.At(k);if(!double.IsFinite(v))throw new InvalidDataException("Invalid FBX coordinate");
     w.Write(v);
    }break;
   case int[] ids:
    w.Write((byte)'i');w.Write(ids.Length);w.Write(0);w.Write(checked(ids.Length*4));
    for(int k=0;k<ids.Length;k++)w.Write(k%3==2?~ids[k]:ids[k]);
    break;
   default:throw new ArgumentException();
  }
 }
 void Node(string name,Action children,params object[] props){
  var stream=w.BaseStream;long start=stream.Position;
  w.Write(0);w.Write(props.Length);w.Write(0);w.Write((byte)name.Length);w.Write(Encoding.ASCII.GetBytes(name));
  var first=stream.Position;foreach(var p in props)Property(p);
  var length=stream.Position-first;
  if(children!=null){children();w.Write(new byte[13]);}
  var end=stream.Position;stream.Position=start;w.Write(checked((uint)end));stream.Position=start+8;w.Write(checked((uint)length));stream.Position=end;
 }
 void N(string name,params object[] props)=>Node(name,null,props);
 void Part(Mesh mesh,long id,string name,string material,string file){
  var g=mesh.VertexStream.Data;
  Node("Geometry",()=>{
   N("GeometryVersion",124);
   N("Vertices",new Values(g.Positions.Length*3,i=>g.Positions[i/3][i%3]*100d));
   N("PolygonVertexIndex",g.Indices);
   var layers=new List<string>();
   void Layer(string type,string map,string label,Action data,int index=0){
    if(index==0)layers.Add(type);
    Node(type,()=>{N("Version",101);N("Name",label);N("MappingInformationType",map);N("ReferenceInformationType",type=="LayerElementMaterial"?"IndexToDirect":"Direct");data();},index);
   }
   if(g.Normals.Length>0)Layer("LayerElementNormal","ByPolygonVertex","",()=>N("Normals",new Values(g.Indices.Length*3,i=>g.Normals[g.Indices[i/3]][i%3])));
   void UV(System.Numerics.Vector2[] uv,int index){
    Layer("LayerElementUV","ByPolygonVertex","UV"+index,()=>N("UV",new Values(g.Indices.Length*2,i=>{
     var p=uv[g.Indices[i/2]];return i%2==0?p.X:1d-p.Y;
    })),index);
   }
   if(g.Uv1.Length>0)UV(g.Uv1,0);
   if(g.Uv2.Length>0)UV(g.Uv2,g.Uv1.Length==0?0:1);
   if(g.Colors1.Length>0)Layer("LayerElementColor","ByPolygonVertex","Color",()=>N("Colors",new Values(g.Indices.Length*4,i=>{
    var c=g.Colors1[g.Indices[i/4]];return ((i%4) switch{0=>c.R,1=>c.G,2=>c.B,_=>c.A})/255d;
   })));
   Layer("LayerElementMaterial","AllSame","",()=>N("Materials",new int[]{0}));
   void Describe(int index,IEnumerable<string> types)=>Node("Layer",()=>{
    N("Version",100);foreach(var t in types)Node("LayerElement",()=>{N("Type",t);N("TypedIndex",index);});
   },index);
   Describe(0,layers);if(g.Uv2.Length>0&&g.Uv1.Length>0)Describe(1,new[]{"LayerElementUV"});
  },id,name+"\0\u0001Geometry","Mesh");
  Node("Model",()=>{N("Version",232);Node("Properties70",()=>{});N("Culling","CullingOff");},id+1,name+"\0\u0001Model","Mesh");
  Node("Material",()=>{N("Version",102);N("ShadingModel","phong");Node("Properties70",()=>N("P","DiffuseColor","Color","","A",0.8,0.8,0.8));},id+2,material+"\0\u0001Material","");
  if(file==null)return;
  Node("Video",()=>{N("Type","Clip");N("Filename",file);N("RelativeFilename",file);},id+3,material+"\0\u0001Video","Clip");
  Node("Texture",()=>{N("Type","TextureVideoClip");N("Version",202);N("FileName",file);N("RelativeFilename",file);},id+4,material+"\0\u0001Texture","");
 }
 public static void Save(string path,Metamesh model,Dictionary<Mesh,(string material,string file)> parts,CancellationToken ct){
  if(parts.Count==0)throw new InvalidDataException("No triangles");
  string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
  using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536)){
   try{
    using var writer=new BinaryWriter(output,Encoding.UTF8,true);
    new Fbx(writer,ct).Write(model,parts);
    ct.ThrowIfCancellationRequested();
   }catch{output.Dispose();File.Delete(temp);throw;}
  }
  try{File.Move(temp,path);}finally{if(File.Exists(temp))File.Delete(temp);}
 }
 void Write(Metamesh model,Dictionary<Mesh,(string material,string file)> parts){
  w.Write(Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0\u001a\0"));w.Write(7400);
  Node("FBXHeaderExtension",()=>{N("FBXHeaderVersion",1003);N("FBXVersion",7400);N("Creator","DrapeForge");});
  Node("GlobalSettings",()=>{N("Version",1000);Node("Properties70",()=>{
   void Axis(string key,int v)=>N("P",key,"int","Integer","",v);
   Axis("UpAxis",2);Axis("UpAxisSign",1);Axis("FrontAxis",1);Axis("FrontAxisSign",-1);Axis("CoordAxis",0);Axis("CoordAxisSign",1);
   N("P","UnitScaleFactor","double","Number","",1d);
  });});
  int textures=parts.Values.Count(x=>x.file!=null);
  Node("Definitions",()=>{
   N("Version",100);N("Count",3*parts.Count+2*textures);
   void Def(string type,int count){if(count>0)Node("ObjectType",()=>N("Count",count),type);}
   Def("Model",parts.Count);Def("Geometry",parts.Count);Def("Material",parts.Count);Def("Video",textures);Def("Texture",textures);
  });
  Node("Objects",()=>{
   long id=1000;
   foreach(var (mesh,info) in parts){
    Part(mesh,id,string.IsNullOrWhiteSpace(mesh.Name)?model.Name:mesh.Name,info.material,info.file);id+=5;
   }
  });
  Node("Connections",()=>{
   long id=1000;
   foreach(var info in parts.Values){
    N("C","OO",id+1,0L);N("C","OO",id,id+1);N("C","OO",id+2,id+1);
    if(info.file!=null){N("C","OO",id+3,id+4);N("C","OP",id+4,id+2,"DiffuseColor");}
    id+=5;
   }
  });
  w.Write(new byte[13]);w.Write(Convert.FromHexString("FABCAB09D0C8D466B176FB831CF7267E"));
  w.Write(new byte[16-w.BaseStream.Position%16]);w.Write(0);w.Write(7400);w.Write(new byte[120]);
  w.Write(Convert.FromHexString("F85A8C6ADEF5D97EECE90CE3758F290B"));
 }
}
