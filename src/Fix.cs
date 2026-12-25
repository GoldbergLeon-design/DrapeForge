using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using TpacTool.Lib;
using TpacTool.IO;
static class Fix {
 static readonly HashSet<string> old=new(){
 "0A8BF8520C7F63651A4E845A2B57ECEBB235B04AFFE06DD053A64D98779DEB87",
 "AB33BD8CD67356F0DE2E297B7DD77AEE4F53CFA74988058CE90E7690BB99FFED",
 "D77A67EF6244B6CFC655150AA2BCF9AE25BC9F91E6432C178C9CA8B046BD12DB",
 "EAE8D2172EA986A421C814B66933D84AE3F21B1DFE138895EDA41B10FD367DA2"};
 static void Assert(bool ok){if(!ok)throw new InvalidDataException(L.T("Paket veya doku denetimi başarısız. Orijinal korundu.","Package or texture validation failed. Original preserved."));}
 static string Hash(string file){using var f=File.OpenRead(file);return Convert.ToHexString(SHA256.HashData(f));}
 static string Base(string stem,string mod)=>"$BASE/Modules/"+mod+"/AssetSources/"+stem+"/";
 public static int Prepare(string file,string output,string temp,string stem,string mod="Demirhane"){
 var p=new AssetPackage(file,true,false);
 var textures=p.Items.OfType<Texture>().ToDictionary(t=>t.Guid);
 Directory.CreateDirectory(temp);
 var idx=new MemoryStream();using var w=new BinaryWriter(idx);
 using var r=new BinaryReader(File.OpenRead(file));
 var header=r.ReadBytes(36);Assert(BitConverter.ToInt32(header,4)==2);
 long start=36L+BitConverter.ToInt64(header,28);w.Write(header);
 var offsets=new List<(long at,long value)>();
 foreach(var item in p.Items){
 byte[] prefix=r.ReadBytes(36);w.Write(prefix);var id=new Guid(prefix.AsSpan(16,16));Assert(id==item.Guid);
 var n=r.ReadInt32();w.Write(n);w.Write(r.ReadBytes(n));
 var meta=r.ReadBytes(checked((int)r.ReadInt64()));
 if(textures.TryGetValue(id,out var t)){
 Assert(t.Name.StartsWith(stem+"_t")&&t.Name.All(c=>char.IsAsciiLetterOrDigit(c)||c=='_'||c=='-'));
 string name=t.Name+".dds";
 var source=Encoding.UTF8.GetBytes(t.Source);var pos=meta.AsSpan().IndexOf(source);
 Assert(pos>=4&&source.Length>0&&BitConverter.ToInt32(meta,pos-4)==source.Length);
 using var buf=new MemoryStream();using var b=new BinaryWriter(buf);
 b.Write(meta,0,pos-4);var path=Encoding.UTF8.GetBytes(Base(stem,mod)+name);b.Write(path.Length);b.Write(path);
 b.Write(meta.AsSpan(pos+source.Length));meta=buf.ToArray();
 using var f=new FileStream(Path.Combine(temp,name),FileMode.CreateNew,FileAccess.ReadWrite);
 new DdsExporter{Texture=t}.Export(f);f.Flush();f.Position=0;using var dr=new BinaryReader(f);
 Assert(f.Length>128&&dr.ReadUInt32()==0x20534444&&dr.ReadUInt32()==124);dr.ReadUInt32();
 Assert(dr.ReadUInt32()==t.Height&&dr.ReadUInt32()==t.Width);
 }
 w.Write((long)meta.Length);w.Write(meta);w.Write(r.ReadUInt64());
 int seg=r.ReadInt32();w.Write(seg);
 for(int i=0;i<seg;i++){offsets.Add((idx.Position,r.ReadInt64()));w.Write(0L);w.Write(r.ReadBytes(61));}
 int k=r.ReadInt32();w.Write(k);w.Write(r.ReadBytes(checked(k*48)));
 }
 Assert(start==r.BaseStream.Position);
 idx.Position=28;w.Write(idx.Length-36);
 foreach(var o in offsets){idx.Position=o.at;w.Write(o.value+idx.Length-start);}
 using(var f=new FileStream(output,FileMode.CreateNew)){idx.WriteTo(f);r.BaseStream.CopyTo(f);f.Flush(true);}
 var check=new AssetPackage(output,true,false);Assert(check.Items.Count==p.Items.Count);
 foreach(var t in check.Items.OfType<Texture>())Assert(t.Source==Base(stem,mod)+t.Name+".dds"&&t.TexturePixels.Data!=null);
 foreach(var m in check.Items.OfType<Metamesh>())foreach(var part in m.Meshes)Assert(part.VertexStream.Data.Positions.Length>0);
 return textures.Count;
 }
 public static void Publish(string module,string stem,string temp){
 string root=Path.Combine(module,"AssetSources");Directory.CreateDirectory(root);
 var target=Path.Combine(root,stem);
 if(Directory.Exists(target)){
 foreach(var f in Directory.GetFiles(temp)){
 var dest=Path.Combine(target,Path.GetFileName(f));
 if(File.Exists(dest))Assert(Hash(f)==Hash(dest));else File.Copy(f,dest,false);}
 }else Directory.Move(temp,target);
 }
 public static string Repair(string module,string only=null){
 if(string.IsNullOrEmpty(module))throw new Exception(L.T("Demirhane bulunamadı.","Demirhane not found."));
 int count=0,total=0;
 var backup=Path.Combine(module,"DemirhaneYedek",DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
 foreach(var stem in new[]{"coat1","coat2","great_prankh_helm","mail_with_tabbard2"}){
 if(only!=null&&stem!=only)continue;var file=Path.Combine(module,"Assets",stem,stem+".tpac");
 if(!File.Exists(file))continue;
 var hash=Hash(file);if(!old.Contains(hash))continue;
 Directory.CreateDirectory(backup);
 var stage=Path.Combine(backup,stem+".new");var temp=Path.Combine(backup,stem+"_dds");
 int n=Prepare(file,stage,temp,stem,Path.GetFileName(module));
 Publish(module,stem,temp);
 Assert(Hash(file)==hash);
 File.Replace(stage,file,Path.Combine(backup,stem+".bak"));
 count++;total+=n;
 }
 return count==0?"":L.T($"{count} paket onarıldı. {total} DDS oluşturuldu.\nYedekler   {backup}",$"{count} packages repaired. {total} DDS created.\nBackups   {backup}");
 }
}






