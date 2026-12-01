using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace BIMlify.SmartOpenings;

internal static class ServiceCategories
{
	internal static readonly HashSet<long> Mep = new HashSet<long>(Get(structural: false).Select((BuiltInCategory category) =>
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0002: Expected I8, but got Unknown
		return (long)category;
	}));

	internal static List<BuiltInCategory> Get(bool structural)
	{
		//IL_0118: Unknown result type (might be due to invalid IL or missing references)
		//IL_012e: Unknown result type (might be due to invalid IL or missing references)
		string[] array = ((!structural) ? new string[19]
		{
			"OST_PipeCurves", "OST_DuctCurves", "OST_Conduit", "OST_CableTray", "OST_FlexPipeCurves", "OST_FlexDuctCurves", "OST_PipeFitting", "OST_DuctFitting", "OST_ConduitFitting", "OST_CableTrayFitting",
			"OST_PipeAccessory", "OST_DuctAccessory", "OST_MechanicalEquipment", "OST_PlumbingFixtures", "OST_Sprinklers", "OST_DuctTerminal", "OST_FabricationPipework", "OST_FabricationDuctwork", "OST_FabricationContainment"
		} : new string[7] { "OST_StructuralFraming", "OST_StructuralColumns", "OST_Columns", "OST_StructuralFoundation", "OST_StructConnections", "OST_Rebar", "OST_Coupler" });
		List<BuiltInCategory> list = new List<BuiltInCategory>();
		string[] array2 = array;
		foreach (string value in array2)
		{
			if (Enum.TryParse<BuiltInCategory>(value, out BuiltInCategory result) && Enum.IsDefined(typeof(BuiltInCategory), result))
			{
				list.Add(result);
			}
		}
		return list;
	}
}
