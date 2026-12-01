using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;

namespace BIMlify.CleanerUi;

internal static class RevitLinksVisibilityTab
{
	internal static Task<bool> SelectWhenOpened(IntPtr revitWindow)
	{
		return Task.Run(() => SelectTab(revitWindow));
	}

	private static bool SelectTab(IntPtr revitWindow)
	{
		using Process process = Process.GetCurrentProcess();
		PropertyCondition condition = new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id);
		AndCondition condition2 = new AndCondition(new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.TabItem), new PropertyCondition(AutomationElement.NameProperty, "Revit Links"));
		Stopwatch stopwatch = Stopwatch.StartNew();
		while (stopwatch.ElapsedMilliseconds < 3500)
		{
			try
			{
				foreach (AutomationElement item in AutomationElement.RootElement.FindAll(TreeScope.Children, condition))
				{
					if (item.Current.NativeWindowHandle != revitWindow.ToInt64() && item.Current.Name.StartsWith("Visibility/Graphic", StringComparison.OrdinalIgnoreCase))
					{
						AutomationElement automationElement2 = item.FindFirst(TreeScope.Descendants, condition2);
						if (!(automationElement2 == null) && automationElement2.Current.IsEnabled && automationElement2.TryGetCurrentPattern(SelectionItemPattern.Pattern, out var patternObject))
						{
							((SelectionItemPattern)patternObject).Select();
							return true;
						}
					}
				}
			}
			catch (ElementNotAvailableException)
			{
			}
			catch (InvalidOperationException)
			{
			}
			catch (COMException)
			{
			}
			Thread.Sleep(150);
		}
		return false;
	}
}
