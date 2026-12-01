using System;
using System.Drawing;
using System.Windows.Forms;

namespace BIMlify.SmartOpenings;

internal sealed class CenteredFooterStatus : Label
{
	internal CenteredFooterStatus()
	{
		AutoSize = false;
		Padding = Padding.Empty;
		RightToLeft = RightToLeft.No;
		SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
	}

	protected override void OnPaint(PaintEventArgs args)
	{
		args.Graphics.Clear(BackColor);
		int num = Math.Max(1, ClientSize.Width);
		TextFormatFlags flags = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
		int num2 = TextRenderer.MeasureText(args.Graphics, "Ag", Font, Size.Empty, TextFormatFlags.NoPadding).Height;
		int val = TextRenderer.MeasureText(args.Graphics, Text ?? "", Font, new Size(num, int.MaxValue), flags).Height;
		int num3 = Math.Min(ClientSize.Height, Math.Min(num2 * 2, val));
		Rectangle bounds = new Rectangle(0, Math.Max(0, (ClientSize.Height - num3) / 2), num, num3);
		TextRenderer.DrawText(args.Graphics, Text ?? "", Font, bounds, ForeColor, flags);
	}
}
