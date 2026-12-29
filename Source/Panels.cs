using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Web.Script.Serialization;
namespace CMR {
public partial class Window {
 Panel navigation=new Panel();
 Button[] tabs=new Button[6];
 ComboBox profiles;
 Label activeArt;
 PictureBox preview;
 TextBox season;
 Button mediaBtn,diffBtn,spaceBtn;
 CheckBox format,gaps,duplicates,removeCover;
 string artFile="";
 Dictionary<Control,int> positions=new Dictionary<Control,int>();
 int currentTab=0;
 Form Dialog(string text,int w,int h){
  var dlg=new Form{Text="CMR   /   "+text,StartPosition=FormStartPosition.CenterParent,ClientSize=new Size(w,h),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,BackColor=bg,ForeColor=ink,Font=Font,AutoScaleMode=AutoScaleMode.None};
  return dlg;
 }
 Button DialogButton(Form f,string label,int x,int y,int w){
  var b=Btn(f,label,x,y,w,()=>{});b.ForeColor=ink;b.BackColor=field;return b;
 }
 string cliPath="";
 void Viewer(string heading,string body,string video=null){
  using(var dlg=Dialog(heading,Math.Min(1040,Screen.FromControl(this).WorkingArea.Width-65),Math.Min(680,Screen.FromControl(this).WorkingArea.Height-96))){
   int w=dlg.ClientSize.Width,h=dlg.ClientSize.Height;
   LabelAt(dlg,heading,18,10,w-180,38,13,true);
   var t=new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Both,WordWrap=false,Font=details.Font,Text=body,BackColor=panel,ForeColor=ink,BorderStyle=BorderStyle.None};
   dlg.Controls.Add(t);t.SetBounds(18,60,w-36,h-78);
   var copy=DialogButton(dlg,"Copy text",w-150,13,130);copy.Click+=(s,e)=>{try{Clipboard.SetText(body);copy.Text="Copied";}catch(Exception ex){Alert(ex.Message);}};
   if(video!=null){
    var native=DialogButton(dlg,"MediaInfo CLI…",w-324,13,156);
    native.Click+=async(s,e)=>{
     if(cliPath=="")using(var choose=new OpenFileDialog{Title="Select the trusted MediaInfo command-line executable",Filter="MediaInfo CLI|MediaInfo.exe"}){
      if(choose.ShowDialog(dlg)!=DialogResult.OK)return;
      cliPath=choose.FileName;
     }
     native.Enabled=false;
     try{
      var result=await System.Threading.Tasks.Task.Run(()=>Engine.MediaInfoCli(cliPath,video));
      if(!dlg.IsDisposed){t.Text=result;t.SelectionStart=0;t.ScrollToCaret();}
     }catch(Exception ex){cliPath="";if(!dlg.IsDisposed)MessageBox.Show(dlg,ex.Message);}
     finally{if(!dlg.IsDisposed)native.Enabled=true;}
    };
   }
   dlg.Shown+=(s,e)=>{t.SelectionLength=0;t.SelectionStart=0;t.ScrollToCaret();};dlg.ShowDialog(this);
  }
 }
 void ShowReport(bool comparison){
  var j=grid.CurrentRow==null?null:grid.CurrentRow.Tag as Job;
  if(j==null||j.Tracks.Count==0){Alert("Select a scanned episode in editing mode.");return;}
  Viewer(comparison?"Before and after":"Media info",comparison?Engine.Comparison(j):Engine.Media(j),comparison?null:j.FileName);
 }
 void SpaceDialog(){
  var list=CheckedJobs();if(list.Count==0){Alert("Select changes to calculate storage.");return;}
  bool deficit;var report=Engine.Space(list,out deficit);
  Viewer("Storage estimate",report+"\r\n\r\nConservative peak estimate for selected files. Includes full backups, temporary copies, artwork and a small allowance per edited file.\r\n\r\n"+string.Join("\r\n",list.Select(j=>Engine.Units(Engine.Need(j)).PadRight(16)+j.FileName)));
 }
 void Tab(int n){
  side.SuspendLayout();side.AutoScrollPosition=Point.Empty;currentTab=n;
  foreach(var item in positions)item.Key.Visible=item.Value==n;
  side.ResumeLayout(true);side.AutoScrollPosition=Point.Empty;TabStyle();
 }
 void TabStyle(){
  for(int i=0;i<tabs.Length;i++){
   var b=tabs[i];if(b==null)continue;
   b.BackColor=currentTab==i?C("#F8B666","#99411C"):panel;
   b.ForeColor=currentTab==i?C("#17202B","#FFFFFF"):ink;
  }
 }
 void Assign(int tab){
  foreach(Control c in side.Controls)if(!positions.ContainsKey(c))positions[c]=tab;
 }
 void Hint(string text,int y,int height){
  var hint=LabelAt(side,text,17,y,234,height,9,false);mutedLabels.Add(hint);
 }
 void ResetEdits(){
  if(online!=null)online.Checked=false;
  removeThumb.Checked=removeCover.Checked=format.Checked=false;
  audio.SelectedIndex=2;
  languages.Checked=names.Checked=subdefault.Checked=forced.Checked=subnames.Checked=strip.Checked=cmr.Checked=rename.Checked=embed.Checked=plex.Checked=false;
 }
 void SetArt(string path){
  try{
   var bytes=Engine.Artwork(path);
   using(var stream=new MemoryStream(bytes))using(var img=Image.FromStream(stream)){
    var old=preview.Image;preview.Image=new Bitmap(img,Math.Max(1,(int)(Math.Min(450.0/img.Width,210.0/img.Height)*img.Width)),Math.Max(1,(int)(Math.Min(450.0/img.Width,210.0/img.Height)*img.Height)));
    if(old!=null)old.Dispose();
   }
   artFile=path;activeArt.Text=path==""?"CMR Home Video":Path.GetFileName(path);tips.SetToolTip(activeArt,path);
   InvalidatePlan();
  }catch(Exception ex){Alert(ex.Message+" Select another image.");}
 }
 void ChooseArt(){
  using(var d=new OpenFileDialog{Title="Choose a PNG or JPEG",Filter="Images|*.png;*.jpg;*.jpeg"}){
   if(d.ShowDialog(this)==DialogResult.OK)SetArt(d.FileName);
  }
 }
 void SaveProfile(){
  try{
   Directory.CreateDirectory(Path.GetDirectoryName(config));
   var name=profiles.Text;
   File.WriteAllText(Path.Combine(Path.GetDirectoryName(config),"profile-"+profiles.SelectedIndex+".json"),new JavaScriptSerializer().Serialize(Settings()));
   status.Text=name+" profile saved.";
  }catch(Exception ex){Alert(ex.Message);}
 }
 void LoadProfile(){
  try{
   int idx=profiles.SelectedIndex;
   var path=Path.Combine(Path.GetDirectoryName(config),"profile-"+idx+".json");
   Options o=File.Exists(path)?new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(path)):
    idx==0?new Options():new Options{Audio="keep",Languages=false,SubDefault=false,CheckGaps=idx==2,Format=idx==2};
   if(o.ArtFile!="")Engine.Artwork(o.ArtFile);
   ResetEdits();audio.SelectedIndex=o.Audio=="eng"?0:o.Audio=="jpn"?1:2;
   languages.Checked=o.Languages;names.Checked=o.AudioNames;subdefault.Checked=o.SubDefault;forced.Checked=o.Forced;subnames.Checked=o.SubNames;
   strip.Checked=o.Strip;group.Text=o.Group;cmr.Checked=o.Brand;rename.Checked=o.Rename;embed.Checked=o.Embed;plex.Checked=o.Plex;
   recursive.Checked=o.Recursive;format.Checked=o.Format;season.Text=o.Season.ToString();duplicates.Checked=o.Duplicates;gaps.Checked=o.CheckGaps;
   SetArt(o.ArtFile);InvalidatePlan();status.Text=profiles.Text+" profile loaded. Scan to preview.";
  }catch(Exception ex){Alert(ex.Message);}
 }
 void Panels(){
  Controls.Add(navigation);
  var titles=new[]{"Audio","Subtitles","Artwork","Metadata","Backups","TMDB"};
  for(int i=0;i<6;i++){int index=i;tabs[i]=Btn(navigation,titles[i],i*93,0,90,()=>Tab(index));}
  profiles=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat};
  profiles.Items.AddRange(new[]{"Anime","Movies","TV shows"});profiles.SelectedIndex=0;navigation.Controls.Add(profiles);
  Btn(navigation,"Load",0,0,68,LoadProfile).Name="load";
  Btn(navigation,"Save profile",0,0,115,SaveProfile).Name="save";
  Section("AUDIO PREFERENCES",14);
  audio=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,FlatStyle=FlatStyle.Flat};
  audio.SetBounds(17,49,231,30);audio.Items.AddRange(new[]{"English default","Japanese default","Keep current default"});
  audio.SelectedIndex=opt.Audio=="jpn"?1:opt.Audio=="keep"?2:0;
  audio.SelectedIndexChanged+=(s,e)=>InvalidatePlan();side.Controls.Add(audio);
  languages=Check("Fix language tags and typos",89,opt.Languages,"Repairs language tags for identified tracks.");
  names=Check("Standardize audio names",120,opt.AudioNames,"Replace main track titles with language, codec and channels.");
  Hint("Track titles and language tags identify English and Japanese audio. Commentary is excluded.",157,91);
  Section("COLLECTION CHECKS",265);
  duplicates=Check("Find duplicates",295,opt.Duplicates,"Compare equal-size files by SHA-256 and flag repeated season and episode numbers.");
  gaps=Check("Find episode gaps",326,opt.CheckGaps,"Check each folder and series through the highest episode number present.");
  recursive=Check("Include subfolders",357,opt.Recursive,"Applies across tabs and to the backup manager.");
  Btn(side,"Inspect only",17,403,231,()=>{ResetEdits();gaps.Checked=duplicates.Checked=true;InvalidatePlan();});
  Btn(side,"Collection report",17,446,231,()=>{
   if(jobs.Count==0){Alert("Scan a folder first.");return;}
   var flags=jobs.Where(j=>j.Notes.Count>0||j.State=="Error").ToList();
   Viewer("Collection report",jobs.Count+" files    /    "+flags.Count+" to review"+Environment.NewLine+
    "For duplicates and gaps, enable the checks before scanning."+Environment.NewLine+Environment.NewLine+
    string.Join(Environment.NewLine+Environment.NewLine,flags.Select(j=>j.FileName+Environment.NewLine+string.Join(Environment.NewLine,j.Notes)+(j.Result==""?"":Environment.NewLine+j.Result))));
  });
  Hint("Use Inspect only to check files without editing them. Choose Export CSV to save the report.",491,90);Assign(0);
  Section("ENGLISH SUBTITLES",14);
  subdefault=Check("Match subtitles to audio",54,opt.SubDefault,"English selects signs and songs. Japanese selects full dialogue.");
  forced=Check("Force signs and songs only",85,opt.Forced,"Set the forced flag on signs and songs and clear it on full English subtitles.");
  subnames=Check("Standardize subtitle names",116,opt.SubNames,"Replace recognized English subtitle track names.");
  Hint("English audio selects Signs & Songs. Japanese selects Full. The app keeps default flags when there is no unique match.",159,110);
  Hint("Forced flags are separate. Your Plex playback preferences can override MKV defaults.",275,90);Assign(1);
  Section("COVER AND THUMBNAIL",14);
  preview=new PictureBox{SizeMode=PictureBoxSizeMode.Zoom};side.Controls.Add(preview);preview.SetBounds(17,44,230,100);
  activeArt=LabelAt(side,"",17,145,233,27,9,true);activeArt.AutoEllipsis=true;
  Btn(side,"Choose image",17,178,136,ChooseArt);
  Btn(side,"CMR",159,178,88,()=>SetArt(""));
  embed=Check("Embed MKV cover art",222,opt.Embed,"Preserves existing covers.");
  plex=Check("Create Plex thumbnail",252,opt.Plex,"Save the selected artwork as a matching PNG.");
  Btn(side,"Artwork only",17,290,231,()=>{ResetEdits();embed.Checked=plex.Checked=true;});
  Section("REMOVE ARTWORK",345);
  removeCover=Check("Remove selected cover",373,false,"Removal only. Verifies the selected PNG against the embedded cover and keeps all fonts.");
  removeThumb=Check("Remove Plex thumbnails",403,false,"External images only. Use Restore images to recover.");
  otherThumb=Check("Include non-CMR images",433,false,"Review each non-CMR image before removal.");otherThumb.Enabled=false;
  Hint("Each removal mode runs separately. To remove a custom cover, select the original image first.",473,84);Assign(2);
  Section("PLEX FILENAMES",14);
  format=Check("Format as S01E01",47,opt.Format,"Uses an explicit season or the Season folder first.");
  LabelAt(side,"Fallback season",17,87,147,28,9,false);
  season=new TextBox{Text=opt.Season.ToString(),MaxLength=2,BorderStyle=BorderStyle.FixedSingle};side.Controls.Add(season);season.SetBounds(173,87,73,26);season.TextChanged+=(s,e)=>InvalidatePlan();
  Hint("Show - E03 - Title.mkv\n→ Show - S01E03 - Title.mkv",124,57);
  rename=Check("Add [CMR] to filename",190,opt.Rename,"Adds a filename prefix without duplicating it.");
  Btn(side,"Filename only",17,227,231,()=>{ResetEdits();rename.Checked=true;});
  Btn(side,"Plex numbering only",17,270,231,()=>{ResetEdits();format.Checked=true;});
  Section("INTERNAL LABELS",330);
  strip=Check("Remove leading group tag",366,opt.Strip,"Strip this bracketed prefix from track and container titles.");
  group=new TextBox{Text=opt.Group,BorderStyle=BorderStyle.FixedSingle};side.Controls.Add(group);group.SetBounds(17,402,231,27);
  group.TextChanged+=(s,e)=>InvalidatePlan();
  cmr=Check("Add [CMR] to MKV title",445,opt.Brand,"Prefixes the internal title.");
  Hint("Related subtitle and artwork files are left in place. Review any sidecar warnings before renaming.",479,88);Assign(3);
  Section("BACKUP MANAGER",14);
  Btn(side,"Manage backups…",17,54,231,async()=>await Manage());
  Hint("Choose a folder to see stored versions, recover a copy or clear checked backups. Nothing is checked automatically.",99,108);
  Btn(side,"Storage estimate",17,224,231,SpaceDialog);
  Btn(side,"Undo preview",17,269,231,async()=>{if(sources.Length>0)await Scan(true);else Alert("Choose a folder first.");});
  Hint("Undo restores matching versions in place. Restore copy saves an older version to a new path. Backup cleanup requires confirmation.",319,129);
  Assign(4);
  TmdbPanel();Assign(5);
  removeThumb.CheckedChanged+=(s,e)=>{
   if(removeThumb.Checked)removeCover.Checked=false;
   otherThumb.Enabled=removeThumb.Checked;if(!removeThumb.Checked)otherThumb.Checked=false;
   restore.Text=removeThumb.Checked?"Restore images":"Undo preview";
   RemovalMode();
  };
  removeCover.CheckedChanged+=(s,e)=>{if(removeCover.Checked)removeThumb.Checked=false;RemovalMode();};
  SetArt("");if(!string.IsNullOrWhiteSpace(opt.ArtFile)){
   if(File.Exists(opt.ArtFile))SetArt(opt.ArtFile);
   if(artFile==""){embed.Checked=plex.Checked=false;}
  }
  Tab(0);
 }
 void RemovalMode(){
  bool active=removeCover.Checked||removeThumb.Checked;
  foreach(var c in positions.Keys){
   if(c is Label||c==removeCover||c==removeThumb||c==otherThumb||c==recursive||positions[c]==4)continue;
   c.Enabled=!active||(removeCover.Checked&&c is Button&&c.Text!="Artwork only"&&positions[c]==2);
  }
  otherThumb.Enabled=removeThumb.Checked;
  if(active){online.Checked=false;Tab(2);}
  status.Text=active?"Removal only. Other edits are suspended. Scan to preview.":"Scan to preview editing settings.";
 }
}
}
