using System;
using System.Collections.Concurrent;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Autodesk.Revit.DB;

namespace BIMlify.CleanerUi;

public static class ReviewGridPerformance
{
	private static readonly Regex WordBoundary = new Regex("(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", RegexOptions.Compiled);

	private static readonly ConcurrentDictionary<string, string> Labels = new ConcurrentDictionary<string, string>(StringComparer.Ordinal);

	public static string FormatViewTypeName(string name)
	{
		if (string.IsNullOrEmpty(name) || name.IndexOf(' ') >= 0)
		{
			return name;
		}
		return Labels.GetOrAdd(name, (string value) =>
		{
			if (string.Equals(value, "ThreeD", StringComparison.OrdinalIgnoreCase) || string.Equals(value, "3D", StringComparison.OrdinalIgnoreCase))
			{
				return "3D View";
			}
			if (string.Equals(value, "FloorPlan", StringComparison.OrdinalIgnoreCase))
			{
				return "Floor Plan";
			}
			if (string.Equals(value, "CeilingPlan", StringComparison.OrdinalIgnoreCase))
			{
				return "Ceiling Plan";
			}
			Type typeFromHandle = typeof(Element);
			return (Enum.IsDefined(typeof(ViewType), value) || typeFromHandle.IsAssignableFrom(typeFromHandle.Assembly.GetType("Autodesk.Revit.DB." + value) ?? typeof(object))) ? WordBoundary.Replace(value, " ") : value;
		});
	}

	public static void RemoveLegacyCounts(Form form)
	{
		foreach (DataGridView item in DashboardEnhancements.Descendants(form).OfType<DataGridView>())
		{
			EventHandlerList eventHandlerList = typeof(Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(item) as EventHandlerList;
			object obj = typeof(DataGridView).GetFields(BindingFlags.Static | BindingFlags.NonPublic).FirstOrDefault((FieldInfo field) => field.Name.IndexOf("CELLVALUECHANGED", StringComparison.OrdinalIgnoreCase) >= 0)?.GetValue(null);
			if (eventHandlerList != null && obj != null && (object)eventHandlerList[obj] != null)
			{
				eventHandlerList.RemoveHandler(obj, eventHandlerList[obj]);
			}
		}
	}

	internal static EventHandler ReadClick(Button button)
	{
		EventHandlerList eventHandlerList = typeof(Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(button) as EventHandlerList;
		object obj = typeof(Control).GetField("EventClick", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) ?? typeof(Control).GetField("s_clickEvent", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
		return (eventHandlerList != null && obj != null) ? (eventHandlerList[obj] as EventHandler) : null;
	}

	internal static void ClearClick(Button button)
	{
		EventHandlerList eventHandlerList = typeof(Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(button) as EventHandlerList;
		object obj = typeof(Control).GetField("EventClick", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) ?? typeof(Control).GetField("s_clickEvent", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null);
		if (eventHandlerList != null && obj != null && (object)eventHandlerList[obj] != null)
		{
			eventHandlerList.RemoveHandler(obj, eventHandlerList[obj]);
		}
	}
}
