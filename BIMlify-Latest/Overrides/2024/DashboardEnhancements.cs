using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;
using BIMlify.SearchControls;

namespace BIMlify.CleanerUi;

public static class DashboardEnhancements
{
	private struct QuickBarRect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;
	}

	private sealed class SearchToolItem
	{
		internal string Name;

		internal string Action;

		internal bool IsQa;

		public override string ToString()
		{
			return Name;
		}
	}

	private sealed class AuthResult
	{
		internal bool Success;

		internal string Message;

		internal string AccessToken;

		internal string RefreshToken;

		internal string UserId;

		internal string DisplayName;

		internal int ExpiresIn;
	}

	private sealed class AuthSession
	{
		internal string Email;

		internal string RefreshToken;

		internal string AccessToken;

		internal string UserId;

		internal string DisplayName;

		internal DateTime ExpiresAt;
	}

	private sealed class RelocatedHomeButton : Control
	{
		private bool _hover;

		internal RelocatedHomeButton()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
			BackColor = Color.FromArgb(246, 240, 222);
			Cursor = Cursors.Hand;
			AccessibleName = "Home — return to BIMlify tools";
			AccessibleRole = AccessibleRole.PushButton;
			MouseEnter += (object s, EventArgs e) =>
			{
				_hover = true;
				Invalidate();
			};
			MouseLeave += (object s, EventArgs e) =>
			{
				_hover = false;
				Invalidate();
			};
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			e.Graphics.Clear(Parent?.BackColor ?? Color.FromArgb(246, 240, 222));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			Rectangle clientRectangle = ClientRectangle;
			clientRectangle.Width--;
			clientRectangle.Height--;
			using (GraphicsPath graphicsPath = new GraphicsPath())
			{
				int num = 16;
				graphicsPath.AddArc(clientRectangle.Left, clientRectangle.Top, num, num, 180f, 90f);
				graphicsPath.AddArc(clientRectangle.Right - num, clientRectangle.Top, num, num, 270f, 90f);
				graphicsPath.AddArc(clientRectangle.Right - num, clientRectangle.Bottom - num, num, num, 0f, 90f);
				graphicsPath.AddArc(clientRectangle.Left, clientRectangle.Bottom - num, num, num, 90f, 90f);
				graphicsPath.CloseFigure();
				using (SolidBrush brush = new SolidBrush(_hover ? Color.FromArgb(255, 249, 231) : Color.FromArgb(255, 252, 242)))
				{
					e.Graphics.FillPath(brush, graphicsPath);
				}
				using Pen pen = new Pen(Color.FromArgb(214, 171, 61), _hover ? 1.15f : 0.6f);
				e.Graphics.DrawPath(pen, graphicsPath);
			}
			GraphicsState gstate = e.Graphics.Save();
			float num2 = (_hover ? 1.14f : 1f);
			e.Graphics.TranslateTransform((float)Width / 2f, (float)Height / 2f);
			e.Graphics.ScaleTransform(num2, num2);
			e.Graphics.TranslateTransform((float)(-Width) / 2f, (float)(-Height) / 2f);
			using (Pen pen2 = new Pen(Color.FromArgb(214, 171, 61), 2f))
			{
				LineCap startCap = (pen2.EndCap = LineCap.Round);
				pen2.StartCap = startCap;
				float num3 = (float)Width / 2f;
				float num4 = (float)Height / 2f;
				e.Graphics.DrawLines(pen2, new PointF[3]
				{
					new PointF(num3 - 10f, num4 - 1f),
					new PointF(num3, num4 - 10f),
					new PointF(num3 + 10f, num4 - 1f)
				});
				e.Graphics.DrawLine(pen2, num3 - 7f, num4 - 2f, num3 - 7f, num4 + 9f);
				e.Graphics.DrawLine(pen2, num3 + 7f, num4 - 2f, num3 + 7f, num4 + 9f);
				e.Graphics.DrawLine(pen2, num3 - 7f, num4 + 9f, num3 - 2f, num4 + 9f);
				e.Graphics.DrawLine(pen2, num3 + 2f, num4 + 9f, num3 + 7f, num4 + 9f);
				e.Graphics.DrawLine(pen2, num3 - 2f, num4 + 9f, num3 - 2f, num4 + 3f);
				e.Graphics.DrawLine(pen2, num3 + 2f, num4 + 9f, num3 + 2f, num4 + 3f);
				e.Graphics.DrawLine(pen2, num3 - 2f, num4 + 3f, num3 + 2f, num4 + 3f);
			}
			e.Graphics.Restore(gstate);
		}
	}

	private sealed class SearchRailButton : Control
	{
		private bool _hover;

		internal SearchRailButton()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
			Cursor = Cursors.Hand;
			BackColor = Color.FromArgb(246, 240, 222);
		}

		protected override void OnMouseEnter(EventArgs e)
		{
			_hover = true;
			Invalidate();
			base.OnMouseEnter(e);
		}

		protected override void OnMouseLeave(EventArgs e)
		{
			_hover = false;
			Invalidate();
			base.OnMouseLeave(e);
		}

		protected override void OnPaintBackground(PaintEventArgs e)
		{
			e.Graphics.Clear(Parent?.BackColor ?? Color.FromArgb(246, 240, 222));
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			base.OnPaint(e);
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			Rectangle r = new Rectangle(0, 0, Width - 1, Height - 1);
			bool flag = _hover || Focused;
			using (GraphicsPath path = RoundedSearchPath(r, 8))
			{
				using SolidBrush brush = new SolidBrush(_hover ? Color.FromArgb(255, 249, 231) : Color.FromArgb(255, 252, 242));
				using Pen pen = new Pen(Color.FromArgb(214, 171, 61), flag ? 1.15f : 0.6f);
				e.Graphics.FillPath(brush, path);
				e.Graphics.DrawPath(pen, path);
			}
			GraphicsState gstate = e.Graphics.Save();
			float num = (_hover ? 1.14f : 1f);
			e.Graphics.TranslateTransform(21f, 21f);
			e.Graphics.ScaleTransform(num, num);
			e.Graphics.TranslateTransform(-21f, -21f);
			using (Pen pen2 = new Pen(Color.FromArgb(214, 171, 61), 2f))
			{
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				e.Graphics.DrawEllipse(pen2, 13, 12, 12, 12);
				e.Graphics.DrawLine(pen2, 23, 23, 29, 29);
			}
			e.Graphics.Restore(gstate);
		}

		private static GraphicsPath RoundedSearchPath(Rectangle r, int radius)
		{
			int num = radius * 2;
			GraphicsPath graphicsPath = new GraphicsPath();
			graphicsPath.AddArc(r.X, r.Y, num, num, 180f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Y, num, num, 270f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddArc(r.X, r.Bottom - num, num, num, 90f, 90f);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}
	}

	private sealed class GridEditEscapeFilter : IMessageFilter
	{
		private bool _cancelledGridEdit;

		public bool PreFilterMessage(ref Message message)
		{
			if (message.Msg != 256 || message.WParam.ToInt64() != 27)
			{
				return false;
			}
			bool flag = (message.LParam.ToInt64() & 0x40000000) != 0;
			if (!flag)
			{
				_cancelledGridEdit = false;
			}
			Control control = Control.FromChildHandle(message.HWnd);
			while (control != null && !(control is DataGridView))
			{
				control = control.Parent;
			}
			if (!(control is DataGridView dataGridView))
			{
				return false;
			}
			Form form = dataGridView.FindForm();
			if (form == null || (!form.Text.StartsWith("BIMlify", StringComparison.OrdinalIgnoreCase) && !(form.GetType().Assembly.GetName().Name ?? "").StartsWith("BIMlify.", StringComparison.OrdinalIgnoreCase)))
			{
				return false;
			}
			if (flag && _cancelledGridEdit)
			{
				return true;
			}
			if (!dataGridView.IsCurrentCellInEditMode)
			{
				return false;
			}
			CancelGridEdit(dataGridView);
			_cancelledGridEdit = true;
			return true;
		}
	}

	private const string DefaultSupabaseProjectUrl = "https://kragfkqugjicvozoehxy.supabase.co";

	private const string DefaultSupabasePublishableKey = "sb_publishable_1fjuWypoSRpN7FdQS4ToKw_97FdvT3T";

	private static UIApplication _application;

	private static Form _dashboard;

	private static Form _quickBarRestoreHook;

	private static readonly List<Form> _quickBarMinimizedTools = new List<Form>();

	private static Label _status;

	private static DateTime _statusChanged = DateTime.MinValue;

	private static string _pendingTool = "";

	private static Label _greeting;

	private static Label _greetingNameLabel;

	private static string _greetingName = "Architect";

	private static Timer _statusTimer;

	private static Timer _quickBarToolsTimer;

	private static AuthSession _activeSession;

	private static readonly object AuthSessionSync = new object();

	private static readonly MethodInfo RaiseClick = typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic);

	private static readonly Color Muted = Color.FromArgb(148, 151, 154);

	private static readonly Color Green = Color.FromArgb(93, 137, 100);

	private static readonly Color Red = Color.FromArgb(171, 105, 99);

	private static readonly Color Gold = Color.FromArgb(214, 171, 61);

	private static byte[] pendingAvatar;

	private static bool removeAvatarPending;

	private static readonly byte[] AuthSessionEntropy = Encoding.UTF8.GetBytes("BIMlify.Auth.Session.v1");

	private const int CompactFooterInset = 28;

	private static readonly ConditionalWeakTable<TextBox, ComboBox> compatibleViewFilters = new ConditionalWeakTable<TextBox, ComboBox>();

	private static FormWindowState workspaceWindowState = FormWindowState.Normal;

	private static readonly Font DropdownFont = new Font("Segoe UI", 8f);

	private static readonly Color DropdownText = Color.FromArgb(96, 106, 116);

	private static readonly Color DropdownFill = Color.FromArgb(255, 245, 215);

	[ThreadStatic]
	private static bool _gridEditEscapeInstalled;

	[ThreadStatic]
	private static DataGridView _cancellingGrid;

	internal static Form DashboardWindow => _dashboard;

	public static void InitializeQuickBar(Form bar, Control tools, IntPtr revitHandle, bool autoHide)
	{
		if (bar == null || bar.IsDisposed)
		{
			return;
		}
		Timer timer = null;
		try
		{
			Func<Rectangle> area = () => ((revitHandle == IntPtr.Zero) ? Screen.FromControl(bar) : Screen.FromHandle(revitHandle)).WorkingArea;
			Func<int> width = () =>
			{
				int num = ((revitHandle != IntPtr.Zero && GetQuickBarWindowRect(revitHandle, out var rect)) ? (rect.Right - rect.Left) : 0);
				int width2 = area().Width;
				int val = Math.Min(900, Math.Max(1, width2 - 24));
				return Math.Max(val, Math.Min(1100, Math.Min((num >= 900) ? num : width2, width2 - 24)));
			};
			Func<Point> dock = () =>
			{
				if (revitHandle != IntPtr.Zero && GetQuickBarWindowRect(revitHandle, out var rect))
				{
					return new Point(rect.Left + Math.Max(0, (rect.Right - rect.Left - bar.Width) / 2), Math.Max(rect.Top, rect.Bottom - bar.Height - 38));
				}
				Rectangle rectangle = area();
				return new Point(rectangle.Left + Math.Max(0, (rectangle.Width - bar.Width) / 2), Math.Max(rectangle.Top, rectangle.Bottom - bar.Height - 8));
			};
			bar.MinimumSize = new Size(Math.Min(900, width()), 76);
			bar.MaximumSize = new Size(1100, 76);
			bar.Size = new Size(width(), 76);
			bar.Location = dock();
			bool docked = true;
			bool moving = false;
			Action clamp = () =>
			{
				Rectangle workingArea = Screen.FromRectangle(bar.Bounds).WorkingArea;
				Point point = new Point(Math.Max(workingArea.Left, Math.Min(workingArea.Right - bar.Width, bar.Left)), Math.Max(workingArea.Top, Math.Min(workingArea.Bottom - bar.Height, bar.Top)));
				if (bar.Location != point)
				{
					bar.Location = point;
				}
			};
			EventHandler moved = (object sender, EventArgs args) =>
			{
				if (moving || bar.IsDisposed)
				{
					return;
				}
				docked = false;
				moving = true;
				try
				{
					clamp();
				}
				catch (Exception error2)
				{
					LogQuickBarError(error2);
				}
				finally
				{
					moving = false;
				}
			};
			tools?.PerformLayout();
			bar.Invalidate(invalidateChildren: true);
			timer = new Timer
			{
				Interval = 60
			};
			DateTime shownAt = DateTime.UtcNow;
			timer.Tick += (object sender, EventArgs args) =>
			{
				if (bar.IsDisposed | moving)
				{
					return;
				}
				moving = true;
				try
				{
					int num = width();
					if (bar.Width != num)
					{
						bar.Width = num;
					}
					Point point = dock();
					int num2 = Math.Max(360, bar.Width / 2);
					int num3 = Math.Max(200, bar.Height * 3);
					if (docked || (Math.Abs(bar.Left - point.X) <= num2 && Math.Abs(bar.Top - point.Y) <= num3))
					{
						if (bar.Location != point)
						{
							bar.Location = point;
						}
						docked = true;
					}
					clamp();
					if (autoHide)
					{
						Rectangle bounds = bar.Bounds;
						bounds.Inflate(18, 18);
						double num4 = ((bounds.Contains(Cursor.Position) || (DateTime.UtcNow - shownAt).TotalMilliseconds < 1100.0) ? 1.0 : 0.82);
						double value = num4 - bar.Opacity;
						if (Math.Abs(value) > 0.005)
						{
							bar.Opacity += (double)Math.Sign(value) * Math.Min(0.06, Math.Abs(value));
						}
					}
				}
				catch (Exception error2)
				{
					timer.Stop();
					LogQuickBarError(error2);
				}
				finally
				{
					moving = false;
				}
			};
			bar.LocationChanged += moved;
			bar.FormClosed += (object sender, FormClosedEventArgs args) =>
			{
				bar.LocationChanged -= moved;
				timer.Dispose();
			};
			timer.Start();
		}
		catch (Exception error)
		{
			timer?.Dispose();
			LogQuickBarError(error);
		}
	}

	[DllImport("user32.dll", EntryPoint = "GetWindowRect")]
	private static extern bool GetQuickBarWindowRect(IntPtr handle, out QuickBarRect rect);

	private static void LogQuickBarError(Exception error)
	{
		try
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify");
			Directory.CreateDirectory(text);
			File.AppendAllText(Path.Combine(text, "QuickBar.log"), DateTime.Now.ToString("O") + " " + error?.ToString() + Environment.NewLine);
		}
		catch
		{
		}
	}

	public static void AttachToolSearchButton(Form owner, int top)
	{
		if (owner != null && !owner.IsDisposed)
		{
			Control control = Descendants(owner).FirstOrDefault((Control x) => x is Panel && x.Dock == DockStyle.Left && x.Width >= 50 && x.Width <= 72);
			if (control != null)
			{
				AttachToolSearchButton(control, owner, top);
			}
		}
	}

	public static void AttachToolSearchButton(Control rail, Form owner, int top)
	{
		AttachToolSearchButton(rail, owner, top, fromQualitySuite: false);
	}

	public static void AttachToolSearchButton(Control rail, Form owner, int top, bool fromQualitySuite)
	{
		if (rail == null || rail.IsDisposed || owner == null || owner.IsDisposed)
		{
			return;
		}
		bool flag = IsDashboardSidebar(rail);
		HideRedundantSidebarAction(rail);
		if (!rail.Controls.ContainsKey("BIMlifyToolSearch"))
		{
			int top2 = (flag ? 10 : 58);
			SearchRailButton searchRailButton = new SearchRailButton
			{
				Name = "BIMlifyToolSearch",
				Left = 8,
				Top = top2,
				Width = 42,
				Height = 42,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left),
				TabIndex = 2,
				TabStop = true,
				AccessibleName = "Search BIMlify tools",
				AccessibleRole = AccessibleRole.PushButton
			};
			ToolTip tip = new ToolTip
			{
				InitialDelay = 450,
				ReshowDelay = 100,
				AutoPopDelay = 4500,
				ShowAlways = true
			};
			tip.SetToolTip(searchRailButton, "Search BIMlify tools");
			searchRailButton.Click += (object s, EventArgs e) =>
			{
				ShowToolSearch(owner, fromQualitySuite);
			};
			rail.Controls.Add(searchRailButton);
			searchRailButton.BringToFront();
			searchRailButton.Disposed += (object s, EventArgs e) =>
			{
				tip.Dispose();
			};
		}
	}

	private static void HideRedundantSidebarAction(Control rail)
	{
		if (rail != null && !rail.IsDisposed)
		{
			Control control = (string.Equals(rail.GetType().Name, "BIMlifySidebar", StringComparison.Ordinal) ? rail : rail.Controls.Cast<Control>().FirstOrDefault((Control c) => string.Equals(c.GetType().Name, "BIMlifySidebar", StringComparison.Ordinal)));
			if (control != null)
			{
				bool flag = IsDashboardSidebar(rail);
			}
		}
	}

	private static bool IsDashboardSidebar(Control rail)
	{
		Control control;
		if (rail == null)
		{
			control = null;
		}
		else
		{
			control = (string.Equals(rail.GetType().Name, "BIMlifySidebar", StringComparison.Ordinal) ? rail : rail.Controls.Cast<Control>().FirstOrDefault((Control c) => string.Equals(c.GetType().Name, "BIMlifySidebar", StringComparison.Ordinal)));
		}
		if (control == null)
		{
			return false;
		}
		try
		{
			FieldInfo field = control.GetType().GetField("dashboard", BindingFlags.Instance | BindingFlags.NonPublic);
			return field != null && field.FieldType == typeof(bool) && (bool)field.GetValue(control);
		}
		catch
		{
			return false;
		}
	}

	public static void ShowToolSearch(Form owner)
	{
		ShowToolSearch(owner, fromQualitySuite: false);
	}

	public static void ShowAccount(Form owner)
	{
		if (owner == null || owner.IsDisposed)
		{
			return;
		}
		Form dialog = CreateSettingsStyleDialog();
		try
		{
			pendingAvatar = null;
			removeAvatarPending = false;
			Color backColor = Color.FromArgb(238, 241, 245);
			Color foreColor = Color.FromArgb(55, 67, 79);
			dialog.Text = "BIMlify — Account & Subscription";
			dialog.StartPosition = FormStartPosition.CenterScreen;
			dialog.Width = 600;
			dialog.Height = 430;
			dialog.MinimumSize = new Size(560, 410);
			dialog.MaximizeBox = true;
			dialog.MinimizeBox = true;
			dialog.ShowIcon = false;
			dialog.ShowInTaskbar = false;
			dialog.AutoScaleMode = AutoScaleMode.None;
			dialog.BackColor = backColor;
			dialog.Font = new Font("Segoe UI", 9f);
			Panel panel = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = backColor,
				Padding = new Padding(24, 14, 82, 12)
			};
			Label value = new Label
			{
				Text = "BIMlify Account",
				Left = 24,
				Top = 18,
				Width = 390,
				Height = 24,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 10f, FontStyle.Bold)
			};
			Label displayNameLabel = new Label
			{
				Text = "Display name (shown in your greeting)",
				Left = 124,
				Top = 52,
				Width = 290,
				Height = 18,
				ForeColor = Color.FromArgb(78, 85, 92),
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			TextBox displayName = new TextBox
			{
				Left = 124,
				Top = 72,
				Width = 332,
				Height = 26,
				Font = new Font("Segoe UI", 9f),
				MaxLength = 48
			};
			PictureBox avatar = new PictureBox
			{
				Left = 28,
				Top = 54,
				Width = 84,
				Height = 84,
				SizeMode = PictureBoxSizeMode.Zoom,
				BackColor = Color.Transparent
			};
			SetAvatarImage(avatar, CreateDefaultAvatar());
			Button choosePhoto = CreateSharedStyleButton("Choose photo", primary: false);
			choosePhoto.SetBounds(124, 103, 104, 28);
			choosePhoto.Enabled = false;
			Button removePhoto = CreateSharedStyleButton("Remove photo", primary: false);
			removePhoto.SetBounds(236, 103, 104, 28);
			removePhoto.Enabled = false;
			Button saveProfile = new Button
			{
				Text = "Save changes",
				FlatStyle = FlatStyle.Flat,
				UseVisualStyleBackColor = false,
				BackColor = Color.FromArgb(250, 230, 168),
				ForeColor = foreColor,
				Font = new Font("Segoe UI", 8f, FontStyle.Bold),
				Enabled = false
			};
			saveProfile.FlatAppearance.BorderSize = 1;
			saveProfile.FlatAppearance.BorderColor = Color.FromArgb(198, 151, 42);
			saveProfile.FlatAppearance.MouseOverBackColor = SelectionButtonColors.GoldHover;
			saveProfile.FlatAppearance.MouseDownBackColor = Color.FromArgb(250, 230, 168);
			saveProfile.SetBounds(348, 103, 108, 28);
			Label avatarHint = new Label
			{
				Text = "Optional photo",
				Left = 20,
				Top = 141,
				Width = 100,
				Height = 18,
				TextAlign = ContentAlignment.MiddleCenter,
				ForeColor = Color.FromArgb(105, 117, 129),
				BackColor = backColor,
				Font = new Font("Segoe UI", 7f)
			};
			Label emailLabel = new Label
			{
				Text = "Email",
				Left = 24,
				Top = 148,
				Width = 100,
				Height = 18,
				ForeColor = Color.FromArgb(78, 85, 92),
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			TextBox email = new TextBox
			{
				Left = 24,
				Top = 168,
				Width = 390,
				Height = 27,
				Font = new Font("Segoe UI", 9f)
			};
			Label passwordLabel = new Label
			{
				Text = "Password",
				Left = 24,
				Top = 202,
				Width = 100,
				Height = 18,
				ForeColor = Color.FromArgb(78, 85, 92),
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			TextBox password = new TextBox
			{
				Left = 24,
				Top = 222,
				Width = 390,
				Height = 27,
				Font = new Font("Segoe UI", 9f),
				UseSystemPasswordChar = true
			};
			Label status = new Label
			{
				Text = "Sign in, or create an account with a display name. You can add a photo after signing in.",
				Left = 24,
				Top = 260,
				Width = 430,
				Height = 54,
				ForeColor = Color.FromArgb(90, 96, 103),
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			LinkLabel modeToggle = new LinkLabel
			{
				Text = "New to BIMlify? Create an account",
				Left = 24,
				Top = 318,
				Width = 300,
				Height = 20,
				LinkColor = Gold,
				ActiveLinkColor = Gold,
				VisitedLinkColor = Gold,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			Button signIn = CreateSettingsStyleButton("Sign in", DialogResult.None);
			Button signUp = CreateSettingsStyleButton("Create account", DialogResult.None);
			Button button = signIn;
			int width = (signUp.Width = 112);
			button.Width = width;
			Button button2 = signIn;
			width = (signUp.Left = 0);
			button2.Left = width;
			Button button3 = signIn;
			width = (signUp.Height = 30);
			button3.Height = width;
			Button button4 = signIn;
			width = (signUp.Top = 3);
			button4.Top = width;
			signUp.Visible = false;
			Panel panel2 = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 64,
				BackColor = Color.FromArgb(216, 221, 227),
				Padding = new Padding(28, 12, 16, 8)
			};
			Panel panel3 = new Panel
			{
				Dock = DockStyle.Right,
				Width = 108,
				Height = 38,
				BackColor = panel2.BackColor
			};
			Panel panel4 = new Panel
			{
				Dock = DockStyle.Left,
				Width = 136,
				Height = 38,
				BackColor = panel2.BackColor
			};
			Button button5 = CreateSettingsStyleButton("Close", DialogResult.Cancel);
			button5.Left = 0;
			button5.Top = 3;
			button5.Width = 96;
			button5.Height = 30;
			panel4.Controls.Add(signIn);
			panel4.Controls.Add(signUp);
			panel3.Controls.Add(button5);
			panel2.Controls.Add(panel3);
			panel2.Controls.Add(panel4);
			panel.Controls.Add(value);
			panel.Controls.Add(avatar);
			panel.Controls.Add(avatarHint);
			panel.Controls.Add(displayNameLabel);
			panel.Controls.Add(displayName);
			panel.Controls.Add(choosePhoto);
			panel.Controls.Add(removePhoto);
			panel.Controls.Add(saveProfile);
			panel.Controls.Add(emailLabel);
			panel.Controls.Add(email);
			panel.Controls.Add(passwordLabel);
			panel.Controls.Add(password);
			panel.Controls.Add(status);
			panel.Controls.Add(modeToggle);
var recoveryLink = new LinkLabel { AutoSize = true, Font = modeToggle.Font, LinkColor = modeToggle.LinkColor, ActiveLinkColor = modeToggle.ActiveLinkColor, VisitedLinkColor = modeToggle.VisitedLinkColor, Text = "Forgot password?" };
panel.Controls.Add(recoveryLink);
			AddSettingsStyleMark(panel);
			dialog.Controls.Add(panel);
			dialog.Controls.Add(panel2);
			AddSettingsStyleTitleBar(dialog);
			ApplySettingsStyleWindowCorners(dialog);
			dialog.AcceptButton = signIn;
			dialog.CancelButton = button5;
			bool createMode = false;
			bool profileSaveInProgress = false;
			Action<bool> setMode = (bool create) =>
			{
				createMode = create;
				bool flag = _activeSession != null;
				PictureBox pictureBox = avatar;
				Label label = avatarHint;
				Button button6 = choosePhoto;
				Button button7 = removePhoto;
				bool flag2 = (saveProfile.Visible = flag);
				bool flag4 = (button7.Visible = flag2);
				bool flag6 = (button6.Visible = flag4);
				bool visible = (label.Visible = flag6);
				pictureBox.Visible = visible;
				Button button8 = choosePhoto;
				Button button9 = removePhoto;
				flag6 = (saveProfile.Enabled = flag);
				visible = (button9.Enabled = flag6);
				button8.Enabled = visible;
				Label label2 = displayNameLabel;
				visible = (displayName.Visible = flag | create);
				label2.Visible = visible;
				Label label3 = emailLabel;
				TextBox textBox = email;
				Label label4 = passwordLabel;
				flag4 = (password.Visible = !flag);
				flag6 = (label4.Visible = flag4);
				visible = (textBox.Visible = flag6);
				label3.Visible = visible;
				modeToggle.Visible = !flag;
recoveryLink.Visible = flag || !create;
recoveryLink.Text = flag ? "Change password" : "Forgot password?";
recoveryLink.Location = flag ? new Point(130, 164) : new Point(password.Left, 209);
				modeToggle.Text = (create ? "Already have an account? Sign in" : "New to BIMlify? Create an account");
				Form form = dialog;
				object acceptButton;
				if (!flag)
				{
					if (!create)
					{
						IButtonControl buttonControl = signIn;
						acceptButton = buttonControl;
					}
					else
					{
						IButtonControl buttonControl = signUp;
						acceptButton = buttonControl;
					}
				}
				else
				{
					acceptButton = null;
				}
				form.AcceptButton = (IButtonControl)acceptButton;
				if (flag)
				{
					Button button10 = choosePhoto;
					Button button11 = removePhoto;
					flag6 = (saveProfile.Enabled = true);
					visible = (button11.Enabled = flag6);
					button10.Enabled = visible;
					ApplyPrimaryAccountButtonStyle(saveProfile);
					displayNameLabel.SetBounds(130, 63, 340, 18);
					displayName.SetBounds(130, 88, 340, 27);
					avatar.SetBounds(28, 62, 84, 84);
					avatarHint.SetBounds(20, 149, 100, 18);
					choosePhoto.SetBounds(130, 128, 104, 28);
					removePhoto.SetBounds(246, 128, 104, 28);
					saveProfile.SetBounds(362, 128, 108, 28);
					status.SetBounds(24, 190, 430, 48);
				}
				else
				{
					displayNameLabel.SetBounds(24, 62, 290, 18);
					displayName.SetBounds(24, 86, 390, 27);
					emailLabel.Top = (create ? 129 : 87);
					email.Top = (create ? 152 : 110);
					passwordLabel.Top = (create ? 192 : 153);
					password.Top = (create ? 215 : 176);
					status.Top = (create ? 258 : 235);
					status.Height = 38;
					modeToggle.Top = status.Bottom + 10;
					signIn.Visible = !create;
					signUp.Visible = create;
					signUp.Text = "Create account";
					ApplySecondaryAccountButtonStyle(signUp);
				}
			};
			Action<AuthSession> showSignedIn = (AuthSession session) =>
			{
				_activeSession = session;
				email.Text = session.Email ?? "";
				displayName.Text = session.DisplayName ?? "";
				signIn.Visible = false;
				signUp.Visible = true;
				Button button6 = signIn;
				bool enabled = (signUp.Enabled = true);
				button6.Enabled = enabled;
				signUp.Text = "Sign out";
				ApplyPrimaryAccountButtonStyle(signUp);
				Button button7 = choosePhoto;
				Button button8 = removePhoto;
				bool flag2 = (saveProfile.Enabled = true);
				enabled = (button8.Enabled = flag2);
				button7.Enabled = enabled;
				setMode(obj: false);
				status.ForeColor = Color.FromArgb(93, 137, 100);
				status.Text = "Signed in as " + session.Email + ".";
				modeToggle.Visible = false;
				SetGreetingName(session.DisplayName);
				byte[] array2 = LoadProfileAvatar(session.UserId);
				if (array2 != null)
				{
					SetAvatarImage(avatar, array2);
				}
			};
			int restoreGeneration = 0;
			bool restorePending = false;
			AuthSession savedSession = _activeSession ?? LoadAuthSession();
			if (savedSession != null)
			{
				email.Text = savedSession.Email ?? "";
				displayName.Text = ((savedSession.DisplayName == "Architect") ? "" : (savedSession.DisplayName ?? ""));
				if (!string.IsNullOrWhiteSpace(savedSession.DisplayName))
				{
					SetGreetingName(savedSession.DisplayName);
				}
				byte[] array = LoadProfileAvatar(savedSession.UserId);
				if (array != null)
				{
					SetAvatarImage(avatar, array);
				}
				_activeSession = savedSession;
				showSignedIn(savedSession);
				restorePending = true;
				width = restoreGeneration + 1;
				restoreGeneration = width;
				int thisRestore = width;
				status.ForeColor = Color.FromArgb(90, 96, 103);
				status.Text = "Restoring your saved sign-in…";
				Task<AuthSession> task = Task.Run(() => RefreshAuthSession(savedSession, () => _activeSession == savedSession));
				Action<Task<AuthSession>> continuationAction = (Task<AuthSession> task2) =>
				{
					if (dialog.IsDisposed || !dialog.IsHandleCreated)
					{
						return;
					}
					try
					{
						dialog.BeginInvoke((Action)(() =>
						{
							if (!dialog.IsDisposed && thisRestore == restoreGeneration && restorePending && _activeSession == savedSession)
							{
								restorePending = false;
								AuthSession authSession = ((!task2.IsFaulted && !task2.IsCanceled) ? task2.Result : null);
								if (authSession != null && !string.IsNullOrEmpty(authSession.AccessToken))
								{
									showSignedIn(authSession);
								}
								else if (File.Exists(AuthSessionPath()))
								{
									showSignedIn(savedSession);
									status.ForeColor = Color.FromArgb(171, 137, 81);
									status.Text = "Could not verify the saved sign-in. Check your connection; Sign out is available.";
								}
								else
								{
									_activeSession = null;
									status.ForeColor = Color.FromArgb(171, 105, 99);
									status.Text = "Your saved sign-in has expired. Please sign in again.";
									Button button6 = signIn;
									bool enabled = (signUp.Enabled = true);
									button6.Enabled = enabled;
									signUp.Text = "Create account";
									setMode(obj: false);
								}
							}
						}));
					}
					catch
					{
					}
				};
				task.ContinueWith(continuationAction);
				Task.Delay(8000).ContinueWith((Task _) =>
				{
					if (dialog.IsDisposed || !dialog.IsHandleCreated)
					{
						return;
					}
					try
					{
						dialog.BeginInvoke((Action)(() =>
						{
							if (!dialog.IsDisposed && thisRestore == restoreGeneration && restorePending && _activeSession == savedSession)
							{
								status.ForeColor = Color.FromArgb(171, 137, 81);
								status.Text = "Sign-in check is taking longer. Your saved account and Sign out remain available.";
							}
						}));
					}
					catch
					{
					}
				});
			}
			Action<bool> authenticate = (bool createAccount) =>
			{
				restorePending = false;
				restoreGeneration++;
				string address = (email.Text ?? string.Empty).Trim();
				string secret = password.Text ?? string.Empty;
				string name = (displayName.Text ?? string.Empty).Trim();
				if (address.Length == 0 || address.IndexOf('@') < 1 || secret.Length < 6)
				{
					status.ForeColor = Color.FromArgb(171, 105, 99);
					status.Text = "Enter a valid email and a password with at least 6 characters.";
				}
				else if (createAccount && name.Length < 2)
				{
					status.ForeColor = Color.FromArgb(171, 105, 99);
					status.Text = "Enter the display name you want shown in the dashboard greeting.";
					displayName.Focus();
				}
				else
				{
					Button button6 = signIn;
					bool enabled = (signUp.Enabled = false);
					button6.Enabled = enabled;
					status.ForeColor = Color.FromArgb(90, 96, 103);
					status.Text = (createAccount ? "Creating your account…" : "Signing in…");
					Task.Run(() => SendAuthRequest(createAccount, address, secret, name)).ContinueWith((Task<AuthResult> task2) =>
					{
						if (dialog.IsDisposed || !dialog.IsHandleCreated)
						{
							return;
						}
						try
						{
							dialog.BeginInvoke((Action)(() =>
							{
								if (!dialog.IsDisposed)
								{
									Button button7 = signIn;
									bool enabled2 = (signUp.Enabled = true);
									button7.Enabled = enabled2;
									if (task2.IsFaulted || task2.Result == null)
									{
										status.ForeColor = Color.FromArgb(171, 105, 99);
										status.Text = "Could not reach Supabase. Check your connection and try again.";
									}
									else
									{
										AuthResult result = task2.Result;
										status.ForeColor = (result.Success ? Color.FromArgb(93, 137, 100) : Color.FromArgb(171, 105, 99));
										status.Text = result.Message;
										if (!string.IsNullOrEmpty(result.AccessToken))
										{
											AuthSession authSession = (_activeSession = CreateAuthSession(address, result));
											bool flag3 = !string.IsNullOrEmpty(result.RefreshToken) && SaveAuthSession(authSession);
											showSignedIn(authSession);
											if (!flag3)
											{
												status.Text = "Signed in, but this session could not be saved for next time.";
											}
										}
										else
										{
											Button button8 = signIn;
											enabled2 = (signUp.Enabled = true);
											button8.Enabled = enabled2;
											if (createAccount && result.Success)
											{
												setMode(obj: false);
												password.Clear();
											}
										}
									}
								}
							}));
						}
						catch
						{
						}
					});
				}
			};
						recoveryLink.LinkClicked += async (_, __) =>
			{
				string address = (_activeSession?.Email ?? email.Text).Trim();
				if (!IsRecoveryEmail(address))
				{
					status.Text = "Enter your account email address first.";
					return;
				}
				recoveryLink.Enabled = false;
				status.Text = "Requesting a secure password link…";
				try
				{
					await Task.Run(() => RequestPasswordRecovery(address));
					if (!dialog.IsDisposed)
						status.Text = "If this address has a BIMlify account, a password reset link will be sent.";
				}
				catch
				{
					if (!dialog.IsDisposed)
						status.Text = "Could not request a password link. Check your connection and try again.";
				}
				finally
				{
					if (!dialog.IsDisposed)
						recoveryLink.Enabled = true;
				}
			};
modeToggle.LinkClicked += (object s, LinkLabelLinkClickedEventArgs e) =>
			{
				setMode(!createMode);
				status.ForeColor = Color.FromArgb(90, 96, 103);
				status.Text = (createMode ? "Create an account with your name, email and password." : "Sign in to your existing BIMlify account.");
				if (createMode)
				{
					displayName.Focus();
				}
				else
				{
					email.Focus();
				}
			};
			signIn.Click += (object s, EventArgs e) =>
			{
				authenticate(obj: false);
			};
			signUp.Click += (object s, EventArgs e) =>
			{
				AuthSession activeSession = _activeSession;
				if (activeSession != null)
				{
					string token = activeSession.AccessToken;
					_activeSession = null;
					ClearAuthSession();
					SetGreetingName("Architect");
					signIn.Enabled = true;
					signUp.Text = "Create account";
					setMode(obj: false);
					Button button6 = choosePhoto;
					Button button7 = removePhoto;
					bool flag = (saveProfile.Enabled = false);
					bool enabled = (button7.Enabled = flag);
					button6.Enabled = enabled;
					displayName.Text = "";
					password.Text = "";
					SetAvatarImage(avatar, CreateDefaultAvatar());
					if (!string.IsNullOrEmpty(token))
					{
						Task.Run(() =>
						{
							SendSignOut(token);
						});
					}
					status.ForeColor = Color.FromArgb(90, 96, 103);
					status.Text = "Signed out.";
				}
				else
				{
					authenticate(obj: true);
				}
			};
			saveProfile.Click += (object s, EventArgs e) =>
			{
				if (!profileSaveInProgress)
				{
					string name = (displayName.Text ?? "").Trim();
					AuthSession session = _activeSession;
					if (session == null || name.Length < 2)
					{
						status.ForeColor = Color.FromArgb(171, 105, 99);
						status.Text = "Enter a display name with at least 2 characters.";
					}
					else
					{
						byte[] array2 = pendingAvatar;
						bool flag = removeAvatarPending;
						string previousName = session.DisplayName;
						profileSaveInProgress = true;
						try
						{
							session.DisplayName = name;
							if (flag && !RemoveProfileAvatar(session.UserId))
							{
								throw new IOException("Photo could not be removed.");
							}
							if (array2 != null)
							{
								SaveProfileAvatar(session.UserId, array2);
							}
							if (!SaveAuthSession(session))
							{
								throw new InvalidOperationException("Local session could not be saved.");
							}
						}
						catch
						{
							profileSaveInProgress = false;
							session.DisplayName = previousName;
							status.ForeColor = Color.FromArgb(171, 105, 99);
							status.Text = "Could not save the profile on this Windows account.";
							return;
						}
						_activeSession = session;
						pendingAvatar = null;
						removeAvatarPending = false;
						SetGreetingName(name);
						Button button6 = choosePhoto;
						bool enabled = (removePhoto.Enabled = false);
						button6.Enabled = enabled;
						saveProfile.Enabled = true;
						ApplyPrimaryAccountButtonStyle(saveProfile);
						status.ForeColor = Color.FromArgb(90, 96, 103);
						status.Text = "Saved on this device. Syncing account name…";
						Task.Run(() => string.Equals(previousName ?? "", name, StringComparison.Ordinal) || UpdateProfileName(session, name)).ContinueWith((Task<bool> task2) =>
						{
							if (dialog.IsDisposed || !dialog.IsHandleCreated)
							{
								return;
							}
							try
							{
								dialog.BeginInvoke((Action)(() =>
								{
									profileSaveInProgress = false;
									Button button7 = saveProfile;
									Button button8 = choosePhoto;
									bool flag3 = (removePhoto.Enabled = true);
									bool enabled2 = (button8.Enabled = flag3);
									button7.Enabled = enabled2;
									ApplyPrimaryAccountButtonStyle(saveProfile);
									if (!task2.IsFaulted && task2.Result)
									{
										status.ForeColor = Color.FromArgb(93, 137, 100);
										status.Text = "Profile saved and account name synced.";
									}
									else
									{
										status.ForeColor = Color.FromArgb(171, 137, 81);
										status.Text = "Saved on this device; account sync will retry next sign-in.";
									}
								}));
							}
							catch
							{
							}
						});
					}
				}
			};
			choosePhoto.Click += (object s, EventArgs e) =>
			{
				AuthSession activeSession = _activeSession;
				if (activeSession == null)
				{
					return;
				}
				using OpenFileDialog openFileDialog = new OpenFileDialog
				{
					Title = "Choose a profile picture",
					Filter = "Image files|*.png;*.jpg;*.jpeg;*.bmp|All files|*.*",
					CheckFileExists = true
				};
				if (openFileDialog.ShowDialog(dialog) != DialogResult.OK)
				{
					return;
				}
				try
				{
					byte[] bytes = (pendingAvatar = NormalizeAvatar(openFileDialog.FileName));
					removeAvatarPending = false;
					SetAvatarImage(avatar, bytes);
					status.ForeColor = Color.FromArgb(90, 96, 103);
					status.Text = "Photo selected. Select Save changes to keep it.";
				}
				catch
				{
					status.ForeColor = Color.FromArgb(171, 105, 99);
					status.Text = "Could not load that picture. Choose a PNG, JPG or BMP image.";
				}
			};
			removePhoto.Click += (object s, EventArgs e) =>
			{
				if (_activeSession != null)
				{
					pendingAvatar = null;
					removeAvatarPending = true;
					SetAvatarImage(avatar, CreateDefaultAvatar());
					status.ForeColor = Color.FromArgb(90, 96, 103);
					status.Text = "Photo removal selected. Select Save changes to confirm.";
				}
			};
			dialog.FormClosed += (object s, FormClosedEventArgs e) =>
			{
				pendingAvatar = null;
				removeAvatarPending = false;
				Image image = avatar.Image;
				avatar.Image = null;
				image?.Dispose();
			};
			setMode(obj: false);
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

	private static string AuthSessionPath()
	{
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "auth.session");
	}

	private static bool SaveAuthSession(AuthSession session)
	{
		if (session == null || string.IsNullOrWhiteSpace(session.Email) || string.IsNullOrWhiteSpace(session.RefreshToken))
		{
			return false;
		}
		try
		{
			string path = AuthSessionPath();
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string[] source = new string[4]
			{
				session.Email,
				session.RefreshToken,
				session.UserId ?? "",
				session.DisplayName ?? ""
			};
			byte[] bytes = Encoding.UTF8.GetBytes(string.Join("\n", source.Select((string x) => Convert.ToBase64String(Encoding.UTF8.GetBytes(x)))));
			byte[] bytes2 = ProtectedData.Protect(bytes, AuthSessionEntropy, DataProtectionScope.CurrentUser);
			File.WriteAllBytes(path, bytes2);
			Array.Clear(bytes, 0, bytes.Length);
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static AuthSession LoadAuthSession()
	{
		try
		{
			string path = AuthSessionPath();
			if (!File.Exists(path))
			{
				return null;
			}
			byte[] encryptedData = File.ReadAllBytes(path);
			byte[] array = ProtectedData.Unprotect(encryptedData, AuthSessionEntropy, DataProtectionScope.CurrentUser);
			string text = Encoding.UTF8.GetString(array);
			Array.Clear(array, 0, array.Length);
			string[] fields = text.Split('\n');
			if (fields.Length < 2)
			{
				return null;
			}
			return new AuthSession
			{
				Email = Decode(0).Trim(),
				RefreshToken = Decode(1).Trim(),
				UserId = ((fields.Length > 2) ? Decode(2) : ""),
				DisplayName = ((fields.Length > 3) ? Decode(3) : "")
			};
			string Decode(int i)
			{
				try
				{
					return Encoding.UTF8.GetString(Convert.FromBase64String(fields[i]));
				}
				catch
				{
					return fields[i];
				}
			}
		}
		catch
		{
			return null;
		}
	}

	private static void ClearAuthSession()
	{
		try
		{
			string path = AuthSessionPath();
			if (File.Exists(path))
			{
				File.Delete(path);
			}
		}
		catch
		{
		}
	}

	private static string SupabaseConfig(string name)
	{
		string result;
		if (string.Equals(name, "ProjectUrl", StringComparison.OrdinalIgnoreCase))
		{
			result = "https://kragfkqugjicvozoehxy.supabase.co";
		}
		else
		{
			result = (string.Equals(name, "PublishableKey", StringComparison.OrdinalIgnoreCase) ? "sb_publishable_1fjuWypoSRpN7FdQS4ToKw_97FdvT3T" : null);
		}
		try
		{
			string path = Path.Combine(Path.GetDirectoryName(typeof(DashboardEnhancements).Assembly.Location), "BIMlify.Supabase.config");
			if (!File.Exists(path))
			{
				return result;
			}
			string[] array = File.ReadAllLines(path);
			foreach (string text in array)
			{
				int num = text.IndexOf('=');
				if (num > 0 && string.Equals(text.Substring(0, num).Trim(), name, StringComparison.OrdinalIgnoreCase))
				{
					return text.Substring(num + 1).Trim();
				}
			}
		}
		catch
		{
		}
		return result;
	}

		private static bool IsRecoveryEmail(string address)
	{
		if (string.IsNullOrWhiteSpace(address)) return false;
        try { return new System.Net.Mail.MailAddress(address).Address == address; }
		catch (FormatException) { return false; }
        catch (System.ArgumentException) { return false; }
	}

	private static void RequestPasswordRecovery(string address)
	{
		const string redirect = "https://bimlify-privacy-policy.sparsemodel64.chatgpt.site/reset-password/";
		string origin = SupabaseConfig("ProjectUrl");
		string key = SupabaseConfig("PublishableKey");
		if (string.IsNullOrWhiteSpace(origin) || string.IsNullOrWhiteSpace(key))
			throw new InvalidOperationException("Missing account service configuration.");

		var request = (HttpWebRequest)WebRequest.Create(origin.TrimEnd('/') + "/auth/v1/recover?redirect_to=" + Uri.EscapeDataString(redirect));
		request.Method = "POST";
		request.ContentType = "application/json";
		request.Headers["apikey"] = key;
		request.Timeout = 20000;
		request.ReadWriteTimeout = 20000;
		byte[] bytes = Encoding.UTF8.GetBytes("{\"email\":\"" + EscapeJson(address) + "\"}");
		request.ContentLength = bytes.Length;
		using (var stream = request.GetRequestStream())
			stream.Write(bytes, 0, bytes.Length);
		using (var response = request.GetResponse()) { }
	}

private static AuthResult SendAuthRequest(bool createAccount, string email, string password, string displayName)
	{
		ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
		string text = SupabaseConfig("ProjectUrl");
		string value = SupabaseConfig("PublishableKey");
		if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(value))
		{
			return new AuthResult
			{
				Success = false,
				Message = "Supabase settings are missing. Please contact BIMlify support."
			};
		}
		string requestUriString = text.TrimEnd('/') + (createAccount ? "/auth/v1/signup" : "/auth/v1/token?grant_type=password");
		string s = "{\"email\":\"" + EscapeJson(email) + "\",\"password\":\"" + EscapeJson(password) + "\"" + (createAccount ? (",\"data\":{\"display_name\":\"" + EscapeJson(displayName) + "\"}") : "") + "}";
		HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(requestUriString);
		httpWebRequest.Method = "POST";
		httpWebRequest.ContentType = "application/json";
		httpWebRequest.Accept = "application/json";
		httpWebRequest.Headers["apikey"] = value;
		httpWebRequest.Timeout = 20000;
		httpWebRequest.ReadWriteTimeout = 20000;
		byte[] bytes = Encoding.UTF8.GetBytes(s);
		httpWebRequest.ContentLength = bytes.Length;
		using (Stream stream = httpWebRequest.GetRequestStream())
		{
			stream.Write(bytes, 0, bytes.Length);
		}
		string json;
		HttpStatusCode statusCode;
		try
		{
			using HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse();
			using StreamReader streamReader = new StreamReader(httpWebResponse.GetResponseStream());
			json = streamReader.ReadToEnd();
			statusCode = httpWebResponse.StatusCode;
		}
		catch (WebException ex)
		{
			if (!(ex.Response is HttpWebResponse httpWebResponse2))
			{
				throw;
			}
			using (httpWebResponse2)
			{
				using StreamReader streamReader2 = new StreamReader(httpWebResponse2.GetResponseStream());
				return new AuthResult
				{
					Success = false,
					Message = AuthError(streamReader2.ReadToEnd(), httpWebResponse2.StatusCode)
				};
			}
		}
		AuthResult authResult = ParseAuthResult(json);
		if (!string.IsNullOrEmpty(authResult.AccessToken))
		{
			authResult.Success = true;
			authResult.Message = "Signed in.";
			return authResult;
		}
		if (createAccount && statusCode >= HttpStatusCode.OK && statusCode < HttpStatusCode.MultipleChoices)
		{
			return new AuthResult
			{
				Success = true,
				DisplayName = displayName,
				Message = "Account created. Check your email to confirm your address, then sign in."
			};
		}
		return new AuthResult
		{
			Success = false,
			Message = "Supabase returned an unexpected response. Please try again."
		};
	}

	private static AuthResult SendRefreshRequest(string refreshToken)
	{
		ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
		string text = SupabaseConfig("ProjectUrl");
		string value = SupabaseConfig("PublishableKey");
		if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(value) || string.IsNullOrWhiteSpace(refreshToken))
		{
			return new AuthResult
			{
				Success = false,
				Message = "Saved sign-in data is unavailable."
			};
		}
		HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(text.TrimEnd('/') + "/auth/v1/token?grant_type=refresh_token");
		httpWebRequest.Method = "POST";
		httpWebRequest.ContentType = "application/json";
		httpWebRequest.Accept = "application/json";
		httpWebRequest.Headers["apikey"] = value;
		httpWebRequest.Timeout = 20000;
		httpWebRequest.ReadWriteTimeout = 20000;
		byte[] bytes = Encoding.UTF8.GetBytes("{\"refresh_token\":\"" + EscapeJson(refreshToken) + "\"}");
		httpWebRequest.ContentLength = bytes.Length;
		using (Stream stream = httpWebRequest.GetRequestStream())
		{
			stream.Write(bytes, 0, bytes.Length);
		}
		string json;
		try
		{
			using HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse();
			using StreamReader streamReader = new StreamReader(httpWebResponse.GetResponseStream());
			json = streamReader.ReadToEnd();
		}
		catch (WebException ex)
		{
			if (!(ex.Response is HttpWebResponse httpWebResponse2))
			{
				throw;
			}
			using (httpWebResponse2)
			{
				using StreamReader streamReader2 = new StreamReader(httpWebResponse2.GetResponseStream());
				return new AuthResult
				{
					Success = false,
					Message = AuthError(streamReader2.ReadToEnd(), httpWebResponse2.StatusCode)
				};
			}
		}
		AuthResult authResult = ParseAuthResult(json);
		return (!string.IsNullOrEmpty(authResult.AccessToken) && !string.IsNullOrEmpty(authResult.RefreshToken)) ? CompleteAuthResult(authResult) : new AuthResult
		{
			Success = false,
			Message = "Supabase returned an unexpected response. Please sign in again."
		};
	}

	private static AuthResult ParseAuthResult(string json)
	{
		string accessToken = JsonString(json, "access_token");
		string refreshToken = JsonString(json, "refresh_token");
		string userId = JsonString(json, "id");
		string displayName = JsonString(json, "display_name");
		int result = 3600;
		int.TryParse(Regex.Match(json ?? "", "\\\"expires_in\\\"\\s*:\\s*(\\d+)").Groups[1].Value, out result);
		return new AuthResult
		{
			AccessToken = accessToken,
			RefreshToken = refreshToken,
			UserId = userId,
			DisplayName = displayName,
			ExpiresIn = result
		};
	}

	private static AuthResult CompleteAuthResult(AuthResult result)
	{
		result.Success = true;
		result.Message = "Signed in.";
		return result;
	}

	private static string JsonString(string json, string key)
	{
		if (string.IsNullOrEmpty(json))
		{
			return "";
		}
		Match match = Regex.Match(json, "\\\"" + Regex.Escape(key) + "\\\"\\s*:\\s*\\\"((?:\\\\.|[^\\\"])*)\\\"", RegexOptions.IgnoreCase);
		return match.Success ? Regex.Unescape(match.Groups[1].Value) : "";
	}

	private static AuthSession CreateAuthSession(string email, AuthResult result)
	{
		return new AuthSession
		{
			Email = email,
			RefreshToken = result.RefreshToken,
			AccessToken = result.AccessToken,
			UserId = result.UserId,
			DisplayName = (string.IsNullOrWhiteSpace(result.DisplayName) ? "Architect" : result.DisplayName),
			ExpiresAt = DateTime.UtcNow.AddSeconds(Math.Max(60, result.ExpiresIn - 60))
		};
	}

	private static AuthSession RefreshAuthSession(AuthSession saved, Func<bool> mayCommit = null)
	{
		if (saved == null || string.IsNullOrEmpty(saved.RefreshToken))
		{
			return null;
		}
		lock (AuthSessionSync)
		{
			if (saved.ExpiresAt > DateTime.UtcNow.AddMinutes(1.0) && !string.IsNullOrEmpty(saved.AccessToken))
			{
				return saved;
			}
			AuthResult authResult = SendRefreshRequest(saved.RefreshToken);
			if (authResult == null || !authResult.Success)
			{
				string text = ((authResult == null) ? "" : (authResult.Message ?? ""));
				if (text.IndexOf("refresh token", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("invalid grant", StringComparison.OrdinalIgnoreCase) >= 0 || text.IndexOf("token not found", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					ClearAuthSession();
				}
				return null;
			}
			AuthSession authSession = CreateAuthSession(saved.Email, authResult);
			if (string.IsNullOrEmpty(authSession.UserId))
			{
				authSession.UserId = saved.UserId;
			}
			if (string.IsNullOrEmpty(authSession.DisplayName) || authSession.DisplayName == "Architect")
			{
				authSession.DisplayName = saved.DisplayName;
			}
			if (mayCommit != null && !mayCommit())
			{
				return null;
			}
			saved.AccessToken = authSession.AccessToken;
			saved.RefreshToken = authSession.RefreshToken;
			saved.UserId = authSession.UserId;
			saved.DisplayName = authSession.DisplayName;
			saved.ExpiresAt = authSession.ExpiresAt;
			SaveAuthSession(saved);
			return saved;
		}
	}

	private static bool UpdateProfileName(AuthSession session, string name)
	{
		try
		{
			session = RefreshAuthSession(session);
			if (session == null || string.IsNullOrEmpty(session.AccessToken))
			{
				return false;
			}
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(SupabaseConfig("ProjectUrl").TrimEnd('/') + "/auth/v1/user");
			httpWebRequest.Method = "PUT";
			httpWebRequest.ContentType = "application/json";
			httpWebRequest.Headers["apikey"] = SupabaseConfig("PublishableKey");
			httpWebRequest.Headers["Authorization"] = "Bearer " + session.AccessToken;
			httpWebRequest.Timeout = 20000;
			byte[] bytes = Encoding.UTF8.GetBytes("{\"data\":{\"display_name\":\"" + EscapeJson(name) + "\"}}");
			httpWebRequest.ContentLength = bytes.Length;
			using (Stream stream = httpWebRequest.GetRequestStream())
			{
				stream.Write(bytes, 0, bytes.Length);
			}
			using HttpWebResponse httpWebResponse = (HttpWebResponse)httpWebRequest.GetResponse();
			bool flag = httpWebResponse.StatusCode >= HttpStatusCode.OK && httpWebResponse.StatusCode < HttpStatusCode.MultipleChoices;
			if (flag)
			{
				session.DisplayName = name;
				SaveAuthSession(session);
			}
			return flag;
		}
		catch
		{
			return false;
		}
	}

	private static byte[] CreateDefaultAvatar()
	{
		using Bitmap bitmap = new Bitmap(128, 128);
		using Graphics graphics = Graphics.FromImage(bitmap);
		using SolidBrush brush = new SolidBrush(Color.FromArgb(250, 247, 238));
		using SolidBrush brush2 = new SolidBrush(Color.FromArgb(174, 181, 187));
		using MemoryStream memoryStream = new MemoryStream();
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.Clear(Color.Transparent);
		graphics.FillEllipse(brush, 3, 3, 122, 122);
		graphics.FillEllipse(brush2, 45, 28, 38, 38);
		graphics.FillEllipse(brush2, 25, 70, 78, 52);
		using Bitmap bitmap2 = RenderCircularAvatar(bitmap);
		bitmap2.Save(memoryStream, ImageFormat.Png);
		return memoryStream.ToArray();
	}

	private static byte[] NormalizeAvatar(string path)
	{
		using Image source = Image.FromFile(path);
		using Bitmap bitmap = RenderCircularAvatar(source);
		using MemoryStream memoryStream = new MemoryStream();
		bitmap.Save(memoryStream, ImageFormat.Png);
		return memoryStream.ToArray();
	}

	private static Bitmap RenderCircularAvatar(Image source)
	{
		float num = Math.Min(source.Width, source.Height);
		float srcX = ((float)source.Width - num) / 2f;
		float srcY = ((float)source.Height - num) / 2f;
		using Bitmap image = new Bitmap(2048, 2048, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(image))
		{
			using GraphicsPath graphicsPath = new GraphicsPath();
			graphics.Clear(Color.Transparent);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics.CompositingQuality = CompositingQuality.HighQuality;
			graphicsPath.AddEllipse(0, 0, 2047, 2047);
			graphics.SetClip(graphicsPath);
			graphics.DrawImage(source, new Rectangle(0, 0, 2048, 2048), srcX, srcY, num, num, GraphicsUnit.Pixel);
		}
		Bitmap bitmap = new Bitmap(512, 512, PixelFormat.Format32bppArgb);
		using (Graphics graphics2 = Graphics.FromImage(bitmap))
		{
			graphics2.Clear(Color.Transparent);
			graphics2.CompositingMode = CompositingMode.SourceCopy;
			graphics2.CompositingQuality = CompositingQuality.HighQuality;
			graphics2.InterpolationMode = InterpolationMode.HighQualityBicubic;
			graphics2.PixelOffsetMode = PixelOffsetMode.HighQuality;
			graphics2.DrawImage(image, new Rectangle(0, 0, 512, 512), 0, 0, 2048, 2048, GraphicsUnit.Pixel);
			graphics2.SmoothingMode = SmoothingMode.AntiAlias;
			using Pen pen = new Pen(Color.FromArgb(214, 171, 61), 12f);
			pen.Alignment = PenAlignment.Center;
			graphics2.DrawEllipse(pen, 12f, 12f, 488f, 488f);
		}
		return bitmap;
	}

	private static void SetAvatarImage(PictureBox box, byte[] bytes)
	{
		if (box == null || box.IsDisposed || bytes == null || bytes.Length == 0)
		{
			return;
		}
		using MemoryStream stream = new MemoryStream(bytes);
		using Image original = Image.FromStream(stream);
		Image image = new Bitmap(original);
		Image image2 = box.Image;
		box.Image = image;
		image2?.Dispose();
	}

	private static string AvatarPath(string userId)
	{
		string text = new string((userId ?? "default").Where((char c) => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Profiles", text + ".avatar");
	}

	private static void SaveProfileAvatar(string userId, byte[] image)
	{
		string path = AvatarPath(userId);
		Directory.CreateDirectory(Path.GetDirectoryName(path));
		byte[] bytes = ProtectedData.Protect(image, Encoding.UTF8.GetBytes("BIMlify.Avatar." + userId), DataProtectionScope.CurrentUser);
		File.WriteAllBytes(path, bytes);
	}

	private static bool RemoveProfileAvatar(string userId)
	{
		try
		{
			string path = AvatarPath(userId);
			if (File.Exists(path))
			{
				File.Delete(path);
			}
			return !File.Exists(path);
		}
		catch
		{
			return false;
		}
	}

	private static byte[] LoadProfileAvatar(string userId)
	{
		try
		{
			string path = AvatarPath(userId);
			if (!File.Exists(path))
			{
				return null;
			}
			return ProtectedData.Unprotect(File.ReadAllBytes(path), Encoding.UTF8.GetBytes("BIMlify.Avatar." + userId), DataProtectionScope.CurrentUser);
		}
		catch
		{
			return null;
		}
	}

	private static void SendSignOut(string accessToken)
	{
		try
		{
			ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
			string text = SupabaseConfig("ProjectUrl");
			string value = SupabaseConfig("PublishableKey");
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(text.TrimEnd('/') + "/auth/v1/logout");
			httpWebRequest.Method = "POST";
			httpWebRequest.Headers["apikey"] = value;
			httpWebRequest.Headers["Authorization"] = "Bearer " + accessToken;
			httpWebRequest.Timeout = 15000;
			using ((HttpWebResponse)httpWebRequest.GetResponse())
			{
			}
		}
		catch
		{
		}
	}

	private static string AuthError(string json, HttpStatusCode status)
	{
		Match match = Regex.Match(json ?? string.Empty, "\\\"(?:msg|message|error_description)\\\"\\s*:\\s*\\\"((?:\\\\.|[^\\\"])*)\\\"", RegexOptions.IgnoreCase);
		if (!match.Success)
		{
			int num = (int)status;
			return "Sign-in failed (" + num + "). Check your email and password.";
		}
		string text = Regex.Unescape(match.Groups[1].Value);
		if (text.IndexOf("invalid login credentials", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return "Email or password is incorrect.";
		}
		if (text.IndexOf("already registered", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return "This email already has an account. Sign in instead.";
		}
		if (text.IndexOf("email not confirmed", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			return "Confirm your email first, then sign in.";
		}
		return (text.Length > 180) ? text.Substring(0, 180) : text;
	}

	private static string EscapeJson(string value)
	{
		return (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r")
			.Replace("\n", "\\n");
	}

	public static void ShowToolSearchFromQualitySuite()
	{
		Form dashboard = _dashboard;
		if (dashboard != null && !dashboard.IsDisposed)
		{
			ShowToolSearch(dashboard, fromQualitySuite: true);
		}
	}

	public static void InvokeBimlifyWindowAction(string methodName, Form owner)
	{
		if (string.IsNullOrWhiteSpace(methodName) || owner == null || owner.IsDisposed)
		{
			return;
		}
		if (string.Equals(methodName, "ShowContactOptions", StringComparison.Ordinal))
		{
			ShowContactOptionsStyled(owner);
			return;
		}
		try
		{
			MethodInfo methodInfo = BimActionsType()?.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic);
			if (!(methodInfo == null) && methodInfo.GetParameters().Length == 1 && methodInfo.GetParameters()[0].ParameterType.IsInstanceOfType(owner))
			{
				methodInfo.Invoke(null, new object[1] { owner });
			}
		}
		catch
		{
		}
	}

	private static void ShowContactOptionsStyled(Form owner)
	{
		if (owner == null || owner.IsDisposed)
		{
			return;
		}
		using Form form = CreateSettingsStyleDialog();
		Color backColor = Color.FromArgb(238, 241, 245);
		Color foreColor = Color.FromArgb(55, 67, 79);
		form.Text = "BIMlify — Contact";
		form.StartPosition = FormStartPosition.CenterScreen;
		form.Width = 600;
		form.Height = 430;
		form.MinimumSize = new Size(560, 410);
		form.MaximizeBox = true;
		form.MinimizeBox = true;
		form.ShowIcon = false;
		form.ShowInTaskbar = false;
		form.AutoScaleMode = AutoScaleMode.None;
		form.BackColor = backColor;
		form.Font = new Font("Segoe UI", 9f);
		Panel page = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = backColor,
			Padding = new Padding(24, 14, 82, 12)
		};
		Label label = new Label
		{
			Text = "Contact BIMlify",
			Left = 24,
			Top = 18,
			Width = 390,
			Height = 24,
			ForeColor = foreColor,
			BackColor = backColor,
			Font = new Font("Segoe UI", 10f, FontStyle.Bold)
		};
		Panel choices = new Panel
		{
			Left = 24,
			Top = 62,
			Width = 430,
			Height = 270,
			BackColor = backColor
		};
		Panel email = new Panel
		{
			Height = 68,
			BackColor = Color.White,
			Cursor = Cursors.Hand,
			BorderStyle = BorderStyle.None
		};
		Panel linkedin = new Panel
		{
			Height = 68,
			BackColor = Color.White,
			Cursor = Cursors.Hand,
			BorderStyle = BorderStyle.None
		};
		Action<Panel> action = (Panel card) =>
		{
			card.Paint += (object s, PaintEventArgs e) =>
			{
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				Rectangle rectangle = new Rectangle(0, 0, card.ClientSize.Width - 1, card.ClientSize.Height - 1);
				int num = 10;
				using GraphicsPath graphicsPath = new GraphicsPath();
				using Pen pen = new Pen(Color.FromArgb(218, 223, 229), 1f);
				graphicsPath.AddArc(rectangle.Left, rectangle.Top, num * 2, num * 2, 180f, 90f);
				graphicsPath.AddArc(rectangle.Right - num * 2, rectangle.Top, num * 2, num * 2, 270f, 90f);
				graphicsPath.AddArc(rectangle.Right - num * 2, rectangle.Bottom - num * 2, num * 2, num * 2, 0f, 90f);
				graphicsPath.AddArc(rectangle.Left, rectangle.Bottom - num * 2, num * 2, num * 2, 90f, 90f);
				graphicsPath.CloseFigure();
				e.Graphics.DrawPath(pen, graphicsPath);
			};
		};
		action(email);
		action(linkedin);
		Action<Panel> applyContactCardRegion = (Panel card) =>
		{
			if (card.ClientSize.Width < 2 || card.ClientSize.Height < 2)
			{
				return;
			}
			using GraphicsPath graphicsPath = new GraphicsPath();
			Rectangle rectangle = new Rectangle(0, 0, card.ClientSize.Width, card.ClientSize.Height);
			int num = Math.Min(10, Math.Min(rectangle.Width, rectangle.Height) / 2);
			graphicsPath.AddArc(rectangle.Left, rectangle.Top, num * 2, num * 2, 180f, 90f);
			graphicsPath.AddArc(rectangle.Right - num * 2, rectangle.Top, num * 2, num * 2, 270f, 90f);
			graphicsPath.AddArc(rectangle.Right - num * 2, rectangle.Bottom - num * 2, num * 2, num * 2, 0f, 90f);
			graphicsPath.AddArc(rectangle.Left, rectangle.Bottom - num * 2, num * 2, num * 2, 90f, 90f);
			graphicsPath.CloseFigure();
			Region region = card.Region;
			card.Region = new Region(graphicsPath);
			region?.Dispose();
		};
		Label emailIcon = new Label
		{
			Text = "✉",
			Width = 38,
			ForeColor = Gold,
			Font = new Font("Segoe UI Symbol", 15f),
			TextAlign = ContentAlignment.MiddleCenter,
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label emailTitle = new Label
		{
			Text = "Email",
			ForeColor = foreColor,
			Font = new Font("Segoe UI", 9f, FontStyle.Bold),
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label emailDetail = new Label
		{
			Text = "Send a message to BIMlify support",
			ForeColor = Color.FromArgb(105, 117, 129),
			Font = new Font("Segoe UI", 8f),
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label linkedinIcon = new Label
		{
			Text = "in",
			Width = 38,
			ForeColor = Gold,
			Font = new Font("Segoe UI", 13f, FontStyle.Bold),
			TextAlign = ContentAlignment.MiddleCenter,
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label linkedinTitle = new Label
		{
			Text = "LinkedIn",
			ForeColor = foreColor,
			Font = new Font("Segoe UI", 9f, FontStyle.Bold),
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label linkedinDetail = new Label
		{
			Text = "Visit the BIMlify LinkedIn profile",
			ForeColor = Color.FromArgb(105, 117, 129),
			Font = new Font("Segoe UI", 8f),
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label emailArrow = new Label
		{
			Text = "›",
			Width = 24,
			ForeColor = Color.FromArgb(132, 140, 147),
			Font = new Font("Segoe UI", 16f),
			TextAlign = ContentAlignment.MiddleCenter,
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label linkedinArrow = new Label
		{
			Text = "›",
			Width = 24,
			ForeColor = Color.FromArgb(132, 140, 147),
			Font = new Font("Segoe UI", 16f),
			TextAlign = ContentAlignment.MiddleCenter,
			BackColor = Color.Transparent,
			Cursor = Cursors.Hand
		};
		Label status = new Label
		{
			Left = 12,
			Height = 24,
			ForeColor = Color.FromArgb(105, 117, 129),
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			AutoEllipsis = true
		};
		Action layoutChoices = () =>
		{
			int width = Math.Max(280, page.ClientSize.Width - 48);
			int height = Math.Max(190, page.ClientSize.Height - choices.Top - 12);
			choices.SetBounds(24, 62, width, height);
			int num = Math.Min(520, Math.Max(250, choices.ClientSize.Width - 24));
			int num2 = Math.Max(12, (choices.ClientSize.Width - num) / 2);
			int num3 = Math.Max(12, (choices.ClientSize.Height - 148) / 2);
			email.SetBounds(num2, num3, num, 68);
			linkedin.SetBounds(num2, num3 + 80, num, 68);
			applyContactCardRegion(email);
			applyContactCardRegion(linkedin);
			emailIcon.SetBounds(10, 7, 40, 52);
			emailTitle.SetBounds(58, 12, num - 100, 21);
			emailDetail.SetBounds(58, 34, num - 100, 20);
			emailArrow.SetBounds(num - 36, 8, 24, 50);
			linkedinIcon.SetBounds(10, 7, 40, 52);
			linkedinTitle.SetBounds(58, 12, num - 100, 21);
			linkedinDetail.SetBounds(58, 34, num - 100, 20);
			linkedinArrow.SetBounds(num - 36, 8, 24, 50);
			status.SetBounds(num2 + 4, choices.ClientSize.Height - 30, num - 8, 22);
		};
		email.Controls.AddRange(new Control[4] { emailIcon, emailTitle, emailDetail, emailArrow });
		linkedin.Controls.AddRange(new Control[4] { linkedinIcon, linkedinTitle, linkedinDetail, linkedinArrow });
		choices.Controls.AddRange(new Control[3] { email, linkedin, status });
		choices.Resize += (object s, EventArgs e) =>
		{
			layoutChoices();
		};
		page.Resize += (object s, EventArgs e) =>
		{
			layoutChoices();
		};
		layoutChoices();
		Action<Control, EventHandler> wireClick = null;
		wireClick = (Control control, EventHandler handler) =>
		{
			control.Click += handler;
			foreach (Control childControl in control.Controls)
			{
				wireClick(childControl, handler);
			}
		};
		Action<string> open = (string url) =>
		{
			try
			{
				Process.Start(new ProcessStartInfo(url)
				{
					UseShellExecute = true
				});
			}
			catch (Exception ex)
			{
				status.Text = "Could not open the link: " + ex.Message;
			}
		};
		wireClick(email, (object s, EventArgs e) =>
		{
			open("mailto:Ealjohari@yahoo.com");
		});
		wireClick(linkedin, (object s, EventArgs e) =>
		{
			open("https://www.linkedin.com/in/esra-a-e-al-johari-msc-434056a5/");
		});
		Panel footer = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 64,
			BackColor = Color.FromArgb(216, 221, 227),
			Padding = new Padding(16, 12, 16, 8)
		};
		Button close = CreateSettingsStyleButton("Close", DialogResult.Cancel);
		close.Width = 96;
		close.Height = 30;
		close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
		close.Top = 3;
		close.Left = Math.Max(0, footer.ClientSize.Width - close.Width - 28);
		footer.Resize += (object s, EventArgs e) =>
		{
			close.Left = Math.Max(0, footer.ClientSize.Width - close.Width - 28);
		};
		footer.Controls.Add(close);
		page.Controls.Add(choices);
		page.Controls.Add(label);
		label.BringToFront();
		AddSettingsStyleMark(page);
		form.Controls.Add(page);
		form.Controls.Add(footer);
		AddSettingsStyleTitleBar(form);
		ApplySettingsStyleWindowCorners(form);
		form.CancelButton = close;
		form.ShowDialog(owner);
	}

	private static void ShowToolSearch(Form owner, bool fromQualitySuite)
	{
		if (owner == null || owner.IsDisposed)
		{
			return;
		}
		Form dialog = CreateSettingsStyleDialog();
		try
		{
			Color backColor = Color.FromArgb(238, 241, 245);
			Color ink = Color.FromArgb(55, 67, 79);
			dialog.Text = "BIMlify — Search Tools";
			dialog.StartPosition = FormStartPosition.CenterScreen;
			dialog.Width = 600;
			dialog.Height = 430;
			dialog.MinimumSize = new Size(560, 410);
			dialog.MaximizeBox = true;
			dialog.MinimizeBox = true;
			dialog.ShowIcon = false;
			dialog.ShowInTaskbar = false;
			dialog.AutoScaleMode = AutoScaleMode.Dpi;
			dialog.BackColor = backColor;
			dialog.Font = new Font("Segoe UI", 9f);
			Panel page = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = backColor,
				Padding = new Padding(24, 14, 82, 12)
			};
			Label title = new Label
			{
				Text = "SEARCH TOOLS",
				Left = 24,
				Top = 18,
				Width = 390,
				Height = 22,
				Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
				ForeColor = ink,
				BackColor = backColor
			};
			TextBox query = new TextBox
			{
				Left = 24,
				Top = 50,
				Width = 420,
				Height = 27,
				Font = new Font("Segoe UI", 9f)
			};
			SearchGlyph.Attach(query, "Search BIMlify tools");
			ListBox results = new ListBox
			{
				Left = 24,
				Top = 88,
				Width = 420,
				Height = 258,
				IntegralHeight = false,
				BorderStyle = BorderStyle.FixedSingle,
				BackColor = Color.White,
				ForeColor = ink,
				Font = new Font("Segoe UI", 8.5f),
				DrawMode = DrawMode.OwnerDrawFixed,
				ItemHeight = 25
			};
			results.DrawItem += (object s, DrawItemEventArgs e) =>
			{
				if (e.Index >= 0)
				{
					bool flag = (e.State & DrawItemState.Selected) != 0;
					using (SolidBrush brush = new SolidBrush(flag ? Color.FromArgb(255, 247, 226) : Color.White))
					{
						e.Graphics.FillRectangle(brush, e.Bounds);
					}
					if (flag)
					{
						using Pen pen = new Pen(Gold, 2f);
						e.Graphics.DrawLine(pen, e.Bounds.Left + 1, e.Bounds.Top + 2, e.Bounds.Left + 1, e.Bounds.Bottom - 2);
					}
					TextRenderer.DrawText(e.Graphics, Convert.ToString(results.Items[e.Index]), results.Font, Rectangle.Inflate(e.Bounds, -9, 0), ink, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
			};
			Panel footer = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 64,
				BackColor = Color.FromArgb(216, 221, 227),
				Padding = new Padding(12, 12, 16, 8)
			};
			footer.Paint += (object s, PaintEventArgs e) =>
			{
				using Pen pen = new Pen(Gold, 1.35f);
				e.Graphics.DrawLine(pen, 0, footer.Height - 2, footer.Width, footer.Height - 2);
			};
			Panel panel = new Panel
			{
				Dock = DockStyle.Right,
				Width = 208,
				Height = 38,
				BackColor = footer.BackColor
			};
			Button open = CreateSettingsStyleButton("Open", DialogResult.OK);
			Button button = CreateSettingsStyleButton("Close", DialogResult.Cancel);
			ApplyRoundedButtonCorners(open, 6);
			ApplyRoundedButtonCorners(button, 6);
			open.Left = 0;
			button.Left = 112;
			Button button2 = open;
			int top = (button.Top = 3);
			button2.Top = top;
			Button button3 = open;
			top = (button.Width = 96);
			button3.Width = top;
			Button button4 = open;
			top = (button.Height = 30);
			button4.Height = top;
			panel.Controls.Add(open);
			panel.Controls.Add(button);
			footer.Controls.Add(panel);
			page.Controls.Add(results);
			page.Controls.Add(query);
			page.Controls.Add(title);
			Action layoutSearch = () =>
			{
				int width = Math.Max(240, page.ClientSize.Width - 120);
				title.Width = width;
				query.Width = width;
				results.Width = Math.Max(280, page.ClientSize.Width - 48);
				results.Height = Math.Max(120, page.ClientSize.Height - 100);
			};
			page.SizeChanged += (object s, EventArgs e) =>
			{
				layoutSearch();
			};
			layoutSearch();
			AddSettingsStyleMark(page);
			dialog.Controls.Add(page);
			dialog.Controls.Add(footer);
			AddSettingsStyleTitleBar(dialog);
			ApplySettingsStyleWindowCorners(dialog);
			dialog.AcceptButton = open;
			dialog.CancelButton = button;
			SearchToolItem[] all = BuildSearchItems();
			Action filter = () =>
			{
				string text = (query.Text ?? "").Trim();
				results.BeginUpdate();
				results.Items.Clear();
				SearchToolItem[] array = all;
				foreach (SearchToolItem searchToolItem in array)
				{
					if (text.Length == 0 || searchToolItem.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0)
					{
						results.Items.Add(searchToolItem);
					}
				}
				if (results.Items.Count > 0)
				{
					results.SelectedIndex = 0;
				}
				open.Enabled = results.Items.Count > 0;
				results.EndUpdate();
			};
			query.TextChanged += (object s, EventArgs e) =>
			{
				filter();
			};
			query.KeyDown += (object s, KeyEventArgs e) =>
			{
				if (e.KeyCode == Keys.Down && results.Items.Count > 0)
				{
					results.Focus();
					results.SelectedIndex = 0;
					e.Handled = true;
				}
			};
			results.DoubleClick += (object s, EventArgs e) =>
			{
				if (results.SelectedItem != null)
				{
					dialog.DialogResult = DialogResult.OK;
					dialog.Close();
				}
			};
			filter();
			query.Focus();
			if (dialog.ShowDialog(owner) == DialogResult.OK && results.SelectedItem != null)
			{
				LaunchSearchItem(owner, results.SelectedItem as SearchToolItem, fromQualitySuite);
			}
		}
		finally
		{
			if (dialog != null)
			{
				((IDisposable)dialog).Dispose();
			}
		}
	}

	private static Type BimActionsType()
	{
		return (from a in AppDomain.CurrentDomain.GetAssemblies()
			select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null);
	}

	public static Form CreateSettingsStyleDialog()
	{
		try
		{
			Type type = BimActionsType()?.GetNestedType("BIMlifyForm", BindingFlags.NonPublic);
			if (type != null)
			{
				Form form = (Activator.CreateInstance(type, nonPublic: true) as Form) ?? new Form();
				form.StartPosition = FormStartPosition.CenterScreen;
				return form;
			}
		}
		catch
		{
		}
		return new Form
		{
			FormBorderStyle = FormBorderStyle.FixedDialog,
			StartPosition = FormStartPosition.CenterScreen
		};
	}

	public static void AttachPatternOutline(Form form)
	{
		Panel canvas = Descendants(form).OfType<Label>().FirstOrDefault((Label label) => label.Text == "Preview")?.Parent?.Controls.OfType<Panel>().Where((Panel panel) => panel.Height > 100).OrderByDescending((Panel panel) => panel.Height)
			.FirstOrDefault();
		if (canvas == null)
		{
			return;
		}
		canvas.Paint += (object sender, PaintEventArgs args) =>
		{
			if (canvas.ClientSize.Width < 2 || canvas.ClientSize.Height < 2)
			{
				return;
			}
			GraphicsState gstate = args.Graphics.Save();
			try
			{
				args.Graphics.ResetTransform();
				using Pen pen = new Pen(Color.FromArgb(210, 215, 220));
				args.Graphics.DrawRectangle(pen, 0, 0, canvas.ClientSize.Width - 1, canvas.ClientSize.Height - 1);
			}
			finally
			{
				args.Graphics.Restore(gstate);
			}
		};
		canvas.Resize += (object sender, EventArgs args) =>
		{
			canvas.Invalidate();
		};
	}

	public static void AttachTemplateSearch(Form form)
	{
		AttachCompatibleViewFilter(form);
		SeparateSelectedTemplateName(form);
		Label label = Descendants(form).OfType<Label>().FirstOrDefault((Label label2) => label2.Text.StartsWith("1. CHOOSE TEMPLATE", StringComparison.OrdinalIgnoreCase));
		if (label != null)
		{
			label.Text = "Choose a view template";
		}
		Control control = label?.Parent;
		TabControl tabs = control?.Controls.OfType<TabControl>().FirstOrDefault();
		if (tabs == null)
		{
			return;
		}
		ListBox[] lists = tabs.TabPages.Cast<TabPage>().SelectMany((TabPage page) => page.Controls.OfType<ListBox>()).ToArray();
		if (lists.Length == 0)
		{
			return;
		}
		Dictionary<ListBox, List<object>> items = lists.ToDictionary((ListBox list) => list, (ListBox list) => list.Items.Cast<object>().ToList());
		Type type = BimActionsType();
		Type type2 = type?.GetNestedType("AdvancedSearchTextBox", BindingFlags.NonPublic);
		TextBox search = ((type2 == null) ? new TextBox() : ((TextBox)Activator.CreateInstance(type2, nonPublic: true)));
		search.Dock = DockStyle.Top;
		search.Height = 30;
		search.Font = lists[0].Font;
		search.AccessibleName = "Search template names";
		type?.GetMethod("StyleSearchBox", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[4]
		{
			search,
			Color.White,
			lists[0].ForeColor,
			"Search template names"
		});
		ComboBox types = new ComboBox
		{
			Dock = DockStyle.Top,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Standard,
			BackColor = Color.White,
			Font = new Font("Segoe UI", 8f),
			AccessibleName = "Template view type"
		};
		types.Items.AddRange(tabs.TabPages.Cast<TabPage>().Select((Func<TabPage, object>)((TabPage page) => page.Text)).ToArray());
		types.SelectedIndex = tabs.SelectedIndex;
		types.SelectionChangeCommitted += (object sender, EventArgs args) =>
		{
			tabs.SelectedIndex = types.SelectedIndex;
		};
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			types.SelectedIndex = tabs.SelectedIndex;
		};
		Panel listHost = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Color.White
		};
		int childIndex = control.Controls.GetChildIndex(tabs);
		control.Controls.Add(listHost);
		control.Controls.SetChildIndex(listHost, childIndex);
		listHost.Controls.Add(tabs);
		tabs.Dock = DockStyle.None;
		tabs.TabStop = false;
		listHost.Resize += (object sender, EventArgs args) =>
		{
			LayoutTemplateList();
		};
		tabs.HandleCreated += (object sender, EventArgs args) =>
		{
			LayoutTemplateList();
		};
		form.Shown += (object sender, EventArgs args) =>
		{
			LayoutTemplateList();
		};
		LayoutTemplateList();
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Top,
			Height = 94,
			ColumnCount = 1,
			RowCount = 3
		};
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 34f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30f));
		Label control2 = new Label
		{
			Text = "Choose a view type, then find a template by name.",
			Dock = DockStyle.Fill,
			TextAlign = ContentAlignment.MiddleLeft,
			Margin = new Padding(0),
			Font = new Font("Segoe UI", 8f),
			ForeColor = Color.FromArgb(102, 109, 118)
		};
		ComboBox comboBox = types;
		DockStyle dock = (search.Dock = DockStyle.Fill);
		comboBox.Dock = dock;
		types.Margin = new Padding(0, 2, 0, 4);
		search.Margin = new Padding(0, 3, 0, 3);
		tableLayoutPanel.Controls.Add(control2, 0, 0);
		tableLayoutPanel.Controls.Add(types, 0, 1);
		tableLayoutPanel.Controls.Add(search, 0, 2);
		control.Controls.Add(tableLayoutPanel);
		control.Controls.SetChildIndex(tableLayoutPanel, control.Controls.GetChildIndex(label));
		Action filter = () =>
		{
			string query = search.Text.Trim();
			ListBox[] array = lists;
			foreach (ListBox list in array)
			{
				foreach (object item in list.Items)
				{
					if (!items[list].Contains(item))
					{
						items[list].Add(item);
					}
				}
				object selectedItem = list.SelectedItem;
				list.BeginUpdate();
				try
				{
					list.Items.Clear();
					list.Items.AddRange(items[list].Where((object item) => list.GetItemText(item).IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0).ToArray());
					if (selectedItem != null && list.Items.Contains(selectedItem))
					{
						list.SelectedItem = selectedItem;
					}
				}
				finally
				{
					list.EndUpdate();
				}
			}
		};
		search.TextChanged += (object sender, EventArgs args) =>
		{
			filter();
		};
		AttachViewTemplateAudit(form, label.Parent?.Parent as TableLayoutPanel);
		// Smart Templates uses the direct layout below.  This keeps the tab pages
		// modeless-safe and avoids a second layout layer changing their parents.
		Button button = Descendants(form).OfType<Button>().FirstOrDefault((Button button2) => button2.Text.StartsWith("Import from", StringComparison.OrdinalIgnoreCase));
		if (button == null)
		{
			return;
		}
		button.Click += (object sender, EventArgs args) =>
		{
			if (form.IsHandleCreated)
			{
				form.BeginInvoke(filter);
			}
		};
		void LayoutTemplateList()
		{
			int top = tabs.DisplayRectangle.Top;
			tabs.SetBounds(0, -top, listHost.ClientSize.Width, listHost.ClientSize.Height + top);
		}
	}

	private static void AttachViewTemplateAudit(Form form, TableLayoutPanel body)
	{
		//IL_0286: Unknown result type (might be due to invalid IL or missing references)
		UIApplication application = _application;
		object obj;
		if (application == null)
		{
			obj = null;
		}
		else
		{
			UIDocument activeUIDocument = application.ActiveUIDocument;
			obj = ((activeUIDocument != null) ? activeUIDocument.Document : null);
		}
		Document doc = (Document)obj;
		if (body?.Parent == null || doc == null)
		{
			return;
		}
		Control parent = body.Parent;
		int childIndex = parent.Controls.GetChildIndex(body);
		TabControl tabs = new TabControl
		{
			Dock = DockStyle.Fill,
			Font = new Font("Segoe UI", 8.5f)
		};
		TabPage assignment = new TabPage("Apply Templates")
		{
			BackColor = Color.White,
			Padding = new Padding(8)
		};
		TabPage audit = new TabPage("Template Audit")
		{
			BackColor = Color.White,
			Padding = new Padding(16, 12, 16, 12)
		};
		TabPage renameTab = new TabPage("Rename Templates")
		{
			BackColor = Color.White,
			Padding = new Padding(16, 12, 16, 12)
		};
		tabs.TabPages.Add(assignment);
		tabs.TabPages.Add(audit);
		tabs.TabPages.Add(renameTab);
		parent.Controls.Remove(body);
		assignment.Controls.Add(body);
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(14, 8, 14, 8),
			BackColor = Color.FromArgb(238, 241, 245)
		};
		panel.Controls.Add(tabs);
		parent.Controls.Add(panel);
		parent.Controls.SetChildIndex(panel, childIndex);
		Button[] assignmentActions = (from button6 in Descendants(form).OfType<Button>()
			where button6.Text == "Select All" || button6.Text == "Clear" || button6.Text == "Clear Selection" || button6.Text == "Apply Template" || button6.Text.StartsWith("Import from", StringComparison.OrdinalIgnoreCase)
			select button6).ToArray();
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			Button[] array3 = assignmentActions;
			foreach (Button button6 in array3)
			{
				button6.Visible = tabs.SelectedTab == assignment;
			}
		};
		ComboBox templates = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			Width = 250,
			DisplayMember = "Name"
		};
		templates.Items.Add("Find all unassigned views");
		bool auditLoaded = false;
		bool renameLoaded = false;
		Button button = CreateSettingsStyleButton("Refresh Audit", DialogResult.None);
		button.Width = 116;
		FlowLayoutPanel CreateExplanationRow(string text)
		{
			var row = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 38, WrapContents = false };
			row.Controls.Add(new Label
			{
				Text = text,
				Font = new Font("Segoe UI", 8f),
				ForeColor = Color.FromArgb(105, 117, 129),
				AutoSize = true,
				Margin = new Padding(0, 9, 8, 0)
			});
			return row;
		}
		FlowLayoutPanel flowLayoutPanel = CreateExplanationRow("Audit views against this template");
		button.Name = "BIMlifyConfirmContinue";
		Button button2 = CreateSettingsStyleButton("Export CSV", DialogResult.None);
		flowLayoutPanel.Controls.Add(templates);
		Button close = Descendants(form).OfType<Button>().FirstOrDefault((Button button6) => button6.Text == "Close");
		Button[] actions = new Button[2] { button, button2 };
		Button renameSave = null;
		Label status = new Label
		{
			Dock = DockStyle.Bottom,
			Height = 28,
			TextAlign = ContentAlignment.MiddleLeft,
			Font = new Font("Segoe UI", 8f),
			ForeColor = Color.FromArgb(105, 117, 129)
		};
		Control footer = close?.Parent;
		Label footerStatus = null;
		Button[] applyActions = Array.Empty<Button>();
		if (footer?.Parent is Panel outerFooter)
			{
			FooterLayoutSupport.ExcludeDashboardFooter(outerFooter);
			Padding padding = outerFooter.Padding;
			int verticalInset = (padding.Top + padding.Bottom) / 2;
			outerFooter.Padding = new Padding(padding.Left, verticalInset, padding.Right, verticalInset);
			FooterLayoutSupport.ApplyStatusStyle(status);
			status.Dock = DockStyle.Left;
			status.Width = 300;
			status.Visible = false;
			outerFooter.Controls.Add(status);
		}
		if (close?.Parent != null)
		{
			footer = close.Parent;
			footerStatus = footer.Parent?.Controls.OfType<Label>().FirstOrDefault((Label label) => label != status && label.Dock == DockStyle.Left);
			if (footerStatus != null)
			{
				FooterLayoutSupport.ApplyStatusStyle(footerStatus);
			}
			Button[] array = actions;
			foreach (Button button3 in array)
			{
				button3.Visible = false;
				button3.Anchor = AnchorStyles.Top | AnchorStyles.Right;
				footer.Controls.Add(button3);
				button3.BringToFront();
			}
			applyActions = (from button6 in assignmentActions
				where button6.Parent == footer
				orderby button6.Left
				select button6).ToArray();
		}
		DataGridView grid = new DataGridView
		{
			Dock = DockStyle.Fill,
			ReadOnly = true,
			AllowUserToAddRows = false,
			RowHeadersVisible = false,
			BackgroundColor = Color.White,
			EnableHeadersVisualStyles = false,
			ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
		};
		grid.ScrollBars = ScrollBars.Vertical;
		ReportGridStyle.Apply(grid);
		grid.BorderStyle = BorderStyle.None;
		grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
		string[] array2 = new string[4] { "View", "Type", "Current template", "Finding" };
		foreach (string text in array2)
		{
			grid.Columns.Add(text, text);
		}
		audit.Controls.Add(grid);
		if (status.Parent == null)
		{
			audit.Controls.Add(status);
		}
		audit.Controls.Add(flowLayoutPanel);
		templates.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			Reload();
		};
		button.Click += (object sender, EventArgs args) =>
		{
			Reload();
		};
		button2.Click += (object sender, EventArgs args) =>
		{
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Filter = "CSV files (*.csv)|*.csv",
				FileName = "Template Audit.csv"
			};
			if (saveFileDialog.ShowDialog(form) != DialogResult.OK)
			{
				return;
			}
			try
			{
				IEnumerable<string> values = from DataGridViewColumn column in grid.Columns
					select Quote(column.HeaderText);
				IEnumerable<string> second = from DataGridViewRow row in grid.Rows
					select string.Join(",", from DataGridViewCell cell in row.Cells
						select Quote(cell.Value));
				File.WriteAllLines(saveFileDialog.FileName, new string[1] { string.Join(",", values) }.Concat(second), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
				status.Text = "Exported " + grid.Rows.Count + " views.";
			}
			catch (Exception ex)
			{
				status.Text = ex.Message;
			}
		};
		DataGridView renameGrid = new DataGridView
		{
			Dock = DockStyle.Fill,
			ReadOnly = false,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			RowHeadersVisible = false,
			BackgroundColor = Color.White,
			EnableHeadersVisualStyles = false,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			MultiSelect = false
		};
		renameGrid.ScrollBars = ScrollBars.Vertical;
		ReportGridStyle.Apply(renameGrid);
		renameGrid.BorderStyle = BorderStyle.None;
		renameGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			Name = "CurrentName",
			HeaderText = "Current template name",
			ReadOnly = true,
			FillWeight = 45f
		});
		renameGrid.Columns.Add(new DataGridViewTextBoxColumn
		{
			Name = "NewName",
			HeaderText = "New template name",
			FillWeight = 55f
		});
		Label renameStatus = new Label
		{
			Dock = DockStyle.Top,
			Height = 36,
			Padding = new Padding(6, 4, 6, 4),
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = Color.FromArgb(105, 117, 129),
			Font = new Font("Segoe UI", 8f)
		};
		FlowLayoutPanel flowLayoutPanel2 = new FlowLayoutPanel
		{
			Dock = DockStyle.Top,
			Height = 40,
			WrapContents = false,
			FlowDirection = FlowDirection.LeftToRight
		};
		Button button4 = CreateSettingsStyleButton("Refresh List", DialogResult.None);
		Button button5 = CreateSettingsStyleButton("Save Changes", DialogResult.None);
		button4.Width = 108;
		button5.Width = 120;
		flowLayoutPanel2.Controls.Add(button4);
		renameSave = button5;
		if (close?.Parent != null)
		{
			Control parent2 = close.Parent;
			button4.Visible = false;
			button4.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			parent2.Controls.Add(button4);
			button4.BringToFront();
			button5.Visible = false;
			button5.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			parent2.Controls.Add(button5);
			button5.BringToFront();
		}
		flowLayoutPanel2.Visible = false;
		renameTab.Controls.Add(renameGrid);
		FooterLayoutSupport.ApplyStatusStyle(renameStatus);
		if (footer?.Parent is Panel renameFooter)
		{
			renameStatus.Dock = DockStyle.Left;
			renameStatus.Width = 300;
			renameStatus.Padding = Padding.Empty;
			renameStatus.Visible = false;
			renameFooter.Controls.Add(renameStatus);
		}
		else
		{
			renameTab.Controls.Add(renameStatus);
		}
		renameTab.Controls.Add(CreateExplanationRow("Edit template names in the New template name column, then click Save Changes."));
		renameTab.Controls.Add(flowLayoutPanel2);
		button4.Click += (object sender, EventArgs args) =>
		{
			ReloadTemplateNames();
		};
		button5.Click += (object sender, EventArgs args) =>
		{
			//IL_02e2: Unknown result type (might be due to invalid IL or missing references)
			//IL_02e8: Invalid comparison between Unknown and I4
			//IL_02f2: Unknown result type (might be due to invalid IL or missing references)
			//IL_0156: Unknown result type (might be due to invalid IL or missing references)
			//IL_01ed: Unknown result type (might be due to invalid IL or missing references)
			//IL_01f4: Expected Obj, but got Unknown
			//IL_01f8: Unknown result type (might be due to invalid IL or missing references)
			//IL_02a6: Unknown result type (might be due to invalid IL or missing references)
			if (renameGrid.EndEdit())
			{
				var array3 = (from row in renameGrid.Rows.Cast<DataGridViewRow>().Select((DataGridViewRow row) =>
					{
						object tag = row.Tag;
						return new
						{
							Id = (ElementId)((tag is ElementId) ? tag : null),
							Old = Convert.ToString(row.Cells[0].Value).Trim(),
							New = Convert.ToString(row.Cells[1].Value).Trim()
						};
					})
					where row.Id != (ElementId)null && row.Old != row.New
					select row).ToArray();
				if (array3.Length == 0)
				{
					renameStatus.Text = "No template names have changed.";
				}
				else if (array3.Any(row => row.New.Length == 0) || array3.Select(row => row.New).Distinct(StringComparer.OrdinalIgnoreCase).Count() != array3.Length)
				{
					renameStatus.Text = "Names must be non-empty and unique.";
				}
				else
				{
					HashSet<ElementId> changedIds = new HashSet<ElementId>(array3.Select(row => row.Id));
					HashSet<string> reserved = new HashSet<string>(from View view in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(View))
						where !changedIds.Contains(((Element)view).Id)
						select ((Element)view).Name, StringComparer.OrdinalIgnoreCase);
					if (!array3.Any(row => reserved.Contains(row.New)))
					{
						Transaction val = new Transaction(doc, "BIMlify — Rename view templates");
						try
						{
							val.Start();
							string text2 = Guid.NewGuid().ToString("N");
							for (int num3 = 0; num3 < array3.Length; num3++)
							{
								Element element = doc.GetElement(array3[num3].Id);
								((element is View) ? element : null).Name = "__BIMlifyRename_" + text2 + "_" + num3;
							}
							var array4 = array3;
							foreach (var anon in array4)
							{
								Element element2 = doc.GetElement(anon.Id);
								((element2 is View) ? element2 : null).Name = anon.New;
							}
							val.Commit();
							ReloadTemplateNames();
							renameStatus.Text = "Renamed " + array3.Length + " template(s).";
							return;
						}
						catch (Exception ex)
						{
							if ((int)val.GetStatus() == 1)
							{
								val.RollBack();
							}
							renameStatus.Text = "Template names were not changed: " + ex.Message;
							return;
						}
						finally
						{
							((IDisposable)val)?.Dispose();
						}
					}
					renameStatus.Text = "A new name already belongs to another view or template.";
				}
			}
		};
		tabs.SelectedIndexChanged += (sender, args) =>
		{
			if (tabs.SelectedTab == audit && !auditLoaded)
			{
				templates.Items.AddRange(new FilteredElementCollector(doc).OfClass(typeof(View)).Cast<View>()
					.Where(view => view.IsTemplate).OrderBy(view => ((Element)view).Name).Cast<object>().ToArray());
				templates.SelectedIndex = 0;
				auditLoaded = true;
			}
			else if (tabs.SelectedTab == renameTab && !renameLoaded)
			{
				ReloadTemplateNames();
				renameLoaded = true;
			}
		};
		if (close?.Parent != null)
		{
			tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
			{
				LayoutTemplateFooter();
			};
			footer.Resize += (object sender, EventArgs args) =>
			{
				LayoutTemplateFooter();
			};
			form.Shown += (object sender, EventArgs args) =>
			{
				LayoutTemplateFooter();
				form.BeginInvoke(new Action(LayoutTemplateFooter));
			};
		}

		void LayoutTemplateFooter()
        {
			if (footer == null || footer.IsDisposed)
			{
				return;
			}
			if (footerStatus != null)
				footerStatus.Visible = tabs.SelectedTab == assignment;
			bool isAudit = tabs.SelectedTab == audit;
			status.Visible = isAudit;
			bool isRename = tabs.SelectedTab == renameTab;
			renameStatus.Visible = isRename;
			button.Visible = isAudit;
			button2.Visible = isAudit;
			button4.Visible = isRename;
			button5.Visible = isRename;
			Button[] visibleButtons = isAudit ? new Button[3] { button, button2, close } : (isRename ? new Button[3] { button4, button5, close } : applyActions.Concat(new Button[1] { close }).ToArray());
			if (footer is FlowLayoutPanel flowFooter)
			{
				flowFooter.SuspendLayout();
				flowFooter.FlowDirection = FlowDirection.RightToLeft;
				flowFooter.WrapContents = false;
				int index = 0;
				for (int i = visibleButtons.Length - 1; i >= 0; i--)
				{
					Button action = visibleButtons[i];
					if (action != null && action.Parent == flowFooter)
						flowFooter.Controls.SetChildIndex(action, index++);
				}
				flowFooter.ResumeLayout(true);
				flowFooter.BringToFront();
				return;
			}
			const int gap = 12;
			const int edge = 18;
			int neededWidth = visibleButtons.Sum(action => action.Width) + gap * (visibleButtons.Length - 1) + 2 * edge;
			if (footer.Dock == DockStyle.Right && footer.Width != neededWidth)
				footer.Width = neededWidth;
			if (footerStatus != null && footerStatus.Parent == footer.Parent)
			{
				int available = Math.Max(0, footer.Left - footerStatus.Left - gap);
				footerStatus.Width = Math.Min(360, available);
			}
			if (status.Parent == footer.Parent)
				status.Width = Math.Min(300, Math.Max(0, footer.Left - status.Left - gap));
			if (renameStatus.Parent == footer.Parent)
				renameStatus.Width = Math.Min(300, Math.Max(0, footer.Left - renameStatus.Left - gap));
			int right = footer.ClientSize.Width - edge;
			for (int i = visibleButtons.Length - 1; i >= 0; i--)
			{
				Button action = visibleButtons[i];
				if (action == null) continue;
				action.Anchor = AnchorStyles.Top | AnchorStyles.Right;
				action.SetBounds(right - action.Width, Math.Max(0, (footer.ClientSize.Height - action.Height) / 2), action.Width, action.Height);
				action.BringToFront();
				right = action.Left - 12;
			}
			footer.BringToFront();
			grid.Dock = DockStyle.Fill;
			renameGrid.Dock = DockStyle.Fill;
			grid.ScrollBars = ScrollBars.Vertical;
			renameGrid.ScrollBars = ScrollBars.Vertical;
        }
        static string Quote(object value)
		{
			return "\"" + Convert.ToString(value).Replace("\"", "\"\"") + "\"";
		}
		void Reload()
		{
			//IL_002a: Unknown result type (might be due to invalid IL or missing references)
			//IL_011f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0124: Unknown result type (might be due to invalid IL or missing references)
			object selectedItem = templates.SelectedItem;
			View val = (View)((selectedItem is View) ? selectedItem : null);
			grid.Rows.Clear();
			foreach (View item2 in from View view in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(View))
				where !view.IsTemplate && !(view is ViewSheet) && view.CanBePrinted
				orderby ((Element)view).Name
				select view)
			{
				if (val == null || (item2.IsValidViewTemplate(((Element)val).Id) && !(item2.ViewTemplateId == ((Element)val).Id)))
				{
					bool flag = item2.ViewTemplateId == ElementId.InvalidElementId;
					if (val != null || flag)
					{
						DataGridViewRowCollection rows = grid.Rows;
						DataGridViewRowCollection rows2 = grid.Rows;
						object[] array3 = new object[4]
						{
							((Element)item2).Name,
							ReviewGridPerformance.FormatViewTypeName(((object)item2.ViewType/*cast due to constrained. prefix*/).ToString()),
							null,
							null
						};
						Element element = doc.GetElement(item2.ViewTemplateId);
						array3[2] = ((element != null) ? element.Name : null) ?? "None";
						array3[3] = (flag ? "No template" : "Different template");
						DataGridViewRow dataGridViewRow = rows[rows2.Add(array3)];
						dataGridViewRow.Tag = ((Element)item2).Id;
					}
				}
			}
			status.ForeColor = Color.FromArgb(40, 106, 65);
			status.Text = grid.Rows.Count + " views match this audit.";
		}
		void ReloadTemplateNames()
		{
			//IL_0019: Unknown result type (might be due to invalid IL or missing references)
			renameGrid.Rows.Clear();
			foreach (View item3 in (from View view in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(View))
				where view.IsTemplate
				select view).OrderBy((View view) => ((Element)view).Name, StringComparer.CurrentCultureIgnoreCase))
			{
				int index = renameGrid.Rows.Add(((Element)item3).Name, ((Element)item3).Name);
				renameGrid.Rows[index].Tag = ((Element)item3).Id;
			}
			renameStatus.Text = renameGrid.Rows.Count + " templates.";
		}
	}

	private static void SeparateSelectedTemplateName(Form form)
	{
		Label heading = Descendants(form).OfType<Label>().FirstOrDefault((Label label2) => label2.Text.StartsWith("2. SELECT", StringComparison.OrdinalIgnoreCase));
		Control control = heading?.Parent;
		Label name;
		ToolTip tooltip;
		if (control != null)
		{
			Panel panel = new Panel
			{
				Dock = DockStyle.Top,
				Height = heading.Height
			};
			Label label = new Label
			{
				Text = "2. Select",
				Dock = DockStyle.Left,
				Font = heading.Font,
				ForeColor = heading.ForeColor,
				TextAlign = heading.TextAlign,
				UseMnemonic = false,
				Margin = Padding.Empty
			};
			label.Width = TextRenderer.MeasureText(label.Text, label.Font).Width + 4;
			name = new Label
			{
				Dock = DockStyle.Fill,
				AutoEllipsis = true,
				UseMnemonic = false,
				Font = new Font(heading.Font.FontFamily, 8f),
				ForeColor = Color.FromArgb(102, 109, 118),
				TextAlign = ContentAlignment.MiddleLeft,
				Margin = Padding.Empty,
				Padding = Padding.Empty
			};
			tooltip = new ToolTip();
			int childIndex = control.Controls.GetChildIndex(heading);
			heading.Hide();
			panel.Controls.Add(name);
			panel.Controls.Add(label);
			control.Controls.Add(panel);
			control.Controls.SetChildIndex(panel, childIndex);
			heading.TextChanged += (object sender, EventArgs args) =>
			{
				UpdateName();
			};
			panel.Disposed += (object sender, EventArgs args) =>
			{
				tooltip.Dispose();
			};
			UpdateName();
		}
		void UpdateName()
		{
			string text = heading.Text ?? string.Empty;
			int num = text.IndexOfAny(new char[3] { '—', '–', '·' });
			string text2 = ((num >= 0) ? text.Substring(num + 1).Trim() : string.Empty);
			name.Text = ((text2.Length > 0) ? ("— " + text2) : string.Empty);
			tooltip.SetToolTip(name, name.Text);
		}
	}

	private static void AttachCompatibleViewFilter(Form form)
	{
		CheckedListBox checkedListBox = Descendants(form).OfType<CheckedListBox>().FirstOrDefault();
		TableLayoutPanel tableLayoutPanel = checkedListBox?.Parent as TableLayoutPanel;
		TextBox search = tableLayoutPanel?.Controls.OfType<TextBox>().FirstOrDefault();
		if (search != null)
		{
			ComboBox comboBox = new ComboBox
			{
				AccessibleName = "Filter compatible views by type",
				Dock = DockStyle.Fill,
				DropDownStyle = ComboBoxStyle.DropDownList,
				FlatStyle = FlatStyle.Standard,
				BackColor = Color.White,
				ForeColor = checkedListBox.ForeColor,
				Font = new Font("Segoe UI", 8f)
			};
			compatibleViewFilters.Add(search, comboBox);
			tableLayoutPanel.SuspendLayout();
			tableLayoutPanel.RowCount = 4;
			tableLayoutPanel.SetRow(checkedListBox, 3);
			tableLayoutPanel.SetRow(search, 2);
			tableLayoutPanel.RowStyles.Insert(1, new RowStyle(SizeType.Absolute, 34f));
			comboBox.Margin = new Padding(0, 2, 0, 4);
			search.Margin = new Padding(0, 3, 0, 3);
			tableLayoutPanel.Controls.Add(comboBox, 0, 1);
			tableLayoutPanel.ResumeLayout();
			MethodInfo notifySearch = typeof(TextBox).GetMethod("OnTextChanged", BindingFlags.Instance | BindingFlags.NonPublic);
			comboBox.SelectionChangeCommitted += (object sender, EventArgs args) =>
			{
				notifySearch.Invoke(search, new object[1] { EventArgs.Empty });
			};
			form.Shown += (object sender, EventArgs args) =>
			{
				notifySearch.Invoke(search, new object[1] { EventArgs.Empty });
			};
		}
		Button[] source = Descendants(form).OfType<Button>().ToArray();
		Button button = source.FirstOrDefault((Button button3) => button3.Text == "Close");
		Button button2 = source.FirstOrDefault((Button button3) => button3.Text == "Apply Template");
		if (button != null && button2 != null && button.Parent == button2.Parent && button.Left < button2.Left)
		{
			int right = button2.Right;
			button2.Left = button.Left;
			button.Left = right - button.Width;
			int tabIndex = button.TabIndex;
			button.TabIndex = button2.TabIndex;
			button2.TabIndex = tabIndex;
		}
	}

	public static void RefreshCompatibleViewTypes(TextBox search, View template, IEnumerable<View> views)
	{
		if (!compatibleViewFilters.TryGetValue(search, out var value))
		{
			return;
		}
		string[] array = ((template == null) ? Array.Empty<string>() : (from view in views.Where((View view) =>
			{
				//IL_0001: Unknown result type (might be due to invalid IL or missing references)
				//IL_000c: Unknown result type (might be due to invalid IL or missing references)
				return view.ViewType == template.ViewType;
			})
			group view by ((Element)view).GetTypeId() into @group
			select CompatibleViewTypeName(@group.First())).Distinct(StringComparer.CurrentCultureIgnoreCase).OrderBy((string name) => name, StringComparer.CurrentCultureIgnoreCase).ToArray());
		if (value.Items.Cast<string>().Skip(1).SequenceEqual(array) && value.Items.Count > 0)
		{
			return;
		}
		string text = value.SelectedItem as string;
		value.BeginUpdate();
		try
		{
			value.Items.Clear();
			value.Items.Add("All compatible view types");
			ComboBox.ObjectCollection items = value.Items;
			object[] items2 = array;
			items.AddRange(items2);
			int val = ((text == null) ? (-1) : value.Items.IndexOf(text));
			value.SelectedIndex = Math.Max(0, val);
			value.Enabled = array.Length > 1;
		}
		finally
		{
			value.EndUpdate();
		}
	}

	public static bool MatchesCompatibleViewType(bool matchesSearch, View view, TextBox search)
	{
		ComboBox value;
		return matchesSearch && (!compatibleViewFilters.TryGetValue(search, out value) || value.SelectedIndex <= 0 || string.Equals((string)value.SelectedItem, CompatibleViewTypeName(view), StringComparison.CurrentCultureIgnoreCase));
	}

	private static string CompatibleViewTypeName(View view)
	{
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		Element element = ((Element)view).Document.GetElement(((Element)view).GetTypeId());
		return ((element != null) ? element.Name : null) ?? ReviewGridPerformance.FormatViewTypeName(((object)view.ViewType/*cast due to constrained. prefix*/).ToString());
	}

	public static void ApplyLightGoldDropdowns(Control root)
	{
		foreach (Button item in Descendants(root).OfType<Button>())
		{
			SelectionButtonColors.ApplyFlatButton(item);
		}
		foreach (ComboBox item2 in Descendants(root).OfType<ComboBox>())
		{
			if (item2.DropDownStyle != ComboBoxStyle.Simple)
			{
				item2.Font = DropdownFont;
				item2.ForeColor = (SystemInformation.HighContrast ? SystemColors.WindowText : DropdownText);
				item2.BackColor = (SystemInformation.HighContrast ? SystemColors.Window : DropdownFill);
				if (item2.FlatStyle == FlatStyle.Standard)
				{
					item2.FlatStyle = FlatStyle.Flat;
				}
				if (item2.DropDownStyle == ComboBoxStyle.DropDownList && item2.DrawMode == DrawMode.Normal)
				{
					item2.DrawMode = DrawMode.OwnerDrawFixed;
					item2.DrawItem += DrawDropdownField;
				}
			}
		}
	}

	private static void DrawDropdownField(object sender, DrawItemEventArgs e)
	{
		ComboBox comboBox = (ComboBox)sender;
		bool flag = (e.State & DrawItemState.ComboBoxEdit) != 0;
		bool flag2 = (e.State & DrawItemState.Selected) != 0;
		bool flag3 = flag && comboBox.Enabled && !SystemInformation.HighContrast;
		Color color;
		if (flag3)
		{
			color = DropdownFill;
		}
		else
		{
			color = (flag2 ? SystemColors.Highlight : SystemColors.Window);
		}
		Color foreColor;
		if (comboBox.Enabled)
		{
			if (flag3)
			{
				foreColor = comboBox.ForeColor;
			}
			else
			{
				foreColor = (flag2 ? SystemColors.HighlightText : comboBox.ForeColor);
			}
		}
		else
		{
			foreColor = SystemColors.GrayText;
		}
		using (SolidBrush brush = new SolidBrush(color))
		{
			e.Graphics.FillRectangle(brush, e.Bounds);
		}
		string text = ((e.Index >= 0 && e.Index < comboBox.Items.Count) ? comboBox.GetItemText(comboBox.Items[e.Index]) : comboBox.Text);
		TextRenderer.DrawText(e.Graphics, text, comboBox.Font, e.Bounds, foreColor, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
		e.DrawFocusRectangle();
	}

	public static void TrackWorkspaceWindowState(Form form)
	{
		form.Shown += (object sender, EventArgs args) =>
		{
			form.BeginInvoke((Action)(() =>
			{
				ApplyLightGoldDropdowns(form);
			}));
		};
		bool initialized = false;
		form.Shown += (object sender, EventArgs args) =>
		{
			if (form.MaximizeBox && form.Width >= 850 && form.Height >= 550)
			{
				form.WindowState = workspaceWindowState;
				initialized = true;
			}
		};
		form.Resize += (object sender, EventArgs args) =>
		{
			if (initialized && form.Visible && form.WindowState != FormWindowState.Minimized)
			{
				workspaceWindowState = form.WindowState;
			}
		};
		form.VisibleChanged += (object sender, EventArgs args) =>
		{
			if (initialized && form.Visible && form.WindowState != FormWindowState.Minimized)
			{
				form.WindowState = workspaceWindowState;
			}
		};
	}

	public static void AlignCompactFooter(Form dialog)
	{
		if (dialog == null || dialog.Width != 600 || dialog.Height != 430)
		{
			return;
		}
		Panel panel = dialog.Controls.OfType<Panel>().FirstOrDefault((Panel panel3) => panel3.Dock == DockStyle.Bottom);
		Panel panel2 = panel?.Controls.OfType<Panel>().FirstOrDefault((Panel panel3) => panel3.Dock == DockStyle.Right);
		if (panel2 == null)
		{
			return;
		}
		Button button = (from button3 in panel2.Controls.OfType<Button>()
			orderby button3.Right descending
			select button3).FirstOrDefault();
		if (button != null)
		{
			int num = 28 - (panel2.Width - button.Right);
			if (num < 0)
			{
				panel2.Width = button.Right + 28;
				num = 0;
			}
			Padding padding = panel.Padding;
			Button button2 = panel.Controls.OfType<Panel>().FirstOrDefault((Panel panel3) => panel3.Dock == DockStyle.Left)?.Controls.OfType<Button>().OrderBy((Button button3) => button3.Left).FirstOrDefault();
			int left = ((button2 == null) ? padding.Left : Math.Max(0, 28 - button2.Left));
			panel.Padding = new Padding(left, padding.Top, num, padding.Bottom);
		}
	}

	public static void AddSettingsStyleTitleBar(Form dialog)
	{
		if (dialog.Width <= 560 && dialog.Height <= 390)
		{
			dialog.MaximizeBox = false;
			dialog.MinimizeBox = false;
		}
		CloseButtonSupport.Attach(dialog);
		dialog.Shown += (object sender, EventArgs args) =>
		{
			dialog.BeginInvoke((Action)(() =>
			{
				ApplyLightGoldDropdowns(dialog);
			}));
		};
		AlignCompactFooter(dialog);
		try
		{
			MethodInfo methodInfo = BimActionsType()?.GetMethod("AddWindowTitleBar", BindingFlags.Static | BindingFlags.NonPublic);
			if (methodInfo != null && methodInfo.GetParameters().Length == 1 && methodInfo.GetParameters()[0].ParameterType.IsInstanceOfType(dialog))
			{
				methodInfo.Invoke(null, new object[1] { dialog });
			}
		}
		catch
		{
		}
	}

	internal static void AddSettingsStyleMark(Control page)
	{
		try
		{
			MethodInfo methodInfo = BimActionsType()?.GetMethod("CreateSmallMark", BindingFlags.Static | BindingFlags.NonPublic);
			if (!(methodInfo == null) && methodInfo.Invoke(null, new object[1] { page }) is Control control)
			{
				page.Controls.Add(control);
				control.BringToFront();
			}
		}
		catch
		{
		}
	}

	public static Button CreateSettingsStyleButton(string text, DialogResult result)
	{
		if (string.Equals((text ?? string.Empty).Trim(), "Clear", StringComparison.OrdinalIgnoreCase))
		{
			text = "Clear Selection";
		}
		Button button = null;
		try
		{
			Type type = BimActionsType()?.GetNestedType("GlassButton", BindingFlags.NonPublic);
			if (type != null)
			{
				button = Activator.CreateInstance(type, nonPublic: true) as Button;
			}
		}
		catch
		{
		}
		if (button == null)
		{
			button = new Button
			{
				FlatStyle = FlatStyle.Flat,
				BackColor = Color.FromArgb(216, 221, 227),
				ForeColor = Color.FromArgb(78, 85, 92),
				Font = new Font("Segoe UI", 8f)
			};
			button.FlatAppearance.BorderSize = 0;
		}
		button.Text = text;
		button.DialogResult = result;
		button.Width = 96;
		button.Height = 30;
		if (string.Equals((text ?? string.Empty).Trim(), "Close", StringComparison.OrdinalIgnoreCase))
		{
			try
			{
				button.GetType().GetProperty("Primary", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(button, true, null);
			}
			catch
			{
			}
			if (button.GetType().Name != "GlassButton")
			{
				button.FlatStyle = FlatStyle.Flat;
				button.UseVisualStyleBackColor = false;
				button.BackColor = Color.FromArgb(250, 230, 168);
				button.ForeColor = Color.FromArgb(55, 67, 79);
				button.FlatAppearance.BorderSize = 1;
				button.FlatAppearance.BorderColor = Color.FromArgb(198, 151, 42);
				button.FlatAppearance.MouseOverBackColor = SelectionButtonColors.GoldHover;
				button.FlatAppearance.MouseDownBackColor = Color.FromArgb(250, 230, 168);
			}
		}
		if (button.Text == "Clear Selection" || SelectionButtonColors.IsRefresh(button.Text))
		{
			SelectionButtonColors.ApplyFlatButton(button);
		}
		return button;
	}

	internal static Button CreateSharedStyleButton(string text, bool primary)
	{
		Button button = CreateSettingsStyleButton(text, DialogResult.None);
		bool flag = string.Equals((text ?? string.Empty).Trim(), "Close", StringComparison.OrdinalIgnoreCase);
		try
		{
			button.GetType().GetProperty("Primary", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.SetValue(button, primary | flag, null);
		}
		catch
		{
		}
		return button;
	}

	private static void ApplyPrimaryAccountButtonStyle(Button button)
	{
		if (button == null)
		{
			return;
		}
		try
		{
			PropertyInfo property = button.GetType().GetProperty("Primary", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.CanWrite)
			{
				property.SetValue(button, true, null);
			}
		}
		catch
		{
		}
		button.FlatStyle = FlatStyle.Flat;
		button.UseVisualStyleBackColor = false;
		button.BackColor = Color.FromArgb(250, 230, 168);
		button.ForeColor = Color.FromArgb(55, 67, 79);
		button.FlatAppearance.BorderSize = 1;
		button.FlatAppearance.BorderColor = Color.FromArgb(198, 151, 42);
		button.FlatAppearance.MouseOverBackColor = SelectionButtonColors.GoldHover;
		button.FlatAppearance.MouseDownBackColor = Color.FromArgb(250, 230, 168);
		button.Invalidate();
	}

	private static void ApplySecondaryAccountButtonStyle(Button button)
	{
		if (button == null)
		{
			return;
		}
		try
		{
			PropertyInfo property = button.GetType().GetProperty("Primary", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
			if (property != null && property.CanWrite)
			{
				property.SetValue(button, false, null);
			}
		}
		catch
		{
		}
		button.FlatStyle = FlatStyle.Flat;
		button.UseVisualStyleBackColor = false;
		button.BackColor = Color.FromArgb(216, 221, 227);
		button.ForeColor = Color.FromArgb(78, 85, 92);
		button.FlatAppearance.BorderSize = 1;
		button.FlatAppearance.BorderColor = Color.FromArgb(176, 184, 192);
		button.FlatAppearance.MouseOverBackColor = Color.FromArgb(229, 233, 237);
		button.FlatAppearance.MouseDownBackColor = Color.FromArgb(216, 221, 227);
		button.Invalidate();
	}

	public static void ApplySettingsStyleWindowCorners(Form dialog)
	{
		try
		{
			MethodInfo methodInfo = BimActionsType()?.GetMethod("UseSmoothCorners", BindingFlags.Static | BindingFlags.NonPublic);
			if (methodInfo != null && methodInfo.GetParameters().Length == 1 && methodInfo.GetParameters()[0].ParameterType.IsInstanceOfType(dialog))
			{
				methodInfo.Invoke(null, new object[1] { dialog });
			}
		}
		catch
		{
		}
	}

	internal static DialogResult ShowSettingsStyleMessage(IWin32Window owner, string title, string message)
	{
		using Form form = CreateSettingsStyleDialog();
		Color backColor = Color.FromArgb(238, 241, 245);
		form.Text = title ?? "BIMlify";
		form.StartPosition = FormStartPosition.CenterScreen;
		form.Size = new Size(600, 430);
		form.MinimumSize = new Size(560, 410);
		form.MaximizeBox = true;
		form.MinimizeBox = true;
		form.ShowIcon = false;
		form.ShowInTaskbar = false;
		form.BackColor = backColor;
		form.Font = new Font("Segoe UI", 9f);
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = backColor,
			Padding = new Padding(24, 18, 82, 12)
		};
		Label value = new Label
		{
			Text = (message ?? ""),
			Left = 24,
			Top = 24,
			Width = 450,
			Height = 90,
			ForeColor = Color.FromArgb(55, 67, 79),
			BackColor = backColor,
			Font = new Font("Segoe UI", 9f),
			AutoEllipsis = true
		};
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 64,
			BackColor = Color.FromArgb(216, 221, 227),
			Padding = new Padding(12, 12, 16, 8)
		};
		Panel panel3 = new Panel
		{
			Dock = DockStyle.Right,
			Width = 96,
			BackColor = panel2.BackColor
		};
		Button button = CreateSettingsStyleButton("Close", DialogResult.OK);
		button.SetBounds(0, 3, 96, 30);
		panel3.Controls.Add(button);
		panel2.Controls.Add(panel3);
		panel.Controls.Add(value);
		AddSettingsStyleMark(panel);
		form.Controls.Add(panel);
		form.Controls.Add(panel2);
		AddSettingsStyleTitleBar(form);
		ApplySettingsStyleWindowCorners(form);
		form.AcceptButton = button;
		form.CancelButton = button;
		return (owner == null) ? form.ShowDialog() : form.ShowDialog(owner);
	}

	internal static DialogResult ShowCompactSettingsStyleMessage(IWin32Window owner, string title, string message)
	{
		using Form form = CreateSettingsStyleDialog();
		Color backColor = Color.FromArgb(238, 241, 245);
		form.Text = title ?? "BIMlify";
		form.StartPosition = FormStartPosition.CenterParent;
		form.Size = new Size(430, 176);
		form.MinimumSize = new Size(430, 176);
		form.MaximizeBox = false;
		form.MinimizeBox = false;
		form.ShowIcon = false;
		form.ShowInTaskbar = false;
		form.BackColor = backColor;
		form.Font = new Font("Segoe UI", 9f);
		form.AutoScaleMode = AutoScaleMode.None;
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = backColor,
			Padding = new Padding(0)
		};
		Label value = new Label
		{
			Text = (message ?? ""),
			Left = 20,
			Top = 18,
			Width = 330,
			Height = 54,
			ForeColor = Color.FromArgb(55, 67, 79),
			BackColor = backColor,
			Font = new Font("Segoe UI", 9f),
			AutoEllipsis = true
		};
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 48,
			BackColor = Color.FromArgb(216, 221, 227),
			Padding = new Padding(10, 8, 12, 8)
		};
		Panel panel3 = new Panel
		{
			Dock = DockStyle.Right,
			Width = 84,
			BackColor = panel2.BackColor
		};
		Button button = CreateSettingsStyleButton("Close", DialogResult.OK);
		button.SetBounds(0, 2, 84, 28);
		panel3.Controls.Add(button);
		panel2.Controls.Add(panel3);
		panel.Controls.Add(value);
		AddSettingsStyleMark(panel);
		form.Controls.Add(panel);
		form.Controls.Add(panel2);
		AddSettingsStyleTitleBar(form);
		ApplySettingsStyleWindowCorners(form);
		form.AcceptButton = button;
		form.CancelButton = button;
		return (owner == null) ? form.ShowDialog() : form.ShowDialog(owner);
	}

	private static void ApplyRoundedButtonCorners(Button button, int radius)
	{
		if (button == null)
		{
			return;
		}
		Action update = () =>
		{
			if (!button.IsDisposed && button.Width >= 4 && button.Height >= 4)
			{
				GraphicsPath graphicsPath = new GraphicsPath();
				int num = Math.Max(2, radius * 2);
				Rectangle rectangle = new Rectangle(0, 0, button.Width, button.Height);
				graphicsPath.AddArc(rectangle.Left, rectangle.Top, num, num, 180f, 90f);
				graphicsPath.AddArc(rectangle.Right - num, rectangle.Top, num, num, 270f, 90f);
				graphicsPath.AddArc(rectangle.Right - num, rectangle.Bottom - num, num, num, 0f, 90f);
				graphicsPath.AddArc(rectangle.Left, rectangle.Bottom - num, num, num, 90f, 90f);
				graphicsPath.CloseFigure();
				Region region = button.Region;
				button.Region = new Region(graphicsPath);
				graphicsPath.Dispose();
				region?.Dispose();
			}
		};
		button.SizeChanged += (object s, EventArgs e) =>
		{
			update();
		};
		button.HandleCreated += (object s, EventArgs e) =>
		{
			update();
		};
		update();
	}

	private static SearchToolItem[] BuildSearchItems()
	{
		return new SearchToolItem[32]
		{
			Item("Clash Detection", "clashdetection"),
			Item("Review & Clean", "cleanup"),
			Item("Smart Cleaner", "smartcleaner"),
			Item("Smart Openings", "smartopenings"),
			Item("3D Room", "wet3d"),
			Item("BIM Library", "bimlibrary"),
			Item("Level Bubbles", "bubbles"),
			Item("Pattern Maker", "patternmaker"),
			Item("Plan View Range", "scaletags"),
			Item("Smart Sheets", "sheetorganization"),
			Item("Smart Templates", "viewtemplates"),
			Item("Select / Isolate", "categorytools"),
			Item("Smart ID", "selectbyid"),
			Qa("Smart QA/QC"),
			Qa("Workset Checker"),
			Qa("Sheet Audit"),
			Qa("Revision Manager"),
			Qa("Parameter Audit"),
			Qa("Naming Convention Checker"),
			Qa("Room Data Checker"),
			Qa("Door & Window Audit"),
			Qa("Finishes Checker"),
			Qa("Level & Grid Audit"),
			Qa("Opening Checker"),
			Qa("LOD & Deliverables Checker"),
			Qa("Model Health Score"),
			Item("Smart Export", "smart-tool:PDF Batch Export"),
			Item("Smart Log", "smart-tool:Model Change Log"),
			Item("Smart Map", "smart-tool:Parameter Mapping"),
			Item("Excel ↔ Revit Data Checker", "smart-tool:Excel ↔ Revit Data Checker"),
			Item("Smart Planner", "smart-tool:BIM Task Planner"),
			Item("Smart Links", "smart-tool:Smart Links")
		};
	}

	private static SearchToolItem Item(string name, string action)
	{
		return new SearchToolItem
		{
			Name = name,
			Action = action
		};
	}

	private static SearchToolItem Qa(string name)
	{
		return new SearchToolItem
		{
			Name = name,
			IsQa = true
		};
	}

	private static void LaunchSearchItem(Form owner, SearchToolItem item, bool fromQualitySuite)
	{
		//IL_01ee: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fc: Invalid comparison between Unknown and I4
		if (item == null)
		{
			return;
		}
		Form dashboard = _dashboard;
		if (!string.IsNullOrEmpty(item.Action) && item.Action.StartsWith("smart-tool:", StringComparison.Ordinal))
		{
			BimQualitySuite.OpenStandaloneTool(item.Action.Substring("smart-tool:".Length));
		}
		else if (item.IsQa)
		{
			if (dashboard != null && !dashboard.IsDisposed)
			{
				BimQualitySuite.OpenFromSearch((item.Name == "Smart QA/QC") ? null : item.Name);
			}
		}
		else
		{
			if (dashboard == null || dashboard.IsDisposed)
			{
				return;
			}
			try
			{
				Type type = (from a in AppDomain.CurrentDomain.GetAssemblies()
					select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null);
				FieldInfo fieldInfo = type?.GetField("dashboardActionHandler", BindingFlags.Static | BindingFlags.NonPublic);
				FieldInfo fieldInfo2 = type?.GetField("dashboardExternalEvent", BindingFlags.Static | BindingFlags.NonPublic);
				object obj = fieldInfo?.GetValue(null);
				object obj2 = fieldInfo2?.GetValue(null);
				ExternalEvent val = (ExternalEvent)((obj2 is ExternalEvent) ? obj2 : null);
				MethodInfo methodInfo = obj?.GetType().GetMethod("Queue", BindingFlags.Instance | BindingFlags.NonPublic);
				if (obj == null || val == null || methodInfo == null)
				{
					return;
				}
				if (fromQualitySuite)
				{
					BimQualitySuite.NavigateHome();
				}
				else if (owner != dashboard)
				{
					try
					{
						owner.Close();
					}
					catch
					{
					}
				}
				dashboard.Hide();
				methodInfo.Invoke(obj, new object[1] { item.Action });
				ExternalEventRequest val2 = val.Raise();
				if ((int)val2 != 0 && (int)val2 != 1)
				{
					dashboard.Show();
					dashboard.Activate();
					MessageBox.Show(dashboard, "Revit is busy. Please try this tool again in a moment.", "BIMlify", MessageBoxButtons.OK, MessageBoxIcon.Asterisk);
				}
			}
			catch
			{
				if (!dashboard.IsDisposed)
				{
					dashboard.Show();
					dashboard.Activate();
				}
			}
		}
	}

	internal static void MinimizeToQuickBar(Form window)
	{
		if (window == null || window.IsDisposed)
		{
			return;
		}
		try
		{
			Type type = BimActionsType();
			if (type == null)
			{
				throw new InvalidOperationException("BIMlify dashboard is unavailable.");
			}
			Form form = _dashboard;
			if (form == null || form.IsDisposed)
			{
				form = type.GetField("dashboardWindow", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as Form;
			}
			if (window == form)
			{
				InvokeDashboardQuickBar(type, window);
				return;
			}
			window.WindowState = FormWindowState.Minimized;
			if (!_quickBarMinimizedTools.Contains(window))
			{
				_quickBarMinimizedTools.Add(window);
			}
			if (type.GetField("dashboardQuickBarWindow", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is Form { IsDisposed: false } form2)
			{
				HookQuickBarRestore(type);
				form2.Show();
				form2.Activate();
				return;
			}
			if (form == null || form.IsDisposed)
			{
				return;
			}
			InvokeDashboardQuickBar(type, form);
			HookQuickBarRestore(type);
		}
		catch
		{
		}
		if (window != null && !window.IsDisposed)
		{
			window.WindowState = FormWindowState.Minimized;
		}
	}

	private static void InvokeDashboardQuickBar(Type actions, Form dashboard)
	{
		MethodInfo method = actions.GetMethod("MinimizeDashboardToQuickBar", BindingFlags.Static | BindingFlags.NonPublic);
		if (method == null || method.GetParameters().Length != 1 || !method.GetParameters()[0].ParameterType.IsInstanceOfType(dashboard))
		{
			throw new MissingMethodException("The BIMlify Quick Bar entry point was not found.");
		}
		method.Invoke(null, new object[1] { dashboard });
	}

	private static void HookQuickBarRestore(Type actions)
	{
		Form bar = actions.GetField("dashboardQuickBarWindow", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as Form;
		if (bar == null || bar.IsDisposed || bar == _quickBarRestoreHook)
		{
			return;
		}
		_quickBarRestoreHook = bar;
		bar.FormClosed += (object s, FormClosedEventArgs e) =>
		{
			_quickBarRestoreHook = null;
			Form[] array = _quickBarMinimizedTools.ToArray();
			_quickBarMinimizedTools.Clear();
			if (string.Equals(bar.Tag as string, "shutdown", StringComparison.Ordinal))
			{
				Form[] array2 = array;
				foreach (Form form in array2)
				{
					if (form != null && !form.IsDisposed)
					{
						form.Close();
					}
				}
			}
			else
			{
				Form[] array3 = array;
				foreach (Form form2 in array3)
				{
					if (form2 != null && !form2.IsDisposed)
					{
						form2.WindowState = FormWindowState.Normal;
						try
						{
							form2.Show();
							form2.BringToFront();
							form2.Activate();
						}
						catch
						{
						}
					}
				}
			}
		};
	}

	public static void SetGreetingName(string name)
	{
		_greetingName = (string.IsNullOrWhiteSpace(name) ? "Architect" : name.Trim());
		UpdateGreeting();
	}

	private static void UpdateGreeting()
	{
		Label greeting = _greeting;
		Label greetingNameLabel = _greetingNameLabel;
		if (greeting == null || greeting.IsDisposed || greetingNameLabel == null || greetingNameLabel.IsDisposed)
		{
			return;
		}
		string text;
		if (DateTime.Now.Hour < 12)
		{
			text = "Good morning,";
		}
		else
		{
			text = ((DateTime.Now.Hour < 17) ? "Good afternoon," : "Good evening,");
		}
		if (greeting.InvokeRequired)
		{
			try
			{
				greeting.BeginInvoke(new Action(UpdateGreeting));
				return;
			}
			catch
			{
				return;
			}
		}
		greeting.Text = text;
		greetingNameLabel.Text = _greetingName + "!";
		int width = TextRenderer.MeasureText(greeting.Text + " ", greeting.Font, new Size(440, 28), TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
		greetingNameLabel.Left = greeting.Left + Math.Max(0, width - 7);
	}

	public static void SetApplication(UIApplication application)
	{
		_application = application;
		ToolUndoShortcut.Watch(application);
		InstallGridEditEscape();
	}

	public static void AttachToolOwnerVisibility(Form tool)
	{
		if (tool != null && !tool.IsDisposed && _dashboard != null && !_dashboard.IsDisposed)
		{
			ToolOwnerVisibility.Attach(tool, new Form[1] { _dashboard }, restoreHidden: true);
		}
	}

	public static void ApplyDashboard(Form form)
	{
		if (form == null || form.IsDisposed)
		{
			return;
		}
		_dashboard = form;
		form.KeyPreview = true;
		ToolUndoShortcut.Attach(form);
		try
		{
			ToolUndoShortcut.Initialize();
		}
		catch (InvalidOperationException)
		{
		}
		form.Shown += (object sender, EventArgs args) =>
		{
			Type type = BimActionsType();
			object obj = _application;
			if (obj == null)
			{
				object obj2 = type?.GetField("dashboardApplication", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
				obj = ((obj2 is UIApplication) ? obj2 : null);
			}
			UIApplication app = (UIApplication)obj;
			ToolUndoShortcut.Watch(app);
		};
		Panel footer = FindFooter(form);
		FooterLayoutSupport.ExcludeDashboardFooter(footer);
		TightenDashboardCopyright(footer);
		TableLayoutPanel tableLayoutPanel = Descendants(form).OfType<TableLayoutPanel>().FirstOrDefault((TableLayoutPanel x) => x.ColumnCount == 3 && x.RowCount == 1);
		if (tableLayoutPanel != null)
		{
			Padding padding = tableLayoutPanel.Padding;
			tableLayoutPanel.Padding = new Padding(padding.Left, padding.Top + 36, padding.Right, Math.Max(24, padding.Bottom + 4));
			Label label = new Label
			{
				Name = "BIMlifyGreeting",
				Left = tableLayoutPanel.Left + 26,
				Top = tableLayoutPanel.Top + Math.Max(0, (tableLayoutPanel.Padding.Top - 28) / 2) + 3,
				Width = 440,
				Height = 28,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left),
				AutoEllipsis = true,
				TextAlign = ContentAlignment.MiddleLeft,
				Font = new Font("Segoe UI", 10f, FontStyle.Bold),
				ForeColor = Color.FromArgb(85, 91, 98),
				BackColor = form.BackColor
			};
			Label label2 = new Label
			{
				Name = "BIMlifyGreetingName",
				Left = label.Left + 130,
				Top = label.Top,
				Width = 230,
				Height = label.Height,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left),
				AutoEllipsis = true,
				TextAlign = ContentAlignment.MiddleLeft,
				Font = new Font("Segoe UI", 10f, FontStyle.Bold | FontStyle.Italic),
				ForeColor = Gold,
				BackColor = form.BackColor
			};
			_greeting = label;
			_greetingNameLabel = label2;
			form.Controls.Add(label);
			form.Controls.Add(label2);
			label.BringToFront();
			label2.BringToFront();
			UpdateGreeting();
			RestoreDashboardIdentity(form);
		}
		Label[] copyright;
		Label projectInfo;
		Label status;
		FlowLayoutPanel contacts;
		if (footer != null)
		{
			Color footerColor = Color.FromArgb(216, 221, 227);
			footer.Height = 42;
			footer.BackColor = footerColor;
			footer.Padding = new Padding(0, 0, 18, 0);
			copyright = footer.Controls.OfType<Label>().ToArray();
			Label[] array = copyright;
			foreach (Label label3 in array)
			{
				label3.Top = 9;
				label3.Height = 24;
				label3.BackColor = footerColor;
			}
			int num2 = ((copyright.Length == 0) ? (footer.ClientSize.Width - 220) : copyright.Min((Label x) => x.Left));
			projectInfo = new Label
			{
				Name = "BIMlifyProjectStatus",
				Width = Math.Max(120, num2 - 36),
				Height = 17,
				Top = 0,
				Left = 18,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left),
				TextAlign = ContentAlignment.MiddleLeft,
				ForeColor = Muted,
				BackColor = footerColor,
				Font = new Font("Segoe UI", 7f, FontStyle.Regular),
				AutoEllipsis = true
			};
			UpdateProjectText(projectInfo);
			footer.Controls.Add(projectInfo);
			status = new Label
			{
				Name = "BIMlifyDashboardStatus",
				Left = 18,
				Top = 0,
				Width = Math.Max(120, num2 - 36),
				Height = 17,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right),
				TextAlign = ContentAlignment.MiddleLeft,
				ForeColor = Muted,
				BackColor = footerColor,
				Font = new Font("Segoe UI", 7f, FontStyle.Regular),
				AutoEllipsis = true,
				Text = "Ready"
			};
			footer.Controls.Add(status);
			_status = status;
			contacts = new FlowLayoutPanel
			{
				Size = new Size(180, 26),
				WrapContents = false,
				BackColor = Color.Transparent
			};
			ToolTip contactTips = new ToolTip
			{
				OwnerDraw = true,
				InitialDelay = 220,
				ReshowDelay = 80,
				AutoPopDelay = 3600
			};
			Font contactTipFont = new Font("Segoe UI", 8f);
			contactTips.Popup += (object sender, PopupEventArgs args) =>
			{
				Size size = TextRenderer.MeasureText(contactTips.GetToolTip(args.AssociatedControl), contactTipFont);
				args.ToolTipSize = new Size(size.Width + 12, size.Height + 6);
			};
			contactTips.Draw += (object sender, DrawToolTipEventArgs args) =>
			{
				using SolidBrush brush = new SolidBrush(Color.FromArgb(255, 241, 196));
				args.Graphics.FillRectangle(brush, args.Bounds);
				TextRenderer.DrawText(args.Graphics, args.ToolTipText, contactTipFont, args.Bounds, Color.FromArgb(78, 85, 92), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
			};
			(string, string, string)[] array2 = new (string, string, string)[5]
			{
				("in", "LinkedIn", "https://www.linkedin.com/in/esra-a-e-al-johari-msc-434056a5"),
				("Bē", "Behance", "https://www.behance.net/eealjoharid6dd"),
				("R", "ResearchGate", "https://www.researchgate.net/profile/Esraa-Al-Johari-2"),
				("✉", "Email", "mailto:Ealjohari@yahoo.com"),
				("◎", "Instagram", "https://www.instagram.com/ej.architect")
			};
			for (int num3 = 0; num3 < array2.Length; num3++)
			{
				(string, string, string) contact = array2[num3];
				Button link = new Button
				{
					Text = contact.Item1,
					AccessibleName = contact.Item2,
					Size = new Size(30, 26),
					Margin = new Padding(3, 0, 3, 0),
					FlatStyle = FlatStyle.Flat,
					BackColor = footerColor,
					Cursor = Cursors.Hand
				};
				link.FlatAppearance.BorderSize = 0;
				link.FlatAppearance.MouseOverBackColor = Color.FromArgb(232, 235, 239);
				link.Paint += (object sender, PaintEventArgs args) =>
				{
					Graphics graphics = args.Graphics;
					graphics.Clear(footerColor);
					graphics.SmoothingMode = SmoothingMode.AntiAlias;
					int num5 = link.Width - 1;
					int num6 = link.Height - 1;
					using GraphicsPath graphicsPath = new GraphicsPath();
					graphicsPath.AddArc(1, 1, 10, 10, 180f, 90f);
					graphicsPath.AddArc(num5 - 10, 1, 10, 10, 270f, 90f);
					graphicsPath.AddArc(num5 - 10, num6 - 10, 10, 10, 0f, 90f);
					graphicsPath.AddArc(1, num6 - 10, 10, 10, 90f, 90f);
					graphicsPath.CloseFigure();
					using SolidBrush brush = new SolidBrush(link.ClientRectangle.Contains(link.PointToClient(Cursor.Position)) ? link.FlatAppearance.MouseOverBackColor : footerColor);
					using Pen pen = new Pen(Color.FromArgb(122, 134, 146), link.Focused ? 1.2f : 0.85f);
					graphics.FillPath(brush, graphicsPath);
					graphics.DrawPath(pen, graphicsPath);
					Color color = Color.FromArgb(86, 98, 110);
					if (contact.Item2 == "Email")
					{
						using (Pen pen2 = new Pen(color, 1.15f))
						{
							int num7 = (link.Width - 16) / 2;
							int num8 = (link.Height - 10) / 2;
							graphics.DrawRectangle(pen2, num7, num8, 16, 10);
							graphics.DrawLines(pen2, new Point[3]
							{
								new Point(num7, num8),
								new Point(num7 + 8, num8 + 6),
								new Point(num7 + 16, num8)
							});
							return;
						}
					}
					using GraphicsPath graphicsPath2 = new GraphicsPath();
					graphicsPath2.AddString(link.Text, link.Font.FontFamily, (int)link.Font.Style, link.Font.SizeInPoints * graphics.DpiY / 72f, PointF.Empty, StringFormat.GenericTypographic);
					RectangleF bounds = graphicsPath2.GetBounds();
					using Matrix matrix = new Matrix();
					matrix.Translate(((float)(1 + num5) - bounds.Width) / 2f - bounds.Left, ((float)(1 + num6) - bounds.Height) / 2f - bounds.Top);
					graphicsPath2.Transform(matrix);
					using SolidBrush brush2 = new SolidBrush(color);
					graphics.FillPath(brush2, graphicsPath2);
				};
				link.MouseEnter += (object sender, EventArgs args) =>
				{
					link.Invalidate();
				};
				link.MouseLeave += (object sender, EventArgs args) =>
				{
					link.Invalidate();
				};
				contactTips.SetToolTip(link, contact.Item2);
				link.Click += (object sender, EventArgs args) =>
				{
					try
					{
						Process.Start(new ProcessStartInfo(contact.Item3)
						{
							UseShellExecute = true
						});
					}
					catch (Exception ex2)
					{
						status.Text = ex2.Message;
					}
				};
				contacts.Controls.Add(link);
			}
			footer.Controls.Add(contacts);
			contacts.BringToFront();
			contacts.Disposed += (object sender, EventArgs args) =>
			{
				contactTips.Dispose();
				contactTipFont.Dispose();
			};
			footer.Resize += (object s, EventArgs e) =>
			{
				if (!status.IsDisposed)
				{
					int num5 = (from x in footer.Controls.OfType<Label>()
						where x.Name != "BIMlifyDashboardStatus" && x.Name != "BIMlifyProjectStatus"
						select x.Left).DefaultIfEmpty(footer.ClientSize.Width - 220).Min();
					status.Width = Math.Max(120, num5 - status.Left - 12);
					projectInfo.Width = status.Width;
					int top2 = Math.Max(0, (footer.ClientSize.Height - projectInfo.Height - status.Height) / 2);
					projectInfo.Top = top2;
					status.Top = projectInfo.Bottom;
					Label[] array4 = copyright;
					foreach (Label label5 in array4)
					{
						label5.Top = Math.Max(0, (footer.ClientSize.Height - label5.Height) / 2);
					}
					LayoutContacts();
				}
			};
			form.Shown += (object sender, EventArgs args) =>
			{
				LayoutContacts();
			};
			int top = Math.Max(0, (footer.ClientSize.Height - projectInfo.Height - status.Height) / 2);
			projectInfo.Top = top;
			status.Top = projectInfo.Bottom;
			Label[] array3 = copyright;
			foreach (Label label4 in array3)
			{
				label4.Top = Math.Max(0, (footer.ClientSize.Height - label4.Height) / 2);
			}
			_statusTimer?.Stop();
			_statusTimer?.Dispose();
			_statusTimer = new Timer
			{
				Interval = 500
			};
			_statusTimer.Tick += (object s, EventArgs e) =>
			{
				if (_status != null && !_status.IsDisposed && _pendingTool.Length != 0 && (DateTime.UtcNow - _statusChanged).TotalSeconds >= 12.0)
				{
					SetState("Revit is busy. Please try again shortly.", Red);
				}
			};
			_statusTimer.Start();
			form.FormClosed += (object s, FormClosedEventArgs e) =>
			{
				if (_dashboard == form)
				{
					_dashboard = null;
					_status = null;
					_greeting = null;
					_greetingNameLabel = null;
					_pendingTool = "";
					_statusTimer?.Stop();
					_statusTimer?.Dispose();
					_statusTimer = null;
					_quickBarToolsTimer?.Stop();
					_quickBarToolsTimer?.Dispose();
					_quickBarToolsTimer = null;
				}
			};
		}
		InstallGridEditEscape();
		BimQualitySuite.AttachDashboard(form);
		AttachToolSearchButton(form, 60);
		AddKeyboardAccess(form);
		StartQuickBarToolSync(form);
		void LayoutContacts()
		{
			int num5 = copyright.Select((Label label6) => label6.Left).DefaultIfEmpty(footer.ClientSize.Width - 220).Min();
			contacts.Left = Math.Min((footer.ClientSize.Width - contacts.Width) / 2, num5 - contacts.Width - 12);
			contacts.Top = (footer.ClientSize.Height - contacts.Height) / 2;
			contacts.Visible = contacts.Left >= 150;
			if (contacts.Visible)
			{
				Label label5 = status;
				int width = (projectInfo.Width = contacts.Left - status.Left - 12);
				label5.Width = width;
			}
		}
	}

	private static void TightenDashboardCopyright(Panel footer)
	{
		if (footer == null || footer.IsDisposed)
		{
			return;
		}
		Label prefix = footer.Controls.OfType<Label>().FirstOrDefault((Label x) => (x.Text ?? "").Trim() == "© 2026");
		Label brand = footer.Controls.OfType<Label>().FirstOrDefault((Label x) => string.Equals(x.Text, "BIMlify", StringComparison.Ordinal));
		Label suffix = footer.Controls.OfType<Label>().FirstOrDefault((Label x) => (x.Text ?? "").Contains("All rights reserved."));
		if (prefix == null || brand == null || suffix == null || prefix.Tag as string == "CompactCopyright")
		{
			return;
		}
		prefix.Tag = "CompactCopyright";
		prefix.Text = "© 2026";
		suffix.Text = ". All rights reserved.";
		Label[] array = new Label[3] { prefix, brand, suffix };
		foreach (Label label in array)
		{
			label.AutoSize = false;
			label.Padding = Padding.Empty;
			label.Margin = Padding.Empty;
		}
		void LayoutCopyright()
		{
			if (footer.IsDisposed)
			{
				return;
			}
			int right = footer.ClientSize.Width - footer.Padding.Right;
			for (int index = array.Length - 1; index >= 0; index--)
			{
				Label label = array[index];
				label.Width = label.GetPreferredSize(Size.Empty).Width;
				label.Left = right - label.Width;
				right = label.Left;
			}
		}
		prefix.Text = "© 2026 ";
		footer.Resize += (_, _) => LayoutCopyright();
		footer.DpiChangedAfterParent += (_, _) => LayoutCopyright();
		Form owner = footer.FindForm();
		if (owner != null)
		{
			owner.Shown += (_, _) => LayoutCopyright();
		}
		LayoutCopyright();
	}

	private static void StartQuickBarToolSync(Form dashboard)
	{
		_quickBarToolsTimer?.Stop();
		_quickBarToolsTimer?.Dispose();
		_quickBarToolsTimer = new Timer
		{
			Interval = 300
		};
		_quickBarToolsTimer.Tick += (object s, EventArgs e) =>
		{
			if (dashboard == null || dashboard.IsDisposed || _dashboard != dashboard || (dashboard.Visible && dashboard.WindowState != FormWindowState.Minimized))
			{
				return;
			}
			try
			{
				SyncQuickBarTools();
			}
			catch
			{
			}
		};
		_quickBarToolsTimer.Start();
	}

	private static void SyncQuickBarTools()
	{
		Type type = (from a in AppDomain.CurrentDomain.GetAssemblies()
			select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null);
		if (!(type == null) && type.GetField("dashboardQuickBarWindow", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) is Form { IsDisposed: false, Visible: not false } form)
		{
			EnsureQuickBarTools(form);
		}
	}

	public static void EnsureQuickBarTools(Form bar)
	{
		if (bar == null || bar.IsDisposed)
		{
			return;
		}
		TableLayoutPanel tableLayoutPanel = Descendants(bar).OfType<TableLayoutPanel>().FirstOrDefault((TableLayoutPanel x) => x.RowCount == 1 && x.Controls.Count >= 10);
		if (tableLayoutPanel == null)
		{
			return;
		}
		string[] array = new string[20]
		{
			"Clash Detection", "Review & Clean", "Smart Cleaner", "Smart Openings", "Smart QA/QC", "Smart Export", "Smart Log", "Smart Links", "Quantity Reports", "3D Room",
			"BIM Library", "Level Bubbles", "Pattern Maker", "Plan View Range", "Smart Sheets", "Smart Templates", "Smart Map", "Smart Planner", "Select / Isolate", "Smart ID"
		};
		Dictionary<string, Control> dictionary = new Dictionary<string, Control>(StringComparer.OrdinalIgnoreCase);
		Control[] array2 = tableLayoutPanel.Controls.Cast<Control>().ToArray();
		foreach (Control control in array2)
		{
			string text = control.AccessibleName ?? "";
			if (string.Equals(text, "Templates", StringComparison.OrdinalIgnoreCase))
			{
				text = "Smart Templates";
			}
			if (string.Equals(text, "Select By ID", StringComparison.OrdinalIgnoreCase))
			{
				text = "Smart ID";
			}
			if (array.Contains(text, StringComparer.OrdinalIgnoreCase) && !dictionary.ContainsKey(text))
			{
				dictionary.Add(text, control);
			}
		}
		if (dictionary.Count == 20 && tableLayoutPanel.Controls.Count == 20)
		{
			return;
		}
		Type actions = (from a in AppDomain.CurrentDomain.GetAssemblies()
			select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null);
		ConstructorInfo constructorInfo = (actions?.GetNestedType("QuickToolButton", BindingFlags.NonPublic))?.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new Type[3]
		{
			typeof(string),
			typeof(string),
			typeof(string)
		}, null);
		if (constructorInfo == null)
		{
			return;
		}
		string path = Path.Combine(Path.GetDirectoryName(actions.Assembly.Location), "Icons");
		string[] array3 = new string[20]
		{
			"clashdetection", "cleanup", "smartcleaner", "smartopenings", "qa", "smart-tool:PDF Batch Export", "smart-tool:Model Change Log", "smart-tool:Smart Links", "smart-tool:Quantity Reports", "wet3d",
			"bimlibrary", "bubbles", "patternmaker", "scaletags", "sheetorganization", "viewtemplates", "smart-tool:Parameter Mapping", "smart-tool:BIM Task Planner", "categorytools", "selectbyid"
		};
		string[] array4 = new string[20]
		{
			"clash.png", "review.png", "smartcleaner.png", "smartopenings.png", "smartqaqc.png", "", "", "", "", "room3d.png",
			"library.png", "level.png", "patternmaker.png", "planviewrange.png", "sheetorganization.png", "viewtemplates.png", "", "", "select.png", "selectbyid.png"
		};
		int[] array5 = new int[20]
		{
			-1, -1, -1, -1, -1, 0, 1, 4, 5, -1,
			-1, -1, -1, -1, -1, -1, 2, 3, -1, -1
		};
		ToolTip tips = new ToolTip
		{
			InitialDelay = 220,
			ReshowDelay = 80,
			AutoPopDelay = 3600,
			ShowAlways = true,
			IsBalloon = false,
			OwnerDraw = true
		};
		StyleQuickBarToolTip(tips);
		bar.Disposed += (object s, EventArgs e) =>
		{
			tips.Dispose();
		};
		tableLayoutPanel.SuspendLayout();
		try
		{
			tableLayoutPanel.Controls.Clear();
			tableLayoutPanel.ColumnCount = 20;
			tableLayoutPanel.ColumnStyles.Clear();
			for (int num2 = 0; num2 < 20; num2++)
			{
				tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 5f));
			}
			for (int num3 = 0; num3 < array.Length; num3++)
			{
				if (!dictionary.TryGetValue(array[num3], out var value))
				{
					string text2 = ((array5[num3] >= 0) ? CreateStandaloneQuickBarIcon(array5[num3]) : Path.Combine(path, array4[num3]));
					value = constructorInfo.Invoke(new object[3]
					{
						array[num3],
						text2,
						null
					}) as Control;
					if (value == null)
					{
						continue;
					}
					value.AccessibleName = array[num3];
					value.Name = "BIMlifyQuickTool" + num3.ToString(CultureInfo.InvariantCulture);
					value.Height = 40;
					value.Margin = Padding.Empty;
					value.Dock = DockStyle.Fill;
					value.TabStop = true;
					tips.SetToolTip(value, QuickBarToolDescription(num3));
					string action = array3[num3];
					value.Click += (object s, EventArgs e) =>
					{
						if (!bar.IsDisposed)
						{
							if (action == "qa" || action.StartsWith("smart-tool:", StringComparison.Ordinal))
							{
								bar.Tag = "home";
								if (bar.Modal)
								{
									bar.DialogResult = DialogResult.OK;
								}
								bar.Close();
								if (action == "qa")
								{
									BimQualitySuite.OpenFromSearch(null);
								}
								else
								{
									BimQualitySuite.OpenStandaloneTool(action.Substring("smart-tool:".Length));
								}
							}
							else if (string.Equals(bar.Tag as string, "autohide", StringComparison.Ordinal))
							{
								FieldInfo field = actions.GetField("dashboardActionHandler", BindingFlags.Static | BindingFlags.NonPublic);
								FieldInfo field2 = actions.GetField("dashboardExternalEvent", BindingFlags.Static | BindingFlags.NonPublic);
								object obj = field?.GetValue(null);
								object obj2 = field2?.GetValue(null);
								MethodInfo methodInfo = obj?.GetType().GetMethod("Queue", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
								MethodInfo methodInfo2 = obj2?.GetType().GetMethod("Raise", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
								if (obj != null && obj2 != null && methodInfo != null && methodInfo2 != null)
								{
									methodInfo.Invoke(obj, new object[1] { action });
									methodInfo2.Invoke(obj2, null);
								}
							}
							else
							{
								bar.Tag = action;
								if (bar.Modal)
								{
									bar.DialogResult = DialogResult.OK;
								}
								bar.Close();
							}
						}
					};
				}
				tableLayoutPanel.Controls.Add(value, num3, 0);
			}
		}
		finally
		{
			tableLayoutPanel.ResumeLayout(performLayout: true);
		}
	}

	public static void StyleQuickBarToolTip(ToolTip tips)
	{
		if (tips == null)
		{
			return;
		}
		tips.IsBalloon = false;
		tips.OwnerDraw = true;
		tips.InitialDelay = 220;
		tips.ReshowDelay = 80;
		tips.AutoPopDelay = 3600;
		tips.ShowAlways = true;
		Font font = new Font("Segoe UI", 7.5f, FontStyle.Regular);
		tips.Popup += (object s, PopupEventArgs e) =>
		{
			Size size = TextRenderer.MeasureText(tips.GetToolTip(e.AssociatedControl), font, new Size(300, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
			e.ToolTipSize = new Size(Math.Min(320, Math.Max(140, size.Width + 14)), Math.Min(84, size.Height + 10));
		};
		tips.Draw += (object s, DrawToolTipEventArgs e) =>
		{
			using (SolidBrush brush = new SolidBrush(Color.FromArgb(255, 246, 213)))
			{
				e.Graphics.FillRectangle(brush, e.Bounds);
			}
			using (Pen pen = new Pen(Color.FromArgb(214, 171, 61)))
			{
				e.Graphics.DrawRectangle(pen, e.Bounds.X, e.Bounds.Y, e.Bounds.Width - 1, e.Bounds.Height - 1);
			}
			Rectangle bounds = e.Bounds;
			bounds.Inflate(-7, -5);
			TextRenderer.DrawText(e.Graphics, e.ToolTipText, font, bounds, Color.FromArgb(78, 85, 92), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
		};
		tips.Disposed += (object s, EventArgs e) =>
		{
			font.Dispose();
		};
	}

	private static string QuickBarToolDescription(int index)
	{
		string[] array = new string[20]
		{
			"Find overlapping model elements and review potential coordination clashes.", "Review project content and remove items you no longer need.", "Scan unused items, audit views and warnings, then clean selected content.", "Place and manage MEP and structural openings in the model.", "Create a focused 3D view for selected rooms or spaces.", "Browse trusted Revit family libraries or load families from your BIMlify Library folder.", "Reposition elevation markers on selected levels in your project model.", "Generate a model or drafting tile fill pattern from dimensions and a short description.", "Read the active plan view range and inspect its vertical planes in a 3D schematic.", "Group, sequence, and renumber project sheets using your company naming convention.",
			"Browse and apply view templates.", "Choose categories, then select or temporarily isolate matching elements.", "Enter one or more element IDs to select those elements in your model.", "Review model quality, coordination, and delivery requirements.", "Export project deliverables with consistent naming and preflight checks.", "Compare model snapshots and review changes.", "Map source parameters to target parameters.", "Create and review locally saved BIM tasks.", "Review Revit links and reload selected models.", "Group element counts and material quantities, then export the report."
		};
		return array[Math.Max(0, Math.Min(index, array.Length - 1))];
	}

	private static string CreateStandaloneQuickBarIcon(int index)
	{
		try
		{
			if (typeof(BimQualitySuite).GetMethod("CreateStandaloneIcon", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[1] { index }) is Bitmap bitmap)
			{
				string text = Path.Combine(Path.GetTempPath(), "BIMlifyQuickBarIcons");
				Directory.CreateDirectory(text);
				string text2 = Path.Combine(text, "tool-" + index.ToString(CultureInfo.InvariantCulture) + ".png");
				using (bitmap)
				{
					bitmap.Save(text2, ImageFormat.Png);
				}
				return text2;
			}
		}
		catch
		{
		}
		string directoryName = Path.GetDirectoryName(typeof(DashboardEnhancements).Assembly.Location);
		string[] array = new string[6] { "review.png", "view.png", "category.png", "level.png", "library.png", "pattern.png" };
		return Path.Combine(directoryName, "Icons", array[Math.Max(0, Math.Min(index, array.Length - 1))]);
	}

	public static void PostVisibilityGraphics(UIApplication application, Form origin)
	{
		RevitCommandId val = RevitCommandId.LookupPostableCommandId((PostableCommand)33175);
		if (val == null || !application.CanPostCommand(val))
		{
			throw new InvalidOperationException("Visibility / Graphics is unavailable in the current Revit view.");
		}
		if (origin != null && !origin.IsDisposed)
		{
			VisibilityGraphicsWindowSession.KeepOriginAvailable(application, origin);
		}
		application.PostCommand(val);
	}

	public static bool RequestToolUndo()
	{
		return ToolUndoShortcut.Request();
	}

	internal static void SetToolUndoStatus(string message)
	{
		SetState(message, Muted);
	}

	public static void SetExecutionResult(int result)
	{
		switch (result)
		{
		case 0:
		{
			string pendingTool = _pendingTool;
			_pendingTool = "";
			SetState(string.IsNullOrEmpty(pendingTool) ? "Ready" : (pendingTool + " opened."), Green);
			break;
		}
		case 1:
			_pendingTool = "";
			SetState("Ready", Muted);
			break;
		default:
			_pendingTool = "";
			SetState("Could not complete. See Revit's message for details.", Red);
			break;
		}
	}

	internal static void InstallGridEditEscape()
	{
		if (!_gridEditEscapeInstalled)
		{
			Application.AddMessageFilter(new GridEditEscapeFilter());
			_gridEditEscapeInstalled = true;
		}
	}

	internal static bool IsCancellingGridEdit(DataGridView grid)
	{
		return _cancellingGrid == grid;
	}

	internal static void AttachGridEditEscape(DataGridView grid)
	{
		InstallGridEditEscape();
		grid.EditingControlShowing += (object sender, DataGridViewEditingControlShowingEventArgs args) =>
		{
			args.Control.PreviewKeyDown -= Preview;
			args.Control.KeyDown -= Cancel;
			args.Control.PreviewKeyDown += Preview;
			args.Control.KeyDown += Cancel;
		};
		void Cancel(object sender, KeyEventArgs args)
		{
			if (args.KeyCode == Keys.Escape && grid.IsCurrentCellInEditMode)
			{
				bool handled = (args.SuppressKeyPress = true);
				args.Handled = handled;
				CancelGridEdit(grid);
			}
		}
		void Preview(object sender, PreviewKeyDownEventArgs args)
		{
			if (args.KeyCode == Keys.Escape && grid.IsCurrentCellInEditMode)
			{
				args.IsInputKey = true;
			}
		}
	}

	private static void CancelGridEdit(DataGridView grid)
	{
		DataGridView cancellingGrid = _cancellingGrid;
		DataGridViewCell currentCell = grid.CurrentCell;
		DataGridViewEditMode editMode = grid.EditMode;
		_cancellingGrid = grid;
		try
		{
			grid.EditMode = DataGridViewEditMode.EditProgrammatically;
			grid.CancelEdit();
			if (grid.IsCurrentCellInEditMode)
			{
				grid.CurrentCell = null;
				grid.CurrentCell = currentCell;
			}
		}
		finally
		{
			grid.EditMode = editMode;
			_cancellingGrid = cancellingGrid;
		}
	}

	private static void AddKeyboardAccess(Form form)
	{
		int num = 0;
		foreach (Panel tile in Descendants(form).OfType<Panel>().Where(IsToolTile))
		{
			Label label = tile.Controls.OfType<Label>().FirstOrDefault();
			if (label == null)
			{
				continue;
			}
			tile.TabStop = true;
			tile.TabIndex = num++;
			tile.AccessibleRole = AccessibleRole.PushButton;
			tile.AccessibleName = label.Text.Replace(Environment.NewLine, " ").Trim();
			foreach (Control control3 in tile.Controls)
			{
				control3.TabStop = false;
			}
			string toolName = tile.AccessibleName;
			EventHandler value = (object s, EventArgs e) =>
			{
				SetOpening(toolName);
			};
			tile.Click += value;
			foreach (Control control4 in tile.Controls)
			{
				control4.Click += value;
			}
			tile.KeyDown += (object s, KeyEventArgs e) =>
			{
				if (e.KeyCode == Keys.Return || e.KeyCode == Keys.Space)
				{
					RaiseClick?.Invoke(tile, new object[1] { EventArgs.Empty });
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
			};
			tile.GotFocus += (object s, EventArgs e) =>
			{
				tile.Invalidate();
			};
			tile.LostFocus += (object s, EventArgs e) =>
			{
				tile.Invalidate();
			};
			tile.Paint += (object s, PaintEventArgs e) =>
			{
				if (!tile.Focused)
				{
					return;
				}
				Rectangle clientRectangle = tile.ClientRectangle;
				clientRectangle.Inflate(-2, -4);
				using Pen pen = new Pen(Color.FromArgb(214, 171, 61), 1f);
				pen.DashStyle = DashStyle.Dot;
				e.Graphics.DrawRectangle(pen, clientRectangle);
			};
		}
	}

	private static bool IsToolTile(Panel panel)
	{
		if (!(panel.Parent is FlowLayoutPanel))
		{
			return false;
		}
		return panel.Controls.OfType<PictureBox>().Any() && panel.Controls.OfType<Label>().Any((Label x) => !string.IsNullOrWhiteSpace(x.Text));
	}

	private static void RestoreDashboardIdentity(Form form)
	{
		AuthSession saved = _activeSession ?? LoadAuthSession();
		if (saved == null)
		{
			return;
		}
		if (!string.IsNullOrWhiteSpace(saved.DisplayName) && !string.Equals(saved.DisplayName, "Architect", StringComparison.OrdinalIgnoreCase))
		{
			SetGreetingName(saved.DisplayName);
		}
		Task.Run(() => RefreshAuthSession(saved)).ContinueWith((Task<AuthSession> task) =>
		{
			AuthSession session = (task.IsFaulted ? null : task.Result);
			if (session == null || string.IsNullOrWhiteSpace(session.DisplayName) || session.DisplayName == "Architect" || form.IsDisposed || !form.IsHandleCreated)
			{
				return;
			}
			try
			{
				form.BeginInvoke((Action)(() =>
				{
					if (!form.IsDisposed)
					{
						SetGreetingName(session.DisplayName);
					}
				}));
			}
			catch
			{
			}
		});
	}

	private static void UpdateProjectText(Label label)
	{
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		string text = "Current project";
		int num = 0;
		try
		{
			UIApplication application = _application;
			object obj;
			if (application == null)
			{
				obj = null;
			}
			else
			{
				UIDocument activeUIDocument = application.ActiveUIDocument;
				obj = ((activeUIDocument != null) ? activeUIDocument.Document : null);
			}
			Document val = (Document)obj;
			if (val != null)
			{
				string pathName = val.PathName;
				text = ((!string.IsNullOrWhiteSpace(pathName)) ? Path.GetFileName(pathName) : val.Title);
				num = new FilteredElementCollector(val).OfClass(typeof(RevitLinkInstance)).GetElementCount();
			}
		}
		catch
		{
		}
		label.Text = text + "  ·  " + num + ((num == 1) ? " link" : " links");
		label.AccessibleName = "Project status: " + label.Text;
	}

	private static void SetState(string text, Color color)
	{
		Label status = _status;
		if (status == null || status.IsDisposed)
		{
			return;
		}
		if (status.InvokeRequired)
		{
			try
			{
				status.BeginInvoke((Action)(() =>
				{
					SetState(text, color);
				}));
				return;
			}
			catch
			{
				return;
			}
		}
		status.Text = text;
		status.ForeColor = color;
		_statusChanged = DateTime.UtcNow;
	}

	private static void SetOpening(string tool)
	{
		_pendingTool = tool ?? "Tool";
		_statusChanged = DateTime.UtcNow;
		SetState("Opening " + _pendingTool + "…", Gold);
	}

	private static Panel FindFooter(Control root)
	{
		return Descendants(root).OfType<Panel>().FirstOrDefault((Panel p) => p.Dock == DockStyle.Bottom && p.Controls.OfType<Label>().Any((Label x) => x.Text.StartsWith("©", StringComparison.Ordinal)));
	}

	internal static IEnumerable<Control> Descendants(Control root)
	{
		foreach (Control child in root.Controls)
		{
			yield return child;
			foreach (Control item in Descendants(child))
			{
				yield return item;
			}
		}
	}
}
