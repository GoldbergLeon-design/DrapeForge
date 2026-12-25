using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

record Target(string Folder,string Id,string Name) {
 public override string ToString()=>Name.Equals(Path.GetFileName(Folder),StringComparison.OrdinalIgnoreCase)?Name:Name+"  ·  "+Path.GetFileName(Folder);
 public static string Saved=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Demirhane","target.txt");
 public static Target Read(string dir){
 var root=XDocument.Load(Path.Combine(dir,"SubModule.xml")).Root;
 var id=(string)root.Element("Id")?.Attribute("value");
 if(root.Name!="Module"||string.IsNullOrWhiteSpace(id)||root.Element("Official")?.Attribute("value")?.Value.Equals("true",StringComparison.OrdinalIgnoreCase)==true)throw new Exception(L.T("Yalnızca kullanıcı modları desteklenir.","Only user mods are supported."));
 foreach(var n in new[]{id,Path.GetFileName(dir)})if(Regex.IsMatch(n,"^(Native|SandBoxCore|SandBox|StoryMode|CustomBattle|Multiplayer|BirthAndDeath|NavalDLC)$",RegexOptions.IgnoreCase))throw new Exception(L.T("Oyun modülleri korunuyor.","Official modules are protected."));
 return new(dir,id,(string)root.Element("Name")?.Attribute("value")??id);
 }
 public static IEnumerable<Target> Scan(string folder){
 if(!Directory.Exists(folder))yield break;
 foreach(var dir in Directory.GetDirectories(folder)){
 Target t;try{t=Read(dir);}catch{continue;}yield return t;}
 }
 public static string[] SteamLibraries(){
  var libs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  void Add(string d){if(!string.IsNullOrWhiteSpace(d)&&Path.IsPathFullyQualified(d)&&!d.StartsWith(@"\\")&&Directory.Exists(d))libs.Add(Path.GetFullPath(d));}
  foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed))
   foreach(var f in new[]{"SteamLibrary",@"Program Files (x86)\Steam",@"Program Files\Steam","Steam"})Add(Path.Combine(drive.Name,f));
  foreach(var key in new[]{@"HKEY_CURRENT_USER\Software\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam",@"HKEY_LOCAL_MACHINE\SOFTWARE\Valve\Steam"}){
   try{Add(Microsoft.Win32.Registry.GetValue(key,key.Contains("CURRENT_USER")?"SteamPath":"InstallPath",null) as string);}catch(Exception ex)when(ex is UnauthorizedAccessException or System.Security.SecurityException or IOException or ArgumentException){}
  }
  foreach(var root in libs.ToArray()){
   var file=Path.Combine(root,"steamapps","libraryfolders.vdf");
   try{
    if(!File.Exists(file))continue;
    foreach(var line in File.ReadLines(file)){
     var parts=line.Split('"');
     if(parts.Length>=5&&parts[1].Equals("path",StringComparison.OrdinalIgnoreCase))Add(parts[3].Replace(@"\\",@"\"));
    }
   }catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or ArgumentException){}
  }
  return libs.ToArray();
 }
 public static string[] Roots(){
  var dirs=new List<string>();
  try{if(File.Exists(Saved))dirs.Add(Path.GetDirectoryName(File.ReadAllText(Saved)));}catch{}
  foreach(var lib in SteamLibraries())dirs.Add(Path.Combine(lib,@"steamapps\common\Mount & Blade II Bannerlord\Modules"));
  return dirs.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 }
 public static void Save(string file,XDocument doc,byte[] original,string module){
 Directory.CreateDirectory(Path.GetDirectoryName(file));
 var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 doc.Save(tmp);
 if(!XNode.DeepEquals(XDocument.Load(tmp).Root,doc.Root))throw new Exception(L.T("XML doğrulanamadı.","XML validation failed."));
 if(original==null){File.Move(tmp,file);return;}
 var dir=Path.Combine(module,"DemirhaneYedek");Directory.CreateDirectory(dir);
 if(!File.ReadAllBytes(file).SequenceEqual(original))throw new Exception(L.T("Dosya başka bir işlem tarafından değiştirildi.","Another process changed the file."));
 File.Replace(tmp,file,Path.Combine(dir,Path.GetFileName(file)+"-"+Guid.NewGuid().ToString("N")+".bak"));
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
}
static class Catalog {
 public static string[] Types=>new[]{L.T("Otomatik XML","Automatic XML"),L.T("Gövde zırhı","Body armor"),L.T("Miğfer","Helmet"),L.T("Pelerin / omuz","Cape / shoulders"),L.T("Eldiven","Gloves"),L.T("Bot","Boots"),L.T("At zırhı / eyer","Horse armor / saddle"),L.T("Yuvarlak kalkan","Round shield"),L.T("Kol kayışlı kalkan","Strapped shield"),L.T("Tek elli kılıç","One-handed sword"),L.T("Tek elli balta","One-handed axe"),L.T("Gürz","Mace"),L.T("Mızrak","Spear"),L.T("Yay","Bow"),L.T("Arbalet","Crossbow"),L.T("Sadece model","Model only")};
 public static string Prediction(string mesh){int k=Guess(mesh);return k==0?L.T("Sadece model • Tam eşya tanınmadı","Model only • No complete item identified"):Types[k];} public static int Guess(string s){
 s=s.ToLowerInvariant();
 bool Has(string p)=>Regex.IsMatch(s,p);
 if(Has(@"^clo_|_rein|_scabbard|_blade|_handle|_pommel|_grip|_shaft|_guard($|_)|_hilt|_lod\d|_cloth_sim"))return 0;
 if(Has("shield|kalkan|buckler"))return Has("kite|kitshield|heater|tower|pavise")?8:7;
 if(Has("horse|harness|barding|caparison|saddle|chanfron"))return Has("armor|armour|cloth|mail|harness|barding|caparison|saddle|chanfron")?6:0;
 if(Has("cloak|cape|pauldron|shoulder|mantle|shawl|pelerin"))return 3;
 if(Has("helm|coif|hood|cervelliere|bascinet|_cap$|headgear|head_armor|crown|helmet|bas(c)?inet|sal(e)?let|turban"))return 2;
 if(Has("glove|gauntlet|vambrace|bracer|arm_armor|hand_armor|eldiven"))return 4;
 if(Has("boot|greave|shoe|leg_armor|sabat(on|ton)|ayakkab|çizme|cizme"))return 5;
 if(Has("armor|armour|coat|mail|hauberk|cuirass|gambeson|tunic|tab+ard|brigandine|robe|breastplate|hauberk|doublet"))return 1;
 if(Has("2h|two_hand|greatsword|battleaxe"))return 0;
 if(Has("sword|saber|sabre|falchion|kilic|kılıç"))return 9;
 if(Has("axe|balta"))return 10;if(Has("mace|gurz|gürz"))return 11;
 if(Has("spear|pike|lance|mizrak|mızrak"))return 12;
 if(Has("crossbow"))return 14;if(Has(@"(^|_|long|short|war)bow($|_)"))return 13;
 return 0;
 }
 static bool Cover(XElement item){
 var flag=(string)item.Attribute("Type") switch {
 "BodyArmor"=>"covers_body","HandArmor"=>"covers_hands","LegArmor"=>"covers_legs",_=>null};
 var armor=item.Element("ItemComponent")?.Element("Armor");
 if(flag==null||armor==null||(string)armor.Attribute(flag)=="true")return false;
 armor.SetAttributeValue(flag,"true");
 return true;
 }
 static XElement Build(string mesh,int k,string id,string game){
 var item=new XElement("Item",new XAttribute("id",id),new XAttribute("name",mesh.Replace('_',' ')),new XAttribute("mesh",mesh),new XAttribute("is_merchandise","false"),new XAttribute("difficulty",0));
 void A(string attr,object v)=>item.SetAttributeValue(attr,v);
 if(k<=6){
 A("Type",new[]{"","BodyArmor","HeadArmor","Cape","HandArmor","LegArmor","HorseHarness"}[k]);
 A("weight",new[]{"","12","2","1","1","2","35"}[k]);
 var armor=new XElement("Armor",new XAttribute("material_type",k==3?"Cloth":"Chainmail"));
 armor.SetAttributeValue(new[]{"","body_armor","head_armor","body_armor","arm_armor","leg_armor","body_armor"}[k],new[]{0,32,28,6,10,14,30}[k]);
 if(k==1){armor.SetAttributeValue("arm_armor",10);armor.SetAttributeValue("leg_armor",8);}
 if(k==2)armor.SetAttributeValue("hair_cover_type","all");
 if(k==6){A("subtype","body_armor");armor.SetAttributeValue("family_type",1);armor.SetAttributeValue("mane_cover_type","none");armor.SetAttributeValue("reins_mesh","horse_harness_e_rein");}
 item.Add(new XElement("ItemComponent",armor),new XElement("Flags"));Cover(item);return item;
 }
 if(k==7||k==8||k>=13){
 string file=Path.Combine(game,"SandBoxCore","ModuleData","items",k<=8?"shields.xml":"weapons.xml");
 var template=XDocument.Load(file).Root.Elements("Item").First(e=>k==7?(string)e.Attribute("id")=="heavy_round_shield":k==8?(string)e.Attribute("id")=="oval_shield":(string)e.Attribute("Type")== (k==13?"Bow":"Crossbow"));
 foreach(var attr in template.Attributes())if(item.Attribute(attr.Name)==null&&attr.Name!="culture")item.SetAttributeValue(attr.Name,attr.Value);
 item.Add(template.Elements());if(k<=8)A("using_tableau","false");
 return item;
 }
 var cls=new[]{"OneHandedSword","OneHandedAxe","Mace","TwoHandedPolearm"}[k-9];
 A("Type",k==12?"Polearm":"OneHandedWeapon");A("weight","1.5");A("item_holsters",k==12?"polearm_back":k==9?"sword_left_hip":k==11?"mace_right_hip":"axe_right_hip");
 var w=new XElement("Weapon",new XAttribute("weapon_class",cls),new XAttribute("item_usage",k==12?"polearm_block_thrust":k==9?"onehanded_block_shield_swing_thrust":"onehanded_block_shield_swing"),new XAttribute("weapon_length",k==12?180:85),new XAttribute("speed_rating",85),new XAttribute("thrust_speed",85),new XAttribute("handling",80),new XAttribute("physics_material","metal_weapon"),new XAttribute("center_of_mass","0,0,0"));
 if(k==9||k==12){w.SetAttributeValue("thrust_damage",32);w.SetAttributeValue("thrust_damage_type","Pierce");}
 if(k!=12){w.SetAttributeValue("swing_damage",44);w.SetAttributeValue("swing_damage_type",k==11?"Blunt":"Cut");}
 w.Add(new XElement("WeaponFlags",new XAttribute("MeleeWeapon","true")));
 item.Add(new XElement("ItemComponent",w),new XElement("Flags"));return item;
 }
 public static string Add(string module,string mesh,int kind){
 if(kind==15)return L.T("Yalnızca model","Model only");
 if(kind==0)kind=Guess(mesh);
 if(kind==0)return L.T("XML eklenmedi • Tür tanınmadı veya model tek parça","No XML • Unknown type or individual part");
 var target=Target.Read(module);
 string sub=Path.Combine(module,"SubModule.xml"),data=Path.Combine(module,"ModuleData");
 var original=File.ReadAllBytes(sub);var manifest=XDocument.Load(new MemoryStream(original));
 var xmls=manifest.Root.Element("Xmls");if(xmls==null){xmls=new XElement("Xmls");manifest.Root.Add(xmls);}
 var entries=xmls.Elements("XmlNode").Select(e=>e.Element("XmlName")).Where(e=>(string)e?.Attribute("id")=="Items").ToList();
 bool Campaign(XElement e){var games=e.Parent.Element("IncludedGameTypes");return games==null||games.Elements().Any(x=>(string)x.Attribute("value") is "Campaign" or "CampaignStoryMode");}
 var paths=entries.Where(Campaign).Select(e=>(string)e.Attribute("path")).Where(n=>!string.IsNullOrEmpty(n)).ToList();
 string path=paths.FirstOrDefault(n=>n=="demirhane_gear")??paths.FirstOrDefault(n=>n=="items")??"demirhane_gear";
 if(!paths.Contains(path)&&entries.Any(e=>(string)e.Attribute("path")==path))path="demirhane_solo";
 bool register=!paths.Contains(path);
 if(register&&entries.Any(e=>(string)e.Attribute("path")==path))throw new Exception(L.En?"Conflicting XML registration.":"XML kayıt çakışması.");
 string id=Regex.Replace(target.Id+"_"+mesh,@"[^A-Za-z0-9_]","_").ToLowerInvariant();
 foreach(var name in paths.Where(n=>!n.Contains("..")&&!Path.IsPathRooted(n)&&!n.Contains(':'))){
 var f=Path.Combine(data,name+".xml");
 if(!File.Exists(f))continue;
 var bytes=File.ReadAllBytes(f);
 var existing=XDocument.Load(new MemoryStream(bytes));
 var matches=existing.Root.Elements("Item").Where(x=>(string)x.Attribute("mesh")==mesh).ToList();
 var known=matches.FirstOrDefault(x=>(string)x.Attribute("id")==id)??matches.FirstOrDefault();
 if(known==null)continue;
 var status=L.T("XML zaten kayıtlı","XML already registered");
 if((name is "items" or "demirhane_gear" or "demirhane_solo") &&
    (string)known.Attribute("id")==id && (string)known.Attribute("is_merchandise")=="false" &&
    Cover(known)){
 Target.Save(f,existing,bytes,module);
 status=L.T("Vücut gizleme güncellendi","Body coverage updated");
 }
 return status+" • "+(string)known.Attribute("id")+"\n"+L.T("Envanterde ara","Inventory search")+"  "+(string)known.Attribute("name");
 }
 string file=Path.Combine(data,path+".xml");
 if(register&&File.Exists(file))throw new Exception(L.T("Kayıtsız XML dosyası korundu.","Unregistered XML file preserved."));
 byte[] before=File.Exists(file)?File.ReadAllBytes(file):null;
 var doc=before==null?new XDocument(new XElement("Items")):XDocument.Load(new MemoryStream(before));
 if(doc.Root.Name!="Items")throw new Exception(L.T("Eşya XML biçimi uyumsuz.","Unsupported item XML format."));
 if(doc.Root.Elements().Any(e=>(string)e.Attribute("id")==id))throw new Exception(L.T("Eşya kimliği zaten kullanılıyor.","Item ID already in use."));
 var item=Build(mesh,kind,id,Path.GetDirectoryName(module));
 doc.Root.Add(item);
 Target.Save(file,doc,before,module);
 if(register){
 xmls.Add(new XElement("XmlNode",new XElement("XmlName",new XAttribute("id","Items"),new XAttribute("path",path)),new XElement("IncludedGameTypes",new XElement("GameType",new XAttribute("value","Campaign")),new XElement("GameType",new XAttribute("value","CampaignStoryMode")))));
 try{Target.Save(sub,manifest,original,module);}catch{if(XNode.DeepEquals(XDocument.Load(file).Root,doc.Root))File.Delete(file);throw;}
 }
 return L.T("XML eklendi","XML added")+" • "+Types[kind]+" • "+id+"\n"+L.T("Envanterde ara","Inventory search")+"  "+(string)item.Attribute("name");
 }
}








