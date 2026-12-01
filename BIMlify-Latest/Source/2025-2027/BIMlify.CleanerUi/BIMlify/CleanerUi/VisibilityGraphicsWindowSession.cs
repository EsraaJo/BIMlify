using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Autodesk.Revit.UI;

namespace BIMlify.CleanerUi;

internal static class VisibilityGraphicsWindowSession
{
	private delegate bool EnumWindowsProc(IntPtr window, IntPtr state);

	private const int ShowWindowNormal = 9;

	[DllImport("user32.dll")]
	private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr state);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowText(IntPtr window, StringBuilder text, int maxCount);

	[DllImport("user32.dll")]
	private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(IntPtr window);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(IntPtr window, int command);

	[DllImport("user32.dll")]
	private static extern bool BringWindowToTop(IntPtr window);

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(IntPtr window);

	internal static void KeepOriginAvailable(UIApplication application, Form origin)
	{
		if (application == null || origin == null || origin.IsDisposed)
		{
			return;
		}
		FormWindowState windowState = origin.WindowState;
		if (origin.InvokeRequired)
		{
			try
			{
				origin.BeginInvoke((Action)(() =>
				{
					KeepOriginAvailable(application, origin);
				}));
				return;
			}
			catch (InvalidOperationException)
			{
				return;
			}
		}
		if (!origin.Visible)
		{
			origin.Show();
		}
		if (origin.WindowState == FormWindowState.Minimized)
		{
			origin.WindowState = ((windowState != FormWindowState.Minimized) ? windowState : FormWindowState.Normal);
		}
		WatchDialogAndRestoreFocus(origin);
	}

	private static async Task WatchDialogAndRestoreFocus(Form origin)
	{
		bool foundDialog = false;
		Stopwatch timer = Stopwatch.StartNew();
		while (timer.ElapsedMilliseconds < 120000 && !origin.IsDisposed && origin.IsHandleCreated)
		{
			bool open = HasVisibilityGraphicsWindow();
			foundDialog |= open;
			if (foundDialog && !open)
			{
				try
				{
					origin.BeginInvoke((Action)(() =>
					{
						if (!origin.IsDisposed)
						{
							if (!origin.Visible)
							{
								origin.Show();
							}
							if (origin.WindowState == FormWindowState.Minimized)
							{
								origin.WindowState = FormWindowState.Normal;
							}
							IntPtr handle = origin.Handle;
							ShowWindow(handle, 9);
							BringWindowToTop(handle);
							origin.Activate();
							SetForegroundWindow(handle);
						}
					}));
					break;
				}
				catch (InvalidOperationException)
				{
					break;
				}
			}
			await Task.Delay(200).ConfigureAwait(continueOnCapturedContext: false);
		}
	}

	private static bool HasVisibilityGraphicsWindow()
	{
		try
		{
			uint processId = (uint)Process.GetCurrentProcess().Id;
			bool found = false;
			EnumWindows((IntPtr window, IntPtr state) =>
			{
				if (!IsWindowVisible(window))
				{
					return true;
				}
				GetWindowThreadProcessId(window, out var processId2);
				if (processId2 != processId)
				{
					return true;
				}
				StringBuilder stringBuilder = new StringBuilder(256);
				GetWindowText(window, stringBuilder, stringBuilder.Capacity);
				string text = stringBuilder.ToString();
				if (text.IndexOf("Visibility", StringComparison.OrdinalIgnoreCase) >= 0 && text.IndexOf("Graphics", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					found = true;
					return false;
				}
				return true;
			}, IntPtr.Zero);
			return found;
		}
		catch (InvalidOperationException)
		{
		}
		catch (Win32Exception)
		{
		}
		return false;
	}
}
