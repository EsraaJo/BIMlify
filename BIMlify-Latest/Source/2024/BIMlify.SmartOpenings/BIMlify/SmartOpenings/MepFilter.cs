using Autodesk.Revit.DB;
using Autodesk.Revit.UI.Selection;

namespace BIMlify.SmartOpenings;

internal sealed class MepFilter : ISelectionFilter
{
	public bool AllowElement(Element e)
	{
		//IL_004d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Invalid comparison between Unknown and I4
		if (e == null || e.Category == null)
		{
			return false;
		}
		long value = e.Category.Id.Value;
		return ServiceCategories.Mep.Contains(value) || ((e is FamilyInstance || e is DirectShape) && (int)e.Category.CategoryType == 1 && value != -2000023 && value != -2000014);
	}

	public bool AllowReference(Reference r, XYZ p)
	{
		return false;
	}
}
