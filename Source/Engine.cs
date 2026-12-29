using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using System.Globalization;
using System.Threading.Tasks;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace CMR {
public class Options {
 public bool Format=false,CheckGaps=false,Duplicates=false,RemoveCover=false;
 public int Season=1;
 public string ArtFile="";
 [System.Web.Script.Serialization.ScriptIgnore] public byte[] Prepared;
 public bool Recursive=true, Languages=true, AudioNames=false, SubNames=false, SubDefault=true, Forced=false, Strip=false, Brand=false, Rename=false, Embed=false, Plex=false, Dark=true;
 public string Audio="eng", Group="Judas", Tools="";
}
public class Track {
 public Track Copy(){return (Track)MemberwiseClone();}
 public string Key,Type,Name,Lang,Ietf,Codec,Dim,Uid,Role="",Code="",Rate="",Flags="";
 public bool Default,Forced,Extra,Enabled;
 public int Channels;
 public string Show { get { return Key+"   "+(Name==""?"(untitled)":Name)+"   |   "+Lang+" / "+(Ietf==""?"-":Ietf)+"   |   "+Codec+(Channels>0?" "+Channels+"ch":"")+" "+Dim+Rate+(Default?"   [default]":"")+(Forced?"   [forced]":"")+(Extra?"   [commentary / alternate]":"")+(!Enabled?"   [disabled]":""); } }
 public string Finger {get{return string.Join("|",Key,Uid,Name,Lang,Ietf,Codec,Dim,Channels.ToString(),Default.ToString(),Forced.ToString(),Enabled.ToString(),Flags);}}
}
public class Job {
 public string PosterPath="",StillPath="",TmdbLabel="";
 public bool MovieArt;
 public int TmdbId;
 public List<D> Catalogue;
 public byte[] ExternalArt;
 public string Series="",SeriesKey="",Serial="",Original="",Digest="",CoverId="",CoverSize="",RemoveId="",ArtLabel="";
 public int Season,Episode,CoverCount;
 public byte[] Art;
 public List<string> Report=new List<string>();
 public string Destination="",FileName,State="Ready",OldTitle="",Title="",Stamp="",Layout="",Restore="",Expected="",Before="",Result="",Video="",Kind="";
 public long Size;
 public bool Embed,Plex,HasCover,HasLogo,SideOnly;
 public string ThumbPath="",ImageSignature="";
 public List<string> Attachments=new List<string>();
 public List<string> Notes=new List<string>(),Changes=new List<string>(),Args=new List<string>();
 public List<Track> Tracks=new List<Track>(),Target=new List<Track>();
 public bool Actionable {get{return State=="Ready"||State=="Restore";}}
 public string Info {get{return string.Join(Environment.NewLine,new[]{FileName,Result}.Concat(Notes).Concat(Changes).Concat(new[]{"",Tracks.Count==0?"":"Scanned tracks   /   "+OldTitle}).Concat(Tracks.Select(t=>t.Show)).Where(s=>s.Length>0));}}
}
public static partial class Engine {
 public const string Back=".CMR-Backups";
 static string merge,edit;
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=67108864};}
 public static void Tools(string root) {
  var dirs=string.IsNullOrWhiteSpace(root)?new[]{Environment.GetEnvironmentVariable("ProgramW6432"),Environment.GetEnvironmentVariable("ProgramFiles"),Environment.GetEnvironmentVariable("ProgramFiles(x86)"),Environment.GetEnvironmentVariable("LOCALAPPDATA")}.Where(x=>!string.IsNullOrEmpty(x)).Select(x=>Path.Combine(x,"MKVToolNix")):new[]{root.Trim().Trim(new char[] { '"' })}.AsEnumerable();
  foreach(var d in dirs){
   string ext=Path.DirectorySeparatorChar=='/'?"":".exe";
   var a=Path.Combine(d,"mkvmerge"+ext); var b=Path.Combine(d,"mkvpropedit"+ext);
   if(File.Exists(a)&&File.Exists(b)){merge=Path.GetFullPath(a);edit=Path.GetFullPath(b);return;}
  }
  throw new Exception("Select your MKVToolNix folder under Tools. It must contain mkvmerge.exe and mkvpropedit.exe.");
 }
 static string Quote(string s){
  var b=new StringBuilder("\"");int n=0;
  foreach(char c in s){if(c=='\\'){n++;continue;}b.Append('\\',c=='"'?2*n+1:n);b.Append(c);n=0;}
  return b.Append('\\',2*n).Append('"').ToString();
 }
 static string Run(string exe, params string[] args){
  var si=new ProcessStartInfo(exe,string.Join(" ",args.Select(Quote))){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8,WorkingDirectory=Path.GetDirectoryName(exe)};
  using(var p=Process.Start(si)){
   var e=p.StandardError.ReadToEndAsync();var o=p.StandardOutput.ReadToEndAsync();
   if(!p.WaitForExit(180000)){p.Kill();throw new Exception("MKVToolNix timed out");}
   var s=o.Result.TrimStart(new char[] { '\uFEFF' });
   if(p.ExitCode!=0) throw new Exception(Path.GetFileName(exe)+" warning or error: "+(e.Result+" "+s).Trim().SubstringSafe(800));
   return s;
  }
 }
 static string SubstringSafe(this string s,int n){return s.Substring(0,Math.Min(n,s.Length));}
 static string Get(D d,string k,string fallback=""){object v;return d.TryGetValue(k,out v)&&v!=null?Convert.ToString(v,CultureInfo.InvariantCulture):fallback;}
 static bool Flag(D d,string k,bool f=false){return Get(d,k,f?"True":"False")=="True";}
 static bool Has(string s,string pattern){return Regex.IsMatch(s,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);}
 public static Job Read(string path){
  var f=new FileInfo(path);var j=new Job{Original=path,FileName=path,Size=f.Length,Stamp=Stamp(path)};
  D raw=Json().Deserialize<D>(Run(merge,"-J",path));
  ReadArtwork(j,raw);
  var c=(D)((D)raw["container"])["properties"];j.Title=j.OldTitle=Get(c,"title");Describe(j,raw,c);
  foreach(D row in (System.Collections.IEnumerable)raw["tracks"]){
   var p=(D)row["properties"];var t=new Track();
   t.Type=Get(row,"type");if(!new[]{"video","audio","subtitles"}.Contains(t.Type)) continue;
   t.Key=t.Type.Substring(0,1)+(1+j.Tracks.Count(a=>a.Type==t.Type));
   t.Name=Get(p,"track_name"); t.Lang=Get(p,"language","eng");t.Ietf=Get(p,"language_ietf"); t.Default=Flag(p,"default_track",true); t.Forced=Flag(p,"forced_track");t.Enabled=Flag(p,"enabled_track",true);
   t.Uid=Get(p,"uid"); t.Codec=Get(p,"codec_id").SubstringSafe(40);if(t.Codec.Length>2)t.Codec=t.Codec.Substring(2);
   t.Dim=Get(p,"pixel_dimensions");t.Channels=int.Parse(Get(p,"audio_channels","0"));
   t.Flags=Get(p,"flag_commentary")+Get(p,"flag_hearing_impaired")+Get(p,"flag_visual_impaired");
   t.Extra=Flag(p,"flag_commentary")||Flag(p,"flag_visual_impaired")||Has(t.Name,@"\b(commentary|descriptive|described|description|director|isolated|karaoke|music only|audio desc|cast talk|alternate)\b");
   if(t.Type=="audio"){
    double b;t.Rate=double.TryParse(Get(p,"tag_bps"),out b)&&b>0?"   "+(b/1000).ToString("0.0",CultureInfo.InvariantCulture)+" kbps":"   bitrate unknown";
    if(t.Extra)j.Notes.Add(t.Key+" commentary or alternate audio excluded from language selection.");
   }
   if(t.Type=="video")j.Video=t.Dim+" "+t.Codec;
   TrackDetails(j,t,p);j.Tracks.Add(t);
  }
  return j;
 }
 static string Fix(string s){return Regex.Replace(Regex.Replace(s,@"(?i)\b(englsih|engish|enlgish|engilsh|englsh|englishh)\b","English"),@"(?i)\b(japnese|japaneese|japenese|japanse|japansese)\b","Japanese");}
 static string Identify(Track t){
  var n=Fix(t.Name);
  bool en=Has(n,@"\b(english|eng|en)\b"),ja=Has(n,@"\b(japanese|jpn|ja|jap)\b");
  if(en&&ja)return "";
  if(en||ja)return en?"eng":"jpn";
  if(Has(n,@"\b(french|german|spanish|italian|russian|portuguese|chinese|mandarin|cantonese|korean|hindi|thai|arabic|polish|dutch|turkish)\b"))return "other";
  string l=t.Ietf.ToLowerInvariant().Split(new char[] { '-' })[0];
  if(l!="")return l=="ja"?"jpn":l=="en"?"eng":l;
  return t.Lang;
 }
 static string Clean(string s,Options o){
  if(!o.Strip||string.IsNullOrWhiteSpace(o.Group))return s;
  return Regex.Replace(s,@"(?i)^\s*\["+Regex.Escape(o.Group.Trim().Trim(new char[] { '[', ']' }))+@"\]\s*","").TrimEnd();
 }
 static string SubRole(Track t){
  if(t.Extra||t.Code!="eng")return "";
  bool signs=Has(t.Name,@"\b(signs?|songs?|forced|only signs|foreign parts)\b"),full=Has(t.Name,@"\b(full|dialogue|dialog|sdh)\b");
  return signs==full?"":signs?"Signs & Songs":"Full";
 }
 static string LangName(string s){return s=="eng"?"English":"Japanese";}
 static void Change(Job j,string key,string prop,string old,string value){
  if(old==value)return;
  j.Changes.Add(key+"   "+prop+"     "+(old==""?"(empty)":old)+"  →  "+(value==""?"(empty)":value));
  j.Args.AddRange(new[]{"--edit",key=="info"?"info":"track:"+key});
  if(value=="")j.Args.AddRange(new[]{"--delete",prop});else j.Args.AddRange(new[]{"--set",prop+"="+value});
 }
 static string Bit(bool b){return b?"1":"0";}
 static bool Occupied(string path){return File.Exists(path)||Directory.Exists(path);}
 static bool Tagged(string name){return Has(name,@"\[CMR\]");}
 static bool PlanName(Job j,string name){
  string target=Path.Combine(Path.GetDirectoryName(j.FileName),name);
  if(Occupied(target)){
   j.State="Skipped";j.Notes.Add("Name already taken. No changes made: "+name);return false;
  }
  j.Destination=target;
  j.Changes.Add("Filename → "+name);
  return true;
 }
 public static void Plan(Job j,Options o){
  foreach(var t in j.Tracks){t.Code=Identify(t);if(t.Type=="subtitles")t.Role=SubRole(t);}
  var audio=j.Tracks.Where(t=>t.Type=="audio"&&!t.Extra&&t.Enabled).ToList();
  var subs=j.Tracks.Where(t=>t.Type=="subtitles"&&t.Enabled).ToList();
  if(audio.Any(t=>t.Code=="eng"||t.Code=="jpn")&&audio.Any(t=>!Has(Fix(t.Name),@"\b(english|eng|en|japanese|jpn|ja|jap)\b")&&(t.Code=="eng"||t.Code=="jpn")))j.Notes.Add("Language inferred from tags. Check unnamed or unlabeled tracks.");
  j.Layout=j.Video+" | "+string.Join(",",audio.Select(t=>t.Code+t.Channels+t.Codec).OrderBy(x=>x))+" | "+string.Join(",",subs.Select(t=>t.Code+t.Role+t.Codec).OrderBy(x=>x));
  if(j.Video==""){j.State="Skipped";j.Notes.Add("No video track.");return;}
  if(!PlanFile(j,o))return;
  PlanArt(j,o);
  if(o.Brand||o.Strip){
   j.Title=Clean(j.OldTitle,o);
   if(o.Brand){
    if(j.Title=="")j.Title=Clean(Path.GetFileNameWithoutExtension(j.FileName),o);
    if(!Tagged(j.Title))j.Title="[CMR] "+j.Title;
   }
   Change(j,"info","title",j.OldTitle,j.Title);
  }
  if(o.Audio=="keep"&&!o.Languages&&!o.AudioNames&&!o.SubDefault&&!o.Forced&&!o.SubNames&&!o.Strip){
   if(j.Args.Count==0&&j.Destination==""&&!j.Embed&&!j.Plex)j.State="Unchanged";
   return;
  }
  foreach(string lang in new[]{"eng","jpn"}){
   int n=audio.Count(t=>t.Code==lang);
   if(n!=1)j.Notes.Add((n==0?"Missing or unidentified ":"Multiple ")+LangName(lang)+" audio tracks.");
  }
  if(audio.Any(t=>t.Code==""||t.Code=="und"||Has(t.Name,@"\b(dual|multi)\b"))||audio.Count(t=>t.Code=="eng")!=1||audio.Count(t=>t.Code=="jpn")!=1){
   j.State=j.Args.Count==0&&j.Destination==""&&!j.Embed&&!j.Plex?"Skipped":"Ready";j.Notes.Add("Metadata skipped. Need one clear English and one clear Japanese main track. Check names.");return;
  }
  var selected=o.Audio=="keep"?audio.SingleOrDefaultSafe():audio.First(t=>t.Code==o.Audio);
  var role=selected==null?"":selected.Code=="eng"?"Signs & Songs":selected.Code=="jpn"?"Full":"";
  var choice=subs.Where(t=>role!=""&&t.Role==role).ToList();
  bool choose=choice.Count==1;
  if(o.SubDefault&&!choose)j.Notes.Add("Subtitle defaults unchanged. No unique match for "+(role==""?"current audio":role)+".");
  if(o.Forced&&!subs.Any(t=>t.Role!=""))j.Notes.Add("No recognized English subtitle flags to adjust.");
  foreach(var a in j.Tracks){
   var b=a.Copy();
   j.Target.Add(b);
   if(!a.Enabled)continue;
   b.Name=Clean(a.Name,o);
   if(a.Type=="audio"){
    if(o.Audio!="keep")b.Default=a==selected;
    if(!a.Extra&&(a.Code=="eng"||a.Code=="jpn")){
     if(o.Languages){
      b.Name=Fix(b.Name);b.Lang=a.Code;
      string primary=a.Code=="eng"?"en":"ja";
      b.Ietf=a.Ietf.Split(new char[] { '-' })[0]==primary?a.Ietf:primary;
     }
     if(o.AudioNames)b.Name=LangName(a.Code)+" ("+a.Codec+(a.Channels>0?", "+a.Channels+"ch":"")+")";
    }
   }
   if(a.Type=="subtitles"){
    if(o.SubDefault&&choose)b.Default=a==choice[0];
    if(a.Role!=""){
     if(o.Forced)b.Forced=a.Role=="Signs & Songs";
     if(o.SubNames)b.Name="English ("+a.Role+")";
     if(o.Languages){b.Lang="eng";b.Ietf=a.Ietf.Split(new char[] { '-' })[0]=="en"?a.Ietf:"en";}
    }
   }
   if(a.Lang!=b.Lang||a.Ietf!=b.Ietf){
    j.Changes.Add(a.Key+"   language     "+a.Lang+"/"+a.Ietf+"  →  "+b.Lang+"/"+b.Ietf);
    j.Args.AddRange(new[]{"--edit","track:"+a.Key,"--set","language="+b.Ietf});
   }
   Change(j,a.Key,"name",a.Name,b.Name);
   Change(j,a.Key,"flag-default",Bit(a.Default),Bit(b.Default));
   Change(j,a.Key,"flag-forced",Bit(a.Forced),Bit(b.Forced));
  }
  if(!j.Embed&&!j.Plex&&j.Args.Count==0&&j.Destination=="")j.State="Unchanged";
 }
 static Track SingleOrDefaultSafe(this List<Track> tracks){var d=tracks.Where(t=>t.Default).ToList();return d.Count==1?d[0]:null;}
 public static void Compare(List<Job> jobs){
  foreach(var group in jobs.Where(j=>j.Layout!="").GroupBy(j=>Path.GetDirectoryName(j.FileName))){
   var layouts=group.GroupBy(j=>j.Layout).OrderByDescending(g=>g.Count()).ToList();
   if(layouts.Count<2)continue;
   foreach(var j in group)if(j.Layout!=layouts[0].Key||layouts[0].Count()==layouts[1].Count())j.Notes.Add("Different track layout, codec or resolution in this folder. Review before editing.");
  }
 }
 static string Stamp(string p){var f=new FileInfo(p);return f.Length+"-"+f.LastWriteTimeUtc.Ticks;}
 static string Hex(byte[] b){return BitConverter.ToString(b).Replace("-","").ToLowerInvariant();}
 public static string Hash(string p){using(var h=SHA256.Create())using(var f=File.OpenRead(p))return Hex(h.ComputeHash(f));}
 static string Prefix(string p){using(var h=SHA256.Create())return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(Path.GetFileName(p)))).Substring(0,16)+"-";}
 static string Store(string p){return Path.Combine(Path.GetDirectoryName(p),Back);}
 static bool Link(string p){return (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0;}
 static void Ensure(bool ok,string message){if(!ok)throw new Exception(message);}
 public static Job UndoPlan(string path){
  var j=new Job{FileName=path,State="Skipped",Size=new FileInfo(path).Length,Stamp=Stamp(path)};
  var d=Store(path);
  if(!Directory.Exists(d)||Link(d)){j.Notes.Add("No backup folder.");return j;}
  var paths=Directory.GetFiles(d,Prefix(path)+"*.bak").Concat(Directory.GetFiles(d,Prefix(path)+"*.art")).OrderByDescending(x=>x).ToList();
  if(paths.Count==0){j.Notes.Add("No backup.");return j;}
  string current=null;
  foreach(var b in paths){
   if(b.EndsWith(".art",StringComparison.OrdinalIgnoreCase)){
    if(Link(b)||new FileInfo(b).Length>4096)continue;
    var lines=File.ReadAllLines(b);
    if(lines.Length!=3||lines[0]!=Path.GetFileName(path)||!IsOurs(Picture(path),lines[1]))continue;
    if(lines[2]!=j.Stamp){j.Notes.Add("Episode changed after artwork creation. Review manually.");return j;}
    j.SideOnly=true;j.State="Restore";j.Restore=b;PlanRemoval(j,lines[1]);return j;
   }
   if(current==null)current=Hash(path);
   var m=Regex.Match(Path.GetFileName(b),@"^[a-f0-9]{16}-(\d{18})\.bak$");
   if(!m.Success||Link(b)||!File.Exists(b+".txt")||Link(b+".txt")||new FileInfo(b+".txt").Length>4096)continue;
   var info=File.ReadAllLines(b+".txt");
   if(info.Length<3||info[1]!=current||info[2]!=Path.GetFileName(path))continue;
   if(info.Length>=4&&info[3]!=info[2]){
    Ensure(info[3].Length>0&&Path.GetFileName(info[3])==info[3]&&info[3].IndexOfAny(Path.GetInvalidFileNameChars())<0&&info[3].EndsWith(".mkv",StringComparison.OrdinalIgnoreCase)&&Prefix(info[2])==Prefix(path),"Invalid original name in backup.");
    if(!PlanName(j,info[3]))return j;
   }
   if(info.Length>=5)PlanRemoval(j,info[4]);
   j.Expected=current;j.Before=info[0];j.Restore=b;
   Ensure(Hash(b)==j.Before,"Backup verification failed.");
   j.State="Restore";j.Changes.Add("Restore exact file saved "+new DateTime(long.Parse(m.Groups[1].Value),DateTimeKind.Utc).ToLocalTime().ToString("g"));
   j.Changes.Add(b);return j;
  }
  j.Notes.Add("No matching backup. Already restored or file changed since editing.");return j;
 }
 public static void Apply(Job j){
  string p=j.FileName,d=Store(p),tmp=Path.Combine(Path.GetDirectoryName(p),".cmr-"+Guid.NewGuid().ToString("N")+".tmp");
  Ensure(j.Actionable&&!Link(p)&&Stamp(p)==j.Stamp,"File changed since preview. Scan again.");
  bool undo=j.State=="Restore",rename=j.Destination!="";
  string target=rename?j.Destination:p;
  if(rename)Ensure(!Occupied(target),"Destination already exists. No files overwritten.");
  Directory.CreateDirectory(d);Ensure(!Link(d),"Backup folder cannot be a link.");
  if(j.Kind=="remove-image"||j.Kind=="return-image"){MoveThumbnail(j);return;}
  string artTmp=tmp+".png",created="";
  try {
   if(undo&&j.SideOnly){
    Ensure(IsOurs(Picture(p),j.ImageSignature),"Plex artwork changed. Scan again.");
    RetirePicture(j,p);
    j.State="Restored";j.Result="Generated image moved to backup folder. MKV unchanged.";
    return;
   }
   if(!undo&&j.Plex&&!j.Embed&&!rename&&j.Args.Count==0){OnlyPlex(j,p,artTmp);return;}
   string before=Hash(p),after;
   if(undo){
    Ensure(before==j.Expected&&!Link(j.Restore),"File changed since preview.");
    File.Copy(j.Restore,tmp);
    Ensure(Hash(tmp)==j.Before,"Backup changed or copy failed.");
    after=j.Before;
   }else{
    Ensure(j.Args.Count!=0||rename||j.Embed,"No changes planned.");
    File.Copy(p,tmp);
    Ensure(Hash(tmp)==before,"Copy mismatch.");
    if(j.Args.Count>0||j.Embed){
    Job check=Read(tmp);
    Ensure(check.OldTitle==j.OldTitle&&check.Tracks.Select(t=>t.Finger).SequenceEqual(j.Tracks.Select(t=>t.Finger)),"Tracks changed since preview.");
    var args=new List<string>(j.Args);
    if(j.RemoveId!="")Ensure(check.CoverId==j.RemoveId&&ExtractDigest(tmp,j.RemoveId)==Digest(j.Art),"Cover changed after scan.");
    if(j.Embed){
     Ensure(!check.HasCover,"Cover added after preview.");
     WriteLogo(artTmp,j.Art);
     args.AddRange(new[]{"--attachment-name","cover.png","--attachment-mime-type","image/png","--attachment-description",j.PosterPath!=""?"TMDB poster":j.Art==Logo?"CMR Home Video":"CMR Custom Artwork","--add-attachment",artTmp});
    }
    Run(edit,new[]{tmp}.Concat(args).ToArray());
    if(j.Embed)File.Delete(artTmp);
    Job verify=Read(tmp);
    CheckAttachments(j,verify);
    if(j.Embed)Ensure(ExtractDigest(tmp,verify.CoverId)==Digest(j.Art),"Cover data mismatch.");
    var planned=j.Target.Count==0?j.Tracks:j.Target;
    Ensure(verify.Title==j.Title&&verify.Tracks.Select(t=>t.Finger).SequenceEqual(planned.Select(t=>t.Finger)),"Edited tags did not match preview. Original retained.");
    after=Hash(tmp);
    }else after=before;
   }
   Ensure(!Link(p)&&Stamp(p)==j.Stamp&&Hash(p)==before,"File changed while processing.");
   if(!undo&&j.Plex){MakePlex(target,artTmp,j.ExternalArt??j.Art);created=Sign(Picture(target));}
   string backup=Path.Combine(d,Prefix(target)+DateTime.UtcNow.Ticks+".bak");
   if(!undo){
    Ensure(!File.Exists(backup),"Backup already exists.");
    using(var file=new FileStream(backup+".txt",FileMode.CreateNew,FileAccess.Write))
    using(var writer=new StreamWriter(file,Encoding.UTF8)){
     writer.WriteLine(before);writer.WriteLine(after);writer.WriteLine(Path.GetFileName(target));
     if(rename||j.Plex)writer.WriteLine(Path.GetFileName(p));
     if(j.Plex)writer.WriteLine(created);
    }
   }
   if(rename){
    // File.Move refuses to overwrite a destination created after preview.
    if(!undo&&!j.Embed&&j.Args.Count==0)File.Move(tmp,backup);
    File.Move(p,target);
    try{
     if(before!=after)File.Replace(tmp,target,undo?null:backup);
     else if(!undo&&File.Exists(tmp))File.Move(tmp,backup);
    }catch{
     if(File.Exists(target)&&!Occupied(p))File.Move(target,p);
     throw;
    }
    j.FileName=target;
   }else File.Replace(tmp,p,undo?null:backup);
   created="";
   j.State=undo?"Restored":"Updated";
   j.Result=undo?"Original restored. Backup retained.":"Backup: "+backup;
   if(undo&&j.ImageSignature!=""){
    try{RetirePicture(j,p);}catch(Exception ex){j.Result+=" Image retained: "+ex.Message;}
   }
  }finally{
   if(created!=""&&IsOurs(Picture(target),created))File.Move(Picture(target),Path.Combine(d,Guid.NewGuid().ToString("N")+".png.saved"));
   if(File.Exists(artTmp))File.Delete(artTmp);
   if(File.Exists(tmp))File.Delete(tmp);
  }
 }
 public static void Gather(string p,bool recursive,HashSet<string> paths,List<Job> errors){
  try{
   p=Path.GetFullPath(p);
   if(Link(p)||string.Equals(Path.GetFileName(p.TrimEnd(new char[] { Path.DirectorySeparatorChar })),Back,StringComparison.OrdinalIgnoreCase))return;
   if(File.Exists(p)){if(Path.GetExtension(p).Equals(".mkv",StringComparison.OrdinalIgnoreCase))paths.Add(p);return;}
   foreach(var f in Directory.GetFiles(p))if(Path.GetExtension(f).Equals(".mkv",StringComparison.OrdinalIgnoreCase))Gather(f,false,paths,errors);
   if(recursive)foreach(var d in Directory.GetDirectories(p))Gather(d,true,paths,errors);
  }catch(Exception ex){errors.Add(new Job{FileName=p,State="Error",Result=ex.Message});}
 }
 static string Cell(string value){
  string v=value??"";
  if(Regex.IsMatch(v,@"^\s*[=+@-]"))v="'"+v;
  return "\""+v.Replace("\"","\"\"")+"\"";
 }
 public static void Export(string dest,IEnumerable<Job> jobs){
  using(var sw=new StreamWriter(dest,false,new UTF8Encoding(true))){
   sw.WriteLine("Path,Status,Bytes,Video,Original title,Scanned audio,Scanned subtitles,Preview,Warnings,Result or error");
   foreach(var j in jobs)sw.WriteLine(string.Join(",",new[]{j.FileName,j.State,j.Size.ToString(),j.Video,j.OldTitle,string.Join(" / ",j.Tracks.Where(t=>t.Type=="audio").Select(t=>t.Show)),string.Join(" / ",j.Tracks.Where(t=>t.Type=="subtitles").Select(t=>t.Show)),string.Join(" | ",j.Changes),string.Join(" | ",j.Notes),j.TmdbLabel==""?j.Result:j.TmdbLabel+" "+j.Result}.Select(Cell)));
  }
 }
}
}
