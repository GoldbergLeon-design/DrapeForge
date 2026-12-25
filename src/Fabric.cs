using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Xml.Linq;
using TpacTool.Lib;

// Resolve the cloth profile against the target installation, not the source mod.
sealed class Fabric {
    static readonly Guid Cook = new("b97e0f10-df49-4666-8f1d-ada6630d4b4e");
    readonly Dictionary<string,string> profiles=new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<Guid,string> expected=new();
    readonly List<string> changes=new();

    public Fabric(string module){
        var native=Path.Combine(Path.GetDirectoryName(module),"Native","ModuleData","cloth_bodies.xml");
        if(File.Exists(native))Read(native);
        var local=Path.Combine(module,"ModuleData","cloth_bodies.xml");
        if(File.Exists(local))Read(local);
    }
    void Read(string file){
        foreach(var node in XDocument.Load(file).Descendants("body")){
            string name=(string)node.Attribute("name");
            if(!string.IsNullOrWhiteSpace(name))profiles[name]=name;
        }
    }
    static bool Active(Metamesh m)=>m.Meshes.Any(p=>p.Flags.Contains("uses_cloth_simulation"));
    static bool Ready(Metamesh m)=>m!=null&&m.TypelessDataSegments.Any(x=>x.TypeGuid==Cook);
    static bool Twin(Metamesh a,Metamesh b){
        if(a.Meshes.Count!=b.Meshes.Count||a.Meshes.Count==0)return false;
        foreach(var pair in a.Meshes.Zip(b.Meshes)){
            var x=pair.First;var y=pair.Second;
            if(x.Lod!=y.Lod||x.Material.Guid!=y.Material.Guid||x.SecondMaterial.Guid!=y.SecondMaterial.Guid||
               x.FaceCount!=y.FaceCount||x.PositionCount!=y.PositionCount)return false;
            if(x.Lod!=0)continue;
            var u=x.VertexStream.Data;var v=y.VertexStream.Data;
            if(!u.Positions.SequenceEqual(v.Positions)||!u.Indices.SequenceEqual(v.Indices)||
               !u.Uv1.SequenceEqual(v.Uv1)||!u.Uv2.SequenceEqual(v.Uv2))return false;
        }
        return a.Meshes.Any(x=>x.Lod==0);
    }
    public static Metamesh Resolve(Pack pack,Metamesh mesh,CancellationToken token){
        if(!Active(mesh)||mesh.ClothMetamesh==Guid.Empty||pack.sources.NativeCloth(mesh.ClothMetamesh))return mesh;
        var sim=pack.sources.Find<Metamesh>(pack,mesh.ClothMetamesh,token);
        if(sim==null||Ready(sim))return mesh;
        // Use a complete authored variant including its own weights, colors and mapping.
        // Never splice an unrelated collision mesh into the selected model.
        foreach(var candidate in pack.items.OfType<Metamesh>().OrderBy(m=>m.Name,StringComparer.Ordinal)){
            token.ThrowIfCancellationRequested();
            if(candidate==mesh||candidate.ClothMetamesh==Guid.Empty||candidate.ClothMetamesh==mesh.ClothMetamesh||
               !Active(candidate)||!Twin(mesh,candidate))continue;
            if(Ready(pack.sources.Find<Metamesh>(pack,candidate.ClothMetamesh,token)))return candidate;
        }
        throw new InvalidDataException(L.T("Kumaş fizik verisi ve uyumlu alternatif bulunamadı. Model atlandı. ","No cloth cook data or matching variant. Model skipped. ")+mesh.Name);
    }
    public string Select(Metamesh m){
        string name=m.UnknownString??"";
        if(!Active(m)||name.Length==0||profiles.Count==0)return name;
        if(profiles.TryGetValue(name,out var exact))return exact;
        string match=profiles.Keys.Where(k=>k.Length>4&&(name.StartsWith(k,StringComparison.OrdinalIgnoreCase)||name.EndsWith(k,StringComparison.OrdinalIgnoreCase)))
            .OrderByDescending(k=>k.Length).FirstOrDefault();
        if(match==null)match=Catalog.Guess(m.Name) switch{
            1=>"legs_with_body", 3=>"cape_body_02",6=>"horse_body",_=>null
        };
        if(match!=null&&profiles.TryGetValue(match,out var known))return known;
        throw new InvalidDataException(L.T("Çarpışma profili çözülemedi • ","Unknown collision profile • ")+name);
    }
    public byte[] Update(Metamesh mesh,byte[] meta){
        var value=Select(mesh);
        if(value==(mesh.UnknownString??""))return meta;
        var from=Encoding.UTF8.GetBytes(mesh.UnknownString);
        int pos=meta.AsSpan().IndexOf(from);
        if(pos<4||BitConverter.ToInt32(meta,pos-4)!=from.Length)
            throw new InvalidDataException(L.T("Kumaş profili doğrulanamadı.","Cannot verify cloth profile."));
        var to=Encoding.UTF8.GetBytes(value);
        using var output=new MemoryStream();using var writer=new BinaryWriter(output);
        writer.Write(meta,0,pos-4);writer.Write(to.Length);writer.Write(to);writer.Write(meta.AsSpan(pos+from.Length));
        expected.Add(mesh.Guid,value);changes.Add(mesh.UnknownString+" → "+value);
        return output.ToArray();
    }
    public void Verify(Metamesh before,Metamesh after){
        if(after.UnknownString!=expected.GetValueOrDefault(before.Guid,before.UnknownString)||
           !before.Meshes.Zip(after.Meshes).All(z=>z.First.VertexStream.Data.Colors1.SequenceEqual(z.Second.VertexStream.Data.Colors1)))
            throw new InvalidDataException(L.T("Kumaş profili veya hareket sınırları değişti.","Unexpected cloth profile or vertex color change."));
    }
    public string Report(Metamesh requested,Metamesh selected){
        if(selected!=requested)changes.Add(L.T("Uyumlu fizik sürümü • ","Matched physics variant • ")+selected.Name);
        return changes.Count==0?"":string.Join("\n",changes)+"\n";
    }
}
