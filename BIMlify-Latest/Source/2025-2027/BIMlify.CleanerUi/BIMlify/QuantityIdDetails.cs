using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows.Forms;
using BIMlify.CleanerUi;
namespace BIMlify {
 public static class QuantityIdDetails {
  static ConditionalWeakTable<Control,object> attached=new ConditionalWeakTable<Control,object>();
  static BindingFlags flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
  public static void Attach(Control suite){
   if(suite==null||suite.IsDisposed||attached.TryGetValue(suite,out var marker))return;
   if(Convert.ToString(suite.GetType().GetField("_standaloneTool",flags)?.GetValue(suite))!="Quantity Reports")return;
   var grid=suite.GetType().GetField("_grid",flags)?.GetValue(suite) as DataGridView;
   if(grid==null||!grid.Columns.Contains("Id"))return;
   attached.Add(suite,new object());
   var column=grid.Columns["Id"];
   foreach (var name in new[] { "Category", "Element", "Finding", "Details" })
   {
    grid.Columns[name].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
   }
   bool sizing=false; Action sizeId=()=>{if(sizing||grid.IsDisposed)return;sizing=true;try{column.HeaderText="IDs";column.AutoSizeMode=DataGridViewAutoSizeColumnMode.None;column.MinimumWidth=48;column.Width=56;}finally{sizing=false;}};
   grid.ColumnWidthChanged+=(s,e)=>{if(e.Column==column)sizeId();}; grid.Layout+=(s,e)=>sizeId(); sizeId();
   column.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;
   column.DefaultCellStyle.BackColor=Color.FromArgb(250,230,168);
   column.DefaultCellStyle.SelectionBackColor=Color.FromArgb(250,230,168);
   column.ToolTipText="Click the three dots to view the element IDs in this group.";
   grid.CellFormatting+=(s,e)=>{if(e.RowIndex>=0&&grid.Columns[e.ColumnIndex].Name=="Id"){
    e.Value="\u2026";e.FormattingApplied=true;e.CellStyle.Alignment=DataGridViewContentAlignment.MiddleCenter;e.CellStyle.BackColor=Color.FromArgb(250,230,168);e.CellStyle.SelectionBackColor=Color.FromArgb(250,230,168);
   }};
   grid.CellToolTipTextNeeded+=(s,e)=>{if(e.RowIndex>=0&&grid.Columns[e.ColumnIndex].Name=="Id")e.ToolTipText="View contributing element IDs";};
   grid.CellClick+=(s,e)=>{if(e.RowIndex>=0&&e.ColumnIndex>=0&&grid.Columns[e.ColumnIndex].Name=="Id")Show(suite,grid.Rows[e.RowIndex]);};
   grid.KeyDown+=(s,e)=>{if((e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space)&&grid.CurrentCell!=null&&grid.CurrentCell.OwningColumn.Name=="Id"){
    Show(suite,grid.CurrentCell.OwningRow);e.Handled=true;e.SuppressKeyPress=true;
   }};
  }
  public static string Header(string text,Control suite){return Convert.ToString(suite.GetType().GetField("_standaloneTool",flags)?.GetValue(suite))=="Quantity Reports" && (text=="Revit Element ID"||text=="Revit Element IDs"||text=="ID"||text=="IDs")?"IDs":text;}
  public static List<string> ParseIds(string raw){return (raw??"").Split(new[]{';',','},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>long.TryParse(x,NumberStyles.Integer,CultureInfo.InvariantCulture,out var id)&&id>0).Distinct(StringComparer.Ordinal).ToList();}
  static string Value(DataGridViewRow row,string name){return row.DataGridView.Columns.Contains(name)?Convert.ToString(row.Cells[name].Value)??"":"";}
  static string Quote(string text){return "\""+(text??"").Replace("\"","\"\"")+"\"";}
  public static string BuildCsv(IEnumerable<string> ids,string group,string item,string finding){
   var lines=new List<string>{"Revit Element ID,Group,Report Item,Finding"};
   lines.AddRange(ids.Select(id=>string.Join(",",new[]{id,group,item,finding}.Select(Quote))));return string.Join("\r\n",lines)+"\r\n";
  }
  public static bool RequestLocate(Control suite,List<string> selected,Action<string> report){
   try{
    var handler=suite.GetType().GetField("_handler",flags)?.GetValue(suite);
    var request=handler?.GetType().GetMethod("Request",flags);
    Type outer=suite.GetType().DeclaringType;
    var externalEvent=outer?.GetField("_externalEvent",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic)?.GetValue(null);
    var raise=externalEvent?.GetType().GetMethod("Raise",Type.EmptyTypes);
    if(request==null || raise==null){report("The Revit selection event is unavailable.");return false;}
    if(Convert.ToBoolean(externalEvent.GetType().GetProperty("IsPending")?.GetValue(externalEvent,null)??false)){
     report("Revit is completing another action. Try Locate Elements again.");return false;
    }
    request.Invoke(handler,new object[]{"Locate Selected Elements",null,selected,report});
    int result=Convert.ToInt32(raise.Invoke(externalEvent,null));
    if(result!=0 && result!=1){report("Revit is busy. Try Locate Elements again.");return false;}
    report("Locating "+selected.Count+" element(s)…");return true;
   }catch(Exception ex){report("Could not locate elements: "+(ex.InnerException??ex).Message);return false;}
  }
  public static Form BuildDetails(Control suite,DataGridViewRow row){
   var ids=ParseIds(Value(row,"Id"));string group=Value(row,"Category"),item=Value(row,"Element"),finding=Value(row,"Finding");
   Form details=DashboardEnhancements.CreateSettingsStyleDialog();details.Text="BIMlify — Quantity Element IDs";
   details.Size=new Size(690,480);details.MinimumSize=new Size(640,340);details.StartPosition=FormStartPosition.CenterParent;details.ShowInTaskbar=false;details.Font=new Font("Segoe UI",8.5f);
   var panel=new Panel{Dock=DockStyle.Fill,Padding=new Padding(16,14,16,10),BackColor=Color.FromArgb(238,241,245)};
   var title=new Label{Text=group+" — "+item,Dock=DockStyle.Top,Height=44,Padding=new Padding(0,0,0,12),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,ForeColor=Color.FromArgb(55,67,79),Font=new Font("Segoe UI",10f,FontStyle.Bold)};
   var elements=new DataGridView{Name="QuantityElementIds",Dock=DockStyle.Fill,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=true};
   ReportGridStyle.Apply(elements);elements.Columns.Add("Id","Revit element ID");elements.Columns.Add("Group","Group");elements.Columns.Add("ReportItem","Report item");
   elements.Rows.AddRange(ids.Select(id=>{var r=new DataGridViewRow();r.CreateCells(elements,id,group,item);return r;}).ToArray());
   // A fixed, full-width status band keeps the message legible regardless of its length.
   // Its symmetrical vertical inset gives the text equal space above and below.
   var statusHost=new Panel{Dock=DockStyle.Bottom,Height=46,Margin=Padding.Empty,Padding=new Padding(0,7,0,7),BackColor=Color.FromArgb(238,241,245)};
   var status=new Label{Dock=DockStyle.Fill,Margin=Padding.Empty,Padding=new Padding(2,0,2,0),Font=new Font("Segoe UI",8f),AutoEllipsis=false,ForeColor=Color.FromArgb(116,124,134),TextAlign=ContentAlignment.MiddleLeft,Text=ids.Count+" element ID(s). Select rows, then Locate Elements."};
   statusHost.Controls.Add(status);
   var footer=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=56,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(12),BackColor=Color.FromArgb(216,221,227),WrapContents=false};
   var close=DashboardEnhancements.CreateSettingsStyleButton("Close",DialogResult.Cancel);close.Click+=(s,e)=>details.Close();
   var export=DashboardEnhancements.CreateSettingsStyleButton("Export CSV",DialogResult.None);export.Width=110;export.Enabled=ids.Count>0;
   export.Click+=(s,e)=>{using(var picker=new SaveFileDialog{Filter="CSV files (*.csv)|*.csv",DefaultExt="csv",AddExtension=true,FileName="BIMlify_Quantity_Element_IDs.csv"}){
    if(picker.ShowDialog(details)!=DialogResult.OK)return;try{File.WriteAllText(picker.FileName,BuildCsv(ids,group,item,finding),new UTF8Encoding(true));status.Text="Exported "+ids.Count+" element ID(s).";}catch(Exception ex){status.Text="Export failed: "+ex.Message;}
   }};
   var locate=DashboardEnhancements.CreateSettingsStyleButton("Locate Elements",DialogResult.None);locate.Width=126;
   var clearSelection=DashboardEnhancements.CreateSettingsStyleButton("Clear Selection",DialogResult.None);clearSelection.Width=126;
   clearSelection.Click+=(s,e)=>elements.ClearSelection();
   var selectAll=DashboardEnhancements.CreateSettingsStyleButton("Select All",DialogResult.None);selectAll.Width=92;
   selectAll.Click+=(s,e)=>elements.SelectAll();
   locate.Click+=(s,e)=>{var selected=elements.SelectedRows.Cast<DataGridViewRow>().Select(r=>Convert.ToString(r.Cells[0].Value)).ToList();if(selected.Count==0)return;
    RequestLocate(suite,selected,message=>{
     if(details.IsDisposed)return;
     if(message.StartsWith("Located ",StringComparison.Ordinal)){
      var support=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("BIMlify.QuantityLocateSupport")).FirstOrDefault(t=>t!=null);
      string outcome=Convert.ToString(support?.GetProperty("LastResult")?.GetValue(null,null));
      if(outcome=="NO_GEOMETRY"||outcome=="NOT_VISIBLE"){message="Selected IDs. No visible geometry is available in an open view.";locate.Visible=false;}
     }
     status.Text=message;
     if(!message.StartsWith("Locating ",StringComparison.Ordinal))details.BeginInvoke(new System.Windows.Forms.MethodInvoker(()=>{
      if(details.IsDisposed)return;var owner=suite.FindForm();if(owner!=null&&!owner.IsDisposed){owner.Show();owner.BringToFront();}details.Show();details.BringToFront();details.Activate();
     }));
    });
   };
   elements.SelectionChanged+=(s,e)=>locate.Enabled=elements.SelectedRows.Count>0;locate.Enabled=elements.SelectedRows.Count>0;
   footer.Controls.Add(close);footer.Controls.Add(export);footer.Controls.Add(locate);footer.Controls.Add(clearSelection);footer.Controls.Add(selectAll);panel.Controls.Add(elements);panel.Controls.Add(statusHost);panel.Controls.Add(title);details.Controls.Add(panel);details.Controls.Add(footer);details.CancelButton=close;
   DashboardEnhancements.AddSettingsStyleTitleBar(details);DashboardEnhancements.ApplySettingsStyleWindowCorners(details);details.FormClosed+=(s,e)=>{var owner=suite.FindForm();if(owner!=null&&!owner.IsDisposed){owner.Show();owner.BringToFront();owner.Activate();}};return details;
  }
  static void Show(Control suite,DataGridViewRow row){if(suite.IsDisposed)return;var details=BuildDetails(suite,row);details.Show(suite.FindForm());}
 }
}
