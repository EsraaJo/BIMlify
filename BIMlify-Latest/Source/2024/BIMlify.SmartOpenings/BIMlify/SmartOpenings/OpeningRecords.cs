using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Xml.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;

namespace BIMlify.SmartOpenings;

internal static class OpeningRecords
{
	private sealed class FaceHole
	{
		internal XYZ Center;

		internal XYZ Normal;

		internal XYZ X;

		internal double Width;

		internal double Height;

		internal bool Circle;
	}

	private static readonly Guid Id = new Guid("13477350-95BB-4B19-8D39-520184334C12");

	private static double Dimension(FamilyInstance instance, params string[] names)
	{
		//IL_007d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0083: Invalid comparison between Unknown and I4
		foreach (string name in names)
		{
			Parameter val = ((Element)instance).LookupParameter(name) ?? ((Element)instance.Symbol).LookupParameter(name);
			if (val == null)
			{
				val = ((IEnumerable)((Element)instance).Parameters).Cast<Parameter>().Concat(((IEnumerable)((Element)instance.Symbol).Parameters).Cast<Parameter>()).FirstOrDefault((Parameter value) =>
				{
					Definition definition = value.Definition;
					return string.Equals((definition != null) ? definition.Name : null, name, StringComparison.OrdinalIgnoreCase);
				});
			}
			if (val != null && (int)val.StorageType == 2 && val.AsDouble() > 0.0)
			{
				return val.AsDouble();
			}
		}
		return 0.0;
	}

