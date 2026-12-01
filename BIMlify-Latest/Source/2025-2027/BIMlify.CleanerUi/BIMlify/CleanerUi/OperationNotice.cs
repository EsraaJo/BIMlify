using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class OperationNotice
{
	public static bool Show(Form owner, string title, string message, bool confirm = false)
	{
		using Form form = DashboardEnhancements.CreateSettingsStyleDialog();
		form.Text = "BIMlify — " + title;
		form.Size = new Size(480, 320);
		Size minimumSize = (form.MaximumSize = form.Size);
		form.MinimumSize = minimumSize;
		form.StartPosition = FormStartPosition.CenterParent;
		form.BackColor = Color.FromArgb(238, 241, 245);
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(24, 18, 76, 12)
		};
		RichTextBox value = new RichTextBox
		{
			Multiline = true,
			ReadOnly = true,
			DetectUrls = false,
			TabStop = false,
			BorderStyle = BorderStyle.None,
			Dock = DockStyle.Fill,
			BackColor = form.BackColor,
			ForeColor = Color.FromArgb(78, 85, 92),
			Font = new Font("Segoe UI", 8.5f),
			Text = message,
			ScrollBars = RichTextBoxScrollBars.Vertical
		};
		panel.Controls.Add(value);
		string text = Path.Combine(Path.GetDirectoryName(typeof(OperationNotice).Assembly.Location), "Branding", "LogoMarkOnlyGoldTransparent.png");
		if (File.Exists(text))
		{
			PictureBox image = new PictureBox
			{
				Image = Image.FromFile(text),
				SizeMode = PictureBoxSizeMode.Zoom,
				Size = new Size(40, 52),
				Top = 16,
				Left = panel.ClientSize.Width - 56,
				Anchor = (AnchorStyles.Top | AnchorStyles.Right)
			};
			image.Disposed += (object s, EventArgs e) =>
			{
				image.Image?.Dispose();
			};
			panel.Controls.Add(image);
		}
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			Height = 58,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(0, 12, 18, 0),
			BackColor = Color.FromArgb(216, 221, 227)
		};
		Button button = DashboardEnhancements.CreateSettingsStyleButton(confirm ? "Cancel" : "Close", DialogResult.Cancel);
		button.Width = 96;
		button.Margin = new Padding(12, 0, 0, 0);
		flowLayoutPanel.Controls.Add(button);
		form.CancelButton = button;
		if (confirm)
		{
			Button button2 = DashboardEnhancements.CreateSettingsStyleButton("Continue", DialogResult.OK);
			button2.Width = 104;
			button2.Margin = new Padding(12, 0, 0, 0);
			flowLayoutPanel.Controls.Add(button2);
			form.AcceptButton = button2;
		}
		else
		{
			form.AcceptButton = button;
		}
		form.Controls.Add(panel);
		form.Controls.Add(flowLayoutPanel);
		form.MaximizeBox = false;
		form.MinimizeBox = false;
		DashboardEnhancements.AddSettingsStyleTitleBar(form);
		DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
		return form.ShowDialog(owner) == DialogResult.OK;
	}
}
