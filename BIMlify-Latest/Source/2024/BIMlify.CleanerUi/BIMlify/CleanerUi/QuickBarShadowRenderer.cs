using System.Drawing;
using System.Drawing.Drawing2D;

namespace BIMlify.CleanerUi;

public static class QuickBarShadowRenderer
{
	public static void Draw(Graphics graphics, float centerX, float centerY)
	{
		if (graphics == null)
		{
			return;
		}
		SmoothingMode smoothingMode = graphics.SmoothingMode;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		RectangleF rect = new RectangleF(centerX - 20f, centerY - 3.5f, 40f, 8f);
		using (GraphicsPath graphicsPath = new GraphicsPath())
		{
			graphicsPath.AddEllipse(rect);
			using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
			pathGradientBrush.CenterColor = Color.FromArgb(28, 32, 34, 36);
			pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 32, 34, 36) };
			pathGradientBrush.FocusScales = new PointF(0.4f, 0.28f);
			graphics.FillPath(pathGradientBrush, graphicsPath);
		}
		graphics.SmoothingMode = smoothingMode;
	}

	public static void DrawSidebarIconShadow(Graphics graphics, Rectangle buttonBounds)
	{
	}
}
