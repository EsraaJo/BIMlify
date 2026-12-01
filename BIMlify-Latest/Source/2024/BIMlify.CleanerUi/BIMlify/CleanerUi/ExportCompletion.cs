using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class ExportCompletion
{
	public static void Show(Form owner, string message, string folder, List<string> files)
	{
		Form dialog = DashboardEnhancements.CreateSettingsStyleDialog();
		try
		{
			dialog.Text = "BIMlify — Export completed";
			dialog.Size = new Size(480, 320);
			Form form = dialog;
			Size minimumSize = (dialog.MaximumSize = dialog.Size);
			form.MinimumSize = minimumSize;
			dialog.StartPosition = FormStartPosition.CenterParent;
			dialog.BackColor = Color.FromArgb(238, 241, 245);
			dialog.Font = new Font("Segoe UI", 8.5f);
			Panel body = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = dialog.BackColor
			};
			Label heading = new Label
			{
				Text = "Export completed",
				Left = 24,
				Top = 20,
				Width = 310,
				Height = 26,
				Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
				ForeColor = Color.FromArgb(78, 85, 92)
			};
			Label text = new Label
			{
				Left = 24,
				Top = 58,
				Width = 318,
				Height = 150,
				Text = message,
				Font = new Font("Segoe UI", 8f),
				ForeColor = Color.FromArgb(102, 109, 118),
				AutoEllipsis = true
			};
			body.Controls.Add(heading);
			body.Controls.Add(text);
			string text2 = Path.Combine(Path.GetDirectoryName(typeof(ExportCompletion).Assembly.Location), "Branding", "LogoMarkOnlyGoldTransparent.png");
			if (File.Exists(text2))
			{
				PictureBox mark = new PictureBox
				{
					Size = new Size(40, 52),
					Top = 16,
					Left = body.ClientSize.Width - 56,
					Anchor = (AnchorStyles.Top | AnchorStyles.Right),
					SizeMode = PictureBoxSizeMode.Zoom,
					Image = Image.FromFile(text2)
				};
				mark.Disposed += (object s, EventArgs e) =>
				{
					mark.Image?.Dispose();
				};
				body.Controls.Add(mark);
			}
			body.Resize += (object s, EventArgs e) =>
			{
				heading.Width = Math.Max(180, body.ClientSize.Width - 128);
				text.Width = Math.Max(180, body.ClientSize.Width - 128);
				text.Height = Math.Max(80, body.ClientSize.Height - 70);
			};
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
			{
				Dock = DockStyle.Bottom,
				Height = 58,
				FlowDirection = FlowDirection.RightToLeft,
				Padding = new Padding(0, 12, 18, 0),
				BackColor = Color.FromArgb(216, 221, 227)
			};
			Button button = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.OK);
			Button button2 = DashboardEnhancements.CreateSettingsStyleButton("Open Folder", DialogResult.None);
			button2.Width = 108;
			Button button3 = DashboardEnhancements.CreateSettingsStyleButton("Open Files…", DialogResult.None);
			button3.Width = 108;
			Button[] array = new Button[3] { button, button2, button3 };
			foreach (Button button4 in array)
			{
				button4.Margin = new Padding(12, 0, 0, 0);
				flowLayoutPanel.Controls.Add(button4);
			}
			button3.Visible = files != null && files.Count > 0;
			button2.Click += (object sender, EventArgs args) =>
			{
				try
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = folder,
						UseShellExecute = true
					});
				}
				catch (Exception ex)
				{
					text.Text = ex.Message;
				}
			};
			button3.Click += (object sender, EventArgs args) =>
			{
				using OpenFileDialog openFileDialog = new OpenFileDialog
				{
					Title = "Choose exported files to open",
					InitialDirectory = (Directory.Exists(Path.Combine(folder, "PDF")) ? Path.Combine(folder, "PDF") : folder),
					Filter = "Exported files (*.*)|*.*",
					Multiselect = true,
					CheckFileExists = true
				};
				if (openFileDialog.ShowDialog(dialog) == DialogResult.OK)
				{
					string[] fileNames = openFileDialog.FileNames;
					foreach (string fileName in fileNames)
					{
						try
						{
							Process.Start(new ProcessStartInfo
							{
								FileName = fileName,
								UseShellExecute = true
							});
						}
						catch (Exception ex)
						{
							text.Text = ex.Message;
						}
					}
				}
			};
			dialog.Controls.Add(body);
			dialog.Controls.Add(flowLayoutPanel);
			dialog.AcceptButton = button;
			dialog.CancelButton = button;
			dialog.MaximizeBox = false;
			dialog.MinimizeBox = false;
			DashboardEnhancements.AddSettingsStyleTitleBar(dialog);
			DashboardEnhancements.ApplySettingsStyleWindowCorners(dialog);
			dialog.ShowDialog(owner);
		}
		finally
		{
			if (dialog != null)
			{
				((IDisposable)dialog).Dispose();
			}
		}
	}
}
