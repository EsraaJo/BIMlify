using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BIMlify.ProgressOverlay;

public static class Indicator
{
	private sealed class OwnerHandle : IWin32Window
	{
		public IntPtr Handle { get; }

		internal OwnerHandle(IntPtr handle)
		{
			Handle = handle;
		}
	}

	private sealed class ProgressWindow : Form
	{
		internal bool IndependentInput { get; set; }

		protected override bool ShowWithoutActivation => IndependentInput;

		protected override void WndProc(ref Message message)
		{
			if (IndependentInput && message.Msg == 33)
			{
				message.Result = new IntPtr(3);
			}
			else
			{
				base.WndProc(ref message);
			}
		}
	}

	private sealed class CancelCaptionButton : Button
	{
		protected override void OnPaint(PaintEventArgs e)
		{
			Graphics graphics = e.Graphics;
			graphics.Clear(BackColor);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			int num = Width - 12 - 2;
			int num2 = Height - 12 - 2;
			using GraphicsPath graphicsPath = new GraphicsPath();
			graphicsPath.AddArc(1, 1, 12, 12, 180f, 90f);
			graphicsPath.AddArc(num, 1, 12, 12, 270f, 90f);
			graphicsPath.AddArc(num, num2, 12, 12, 0f, 90f);
			graphicsPath.AddArc(1, num2, 12, 12, 90f, 90f);
			graphicsPath.CloseFigure();
			using SolidBrush brush = new SolidBrush((Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position))) ? FlatAppearance.MouseOverBackColor : BackColor);
			using Pen pen = new Pen(Color.FromArgb(153, 163, 173), 1f);
			graphics.FillPath(brush, graphicsPath);
			graphics.DrawPath(pen, graphicsPath);
			RectangleF bounds = graphicsPath.GetBounds();
			float num3 = bounds.Left + bounds.Width / 2f;
			float num4 = bounds.Top + bounds.Height / 2f;
			float num5 = 3.5f * (float)DeviceDpi / 96f;
			using Pen pen2 = new Pen(Enabled ? ForeColor : SystemColors.GrayText, 1.1f * (float)DeviceDpi / 96f)
			{
				StartCap = LineCap.Round,
				EndCap = LineCap.Round
			};
			graphics.DrawLine(pen2, num3 - num5, num4 - num5, num3 + num5, num4 + num5);
			graphics.DrawLine(pen2, num3 - num5, num4 + num5, num3 + num5, num4 - num5);
		}
	}

	private static readonly object Sync = new object();

	private static Thread _thread;

	private static Form _form;

	private static Label _message;

	private static Label _description;

	private static Label _counter;

	private static Label _heading;

	private static Label _caption;

	private static Button _cancelButton;

	private static ProgressBar _progress;

	public static void Start(string message)
	{
		StartCore(message, 0, "BIMlify — Scanning", "Scanning is running", (IntPtr)0);
	}

	public static void StartScan(string message, IntPtr owner)
	{
		StartCore(message, 0, "BIMlify — Scanning", "Scanning is running", owner);
	}

	public static void StartCancellableScan(string message, IntPtr owner, Action cancel)
	{
		StartCore(message, 0, "BIMlify — Scanning", "Scanning is running", owner, cancel);
	}

	public static void StartProgress(string message, int total)
	{
		StartProgress(message, total, IntPtr.Zero);
	}

	public static void StartProgress(string message, int total, IntPtr owner)
	{
		StartCore(message, Math.Max(1, total), "BIMlify — NWC Export", "NWC export is running", owner);
	}

	public static void StartExport(string message, int total, string format)
	{
		StartExport(message, total, format, IntPtr.Zero);
	}

	public static void StartExport(string message, int total, string format, IntPtr owner)
	{
		StartCore(message, Math.Max(1, total), "BIMlify — " + format + " Export", format + " export is running", owner);
	}

	private static void StartCore(string message, int total, string title, string headingText, IntPtr owner = default(IntPtr), Action cancel = null)
	{
		lock (Sync)
		{
			if (_thread != null && _thread.IsAlive)
			{
				Form existing = _form;
				if (existing == null || existing.IsDisposed || !existing.IsHandleCreated)
				{
					return;
				}
				existing.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
				{
					if (!existing.IsDisposed)
					{
						existing.Text = title;
						if (_caption != null)
						{
							_caption.Text = title;
						}
						if (_heading != null)
						{
							_heading.Text = headingText;
						}
						if (_message != null)
						{
							_message.Text = message;
						}
						if (_cancelButton != null)
						{
							_cancelButton.Tag = cancel;
							_cancelButton.Enabled = true;
							_cancelButton.Visible = cancel != null;
						}
						if (_counter != null)
						{
							_counter.Text = ((total > 0) ? ("0 / " + total + " completed") : "Scanning…");
						}
						if (_progress != null)
						{
							_progress.Style = ProgressBarStyle.Marquee;
							_progress.Maximum = Math.Max(1, total);
							_progress.Value = 0;
						}
						if (existing is ProgressWindow progressWindow)
						{
							progressWindow.IndependentInput = cancel != null;
						}
						if (owner != IntPtr.Zero && cancel == null)
						{
							existing.Hide();
							existing.Show(new OwnerHandle(owner));
						}
						else if (!existing.Visible)
						{
							existing.Show();
						}
						if (cancel == null)
						{
							existing.BringToFront();
						}
					}
				}));
				return;
			}
			TaskCompletionSource<bool> ready = new TaskCompletionSource<bool>();
			_thread = new Thread(() =>
			{
				try
				{
					Form form = new ProgressWindow
					{
						IndependentInput = (cancel != null),
						Text = title,
						FormBorderStyle = FormBorderStyle.None,
						AutoScaleDimensions = new SizeF(96f, 96f),
						AutoScaleMode = AutoScaleMode.Dpi,
						StartPosition = FormStartPosition.CenterScreen,
						ClientSize = new Size(460, 184),
						BackColor = Color.FromArgb(238, 241, 245),
						TopMost = true,
						ShowInTaskbar = false,
						ControlBox = false,
						MaximizeBox = false,
						MinimizeBox = false,
						Font = new Font("Segoe UI", 9f)
					};
					Label label = new Label
					{
						Text = headingText,
						Left = 14,
						Top = 42,
						Width = 420,
						Height = 21,
						Font = new Font("Segoe UI", 9f, FontStyle.Bold),
						ForeColor = Color.FromArgb(78, 85, 92),
						TextAlign = ContentAlignment.MiddleLeft
					};
					Label label2 = new Label
					{
						Text = "Revit is working. This window closes when the task finishes.",
						Left = 14,
						Top = 67,
						Width = 420,
						Height = 19,
						Font = new Font("Segoe UI", 8f),
						ForeColor = Color.FromArgb(102, 109, 118),
						TextAlign = ContentAlignment.MiddleLeft,
						AutoEllipsis = true
					};
					Label label3 = new Label
					{
						Text = message,
						Left = 14,
						Top = 92,
						Width = 420,
						Height = 18,
						Font = new Font("Segoe UI", 8f),
						ForeColor = Color.FromArgb(102, 109, 118),
						TextAlign = ContentAlignment.MiddleLeft,
						AutoEllipsis = true
					};
					ProgressBar progressBar = new ProgressBar
					{
						Left = 14,
						Top = 148,
						Width = 432,
						Height = 18,
						Style = ProgressBarStyle.Marquee,
						Minimum = 0,
						Maximum = ((total > 0) ? total : 100),
						MarqueeAnimationSpeed = 24
					};
					Label counter = new Label
					{
						Left = 14,
						Top = 117,
						Width = 432,
						Height = 24,
						TextAlign = ContentAlignment.MiddleLeft,
						Font = new Font("Segoe UI", 8f),
						ForeColor = Color.FromArgb(67, 114, 74),
						Text = ((total > 0) ? ("0 / " + total + " completed") : "Scanning…")
					};
					Label label4 = new Label
					{
						Text = title,
						Dock = DockStyle.Top,
						Height = 34,
						Padding = new Padding(12, 0, 12, 0),
						BackColor = Color.FromArgb(227, 231, 235),
						ForeColor = Color.FromArgb(67, 75, 82),
						TextAlign = ContentAlignment.MiddleLeft
					};
					CancelCaptionButton close = new CancelCaptionButton
					{
						Text = "×",
						AccessibleName = "Cancel scan",
						FlatStyle = FlatStyle.Flat,
						Size = new Size(28, 24),
						Location = new Point(form.ClientSize.Width - 39, 5),
						Anchor = (AnchorStyles.Top | AnchorStyles.Right),
						TabStop = true,
						BackColor = label4.BackColor,
						ForeColor = Color.FromArgb(48, 57, 67),
						UseVisualStyleBackColor = false
					};
					close.FlatAppearance.BorderSize = 1;
					close.FlatAppearance.MouseOverBackColor = Color.FromArgb(250, 230, 230);
					close.Tag = cancel;
					close.Visible = cancel != null;
					close.Click += (object sender, EventArgs args) =>
					{
						if (close.Tag is Action action)
						{
							close.Enabled = false;
							counter.Text = "Stopping scan…";
							action();
						}
					};
					_cancelButton = close;
					form.Controls.Add(label4);
					form.Controls.Add(close);
					close.BringToFront();
					form.Resize += (object sender, EventArgs args) =>
					{
						ApplyRoundedCorners(form);
					};
					ApplyRoundedCorners(form);
					form.Controls.Add(counter);
					_counter = counter;
					_heading = label;
					_caption = label4;
					form.Controls.Add(label3);
					form.Controls.Add(label2);
					form.Controls.Add(label);
					form.Controls.Add(progressBar);
					_form = form;
					_message = label3;
					_description = label2;
					_progress = progressBar;
					form.Shown += delegate
					{
						if (cancel == null)
						{
							form.BringToFront();
						}
						ready.TrySetResult(result: true);
					};
					form.FormClosed += delegate
					{
						_form = null;
						_message = null;
						_description = null;
						_counter = null;
						_heading = null;
						_caption = null;
						_progress = null;
						_cancelButton = null;
					};
					if (owner != IntPtr.Zero && cancel == null)
					{
						form.Show(new OwnerHandle(owner));
					}
					Application.Run(form);
				}
				catch
				{
					ready.TrySetResult(result: true);
				}
			});
			_thread.IsBackground = true;
			_thread.Name = "BIMlify scan progress";
			_thread.SetApartmentState(ApartmentState.STA);
			_thread.Start();
			ready.Task.Wait(2500);
		}
	}

	private static void ApplyRoundedCorners(Form form)
	{
		int width = form.ClientSize.Width;
		int height = form.ClientSize.Height;
		if (width < 2 || height < 2)
		{
			return;
		}
		int num = Math.Min(Math.Min(width, height), Math.Max(16, 20 * form.DeviceDpi / 96));
		using GraphicsPath graphicsPath = new GraphicsPath();
		graphicsPath.AddArc(0, 0, num, num, 180f, 90f);
		graphicsPath.AddArc(width - num, 0, num, num, 270f, 90f);
		graphicsPath.AddArc(width - num, height - num, num, num, 0f, 90f);
		graphicsPath.AddArc(0, height - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		Region region = form.Region;
		form.Region = new Region(graphicsPath);
		region?.Dispose();
	}

	public static void SetProgress(int completed, int total, string message)
	{
		Form form = _form;
		Label label = _message;
		ProgressBar progress = _progress;
		if (form == null || label == null || progress == null || form.IsDisposed || !form.IsHandleCreated)
		{
			return;
		}
		try
		{
			form.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
			{
				if (!form.IsDisposed)
				{
					if (!label.IsDisposed)
					{
						label.Text = message ?? string.Empty;
					}
					if (!progress.IsDisposed)
					{
						int num = Math.Max(1, total);
						progress.Style = ProgressBarStyle.Continuous;
						if (_counter != null && !_counter.IsDisposed)
						{
							_counter.Text = Math.Max(0, Math.Min(num, completed)) + " / " + num + " completed";
						}
						if (progress.Maximum != num)
						{
							progress.Maximum = num;
						}
						progress.Value = Math.Max(progress.Minimum, Math.Min(num, completed));
					}
				}
			}));
		}
		catch
		{
		}
	}

	public static void SetStage(string message)
	{
		Form form = _form;
		Label label = _message;
		if (form == null || label == null || form.IsDisposed || !form.IsHandleCreated)
		{
			return;
		}
		try
		{
			form.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
			{
				if (!label.IsDisposed)
				{
					label.Text = message;
				}
			}));
		}
		catch
		{
		}
	}

	public static void Stop()
	{
		Form form = _form;
		if (form == null || form.IsDisposed || !form.IsHandleCreated)
		{
			return;
		}
		try
		{
			form.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
			{
				if (!form.IsDisposed)
				{
					form.Close();
				}
			}));
		}
		catch
		{
		}
	}
}
