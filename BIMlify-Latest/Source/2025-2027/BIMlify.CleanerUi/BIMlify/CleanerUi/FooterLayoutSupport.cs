using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class FooterLayoutSupport
{
	private sealed class State
	{
		internal bool Queued;

		internal bool Running;
	}

	private static readonly ConditionalWeakTable<Form, State> Forms = new ConditionalWeakTable<Form, State>();

	private static readonly ConditionalWeakTable<Control, object> Controls = new ConditionalWeakTable<Control, object>();

	private static readonly ConditionalWeakTable<Control, object> DashboardFooters = new ConditionalWeakTable<Control, object>();

	private static readonly Font StatusFont = new Font("Segoe UI", 7f, FontStyle.Regular);

#if BIMLIFY_REVIT2027
	private static readonly Color FooterGold = Color.FromArgb(214, 171, 61);
#endif

	internal static void ExcludeDashboardFooter(Control footer)
	{
		if (footer != null)
		{
			DashboardFooters.GetValue(footer, (Control _) => new object());
		}
	}

	public static void ApplyStatusStyle(Label label)
	{
		label.Font = StatusFont;
		label.ForeColor = Color.FromArgb(148, 151, 154);
		label.RightToLeft = RightToLeft.No;
		label.TextAlign = ContentAlignment.MiddleLeft;
		label.UseCompatibleTextRendering = false;
		label.AutoEllipsis = true;
	}

	private static IEnumerable<Control> All(Control control)
	{
		foreach (Control child in control.Controls)
		{
			yield return child;
			foreach (Control item in All(child))
			{
				yield return item;
			}
		}
	}

	private static bool IsClose(Button button)
	{
		return string.Equals((button.Text ?? "").Replace("&", "").Trim(), "Close", StringComparison.OrdinalIgnoreCase);
	}

	public static void Attach(Form form)
	{
		if (form != null && !form.IsDisposed && !Forms.TryGetValue(form, out var _))
		{
			Forms.Add(form, new State());
			Watch(form, form);
			form.Shown += (object sender, EventArgs args) =>
			{
				Queue(form);
			};
			form.Resize += (object sender, EventArgs args) =>
			{
				Queue(form);
			};
			Queue(form);
		}
	}

	public static Color FooterSurface(Form form)
	{
		Point point = form.PointToScreen(new Point(Math.Max(0, form.ClientSize.Width - 4), Math.Max(0, form.ClientSize.Height - 4)));
		Color color = (from panel in All(form).OfType<Panel>()
			where panel.Visible && panel.Dock == DockStyle.Bottom && panel.Height >= 40 && panel.Height <= 140 && panel.RectangleToScreen(panel.ClientRectangle).Contains(point)
			select panel.BackColor).LastOrDefault((Color color2) => color2.A == byte.MaxValue);
		return (color.A == byte.MaxValue) ? color : form.BackColor;
	}

	private static void Watch(Control control, Form form)
	{
		if (Controls.TryGetValue(control, out var _))
		{
			return;
		}
		Controls.Add(control, new object());
		control.ControlAdded += (object sender, ControlEventArgs args) =>
		{
			Watch(args.Control, form);
			HeaderLogoSpacing.Refresh(form);
			Queue(form);
		};
		control.VisibleChanged += (object sender, EventArgs args) =>
		{
			Queue(form);
		};
		foreach (Control control2 in control.Controls)
		{
			Watch(control2, form);
		}
	}

	private static void Queue(Form form)
	{
		if (form.IsDisposed || !form.IsHandleCreated || !Forms.TryGetValue(form, out var state) || state.Queued || state.Running)
		{
			return;
		}
		state.Queued = true;
		try
		{
			form.BeginInvoke((Action)(() =>
			{
				state.Queued = false;
				if (!form.IsDisposed)
				{
					Layout(form, state);
				}
			}));
		}
		catch (InvalidOperationException)
		{
			state.Queued = false;
		}
	}

	private static void Layout(Form form, State state)
	{
        BIMlify.UiFooterStandard.Prepare(form);
		state.Running = true;
		try
		{
			Panel[] array = (from panel in All(form).OfType<Panel>()
				where panel.Visible && panel.Dock == DockStyle.Bottom && panel.Height >= 40 && panel.Height <= 140 && !DashboardFooters.TryGetValue(panel, out var _)
				select panel).ToArray();
#if BIMLIFY_REVIT2027
			foreach (Panel footer in array)
			{
				EnsureGoldFooterBottomBorder(footer);
			}
#endif
			foreach (Panel footer in array)
			{
				Label[] array2 = (from label4 in All(footer).OfType<Label>()
					where label4.Visible
					select label4).ToArray();
				Label[] array3 = array2;
				foreach (Label label in array3)
				{
					ApplyStatusStyle(label);
				}
				Button[] source = (from button5 in All(footer).OfType<Button>()
					where button5.Visible
					select button5).ToArray();
				Button close = source.FirstOrDefault(IsClose);
				if (close == null)
				{
					continue;
				}
				IGrouping<Control, Button>[] source2 = source.GroupBy(Group).ToArray();
				if (source2.Any((IGrouping<Control, Button> group) => !(group.Key is Button) && group.Any((Button button5) => button5.Parent != group.Key)))
				{
					continue;
				}
				Label[] array4 = array2;
				foreach (Label label2 in array4)
				{
					label2.Parent = footer;
					label2.AutoSize = false;
					label2.Anchor = AnchorStyles.Top | AnchorStyles.Left;
				}
				int num4 = footer.ClientSize.Width - 18;
				IGrouping<Control, Button>[] array5 = (from @group in source2
					orderby @group.Contains(close) descending, @group.Key.Left descending
					select @group).ToArray();
				int num5 = Array.FindIndex(array5, (IGrouping<Control, Button> group) => group.Key is Button button5 && string.Equals(button5.Text.Trim(), "Select All", StringComparison.OrdinalIgnoreCase));
				int num6 = Array.FindIndex(array5, (IGrouping<Control, Button> group) => group.Key is Button button5 && string.Equals(button5.Text.Trim(), "Clear Selection", StringComparison.OrdinalIgnoreCase));
				if (num5 >= 0 && num6 > num5)
				{
					IGrouping<Control, Button>[] array6 = array5;
					int num7 = num5;
					int num8 = num6;
					IGrouping<Control, Button> grouping = array5[num6];
					IGrouping<Control, Button> grouping2 = array5[num5];
					array6[num7] = grouping;
					array5[num8] = grouping2;
				}
				IGrouping<Control, Button>[] array7 = array5;
				foreach (IGrouping<Control, Button> grouping3 in array7)
				{
					Button[] array8 = grouping3.OrderByDescending(IsClose).ThenByDescending((Button button5) => button5.Left).ToArray();
					int num10 = Array.FindIndex(array8, (Button button5) => string.Equals(button5.Text.Trim(), "Select All", StringComparison.OrdinalIgnoreCase));
					int num11 = Array.FindIndex(array8, (Button button5) => string.Equals(button5.Text.Trim(), "Clear Selection", StringComparison.OrdinalIgnoreCase));
					if (num10 >= 0 && num11 > num10)
					{
						Button[] array9 = array8;
						int num8 = num10;
						int num7 = num11;
						Button button = array8[num11];
						Button button2 = array8[num10];
						array9[num8] = button;
						array8[num7] = button2;
					}
					int num12 = array8.Sum((Button button5) => button5.Width) + Math.Max(0, array8.Length - 1) * 12;
					int y = ((footer.Height >= 84) ? (footer.Height - 44) : Math.Max(0, (footer.ClientSize.Height - 30) / 2));
					if (grouping3.Key is Button button3)
					{
						button3.Dock = DockStyle.None;
						button3.Anchor = AnchorStyles.Top | AnchorStyles.Right;
						button3.SetBounds(num4 - num12, y, num12, 30);
					}
					else
					{
						Control key = grouping3.Key;
						key.Dock = DockStyle.None;
						key.Anchor = AnchorStyles.Top | AnchorStyles.Right;
						key.SetBounds(num4 - num12, y, num12, 32);
						if (key is FlowLayoutPanel flowLayoutPanel)
						{
							flowLayoutPanel.WrapContents = false;
							flowLayoutPanel.FlowDirection = FlowDirection.RightToLeft;
							flowLayoutPanel.Padding = Padding.Empty;
							for (int num13 = 0; num13 < array8.Length; num13++)
							{
								array8[num13].Margin = new Padding((num13 != array8.Length - 1) ? 12 : 0, 0, 0, 0);
								array8[num13].Height = 30;
								flowLayoutPanel.Controls.SetChildIndex(array8[num13], num13);
							}
						}
						else
						{
							int num14 = num12;
							Button[] array10 = array8;
							foreach (Button button4 in array10)
							{
								button4.Dock = DockStyle.None;
								button4.Anchor = AnchorStyles.Top | AnchorStyles.Left;
								button4.SetBounds(num14 - button4.Width, 0, button4.Width, 30);
								num14 = button4.Left - 12;
							}
						}
					}
					num4 -= num12 + 12;
				}
				Label[] array11 = (from label4 in footer.Controls.OfType<Label>()
					where label4.Visible
					orderby label4.Top
					select label4).ToArray();
				int num16 = ((footer.Height >= 84) ? (footer.Height - 50) : (footer.Height - 8));
				int num17 = ((array11.Length <= 1) ? num16 : Math.Min(18, num16 / array11.Length));
				int num18 = 4 + Math.Max(0, (num16 - num17 * array11.Length) / 2);
				for (int num19 = 0; num19 < array11.Length; num19++)
				{
					Label label3 = array11[num19];
					label3.Padding = Padding.Empty;
					label3.Dock = DockStyle.None;
					label3.SetBounds((footer.Height >= 84) ? 18 : 14, num18 + num19 * num17, (footer.Height >= 84) ? Math.Max(100, footer.Width - 36) : Math.Max(40, num4 - 22), num17);
				}
				Control Group(Button button5)
				{
					Control control = button5;
					while (control.Parent != null && control.Parent != footer)
					{
						control = control.Parent;
					}
					return control;
				}
			}
		}
		finally
		{
			state.Running = false;
		}
	}

#if BIMLIFY_REVIT2027
	private static void EnsureGoldFooterBottomBorder(Panel footer)
	{
		if (footer == null || footer.IsDisposed || footer.ClientSize.Width < 2 || footer.ClientSize.Height < 2)
		{
			return;
		}
		bool exists = footer.Controls.Cast<Control>().Any((Control control) => control.Visible && control.Height <= 2 && control.Top >= footer.ClientSize.Height - 2 && control.Left <= 1 && control.Right >= footer.ClientSize.Width - 1 && (control.BackColor.ToArgb() == FooterGold.ToArgb() || control.BackColor.ToArgb() == Color.FromArgb(204, 158, 54).ToArgb() || control.BackColor.ToArgb() == Color.FromArgb(198, 151, 42).ToArgb()));
		if (exists)
		{
			return;
		}
		Panel line = new Panel
		{
			Name = "BIMlifyFooterGoldBottomBorder",
			BackColor = FooterGold,
			Height = 1,
			Left = 0,
			Top = footer.ClientSize.Height - 1,
			Width = footer.ClientSize.Width,
			Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
			TabStop = false
		};
		footer.Controls.Add(line);
		line.BringToFront();
	}
#endif
}
