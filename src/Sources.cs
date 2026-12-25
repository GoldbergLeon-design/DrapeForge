using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Collections.Generic;
using TpacTool.Lib;

sealed class Sources {
 readonly Dictionary<Guid,AssetItem> extra=new();
 readonly HashSet<string> scanned=new(StringComparer.OrdinalIgnoreCase);
 readonly List<string> used=new();
 readonly Dictionary<Guid,string> origins=new();
 HashSet<Guid> native,clothIds; public bool NativeCloth(Guid id){NativeTexture(Guid.Empty);return clothIds?.Contains(id)==true;} public string Module; public void SetModule(string path){if(Module!=path){native=null;clothIds=null;}Module=path;}
 public bool NativeTexture(Guid id) {
 if(native==null){
 var root=Module;
 if(root==null)return false;
 var path=Path.Combine(Path.GetDirectoryName(root),"Native","AssetPackages","core_game.tpac");
 if(!File.Exists(path))return false;
 var pkg=new AssetPackage(path,true,false);
 clothIds=pkg.Items.OfType<Metamesh>().Where(m=>!m.Removed&&m.Meshes.Count>0).Select(m=>m.Guid).ToHashSet();native=pkg.Items.OfType<Texture>().Where(t=>!t.Removed).Select(t=>t.Guid).ToHashSet();
 }
 return native.Contains(id);
 }
 public IEnumerable<string> Files(Pack pack)=>pack.paths.Concat(used).Distinct(StringComparer.OrdinalIgnoreCase);
 public T Find<T>(Pack pack,Guid id,CancellationToken token) where T:AssetItem {
 if(id==Guid.Empty)return null;
 var found=pack.Find<T>(id);
 if(found!=null)return found;
 if(!extra.ContainsKey(id)){
 foreach(var dir in pack.paths.Select(f=>Path.GetDirectoryName(Path.GetFullPath(f))).Distinct(StringComparer.OrdinalIgnoreCase)){
 
 foreach(var file in Directory.EnumerateFiles(dir,"*.tpac").OrderBy(s=>s,StringComparer.OrdinalIgnoreCase)){
 token.ThrowIfCancellationRequested();
 if(pack.paths.Contains(file,StringComparer.OrdinalIgnoreCase)||!scanned.Add(file))continue;
 try{
 var pkg=new AssetPackage(file,true,false);
 if(pkg.Invalid||!pkg.HeaderLoaded)continue;
 foreach(var a in pkg.Items)if(!a.Removed&&extra.TryAdd(a.Guid,a))origins.Add(a.Guid,file);
 }catch(Exception ex) when(ex is IOException or InvalidDataException or NotSupportedException or UnauthorizedAccessException){continue;}
 if(extra.ContainsKey(id))break;
 }
 if(extra.ContainsKey(id))break;
 }
 }
 if(extra.GetValueOrDefault(id) is not T value)return null;
 if(!used.Contains(origins[id]))used.Add(origins[id]);
 return value;
 }
}





