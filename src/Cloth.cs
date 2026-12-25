using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;using System.Windows.Controls;
using TpacTool.Lib;
using P=System.IO.Path;

static class Cloth {
 static void Check(bool ok){if(!ok)throw new InvalidDataException(L.T("Pelerin biçimi veya kemikleri uyumsuz. İşlem durduruldu.","Unsupported cape or bone data. Operation stopped."));}
 static float Smooth(float x){x=Math.Clamp(x,0,1);return x*x*(3-2*x);}
 static bool Fit(float x,float y,float z,int alpha,byte[] bone,float[] w){
 if(z<1.18f||z>1.68f||Math.Abs(x)<.125f||Math.Abs(x)>.55f||alpha>160)return false;
 int clav=x<0?14:21,arm=clav+1;
 float t=Smooth((Math.Abs(x)-.125f)/.19f)*Smooth((z-1.18f)/.17f)*(1-Smooth((Math.Abs(y)-.13f)/.18f))*(1-Smooth(alpha/160f));
 float sum=w.Sum();if(t<.005f||sum<.7f)return false;
 var parts=new Dictionary<byte,float>();
 for(int k=0;k<4;k++)if(w[k]>0)parts[bone[k]]=parts.GetValueOrDefault(bone[k])+w[k]/sum;
 float move=0;
 foreach(byte b in new byte[]{9,10,11,12})if(parts.TryGetValue(b,out var u)){var shift=u*t*.54f;parts[b]-=shift;move+=shift;}
 if(move<.005f)return false;
 parts[(byte)clav]=parts.GetValueOrDefault((byte)clav)+move*.32f;
 parts[(byte)arm]=parts.GetValueOrDefault((byte)arm)+move*.68f;
 var best=parts.OrderByDescending(x=>x.Value).Take(4).ToArray();float total=best.Sum(x=>x.Value);
 for(int k=0;k<4;k++){bone[k]=k<best.Length?best[k].Key:(byte)0;w[k]=k<best.Length?best[k].Value/total:0;}
 return true;
 }
 static byte[] Encode(Action<BinaryWriter> emit){using var s=new MemoryStream();using var w=new BinaryWriter(s);emit(w);return s.ToArray();}
 static int Adjust(Mesh part,Dictionary<(Guid,Guid),(byte[],byte[])> edits){
 var stream=part.VertexStream;var v=stream.Data;
 var edit=part.EditData;Check(edit!=null&&part.SkinDataSize>0);
 var e=edit.Data;Check(v.Positions.Length==v.Colors1.Length&&e.Bones.Length==e.Positions.Length);
 byte[] V()=>Encode(w=>{foreach(var b in v.BoneWeights){w.Write(b.W1);w.Write(b.W2);w.Write(b.W3);w.Write(b.W4);}foreach(var i in v.BoneIndices){w.Write(i.B1);w.Write(i.B2);w.Write(i.B3);w.Write(i.B4);}});
 byte[] E()=>Encode(w=>e.WriteData(w,edit.UserData));
 var v0=V();var e0=E();int count=0;
 for(int i=0;i<v.Positions.Length;i++){
 var p=v.Positions[i];var bi=v.BoneIndices[i];var bw=v.BoneWeights[i];
 byte[] ids={bi.B1,bi.B2,bi.B3,bi.B4};float[] ws={bw.W1/255f,bw.W2/255f,bw.W3/255f,bw.W4/255f};
 if(!Fit(p.X,p.Y,p.Z,v.Colors1[i].A,ids,ws))continue;
 bi.B1=ids[0];bi.B2=ids[1];bi.B3=ids[2];bi.B4=ids[3];
 bw.W2=(byte)Math.Round(ws[1]*255);bw.W3=(byte)Math.Round(ws[2]*255);bw.W4=(byte)Math.Round(ws[3]*255);bw.W1=checked((byte)(255-bw.W2-bw.W3-bw.W4));
 v.BoneIndices[i]=bi;v.BoneWeights[i]=bw;count++;
 }
 if(count==0)return 0;
 var alphas=new int[e.Positions.Length];
 foreach(var vert in e.Vertices)alphas[vert.PositionIndex]=Math.Max(alphas[vert.PositionIndex],(int)vert.Color.A);
 int updated=0;
 for(int i=0;i<e.Positions.Length;i++){
 var p=e.Positions[i];var b=e.Bones[i];byte[] ids={b.B0,b.B1,b.B2,b.B3};float[] ws={b.W0,b.W1,b.W2,b.W3};
 if(!Fit(p.X,p.Y,p.Z,alphas[i],ids,ws))continue;
 b.B0=ids[0];b.B1=ids[1];b.B2=ids[2];b.B3=ids[3];b.W0=ws[0];b.W1=ws[1];b.W2=ws[2];b.W3=ws[3];e.Bones[i]=b;updated++;
 }
 Check(updated>0);
 edits.Add((part.Guid,stream.TypeGuid),(v0,V()));edits.Add((part.Guid,edit.TypeGuid),(e0,E()));return count;
 }
 static byte[] Body(byte[] data,string name){
 if(name=="cape_body_02")return data;
 var b=Encoding.UTF8.GetBytes(name);int start=data.AsSpan().IndexOf(b);Check(b.Length>0&&start>=4&&BitConverter.ToInt32(data,start-4)==b.Length);
 return Encode(w=>{w.Write(data,0,start-4);w.Write(12);w.Write(Encoding.ASCII.GetBytes("cape_body_02"));w.Write(data.AsSpan(start+b.Length));});
 }
 static int RestoreLeather(Metamesh mesh,byte[] data){
 int changed=0,at=0;
 foreach(var part in mesh.Meshes){
 var c=part.ClothingMaterial;
 if(c==null||(!string.IsNullOrEmpty(c.Name)&&c.Name!="heavy_leather"))continue;
 if(c.BendingStiffness!=.5f||c.ShearingStiffness!=.5f||c.StretchingStiffness!=.5f)continue;
 var old=Encode(c.WritePrimaryData);
 int offset=data.AsSpan(at).IndexOf(old);Check(offset>=0);offset+=at;
 c.BendingStiffness=c.ShearingStiffness=c.StretchingStiffness=1f;
 var current=Encode(c.WritePrimaryData);
 Check(old.Length==current.Length);
 current.CopyTo(data,offset);at=offset+old.Length;changed++;
 }
 return changed;
 }
 static string Result(int n,int tuned)=>L.T($"Omuz uyumu • {n} köşe. ",$"Shoulder fit • {n} vertices. ")+(tuned==0?L.T("Sertlik korundu.","Stiffness unchanged."):L.T("Ağır deri sertliği 1 olarak geri yüklendi.","Heavy leather stiffness restored to 1."));
 static int Rewrite(string file,string output,string stem,out int tuned,bool onlyProfile=false,bool weights=true){
 tuned=0;
 var pkg=new AssetPackage(file,true,false);
 var model=pkg.Items.OfType<Metamesh>().Single(m=>m.Name==stem);
 var sim=pkg.Items.OfType<Metamesh>().SingleOrDefault(m=>m.Guid==model.ClothMetamesh);
 Check(model.ClothMetamesh!=Guid.Empty&&Catalog.Guess(stem)==3&&model.Meshes.Any(m=>m.Flags.Contains("uses_cloth_simulation")));
 bool leather=sim!=null&&sim.Meshes.Count>0&&sim.Meshes.All(x=>x.ClothingMaterial?.Name=="heavy_leather");var keep=pkg.Items.OfType<Metamesh>().SelectMany(m=>m.Meshes).Select(m=>(m.EditData.Data,m.VertexStream.Data)).ToList();var edits=new Dictionary<(Guid,Guid),(byte[],byte[])>();
 int count=0;
 if(!onlyProfile&&weights)foreach(var mesh in new[]{model,sim}.Where(a=>a!=null))foreach(var part in mesh.Meshes)count+=Adjust(part,edits);
 Check(!weights||onlyProfile||count>0);
 using var src=File.OpenRead(file);using var r=new BinaryReader(src);
 using var idx=new MemoryStream();using var w=new BinaryWriter(idx);
 var head=r.ReadBytes(36);Check(BitConverter.ToInt32(head,4)==2);w.Write(head);
 var blocks=new List<(long pos,long off,long size,byte[] data)>();
 foreach(var item in pkg.Items){
 var prefix=r.ReadBytes(36);Check(new Guid(prefix.AsSpan(16,16))==item.Guid);w.Write(prefix);
 int n=r.ReadInt32();w.Write(n);w.Write(r.ReadBytes(n));var meta=r.ReadBytes(checked((int)r.ReadInt64()));
 if(item==model&&!onlyProfile)meta=Body(meta,model.UnknownString);if(leather&&(item==model||item==sim))tuned+=RestoreLeather((Metamesh)item,meta);
 w.Write((long)meta.Length);w.Write(meta);w.Write(r.ReadUInt64());
 int segments=r.ReadInt32();w.Write(segments);
 for(int i=0;i<segments;i++){
 long off=r.ReadInt64(),raw=r.ReadInt64(),size=r.ReadInt64();byte[] tail=r.ReadBytes(45);
 Check(off>=0&&size>=0&&size<=src.Length-off);
 byte[] bytes=null;
 if(edits.Remove((new Guid(tail.AsSpan(0,16)),new Guid(tail.AsSpan(16,16))),out var change)){
 var pos=src.Position;src.Position=off;
 Check(raw>=change.Item1.Length&&change.Item1.Length==change.Item2.Length&&tail[44]<=1&&size<=128000000&&raw<=256000000);
 var packed=r.ReadBytes((int)size);src.Position=pos;
 var original=tail[44]==0?packed:LZ4.LZ4Codec.Decode(packed,0,packed.Length,(int)raw);
 Check(original.Length==raw);
 if(raw!=change.Item1.Length){int half=change.Item1.Length/2;for(int a=0;a<2;a++){var find=change.Item1.AsSpan(a*half,half);var offset=original.AsSpan().IndexOf(find);Check(offset>=0&&original.AsSpan(offset+1).IndexOf(find)<0);change.Item2.AsSpan(a*half,half).CopyTo(original.AsSpan(offset));}}else for(int k=0;k<raw;k++)if(change.Item1[k]!=change.Item2[k]){Check(original[k]==change.Item1[k]);original[k]=change.Item2[k];}
 bytes=tail[44]==0?original:LZ4.LZ4Codec.Encode(original,0,original.Length);size=bytes.Length;
 }
 blocks.Add((idx.Position,off,size,bytes));w.Write(0L);w.Write(raw);w.Write(size);w.Write(tail);
 }
 int deps=r.ReadInt32();w.Write(deps);w.Write(r.ReadBytes(checked(48*deps)));
 }
 Check(edits.Count==0&&src.Position==36+BitConverter.ToInt64(head,28));
 idx.Position=28;w.Write(idx.Length-36);
 long cursor=idx.Length;foreach(var b in blocks){idx.Position=b.pos;w.Write(cursor);cursor+=b.size;}
 using(var target=new FileStream(output,FileMode.CreateNew)){
 idx.WriteTo(target);var buf=new byte[1024*1024];
 foreach(var block in blocks){if(block.data!=null){target.Write(block.data);continue;}
 src.Position=block.off;long left=block.size;while(left>0){int n=src.Read(buf,0,(int)Math.Min(left,buf.Length));Check(n>0);target.Write(buf,0,n);left-=n;}}
 Check(target.Length==cursor);target.Flush(true);}
 var again=new AssetPackage(output,true,false);
 foreach(var m in pkg.Items.OfType<Metamesh>()){
 var check=again.Items.OfType<Metamesh>().Single(y=>y.Guid==m.Guid);
 Check(Direct.Same(m,check)&&check.ClothMetamesh==m.ClothMetamesh&&(m!=model||check.UnknownString=="cape_body_02"));
 Direct.Validate(check);
 for(int i=0;i<m.Meshes.Count;i++){
 var a=m.Meshes[i];var b=check.Meshes[i];
 Check(a.ClothingMaterial.AnchorStiffness==b.ClothingMaterial.AnchorStiffness&&a.ClothingMaterial.Damping==b.ClothingMaterial.Damping&&a.ClothingMaterial.BendingStiffness==b.ClothingMaterial.BendingStiffness&&a.ClothingMaterial.ShearingStiffness==b.ClothingMaterial.ShearingStiffness&&a.ClothingMaterial.StretchingStiffness==b.ClothingMaterial.StretchingStiffness);
 Check(a.EditData.Data.Bones.SequenceEqual(b.EditData.Data.Bones)&&a.VertexStream.Data.Colors1.SequenceEqual(b.VertexStream.Data.Colors1));
 }}
 GC.KeepAlive(keep);return count;
 }
 static string Hash(string path){using var s=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(s));}
 public static bool Legacy(string file){
 var marker=P.Combine(Directory.GetParent(file).Parent.Parent.FullName,"DemirhaneYedek","Cloth",P.GetFileNameWithoutExtension(file),"version.txt");
 return File.Exists(marker)&&File.ReadAllLines(marker).Length==2;
 }
 static string Backup(string module,string stem)=>P.Combine(module,"DemirhaneYedek","Cloth",stem);
 public static bool OriginalMatches(string module,string stem,Metamesh model,Metamesh installed){
 if(Catalog.Guess(stem)!=3)return false;
 var dir=Backup(module,stem);string old=P.Combine(dir,"original.bak"),stamp=P.Combine(dir,"version.txt");
 if(!File.Exists(old)||!File.Exists(stamp))return false;
 var lines=File.ReadAllLines(stamp);if(lines.Length<2||Hash(old)!=lines[1])return false;
 var copy=new AssetPackage(old,true,false).Items.OfType<Metamesh>().FirstOrDefault(m=>m.Name==stem);
 return copy!=null&&copy.Guid==installed.Guid&&Direct.Same(copy,model);
 }
 public static string Auto(string module,string stem){
 if(Catalog.Guess(stem)!=3)return "";
 var file=P.Combine(module,"Assets",stem,stem+".tpac");
 try{
 var dir=Backup(module,stem);var old=P.Combine(dir,"original.bak");
 if(File.Exists(old))return Legacy(file)?"\n"+Apply(file):"";
 var pkg=new AssetPackage(file,true,false);
 var main=pkg.Items.OfType<Metamesh>().FirstOrDefault(m=>m.Name==stem);
 if(main==null||main.ClothMetamesh==Guid.Empty||!main.Meshes.Any(x=>x.Flags.Contains("uses_cloth_simulation")))return "";
 var sim=pkg.Items.OfType<Metamesh>().FirstOrDefault(m=>m.Guid==main.ClothMetamesh);
 if(sim==null||sim.Meshes.Count==0||main.UnknownString=="cape_body_02"||string.IsNullOrEmpty(main.UnknownString))return "";
 if(!sim.Meshes.All(x=>x.ClothingMaterial?.Name=="heavy_leather"))return "";
 if(!pkg.Items.OfType<Texture>().Any(t=>t.Source?.StartsWith("$BASE/Modules/"+P.GetFileName(module)+"/AssetSources/"+stem+"/")==true))return "";
 int total=0,spine=0;
 foreach(var part in main.Meshes.Where(p=>p.Lod==0)){
 var v=part.VertexStream.Data;
 if(part.SkinDataSize==0||v.Colors1?.Length!=v.Positions.Length)return "";
 for(int i=0;i<v.Positions.Length;i++){
 var p=v.Positions[i];
 if(Math.Abs(p.X)<.2f||Math.Abs(p.X)>.55f||p.Z<1.22f||p.Z>1.68f||v.Colors1[i].A>25)continue;
 total++;
 var b=v.BoneIndices[i];var w=v.BoneWeights[i];
 int torso=(b.B1 is >=9 and <=12?w.W1:0)+(b.B2 is >=9 and <=12?w.W2:0)+(b.B3 is >=9 and <=12?w.W3:0)+(b.B4 is >=9 and <=12?w.W4:0);
 if(torso>127)spine++;
 }}
 if(total<10)return "";
 return "\n"+Apply(file,spine*2>=total);
 }catch(Exception ex){return "\n"+L.T("Pelerin ayarı atlandı • ","Cape adjustment skipped • ")+ex.Message;}
 }
 static string Apply(string file,bool weights=false){
 string stem=P.GetFileNameWithoutExtension(file);
 var module=Directory.GetParent(file).Parent.Parent.FullName;
 Target.Read(module);
 Check(P.GetFullPath(P.Combine(module,"Assets",stem,stem+".tpac")).Equals(P.GetFullPath(file),StringComparison.OrdinalIgnoreCase));
 string dir=P.Combine(module,"DemirhaneYedek","Cloth",stem);Directory.CreateDirectory(dir);
 string old=P.Combine(dir,"original.bak"),stamp=P.Combine(dir,"version.txt");
 string tmp=P.Combine(dir,Guid.NewGuid()+".tmp");var hash=Hash(file);
 try{
 if(File.Exists(old)){
 var lines=File.ReadAllLines(stamp);
 if((lines.Length!=2&&lines.Length!=3)||hash!=lines[0]||Hash(old)!=lines[1])throw new Exception(L.T("Paket sonradan değişmiş. Üzerine yazılmadı. Yedek • ","Package changed since fitting. No overwrite. Backup • ")+old);
 if(lines.Length==2){
 Rewrite(file,tmp,stem,out int fixedCount,true);
 Check(Hash(file)==hash);
 if(fixedCount>0)File.Replace(tmp,file,P.Combine(dir,Guid.NewGuid()+".bak"));
 File.WriteAllLines(stamp,new[]{Hash(file),lines[1],"3"});
 return L.T("Omuz ayarı korundu. ","Shoulder adjustment preserved. ")+(fixedCount>0?L.T("Sertlik 1 oldu.","Stiffness set to 1."):L.T("Sertlik değişmedi.","Stiffness unchanged."));
 }
 return "";}
 int n=Rewrite(file,tmp,stem,out int tuned,false,weights);Check(Hash(file)==hash);
 File.WriteAllLines(stamp,new[]{Hash(tmp),hash,"3"});File.Replace(tmp,file,old);
 return stem+" • "+(n>0?Result(n,tuned):L.T("Kol çarpışma alanı genişletildi, omuz ağırlıkları korundu.","Arm collision expanded, shoulder weights preserved."));
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}


