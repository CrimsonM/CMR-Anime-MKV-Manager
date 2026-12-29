using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Collections.Generic;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace CMR {
public static partial class Engine {
 static readonly byte[] Logo=GetLogo();
 static byte[] GetLogo(){
  using(var src=typeof(Engine).Assembly.GetManifestResourceStream("CMR.png"))
  using(var dst=new MemoryStream()){src.CopyTo(dst);return dst.ToArray();}
 }
 static string LogoHash(){using(var h=SHA256.Create())return Hex(h.ComputeHash(Logo));}
 static string Picture(string movie){return Path.ChangeExtension(movie,".png");}
 static bool SameLogo(string image){
  return File.Exists(image)&&!Link(image)&&new FileInfo(image).Length==Logo.Length&&Hash(image)==LogoHash();
 }
 static string FindPicture(string movie){
  foreach(var ext in new[]{".png",".jpg",".jpeg",".webp",".tbn",".bmp",".gif",".avif",".tiff"}){
   string path=Path.ChangeExtension(movie,ext);
   if(Occupied(path))return path;
  }
  return null;
 }
 static void ReadArtwork(Job j,D raw){
  if(!raw.ContainsKey("attachments"))return;
  foreach(D item in (System.Collections.IEnumerable)raw["attachments"]){
   string name=Get(item,"file_name"),mime=Get(item,"content_type"),size=Get(item,"size");
   j.Attachments.Add(name+"|"+mime+"|"+size);
   if(Has(name,@"(^|[/\\])((small_)?cover(_land)?|folder|poster|front)\.(jpg|jpeg|png|webp)$")||Has(Get(item,"description"),@"^CMR Home Video")){
    j.HasCover=true;j.CoverCount++;
    if(name=="cover.png"&&mime=="image/png"){j.CoverId=Get(item,"id");j.CoverSize=size;}
    if(name=="cover.png"&&mime=="image/png"&&size==Logo.Length.ToString()&&Get(item,"description")=="CMR Home Video")j.HasLogo=true;
   }
  }
 }
 static void PlanArt(Job j,Options o){
  if(!o.Embed&&!o.RemoveCover&&!o.Plex)return;
  j.Art=o.Prepared??Artwork(o.ArtFile);j.ArtLabel=j.Art==Logo?"CMR Home Video":Path.GetFileName(o.ArtFile);
  if(o.RemoveCover)PlanCoverRemoval(j);
  else if(o.Embed){
   if(!j.HasCover){j.Embed=true;j.Changes.Add("Embed cover.png • "+j.ArtLabel+"");}
   else if(!j.HasLogo)j.Notes.Add("Existing MKV cover preserved.");
  }
  if(o.Plex){
   string dest=j.Destination!=""?j.Destination:j.FileName;
   string picture=FindPicture(dest);
   if(picture==null){
    j.Plex=true;
    j.Changes.Add("Create Plex image → "+Path.GetFileName(Picture(dest)));
   }else if(!File.Exists(picture)||Link(picture)||Hash(picture)!=Digest(j.Art))j.Notes.Add("Existing episode image preserved: "+Path.GetFileName(picture));
  }
 }
 static void CheckAttachments(Job old,Job edited){
  var expected=new List<string>(old.Attachments);
  if(old.RemoveId!="")Ensure(expected.Remove("cover.png|image/png|"+old.CoverSize)&&!edited.HasCover,"Cover removal failed.");
  if(old.Embed){
   expected.Add("cover.png|image/png|"+old.Art.Length);
   Ensure(edited.HasCover&&edited.CoverId!="","Could not verify the embedded cover.");
  }
  Ensure(expected.OrderBy(x=>x).SequenceEqual(edited.Attachments.OrderBy(x=>x)),"Unexpected attachment change.");
 }
 static void WriteLogo(string path,byte[] bytes){
  using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.Write))output.Write(bytes,0,bytes.Length);
 }
 static void MakePlex(string movie,string tmp,byte[] bytes){
  Ensure(FindPicture(movie)==null,"Episode artwork was added since preview. Scan again.");
  WriteLogo(tmp,bytes);Ensure(Hash(tmp)==Digest(bytes),"Logo copy could not be verified.");
  File.Move(tmp,Picture(movie));
 }
 static string Sign(string image){
  return Hash(image)+"|"+File.GetLastWriteTimeUtc(image).Ticks;
 }
 static bool IsOurs(string path,string signature){
  return File.Exists(path)&&!Link(path)&&Sign(path)==signature;
 }
 static void PlanRemoval(Job j,string signature){
  if(IsOurs(Picture(j.FileName),signature)){
   j.ImageSignature=signature;
   j.Changes.Add("Move the generated Plex PNG to the backup folder.");
  }else j.Notes.Add("Plex image missing or changed. It will be left alone.");
 }
 static void RetirePicture(Job j,string movie){
  if(j.ImageSignature=="")return;
  var image=Picture(movie);
  if(IsOurs(image,j.ImageSignature))
   File.Move(image,Path.Combine(Store(movie),Guid.NewGuid().ToString("N")+".png.saved"));
  else j.Result+=" Plex image changed and was kept.";
 }
 static void OnlyPlex(Job j,string path,string tmp){
  string marker=Path.Combine(Store(path),Prefix(path)+DateTime.UtcNow.Ticks+".art");
  MakePlex(path,tmp,j.ExternalArt??j.Art);var signed=Sign(Picture(path));
  try{
   using(var f=new FileStream(marker,FileMode.CreateNew,FileAccess.Write))
   using(var w=new StreamWriter(f)){
    w.WriteLine(Path.GetFileName(path));w.WriteLine(Sign(Picture(path)));w.WriteLine(j.Stamp);
   }
  }catch{
   if(IsOurs(Picture(path),signed))File.Move(Picture(path),tmp);
   throw;
  }
  j.State="Updated";j.Result="Created "+Picture(path)+". MKV unchanged.";
 }
}
}
