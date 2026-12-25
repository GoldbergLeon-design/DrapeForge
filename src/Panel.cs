using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using TpacTool.Lib;
partial class Studio {
 readonly ComboBox targets=new();
 string TargetLabel=>(targets.SelectedItem as Target)?.Name??L.T("Mod seç","Choose mod");
 string ActionLabel=>targets.SelectedItem==null?L.T("Hedef modu seç","Select target mod"):L.En?"Add to "+TargetLabel:TargetLabel+L.T(" • Ekle"," • Add");

 static void Remember(string folder){Directory.CreateDirectory(Path.GetDirectoryName(Target.Saved));File.WriteAllText(Target.Saved,folder);}
 void BuildTargets(){
 T(options,L.T("HEDEF MOD","TARGET MOD"),12,gold,4);
 var row=G(options,0,46);targets.Height=39;targets.Margin=new Thickness(0,0,3,0);Add(row,targets);
 B(row,"…",()=>{
 if(loading)return;
 var pick=new Microsoft.Win32.OpenFolderDialog{Title=L.T("Mod klasörünü veya Modules klasörünü seç","Choose a mod folder or the Modules directory")};
 if(pick.ShowDialog()!=true)return;
 var path=pick.FolderName;
 if(File.Exists(Path.Combine(path,"SubModule.xml"))){Target.Read(path);RefreshMods(Path.GetDirectoryName(path),path);}
 else RefreshMods(path,null);
 },1).ToolTip=L.T("Mod klasörünü seç","Browse for a mod");
 targets.SelectionChanged+=(s,e)=>{if(export==null)return;if(list.SelectedItem is Metamesh)Preview();else if(list.SelectedItem==null)export.Content=ActionLabel;};
 string lastPath=null;
 try{if(File.Exists(Target.Saved))lastPath=File.ReadAllText(Target.Saved);RefreshMods(null,lastPath);}catch{}
 }
 void RefreshMods(string folder,string selected){
 var mods=(folder==null?Target.Roots():new[]{folder}).SelectMany(Target.Scan).OrderBy(m=>m.Name).ToArray();
 targets.ItemsSource=mods;
 targets.SelectedItem=mods.FirstOrDefault(t=>t.Folder==selected)??mods.FirstOrDefault(t=>t.Id=="Demirhane")??(mods.Length==1?mods[0]:null);
 if(folder!=null&&mods.Length==0)MessageBox.Show(L.T("SubModule.xml içeren bir kullanıcı modu bulunamadı.","No user mod with SubModule.xml found."));
 }
 public static string Transfer(Pack p,Metamesh m,string module,int choice,Action<string> status,CancellationToken ct){
 Target.Read(module);
 var stem=Pack.Safe(m.Name);
 if(System.Text.RegularExpressions.Regex.IsMatch(stem,@"^(CON|AUX|PRN|NUL|COM\d|LPT\d)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))throw new Exception(L.T("Geçersiz model adı.","Invalid model name."));
 var type=choice==0?Catalog.Guess(stem):choice;if((type==1||type==3||type==4||type==5||type==6)&&!m.Meshes.Any(x=>x.SkinDataSize>0))throw new Exception(L.T("Zırhta kemik ağırlığı yok. Eşya oluşturulmadı.","Missing armor weights. Item skipped."));var result=Direct.Install(p,m,module,status,ct);
 var fit=Cloth.Auto(module,stem);if(Directory.Exists(Path.Combine(module,"Assets",stem))&&Target.Read(module).Id=="Demirhane"){var repaired=Fix.Repair(module,stem);if(repaired.Length>0)fit+="\n"+repaired;}try{return result+fit+"\n"+Catalog.Add(module,stem,choice);}
 catch(Exception e){throw new Exception(L.T("Model mevcut. XML eklenemedi. ","Model available. XML could not be added. ")+e.Message);}
 }
 async void ScanInstalled(){
 if(loading)return;
 if(targets.SelectedItem is not Target t){MessageBox.Show(L.T("Önce hedef modu seç.","Select a target mod first."));return;}
 var assets=Path.Combine(t.Folder,"Assets");
 if(!Directory.Exists(assets)){MessageBox.Show(L.T("Bu modda Assets klasörü bulunamadı.","This mod has no Assets folder."));return;}
 if(MessageBox.Show(t.Name+"\n"+t.Folder+L.T("\n\nAktarılan modeller için eksik eşya kayıtları eklenecek. Gövde, el ve bacak gizleme ayarları güncellenecek. Açık kaynak paketinde eşleşen bozuk kumaş bağlantıları onarılacak. Uygun pelerinlerin omuzları ayarlanacak. Değişen dosyalar yedeklenecek. Devam edilsin mi?","\n\nUpdate body, hand and leg coverage, add missing items and repair matching cloth links from the open source package? Compatible capes will be fitted. Changed files will be backed up."),L.T("Modu tara","Scan mod"),MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
 var source=pack;Lock(true);ticket++;status.Text=L.T("Mod taranıyor…","Scanning mod…");await gate.WaitAsync();
 try{
 Remember(t.Folder);
 var lines=await Task.Run(()=>{
 var log=new List<string>();if(t.Id=="Demirhane"){var repaired=Fix.Repair(t.Folder);if(repaired.Length>0)log.Add(repaired);}var native=new Sources();native.SetModule(t.Folder);
 foreach(var dir in Directory.EnumerateDirectories(assets)){
 string stem=Path.GetFileName(dir);string f=Path.Combine(dir,stem+".tpac");if(!File.Exists(f))continue;
 try{
 var pkg=new AssetPackage(f,true,false);
 var mesh=pkg.Items.OfType<Metamesh>().SingleOrDefault(m=>m.Name==stem);
 if(mesh==null||!pkg.Items.OfType<Texture>().Any(x=>x.Source?.StartsWith("$BASE/Modules/"+Path.GetFileName(t.Folder)+"/AssetSources/"+stem+"/")==true))continue;
 if(mesh.ClothMetamesh!=Guid.Empty&&!pkg.Items.Any(a=>a.Guid==mesh.ClothMetamesh)&&!native.NativeCloth(mesh.ClothMetamesh)){
 var original=source?.items.OfType<Metamesh>().FirstOrDefault(m=>Pack.Safe(m.Name)==stem&&m.ClothMetamesh==mesh.ClothMetamesh);
 if(original==null)throw new Exception(L.T("Kaynak TPAC dosyasını açıp yeniden tara. Kumaş eksik.","Missing cloth. Open the source TPAC and scan again."));
 log.Add(Transfer(source,original,t.Folder,0,_=>{},CancellationToken.None));
 }else {Direct.Validate(mesh);var k=Catalog.Guess(stem);if((k==1||k==3||k==4||k==5||k==6)&&!mesh.Meshes.Any(x=>x.SkinDataSize>0))throw new Exception(L.T("Kemik verisi yok.","No bone data."));log.Add(stem+" • "+Catalog.Add(t.Folder,stem,0)+Cloth.Auto(t.Folder,stem));}
 }catch(Exception ex){log.Add(stem+L.T(" • Atlandı • "," • Skipped • ")+ex.Message);}
 }
 return log;
 });
 status.Text=lines.Count+L.T(" model incelendi • Ayrıntılar sağda"," models checked • See details on the right");
 description.Text=string.Join("\n\n",lines);
 MessageBox.Show(string.Join("\n",lines.Take(14))+(lines.Count>14?L.T("\nDevamı sağ panelde.","\nSee the right panel for more."):lines.Count==0?L.T("Bu araçla aktarılmış model bulunamadı.","No models imported with this tool found."):""),t.Name);
 }catch(Exception ex){status.Text=ex.Message;MessageBox.Show(ex.Message);}finally{gate.Release();Lock(false);}
 }
}








