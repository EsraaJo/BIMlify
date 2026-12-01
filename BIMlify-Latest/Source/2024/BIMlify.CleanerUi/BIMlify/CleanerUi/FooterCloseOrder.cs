using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class FooterCloseOrder
{
	internal const int RightInset = 18;

	internal const int ButtonGap = 12;

	private static readonly ConditionalWeakTable<Panel, object> Attached = new ConditionalWeakTable<Panel, object>();

	public static void Attach(Panel group)
	{
		Attached.GetValue(group, (Panel panel) =>
		{
			panel.VisibleChanged += (object sender, EventArgs args) =>
			{
				Queue(panel);
			};
			panel.SizeChanged += (object sender, EventArgs args) =>
			{
				Queue(panel);
			};
			Queue(panel);
			return new object();
		});
	}

	private static void Queue(Panel group)
	{
		if (!group.IsDisposed && group.IsHandleCreated && group.Visible)
		{
			group.BeginInvoke((Action)(() =>
			{
				MoveCloseRight(group);
			}));
		}
	}

	private static void MoveCloseRight(Panel group)
	{
		if (group.IsDisposed || group.Dock != DockStyle.Right)
		{
			return;
		}
		Button[] source = (from button2 in @group.Controls.OfType<Button>()
			where button2.Visible
			orderby button2.Left
			select button2).ToArray();
		Button close = source.FirstOrDefault((Button button2) => string.Equals(button2.Text.Trim(), "Close", StringComparison.OrdinalIgnoreCase));
		if (close == null || group.Parent == null)
		{
			return;
		}
		Button[] source2 = source.Where((Button button2) => button2.Top == close.Top && button2.Dock == DockStyle.None).ToArray();
		if (!source2.Contains(close))
		{
			return;
		}
		int right = source2.Last().Right;
		int val = Math.Min(group.ClientSize.Width, group.Parent.ClientSize.Width - group.Left - 18);
		int num = Math.Max(right, val);
		if (source2.Last() == close && num == right)
		{
			return;
		}
		Button[] array = source2.Where((Button button2) => button2 != close).Concat(new Button[1] { close }).ToArray();
		int num2 = 12;
		if (array.Length > 1)
		{
			num2 = Math.Min(num2, Math.Max(0, (num - array.Sum((Button button2) => button2.Width)) / (array.Length - 1)));
		}
		for (int num3 = array.Length - 1; num3 >= 0; num3--)
		{
			Button button = array[num3];
			button.Left = num - button.Width;
			num = button.Left - num2;
		}
	}
}
