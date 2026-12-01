using System;
using System.ComponentModel;
using System.Drawing;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class CloseButtonSupport
{
	private static readonly ConditionalWeakTable<Control, object> Attached = new ConditionalWeakTable<Control, object>();

	public static void Attach(Form form)
	{
		if (form != null && !form.IsDisposed)
		{
			ToolUndoShortcut.Attach(form);
			FooterLayoutSupport.Attach(form);
			HeaderLogoSpacing.Attach(form);
			Watch(form, form);
		}
	}

	private static void Watch(Control control, Form form)
	{
		if (Attached.TryGetValue(control, out var _))
		{
			return;
		}
		Attached.Add(control, new object());
		if (control is Label label)
		{
			label.UseCompatibleTextRendering = false;
			if ((form.Text.Contains("Review & Clean") || form.Text.Contains("Smart Cleaner")) && (label.Text == "Type" || label.Text == "Category"))
			{
				Font font = new Font("Segoe UI", 8f);
				label.Font = font;
				label.Disposed += (object s, EventArgs e) =>
				{
					font.Dispose();
				};
				label.AutoEllipsis = false;
			}
		}
		CheckBox checkbox = control as CheckBox;
		if (checkbox != null)
		{
			Normalize();
			checkbox.TextChanged += (object s, EventArgs e) =>
			{
				Normalize();
			};
		}
		control.ControlAdded += (object sender, ControlEventArgs args) =>
		{
			Watch(args.Control, form);
		};
		foreach (Control control2 in control.Controls)
		{
			Watch(control2, form);
		}
		Button button = control as Button;
		if (button == null)
		{
			return;
		}
		SelectionButtonColors.ApplyFlatButton(button);
		button.TextChanged += (object sender, EventArgs args) =>
		{
			if (SelectionButtonColors.IsRefresh(button.Text) || string.Equals(button.Text.Trim(), "Save Changes", StringComparison.OrdinalIgnoreCase))
			{
				SelectionButtonColors.ApplyFlatButton(button);
			}
		};
		button.HandleCreated += (object sender, EventArgs args) =>
		{
			BindClose();
		};
		if (button.IsHandleCreated)
		{
			BindClose();
		}
		void BindClose()
		{
			if (string.Equals((button.Text ?? "").Trim(), "Clear", StringComparison.OrdinalIgnoreCase))
			{
				button.Text = "Clear Selection";
				button.Width = Math.Max(button.Width, TextRenderer.MeasureText(button.Text, button.Font).Width + 24);
				SelectionButtonColors.ApplyFlatButton(button);
			}
			if (string.Equals((button.Text ?? "").Replace("&", "").Trim(), "Close", StringComparison.OrdinalIgnoreCase))
			{
				BindingFlags bindingAttr = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic;
				EventHandlerList eventHandlerList = typeof(Component).GetProperty("Events", bindingAttr)?.GetValue(button) as EventHandlerList;
				object obj = typeof(Control).GetField("EventClick", bindingAttr)?.GetValue(null) ?? typeof(Control).GetField("s_clickEvent", bindingAttr)?.GetValue(null);
				if (eventHandlerList != null && obj != null && (object)eventHandlerList[obj] == null)
				{
					button.Click += (object sender, EventArgs args) =>
					{
						if (!form.IsDisposed)
						{
							form.Close();
						}
					};
				}
			}
		}
		void Normalize()
		{
			string text = checkbox.Text ?? "";
			int i;
			for (i = 0; i < text.Length && !char.IsLetter(text[i]); i++)
			{
			}
			if (i < text.Length && char.IsLower(text[i]))
			{
				checkbox.Text = text.Substring(0, i) + char.ToUpperInvariant(text[i]) + text.Substring(i + 1);
			}
		}
	}
}
