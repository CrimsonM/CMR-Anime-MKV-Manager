using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using D=System.Collections.Generic.Dictionary<string,object>;
namespace CMR {
public static partial class Engine {
 public static string Units(long n){
  double v=n;string[] label={"B","KiB","MiB","GiB","TiB"};int i=0;
  while(v>=1024&&i<4){i++;v/=1024;}
  return v.ToString("0.##")+" "+label[i];
 }
 public static string MediaInfoCli(string exe,string video){
  Ensure(Path.GetFileNameWithoutExtension(exe).Equals("mediainfo",StringComparison.OrdinalIgnoreCase)&&File.Exists(exe),"Select MediaInfo CLI.");
  string report=Run(exe,Path.GetFullPath(video));
  Ensure(!string.IsNullOrWhiteSpace(report),"No output. Choose the command-line edition of MediaInfo.");
  return report;
 }
 public static string Media(Job j){
  var lines=new List<string>{j.FileName,Units(j.Size)+"   |   "+j.Video,"Title   "+j.OldTitle};
  lines.AddRange(j.Report);
  lines.Add("ATTACHMENTS   "+j.Attachments.Count);
  lines.AddRange(j.Attachments.Select(x=>x.Replace("|","    ")));
  if(j.Digest!="")lines.Add("SHA-256   "+j.Digest);
  return string.Join(Environment.NewLine,lines);
 }
 static void Describe(Job j,D raw,D c){
  double nanos;
  if(double.TryParse(Get(c,"duration"),NumberStyles.Float,CultureInfo.InvariantCulture,out nanos)&&nanos>0){
   double sec=nanos/1e9;
   j.Report.Add("Duration   "+TimeSpan.FromSeconds(sec)+"     Average   "+(j.Size*8/sec/1000000).ToString("0.000")+" Mbps");
  }
  int count=0;
  if(raw.ContainsKey("chapters"))foreach(D x in (System.Collections.IEnumerable)raw["chapters"])count+=Convert.ToInt32(x["num_entries"]);
  j.Report.Add("Chapters   "+count);
  AddProperties(j,c);
 }
 static void AddProperties(Job j,D d){
  foreach(var pair in d.OrderBy(x=>x.Key)){
   string s=Get(d,pair.Key);
   if(pair.Key=="codec_private_data"||s.Length>500||s.StartsWith("System."))continue;
   j.Report.Add("  "+pair.Key.Replace('_',' ').PadRight(30)+s);
  }
 }
 static void TrackDetails(Job j,Track t,D p){
  j.Report.Add("");j.Report.Add(t.Show);
  string extra=Get(p,"codec_private_data");
  if(t.Codec=="MPEGH/ISO/HEVC"&&extra.Length>=38&&extra.StartsWith("01")){
   int profile=Convert.ToInt32(extra.Substring(2,2),16)&31;
   j.Report.Add("  HEVC profile                 "+(profile==1?"Main":profile==2?"Main 10":profile.ToString()));
   j.Report.Add("  HEVC luma depth              "+(8+(Convert.ToInt32(extra.Substring(34,2),16)&7))+" bits");
  }
  double ns;
  if(double.TryParse(Get(p,"default_duration"),out ns)&&ns>0&&t.Type=="video")j.Report.Add("  Frame rate                    "+(1e9/ns).ToString("0.###")+" fps");
  AddProperties(j,p);
 }
 static readonly Regex Token=new Regex(@"(?i)(?<![a-z0-9])(?:(?:s(?<s>\d{1,2})[ ._-]*)?e(?:p(?:isode)?)?[ ._-]*(?<e>\d{1,4})|(?<s>\d{1,2})x(?<e>\d{1,4}))(?![a-z0-9])");
 public static string FormatName(string path,int fallback,Job job){
  string stem=Path.GetFileNameWithoutExtension(path);
  var all=Token.Matches(stem);
  if(all.Count==0)return null;
  if(all.Count>1){
   if(all.Count!=2||!all[0].Groups["s"].Success||all[1].Groups["s"].Success||
      !all[1].Value.StartsWith("Episode",StringComparison.OrdinalIgnoreCase)||
      int.Parse(all[0].Groups["e"].Value)!=int.Parse(all[1].Groups["e"].Value))return null;
  }
  var m=all[0];var tail=stem.Substring(m.Index+m.Length);
  if(Has(tail,@"^\s*(?:-|&|\+)\s*(?:ep?)?\d{1,4}(?![a-z0-9])"))return null;
  var dir=Path.GetDirectoryName(path);
  var folder=Path.GetFileName(dir);
  var fm=Regex.Match(folder??"", @"(?i)^(?:season[ ._-]*|s)(\d{1,2})$");
  int season=m.Groups["s"].Success?int.Parse(m.Groups["s"].Value):fm.Success?int.Parse(fm.Groups[1].Value):Has(folder??"",@"^specials$")?0:fallback;
  int ep=int.Parse(m.Groups["e"].Value);
  string prefix=stem.Substring(0,m.Index);
  string show=Regex.Replace(prefix,@"(?i)^\s*\[CMR\]\s*","").Trim(new[]{' ','.','-','_'});
  if(show=="")show=(fm.Success||Has(folder??"",@"^specials$"))?Path.GetFileName(Path.GetDirectoryName(dir)):folder;
  if(string.IsNullOrWhiteSpace(show))return null;
  string token="S"+season.ToString("00")+"E"+ep.ToString("00");
  if(job!=null){
   job.Series=show;job.Season=season;job.Episode=ep;job.Serial=token;
   job.SeriesKey=dir+"|"+show+"|"+season;
  }
  string title=tail.Trim(new[]{' ','.','-','_'});
  return (Tagged(prefix)?"[CMR] ":"")+show+" - "+token+(title==""?"":" - "+title)+Path.GetExtension(path);
 }
 static bool PlanFile(Job j,Options o){
  string leaf=Path.GetFileName(j.FileName),name=leaf;
  var formatted=FormatName(j.FileName,o.Season,j);
  if(o.Format){
   if(formatted==null){
    j.Notes.Add("Episode formatting skipped. No single episode number found.");
   }else name=formatted;
  }
  if(o.Rename&&!Tagged(name))name="[CMR] "+name;
  if(string.Equals(leaf,name,StringComparison.OrdinalIgnoreCase))return true;
  if(!PlanName(j,name))return false;
  if(FindPicture(j.FileName)!=null||Directory.GetFiles(Path.GetDirectoryName(j.FileName)).Any(f=>Path.GetFileName(f).StartsWith(Path.GetFileNameWithoutExtension(leaf)+".",StringComparison.OrdinalIgnoreCase)&&Has(f,@"\.(srt|ass|ssa|vtt|sub|idx)$")))
   j.Notes.Add("Matching sidecars keep their names. Review before renaming.");
  return true;
 }
 public static void Audit(List<Job> jobs,bool gaps,bool duplicates,Action<string> progress,Func<bool> stopped){
  foreach(var g in jobs.Where(x=>x.Destination!="").GroupBy(x=>x.Destination,StringComparer.OrdinalIgnoreCase).Where(x=>x.Count()>1)){
   foreach(var j in g){j.State="Skipped";j.Notes.Add("Two source files would use the same destination.");}
  }
  if(gaps||duplicates)foreach(var series in jobs.Where(x=>x.Serial!="").GroupBy(x=>x.SeriesKey,StringComparer.OrdinalIgnoreCase)){
   var ordered=series.OrderBy(x=>x.Episode).ToList();
   int next=1;
   foreach(var item in ordered.GroupBy(x=>x.Episode)){
    var j=item.First();
    if(duplicates&&item.Count()>1)foreach(var x in item)x.Notes.Add("Repeated episode number "+x.Serial+" in "+item.Count()+" filenames.");
    if(gaps&&item.Key>next)j.Notes.Add("Possible gap in "+j.Series+" S"+j.Season.ToString("00")+": E"+next.ToString("00")+(item.Key>next+1?"–E"+(item.Key-1).ToString("00"):"")+".");
    next=item.Key+1;
   }
  }
  if(!duplicates)return;
  foreach(var set in jobs.Where(x=>x.Size>0&&x.Video!="").GroupBy(x=>x.Size).Where(g=>g.Count()>1)){
   foreach(var j in set){
    if(stopped())return;
    progress("Checking duplicate • "+Path.GetFileName(j.FileName));
    try{var digest=Hash(j.FileName);Ensure(Stamp(j.FileName)==j.Stamp,"Changed during comparison.");j.Digest=digest;}
    catch(Exception e){j.Notes.Add("Duplicate check failed. "+e.Message);}
   }
   foreach(var match in set.Where(x=>x.Digest!="").GroupBy(x=>x.Digest).Where(x=>x.Count()>1)){
    var first=match.First();var second=match.Skip(1).First();
    foreach(var j in match)j.Notes.Add("Identical file ("+match.Count()+" copies) • "+(j==first?second:first).FileName);
   }
  }
 }
 public static string Comparison(Job j){
  var a=new StringBuilder();
  Action<string,string,string> row=(key,before,after)=>a.AppendLine(key+"\r\n  Before    "+before+"\r\n  After     "+after+"\r\n");
  row("FILENAME",Path.GetFileName(j.Original),Path.GetFileName(j.Destination!=""?j.Destination:j.FileName));
  row("MKV TITLE",j.OldTitle,j.Title);
  row("EMBEDDED COVER",j.HasCover?"Present":"None",j.RemoveId!=""?"None":j.Embed?j.ArtLabel:j.HasCover?"Present":"None");
  if(j.Plex)row("PLEX ARTWORK","None",j.StillPath!=""?(j.MovieArt?"TMDB movie poster":"TMDB episode still"):j.ArtLabel);
  for(int i=0;i<j.Tracks.Count;i++){
   var t=j.Tracks[i];var b=j.Target.Count==j.Tracks.Count?j.Target[i]:t;
   row(t.Type.ToUpperInvariant()+" "+t.Key,t.Show,b.Show);
  }
  return a.ToString();
 }
 public static long Need(Job j){
  if(j.Kind!=""||j.SideOnly)return 0;
  long art=j.Art==null?0:j.Art.LongLength;if(j.PosterPath!=""||j.StillPath!="")art=8*1024*1024;
  bool only=j.Plex&&j.Args.Count==0&&!j.Embed&&j.Destination=="";
  return (only?0:j.State=="Restore"&&File.Exists(j.Restore)?new FileInfo(j.Restore).Length:j.Size)+(j.Plex?art:0)+(j.Embed?2*art:0)+1048576;
 }
 public static string Space(IEnumerable<Job> jobs,out bool shortfall){
  shortfall=false;var lines=new List<string>();
  foreach(var g in jobs.GroupBy(x=>Path.GetPathRoot(x.FileName),StringComparer.OrdinalIgnoreCase)){
   long total=g.Sum(Need);string msg=g.Key+"   "+Units(total)+" estimated";
   try{long free=new DriveInfo(g.Key).AvailableFreeSpace;msg+="   /   "+Units(free)+" free";if(free<total){shortfall=true;msg+="   Insufficient space";}}
   catch{msg+="   /   free space unknown";}
   lines.Add(msg);
  }
  return string.Join(Environment.NewLine,lines);
 }
}
}
