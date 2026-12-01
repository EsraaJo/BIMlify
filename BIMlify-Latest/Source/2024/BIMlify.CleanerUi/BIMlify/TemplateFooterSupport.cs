using System;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
namespace BIMlify {
 public static class TemplateFooterSupport {
  static readonly Font ScheduleBody=new Font("Segoe UI",7.8f);
  static readonly Font ScheduleHeader=new Font("Segoe UI",8.2f,FontStyle.Bold);
  class State { public bool Queued,Running; public Form Form; public Control Footer; public TabControl Tabs; public Button[] Buttons; public Control RefreshBar; public Label ApplyStatus,AuditStatus,Status,RenameStatus,AuditGridStatus; public Control OriginalFooter,RenameFrame,AuditFrame; public TabPage RenamePage,AuditPage; }
  static ConditionalWeakTable<Form,State> states=new ConditionalWeakTable<Form,State>();
  static System.Collections.Generic.IEnumerable<Control> All(Control root){foreach(Control c in root.Controls){yield return c;foreach(Control child in All(c))yield return child;}}
  static void FrameGrid(TabPage page,string frameName,Func<DataGridView,bool> match){
   var grid=All(page).OfType<DataGridView>().FirstOrDefault(match);
   if(grid==null||grid.Parent==null||grid.Parent.Name==frameName)return;
   var parent=grid.Parent;int index=parent.Controls.GetChildIndex(grid);
   // The frame must fill the tab's working area.  Retaining the grid's previous
   // bounds caused the Rename grid to remain a narrow, fixed-size schedule.
   var frame=new Panel{Name=frameName,Dock=DockStyle.Fill,Anchor=AnchorStyles.None,Margin=Padding.Empty,BackColor=Color.White,Padding=new Padding(8),BorderStyle=BorderStyle.FixedSingle};
   parent.Controls.Remove(grid);parent.Controls.Add(frame);parent.Controls.SetChildIndex(frame,Math.Min(index,parent.Controls.Count-1));
   grid.Dock=DockStyle.Fill;grid.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;grid.Margin=Padding.Empty;
   frame.Controls.Add(grid);ApplyScheduleTheme(grid);
   frame.PerformLayout();parent.PerformLayout();frame.PerformLayout();
  }
  static void ApplyScheduleTheme(DataGridView grid){grid.ScrollBars=ScrollBars.Both;grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;grid.EnableHeadersVisualStyles=false;grid.BackgroundColor=Color.White;grid.BorderStyle=BorderStyle.None;grid.GridColor=Color.FromArgb(220,224,229);grid.RowHeadersVisible=false;grid.ColumnHeadersHeight=Math.Max(grid.ColumnHeadersHeight,30);grid.RowTemplate.Height=28;grid.Font=ScheduleBody;grid.ColumnHeadersDefaultCellStyle.Font=ScheduleHeader;grid.ColumnHeadersDefaultCellStyle.BackColor=Color.FromArgb(247,247,245);grid.ColumnHeadersDefaultCellStyle.ForeColor=Color.FromArgb(55,67,79);grid.ColumnHeadersDefaultCellStyle.SelectionBackColor=grid.ColumnHeadersDefaultCellStyle.BackColor;grid.ColumnHeadersDefaultCellStyle.SelectionForeColor=Color.FromArgb(55,67,79);grid.ColumnHeadersDefaultCellStyle.WrapMode=DataGridViewTriState.False;grid.DefaultCellStyle.BackColor=Color.White;grid.DefaultCellStyle.ForeColor=Color.FromArgb(55,67,79);grid.DefaultCellStyle.SelectionBackColor=Color.FromArgb(255,240,201);grid.DefaultCellStyle.SelectionForeColor=Color.FromArgb(55,67,79);grid.DefaultCellStyle.Padding=new Padding(3,2,3,2);grid.DefaultCellStyle.WrapMode=DataGridViewTriState.False;grid.AlternatingRowsDefaultCellStyle.BackColor=Color.FromArgb(250,251,252);grid.AlternatingRowsDefaultCellStyle.ForeColor=Color.FromArgb(55,67,79);grid.AlternatingRowsDefaultCellStyle.SelectionBackColor=Color.FromArgb(255,240,201);grid.AlternatingRowsDefaultCellStyle.SelectionForeColor=Color.FromArgb(55,67,79);grid.AlternatingRowsDefaultCellStyle.WrapMode=DataGridViewTriState.False;}
  static void StyleScheduleStatus(Label label){label.AutoSize=false;label.Dock=DockStyle.Top;label.Height=28;label.Margin=Padding.Empty;label.Padding=new Padding(4,0,4,4);label.TextAlign=ContentAlignment.MiddleLeft;label.Font=new Font("Segoe UI",8f);label.ForeColor=Color.FromArgb(105,117,129);label.AutoEllipsis=true;}
  public static void Attach(Form form){
   if(form==null || form.IsDisposed || states.TryGetValue(form,out var existing))return;
   var tabs=All(form).OfType<TabControl>().FirstOrDefault(t=>t.TabPages.Cast<TabPage>().Any(p=>p.Text=="Rename Templates"));
   var close=All(form).OfType<Button>().FirstOrDefault(b=>b.Text=="Close");
   if(tabs==null || close==null)return;
   Control footer=close.Parent;
   while(footer!=null && footer.Dock!=DockStyle.Bottom)footer=footer.Parent;
   if(footer==null)return;
   var buttons=All(form).OfType<Button>().Where(b=>new[]{"Select All","Clear","Clear Selection","Import from RVT","Apply Template","Refresh Audit","Export CSV","Save Changes","Refresh List","Close"}.Contains(b.Text)).ToArray();
   var refresh=buttons.FirstOrDefault(b=>b.Text=="Refresh List");
   var save=buttons.FirstOrDefault(b=>b.Text=="Save Changes");
   State state=new State{Form=form,Footer=footer,Tabs=tabs,Buttons=buttons,RefreshBar=refresh==null?null:refresh.Parent};
   state.ApplyStatus=All(footer).OfType<Label>().FirstOrDefault(l=>l.Text.IndexOf("compatible",StringComparison.OrdinalIgnoreCase)>=0||l.Text.StartsWith("Select a template",StringComparison.OrdinalIgnoreCase));
   state.AuditStatus=All(footer).OfType<Label>().FirstOrDefault(l=>l!=state.ApplyStatus&&l.Text.IndexOf("audit",StringComparison.OrdinalIgnoreCase)>=0);
   var oldFooter=footer;
   var footerParent=oldFooter.Parent??form;
   int originalIndex=footerParent.Controls.GetChildIndex(oldFooter);
   var replacement=new Panel{Name="BIMlifyTemplatesFooter",Dock=DockStyle.Bottom,Height=64,BackColor=Color.FromArgb(216,221,227)};
   oldFooter.Visible=false;
   footerParent.Controls.Add(replacement);footerParent.Controls.SetChildIndex(replacement,Math.Min(originalIndex,footerParent.Controls.Count-1));
   footerParent.Controls.Remove(oldFooter);
   state.OriginalFooter=oldFooter;state.Footer=replacement;footer=replacement;
   state.Status=new Label{AutoEllipsis=true,ForeColor=Color.FromArgb(148,151,154),Font=new Font("Segoe UI",7f),TextAlign=ContentAlignment.MiddleLeft};
   footer.Controls.Add(state.Status);
   if(state.ApplyStatus!=null)state.ApplyStatus.TextChanged+=(sender,args)=>Queue(state);
   if(state.AuditStatus!=null)state.AuditStatus.TextChanged+=(sender,args)=>Queue(state);
   var renamePage=tabs.TabPages.Cast<TabPage>().First(p=>p.Text=="Rename Templates");
   FrameGrid(renamePage,"BIMlifyRenameTemplateFrame",g=>g.Columns.Cast<DataGridViewColumn>().Any(c=>c.HeaderText=="Current template name")&&g.Columns.Cast<DataGridViewColumn>().Any(c=>c.HeaderText=="New template name"));
   var auditPage=tabs.TabPages.Cast<TabPage>().FirstOrDefault(p=>p.Text=="Template Audit");
   if(auditPage!=null)FrameGrid(auditPage,"BIMlifyTemplateAuditFrame",g=>g.Columns.Cast<DataGridViewColumn>().Any(c=>c.HeaderText=="Current template")&&g.Columns.Cast<DataGridViewColumn>().Any(c=>c.HeaderText=="Finding"));
   state.RenamePage=renamePage;state.RenameFrame=All(renamePage).FirstOrDefault(c=>c.Name=="BIMlifyRenameTemplateFrame");
   state.RenameStatus=All(renamePage).OfType<Label>().FirstOrDefault(l=>l.Dock==DockStyle.Bottom);
   var renameToolbar=All(renamePage).OfType<FlowLayoutPanel>().FirstOrDefault(p=>p.Controls.OfType<Button>().Any(b=>b.Text=="Refresh List"));
   if(renameToolbar!=null)renameToolbar.Visible=false;
   if(state.RenameStatus!=null){StyleScheduleStatus(state.RenameStatus);state.RenameStatus.Dock=DockStyle.Top;state.RenameStatus.Height=36;state.RenameStatus.Padding=new Padding(6,4,6,4);state.RenameStatus.BringToFront();state.RenameStatus.Parent.PerformLayout();}
   state.AuditPage=auditPage;state.AuditFrame=auditPage==null?null:All(auditPage).FirstOrDefault(c=>c.Name=="BIMlifyTemplateAuditFrame");
   if(auditPage!=null){state.AuditGridStatus=All(auditPage).OfType<Label>().FirstOrDefault(l=>l.Dock==DockStyle.Bottom);if(state.AuditGridStatus!=null){StyleScheduleStatus(state.AuditGridStatus);state.AuditGridStatus.Dock=DockStyle.Top;state.AuditGridStatus.Height=36;state.AuditGridStatus.Padding=new Padding(6,4,6,4);state.AuditGridStatus.BringToFront();state.AuditGridStatus.Parent.PerformLayout();}foreach(var label in All(auditPage).OfType<Label>().Where(l=>l.Text=="Expected template")){label.Font=new Font("Segoe UI",8f);label.ForeColor=Color.FromArgb(105,117,129);label.Margin=new Padding(6,9,8,0);}}
   form.FormClosed+=(sender,args)=>oldFooter.Dispose();
   states.Add(form,state);
   var type=typeof(TemplateFooterSupport).Assembly.GetType("BIMlify.CleanerUi.FooterLayoutSupport");
   if(type==null)type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("BIMlify.CleanerUi.FooterLayoutSupport")).FirstOrDefault(t=>t!=null);
   if(type!=null)type.GetMethod("ExcludeDashboardFooter",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{footer});
   if(refresh!=null && save!=null){
    refresh.Font=save.Font;refresh.FlatStyle=save.FlatStyle;refresh.BackColor=save.BackColor;refresh.ForeColor=save.ForeColor;
    refresh.UseVisualStyleBackColor=save.UseVisualStyleBackColor;refresh.FlatAppearance.BorderColor=save.FlatAppearance.BorderColor;refresh.FlatAppearance.BorderSize=save.FlatAppearance.BorderSize;
    var primary=refresh.GetType().GetProperty("Primary",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
    var source=save.GetType().GetProperty("Primary",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
    if(primary!=null && source!=null)primary.SetValue(refresh,source.GetValue(save,null),null);
   }
   var previousContainers=buttons.Select(b=>b.Parent).Where(p=>p!=null&&p!=footer).Distinct().ToArray();
   foreach(var b in buttons){footer.Controls.Add(b);b.BringToFront();b.Dock=DockStyle.None;b.Anchor=AnchorStyles.Top|AnchorStyles.Right;b.LocationChanged+=(s,e)=>Queue(state);b.SizeChanged+=(s,e)=>Queue(state);b.VisibleChanged+=(s,e)=>Queue(state);}
   foreach(var oldContainer in previousContainers)if(oldContainer is Panel && oldContainer.Controls.Count==0)oldContainer.Visible=false;
   if(state.RefreshBar is FlowLayoutPanel)state.RefreshBar.Visible=false;
   form.Shown+=(s,e)=>Queue(state);form.Resize+=(s,e)=>Queue(state);footer.SizeChanged+=(s,e)=>Queue(state);tabs.SelectedIndexChanged+=(s,e)=>Queue(state);renamePage.Resize+=(s,e)=>Queue(state);
   Queue(state);
  }
  public static void Refresh(Form form){State state;if(states.TryGetValue(form,out state))Queue(state);}
  static void Queue(State state){
   if(state.Running||state.Queued||state.Form.IsDisposed||!state.Form.IsHandleCreated)return;
   state.Queued=true;state.Form.BeginInvoke(new System.Windows.Forms.MethodInvoker(()=>{state.Queued=false;if(!state.Form.IsDisposed)Layout(state);}));
  }
  static void Layout(State s){s.Running=true;try{
   string tab=s.Tabs.SelectedTab==null?"":s.Tabs.SelectedTab.Text;
   LayoutSchedule(s.RenamePage,s.RenameStatus,s.RenameFrame);
   LayoutSchedule(s.AuditPage,s.AuditGridStatus,s.AuditFrame);
   string[] names=tab=="Template Audit"?new[]{"Refresh Audit","Export CSV","Close"}:tab=="Rename Templates"?new[]{"Refresh List","Save Changes","Close"}:new[]{"Select All","Clear Selection","Import from RVT","Apply Template","Close"};
   foreach(var b in s.Buttons)b.Visible=names.Contains(b.Text) || (b.Text=="Clear" && names.Contains("Clear Selection"));
   int right=s.Footer.ClientSize.Width-18;
   for(int i=names.Length-1;i>=0;i--){string name=names[i];var b=s.Buttons.FirstOrDefault(x=>x.Text==name || (name=="Clear Selection" && x.Text=="Clear"));if(b==null)continue;
    b.Dock=DockStyle.None;b.Anchor=AnchorStyles.Top|AnchorStyles.Right;
    b.SetBounds(right-b.Width,Math.Max(0,(s.Footer.ClientSize.Height-30)/2),b.Width,30);right=b.Left-12;
   }
   if(s.ApplyStatus!=null)s.ApplyStatus.Visible=false; if(s.AuditStatus!=null)s.AuditStatus.Visible=false;
   var activeStatus=tab=="Template Audit"?s.AuditStatus:s.ApplyStatus;
   s.Status.Visible=tab!="Rename Templates";s.Status.Text=activeStatus==null?"":activeStatus.Text;
   s.Status.SetBounds(14,0,Math.Max(40,right-26),s.Footer.ClientSize.Height);
  }finally{s.Running=false;}}
  static void LayoutSchedule(TabPage page,Label label,Control frame){if(page==null||frame==null)return;frame.Dock=DockStyle.Fill;frame.Anchor=AnchorStyles.None;frame.Margin=Padding.Empty;var grid=frame.Controls.OfType<DataGridView>().FirstOrDefault();if(grid!=null){grid.Dock=DockStyle.Fill;grid.Anchor=AnchorStyles.None;grid.ScrollBars=ScrollBars.Both;}if(label!=null){label.Dock=DockStyle.Top;label.BringToFront();}frame.SendToBack();page.PerformLayout();}
 }
}
