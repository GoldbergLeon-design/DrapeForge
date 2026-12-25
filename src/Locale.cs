using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

static class L {
 static string FileName=>Path.Combine(Path.GetDirectoryName(Target.Saved),"language.txt");
 static bool Read(){try{if(File.Exists(FileName))return File.ReadAllText(FileName)=="en";}catch{}return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName!="tr";}
 public static bool En=Read();
 public static string T(string tr,string en)=>En?en:tr;
 public static void Toggle(){Directory.CreateDirectory(Path.GetDirectoryName(FileName));File.WriteAllText(FileName,En?"tr":"en");En=!En;}
}
partial class Studio {
 Button language;
 TextBlock xmlHint;
 static void FramePanel(FrameworkElement panel){
 var parent=(Panel)panel.Parent;int col=Grid.GetColumn(panel);parent.Children.Remove(panel);
 var edge=new Border{Background=card,BorderBrush=C("2C3544"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(13),Margin=panel.Margin,Padding=new Thickness(3)};
 panel.Margin=new Thickness(0);edge.Child=panel;Grid.SetColumn(edge,col);parent.Children.Add(edge);
 }
 void SwitchLanguage(){
 if(loading)return;
 L.Toggle();
 var next=new Studio{WindowStartupLocation=WindowStartupLocation.Manual,Left=Left,Top=Top,Width=ActualWidth,Height=ActualHeight,WindowState=WindowState};
 if(targets.SelectedItem is Target mod)next.RefreshMods(Path.GetDirectoryName(mod.Folder),mod.Folder);
 if(pack!=null){
 next.query.Text=query.Text;next.kind.SelectedIndex=kind.SelectedIndex;next.pack=pack;next.Summary();next.Filter();
 var selected=list.SelectedItems.Cast<AssetItem>().Where(a=>next.list.Items.Contains(a)).ToList();
 if(selected.Count>0){next.list.UnselectAll();foreach(var a in selected)next.list.SelectedItems.Add(a);next.list.ScrollIntoView(selected[0]);}
 }
 next.last=last;next.folder.IsEnabled=folder.IsEnabled;
 ticket++;Application.Current.MainWindow=next;next.Show();Close();
 }
 void Summary(){summary.Text=L.En?$"{pack.paths.Length} packages   •   {pack.items.OfType<Metamesh>().Count()} models   •   {pack.items.OfType<Texture>().Count()} textures":$"{pack.paths.Length} paket   •   {pack.items.OfType<Metamesh>().Count()} model   •   {pack.items.OfType<Texture>().Count()} doku";int skipped=pack.packages.Sum(p=>p.Unsupported);if(skipped>0)summary.Text+=L.T($" • {skipped} desteklenmeyen kayıt",$" • {skipped} unsupported entries");summary.ToolTip=string.Join("\n",pack.paths);}
}


