using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using System.Xml;
using System.Xml.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Autodesk.Revit.UI.Selection;
using BIMlify.CleanerUi;
using BIMlify.SearchControls;
using Color = System.Drawing.Color;
using ComboBox = System.Windows.Forms.ComboBox;
using Control = System.Windows.Forms.Control;
using Form = System.Windows.Forms.Form;
using Panel = System.Windows.Forms.Panel;
using TextBox = System.Windows.Forms.TextBox;
using View = Autodesk.Revit.DB.View;
using InvalidOperationException = System.InvalidOperationException;
using OperationCanceledException = Autodesk.Revit.Exceptions.OperationCanceledException;
using ArgumentException = System.ArgumentException;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;
using Point = System.Drawing.Point;
using Rectangle = System.Drawing.Rectangle;
using SaveOptions = System.Xml.Linq.SaveOptions;

namespace BIMlify.CategorySelectSupport;

public static class Entry
{
	private sealed class SelectionCandidate
	{
		internal Element Element;

		internal Reference Reference;

		internal ElementId HostId;

		internal bool IsLinked;

		internal string Key => IsLinked ? ("L:" + HostId.Value.ToString(CultureInfo.InvariantCulture) + ":" + Element.Id.Value.ToString(CultureInfo.InvariantCulture)) : ("H:" + Element.Id.Value.ToString(CultureInfo.InvariantCulture));
	}

	private sealed class RowData
	{
		internal string Key;

		internal string Name;

		internal string Type;

		internal string Category;

		internal string FilterName;

		internal int InView;

		internal int InProject;

		internal bool IsFamilyType;

		internal bool IsLinked;

		internal long TypeId;

		internal long LinkInstanceId;
	}

	private sealed class RevitWindow : IWin32Window
	{
		public IntPtr Handle { get; private set; }

		internal RevitWindow(IntPtr h)
		{
			Handle = h;
		}
	}

	private sealed class PickerHandler : IExternalEventHandler
	{
		private readonly Form form;

		private readonly Document originalDocument;

		private readonly View originalView;

		private readonly ExternalEvent externalEvent;

		private Func<List<RowData>> rowsProvider;

		private Func<bool> familyMode;

		private Func<bool> includeLinks;

		private Label status;

		private Button selectButton;

		private Button isolateButton;

		private Func<bool> excludeAnnotations;

		private Func<bool> visibleIncludeLinks;

		private Button visibleSelectButton;

		private List<RowData> pending = new List<RowData>();

		private string operation;

		private Action<UIDocument> advancedOperation;

		private bool executing;

		private bool disposed;

		internal bool Busy => executing || externalEvent.IsPending;

		internal event Action<string> StatusChanged;

		internal event Action<int> SelectionCountChanged;

		internal PickerHandler(Form f, Document doc, View view)
		{
			//IL_002a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0034: Expected Obj, but got Unknown
			form = f;
			originalDocument = doc;
			originalView = view;
			externalEvent = ExternalEvent.Create((IExternalEventHandler)(object)this);
		}

		internal void SetSelectionProvider(Func<List<RowData>> rows, Func<bool> family, Func<bool> links, Label label, Button select, Button isolate)
		{
			rowsProvider = rows;
			familyMode = family;
			includeLinks = links;
			status = label;
			selectButton = select;
			isolateButton = isolate;
		}

		internal void SetVisibleSelectionProvider(Func<bool> excludeAnnotationItems, Func<bool> includeLinkedItems, Button selectVisible)
		{
			excludeAnnotations = excludeAnnotationItems;
			visibleIncludeLinks = includeLinkedItems;
			visibleSelectButton = selectVisible;
		}

		internal void Queue(string op, Action<UIDocument> advanced = null)
		{
			//IL_011a: Unknown result type (might be due to invalid IL or missing references)
			//IL_011f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0121: Unknown result type (might be due to invalid IL or missing references)
			//IL_0124: Invalid comparison between Unknown and I4
			//IL_0126: Unknown result type (might be due to invalid IL or missing references)
			//IL_0129: Invalid comparison between Unknown and I4
			if (disposed)
			{
				return;
			}
			if (Busy)
			{
				SetStatus("Wait for the current Revit selection operation to finish.");
				return;
			}
			operation = op;
			advancedOperation = advanced;
			pending = new List<RowData>();
			if (advanced == null && op != "reset" && op != "visible" && op != "clear" && op != "isolate-current")
			{
				pending = ((rowsProvider == null) ? new List<RowData>() : rowsProvider());
			}
			if (advanced == null && op != "reset" && op != "visible" && op != "clear" && op != "isolate-current" && pending.Count == 0)
			{
				SetStatus("Select at least one item first.");
				return;
			}
			SetButtons(enabled: false);
			SetStatus("Working in Revit…");
			try
			{
				ExternalEventRequest val = externalEvent.Raise();
				if ((int)val == 2 || (int)val == 3)
				{
					SetButtons(enabled: true);
					SetStatus("Revit did not accept the request. Try again.");
				}
			}
			catch (Exception ex)
			{
				SetButtons(enabled: true);
				SetStatus("Could not queue the Revit operation: " + ex.Message);
			}
		}

		public string GetName()
		{
			return "BIMlify Category Select";
		}

