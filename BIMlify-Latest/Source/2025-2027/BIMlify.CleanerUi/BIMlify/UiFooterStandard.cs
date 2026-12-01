using System;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
namespace BIMlify {public static class UiFooterStandard {
 static System.Collections.Generic.IEnumerable<Control> All(Control p){foreach(Control c in p.Controls){yield return c;foreach(Control x in All(c))yield return x;}}
 public static void Prepare(Form form){if(form==null||form.IsDisposed)return;foreach(var footer in All(form).OfType<FlowLayoutPanel>().Where(p=>p.Dock==DockStyle.Bottom&&p.Height>=40&&p.Height<=140).ToArray()){
 var buttons=footer.Controls.OfType<Button>().Where(b=>b.Visible).ToArray();if(buttons.Length==0||footer.Controls.Cast<Control>().Any(c=>c.Visible&&!(c is Button)))continue;
 var type=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("BIMlify.CleanerUi.FooterLayoutSupport")).FirstOrDefault(t=>t!=null);
 type?.GetMethod("ExcludeDashboardFooter",BindingFlags.Static|BindingFlags.NonPublic)?.Invoke(null,new object[]{footer});
 footer.FlowDirection=FlowDirection.RightToLeft;footer.WrapContents=false;footer.Padding=new Padding(0,Math.Max(0,(footer.ClientSize.Height-30)/2),18,0);
 var ordered=buttons.OrderByDescending(b=>b.Text.Trim()=="Close").ThenByDescending(b=>b.Left).ToArray();
 for(int i=0;i<ordered.Length;i++){var b=ordered[i];b.Height=30;b.Margin=new Padding(i==ordered.Length-1?0:12,0,0,0);if(footer.Controls.GetChildIndex(b)!=i)footer.Controls.SetChildIndex(b,i);}
 }}
}}
