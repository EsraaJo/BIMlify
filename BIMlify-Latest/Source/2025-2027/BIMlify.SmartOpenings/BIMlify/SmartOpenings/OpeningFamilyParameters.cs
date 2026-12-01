using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.Creation;
using Autodesk.Revit.DB;

namespace BIMlify.SmartOpenings;

internal static class OpeningFamilyParameters
{
	private static FamilyParameter Length(Document doc, string name, double value)
	{
		FamilyParameter val = doc.FamilyManager.AddParameter(name, GroupTypeId.Geometry, SpecTypeId.Length, true);
		doc.FamilyManager.Set(val, value);
		return val;
	}

	private static void Linear(Document doc, View view, Reference first, Reference second, XYZ start, XYZ end, FamilyParameter label)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Expected Obj, but got Unknown
		ReferenceArray val = new ReferenceArray();
		val.Append(first);
		val.Append(second);
		doc.FamilyCreate.NewLinearDimension(view, Line.CreateBound(start, end), val).FamilyLabel = label;
	}

	internal static void Bind(Document doc, Extrusion extrusion, bool circle, bool square, double width, double height, double depth)
	{
		//IL_002a: Unknown result type (might be due to invalid IL or missing references)
		//IL_06d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_0355: Unknown result type (might be due to invalid IL or missing references)
		//IL_0385: Unknown result type (might be due to invalid IL or missing references)
		//IL_0391: Expected Obj, but got Unknown
		//IL_0391: Expected Obj, but got Unknown
		//IL_03da: Unknown result type (might be due to invalid IL or missing references)
		//IL_040a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0416: Expected Obj, but got Unknown
		//IL_0416: Expected Obj, but got Unknown
		//IL_0438: Unknown result type (might be due to invalid IL or missing references)
		//IL_0458: Unknown result type (might be due to invalid IL or missing references)
		//IL_0468: Expected Obj, but got Unknown
		//IL_0468: Expected Obj, but got Unknown
		//IL_048b: Unknown result type (might be due to invalid IL or missing references)
		//IL_04ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_04bb: Expected Obj, but got Unknown
		//IL_04bb: Expected Obj, but got Unknown
		//IL_0560: Unknown result type (might be due to invalid IL or missing references)
		//IL_058e: Unknown result type (might be due to invalid IL or missing references)
		//IL_059a: Expected Obj, but got Unknown
		//IL_059a: Expected Obj, but got Unknown
		//IL_05de: Unknown result type (might be due to invalid IL or missing references)
		//IL_060c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0618: Expected Obj, but got Unknown
		//IL_0618: Expected Obj, but got Unknown
		//IL_0887: Unknown result type (might be due to invalid IL or missing references)
		//IL_0878: Unknown result type (might be due to invalid IL or missing references)
		FamilyManager familyManager = doc.FamilyManager;
		if (familyManager.CurrentType == null)
		{
			familyManager.NewType("Opening");
		}
		ViewPlan val = ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewPlan))).Cast<ViewPlan>().FirstOrDefault((ViewPlan v) => !((View)v).IsTemplate && Math.Abs(((View)v).ViewDirection.DotProduct(XYZ.BasisZ)) > 0.999);
		if (val == null)
		{
			throw new InvalidOperationException("The opening template has no plan view for parametric constraints.");
		}
		FamilyParameter val2 = Length(doc, "Opening Depth", depth);
		FamilyParameter val3 = Length(doc, "Opening Start", (0.0 - depth) / 2.0);
		FamilyParameter val4 = Length(doc, "Opening End", depth / 2.0);
		familyManager.SetFormula(val3, "-Opening Depth / 2");
		familyManager.SetFormula(val4, "Opening Depth / 2");
		familyManager.AssociateElementParameterToFamilyParameter(((Element)extrusion).get_Parameter((BuiltInParameter)(-1001800)), val3);
		familyManager.AssociateElementParameterToFamilyParameter(((Element)extrusion).get_Parameter((BuiltInParameter)(-1001801)), val4);
		doc.Regenerate();
		List<Curve> source = ((IEnumerable)extrusion.Sketch.Profile).Cast<CurveArray>().SelectMany((CurveArray array) => ((IEnumerable)array).Cast<Curve>()).ToList();
		FamilyParameter val5 = null;
		FamilyParameter val6 = null;
		FamilyParameter val7;
		if (circle)
		{
			val7 = Length(doc, "Opening Diameter", Math.Max(width, height));
			FamilyParameter val8 = Length(doc, "Opening Radius", Math.Max(width, height) / 2.0);
			familyManager.SetFormula(val8, "Opening Diameter / 2");
			Arc val9 = source.Cast<Arc>().First();
			doc.FamilyCreate.NewRadialDimension((View)(object)val, ((Curve)val9).Reference, ((Curve)val9).Evaluate(0.5, true)).FamilyLabel = val8;
		}
		else
		{
			val5 = Length(doc, "Opening Width", width);
			val6 = Length(doc, "Opening Height", height);
			val7 = val5;
			if (square)
			{
				val7 = Length(doc, "Opening Side", width);
				familyManager.SetFormula(val5, "Opening Side");
				familyManager.SetFormula(val6, "Opening Side");
			}
			List<Line> source2 = source.Cast<Line>().ToList();
			List<Line> list = (from line in source2
				where Math.Abs(line.Direction.DotProduct(XYZ.BasisY)) > 0.999
				orderby ((Curve)line).Evaluate(0.5, true).X
				select line).ToList();
			List<Line> list2 = (from line in source2
				where Math.Abs(line.Direction.DotProduct(XYZ.BasisX)) > 0.999
				orderby ((Curve)line).Evaluate(0.5, true).Y
				select line).ToList();
			if (list.Count != 2 || list2.Count != 2)
			{
				throw new InvalidOperationException("Opening profile cannot be constrained.");
			}
			Linear(doc, (View)(object)val, ((Curve)list[0]).Reference, ((Curve)list[1]).Reference, new XYZ((0.0 - width) / 2.0, height / 2.0 + 1.0, 0.0), new XYZ(width / 2.0, height / 2.0 + 1.0, 0.0), val5);
			Linear(doc, (View)(object)val, ((Curve)list2[0]).Reference, ((Curve)list2[1]).Reference, new XYZ(width / 2.0 + 1.0, (0.0 - height) / 2.0, 0.0), new XYZ(width / 2.0 + 1.0, height / 2.0, 0.0), val6);
			ReferencePlane val10 = ((ItemFactoryBase)doc.FamilyCreate).NewReferencePlane(new XYZ(0.0, -2.0, 0.0), new XYZ(0.0, 2.0, 0.0), XYZ.BasisZ, (View)(object)val);
			ReferencePlane val11 = ((ItemFactoryBase)doc.FamilyCreate).NewReferencePlane(new XYZ(-2.0, 0.0, 0.0), new XYZ(2.0, 0.0, 0.0), XYZ.BasisZ, (View)(object)val);
			((Element)val10).Pinned = true;
			((Element)val11).Pinned = true;
			FamilyParameter val12 = Length(doc, "Opening Half Width", width / 2.0);
			familyManager.SetFormula(val12, "Opening Width / 2");
			FamilyParameter val13 = Length(doc, "Opening Half Height", height / 2.0);
			familyManager.SetFormula(val13, "Opening Height / 2");
			Linear(doc, (View)(object)val, ((Curve)list[0]).Reference, val10.GetReference(), new XYZ((0.0 - width) / 2.0, (0.0 - height) / 2.0 - 1.0, 0.0), new XYZ(0.0, (0.0 - height) / 2.0 - 1.0, 0.0), val12);
			Linear(doc, (View)(object)val, ((Curve)list2[0]).Reference, val11.GetReference(), new XYZ((0.0 - width) / 2.0 - 1.0, (0.0 - height) / 2.0, 0.0), new XYZ((0.0 - width) / 2.0 - 1.0, 0.0, 0.0), val13);
		}
		double original = familyManager.CurrentType.AsDouble(val7).Value;
		familyManager.Set(val7, original * 1.1);
		doc.Regenerate();
		List<Curve> list3 = ((IEnumerable)extrusion.Sketch.Profile).Cast<CurveArray>().SelectMany((CurveArray array) => ((IEnumerable)array).Cast<Curve>()).ToList();
		double num = (circle ? (((Arc)list3[0]).Radius * 2.0) : ((Curve)(from Line line in list3
			where Math.Abs(line.Direction.DotProduct(XYZ.BasisX)) > 0.999
			select line).First()).Length);
		if (Math.Abs(num - original * 1.1) > 1E-05)
		{
			throw new InvalidOperationException("Opening parameter did not change the void geometry.");
		}
		if (circle && list3.Cast<Arc>().Any((Arc arc) => Math.Abs(arc.Radius * 2.0 - original * 1.1) > 1E-05 || arc.Center.GetLength() > 1E-05))
		{
			throw new InvalidOperationException("Both halves of the circular void must resize together about the opening centre.");
		}
		if (square)
		{
			double length = ((Curve)list3.Cast<Line>().First((Line line) => Math.Abs(line.Direction.DotProduct(XYZ.BasisY)) > 0.999)).Length;
			if (Math.Abs(length - original * 1.1) > 1E-05)
			{
				throw new InvalidOperationException("Square opening sides did not remain equal.");
			}
		}
		XYZ val14 = (circle ? ((Arc)list3[0]).Center : new XYZ((list3.Min((Curve curve) => Math.Min(curve.GetEndPoint(0).X, curve.GetEndPoint(1).X)) + list3.Max((Curve curve) => Math.Max(curve.GetEndPoint(0).X, curve.GetEndPoint(1).X))) / 2.0, (list3.Min((Curve curve) => Math.Min(curve.GetEndPoint(0).Y, curve.GetEndPoint(1).Y)) + list3.Max((Curve curve) => Math.Max(curve.GetEndPoint(0).Y, curve.GetEndPoint(1).Y))) / 2.0, 0.0));
		if (val14.GetLength() > 1E-05)
		{
			throw new InvalidOperationException("Changing opening size moved its center; the family was rejected.");
		}
		familyManager.Set(val7, original);
		doc.Regenerate();
		if (!circle && !square)
		{
			double value = familyManager.CurrentType.AsDouble(val6).Value;
			familyManager.Set(val6, value * 1.1);
			doc.Regenerate();
			double length2 = ((Curve)((IEnumerable)extrusion.Sketch.Profile).Cast<CurveArray>().SelectMany((CurveArray array) => ((IEnumerable)array).Cast<Curve>()).Cast<Line>()
				.First((Line line) => Math.Abs(line.Direction.DotProduct(XYZ.BasisY)) > 0.999)).Length;
			if (Math.Abs(length2 - value * 1.1) > 1E-05)
			{
				throw new InvalidOperationException("Opening height is not linked to geometry.");
			}
			familyManager.Set(val6, value);
			doc.Regenerate();
		}
	}

	internal static void SetInstance(FamilyInstance instance, OpeningCandidate item)
	{
		if (item.Circle)
		{
			Set("Opening Diameter", Math.Max(item.Width, item.Height));
		}
		else if (((ElementType)instance.Symbol).FamilyName.StartsWith("BIMlify_Cut_V3_Square_", StringComparison.Ordinal))
		{
			Set("Opening Side", Math.Max(item.Width, item.Height));
		}
		else
		{
			Set("Opening Width", item.Width);
			Set("Opening Height", item.Height);
		}
		Set("Opening Depth", item.CutDepth);
		void Set(string name, double value)
		{
			//IL_001a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0020: Invalid comparison between Unknown and I4
			Parameter val = ((Element)instance).LookupParameter(name);
			if (val == null || ((APIObject)val).IsReadOnly || (int)val.StorageType != 2)
			{
				throw new InvalidOperationException(name + " is not editable on this opening instance.");
			}
			if (Math.Abs(val.AsDouble() - value) > 1E-08 && !val.Set(value))
			{
				throw new InvalidOperationException("Revit rejected " + name + ".");
			}
		}
	}

	internal static void ReadInstance(FamilyInstance instance, OpeningCandidate item)
	{
		if (instance != null && ((ElementType)instance.Symbol).FamilyName.StartsWith("BIMlify_Cut_V3_", StringComparison.Ordinal))
		{
			item.PropertiesEditable = true;
			item.Circle = ((ElementType)instance.Symbol).FamilyName.StartsWith("BIMlify_Cut_V3_Round_", StringComparison.Ordinal);
			item.Width = Value(item.Circle ? "Opening Diameter" : "Opening Width", item.Width);
			item.Height = (item.Circle ? item.Width : Value("Opening Height", item.Height));
			item.CutDepth = Value("Opening Depth", item.CutDepth);
		}
		double Value(string name, double fallback)
		{
			//IL_001a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0020: Invalid comparison between Unknown and I4
			Parameter val = ((Element)instance).LookupParameter(name);
			return (val != null && val.HasValue && (int)val.StorageType == 2 && val.AsDouble() > 0.0) ? val.AsDouble() : fallback;
		}
	}

	internal static void Orient(Document doc, FamilyInstance instance, OpeningCandidate item)
	{
		XYZ val = item.CutDirection.Normalize();
		Transform transform = ((Instance)instance).GetTransform();
		double num = Math.Max(-1.0, Math.Min(1.0, transform.BasisZ.DotProduct(val)));
		if (num < 0.9999999999)
		{
			XYZ val2 = transform.BasisZ.CrossProduct(val);
			if (val2.GetLength() < 1E-08)
			{
				val2 = transform.BasisX;
			}
			ElementTransformUtils.RotateElement(doc, ((Element)instance).Id, Line.CreateBound(item.Center, item.Center + val2.Normalize()), Math.Acos(num));
			doc.Regenerate();
		}
		transform = ((Instance)instance).GetTransform();
		if (item.Circle)
		{
			if (!transform.BasisZ.IsAlmostEqualTo(val))
			{
				throw new InvalidOperationException("The circular opening could not align with its host crossing.");
			}
			return;
		}
		XYZ val3 = (item.ProfileX - val * item.ProfileX.DotProduct(val)).Normalize();
		double num2 = Math.Atan2(val.DotProduct(transform.BasisX.CrossProduct(val3)), transform.BasisX.DotProduct(val3));
		if (Math.Abs(num2) > 1E-09)
		{
			ElementTransformUtils.RotateElement(doc, ((Element)instance).Id, Line.CreateBound(item.Center, item.Center + val), num2);
			doc.Regenerate();
		}
		transform = ((Instance)instance).GetTransform();
		if (transform.BasisZ.IsAlmostEqualTo(val) && transform.BasisX.IsAlmostEqualTo(val3))
		{
			return;
		}
		throw new InvalidOperationException("The parametric opening could not align with its host crossing.");
	}
}
