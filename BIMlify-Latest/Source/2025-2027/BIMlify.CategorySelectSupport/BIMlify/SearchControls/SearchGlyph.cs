using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BIMlify.SearchControls;

internal sealed class SearchGlyph : NativeWindow
{
	private readonly TextBox _box;

	private int IconSize => Math.Max(8, Math.Min(15, _box.ClientSize.Height / 2));

	private SearchGlyph(TextBox box)
	{
		_box = box;
		box.HandleCreated += (object sender, EventArgs args) =>
		{
			Connect();
		};
		box.HandleDestroyed += (object sender, EventArgs args) =>
		{
			ReleaseHandle();
		};
		box.SizeChanged += (object sender, EventArgs args) =>
		{
			ApplyMargin();
		};
		if (box.IsHandleCreated)
		{
			Connect();
		}
	}

	internal static void Attach(TextBox box)
	{
		new SearchGlyph(box);
	}

	private void Connect()
	{
		AssignHandle(_box.Handle);
		ApplyMargin();
	}

	private void ApplyMargin()
	{
		if (!(Handle == IntPtr.Zero))
		{
			SendMessage(Handle, 211, (IntPtr)1, (IntPtr)(IconSize + 12));
			_box.Invalidate();
		}
	}

	protected override void WndProc(ref Message message)
	{
		base.WndProc(ref message);
		if (message.Msg != 15 || Handle == IntPtr.Zero)
		{
			return;
		}
		int iconSize = IconSize;
		float num = (float)iconSize * 0.69f;
		float num2 = (float)(_box.ClientSize.Height - iconSize) / 2f;
		using Graphics graphics = Graphics.FromHwnd(Handle);
		using Pen pen = new Pen(Color.FromArgb(204, 158, 54), 1f);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.DrawEllipse(pen, 6f, num2, num, num);
		graphics.DrawLine(pen, 6f + num * 0.84f, num2 + num * 0.84f, 6 + iconSize, num2 + (float)iconSize);
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);
}
