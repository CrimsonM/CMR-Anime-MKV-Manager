using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
namespace CMR {
public static partial class Engine {
 static readonly string[] ThumbExtensions={".png",".jpg",".jpeg",".webp"};
 static string[] Images(string mkv){
  return ThumbExtensions.Select(ext=>Path.ChangeExtension(mkv,ext)).Where(Occupied).ToArray();
 }
 public static Job ThumbnailPlan(string path,bool restore,bool others){
  var j=new Job{FileName=path,State="Skipped",Stamp=Stamp(path),Kind=restore?"return-image":"remove-image"};
  var folder=Store(path);
  if(Directory.Exists(folder)&&Link(folder)){j.Notes.Add("Backup folder is a link.");return j;}
  var images=Images(path);
  if(restore){
   if(images.Length>0){j.Notes.Add("An episode image already exists. Nothing will be overwritten.");return j;}
   if(!Directory.Exists(folder)){j.State="Unchanged";return j;}
   foreach(string saved in Directory.GetFiles(folder,Prefix(path)+"*.removed").OrderByDescending(x=>x)){
    var m=Regex.Match(Path.GetFileName(saved),@"^[a-f0-9]{16}-[0-9]{18}-([a-f0-9]{64})(\.(?:png|jpg|jpeg|webp))\.removed$");
    if(!m.Success)continue;
    Ensure(!Link(saved)&&Hash(saved)==m.Groups[1].Value,"Thumbnail backup changed. Restore blocked.");
    j.Restore=saved;j.Expected=m.Groups[1].Value;
    j.ThumbPath=Path.ChangeExtension(path,m.Groups[2].Value);
    j.State="Restore";j.Changes.Add("Restore thumbnail → "+Path.GetFileName(j.ThumbPath));
    j.Size=new FileInfo(saved).Length;return j;
   }
   j.State="Unchanged";return j;
  }
  if(images.Length==0){j.State="Unchanged";return j;}
  if(images.Length>1){j.Notes.Add("Multiple matching images. Nothing will move.");return j;}
  var image=images[0];
  if(!File.Exists(image)||Link(image)){j.Notes.Add("Links and folders are protected.");return j;}
  bool logo=SameLogo(image);
  if(!logo&&!others){j.Notes.Add("Kept non-CMR image: "+Path.GetFileName(image));return j;}
  if(!logo){
   var stem=Path.GetFileNameWithoutExtension(path);
   if(Has(stem,@"^(poster|fanart|background|folder|cover|banner|logo|clearlogo|thumb|landscape|show|season[0-9_-]*)$")){
    j.Notes.Add("Protected library artwork name.");return j;
   }
   j.Notes.Add("Other episode art. Check the filename before selecting.");
  }
  j.ThumbPath=image;j.Expected=Hash(image);j.ImageSignature=Stamp(image);
  j.Size=new FileInfo(image).Length;j.State="Ready";
  j.Changes.Add("Move to .CMR-Backups → "+Path.GetFileName(image));
  return j;
 }
 static void MoveThumbnail(Job j){
  var folder=Store(j.FileName);var image=j.ThumbPath;
  Ensure(ThumbExtensions.Any(ext=>Path.ChangeExtension(j.FileName,ext)==image),"Unexpected image path.");
  if(j.Kind=="return-image"){
   Ensure(j.State=="Restore"&&Path.GetDirectoryName(j.Restore)==folder&&!Link(j.Restore)&&Hash(j.Restore)==j.Expected,"Backup changed since preview.");
   Ensure(Images(j.FileName).Length==0,"An episode image already exists.");
   File.Move(j.Restore,image);j.State="Restored";j.Result="Restored "+image;
  }else{
   Ensure(j.State=="Ready"&&Images(j.FileName).Length==1&&!Link(image)&&Stamp(image)==j.ImageSignature&&Hash(image)==j.Expected,"Image changed since preview. Scan again.");
   string dest=Path.Combine(folder,Prefix(j.FileName)+DateTime.UtcNow.Ticks+"-"+j.Expected+Path.GetExtension(image)+".removed");
   File.Move(image,dest);j.State="Removed";j.Result="Moved "+Path.GetFileName(image)+" to "+dest;
  }
 }
}
}
