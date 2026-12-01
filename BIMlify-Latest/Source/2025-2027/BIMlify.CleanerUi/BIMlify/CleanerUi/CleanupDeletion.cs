using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace BIMlify.CleanerUi;

internal static class CleanupDeletion
{
	internal static ICollection<ElementId> DeleteOne(Document doc, ElementId id, bool unusedFamily)
	{
		//IL_0064: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Expected Obj, but got Unknown
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c7: Invalid comparison between Unknown and I4
		//IL_00ae: Unknown result type (might be due to invalid IL or missing references)
		Element element = doc.GetElement(id);
		if (element == null)
		{
			throw new InvalidOperationException("The item no longer exists.");
		}
		HashSet<ElementId> allowed = new HashSet<ElementId> { id };
		if (unusedFamily)
		{
			Family val = (Family)(object)((element is Family) ? element : null);
			if (val != null)
			{
				allowed.UnionWith(val.GetFamilySymbolIds());
			}
		}
		Transaction val2 = new Transaction(doc, "BIMlify — delete checked item");
		try
		{
			val2.Start();
			CleanupFailureHandling.Attach(val2);
			ICollection<ElementId> collection = doc.Delete(id);
			if (!collection.Contains(id) || collection.Any((ElementId other) => !allowed.Contains(other)))
			{
				val2.RollBack();
				throw new InvalidOperationException("Deleting this item would remove other model elements.");
			}
			if ((int)val2.Commit() != 3)
			{
				throw new InvalidOperationException("Revit could not commit the deletion.");
			}
			return collection;
		}
		finally
		{
			((IDisposable)val2)?.Dispose();
		}
	}
}
