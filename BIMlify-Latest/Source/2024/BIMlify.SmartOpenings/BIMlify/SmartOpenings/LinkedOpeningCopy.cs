using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace BIMlify.SmartOpenings;

internal static class LinkedOpeningCopy
{
	internal sealed class PreviewRow
	{
		internal OpeningCandidate Opening;

		internal string Status;
	}

	internal static List<OpeningCandidate> Preview(Document project, long linkId, out string message, List<PreviewRow> preview = null)
	{
		//IL_0003: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Expected Obj, but got Unknown
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_05b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_05bb: Expected Obj, but got Unknown
		Element element = project.GetElement(new ElementId(linkId));
		RevitLinkInstance val = (RevitLinkInstance)(object)((element is RevitLinkInstance) ? element : null);
		Document val2 = ((val != null) ? val.GetLinkDocument() : null);
		if (val2 == null)
		{
			throw new InvalidOperationException("Choose a loaded Revit link.");
		}
		Transform totalTransform = ((Instance)val).GetTotalTransform();
		HashSet<string> hashSet = new HashSet<string>(from item in OpeningRecords.Read(project)
			where item.ServiceKey != null && item.HostId != (ElementId)null
			select item.ServiceKey + "|" + item.HostId.Value);
		List<Element> list = ((IEnumerable<Element>)new FilteredElementCollector(project).WhereElementIsNotElementType()).Where((Element e) => new HostFilter().AllowElement(e)).ToList();
		List<OpeningCandidate> list2 = new List<OpeningCandidate>();
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		List<string> list3 = new List<string>();
		List<OpeningCandidate> list4 = OpeningRecords.Read(val2, includeCustom: true);
		foreach (OpeningCandidate item in list4)
		{
			object obj;
			if (item.ServiceKey == null || !item.ServiceKey.StartsWith("GEOOPENING:", StringComparison.Ordinal))
			{
				Element element2 = val2.GetElement(item.CreatedOpeningId);
				obj = ((element2 != null) ? element2.UniqueId : null) ?? item.CreatedOpeningUniqueId ?? item.CreatedOpeningId.Value.ToString();
			}
			else
			{
				obj = item.ServiceKey;
			}
			string text = (string)obj;
			string text2 = "LINKOPENING:" + ((Element)val).UniqueId + ":" + text;
			PreviewRow previewRow = null;
			if (preview != null)
			{
				previewRow = new PreviewRow
				{
					Opening = new OpeningCandidate
					{
						CreatedOpeningId = item.CreatedOpeningId,
						Center = ((item.Center == null) ? null : totalTransform.OfPoint(item.Center)),
						CutDirection = totalTransform.OfVector(item.CutDirection ?? XYZ.BasisZ),
						ProfileX = totalTransform.OfVector(item.ProfileX ?? XYZ.BasisX),
						CutDepth = item.CutDepth,
						Circle = item.Circle,
						Width = item.Width,
						Height = item.Height,
						SupportedProfile = item.SupportedProfile
					}
				};
				preview.Add(previewRow);
			}
			if (!item.SupportedProfile || item.Width <= 0.0 || item.Height <= 0.0)
			{
				if (previewRow != null)
				{
					previewRow.Status = "Unsupported profile";
				}
				num3++;
				list3.Add(item.Summary ?? ("Opening #" + item.CreatedOpeningId.Value));
				continue;
			}
			XYZ point = totalTransform.OfPoint(item.Center);
			XYZ direction = totalTransform.OfVector(item.CutDirection ?? XYZ.BasisZ).Normalize();
			XYZ profileX = totalTransform.OfVector(item.ProfileX ?? XYZ.BasisX);
			Element element3 = val2.GetElement(item.HostId);
			BoundingBoxXYZ val3 = ((element3 != null) ? element3.get_BoundingBox(null) : null);
			Wall val4 = (Wall)(object)((element3 is Wall) ? element3 : null);
			double val5;
			if (val4 != null)
			{
				val5 = val4.Width;
			}
			else
			{
				val5 = ((val3 == null) ? 0.0 : (val3.Max.Z - val3.Min.Z));
			}
			double num4 = Math.Max(0.5, Math.Max(val5, item.CutDepth) * 0.5 + 0.1);
			List<OpeningCandidate> list5 = new List<OpeningCandidate>();
			bool flag = false;
			foreach (Element item2 in list)
			{
				if (hashSet.Contains(text2 + "|" + item2.Id.Value))
				{
					num++;
					flag = true;
				}
				else
				{
					if (item2 is Wall != item.Wall)
					{
						continue;
					}
					BoundingBoxXYZ val6 = item2.get_BoundingBox(null);
					if (val6 == null || point.X < val6.Min.X - num4 || point.X > val6.Max.X + num4 || point.Y < val6.Min.Y - num4 || point.Y > val6.Max.Y + num4 || point.Z < val6.Min.Z - num4 || point.Z > val6.Max.Z + num4)
					{
						continue;
					}
					Line val7 = Line.CreateBound(point - direction * ((val6.Max - val6.Min).GetLength() + 1.0), point + direction * ((val6.Max - val6.Min).GetLength() + 1.0));
					List<XYZ> list6 = new List<XYZ>();
					foreach (Solid item3 in OpeningCutGeometry.Solids(item2))
					{
						SolidCurveIntersectionOptions val8 = new SolidCurveIntersectionOptions();
						try
						{
							SolidCurveIntersection val9 = item3.IntersectWithCurve((Curve)(object)val7, val8);
							try
							{
								for (int num5 = 0; num5 < val9.SegmentCount; num5++)
								{
									Curve curveSegment = val9.GetCurveSegment(num5);
									if (curveSegment.Evaluate(0.5, true).DistanceTo(point) <= num4)
									{
										list6.Add(curveSegment.GetEndPoint(0));
										list6.Add(curveSegment.GetEndPoint(1));
									}
								}
							}
							finally
							{
								((IDisposable)val9)?.Dispose();
							}
						}
						finally
						{
							((IDisposable)val8)?.Dispose();
						}
					}
					if (list6.Count != 0)
					{
						double num6 = list6.Min((XYZ item) => (item - point).DotProduct(direction));
						double num7 = list6.Max((XYZ item) => (item - point).DotProduct(direction));
						list5.Add(new OpeningCandidate
						{
							HostId = item2.Id,
							Center = point + direction * ((num6 + num7) / 2.0),
							CutDirection = direction,
							ProfileX = profileX,
							CutDepth = num7 - num6 + 0.2,
							Circle = item.Circle,
							Width = item.Width,
							Height = item.Height,
							Wall = (item2 is Wall),
							PreviewTab = "Linked",
							ServiceKey = text2,
							Summary = "Copy from " + ((Element)val).Name + " · Opening #" + item.CreatedOpeningId.Value + " · " + item.ShapeName + " → Host #" + item2.Id.Value
						});
					}
				}
			}
			if (previewRow != null)
			{
				ref string status = ref previewRow.Status;
				string text3;
				if (list5.Count > 0)
				{
					text3 = list5.Count + " matching host(s)";
				}
				else
				{
					text3 = (flag ? "Already copied" : "No matching host");
				}
				status = text3;
			}
			if (list5.Count > 0)
			{
				list2.AddRange(list5);
			}
			else if (!flag)
			{
				num2++;
			}
		}
		string text4 = list4.Count + " detected: " + list4.Count((OpeningCandidate item) => item.SupportedProfile && item.ShapeName == "Circular") + " circular, " + list4.Count((OpeningCandidate item) => item.SupportedProfile && item.ShapeName == "Square") + " square, " + list4.Count((OpeningCandidate item) => item.SupportedProfile && item.ShapeName == "Rectangular") + " rectangular; ";
		message = text4 + list2.Count + " opening(s) ready to copy; " + num + " already copied; " + num2 + " without a matching host; " + num3 + " unsupported profiles. Save Changes creates one-time host cuts; no monitoring is added.";
		if (list3.Count > 0)
		{
			message = message + " Unreadable profiles: " + string.Join("; ", list3.Take(3));
		}
		return list2;
	}
}
