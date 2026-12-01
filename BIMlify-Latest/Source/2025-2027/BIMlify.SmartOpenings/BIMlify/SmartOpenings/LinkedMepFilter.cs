using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace BIMlify.SmartOpenings;

internal sealed class LinkedMepFilter : ISelectionFilter
{
	private readonly Document hostDocument;

	private readonly long linkInstanceId;

	private readonly MepFilter mepFilter = new MepFilter();

	internal LinkedMepFilter(Document document, long linkId)
	{
		hostDocument = document;
		linkInstanceId = linkId;
	}

	public bool AllowElement(Element element)
	{
		RevitLinkInstance val = (RevitLinkInstance)(object)((element is RevitLinkInstance) ? element : null);
		if (val == null || (linkInstanceId > 0 && ((Element)val).Id.Value != linkInstanceId))
		{
			return false;
		}
		try
		{
			return val.GetLinkDocument() != null;
		}
		catch
		{
			return false;
		}
	}

	public bool AllowReference(Reference reference, XYZ point)
	{
		try
		{
			if (reference == null)
			{
				return false;
			}
			Element element = hostDocument.GetElement(reference.ElementId);
			RevitLinkInstance val = (RevitLinkInstance)(object)((element is RevitLinkInstance) ? element : null);
			if (val == null || (linkInstanceId > 0 && ((Element)val).Id.Value != linkInstanceId))
			{
				return false;
			}
			Document linkDocument = val.GetLinkDocument();
			Element e = ((linkDocument != null) ? linkDocument.GetElement(reference.LinkedElementId) : null);
			return mepFilter.AllowElement(e);
		}
		catch
		{
			return false;
		}
	}
}
