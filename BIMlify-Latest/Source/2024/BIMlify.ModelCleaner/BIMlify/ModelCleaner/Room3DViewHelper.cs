using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;

namespace BIMlify.ModelCleaner;

public static class Room3DViewHelper
{
	private sealed class CurrentRoomFilter : ISelectionFilter
	{
		public bool AllowElement(Element element)
		{
			return element is Room;
		}

		public bool AllowReference(Reference reference, XYZ point)
		{
			return true;
		}
	}

	private sealed class LinkFilter : ISelectionFilter
	{
		public bool AllowElement(Element element)
		{
			return element is RevitLinkInstance;
		}

		public bool AllowReference(Reference reference, XYZ point)
		{
			return true;
		}
	}

	public static void Execute(UIDocument ui)
	{
		//IL_038f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0303: Invalid comparison between Unknown and I4
		//IL_0034: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Invalid comparison between Unknown and I4
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Invalid comparison between Unknown and I4
		//IL_0366: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0174: Unknown result type (might be due to invalid IL or missing references)
		//IL_0155: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0234: Unknown result type (might be due to invalid IL or missing references)
		//IL_023b: Expected Obj, but got Unknown
		//IL_01c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_023e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0271: Unknown result type (might be due to invalid IL or missing references)
		if (((ui != null) ? ui.Document : null) == null)
		{
			throw new InvalidOperationException("Open a Revit project before creating a 3D room view.");
		}
		Document document = ui.Document;
		TaskDialogResult val = TaskDialog.Show("3D Room", "Where is the room?\n\nYes — Current model\nNo — Linked model", (TaskDialogCommonButtons)14);
		if ((int)val == 2)
		{
			return;
		}
		Room val3;
		Transform linkTransform;
		string text;
		if ((int)val == 6)
		{
			Reference val2 = ui.Selection.PickObject((ObjectType)1, (ISelectionFilter)(object)new CurrentRoomFilter(), "Select a room in the current model.");
			Element element = document.GetElement(val2);
			val3 = (Room)(object)((element is Room) ? element : null);
			linkTransform = Transform.Identity;
			text = "Current model";
		}
		else
		{
			Reference val4 = ui.Selection.PickObject((ObjectType)5, (ISelectionFilter)(object)new LinkFilter(), "Select a room in a linked model.");
			Element element2 = document.GetElement(val4.ElementId);
			RevitLinkInstance val5 = (RevitLinkInstance)(object)((element2 is RevitLinkInstance) ? element2 : null);
			Document val6 = ((val5 != null) ? val5.GetLinkDocument() : null);
			if (val5 == null || val6 == null)
			{
				TaskDialog.Show("BIMlify", "The selected link is unavailable.");
				return;
			}
			Element element3 = val6.GetElement(val4.LinkedElementId);
			val3 = (Room)(object)((element3 is Room) ? element3 : null);
			linkTransform = ((Instance)val5).GetTotalTransform();
			text = "Linked model";
		}
		if (val3 == null)
		{
			TaskDialog.Show("BIMlify", "The selected element is not a room.");
			return;
		}
		BoundingBoxXYZ val7 = ((Element)val3).get_BoundingBox(null);
		if (val7 == null)
		{
			TaskDialog.Show("BIMlify", "Room boundary box is unavailable.");
			return;
		}
		BoundingBoxXYZ sectionBox = TransformBox(val7, linkTransform, 1.0);
		ViewFamilyType val8 = ((IEnumerable)new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType))).Cast<ViewFamilyType>().FirstOrDefault((ViewFamilyType item) =>
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0008: Invalid comparison between Unknown and I4
			return (int)item.ViewFamily == 102;
		});
		if (val8 == null)
		{
			TaskDialog.Show("BIMlify", "No 3D view family type was found.");
			return;
		}
		string text2 = ((SpatialElement)val3).Number + " — " + ((Element)val3).Name;
		string text3 = UniqueViewName(document, SafeName("BIMlify - " + ((SpatialElement)val3).Number + " - " + ((Element)val3).Name + " - 3D ROOM"));
		Transaction val9 = new Transaction(document, "BIMlify — Create room 3D view");
		View3D val10;
		try
		{
			val9.Start();
			val10 = View3D.CreateIsometric(document, ((Element)val8).Id);
			((Element)val10).Name = text3;
			val10.SetSectionBox(sectionBox);
			val10.IsSectionBoxActive = true;
			View val11 = ((IEnumerable)new FilteredElementCollector(document).OfClass(typeof(View))).Cast<View>().FirstOrDefault((View candidate) =>
			{
				//IL_0009: Unknown result type (might be due to invalid IL or missing references)
				//IL_000f: Invalid comparison between Unknown and I4
				return candidate.IsTemplate && (int)candidate.ViewType == 4 && ((Element)candidate).Name.IndexOf("AMWF 3D SECTIONS", StringComparison.OrdinalIgnoreCase) >= 0;
			});
			if (val11 != null)
			{
				try
				{
					((View)val10).ViewTemplateId = ((Element)val11).Id;
				}
				catch
				{
				}
			}
			try
			{
				((View)val10).DetailLevel = (ViewDetailLevel)3;
			}
			catch
			{
			}
			try
			{
				((View)val10).DisplayStyle = (DisplayStyle)3;
			}
			catch
			{
			}
			if ((int)val9.Commit() != 3)
			{
				throw new InvalidOperationException("Revit did not create the 3D room view.");
			}
		}
		finally
		{
			((IDisposable)val9)?.Dispose();
		}
		try
		{
			ui.RequestViewChange((View)(object)val10);
			TaskDialog.Show("BIMlify", "3D room view created and opened for " + text2 + " (" + text + ").");
		}
		catch (Exception ex)
		{
			TaskDialog.Show("BIMlify", "The 3D room view was created, but Revit could not open it automatically.\n\nOpen ‘" + text3 + "’ from the Project Browser.\n\n" + ex.Message);
		}
	}

	private static BoundingBoxXYZ TransformBox(BoundingBoxXYZ source, Transform linkTransform, double padding)
	{
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_016c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0176: Expected Obj, but got Unknown
		//IL_0177: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Expected Obj, but got Unknown
		//IL_01ed: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f7: Expected Obj, but got Unknown
		//IL_01fa: Expected Obj, but got Unknown
		Transform val = linkTransform ?? Transform.Identity;
		List<XYZ> list = new List<XYZ>(8);
		double[] array = new double[2]
		{
			source.Min.X,
			source.Max.X
		};
		foreach (double num in array)
		{
			double[] array2 = new double[2]
			{
				source.Min.Y,
				source.Max.Y
			};
			foreach (double num2 in array2)
			{
				double[] array3 = new double[2]
				{
					source.Min.Z,
					source.Max.Z
				};
				foreach (double num3 in array3)
				{
					list.Add(val.OfPoint(source.Transform.OfPoint(new XYZ(num, num2, num3))));
				}
			}
		}
		return new BoundingBoxXYZ
		{
			Min = new XYZ(list.Min((XYZ point) => point.X) - padding, list.Min((XYZ point) => point.Y) - padding, list.Min((XYZ point) => point.Z) - padding),
			Max = new XYZ(list.Max((XYZ point) => point.X) + padding, list.Max((XYZ point) => point.Y) + padding, list.Max((XYZ point) => point.Z) + padding)
		};
	}

	private static string SafeName(string name)
	{
		char[] array = new char[13]
		{
			'{', '}', '[', ']', '|', ';', '<', '>', '?', '`',
			'~', '/', '\\'
		};
		foreach (char oldChar in array)
		{
			name = name.Replace(oldChar, '-');
		}
		return (name.Length > 120) ? name.Substring(0, 120) : name;
	}

	private static string UniqueViewName(Document document, string proposed)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		HashSet<string> hashSet = new HashSet<string>(from View view in (IEnumerable)new FilteredElementCollector(document).OfClass(typeof(View))
			select ((Element)view).Name, StringComparer.OrdinalIgnoreCase);
		if (!hashSet.Contains(proposed))
		{
			return proposed;
		}
		int num = 2;
		string text;
		while (true)
		{
			text = proposed + " - " + num;
			if (!hashSet.Contains(text))
			{
				break;
			}
			num++;
		}
		return text;
	}
}
