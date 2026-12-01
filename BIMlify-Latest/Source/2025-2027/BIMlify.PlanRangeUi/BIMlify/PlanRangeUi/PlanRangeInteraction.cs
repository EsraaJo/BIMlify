using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace BIMlify.PlanRangeUi;

public static class PlanRangeInteraction
{
	private sealed class WindowOwner : IWin32Window
	{
		private readonly IntPtr _handle;

		public IntPtr Handle => _handle;

		public WindowOwner(IntPtr handle)
		{
			_handle = handle;
		}
	}

	private static IntPtr _mainWindowHandle;

	private static readonly HashSet<Form> DeferredForms = new HashSet<Form>();

	private static readonly HashSet<Form> ModelessForms = new HashSet<Form>();

	public static void SetMainWindowHandle(IntPtr handle)
	{
		if (handle == IntPtr.Zero)
		{
			throw new InvalidOperationException("Revit did not provide a main-window handle.");
		}
		_mainWindowHandle = handle;
	}

	public static DialogResult ShowOwnedDialog(Form form)
	{
		return ShowOwnedDialog(form, _mainWindowHandle);
	}

	public static DialogResult ShowOwnedDialog(Form form, IntPtr ownerHandle)
	{
		if (form == null || form.IsDisposed)
		{
			throw new ArgumentNullException("form");
		}
		if (ownerHandle == IntPtr.Zero)
		{
			throw new InvalidOperationException("Revit did not provide a valid main-window handle for the Plan View Range dialog.");
		}
		return form.ShowDialog(new WindowOwner(ownerHandle));
	}

