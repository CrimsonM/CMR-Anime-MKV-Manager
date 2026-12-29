using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
using D=System.Collections.Generic.Dictionary<string,object>;
namespace CMR {
 public class Choice {
  public bool Tv;
  public int Id,Season,Episode;
  public Choice(bool tv,int id,int s,int e){Tv=tv;Id=id;Season=s;Episode=e;}
 }
 public class Lookup {
  public bool Tv,Numbered;
  public int Season,Episode;
  public string Title="",Year="";
  public static Lookup From(string path,int fallback,int type){
   var j=new Job();string stem=Path.GetFileNameWithoutExtension(path);
   bool numbered=Engine.FormatName(path,fallback,j)!=null;
   bool specialLabel=Regex.IsMatch(stem,@"(?i)(?:^|[ ._-])(?:ova|oad|specials?)(?=[ ._-]|\d|$)")&&!Regex.IsMatch(stem,@"(?i)s\d+e\d+");
   bool episodeLike=Regex.IsMatch(stem,@"(?i)(?<![a-z0-9])(?:s\d{1,2}[ ._-]*e|e(?:p(?:isode)?)?[ ._-]*|\d{1,2}x)\d{1,4}(?=e\d|[^a-z0-9]|$)");
   if(specialLabel)numbered=false;
   bool tv=type==1||(type==0&&(episodeLike||specialLabel||numbered||Regex.IsMatch(stem,@"(?i)\b(?:s\d+e\d+|ova|oad|specials?)\b")));
   var a=new Lookup{Tv=tv,Numbered=numbered,Season=numbered?j.Season:fallback,Episode=numbered?j.Episode:1};
   string title=numbered&&tv?j.Series:stem;
   if(!numbered&&tv){
    var special=Regex.Match(title,@"(?i)(?:^|[ ._-]+)(?:ova|oad|specials?)[ ._-]*(\d{1,3})?\b");
    if(special.Success){a.Season=0;title=title.Substring(0,special.Index);if(special.Groups[1].Success)a.Episode=int.Parse(special.Groups[1].Value);}
   }
   title=Regex.Replace(title,@"\[((?:19|20)\d{2})\]"," ($1) ");
   title=Regex.Replace(title,@"(?i)\[[^\]]*\]|\{[^}]*\}"," ");
   var year=Regex.Match(title,@"(?:^|[ ._\-(\[])(19\d\d|20\d\d)(?=[ ._\-)\]]|$)",RegexOptions.RightToLeft);
   if(year.Success&&title.Substring(0,year.Index).Trim().Length>0){a.Year=year.Groups[1].Value;title=title.Substring(0,year.Index);}
   title=Regex.Replace(title,@"(?i)[ ._-]+(?:480p|720p|1080[pi]|2160p|4k|x26[45]|h26[45]|hevc|blu-?ray|web-?dl|webrip|remux)\b.*$","");
   a.Title=Regex.Replace(title,@"[._\s]+"," ").Trim(new char[]{' ','-','('});
   return a;
  }
 }
 public class Online {
  public TmdbClient Api;
  public int Type,Fallback=1;
  public bool Rename=true,Title,Poster,Still,Check=true,AddTag;
  public Dictionary<string,Choice> Fixes=new Dictionary<string,Choice>(StringComparer.OrdinalIgnoreCase);
 }
 public static partial class Engine {
  static string SafeSegment(string s){
   s=Regex.Replace(s,@"[\x00-\x1f<>:""/\\|?*]+"," ");
   s=Regex.Replace(s,@"\s+"," ").Trim().TrimEnd(new[]{'.',' '});
   if(s.Length==0)throw new MatchIssue("The title is empty after filename cleanup.");
   return s;
  }
  public static Job OnlineScan(string path,Online opt){
   var j=Read(path);
   try{
    if(j.Video=="")throw new MatchIssue("Not an MKV video.");
    var query=Lookup.From(path,opt.Fallback,opt.Type);
    Choice pick;bool manual=opt.Fixes.TryGetValue(path,out pick);
    bool tv=manual?pick.Tv:query.Tv;
    if(!manual&&tv&&!query.Numbered)throw new MatchIssue("Set season and episode with Match selected. Use season 0 for specials and OVAs.");
    if(!manual&&string.IsNullOrWhiteSpace(query.Title))throw new MatchIssue("Enter a title using Match selected.");
    var record=opt.Api.Resolve(query.Title,tv,query.Year,manual?pick.Id:0);
    int id=TmdbClient.N(record,"id");
    string title=TmdbClient.Name(record,tv),year=TmdbClient.Year(record,tv);
    if(id<=0||string.IsNullOrWhiteSpace(title))throw new MatchIssue("Incomplete title record.");
    if(year=="")j.Notes.Add("Release year unavailable.");
    string baseName=title+(year==""?"":" ("+year+")");
    string poster=TmdbClient.S(record,"poster_path"),image=poster;
    j.Series=title;j.SeriesKey=(tv?"TV":"Movie")+" #"+id;
    j.TmdbLabel="TMDB  •  "+TmdbClient.Label(record,tv)+(manual?"  •  manual":"");
    if(tv){
     j.Season=manual?pick.Season:query.Season;j.Episode=manual?pick.Episode:query.Episode;
     j.Serial="S"+j.Season.ToString("00")+"E"+j.Episode.ToString("00");
     var episodes=opt.Api.Episodes(id,j.Season);
     var matches=episodes.Where(e=>TmdbClient.N(e,"episode_number")==j.Episode).ToList();
     if(matches.Count!=1)throw new MatchIssue(j.Serial+" not found in this season. Use Match selected.");
     var ep=matches[0];string name=TmdbClient.S(ep,"name");
     if(string.IsNullOrWhiteSpace(name))throw new MatchIssue("No English title for "+j.Serial+".");
     j.TmdbId=id;
     j.TmdbLabel+="  •  "+j.Serial+"  "+TmdbClient.S(ep,"air_date");
     baseName+=" - "+j.Serial+" - "+name;
     image=TmdbClient.S(ep,"still_path");
     if(opt.Check)j.Catalogue=episodes;
    }
    string leaf=Path.GetFileName(path);
    if((Tagged(leaf)||opt.AddTag)&&!Tagged(baseName))baseName="[CMR] "+baseName;
    if(opt.Rename){
     string name=SafeSegment(baseName);
     var edition=Regex.Match(leaf,@"(?i)\{edition-[^{}]+\}");
     if(edition.Success)name+=" "+edition.Value;
     name+=Path.GetExtension(path);
     if(name.Length>240||Path.Combine(Path.GetDirectoryName(path),name).Length>=259)throw new MatchIssue("Proposed name too long. Shorten the parent folder.");
     if(!string.Equals(leaf,name,StringComparison.OrdinalIgnoreCase)){
      if(!PlanName(j,name))return j;
      if(FindPicture(path)!=null||Directory.GetFiles(Path.GetDirectoryName(path)).Any(f=>Path.GetFileName(f).StartsWith(Path.GetFileNameWithoutExtension(path)+".",StringComparison.OrdinalIgnoreCase)&&Has(f,@"\.(srt|ass|ssa|vtt|sub|idx)$")))
       j.Notes.Add("External subtitles or art will keep their current names. Review before renaming.");
     }
    }
    if(opt.Title){
     j.Title=Tagged(j.OldTitle)&&!Tagged(baseName)?"[CMR] "+baseName:baseName;
     Change(j,"info","title",j.OldTitle,j.Title);
    }
    if(opt.Poster){
     if(j.HasCover)j.Notes.Add("Existing embedded cover preserved.");
     else if(poster=="")j.Notes.Add("No TMDB poster available.");
     else{j.Embed=true;j.PosterPath=poster;j.ArtLabel="TMDB poster";j.Changes.Add("Embed TMDB poster as cover.png");}
    }
    if(opt.Still){
     var dest=j.Destination==""?path:j.Destination;
     if(FindPicture(dest)!=null)j.Notes.Add("Existing Plex artwork preserved.");
     else if(image=="")j.Notes.Add(tv?"No TMDB episode still available.":"No TMDB poster available.");
     else{
      j.Plex=true;j.StillPath=image;j.MovieArt=!tv;
      j.Changes.Add("Create Plex "+(tv?"episode still":"movie poster")+" → "+Path.GetFileName(Picture(dest)));
     }
    }
    if(!j.Plex&&!j.Embed&&j.Args.Count==0&&j.Destination=="")j.State="Unchanged";
   }catch(MatchIssue ex){j.State="Skipped";j.Notes.Add(ex.Message);}
   catch(Exception ex){j.State="Error";j.Result=ex.Message;}
   return j;
  }
  public static void Missing(List<Job> jobs){
   foreach(var group in jobs.Where(x=>x.Catalogue!=null).GroupBy(x=>new{x.TmdbId,x.Season})){
    var first=group.First();var present=new HashSet<int>(group.Select(x=>x.Episode));
    var missing=new List<string>();
    foreach(var ep in first.Catalogue.OrderBy(x=>TmdbClient.N(x,"episode_number"))){
     int n=TmdbClient.N(ep,"episode_number");if(present.Contains(n))continue;
     string date=TmdbClient.S(ep,"air_date");
     DateTime day;
     if(DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out day)&&day.Date>DateTime.Today)continue;
     missing.Add("S"+first.Season.ToString("00")+"E"+n.ToString("00")+" "+TmdbClient.S(ep,"name")+(date==""?" (undated)":""));
    }
    if(missing.Count>0)first.Notes.Add("Missing from scan • "+first.Series+" • "+string.Join(" / ",missing));
    foreach(var dup in group.GroupBy(x=>x.Episode).Where(x=>x.Count()>1))
     foreach(var item in dup)item.Notes.Add("Multiple files mapped to "+item.Serial+".");
   }
  }
  public static void CommitOnline(Job j,TmdbClient api){
   if(j.PosterPath==""&&j.StillPath==""){Apply(j);return;}
   try{
    if(j.Embed)j.Art=api.Image(j.PosterPath,true);
    if(j.Plex)j.ExternalArt=api.Image(j.StillPath,j.MovieArt);
    Apply(j);
   }finally{j.ExternalArt=null;j.Art=null;}
  }
 }
}
