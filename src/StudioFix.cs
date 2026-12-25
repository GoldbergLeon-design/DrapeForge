using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Input;


using Mat=Surface;

using P=System.IO.Path;
using V=System.Windows.Media.Media3D.Vector3D;
using C3=System.Windows.Media.Color;
class Boot {
 [STAThread]static void Main(string[] args){
  try{Start(args);}catch(Exception e){
  Environment.ExitCode=1;
  string log=P.Combine(P.GetTempPath(),"DrapeForge-"+Guid.NewGuid().ToString("N")+".log");
  try{File.WriteAllText(log,e.ToString());}catch{log="";}
  if(args.Contains("--check-ui"))return;
  MessageBox.Show(e.GetBaseException().Message+"\n\n"+log,"DrapeForge");}}
 static void Start(string[] args){var app=new Application();SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());var ui=new Studio(); if(args.Contains("--check-ui")){ui.ShowInTaskbar=false;ui.Opacity=0;ui.ContentRendered+=(s,e)=>{Environment.ExitCode=ui.IsLoaded && ui.ActualWidth>500 && ui.list.IsLoaded ? 0 : 2;ui.Close();};}else if(args.Length>0)ui.Loaded+=(s,e)=>ui.Open(args,false);app.Run(ui);}
}
class Pack{ public readonly Sources sources=new();
 public List<AssetPackage> packages=new();
 public List<AssetItem> items=new();
 public Dictionary<Guid,AssetItem> assets=new();
 public string[] paths;
 public Pack(string[] files){
 paths=files.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 foreach(string path in paths){
 using(var b=new BinaryReader(File.OpenRead(path))){
 if(b.ReadUInt32()!=0x43415054)throw new Exception(L.T("TPAC başlığı geçersiz: ","Invalid TPAC header • ")+P.GetFileName(path));
 b.BaseStream.Position=24;if(b.ReadUInt32()>200000)throw new Exception(L.T("Paket kayıt sayısı desteklenmiyor.","Unsupported entry count."));}
 var package=new AssetPackage(path,true,false);
 packages.Add(package);foreach(var i in package.Items){if(i.Removed)continue;items.Add(i);if(!assets.TryAdd(i.Guid,i)&&i is Texture {HasPixelData:true}&&assets[i.Guid] is not Texture {HasPixelData:true})assets[i.Guid]=i;}
 }}
 public Mat MaterialFor(Mesh m){return Find<Mat>(m.Material?.Guid??Guid.Empty)??Find<Mat>(m.SecondMaterial?.Guid??Guid.Empty);}
 public T Find<T>(Guid id)where T:AssetItem=>id!=Guid.Empty&&assets.TryGetValue(id,out var a)?a as T:null;
 public static string Tag(AssetItem i)=>i is Metamesh?"Model":i is Mat?L.T("Malzeme","Material"):i is Texture?L.T("Doku","Texture"):i.GetType().Name;
 public static string Safe(string name){string v=Regex.Replace(name??"","[^a-zA-Z0-9_-]","_").Trim('_');if(v=="")v="asset";return v[..Math.Min(44,v.Length)];}
 public static string Key(AssetItem i)=>"dh_"+Safe(i.Name)+"_"+i.Guid.ToString("N")[..7];
 public static List<Mesh> First(Metamesh m)=>m.Meshes.Where(x=>x.VertexStream!=null).GroupBy(x=>x.Lod).OrderBy(g=>g.Key).FirstOrDefault()?.ToList()??new();
 public static byte[] Png(Texture t){
 if(t==null||!t.HasPixelData||t.Width*t.Height>33554432)return null;
 return Pixels.Preview(t);}
 public Texture Base(Mat m)=>m==null?null:m.Textures.Where(k=>k.Key==0).Select(k=>Find<Texture>(k.Value.Guid)).FirstOrDefault();
 public string Describe(AssetItem i){
 if(i==null)return "";
 var sb=new StringBuilder();
 if(i is Metamesh mm){
 var list=First(mm);sb.AppendLine(L.T($"{list.Count} parça   •   {mm.Meshes.Select(m=>m.Lod).Distinct().Count()} seviye",$"{list.Count} parts   •   {mm.Meshes.Select(m=>m.Lod).Distinct().Count()} levels"));
 sb.AppendLine(L.T($"{list.Sum(m=>m.FaceCount):N0} yüz   •   {list.Sum(m=>m.VertexCount):N0} köşe",$"{list.Sum(m=>m.FaceCount):N0} faces   •   {list.Sum(m=>m.VertexCount):N0} vertices"));
 sb.AppendLine(Gear.Info(mm));
 foreach(var mesh in list){var m=MaterialFor(mesh);sb.AppendLine("\n"+mesh.Name+"\n"+(m==null?L.T("Malzeme bağlantısı eksik","Missing material link"):m.Name));if(m!=null)Append(m);}
 }else if(i is Mat mat){sb.AppendLine("Shader   "+(Find<Shader>(mat.Shader.Guid)?.Name??mat.Shader.Guid.ToString()));Append(mat);}
 else if(i is Texture t)sb.AppendLine($"{t.Width} × {t.Height}   •   {t.Format}\n{t.MipmapCount} mip   •   "+(t.HasPixelData?L.T("Piksel verisi mevcut","Pixel data available"):L.T("Piksel verisi eksik","Missing pixel data")));
 else sb.AppendLine(Tag(i)+"\n"+i.Guid);
 void Append(Mat m){foreach(var x in m.Textures.Where(x=>x.Value.Guid!=Guid.Empty)){var t=Find<Texture>(x.Value.Guid);sb.AppendLine("   "+x.Key+"   "+(t==null?L.T("Eksik doku","Missing texture"):t.Name));}}
 return sb.ToString();}
 public static readonly JsonSerializerOptions format=new(){WriteIndented=true};
 public void Export(AssetItem asset,string folder,Action<string> progress,CancellationToken stop){
 Directory.CreateDirectory(folder);
 var notes=new List<string>();var materials=new Dictionary<Guid,object>();var files=new Dictionary<Guid,string>();
 string TextureFile(Texture t){
 if(t==null||!t.HasPixelData)return "";
 if(files.TryGetValue(t.Guid,out var known))return known;
 var rel="Dokular/dh_"+t.Guid.ToString("N")[..7]+"_"+Safe(t.Name)+".dds";Directory.CreateDirectory(P.Combine(folder,"Dokular"));
 var file=P.Combine(folder,rel);
 try{using(var stream=File.Create(file)){new DdsExporter{Texture=t}.Export(stream);if(stream.Length<=128)throw new Exception(L.T("Piksel verisi yok","No pixel data"));}files[t.Guid]=rel;return rel;}
 catch(Exception e){if(File.Exists(file))File.Delete(file);notes.Add(L.T("Doku çıkarılamadı: ","Could not extract texture • ")+t.Name+" "+e.Message);return "";}}
 string Register(Mat m){
 if(m==null)return "";
 if(materials.ContainsKey(m.Guid))return Key(m);
 var slots=new Dictionary<int,object>();
 foreach(var kv in m.Textures.Where(k=>k.Value.Guid!=Guid.Empty)){
 stop.ThrowIfCancellationRequested();var t=asset is Metamesh?sources.Find<Texture>(this,kv.Value.Guid,stop):Find<Texture>(kv.Value.Guid);string f=TextureFile(t);
 if(f=="")notes.Add("Eksik doku • "+m.Name+" / "+kv.Key+" / "+kv.Value.Guid);
 slots[kv.Key]=new{guid=kv.Value.Guid,name=t?.Name,file=f};}
 materials[m.Guid]=new{name=m.Name,key=Key(m),shader=m.Shader.Guid,shaderName=Find<Shader>(m.Shader.Guid)?.Name,flags=m.Flags,shaderFlags=m.ShaderMaterialFlags,blend=m.BlendMode,alpha=m.AlphaTest,slots};return Key(m);}
 void SaveInfo(){File.WriteAllText(P.Combine(folder,"Malzemeler.json"),JsonSerializer.Serialize(materials,format));File.WriteAllLines(P.Combine(folder,"Baglantilar.txt"),notes.Prepend(asset.Name+"   /   "+asset.Guid),Encoding.UTF8);}
 if(asset is Texture t){if(TextureFile(t)=="")throw new Exception("Doku verisi bulunamadı.");SaveInfo();return;}
 if(asset is Mat single){Register(single);SaveInfo();return;}
 if(asset is not Metamesh mm){File.WriteAllText(P.Combine(folder,"Kayit.json"),JsonSerializer.Serialize(new{asset.Name,asset.Guid,asset.Type,asset.Version,kind=Tag(asset)},format));return;}
 var parts=new Dictionary<Mesh,(string material,string file)>();
 foreach(var mesh in First(mm).Where(x=>x.FaceCount>0)){
  stop.ThrowIfCancellationRequested();progress(mesh.Name);
  var mat=sources.Find<Mat>(this,mesh.Material.Guid,stop)??sources.Find<Mat>(this,mesh.SecondMaterial.Guid,stop);
  string file=null;
  if(mat==null)notes.Add("Missing material / "+mesh.Name);
  else{
   Register(mat);
   if(mat.Textures.TryGetValue(0,out var link))files.TryGetValue(link.Guid,out file);
  }
  parts.Add(mesh,(mat?.Name??"Material",file));
 }
 SaveInfo();
 Fbx.Save(P.Combine(folder,P.GetFileName(folder)+".fbx"),mm,parts,stop);
 }}
