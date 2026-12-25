using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
partial class Studio {
 void ManageEquipment(){
  if(loading)return;
  if(targets.SelectedItem is not Target t){MessageBox.Show(L.T("Önce hedef modu seç.","Select a target mod first."));return;}
  var w=new Window{Owner=this,Title="DrapeForge  /  "+t.Name,Width=Math.Min(750,SystemParameters.WorkArea.Width),
    Height=Math.Min(590,SystemParameters.WorkArea.Height),MinWidth=555,MinHeight=420,WindowStartupLocation=WindowStartupLocation.CenterOwner,
    Background=bg,FontFamily=FontFamily,Resources=Resources};
  var root=new DockPanel{Margin=new Thickness(22)};w.Content=root;
  var header=S(root);T(header,t.Name,23,gold,2);T(header,t.Folder,12,muted,16);
  var tabs=G(header,0,0,125);
  bool removed=false,busy=false,scan=false;
  var current=B(tabs,L.T("Ekipmanlar","Equipment"),()=>{});
  var history=B(tabs,L.T("Kaldırılanlar","Removed"),()=>{},1);
  B(tabs,L.T("Modu tara","Scan mod"),()=>{scan=true;w.Close();},2);
  var search=Add(header,new TextBox{Background=box,Foreground=pale,CaretBrush=pale,Padding=new Thickness(10,8,10,8),Margin=new Thickness(3,9,3,4),BorderThickness=new Thickness(0),FontSize=14});
  var hint=T(header,L.T("Ada veya türe göre ara  •  Çoklu seçim için kutuları işaretle","Search by name or type  •  Tick boxes to select multiple items"),12,muted,10);
  var foot=S(root,Dock.Bottom);
  var detail=T(foot,"",13,mint,6);detail.Margin=new Thickness(3,10,3,6);
  var actions=G(foot,0,110,170);
  var count=T(actions,"",13,muted,0);count.VerticalAlignment=VerticalAlignment.Center;
  B(actions,L.T("Kapat","Close"),()=>w.Close(),1);
  var apply=B(actions,"",()=>{},2,true);apply.IsEnabled=false;
  var results=Add(root,new ListBox{Background=card,Foreground=pale,SelectionMode=SelectionMode.Extended,BorderThickness=new Thickness(0),FontSize=14,DisplayMemberPath="Label"});
  ScrollViewer.SetHorizontalScrollBarVisibility(results,ScrollBarVisibility.Disabled);
  List<GearEntry> rows=new();
  GearEntry[] Selected()=>results.SelectedItems.Cast<GearEntry>().ToArray();
  void Update(){
   var selection=Selected();
   apply.IsEnabled=selection.Length>0&&selection.All(r=>r.Managed);
   count.Text=L.T($"{results.Items.Count} kayıt  •  {selection.Length} seçili",$"{results.Items.Count} items  •  {selection.Length} selected");
   detail.Text=selection.Any(r=>!r.Managed)?L.T("Bu kaydın kaynağı doğrulanamadı. Değişiklik yapılamaz.","Unverified records are read only."):
    results.Items.Count==0?L.T("Gösterilecek kayıt yok.","No items to show."):
    selection.Length==1&&selection[0].Id!=""?selection[0].Id:
    removed?L.T("Geri yüklemek için seçim yap.","Select items to restore."):L.T("Kaldırdığın ekipmanları Kaldırılanlar bölümünden geri yükleyebilirsin.","Restore equipment later from Removed.");
  }
  void Filter(){
   var key=search.Text.Trim();results.ItemsSource=rows.Where(r=>r.Label.Contains(key,StringComparison.OrdinalIgnoreCase)||r.Id.Contains(key,StringComparison.OrdinalIgnoreCase)).ToArray();Update();
  }
  void Busy(bool state){busy=state;root.IsEnabled=!state;w.Cursor=state?Cursors.Wait:Cursors.Arrow;}
  async void Reload(bool historyView){
   if(busy)return;
   Busy(true);removed=historyView;
   current.Foreground=removed?pale:gold;history.Foreground=removed?gold:pale;
   apply.Content=removed?L.T("Geri yükle","Restore"):L.T("Moddan kaldır","Remove from mod");
   detail.Text=L.T("Liste okunuyor…","Reading list…");
   try{rows=await Task.Run(()=>removed?Inventory.Removed(t):Inventory.List(t));search.Clear();Filter();}
   catch(Exception e){rows.Clear();Filter();detail.Text=e.Message;}
   finally{Busy(false);}
  }
  async void Commit(){
   var chosen=Selected();if(busy||chosen.Length==0||chosen.Any(x=>!x.Managed))return;
   string label=apply.Content.ToString();
   var names=string.Join("\n",chosen.Take(8).Select(x=>x.Label))+(chosen.Length>8?"\n…":"");
   var note=removed?L.T("Yedekteki dosyalar ve kayıtlar geri yüklenecek. Mevcut dosyalar korunacak.","Restore the backed-up files and entries. Existing files will be preserved."):
    L.T("Oyunu ve editörü kapat. Seçilen dosyalar ve XML kayıtları yedeğe taşınacak. Kayıtlı oyunlar etkilenebilir.","Close the game and editor. Selected files and XML entries will move to backup. Saved games may be affected.");
   if(MessageBox.Show(w,t.Name+"  ·  "+chosen.Length+"\n\n"+names+"\n\n"+note,label,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   Busy(true);var errors=new List<string>();
   try{
    int i=0;foreach(var row in chosen){
     detail.Text=(++i)+" / "+chosen.Length+"   "+row.Mesh;
     try{await Task.Run(()=>Inventory.Change(t,row));}catch(Exception ex){errors.Add(row.Mesh+" • "+ex.Message);}
    }
    status.Text=label+"   "+(chosen.Length-errors.Count)+" / "+chosen.Length;
    if(errors.Count>0)MessageBox.Show(w,string.Join("\n",errors.Take(8)),L.T("Atlanan kayıtlar","Skipped items"));
    if(!System.IO.Directory.Exists(last))folder.IsEnabled=false;
   }finally{Busy(false);Reload(removed);}
  }
  current.Click+=(s,e)=>Reload(false);history.Click+=(s,e)=>Reload(true);apply.Click+=(s,e)=>Commit();search.TextChanged+=(s,e)=>Filter();results.SelectionChanged+=(s,e)=>Update();
  w.Closing+=(s,e)=>e.Cancel=busy;
  w.Loaded+=(s,e)=>Reload(false);w.ShowDialog();if(scan)ScanInstalled();
 }
}


