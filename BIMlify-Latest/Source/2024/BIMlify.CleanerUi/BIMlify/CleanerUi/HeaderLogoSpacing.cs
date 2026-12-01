using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal static class HeaderLogoSpacing
{
	private static readonly ConditionalWeakTable<Form, Action> Attached = new ConditionalWeakTable<Form, Action>();

	private static IEnumerable<Control> All(Control parent)
	{
		foreach (Control child in parent.Controls)
		{
			yield return child;
			foreach (Control item in All(child))
			{
				yield return item;
			}
		}
	}

	internal static void Refresh(Form form)
	{
		if (Attached.TryGetValue(form, out var value))
		{
			value();
		}
	}

	internal static void Attach(Form form)
	{
		if (Attached.TryGetValue(form, out var _))
		{
			Refresh(form);
			return;
		}
		bool queued = false;
		Attached.Add(form, Queue);
		form.Shown += (object sender, EventArgs args) =>
		{
			Queue();
		};
		form.Resize += (object sender, EventArgs args) =>
		{
			Queue();
		};
		Queue();
		void Normalize()
		{
			if (!form.IsDisposed)
			{
				PictureBox[] array = (from picture in All(form).OfType<PictureBox>()
					where picture.Image != null
					select picture).ToArray();
				foreach (PictureBox pictureBox in array)
				{
					Control parent = pictureBox.Parent;
					if (parent != null)
					{
						double num2 = (double)form.DeviceDpi / 96.0;
						if (parent.Dock == DockStyle.Right && Math.Abs((double)parent.Width - 132.0 * num2) < 5.0 && Math.Abs((double)pictureBox.Width - 108.0 * num2) < 5.0 && parent.Parent != null && parent.Parent.Controls.OfType<Label>().Any())
						{
							Control parent2 = parent.Parent;
							int num3 = (int)Math.Round(24.0 * (double)form.DeviceDpi / 96.0);
							int num4 = parent.Width - pictureBox.Right;
							Padding padding = parent2.Padding;
							parent2.Padding = new Padding(padding.Left, padding.Top, Math.Max(0, num3 - num4), padding.Bottom);
						}
						else if (Math.Abs((double)pictureBox.Width - 40.0 * num2) < 3.0 && Math.Abs((double)pictureBox.Height - 52.0 * num2) < 3.0 && (pictureBox.Anchor & AnchorStyles.Right) != 0)
						{
							pictureBox.Left = Math.Max(0, parent.ClientSize.Width - pictureBox.Width - (int)Math.Round(24.0 * (double)form.DeviceDpi / 96.0));
						}
					}
				}
			}
		}
		void Queue()
		{
			if (queued || form.IsDisposed || !form.IsHandleCreated)
			{
				return;
			}
			queued = true;
			try
			{
				form.BeginInvoke((Action)(() =>
				{
					queued = false;
					Normalize();
				}));
			}
			catch (InvalidOperationException)
			{
				queued = false;
			}
		}
	}
}
