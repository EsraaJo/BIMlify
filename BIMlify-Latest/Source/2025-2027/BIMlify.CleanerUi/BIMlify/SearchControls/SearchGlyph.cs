using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BIMlify.SearchControls;

public sealed class SearchGlyph : NativeWindow
{
	private readonly TextBox _box;

	private readonly string _prompt;

	private readonly bool _drawIcon;

	private readonly bool _externalIcon;

	private static readonly Font PromptFont = new Font("Segoe UI", 8f);

	private static readonly ConditionalWeakTable<TextBox, SearchGlyph> Hooks = new ConditionalWeakTable<TextBox, SearchGlyph>();

	private int IconSize => Math.Max(8, Math.Min(15, _box.ClientSize.Height / 2));

	private SearchGlyph(TextBox box, string prompt, bool drawIcon, bool externalIcon)
	{
		SearchGlyph searchGlyph = this;
		_box = box;
		_prompt = prompt;
		_drawIcon = drawIcon;
		_externalIcon = externalIcon;
		box.HandleCreated += (object sender, EventArgs args) =>
		{
			searchGlyph.Connect();
		};
		box.HandleDestroyed += (object sender, EventArgs args) =>
		{
			searchGlyph.ReleaseHandle();
		};
		box.SizeChanged += (object sender, EventArgs args) =>
		{
			searchGlyph.ApplyMargin();
		};
		box.TextChanged += (object sender, EventArgs args) =>
		{
			box.Invalidate();
		};
		box.GotFocus += (object sender, EventArgs args) =>
		{
			box.Invalidate();
		};
		box.LostFocus += (object sender, EventArgs args) =>
		{
			box.Invalidate();
		};
		if (box.IsHandleCreated)
		{
			Connect();
		}
	}

	public static void Attach(TextBox box, string prompt = null, bool drawIcon = true, bool externalIcon = false)
	{
		prompt = prompt ?? box.AccessibleName ?? "Search";
		box.AccessibleName = prompt;
		Hooks.GetValue(box, (TextBox control) => new SearchGlyph(control, prompt, drawIcon, externalIcon));
	}

	private void Connect()
	{
		SetCueBanner(_box.Handle, 5377, IntPtr.Zero, "");
		AssignHandle(_box.Handle);
		ApplyMargin();
	}

	private void ApplyMargin()
	{
		if (!(Handle == IntPtr.Zero))
		{
			SendMessage(Handle, 211, (IntPtr)1, (IntPtr)(_externalIcon ? 2 : (IconSize + 12)));
			_box.Invalidate();
		}
	}

	protected override void WndProc(ref Message message)
	{
		if (message.Msg == 5377)
		{
			message.Result = (IntPtr)1;
			return;
		}
		base.WndProc(ref message);
		if (message.Msg != 15 || Handle == IntPtr.Zero)
		{
			return;
		}
		int iconSize = IconSize;
		float num = (float)iconSize * 0.69f;
		float num2 = (float)(_box.ClientSize.Height - iconSize) / 2f;
		using Graphics graphics = Graphics.FromHwnd(Handle);
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		if (_drawIcon)
		{
			using Pen pen = new Pen(Color.FromArgb(204, 158, 54), 1f);
			graphics.DrawEllipse(pen, 6f, num2, num, num);
			graphics.DrawLine(pen, 6f + num * 0.84f, num2 + num * 0.84f, 6 + iconSize, num2 + (float)iconSize);
		}
		int num3 = (_externalIcon ? 3 : (IconSize + 14));
		int num4 = _box.ClientSize.Width - num3 - 4;
		if (_box.TextLength == 0 && num4 > 0)
		{
			Rectangle rectangle = new Rectangle(num3, 1, num4, Math.Max(0, _box.ClientSize.Height - 2));
			using SolidBrush brush = new SolidBrush(_box.BackColor);
			graphics.FillRectangle(brush, rectangle);
			TextRenderer.DrawText(graphics, _prompt, PromptFont, rectangle, Color.FromArgb(105, 117, 129), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
			return;
		}
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SendMessageW")]
	private static extern IntPtr SetCueBanner(IntPtr handle, int message, IntPtr wParam, string text);
}
