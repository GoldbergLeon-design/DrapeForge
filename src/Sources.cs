using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Collections.Generic;

sealed class Sources {
 readonly Dictionary<Guid,AssetItem> extra=new();
 readonly HashSet<string> scanned=new(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<Guid> native=new(),clothIds=new();
 readonly HashSet<string> checkedNative=new(StringComparer.OrdinalIgnoreCase);
 string[] nativeFiles,installedFiles;
 readonly Dictionary<Guid,List<string>> textureSources=new();
 readonly HashSet<string> indexed=new(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<Guid,Texture> resolved=new();
 string module;
 int failed;
 public void SetModule(string path){
  if(module==path)return;
  module=path;nativeFiles=null;installedFiles=null;textureSources.Clear();indexed.Clear();resolved.Clear();native.Clear();clothIds.Clear();checkedNative.Clear();failed=0;
 }
 static bool Recoverable(Exception e)=>e is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException or OverflowException;
 static IEnumerable<string> Packages(string folder,bool deep){
  var opts=new EnumerationOptions{IgnoreInaccessible=true,RecurseSubdirectories=deep,AttributesToSkip=FileAttributes.ReparsePoint,MaxRecursionDepth=12};
  if(!Directory.Exists(folder))return Array.Empty<string>();
  try{return Directory.EnumerateFiles(folder,"*.tpac",opts).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();}
  catch(Exception e)when(Recoverable(e)){return Array.Empty<string>();}
 }
 string[] NativeFiles(){
  if(nativeFiles!=null)return nativeFiles;
  if(module==null)return [];
  string local=Path.GetDirectoryName(Path.GetFullPath(module));
  var roots=new[]{local}.Concat(Target.Roots()).Distinct(StringComparer.OrdinalIgnoreCase);
  foreach(var root in roots){
   var folder=Path.Combine(root,"Native","AssetPackages");
   var files=Packages(folder,true).OrderBy(f=>Path.GetFileName(f).ToLowerInvariant() switch{"core_game.tpac"=>0,"core.tpac"=>1,"_shared.tpac"=>2,_=>3}).ToArray();
   if(files.Length>0)return nativeFiles=files;
  }
  return nativeFiles=[];
 }
 // Only read the package directory. Native dependencies stay in the game.
 static (List<Guid> Textures,List<Guid> Meshes) Index(string path,CancellationToken ct){
  using var f=File.OpenRead(path);using var r=new BinaryReader(f);
  if(r.ReadInt32()!=0x43415054)throw new InvalidDataException();
  int version=r.ReadInt32();if(version is not (1 or 2))throw new InvalidDataException();
  f.Position=24;int count=r.ReadInt32();long size=r.ReadInt64();
  if(size<0||size>128*1024*1024||size>f.Length-36||count<0||count>200000)throw new InvalidDataException();
  byte[] bytes=new byte[(int)size];f.ReadExactly(bytes);
  var data=new CursorData(bytes);var textures=new List<Guid>();var meshes=new List<Guid>();
  Guid tx=new("c974cbcb-5f1c-49f6-9a32-2b5b6c92c2e8"),mm=new("a08f8b97-197c-4bea-b95b-53846cae834e");
  for(int i=0;i<count;i++){
   ct.ThrowIfCancellationRequested();
   Guid type=data.G(),id=data.G();if(version==2)data.I();
   data.Take(data.Count(1048576));long n=BitConverter.ToInt64(data.Take(8));if(n<0||n>data.Left)throw new InvalidDataException();
   data.Take((int)n);data.Take(8);
   int blocks=data.Count(100000);bool usable=false;
   for(int j=0;j<blocks;j++){
    var rec=data.Take(69);
    if(type!=tx&&type!=mm)continue;
    var kind=new Guid(rec.Slice(40,16));
    if(type==tx?kind!=new Guid("70ee4e2c-79e4-4b2d-8d54-d53ecd2a559c"):kind!=new Guid("bb1df897-584f-4770-abf2-663fe449f247"))continue;
    long pos=BitConverter.ToInt64(rec),len=BitConverter.ToInt64(rec[16..]);
    if(len>0&&pos>=36+size&&pos<=f.Length-len)usable=true;
   }
   data.Take(checked(data.Count(2000000)*48));
   if(n>0&&usable&&id!=Guid.Empty)(type==tx?textures:meshes).Add(id);
  }
  if(data.Left!=0)throw new InvalidDataException();
  return(textures,meshes);
 }
 bool Native(Guid id,bool mesh,CancellationToken ct){
  if(id==Guid.Empty)return false;
  var ids=mesh?clothIds:native;
  if(ids.Contains(id))return true;
  foreach(var file in NativeFiles()){
   if(checkedNative.Contains(file))continue;
   ct.ThrowIfCancellationRequested();
   try{var info=Index(file,ct);native.UnionWith(info.Textures);clothIds.UnionWith(info.Meshes);}
   catch(Exception e)when(Recoverable(e)){failed++;}
   checkedNative.Add(file);
   if(ids.Contains(id))return true;
  }
  return false;
 }
 public bool NativeTexture(Guid id,CancellationToken ct=default)=>Native(id,false,ct);
 public bool NativeCloth(Guid id,CancellationToken ct=default)=>Native(id,true,ct);
 static IEnumerable<string> Candidates(Pack pack){
  foreach(var dir in pack.paths.Select(f=>Path.GetDirectoryName(Path.GetFullPath(f))).Distinct(StringComparer.OrdinalIgnoreCase)){
   foreach(var f in Packages(dir,false))yield return f;
   var d=new DirectoryInfo(dir);
   while(d.Parent!=null&&!(d.Name.Equals("Assets",StringComparison.OrdinalIgnoreCase)||d.Name.Equals("AssetPackages",StringComparison.OrdinalIgnoreCase)||d.Name.Equals("EmAssetPackages",StringComparison.OrdinalIgnoreCase)))d=d.Parent;
   if(d.Parent!=null){
    foreach(var f in Packages(d.FullName,true))yield return f;
   }else foreach(var child in new[]{"Textures","Texture","Dokular","Materials","AssetPackages","Assets"})
    foreach(var f in Packages(Path.Combine(dir,child),true))yield return f;
  }
 }
 static IEnumerable<string> ModuleFolders(string root){
  if(!Directory.Exists(root))return [];
  try{return Directory.GetDirectories(root,"*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint});}
  catch(Exception e)when(Recoverable(e)){return [];}
 }
 IEnumerable<string> Installed(Pack pack,CancellationToken token){
  var roots=new List<string>();
  foreach(var path in pack.paths.Append(module)){
   var parent=new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(path)));
   while(parent!=null){
    if(parent.Name.Equals("Modules",StringComparison.OrdinalIgnoreCase)||Directory.Exists(Path.Combine(parent.FullName,"Native","AssetPackages"))){roots.Add(parent.FullName);break;}
    parent=parent.Parent;
   }
  }
  roots.AddRange(Target.Roots().Where(x=>Path.GetFileName(x).Equals("Modules",StringComparison.OrdinalIgnoreCase)||Directory.Exists(Path.Combine(x,"Native","AssetPackages"))));
  var workshops=Target.SteamLibraries().Select(x=>Path.Combine(x,"steamapps","workshop","content","261550"));
  var mods=roots.Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(ModuleFolders)
   .Where(d=>!Path.GetFileName(d).Equals("Native",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(d,"SubModule.xml")));
  foreach(var mod in mods){
   token.ThrowIfCancellationRequested();
   foreach(string name in new[]{"AssetPackages","Assets","EmAssetPackages"})
    foreach(string file in Packages(Path.Combine(mod,name),true))yield return file;
  }
  foreach(var game in roots.Distinct(StringComparer.OrdinalIgnoreCase))foreach(var f in Packages(Path.Combine(game,"Native","EmAssetPackages"),true))yield return f;
  foreach(var w in workshops){
   token.ThrowIfCancellationRequested();
   foreach(var file in Packages(w,true))yield return file;
  }
 }
 Texture InstalledTexture(Pack pack,Guid id,CancellationToken token){
  if(module==null)return null;
  if(resolved.TryGetValue(id,out var cached))return cached;
  var tried=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  Texture Read(string file){
   if(!tried.Add(file))return null;
   token.ThrowIfCancellationRequested();
   try{
    var tex=new AssetPackage(file).Items.OfType<Texture>().FirstOrDefault(t=>t.Guid==id&&t.HasPixelData);
    if(tex!=null)resolved[id]=tex;
    return tex;
   }catch(Exception e)when(Recoverable(e)){failed++;return null;}
  }
  if(textureSources.TryGetValue(id,out var known))foreach(var file in known)if(Read(file) is Texture t)return t;
  installedFiles??=Installed(pack,token).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  foreach(var file in installedFiles){
   token.ThrowIfCancellationRequested();
   if(indexed.Contains(file)||scanned.Contains(file)||pack.paths.Contains(file,StringComparer.OrdinalIgnoreCase))continue;
   try{
    var info=Index(file,token);
    foreach(var guid in info.Textures){
     if(!textureSources.TryGetValue(guid,out var names))textureSources[guid]=names=new();
     names.Add(file);
    }
    indexed.Add(file);
    if(info.Textures.Contains(id)&&Read(file) is Texture match)return match;
   }catch(Exception e)when(Recoverable(e)){failed++;indexed.Add(file);}
  }
  return null;
 }
 public T Find<T>(Pack pack,Guid id,CancellationToken token) where T:AssetItem {
  if(id==Guid.Empty)return null;
  static bool Good(AssetItem a)=>a is T&&a is not Texture {HasPixelData:false};
  var found=pack.Find<T>(id);
  if(Good(found))return found;
  if(extra.TryGetValue(id,out var hit)&&Good(hit))return (T)hit;
  foreach(var file in Candidates(pack)){
   token.ThrowIfCancellationRequested();
   if(pack.paths.Contains(file,StringComparer.OrdinalIgnoreCase)||scanned.Contains(file))continue;
   try{
    var pkg=new AssetPackage(file);
    foreach(var a in pkg.Items){
     if(a.Removed||a.GetType()==typeof(AssetItem)||a is Texture {HasPixelData:false})continue;
     extra.TryAdd(a.Guid,a);
    }
   }catch(Exception ex)when(Recoverable(ex)){failed++;}
   scanned.Add(file);
   if(extra.TryGetValue(id,out hit)&&Good(hit))return (T)hit;
  }
  return typeof(T)==typeof(Texture)?InstalledTexture(pack,id,token) as T:null;
 }
 public string Missing(Pack pack,Surface mat,Guid id){
  var slot=mat.Textures.First(x=>x.Value.Guid==id).Key;
  var name=pack.assets.GetValueOrDefault(id)?.Name;
  string reason=NativeFiles().Length==0?L.T("Oyunun Native klasörü bulunamadı. Oyunun Modules klasöründeki hedef modu seç.","Native folder not found. Select a mod in the game’s Modules folder."):
    L.T("Oyun ve yüklü modlar tarandı. Bu doku için kaynak modun eksik paketleri gerekiyor.","Game and installed mods checked. The source mod’s missing texture package is required.");
  return L.T("Doku bulunamadı","Missing texture")+" • "+mat.Name+" ["+slot+"] "+name+"\n"+id+"\n"+reason+(failed==0?"":L.T($" Okunamayan paket sayısı {failed}.",$" Unreadable packages: {failed}."));
 }
}