partial class Studio:Window{
 static Brush C(string s)=>(Brush)new BrushConverter().ConvertFromString("#"+s);
 static Brush bg=C("0D1016"),card=C("171D27"),box=C("283141"),mint=C("81DFBE"),pale=C("EFF2F6"),muted=C("A4B5C7"),gold=C("FFBD59");
 public Pack pack;
 Button clearPicks; AssetItem recent; public ListBox list=new(){Background=card,Foreground=pale,BorderThickness=new Thickness(0),SelectionMode=SelectionMode.Extended,FontSize=13,DisplayMemberPath="Name"};
 ComboBox kind=new();
 TextBox query,description;
 TextBlock status,summary,number,title,caption,head;
 Button fbx,export,folder,cancel,add,open,all;

 StackPanel options;
 Grid frame,layout;
 Image picture;
 Viewport3D view=new();PerspectiveCamera camera=new(); Model3DGroup geo=new();
 double yaw=.24,pitch=.06,dist=2,zoom=1;Point3D center;
 bool loading;string last;int ticket;
 CancellationTokenSource cts;
 System.Threading.SemaphoreSlim gate=new(1,1);
 static T Add<T>(Panel p,T item,int col=0)where T:UIElement{Grid.SetColumn(item,col);p.Children.Add(item);return item;}
 static StackPanel S(Panel p,Dock dock=Dock.Top){var s=Add(p,new StackPanel());DockPanel.SetDock(s,dock);return s;}
 static Grid G(Panel p,params int[] sizes){var g=Add(p,new Grid());foreach(int s in sizes)g.ColumnDefinitions.Add(new ColumnDefinition{Width=s==0?new GridLength(1,GridUnitType.Star):new GridLength(s)});return g;}
 static TextBlock T(Panel p,string value,int size,Brush color,int gap=6){return Add(p,new TextBlock{Text=value,FontSize=size,Foreground=color,TextWrapping=TextWrapping.Wrap,FontWeight=size>=16?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(0,0,0,gap)});}
 static Button B(Panel p,string text,Action a,int col=0,bool hot=false){
 var b=Add(p,new Button{Content=text,FontSize=13,FontWeight=FontWeights.SemiBold,Background=hot?gold:box,Foreground=hot?bg:pale,Cursor=Cursors.Hand,Height=37,Margin=new Thickness(3,3,3,3),BorderThickness=new Thickness(0)},col);
 b.Click+=(o,e)=>{try{a();}catch(Exception ex){MessageBox.Show(ex.Message);}};return b;}
 static void Pick(Panel p,ComboBox c,string[] labels){c.ItemsSource=labels;c.SelectedIndex=0;c.Height=33;c.FontSize=13;c.Margin=new Thickness(0,0,0,9);c.Padding=new Thickness(8,5,8,5);Add(p,c);}
 public Studio(){
 Title=L.T("DrapeForge   /   Ekipman aktarımı","DrapeForge   /   Equipment import");Width=Math.Min(SystemParameters.WorkArea.Width,1320);Height=Math.Min(SystemParameters.WorkArea.Height,816);MinWidth=920;MinHeight=600;Background=bg;FontFamily=new FontFamily("Segoe UI Variable Text, Segoe UI");WindowStartupLocation=WindowStartupLocation.CenterScreen;
 Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Parse(@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
 <Style TargetType='Button'><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'><Border x:Name='b' CornerRadius='9' Background='{TemplateBinding Background}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Opacity' Value='.78'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='.4'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
 <Style TargetType='ListBoxItem'>
  <Setter Property='HorizontalContentAlignment' Value='Stretch'/>
  <Setter Property='Template'><Setter.Value>
   <ControlTemplate TargetType='ListBoxItem'>
    <Border Background='Transparent' CornerRadius='7' Padding='4,3,7,3' Margin='0,1' x:Name='b'>
     <DockPanel>
      <CheckBox DockPanel.Dock='Left' Focusable='False' Cursor='Hand' Margin='0,0,5,0'
       AutomationProperties.Name='{Binding RelativeSource={RelativeSource TemplatedParent}, Path=Content}'
       IsChecked='{Binding RelativeSource={RelativeSource TemplatedParent}, Path=IsSelected, Mode=TwoWay, UpdateSourceTrigger=PropertyChanged}'>
       <CheckBox.Template><ControlTemplate TargetType='CheckBox'>
        <Grid Background='Transparent' Width='27' Height='28'>
         <Border x:Name='square' Width='17' Height='17' CornerRadius='4' BorderThickness='1.4' Background='#111722' BorderBrush='#75879F'/>
         <Path x:Name='tick' Data='M 1,5 L 4.5,8.5 L 11,1.5' Stroke='#131923' StrokeThickness='2.1' StrokeLineJoin='Round' StrokeStartLineCap='Round' StrokeEndLineCap='Round' HorizontalAlignment='Center' VerticalAlignment='Center' Visibility='Collapsed'/>
        </Grid>
        <ControlTemplate.Triggers>
         <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='square' Property='BorderBrush' Value='#FFBD59'/></Trigger>
         <Trigger Property='IsChecked' Value='True'><Setter TargetName='square' Property='Background' Value='#FFBD59'/><Setter TargetName='square' Property='BorderBrush' Value='#FFBD59'/><Setter TargetName='tick' Property='Visibility' Value='Visible'/></Trigger>
        </ControlTemplate.Triggers>
       </ControlTemplate></CheckBox.Template>
      </CheckBox>
      <ContentPresenter VerticalAlignment='Center' ClipToBounds='True'/>
     </DockPanel>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#29364B'/></Trigger>
     <Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='#344257'/></Trigger>
     <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='#8192A9'/><Setter TargetName='b' Property='BorderThickness' Value='1'/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value></Setter>
 </Style><Style TargetType='ComboBox'>
<Setter Property='Foreground' Value='#F4F6FA'/><Setter Property='Background' Value='#222C3B'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'>
<Grid><ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
<ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border Name='box' Background='#222C3B' BorderBrush='#384557' BorderThickness='1' CornerRadius='8'><Path HorizontalAlignment='Right' Margin='0,0,13,0' VerticalAlignment='Center' Stroke='#FFBD59' StrokeThickness='1.6' Data='M0,0 L5,5 10,0'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='box' Property='BorderBrush' Value='#FFBD59'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template></ToggleButton>
<ContentPresenter IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' Margin='11,0,32,0' VerticalAlignment='Center'/>
<Popup x:Name='PART_Popup' IsOpen='{TemplateBinding IsDropDownOpen}' Placement='Bottom' AllowsTransparency='True'><Border MinWidth='{Binding ActualWidth,RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='320' Background='#202938' BorderBrush='#384557' BorderThickness='1' Padding='4' CornerRadius='8'><ScrollViewer VerticalScrollBarVisibility='Auto'><ItemsPresenter/></ScrollViewer></Border></Popup></Grid></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ComboBoxItem'><Setter Property='Foreground' Value='#F4F6FA'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBoxItem'><Border Name='row' Background='Transparent' CornerRadius='5' Padding='10,8'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsHighlighted' Value='True'><Setter TargetName='row' Property='Background' Value='#425571'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter Property='Foreground' Value='#FFBD59'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style><Style TargetType='ScrollBar'>
 <Setter Property='Width' Value='12'/>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
 <Grid Background='Transparent' Margin='1,2'>
 <Border Background='#202938' CornerRadius='4' Width='4'/>
 <Track x:Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical' ViewportSize='{TemplateBinding ViewportSize}' Minimum='{TemplateBinding Minimum}' Maximum='{TemplateBinding Maximum}' Value='{Binding Value,RelativeSource={RelativeSource TemplatedParent},Mode=TwoWay}'>
 <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.DecreaseRepeatButton>
 <Track.Thumb><Thumb MinHeight='24'><Thumb.Template><ControlTemplate TargetType='Thumb'>
 <Border x:Name='rail' Background='#62748A' CornerRadius='4' Margin='2,0'/>
 <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='rail' Property='Background' Value='#FFBD59'/></Trigger><Trigger Property='IsDragging' Value='True'><Setter TargetName='rail' Property='Background' Value='#FFD28A'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
 <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False'><RepeatButton.Template><ControlTemplate TargetType='RepeatButton'><Border Background='Transparent'/></ControlTemplate></RepeatButton.Template></RepeatButton></Track.IncreaseRepeatButton>
 </Track></Grid></ControlTemplate></Setter.Value></Setter>
</Style></ResourceDictionary>");
 var root=new DockPanel{Background=bg,Margin=new Thickness(20,17,20,12)};Content=root;
 var header=S(root);var top=G(header,0,108,108,111,106,77);language=B(top,L.En?"TR":"EN",SwitchLanguage,5);language.ToolTip=L.En?"Türkçe":"English";B(top,L.T("Ekipmanlar","Equipment"),ManageEquipment,4);
 Icon=System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/Demirhane.ico"));var brand=G(top,58,0);var logo=Add(brand,new System.Windows.Controls.Image{Source=((System.Windows.Media.Imaging.BitmapFrame)Icon).Decoder.Frames.Last(),Width=48,Height=48,VerticalAlignment=VerticalAlignment.Top,HorizontalAlignment=HorizontalAlignment.Left});System.Windows.Media.RenderOptions.SetBitmapScalingMode(logo,System.Windows.Media.BitmapScalingMode.HighQuality);var id=Add(brand,new StackPanel(),1);T(id,"DrapeForge",20,gold,2);summary=T(id,L.T("Bannerlord   •   Ekipman atölyesi","Bannerlord   •   Equipment workshop"),13,muted,16);
 open=B(top,L.T("TPAC aç","Open TPAC"),()=>Browse(false),1,true);add=B(top,L.T("Paket ekle","Add package"),()=>Browse(true),2);folder=B(top,L.T("Çıktıyı aç","Open folder"),()=>Process.Start("explorer.exe","\""+last+"\""),3);folder.IsEnabled=false;
 var bottom=S(root,Dock.Bottom);var footer=G(bottom,0,185);var credit=T(footer,"© 2026 GoldbergLeon-design",12,muted,0);Grid.SetColumn(credit,1);credit.HorizontalAlignment=HorizontalAlignment.Right;credit.VerticalAlignment=VerticalAlignment.Bottom;status=T(footer,L.T("TPAC aç, modeli seç ve hedef moda ekle.","Open a TPAC, choose a model and add it to your mod."),14,mint,0);status.Margin=new Thickness(0,12,0,0);
 layout=G(root,254,0,297);
 var left=Add(layout,new DockPanel{Background=card,Margin=new Thickness(0,0,12,0)});
 FramePanel(left);var filters=S(left);filters.Margin=new Thickness(11,13,11,6);
 T(filters,L.T("PAKET İÇERİĞİ","LIBRARY"),12,gold,9);Pick(filters,kind,new[]{L.T("Modeller","Models"),L.T("Malzemeler","Materials"),L.T("Dokular","Textures"),L.T("Diğer kayıtlar • bilgi","Other entries • info"),L.T("Tüm kayıtlar","All entries"),L.T("Silahlar ve parçalar","Weapons and parts"),L.T("Kalkanlar","Shields"),L.T("At zırhları ve eyerler","Horse armor and saddles")});
 query=Add(filters,new TextBox{FontSize=14,Background=box,Foreground=pale,CaretBrush=mint,BorderThickness=new Thickness(0),Padding=new Thickness(10,7,10,7),ToolTip=L.T("İsme göre ara","Search by name")});
 var searchShell=new Border{CornerRadius=new CornerRadius(7),Background=box,Padding=new Thickness(2)};filters.Children.Remove(query);var searchGrid=new Grid();searchGrid.Children.Add(query);var hint=new TextBlock{Text=L.T("Ara…","Search…"),Foreground=muted,Margin=new Thickness(10,6,0,0),IsHitTestVisible=false};searchGrid.Children.Add(hint);query.TextChanged+=(o,e)=>hint.Visibility=query.Text.Length>0?Visibility.Collapsed:Visibility.Visible;searchShell.Child=searchGrid;filters.Children.Add(searchShell);number=T(filters,L.T("İsme göre ara","Search by name"),12,muted,0);number.Margin=new Thickness(0,6,0,0);
 var below=S(left,Dock.Bottom);below.Margin=new Thickness(5);var picks=G(below,0,77);all=B(picks,L.T("Tümünü seç","Select all"),()=>{list.SelectAll();});all.IsEnabled=false;clearPicks=B(picks,L.T("Temizle","Clear"),()=>list.UnselectAll(),1);clearPicks.IsEnabled=false;
 ScrollViewer.SetVerticalScrollBarVisibility(list,ScrollBarVisibility.Auto);VirtualizingPanel.SetScrollUnit(list,ScrollUnit.Pixel);VirtualizingPanel.SetVirtualizationMode(list,VirtualizationMode.Recycling);ScrollViewer.SetHorizontalScrollBarVisibility(list,ScrollBarVisibility.Disabled);list.Margin=new Thickness(5,0,5,5);Add(left,list);
 var middle=Add(layout,new DockPanel{Margin=new Thickness(0,0,12,0)},1);
 var info=S(middle);head=T(info,L.T("Varlık önizlemesi","Model preview"),19,pale,6);head.MaxHeight=58;
 caption=T(info,L.T("Fareyle döndür   •   Tekerlekle yakınlaştır","Drag to rotate   •   Scroll to zoom"),12,muted,10);
 var bottomBar=S(middle,Dock.Bottom);bottomBar.Margin=new Thickness(0,9,0,0);var row=G(bottomBar,0,0,0);B(row,L.T("Ön","Front"),()=>Reset(0));B(row,L.T("Yan","Side"),()=>Reset(1.571),1);B(row,L.T("Arka","Back"),()=>Reset(Math.PI),2);
 frame=Add(middle,new Grid{Background=new RadialGradientBrush(C3.FromRgb(59,71,91),C3.FromRgb(17,22,31)){RadiusX=.78,RadiusY=.78}});
 FramePanel(frame);Add(frame,view);picture=Add(frame,new Image{Stretch=Stretch.Uniform,Margin=new Thickness(12)});
 title=Add(frame,new TextBlock{Text=L.T("TPAC dosyanı buraya bırak","Drop a TPAC file here"),FontSize=19,Foreground=pale,TextWrapping=TextWrapping.Wrap,TextAlignment=TextAlignment.Center,VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(15)});
 view.Camera=camera;camera.FieldOfView=39;camera.NearPlaneDistance=.0001;camera.FarPlaneDistance=5000;
 var scene=new Model3DGroup();scene.Children.Add(new AmbientLight(C3.FromRgb(116,120,129)));scene.Children.Add(new DirectionalLight(C3.FromRgb(175,172,165),new V(-.45,-.6,-.8)));scene.Children.Add(new DirectionalLight(C3.FromRgb(97,111,138),new V(.8,.25,.2)));scene.Children.Add(geo);view.Children.Add(new ModelVisual3D{Content=scene});
 Point start=new();frame.MouseLeftButtonDown+=(o,e)=>{start=e.GetPosition(frame);frame.CaptureMouse();};frame.MouseLeftButtonUp+=(o,e)=>frame.ReleaseMouseCapture();
 frame.MouseMove+=(o,e)=>{if(!frame.IsMouseCaptured)return;var pt=e.GetPosition(frame);yaw-=(pt.X-start.X)*.01;pitch=Math.Clamp(pitch+(pt.Y-start.Y)*.01,-1.48,1.48);start=pt;Camera();};frame.MouseWheel+=(o,e)=>{zoom=Math.Clamp(zoom*Math.Exp(-e.Delta*.0012),.22,3);Camera();};frame.SizeChanged+=(o,e)=>Camera();
 var right=Add(layout,new DockPanel{Background=card},2);FramePanel(right);var rt=S(right);rt.Margin=new Thickness(14,14,14,3);T(rt,L.T("MODEL BİLGİSİ","MODEL DETAILS"),12,gold);
 var sc=Add(right,new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=Math.Min(355,SystemParameters.WorkArea.Height*0.48)});DockPanel.SetDock(sc,Dock.Bottom);options=new StackPanel();sc.Content=options;options.Margin=new Thickness(12,4,12,12);
 BuildTargets();
 xmlHint=T(options,L.En?"Automatic item XML":"Otomatik eşya XML kaydı",13,mint,9);xmlHint.Margin=new Thickness(3,8,3,6);
 export=B(options,ActionLabel,()=>{if(list.SelectedItems.OfType<Metamesh>().Any()&&list.SelectedItems.OfType<Metamesh>().Count()!=list.SelectedItems.Count){MessageBox.Show(L.T("Modelleri diğer kayıtlardan ayrı seç.","Select models separately from other entries."));return;}if(list.SelectedItem is Metamesh)Install();else Export();},0,true);export.Height=48;export.ToolTip=L.En?"Import model and register the item automatically":"Modeli aktar ve eşya XML kaydını otomatik oluştur";export.FontSize=14;export.IsEnabled=false;
 fbx=B(options,L.T("FBX çıkar","Export FBX"),()=>Export(true));
 fbx.ToolTip=L.T("Seçilen modelleri en yüksek ayrıntıda, iskeletsiz çıkarır. Mod dosyaları değişmez.","Export selected meshes at highest detail without a skeleton. No mod files are changed.");
 fbx.IsEnabled=false;fbx.Margin=new Thickness(0,6,0,0);
  cancel=B(options,L.T("Aktarımı durdur","Stop transfer"),()=>cts?.Cancel());cancel.Visibility=Visibility.Collapsed;
 description=Add(right,new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(12,5,12,12),BorderThickness=new Thickness(0),Foreground=pale,FontSize=13,Background=card,Text=L.T("Soldan model seç. Kumaş bağlantıları, dokular ve eşya kaydı otomatik denetlenir.\n\nBirden çok model için soldaki kutuları işaretle. Tek modeli Enter ile ekleyebilirsin.","Choose a model on the left. Cloth links, textures and item registration are checked automatically.\n\nTick the boxes to select several models. Press Enter to add a single model.")});
 list.PreviewKeyDown+=(o,e)=>{if(e.Key==Key.Enter&&!loading&&list.SelectedItems.Count==1&&list.SelectedItem is Metamesh){e.Handled=true;Install();}};query.TextChanged+=(o,e)=>Filter();kind.SelectionChanged+=(o,e)=>Filter();list.SelectionChanged+=(o,e)=>{recent=e.AddedItems.Count>0?e.AddedItems[e.AddedItems.Count-1] as AssetItem:list.SelectedItem as AssetItem;SelectionCount();Preview();};
 AllowDrop=true;PreviewDragOver+=(o,e)=>{e.Effects=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;e.Handled=true;};
 PreviewDrop+=(o,e)=>{if(e.Data.GetData(DataFormats.FileDrop) is string[] files)Open(files,false);e.Handled=true;};
 Closing+=(o,e)=>{if(loading){cts?.Cancel();e.Cancel=true;}};}
 void Reset(double angle){yaw=angle;pitch=.05;zoom=1;Camera();}
 void Camera(){var v=new V(Math.Sin(yaw)*Math.Cos(pitch),Math.Cos(yaw)*Math.Cos(pitch),Math.Sin(pitch))*(dist*zoom*Math.Max(1,frame.ActualWidth/Math.Max(1,frame.ActualHeight)));
 camera.Position=center+v;camera.LookDirection=-v;camera.UpDirection=new V(0,0,1);}
 void Browse(bool append){var dlg=new Microsoft.Win32.OpenFileDialog{Filter=L.T("Bannerlord paketleri|*.tpac","Bannerlord packages|*.tpac"),Multiselect=true};if(dlg.ShowDialog()==true)Open(dlg.FileNames,append);}
 void Lock(bool busy){loading=busy;targets.IsEnabled=language.IsEnabled=!busy;open.IsEnabled=add.IsEnabled=query.IsEnabled=kind.IsEnabled=list.IsEnabled=!busy;export.IsEnabled=!busy&&list.SelectedItems.Count>0;SelectionCount();}
 public async void Open(string[] paths,bool append){
 if(loading)return;if(paths.Any(p=>!p.EndsWith(".tpac",StringComparison.OrdinalIgnoreCase))){status.Text=L.T("Yalnızca TPAC dosyası seç.","Select TPAC files only.");return;}
 var keep=append?list.SelectedItems.Cast<AssetItem>().Select(a=>a.Guid).ToHashSet():new HashSet<Guid>();
 Lock(true);ticket++;status.Text=L.T("Paket dizini okunuyor…","Reading package index…");
 try{var files=append&&pack!=null?pack.paths.Concat(paths).ToArray():paths;
 pack=await Task.Run(()=>new Pack(files));Summary();
 summary.ToolTip=string.Join("\n",pack.paths);
 if(!append){query.Clear();kind.SelectedIndex=pack.items.Any(i=>i is Metamesh)?0:4;}Filter();foreach(var old in list.Items.Cast<AssetItem>().Where(x=>keep.Contains(x.Guid)))list.SelectedItems.Add(old);if(list.SelectedItem!=null)list.ScrollIntoView(list.SelectedItem);
 status.Text=L.T("Kaynak paketler salt okunur. Çoklu seçim için kutuları işaretle.","Source packages are read-only. Tick the boxes for multiple selection.");}
 catch(Exception e){status.Text=L.T("Açılamadı   •   ","Could not open   •   ")+e.GetBaseException().Message;}finally{Lock(false);}}
 void SelectionCount(){
  int n=list.SelectedItems.Count,total=list.Items.Count;
  number.Text=L.T($"{total} kayıt   •   {n} seçili",$"{total} items   •   {n} selected");
  if(fbx!=null)fbx.IsEnabled=!loading&&n>0&&list.SelectedItems.OfType<Metamesh>().Count()==n;
  clearPicks.IsEnabled=!loading&&n>0;all.IsEnabled=!loading&&n<total;
 }
 public void Filter(){if(pack==null)return;var term=query.Text.Trim();int i=kind.SelectedIndex;
 var found=pack.items.Where(t=>!(i==0&&t is Metamesh aux&&(aux.Name??"").StartsWith("clo_",StringComparison.OrdinalIgnoreCase))&&(i==4||(i>=5&&t is Metamesh gear&&Gear.Kind(gear)==i)||i==(t is Metamesh?0:t is Mat?1:t is Texture?2:3))&&((t.Name??"").Contains(term,StringComparison.OrdinalIgnoreCase)||t.Guid.ToString().Contains(term,StringComparison.OrdinalIgnoreCase))).OrderBy(t=>t.Name).ToList();
 list.ItemsSource=found;SelectionCount();if(found.Count==0){ticket++;geo.Children.Clear();picture.Source=null;title.Text=L.T("Eşleşen kayıt yok","No matches");description.Text="";head.Text=L.T("Önizleme","Preview");}}
 static ImageSource Decode(Texture t){try{var bytes=Pack.Png(t);if(bytes==null)return null;var b=new BitmapImage();using var stream=new MemoryStream(bytes);b.BeginInit();b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=(int)Math.Min(1024,t.Width);b.StreamSource=stream;b.EndInit();b.Freeze();return b;}catch{return null;}}
 static GeometryModel3D Model(Mesh m,ImageSource texture){
 var v=m.VertexStream.Data;var mesh=new MeshGeometry3D{Positions=new Point3DCollection(v.Positions.Select(q=>new Point3D(q.X,q.Y,q.Z))),TriangleIndices=new Int32Collection(v.Indices)};
 if(v.Uv1?.Length==v.Positions.Length)mesh.TextureCoordinates=new PointCollection(v.Uv1.Select(q=>new Point(q.X,q.Y)));
 if(v.Normals?.Length==v.Positions.Length)mesh.Normals=new Vector3DCollection(v.Normals.Select(q=>new V(q.X,q.Y,q.Z)));
 Brush brush=texture==null?C("889BB3"):new ImageBrush(texture){TileMode=TileMode.Tile,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,1,1)};
 var mat=new MaterialGroup();mat.Children.Add(new DiffuseMaterial(brush));mat.Children.Add(new SpecularMaterial(C("353535"),28));var result=new GeometryModel3D(mesh,mat){BackMaterial=mat};result.Freeze();return result;}
 static string SimpleInfo(Metamesh mesh,int count){
 if(count>1)return L.T($"{count} model seçtin.\n\nHer modelin türü ve dosyaları ayrı denetlenir. Aynı model ikinci kez eklenmez.",$"{count} models selected.\n\nEach model is checked separately. Existing models are kept.");
 string action=Catalog.Guess(mesh.Name)>0?L.T("Ekle düğmesi modeli ve eşya kaydını birlikte hazırlar.","Add imports the model and registers the item."):L.T("Bu parça model olarak aktarılır. Tek başına eşya kaydı oluşturulmaz.","This asset will be imported as a model only. It has no standalone item entry.");
 return Gear.Info(mesh)+"\n\n"+action+"\n\n"+(mesh.ClothMetamesh!=Guid.Empty?L.T("Kumaş bağlantısı otomatik kontrol edilir.\n\n","Cloth links are checked automatically.\n\n"):"")+L.T("Tek model için Enter'a bas. Birden çok model için kutuları işaretle.","Press Enter to add one model. Tick the boxes to select several.");
 }
 public async void Preview(){
 int id=++ticket;var a=recent??list.SelectedItem as AssetItem;var lib=pack;int n=list.SelectedItems.Count;export.IsEnabled=!loading&&n>0;
 xmlHint.Text=a is Metamesh mx?(n>1?(L.En?"Automatic XML per model":"Her model için otomatik XML"):"XML   •   "+Catalog.Prediction(mx.Name)):(L.En?"Automatic item XML":"Otomatik eşya XML kaydı");if(n==0||a==null){recent=null;export.Content=ActionLabel;head.Text=L.T("Önizleme","Preview");caption.Text="";description.Text=L.T("Birden çok model için kutuları işaretle.","Tick boxes to select multiple models.");geo.Children.Clear();picture.Source=null;title.Text=L.T("Kayıt seç","Select an entry");return;}
 export.Content=a is Metamesh?(n>1?L.T($"{TargetLabel} • {n} model ekle",$"Add {n} models to {TargetLabel}"):ActionLabel):a is Texture?L.T("DDS çıkar","Extract DDS"):a is Mat?L.T("Malzeme ve dokuları çıkar","Extract material and textures"):L.T("Kayıt bilgisini çıkar","Export entry details");
 head.Text=a.Name;caption.Text=a is Metamesh?TargetLabel+"  /  Assets  /  "+Pack.Safe(a.Name):Pack.Tag(a);description.Text=a is Metamesh z?SimpleInfo(z,n):lib.Describe(a);
 geo.Children.Clear();picture.Source=null;title.Text=L.T("Önizleme hazırlanıyor…","Preparing preview…");
 await Task.Delay(160);if(id!=ticket)return;
 await gate.WaitAsync();
 try{if(id!=ticket)return;
 if(a is Metamesh mm){
 var parts=await Task.Run(()=>Pack.First(mm).Select(m=>Model(m,null)).ToList());if(id!=ticket)return;
 foreach(var g in parts)geo.Children.Add(g);if(parts.Count==0){title.Text=L.T("3B veri bulunamadı","No 3D data found");return;}
 var b=geo.Bounds;center=new Point3D(b.X+b.SizeX/2,b.Y+b.SizeY/2,b.Z+b.SizeZ/2);dist=Math.Max(.01,Math.Max(b.SizeX,Math.Max(b.SizeY,b.SizeZ))*1.92);Reset(.15);title.Text="";
 var meshes=Pack.First(mm);for(int k=0;k<meshes.Count;k++){var mesh=meshes[k];var t=lib.Base(lib.MaterialFor(mesh));if(t==null)continue;
 var g=await Task.Run(()=>Model(mesh,Decode(t)));if(id!=ticket)return;geo.Children[k]=g;}
 }else{var texture=a as Texture??lib.Base(a as Mat);var im=await Task.Run(()=>Decode(texture));if(id!=ticket)return;picture.Source=im;title.Text=im==null?L.T("Görsel önizleme yok","Preview unavailable"):"";}}
 catch(Exception e){if(id==ticket)title.Text=e.GetBaseException().Message;}finally{gate.Release();}}
 async void Install(){
 if(loading||pack==null)return;
 var input=list.SelectedItems.OfType<Metamesh>().ToArray();
 if(input.Length==0){status.Text=L.T("Önce Modeller listesinden model seç.","Select a model first.");return;}
 if(targets.SelectedItem is not Target t){MessageBox.Show(L.T("Önce hedef modu seç.","Select a target mod first."));return;}string module=t.Folder;int choice=0;try{Target.Read(module);Remember(module);}catch(Exception ex){MessageBox.Show(ex.Message);return;}  cts=new CancellationTokenSource();var token=cts.Token;Lock(true);ticket++;cancel.Visibility=Visibility.Visible;folder.IsEnabled=false;
 int ok=0;var errors=new List<string>();var notes=new List<string>();
 await gate.WaitAsync();
 try{
 foreach(var m in input){
 token.ThrowIfCancellationRequested();
 try{
 string result=await Task.Run(()=>Transfer(pack,m,module,choice,s=>Dispatcher.Invoke(()=>status.Text=m.Name+"   /   "+s),token));
 notes.Add(result);ok++;last=input.Length==1?P.Combine(module,"Assets",Pack.Safe(m.Name)):P.Combine(module,"Assets");folder.IsEnabled=true;
 }catch(OperationCanceledException){throw;}catch(Exception e){errors.Add(m.Name+"   /   "+e.GetBaseException().Message);}
 }
 status.Text=ok>0?L.T($"{ok} model işlendi. Modding Kit açıksa kaydedip yeniden aç.   •   {TargetLabel} / Assets",$"{ok} processed   •   Restart the editor if open   •   {TargetLabel} / Assets")+(errors.Count>0?L.T($"   •   {errors.Count} atlandı",$"   •   {errors.Count} skipped"):""):L.T("Aktarılamadı. Ayrıntılar sağda.","Import failed. Check details on the right.");
 description.Text=string.Join("\n\n",errors.Concat(notes));
 if(ok>0)caption.Text=TargetLabel+"  /  Assets";
 }catch(OperationCanceledException){status.Text=L.T("Durduruldu. Eklenen model sayısı ","Stopped. Models added • ")+ok;}
 finally{gate.Release();cancel.Visibility=Visibility.Collapsed;cts.Dispose();cts=null;Lock(false);}
 }
 async void Export(bool models=false){
 if(loading||list.SelectedItems.Count==0)return;
 var input=list.SelectedItems.Cast<AssetItem>().ToList();
 if(input.Any(a=>(a is Metamesh)!=models))return;
 var sourceModule=(targets.SelectedItem as Target)?.Folder;
 var output=P.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),models?"DrapeForge":"Demirhane",(models?"FBX-":"TPAC-")+DateTime.Now.ToString("yyyyMMdd-HHmmssfff"));
 cts=new CancellationTokenSource();var token=cts.Token;Lock(true);cancel.Visibility=Visibility.Visible;ticket++;
 status.Text=L.T("Dışa aktarım başlıyor…","Starting export…");int done=0,failed=0;var log=new List<string>();
 await gate.WaitAsync();try{
 if(models)pack.sources.SetModule(sourceModule??Target.Roots().Select(x=>P.Combine(x,"Native")).FirstOrDefault());
 Directory.CreateDirectory(output);last=output;folder.IsEnabled=true;
 for(int k=0;k<input.Count;k++){var a=input[k];token.ThrowIfCancellationRequested();int j=k+1;
 string stem=Pack.Safe(a.Name);if(Regex.IsMatch(stem,@"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",RegexOptions.IgnoreCase))stem="_"+stem;
 string dir=P.Combine(output,stem);for(int suffix=2;Directory.Exists(dir);suffix++)dir=P.Combine(output,stem+"_"+suffix);
 try{if(Directory.Exists(dir))throw new Exception(L.T("Aynı isimde bir klasör var.","A folder with that name already exists."));await Task.Run(()=>pack.Export(a,dir,s=>Dispatcher.Invoke(()=>status.Text=$"{j}/{input.Count}   •   {a.Name}   /   {s}"),token));done++;log.Add(L.T("Tamamlandı   ","Completed   ")+a.Name);}
 catch(OperationCanceledException){throw;}catch(Exception ex){failed++;log.Add(a.Name+"   /   "+ex.GetBaseException().Message);}}
 File.WriteAllLines(P.Combine(output,"Sonuc.txt"),log,Encoding.UTF8);
 status.Text=L.T($"{done} tamamlandı   •   {failed} hata   /   ",$"{done} completed   •   {failed} errors   /   ")+output;Process.Start("explorer.exe","\""+output+"\"");}
 catch(OperationCanceledException){status.Text=L.T("Durduruldu. Tamamlanan kayıtlar saklandı.","Stopped. Completed files were kept.");}catch(Exception e){status.Text=e.Message;}
 finally{gate.Release();cancel.Visibility=Visibility.Collapsed;cts.Dispose();cts=null;Lock(false);}}
}





























