using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class SafeLabelTextFit
{
	private sealed class State
	{
		internal bool Applying;

		internal readonly Dictionary<float, Font> Fonts = new Dictionary<float, Font>();
	}

	private static readonly ConditionalWeakTable<Label, State> States = new ConditionalWeakTable<Label, State>();

	public static void Apply(Label label, string text, float minimumSize)
	{
		if (label == null || label.IsDisposed)
		{
			return;
		}
		State value = States.GetValue(label, (Label key) =>
		{
			State value3 = new State();
			key.Disposed += (object sender, EventArgs args) =>
			{
				foreach (Font value4 in value3.Fonts.Values)
				{
					value4.Dispose();
				}
				value3.Fonts.Clear();
			};
			return value3;
		});
		if (value.Applying)
		{
			return;
		}
		value.Applying = true;
		try
		{
			label.AutoSize = false;
			label.AutoEllipsis = true;
			label.UseMnemonic = false;
			label.UseCompatibleTextRendering = false;
			label.Text = text ?? "";
			float num = Math.Max(7f, Math.Min(8f, minimumSize));
			Font font = null;
			for (float num2 = 8f; num2 >= num - 0.01f; num2 -= 0.2f)
			{
				float num3 = (float)Math.Round(num2, 1);
				if (!value.Fonts.TryGetValue(num3, out var value2))
				{
					value2 = (value.Fonts[num3] = new Font("Segoe UI", num3, FontStyle.Regular));
				}
				font = value2;
				if (TextRenderer.MeasureText(label.Text, value2, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width <= Math.Max(1, label.ClientSize.Width))
				{
					break;
				}
			}
			if (font != null && label.Font != font)
			{
				label.Font = font;
			}
		}
		finally
		{
			value.Applying = false;
		}
	}
}
