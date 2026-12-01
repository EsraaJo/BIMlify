using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal sealed class AuditScanningLabel : Label
{
	internal Func<Control> BackgroundSource;

	private Bitmap snapshot;

	private Rectangle sourceArea;

	internal void CaptureBackground()
	{
		snapshot?.Dispose();
		snapshot = null;
		Control control = BackgroundSource?.Invoke();
		if (control != null && control.IsHandleCreated && control.Width > 0 && control.Height > 0)
		{
			try
			{
				snapshot = new Bitmap(control.Width, control.Height);
				control.DrawToBitmap(snapshot, new Rectangle(Point.Empty, control.Size));
				sourceArea = new Rectangle(control.PointToClient(Parent.PointToScreen(Location)), Size);
			}
			catch
			{
				snapshot?.Dispose();
				snapshot = null;
			}
			Invalidate();
		}
	}

	protected override void OnSizeChanged(EventArgs e)
	{
		base.OnSizeChanged(e);
		if (Width < 12 || Height < 12)
		{
			return;
		}
		using GraphicsPath graphicsPath = new GraphicsPath();
		int num = 10;
		graphicsPath.AddArc(0, 0, num, num, 180f, 90f);
		graphicsPath.AddArc(Width - num - 1, 0, num, num, 270f, 90f);
		graphicsPath.AddArc(Width - num - 1, Height - num - 1, num, num, 0f, 90f);
		graphicsPath.AddArc(0, Height - num - 1, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		Region region = Region;
		Region = new Region(graphicsPath);
		region?.Dispose();
	}

	protected override void OnPaintBackground(PaintEventArgs e)
	{
		e.Graphics.Clear(Color.FromArgb(238, 241, 245));
		if (snapshot != null)
		{
			e.Graphics.DrawImage(snapshot, ClientRectangle, sourceArea, GraphicsUnit.Pixel);
		}
		using SolidBrush brush = new SolidBrush(Color.FromArgb(160, 255, 255, 255));
		e.Graphics.FillRectangle(brush, ClientRectangle);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ForeColor, TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			snapshot?.Dispose();
		}
		base.Dispose(disposing);
	}
}