	private static void AddCustomOpenings(Document doc, List<OpeningCandidate> result)
	{
		//IL_002e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_0059: Expected Obj, but got Unknown
		//IL_04d4: Unknown result type (might be due to invalid IL or missing references)
		HashSet<ElementId> hashSet = new HashSet<ElementId>(result.Select((OpeningCandidate item) => item.CreatedOpeningId));
		foreach (FamilyInstance item in new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)))
		{
			FamilyInstance val = item;
			if (hashSet.Contains(((Element)val).Id))
			{
				continue;
			}
			string text = (((ElementType)val.Symbol).FamilyName + " " + ((Element)val).Name).ToLowerInvariant();
			bool flag = new string[13]
			{
				"opening", "penetration", "sleeve", "cutout", "cut-out", "reservation", "recess", "provision", "durchbruch", "aussparung",
				"void", "فتحة", "فتحات"
			}.Any(text.Contains);
			Category category = ((Element)val).Category;
			long num = ((category != null) ? category.Id.Value : 0);
			if (num == -2000023 || num == -2000014)
			{
				continue;
			}
			List<ElementId> list = new List<ElementId>();
			try
			{
				if (InstanceVoidCutUtils.IsVoidInstanceCuttingElement((Element)(object)val))
				{
					list.AddRange(InstanceVoidCutUtils.GetElementsBeingCut((Element)(object)val));
				}
			}
			catch
			{
			}
			if (flag && val.Host != null && new HostFilter().AllowElement(val.Host))
			{
				list.Add(val.Host.Id);
			}
			if (list.Count == 0)
			{
				if (flag)
				{
					result.Add(new OpeningCandidate
					{
						CreatedOpeningId = ((Element)val).Id,
						CreatedOpeningUniqueId = ((Element)val).UniqueId,
						HostId = ElementId.InvalidElementId,
						SupportedProfile = false,
						Summary = "Opening family without a readable host/profile: " + ((ElementType)val.Symbol).FamilyName
					});
				}
				continue;
			}
			foreach (ElementId item2 in list.Distinct())
			{
				Element element = doc.GetElement(item2);
				if (element == null || !new HostFilter().AllowElement(element))
				{
					continue;
				}
				double num2 = Dimension(val, "Opening Diameter", "Opening_Diameter", "Diameter", "Diameter (mm)", "D", "Ø");
				double num3 = Dimension(val, "Opening Width", "Opening_Width", "Width", "Width (mm)", "b", "B");
				double num4 = Dimension(val, "Opening Height", "Opening_Height", "Height", "Height (mm)", "h", "H");
				bool flag2 = num2 > 0.0 && !text.Contains("rectang") && (num3 <= 0.0 || num4 <= 0.0 || text.Contains("round") || text.Contains("circular") || text.Contains("circle") || (Math.Abs(num3 - num2) < 1E-05 && Math.Abs(num4 - num2) < 1E-05));
				BoundingBoxXYZ val2 = ((Element)val).get_BoundingBox(null);
				Location location = ((Element)val).Location;
				Location obj2 = ((location is LocationPoint) ? location : null);
				XYZ val3 = ((obj2 != null) ? ((LocationPoint)obj2).Point : null) ?? ((val2 == null) ? null : ((val2.Min + val2.Max) * 0.5));
				if (val3 != null)
				{
					if (flag2)
					{
						num3 = (num4 = num2);
					}
					OpeningCandidate openingCandidate = new OpeningCandidate
					{
						HostId = element.Id,
						CreatedOpeningId = ((Element)val).Id,
						CreatedOpeningUniqueId = ((Element)val).UniqueId,
						Center = val3,
						Width = num3,
						Height = num4,
						Circle = flag2,
						Wall = (element is Wall)
					};
					Wall val4 = (Wall)(object)((element is Wall) ? element : null);
					openingCandidate.CutDirection = ((val4 != null) ? val4.Orientation : ((Instance)val).GetTransform().BasisZ);
					openingCandidate.ProfileX = ((element is Wall) ? XYZ.BasisZ.CrossProduct(((Wall)element).Orientation).Normalize() : ((Instance)val).GetTransform().BasisX);
					openingCandidate.PreviewTab = "Linked";
					openingCandidate.SupportedProfile = num3 > 0.0 && num4 > 0.0;
					openingCandidate.Summary = "Linked opening family: " + ((ElementType)val.Symbol).FamilyName + " · " + ((Element)val).Name;
					result.Add(openingCandidate);
				}
			}
		}
	}

	private static void AddGeometricOpenings(Document doc, List<OpeningCandidate> result)
	{
		//IL_0009: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0046: Expected Obj, but got Unknown
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Expected Obj, but got Unknown
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_0127: Unknown result type (might be due to invalid IL or missing references)
		//IL_0131: Expected Obj, but got Unknown
		Dictionary<long, List<BoundingBoxXYZ>> dictionary = new Dictionary<long, List<BoundingBoxXYZ>>();
		foreach (FamilyInstance item in new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).WherePasses((ElementFilter)new ElementMulticategoryFilter((ICollection<BuiltInCategory>)new List<BuiltInCategory>
		{
			(BuiltInCategory)(-2000023),
			(BuiltInCategory)(-2000014)
		})))
		{
			FamilyInstance val = item;
			if (val.Host == null)
			{
				continue;
			}
			BoundingBoxXYZ val2 = ((Element)val).get_BoundingBox(null);
			if (val2 != null)
			{
				if (!dictionary.TryGetValue(val.Host.Id.Value, out var value))
				{
					value = (dictionary[val.Host.Id.Value] = new List<BoundingBoxXYZ>());
				}
				value.Add(val2);
			}
		}
		List<BuiltInCategory> list2 = new List<BuiltInCategory>
		{
			(BuiltInCategory)(-2000011),
			(BuiltInCategory)(-2000032),
			(BuiltInCategory)(-2000035),
			(BuiltInCategory)(-2000038)
		};
		foreach (Element host in new FilteredElementCollector(doc).WherePasses((ElementFilter)new ElementMulticategoryFilter((ICollection<BuiltInCategory>)list2)).WhereElementIsNotElementType())
		{
			List<FaceHole> list3 = new List<FaceHole>();
			try
			{
				foreach (Solid item2 in OpeningCutGeometry.Solids(host))
				{
					foreach (PlanarFace item3 in ((IEnumerable)item2.Faces).Cast<Face>().OfType<PlanarFace>())
					{
						PlanarFace face = item3;
						Element val3 = host;
						Wall val4 = (Wall)(object)((val3 is Wall) ? val3 : null);
						XYZ val5 = ((val4 != null) ? val4.Orientation : XYZ.BasisZ);
						if (Math.Abs(face.FaceNormal.DotProduct(val5)) < 0.9)
						{
							continue;
						}
						List<CurveLoop> list4 = ((Face)face).GetEdgesAsCurveLoops().ToList();
						if (list4.Count < 2)
						{
							continue;
						}
						CurveLoop outer = list4.OrderByDescending(Area).First();
						foreach (CurveLoop item4 in list4.Where((CurveLoop loop) => loop != outer))
						{
							List<Curve> list5 = ((IEnumerable<Curve>)item4).ToList();
							FaceHole faceHole = null;
							if (list5.Count > 0 && list5.All((Curve curve) => curve is Arc))
							{
								List<Arc> list6 = list5.Cast<Arc>().ToList();
								Arc arc = list6[0];
								if (list6.All((Arc val6) => Math.Abs(val6.Radius - arc.Radius) < 1E-05 && val6.Center.DistanceTo(arc.Center) < 1E-05) && Math.Abs(list6.Sum((Arc val6) => ((Curve)val6).Length) - Math.PI * 2.0 * arc.Radius) < 0.0001)
								{
									faceHole = new FaceHole
									{
										Center = arc.Center,
										Normal = face.FaceNormal,
										X = arc.XDirection,
										Width = arc.Radius * 2.0,
										Height = arc.Radius * 2.0,
										Circle = true
									};
								}
							}
							else if (list5.Count == 4 && list5.All((Curve curve) => curve is Line))
							{
								List<Line> list7 = list5.Cast<Line>().ToList();
								if (Math.Abs(list7[0].Direction.DotProduct(list7[1].Direction)) < 1E-05 && Math.Abs(((Curve)list7[0]).Length - ((Curve)list7[2]).Length) < 1E-05 && Math.Abs(((Curve)list7[1]).Length - ((Curve)list7[3]).Length) < 1E-05)
								{
									faceHole = new FaceHole
									{
										Center = list5.Select((Curve curve) => curve.GetEndPoint(0)).Aggregate(XYZ.Zero, (XYZ sum, XYZ point) => sum + point) / 4.0,
										Normal = face.FaceNormal,
										X = list7[0].Direction,
										Width = ((Curve)list7[0]).Length,
										Height = ((Curve)list7[1]).Length
									};
								}
							}
							if (faceHole != null && faceHole.Width > 1E-05 && faceHole.Height > 1E-05)
							{
								list3.Add(faceHole);
							}
						}
						double Area(CurveLoop loop)
						{
							List<XYZ> list8 = ((IEnumerable<Curve>)loop).SelectMany((Curve curve) => curve.Tessellate()).ToList();
							double num = 0.0;
							for (int num2 = 0; num2 < list8.Count; num2++)
							{
								XYZ val6 = list8[num2];
								XYZ val7 = list8[(num2 + 1) % list8.Count];
								num += val6.DotProduct(face.XVector) * val7.DotProduct(face.YVector) - val7.DotProduct(face.XVector) * val6.DotProduct(face.YVector);
							}
							return Math.Abs(num);
						}
					}
				}
				HashSet<FaceHole> used = new HashSet<FaceHole>();
				foreach (FaceHole first in list3)
				{
					if (used.Contains(first))
					{
						continue;
					}
					FaceHole faceHole2 = list3.FirstOrDefault((FaceHole other) => other != first && !used.Contains(other) && other.Circle == first.Circle && other.Normal.DotProduct(first.Normal) < -0.99 && ((Math.Abs(other.Width - first.Width) < 0.003 && Math.Abs(other.Height - first.Height) < 0.003) || (!first.Circle && Math.Abs(other.Width - first.Height) < 0.003 && Math.Abs(other.Height - first.Width) < 0.003)) && (other.Center - first.Center).CrossProduct(first.Normal).GetLength() < 0.003);
					if (faceHole2 == null)
					{
						continue;
					}
					used.Add(first);
					used.Add(faceHole2);
					XYZ center = (first.Center + faceHole2.Center) * 0.5;
					if ((!dictionary.TryGetValue(host.Id.Value, out var value2) || !value2.Any((BoundingBoxXYZ box) => center.X >= box.Min.X - 0.01 && center.X <= box.Max.X + 0.01 && center.Y >= box.Min.Y - 0.01 && center.Y <= box.Max.Y + 0.01 && center.Z >= box.Min.Z - 0.01 && center.Z <= box.Max.Z + 0.01)) && !result.Any((OpeningCandidate item) => item.HostId == host.Id && item.Center != null && item.Center.DistanceTo(center) < 0.03 && Math.Abs(item.Width - first.Width) < 0.01 && Math.Abs(item.Height - first.Height) < 0.01))
					{
						string serviceKey = "GEOOPENING:" + host.UniqueId + ":" + string.Join("_", new double[5] { center.X, center.Y, center.Z, first.Width, first.Height }.Select((double num) => Math.Round(num * 3048.0).ToString(CultureInfo.InvariantCulture)));
						result.Add(new OpeningCandidate
						{
							HostId = host.Id,
							CreatedOpeningId = host.Id,
							CreatedOpeningUniqueId = host.UniqueId,
							ServiceKey = serviceKey,
							Center = center,
							Width = first.Width,
							Height = first.Height,
							Circle = first.Circle,
							Wall = (host is Wall),
							CutDirection = first.Normal,
							ProfileX = first.X,
							CutDepth = first.Center.DistanceTo(faceHole2.Center),
							PreviewTab = "Linked",
							Summary = "Verified through-hole in linked host #" + host.Id.Value
						});
					}
				}
			}
			catch
			{
			}
		}
	}

	private static Schema GetSchema()
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Expected Obj, but got Unknown
		Schema val = Schema.Lookup(Id);
		if (val != null)
		{
			return val;
		}
		SchemaBuilder val2 = new SchemaBuilder(Id);
		val2.SetSchemaName("BIMlifyOpeningRecord");
		val2.SetReadAccessLevel((AccessLevel)1);
		val2.SetWriteAccessLevel((AccessLevel)1);
		val2.AddSimpleField("Record", typeof(string));
		return val2.Finish();
	}

	internal static bool IsManaged(Element element)
	{
		Schema val = Schema.Lookup(Id);
		int result;
		if (val == null || !element.GetEntity(val).IsValid())
		{
			FamilyInstance val2 = (FamilyInstance)(object)((element is FamilyInstance) ? element : null);
			result = ((val2 != null && ((ElementType)val2.Symbol).FamilyName.StartsWith("BIMlify_Cut_", StringComparison.Ordinal)) ? 1 : 0);
		}
		else
		{
			result = 1;
		}
		return (byte)result != 0;
	}

	internal static void Write(Element opening, OpeningCandidate item, Document doc)
	{
		//IL_020c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0212: Expected Obj, but got Unknown
		Schema schema = GetSchema();
		XElement xElement = new XElement("Opening", new XAttribute("Host", doc.GetElement(item.HostId).UniqueId), new XAttribute("Width", item.Width), new XAttribute("Height", item.Height), new XAttribute("CreatedUtc", item.CreatedUtc ?? ""), new XAttribute("Circle", item.Circle), new XAttribute("Tab", item.PreviewTab ?? "MEP"), new XAttribute("DX", item.CutDirection.X), new XAttribute("DY", item.CutDirection.Y), new XAttribute("DZ", item.CutDirection.Z), new XAttribute("PX", item.ProfileX.X), new XAttribute("PY", item.ProfileX.Y), new XAttribute("PZ", item.ProfileX.Z), new XAttribute("Service", item.ServiceKey ?? ""), new XAttribute("Depth", item.CutDepth), new XElement("Summary", item.Summary ?? ""));
		Entity val = new Entity(schema);
		val.Set<string>(schema.GetField("Record"), xElement.ToString());
		opening.SetEntity(val);
	}

	internal static List<OpeningCandidate> Read(Document doc, bool includeCustom = false)
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Expected Obj, but got Unknown
		//IL_039c: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ca: Expected Obj, but got Unknown
		//IL_024a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0254: Expected Obj, but got Unknown
		//IL_02c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d2: Expected Obj, but got Unknown
		//IL_05a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0675: Unknown result type (might be due to invalid IL or missing references)
		//IL_067c: Expected Obj, but got Unknown
		//IL_072c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0733: Expected Obj, but got Unknown
		//IL_0740: Unknown result type (might be due to invalid IL or missing references)
		//IL_0747: Expected Obj, but got Unknown
		List<OpeningCandidate> list = new List<OpeningCandidate>();
		Schema schema = GetSchema();
		foreach (Element item in new FilteredElementCollector(doc).WherePasses((ElementFilter)new ExtensibleStorageFilter(Id)))
		{
			XElement xElement = XElement.Parse(item.GetEntity(schema).Get<string>(schema.GetField("Record")));
			Element element = doc.GetElement((string)xElement.Attribute("Host"));
			if (element != null && (!(item is FamilyInstance) || InstanceVoidCutUtils.InstanceVoidCutExists(element, item)))
			{
				BoundingBoxXYZ val = item.get_BoundingBox(null) ?? element.get_BoundingBox(null);
				OpeningCandidate openingCandidate = new OpeningCandidate
				{
					HostId = element.Id,
					CreatedOpeningId = item.Id,
					CreatedOpeningUniqueId = item.UniqueId,
					CreatedUtc = (string)xElement.Attribute("CreatedUtc"),
					Width = (double)xElement.Attribute("Width"),
					Height = (double)xElement.Attribute("Height"),
					Circle = (bool)xElement.Attribute("Circle"),
					Wall = (element is Wall),
					PreviewTab = (string)xElement.Attribute("Tab"),
					ServiceKey = (string)xElement.Attribute("Service"),
					CutDepth = ((double?)xElement.Attribute("Depth")).GetValueOrDefault()
				};
				OpeningCandidate openingCandidate2 = openingCandidate;
				object cutDirection;
				if (xElement.Attribute("DX") != null)
				{
					cutDirection = (object)new XYZ((double)xElement.Attribute("DX"), (double)xElement.Attribute("DY"), (double)xElement.Attribute("DZ"));
				}
				else
				{
					Element obj = ((item is FamilyInstance) ? item : null);
					cutDirection = ((obj != null) ? ((Instance)obj).GetTransform().BasisZ : null);
				}
				openingCandidate2.CutDirection = (XYZ)cutDirection;
				OpeningCandidate openingCandidate3 = openingCandidate;
				object profileX;
				if (xElement.Attribute("PX") != null)
				{
					profileX = (object)new XYZ((double)xElement.Attribute("PX"), (double)xElement.Attribute("PY"), (double)xElement.Attribute("PZ"));
				}
				else
				{
					Element obj2 = ((item is FamilyInstance) ? item : null);
					profileX = ((obj2 != null) ? ((Instance)obj2).GetTransform().BasisX : null);
				}
				openingCandidate3.ProfileX = (XYZ)profileX;
				openingCandidate.Summary = (string)xElement.Element("Summary");
				OpeningCandidate openingCandidate4 = openingCandidate;
				Location location = item.Location;
				Location obj3 = ((location is LocationPoint) ? location : null);
				openingCandidate4.Center = ((obj3 != null) ? ((LocationPoint)obj3).Point : null) ?? ((val.Min + val.Max) * 0.5);
				list.Add(openingCandidate);
				OpeningFamilyParameters.ReadInstance((FamilyInstance)(object)((item is FamilyInstance) ? item : null), list[list.Count - 1]);
			}
		}
		HashSet<ElementId> hashSet = new HashSet<ElementId>(list.Select((OpeningCandidate item) => item.CreatedOpeningId));
		foreach (Opening item2 in new FilteredElementCollector(doc).OfClass(typeof(Opening)))
		{
			Opening val2 = item2;
			if (hashSet.Contains(((Element)val2).Id) || val2.Host == null)
			{
				continue;
			}
			BoundingBoxXYZ val3 = ((Element)val2).get_BoundingBox(null);
			if (val3 == null)
			{
				continue;
			}
			OpeningCandidate openingCandidate = new OpeningCandidate();
			openingCandidate.HostId = val2.Host.Id;
			openingCandidate.CreatedOpeningId = ((Element)val2).Id;
			openingCandidate.CreatedOpeningUniqueId = ((Element)val2).UniqueId;
			openingCandidate.Center = (val3.Min + val3.Max) * 0.5;
			openingCandidate.Width = val3.Max.X - val3.Min.X;
			openingCandidate.Height = val3.Max.Z - val3.Min.Z;
			openingCandidate.Wall = val2.Host is Wall;
			openingCandidate.PreviewTab = "Structural";
			openingCandidate.Summary = "Existing Revit opening #" + ((Element)val2).Id.Value;
			OpeningCandidate openingCandidate5 = openingCandidate;
			Element host = val2.Host;
			Wall val4 = (Wall)(object)((host is Wall) ? host : null);
			openingCandidate5.CutDirection = ((val4 != null) ? val4.Orientation : XYZ.BasisZ);
			if (val2.IsRectBoundary)
			{
				IList<XYZ> boundaryRect = val2.BoundaryRect;
				XYZ val5 = boundaryRect[1] - boundaryRect[0];
				openingCandidate5.Width = Math.Sqrt(val5.X * val5.X + val5.Y * val5.Y);
				openingCandidate5.Height = Math.Abs(val5.Z);
				openingCandidate5.ProfileX = new XYZ(val5.X, val5.Y, 0.0).Normalize();
				openingCandidate5.Center = (boundaryRect[0] + boundaryRect[1]) * 0.5;
			}
			else
			{
				List<Curve> curves = ((IEnumerable)val2.BoundaryCurves).Cast<Curve>().ToList();
				if (curves.Count > 0 && curves.All((Curve curve) => curve is Arc) && curves.Cast<Arc>().All((Arc arc) =>
				{
					//IL_0012: Unknown result type (might be due to invalid IL or missing references)
					//IL_003f: Unknown result type (might be due to invalid IL or missing references)
					return Math.Abs(arc.Radius - ((Arc)curves[0]).Radius) < 1E-06 && arc.Center.DistanceTo(((Arc)curves[0]).Center) < 1E-06;
				}))
				{
					Arc val6 = (Arc)curves[0];
					openingCandidate5.Circle = true;
					openingCandidate5.Center = val6.Center;
					openingCandidate5.Width = (openingCandidate5.Height = val6.Radius * 2.0);
					openingCandidate5.CutDirection = val6.Normal;
					openingCandidate5.ProfileX = val6.XDirection;
				}
				else if (curves.Count == 4 && curves.All((Curve curve) => curve is Line))
				{
					Line val7 = (Line)curves[0];
					Line val8 = (Line)curves[1];
					openingCandidate5.ProfileX = val7.Direction;
					openingCandidate5.CutDirection = val7.Direction.CrossProduct(val8.Direction).Normalize();
					openingCandidate5.Width = ((Curve)val7).Length;
					openingCandidate5.Height = ((Curve)val8).Length;
					openingCandidate5.SupportedProfile = Math.Abs(val7.Direction.DotProduct(val8.Direction)) < 1E-06;
				}
				else
				{
					openingCandidate5.SupportedProfile = false;
				}
			}
			list.Add(openingCandidate5);
		}
		if (includeCustom)
		{
			AddCustomOpenings(doc, list);
			AddGeometricOpenings(doc, list);
		}
		return list;
	}
}
