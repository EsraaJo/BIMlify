using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal static class StartupDiagnostics
{
	private static readonly object FileGate = new object();

	private static readonly string LogPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Logs", "startup.log");

	private static bool _monitorStarted;

	private static int _sequence;

	internal static void StartUiResponsivenessMonitor()
	{
		if (_monitorStarted)
		{
			return;
		}
		_monitorStarted = true;
		System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer
		{
			Interval = 100
		};
		Stopwatch clock = Stopwatch.StartNew();
		long previousTick = clock.ElapsedMilliseconds;
		int ticks = 0;
		timer.Tick += (object sender, EventArgs args) =>
		{
			long elapsedMilliseconds = clock.ElapsedMilliseconds;
			long num = elapsedMilliseconds - previousTick;
			previousTick = elapsedMilliseconds;
			ticks++;
			if (num >= 250)
			{
				Write("ui-stall", num + "ms");
			}
			if (ticks >= 80)
			{
				timer.Stop();
				timer.Dispose();
				_monitorStarted = false;
				Write("startup-monitor-ended", "");
			}
		};
		Write("startup-monitor-started", "");
		timer.Start();
	}

	internal static void RecordSplash(string phase, long durationMilliseconds = -1L)
	{
		string detail = ((durationMilliseconds < 0) ? phase : (phase + ";duration=" + durationMilliseconds + "ms"));
		Write("welcome-splash", detail);
	}

	internal static void RecordSplashError(Exception exception)
	{
		Write("welcome-splash-error", (exception == null) ? "unknown" : exception.GetType().FullName);
	}

	private static void Write(string eventName, string detail)
	{
		int num = Interlocked.Increment(ref _sequence);
		string line = DateTime.UtcNow.ToString("o") + "\t" + num + "\t" + eventName + "\t" + detail + Environment.NewLine;
		ThreadPool.QueueUserWorkItem((object _) =>
		{
			try
			{
				string directoryName = Path.GetDirectoryName(LogPath);
				if (!Directory.Exists(directoryName))
				{
					Directory.CreateDirectory(directoryName);
				}
				lock (FileGate)
				{
					File.AppendAllText(LogPath, line);
				}
			}
			catch
			{
			}
		});
	}
}
