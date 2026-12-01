using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal static class ToolOwnerVisibility
{
	internal static void Attach(Form tool, IEnumerable<Form> windows, bool restoreHidden = false)
	{
		Form[] owners = windows.Where((Form window) => window != null && window != tool && !window.IsDisposed).Distinct().ToArray();
		HashSet<Form> restore = new HashSet<Form>(owners.Where((Form window) => restoreHidden || window.Visible));
		bool released = false;
		EventHandler keepBehind = (object sender, EventArgs args) =>
		{
			Form form2 = sender as Form;
			if (!released && !tool.IsDisposed && form2 != null && !form2.IsDisposed && form2.Visible)
			{
				form2.Hide();
			}
		};
		Form[] array = owners;
		foreach (Form form in array)
		{
			form.VisibleChanged += keepBehind;
			form.Hide();
		}
		tool.FormClosed += (object sender, FormClosedEventArgs args) =>
		{
			Release();
		};
		tool.Disposed += (object sender, EventArgs args) =>
		{
			Release();
		};
		void Release()
		{
			if (!released)
			{
				released = true;
				Form[] array2 = owners;
				foreach (Form form2 in array2)
				{
					form2.VisibleChanged -= keepBehind;
					if (restore.Contains(form2) && !form2.IsDisposed)
					{
						form2.BeginInvoke(new MethodInvoker(() =>
						{
							if (form2.IsDisposed) return;
							form2.Show();
							form2.BringToFront();
							form2.Activate();
							form2.Invalidate(true);
							form2.Update();
						}));
					}
				}
			}
		}
	}
}
