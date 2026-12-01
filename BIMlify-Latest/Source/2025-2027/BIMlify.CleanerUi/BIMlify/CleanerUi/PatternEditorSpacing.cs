using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal static class PatternEditorSpacing
{
	private sealed class Fields
	{
		internal Label Title;

		internal Label NameLabel;

		internal Label Note;

		internal Label[] Dimensions;

		internal Label[] Options;

		internal TextBox Description;

		internal TextBox Name;

		internal TextBox[] Sizes;

		internal ComboBox[] Choices;

		internal Button[] Actions;
	}

	private static readonly ConditionalWeakTable<Panel, Fields> Cache = new ConditionalWeakTable<Panel, Fields>();

	internal static void Apply(Panel editor)
	{
		Fields value = Cache.GetValue(editor, (Panel panel) =>
		{
			Label[] source = panel.Controls.OfType<Label>().ToArray();
			TextBox[] source2 = (from box in panel.Controls.OfType<TextBox>()
				orderby box.Top, box.Left
				select box).ToArray();
			TextBox description = source2.FirstOrDefault((TextBox box) => box.Multiline);
			TextBox name = source2.FirstOrDefault((TextBox box) => box != description);
			return new Fields
			{
				Title = source.FirstOrDefault((Label label) => label.Text == "Description"),
				NameLabel = source.FirstOrDefault((Label label) => label.Text == "Pattern name"),
				Note = source.FirstOrDefault((Label label) => label.Text.StartsWith("Sizes are entered", StringComparison.Ordinal)),
				Dimensions = (from label in source
					where label.Text == "Tile width (mm)" || label.Text == "Tile height (mm)" || label.Text == "Grout joint (mm)"
					orderby label.Left
					select label).ToArray(),
				Options = (from label in source
					where label.Text == "Layout" || label.Text == "Pattern type"
					orderby label.Left
					select label).ToArray(),
				Description = description,
				Name = name,
				Sizes = (from box in source2
					where box != description && box != name
					orderby box.Left
					select box).ToArray(),
				Choices = (from choice in panel.Controls.OfType<ComboBox>()
					orderby choice.Left
					select choice).ToArray(),
				Actions = (from button in panel.Controls.OfType<Button>()
					where button.Text == "Read Description" || button.Text == "Write with AI"
					orderby button.Left
					select button).ToArray()
			};
		});
		int num = S(18);
		int num2 = S(12);
		int num3 = Math.Max(S(280), editor.ClientSize.Width - num * 2);
		Position(value.Title, num, 16, num3, 20);
		Position(value.Description, num, 42, num3, 64);
		int num4 = num;
		Button[] actions = value.Actions;
		foreach (Button control in actions)
		{
			Position(control, num4, 122, S(140), 28);
			num4 += S(140) + num2;
		}
		Position(value.NameLabel, num, 164, num3, 18);
		Position(value.Name, num, 188, num3, 26);
		int num6 = (num3 - num2 * 2) / 3;
		for (int num7 = 0; num7 < Math.Min(3, value.Dimensions.Length); num7++)
		{
			Position(value.Dimensions[num7], num + num7 * (num6 + num2), 234, num6, 18);
			if (num7 < value.Sizes.Length)
			{
				Position(value.Sizes[num7], num + num7 * (num6 + num2), 258, num6, 26);
			}
		}
		int num8 = (num3 - num2) / 2;
		for (int num9 = 0; num9 < Math.Min(2, value.Options.Length); num9++)
		{
			Position(value.Options[num9], num + num9 * (num8 + num2), 304, num8, 18);
			if (num9 < value.Choices.Length)
			{
				Position(value.Choices[num9], num + num9 * (num8 + num2), 328, num8, 26);
			}
		}
		Position(value.Note, num, 370, num3, 60);
		editor.AutoScroll = true;
		void Position(Control control2, int left, int top, int width, int height)
		{
			if (control2 != null)
			{
				control2.Dock = DockStyle.None;
				control2.SetBounds(left, S(top), width, S(height));
			}
		}
		int S(int num10)
		{
			return (int)Math.Round((double)(num10 * editor.DeviceDpi) / 96.0);
		}
	}
}
