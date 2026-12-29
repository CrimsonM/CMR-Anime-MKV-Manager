using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;
namespace CMR {
public class Backup {
 public string FileName,Name,Type,Checksum,Record,Signature,Ext;
 public long Bytes;
 public DateTime Date;
 public bool CanCopy {get{return Type!="Image record";}}
}
public static partial class Engine {
 static string BackupSignature(string file,string record){
  return Stamp(file)+(record==null?"":"|"+Hash(record));
 }
 static Backup InspectBackup(string file){
  if(Link(file)||Path.GetFileName(Path.GetDirectoryName(file))!=Back||Link(Path.GetDirectoryName(file)))return null;
  string leaf=Path.GetFileName(file);
  var b=new Backup{FileName=file,Name=leaf,Bytes=new FileInfo(file).Length,Date=File.GetLastWriteTime(file)};
  var m=Regex.Match(leaf,@"^([0-9a-f]{16}-)(\d{18})\.(bak|art)$");
  if(m.Success){
   var rec=leaf.EndsWith(".bak")?file+".txt":file;
   if(!File.Exists(rec)||Link(rec)||new FileInfo(rec).Length>4096)return null;
   var a=File.ReadAllLines(rec);
   if(a.Length<3)return null;
   b.Record=rec;b.Date=new DateTime(long.Parse(m.Groups[2].Value),DateTimeKind.Utc).ToLocalTime();
   bool mkv=file!=rec;
   var target=mkv?a[2]:a[0];
   if(!target.EndsWith(".mkv",StringComparison.OrdinalIgnoreCase)||Path.GetFileName(target)!=target||Prefix(target)!=m.Groups[1].Value)return null;
   if(mkv){
    if(!Regex.IsMatch(a[0],"^[a-f0-9]{64}$")||!Regex.IsMatch(a[1],"^[a-f0-9]{64}$"))return null;
    b.Name=a.Length>=4?a[3]:a[2];
    if(Path.GetFileName(b.Name)!=b.Name||!b.Name.EndsWith(".mkv",StringComparison.OrdinalIgnoreCase))return null;
    b.Type="Original MKV";b.Ext=".mkv";b.Checksum=a[0];b.Bytes+=new FileInfo(rec).Length;
   }else{
    if(!Regex.IsMatch(a[1],@"^[a-f0-9]{64}\|\d+$"))return null;
    b.Type="Image record";b.Name=target;
   }
  }else{
   var image=Regex.Match(leaf,@"^[0-9a-f]{16}-(\d{18})-([0-9a-f]{64})(\.(?:png|jpg|jpeg|webp))\.removed$");
   if(image.Success){
    b.Type="Removed image";b.Ext=image.Groups[3].Value;b.Checksum=image.Groups[2].Value;
    b.Date=new DateTime(long.Parse(image.Groups[1].Value),DateTimeKind.Utc).ToLocalTime();
    b.Name="Thumbnail "+leaf.Substring(0,8)+b.Ext;
   }else if(Regex.IsMatch(leaf,@"^[0-9a-f]{32}\.png\.saved$")){
    b.Type="Saved PNG";b.Ext=".png";b.Name=Path.GetFileNameWithoutExtension(leaf);
   }else return null;
  }
  b.Signature=BackupSignature(file,b.Record);return b;
 }
 public static List<Backup> Inventory(string[] roots,bool recursive,List<string> errors){
  var pending=new Stack<string>(roots.Select(x=>Path.GetFullPath(File.Exists(x)?Path.GetDirectoryName(x):x)));
  var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var result=new List<Backup>();
  while(pending.Count>0){
   var dir=pending.Pop();
   if(!seen.Add(dir))continue;
   try{
    if(Link(dir))continue;
    bool here=Path.GetFileName(dir)==Back;
    string d=here?dir:Path.Combine(dir,Back);
    if(Directory.Exists(d)&&!Link(d)){
     foreach(var file in Directory.GetFiles(d)){
      try{var b=InspectBackup(file);if(b!=null)result.Add(b);}
      catch(Exception ex){errors.Add(file+" • "+ex.Message);}
     }
    }
    if(recursive&&!here)foreach(var sub in Directory.GetDirectories(dir))if(Path.GetFileName(sub)!=Back)pending.Push(sub);
   }catch(Exception ex){errors.Add(dir+" • "+ex.Message);}
  }
  return result.GroupBy(b=>b.FileName,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).OrderByDescending(b=>b.Date).ToList();
 }
 static void ValidateBackup(Backup b){
  var now=InspectBackup(b.FileName);
  Ensure(now!=null&&now.Signature==b.Signature&&now.Type==b.Type,"Backup changed. Refresh the list.");
  if(now.Checksum!=null)Ensure(Hash(b.FileName)==now.Checksum,"Backup failed verification. Kept on disk.");
 }
 public static void Recover(Backup b,string dest){
  Ensure(b.CanCopy&&!Occupied(dest)&&dest.EndsWith(b.Ext,StringComparison.OrdinalIgnoreCase),"Choose an unused filename ending in "+b.Ext);
  ValidateBackup(b);
  string tmp=Path.Combine(Path.GetDirectoryName(dest),Guid.NewGuid().ToString("N")+".tmp");
  try{
   File.Copy(b.FileName,tmp);
   Ensure(Hash(tmp)==(b.Checksum??Hash(b.FileName)),"Restored copy failed verification.");
   File.Move(tmp,dest);
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static void ClearBackup(Backup b){
  ValidateBackup(b);
  File.Delete(b.FileName);
  if(b.Record!=null&&b.Record!=b.FileName)File.Delete(b.Record);
 }
}
public partial class Window {
 async Task Manage(string initial=null){
  if(busy)return;
  string dir=initial??Pick("Choose a media folder. Its CMR backups will be listed, including subfolders if enabled.");
  if(dir==null)return;
  bool recurse=recursive.Checked;busy=true;EnableUI();status.Text="Finding CMR backups…";
  try{
   var errors=new List<string>();var list=await Task.Run(()=>Engine.Inventory(new[]{dir},recurse,errors));
   using(var dlg=Dialog("Backup manager",925,570)){
    var title=LabelAt(dlg,"",18,12,871,32,12,true);
    var subtitle=LabelAt(dlg,dir,18,47,870,24,9,false);subtitle.AutoEllipsis=true;
    var view=new ListView{View=View.Details,FullRowSelect=true,MultiSelect=false,HideSelection=false,CheckBoxes=true,BackColor=panel,ForeColor=ink,BorderStyle=BorderStyle.None,ShowItemToolTips=true};
    view.SetBounds(18,82,889,316);dlg.Controls.Add(view);
    foreach(var pair in new[]{new[]{"Backup","362"},new[]{"Type","146"},new[]{"Saved","190"},new[]{"Size","138"}})view.Columns.Add(pair[0],int.Parse(pair[1]));
    var info=LabelAt(dlg,"Highlight a row to recover a copy. Check rows to clear backups.",18,403,885,42,9,false);info.AutoEllipsis=true;
    var checkedLabel=LabelAt(dlg,"",18,447,875,30,10,true);
    var old=DialogButton(dlg,"Check older than 30 days",18,490,208);
    var reset=DialogButton(dlg,"Uncheck all",237,490,120);
    var copy=DialogButton(dlg,"Restore copy…",480,490,144);
    var erase=DialogButton(dlg,"Delete checked backups",636,490,245);
    erase.BackColor=C("#893E3D","#A33F32");erase.ForeColor=Color.White;
    var note=LabelAt(dlg,"Image records enable undo. Restore copy keeps the active file intact. For in-place restore, use Undo preview.",18,529,888,30,9,false);
    note.ForeColor=muted;
    bool locked=false;
    dlg.FormClosing+=(s,e)=>{if(locked)e.Cancel=true;};
    Func<List<Backup>> marked=()=>view.CheckedItems.Cast<ListViewItem>().Select(row=>(Backup)row.Tag).ToList();
    Action counts=()=>{
     var items=marked();checkedLabel.Text=items.Count+" checked   /   "+Engine.Units(items.Sum(x=>x.Bytes))+" selected";
     erase.Enabled=!locked&&items.Count>0;copy.Enabled=!locked&&view.SelectedItems.Count==1&&((Backup)view.SelectedItems[0].Tag).CanCopy;
    };
    Action populate=()=>{
     view.Items.Clear();
     foreach(var b in list){var row=new ListViewItem(new[]{b.Name,b.Type,b.Date.ToString("yyyy-MM-dd  HH:mm"),Engine.Units(b.Bytes)}){Tag=b,ToolTipText=b.FileName};view.Items.Add(row);}
     title.Text=list.Count+" backups and records    /    "+Engine.Units(list.Sum(x=>x.Bytes))+" on disk"+(errors.Count>0?"    /    "+errors.Count+" scan errors":"");
     counts();
    };
    Action<bool> hold=value=>{locked=value;view.Enabled=old.Enabled=reset.Enabled=!value;counts();};
    bool mass=false;
    view.ItemChecked+=(s,e)=>{if(!mass&&dlg.IsHandleCreated)dlg.BeginInvoke(counts);};
    view.SelectedIndexChanged+=(s,e)=>{if(view.SelectedItems.Count>0)info.Text=((Backup)view.SelectedItems[0].Tag).FileName;counts();};
    old.Click+=(s,e)=>{mass=true;foreach(ListViewItem r in view.Items)r.Checked=((Backup)r.Tag).Date<DateTime.Now.AddDays(-30);mass=false;counts();};
    reset.Click+=(s,e)=>{mass=true;foreach(ListViewItem r in view.Items)r.Checked=false;mass=false;counts();};
    copy.Click+=async(s,e)=>{
     if(view.SelectedItems.Count!=1)return;
     var b=(Backup)view.SelectedItems[0].Tag;
     using(var save=new SaveFileDialog{FileName="Restored - "+b.Name,Filter="Recovered file|*"+b.Ext,DefaultExt=b.Ext.Substring(1)}){
      if(save.ShowDialog(dlg)!=DialogResult.OK)return;
      var dest=save.FileName;hold(true);info.Text="Verifying and restoring…";
      try{await Task.Run(()=>Engine.Recover(b,dest));info.Text="Restored "+dest;}
      catch(Exception ex){MessageBox.Show(dlg,ex.Message);}finally{hold(false);}
     }
    };
    erase.Click+=async(s,e)=>{
     var items=marked();if(items.Count==0)return;
     if(MessageBox.Show(dlg,"Permanently delete "+items.Count+" backup items ("+Engine.Units(items.Sum(x=>x.Bytes))+")?\n\nThese versions and undo records cannot be recovered. Your active media stays in place.","Delete backups",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
     hold(true);var failed=new List<string>();int done=0;
     try{foreach(var b in items){
      info.Text="Verifying "+(++done)+" / "+items.Count+"   "+b.Name;
      try{await Task.Run(()=>Engine.ClearBackup(b));list.Remove(b);}catch(Exception ex){failed.Add(b.Name+" • "+ex.Message);}
     }}finally{populate();hold(false);}
     info.Text=(items.Count-failed.Count)+" deleted   /   "+failed.Count+" kept";
     if(failed.Count>0)MessageBox.Show(dlg,string.Join("\n",failed.Take(6)));
    };
    populate();if(errors.Count>0)info.Text=errors.First();
    dlg.ShowDialog(this);
   }
   InvalidatePlan();status.Text="Backup manager closed. Scan to refresh.";
  }catch(Exception ex){Alert(ex.Message);}finally{busy=false;EnableUI();InvalidatePlan();}
 }
}
}
