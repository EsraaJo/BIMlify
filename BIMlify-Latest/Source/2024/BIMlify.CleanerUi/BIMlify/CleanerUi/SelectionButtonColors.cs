using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class SelectionButtonColors
{
	public static Color GoldFill => Color.FromArgb(255, 245, 212);

	public static Color GoldHover => Color.FromArgb(255, 249, 226);

	public static Color GoldPressed => Color.FromArgb(255, 239, 196);

	private static bool IsLegacyGoldFill(Color color)
	{
		if (color.A != byte.MaxValue)
		{
			return false;
		}
		int num = color.ToArgb() & 0xFFFFFF;
		return num == 16443048 || num == 16773054 || num == 16773572 || num == 16773834 || num == 16442795 || num == 16775394;
	}

	private static Color SharedFrame(Color border)
	{
		bool flag = border.IsEmpty || (border.R <= border.G && border.G <= border.B && border.B - border.R <= 32);
		bool flag2 = border.R >= 175 && border.R >= border.G && border.G - border.B >= 22;
		return (flag | flag2) ? Color.FromArgb(144, 151, 158) : border;
	}

	public static void Apply(Button button, ref Color fill, ref Color border)
	{
		ApplyAccent(button.Text.Trim(), button.Enabled, ref fill, ref border);
		if (button.Name == "BIMlifyClashReviewAction")
		{
			fill = Color.FromArgb(255, 232, 232);
		}
		else if (button.Name == "BIMlifyClashDetailAction")
		{
			fill = Color.White;
		}
		else if (button.Name == "BIMlifyOpeningDeleteSelected" && button.Enabled)
		{
			fill = Color.FromArgb(232, 236, 240);
		}
		if (IsSaveChanges(button))
		{
			fill = GoldFill;
			border = Color.FromArgb(198, 151, 42);
		}
		border = Color.FromArgb(45, SharedFrame(border));
		if (IsLegacyGoldFill(fill))
		{
			fill = GoldFill;
		}
		if (button.Enabled && button.ClientRectangle.Contains(button.PointToClient(Cursor.Position)))
		{
			fill = Mix(fill, (fill.GetBrightness() >= 0.97f) ? Color.FromArgb(204, 217, 231) : Color.White, 24);
		}
	}

	public static void PaintRaisedFace(Graphics graphics, Brush brush, GraphicsPath path)
	{
		using GraphicsPath graphicsPath = (GraphicsPath)path.Clone();
		using Matrix matrix = new Matrix();
		matrix.Translate(-0.65f, 0.85f);
		graphicsPath.Transform(matrix);
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(24, 55, 65, 75));
		RectangleF bounds = path.GetBounds();
		GraphicsState gstate = graphics.Save();
		try
		{
			graphics.IntersectClip(RectangleF.FromLTRB(bounds.Left - 1f, bounds.Top + 2f, bounds.Right - 2f, bounds.Bottom + 1f));
			graphics.FillPath(brush2, graphicsPath);
		}
		finally
		{
			graphics.Restore(gstate);
		}
		graphics.FillPath(brush, path);
	}

	public static Color CaptionHover(Color fill, bool hovered, bool pressed, int kind)
	{
		if (!hovered && !pressed)
		{
			return fill;
		}
		if (kind >= 2 && !pressed)
		{
			return fill;
		}
		return Mix(fill, Color.FromArgb(92, 105, 118), pressed ? 17 : 9);
	}

	private static Color Mix(Color from, Color to, int percent)
	{
		return Color.FromArgb(Blend(from.R, to.R), Blend(from.G, to.G), Blend(from.B, to.B));
		int Blend(int a, int b)
		{
			return (a * (100 - percent) + b * percent) / 100;
		}
	}

	internal static bool IsRefresh(string caption) => caption.Replace("&", "").IndexOf("Refresh", StringComparison.OrdinalIgnoreCase) >= 0;

	private static bool IsClearSelection(string caption)
	{
		return string.Equals(caption, "Unselect All", StringComparison.OrdinalIgnoreCase) || string.Equals(caption, "Clear Selection", StringComparison.OrdinalIgnoreCase);
	}

	private static bool IsSaveChanges(Button button)
	{
		return string.Equals(button.Text.Replace("&", "").Trim(), "Save Changes", StringComparison.OrdinalIgnoreCase) || button.Text.Replace("&", "").Trim().StartsWith("Save Changes (", StringComparison.OrdinalIgnoreCase);
	}

	internal static void ApplyFlatButton(Button button)
	{
		if (button.GetType() == typeof(Button) && IsSaveChanges(button))
		{
			button.UseVisualStyleBackColor = false;
			button.FlatStyle = FlatStyle.Flat;
			button.BackColor = GoldFill;
			button.FlatAppearance.BorderSize = 1;
			button.FlatAppearance.BorderColor = Mix(GoldFill, Color.FromArgb(144, 151, 158), 16);
			button.FlatAppearance.MouseOverBackColor = GoldHover;
			button.FlatAppearance.MouseDownBackColor = GoldPressed;
			return;
		}
		bool flag = IsClearSelection(button.Text.Trim());
		if (flag && button.Text != "Clear Selection")
		{
			button.Text = "Clear Selection";
		}
		bool flag2 = string.Equals(button.Text.Trim(), "Locate Elements", StringComparison.OrdinalIgnoreCase);
		if ((flag || flag2 || IsRefresh(button.Text)) && button.GetType() == typeof(Button))
		{
			button.UseVisualStyleBackColor = false;
			button.FlatStyle = FlatStyle.Flat;
			button.BackColor = Color.White;
			button.FlatAppearance.BorderSize = 1;
			button.FlatAppearance.BorderColor = Color.FromArgb(150, 158, 166);
			button.FlatAppearance.MouseOverBackColor = Color.FromArgb(246, 248, 250);
			button.FlatAppearance.MouseDownBackColor = Color.FromArgb(235, 239, 243);
		}
		else if (!(button.GetType() != typeof(Button)) && button.FlatStyle == FlatStyle.Flat && button.FlatAppearance.BorderSize != 0)
		{
			FlatButtonAppearance flatAppearance = button.FlatAppearance;
			if (IsLegacyGoldFill(button.BackColor))
			{
				button.BackColor = GoldFill;
				flatAppearance.MouseOverBackColor = GoldHover;
				flatAppearance.MouseDownBackColor = GoldPressed;
			}
			flatAppearance.BorderColor = Mix(button.BackColor, SharedFrame(flatAppearance.BorderColor), 16);
			Color backColor = button.BackColor;
			if (flatAppearance.MouseOverBackColor.IsEmpty || flatAppearance.MouseOverBackColor == backColor)
			{
				flatAppearance.MouseOverBackColor = Mix(backColor, (backColor.GetBrightness() >= 0.97f) ? Color.FromArgb(204, 217, 231) : Color.White, 24);
			}
		}
	}

	private static void ApplyAccent(string caption, bool enabled, ref Color fill, ref Color border)
	{
		if (enabled)
		{
			if (string.Equals(caption, "Discipline A", StringComparison.OrdinalIgnoreCase) || string.Equals(caption, "Discipline B", StringComparison.OrdinalIgnoreCase))
			{
				fill = Color.FromArgb(250, 230, 168);
				border = Color.FromArgb(225, 197, 128);
			}
			else if (string.Equals(caption, "Select hosts and services", StringComparison.OrdinalIgnoreCase) || string.Equals(caption, "Auto-create all openings", StringComparison.OrdinalIgnoreCase) || string.Equals(caption, "Preview all openings", StringComparison.OrdinalIgnoreCase) || string.Equals(caption, "Pick host and opening centre", StringComparison.OrdinalIgnoreCase))
			{
				fill = Color.FromArgb(255, 241, 196);
			}
			else if (string.Equals(caption, "Select All", StringComparison.OrdinalIgnoreCase))
			{
				fill = Color.FromArgb(250, 230, 168);
				border = Color.FromArgb(198, 151, 42);
			}
			else if (IsClearSelection(caption) || IsRefresh(caption) || string.Equals(caption, "Locate Elements", StringComparison.OrdinalIgnoreCase))
			{
				fill = Color.White;
				border = Color.FromArgb(150, 158, 166);
			}
		}
	}
}
