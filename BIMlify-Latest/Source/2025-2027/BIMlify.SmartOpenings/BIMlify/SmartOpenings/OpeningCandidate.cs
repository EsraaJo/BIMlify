using System;
using Autodesk.Revit.DB;

namespace BIMlify.SmartOpenings;

internal sealed class OpeningCandidate
{
	internal ElementId HostId;

	internal XYZ Center;

	internal XYZ Axis;

	internal double Width;

	internal double Height;

	internal bool Circle;

	internal bool Wall;

	internal string PreviewTab;

	internal ElementId CreatedOpeningId;

	internal string CreatedOpeningUniqueId;

	internal string Summary;

	internal XYZ CutDirection;

	internal XYZ ProfileX;

	internal double CutDepth;

	internal string ServiceKey;

	internal bool SupportedProfile = true;

	internal string CreatedUtc;

	internal bool NewThisSession;

	internal bool PropertiesEditable;

	internal bool RequiresEditableProperties;

	internal string SaveNote;

	internal string SaveError;

	internal string PendingShape;

	internal double? PendingWidth;

	internal double? PendingHeight;

	internal bool HasEdits => PendingShape != null || PendingWidth.HasValue || PendingHeight.HasValue;

	internal string ShapeName
	{
		get
		{
			string result;
			if (Circle)
			{
				result = "Circular";
			}
			else
			{
				result = ((Math.Abs(Width - Height) <= 0.00032808398950131233) ? "Square" : "Rectangular");
			}
			return result;
		}
	}

	internal void RevertEdits()
	{
		PendingShape = null;
		PendingWidth = (PendingHeight = null);
		SaveError = null;
		RequiresEditableProperties = false;
	}

	internal OpeningCandidate EditedCopy()
	{
		OpeningCandidate openingCandidate = (OpeningCandidate)MemberwiseClone();
		openingCandidate.Width = PendingWidth ?? Width;
		openingCandidate.Height = PendingHeight ?? Height;
		string text = PendingShape ?? ShapeName;
		openingCandidate.Circle = text == "Circular";
		if (openingCandidate.Circle && !Circle && !PendingWidth.HasValue && !PendingHeight.HasValue)
		{
			openingCandidate.Width = (openingCandidate.Height = Math.Sqrt(openingCandidate.Width * openingCandidate.Width + openingCandidate.Height * openingCandidate.Height));
		}
		else if (text == "Square" || openingCandidate.Circle)
		{
			openingCandidate.Width = (openingCandidate.Height = PendingWidth ?? PendingHeight ?? Math.Max(openingCandidate.Width, openingCandidate.Height));
		}
		openingCandidate.PendingShape = null;
		openingCandidate.PendingWidth = (openingCandidate.PendingHeight = null);
		return openingCandidate;
	}

	internal void AcceptEdit(OpeningCandidate edit, ElementId id, string uniqueId)
	{
		Width = edit.Width;
		Height = edit.Height;
		Circle = edit.Circle;
		Center = edit.Center;
		PropertiesEditable = edit.PropertiesEditable;
		SaveNote = edit.SaveNote;
		Summary = edit.Summary;
		CutDirection = edit.CutDirection;
		ProfileX = edit.ProfileX;
		CutDepth = edit.CutDepth;
		bool flag = CreatedOpeningId == (ElementId)null;
		CreatedOpeningId = id;
		CreatedOpeningUniqueId = uniqueId;
		CreatedUtc = edit.CreatedUtc;
		NewThisSession |= flag;
		PendingShape = null;
		PendingWidth = (PendingHeight = null);
		SaveError = null;
		RequiresEditableProperties = false;
		Summary = (string.IsNullOrEmpty(Summary) ? ("Host #" + HostId.Value) : Summary.Split(new string[1] { " · " }, StringSplitOptions.None)[0]) + " · " + ShapeName + " · " + Math.Round(Width * 304.8) + " × " + Math.Round(Height * 304.8) + " mm";
	}
}
