using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Net;
using System.Threading;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace CMR {
 public static class Login {
  static string Location {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CMR Anime Manager","tmdb.dpapi");}}
  public static bool Saved {get{return File.Exists(Location);}}
  public static void Forget(){try{File.Delete(Location);}catch(DirectoryNotFoundException){}}
  public static void Save(string key){
   byte[] plain=Encoding.UTF8.GetBytes(key);
   var temp=Location+"."+Guid.NewGuid().ToString("N");
   try{
    var bytes=ProtectedData.Protect(plain,null,DataProtectionScope.CurrentUser);
    Directory.CreateDirectory(Path.GetDirectoryName(Location));File.WriteAllBytes(temp,bytes);
    if(Saved)File.Replace(temp,Location,null);else File.Move(temp,Location);
   }finally{Array.Clear(plain,0,plain.Length);if(File.Exists(temp))File.Delete(temp);}
  }
  public static string Load(){
   if(!Saved)return "";
   var plain=ProtectedData.Unprotect(File.ReadAllBytes(Location),null,DataProtectionScope.CurrentUser);
   try{return Encoding.UTF8.GetString(plain);}finally{Array.Clear(plain,0,plain.Length);}
  }
 }
 public class TmdbClient {
  readonly string access;
  readonly Dictionary<string,D> cache=new Dictionary<string,D>();
  readonly Dictionary<string,byte[]> pictures=new Dictionary<string,byte[]>();
  DateTime last=DateTime.MinValue;
  public static string CleanKey(string input){
   string k=Regex.Replace((input??"").Trim(),@"(?i)^(Bearer\s+|api_key=)","").Trim();
   if(!Regex.IsMatch(k,@"^(?:[a-fA-F0-9]{32}|[A-Za-z0-9._~-]{40,4096})$"))throw new Exception("Enter a v3 API key or API read access token.");
   return k;
  }
  public TmdbClient(string key){access=CleanKey(key);}
  public void Refresh(){cache.Clear();pictures.Clear();}
  static string Message(int code){
   switch(code){
    case 401:case 403:return "TMDB rejected the credential. Check your key or read token.";
    case 404:return "TMDB could not find that title, season or image.";
    case 429:return "TMDB rate limit reached. Wait a moment and scan again.";
    default:return "TMDB request failed"+(code==0?". Check your connection.":" (HTTP "+code+").");
   }
  }
  byte[] Fetch(string route,bool image){
   if(!image&&!Regex.IsMatch(route,@"^/(?:configuration|search/(?:movie|tv)|(?:tv|movie)/[0-9]+(?:/season/[0-9]+)?)(?:\?[^#\r\n]*)?$"))throw new Exception("Unsupported TMDB endpoint.");
   if(image&&!Regex.IsMatch(route,@"^/w(?:500|300)/[a-zA-Z0-9_-]+\.(?:jpg|jpeg|png)$"))throw new Exception("Unrecognized TMDB image path.");
   var address=image?"https://image.tmdb.org/t/p"+route:"https://api.themoviedb.org/3"+route;
   bool key=access.Length==32;
   if(!image&&key)address+=(route.Contains("?")?"&":"?")+"api_key="+Uri.EscapeDataString(access);
   try{
    int wait=145-(int)Math.Min(145,(DateTime.UtcNow-last).TotalMilliseconds);if(wait>0&&wait<=145)Thread.Sleep(wait);last=DateTime.UtcNow;
    var req=(HttpWebRequest)WebRequest.Create(address);
    req.AllowAutoRedirect=false;req.Timeout=16000;req.ReadWriteTimeout=16000;
    req.UserAgent="CMR-Anime-Manager/3.5.2";req.Accept=image?"image/*":"application/json";
    req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
    req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
    if(!image&&!key)req.Headers[HttpRequestHeader.Authorization]="Bearer "+access;
    using(var response=(HttpWebResponse)req.GetResponse()){
     if(response.StatusCode!=HttpStatusCode.OK)throw new IOException();
     using(var stream=response.GetResponseStream())using(var buffer=new MemoryStream()){
      var block=new byte[16384];int n;
      while((n=stream.Read(block,0,block.Length))>0){
       if(buffer.Length+n>12582912)throw new IOException();buffer.Write(block,0,n);
      }
      return buffer.ToArray();
     }
    }
   }catch(WebException ex){using(var r=ex.Response as HttpWebResponse)throw new Exception(Message(r==null?0:(int)r.StatusCode));}
   catch{throw new Exception("TMDB returned an unreadable response. Try again later.");}
  }
  protected virtual byte[] Download(string route,bool image){return Fetch(route,image);}
  public D Get(string route){
   D result;if(cache.TryGetValue(route,out result))return result;
   var bytes=Download(route,false);
   try{
    result=new JavaScriptSerializer{MaxJsonLength=12582912}.Deserialize<D>(Encoding.UTF8.GetString(bytes));
    if(result==null||result.ContainsKey("status_code"))throw new Exception();
   }catch{throw new Exception("Unexpected TMDB response. Try the lookup again.");}
   if(cache.Count>=512)cache.Clear();cache[route]=result;return result;
  }
  public void Test(){if(!Get("/configuration").ContainsKey("images"))throw new Exception("TMDB connection check failed.");}
  public byte[] Image(string path,bool poster){
   string id=(poster?"/w500":"/w300")+path;byte[] data;
   if(pictures.TryGetValue(id,out data))return data;
   var raw=Download(id,true);
   try{data=Engine.AsPng(raw);}catch{throw new Exception("TMDB did not return a usable image.");}
   if(pictures.Count>=12)pictures.Clear();pictures[id]=data;return data;
  }
  public static string S(D d,string key){object v;return d!=null&&d.TryGetValue(key,out v)&&v!=null?Convert.ToString(v,CultureInfo.InvariantCulture):"";}
  public static int N(D d,string key){int n;return int.TryParse(S(d,key),out n)?n:-1;}
  public static List<D> Rows(D d,string key){
   object value;if(!d.TryGetValue(key,out value)||!(value is System.Collections.IEnumerable)||value is string)throw new Exception("TMDB response missing "+key+".");
   return ((System.Collections.IEnumerable)value).Cast<object>().OfType<D>().ToList();
  }
  public static string Year(D d,bool tv){return Regex.Match(S(d,tv?"first_air_date":"release_date"),@"^\d{4}").Value;}
  public static string Name(D d,bool tv){return S(d,tv?"name":"title");}
  public static string Label(D d,bool tv){return Name(d,tv)+(Year(d,tv)==""?"":" ("+Year(d,tv)+")")+"   •   "+(tv?"TV":"Movie")+" #"+N(d,"id");}
  public static string Normalize(string s){return Regex.Replace((s??"").Normalize(NormalizationForm.FormKC).ToLowerInvariant().Replace('×','x'),@"[^\p{L}\p{N}]","");}
  public List<D> Search(string title,bool tv,string year){
   if(string.IsNullOrWhiteSpace(title)||title.Length>230)throw new Exception("Enter a title to search.");
   string route="/search/"+(tv?"tv":"movie")+"?language=en-US&query="+Uri.EscapeDataString(title.Trim());
   if(Regex.IsMatch(year,@"^\d{4}$"))route+=(tv?"&first_air_date_year=":"&primary_release_year=")+year;
   return Rows(Get(route),"results");
  }
  public D Resolve(string title,bool tv,string year,int id){
   if(id>0){
    var item=Get("/"+(tv?"tv":"movie")+"/"+id+"?language=en-US");
    if(N(item,"id")!=id)throw new Exception("TMDB ID mismatch.");return item;
   }
   if(Normalize(title)=="")throw new MatchIssue("Enter a title or TMDB ID using Match selected.");
   var matches=Search(title,tv,year).Where(x=>(Normalize(Name(x,tv))==Normalize(title)||Normalize(S(x,tv?"original_name":"original_title"))==Normalize(title))&&(year==""||Year(x,tv)==year)).ToList();
   if(matches.Count!=1)throw new MatchIssue(matches.Count==0?"No exact TMDB match. Use Match selected.":"Multiple TMDB matches. Use Match selected.");
   return matches[0];
  }
  public List<D> Episodes(int id,int season){
   if(id<=0||season<0||season>99)throw new Exception("Check your TMDB ID and season number.");
   return Rows(Get("/tv/"+id+"/season/"+season+"?language=en-US"),"episodes").Where(x=>N(x,"season_number")==season&&N(x,"episode_number")>=0).ToList();
  }
 }
 public class MatchIssue:Exception{public MatchIssue(string message):base(message){}}
}