	public static void ShowOwnedDialogDeferred(Form form, IntPtr ownerHandle)
	{
		if (form == null || form.IsDisposed)
		{
			throw new ArgumentNullException("form");
		}
		if (ownerHandle == IntPtr.Zero)
		{
			throw new InvalidOperationException("Revit did not provide a valid main-window handle for the Plan View Range dialog.");
		}
		IntPtr handle = form.Handle;
		lock (DeferredForms)
		{
			DeferredForms.Add(form);
		}
		form.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
		{
			try
			{
				if (!form.IsDisposed)
				{
					form.ShowDialog(new WindowOwner(ownerHandle));
				}
			}
			catch (Exception ex)
			{
				MessageBox.Show("Plan View Range could not display.\r\n\r\n" + ex.Message, "BIMlify — Plan View Range", MessageBoxButtons.OK, MessageBoxIcon.Hand);
			}
			finally
			{
				lock (DeferredForms)
				{
					DeferredForms.Remove(form);
				}
				if (!form.IsDisposed)
				{
					form.Dispose();
				}
			}
		}));
	}

	public static void ShowOwnedModelessDialog(Form form, IntPtr ownerHandle)
	{
		if (form == null || form.IsDisposed)
		{
			throw new ArgumentNullException("form");
		}
		if (ownerHandle == IntPtr.Zero)
		{
			throw new InvalidOperationException("Revit did not provide a valid main-window handle for the Plan View Range window.");
		}
		IntPtr handle = form.Handle;
		lock (ModelessForms)
		{
			ModelessForms.Add(form);
		}
		form.FormClosed += delegate
		{
			lock (ModelessForms)
			{
				ModelessForms.Remove(form);
			}
		};
		try
		{
			form.Show(new WindowOwner(ownerHandle));
		}
		catch
		{
			lock (ModelessForms)
			{
				ModelessForms.Remove(form);
			}
			throw;
		}
	}

	public static void Attach(Form form)
	{
		try
		{
			if (form == null || form.IsDisposed)
			{
				return;
			}
			Control preview = All(form).FirstOrDefault((Control c) => c.GetType().Name == "PlanRangePreview");
			if (preview == null || preview.Parent == null || !(preview.Parent is Panel))
			{
				return;
			}
			Panel panel = (Panel)preview.Parent;
			if (panel.Controls.OfType<Panel>().Any((Panel p) => p.Name == "PlanRangeSchematicViewport"))
			{
				return;
			}
			Panel panel2 = panel.Controls.OfType<Panel>().FirstOrDefault((Panel p) => p.Dock == DockStyle.Bottom && p.Height >= 38);
			if (panel2 == null)
			{
				return;
			}
			Label label = panel2.Controls.OfType<Label>().FirstOrDefault();
			Button[] array = panel2.Controls.OfType<Button>().ToArray();
			foreach (Button button in array)
			{
				panel2.Controls.Remove(button);
				button.Dispose();
			}
			if (label != null)
			{
				label.Width = Math.Max(80, panel2.ClientSize.Width - label.Left - 8);
			}
			Panel viewport = new Panel();
			viewport.Name = "PlanRangeSchematicViewport";
			viewport.Dock = DockStyle.Fill;
			viewport.BackColor = Color.White;
			viewport.Margin = Padding.Empty;
			viewport.Padding = Padding.Empty;
			panel.Controls.Remove(preview);
			preview.Dock = DockStyle.None;
			preview.Location = Point.Empty;
			preview.TabStop = true;
			preview.Cursor = Cursors.Hand;
			preview.Size = viewport.ClientSize;
			viewport.Controls.Add(preview);
			panel.Controls.Add(viewport);
			viewport.SendToBack();
			panel2.BringToFront();
			foreach (Label item in panel.Controls.OfType<Label>())
			{
				item.BringToFront();
			}
			FieldInfo zoom = preview.GetType().GetField("Zoom", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			viewport.Resize += delegate
			{
				if (!preview.IsDisposed)
				{
					preview.Size = viewport.ClientSize;
				}
			};
			bool dragging = false;
			Point originMouse = Point.Empty;
			Point originPreview = Point.Empty;
			MouseEventHandler value = (object sender, MouseEventArgs e) =>
			{
				if (e.Button == MouseButtons.Left)
				{
					dragging = true;
					originMouse = Control.MousePosition;
					originPreview = preview.Location;
					preview.Capture = true;
					preview.Cursor = Cursors.Hand;
				}
			};
			MouseEventHandler value2 = (object sender, MouseEventArgs e) =>
			{
				if (dragging)
				{
					Point mousePosition = Control.MousePosition;
					preview.Location = new Point(originPreview.X + mousePosition.X - originMouse.X, originPreview.Y + mousePosition.Y - originMouse.Y);
				}
			};
			MouseEventHandler value3 = (object sender, MouseEventArgs e) =>
			{
				if (dragging)
				{
					dragging = false;
					preview.Capture = false;
				}
			};
			preview.MouseDown += value;
			viewport.MouseDown += value;
			preview.MouseMove += value2;
			viewport.MouseMove += value2;
			preview.MouseUp += value3;
			viewport.MouseUp += value3;
			MouseEventHandler value4 = (object sender, MouseEventArgs e) =>
			{
				if (e.Delta == 0 || zoom == null || preview.IsDisposed)
				{
					return;
				}
				try
				{
					float num2 = Convert.ToSingle(zoom.GetValue(preview));
					float num3 = ((e.Delta > 0) ? 1.15f : 0.86956525f);
					zoom.SetValue(preview, Math.Max(0.35f, Math.Min(3f, num2 * num3)));
					preview.Invalidate();
				}
				catch
				{
				}
			};
			preview.MouseWheel += value4;
			viewport.MouseWheel += value4;
			viewport.MouseEnter += delegate
			{
				if (!preview.IsDisposed)
				{
					preview.Focus();
				}
			};
			form.Shown += delegate
			{
				try
				{
					preview.Location = Point.Empty;
					preview.Size = viewport.ClientSize;
					if (zoom != null)
					{
						zoom.SetValue(preview, 0.82f);
					}
					preview.Invalidate();
				}
				catch
				{
				}
			};
		}
		catch
		{
		}
	}

	private static IEnumerable<Control> All(Control root)
	{
		foreach (Control child in root.Controls)
		{
			yield return child;
			foreach (Control item in All(child))
			{
				yield return item;
			}
		}
	}
}
