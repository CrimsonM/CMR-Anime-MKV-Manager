using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace CMR {
public partial class Window {
 TmdbClient api;
 CheckBox online,webName,webTitle,webCover,webImage,webGap,webTag;
 ComboBox webType;
 Button connect;
 Dictionary<string,Choice> overrides=new Dictionary<string,Choice>(StringComparer.OrdinalIgnoreCase);
 const string Notice="This product uses the TMDB API but is not endorsed or certified by TMDB.";
 Online OnlineSettings(int number){
  return new Online{Api=api,Type=webType.SelectedIndex,Fallback=number,Rename=webName.Checked,Title=webTitle.Checked,Poster=webCover.Checked,Still=webImage.Checked,Check=webGap.Checked,AddTag=webTag.Checked,Fixes=overrides};
 }
 void TmdbPanel(){
  try{if(Login.Saved)api=new TmdbClient(Login.Load());}catch{api=null;}
  Section("THE MOVIE DATABASE",8);
  connect=Btn(side,api==null?"Connection • Add key":"Connection • Key loaded",17,38,231,Connection);
  online=Check("Use TMDB for scans",77,false,"Online mode replaces local edits. Sends title queries, years and IDs to TMDB. No video is uploaded.");
  webType=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat};webType.Items.AddRange(new[]{"Auto • TV and movies","TV • Includes specials","Movies"});webType.SelectedIndex=0;
  side.Controls.Add(webType);webType.SetBounds(17,113,231,28);webType.SelectedIndexChanged+=(s,e)=>InvalidatePlan();
  webName=Check("Rename files",147,true,"Use English title, release year and TV episode information. Preserve existing [CMR].");
  webTitle=Check("Update internal MKV title",175,false,"Write the matched title and year into the container.");
  webTag=Check("Add [CMR] prefix",203,false,"Existing [CMR] tags are always kept.");
  webGap=Check("Check missing episodes",231,true,"Compare all scanned seasons with the TMDB episode lists.");
  webCover=Check("Embed TMDB poster",259,false,"Embed a series or movie poster when no cover is present.");
  webImage=Check("Create Plex artwork",287,false,"Use an episode still or a movie poster next to the MKV.");
  Btn(side,"Match selected…",17,326,231,async()=>await Match());
  Btn(side,"Missing episodes",17,368,231,MissingReport);
  Btn(side,"Clear manual matches",17,410,231,()=>{overrides.Clear();InvalidatePlan();status.Text="Manual matches cleared. Scan again.";});
  Hint("Online mode uses this tab only. Review names before applying. Use season 0 for specials and OVAs.",450,82);
  var logo=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom};side.Controls.Add(logo);logo.SetBounds(19,540,112,18);LoadBadge(logo);
  Hint(Notice,560,77);
  online.CheckedChanged+=(s,e)=>{
   if(online.Checked){removeThumb.Checked=false;removeCover.Checked=false;}
   Text="CMR   /   Anime MKV Manager   3.5.2"+(online.Checked?"   •   TMDB online mode":"");
   scan.Text=online.Checked?"TMDB scan":"Scan";
   status.Text=online.Checked?"TMDB mode • Only online settings apply. Changes require confirmation.":"Local scans only.";
  };
 }
 void MissingReport(){
  if(partialScan){Alert("Run a complete scan before checking for missing episodes.");return;}
  var tv=jobs.Where(j=>j.Catalogue!=null).ToList();
  if(tv.Count==0){Alert("Enable Use TMDB for scans and Check missing episodes, then scan a TV folder.");return;}
  var lines=new List<string>{"Only seasons with matched episodes in this scan are included. Future episodes are excluded.",""};
  foreach(var series in tv.GroupBy(j=>new{j.TmdbId,j.Season})){
   lines.Add(series.First().Series+" • #"+series.Key.TmdbId+" • Season "+series.Key.Season+" • "+series.Select(j=>j.Episode).Distinct().Count()+" matched");
   var gaps=series.SelectMany(j=>j.Notes).Where(x=>x.StartsWith("Missing from scan")).ToList();
   lines.Add(gaps.Count==0?"No gaps found.":string.Join("\r\n",gaps).Replace(" / ","\r\n"));
   lines.Add("");
  }
  var unmatched=jobs.Count(x=>x.State=="Error"||x.State=="Skipped");
  if(unmatched>0)lines.Add(unmatched+" skipped or failed files. Check matches before assuming episodes are missing.");
  Viewer("TMDB • Missing episodes",string.Join("\r\n",lines));
 }
 static void LoadBadge(PictureBox box){
  using(var stream=typeof(Window).Assembly.GetManifestResourceStream("TMDB.png"))
  using(var image=Image.FromStream(stream))box.Image=new Bitmap(image);
 }
 void Connection(){
  using(var d=Dialog("TMDB connection and credits",650,464)){
   LabelAt(d,"TMDB connection",22,13,440,40,16,true);
   LabelAt(d,"Enter a v3 API key or API read access token. Leave blank to test the loaded key.",22,64,606,36,10,false);
   var input=new TextBox{UseSystemPasswordChar=true,MaxLength=4096,BackColor=field,ForeColor=ink,BorderStyle=BorderStyle.FixedSingle};
   d.Controls.Add(input);input.SetBounds(23,108,600,29);
   var remember=new CheckBox{Text="Save for this Windows account using Windows data protection",Checked=Login.Saved,ForeColor=ink};d.Controls.Add(remember);remember.SetBounds(23,145,600,33);
   var feedback=LabelAt(d,api==null?"No usable key loaded.":"Key loaded. Enter a new one to replace it.",22,183,600,46,9,true);
   var use=DialogButton(d,"Test and connect",22,240,178);
   var forget=DialogButton(d,"Forget key",215,240,123);
   var close=DialogButton(d,"Close",506,240,116);
   LabelAt(d,"When enabled, title and year searches, IDs and artwork requests go to TMDB. Your MKVs stay on this PC. Session-only keys are forgotten when you exit.",22,286,600,58,9,false);
   var badge=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom};d.Controls.Add(badge);badge.SetBounds(23,363,122,19);LoadBadge(badge);
   LabelAt(d,"Credits   /   The Movie Database",157,358,445,29,10,true);
   LabelAt(d,Notice,22,394,598,40,10,false);
   bool testing=false;d.FormClosing+=(s,e)=>{if(testing)e.Cancel=true;};
   close.Click+=(s,e)=>d.Close();
   forget.Click+=(s,e)=>{
    try{Login.Forget();api=null;online.Checked=false;input.Clear();remember.Checked=false;connect.Text="Connection • Add key";overrides.Clear();InvalidatePlan();feedback.Text="Forgot the saved and session keys.";}
    catch{feedback.Text="Could not remove the stored credential.";}
   };
   use.Click+=async(s,e)=>{
    testing=true;use.Enabled=remember.Enabled=forget.Enabled=input.Enabled=false;
    try{
     string key=input.Text.Trim();TmdbClient next=api;
     if(key.Length>0)next=new TmdbClient(key);
     if(next==null){feedback.Text="Enter your key or token first.";return;}
     if(key.Length==0&&remember.Checked&&!Login.Saved){feedback.Text="Re-enter the key to save it.";return;}
     feedback.Text="Testing connection…";next.Refresh();
     try{await Task.Run(()=>next.Test());}catch(Exception ex){feedback.Text=ex.Message;return;}
     try{if(!remember.Checked)Login.Forget();else if(key.Length>0)Login.Save(TmdbClient.CleanKey(key));}
     catch{feedback.Text="Could not update Windows storage. Try session-only use.";return;}
     input.Clear();api=next;connect.Text="Connection • Key loaded";InvalidatePlan();
     feedback.Text="Connected. Close this window and enable Use TMDB for scans.";
    }catch(Exception ex){feedback.Text=ex is System.Security.Cryptography.CryptographicException?"Windows storage unavailable.":ex.Message;}
    finally{testing=false;use.Enabled=remember.Enabled=forget.Enabled=input.Enabled=true;}
   };
   d.ShowDialog(this);input.Clear();
  }
 }
 async Task Match(){
  var j=grid.CurrentRow==null?null:grid.CurrentRow.Tag as Job;
  if(!online.Checked||api==null||j==null||undo||!File.Exists(j.FileName)){Alert("Connect, enable TMDB, scan, then highlight one episode or movie.");return;}
  var q=Lookup.From(j.FileName,Settings().Season,webType.SelectedIndex);
  int sourceSeason=q.Season;
  Choice prior;if(overrides.TryGetValue(j.FileName,out prior)){q.Tv=prior.Tv;q.Season=prior.Season;q.Episode=prior.Episode;}
  using(var d=Dialog("Manual TMDB match",810,586)){
   LabelAt(d,"Match a title",20,10,670,34,15,true);
   LabelAt(d,Path.GetFileName(j.FileName),21,48,760,28,10,false).AutoEllipsis=true;
   var type=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=field,ForeColor=ink};type.Items.AddRange(new[]{"TV","Movie"});type.SelectedIndex=q.Tv?0:1;
   var query=new TextBox{Text=prior==null?q.Title:"#"+prior.Id,BackColor=field,ForeColor=ink};
   var number=new NumericUpDown{Minimum=0,Maximum=99,Value=q.Season,BackColor=field,ForeColor=ink};
   var results=new ListBox{HorizontalScrollbar=true,BackColor=panel,ForeColor=ink,BorderStyle=BorderStyle.FixedSingle};
   var episodes=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,BackColor=field,ForeColor=ink,DropDownWidth=560};
   d.Controls.AddRange(new Control[]{type,query,number,results,episodes});
   type.SetBounds(21,91,101,28);query.SetBounds(135,91,513,28);results.SetBounds(21,158,760,146);number.SetBounds(95,319,81,26);episodes.SetBounds(21,363,759,30);
   var search=DialogButton(d,"Search",659,85,122);
   LabelAt(d,"Search by title or enter # followed by a TMDB ID. Search returns the first page.",21,120,760,29,9,false);
   LabelAt(d,"Season",21,317,73,27,10,true);
   var fetch=DialogButton(d,"Load episodes",192,314,156);
   LabelAt(d,"Use season 0 for specials or OVAs.",365,316,405,30,9,false);
   var batch=new CheckBox{Text="Match files from the same show and source season in this folder. Keep episode numbers.",ForeColor=ink};
   d.Controls.Add(batch);batch.SetBounds(21,401,770,32);
   var note=LabelAt(d,"Select a result. For TV, load the season and choose the matching episode.",21,440,755,58,10,false);
   var accept=DialogButton(d,"Match and rescan",571,513,210);
   var back=DialogButton(d,"Cancel",22,513,118);back.Click+=(s,e)=>d.Close();
   var hits=new List<D>();var eps=new List<D>();bool waiting=false,matched=false;
   Action refresh=()=>{
    bool tv=type.SelectedIndex==0;
    type.Enabled=query.Enabled=search.Enabled=results.Enabled=!waiting;
    number.Enabled=fetch.Enabled=episodes.Enabled=!waiting&&tv;
    batch.Enabled=!waiting&&tv&&q.Numbered&&q.Title!="";
    accept.Enabled=!waiting&&results.SelectedIndex>=0&&(!tv||episodes.SelectedIndex>=0);
   };
   Action clear=()=>{episodes.Items.Clear();eps.Clear();batch.Checked=false;refresh();};
   Action resetResults=()=>{results.Items.Clear();hits.Clear();clear();note.Text="Search again to update the results.";};
   type.SelectedIndexChanged+=(s,e)=>resetResults();
   query.TextChanged+=(s,e)=>resetResults();
   results.SelectedIndexChanged+=(s,e)=>clear();number.ValueChanged+=(s,e)=>clear();
   episodes.SelectedIndexChanged+=(s,e)=>refresh();
   d.FormClosing+=(s,e)=>{if(waiting)e.Cancel=true;};
   search.Click+=async(s,e)=>{
    resetResults();waiting=true;refresh();note.Text="Searching…";
    bool tv=type.SelectedIndex==0;string text=query.Text.Trim();
    try{
     hits=await Task.Run(()=>{int id;if(text.StartsWith("#")&&int.TryParse(text.Substring(1),out id)&&id>0)return new List<D>{api.Resolve("",tv,"",id)};return api.Search(text,tv,"");});
     foreach(var h in hits)results.Items.Add(TmdbClient.Label(h,tv));
     if(hits.Count>0)results.SelectedIndex=0;
     note.Text=hits.Count==0?"No results. Try another title or ID.":tv?"Choose a series, set season, then load episodes.":"Check the title, release year and ID.";
    }catch(Exception ex){note.Text=ex.Message;}finally{waiting=false;refresh();}
   };
   fetch.Click+=async(s,e)=>{
    if(results.SelectedIndex<0){note.Text="Select a TV series first.";return;}
    int id=TmdbClient.N(hits[results.SelectedIndex],"id"),sn=(int)number.Value;
    clear();waiting=true;refresh();note.Text="Loading season…";
    try{
     eps=await Task.Run(()=>api.Episodes(id,sn));
     foreach(var ep in eps)episodes.Items.Add("E"+TmdbClient.N(ep,"episode_number").ToString("00")+"   "+TmdbClient.S(ep,"name")+"   •   "+TmdbClient.S(ep,"air_date"));
     episodes.SelectedIndex=eps.FindIndex(ep=>TmdbClient.N(ep,"episode_number")==q.Episode);
     note.Text=eps.Count==0?"No episodes in that season.":"Check the selected episode and number before matching.";
    }catch(Exception ex){note.Text=ex.Message;}finally{waiting=false;refresh();}
   };
   accept.Click+=(s,e)=>{
    bool tv=type.SelectedIndex==0;int id=TmdbClient.N(hits[results.SelectedIndex],"id"),sn=(int)number.Value;
    if(id<=0)return;
    int ep=tv?TmdbClient.N(eps[episodes.SelectedIndex],"episode_number"):0;
    if(tv&&batch.Checked){
     if(ep!=q.Episode){note.Text="For an episode number change, uncheck the batch option.";return;}
     foreach(var row in jobs.Where(x=>Path.GetDirectoryName(x.FileName)==Path.GetDirectoryName(j.FileName))){
      var other=Lookup.From(row.FileName,Settings().Season,1);
      if(other.Numbered&&other.Season==sourceSeason&&other.Year==q.Year&&!overrides.ContainsKey(row.FileName)&&TmdbClient.Normalize(other.Title)==TmdbClient.Normalize(q.Title))
       overrides[row.FileName]=new Choice(true,id,sn,other.Episode);
     }
    }
    overrides[j.FileName]=new Choice(tv,id,sn,ep);matched=true;d.Close();
   };
   refresh();d.AcceptButton=search;d.ShowDialog(this);
   if(matched)await Scan(false);
  }
 }
}
}
