using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using TpacTool.Lib;
using Mat=TpacTool.Lib.Material;
static class Direct {
 record Block(string File,long Offset,long Size,long Patch);
 static void Check(bool ok,string msg){if(!ok)throw new InvalidDataException(msg);}
 static byte[] Read(BinaryReader r,long n){
 Check(n>=0&&n<=64000000,L.T("Geçersiz kayıt boyutu.","Invalid entry size."));var b=r.ReadBytes((int)n);Check(b.Length==n,L.T("Eksik TPAC verisi.","Incomplete TPAC data."));return b;}
 static byte[] Skin(byte[] meta,Mat m){
 if(m.VertexLayoutFlags.Contains("skinning")||m.VertexLayoutFlags.Contains("skinning_precise"))return meta;
 using var r=new BinaryReader(new MemoryStream(meta));r.BaseStream.Position=28;
 int count=r.ReadInt32();Check(count==m.Flags.Count,L.T("Farklı malzeme sürümü.","Different material version."));
 foreach(var flag in m.Flags)Check(Encoding.UTF8.GetString(Read(r,r.ReadInt32()))==flag,L.T("Bayrak uyuşmuyor.","Flag mismatch."));
 r.ReadUInt32();int pos=(int)r.BaseStream.Position;
 Check(r.ReadInt32()==m.VertexLayoutFlags.Count,L.T("Vertex Layout okunamadı.","Cannot read vertex layout."));
 using var s=new MemoryStream();using var w=new BinaryWriter(s);w.Write(meta,0,pos);w.Write(m.VertexLayoutFlags.Count+1);w.Write(8);w.Write(Encoding.ASCII.GetBytes("skinning"));w.Write(meta,pos+4,meta.Length-pos-4);return s.ToArray();}
 public static int Validate(Metamesh m){
 int n=0;
 foreach(var x in m.Meshes){
 var d=x.VertexStream?.Data;int len=d?.Positions?.Length??0;
 Check(len>0&&d.Indices.Length>=3&&d.Indices.All(i=>i>=0&&i<len),L.T("Bozuk yüzey: ","Invalid surface • ")+x.Name);
 if(x.SkinDataSize==0){n+=len;continue;} Check(d.BoneIndices?.Length==len&&d.BoneWeights?.Length==len,L.T("Kemik verisi eksik: ","Missing bone data • ")+x.Name);
 for(int i=0;i<len;i++){
 var a=d.BoneWeights[i];var b=d.BoneIndices[i];
 Check(a.W1+a.W2+a.W3+a.W4>0,L.T("Ağırlıksız köşe: ","Unweighted vertex • ")+x.Name);
 if((a.W1>0&&b.B1==255)||(a.W2>0&&b.B2==255)||(a.W3>0&&b.B3==255)||(a.W4>0&&b.B4==255))throw new Exception(L.T("Geçersiz kemik: ","Invalid bone • ")+x.Name);}
 n+=len;}Check(n>0,L.T("Model boş.","Empty model."));return n;}
 static bool SamePixels(Texture a,Texture b){var x=a.TexturePixels.Data.RawImage;var y=b.TexturePixels.Data.RawImage;return x.Length==y.Length&&x.Zip(y).All(pair=>pair.First.Length==pair.Second.Length&&pair.First.Zip(pair.Second).All(level=>level.First.AsSpan().SequenceEqual(level.Second)));} public static bool Same(Metamesh a,Metamesh b)=>a.Meshes.Count==b.Meshes.Count&&a.Meshes.Zip(b.Meshes).All(z=>z.First.Lod==z.Second.Lod&&z.First.VertexStream.Data.Positions.SequenceEqual(z.Second.VertexStream.Data.Positions)&&z.First.VertexStream.Data.Indices.SequenceEqual(z.Second.VertexStream.Data.Indices)&&z.First.VertexStream.Data.BoneWeights.SequenceEqual(z.Second.VertexStream.Data.BoneWeights)&&z.First.VertexStream.Data.BoneIndices.SequenceEqual(z.Second.VertexStream.Data.BoneIndices)); public static string Install(Pack p,Metamesh model,string module,Action<string> status,CancellationToken ct){
 var stem=Pack.Safe(model.Name);
 if(System.Text.RegularExpressions.Regex.IsMatch(stem,@"^(CON|AUX|PRN|NUL|COM\d|LPT\d)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))stem="_"+stem;
 string dest=Path.Combine(module,"Assets",stem);
  p.sources.SetModule(module);var originalModel=model;model=Fabric.Resolve(p,model,ct);var profiles=new Fabric(module);
 var existing=Path.Combine(dest,stem+".tpac");AssetPackage previous=null;
 Metamesh prior=null;byte[] oldHash=null;
 if(Directory.Exists(dest)||File.Exists(dest)){
 Check(File.Exists(existing),L.T("Klasör kullanımda.","Folder in use."));
 using(var stream=File.OpenRead(existing))oldHash=System.Security.Cryptography.SHA256.HashData(stream);
 var saved=previous=new AssetPackage(existing,true,false);
 prior=saved.Items.OfType<Metamesh>().SingleOrDefault(x=>x.Name==stem);
 Check(prior!=null&&(Same(prior,model)||Cloth.OriginalMatches(module,stem,model,prior)),L.T("Aynı isimde farklı model var. Korundu.","A different model has the same name. Original preserved."));
 if(prior.ClothMetamesh==Guid.Empty||saved.Items.OfType<Metamesh>().Any(x=>x.Guid==prior.ClothMetamesh)||p.sources.NativeCloth(prior.ClothMetamesh)){
 Check(prior.ClothMetamesh!=Guid.Empty||model.ClothMetamesh==Guid.Empty,L.T("Mevcut modelin kumaş ayarı farklı. Korundu.","Existing cloth settings differ. Original preserved."));
 return stem+L.T(" • Mevcut model korundu"," • Existing model preserved");}
 Check(prior.ClothMetamesh==model.ClothMetamesh&&saved.Items.OfType<Metamesh>().Count()==1,L.T("Kumaş kaynağı uyuşmuyor. Korundu.","Cloth source mismatch. Original preserved."));
 }
 status(L.T("Geometri ve kemik bağlantıları denetleniyor","Checking geometry and bone weights"));int vertices=Validate(model);
 var external=new HashSet<Guid>();var chosen=new Dictionary<Guid,AssetItem>();var skin=new HashSet<Guid>();
 void Collect(AssetItem a){
 if(a==null||!chosen.TryAdd(a.Guid,a))return;
 if(a is Metamesh mm){
 if(mm.ClothMetamesh!=Guid.Empty&&!p.sources.NativeCloth(mm.ClothMetamesh)){var cloth=p.sources.Find<Metamesh>(p,mm.ClothMetamesh,ct);Check(cloth!=null&&cloth!=mm&&cloth.Meshes.Count>0,L.T("Kumaş modeli bulunamadı. Kaynak TPAC dosyalarını aynı klasöre koy veya Paket ekle ile yükle. ","Missing simulation mesh. Keep the source TPAC files together or use Add package. ")+mm.ClothMetamesh);Validate(cloth);Collect(cloth);}
 Collect(p.Find<Mat>(mm.Material));
 foreach(var x in mm.Meshes){
 foreach(var id in new[]{x.Material.Guid,x.SecondMaterial.Guid}){
 if(id==Guid.Empty)continue;
 var mat=p.sources.Find<Mat>(p,id,ct);
 Check(mat!=null,L.T("Eksik malzeme paketi. Paket ekle ile kaynak malzemeleri yükle. ","Use Add package to load missing materials. ")+x.Name);
 if(x.SkinDataSize>0)skin.Add(id);Collect(mat);}
 if(mm==model)Check(x.Material.Guid!=Guid.Empty||x.SecondMaterial.Guid!=Guid.Empty,L.T("Ana malzeme eksik: ","Missing main material • ")+x.Name);}
 }else if(a is Mat mat){
 foreach(var dep in mat.Textures.Values.Where(t=>t.Guid!=Guid.Empty)){
 var tex=p.Find<Texture>(dep.Guid);if(tex==null||!tex.HasPixelData){if(p.sources.NativeTexture(dep.Guid)){external.Add(dep.Guid);continue;}tex=p.sources.Find<Texture>(p,dep.Guid,ct);}
 Check(tex!=null&&tex.HasPixelData,L.T("Eksik doku paketi. Paket ekle ile dokuları yükle. ","Use Add package to load missing textures. ")+mat.Name);Collect(tex);}}
 }
 status(L.T("Malzemeler ve dokular aranıyor","Looking for materials and textures"));Collect(model);
 var ids=new Dictionary<Guid,Guid>();void AddId(Guid g){if(g!=Guid.Empty)ids.TryAdd(g,Guid.NewGuid());}
 foreach(var a in chosen.Values){AddId(a.Guid);if(a is Metamesh mm)foreach(var x in mm.Meshes)AddId(x.Guid);}
 if(prior!=null){foreach(var item in chosen.Values.Where(x=>x!=model&&x is not Metamesh)){var matches=previous.Items.Where(x=>x.GetType()==item.GetType()).ToArray();if(matches.Length==1&&chosen.Values.Count(x=>x.GetType()==item.GetType())==1)ids[item.Guid]=matches[0].Guid;else if(item is Texture tx){var former=previous.Items.OfType<Texture>().Where(x=>x.Width==tx.Width&&x.Height==tx.Height&&SamePixels(x,tx)).ToArray();if(former.Length==1&&!ids.ContainsValue(former[0].Guid))ids[item.Guid]=former[0].Guid;}}ids[model.Guid]=prior.Guid;for(int l=0;l<model.Meshes.Count;l++)if(model.Meshes[l].Guid!=Guid.Empty)ids[model.Meshes[l].Guid]=prior.Meshes[l].Guid;} Guid Map(Guid g)=>ids.GetValueOrDefault(g,g);
 var first=ids.GroupBy(x=>x.Key.ToByteArray()[0]).ToDictionary(g=>g.Key,g=>g.Select(x=>(src:x.Key.ToByteArray(),dst:x.Value.ToByteArray())).ToArray());
 byte[] Patch(byte[] data){
 for(int i=0;i+16<=data.Length;i++)if(first.TryGetValue(data[i],out var group))foreach(var q in group)if(data.AsSpan(i,16).SequenceEqual(q.src)){q.dst.CopyTo(data,i);i+=15;break;}return data;}
 var blocks=new List<Block>();
 var index=new MemoryStream();using var wr=new BinaryWriter(index);
 wr.Write(0x43415054);wr.Write(2);wr.Write(Guid.NewGuid().ToByteArray());wr.Write(chosen.Count);wr.Write(0L);
 var seen=new HashSet<Guid>();int j=0;
 foreach(var path in p.sources.Files(p)){
 using var r=new BinaryReader(File.OpenRead(path));var fs=r.BaseStream;
 Check(r.ReadInt32()==0x43415054,L.T("TPAC değil.","Not a TPAC file."));int ver=r.ReadInt32();Check(ver is 1 or 2,L.T("TPAC sürümü desteklenmiyor.","Unsupported TPAC version."));
 fs.Position=24;int cnt=r.ReadInt32();long end=36L+r.ReadUInt32();fs.Position=36;
 for(int i=0;i<cnt;i++){
 ct.ThrowIfCancellationRequested();var type=Read(r,16);Guid id=new(Read(r,16));uint version=ver==2?r.ReadUInt32():0;
 Read(r,r.ReadInt32());long len=r.ReadInt64();bool take=chosen.TryGetValue(id,out var a)&&seen.Add(id);
 if(!take){fs.Seek(len+8,SeekOrigin.Current);int k=r.ReadInt32();fs.Seek(k*69L,SeekOrigin.Current);int u=r.ReadInt32();fs.Seek(u*48L,SeekOrigin.Current);continue;}
 wr.Write(type);wr.Write(Map(id).ToByteArray());wr.Write(version);
 string name=a==model?stem:stem+"_"+(a is Texture?"t":a is Mat?"m":"c")+(++j);
 var nm=Encoding.UTF8.GetBytes(name);wr.Write(nm.Length);wr.Write(nm);
 var meta=Read(r,len);if(a is Metamesh clothItem)meta=profiles.Update(clothItem,meta);
 if(a is Mat mat&&skin.Contains(id))meta=Skin(meta,mat);
 wr.Write((long)meta.Length);wr.Write(Patch(meta));wr.Write(r.ReadUInt64());
 int n=r.ReadInt32();Check(n>=0&&n<100000,L.T("Hatalı veri sayısı.","Invalid data count."));wr.Write(n);
 for(int z=0;z<n;z++){
 long offset=r.ReadInt64(),raw=r.ReadInt64(),size=r.ReadInt64();
 Check(offset>=end&&size>=0&&size<=fs.Length-offset,L.T("Eksik veri bloğu.","Missing data block."));
 blocks.Add(new(path,offset,size,index.Position));wr.Write(0L);wr.Write(raw);wr.Write(size);wr.Write(Map(new Guid(Read(r,16))).ToByteArray());wr.Write(Read(r,29));}
 int deps=r.ReadInt32();wr.Write(deps);wr.Write(Patch(Read(r,48L*deps)));}
 Check(fs.Position==end,L.T("Desteklenmeyen TPAC dizini.","Unsupported TPAC index."));}
 Check(seen.Count==chosen.Count,L.T("Kayıtlar eksik.","Missing entries."));
 index.Position=28;wr.Write(index.Length-36);long cursor=index.Length;
 foreach(var b in blocks){index.Position=b.Patch;wr.Write(cursor);cursor+=b.Size;}
 string stage=Path.Combine(module,".demirhane-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(stage);
 try{
 var file=Path.Combine(stage,stem+".tpac");
 status(L.T("Model ve dokular yazılıyor","Writing model and textures"));
 using(var stream=File.Create(file)){
 index.WriteTo(stream);var buf=new byte[1024*1024];
 foreach(var group in blocks.GroupBy(b=>b.File)){
 using var src=File.OpenRead(group.Key);
 foreach(var b in group){src.Position=b.Offset;long left=b.Size;while(left>0){ct.ThrowIfCancellationRequested();int got=src.Read(buf,0,(int)Math.Min(buf.Length,left));if(got==0)throw new EndOfStreamException();stream.Write(buf,0,got);left-=got;}}}
 Check(stream.Length==cursor,L.T("Yazım tamamlanamadı.","Write incomplete."));stream.Flush(true);}
 status(L.T("Yeni paket tekrar okunuyor","Reading back the package"));
 var verify=new AssetPackage(file,true,false);var table=verify.Items.ToDictionary(x=>x.Guid);
 Check(table.Count==chosen.Count,L.T("Kayıt sayısı uyuşmuyor.","Entry count mismatch."));
 var copy=(Metamesh)table[Map(model.Guid)];foreach(var source in chosen.Values.OfType<Metamesh>()){var dstMesh=(Metamesh)table[Map(source.Guid)];profiles.Verify(source,dstMesh);Check(dstMesh.ClothMetamesh==Map(source.ClothMetamesh)&&Same(source,dstMesh),L.T("Kumaş veya geometri değişti.","Cloth or geometry changed."));if(dstMesh.ClothMetamesh!=Guid.Empty&&!p.sources.NativeCloth(dstMesh.ClothMetamesh))Check(table.TryGetValue(dstMesh.ClothMetamesh,out var sim)&&sim is Metamesh,L.T("Kumaş bağlantısı eksik.","Missing cloth link."));}
 Check(copy.Name==stem&&Validate(copy)==vertices&&copy.Meshes.Count==model.Meshes.Count,L.T("Model doğrulanamadı.","Model validation failed."));
 for(int i=0;i<copy.Meshes.Count;i++){
 var src=model.Meshes[i];var dst=copy.Meshes[i];
 Check(dst.Material.Guid==Map(src.Material.Guid)&&dst.SecondMaterial.Guid==Map(src.SecondMaterial.Guid)&&dst.Lod==src.Lod,L.T("Parça eşleşmedi.","Part mismatch."));
 var x=src.VertexStream.Data;var y=dst.VertexStream.Data;
 Check(src.SkinDataSize==dst.SkinDataSize&&(src.SkinDataSize==0||(x.BoneIndices.SequenceEqual(y.BoneIndices)&&x.BoneWeights.SequenceEqual(y.BoneWeights)))&&x.Positions.SequenceEqual(y.Positions)&&x.Indices.SequenceEqual(y.Indices),L.T("Kemik verisi değişti.","Bone data changed."));}
 foreach(var t in table.Values.OfType<Texture>()){ct.ThrowIfCancellationRequested(); Check(t.TexturePixels?.Data!=null,L.T("Doku okunamadı: ","Cannot read texture • ")+t.Name);}foreach(var id in chosen.Values.OfType<Mat>().Select(m=>m.Guid)){
 var mat=(Mat)table[Map(id)];if(skin.Contains(id))Check(mat.VertexLayoutFlags.Any(f=>f=="skinning"||f=="skinning_precise"),L.T("Skinning eksik.","Missing skinning."));
 if(!skin.Contains(id))Check(mat.VertexLayoutFlags.SequenceEqual(((Mat)chosen[id]).VertexLayoutFlags),L.T("Sabit malzeme değişti.","Static material changed."));foreach(var tex in mat.Textures.Values.Where(t=>t.Guid!=Guid.Empty))Check(external.Contains(tex.Guid)||(table.TryGetValue(tex.Guid,out var local)&&local is Texture t&&t.HasPixelData),L.T("Doku doğrulanamadı.","Texture validation failed."));}
 ct.ThrowIfCancellationRequested();status(L.T("DDS kaynakları hazırlanıyor","Preparing DDS files"));var built=file+".new";var srcDir=Path.Combine(stage,"dds");Fix.Prepare(file,built,srcDir,stem,Path.GetFileName(module));ct.ThrowIfCancellationRequested();File.Move(built,file,true);Fix.Publish(module,stem,srcDir);if(Directory.Exists(srcDir))Directory.Delete(srcDir,true);Directory.CreateDirectory(Path.GetDirectoryName(dest));if(prior==null)Directory.Move(stage,dest);else{var backup=Path.Combine(module,"DemirhaneYedek");Directory.CreateDirectory(backup);using(var stream=File.OpenRead(existing))Check(oldHash.SequenceEqual(System.Security.Cryptography.SHA256.HashData(stream)),L.T("Paket değişti.","Package changed."));File.Replace(file,existing,Path.Combine(backup,stem+"-"+Guid.NewGuid().ToString("N")+".bak"));}
 return profiles.Report(originalModel,model)+(prior!=null?L.T("Kumaş onarıldı • ","Cloth repaired • "):"")+L.T($"{stem}   •   {vertices:N0} köşe   •   {copy.Meshes.Select(x=>x.Lod).Distinct().Count()} LOD   •   {table.Values.OfType<Mat>().Count()} materyal   •   {table.Values.OfType<Texture>().Count()} doku",$"{stem}   •   {vertices:N0} vertices   •   {copy.Meshes.Select(x=>x.Lod).Distinct().Count()} LOD   •   {table.Values.OfType<Mat>().Count()} materials   •   {table.Values.OfType<Texture>().Count()} textures")+(external.Count>0?L.T($"   •   {external.Count} Native doku",$"   •   {external.Count} Native textures"):"");
 }finally{if(Directory.Exists(stage))Directory.Delete(stage,true);}
 }
}















