using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Security.Cryptography;
namespace CMR {
public static partial class Engine {
 public static byte[] Artwork(string path){
  if(string.IsNullOrWhiteSpace(path))return Logo;
  var f=new FileInfo(path);
  Ensure(f.Exists&&f.Length>0&&f.Length<=32*1024*1024,"Choose a PNG or JPEG up to 32 MiB.");
  return AsPng(File.ReadAllBytes(path));
 }
 public static byte[] AsPng(byte[] bytes){
  using(var input=new MemoryStream(bytes))
  using(var img=Image.FromStream(input,false,true)){
   Ensure((long)img.Width*img.Height<=32000000,"Choose an image up to 32 megapixels.");
   if(img.RawFormat.Guid==ImageFormat.Png.Guid)return bytes;
   Ensure(img.RawFormat.Guid==ImageFormat.Jpeg.Guid,"Only PNG and JPEG are supported.");
   using(var output=new MemoryStream()){
    img.Save(output,ImageFormat.Png);
    Ensure(output.Length<=64*1024*1024,"Converted image too large.");return output.ToArray();
   }
  }
 }
 static string Digest(byte[] bytes){using(var h=SHA256.Create())return Hex(h.ComputeHash(bytes));}
 static string ExtractDigest(string path,string id){
  string exe=Path.Combine(Path.GetDirectoryName(merge),Path.DirectorySeparatorChar=='/'?"mkvextract":"mkvextract.exe");
  Ensure(File.Exists(exe),"mkvextract is required to verify the selected cover.");
  string tmp=Path.Combine(Path.GetTempPath(),"cmr-"+Guid.NewGuid().ToString("N")+".png");
  try{Run(exe,path,"attachments",id+":"+tmp);return Hash(tmp);}
  finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 static void PlanCoverRemoval(Job j){
  if(!j.HasCover)return;
  if(j.CoverCount!=1||j.CoverId==""||j.CoverSize!=j.Art.Length.ToString()||ExtractDigest(j.FileName,j.CoverId)!=Digest(j.Art)){
   j.Notes.Add("Kept existing artwork. Select the matching image to remove it.");return;
  }
  j.RemoveId=j.CoverId;
  j.Args.AddRange(new[]{"--delete-attachment",j.RemoveId});
  j.Changes.Add("Remove verified embedded cover.png • "+j.ArtLabel);
 }
}
}
