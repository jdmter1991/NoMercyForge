using System.Text.Json;
using System.Text.Json.Nodes;

namespace Forge.Core;

public sealed record PacTarget(string name,string person,string id,string types) {
    public override string ToString()=>name+(types=="New"?"   + New":"   ·   "+id+"   "+types);
}
public sealed record PacListing(string title,string url,string access,string person){
    public override string ToString()=>title+"   ·   "+access;
}
public sealed record PacIndex(PacTarget[] people,PacListing[] items);
public static class PacImport {
 public static PacIndex Index {get;}=ReadIndex();
 static PacIndex ReadIndex(){
  using var stream=typeof(PacImport).Assembly.GetManifestResourceStream("Forge.PacCatalog.json")!;
  return JsonSerializer.Deserialize<PacIndex>(stream)!;
 }
 public static Package Build(PacTarget t,string[] paths){
  if(paths.Length is <1 or >4)throw new InvalidDataException("Choose 1–4 model PACs.");
  bool add=t.types=="New", shared=!add && SharedSlots.Host(t.person)!=null;
  string id=add?"mod_"+t.person:shared?"forge_type_"+t.person:t.id;
  if(!Index.people.Contains(t))throw new InvalidDataException("Unknown roster target.");
  int height=t.person switch{"funaki"=>9,"jerry_lawler"=>37,"pat_patterson"=>37,"gerald_brisco"=>37,_=>Unm.StockHeightCode(t.id)!.Value};
  var files=new Dictionary<string,byte[]>();
  var models=new List<string>();
  float? body=null;
  var taken=new HashSet<string>();
  foreach(var path in paths){
   var info=new FileInfo(path);
   if(!info.Exists||info.Length is <64 or >8388608||!info.Extension.Equals(".pac",StringComparison.OrdinalIgnoreCase))
    throw new InvalidDataException("Use one extracted wrestler PAC per outfit (up to 8 MB).");
   var root=Path.Combine(Path.GetTempPath(),"ForgePAC-"+Guid.NewGuid().ToString("N"));
   Directory.CreateDirectory(root);
   var local=Path.Combine(root,"0000.pac");
   try{
    File.Copy(path,local);
    var c=new Catalog(local);
    var e=c.Entries.Single();
    if(e.Kind!="Export"||e.Variant=="Stage")throw new InvalidDataException("Expected a single nested wrestler PAC.");
    var asset=c.Decode(e,looseBody:true);
    var fit=Unm.Measure(asset.Scene);
    var scene=asset.Scene;
    float crown=scene.Vertices.Max(v=>v.Position.Y)-scene.Joints.First(j=>j.Name=="root").Bind.Translation.Y;
    float ratio=Math.Clamp((fit.PelvisToSole+crown)/fit.PelvisToSole,1.98f,2.1f);
    float inches=height<36?60+height:t.person=="paul_bearer"?70:height==39?66:65;
    body??=inches*2.34f/ratio;
    var size=new BodySize(4096, (int)Math.Round(inches*2.54),height,!add,body.Value,87f*Unm.NativeScale(height));
    string model="pac_"+models.Count.ToString("0000")+".w13w";
    var bytes=size.Encode(asset);
    if(!taken.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))))throw new InvalidDataException("Duplicate outfit. Select different PAC files.");
    files.Add(model,bytes);models.Add(model);
    if(models.Count==1){
     var portrait=Portraits.Render(asset,512);
     files["photo.bin"]=Unm.Portrait(portrait);
     files["photo.png"]=Png.Encode(portrait);
    }
   } catch(Exception ex){throw new InvalidDataException(info.Name+" — "+ex.Message,ex);}
   finally{File.Delete(local);Directory.Delete(root);}
  }
  var meta=JsonNode.Parse(Unm.Metadata("incoming_"+t.person,t.name,t.name.Split(' ')[^1],t.id,models.ToArray()))!.AsObject();
  meta["id"]=id;meta.Remove("group");meta.Remove("source");
  if(shared||add){
   meta["height"]=height;
   if(t.person=="funaki")meta["weight"]=94;
   if(t.id is "terri" or "ivory" or "mae_young"){meta["class"]="woman";meta["weight"]=500;}
   if(!add && t.id is ("jim_ross" or "earl_hebner"))meta["weight"]=501;
   if(t.person=="earl_hebner")meta["class"]="referee";
   if(t.person is "jim_ross" or "jerry_lawler" or "michael_cole" or "howard_finkel")meta["class"]="announcer";
  }else{
   meta["replaces"]=id;
   foreach(var key in new[]{"class","nick","name","short_name","keep_relations"})meta.Remove(key);
  }
  files["wrestler.json"]=JsonSerializer.SerializeToUtf8Bytes(meta);
  return new Package(id,t.id,add||shared?null:t.id,files);
 }
 public static string Export(IEnumerable<Package> items,string path,bool game,CancellationToken cancel=default){
  if(game && CopyExport.Protocol(path)!=2)throw new InvalidDataException("Select the HD folders v2 game installation.");
  using var output=game?CopyExport.ForGame(path):new CopyExport(path);
  foreach(var p in items)output.Add(p,cancel);
  return output.Commit(cancel,integrated:true);
 }
}
