using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;


record GearEntry(string Mesh,string FileName,string Id,string Kind,bool Package,bool Managed,string Backup=""){
 public string Label => Mesh+"     ·     "+(Kind==""?Catalog.Prediction(Mesh):Kind)
    +(!Managed?L.T("   ·   Salt okunur","   ·   Read only"):!Package?L.T("   ·   Yalnızca XML","   ·   XML only"):Id==""?L.T("   ·   Yalnızca model","   ·   Model only"):"");
}
static class Inventory {
 static readonly string[] Names={"items","demirhane_gear","demirhane_solo"};
 static readonly Regex Valid=new(@"^[a-zA-Z0-9_-]{1,44}\z");
 static void Require(bool ok,string tr,string en){if(!ok)throw new IOException(L.T(tr,en));}
 // Reject links at each level of a path before reading or moving module files.
 static string Local(Target t,params string[] parts){
  string path=t.Folder;
  foreach(string part in parts.Prepend("")){
   if(part.Length>0){
    Require(Path.GetFileName(part)==part&&part!=".."&&part!="."&&!part.Contains(':'),"Geçersiz yol.","Invalid path.");
    path=Path.Combine(path,part);
   }
   try{Require((File.GetAttributes(path)&FileAttributes.ReparsePoint)==0,"Bağlantılı klasör veya dosya korunuyor.","Linked file or directory protected.");}
   catch(FileNotFoundException){}catch(DirectoryNotFoundException){}
  }
  return path;
 }
 static string Id(Target t,string mesh)=>Regex.Replace(t.Id+"_"+mesh,@"[^A-Za-z0-9_]","_").ToLowerInvariant();
 static string Xml(Target t,string name)=>Local(t,"ModuleData",name+".xml");
 static string Package(Target t,string mesh)=>Local(t,"Assets",mesh,mesh+".tpac");
 static string Bin(Target t)=>Local(t,"DemirhaneYedek","Removed");
 static IEnumerable<string> Registered(Target t)=>XDocument.Load(Local(t,"SubModule.xml")).Root.Element("Xmls")?.Elements("XmlNode")
  .Select(x=>x.Element("XmlName")).Where(x=>(string)x?.Attribute("id")=="Items")
  .Select(x=>(string)x.Attribute("path")).Where(n=>Names.Contains(n)).Distinct()??Array.Empty<string>();
 static bool IsOurs(Target t,XElement x,string mesh)=>Valid.IsMatch(mesh)&&(string)x.Attribute("id")==Id(t,mesh)
   &&(string)x.Attribute("is_merchandise")=="false"&&(string)x.Attribute("mesh")==mesh;
 static IEnumerable<string> Textures(Target t,string mesh,string file){
  var pkg=new AssetPackage(file,true,false);
  var tex=pkg.Items.OfType<Texture>().ToArray();
  string prefix="$BASE/Modules/"+Path.GetFileName(t.Folder)+"/AssetSources/"+mesh+"/";
  Require(pkg.Items.OfType<Metamesh>().Count(x=>x.Name==mesh)==1 &&
    pkg.Items.All(x=>x.Name==mesh||Regex.IsMatch(x.Name??"","^"+Regex.Escape(mesh)+@"_[mtc][0-9]+\z")) &&
    tex.All(x=>x.Source==prefix+x.Name+".dds"&&x.Name.StartsWith(mesh+"_t")),
    "Paketin DrapeForge tarafından oluşturulduğu doğrulanamadı.","Could not verify this DrapeForge package.");
  return tex.Select(x=>x.Name+".dds").Distinct().ToArray();
 }
 public static List<GearEntry> List(Target t){
  var rows=new List<GearEntry>();
  foreach(var name in Registered(t)){
   var path=Xml(t,name);if(!File.Exists(path))continue;
   foreach(var x in XDocument.Load(path).Root.Elements("Item")){
    var mesh=(string)x.Attribute("mesh")??"";
    if(!Valid.IsMatch(mesh))continue;
    rows.Add(new(mesh,name,(string)x.Attribute("id")??"",(string)x.Attribute("Type")??"",File.Exists(Package(t,mesh)),IsOurs(t,x,mesh)));
   }
  }
  var root=Local(t,"Assets");
  if(Directory.Exists(root))foreach(var d in Directory.EnumerateDirectories(root)){
   var mesh=Path.GetFileName(d);
   if(!Valid.IsMatch(mesh)||rows.Any(r=>r.Mesh.Equals(mesh,StringComparison.OrdinalIgnoreCase)))continue;
   try{var p=Package(t,mesh);if(File.Exists(p)&&Textures(t,mesh,p).Any())rows.Add(new(mesh,"","","",true,true));}catch{}
  }
  return rows.OrderByDescending(x=>x.Managed).ThenBy(x=>x.Mesh).ToList();
 }
 static GearEntry ReadBackup(Target t,string key){
  Require(Guid.TryParseExact(key,"N",out _),"Geçersiz yedek.","Invalid backup.");
  var d=XElement.Load(Local(t,"DemirhaneYedek","Removed",key,"record.bak"));
  var mesh=(string)d.Attribute("mesh")??"";var name=(string)d.Attribute("file")??"";
  var item=d.Element("Item");
  Require(Valid.IsMatch(mesh)&&(name==""?item==null:Names.Contains(name)&&item!=null&&IsOurs(t,item,mesh)),"Yedek doğrulanamadı.","Backup verification failed.");
  return new(mesh,name,(string)item?.Attribute("id")??"",(string)item?.Attribute("Type")??"",File.Exists(Local(t,"DemirhaneYedek","Removed",key,mesh+".tpac.bak")),true,key);
 }
 public static List<GearEntry> Removed(Target t){
  var rows=new List<GearEntry>();var root=Bin(t);
  if(Directory.Exists(root))foreach(var dir in Directory.EnumerateDirectories(root).OrderByDescending(Directory.GetLastWriteTimeUtc)){
   if(File.Exists(Path.Combine(dir,"record.bak")))rows.Add(ReadBackup(t,Path.GetFileName(dir)));
  }
  return rows;
 }
 static void CheckReferences(Target t,GearEntry row,string own,bool restore){
  var root=Local(t,"ModuleData");if(!Directory.Exists(root))return;
  foreach(var file in Directory.EnumerateFiles(root,"*.xml",new EnumerationOptions{RecurseSubdirectories=true,IgnoreInaccessible=false,AttributesToSkip=FileAttributes.ReparsePoint})){
   var doc=XDocument.Load(file);
   if(!restore&&file.Equals(own,StringComparison.OrdinalIgnoreCase))doc.Root.Elements("Item").Single(x=>(string)x.Attribute("id")==row.Id).Remove();
   bool Used(string s)=>s.Equals(row.Mesh,StringComparison.OrdinalIgnoreCase)||(row.Id!=""&&(s.Equals(row.Id,StringComparison.OrdinalIgnoreCase)||s.Equals("Item."+row.Id,StringComparison.OrdinalIgnoreCase)));
   Require(!doc.Root.DescendantsAndSelf().Any(x=>x.Attributes().Any(a=>Used(a.Value))||(!x.HasElements&&Used(x.Value.Trim()))),
    "Başka bir kayıt bu eşyayı kullanıyor • "+Path.GetFileName(file),"Another reference exists in "+Path.GetFileName(file));
  }
 }
 public static void Change(Target t,GearEntry row){
  bool restore=row.Backup!="";
  Require(Target.Read(t.Folder).Id==t.Id&&row.Managed&&Valid.IsMatch(row.Mesh),"Kayıt korunuyor.","Protected record.");
  string mesh=row.Mesh,key=restore?row.Backup:Guid.NewGuid().ToString("N");
  if(restore)Require(row==ReadBackup(t,key),"Yedek değişti.","Backup changed.");
  else Require(List(t).Contains(row),"Liste değişti. Yeniden aç.","List changed. Reopen it.");
  string Saved(string n)=>Local(t,"DemirhaneYedek","Removed",key,n);
  var record=Saved("record.bak");var pack=Package(t,mesh);
  var savedPack=Saved(mesh+".tpac.bak");
  Require(!restore||!File.Exists(pack),"Model zaten mevcut.","Model already exists.");
  var meta=restore?XElement.Load(record):new XElement("Removed",new XAttribute("mesh",mesh),new XAttribute("file",row.FileName));
  string xml=null;byte[] bytes=null;XDocument doc=null;
  if(row.FileName!=""){
   Require(Registered(t).Contains(row.FileName),"XML kaydı değişti.","XML registration changed.");
   xml=Xml(t,row.FileName);bytes=File.ReadAllBytes(xml);doc=XDocument.Load(new MemoryStream(bytes));
   Require(doc.Root.Name=="Items","Geçersiz XML.","Invalid XML.");
   if(restore)doc.Root.Add(meta.Element("Item"));
   else{
    var item=doc.Root.Elements("Item").Single(x=>IsOurs(t,x,mesh));
    meta.Add(new XElement(item));item.Remove();
   }
  }
  CheckReferences(t,row,xml,restore);
  var moves=new List<(string From,string To)>();
  if(row.Package){
   var names=Textures(t,mesh,restore?savedPack:pack).ToArray();
   Require(names.Length>0||row.Id!="","Model sahibi doğrulanamadı.","Unverified model.");
   foreach(var n in names){
    var active=Local(t,"AssetSources",mesh,n);var saved=Saved(n+".bak");
    if(File.Exists(restore?saved:active))moves.Add(restore?(saved,active):(active,saved));
   }
   moves.Add(restore?(savedPack,pack):(pack,savedPack));
  }
  Require(moves.All(x=>!File.Exists(x.To)&&!Directory.Exists(x.To)),"Hedefte aynı adlı dosya var.","Destination already exists.");
  var pending=Saved("record.pending");
  if(!restore){Directory.CreateDirectory(Path.GetDirectoryName(record));meta.Save(pending);}
  var done=new Stack<(string From,string To)>();
  try{
   foreach(var m in moves){Directory.CreateDirectory(Path.GetDirectoryName(m.To));File.Move(m.From,m.To);done.Push(m);}
   var marker=restore?(From:record,To:Saved("restored.bak")):(From:pending,To:record);
   File.Move(marker.From,marker.To);done.Push(marker);
   if(doc!=null)Target.Save(xml,doc,bytes,t.Folder);
  }catch{
   while(done.TryPop(out var m))File.Move(m.To,m.From);
   throw;
  }
  if(!restore&&row.Package)foreach(var path in new[]{Path.GetDirectoryName(pack),Local(t,"AssetSources",mesh)}){
   try{if(Directory.Exists(path)&&!Directory.EnumerateFileSystemEntries(path).Any())Directory.Delete(path,false);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }
}

