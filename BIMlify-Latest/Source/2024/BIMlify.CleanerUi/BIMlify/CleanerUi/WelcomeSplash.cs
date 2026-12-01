using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

public static class WelcomeSplash
{
	private static readonly object Gate = new object();

	private static Form _current;

	private static bool _running;

	private static readonly ManualResetEvent SplashCompleted = new ManualResetEvent(initialState: false);

	private static void ApplyRoundedRegion(Form form, int radius)
	{
		if (form == null || form.IsDisposed || form.ClientSize.Width <= 0 || form.ClientSize.Height <= 0)
		{
			return;
		}
		int num = Math.Max(2, radius * 2);
		using GraphicsPath graphicsPath = new GraphicsPath();
		Rectangle rectangle = new Rectangle(0, 0, form.ClientSize.Width, form.ClientSize.Height);
		graphicsPath.AddArc(rectangle.Left, rectangle.Top, num, num, 180f, 90f);
		graphicsPath.AddArc(rectangle.Right - num, rectangle.Top, num, num, 270f, 90f);
		graphicsPath.AddArc(rectangle.Right - num, rectangle.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(rectangle.Left, rectangle.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		Region region = form.Region;
		form.Region = new Region(graphicsPath);
		region?.Dispose();
	}

	public static void Show()
	{
		lock (Gate)
		{
			if (_running)
			{
				return;
			}
			_running = true;
			SplashCompleted.Reset();
		}
		StartupDiagnostics.RecordSplash("requested", -1L);
		Thread thread = new Thread(ShowOnUiThread)
		{
			IsBackground = true,
			Name = "BIMlify welcome screen"
		};
		thread.SetApartmentState(ApartmentState.STA);
		try
		{
			thread.Start();
			SplashCompleted.WaitOne();
		}
		catch (Exception exception)
		{
			lock (Gate)
			{
				_running = false;
			}
			StartupDiagnostics.RecordSplashError(exception);
			SplashCompleted.Set();
		}
	}

	private static void ShowOnUiThread()
	{
		Form splash = null;
		System.Windows.Forms.Timer timer = null;
		Image image = null;
		try
		{
			splash = new Form
			{
				Text = "BIMlify",
				FormBorderStyle = FormBorderStyle.None,
				ClientSize = new Size(1080, 720),
				StartPosition = FormStartPosition.CenterScreen,
				ShowInTaskbar = false,
				ShowIcon = false,
				TopMost = true,
				BackColor = Color.White,
				Opacity = 0.98
			};
			lock (Gate)
			{
				_current = splash;
			}
			SmoothWelcomeLogoView logo = new SmoothWelcomeLogoView
			{
				Size = new Size(500, 425)
			};
			string text = Path.Combine(Path.GetDirectoryName(typeof(WelcomeSplash).Assembly.Location), "Branding", "LogoWelcome.png");
			try
			{
				if (File.Exists(text))
				{
					using Image original = Image.FromFile(text);
					image = new Bitmap(original);
				}
			}
			catch
			{
			}
			logo.Logo = image;
			Label message = new Label
			{
				Text = "Opening your BIMlify workspace",
				Width = 360,
				Height = 24,
				ForeColor = Color.FromArgb(102, 109, 118),
				Font = new Font("Segoe UI", 9f),
				TextAlign = ContentAlignment.MiddleCenter,
				BackColor = Color.White
			};
			Font creatorFont = new Font("Segoe UI", 6.8f);
			Font creatorNameFont = new Font(creatorFont, FontStyle.Italic);
			Panel creatorCredit = new Panel
			{
				Width = 360,
				Height = 24,
				Anchor = (AnchorStyles.Bottom | AnchorStyles.Right),
				BackColor = Color.White,
				AccessibleRole = AccessibleRole.StaticText,
				AccessibleName = "BIMlify Developed by M.Arch. Esra'a E. Al-Johari"
			};
			creatorCredit.Paint += (object s, PaintEventArgs e) =>
			{
				e.Graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
				using StringFormat format = new StringFormat(StringFormat.GenericTypographic)
				{
					FormatFlags = (StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap)
				};
				string text2 = "BIM";
				string text3 = "lify";
				string text4 = "Developed by";
				string text5 = "M.Arch.";
				string text6 = "Esra'a E. Al-Johari";
				SizeF sizeF = e.Graphics.MeasureString(text2, creatorFont, int.MaxValue, format);
				SizeF sizeF2 = e.Graphics.MeasureString(text3, creatorFont, int.MaxValue, format);
				SizeF sizeF3 = e.Graphics.MeasureString(text4, creatorFont, int.MaxValue, format);
				SizeF sizeF4 = e.Graphics.MeasureString(text5, creatorNameFont, int.MaxValue, format);
				SizeF sizeF5 = e.Graphics.MeasureString(text6, creatorNameFont, int.MaxValue, format);
				float num = sizeF.Width + sizeF2.Width + 3f + sizeF3.Width + 6f + sizeF4.Width + 1f + sizeF5.Width;
				float num2 = ((float)creatorCredit.ClientSize.Width - num) / 2f;
				float y = ((float)creatorCredit.ClientSize.Height - creatorFont.GetHeight(e.Graphics)) / 2f;
				using SolidBrush brush = new SolidBrush(Color.FromArgb(148, 151, 154));
				using SolidBrush brush2 = new SolidBrush(Color.FromArgb(214, 171, 61));
				using SolidBrush brush3 = new SolidBrush(Color.FromArgb(148, 151, 154));
				using SolidBrush brush4 = new SolidBrush(Color.FromArgb(198, 151, 42));
				e.Graphics.DrawString(text2, creatorFont, brush3, num2, y, format);
				e.Graphics.DrawString(text3, creatorFont, brush4, num2 + sizeF.Width, y, format);
				e.Graphics.DrawString(text4, creatorFont, brush, num2 + sizeF.Width + sizeF2.Width + 3f, y, format);
				float num3 = num2 + sizeF.Width + sizeF2.Width + 3f + sizeF3.Width + 6f;
				e.Graphics.DrawString(text5, creatorNameFont, brush2, num3, y, format);
				e.Graphics.DrawString(text6, creatorNameFont, brush2, num3 + sizeF4.Width + 1f, y, format);
			};
			creatorCredit.Disposed += (object s, EventArgs e) =>
			{
				creatorFont.Dispose();
				creatorNameFont.Dispose();
			};
			Panel track = new Panel
			{
				Width = 280,
				Height = 3,
				BackColor = Color.FromArgb(235, 232, 224)
			};
			Panel fill = new Panel
			{
				Dock = DockStyle.Left,
				Width = 0,
				BackColor = Color.FromArgb(214, 171, 61)
			};
			track.Controls.Add(fill);
			splash.Controls.Add(logo);
			splash.Controls.Add(message);
			splash.Controls.Add(creatorCredit);
			splash.Controls.Add(track);
			Action layout = () =>
			{
				logo.Left = (splash.ClientSize.Width - logo.Width) / 2;
				logo.Top = 120;
				message.Left = (splash.ClientSize.Width - message.Width) / 2;
				message.Top = 555;
				track.Left = (splash.ClientSize.Width - track.Width) / 2;
				track.Top = 594;
				creatorCredit.Left = (splash.ClientSize.Width - creatorCredit.Width) / 2;
				int num = Math.Max(0, track.Top - message.Bottom);
				creatorCredit.Top = Math.Min(splash.ClientSize.Height - creatorCredit.Height - 8, track.Bottom + num) - 2;
			};
			splash.SizeChanged += (object s, EventArgs e) =>
			{
				ApplyRoundedRegion(splash, 18);
				layout();
			};
			splash.Shown += (object s, EventArgs e) =>
			{
				ApplyRoundedRegion(splash, 18);
			};
			layout();
			splash.CreateControl();
			logo.CreateControl();
			logo.WarmUpRenderer();
			timer = new System.Windows.Forms.Timer
			{
				Interval = 16
			};
			Stopwatch started = null;
			timer.Tick += (object s, EventArgs e) =>
			{
				double totalMilliseconds = started.Elapsed.TotalMilliseconds;
				logo.Motion = Math.Min(1.0, totalMilliseconds / 750.0);
				logo.OrbitMotion = Math.Min(1.38, Math.Max(0.0, totalMilliseconds / 1950.0));
				logo.Invalidate();
				if (totalMilliseconds > 2100.0)
				{
					splash.Opacity = Math.Max(0.0, 0.98 - (totalMilliseconds - 2100.0) / 220.0);
				}
				fill.Width = (int)((double)track.Width * Math.Min(1.0, totalMilliseconds / 1400.0));
				if (totalMilliseconds >= 2400.0)
				{
					splash.Close();
				}
			};
			splash.Shown += (object s, EventArgs e) =>
			{
				started = Stopwatch.StartNew();
				StartupDiagnostics.RecordSplash("shown", -1L);
				timer.Start();
			};
			splash.FormClosed += (object s, FormClosedEventArgs e) =>
			{
				long durationMilliseconds = ((started == null) ? (-1) : started.ElapsedMilliseconds);
				timer.Stop();
				timer.Dispose();
				timer = null;
				image?.Dispose();
				image = null;
				StartupDiagnostics.RecordSplash("closed", durationMilliseconds);
				SplashCompleted.Set();
				lock (Gate)
				{
					if (_current == splash)
					{
						_current = null;
					}
					_running = false;
				}
			};
			System.Windows.Forms.Application.Run(splash);
		}
		catch (Exception exception)
		{
			if (timer != null)
			{
				timer.Stop();
				timer.Dispose();
			}
			image?.Dispose();
			if (splash != null && !splash.IsDisposed)
			{
				splash.Dispose();
			}
			lock (Gate)
			{
				_current = null;
				_running = false;
			}
			StartupDiagnostics.RecordSplashError(exception);
			SplashCompleted.Set();
		}
	}
}
