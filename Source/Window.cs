using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Text;
using System.Diagnostics;
using System.Reflection;

[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyTitle("CMR Anime MKV Manager")]
[assembly:AssemblyVersion("3.5.2.0")]
namespace CMR {
public partial class Window : Form {
 static string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"CMR Anime Manager","preferences.json");
 Options opt=new Options(); List<Job> jobs=new List<Job>();
 string[] sources=new string[0];bool busy,undo,partialScan,loading=true;volatile bool stop;
 Color bg,panel,ink,muted,accent,field,line,highlight;
 Panel side=new Panel(),work=new Panel(),head=new Panel(),foot=new Panel();
 Label caption,summary,status,source,mode,brand;
 Button apply,scan,add,chooseFiles,export,restore,tools,cancel,select,clear,theme;
 TextBox details,group;ComboBox audio;
 Panel bar=new Panel(),fill=new Panel();
 DataGridView grid=new DataGridView();
 ToolTip tips=new ToolTip{AutoPopDelay=15000};
 List<Control> mutedLabels=new List<Control>(),strong=new List<Control>();
 CheckBox recursive,languages,names,subnames,subdefault,forced,strip,cmr,rename,embed,plex,removeThumb,otherThumb;
 public Window(){
  try{opt=new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(config))??new Options();}catch{}
  try{Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);}catch{}
  Text="CMR   /   Anime MKV Manager   3.5.2"; StartPosition=FormStartPosition.CenterScreen;
  Font=new Font("Segoe UI",9.5f);AutoScaleMode=AutoScaleMode.None;
  MinimumSize=new Size(970,630);ClientSize=new Size(Math.Min(1190,Screen.PrimaryScreen.WorkingArea.Width-32),Math.Min(780,Screen.PrimaryScreen.WorkingArea.Height-56));
  AllowDrop=true;
  DragEnter+=(s,e)=>{if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};
  DragDrop+=async(s,e)=>{if(!busy)await LoadPaths((string[])e.Data.GetData(DataFormats.FileDrop));};
  Controls.AddRange(new Control[]{head,side,work,foot});
  Action<Control> drops=c=>{c.AllowDrop=true;c.DragEnter+=(s,e)=>{if(!busy&&e.Data.GetDataPresent(DataFormats.FileDrop))e.Effect=DragDropEffects.Copy;};c.DragDrop+=async(s,e)=>{if(!busy)await LoadPaths((string[])e.Data.GetData(DataFormats.FileDrop));};};
  drops(grid);drops(work);drops(side);
  head.Paint+=(s,e)=>{int x=20;foreach(var col in new[]{"#E9524E","#F59243","#EDC456","#62BDB0"}){using(var b=new SolidBrush(ColorTranslator.FromHtml(col)))e.Graphics.FillRectangle(b,x,14,25,4);x+=25;}};
  brand=LabelAt(head,"CMR",20,18,117,35,17,true);
  LabelAt(head,"HOME VIDEO",22,51,120,17,8,true);
  LabelAt(head,"Anime MKV Manager",151,12,365,32,16,true);
  caption=LabelAt(head,"VERSION  3.5.2   /   MKV METADATA EDITOR",153,46,410,20,8,true);mutedLabels.Add(caption);
  theme=Btn(head,"Light mode",0,22,106,()=>{opt.Dark=!opt.Dark;Colors();});
  tools=Btn(head,"Tools folder",0,22,114,()=>{var p=Pick("Choose the MKVToolNix installation folder");if(p!=null){try{Engine.Tools(p);opt.Tools=p;InvalidatePlan();status.Text="MKVToolNix selected. Scan to preview.";}catch(Exception ex){Alert(ex.Message);}}});
  var help=Btn(head,"Help",0,22,68,HelpText);help.Name="help";
  side.AutoScroll=true;
  Panels();
  add=Btn(work,"Choose folder",0,0,132,async()=>{var p=Pick("Select your anime folder");if(p!=null)await LoadPaths(new[]{p});});
  chooseFiles=Btn(work,"Choose files",138,0,112,async()=>await ChooseEpisodes());
  tips.SetToolTip(chooseFiles,"Open one or more MKV files (Ctrl+O). Use Ctrl or Shift to select multiple files.");
  scan=Btn(work,"Scan",0,0,83,async()=>await Scan(false));
  restore=Btn(work,"Undo preview",0,0,130,async()=>await Scan(true));
  source=LabelAt(work,"Drop MKVs or folders here",0,0,300,34,10,false);source.AutoEllipsis=true;
  summary=LabelAt(work,"Choose files or a folder",0,0,480,30,10,true);
  select=Btn(work,"Select ready",0,0,110,()=>SetChecks(true));
  clear=Btn(work,"Clear",0,0,72,()=>SetChecks(false));
  grid.AllowUserToAddRows=false;grid.AllowUserToDeleteRows=false;grid.AllowUserToResizeRows=false;grid.MultiSelect=false;
  grid.AutoGenerateColumns=false;grid.RowHeadersVisible=false;grid.BorderStyle=BorderStyle.None;
  grid.SelectionMode=DataGridViewSelectionMode.FullRowSelect;grid.EnableHeadersVisualStyles=false;grid.CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
  grid.ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;grid.ColumnHeadersHeight=34;grid.RowTemplate.Height=34;
  grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="",Width=37,Name="Use"});
  foreach(var col in new[]{"Episode","Status","Audio rates • kbps","Notes"})grid.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=col,ReadOnly=true,SortMode=DataGridViewColumnSortMode.NotSortable});
  grid.Columns[1].AutoSizeMode=DataGridViewAutoSizeColumnMode.Fill;grid.Columns[2].Width=108;grid.Columns[3].Width=174;grid.Columns[4].Width=69;
  grid.SelectionChanged+=(s,e)=>ShowJob();
  grid.CurrentCellDirtyStateChanged+=(s,e)=>{if(grid.IsCurrentCellDirty)grid.CommitEdit(DataGridViewDataErrorContexts.Commit);};
  grid.CellValueChanged+=(s,e)=>{if(!loading&&!busy&&e.ColumnIndex==0)Counts();};work.Controls.Add(grid);
  mode=LabelAt(work,"PREVIEW    /    SELECT AN EPISODE",0,0,430,25,8.5f,true);strong.Add(mode);
  mediaBtn=Btn(work,"Media info",0,0,104,()=>ShowReport(false));
  diffBtn=Btn(work,"Before / after",0,0,126,()=>ShowReport(true));
  spaceBtn=Btn(work,"Storage",0,0,88,SpaceDialog);
  details=new TextBox{Multiline=true,ReadOnly=true,WordWrap=false,ScrollBars=ScrollBars.Both,BorderStyle=BorderStyle.None,Font=new Font("Consolas",10)};
  work.Controls.Add(details);
  drops(details);drops(source);details.Text="  1   Choose files, choose a folder or drop MKVs here. TMDB mode uses separate settings.\r\n  2   Use Inspect only to scan without edits, or review Before / after.\r\n  3   Apply checked rows. MKV edits include a backup.\r\n\r\n  No video or audio re-encoding. No changes during scanning.";
  status=LabelAt(foot,"Ready   /   Waiting for files",0,0,520,25,9,false);status.AutoEllipsis=true;
  foot.Controls.Add(bar);bar.Controls.Add(fill);fill.Dock=DockStyle.Left;fill.Width=0;
  export=Btn(foot,"Export CSV",0,0,113,Export);
  cancel=Btn(foot,"Stop",0,0,73,()=>{stop=true;status.Text="Stopping after the current file…";});
  apply=Btn(foot,"Apply selected",0,0,173,async()=>await Apply());
  Resize+=(s,e)=>Arrange();Shown+=(s,e)=>Arrange();
  FormClosing+=(s,e)=>{if(busy){e.Cancel=true;stop=true;status.Text="Finishing current file. Close again when idle.";return;}Save();};
  loading=false;Colors();Arrange();EnableUI();
 }
 void HelpText(){
  MessageBox.Show(this,"TMDB mode uses its own settings and suspends local edits. Use the TMDB tab to connect. The local tabs share one preview. Load or save profiles above. Inspect only checks episode gaps and identical files without edits. Media info and Before / after use the highlighted row. The storage button shows the checked batch. Manage backups is under Backups.\n\nChoose files (Ctrl+O) opens individual MKVs. Hold Ctrl or Shift to select several. Choose folder scans a directory. You can also drop folders or MKVs here. Settings changes require a new scan.\n\nRemove Plex thumbnails is a separate mode. Scan to find matching external CMR images. Include non-CMR images lists other matching art unchecked. Restore images previews recovery. The MKV is never changed in this mode.\n\nArtwork only selects both CMR images and disables other edits. Uncheck either option to use just one. Existing images are preserved. Undo moves generated thumbnails into the backup folder if unchanged.\n\nUse Filename only to add [CMR] without editing metadata. External subtitles and artwork keep their names. Undo can restore the previous filename.\n\nThe app reads track names and tags, not spoken language. Review uncertain matches. Main audio requires one English and one Japanese track. Commentary is excluded. Standardizing names replaces existing title text.\n\n1 means on, 0 means off. Default and forced flags are separate. Plex playback preferences may override them. Rates are embedded averages when present.\n\nApply works on temporary copies and keeps full originals in .CMR-Backups. Leave free space for all selected files. Undo preview finds the previous matching version, even after restarting. Backups remain until you manually remove them.\n\nCSV includes scanned metadata, changes, warnings and results. Status counts refer to the latest scan. Use Tools folder for a custom MKVToolNix install.","CMR  •  Quick guide");
 }
 void Save(){try{Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllText(config,new JavaScriptSerializer().Serialize(Settings()));}catch(Exception ex){Alert("Could not save preferences. "+ex.Message);}}
 void Alert(string text){MessageBox.Show(this,text,"CMR Anime MKV Manager",MessageBoxButtons.OK,MessageBoxIcon.Information);}
 string Pick(string message){using(var d=new FolderBrowserDialog{Description=message,ShowNewFolderButton=false})return d.ShowDialog(this)==DialogResult.OK?d.SelectedPath:null;}
 Label LabelAt(Control parent,string s,int x,int y,int w,int h,float size,bool bold){
  var l=new Label{UseMnemonic=false,Text=s,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular)};l.SetBounds(x,y,w,h);parent.Controls.Add(l);return l;
 }
 void Section(string text,int y){strong.Add(LabelAt(side,text,16,y,237,23,9,true));}
 CheckBox Check(string caption,int y,bool state,string tip){
  var c=new CheckBox{Text=" "+caption,Checked=state,FlatStyle=FlatStyle.Standard};c.SetBounds(17,y,239,29);side.Controls.Add(c);
  c.CheckedChanged+=(s,e)=>InvalidatePlan();tips.SetToolTip(c,tip);return c;
 }
 Button Btn(Control parent,string text,int x,int y,int w,Action action){
  var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,UseVisualStyleBackColor=false};b.FlatAppearance.BorderSize=0;
  b.SetBounds(x,y,w,34);parent.Controls.Add(b);b.Click+=(s,e)=>action();return b;
 }
 void Arrange(){
  int w=ClientSize.Width,h=ClientSize.Height;
  head.SetBounds(0,0,w,79);theme.Left=w-326;tools.Left=w-212;head.Controls["help"].Left=w-90;
  navigation.SetBounds(16,86,w-34,38);
  profiles.SetBounds(navigation.Width-346,3,145,28);
  navigation.Controls["load"].Left=navigation.Width-194;navigation.Controls["save"].Left=navigation.Width-115;
  side.SetBounds(16,133,275,h-209);work.SetBounds(308,133,w-326,h-209);
  int x=work.Width,y=work.Height;
  source.SetBounds(259,0,x-505,34);scan.Width=103;scan.Left=x-240;restore.Left=x-130;
  select.SetBounds(x-190,44,110,31);clear.SetBounds(x-72,44,72,31);summary.SetBounds(0,44,x-195,31);
  int k=(int)((y-122)*.55);grid.SetBounds(0,83,x,k);
  mode.SetBounds(0,91+k,x-344,30);mode.AutoEllipsis=true;
  mediaBtn.SetBounds(x-336,90+k,104,32);diffBtn.SetBounds(x-224,90+k,126,32);spaceBtn.SetBounds(x-90,90+k,90,32);
  details.SetBounds(0,129+k,x,y-129-k);
  foot.SetBounds(0,h-71,w,71);status.SetBounds(19,9,w-445,28);bar.SetBounds(20,43,w-451,9);
  cancel.Location=new Point(w-399,17);export.Location=new Point(w-316,17);apply.Location=new Point(w-193,17);
 }
 Color C(string dark,string light){return ColorTranslator.FromHtml(opt.Dark?dark:light);}
 void Colors(){
  bg=C("#10161E","#EBEFF4");panel=C("#19222D","#FFFFFF");ink=C("#F5F0E6","#192636");muted=C("#B4C1CC","#495D6C");
  accent=C("#FFC478","#873807");field=C("#222F3F","#E0E7EF");line=C("#314355","#C4CFDD");highlight=C("#395066","#BBD9EB");
  BackColor=bg;ForeColor=ink;
  foreach(var p in new[]{head,side,work,foot,navigation}){
   p.BackColor=p==work?bg:panel;
   foreach(Control c in p.Controls){
    c.ForeColor=ink;c.BackColor=c is Button||c is TextBox||c is ComboBox?field:p.BackColor;
   }
  }
  navigation.BackColor=bg;TabStyle();
  foreach(var l in mutedLabels)l.ForeColor=muted;
  foreach(var l in strong)l.ForeColor=accent;
  bar.BackColor=line;fill.BackColor=C("#75D4BA","#1C7367");details.BackColor=panel;brand.ForeColor=accent;theme.Text=opt.Dark?"Light mode":"Dark mode";
  grid.BackgroundColor=panel;grid.GridColor=line;
  grid.DefaultCellStyle.BackColor=panel;grid.DefaultCellStyle.ForeColor=ink;grid.DefaultCellStyle.SelectionBackColor=highlight;grid.DefaultCellStyle.SelectionForeColor=ink;
  grid.ColumnHeadersDefaultCellStyle.BackColor=field;grid.ColumnHeadersDefaultCellStyle.ForeColor=ink;grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=field;
  apply.BackColor=C("#FFB766","#A54113");apply.ForeColor=C("#211910","#FFFFFF");add.BackColor=C("#30665F","#21685D");add.ForeColor=Color.White;
  foreach(DataGridViewRow r in grid.Rows)PaintRow(r);
 }
 Options Settings(){
  int fallback;if(!int.TryParse(season.Text,out fallback)||fallback<0||fallback>99)fallback=1;
  return new Options{ArtFile=artFile,Format=format.Checked,Season=fallback,Duplicates=duplicates.Checked,CheckGaps=gaps.Checked,Audio=audio.SelectedIndex==0?"eng":audio.SelectedIndex==1?"jpn":"keep",AudioNames=names.Checked,Languages=languages.Checked,SubNames=subnames.Checked,SubDefault=subdefault.Checked,Forced=forced.Checked,Strip=strip.Checked,Group=group.Text,Brand=cmr.Checked,Rename=rename.Checked,Embed=embed.Checked,Plex=plex.Checked,Recursive=recursive.Checked,Dark=opt.Dark,Tools=opt.Tools};
 }
 void InvalidatePlan(){
  if(loading||busy)return;
  undo=false;mode.Text="PREVIEW";fill.Width=0;status.Text="Scan again to use the current settings.";jobs.Clear();grid.Rows.Clear();details.Text="Settings changed. Click Scan to refresh the preview.";summary.Text="Scan to preview changes";EnableUI();
 }
 static OpenFileDialog EpisodePicker(){
  return new OpenFileDialog{Title="Choose one or more MKV files",Filter="Matroska video (*.mkv)|*.mkv",Multiselect=true,CheckFileExists=true,CheckPathExists=true,RestoreDirectory=true,DefaultExt="mkv"};
 }
 async Task ChooseEpisodes(){
  if(busy)return;
  string[] paths;
  try{
   using(var dialog=EpisodePicker()){
    if(dialog.ShowDialog(this)!=DialogResult.OK)return;
    paths=dialog.FileNames;
   }
  }catch(Exception ex){Alert("Could not open the file picker. "+ex.Message);return;}
  if(paths.Any(p=>!string.Equals(Path.GetExtension(p),".mkv",StringComparison.OrdinalIgnoreCase))){
   Alert("Choose MKV files only.");return;
  }
  await LoadPaths(paths);
 }
 protected override bool ProcessCmdKey(ref Message msg,Keys keys){
  if(keys!=(Keys.Control|Keys.O))return base.ProcessCmdKey(ref msg,keys);
  if(!busy&&chooseFiles!=null&&chooseFiles.Enabled)chooseFiles.PerformClick();
  return true;
 }
 async Task LoadPaths(string[] paths){
  if(paths==null||paths.Length==0)return;
  InvalidatePlan();sources=paths;source.Text=paths.Length>1?paths.Length+" items selected":Path.GetFileName(paths[0].TrimEnd(new char[] { Path.DirectorySeparatorChar }));
  tips.SetToolTip(source,string.Join("\n",paths));await Scan(false);
 }
 void EnableUI(){
  diffBtn.Enabled=mediaBtn.Enabled=spaceBtn.Enabled=!busy;
  navigation.Enabled=side.Enabled=add.Enabled=chooseFiles.Enabled=tools.Enabled=grid.Enabled=!busy;
  scan.Enabled=restore.Enabled=!busy&&sources.Length>0;cancel.Enabled=busy;
  export.Enabled=!busy&&jobs.Count>0;select.Enabled=clear.Enabled=!busy&&jobs.Any(j=>j.Actionable);
  Counts();
 }
 void SetChecks(bool value){
  loading=true;foreach(DataGridViewRow r in grid.Rows)r.Cells[0].Value=value&&((Job)r.Tag).Actionable;loading=false;Counts();
 }
 List<Job> CheckedJobs(){
  return grid.Rows.Cast<DataGridViewRow>().Where(r=>r.Tag is Job&&((Job)r.Tag).Actionable&&object.Equals(r.Cells[0].Value,true)).Select(r=>(Job)r.Tag).ToList();
 }
 void Counts(){
  var picked=CheckedJobs();int n=picked.Count;
  if(!busy){spaceBtn.Text=n>0?Engine.Units(picked.Sum(Engine.Need)):"Storage";tips.SetToolTip(spaceBtn,"Storage estimate for selected files");}
  apply.Text=(undo?"Restore":removeThumb.Checked?"Remove":"Apply")+" selected ("+n+")";apply.Enabled=!busy&&n>0;
  if(jobs.Count>0)summary.Text=jobs.Count+" files    /    "+jobs.Count(j=>j.Actionable)+" ready    /    "+jobs.Count(j=>j.State=="Error")+" errors    /    "+jobs.Count(j=>j.State=="Skipped")+" skipped";
 }
 void ShowJob(){
  if(grid.CurrentRow==null||grid.CurrentRow.Tag==null)return;
  var j=(Job)grid.CurrentRow.Tag;
  mode.Text=removeThumb.Checked?(undo?"RESTORE THUMBNAILS":"REMOVE THUMBNAILS")+"    /    "+j.State.ToUpperInvariant():(undo?"UNDO":"PREVIEW")+"    /    "+j.State.ToUpperInvariant()+"    /    "+j.Changes.Count+" DETAILS    /    "+j.Notes.Count+" NOTES";
  var lines=new List<string>();
  lines.Add(j.FileName);
  if(j.TmdbLabel!="")lines.Add(j.TmdbLabel);
  if(j.Result!="")lines.Add(j.Result);
  foreach(var n in j.Notes)lines.Add("Review   "+n);
  if(j.Changes.Count>0)lines.Add("");
  foreach(var change in j.Changes){
   var words=change.Split(new[]{"   "},StringSplitOptions.None);
   if(!System.Text.RegularExpressions.Regex.IsMatch(change,@"^(info|[avs]\d+)   ")||removeThumb.Checked||change.StartsWith("Create Plex")||change.StartsWith("Filename → ")||words.Length<3){lines.Add(change);continue;}
   string key=words[0],prop=words[1],value=string.Join("   ",words.Skip(2)).Trim();
   string label=key=="info"?"MKV":(key.StartsWith("a")?"Audio ":key.StartsWith("s")?"Subtitle ":"Video ")+key.Substring(1);
   if(prop=="flag-default"||prop=="flag-forced"){
    prop=prop.Substring(5);value=value=="0  →  1"?"Off → On":"On → Off";
   }
   lines.Add(label.PadRight(13)+prop.PadRight(11)+value);
  }
  if(j.Serial!="")lines.Add("Episode   "+j.Serial);
  if(j.HasCover)lines.Add(j.HasLogo?"Embedded CMR cover found.":"Existing MKV cover found.");
  if(j.Tracks.Count>0){
   lines.Add("");lines.Add("SCANNED TRACKS"+(j.OldTitle==""?"":"   /   "+j.OldTitle));
   lines.AddRange(j.Tracks.Select(t=>t.Show));
  }
  details.Text=string.Join(Environment.NewLine,lines);
 }
 void PaintRow(DataGridViewRow r){
  var j=r.Tag as Job;if(j==null)return;
  r.Cells[2].Style.ForeColor=j.State=="Error"?C("#FF9685","#AC132D"):j.Actionable?C("#7DDFC7","#0E6754"):muted;
  r.Cells[4].Style.ForeColor=j.Notes.Count>0?accent:muted;
 }
 void Populate(HashSet<Job> keep=null){
  loading=true;grid.Rows.Clear();
  foreach(var j in jobs){
   var rates=string.Join(" / ",j.Tracks.Where(t=>t.Type=="audio").Select(t=>t.Rate.Trim().Replace(" kbps","").Replace("bitrate unknown","—")));
   int i=grid.Rows.Add(j.Actionable&&(keep==null?j.Notes.Count==0:keep.Contains(j)),Path.GetFileName(j.FileName),j.State,rates,j.Notes.Count);
   var r=grid.Rows[i];r.Tag=j;r.Cells[0].ReadOnly=!j.Actionable;r.Cells[1].ToolTipText=j.FileName;PaintRow(r);
  }
  if(jobs.Count>0)grid.CurrentCell=grid.Rows[0].Cells[1];
  else{summary.Text="No MKVs found";details.Text="Choose another folder or enable subfolders.";mode.Text="PREVIEW";}
  loading=false;ShowJob();
 }
 void Progress(int n,int total,string text){fill.Width=total>0?(int)((long)bar.Width*n/total):0;status.Text=text;}
 public async Task Scan(bool restoring){
  if(busy)return;
  InvalidatePlan();var o=Settings();
  bool remote=online.Checked&&!restoring;
  Online cfg=null;
  if(remote){
   if(api==null){Alert("Open TMDB > Connection and enter your own API key or read access token.");Tab(5);return;}
   cfg=OnlineSettings(o.Season);
   api.Refresh();
   o=new Options{Tools=opt.Tools,Recursive=recursive.Checked,Audio="keep",Languages=false,SubDefault=false};
  }
  if(removeCover.Checked&&!restoring)o=new Options{RemoveCover=true,Audio="keep",Languages=false,SubDefault=false,Recursive=recursive.Checked,Tools=opt.Tools,ArtFile=artFile};
  bool thumbs=removeThumb.Checked,others=otherThumb.Checked;
  if(!restoring&&!thumbs){
   int nSeason;
   if((remote||o.Format||o.CheckGaps||o.Duplicates)&&(!int.TryParse(season.Text,out nSeason)||nSeason<0||nSeason>99)){Alert("Enter a fallback season from 0 to 99 on Metadata.");return;}
   try{Engine.Tools(o.Tools);if(o.Embed||o.Plex||o.RemoveCover)o.Prepared=Engine.Artwork(o.ArtFile);}catch(Exception ex){InvalidatePlan();Alert(ex.Message);return;}
   if(o.Strip&&string.IsNullOrWhiteSpace(o.Group.Trim().Trim(new char[] { '[', ']' }))){Alert("Enter a group such as Judas.");return;}
  }
  busy=true;stop=false;undo=restoring;jobs.Clear();grid.Rows.Clear();EnableUI();Progress(0,0,"Finding files…");
  details.Text="Scanning…";summary.Text=undo?"Checking backups":thumbs?"Checking thumbnails":"Reading metadata";
  var found=new List<Job>();
  try{
   var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   await Task.Run(()=>{foreach(var s in sources)Engine.Gather(s,o.Recursive,paths,found);});
   int i=0;
   foreach(string p in paths.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)){
    if(stop)break;
    Progress(i,paths.Count,(i+1)+" / "+paths.Count+"    "+Path.GetFileName(p));
    try{
     var job=await Task.Run(()=>{if(thumbs)return Engine.ThumbnailPlan(p,restoring,others);if(restoring)return Engine.UndoPlan(p);if(remote)return Engine.OnlineScan(p,cfg);var j=Engine.Read(p);Engine.Plan(j,o);return j;});
     found.Add(job);
    }catch(Exception ex){found.Add(new Job{FileName=p,State="Error",Result=ex.Message});}
    i++;
   }
   if(!restoring&&!thumbs){
    if(remote){if(!stop)Engine.Missing(found);}else Engine.Compare(found);
    await Task.Run(()=>Engine.Audit(found,o.CheckGaps,o.Duplicates,msg=>BeginInvoke(new Action(()=>status.Text=msg)),()=>stop));
   }
   partialScan=stop;jobs=found;Populate();Progress(i,paths.Count,stop?"Scan stopped. Partial results.":"Review the preview. Rows with notes start unchecked.");
  }catch(Exception ex){Alert(ex.Message);}finally{busy=false;EnableUI();}
 }
 async Task Apply(){
  grid.EndEdit();var list=CheckedJobs();if(busy||list.Count==0)return;
  string prompt=undo?"Restore the matching original versions?":"Replace selected MKVs with verified copies? Keep at least "+Math.Ceiling(list.Sum(j=>j.Size)/1048576.0)+" MiB free for backups, plus a little extra.";
  bool shortfall;string space=Engine.Space(list,out shortfall);
  if(shortfall){Alert(space+"\nClear space or select fewer files.");return;}
  if(!undo)prompt="Apply the previewed changes to the selected files?";
  int art=list.Count(j=>j.Plex||j.ImageSignature!="");
  if(!undo&&list.All(j=>j.Plex&&!j.Embed&&j.Args.Count==0&&j.Destination==""))prompt="Create Plex thumbnails? The MKVs will stay unchanged.";
  if(art>0)prompt+="\n\n"+art+(undo?" generated PNG(s) will move to the backup folder.":" matching Plex PNG(s) will be created.");
  int renamed=list.Count(j=>j.Destination!="");
  if(renamed>0)prompt+="\n\n"+renamed+" MKV filename(s) will change. External files keep their current names.";
  if(removeThumb.Checked){
   prompt=undo?"Restore the selected images beside their episodes?":"Move selected external images into .CMR-Backups?";
   prompt+="\n\nMKVs and embedded covers will stay unchanged.";
   int other=list.Count(j=>j.Notes.Count>0);
   if(!undo&&other>0)prompt+="\nIncludes "+other+" non-CMR image(s).";
  }
  if(!undo&&list.Any(j=>j.RemoveId!=""))prompt+="\n\nRemove "+list.Count(j=>j.RemoveId!="")+" verified embedded cover(s). Other attachments are preserved.";
  if(online.Checked&&!undo)prompt+="\n\nTMDB will use the matches shown in the preview.";
  if(!removeThumb.Checked)prompt+="\n\n"+space;
  if(MessageBox.Show(this,prompt+"\n\n"+list.Count+" files selected. Close any active playback first.","Confirm changes",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  busy=true;stop=false;EnableUI();int n=0,fail=0;
  try{
   foreach(var j in list){
    if(stop)break;
    Progress(n,list.Count,(n+1)+" / "+list.Count+"    Verifying "+Path.GetFileName(j.FileName));
    string previous=j.FileName;
    try{
     await Task.Run(()=>Engine.CommitOnline(j,api));
     if(previous!=j.FileName){
      if(overrides.ContainsKey(previous)){overrides[j.FileName]=overrides[previous];overrides.Remove(previous);}
      for(int index=0;index<sources.Length;index++)
       if(string.Equals(Path.GetFullPath(sources[index]),previous,StringComparison.OrdinalIgnoreCase))sources[index]=j.FileName;
      if(sources.Length==1)source.Text=Path.GetFileName(sources[0]);
      tips.SetToolTip(source,string.Join("\n",sources));
     }
    }catch(Exception ex){j.State="Error";j.Result=ex.Message;fail++;}
    n++;
   }
   Populate(new HashSet<Job>(list));
   Progress(n,list.Count,(stop?"Stopped. ":"")+(n-fail)+(undo?" restored":removeThumb.Checked?" thumbnails removed":" updated")+"    /    "+fail+" errors. Export CSV for details.");
  }finally{busy=false;EnableUI();}
 }
 void Export(){
  using(var d=new SaveFileDialog{FileName="CMR-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".csv",Filter="CSV report|*.csv",DefaultExt="csv"}){
   if(d.ShowDialog(this)!=DialogResult.OK)return;
   try{if(!d.FileName.EndsWith(".csv",StringComparison.OrdinalIgnoreCase))throw new Exception("Choose a CSV file.");Engine.Export(d.FileName,jobs);status.Text="Saved "+d.FileName;}catch(Exception ex){Alert(ex.Message);}
  }
 }
 [STAThread] public static void Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  var w=new Window();if(args.Length>0)w.Shown+=async(s,e)=>await w.LoadPaths(args);
  Application.Run(w);
 }
}
}
