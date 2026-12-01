using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.Revit.Creation;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.Mechanical;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.DB.Structure;

namespace BIMlify.SmartOpenings;

internal static class OpeningCutGeometry
{
	private static readonly ConditionalWeakTable<Document, Dictionary<string, FamilySymbol>> SymbolCache = new ConditionalWeakTable<Document, Dictionary<string, FamilySymbol>>();

	internal static IEnumerable<Solid> Solids(Element element)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected Obj, but got Unknown
		GeometryElement geometry = element.get_Geometry(new Options
		{
			DetailLevel = (ViewDetailLevel)3
		});
		return Solids(geometry);
	}

	private static IEnumerable<Solid> Solids(GeometryElement geometry)
	{
		if ((GeometryObject)(object)geometry == (GeometryObject)null)
		{
			yield break;
		}
		foreach (GeometryObject item in geometry)
		{
			Solid solid = (Solid)(object)((item is Solid) ? item : null);
			if (solid != null && solid.Volume > 1E-09)
			{
				yield return solid;
				continue;
			}
			GeometryInstance instance = (GeometryInstance)(object)((item is GeometryInstance) ? item : null);
			if (instance == null)
			{
				continue;
			}
			foreach (Solid item2 in Solids(instance.GetInstanceGeometry()))
			{
				yield return item2;
			}
		}
	}

	internal static Connector Profile(Element service)
	{
		Element obj = ((service is MEPCurve) ? service : null);
		object obj2 = ((obj != null) ? ((MEPCurve)obj).ConnectorManager : null);
		if (obj2 == null)
		{
			Element obj3 = ((service is FamilyInstance) ? service : null);
			if (obj3 == null)
			{
				obj2 = null;
			}
			else
			{
				MEPModel mEPModel = ((FamilyInstance)obj3).MEPModel;
				obj2 = ((mEPModel != null) ? mEPModel.ConnectorManager : null);
			}
			if (obj2 == null)
			{
				Element obj4 = ((service is FabricationPart) ? service : null);
				obj2 = ((obj4 != null) ? ((FabricationPart)obj4).ConnectorManager : null);
			}
		}
		ConnectorManager val = (ConnectorManager)obj2;
		return (val != null) ? ((IEnumerable)val.Connectors).Cast<Connector>().FirstOrDefault((Connector connector) =>
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Invalid comparison between Unknown and I4
			return (int)connector.ConnectorType == 1;
		}) : null;
	}

	private static double Diameter(Element service)
	{
		//IL_001b: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Invalid comparison between Unknown and I4
		BuiltInParameter[] diameterParameters = { (BuiltInParameter)(-1140238), BuiltInParameter.INVALID, (BuiltInParameter)(-1140225) };
		foreach (BuiltInParameter val in diameterParameters)
		{
			Parameter val2 = service.get_Parameter(val);
			if (val2 != null && (int)val2.StorageType == 2 && val2.AsDouble() > 0.0)
			{
				return val2.AsDouble();
			}
		}
		return 0.0;
	}

	internal static bool Round(Element service)
	{
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Invalid comparison between Unknown and I4
		if (!(service is Pipe) && !(service is Conduit))
		{
			Connector val = Profile(service);
			if ((val == null || (int)val.Shape != 0) && !(Diameter(service) > 0.0))
			{
				Category category = service.Category;
				long num = ((category != null) ? category.Id.Value : 0);
				if (num != -2001330 && num != -2001320 && num != -2000100)
				{
					return false;
				}
				List<Face> source = Solids(service).SelectMany((Solid solid) => ((IEnumerable)solid.Faces).Cast<Face>()).ToList();
				List<CylindricalFace> list = source.OfType<CylindricalFace>().ToList();
				return list.Count > 0 && list.Sum((CylindricalFace face) => ((Face)face).Area) > source.Sum((Face face) => face.Area) * 0.5;
			}
		}
		return true;
	}

	internal static void PositionManual(Element host, OpeningCandidate item)
	{
		//IL_00cf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d6: Expected Obj, but got Unknown
		//IL_0332: Unknown result type (might be due to invalid IL or missing references)
		//IL_033c: Expected Obj, but got Unknown
		//IL_02ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c4: Expected Obj, but got Unknown
		Wall val = (Wall)(object)((host is Wall) ? host : null);
		item.CutDirection = ((val != null) ? val.Orientation.Normalize() : XYZ.BasisZ);
		item.ProfileX = ((host is Wall) ? item.Axis : XYZ.BasisX);
		BoundingBoxXYZ val2 = host.get_BoundingBox(null);
		if (val2 == null)
		{
			throw new InvalidOperationException("The selected host has no usable model bounds.");
		}
		double num = (val2.Max - val2.Min).GetLength() + 1.0;
		Line val3 = Line.CreateBound(item.Center - item.CutDirection * num, item.Center + item.CutDirection * num);
		Curve val4 = null;
		foreach (Solid item2 in Solids(host))
		{
			SolidCurveIntersectionOptions val5 = new SolidCurveIntersectionOptions();
			try
			{
				SolidCurveIntersection val6 = item2.IntersectWithCurve((Curve)(object)val3, val5);
				try
				{
					for (int i = 0; i < val6.SegmentCount; i++)
					{
						Curve curveSegment = val6.GetCurveSegment(i);
						if ((GeometryObject)(object)val4 == (GeometryObject)null || curveSegment.Evaluate(0.5, true).DistanceTo(item.Center) < val4.Evaluate(0.5, true).DistanceTo(item.Center))
						{
							val4 = curveSegment;
						}
					}
				}
				finally
				{
					((IDisposable)val6)?.Dispose();
				}
			}
			finally
			{
				((IDisposable)val5)?.Dispose();
			}
		}
		if ((GeometryObject)(object)val4 != (GeometryObject)null)
		{
			item.Center = val4.Evaluate(0.5, true);
			item.CutDepth = val4.Length + 0.2;
			return;
		}
		if (!WorldBounds(val2, out var min, out var max) || !WithinBounds(item.Center, min, max, 0.1))
		{
			throw new InvalidOperationException("The picked point is outside the host bounds. Pick the host face again.");
		}
		Wall val7 = (Wall)(object)((host is Wall) ? host : null);
		if (val7 != null)
		{
			Location location = ((Element)val7).Location;
			Location obj = ((location is LocationCurve) ? location : null);
			Curve val8 = ((obj != null) ? ((LocationCurve)obj).Curve : null);
			object obj2;
			if (val8 == null)
			{
				obj2 = null;
			}
			else
			{
				IntersectionResult val9 = val8.Project(item.Center);
				obj2 = ((val9 != null) ? val9.XYZPoint : null);
			}
			XYZ val10 = (XYZ)obj2;
			if (val10 == null || Math.Abs(val10.Z - item.Center.Z) > 0.1)
			{
				throw new InvalidOperationException("The picked point could not be placed on the wall. Pick its face again.");
			}
			item.Center = new XYZ(val10.X, val10.Y, item.Center.Z);
			double val11 = Math.Max(val7.Width, ExtentAlong(val2, item.CutDirection)) + 0.2;
			item.CutDepth = Math.Max(val11, 0.25);
		}
		else
		{
			item.Center = new XYZ(item.Center.X, item.Center.Y, (min.Z + max.Z) * 0.5);
			item.CutDirection = XYZ.BasisZ;
			item.CutDepth = Math.Max(max.Z - min.Z + 0.2, 0.25);
		}
	}

	internal static OpeningCandidate ForService(Element host, Element service, double clearance, bool circular, Transform transform, double searchExtension = 0.0)
	{
		//IL_018c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0193: Expected Obj, but got Unknown
		//IL_0367: Unknown result type (might be due to invalid IL or missing references)
		transform = transform ?? Transform.Identity;
		Location location = service.Location;
		Location obj = ((location is LocationCurve) ? location : null);
		object obj2;
		if (obj == null)
		{
			obj2 = null;
		}
		else
		{
			Curve curve = ((LocationCurve)obj).Curve;
			obj2 = ((curve != null) ? curve.CreateTransformed(transform) : null);
		}
		Curve val = (Curve)obj2;
		Connector val2 = Profile(service);
		if (!(val is Line))
		{
			return ForSolidService(host, service, clearance, circular, transform);
		}
		XYZ val3 = (val.GetEndPoint(1) - val.GetEndPoint(0)).Normalize();
		if (searchExtension > 0.0)
		{
			val = (Curve)(object)Line.CreateBound(val.GetEndPoint(0) - val3 * searchExtension, val.GetEndPoint(1) + val3 * searchExtension);
		}
		if (val2 == null && Diameter(service) <= 0.0)
		{
			return ForSolidService(host, service, clearance, circular, transform);
		}
		BoundingBoxXYZ val4 = host.get_BoundingBox(null);
		if (val4 == null)
		{
			return null;
		}
		double num = (val4.Max - val4.Min).GetLength() + 1.0;
		Line val5 = Line.CreateBound(val.GetEndPoint(0) - val3 * num, val.GetEndPoint(1) + val3 * num);
		double first = double.PositiveInfinity;
		double last = double.NegativeInfinity;
		Curve val6 = null;
		foreach (Solid item in Solids(host))
		{
			SolidCurveIntersectionOptions val7 = new SolidCurveIntersectionOptions();
			try
			{
				SolidCurveIntersection val8 = item.IntersectWithCurve((Curve)(object)val5, val7);
				try
				{
					for (int i = 0; i < val8.SegmentCount; i++)
					{
						Curve curveSegment = val8.GetCurveSegment(i);
						double val9 = (curveSegment.GetEndPoint(0) - val.GetEndPoint(0)).DotProduct(val3);
						double val10 = (curveSegment.GetEndPoint(1) - val.GetEndPoint(0)).DotProduct(val3);
						if (!(Math.Min(val9, val10) > val.Length) && !(Math.Max(val9, val10) < 0.0))
						{
							if ((GeometryObject)(object)val6 == (GeometryObject)null || curveSegment.Length > val6.Length)
							{
								val6 = curveSegment;
							}
							XYZ[] array = new XYZ[2]
							{
								curveSegment.GetEndPoint(0),
								curveSegment.GetEndPoint(1)
							};
							foreach (XYZ val11 in array)
							{
								double val12 = (val11 - val.GetEndPoint(0)).DotProduct(val3);
								first = Math.Min(first, val12);
								last = Math.Max(last, val12);
							}
						}
					}
				}
				finally
				{
					((IDisposable)val8)?.Dispose();
				}
			}
			finally
			{
				((IDisposable)val7)?.Dispose();
			}
		}
		if (((GeometryObject)(object)val6 == (GeometryObject)null || val6.Length < 1E-05) && !TryClipToBounds(val, val4, val3, out first, out last))
		{
			return null;
		}
		XYZ val13 = val3;
		bool flag = Round(service);
		double num2 = (flag ? Math.Max(Diameter(service), (val2 != null && (int)val2.Shape == 0) ? (val2.Radius * 2.0) : 0.0) : val2.Width);
		double num3 = (flag ? num2 : val2.Height);
		Parameter val14 = service.get_Parameter((BuiltInParameter)(-1140238));
		if (flag && val14 != null && val14.AsDouble() > num2)
		{
			num2 = (num3 = val14.AsDouble());
		}
		if (service is Pipe || service is Duct)
		{
			foreach (ElementId insulationId in InsulationLiningBase.GetInsulationIds(service.Document, service.Id))
			{
				Element element = service.Document.GetElement(insulationId);
				InsulationLiningBase val15 = (InsulationLiningBase)(object)((element is InsulationLiningBase) ? element : null);
				if (val15 != null)
				{
					num2 += val15.Thickness * 2.0;
					num3 += val15.Thickness * 2.0;
				}
			}
		}
		if (circular)
		{
			num2 = (num3 = (flag ? num2 : Math.Sqrt(num2 * num2 + num3 * num3)));
		}
		OpeningCandidate openingCandidate = new OpeningCandidate();
		openingCandidate.HostId = host.Id;
		openingCandidate.Center = val.GetEndPoint(0) + val13 * ((first + last) / 2.0);
		openingCandidate.CutDirection = val13;
		openingCandidate.ProfileX = ((val2 != null) ? transform.OfVector(val2.CoordinateSystem.BasisX) : ((Math.Abs(val13.Z) < 0.9) ? XYZ.BasisZ.CrossProduct(val13).Normalize() : XYZ.BasisX));
		openingCandidate.Axis = XYZ.BasisX;
		openingCandidate.Wall = host is Wall;
		openingCandidate.Circle = circular;
		openingCandidate.Width = num2 + clearance * 2.0;
		openingCandidate.Height = num3 + clearance * 2.0;
		openingCandidate.CutDepth = last - first + Math.Max(clearance * 2.0, 0.1);
		openingCandidate.ServiceKey = service.UniqueId;
		openingCandidate.Summary = host.Category.Name + " #" + host.Id.Value + " ← " + service.Category.Name + " #" + service.Id.Value + " · " + (circular ? "Circular" : "Rectangular") + " · " + Math.Round((num2 + clearance * 2.0) * 304.8) + " × " + Math.Round((num3 + clearance * 2.0) * 304.8) + " mm";
		return openingCandidate;
	}

	private static OpeningCandidate ForSolidService(Element host, Element service, double clearance, bool circular, Transform transform)
	{
		//IL_0148: Unknown result type (might be due to invalid IL or missing references)
		//IL_014f: Expected Obj, but got Unknown
		if (((object)host.Document).Equals((object)service.Document) && host.Id == service.Id)
		{
			return null;
		}
		Wall val = (Wall)(object)((host is Wall) ? host : null);
		XYZ direction = ((val != null) ? val.Orientation.Normalize() : XYZ.BasisZ);
		XYZ x = ((host is Wall) ? XYZ.BasisZ.CrossProduct(direction).Normalize() : XYZ.BasisX);
		XYZ y = direction.CrossProduct(x).Normalize();
		List<XYZ> list = new List<XYZ>();
		List<Solid> list2 = Solids(host).ToList();
		foreach (Solid item in Solids(service))
		{
			Solid val2 = (transform.IsIdentity ? item : SolidUtils.CreateTransformed(item, transform));
			foreach (Solid item2 in list2)
			{
				Solid val3 = BooleanOperationsUtils.ExecuteBooleanOperation(item2, val2, (BooleanOperationsType)2);
				try
				{
					if (val3.Volume <= 1E-09)
					{
						continue;
					}
					foreach (Face face in val3.Faces)
					{
						Face val4 = face;
						Mesh val5 = val4.Triangulate();
						for (int i = 0; i < val5.NumTriangles; i++)
						{
							MeshTriangle val6 = val5.get_Triangle(i);
							for (int j = 0; j < 3; j++)
							{
								list.Add(val6.get_Vertex(j));
							}
						}
					}
				}
				finally
				{
					((IDisposable)val3)?.Dispose();
				}
			}
		}
		if (list.Count == 0)
		{
			return null;
		}
		double num = list.Min((XYZ point) => point.DotProduct(x));
		double num2 = list.Max((XYZ point) => point.DotProduct(x));
		double num3 = list.Min((XYZ point) => point.DotProduct(y));
		double num4 = list.Max((XYZ point) => point.DotProduct(y));
		double num5 = list.Min((XYZ point) => point.DotProduct(direction));
		double num6 = list.Max((XYZ point) => point.DotProduct(direction));
		double num7 = num2 - num;
		double num8 = num4 - num3;
		if (num7 <= 1E-05 || num8 <= 1E-05 || num6 - num5 <= 1E-05)
		{
			return null;
		}
		if (circular)
		{
			num7 = (num8 = Math.Sqrt(num7 * num7 + num8 * num8));
		}
		OpeningCandidate openingCandidate = new OpeningCandidate();
		openingCandidate.HostId = host.Id;
		openingCandidate.Center = x * ((num + num2) / 2.0) + y * ((num3 + num4) / 2.0) + direction * ((num5 + num6) / 2.0);
		openingCandidate.CutDirection = direction;
		openingCandidate.ProfileX = x;
		openingCandidate.Axis = x;
		openingCandidate.Wall = host is Wall;
		openingCandidate.Circle = circular;
		openingCandidate.Width = num7 + clearance * 2.0;
		openingCandidate.Height = num8 + clearance * 2.0;
		openingCandidate.CutDepth = num6 - num5 + Math.Max(0.1, clearance * 2.0);
		openingCandidate.ServiceKey = service.UniqueId;
		openingCandidate.Summary = host.Category.Name + " #" + host.Id.Value + " ← " + service.Category.Name + " #" + service.Id.Value + " · Verified solid crossing envelope";
		OpeningCandidate openingCandidate2 = openingCandidate;
		PositionManual(host, openingCandidate2);
		return openingCandidate2;
	}

	private static void Frame(OpeningCandidate item, out XYZ normal, out XYZ x, out XYZ y)
	{
		normal = (item.CutDirection ?? XYZ.BasisZ).Normalize();
		XYZ val;
		if (item.ProfileX != null)
		{
			val = item.ProfileX;
		}
		else
		{
			val = ((Math.Abs(normal.DotProduct(XYZ.BasisX)) < 0.9) ? XYZ.BasisX : XYZ.BasisY);
		}
		x = val - normal * val.DotProduct(normal);
		if (x.GetLength() < 1E-08)
		{
			val = ((Math.Abs(normal.Z) < 0.9) ? XYZ.BasisZ : XYZ.BasisX);
			x = val - normal * val.DotProduct(normal);
		}
		x = x.Normalize();
		y = normal.CrossProduct(x).Normalize();
	}

	internal static FamilySymbol Prepare(Document doc, OpeningCandidate item, bool parametric = true)
	{
		//IL_02b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bd: Expected Obj, but got Unknown
		//IL_02c0: Unknown result type (might be due to invalid IL or missing references)
		//IL_0340: Unknown result type (might be due to invalid IL or missing references)
		//IL_0347: Expected Obj, but got Unknown
		//IL_04b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_04bd: Expected Obj, but got Unknown
		//IL_05b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ba: Invalid comparison between Unknown and I4
		//IL_05e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_05e9: Unknown result type (might be due to invalid IL or missing references)
		//IL_05f6: Expected Obj, but got Unknown
		double num = Math.Ceiling(item.Width * 3048.0) / 3048.0;
		double num2 = Math.Ceiling(item.Height * 3048.0) / 3048.0;
		double num3 = Math.Ceiling(item.CutDepth * 3048.0) / 3048.0;
		Frame(item, out var normal, out var x, out var y);
		item.CutDirection = normal;
		item.ProfileX = x;
		item.PropertiesEditable = parametric;
		string text = (parametric ? "BIMlify_Cut_V3_" : "BIMlify_Cut_V2_") + (item.Circle ? "Round_" : ((parametric && item.ShapeName == "Square") ? "Square_" : "Rect_")) + string.Join("_", new double[3] { num, num2, num3 }.Select((double num6) => (num6 * 3048.0).ToString("0", CultureInfo.InvariantCulture))) + "_" + string.Join("_", new double[6] { normal.X, normal.Y, normal.Z, x.X, x.Y, x.Z }.Select((double num6) => Math.Round(num6 * 1000000.0).ToString("0", CultureInfo.InvariantCulture)));
		Dictionary<string, FamilySymbol> value = SymbolCache.GetValue(doc, (Document project) =>
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			return (from FamilySymbol symbol in (IEnumerable)new FilteredElementCollector(project).OfClass(typeof(FamilySymbol))
				where ((ElementType)symbol).FamilyName.StartsWith("BIMlify_Cut_", StringComparison.Ordinal)
				group symbol by ((ElementType)symbol).FamilyName).ToDictionary((IGrouping<string, FamilySymbol> group) => group.Key, (IGrouping<string, FamilySymbol> group) => group.First());
		});
		value.TryGetValue(text, out var value2);
		if (value2 != null && !((Element)value2).IsValidObject)
		{
			value2 = null;
		}
		if (value2 != null)
		{
			return value2;
		}
		string familyTemplatePath = doc.Application.FamilyTemplatePath;
		string text2 = (Directory.Exists(familyTemplatePath) ? Directory.EnumerateFiles(familyTemplatePath, "*.rft", SearchOption.AllDirectories).FirstOrDefault((string path) => string.Equals(Path.GetFileName(path), "Metric Generic Model.rft", StringComparison.OrdinalIgnoreCase) || string.Equals(Path.GetFileName(path), "Generic Model.rft", StringComparison.OrdinalIgnoreCase)) : null);
		if (text2 == null)
		{
			throw new InvalidOperationException("Install the Generic Model family template to create host-cutting openings.");
		}
		string text3 = Path.Combine(Path.GetTempPath(), "BIMlify", "OpeningFamilies", Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(text3);
		string text4 = Path.Combine(text3, text + ".rfa");
		Document val = doc.Application.NewFamilyDocument(text2);
		try
		{
			Transaction val2 = new Transaction(val, "BIMlify opening void");
			try
			{
				val2.Start();
				OpeningFailureHandling.Attach(val2);
				((Element)val.OwnerFamily).get_Parameter((BuiltInParameter)(-1012811)).Set(1);
				Parameter val3 = ((Element)val.OwnerFamily).get_Parameter((BuiltInParameter)(-1012808));
				if (val3 != null)
				{
					val3.Set(0);
				}
				SketchPlane val4 = SketchPlane.Create(val, Plane.CreateByNormalAndOrigin(parametric ? XYZ.BasisZ : normal, XYZ.Zero));
				XYZ val5 = (parametric ? XYZ.BasisX : x);
				XYZ val6 = (parametric ? XYZ.BasisY : y);
				CurveArray val7 = new CurveArray();
				if (item.Circle)
				{
					double num4 = Math.Max(num, num2) * 0.5;
					val7.Append((Curve)(object)Arc.Create(XYZ.Zero, num4, 0.0, Math.PI, val5, val6));
					val7.Append((Curve)(object)Arc.Create(XYZ.Zero, num4, Math.PI, Math.PI * 2.0, val5, val6));
				}
				else
				{
					XYZ[] array = new XYZ[4]
					{
						-val5 * (num / 2.0) - val6 * (num2 / 2.0),
						val5 * (num / 2.0) - val6 * (num2 / 2.0),
						val5 * (num / 2.0) + val6 * (num2 / 2.0),
						-val5 * (num / 2.0) + val6 * (num2 / 2.0)
					};
					for (int num5 = 0; num5 < 4; num5++)
					{
						val7.Append((Curve)(object)Line.CreateBound(array[num5], array[(num5 + 1) % 4]));
					}
				}
				CurveArrArray val8 = new CurveArrArray();
				val8.Append(val7);
				Extrusion val9 = val.FamilyCreate.NewExtrusion(false, val8, val4, num3);
				((Element)val9).get_Parameter((BuiltInParameter)(-1001800)).Set((0.0 - num3) / 2.0);
				((Element)val9).get_Parameter((BuiltInParameter)(-1001801)).Set(num3 / 2.0);
				if (parametric)
				{
					OpeningFamilyParameters.Bind(val, val9, item.Circle, !item.Circle && item.ShapeName == "Square", num, num2, num3);
				}
				string text5 = "BIMlify Opening - " + item.ShapeName;
				if (val.FamilyManager.CurrentType == null)
				{
					val.FamilyManager.NewType(text5);
				}
				else if (val.FamilyManager.CurrentType.Name != text5)
				{
					val.FamilyManager.RenameCurrentType(text5);
				}
				if ((int)val2.Commit() != 3)
				{
					throw new InvalidOperationException("Could not build the cutting family.");
				}
			}
			finally
			{
				((IDisposable)val2)?.Dispose();
			}
			val.SaveAs(text4, new SaveAsOptions
			{
				OverwriteExistingFile = true
			});
			Family val10 = val.LoadFamily(doc);
			if (val10 == null)
			{
				throw new InvalidOperationException("Revit could not load the opening cutting family.");
			}
			Element element = doc.GetElement(val10.GetFamilySymbolIds().First());
			return value[text] = (FamilySymbol)(object)((element is FamilySymbol) ? element : null);
		}
		finally
		{
			val.Close(false);
			foreach (string item2 in Directory.EnumerateFiles(text3))
			{
				File.Delete(item2);
			}
			Directory.Delete(text3);
		}
	}

	internal static void ValidateHost(Document doc, Element host, OpeningCandidate item)
	{
		//IL_0186: Unknown result type (might be due to invalid IL or missing references)
		//IL_018d: Expected Obj, but got Unknown
		if (host == null || !host.IsValidObject || !((object)host.Document).Equals((object)doc) || !new HostFilter().AllowElement(host))
		{
			throw new InvalidOperationException("No valid host in this project. No opening was created.");
		}
		if (!InstanceVoidCutUtils.CanBeCutWithVoid(host))
		{
			throw new InvalidOperationException("The selected host cannot accept an opening cut.");
		}
		if (item.Center == null || item.CutDirection == null || item.CutDirection.GetLength() < 1E-08 || double.IsNaN(item.CutDepth) || double.IsInfinity(item.CutDepth) || item.CutDepth <= 0.0 || double.IsNaN(item.Width) || double.IsInfinity(item.Width) || item.Width <= 0.0 || double.IsNaN(item.Height) || double.IsInfinity(item.Height) || item.Height <= 0.0)
		{
			throw new InvalidOperationException("The opening has no valid host intersection or dimensions.");
		}
		XYZ val = item.CutDirection.Normalize();
		Line val2 = Line.CreateBound(item.Center - val * (item.CutDepth / 2.0), item.Center + val * (item.CutDepth / 2.0));
		foreach (Solid item2 in Solids(host))
		{
			SolidCurveIntersectionOptions val3 = new SolidCurveIntersectionOptions();
			try
			{
				SolidCurveIntersection val4 = item2.IntersectWithCurve((Curve)(object)val2, val3);
				try
				{
					for (int i = 0; i < val4.SegmentCount; i++)
					{
						if (val4.GetCurveSegment(i).Length > 1E-05)
						{
							return;
						}
					}
				}
				finally
				{
					((IDisposable)val4)?.Dispose();
				}
			}
			finally
			{
				((IDisposable)val3)?.Dispose();
			}
		}
		if (ManualBoundsCrossing(host, item))
		{
			return;
		}
		throw new InvalidOperationException("No host material at the proposed opening location. No opening was created; pick the host face again.");
	}

	private static bool WorldBounds(BoundingBoxXYZ box, out XYZ min, out XYZ max)
	{
		//IL_016e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0174: Expected Obj, but got Unknown
		//IL_00c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00cb: Expected Obj, but got Unknown
		//IL_01e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ea: Expected Obj, but got Unknown
		min = (max = null);
		if (box == null)
		{
			return false;
		}
		List<XYZ> list = new List<XYZ>();
		double[] array = new double[2]
		{
			box.Min.X,
			box.Max.X
		};
		foreach (double num in array)
		{
			double[] array2 = new double[2]
			{
				box.Min.Y,
				box.Max.Y
			};
			foreach (double num2 in array2)
			{
				double[] array3 = new double[2]
				{
					box.Min.Z,
					box.Max.Z
				};
				foreach (double num3 in array3)
				{
					list.Add(box.Transform.OfPoint(new XYZ(num, num2, num3)));
				}
			}
		}
		min = new XYZ(list.Min((XYZ point) => point.X), list.Min((XYZ point) => point.Y), list.Min((XYZ point) => point.Z));
		max = new XYZ(list.Max((XYZ point) => point.X), list.Max((XYZ point) => point.Y), list.Max((XYZ point) => point.Z));
		return true;
	}

	private static bool WithinBounds(XYZ point, XYZ min, XYZ max, double tolerance)
	{
		return point.X >= min.X - tolerance && point.X <= max.X + tolerance && point.Y >= min.Y - tolerance && point.Y <= max.Y + tolerance && point.Z >= min.Z - tolerance && point.Z <= max.Z + tolerance;
	}

	private static double ExtentAlong(BoundingBoxXYZ box, XYZ direction)
	{
		//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ae: Expected Obj, but got Unknown
		List<double> list = new List<double>();
		double[] array = new double[2]
		{
			box.Min.X,
			box.Max.X
		};
		foreach (double num in array)
		{
			double[] array2 = new double[2]
			{
				box.Min.Y,
				box.Max.Y
			};
			foreach (double num2 in array2)
			{
				double[] array3 = new double[2]
				{
					box.Min.Z,
					box.Max.Z
				};
				foreach (double num3 in array3)
				{
					list.Add(box.Transform.OfPoint(new XYZ(num, num2, num3)).DotProduct(direction));
				}
			}
		}
		return list.Max() - list.Min();
	}

	private static bool TryClipToBounds(Curve curve, BoundingBoxXYZ box, XYZ direction, out double first, out double last)
	{
		first = (last = 0.0);
		if (!WorldBounds(box, out var min, out var max))
		{
			return false;
		}
		XYZ endPoint = curve.GetEndPoint(0);
		double num = 0.0;
		double num2 = curve.Length;
		double[] array = new double[3] { endPoint.X, endPoint.Y, endPoint.Z };
		double[] array2 = new double[3] { direction.X, direction.Y, direction.Z };
		double[] array3 = new double[3] { min.X, min.Y, min.Z };
		double[] array4 = new double[3] { max.X, max.Y, max.Z };
		for (int i = 0; i < 3; i++)
		{
			if (Math.Abs(array2[i]) < 1E-10)
			{
				if (array[i] < array3[i] || array[i] > array4[i])
				{
					return false;
				}
				continue;
			}
			double num3 = (array3[i] - array[i]) / array2[i];
			double num4 = (array4[i] - array[i]) / array2[i];
			if (num3 > num4)
			{
				double num5 = num3;
				num3 = num4;
				num4 = num5;
			}
			num = Math.Max(num, num3);
			num2 = Math.Min(num2, num4);
			if (num2 - num < 1E-05)
			{
				return false;
			}
		}
		first = num;
		last = num2;
		return true;
	}

	private static bool ManualBoundsCrossing(Element host, OpeningCandidate item)
	{
		if (!WorldBounds(host.get_BoundingBox(null), out var min, out var max))
		{
			return false;
		}
		Wall val = (Wall)(object)((host is Wall) ? host : null);
		if (val != null)
		{
			Location location = ((Element)val).Location;
			Location obj = ((location is LocationCurve) ? location : null);
			Curve val2 = ((obj != null) ? ((LocationCurve)obj).Curve : null);
			object obj2;
			if (val2 == null)
			{
				obj2 = null;
			}
			else
			{
				IntersectionResult val3 = val2.Project(item.Center);
				obj2 = ((val3 != null) ? val3.XYZPoint : null);
			}
			XYZ val4 = (XYZ)obj2;
			return val4 != null && Math.Abs(val4.Z - item.Center.Z) <= 0.1 && val4.DistanceTo(item.Center) <= Math.Max(0.1, val.Width * 0.5 + 0.1) && item.Center.Z >= min.Z - 0.1 && item.Center.Z <= max.Z + 0.1;
		}
		return item.CutDirection != null && Math.Abs(item.CutDirection.Normalize().Z) > 0.9 && item.Center.X >= min.X - 0.1 && item.Center.X <= max.X + 0.1 && item.Center.Y >= min.Y - 0.1 && item.Center.Y <= max.Y + 0.1 && item.Center.Z >= min.Z - 0.1 && item.Center.Z <= max.Z + 0.1 && item.CutDepth > 0.0;
	}

	internal static bool CanChangeInPlace(FamilyInstance instance, FamilySymbol replacement)
	{
		return instance != null && replacement != null && ((ElementType)instance.Symbol).FamilyName.StartsWith("BIMlify_Cut_", StringComparison.Ordinal) && (((Element)instance.Symbol.Family).Id == ((Element)replacement.Family).Id || ((Element)instance).GetValidTypes().Contains(((Element)replacement).Id));
	}

	internal static Element ChangeInPlace(Document doc, Element host, FamilyInstance instance, OpeningCandidate item, FamilySymbol symbol)
	{
		if (InstanceVoidCutUtils.InstanceVoidCutExists(host, (Element)(object)instance))
		{
			InstanceVoidCutUtils.RemoveInstanceVoidCut(doc, host, (Element)(object)instance);
		}
		doc.Regenerate();
		ValidateHost(doc, host, item);
		double num = Solids(host).Sum((Solid solid) => solid.Volume);
		if (!symbol.IsActive)
		{
			symbol.Activate();
		}
		instance.Symbol = symbol;
		if (item.PropertiesEditable)
		{
			OpeningFamilyParameters.SetInstance(instance, item);
			OpeningFamilyParameters.Orient(doc, instance, item);
		}
		doc.Regenerate();
		if (!InstanceVoidCutUtils.InstanceVoidCutExists(host, (Element)(object)instance))
		{
			InstanceVoidCutUtils.AddInstanceVoidCut(doc, host, (Element)(object)instance);
		}
		doc.Regenerate();
		if (!InstanceVoidCutUtils.InstanceVoidCutExists(host, (Element)(object)instance) || num - Solids(host).Sum((Solid solid) => solid.Volume) < 1E-09)
		{
			throw new InvalidOperationException("The new shape did not cut its host. The original shape was kept.");
		}
		return (Element)(object)instance;
	}

	internal static Element Cut(Document doc, Element host, OpeningCandidate item, FamilySymbol symbol)
	{
		ValidateHost(doc, host, item);
		double num = Solids(host).Sum((Solid solid) => solid.Volume);
		if (!InstanceVoidCutUtils.CanBeCutWithVoid(host))
		{
			throw new InvalidOperationException("This host does not support void-family cuts.");
		}
		if (!symbol.IsActive)
		{
			symbol.Activate();
		}
		doc.Regenerate();
		FamilyInstance val = ((ItemFactoryBase)doc.Create).NewFamilyInstance(item.Center, symbol, (StructuralType)0);
		if (item.PropertiesEditable)
		{
			OpeningFamilyParameters.SetInstance(val, item);
			OpeningFamilyParameters.Orient(doc, val, item);
		}
		doc.Regenerate();
		InstanceVoidCutUtils.AddInstanceVoidCut(doc, host, (Element)(object)val);
		doc.Regenerate();
		if (!InstanceVoidCutUtils.InstanceVoidCutExists(host, (Element)(object)val))
		{
			throw new InvalidOperationException("Revit did not confirm the host cut.");
		}
		if (num - Solids(host).Sum((Solid solid) => solid.Volume) < 1E-09)
		{
			throw new InvalidOperationException("The void did not remove host geometry. The opening was rolled back.");
		}
		return (Element)(object)val;
	}
}
