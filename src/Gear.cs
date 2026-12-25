using System.Linq;
using System.Text.RegularExpressions;
using TpacTool.Lib;
static class Gear {
 static readonly Regex horse=new(@"horse|harness|barding|caparison|saddle|chamfron|chanfron|peytral|crupper|at_zirh|at_zırh|mount_armor|camel_armor");
 static readonly Regex shield=new(@"shield|buckler|pavise|kalkan|scutum|aspis");
 static readonly Regex weapon=new(@"sword|blade|_guard\b|pommel|handle|grip|scabbard|dagger|knife|sabre|saber|mace|hammer|spear|pike|lance|halberd|polearm|glaive|javelin|quiver|arrow|crossbow|longbow|shortbow|falchion|rapier|waraxe|battleaxe|kilic|kılıç|balta|mizrak|mızrak|(?:^|[^a-z])(?:bow|axe|bolt|staff|haft|hilt|shaft|yay|ok|topuz|weapon|guard|club|dart|sling)(?:[^a-z]|$)");
 public static int Kind(Metamesh model){
 string name=(model.Name??"").ToLowerInvariant();
 return shield.IsMatch(name)?6:horse.IsMatch(name)?7:weapon.IsMatch(name)?5:0;
 }
 public static string Info(Metamesh model){
 var label=Kind(model) switch{5=>L.T("Silah / parça","Weapon / part"),6=>L.T("Kalkan","Shield"),7=>L.T("At ekipmanı","Horse equipment"),_=>"Model"};
 int count=model.Meshes.Count(x=>x.SkinDataSize>0);
 return label+"   •   "+(count==0?L.T("Sabit model","Static model"):count==model.Meshes.Count?L.T("Orijinal kemik ağırlıkları korunur","Original bone weights retained"):L.T("Sabit ve iskeletli parçalar korunur","Static and skinned parts retained"));
 }
}



