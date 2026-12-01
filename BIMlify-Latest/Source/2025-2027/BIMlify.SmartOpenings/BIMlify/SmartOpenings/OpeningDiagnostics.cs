using System;
using System.IO;
using Autodesk.Revit.DB;

namespace BIMlify.SmartOpenings;

internal static class OpeningDiagnostics
{
	internal static void Record(OpeningCandidate item, string stage, Exception error)
	{
		try
		{
			string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Logs");
			Directory.CreateDirectory(text);
			string path = Path.Combine(text, "SmartOpenings-errors.log");
			string[] array = new string[12]
			{
				DateTime.UtcNow.ToString("o"),
				" | ",
				stage,
				" | Opening=",
				null,
				null,
				null,
				null,
				null,
				null,
				null,
				null
			};
			ElementId createdOpeningId = item.CreatedOpeningId;
			array[4] = ((createdOpeningId != null) ? new long?(createdOpeningId.Value) : ((long?)null)).ToString();
			array[5] = " | Host=";
			ElementId hostId = item.HostId;
			array[6] = ((hostId != null) ? new long?(hostId.Value) : ((long?)null)).ToString();
			array[7] = " | requested=";
			array[8] = item.PendingShape;
			array[9] = Environment.NewLine;
			array[10] = error?.ToString();
			array[11] = Environment.NewLine;
			File.AppendAllText(path, string.Concat(array));
		}
		catch
		{
		}
	}
}