		public void Execute(UIApplication app)
		{
			//IL_049a: Unknown result type (might be due to invalid IL or missing references)
			//IL_047d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0483: Invalid comparison between Unknown and I4
			//IL_043b: Unknown result type (might be due to invalid IL or missing references)
			//IL_02a2: Unknown result type (might be due to invalid IL or missing references)
			//IL_02a9: Expected Obj, but got Unknown
			//IL_019e: Unknown result type (might be due to invalid IL or missing references)
			//IL_01a5: Expected Obj, but got Unknown
			//IL_02ac: Unknown result type (might be due to invalid IL or missing references)
			//IL_02bc: Unknown result type (might be due to invalid IL or missing references)
			//IL_01a8: Unknown result type (might be due to invalid IL or missing references)
			//IL_01b9: Unknown result type (might be due to invalid IL or missing references)
			//IL_036c: Unknown result type (might be due to invalid IL or missing references)
			//IL_03a8: Unknown result type (might be due to invalid IL or missing references)
			//IL_03b2: Expected Obj, but got Unknown
			//IL_0913: Unknown result type (might be due to invalid IL or missing references)
			//IL_091a: Expected Obj, but got Unknown
			//IL_03e3: Unknown result type (might be due to invalid IL or missing references)
			//IL_06af: Unknown result type (might be due to invalid IL or missing references)
			//IL_06b4: Unknown result type (might be due to invalid IL or missing references)
			//IL_06b6: Unknown result type (might be due to invalid IL or missing references)
			//IL_06b9: Invalid comparison between Unknown and I4
			//IL_091d: Unknown result type (might be due to invalid IL or missing references)
			//IL_092e: Unknown result type (might be due to invalid IL or missing references)
			//IL_06e1: Unknown result type (might be due to invalid IL or missing references)
			//IL_06e8: Expected Obj, but got Unknown
			//IL_06eb: Unknown result type (might be due to invalid IL or missing references)
			//IL_0733: Unknown result type (might be due to invalid IL or missing references)
			executing = true;
			try
			{
				UIDocument activeUIDocument = app.ActiveUIDocument;
				if (activeUIDocument == null || activeUIDocument.Document == null)
				{
					throw new InvalidOperationException("Open the source project in Revit before using Category Select.");
				}
				Document doc = activeUIDocument.Document;
				View activeView = activeUIDocument.ActiveView;
				bool flag = CanReadView(doc, activeView);
				if ((operation == "isolate" || operation == "isolate-current" || operation == "reset") && (!flag || !activeView.CanUseTemporaryVisibilityModes()))
				{
					SetStatus("This view does not support temporary isolation. Switch views or use Select.");
					return;
				}
				if (!((object)doc).Equals((object)originalDocument))
				{
					throw new InvalidOperationException("Return to the project where Category Select was opened, then try again.");
				}
				if (operation == "clear")
				{
					activeUIDocument.Selection.SetElementIds((ICollection<ElementId>)new List<ElementId>());
					activeUIDocument.RefreshActiveView();
					SetStatus("Selection cleared in Revit and in this tab.");
					return;
				}
				if (operation == "isolate-current")
				{
					List<SelectionCandidate> list = CurrentSelectionCandidates(activeUIDocument);
					List<ElementId> list2 = list.Select((SelectionCandidate candidate) => candidate.IsLinked ? candidate.HostId : candidate.Element.Id).Distinct().ToList();
					if (list2.Count == 0)
					{
						SetStatus("Select elements in Revit or use the tab's selection action first.");
						return;
					}
					Transaction val = new Transaction(doc, "BIMlify — Isolate current selection");
					try
					{
						val.Start();
						activeView.IsolateElementsTemporary((ICollection<ElementId>)list2);
						val.Commit();
					}
					finally
					{
						((IDisposable)val)?.Dispose();
					}
					int num = list.Count((SelectionCandidate candidate) => candidate.IsLinked);
					SetStatus(list.Count + " selected element(s) temporarily isolated" + ((num > 0) ? ". Revit isolates the containing link instance for linked elements." : "."));
					return;
				}
				if (advancedOperation != null)
				{
					Action<UIDocument> action = advancedOperation;
					advancedOperation = null;
					if (!((object)doc).Equals((object)originalDocument))
					{
						throw new InvalidOperationException("Return to the project where Category Select was opened.");
					}
					action(activeUIDocument);
					return;
				}
				if (operation == "reset")
				{
					Transaction val2 = new Transaction(doc, "BIMlify — Reset temporary isolate");
					try
					{
						val2.Start();
						activeView.DisableTemporaryViewMode((TemporaryViewMode)2);
						val2.Commit();
					}
					finally
					{
						((IDisposable)val2)?.Dispose();
					}
					SetStatus("Temporary isolation reset. Continue editing in Revit.");
					return;
				}
				if (operation == "visible")
				{
					if (!flag)
					{
						SetStatus("Revit cannot list visible elements in this view. Switch views or use project selection.");
						return;
					}
					bool omitAnnotations = excludeAnnotations != null && excludeAnnotations();
					bool flag2 = visibleIncludeLinks != null && visibleIncludeLinks();
					List<Reference> list3 = new List<Reference>();
					List<Element> list4 = ((IEnumerable<Element>)new FilteredElementCollector(doc, ((Element)activeView).Id).WhereElementIsNotElementType()).Where((Element val6) =>
					{
						//IL_0021: Unknown result type (might be due to invalid IL or missing references)
						//IL_0027: Invalid comparison between Unknown and I4
						return val6 != null && !(val6 is RevitLinkInstance) && (!omitAnnotations || val6.Category == null || (int)val6.Category.CategoryType != 2);
					}).ToList();
					foreach (Element item in list4)
					{
						list3.Add(new Reference(item));
					}
					int num2 = 0;
					if (flag2)
					{
						foreach (RevitLinkInstance item2 in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance))).Cast<RevitLinkInstance>())
						{
							if (item2.GetLinkDocument() == null)
							{
								continue;
							}
							foreach (Element item3 in new FilteredElementCollector(doc, ((Element)activeView).Id, ((Element)item2).Id).WhereElementIsNotElementType())
							{
								if (item3 != null && !(item3 is RevitLinkInstance) && (!omitAnnotations || item3.Category == null || (int)item3.Category.CategoryType != 2))
								{
									try
									{
										list3.Add(new Reference(item3).CreateLinkReference(item2));
										num2++;
									}
									catch
									{
									}
								}
							}
						}
					}
					list3 = (from reference in list3
						group reference by reference.ElementId.Value + ":" + reference.LinkedElementId.Value into @group
						select @group.First()).ToList();
					activeUIDocument.Selection.SetReferences((IList<Reference>)list3);
					SetStatus(list3.Count + " visible model element(s) selected in the active view" + ((num2 > 0) ? (", including " + num2 + " linked element(s).") : "."));
					try
					{
						SetForegroundWindow(activeUIDocument.Application.MainWindowHandle);
						return;
					}
					catch
					{
						return;
					}
				}
				List<RowData> list5 = pending ?? new List<RowData>();
				bool flag3 = familyMode != null && familyMode();
				bool include = includeLinks != null && includeLinks();
				List<Reference> list6 = new List<Reference>();
				List<ElementId> list7 = new List<ElementId>();
				if (flag3)
				{
					CollectFamilyTargets(doc, activeView, list5, include, list6, list7);
				}
				else
				{
					List<string> keys = (from r in list5
						select r.Key into k
						where !string.IsNullOrEmpty(k)
						select k).ToList();
					List<Category> list8 = (flag ? GetHiddenHostCategories(doc, activeView, keys) : new List<Category>());
					if (list8.Count > 0)
					{
						TaskDialogResult val3 = TaskDialog.Show("Category Select", "One or more selected categories are hidden in Visibility/Graphics (VV/VG) for this view.\n\nShow them in this view and continue? Choose No to leave VV/VG unchanged and adjust it manually.", (TaskDialogCommonButtons)6);
						if ((int)val3 != 6)
						{
							SetStatus("Canceled. The selected categories are still hidden; show them in VV/VG and try again.");
							return;
						}
						Transaction val4 = new Transaction(doc, "BIMlify — Show selected categories");
						try
						{
							val4.Start();
							foreach (Category item4 in list8)
							{
								activeView.SetCategoryHidden(item4.Id, false);
							}
							val4.Commit();
						}
						finally
						{
							((IDisposable)val4)?.Dispose();
						}
					}
					CollectCategoryTargets(doc, activeView, keys, include, list6, list7);
				}
				if (operation == "select")
				{
					if (list6.Count != 0 || list7.Count != 0)
					{
						try
						{
							if (list6.Count > 0)
							{
								activeUIDocument.Selection.SetReferences((IList<Reference>)list6);
							}
							else
							{
								activeUIDocument.Selection.SetElementIds((ICollection<ElementId>)list7.Distinct().ToList());
							}
							SetStatus(list6.Count + (flag ? " matching element reference(s) selected in Revit." : " matching element(s) selected across the project."));
						}
						catch (Exception e)
						{
							List<ElementId> list9 = list7.Where((ElementId id) => !(doc.GetElement(id) is RevitLinkInstance)).Distinct().ToList();
							if (list9.Count == 0)
							{
								throw;
							}
							activeUIDocument.Selection.SetElementIds((ICollection<ElementId>)list9);
							SetStatus("Selected " + list9.Count + " host element(s). Some linked elements could not be selected: " + Unwrap(e).Message);
						}
						try
						{
							SetForegroundWindow(activeUIDocument.Application.MainWindowHandle);
							return;
						}
						catch
						{
							return;
						}
					}
					SetStatus(flag ? "No matching elements found in the active view or enabled links." : "No matching host elements found in the project.");
				}
				else
				{
					if (!(operation == "isolate"))
					{
						return;
					}
					list7 = list7.Distinct().ToList();
					if (list7.Count == 0)
					{
						SetStatus("No matching elements found to isolate in the active view or enabled links.");
						return;
					}
					Transaction val5 = new Transaction(doc, "BIMlify — Temporarily isolate categories");
					try
					{
						val5.Start();
						activeView.IsolateElementsTemporary((ICollection<ElementId>)list7);
						val5.Commit();
					}
					finally
					{
						((IDisposable)val5)?.Dispose();
					}
					SetStatus(list7.Count + " element or link instance(s) isolated. Continue editing in Revit.");
				}
			}
			catch (Exception e2)
			{
				try
				{
					string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Logs");
					Directory.CreateDirectory(text);
					File.AppendAllText(Path.Combine(text, "CategorySelect-errors.log"), DateTime.UtcNow.ToString("o") + " " + Unwrap(e2).ToString() + Environment.NewLine);
				}
				catch
				{
				}
				SetStatus("Category Select could not complete: " + Unwrap(e2).Message + " Adjust the selection and try again.");
			}
			finally
			{
				try
				{
					UIDocument activeUIDocument2 = app.ActiveUIDocument;
					if (activeUIDocument2 != null && ((object)activeUIDocument2.Document).Equals((object)originalDocument))
					{
						SelectionCountChanged?.Invoke(CurrentSelectionCandidates(activeUIDocument2).Count);
					}
				}
				catch
				{
				}
				executing = false;
				SetButtons(enabled: true);
			}
		}

		private static void CollectCategoryTargets(Document doc, View view, List<string> keys, bool include, List<Reference> refs, List<ElementId> ids)
		{
			//IL_012f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0094: Unknown result type (might be due to invalid IL or missing references)
			//IL_009e: Expected Obj, but got Unknown
			//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
			//IL_0165: Unknown result type (might be due to invalid IL or missing references)
			HashSet<string> hashSet = new HashSet<string>(keys, StringComparer.OrdinalIgnoreCase);
			MethodInfo method = FindActionsType()?.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo m) => m.Name == "CategoryKey");
			Func<Element, string> func = (Element e) =>
			{
				try
				{
					return method?.Invoke(null, new object[1] { e.Category }) as string;
				}
				catch
				{
					return (string)null;
				}
			};
			foreach (Element item in SelectionCollector(doc, view).WhereElementIsNotElementType())
			{
				if (hashSet.Contains(func(item)))
				{
					refs.Add(new Reference(item));
					ids.Add(item.Id);
				}
			}
			if (!include)
			{
				return;
			}
			foreach (RevitLinkInstance item2 in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance))).Cast<RevitLinkInstance>())
			{
				bool flag = false;
				try
				{
					if (item2.GetLinkDocument() == null)
					{
						continue;
					}
					foreach (Element item3 in new FilteredElementCollector(doc, ((Element)view).Id, ((Element)item2).Id).WhereElementIsNotElementType())
					{
						if (hashSet.Contains(func(item3)))
						{
							refs.Add(new Reference(item3).CreateLinkReference(item2));
							flag = true;
						}
					}
					if (flag)
					{
						ids.Add(((Element)item2).Id);
					}
				}
				catch
				{
				}
			}
		}

		private static List<Category> GetHiddenHostCategories(Document doc, View view, IList<string> keys)
		{
			//IL_0086: Unknown result type (might be due to invalid IL or missing references)
			//IL_008d: Expected Obj, but got Unknown
			List<Category> list = new List<Category>();
			HashSet<string> hashSet = new HashSet<string>(keys ?? new List<string>(), StringComparer.OrdinalIgnoreCase);
			MethodInfo methodInfo = FindActionsType()?.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo m) => m.Name == "CategoryKey");
			if (methodInfo == null)
			{
				return list;
			}
			try
			{
				foreach (Category item2 in (CategoryNameMap)doc.Settings.Categories)
				{
					Category val = item2;
					if (val != null && val.Parent == null && methodInfo.Invoke(null, new object[1] { val }) is string item && hashSet.Contains(item) && view.GetCategoryHidden(val.Id))
					{
						list.Add(val);
					}
				}
			}
			catch
			{
			}
			return list;
		}

		private static void CollectFamilyTargets(Document doc, View view, List<RowData> rows, bool include, List<Reference> refs, List<ElementId> ids)
		{
			//IL_00a8: Unknown result type (might be due to invalid IL or missing references)
			//IL_00b2: Expected Obj, but got Unknown
			//IL_0176: Unknown result type (might be due to invalid IL or missing references)
			//IL_00f0: Unknown result type (might be due to invalid IL or missing references)
			//IL_00fa: Expected Obj, but got Unknown
			//IL_0107: Unknown result type (might be due to invalid IL or missing references)
			//IL_010d: Expected Obj, but got Unknown
			//IL_0139: Unknown result type (might be due to invalid IL or missing references)
			foreach (RowData item in rows.Where((RowData r) => r.IsFamilyType))
			{
				if (item.IsLinked && !include)
				{
					continue;
				}
				if (!item.IsLinked)
				{
					foreach (Element item2 in SelectionCollector(doc, view).WhereElementIsNotElementType())
					{
						try
						{
							if (item2.GetTypeId().Value == item.TypeId)
							{
								refs.Add(new Reference(item2));
								ids.Add(item2.Id);
							}
						}
						catch
						{
						}
					}
					continue;
				}
				Element element = doc.GetElement(new ElementId(item.LinkInstanceId));
				RevitLinkInstance val = (RevitLinkInstance)((element is RevitLinkInstance) ? element : null);
				if (val == null || val.GetLinkDocument() == null)
				{
					continue;
				}
				bool flag = false;
				foreach (Element item3 in new FilteredElementCollector(doc, ((Element)view).Id, ((Element)val).Id).WhereElementIsNotElementType())
				{
					try
					{
						if (item3.GetTypeId().Value == item.TypeId)
						{
							refs.Add(new Reference(item3).CreateLinkReference(val));
							flag = true;
						}
					}
					catch
					{
					}
				}
				if (flag)
				{
					ids.Add(((Element)val).Id);
				}
			}
		}

		internal void SetStatus(string text)
		{
			if (form == null || form.IsDisposed || status == null || status.IsDisposed)
			{
				return;
			}
			if (form.InvokeRequired)
			{
				form.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
				{
					SetStatus(text);
				}));
			}
			else
			{
				status.Text = text;
				StatusChanged?.Invoke(text);
			}
		}

		private void SetButtons(bool enabled)
		{
			if (form == null || form.IsDisposed)
			{
				return;
			}
			if (form.InvokeRequired)
			{
				form.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
				{
					SetButtons(enabled);
				}));
				return;
			}
			bool flag = rowsProvider != null && rowsProvider().Count > 0;
			if (selectButton != null)
			{
				selectButton.Enabled = enabled & flag;
			}
			if (isolateButton != null)
			{
				isolateButton.Enabled = enabled;
			}
			if (visibleSelectButton != null)
			{
				visibleSelectButton.Enabled = enabled;
			}
		}

		public void Dispose()
		{
			if (disposed)
			{
				return;
			}
			disposed = true;
			try
			{
				externalEvent.Dispose();
			}
			catch
			{
			}
		}
	}

	private sealed class SelectionRule
	{
		internal string Field;

		internal string Operator;

		internal string Value;
	}

	private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

	private static Form current;

	private static Document currentProject;

	private static readonly Color Back = Color.FromArgb(238, 241, 245);

	private static readonly Color Footer = Color.FromArgb(216, 221, 227);

	private static readonly Color Ink = Color.FromArgb(78, 85, 92);

	private static readonly Color Muted = Color.FromArgb(102, 109, 118);

	private static readonly Color Gold = Color.FromArgb(198, 151, 42);

	private static readonly Guid RulePresetSchemaId = new Guid("715502E1-E538-4A87-BD2F-CBD2C221A286");

	private static readonly string[] RuleOperators = new string[10] { "Equals", "Does not equal", "Contains", "Does not contain", "Starts with", "Ends with", "Greater than", "Less than", "Is empty", "Is not empty" };

	private static void AddAdvancedSelectionTabs(TabControl tabs, PickerHandler handler)
	{
		Panel panel = SelectionCard(tabs, "Select Similar", "Select a reference element in Revit, then choose how to find similar elements.");
		ComboBox match = Choices("Same type", "Same family", "Same category", "Same level", "Same workset", "Shares a material");
		ComboBox similarScope = Choices("Active view", "Entire project");
		CheckBox similarIncludeLinks = new CheckBox
		{
			Text = "Include elements in links",
			AutoSize = false,
			Width = 250,
			Height = 24,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink
		};
		PlaceLinkOption(panel, similarIncludeLinks, panel.Controls.OfType<Label>().First(label => label.Text.StartsWith("Select a reference element", StringComparison.Ordinal)));
		panel.Controls.Add(similarIncludeLinks);
		similarIncludeLinks.BringToFront();
		AddField(panel, "Match by", match, 75);
		AddField(panel, "Search scope", similarScope, 111);
		AddAction(panel, "Select Similar", 181, () =>
		{
			int criterion = match.SelectedIndex;
			bool entire = similarScope.SelectedIndex == 1;
			bool includeLinks = similarIncludeLinks.Checked;
			handler.Queue("advanced", (UIDocument ui) =>
			{
				List<SelectionCandidate> list = CurrentSelectionCandidates(ui);
				if (list.Count != 1)
				{
					throw new InvalidOperationException("Select exactly one reference element in Revit. Linked elements are supported when Include elements in links is enabled.");
				}
				Element element = list[0].Element;
				if (criterion == 5)
				{
					HashSet<string> materials = MaterialKeys(element);
					if (materials.Count == 0)
					{
						handler.SetStatus("The reference element has no assigned materials.");
					}
					else
					{
						SelectCandidateMatches(ui, from candidate in CandidateTargets(ui, entire, includeLinks)
							where MaterialKeys(candidate.Element).Overlaps(materials)
							select candidate, handler);
					}
				}
				else
				{
					string key = SimilarSearchKey(element, criterion);
					if (string.IsNullOrWhiteSpace(key))
					{
						throw new InvalidOperationException("This element has no matching type, loadable family or category for the chosen rule.");
					}
					SelectCandidateMatches(ui, from candidate in CandidateTargets(ui, entire, includeLinks)
						where SimilarSearchKey(candidate.Element, criterion) == key
						select candidate, handler);
				}
			});
		});
		Panel panel2 = SelectionCard(tabs, "Select by Parameter", "Find elements by a named parameter. Enter the value as it appears in Revit.");
		ComboBox parameterName = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDown,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(255, 245, 215),
			ForeColor = Ink,
			AutoCompleteMode = AutoCompleteMode.SuggestAppend,
			AutoCompleteSource = AutoCompleteSource.ListItems,
			IntegralHeight = false,
			MaxDropDownItems = 18
		};
		TextBox parameterValue = new TextBox();
		ComboBox matchRule = Choices(RuleOperators);
		ComboBox parameterScope = Choices("Active view", "Entire project");
		CheckBox parameterIncludeLinks = new CheckBox
		{
			Text = "Include elements in links",
			AutoSize = false,
			Width = 250,
			Height = 24,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink
		};
		PlaceLinkOption(panel2, parameterIncludeLinks, panel2.Controls.OfType<Label>().First(label => label.Text.StartsWith("Find elements by a named parameter.", StringComparison.Ordinal)));
		panel2.Controls.Add(parameterIncludeLinks);
		parameterIncludeLinks.BringToFront();
		AddField(panel2, "Parameter name", parameterName, 75);
		AddField(panel2, "Value", parameterValue, 110);
		AddField(panel2, "Match", matchRule, 145);
		AddField(panel2, "Search scope", parameterScope, 180);
		bool parameterNamesLoaded = false;
		Action loadParameterNames = () =>
		{
			parameterNamesLoaded = true;
			bool includeLinks = parameterIncludeLinks.Checked;
			handler.Queue("advanced", (UIDocument ui) =>
			{
				//IL_003f: Unknown result type (might be due to invalid IL or missing references)
				//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
				//IL_0181: Unknown result type (might be due to invalid IL or missing references)
				//IL_00f6: Unknown result type (might be due to invalid IL or missing references)
				//IL_00fd: Expected Obj, but got Unknown
				//IL_01b8: Unknown result type (might be due to invalid IL or missing references)
				//IL_01bf: Expected Obj, but got Unknown
				HashSet<string> names = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
				IEnumerable<Document> enumerable = new Document[1] { ui.Document };
				if (includeLinks)
				{
					enumerable = enumerable.Concat(from RevitLinkInstance link in (IEnumerable)new FilteredElementCollector(ui.Document).OfClass(typeof(RevitLinkInstance))
						select link.GetLinkDocument() into document
						where document != null
						select document);
				}
				foreach (Document item in enumerable)
				{
					foreach (Element item2 in new FilteredElementCollector(item).WhereElementIsNotElementType())
					{
						foreach (Parameter parameter in item2.Parameters)
						{
							Parameter val3 = parameter;
							if (((val3 != null) ? val3.Definition : null) != null && !string.IsNullOrWhiteSpace(val3.Definition.Name))
							{
								names.Add(val3.Definition.Name);
							}
						}
					}
					foreach (Element item3 in new FilteredElementCollector(item).WhereElementIsElementType())
					{
						foreach (Parameter parameter2 in item3.Parameters)
						{
							Parameter val5 = parameter2;
							if (((val5 != null) ? val5.Definition : null) != null && !string.IsNullOrWhiteSpace(val5.Definition.Name))
							{
								names.Add(val5.Definition.Name);
							}
						}
					}
				}
				parameterName.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
				{
					parameterName.BeginUpdate();
					parameterName.Items.Clear();
					parameterName.Items.AddRange(names.OrderBy((string name) => name, StringComparer.CurrentCultureIgnoreCase).Cast<object>().ToArray());
					parameterName.EndUpdate();
				}));
			});
		};
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			if (!parameterNamesLoaded && !(tabs.SelectedTab?.Text != "Select by Parameter"))
			{
				loadParameterNames();
			}
		};
		parameterIncludeLinks.CheckedChanged += (object sender, EventArgs args) =>
		{
			parameterNamesLoaded = false;
			if (tabs.SelectedTab?.Text == "Select by Parameter")
			{
				loadParameterNames();
			}
		};
		AddAction(panel2, "Select Matches", 222, () =>
		{
			string name = parameterName.Text.Trim();
			string value = parameterValue.Text.Trim();
			string comparison = matchRule.Text;
			bool entire = parameterScope.SelectedIndex == 1;
			bool includeLinks = parameterIncludeLinks.Checked;
			if (name.Length == 0 || (!IsEmptyRule(comparison) && value.Length == 0))
			{
				handler.SetStatus("Enter a parameter name and a value for the chosen condition.");
			}
			else
			{
				handler.Queue("advanced", (UIDocument ui) =>
				{
					Dictionary<string, Parameter> typeParameters = new Dictionary<string, Parameter>();
					SelectCandidateMatches(ui, CandidateTargets(ui, entire, includeLinks).Where((SelectionCandidate candidate) =>
					{
						Element element = candidate.Element;
						IList<Parameter> parameters = element.GetParameters(name);
						if (parameters.Count > 1)
						{
							return false;
						}
						Parameter value2 = parameters.SingleOrDefault();
						ElementId typeId = element.GetTypeId();
						if (value2 == null && typeId != ElementId.InvalidElementId && typeId != (ElementId)null)
						{
							string key = (candidate.IsLinked ? (candidate.HostId.Value + ":" + typeId.Value) : ("H:" + typeId.Value));
							if (!typeParameters.TryGetValue(key, out value2))
							{
								Element element2 = element.Document.GetElement(typeId);
								IList<Parameter> list = ((element2 != null) ? element2.GetParameters(name) : null);
								value2 = ((list != null && list.Count == 1) ? list[0] : null);
								typeParameters[key] = value2;
							}
						}
						return value2 != null && MatchesParameter(value2, element.Document, comparison, value);
					}), handler);
				});
			}
		});
		Panel sets = SelectionCard(tabs, "Saved Selections", "Save or load named selections in this Revit project. Save the RVT to keep changes.");
		TextBox setName = new TextBox();
		ComboBox saved = Choices();
		Button saveSelectionButton = null;
		Action<int> updateSaveSelectionAvailability = (int count) =>
		{
			if (saveSelectionButton != null && !saveSelectionButton.IsDisposed)
			{
				Action action = () =>
				{
					if (!saveSelectionButton.IsDisposed)
					{
						saveSelectionButton.Enabled = count > 0;
					}
				};
				if (saveSelectionButton.InvokeRequired)
				{
					try
					{
						saveSelectionButton.BeginInvoke(action);
						return;
					}
					catch
					{
						return;
					}
				}
				action();
			}
		};
		handler.SelectionCountChanged += updateSaveSelectionAvailability;
		AddField(sets, "New set name", setName, 75);
		saveSelectionButton = AddAction(sets, "Save Selection", 110, () =>
		{
			string name = setName.Text.Trim();
			if (name.Length == 0)
			{
				handler.SetStatus("Enter a name for the selection set.");
			}
			else
			{
				handler.Queue("advanced", (UIDocument ui) =>
				{
					List<ElementId> list = (from id in ui.Selection.GetElementIds()
						where ui.Document.GetElement(id) != null
						select id).ToList();
					if (list.Count == 0)
					{
						updateSaveSelectionAvailability(0);
						handler.SetStatus("Nothing selected. Click Pick Elements, select elements in Revit, then click Save Selection.");
					}
					else if (FindProjectSelection(ui.Document, name) == null || MessageBox.Show(sets.FindForm(), "Replace this selection in the current project's library?", "Save Selection", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
					{
						SaveLocalSelection(ui.Document, name, list);
						PopulateSets(saved, ui.Document, name);
						handler.SetStatus("Saved " + list.Count + " element(s) to '" + name + "' in this project. Save the RVT to keep it.");
					}
				});
			}
		}, 184);
		saveSelectionButton.Enabled = false;
		AddField(sets, "Saved selection", saved, 156);
		Action refresh = () =>
		{
			handler.Queue("advanced", (UIDocument ui) =>
			{
				PopulateSets(saved, ui.Document, saved.Text);
				handler.SetStatus(saved.Items.Count + " saved selection set(s).");
			});
		};
		AddAction(sets, "Load Selection", 198, () =>
		{
			string name = saved.SelectedItem as string;
			if (string.IsNullOrEmpty(name))
			{
				handler.SetStatus("Choose a saved selection set.");
			}
			else
			{
				handler.Queue("advanced", (UIDocument ui) =>
				{
					XElement xElement = LoadLocalSelection(ui.Document, name);
					List<ElementId> list = (from element in xElement.Elements("Element")
						select (string)element.Attribute("UniqueId") into key
						where !string.IsNullOrWhiteSpace(key)
						select ui.Document.GetElement(key) into element
						where element != null
						select element.Id).Distinct().ToList();
					if (list.Count == 0)
					{
						handler.SetStatus("The saved set has no remaining elements.");
					}
					else
					{
						ui.Selection.SetElementIds((ICollection<ElementId>)list);
						handler.SetStatus("Loaded " + list.Count + " element(s) from " + name + ".");
					}
				});
			}
		});
		AddAction(sets, "Refresh Sets", 198, refresh, 184);
		AddAction(sets, "Pick Elements", 110, () =>
		{
			handler.Queue("advanced", (UIDocument ui) =>
			{
				Form form = sets.FindForm();
				form.Hide();
				try
				{
					IList<Reference> source = ui.Selection.PickObjects((ObjectType)1, "Select elements for the saved selection, then click Finish.");
					List<ElementId> list = source.Select((Reference reference) => reference.ElementId).Distinct().ToList();
					HashSet<ElementId> hashSet = new HashSet<ElementId>(list);
					IWin32Window owner = ((ui.Application.MainWindowHandle != IntPtr.Zero) ? new RevitWindow(ui.Application.MainWindowHandle) : null);
					if (list.Count > 0 && ShowSimilarPickOptions(list.Count, owner, out var criterion, out var entireProject))
					{
						List<Element> source2 = (from element in ((IEnumerable<ElementId>)list).Select((Func<ElementId, Element>)ui.Document.GetElement)
							where element != null
							select element).ToList();
						if (criterion == 5)
						{
							HashSet<ElementId> hashSet2 = new HashSet<ElementId>(source2.SelectMany((Element seed) => seed.GetMaterialIds(false)));
							hashSet2.UnionWith(source2.SelectMany((Element seed) => seed.GetMaterialIds(true)));
							if (hashSet2.Count > 0)
							{
								foreach (Element item4 in Candidates(ui, entireProject))
								{
									if (item4.GetMaterialIds(false).Any(hashSet2.Contains) || item4.GetMaterialIds(true).Any(hashSet2.Contains))
									{
										hashSet.Add(item4.Id);
									}
								}
							}
						}
						else
						{
							HashSet<ElementId> hashSet3 = new HashSet<ElementId>(from seed in source2
								select SimilarKey(seed, criterion) into key
								where key != (ElementId)null && key != ElementId.InvalidElementId
								select key);
							if (hashSet3.Count > 0)
							{
								foreach (Element item5 in Candidates(ui, entireProject))
								{
									if (hashSet3.Contains(SimilarKey(item5, criterion)))
									{
										hashSet.Add(item5.Id);
									}
								}
							}
						}
					}
					ui.Selection.SetElementIds((ICollection<ElementId>)hashSet.ToList());
					int num = hashSet.Count - list.Count;
					handler.SetStatus("Picked " + list.Count + " element(s)" + ((num > 0) ? (" and added " + num + " similar element(s)") : "") + ". Enter a set name, then click Save Selection.");
				}
				catch (OperationCanceledException)
				{
					handler.SetStatus("Picking cancelled. The saved selections were not changed.");
				}
				finally
				{
					if (!form.IsDisposed)
					{
						form.Show();
						form.Activate();
					}
				}
			});
		});
		AddSavedSelectionFileActions(sets, saved, setName, handler);
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			if (tabs.SelectedTab == sets.Parent)
			{
				refresh();
			}
		};
		AddSelectionRulesTab(tabs, handler);
	}

	private static IEnumerable<Element> Candidates(UIDocument ui, bool entire)
	{
		//IL_004b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0051: Expected Obj, but got Unknown
		if (!entire && !CanReadView(ui.Document, ui.ActiveView))
		{
			throw new InvalidOperationException("This view cannot be searched. Choose Entire project or switch views.");
		}
		FilteredElementCollector val = (entire ? new FilteredElementCollector(ui.Document) : new FilteredElementCollector(ui.Document, ((Element)ui.ActiveView).Id));
		return ((IEnumerable<Element>)val.WhereElementIsNotElementType()).Where((Element element) => element.Category != null && !(element is RevitLinkInstance));
	}

	private static IEnumerable<SelectionCandidate> CandidateTargets(UIDocument ui, bool entire, bool includeLinks)
	{
		foreach (Element element in Candidates(ui, entire))
		{
			yield return new SelectionCandidate
			{
				Element = element,
				Reference = new Reference(element),
				HostId = element.Id
			};
		}
		if (!includeLinks)
		{
			yield break;
		}
		if (!entire && !CanReadView(ui.Document, ui.ActiveView))
		{
			throw new InvalidOperationException("This view cannot be searched. Choose Entire project or switch views.");
		}
		foreach (RevitLinkInstance link in ((IEnumerable)new FilteredElementCollector(ui.Document).OfClass(typeof(RevitLinkInstance))).Cast<RevitLinkInstance>())
		{
			Document linkDocument = link.GetLinkDocument();
			if (linkDocument == null)
			{
				continue;
			}
			IEnumerable<Element> linkedElements = (IEnumerable<Element>)(entire ? new FilteredElementCollector(linkDocument).WhereElementIsNotElementType() : new FilteredElementCollector(ui.Document, ((Element)ui.ActiveView).Id, ((Element)link).Id).WhereElementIsNotElementType());
			foreach (Element element2 in linkedElements)
			{
				if (element2 != null && element2.Category != null && !(element2 is RevitLinkInstance))
				{
					Reference reference;
					try
					{
						reference = new Reference(element2).CreateLinkReference(link);
					}
					catch
					{
						continue;
					}
					yield return new SelectionCandidate
					{
						Element = element2,
						Reference = reference,
						HostId = ((Element)link).Id,
						IsLinked = true
					};
				}
			}
		}
	}

	private static void SelectCandidateMatches(UIDocument ui, IEnumerable<SelectionCandidate> matches, PickerHandler handler)
	{
		List<SelectionCandidate> list = (from candidate in matches
			group candidate by candidate.Key into @group
			select @group.First()).ToList();
		if (list.Count == 0)
		{
			handler.SetStatus("No elements matched the rule.");
			return;
		}
		ui.Selection.SetReferences((IList<Reference>)list.Select((SelectionCandidate candidate) => candidate.Reference).ToList());
		int num = list.Count((SelectionCandidate candidate) => candidate.IsLinked);
		handler.SetStatus(list.Count + " matching element(s) selected in Revit" + ((num > 0) ? (", including " + num + " linked element(s).") : "."));
	}

	private static List<SelectionCandidate> CurrentSelectionCandidates(UIDocument ui)
	{
		//IL_0166: Unknown result type (might be due to invalid IL or missing references)
		//IL_0170: Expected Obj, but got Unknown
		Dictionary<string, SelectionCandidate> dictionary = new Dictionary<string, SelectionCandidate>();
		foreach (Reference reference in ui.Selection.GetReferences())
		{
			try
			{
				bool flag = reference.LinkedElementId != ElementId.InvalidElementId;
				ElementId elementId;
				Element val3;
				if (flag)
				{
					elementId = reference.ElementId;
					Element element = ui.Document.GetElement(elementId);
					RevitLinkInstance val2 = (RevitLinkInstance)(object)((element is RevitLinkInstance) ? element : null);
					object obj;
					if (val2 == null)
					{
						obj = null;
					}
					else
					{
						Document linkDocument = val2.GetLinkDocument();
						obj = ((linkDocument != null) ? linkDocument.GetElement(reference.LinkedElementId) : null);
					}
					val3 = (Element)obj;
					if (val3 != null)
					{
						goto IL_00b4;
					}
				}
				else
				{
					elementId = reference.ElementId;
					val3 = ui.Document.GetElement(elementId);
					if (val3 != null)
					{
						goto IL_00b4;
					}
				}
				goto end_IL_0026;
				IL_00b4:
				SelectionCandidate selectionCandidate = new SelectionCandidate
				{
					Element = val3,
					Reference = reference,
					HostId = elementId,
					IsLinked = flag
				};
				dictionary[selectionCandidate.Key] = selectionCandidate;
				end_IL_0026:;
			}
			catch
			{
			}
		}
		foreach (ElementId elementId2 in ui.Selection.GetElementIds())
		{
			Element element2 = ui.Document.GetElement(elementId2);
			if (element2 != null && !(element2 is RevitLinkInstance))
			{
				SelectionCandidate selectionCandidate2 = new SelectionCandidate
				{
					Element = element2,
					Reference = new Reference(element2),
					HostId = elementId2
				};
				if (!dictionary.ContainsKey(selectionCandidate2.Key))
				{
					dictionary[selectionCandidate2.Key] = selectionCandidate2;
				}
			}
		}
		return dictionary.Values.ToList();
	}

	private static void SetCandidateSelection(UIDocument ui, IEnumerable<SelectionCandidate> candidates)
	{
		ui.Selection.SetReferences((IList<Reference>)(from candidate in candidates
			group candidate by candidate.Key into @group
			select @group.First() into candidate
			select candidate.Reference).ToList());
	}

	private static ElementId SimilarKey(Element element, int criterion)
	{
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Expected Obj, but got Unknown
		if (element == null)
		{
			return null;
		}
		switch (criterion)
		{
		case 0:
			return element.GetTypeId();
		case 2:
		{
			Category category = element.Category;
			return (category != null) ? category.Id : null;
		}
		case 3:
			return element.LevelId;
		case 4:
			return new ElementId((long)element.WorksetId.IntegerValue);
		default:
		{
			ElementId typeId = element.GetTypeId();
			object result;
			if (!(typeId != ElementId.InvalidElementId) || !(typeId != (ElementId)null))
			{
				result = null;
			}
			else
			{
				Element element2 = element.Document.GetElement(typeId);
				Element obj = ((element2 is FamilySymbol) ? element2 : null);
				if (obj == null)
				{
					result = null;
				}
				else
				{
					Family family = ((FamilySymbol)obj).Family;
					result = ((family != null) ? ((Element)family).Id : null);
				}
			}
			return (ElementId)result;
		}
		}
	}

	private static string SimilarSearchKey(Element element, int criterion)
	{
		if (element == null)
		{
			return null;
		}
		Category category = element.Category;
		string text = ((category != null) ? category.Name : null) ?? "";
		Element element2 = element.Document.GetElement(element.GetTypeId());
		string text2 = ((element2 != null) ? element2.Name : null) ?? "";
		switch (criterion)
		{
		case 0:
		{
			Element obj4 = ((element2 is FamilySymbol) ? element2 : null);
			object obj5;
			if (obj4 == null)
			{
				obj5 = null;
			}
			else
			{
				Family family2 = ((FamilySymbol)obj4).Family;
				obj5 = ((family2 != null) ? ((Element)family2).Name : null);
			}
			if (obj5 == null)
			{
				obj5 = "";
			}
			string text4 = (string)obj5;
			return text + "|" + text4 + "|" + text2;
		}
		case 1:
		{
			Element obj2 = ((element2 is FamilySymbol) ? element2 : null);
			object obj3;
			if (obj2 == null)
			{
				obj3 = null;
			}
			else
			{
				Family family = ((FamilySymbol)obj2).Family;
				obj3 = ((family != null) ? ((Element)family).Name : null);
			}
			string text3 = (string)obj3;
			return text + "|" + ((!string.IsNullOrWhiteSpace(text3)) ? text3 : text2);
		}
		case 2:
			return text;
		case 3:
		{
			Element element3 = element.Document.GetElement(element.LevelId);
			Level val = (Level)(object)((element3 is Level) ? element3 : null);
			return (val != null) ? ((Element)val).Name : null;
		}
		case 4:
			try
			{
				return ((WorksetPreview)element.Document.GetWorksetTable().GetWorkset(element.WorksetId)).Name;
			}
			catch
			{
				return null;
			}
		default:
			return null;
		}
	}

	private static HashSet<string> MaterialKeys(Element element)
	{
		HashSet<string> hashSet = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
		if (element == null)
		{
			return hashSet;
		}
		foreach (ElementId item in element.GetMaterialIds(false).Concat(element.GetMaterialIds(true)))
		{
			Element element2 = element.Document.GetElement(item);
			Material val2 = (Material)(object)((element2 is Material) ? element2 : null);
			if (val2 != null && !string.IsNullOrWhiteSpace(((Element)val2).Name))
			{
				hashSet.Add(((Element)val2).Name);
			}
		}
		return hashSet;
	}

	private static string ParameterDisplay(Parameter parameter, Document doc)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Invalid comparison between Unknown and I4
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_003d: Invalid comparison between Unknown and I4
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0063: Invalid comparison between Unknown and I4
		if ((int)parameter.StorageType == 3)
		{
			return parameter.AsString() ?? "";
		}
		string text = parameter.AsValueString();
		if (text != null)
		{
			return text;
		}
		if ((int)parameter.StorageType == 1)
		{
			return parameter.AsInteger().ToString(CultureInfo.CurrentCulture);
		}
		if ((int)parameter.StorageType == 4)
		{
			ElementId val = parameter.AsElementId();
			Element element = doc.GetElement(val);
			return ((element != null) ? element.Name : null) ?? val.Value.ToString(CultureInfo.InvariantCulture);
		}
		return "";
	}

	private static void SelectMatches(UIDocument ui, IEnumerable<Element> matches, PickerHandler handler)
	{
		List<ElementId> list = matches.Select((Element element) => element.Id).Distinct().ToList();
		if (list.Count == 0)
		{
			handler.SetStatus("No elements matched the rule.");
			return;
		}
		ui.Selection.SetElementIds((ICollection<ElementId>)list);
		handler.SetStatus(list.Count + " matching element(s) selected in Revit.");
	}

	private static IEnumerable<SelectionFilterElement> SelectionSets(Document doc)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		return ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(SelectionFilterElement))).Cast<SelectionFilterElement>();
	}

	private static void PopulateSets(ComboBox list, Document doc, string selected)
	{
		string[] array = LocalSelectionNames(doc);
		list.Tag = null;
		list.BeginUpdate();
		try
		{
			list.Items.Clear();
			ComboBox.ObjectCollection items = list.Items;
			object[] items2 = array;
			items.AddRange(items2);
			if (array.Length != 0)
			{
				list.SelectedIndex = Math.Max(0, Array.IndexOf(array, selected));
			}
		}
		finally
		{
			list.EndUpdate();
		}
	}

	private static Panel SelectionCard(TabControl tabs, string title, string description)
	{
		TabPage tabPage = new TabPage(title)
		{
			BackColor = Back,
			Padding = new Padding(8)
		};
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Color.White,
			BorderStyle = BorderStyle.FixedSingle,
			AutoScroll = true
		};
		Label value = new Label
		{
			Text = title,
			Left = 20,
			Top = 14,
			AutoSize = true,
			Font = new Font("Segoe UI", 9f, FontStyle.Bold),
			ForeColor = Ink
		};
		Label value2 = new Label
		{
			Text = description,
			Left = 20,
			Top = 37,
			AutoSize = true,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Muted
		};
		panel.Controls.Add(value);
		panel.Controls.Add(value2);
		tabPage.Controls.Add(panel);
		tabs.TabPages.Add(tabPage);
		return panel;
	}

	private static void PlaceLinkOption(Panel card, CheckBox option, Control alignWith = null)
	{
		card.SizeChanged += (object sender, EventArgs args) =>
		{
			Layout();
		};
		if (alignWith is Label description)
		{
			option.Font = description.Font;
			option.TextAlign = ContentAlignment.MiddleLeft;
			option.CheckAlign = ContentAlignment.MiddleLeft;
			description.FontChanged += (sender, args) =>
			{
				option.Font = description.Font;
				Layout();
			};
			description.SizeChanged += (sender, args) => Layout();
			description.LocationChanged += (sender, args) => Layout();
		}
		Layout();
		void Layout()
		{
			if (!card.IsDisposed && !option.IsDisposed)
			{
				int val = TextRenderer.MeasureText(option.Text, option.Font).Width + 22;
				int val2 = Math.Max(1, card.ClientSize.Width - 24);
				option.Width = Math.Min(val, val2);
				option.Height = 24;
				option.Left = Math.Max(12, card.ClientSize.Width - option.Width - 6);
				option.Top = alignWith == null ? 34 : alignWith.Top + (alignWith.Height - option.Height) / 2;
			}
		}
	}

	private static ComboBox Choices(params string[] items)
	{
		ComboBox comboBox = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(255, 245, 215)
		};
		comboBox.Items.AddRange(items);
		if (items.Length != 0)
		{
			comboBox.SelectedIndex = 0;
		}
		return comboBox;
	}

	private static void AddField(Panel panel, string text, Control control, int y)
	{
		Label label = new Label
		{
			Text = text,
			Left = 20,
			Top = y + 3,
			AutoSize = true,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink
		};
		control.SetBounds(155, y, 310, 26);
		control.Font = label.Font;
		control.AccessibleName = text;
		panel.Controls.Add(label);
		panel.Controls.Add(control);
	}

	private static Button AddAction(Panel panel, string text, int y, Action action, int left = 20)
	{
		Button button = MakeButton(text, 150, primary: true);
		button.Left = left;
		button.Top = y;
		button.Click += (object sender, EventArgs args) =>
		{
			action();
		};
		panel.Controls.Add(button);
		return button;
	}

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(IntPtr hWnd);

	public static void Run(UIDocument ui, string requestedAction)
	{
		//IL_073c: Unknown result type (might be due to invalid IL or missing references)
		if (ui == null || ui.Document == null)
		{
			return;
		}
		if (current != null && !current.IsDisposed)
		{
			if (((object)ui.Document).Equals((object)currentProject))
			{
				current.Show();
				current.Activate();
				return;
			}
			current.Close();
		}
		try
		{
			List<RowData> categoryRows = ReadCategories(ui.Document, ui.ActiveView);
			List<RowData> familyRows = ReadFamilyTypes(ui.Document, ui.ActiveView);
			Type type = FindActionsType();
			Type type2 = type?.GetNestedType("BIMlifyForm", BindingFlags.NonPublic);
			Form form = ((type2 == null) ? new Form() : (Activator.CreateInstance(type2, nonPublic: true) as Form));
			if (form == null)
			{
				form = new Form();
			}
			form.Text = "BIMlify — Category Select";
			form.Width = 1080;
			form.Height = 720;
			form.MinimumSize = new Size(980, 640);
			Form dashboardOwner = null;
			List<Form> dashboardWindowsToRestore = new List<Form>();
			EventHandler keepDashboardHidden = (object sender, EventArgs args) =>
			{
				if (sender is Form { IsDisposed: false, Visible: not false } form3 && current == form && !form.IsDisposed)
				{
					form3.Hide();
				}
			};
			try
			{
				dashboardOwner = Type.GetType("BIMlify.CleanerUi.DashboardEnhancements, BIMlify.CleanerUi", throwOnError: false)?.GetProperty("DashboardWindow", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(null, null) as Form;
				if (dashboardOwner != null && dashboardOwner.IsDisposed)
				{
					dashboardOwner = null;
				}
			}
			catch
			{
				dashboardOwner = null;
			}
			if (dashboardOwner == null)
			{
				try
				{
					dashboardOwner = type?.GetField("dashboardWindow", BindingFlags.Static | BindingFlags.NonPublic)?.GetValue(null) as Form;
					if (dashboardOwner != null && dashboardOwner.IsDisposed)
					{
						dashboardOwner = null;
					}
				}
				catch
				{
					dashboardOwner = null;
				}
			}
			form.ShowInTaskbar = false;
			form.StartPosition = FormStartPosition.CenterScreen;
			if (dashboardOwner != null && dashboardOwner.WindowState == FormWindowState.Normal)
			{
				Rectangle workingArea = Screen.FromControl(dashboardOwner).WorkingArea;
				form.StartPosition = FormStartPosition.Manual;
				form.Location = new Point(Math.Max(workingArea.Left, Math.Min(dashboardOwner.Left, workingArea.Right - form.Width)), Math.Max(workingArea.Top, Math.Min(dashboardOwner.Top, workingArea.Bottom - form.Height)));
			}
			form.ShowIcon = false;
			form.MaximizeBox = true;
			form.MinimizeBox = true;
			form.AutoScaleMode = AutoScaleMode.Dpi;
			form.BackColor = Back;
			form.ForeColor = Ink;
			form.Font = new Font("Segoe UI", 9f);
			try
			{
				type.GetMethod("UseSmoothCorners", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)?.Invoke(null, new object[1] { form });
			}
			catch
			{
			}
			PickerHandler handler = new PickerHandler(form, ui.Document, ui.ActiveView);
			form.FormClosing += (object sender, FormClosingEventArgs args) =>
			{
				if (handler.Busy)
				{
					args.Cancel = true;
				}
			};
			DataGridView dataGridView = BuildWindow(form, categoryRows, familyRows, requestedAction, handler);
			try
			{
				type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo x) => x.Name == "AddWindowSidebar")?.Invoke(null, new object[3] { form, false, null });
				Control control = form.Controls.Cast<Control>().FirstOrDefault((Control c) => string.Equals(c.GetType().Name, "BIMlifySidebar", StringComparison.Ordinal));
				if (control != null)
				{
					Panel panel = new Panel
					{
						Left = Math.Max(0, control.Right - 1),
						Top = 0,
						Width = 1,
						Height = form.ClientSize.Height,
						Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left),
						BackColor = Color.FromArgb(246, 240, 222),
						TabStop = false,
						Enabled = false
					};
					form.Controls.Add(panel);
					panel.BringToFront();
				}
			}
			catch
			{
			}
			Document sourceProject = ui.Document;
			UIApplication application = ui.Application;
			EventHandler<ViewActivatedEventArgs> eventHandler = (object sender, ViewActivatedEventArgs args) =>
			{
				if (!form.IsDisposed && args.CurrentActiveView != null && !((object)((Element)args.CurrentActiveView).Document).Equals((object)sourceProject) && form.IsHandleCreated)
				{
					form.BeginInvoke((Action)(() =>
					{
						if (!form.IsDisposed)
						{
							Document val = sourceProject;
							UIDocument activeUIDocument = application.ActiveUIDocument;
							if (!((object)val).Equals((object)((activeUIDocument != null) ? activeUIDocument.Document : null)))
							{
								form.Close();
							}
						}
					}));
				}
			};
			form.FormClosed += (object s, FormClosedEventArgs e2) =>
			{
				handler.Dispose();
				if (current == form)
				{
					current = null;
					currentProject = null;
				}
				try
				{
					Form[] array = dashboardWindowsToRestore.ToArray();
					foreach (Form form3 in array)
					{
						if (form3 != null && !form3.IsDisposed)
						{
							form3.VisibleChanged -= keepDashboardHidden;
							if (form3.WindowState == FormWindowState.Minimized)
							{
								form3.WindowState = FormWindowState.Normal;
							}
							if (!form3.Visible)
							{
								form3.Show();
							}
						}
					}
					if (dashboardOwner != null && !dashboardOwner.IsDisposed)
					{
						dashboardOwner.Activate();
					}
				}
				catch
				{
				}
			};
			dashboardWindowsToRestore.AddRange((from Form candidate in Application.OpenForms
				where candidate != form && !candidate.IsDisposed && candidate.Visible && (string.Equals(candidate.Text, "BIMlify", StringComparison.OrdinalIgnoreCase) || string.Equals(candidate.Tag as string, "dashboard_modeless", StringComparison.OrdinalIgnoreCase))
				select candidate).ToArray());
			if (dashboardOwner != null && !dashboardWindowsToRestore.Contains(dashboardOwner))
			{
				dashboardWindowsToRestore.Add(dashboardOwner);
			}
			try
			{
				IntPtr mainWindowHandle = ui.Application.MainWindowHandle;
				if (mainWindowHandle != IntPtr.Zero)
				{
					form.Show(new RevitWindow(mainWindowHandle));
				}
				else
				{
					form.Show();
				}
				if (form.IsDisposed)
				{
					return;
				}
				current = form;
				currentProject = sourceProject;
				foreach (Form item in dashboardWindowsToRestore)
				{
					if (!item.IsDisposed)
					{
						item.VisibleChanged += keepDashboardHidden;
						if (item.Visible)
						{
							item.Hide();
						}
					}
				}
				form.Activate();
			}
			catch
			{
				if (!form.IsDisposed)
				{
					if (form.Visible)
					{
						form.Close();
					}
					else
					{
						handler.Dispose();
						form.Dispose();
					}
				}
				throw;
			}
		}
		catch (Exception e)
		{
			TaskDialog.Show("Category Select", "Could not open Category Select.\n\n" + Unwrap(e).Message);
		}
	}

	private static IEnumerable<Control> AllControls(Control root)
	{
		yield return root;
		foreach (Control child in root.Controls)
		{
			foreach (Control item in AllControls(child))
			{
				yield return item;
			}
		}
	}

	private static DataGridView BuildWindow(Form form, List<RowData> categoryRows, List<RowData> familyRows, string requestedAction, PickerHandler handler)
	{
		Panel panel = new Panel
		{
			Dock = DockStyle.Top,
			Height = 128,
			BackColor = Color.FromArgb(247, 247, 245),
			Padding = new Padding(18, 10, 18, 6)
		};
		Label value = new Label
		{
			Left = 18,
			Top = 10,
			Width = 520,
			Height = 25,
			Text = "Select or Isolate Categories",
			Font = new Font("Segoe UI", 10f, FontStyle.Bold),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		Label description = new Label
		{
			Left = 18,
			Top = 38,
			Width = 760,
			Height = 24,
			Text = "Select elements or isolate matching instances. You can continue working in Revit while this window stays open.",
			Font = new Font("Segoe UI", 8f),
			ForeColor = Muted,
			TextAlign = ContentAlignment.MiddleLeft
		};
		panel.Controls.Add(value);
		panel.Controls.Add(description);
		panel.Resize += (object s, EventArgs e) =>
		{
			description.Width = Math.Max(360, Math.Min(760, panel.ClientSize.Width - 190));
		};
		AddLogo(panel);
		MethodInfo methodInfo = FindActionsType()?.GetMethod("AddYellowPanelAccent", BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		if (methodInfo != null)
		{
			methodInfo.Invoke(null, new object[3]
			{
				panel,
				Color.FromArgb(214, 171, 61),
				false
			});
		}
		Panel filters = new Panel
		{
			Dock = DockStyle.Top,
			Height = 44,
			BackColor = Back,
			Padding = new Padding(14, 6, 14, 5)
		};
		Label searchLabel = new Label
		{
			Text = "Search",
			AutoSize = false,
			Height = 30,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		TextBox search = new TextBox
		{
			Height = 26,
			BorderStyle = BorderStyle.FixedSingle,
			BackColor = Color.White,
			ForeColor = Ink,
			Font = new Font("Segoe UI", 8.5f)
		};
		SearchGlyph.Attach(search);
		Label modeLabel = new Label
		{
			Text = "Filter by",
			AutoSize = false,
			Height = 30,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		ComboBox mode = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.White,
			ForeColor = Ink,
			Font = new Font("Segoe UI", 8.5f)
		};
		mode.Items.AddRange(new object[2] { "Category", "Family / Type" });
		mode.SelectedIndex = 0;
		Label typeLabel = new Label
		{
			Text = "Category type",
			AutoSize = false,
			Height = 30,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		ComboBox categoryType = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.White,
			ForeColor = Ink,
			Font = new Font("Segoe UI", 8.5f)
		};
		categoryType.Items.AddRange(new object[3] { "All types", "Model", "Annotation" });
		categoryType.SelectedIndex = 0;
		Label itemLabel = new Label
		{
			Text = "Category",
			AutoSize = false,
			Height = 30,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		ComboBox itemFilter = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.White,
			ForeColor = Ink,
			Font = new Font("Segoe UI", 8.5f)
		};
		CheckBox includeLinks = new CheckBox
		{
			Text = "Include loaded links",
			AutoSize = false,
			Height = 30,
			Width = 165,
			ForeColor = Ink,
			Font = new Font("Segoe UI", 8.5f),
			TextAlign = ContentAlignment.MiddleLeft,
			Checked = false
		};
		filters.Controls.AddRange(new Control[9] { searchLabel, search, modeLabel, mode, typeLabel, categoryType, itemLabel, itemFilter, includeLinks });
		Action layoutFilters = () =>
		{
			int left = filters.Padding.Left;
			if (filters.Height != 78)
			{
				filters.Height = 78;
			}
			int num = filters.ClientSize.Width - filters.Padding.Right;
			int num2 = 6;
			int num3 = 44;
			int num4 = 174;
			int num5 = Math.Max(left, num - num4 + 6);
			includeLinks.SetBounds(num5, num2, num4, 30);
			int num6 = 132;
			int num7 = 62;
			int num8 = Math.Max(left + 52 + 8 + 100 + 8 + num7 + 8, num5 - 8 - num6);
			mode.SetBounds(num8, num2 + 2, Math.Max(100, Math.Min(num6, num5 - 8 - num8)), 25);
			modeLabel.SetBounds(Math.Max(left + 52 + 8 + 100 + 8, num8 - 8 - num7), num2, num8 - 8 - Math.Max(left + 52 + 8 + 100 + 8, num8 - 8 - num7), 30);
			int num9 = left + 62 + 8;
			int num10 = modeLabel.Left - 8;
			searchLabel.SetBounds(left, num2, 62, 30);
			search.SetBounds(num9, num2 + 2, Math.Max(1, num10 - num9), 25);
			int num11 = Math.Max(120, (num - left - 176 - 20) / 2);
			typeLabel.SetBounds(left, num3, 86, 30);
			int num12 = left + 86 + 6;
			categoryType.SetBounds(num12, num3 + 2, num11, 25);
			int num13 = num12 + num11 + 20;
			itemLabel.SetBounds(num13, num3, 58, 30);
			int x = num13 + 58 + 6;
			itemFilter.SetBounds(x, num3 + 2, num11, 25);
		};
		filters.Resize += (object s, EventArgs e) =>
		{
			layoutFilters();
		};
		layoutFilters();
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Back,
			Padding = new Padding(14, 10, 14, 10)
		};
		DataGridView grid = new DataGridView
		{
			Dock = DockStyle.Fill,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			AllowUserToResizeRows = false,
			RowHeadersVisible = false,
			AutoGenerateColumns = false,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			MultiSelect = true,
			EditMode = DataGridViewEditMode.EditOnEnter,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			BackgroundColor = Color.White,
			BorderStyle = BorderStyle.None,
			GridColor = Color.FromArgb(220, 224, 229),
			EnableHeadersVisualStyles = false,
			Font = new Font("Segoe UI", 8.5f),
			RowTemplate = 
			{
				Height = 34
			}
		};
		grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(247, 247, 245);
		BIMlify.UiHeaderTheme.SetInk(grid.ColumnHeadersDefaultCellStyle, Ink);
		grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
		grid.ColumnHeadersHeight = 34;
		grid.DefaultCellStyle.BackColor = Color.White;
		grid.DefaultCellStyle.ForeColor = Ink;
		grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(252, 243, 218);
		grid.DefaultCellStyle.SelectionForeColor = Ink;
		grid.DefaultCellStyle.Padding = new Padding(4);
		grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 252);
		grid.AlternatingRowsDefaultCellStyle.ForeColor = Ink;
		grid.RowHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
		grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
		panel2.Controls.Add(grid);
		DataGridViewCheckBoxColumn dataGridViewCheckBoxColumn = new DataGridViewCheckBoxColumn();
		dataGridViewCheckBoxColumn.HeaderText = "Use";
		dataGridViewCheckBoxColumn.Width = 58;
		dataGridViewCheckBoxColumn.FillWeight = 8f;
		dataGridViewCheckBoxColumn.FlatStyle = FlatStyle.Standard;
		dataGridViewCheckBoxColumn.ThreeState = false;
		dataGridViewCheckBoxColumn.ValueType = typeof(bool);
		dataGridViewCheckBoxColumn.TrueValue = true;
		dataGridViewCheckBoxColumn.FalseValue = false;
		DataGridViewCheckBoxColumn dataGridViewCheckBoxColumn2 = dataGridViewCheckBoxColumn;
		dataGridViewCheckBoxColumn2.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
		grid.Columns.Add(dataGridViewCheckBoxColumn2);
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			HeaderText = "Category",
			ReadOnly = true,
			FillWeight = 40f
		});
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			HeaderText = "Type",
			ReadOnly = true,
			FillWeight = 18f
		});
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			HeaderText = "In view",
			ReadOnly = true,
			FillWeight = 12f
		});
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			HeaderText = "In project",
			ReadOnly = true,
			FillWeight = 14f
		});
		TabControl tabs = new TabControl
		{
			Dock = DockStyle.Fill,
			DrawMode = TabDrawMode.OwnerDrawFixed,
			SizeMode = TabSizeMode.Fixed,
			ItemSize = new Size(130, 32),
			Padding = new Point(12, 4),
			Font = new Font("Segoe UI", 8.3f),
			BackColor = Back
		};
		tabs.DrawItem += (object sender, DrawItemEventArgs args) =>
		{
			if (args.Index >= 0 && args.Index < tabs.TabPages.Count)
			{
				Rectangle bounds = args.Bounds;
				bool flag2 = tabs.SelectedIndex == args.Index;
				using (SolidBrush brush = new SolidBrush(flag2 ? Color.White : Color.FromArgb(222, 226, 231)))
				{
					args.Graphics.FillRectangle(brush, bounds);
				}
				using (Pen pen = new Pen(Color.FromArgb(161, 169, 178)))
				{
					args.Graphics.DrawRectangle(pen, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
				}
				using (Font font = new Font(tabs.Font, flag2 ? FontStyle.Bold : FontStyle.Regular))
				{
					TextRenderer.DrawText(args.Graphics, tabs.TabPages[args.Index].Text, font, Rectangle.Inflate(bounds, -6, -2), Color.FromArgb(67, 76, 86), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				if (flag2)
				{
					using (Pen pen2 = new Pen(Color.FromArgb(220, 177, 82), 2f))
					{
						args.Graphics.DrawLine(pen2, bounds.Left + 1, bounds.Bottom - 2, bounds.Right - 2, bounds.Bottom - 2);
					}
				}
			}
		};
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			tabs.Invalidate();
		};
		TabPage categoriesPage = new TabPage("Smart Selection")
		{
			BackColor = Back,
			Padding = new Padding(0)
		};
		TabPage tabPage = new TabPage("Select All Visible")
		{
			BackColor = Back,
			Padding = new Padding(0)
		};
		categoriesPage.Controls.Add(panel2);
		categoriesPage.Controls.Add(filters);
		Panel panel3 = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Back,
			Padding = new Padding(8)
		};
		Panel smartSelectionCard = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Color.White,
			Padding = new Padding(20)
		};
		smartSelectionCard.Paint += (object s, PaintEventArgs e) =>
		{
			using Pen pen = new Pen(Color.FromArgb(220, 224, 229), 1f);
			e.Graphics.DrawRectangle(pen, 0, 0, Math.Max(0, smartSelectionCard.Width - 1), Math.Max(0, smartSelectionCard.Height - 1));
		};
		Label value2 = new Label
		{
			Left = 20,
			Top = 18,
			Width = 520,
			Height = 24,
			Text = "Select All Visible",
			Font = new Font("Segoe UI", 9f, FontStyle.Bold),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		Label value3 = new Label
		{
			Left = 20,
			Top = 47,
			Width = 720,
			Height = 42,
			Text = "Selects model elements visible in the active Revit view. Hidden elements are not included.",
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Muted,
			TextAlign = ContentAlignment.TopLeft
		};
		CheckBox excludeAnnotations = new CheckBox
		{
			Left = 20,
			Top = 104,
			Width = 300,
			Height = 28,
			Text = "Exclude annotations",
			Checked = true,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		CheckBox includeVisibleLinks = new CheckBox
		{
			Left = 20,
			Top = 138,
			Width = 330,
			Height = 28,
			Text = "Include elements in links",
			Checked = false,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		Label label = new Label
		{
			Left = 20,
			Top = 180,
			Width = 720,
			Height = 40,
			Text = "The options above only affect this selection; they do not change Visibility/Graphics or the model.",
			Font = new Font("Segoe UI", 8f),
			ForeColor = Muted,
			TextAlign = ContentAlignment.TopLeft
		};
		Button button = MakeButton("Select All Visible", 150, primary: true);
		button.Left = 20;
		button.Top = label.Bottom + 16;
		button.Anchor = AnchorStyles.Top | AnchorStyles.Left;
		button.Click += (object s, EventArgs e) =>
		{
			handler.Queue("visible");
		};
		panel3.Controls.Add(smartSelectionCard);
		smartSelectionCard.Controls.Add(value2);
		smartSelectionCard.Controls.Add(value3);
		smartSelectionCard.Controls.Add(excludeAnnotations);
		smartSelectionCard.Controls.Add(includeVisibleLinks);
		smartSelectionCard.Controls.Add(label);
		smartSelectionCard.Controls.Add(button);
		button.BringToFront();
		tabPage.Controls.Add(panel3);
		tabs.TabPages.Add(categoriesPage);
		tabs.TabPages.Add(tabPage);
		AddAdvancedSelectionTabs(tabs, handler);
		foreach (TabPage tabPage4 in tabs.TabPages)
		{
			foreach (Label item2 in AllControls(tabPage4).OfType<Label>())
			{
				if (item2.Font.Bold && item2.Top < 80)
				{
					item2.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
					item2.ForeColor = Ink;
				}
				else if (item2.AutoSize && item2.Text.Length >= 24 && item2.Top < 80)
				{
					item2.Font = new Font("Segoe UI", 8f);
					item2.ForeColor = Muted;
				}
			}
		}
		bool tabFitQueued = false;
		tabs.SizeChanged += (sender, args) =>
		{
			if (tabFitQueued || !form.IsHandleCreated || form.IsDisposed || !form.Visible)
				return;
			tabFitQueued = true;
			form.BeginInvoke((Action)(() =>
			{
				tabFitQueued = false;
				FitSelectionTabs();
			}));
		};
		form.Shown += (object sender, EventArgs args) =>
		{
			form.BeginInvoke((Action)(() =>
			{
				FitSelectionTabs();
				ComboBox[] array = new ComboBox[3] { mode, categoryType, itemFilter };
				foreach (ComboBox comboBox in array)
				{
					comboBox.BackColor = Color.FromArgb(255, 245, 215);
				}
			}));
		};
		grid.CurrentCellDirtyStateChanged += (object s, EventArgs e) =>
		{
			if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewCheckBoxCell)
			{
				grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
				grid.EndEdit();
			}
		};
		grid.CellMouseUp += (object s, DataGridViewCellMouseEventArgs e) =>
		{
			if (e.RowIndex >= 0 && e.ColumnIndex == 0)
			{
				try
				{
					grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
					grid.EndEdit();
				}
				catch
				{
				}
			}
		};
		Panel panel4 = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 64,
			BackColor = Footer,
			Padding = new Padding(14, 8, 14, 8)
		};
		panel4.Paint += (object s, PaintEventArgs e) =>
		{
			using Pen pen = new Pen(Color.FromArgb(214, 171, 61), 1.35f);
			e.Graphics.DrawLine(pen, 0, panel4.Height - 2, panel4.Width, panel4.Height - 2);
		};
		Label count = new Label
		{
			Left = 14,
			Top = 13,
			Width = 205,
			Height = 18,
			Text = "0 selected | 0 in view",
			ForeColor = Muted,
			BackColor = Footer,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			RightToLeft = RightToLeft.No,
			AutoSize = false,
			AutoEllipsis = true,
			UseCompatibleTextRendering = false,
			UseMnemonic = false
		};
		Label label3 = new Label
		{
			Left = 14,
			Top = 31,
			Width = 590,
			Height = 18,
			Text = "Choose categories or family types, then select or isolate.",
			ForeColor = Muted,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			RightToLeft = RightToLeft.No
		};
		Button button2 = MakeButton("Select All", 96, primary: false);
		Button button3 = MakeButton("Clear Selection", 118, primary: false);
		Button select = MakeButton("Select", 96, primary: false);
		Button isolate = MakeButton("Isolate", 96, primary: true);
		Button button4 = MakeButton("Reset Isolate", 112, primary: false);
		Button button5 = MakeButton("Close", 96, primary: true);
		FlowLayoutPanel actionGroup = new FlowLayoutPanel
		{
			Left = 0,
			Top = 0,
			Width = 664,
			Height = 34,
			WrapContents = false,
			FlowDirection = FlowDirection.LeftToRight,
			RightToLeft = RightToLeft.No,
			BackColor = Footer,
			Margin = Padding.Empty,
			Padding = Padding.Empty
		};
		actionGroup.Controls.Add(button2);
		actionGroup.Controls.Add(button3);
		actionGroup.Controls.Add(isolate);
		actionGroup.Controls.Add(button4);
		actionGroup.Controls.Add(select);
		actionGroup.Controls.Add(button5);
		select.Enabled = false;
		Action layoutActionGroup = null;
		TabPage selectionRulesPage = tabs.TabPages.Cast<TabPage>().FirstOrDefault((TabPage page) => page.Text == "Selection Rules");
		Button applyRuleSelection = selectionRulesPage?.Tag as Button;
		if (applyRuleSelection != null)
		{
			applyRuleSelection.Text = "Apply Selection";
			applyRuleSelection.Width = Math.Max(128, TextRenderer.MeasureText(applyRuleSelection.Text, applyRuleSelection.Font).Width + 24);
			applyRuleSelection.Height = select.Height;
			applyRuleSelection.Visible = false;
			actionGroup.Controls.Add(applyRuleSelection);
			actionGroup.Controls.SetChildIndex(applyRuleSelection, actionGroup.Controls.GetChildIndex(button5));
		}
		isolate.Visible = requestedAction != "select";
		bool updatingFooterBounds = false;
		layoutActionGroup = () =>
		{
			if (updatingFooterBounds || !form.Visible || form.IsDisposed)
				return;
			updatingFooterBounds = true;
			try
			{
				int width = actionGroup.Controls.Cast<Control>().Where(control => control.Visible)
					.Sum(control => control.Width + control.Margin.Horizontal);
				var bounds = new Rectangle(Math.Max(0, panel4.ClientSize.Width - width - panel4.Padding.Right),
					Math.Max(0, (panel4.ClientSize.Height - actionGroup.Height) / 2), width, actionGroup.Height);
				if (actionGroup.Bounds != bounds)
					actionGroup.Bounds = bounds;
				int countWidth = Math.Max(0, bounds.Left - count.Left - 12);
				int statusWidth = Math.Max(0, bounds.Left - label3.Left - 12);
				if (count.Width != countWidth)
					count.Width = countWidth;
				if (label3.Width != statusWidth)
					label3.Width = statusWidth;
			}
			finally
			{
				updatingFooterBounds = false;
			}
		};
		Dictionary<TabPage, Button> tabActions = new Dictionary<TabPage, Button> { { tabPage, button } };
		foreach (TabPage tabPage5 in tabs.TabPages)
		{
			Button button6 = tabPage5.Controls.OfType<Panel>().SelectMany((Panel card) => card.Controls.OfType<Button>()).FirstOrDefault((Button candidate) => candidate.Text == "Select Similar" || candidate.Text == "Select Matches");
			if (button6 != null)
			{
				tabActions.Add(tabPage5, button6);
			}
		}
		foreach (Button value4 in tabActions.Values)
		{
			actionGroup.Controls.Add(value4);
			actionGroup.Controls.SetChildIndex(value4, value4 == button ? 0 : actionGroup.Controls.GetChildIndex(select));
			value4.Visible = false;
		}
		void UpdateFooter()
		{
			bool categories = tabs.SelectedTab == categoriesPage;
			button2.Visible = categories;
			select.Visible = tabs.SelectedTab != selectionRulesPage && requestedAction != "isolate";
			select.Enabled = categories && CheckedRows().Count > 0;
			if (applyRuleSelection != null)
				applyRuleSelection.Visible = tabs.SelectedTab == selectionRulesPage;
			foreach (KeyValuePair<TabPage, Button> tabAction in tabActions)
				tabAction.Value.Visible = tabs.SelectedTab == tabAction.Key;
			layoutActionGroup();
		}
		tabs.SelectedIndexChanged += (sender, args) => UpdateFooter();
		panel4.Resize += (object s, EventArgs e) =>
		{
			layoutActionGroup();
		};
		form.Shown += (object s, EventArgs e) =>
		{
			UpdateFooter();
		};
		layoutActionGroup();
		int actualSelectedCount = 0;
		bool bulkChecking = false;
		bool syncingRowSelection = false;
		Dictionary<DataGridViewRow, bool> selectionCheckState = new Dictionary<DataGridViewRow, bool>();
		handler.SelectionCountChanged += (int num) =>
		{
			actualSelectedCount = num;
			UpdateCount();
		};
		grid.SelectionChanged += (object sender, EventArgs args) =>
		{
			if (syncingRowSelection | bulkChecking)
			{
				return;
			}
			syncingRowSelection = true;
			try
			{
				HashSet<DataGridViewRow> hashSet = new HashSet<DataGridViewRow>(grid.SelectedRows.Cast<DataGridViewRow>());
				foreach (KeyValuePair<DataGridViewRow, bool> item4 in selectionCheckState.ToList())
				{
					if (!hashSet.Contains(item4.Key))
					{
						if (!item4.Value && !item4.Key.IsNewRow && item4.Key.Index >= 0 && item4.Key.Index < grid.Rows.Count)
						{
							item4.Key.Cells[0].Value = false;
						}
						selectionCheckState.Remove(item4.Key);
					}
				}
				foreach (DataGridViewRow item5 in hashSet)
				{
					if (!item5.IsNewRow && item5.Index >= 0 && item5.Index < grid.Rows.Count && !selectionCheckState.ContainsKey(item5))
					{
						bool flag2 = item5.Cells[0].Value != null && Convert.ToBoolean(item5.Cells[0].Value);
						selectionCheckState[item5] = flag2;
						if (!flag2)
						{
							item5.Cells[0].Value = true;
						}
					}
				}
			}
			finally
			{
				syncingRowSelection = false;
				UpdateCount();
			}
		};
		button2.Click += (object s, EventArgs e) =>
		{
			bulkChecking = true;
			foreach (DataGridViewRow item6 in (IEnumerable)grid.Rows)
			{
				if (item6.Visible)
				{
					item6.Cells[0].Value = true;
				}
			}
			bulkChecking = false;
			UpdateCount();
		};
		button3.Click += (object s, EventArgs e) =>
		{
			bulkChecking = true;
			grid.SuspendLayout();
			try
			{
				foreach (DataGridViewRow item7 in (IEnumerable)grid.Rows)
				{
					item7.Cells[0].Value = false;
				}
				grid.ClearSelection();
			}
			finally
			{
				bulkChecking = false;
				grid.ResumeLayout();
				UpdateCount();
			}
			handler.Queue("clear");
		};
		button5.Click += (object s, EventArgs e) =>
		{
			form.Close();
		};
		panel4.Controls.Add(count);
		panel4.Controls.Add(label3);
		panel4.Controls.Add(actionGroup);
		Panel panel5 = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Back,
			Padding = new Padding(35, 8, 10, 10)
		};
		panel5.Controls.Add(tabs);
		form.Controls.Add(panel5);
		form.Controls.Add(panel4);
		form.Controls.Add(panel);
		List<RowData> currentRows = new List<RowData>();
		search.TextChanged += (object s, EventArgs e) =>
		{
			ApplyFilter();
		};
		categoryType.SelectedIndexChanged += (object s, EventArgs e) =>
		{
			ApplyFilter();
		};
		itemFilter.SelectedIndexChanged += (object s, EventArgs e) =>
		{
			ApplyFilter();
		};
		mode.SelectedIndexChanged += (object s, EventArgs e) =>
		{
			ReloadRows();
		};
		includeLinks.CheckedChanged += (object s, EventArgs e) =>
		{
			ReloadRows();
		};
		grid.CellValueChanged += (object s, DataGridViewCellEventArgs e) =>
		{
			UpdateCount();
		};
		grid.RowsAdded += (object s, DataGridViewRowsAddedEventArgs e) =>
		{
			UpdateCount();
		};
		grid.RowsRemoved += (object s, DataGridViewRowsRemovedEventArgs e) =>
		{
			UpdateCount();
		};
		handler.SetSelectionProvider(() => tabs.SelectedTab == categoriesPage ? CheckedRows() : new List<RowData>(), () => mode.SelectedIndex == 1, () => includeLinks.Checked, label3, select, isolate);
		handler.SetVisibleSelectionProvider(() => excludeAnnotations.Checked, () => includeVisibleLinks.Checked, button);
		select.Click += (object s, EventArgs e) =>
		{
			handler.Queue("select");
		};
		isolate.Click += (object s, EventArgs e) =>
		{
			handler.Queue((tabs.SelectedTab == categoriesPage) ? "isolate" : "isolate-current");
		};
		button4.Click += (object s, EventArgs e) =>
		{
			handler.Queue("reset");
		};
		ReloadRows();
		return grid;
		void ApplyFilter()
		{
			string text = (search.Text ?? "").Trim();
			string text2 = ((categoryType.SelectedIndex <= 0) ? null : categoryType.SelectedItem.ToString());
			string text3 = ((itemFilter.SelectedIndex <= 0) ? null : itemFilter.SelectedItem.ToString());
			bool flag2 = mode.SelectedIndex == 1;
			foreach (DataGridViewRow item8 in (IEnumerable)grid.Rows)
			{
				RowData rowData = (RowData)item8.Tag;
				bool flag3 = flag2 || text2 == null || rowData.Type == text2;
				bool flag4 = text3 == null || rowData.FilterName == text3;
				bool flag5 = text.Length == 0 || rowData.Name.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0 || rowData.Type.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0 || rowData.Category.IndexOf(text, StringComparison.CurrentCultureIgnoreCase) >= 0;
				item8.Visible = flag3 & flag4 & flag5;
			}
		}
		List<RowData> CheckedRows()
		{
			return (from DataGridViewRow r in grid.Rows
				where r.Cells[0].Value != null && Convert.ToBoolean(r.Cells[0].Value)
				select (RowData)r.Tag).ToList();
		}
		void FitSelectionTabs()
		{
			if (!tabs.IsDisposed && tabs.TabCount != 0 && tabs.ClientSize.Width >= 1)
			{
				int num = Math.Max(1, (tabs.ClientSize.Width - 8) / tabs.TabCount);
				if (tabs.ItemSize.Width != num)
				{
					tabs.ItemSize = new Size(num, 32);
				}
			}
		}
		void ReloadRows()
		{
			bool flag2 = mode.SelectedIndex == 1;
			List<RowData> source = (flag2 ? familyRows : categoryRows);
			bool links = includeLinks.Checked;
			currentRows = source.Where((RowData r) => links || !r.IsLinked).ToList();
			categoryType.Enabled = !flag2;
			typeLabel.Enabled = !flag2;
			itemLabel.Text = (flag2 ? "Family / Type" : "Category");
			itemFilter.BeginUpdate();
			itemFilter.Items.Clear();
			itemFilter.Items.Add(flag2 ? "All family types" : "All categories");
			foreach (string item9 in (from r in currentRows
				select r.FilterName into x
				where !string.IsNullOrEmpty(x)
				select x).Distinct().OrderBy((string x) => x, StringComparer.CurrentCultureIgnoreCase))
			{
				itemFilter.Items.Add(item9);
			}
			itemFilter.SelectedIndex = 0;
			itemFilter.EndUpdate();
			bulkChecking = true;
			grid.SuspendLayout();
			try
			{
				grid.Rows.Clear();
				selectionCheckState.Clear();
				foreach (RowData item10 in currentRows)
				{
					int index = grid.Rows.Add(false, item10.Name, item10.Type, item10.InView, item10.InProject);
					grid.Rows[index].Tag = item10;
				}
				ApplyFilter();
			}
			finally
			{
				bulkChecking = false;
				grid.ResumeLayout();
			}
			UpdateCount();
		}
		void UpdateCount()
		{
			if (!bulkChecking)
			{
				List<RowData> list = CheckedRows();
				int num = list.Sum((RowData r) => r.InView);
				count.Text = actualSelectedCount + " selected in Revit | " + list.Count + " checked";
				select.Enabled = tabs.SelectedTab == categoriesPage && list.Count > 0;
				isolate.Enabled = true;
			}
		}
	}

	private static Button MakeButton(string text, int width, bool primary)
	{
		bool flag = string.Equals((text ?? string.Empty).Trim(), "Close", StringComparison.OrdinalIgnoreCase);
		Button button = null;
		try
		{
			Type type = FindActionsType()?.GetNestedType("GlassButton", BindingFlags.NonPublic);
			if (type != null)
			{
				button = Activator.CreateInstance(type, nonPublic: true) as Button;
			}
		}
		catch
		{
		}
		if (button == null)
		{
			button = new Button
			{
				FlatStyle = FlatStyle.Flat,
				Font = new Font("Segoe UI", 8.5f),
				BackColor = Color.FromArgb(216, 221, 227),
				ForeColor = Ink,
				UseVisualStyleBackColor = false
			};
			button.FlatAppearance.BorderColor = Color.FromArgb(132, 140, 147);
			button.FlatAppearance.BorderSize = 1;
			button.FlatAppearance.MouseOverBackColor = Color.FromArgb(247, 249, 251);
		}
		button.Text = text;
		button.Width = Math.Max(width, button.MinimumSize.Width);
		button.Height = 30;
		button.Margin = new Padding(4, 0, 4, 0);
		button.UseVisualStyleBackColor = false;
		PropertyInfo property = button.GetType().GetProperty("Primary", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
		if (property != null && property.CanWrite)
		{
			property.SetValue(button, primary | flag, null);
		}
		if (primary && !flag)
		{
			button.Name = "BIMlifyConfirmContinue";
		}
		if (flag)
		{
			button.DialogResult = DialogResult.Cancel;
		}
		return button;
	}

	private static void AddLogo(Panel header)
	{
		try
		{
			MethodInfo methodInfo = FindActionsType()?.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo x) => x.Name == "CreateBrandLockup" && x.GetParameters().Length == 2);
			if (methodInfo == null)
			{
				return;
			}
			object obj = methodInfo.Invoke(null, new object[2] { header.BackColor, null });
			Control control = obj as Control;
			if (control == null)
			{
				return;
			}
			header.Controls.Add(control);
			control.Dock = DockStyle.Right;
			control.BringToFront();
		}
		catch
		{
		}
	}

	private static Type FindActionsType()
	{
		return (from a in AppDomain.CurrentDomain.GetAssemblies()
			select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null);
	}

	private static List<RowData> ReadCategories(Document doc, View view)
	{
		//IL_00de: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e5: Expected Obj, but got Unknown
		Type type = FindActionsType();
		MethodInfo methodInfo = type?.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo x) => x.Name == "BuildCategoryEntries");
		if (methodInfo == null)
		{
			throw new InvalidOperationException("Category data is unavailable in this BIMlify build.");
		}
		IEnumerable enumerable = methodInfo.Invoke(null, new object[2] { doc, view }) as IEnumerable;
		List<RowData> list = new List<RowData>();
		if (enumerable == null)
		{
			return list;
		}
		MethodInfo methodInfo2 = type.GetMethods(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).FirstOrDefault((MethodInfo x) => x.Name == "CategoryKey");
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			foreach (Category item2 in (CategoryNameMap)doc.Settings.Categories)
			{
				Category val = item2;
				if (methodInfo2?.Invoke(null, new object[1] { val }) is string item)
				{
					hashSet.Add(item);
				}
			}
		}
		catch
		{
		}
		foreach (object item3 in enumerable)
		{
			Type type2 = item3.GetType();
			string text = Read<string>(type2, item3, "Key");
			string text2 = Read<string>(type2, item3, "Name");
			list.Add(new RowData
			{
				Key = text,
				Name = text2,
				Category = text2,
				Type = Read<string>(type2, item3, "Type"),
				InView = Read<int>(type2, item3, "InView"),
				InProject = Read<int>(type2, item3, "InProject"),
				FilterName = text2,
				IsFamilyType = false,
				IsLinked = !hashSet.Contains(text)
			});
		}
		return list;
	}

	private static List<RowData> ReadFamilyTypes(Document doc, View view)
	{
		//IL_00bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_014c: Unknown result type (might be due to invalid IL or missing references)
		Dictionary<string, RowData> map = new Dictionary<string, RowData>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, int> projectCounts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		Action<Document, string> action = (Document source, string prefix) =>
		{
			//IL_0004: Unknown result type (might be due to invalid IL or missing references)
			try
			{
				foreach (Element item in new FilteredElementCollector(source).WhereElementIsNotElementType())
				{
					try
					{
						ElementId typeId = item.GetTypeId();
						if (!(typeId == (ElementId)null) && !(typeId == ElementId.InvalidElementId) && source.GetElement(typeId) is FamilySymbol)
						{
							string key = prefix + "|" + typeId.Value;
							projectCounts[key] = ((!projectCounts.TryGetValue(key, out var value)) ? 1 : (value + 1));
						}
					}
					catch
					{
					}
				}
			}
			catch
			{
			}
		};
		action(doc, "H");
		Action<Element, Document, long, string, bool> action2 = (Element e, Document source, long linkId, string linkName, bool linked) =>
		{
			//IL_003f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0045: Expected Obj, but got Unknown
			try
			{
				ElementId typeId = e.GetTypeId();
				if (!(typeId == (ElementId)null) && !(typeId == ElementId.InvalidElementId))
				{
					Element element = source.GetElement(typeId);
					FamilySymbol val2 = (FamilySymbol)((element is FamilySymbol) ? element : null);
					if (val2 != null)
					{
						string text = ((val2.Family == null) ? "Family" : ((Element)val2.Family).Name);
						string category = ((((Element)val2).Category == null) ? "" : ((Element)val2).Category.Name);
						string text2 = (linked ? ("L" + linkId) : "H");
						string key = text2 + "|" + typeId.Value;
						projectCounts.TryGetValue(key, out var value);
						if (!map.TryGetValue(key, out var value2))
						{
							value2 = new RowData
							{
								Key = key,
								Name = text + " | " + ((Element)val2).Name + (linked ? (" — " + linkName) : ""),
								Type = "Family / Type",
								Category = category,
								FilterName = text + " | " + ((Element)val2).Name + (linked ? (" — " + linkName) : ""),
								TypeId = typeId.Value,
								LinkInstanceId = linkId,
								IsLinked = linked,
								IsFamilyType = true,
								InProject = value
							};
							map.Add(key, value2);
						}
						if (CanReadView(doc, view))
						{
							value2.InView++;
						}
					}
				}
			}
			catch
			{
			}
		};
		foreach (Element item2 in SelectionCollector(doc, view).WhereElementIsNotElementType())
		{
			action2(item2, doc, 0L, "", arg5: false);
		}
		foreach (RevitLinkInstance item3 in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance))).Cast<RevitLinkInstance>())
		{
			try
			{
				Document linkDocument = item3.GetLinkDocument();
				if (linkDocument == null)
				{
					continue;
				}
				string arg2 = "L" + ((Element)item3).Id.Value;
				action(linkDocument, arg2);
				foreach (Element item4 in new FilteredElementCollector(doc, ((Element)view).Id, ((Element)item3).Id).WhereElementIsNotElementType())
				{
					action2(item4, linkDocument, ((Element)item3).Id.Value, ((Element)item3).Name, arg5: true);
				}
			}
			catch
			{
			}
		}
		return map.Values.OrderBy((RowData x) => x.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	private static T Read<T>(Type t, object o, string name)
	{
		FieldInfo field = t.GetField(name, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
		return (field != null && field.GetValue(o) is T val) ? val : default(T);
	}

	private static bool CanReadView(Document doc, View view)
	{
		return view != null && !view.IsTemplate && FilteredElementCollector.IsViewValidForElementIteration(doc, ((Element)view).Id);
	}

	private static FilteredElementCollector SelectionCollector(Document doc, View view)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_000a: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Expected Obj, but got Unknown
		return CanReadView(doc, view) ? new FilteredElementCollector(doc, ((Element)view).Id) : new FilteredElementCollector(doc);
	}

	private static Exception Unwrap(Exception e)
	{
		return (e is TargetInvocationException && e.InnerException != null) ? e.InnerException : e;
	}

	private static string LibraryHash(string text)
	{
		using SHA256 sHA = SHA256.Create();
		return BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").Substring(0, 32);
	}

	private static string SelectionProjectKey(Document doc)
	{
		string pathName = doc.PathName;
		if (string.IsNullOrWhiteSpace(pathName))
		{
			throw new InvalidOperationException("Save this project file before using its local selection library.");
		}
		return LibraryHash(((Element)doc.ProjectInformation).UniqueId + "|" + pathName.Replace('/', '\\').ToUpperInvariant());
	}

	private static string SelectionLibraryFolder(Document doc)
	{
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "SelectionLibrary", SelectionProjectKey(doc));
	}

	private static string SelectionLibraryFile(Document doc, string name)
	{
		return Path.Combine(SelectionLibraryFolder(doc), LibraryHash(name.Trim().ToUpperInvariant()) + ".xml");
	}

	private static XElement ReadSelectionXml(string path)
	{
		using XmlReader reader = XmlReader.Create(path, new XmlReaderSettings
		{
			DtdProcessing = DtdProcessing.Prohibit,
			XmlResolver = null,
			MaxCharactersInDocument = 10000000L
		});
		return XElement.Load(reader);
	}

	private static void WriteSelectionXml(string path, XElement data)
	{
		string directoryName = Path.GetDirectoryName(path);
		string text = Guid.NewGuid().ToString("N").Substring(0, 12);
		string text2 = Path.Combine(directoryName, ".bimlify-" + text + ".tmp");
		string text3 = Path.Combine(directoryName, ".bimlify-" + text + ".bak");
		bool flag = false;
		try
		{
			data.Save(text2);
			if (File.Exists(path))
			{
				File.Move(path, text3);
			}
			try
			{
				File.Move(text2, path);
				flag = true;
			}
			catch
			{
				if (File.Exists(text3) && !File.Exists(path))
				{
					File.Move(text3, path);
				}
				throw;
			}
		}
		finally
		{
			if (File.Exists(text2))
			{
				File.Delete(text2);
			}
			if (flag && File.Exists(text3))
			{
				File.Delete(text3);
			}
		}
	}

	private static SelectionFilterElement FindProjectSelection(Document doc, string name)
	{
		return SelectionSets(doc).FirstOrDefault((SelectionFilterElement set) => string.Equals(((Element)set).Name, name, StringComparison.OrdinalIgnoreCase));
	}

	private static void SaveLocalSelection(Document doc, string name, IEnumerable<ElementId> ids)
	{
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000d: Expected Obj, but got Unknown
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0040: Unknown result type (might be due to invalid IL or missing references)
		//IL_0046: Invalid comparison between Unknown and I4
		Transaction val = new Transaction(doc, "BIMlify — save selection");
		try
		{
			val.Start();
			SelectionFilterElement val2 = FindProjectSelection(doc, name) ?? SelectionFilterElement.Create(doc, name.Trim());
			val2.SetElementIds((ICollection<ElementId>)ids.Distinct().ToList());
			if ((int)val.Commit() != 3)
			{
				throw new InvalidOperationException("Revit could not save the selection set.");
			}
		}
		finally
		{
			((IDisposable)val)?.Dispose();
		}
	}

	private static XElement LoadLocalSelection(Document doc, string name)
	{
		SelectionFilterElement val = FindProjectSelection(doc, name);
		if (val != null)
		{
			return new XElement("BIMlifySelection", new XAttribute("Version", "2"), new XAttribute("Project", ((Element)doc.ProjectInformation).UniqueId), new XAttribute("ProjectFileKey", SelectionProjectKey(doc)), new XAttribute("Name", ((Element)val).Name), from id in val.GetElementIds()
				select doc.GetElement(id) into element
				where element != null
				select new XElement("Element", new XAttribute("UniqueId", element.UniqueId)));
		}
		string path = SelectionLibraryFile(doc, name);
		if (!File.Exists(path))
		{
			throw new InvalidOperationException("This selection is not in this project. Refresh the list.");
		}
		XElement xElement = ReadSelectionXml(path);
		ValidateSelectionProject(doc, xElement);
		return xElement;
	}

	private static void ValidateSelectionProject(Document doc, XElement data)
	{
		if (data.Name != "BIMlifySelection" || (string)data.Attribute("Version") != "2")
		{
			throw new InvalidDataException("Choose a current BIMlify project-library selection file. Legacy sets are available through the project migration.");
		}
		if (!string.Equals((string)data.Attribute("ProjectFileKey"), SelectionProjectKey(doc), StringComparison.Ordinal) || !string.Equals((string)data.Attribute("Project"), ((Element)doc.ProjectInformation).UniqueId, StringComparison.Ordinal))
		{
			throw new InvalidDataException("This selection belongs to another project file. Nothing was loaded.");
		}
	}

	private static string[] LocalSelectionNames(Document doc)
	{
		List<string> list = (from set in SelectionSets(doc)
			select ((Element)set).Name).ToList();
		if (string.IsNullOrWhiteSpace(doc.PathName))
		{
			return list.OrderBy((string name) => name, StringComparer.CurrentCultureIgnoreCase).ToArray();
		}
		string path = SelectionLibraryFolder(doc);
		string[] array = (Directory.Exists(path) ? Directory.GetFiles(path, "*.xml") : Array.Empty<string>());
		foreach (string path2 in array)
		{
			try
			{
				XElement xElement = ReadSelectionXml(path2);
				ValidateSelectionProject(doc, xElement);
				string text = (string)xElement.Attribute("Name");
				if (!string.IsNullOrWhiteSpace(text))
				{
					list.Add(text);
				}
			}
			catch (InvalidDataException)
			{
			}
			catch (XmlException)
			{
			}
		}
		return list.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy((string name) => name, StringComparer.CurrentCultureIgnoreCase).ToArray();
	}

	private static Schema RulePresetSchema()
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Expected Obj, but got Unknown
		Schema val = Schema.Lookup(RulePresetSchemaId);
		if (val != null)
		{
			return val;
		}
		SchemaBuilder val2 = new SchemaBuilder(RulePresetSchemaId);
		val2.SetSchemaName("BIMlifySelectionRulePresets");
		val2.SetReadAccessLevel((AccessLevel)1);
		val2.SetWriteAccessLevel((AccessLevel)1);
		val2.AddSimpleField("PresetsXml", typeof(string));
		return val2.Finish();
	}

	private static DataStorage RulePresetStorage(Document doc, Schema schema)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		return ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(DataStorage))).Cast<DataStorage>().FirstOrDefault((DataStorage item) => ((Element)item).GetEntity(schema).IsValid());
	}

	private static XElement ReadProjectRulePresets(Document doc)
	{
		Schema val = RulePresetSchema();
		DataStorage val2 = RulePresetStorage(doc, val);
		return (val2 == null) ? new XElement("Presets") : XElement.Parse(((Element)val2).GetEntity(val).Get<string>(val.GetField("PresetsXml")));
	}

	private static void SaveProjectRulePreset(Document doc, string name, XElement preset)
	{
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Expected Obj, but got Unknown
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_0092: Unknown result type (might be due to invalid IL or missing references)
		//IL_0099: Expected Obj, but got Unknown
		//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c5: Invalid comparison between Unknown and I4
		Schema val = RulePresetSchema();
		XElement xElement = ReadProjectRulePresets(doc);
		(from item in xElement.Elements("SelectionRules")
			where string.Equals((string)item.Attribute("Name"), name, StringComparison.OrdinalIgnoreCase)
			select item).Remove();
		XElement xElement2 = new XElement(preset);
		xElement2.SetAttributeValue("Name", name);
		xElement.Add(xElement2);
		Transaction val2 = new Transaction(doc, "BIMlify Save Rule Preset");
		try
		{
			val2.Start();
			DataStorage val3 = RulePresetStorage(doc, val) ?? DataStorage.Create(doc);
			Entity val4 = new Entity(val);
			val4.Set<string>(val.GetField("PresetsXml"), xElement.ToString(SaveOptions.DisableFormatting));
			((Element)val3).SetEntity(val4);
			if ((int)val2.Commit() != 3)
			{
				throw new InvalidOperationException("Revit did not save the rule preset.");
			}
		}
		finally
		{
			((IDisposable)val2)?.Dispose();
		}
	}

	private static void AddSavedSelectionFileActions(Panel card, ComboBox saved, TextBox setName, PickerHandler handler)
	{
		Label value = new Label
		{
			Left = 20,
			Top = 244,
			Width = 760,
			Height = 42,
			ForeColor = Muted,
			Font = new Font("Segoe UI", 7.5f),
			UseCompatibleTextRendering = false,
			Text = "Selections are kept with the RVT when you save the project.\nUse Export or Import to exchange XML explicitly."
		};
		card.Controls.Add(value);
		AddAction(card, "Export Selection", 296, () =>
		{
			string name = saved.SelectedItem as string;
			if (string.IsNullOrWhiteSpace(name))
			{
				Report("Choose a library selection first.");
				return;
			}
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Title = "Export current-project selection",
				Filter = "BIMlify selection (*.xml)|*.xml",
				FileName = string.Concat(string.Concat(name.Select((char c) => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)), ".xml"),
				DefaultExt = "xml",
				AddExtension = true,
				OverwritePrompt = true,
				InitialDirectory = ((saved.Tag as string) ?? Environment.GetFolderPath(Environment.SpecialFolder.Personal))
			};
			if (saveFileDialog.ShowDialog(card.FindForm()) == DialogResult.OK)
			{
				string path = saveFileDialog.FileName;
				handler.Queue("advanced", (UIDocument ui) =>
				{
					WriteSelectionXml(path, LoadLocalSelection(ui.Document, name));
					Report("Exported selection for this project file: " + path);
				});
			}
		});
		AddAction(card, "Import Selection", 296, () =>
		{
			using OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "Import into current-project library",
				Filter = "BIMlify selection (*.xml)|*.xml",
				CheckFileExists = true,
				InitialDirectory = ((saved.Tag as string) ?? Environment.GetFolderPath(Environment.SpecialFolder.Personal))
			};
			if (openFileDialog.ShowDialog(card.FindForm()) == DialogResult.OK)
			{
				string path = openFileDialog.FileName;
				string requested = setName.Text.Trim();
				handler.Queue("advanced", (UIDocument ui) =>
				{
					XElement xElement = ReadSelectionXml(path);
					ValidateSelectionProject(ui.Document, xElement);
					string text = ((requested.Length > 0) ? requested : ((string)xElement.Attribute("Name")));
					if (string.IsNullOrWhiteSpace(text))
					{
						throw new InvalidDataException("Enter a library selection name.");
					}
					if (FindProjectSelection(ui.Document, text) == null || MessageBox.Show(card.FindForm(), "Replace this library selection?", "Import Selection", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
					{
						List<ElementId> list = (from element in xElement.Elements("Element")
							select (string)element.Attribute("UniqueId") into key
							where !string.IsNullOrWhiteSpace(key)
							select ui.Document.GetElement(key) into element
							where element != null
							select element.Id).ToList();
						if (list.Count == 0)
						{
							Report("None of these elements remain in this project.");
						}
						else
						{
							SaveLocalSelection(ui.Document, text, list);
							PopulateSets(saved, ui.Document, text);
							ui.Selection.SetElementIds((ICollection<ElementId>)list);
							Report("Imported " + list.Count + " element(s) into this project. Save the RVT to keep it.");
						}
					}
				});
			}
		}, 184);
		AddAction(card, "Open Library", 296, () =>
		{
			handler.Queue("advanced", (UIDocument ui) =>
			{
				string text = SelectionLibraryFolder(ui.Document);
				if (!Directory.Exists(text))
				{
					Report("No previous local library exists for this project.");
				}
				else
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = text,
						UseShellExecute = true
					});
					Report("Opened the local library for this project file.");
				}
			});
		}, 348);
		void Report(string message)
		{
			handler.SetStatus(message);
		}
	}

	private static void AddSelectionFeedback(Panel card, PickerHandler handler)
	{
		Label feedback = new Label
		{
			Left = 20,
			Height = 48,
			AutoEllipsis = false,
			BackColor = Color.FromArgb(245, 247, 250),
			ForeColor = Ink,
			Padding = new Padding(8, 5, 8, 5),
			Font = new Font("Segoe UI", 8.5f),
			Text = "Ready. Action results and any required steps appear here."
		};
		card.Controls.Add(feedback);
		Action<string> update = (string message) =>
		{
			if (card.Parent is TabPage { Parent: TabControl parent } tabPage && parent.SelectedTab == tabPage)
			{
				feedback.Text = message;
			}
		};
		handler.StatusChanged += update;
		card.Disposed += (object sender, EventArgs args) =>
		{
			handler.StatusChanged -= update;
		};
		card.Resize += (object sender, EventArgs args) =>
		{
			LayoutFeedback();
		};
		LayoutFeedback();
		void LayoutFeedback()
		{
			feedback.SetBounds(20, Math.Max(340, card.ClientSize.Height - 58), Math.Max(100, card.ClientSize.Width - 40), 48);
			feedback.BringToFront();
		}
	}

	private static void AddSelectionRulesTab(TabControl tabs, PickerHandler handler)
	{
		Panel card = SelectionCard(tabs, "Selection Rules", "Category = Walls/Floors. For Block, use Type or Material with Contains. Search is in this project.");
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(20, 76, 20, 40),
			ColumnCount = 2,
			RowCount = 1,
			BackColor = Color.Transparent
		};
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		Panel rulesPanel = new Panel
		{
			Dock = DockStyle.Fill,
			Margin = new Padding(0, 0, 5, 0),
			Padding = new Padding(4)
		};
		Panel actionsPanel = new Panel
		{
			Dock = DockStyle.Fill,
			Margin = new Padding(5, 0, 0, 0),
			Padding = new Padding(4)
		};
		GroupBox groupBox = new GroupBox
		{
			Text = "Define rules",
			Dock = DockStyle.Fill,
			Margin = new Padding(0, 0, 8, 0),
			Padding = new Padding(12, 24, 12, 12),
			ForeColor = Ink
		};
		GroupBox groupBox2 = new GroupBox
		{
			Text = "Actions and presets",
			Dock = DockStyle.Fill,
			Margin = new Padding(8, 0, 0, 0),
			Padding = new Padding(12, 24, 12, 12),
			ForeColor = Ink
		};
		groupBox.Controls.Add(rulesPanel);
		groupBox2.Controls.Add(actionsPanel);
		tableLayoutPanel.Controls.Add(groupBox, 0, 0);
		tableLayoutPanel.Controls.Add(groupBox2, 1, 0);
		card.Controls.Add(tableLayoutPanel);
		tableLayoutPanel.SendToBack();
		CheckBox includeLinks = new CheckBox
		{
			Text = "Include elements in links",
			AutoSize = false,
			Width = 250,
			Height = 24,
			Font = new Font("Segoe UI", 8f),
			ForeColor = Ink,
			TextAlign = ContentAlignment.MiddleLeft
		};
		PlaceLinkOption(card, includeLinks, card.Controls.OfType<Label>().First(label => label.Text.StartsWith("Category = Walls/Floors.", StringComparison.Ordinal)));
		card.Controls.Add(includeLinks);
		includeLinks.BringToFront();
		Font compactFont = new Font("Segoe UI", 8f);
		card.Disposed += (object sender, EventArgs args) =>
		{
			compactFont.Dispose();
		};
		ComboBox scope = Choices("Active view", "Entire project");
		ComboBox logic = Choices("Match all (AND)", "Match any (OR)");
		AddCompactField(rulesPanel, "Search scope", scope, 8);
		AddCompactField(rulesPanel, "Combine rules", logic, 48);
		DataGridView grid = new DataGridView
		{
			Left = 10,
			Top = 88,
			Height = 124,
			BackgroundColor = Color.White,
			Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
			BorderStyle = BorderStyle.FixedSingle,
			RowHeadersVisible = false,
			GridColor = Color.FromArgb(220, 224, 229),
			AllowUserToAddRows = true,
			AllowUserToDeleteRows = false,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			Font = scope.Font,
			ForeColor = Ink,
			EnableHeadersVisualStyles = false,
			AccessibleName = "Selection rules"
		};
		grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(247, 247, 245);
		BIMlify.UiHeaderTheme.SetInk(grid.ColumnHeadersDefaultCellStyle, Ink);
		grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8f, FontStyle.Bold);
		grid.RowTemplate.Height = 27;
		grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(250, 229, 171);
		grid.DefaultCellStyle.SelectionForeColor = Ink;
		grid.Columns.Add("Field", "Field or parameter name");
		grid.Columns.Add(new DataGridViewComboBoxColumn
		{
			HeaderText = "Condition",
			FlatStyle = FlatStyle.Flat,
			DataSource = RuleOperators
		});
		grid.Columns.Add("Value", "Value");
		ComboBox fieldEditor = new ComboBox
		{
			Visible = false,
			DropDownStyle = ComboBoxStyle.DropDown,
			AutoCompleteMode = AutoCompleteMode.SuggestAppend,
			AutoCompleteSource = AutoCompleteSource.ListItems,
			Font = grid.Font,
			IntegralHeight = false,
			DropDownHeight = 240,
			AccessibleName = "Choose a field or type a parameter name"
		};
		fieldEditor.Items.AddRange(new object[10] { "Category", "Family", "Type", "Family and Type", "Name", "Level", "Workset", "Element ID", "Unique ID", "Material" });
		grid.Controls.Add(fieldEditor);
		DataGridViewCell editingField = null;
		grid.CellBeginEdit += (object sender, DataGridViewCellCancelEventArgs args) =>
		{
			if (args.ColumnIndex != 0)
			{
				CommitField();
			}
			else
			{
				CommitField();
				args.Cancel = true;
				int index = (grid.Rows[args.RowIndex].IsNewRow ? grid.Rows.Add("", "Equals", "") : args.RowIndex);
				editingField = grid.Rows[index].Cells[0];
				fieldEditor.Bounds = grid.GetCellDisplayRectangle(0, editingField.RowIndex, cutOverflow: true);
				fieldEditor.Text = Convert.ToString(editingField.Value);
				fieldEditor.Visible = true;
				fieldEditor.BringToFront();
				fieldEditor.Focus();
			}
		};
		grid.CellClick += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (args.ColumnIndex == 0 && args.RowIndex >= 0)
			{
				grid.BeginEdit(selectAll: true);
			}
		};
		fieldEditor.Leave += (object sender, EventArgs args) =>
		{
			CommitField();
		};
		fieldEditor.KeyDown += (object sender, KeyEventArgs args) =>
		{
			if (args.KeyCode == Keys.Return || args.KeyCode == Keys.Tab)
			{
				CommitField();
				grid.Focus();
				args.Handled = true;
				args.SuppressKeyPress = true;
			}
			else if (args.KeyCode == Keys.Escape)
			{
				editingField = null;
				fieldEditor.Visible = false;
				grid.Focus();
				args.Handled = true;
			}
		};
		grid.Scroll += (object sender, ScrollEventArgs args) =>
		{
			CommitField();
		};
		grid.ColumnWidthChanged += (object sender, DataGridViewColumnEventArgs args) =>
		{
			CommitField();
		};
		bool fieldsLoaded = false;
		grid.Rows.Add("Category", "Equals", "");
		grid.Width = Math.Max(1, rulesPanel.ClientSize.Width - 20);
		rulesPanel.Controls.Add(grid);
		AddAction(rulesPanel, "Remove rule", 200, () =>
		{
			if (grid.CurrentRow != null && !grid.CurrentRow.IsNewRow)
			{
				grid.Rows.Remove(grid.CurrentRow);
			}
		});
		Button removeRule = rulesPanel.Controls.OfType<Button>().Single();
		rulesPanel.Resize += (object sender, EventArgs args) =>
		{
			grid.SetBounds(10, 68, Math.Max(1, rulesPanel.ClientSize.Width - 20), Math.Max(60, rulesPanel.ClientSize.Height - 112));
			removeRule.Top = grid.Bottom + 8;
		};
		ComboBox modes = Choices("Replace selection", "Add matches", "Remove matches", "Invert within scope");
		AddCompactField(actionsPanel, "Selection action", modes, 8);
		ComboBox preset = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDown
		};
		AddCompactField(actionsPanel, "Preset name", preset, 100);
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			if (tabs.SelectedTab == card.Parent)
			{
				handler.Queue("advanced", (UIDocument ui) =>
				{
					//IL_0034: Unknown result type (might be due to invalid IL or missing references)
					//IL_00b2: Unknown result type (might be due to invalid IL or missing references)
					//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
					//IL_0056: Unknown result type (might be due to invalid IL or missing references)
					//IL_005c: Expected Obj, but got Unknown
					//IL_00bb: Unknown result type (might be due to invalid IL or missing references)
					if (!fieldsLoaded)
					{
						HashSet<string> hashSet = new HashSet<string>(fieldEditor.Items.Cast<string>(), StringComparer.OrdinalIgnoreCase);
						foreach (ParameterElement item in new FilteredElementCollector(ui.Document).OfClass(typeof(ParameterElement)))
						{
							ParameterElement val = item;
							if (!string.IsNullOrWhiteSpace(((Element)val).Name))
							{
								hashSet.Add(((Element)val).Name);
							}
						}
						foreach (BuiltInParameter value2 in Enum.GetValues(typeof(BuiltInParameter)))
						{
							try
							{
								string labelFor = LabelUtils.GetLabelFor(value2);
								if (!string.IsNullOrWhiteSpace(labelFor))
								{
									hashSet.Add(labelFor);
								}
							}
							catch (ArgumentException)
							{
							}
						}
						fieldEditor.Items.AddRange((from name in hashSet
							where !fieldEditor.Items.Contains(name)
							orderby name
							select name).Cast<object>().ToArray());
						fieldsLoaded = true;
					}
					RefreshPresets(ui.Document, preset.Text);
					handler.SetStatus("Choose a saved project preset or enter a new name. Save the RVT to keep changes.");
				});
			}
		};
		AddAction(actionsPanel, "Preview Count", 52, () =>
		{
			Run(preview: true);
		}, 10);
		Button button = AddAction(actionsPanel, "Apply Selection", 110, () =>
		{
			Run(preview: false);
		}, 10);
		if (card.Parent is TabPage tabPage)
		{
			tabPage.Tag = button;
		}
		button.Parent?.Controls.Remove(button);
		AddAction(actionsPanel, "Isolate in View", 52, () =>
		{
			Run(preview: false, isolate: true);
		}, 10);
		AddAction(actionsPanel, "Save Rule Preset", 144, () =>
		{
			string name = preset.Text.Trim();
			List<SelectionRule> list = ReadRules();
			if (ValidateRules(list))
			{
				string filePath;
				using (SaveFileDialog saveFileDialog = new SaveFileDialog
				{
					Title = "Save selection rule preset",
					Filter = "BIMlify rules (*.xml)|*.xml",
					DefaultExt = "xml",
					AddExtension = true,
					FileName = ((name.Length > 0) ? name : "BIMlify-SelectionRules"),
					OverwritePrompt = true
				})
				{
					if (saveFileDialog.ShowDialog(tabs.FindForm()) != DialogResult.OK)
					{
						return;
					}
					filePath = saveFileDialog.FileName;
				}
				if (name.Length == 0)
				{
					name = Path.GetFileNameWithoutExtension(filePath);
				}
				bool flag = scope.SelectedIndex == 1;
				bool flag2 = logic.SelectedIndex == 1;
				XElement data = new XElement("SelectionRules", new XAttribute("Name", name), new XAttribute("EntireProject", flag), new XAttribute("MatchAny", flag2), list.Select((SelectionRule rule) => new XElement("Rule", new XAttribute("Field", rule.Field), new XAttribute("Operator", rule.Operator), new XElement("Value", rule.Value))));
				try
				{
					Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(filePath)));
					File.WriteAllText(filePath, data.ToString(SaveOptions.DisableFormatting), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				}
				catch (Exception ex)
				{
					handler.SetStatus("Could not save the rule preset file: " + ex.Message);
					return;
				}
				handler.Queue("advanced", (UIDocument ui) =>
				{
					try
					{
						SaveProjectRulePreset(ui.Document, name, data);
						RefreshPresets(ui.Document, name);
						handler.SetStatus("Saved rule preset '" + name + "' to this device and this project. Save the RVT to keep the project copy. File: " + filePath);
					}
					catch (Exception ex2)
					{
						RefreshPresets(ui.Document, preset.Text);
						handler.SetStatus("Saved rule preset to this device. Project copy failed: " + ex2.Message + " File: " + filePath);
					}
				});
			}
		});
		AddAction(actionsPanel, "Load Rule Preset", 144, () =>
		{
			string filePath;
			using (OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Title = "Load selection rule preset",
				Filter = "BIMlify rules (*.xml)|*.xml",
				CheckFileExists = true
			})
			{
				if (openFileDialog.ShowDialog(tabs.FindForm()) != DialogResult.OK)
				{
					return;
				}
				filePath = openFileDialog.FileName;
			}
			string name = Path.GetFileNameWithoutExtension(filePath);
			handler.Queue("advanced", (UIDocument ui) =>
			{
				XElement xElement = XElement.Load(filePath);
				if (xElement.Name != "SelectionRules")
				{
					throw new InvalidDataException("Choose a BIMlify selection rule preset.");
				}
				List<SelectionRule> list = (from row in xElement.Elements("Rule")
					select new SelectionRule
					{
						Field = (((string)row.Attribute("Field")) ?? ""),
						Operator = (((string)row.Attribute("Operator")) ?? ""),
						Value = (((string)row.Element("Value")) ?? "")
					}).ToList();
				if (ValidateRules(list))
				{
					scope.SelectedIndex = (((bool)xElement.Attribute("EntireProject")) ? 1 : 0);
					logic.SelectedIndex = (((bool)xElement.Attribute("MatchAny")) ? 1 : 0);
					grid.Rows.Clear();
					foreach (SelectionRule item2 in list)
					{
						grid.Rows.Add(item2.Field, item2.Operator, item2.Value);
					}
					preset.Text = name;
					handler.SetStatus("Loaded " + list.Count + " rule(s) from " + filePath + ".");
				}
			});
		}, 174);
		Timer previewTimer = new Timer
		{
			Interval = 400
		};
		bool evaluatingPreview = false;
		card.Disposed += (object sender, EventArgs args) =>
		{
			previewTimer.Dispose();
		};
		previewTimer.Tick += (object sender, EventArgs args) =>
		{
			previewTimer.Stop();
			if (tabs.SelectedTab == card.Parent)
			{
				if (!grid.IsCurrentCellInEditMode && !fieldEditor.Focused)
				{
					evaluatingPreview = true;
					try
					{
						if (CompleteRuleSet())
						{
							Run(preview: true);
						}
						else
						{
							handler.SetStatus("Complete the rule to see a live preview count.");
						}
						return;
					}
					finally
					{
						evaluatingPreview = false;
					}
				}
				previewTimer.Start();
			}
		};
		grid.CellEndEdit += (object sender, DataGridViewCellEventArgs args) =>
		{
			ScheduleLivePreview();
		};
		grid.CellValueChanged += (object sender, DataGridViewCellEventArgs args) =>
		{
			ScheduleLivePreview();
		};
		grid.RowsAdded += (object sender, DataGridViewRowsAddedEventArgs args) =>
		{
			ScheduleLivePreview();
		};
		grid.RowsRemoved += (object sender, DataGridViewRowsRemovedEventArgs args) =>
		{
			ScheduleLivePreview();
		};
		scope.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			ScheduleLivePreview();
		};
		logic.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			ScheduleLivePreview();
		};
		includeLinks.CheckedChanged += (object sender, EventArgs args) =>
		{
			ScheduleLivePreview();
		};
		modes.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			ScheduleLivePreview();
		};
		actionsPanel.Resize += (object sender, EventArgs args) =>
		{
			LayoutRulePanels();
		};
		rulesPanel.Resize += (object sender, EventArgs args) =>
		{
			LayoutRulePanels();
		};
		LayoutRulePanels();
		void AddCompactField(Panel panel, string title, Control field, int top)
		{
			Label value = new Label
			{
				Text = title,
				Left = 10,
				Top = top + 3,
				AutoSize = true,
				Font = compactFont,
				ForeColor = Ink
			};
			field.SetBounds(116, top, Math.Max(120, panel.ClientSize.Width - 126), 25);
			field.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
			field.Font = compactFont;
			field.AccessibleName = title;
			panel.Controls.Add(value);
			panel.Controls.Add(field);
			panel.Resize += (object sender, EventArgs args) =>
			{
				field.Width = Math.Max(1, panel.ClientSize.Width - 126);
			};
		}
		void CommitField()
		{
			if (editingField != null)
			{
				DataGridViewCell dataGridViewCell = editingField;
				editingField = null;
				dataGridViewCell.Value = fieldEditor.Text.Trim();
				fieldEditor.Visible = false;
			}
		}
		bool CompleteRuleSet()
		{
			List<SelectionRule> list = ReadRules();
			return list.Count > 0 && list.All((SelectionRule rule) => rule.Field.Length > 0 && RuleOperators.Contains(rule.Operator) && (IsEmptyRule(rule.Operator) || rule.Value.Length > 0));
		}
		void LayoutRulePanels()
		{
			grid.SetBounds(10, 88, Math.Max(1, rulesPanel.ClientSize.Width - 20), Math.Max(60, rulesPanel.ClientSize.Height - 132));
			removeRule.SetBounds(10, grid.Bottom + 12, Math.Min(150, grid.Width), 28);
			int num = Math.Max(100, (actionsPanel.ClientSize.Width - 28) / 2);
			foreach (Button item3 in actionsPanel.Controls.OfType<Button>())
			{
				bool flag = item3.Text == "Isolate in View" || item3.Text == "Load Rule Preset";
				item3.Left = (flag ? (18 + num) : 10);
				item3.Width = num;
				item3.Height = 28;
			}
		}
		List<SelectionRule> ReadRules()
		{
			CommitField();
			grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
			grid.EndEdit();
			return (from DataGridViewRow row in grid.Rows
				where !row.IsNewRow
				select new SelectionRule
				{
					Field = Convert.ToString(row.Cells[0].Value).Trim(),
					Operator = Convert.ToString(row.Cells[1].Value),
					Value = Convert.ToString(row.Cells[2].Value).Trim()
				} into rule
				where rule.Field.Length > 0 || rule.Operator.Length > 0 || rule.Value.Length > 0
				select rule).ToList();
		}
		void RefreshPresets(Document document, string selected)
		{
			preset.Items.Clear();
			preset.Items.AddRange((from item in ReadProjectRulePresets(document).Elements("SelectionRules")
				select (string)item.Attribute("Name") into name
				where !string.IsNullOrWhiteSpace(name)
				orderby name
				select name).Cast<object>().ToArray());
			preset.Text = selected;
		}
		void Run(bool preview, bool isolate = false)
		{
			bool entire = scope.SelectedIndex == 1;
			bool any = logic.SelectedIndex == 1;
			bool searchLinks = includeLinks.Checked;
			int mode = ((!isolate) ? modes.SelectedIndex : 0);
			List<SelectionRule> rules = ReadRules();
			if (mode == 3 || ValidateRules(rules))
			{
				handler.Queue("advanced", (UIDocument ui) =>
				{
					//IL_0308: Unknown result type (might be due to invalid IL or missing references)
					//IL_030f: Expected Obj, but got Unknown
					//IL_0312: Unknown result type (might be due to invalid IL or missing references)
					//IL_0328: Unknown result type (might be due to invalid IL or missing references)
					//IL_032e: Invalid comparison between Unknown and I4
					Dictionary<string, SelectionCandidate> dictionary = CurrentSelectionCandidates(ui).ToDictionary((SelectionCandidate candidate) => candidate.Key, (SelectionCandidate candidate) => candidate);
					List<SelectionCandidate> list = CandidateTargets(ui, entire, searchLinks).ToList();
					Dictionary<string, SelectionCandidate> dictionary2 = new Dictionary<string, SelectionCandidate>();
					if (isolate && !ui.ActiveView.CanUseTemporaryVisibilityModes())
					{
						throw new InvalidOperationException("This view does not support temporary isolation. Switch views or use Select.");
					}
					foreach (SelectionCandidate item4 in list)
					{
						Element element = item4.Element;
						bool flag = ((mode == 3) ? (!dictionary.ContainsKey(item4.Key)) : (any ? rules.Any((SelectionRule rule) => MatchesRule(element, rule)) : rules.All((SelectionRule rule) => MatchesRule(element, rule))));
						if (flag)
						{
							dictionary2[item4.Key] = item4;
						}
					}
					if (preview)
					{
						int num = ((mode == 1) ? dictionary.Keys.Union(dictionary2.Keys).Count() : ((mode == 2) ? dictionary.Keys.Except(dictionary2.Keys).Count() : dictionary2.Count));
						int num2 = dictionary2.Values.Count((SelectionCandidate candidate) => candidate.IsLinked);
						string text = ((dictionary2.Count == 0 && rules.Any((SelectionRule rule) => rule.Field.Equals("Category", StringComparison.OrdinalIgnoreCase))) ? " Category is Walls/Floors, not a type/material name. Try Type Contains or Material Contains." : "");
						handler.SetStatus(dictionary2.Count + " rule match(es); " + num + " element(s) in the resulting selection" + ((num2 > 0) ? (", including " + num2 + " linked element(s).") : ".") + text);
					}
					else if (isolate)
					{
						if (dictionary2.Count == 0)
						{
							handler.SetStatus("No matches to isolate in the active view.");
						}
						else
						{
							List<ElementId> list2 = dictionary2.Values.Select((SelectionCandidate candidate) => candidate.IsLinked ? candidate.HostId : candidate.Element.Id).Distinct().ToList();
							Transaction val = new Transaction(ui.Document, "BIMlify — Isolate rule matches");
							try
							{
								val.Start();
								ui.ActiveView.IsolateElementsTemporary((ICollection<ElementId>)list2);
								if ((int)val.Commit() != 3)
								{
									throw new InvalidOperationException("Revit could not isolate the matching elements.");
								}
							}
							finally
							{
								((IDisposable)val)?.Dispose();
							}
							int num3 = dictionary2.Values.Count((SelectionCandidate candidate) => candidate.IsLinked);
							handler.SetStatus(dictionary2.Count + " element(s) temporarily isolated in the active view" + ((num3 > 0) ? ". Matching linked items are shown by isolating their link instance." : "."));
						}
					}
					else
					{
						Dictionary<string, SelectionCandidate> dictionary3 = dictionary2;
						if (mode == 1)
						{
							dictionary3 = new Dictionary<string, SelectionCandidate>(dictionary);
							foreach (KeyValuePair<string, SelectionCandidate> item5 in dictionary2)
							{
								dictionary3[item5.Key] = item5.Value;
							}
						}
						if (mode == 2)
						{
							dictionary3 = new Dictionary<string, SelectionCandidate>(dictionary);
							foreach (string key in dictionary2.Keys)
							{
								dictionary3.Remove(key);
							}
						}
						SetCandidateSelection(ui, dictionary3.Values);
						int num4 = dictionary3.Values.Count((SelectionCandidate candidate) => candidate.IsLinked);
						handler.SetStatus(dictionary3.Count + " element(s) selected in Revit" + ((num4 > 0) ? (", including " + num4 + " linked element(s).") : "."));
					}
				});
			}
		}
		void ScheduleLivePreview()
		{
			if (!evaluatingPreview && tabs.SelectedTab == card.Parent)
			{
				previewTimer.Stop();
				previewTimer.Start();
			}
		}
		bool ValidateRules(List<SelectionRule> rules)
		{
			if (rules.Count == 0)
			{
				handler.SetStatus("Add at least one rule before saving or applying a preset.");
				return false;
			}
			for (int i = 0; i < rules.Count; i++)
			{
				SelectionRule selectionRule = rules[i];
				string text = "Rule " + (i + 1) + ": ";
				if (selectionRule.Field.Length == 0)
				{
					handler.SetStatus(text + "enter a field or parameter name.");
					return false;
				}
				if (!RuleOperators.Contains(selectionRule.Operator))
				{
					handler.SetStatus(text + "choose a condition.");
					return false;
				}
				if (!IsEmptyRule(selectionRule.Operator) && selectionRule.Value.Length == 0)
				{
					handler.SetStatus(text + "enter a value for '" + selectionRule.Field + "' (" + selectionRule.Operator + ") before saving or applying.");
					return false;
				}
			}
			return true;
		}
	}

	private static string RulePresetPath(Document doc, string name)
	{
		ProjectInfo projectInformation = doc.ProjectInformation;
		string text = ((projectInformation != null) ? ((Element)projectInformation).UniqueId : null) ?? doc.Title;
		using SHA256 sHA = SHA256.Create();
		string text2 = BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(text + "|" + name.ToUpperInvariant()))).Replace("-", "");
		return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "SelectionRules", text2 + ".xml");
	}

	private static bool IsEmptyRule(string op)
	{
		return op == "Is empty" || op == "Is not empty";
	}

	private static bool MatchesRule(Element element, SelectionRule rule)
	{
		Document doc = element.Document;
		string text;
		switch (rule.Field.ToUpperInvariant())
		{
		case "CATEGORY":
		{
			Category category = element.Category;
			text = ((category != null) ? category.Name : null);
			break;
		}
		case "NAME":
			text = element.Name;
			break;
		case "UNIQUE ID":
			text = element.UniqueId;
			break;
		case "FAMILY AND TYPE":
		{
			Element element6 = doc.GetElement(element.GetTypeId());
			ElementType val = (ElementType)(object)((element6 is ElementType) ? element6 : null);
			text = ((val != null) ? val.FamilyName : null) + ": " + ((val != null) ? ((Element)val).Name : null);
			break;
		}
		case "MATERIAL":
		{
			List<string> list2 = element.GetMaterialIds(false).Select((ElementId id) =>
			{
				Element element7 = doc.GetElement(id);
				return ((element7 != null) ? element7.Name : null) ?? "";
			}).ToList();
			if (list2.Count == 0)
			{
				return MatchText("", rule.Operator, rule.Value);
			}
			return (rule.Operator == "Does not equal" || rule.Operator == "Does not contain" || rule.Operator == "Is empty") ? list2.All((string value) => MatchText(value, rule.Operator, rule.Value)) : list2.Any((string value) => MatchText(value, rule.Operator, rule.Value));
		}
		case "FAMILY":
		{
			Element element5 = doc.GetElement(element.GetTypeId());
			Element obj = ((element5 is ElementType) ? element5 : null);
			text = ((obj != null) ? ((ElementType)obj).FamilyName : null);
			break;
		}
		case "TYPE":
		{
			Element element3 = doc.GetElement(element.GetTypeId());
			text = ((element3 != null) ? element3.Name : null);
			break;
		}
		case "LEVEL":
		{
			Element element4 = doc.GetElement(element.LevelId);
			text = ((element4 != null) ? element4.Name : null);
			break;
		}
		case "WORKSET":
		{
			Workset workset = doc.GetWorksetTable().GetWorkset(element.WorksetId);
			text = ((workset != null) ? ((WorksetPreview)workset).Name : null);
			break;
		}
		case "ELEMENT ID":
			text = element.Id.Value.ToString(CultureInfo.CurrentCulture);
			break;
		default:
		{
			IList<Parameter> list = element.GetParameters(rule.Field);
			if (list.Count == 0)
			{
				Element element2 = doc.GetElement(element.GetTypeId());
				list = ((element2 != null) ? element2.GetParameters(rule.Field) : null) ?? new List<Parameter>();
			}
			if (list.Count == 0)
			{
				return MatchText("", rule.Operator, rule.Value);
			}
			return (rule.Operator == "Does not equal" || rule.Operator == "Does not contain" || rule.Operator == "Is empty") ? list.All((Parameter parameter) => MatchesParameter(parameter, doc, rule.Operator, rule.Value)) : list.Any((Parameter parameter) => MatchesParameter(parameter, doc, rule.Operator, rule.Value));
		}
		}
		return MatchText(text ?? "", rule.Operator, rule.Value);
	}

	private static bool MatchesParameter(Parameter parameter, Document doc, string op, string expected)
	{
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Invalid comparison between Unknown and I4
		//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a6: Invalid comparison between Unknown and I4
		if ((op == "Greater than" || op == "Less than") && (int)parameter.StorageType == 2)
		{
			double num = default;
			if (!parameter.HasValue || !UnitFormatUtils.TryParse(doc.GetUnits(), parameter.Definition.GetDataType(), expected, out num))
			{
				return false;
			}
			return (op == "Greater than") ? (parameter.AsDouble() > num) : (parameter.AsDouble() < num);
		}
		if ((op == "Greater than" || op == "Less than") && (int)parameter.StorageType == 1)
		{
			if (!parameter.HasValue || !int.TryParse(expected, out var result))
			{
				return false;
			}
			return (op == "Greater than") ? (parameter.AsInteger() > result) : (parameter.AsInteger() < result);
		}
		return MatchText(parameter.HasValue ? ParameterDisplay(parameter, doc) : "", op, expected);
	}

	private static bool MatchText(string actual, string op, string expected)
	{
		actual = actual.Trim();
		switch (op)
		{
		case "Equals":
			return actual.Equals(expected, StringComparison.OrdinalIgnoreCase);
		case "Does not equal":
			return !actual.Equals(expected, StringComparison.OrdinalIgnoreCase);
		case "Contains":
			return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) >= 0;
		case "Does not contain":
			return actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) < 0;
		case "Starts with":
			return actual.StartsWith(expected, StringComparison.OrdinalIgnoreCase);
		case "Ends with":
			return actual.EndsWith(expected, StringComparison.OrdinalIgnoreCase);
		case "Is empty":
			return actual.Length == 0;
		case "Is not empty":
			return actual.Length != 0;
		case "Greater than":
		case "Less than":
		{
			double result;
			double result2;
			return double.TryParse(actual, out result) && double.TryParse(expected, out result2) && ((op == "Greater than") ? (result > result2) : (result < result2));
		}
		default:
			return false;
		}
	}

	private static bool ShowSimilarPickOptions(int pickedCount, IWin32Window owner, out int criterion, out bool entireProject)
	{
		criterion = 0;
		entireProject = false;
		using Form form = DashboardEnhancements.CreateSettingsStyleDialog();
		form.Text = "Add Similar Elements";
		form.StartPosition = FormStartPosition.CenterScreen;
		form.Width = 600;
		form.Height = 430;
		form.MinimumSize = new Size(560, 410);
		form.MaximizeBox = false;
		form.MinimizeBox = false;
		form.ShowIcon = false;
		form.ShowInTaskbar = false;
		form.BackColor = Back;
		form.AutoScaleMode = AutoScaleMode.None;
		form.Font = new Font("Segoe UI", 8f);
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			BackColor = Back,
			Padding = new Padding(24, 14, 82, 12)
		};
		Label label = new Label
		{
			Text = "Add similar elements?",
			Left = 24,
			Top = 18,
			Width = 390,
			Height = 24,
			Font = new Font("Segoe UI", 10f, FontStyle.Bold),
			ForeColor = Ink,
			BackColor = Back
		};
		Label label2 = new Label
		{
			Text = pickedCount + " element(s) selected. Choose a similarity rule and search scope. Your picked elements will remain included.",
			Left = 24,
			Top = 50,
			Width = 430,
			Height = 42,
			Font = new Font("Segoe UI", 8f),
			ForeColor = Muted,
			BackColor = Back,
			AutoEllipsis = false
		};
		Label label3 = new Label
		{
			Text = "Match by",
			Left = 24,
			Top = 128,
			Width = 112,
			Height = 26,
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = Ink,
			BackColor = Back
		};
		ComboBox comboBox = new ComboBox
		{
			Left = 144,
			Top = 126,
			Width = 350,
			Height = 28,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(255, 245, 215),
			ForeColor = Ink
		};
		comboBox.Items.AddRange(new object[6] { "Same type", "Same family", "Same category", "Same level", "Same workset", "Shares a material" });
		comboBox.SelectedIndex = 0;
		Label label4 = new Label
		{
			Text = "Search scope",
			Left = 24,
			Top = 184,
			Width = 112,
			Height = 26,
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = Ink,
			BackColor = Back
		};
		ComboBox comboBox2 = new ComboBox
		{
			Left = 144,
			Top = 182,
			Width = 350,
			Height = 28,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(255, 245, 215),
			ForeColor = Ink
		};
		comboBox2.Items.AddRange(new object[2] { "Active view", "Entire project" });
		comboBox2.SelectedIndex = 0;
		Label label5 = new Label
		{
			Text = "Choose Add Similar to expand the selection, or keep only the elements you picked.",
			Left = 24,
			Top = 238,
			Width = 450,
			Height = 38,
			ForeColor = Muted,
			BackColor = Back,
			Font = new Font("Segoe UI", 7.5f)
		};
		panel.Controls.AddRange(new Control[7] { label, label2, label3, comboBox, label4, comboBox2, label5 });
		typeof(DashboardEnhancements).GetMethod("AddSettingsStyleMark", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, new object[1] { panel });
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 64,
			BackColor = Footer,
			Padding = new Padding(12, 12, 16, 10)
		};
		Panel panel3 = new Panel
		{
			Dock = DockStyle.Right,
			Width = 314,
			BackColor = Footer
		};
		Button button = MakeButton("Add Similar", 132, primary: true);
		button.SetBounds(174, 3, 132, 30);
		button.DialogResult = DialogResult.OK;
		Button button2 = MakeButton("Keep Picked Only", 154, primary: false);
		button2.SetBounds(8, 3, 154, 30);
		button2.DialogResult = DialogResult.Cancel;
		panel3.Controls.Add(button2);
		panel3.Controls.Add(button);
		panel2.Controls.Add(panel3);
		form.Controls.Add(panel2);
		form.Controls.Add(panel);
		form.AcceptButton = button;
		form.CancelButton = button2;
		DashboardEnhancements.AddSettingsStyleTitleBar(form);
		DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
		if (((owner != null) ? form.ShowDialog(owner) : form.ShowDialog()) != DialogResult.OK)
		{
			return false;
		}
		criterion = comboBox.SelectedIndex;
		entireProject = comboBox2.SelectedIndex == 1;
		return true;
	}
}
