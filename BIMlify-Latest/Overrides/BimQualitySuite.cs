using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml.Serialization;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using BIMlify.ProgressOverlay;
using BIMlify.SearchControls;

namespace BIMlify.CleanerUi;

internal static class BimQualitySuite
{
	private sealed class GoldCheckBox : CheckBox
	{
		internal GoldCheckBox()
		{
			SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
			AutoSize = false;
			FlatStyle = FlatStyle.Flat;
			BackColor = Color.FromArgb(238, 241, 245);
		}

		protected override void OnCheckedChanged(EventArgs e)
		{
			base.OnCheckedChanged(e);
			Invalidate();
		}

		protected override void OnPaint(PaintEventArgs e)
		{
			e.Graphics.Clear(BackColor);
			int num = 16;
			int num2 = 2;
			int num3 = Math.Max(2, (ClientSize.Height - num) / 2);
			Rectangle rect = new Rectangle(num2, num3, num, num);
			Color color = (Checked ? Color.FromArgb(199, 151, 52) : Color.FromArgb(119, 129, 138));
			Color color2 = (Checked ? Color.FromArgb(246, 220, 150) : Color.White);
			using (SolidBrush brush = new SolidBrush(color2))
			{
				e.Graphics.FillRectangle(brush, rect);
			}
			using (Pen pen = new Pen(color, 1f))
			{
				e.Graphics.DrawRectangle(pen, rect);
			}
			if (Checked)
			{
				using Pen pen2 = new Pen(Color.FromArgb(35, 39, 42), 2f);
				pen2.StartCap = LineCap.Round;
				pen2.EndCap = LineCap.Round;
				e.Graphics.DrawLines(pen2, new Point[3]
				{
					new Point(num2 + 3, num3 + 8),
					new Point(num2 + 7, num3 + 12),
					new Point(num2 + 13, num3 + 4)
				});
			}
			Rectangle bounds = new Rectangle(num2 + num + 8, 0, Math.Max(0, ClientSize.Width - num2 - num - 8), ClientSize.Height);
			TextRenderer.DrawText(e.Graphics, Text, Font, bounds, Enabled ? ForeColor : SystemColors.GrayText, TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
			if (Focused && ShowFocusCues)
			{
				ControlPaint.DrawFocusRectangle(e.Graphics, new Rectangle(bounds.Left, 1, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 2)));
			}
		}
	}

	internal sealed class PdfSheetInfo
	{
		internal long Id;

		internal string Number;

		internal string Name;

		internal string ProjectName;

		internal string ProjectIdentity;

		internal string UniqueId;

		public override string ToString()
		{
			return Number + "  |  " + Name;
		}
	}

	internal sealed class PdfExportRequest
	{
		internal bool ExportDwg;

		internal ACADVersion DwgVersion = (ACADVersion)3;

		internal bool OpenOutputFolder;

		internal string ResultFolder;

		internal List<string> OutputFiles;

		internal string Folder;

		internal string Template;

		internal bool Combine;

		internal List<long> SheetIds;

		internal string PaperFormat;

		internal string Orientation;

		internal string ColorDepth;

		internal string PaperPlacement;

		internal bool HideCropBoundaries;

		internal bool AlwaysUseRaster;

		internal bool HideScopeBoxes;

		internal bool HideReferencePlane;

		internal bool HideUnreferencedViewTags;

		internal bool ReplaceHalftoneWithThinLines;

		internal bool MaskCoincidentLines;

		public PdfExportRequest()
		{
			//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		}
	}

	internal sealed class NwcExportRequest
	{
		internal string Folder;

		internal string FileNameTemplate;

		internal string Scope;

		internal long ViewId;

		internal List<long> ViewIds = new List<long>();

		internal string Coordinates;

		internal string Parameters;

		internal bool ExportLinks;

		internal bool ExportElementIds;

		internal bool ExportRooms;

		internal bool DivideByLevels;

		internal bool ConvertLinkedCad;

		internal bool ExportElementProperties;

		internal bool ExportRoomAsAttribute;

		internal bool FindMissingMaterials;

		internal bool ExportUrls;

		internal bool ExportParts;

		internal bool ConvertLights;

		internal bool HideShaftOpeningLines;

		internal bool HideMasses;

		internal bool HideLines;

		internal bool OpenOutputAfterExport;

		internal double FacetingFactor = 1.0;
	}

	internal sealed class NwcViewInfo
	{
		internal long Id;

		internal string Name;

		public override string ToString()
		{
			return Name ?? "3D View";
		}
	}

	private sealed class SuiteHandler : IExternalEventHandler
	{
		private string _requested = "";

		private List<string> _requestedIds = new List<string>();

		private long _requestedPdfSheetId;

		private string _requestedPdfSheetNumber = "";

		private string _requestedPdfSheetName = "";

		private NwcExportRequest _requestedNwc;

		internal List<ReportRow> InputRows = new List<ReportRow>();

		internal SuiteForm Window;

		private HashSet<long> _auditScope;

		private string _editTool;

		private string _inventoryProject;

		private List<InventoryEdit> _pendingInventoryEdits = new List<InventoryEdit>();

		private string _collaboratorProject;

		private Action<string> _locateFailed;

		private List<ReportRow> ApplyAuditScope(List<ReportRow> rows)
		{
			return (_auditScope == null) ? rows : rows.Where((ReportRow row) => long.TryParse(row.ElementId, out var result) && _auditScope.Contains(result)).ToList();
		}

		internal void RequestInventory(string audit, IEnumerable<InventoryEdit> edits = null)
		{
			Request("QA inventory");
			_editTool = audit;
			_pendingInventoryEdits = ((edits == null) ? new List<InventoryEdit>() : edits.ToList());
		}

		internal void Request(string tool, List<ReportRow> input = null, List<string> locateIds = null, Action<string> locateFailed = null)
		{
			_locateFailed = locateFailed;
			_requested = tool;
			InputRows = input ?? new List<ReportRow>();
			_requestedIds = locateIds ?? new List<string>();
			_requestedPdfSheetId = 0L;
		}

		internal void RequestPdfSheetEdit(long id, string number, string name)
		{
			_requested = "PDF Sheet Edit";
			_requestedPdfSheetId = id;
			_requestedPdfSheetNumber = number ?? "";
			_requestedPdfSheetName = name ?? "";
			InputRows = new List<ReportRow>();
			_requestedIds = new List<string>();
		}

		internal void RequestNwcExport(NwcExportRequest request)
		{
			_requested = "NWC Export";
			_requestedNwc = request;
			InputRows = new List<ReportRow>();
			_requestedIds = new List<string>();
		}

		public string GetName()
		{
			return "BIMlify Smart QA/QC";
		}

		public void Execute(UIApplication app)
		{
			//IL_16a4: Unknown result type (might be due to invalid IL or missing references)
			//IL_0512: Unknown result type (might be due to invalid IL or missing references)
			//IL_0e94: Unknown result type (might be due to invalid IL or missing references)
			//IL_0d0d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0d17: Expected Obj, but got Unknown
			//IL_0d48: Unknown result type (might be due to invalid IL or missing references)
			//IL_0d4f: Expected Obj, but got Unknown
			//IL_0d52: Unknown result type (might be due to invalid IL or missing references)
			//IL_0d78: Unknown result type (might be due to invalid IL or missing references)
			//IL_0a0c: Unknown result type (might be due to invalid IL or missing references)
			//IL_0a13: Expected Obj, but got Unknown
			//IL_0d94: Unknown result type (might be due to invalid IL or missing references)
			//IL_10dc: Unknown result type (might be due to invalid IL or missing references)
			//IL_10e3: Expected Obj, but got Unknown
			//IL_0ab6: Unknown result type (might be due to invalid IL or missing references)
			//IL_0abd: Expected Obj, but got Unknown
			//IL_10e6: Unknown result type (might be due to invalid IL or missing references)
			//IL_140d: Unknown result type (might be due to invalid IL or missing references)
			//IL_1417: Expected Obj, but got Unknown
			//IL_0ae2: Unknown result type (might be due to invalid IL or missing references)
			//IL_0ae9: Expected Obj, but got Unknown
			//IL_113b: Unknown result type (might be due to invalid IL or missing references)
			//IL_1141: Invalid comparison between Unknown and I4
			string requested = _requested;
			_requested = "";
			Action<string> locateFailed = _locateFailed;
			_locateFailed = null;
			List<string> requestedIds = _requestedIds;
			_requestedIds = new List<string>();
			long requestedPdfSheetId = _requestedPdfSheetId;
			_requestedPdfSheetId = 0L;
			string requestedPdfSheetNumber = _requestedPdfSheetNumber;
			_requestedPdfSheetNumber = "";
			string requestedPdfSheetName = _requestedPdfSheetName;
			_requestedPdfSheetName = "";
			NwcExportRequest requestedNwc = _requestedNwc;
			_requestedNwc = null;
			if (string.IsNullOrWhiteSpace(requested))
			{
				return;
			}
			bool flag = string.Equals(requested, "PDF Batch Load", StringComparison.Ordinal);
			bool flag2 = string.Equals(requested, "PDF Sheet Edit", StringComparison.Ordinal);
			bool flag3 = string.Equals(requested, "NWC Views Load", StringComparison.Ordinal);
			bool flag4 = string.Equals(requested, "NWC Open Visibility/Graphics", StringComparison.Ordinal);
			bool flag5 = requested == "Smart Links Open Visibility/Graphics";
			bool flag6 = requested == "Locate Selected Elements" || requested == "Locate Collaborator Elements" || requested == "Locate Version Elements";
			bool flag7 = string.Equals(requested, "Smart Trace Toggle", StringComparison.Ordinal);
			bool flag8 = string.Equals(requested, "Smart Trace Stop", StringComparison.Ordinal);
			bool flag9 = string.Equals(requested, "Smart Trace Resume", StringComparison.Ordinal);
			bool flag10 = requested == "Save Version Snapshot" || requested == "Compare Versions";
			bool saveLocalSnapshot = requested == "Save Local Model Snapshot";
			bool saveLogImage = requested == "Save Smart Log Image";
			bool openLogImage = requested == "Open Smart Log Image";
			bool flag11 = requested == "Smart Log Preload";
			bool flag12 = requested == "Smart Log Preview";
			bool flag13 = flag11 || requested == "Collaborators Refresh";
			bool flag14 = string.Equals(requested, "Task Planner Context", StringComparison.Ordinal);
			if ((Window == null || Window.IsDisposed) && !(flag8 | flag9))
			{
				InputRows = new List<ReportRow>();
				return;
			}
			bool flag15;
			if (flag5)
			{
				flag15 = Window.IsToolSelected("Smart Links");
			}
			else if (flag | flag2)
			{
				flag15 = Window.IsToolSelected("PDF Batch Export");
			}
			else
			{
				flag15 = ((flag3 | flag4) ? Window.IsToolSelected("NWC Export") : (((requested == "QA inventory") | flag6 | flag7 | saveLocalSnapshot) || ((flag13 | flag12 | flag10 | saveLogImage | openLogImage) && Window.IsToolSelected("Model Change Log")) || Window.IsToolSelected(requested)));
			}
			if (!(flag8 | flag9 | flag14) && !flag15)
			{
				InputRows = new List<ReportRow>();
				return;
			}
			Document doc = ((app.ActiveUIDocument == null) ? null : app.ActiveUIDocument.Document);
			try
			{
				if (flag8)
				{
					StopSmartTrace();
					return;
				}
				if (flag9)
				{
					ToggleSmartTrace(app, doc);
					return;
				}
				if (doc == null)
				{
					throw new InvalidOperationException("Open a Revit project first.");
				}
				if (saveLogImage || openLogImage)
				{
					if (saveLogImage)
					{
						string image = InputRows.Single().Details;
						InputRows.Clear();
						SaveLogImage(doc, image);
						Window.SetStatus("Snapshot stored in Smart Log. Save the Revit model to keep it.");
					}
					else
					{
						Window.OpenLogImage(ReadLogImage(doc));
					}
					return;
				}
				if (saveLocalSnapshot)
				{
					List<ReportRow> snapshotRows = CompareSnapshot(doc, updateBaseline: true);
					Window?.ShowRows("Model Change Log", snapshotRows);
					Window?.SetStatus("Saved local snapshot: " + SnapshotPath(doc));
					return;
				}
				if (requested == "Locate Version Elements")
				{
					List<ElementId> list = (from id in requestedIds
						select doc.GetElement(id) into val10
						where val10 != null
						select val10.Id).ToList();
					if (list.Count == 0)
					{
						throw new InvalidOperationException("The selected elements are unavailable in the open model.");
					}
					app.ActiveUIDocument.Selection.SetElementIds((ICollection<ElementId>)list);
					app.ActiveUIDocument.ShowElements((ICollection<ElementId>)list);
					Window.SetStatus(list.Count + " elements located.");
					return;
				}
				if (flag10)
				{
					ReportRow reportRow = InputRows.First();
					if (requested == "Save Version Snapshot")
					{
						CompareSnapshot(doc, updateBaseline: true, reportRow.Element);
						Window.SetStatus("Version snapshot saved.");
					}
					else
					{
						Window.ShowVersionRows(CompareSavedVersions(reportRow.Element, reportRow.Details));
					}
					return;
				}
				if (flag14)
				{
					Window?.SetTaskProjectContext(TaskProjectIdentity(doc), doc.Title);
					return;
				}
				if (flag5)
				{
					DashboardEnhancements.PostVisibilityGraphics(app, Window.FindForm());
					Window.SetStatus("Opening Visibility/Graphics for the active view.");
					Window.SelectRevitLinksTab(app.MainWindowHandle);
					return;
				}
				if (flag4)
				{
					RevitCommandId val = RevitCommandId.LookupPostableCommandId((PostableCommand)33175);
					if (val == null)
					{
						throw new InvalidOperationException("Revit's Visibility/Graphics command is not available in this session.");
					}
					DashboardEnhancements.PostVisibilityGraphics(app, Window?.FindForm());
					Window?.SetStatusForTool("NWC Export", "Visibility/Graphics opened for Revit's active view. Use VV/VG to hide the category as a last resort, then return here and export again.");
					return;
				}
				if (flag3)
				{
					List<NwcViewInfo> views = (from v in (from View3D v in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(View3D))
							where !((View)v).IsTemplate
							orderby ((Element)v).Id == ((Element)doc.ActiveView).Id descending
							select v).ThenBy((View3D v) => ((Element)v).Name, StringComparer.CurrentCultureIgnoreCase)
						select new NwcViewInfo
						{
							Id = ((Element)v).Id.Value,
							Name = ((Element)v).Name
						}).ToList();
					Window?.SetNwcViews(views, null, Path.GetFileNameWithoutExtension(doc.Title));
					return;
				}
				if (string.Equals(requested, "NWC Export", StringComparison.Ordinal))
				{
					List<string> list2 = ExportNwc(doc, app.ActiveUIDocument, requestedNwc);
					string nwcExportSucceeded = ((list2.Count == 1) ? ("Exported successfully: " + Path.GetFileName(list2[0])) : ("Exported successfully: " + list2.Count.ToString(CultureInfo.InvariantCulture) + " NWC files saved to " + requestedNwc.Folder));
					Window?.SetNwcExportSucceeded(nwcExportSucceeded);
					if (requestedNwc.OpenOutputAfterExport)
					{
						OpenNwcOutput(list2, requestedNwc.Folder);
					}
					return;
				}
				if (flag7)
				{
					try
					{
						ToggleSmartTrace(app, doc);
						return;
					}
					finally
					{
						Indicator.Stop();
					}
				}
				if (flag12)
				{
					if (Window.IsSnapshotTab())
					{
						if (!File.Exists(SnapshotPath(doc)))
						{
							Window.ShowRows("Model Change Log", new List<ReportRow>
							{
							new ReportRow("", "Snapshot", doc.Title, "No saved snapshot", "Use Save Local Snapshot or Compare to create a baseline.")
							});
						}
						else
						{
							Window.SetStatus("Saved snapshot available. Click Compare to scan the model.");
						}
					}
					return;
				}
				if (flag11)
				{
					Window.SetTraceRows(ReadTraceHistory(doc));
					if (flag11)
					{
						Window.CollaboratorRefreshFailed("Open the Collaborators tab to load worksharing data.");
						return;
					}
				}
				if (flag13)
				{
					if (!doc.IsWorkshared)
					{
						string message = (doc.IsModelInCloud ? "This ACC cloud model is not enabled for Revit Cloud Worksharing, so Revit cannot provide element owners or last-saved-by names." : "This model is not workshared, so Revit has no collaborator ownership records to show.");
						Window?.SetCollaborators(new List<CollaboratorSummary>(), message);
						return;
					}
					_collaboratorProject = AuditProjectKey(doc);
					List<CollaboratorSummary> list3 = BuildCollaboratorSummaries(doc);
					string message2;
					if (list3.Count != 0)
					{
						message2 = (list3.Any((CollaboratorSummary person) => !person.HasElementRecords) ? "Workset owners are shown where available; element counts use Revit ownership and last-saved-by records. This is not a list of everyone connected to ACC." : null);
					}
					else
					{
						message2 = "Revit returned no workset owners or element ownership records for this workshared model. ACC activity history is not included.";
					}
					Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
					lock (TraceSync)
					{
						if (string.Equals(TraceKey(doc), TraceDocumentKey, StringComparison.OrdinalIgnoreCase))
						{
							foreach (TraceRecord item in TraceRows.Where((TraceRecord row) => row.Change != "Deleted"))
							{
								foreach (string item2 in SplitTraceIds(item.ElementId))
								{
									dictionary[item.User + "|" + item2] = item.Time;
								}
							}
						}
					}
					Window?.SetCollaborators(list3, message2, dictionary);
					return;
				}
				if (flag6)
				{
					if (requested == "Locate Collaborator Elements" && AuditProjectKey(doc) != _collaboratorProject)
					{
						locateFailed?.Invoke("Return to the collaborator snapshot project or refresh users.");
						return;
					}
					HashSet<ElementId> hashSet = new HashSet<ElementId>();
					HashSet<ElementId> hashSet2 = new HashSet<ElementId>();
					HashSet<ElementId> cadTypes = new HashSet<ElementId>();
					foreach (string item3 in requestedIds ?? new List<string>())
					{
						if (long.TryParse(item3, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
						{
							ElementId val2 = new ElementId(result);
							Element element = doc.GetElement(val2);
							if (element is RevitLinkType)
							{
								hashSet2.Add(val2);
							}
							else if (element is CADLinkType)
							{
								cadTypes.Add(val2);
							}
							else if (element != null)
							{
								hashSet.Add(val2);
							}
						}
					}
					if (hashSet2.Count > 0 && FilteredElementCollector.IsViewValidForElementIteration(doc, ((Element)doc.ActiveView).Id))
					{
						FilteredElementCollector val3 = new FilteredElementCollector(doc, ((Element)doc.ActiveView).Id);
						try
						{
							foreach (RevitLinkInstance item4 in val3.OfClass(typeof(RevitLinkInstance)))
							{
								RevitLinkInstance val4 = item4;
								if (hashSet2.Contains(((Element)val4).GetTypeId()) && val4.GetLinkDocument() != null && !((Element)val4).IsHidden(doc.ActiveView) && (!doc.ActiveView.IsTemporaryHideIsolateActive() || doc.ActiveView.IsElementVisibleInTemporaryViewMode((TemporaryViewMode)2, ((Element)val4).Id)))
								{
									hashSet.Add(((Element)val4).Id);
								}
							}
						}
						finally
						{
							((IDisposable)val3)?.Dispose();
						}
					}
					if (cadTypes.Count > 0 && FilteredElementCollector.IsViewValidForElementIteration(doc, ((Element)doc.ActiveView).Id))
					{
						using (var cadInstances = new FilteredElementCollector(doc, ((Element)doc.ActiveView).Id))
							foreach (ImportInstance instance in cadInstances.OfClass(typeof(ImportInstance)).Cast<ImportInstance>())
								if (instance.IsLinked && cadTypes.Contains(instance.GetTypeId()) && !instance.IsHidden(doc.ActiveView)) hashSet.Add(instance.Id);
					}
					if (hashSet.Count == 0)
					{
						string text;
						if (cadTypes.Count > 0)
						{
							text = "The CAD link has no visible instance in the active view.";
						}
						else if (hashSet2.Count <= 0)
						{
							text = "The selected result has no matching Revit element.";
						}
						else
						{
							text = (hashSet2.Any((ElementId id) => RevitLinkType.IsLoaded(doc, id)) ? "The link is not visible in this view. Use VV / VG to check Revit Links." : "The selected link is unloaded. Reload it before locating it.");
						}
						if (locateFailed != null)
						{
							locateFailed(text);
						}
						else
						{
							Window?.SetStatus(text);
						}
						return;
					}
					app.ActiveUIDocument.Selection.SetElementIds((ICollection<ElementId>)hashSet);
					try
					{
						BIMlify.QuantityLocateSupport.ShowElements(app.ActiveUIDocument, (ICollection<ElementId>)hashSet);
					}
					catch (Exception) when (requested == "Locate Collaborator Elements" || hashSet2.Count > 0)
					{
						if (locateFailed != null)
						{
							locateFailed("Selected the matching elements. Revit could not zoom to them.");
						}
						else
						{
							Window?.SetStatus("Selected the matching elements. Revit could not zoom to them.");
						}
						return;
					}
					string text2 = (BIMlify.QuantityLocateSupport.LastResult == "ZOOMED") ? ("Located " + hashSet.Count + " selected Revit element(s) and zoomed to a visible view.") : ((BIMlify.QuantityLocateSupport.LastResult == "NOT_VISIBLE") ? ("Selected " + hashSet.Count + " element(s). They are not visible in an open Revit view.") : ((BIMlify.QuantityLocateSupport.LastResult == "NO_GEOMETRY") ? ("Selected " + hashSet.Count + " element(s). No visible geometry is available to zoom to.") : ("Located " + hashSet.Count + " selected Revit element(s).")));
					if (locateFailed != null)
					{
						locateFailed(text2);
					}
					else
					{
						Window?.SetStatus(text2);
					}
					return;
				}
				if (flag2)
				{
					if (string.IsNullOrWhiteSpace(requestedPdfSheetNumber) || string.IsNullOrWhiteSpace(requestedPdfSheetName))
					{
						throw new InvalidOperationException("Sheet number and sheet name cannot be empty.");
					}
					Element element2 = doc.GetElement(new ElementId(requestedPdfSheetId));
					ViewSheet val5 = (ViewSheet)(object)((element2 is ViewSheet) ? element2 : null);
					if (val5 == null || val5.IsPlaceholder)
					{
						throw new InvalidOperationException("The selected sheet is no longer available.");
					}
					Transaction val6 = new Transaction(doc, "BIMlify — Edit sheet number and name");
					try
					{
						val6.Start();
						val5.SheetNumber = requestedPdfSheetNumber.Trim();
						((Element)val5).Name = requestedPdfSheetName.Trim();
						val6.Commit();
					}
					finally
					{
						((IDisposable)val6)?.Dispose();
					}
					List<PdfSheetInfo> pdfSheets = (from x in (from ViewSheet x in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
							where !x.IsPlaceholder
							select x).OrderBy((ViewSheet x) => x.SheetNumber, StringComparer.OrdinalIgnoreCase)
						select new PdfSheetInfo
						{
							Id = ((Element)x).Id.Value,
							Number = (x.SheetNumber ?? ""),
							Name = (((Element)x).Name ?? ""),
							ProjectName = Path.GetFileNameWithoutExtension(doc.Title),
							ProjectIdentity = AuditProjectKey(doc),
							UniqueId = ((Element)x).UniqueId
						}).ToList();
					Window?.SetPdfSheets(pdfSheets);
					Window?.SetStatusForTool("PDF Batch Export", "Updated sheet " + requestedPdfSheetNumber.Trim() + " — " + requestedPdfSheetName.Trim() + ".");
					return;
				}
				switch (requested)
				{
				case "PDF Batch Load":
				{
					List<PdfSheetInfo> pdfSheets2 = (from x in (from ViewSheet x in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
							where !x.IsPlaceholder
							select x).OrderBy((ViewSheet x) => x.SheetNumber, StringComparer.OrdinalIgnoreCase)
						select new PdfSheetInfo
						{
							Id = ((Element)x).Id.Value,
							Number = (x.SheetNumber ?? ""),
							Name = (((Element)x).Name ?? ""),
							ProjectName = Path.GetFileNameWithoutExtension(doc.Title),
							ProjectIdentity = AuditProjectKey(doc),
							UniqueId = ((Element)x).UniqueId
						}).ToList();
					Window?.SetPdfSheets(pdfSheets2);
					return;
				}
				case "PDF Batch Export":
				{
					string pdfExportSucceeded = ExportPdf(doc, Window.PdfRequest);
					Window?.SetPdfExportSucceeded(pdfExportSucceeded);
					return;
				}
				case "QA inventory":
				{
					if (!Window.IsToolSelected(_editTool))
					{
						return;
					}
					string text3 = AuditProjectKey(doc);
					List<InventoryEdit> pendingInventoryEdits = _pendingInventoryEdits;
					_pendingInventoryEdits = new List<InventoryEdit>();
					if (pendingInventoryEdits.Count > 0)
					{
						if (text3 != _inventoryProject)
						{
							throw new InvalidOperationException("Return to the project that produced this table.");
						}
						List<Tuple<InventoryEdit, Tuple<string, Action<string>>>> list4 = new List<Tuple<InventoryEdit, Tuple<string, Action<string>>>>();
						foreach (InventoryEdit item5 in pendingInventoryEdits)
						{
							Element element3 = doc.GetElement(item5.Row.UniqueId);
							if (element3 == null || !AuditFields(element3).TryGetValue(item5.Row.Field, out var value))
							{
								throw new InvalidOperationException("One or more fields are no longer writable.");
							}
							if (!string.Equals(value.Item1 ?? "", item5.Row.Value ?? "", StringComparison.Ordinal))
							{
								throw new InvalidOperationException("A value changed in Revit. Reload the table and try again.");
							}
							list4.Add(Tuple.Create(item5, value));
						}
						Transaction val7 = new Transaction(doc, "BIMlify edit project element");
						try
						{
							val7.Start();
							foreach (Tuple<InventoryEdit, Tuple<string, Action<string>>> item6 in list4)
							{
								item6.Item2.Item2(item6.Item1.Value);
							}
							if ((int)val7.Commit() != 3)
							{
								throw new InvalidOperationException("Revit did not save this change.");
							}
						}
						finally
						{
							((IDisposable)val7)?.Dispose();
						}
					}
					_inventoryProject = text3;
					HashSet<ElementId> hashSet3 = (Window.UseRevitSelection ? new HashSet<ElementId>(app.ActiveUIDocument.Selection.GetElementIds()) : null);
					if (!Window.IsToolSelected(_editTool))
					{
						return;
					}
					List<InventoryRow> list5 = BuildInventory(doc, _editTool, hashSet3);
					if (Window.IncludeRevitLinks)
					{
						foreach (Tuple<RevitLinkInstance, Document> item7 in LoadedAuditLinks(doc, hashSet3?.Select((ElementId id) => id.Value).ToHashSet()))
						{
							foreach (InventoryRow item8 in BuildInventory(item7.Item2, _editTool, null))
							{
								item8.Id = ((Element)item7.Item1).Id.Value + ":" + item8.Id;
								item8.Name = ((Element)item7.Item1).Name + " / " + item8.Name;
								item8.Field = null;
								list5.Add(item8);
							}
						}
					}
					Window.ShowInventory(list5);
					if (pendingInventoryEdits.Count > 0)
					{
						Window.SetStatus(pendingInventoryEdits.Count + " change(s) saved.");
					}
					return;
				}
				}
				_auditScope = ((Window.UseRevitSelection && ToolNames.Contains(requested)) ? new HashSet<long>(from id in app.ActiveUIDocument.Selection.GetElementIds()
					select id.Value) : null);
				if (_auditScope != null && _auditScope.Count == 0)
				{
					throw new InvalidOperationException("Select one or more elements in Revit before running this check.");
				}
				if (_auditScope != null && requested == "Naming Convention Checker")
				{
					foreach (long item9 in _auditScope.ToList())
					{
						Element element4 = doc.GetElement(new ElementId(item9));
						ElementId val8 = ((element4 != null) ? element4.GetTypeId() : null);
						if (val8 != (ElementId)null && val8 != ElementId.InvalidElementId)
						{
							_auditScope.Add(val8.Value);
						}
						FamilyInstance val9 = (FamilyInstance)(object)((element4 is FamilyInstance) ? element4 : null);
						if (val9 != null)
						{
							_auditScope.Add(((Element)val9.Symbol.Family).Id.Value);
						}
					}
				}
				List<ReportRow> inputRows = InputRows;
				InputRows = new List<ReportRow>();
				List<ReportRow> rows = Audit(doc, requested, inputRows);
				rows = ApplyAuditScope(rows);
				if (Window.IncludeRevitLinks && ToolNames.Contains(requested))
				{
					foreach (Tuple<RevitLinkInstance, Document> link in LoadedAuditLinks(doc, _auditScope))
					{
						try
						{
							rows.AddRange(from row in Audit(link.Item2, requested, inputRows)
								select new ReportRow(string.IsNullOrEmpty(row.ElementId) ? "" : (((Element)link.Item1).Id.Value + ":" + row.ElementId), row.Category, row.Element, row.Finding, ((Element)link.Item1).Name + " / " + row.Details, row.Stage));
						}
						catch (Exception ex2)
						{
							rows.Add(new ReportRow("", "Revit Links", ((Element)link.Item1).Name, "Link could not be checked", ex2.Message));
						}
					}
				}
				Window?.ShowRows(requested, rows);
			}
			catch (Exception ex3)
			{
				string text4;
				if (flag10)
				{
					text4 = "Model Change Log";
				}
				else
				{
					text4 = ((flag | flag2) ? "PDF Batch Export" : requested);
				}
				if (locateFailed != null)
				{
					locateFailed(ex3.Message);
				}
				else if (flag)
				{
					Window?.SetPdfLoadError(ex3.Message);
				}
				else if (flag3)
				{
					Window?.SetNwcViews(new List<NwcViewInfo>(), "Could not read 3D views: " + ex3.Message, (doc == null) ? null : Path.GetFileNameWithoutExtension(doc.Title));
				}
				else if (flag2)
				{
					try
					{
						List<PdfSheetInfo> pdfSheets3 = (from x in (from ViewSheet x in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
								where !x.IsPlaceholder
								select x).OrderBy((ViewSheet x) => x.SheetNumber, StringComparer.OrdinalIgnoreCase)
							select new PdfSheetInfo
							{
								Id = ((Element)x).Id.Value,
								Number = (x.SheetNumber ?? ""),
								Name = (((Element)x).Name ?? ""),
								ProjectName = Path.GetFileNameWithoutExtension(doc.Title),
								ProjectIdentity = AuditProjectKey(doc),
								UniqueId = ((Element)x).UniqueId
							}).ToList();
						Window?.SetPdfSheets(pdfSheets3);
					}
					catch
					{
					}
					Window?.SetStatusForTool(text4, "Could not update sheet: " + ex3.Message);
				}
				else if (flag13)
				{
					Window?.CollaboratorRefreshFailed("Could not read collaborator data: " + ex3.Message);
				}
				else if (saveLogImage || openLogImage)
				{
					Window?.SetStatus("Smart Log snapshot: " + ex3.Message);
				}
				else if (saveLocalSnapshot)
				{
					Window?.SetStatus("Could not save local snapshot: " + ex3.Message);
				}
				else if (flag12)
				{
					Window?.SetStatus("Could not load snapshot comparison: " + ex3.Message);
				}
				else if (requested == "QA inventory")
				{
					Window?.SetStatus("Could not edit result: " + ex3.Message);
				}
				else if (requested == "PDF Batch Export")
				{
					Window?.SetPdfExportFailed("Export failed: " + ex3.Message);
				}
				else
				{
					if (string.Equals(requested, "NWC Export", StringComparison.Ordinal))
					{
						Indicator.Stop();
					}
					Window?.SetStatusForTool(text4, text4 + " failed: " + ex3.Message);
				}
			}
		}
	}

	private sealed class ReportRow
	{
		internal string ElementId;

		internal string Category;

		internal string Element;

		internal string Finding;

		internal string Details;

		internal string Stage;

		internal ReportRow(string id, string category, string element, string finding, string details, string stage = "")
		{
			ElementId = id;
			Category = category;
			Element = element;
			Finding = finding;
			Details = details;
			Stage = stage ?? "";
		}
	}

	private sealed class InventoryRow
	{
		internal string UniqueId;

		internal string Id;

		internal string Category;

		internal string Name;

		internal string Field;

		internal string Value;

		internal string SheetNumber;
	}

	private sealed class InventoryEdit
	{
		internal InventoryRow Row;

		internal string Value;
	}

	private sealed class TraceRecord
	{
		internal string Time;

		internal string User;

		internal string Change;

		internal string ElementId;

		internal string Category;

		internal string Element;

		internal string Transaction;

		internal TraceRecord(string time, string user, string change, string id, string category, string element, string transaction)
		{
			Time = time ?? "";
			User = user ?? "";
			Change = change ?? "";
			ElementId = id ?? "";
			Category = category ?? "";
			Element = element ?? "";
			Transaction = transaction ?? "";
		}
	}

	internal sealed class CollaboratorSummary
	{
		internal string User;

		internal int OwnedElements;

		internal int LastChangedElements;

		internal bool HasElementRecords;

		internal List<string> OwnedElementIds;

		internal List<string> LastChangedElementIds;

		internal CollaboratorSummary(string user, int owned, int changed, bool hasElementRecords = true, List<string> ownedIds = null, List<string> changedIds = null)
		{
			User = user ?? "";
			OwnedElements = owned;
			LastChangedElements = changed;
			HasElementRecords = hasElementRecords;
			OwnedElementIds = ownedIds ?? new List<string>();
			LastChangedElementIds = changedIds ?? new List<string>();
		}
	}

	private sealed class TraceWindowOwner : IWin32Window
	{
		public IntPtr Handle { get; private set; }

		internal TraceWindowOwner(IntPtr handle)
		{
			Handle = handle;
		}
	}

	private sealed class SuiteForm : UserControl
	{
		private sealed class RoundedCard : Panel
		{
			internal RoundedCard()
			{
				SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
				Padding = new Padding(1);
			}

			protected override void OnSizeChanged(EventArgs e)
			{
				base.OnSizeChanged(e);
				if (Width >= 4 && Height >= 4)
				{
					Region region = Region;
					using (GraphicsPath path = RoundedButtonPath(new Rectangle(0, 0, Width - 1, Height - 1), 10))
					{
						Region = new Region(path);
					}
					region?.Dispose();
				}
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				base.OnPaint(e);
				if (Width < 4 || Height < 4)
				{
					return;
				}
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				using GraphicsPath path = RoundedButtonPath(new Rectangle(0, 0, Width - 1, Height - 1), 10);
				using Pen pen = new Pen(Color.FromArgb(220, 224, 229), 1f);
				e.Graphics.DrawPath(pen, path);
			}
		}

		private enum SidebarAction
		{
			Back,
			Home,
			Contact,
			Settings,
			Account
		}

		private sealed class ReviewCleanSidebar : Panel
		{
			private readonly Form _owner;

			private readonly Action _navigateHome;

			private readonly ToolTip _tip = new ToolTip
			{
				InitialDelay = 450,
				ReshowDelay = 100,
				AutoPopDelay = 4500,
				ShowAlways = true
			};

			private readonly Color _surface = Color.FromArgb(246, 240, 222);

			private readonly Color _iconColor = Color.FromArgb(86, 94, 101);

			private readonly Color _borderColor = Color.FromArgb(220, 216, 203);

			private SidebarAction? _hovered;

			internal ReviewCleanSidebar(Form owner, Action navigateHome)
			{
				_owner = owner;
				_navigateHome = navigateHome;
				Width = 58;
				MinimumSize = new Size(58, 0);
				BackColor = _surface;
				Padding = Padding.Empty;
				Margin = Padding.Empty;
				SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
				Cursor = Cursors.Hand;
				AccessibleRole = AccessibleRole.ToolBar;
				AccessibleName = "BIMlify navigation";
				_tip.SetToolTip(this, "BIMlify navigation");
				Disposed += (object s, EventArgs e) =>
				{
					_tip.Dispose();
				};
			}

			protected override void OnMouseMove(MouseEventArgs e)
			{
				SidebarAction? sidebarAction = HitTest(e.Location);
				if (sidebarAction != _hovered)
				{
					_hovered = sidebarAction;
					Invalidate();
					_tip.SetToolTip(this, sidebarAction.HasValue ? Description(sidebarAction.Value) : "BIMlify navigation");
				}
				base.OnMouseMove(e);
			}

			protected override void OnMouseLeave(EventArgs e)
			{
				_hovered = null;
				Invalidate();
				_tip.SetToolTip(this, "BIMlify navigation");
				base.OnMouseLeave(e);
			}

			protected override void OnMouseClick(MouseEventArgs e)
			{
				base.OnMouseClick(e);
				if (e.Button != MouseButtons.Left)
				{
					return;
				}
				SidebarAction? sidebarAction = HitTest(e.Location);
				if (sidebarAction.HasValue)
				{
					switch (sidebarAction.Value)
					{
					case SidebarAction.Back:
					case SidebarAction.Home:
						_navigateHome?.Invoke();
						break;
					case SidebarAction.Contact:
						DashboardEnhancements.InvokeBimlifyWindowAction("ShowContactOptions", _owner);
						break;
					case SidebarAction.Settings:
						DashboardEnhancements.InvokeBimlifyWindowAction("ShowSettings", _owner);
						break;
					case SidebarAction.Account:
						DashboardEnhancements.InvokeBimlifyWindowAction("ShowAccount", _owner);
						break;
					}
				}
			}

			protected override void OnPaintBackground(PaintEventArgs e)
			{
				e.Graphics.Clear(_surface);
				using (SolidBrush brush = new SolidBrush(_surface))
				{
					e.Graphics.FillRectangle(brush, ClientRectangle);
				}
				using Pen pen = new Pen(Color.FromArgb(205, 202, 189), 1f);
				e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
			}

			protected override void OnPaint(PaintEventArgs e)
			{
				base.OnPaint(e);
				e.Graphics.Clear(_surface);
				using (SolidBrush brush = new SolidBrush(_surface))
				{
					e.Graphics.FillRectangle(brush, ClientRectangle);
				}
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				e.Graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
				e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
				using (Pen pen = new Pen(Color.FromArgb(205, 202, 189), 1f))
				{
					e.Graphics.DrawLine(pen, Width - 1, 0, Width - 1, Height);
				}
				SidebarAction[] array = new SidebarAction[4]
				{
					SidebarAction.Home,
					SidebarAction.Contact,
					SidebarAction.Settings,
					SidebarAction.Account
				};
				foreach (SidebarAction sidebarAction in array)
				{
					Rectangle rectangle = ButtonBounds(sidebarAction);
					bool flag = _hovered.HasValue && _hovered.Value == sidebarAction;
					bool flag2 = sidebarAction == SidebarAction.Back || sidebarAction == SidebarAction.Home;
					using (GraphicsPath path = RoundedButtonPath(rectangle, 8))
					{
						Color color;
						if (flag)
						{
							color = Color.FromArgb(255, 249, 231);
						}
						else
						{
							color = (flag2 ? Color.FromArgb(255, 252, 242) : _surface);
						}
						using SolidBrush brush2 = new SolidBrush(color);
						Color color2;
						if (flag)
						{
							color2 = Color.FromArgb(214, 171, 61);
						}
						else
						{
							color2 = (flag2 ? Color.FromArgb(214, 171, 61) : _borderColor);
						}
						Color color3 = color2;
						float num;
						if (flag)
						{
							num = 1.15f;
						}
						else
						{
							num = (flag2 ? 0.6f : 0.6f);
						}
						using Pen pen2 = new Pen(color3, num);
						e.Graphics.FillPath(brush2, path);
						e.Graphics.DrawPath(pen2, path);
					}
					GraphicsState gstate = e.Graphics.Save();
					float num2 = (flag ? 1.14f : 1f);
					e.Graphics.TranslateTransform((float)rectangle.Left + (float)rectangle.Width / 2f, (float)rectangle.Top + (float)rectangle.Height / 2f);
					e.Graphics.ScaleTransform(num2, num2);
					e.Graphics.TranslateTransform(0f - ((float)rectangle.Left + (float)rectangle.Width / 2f), 0f - ((float)rectangle.Top + (float)rectangle.Height / 2f));
					DrawGlyph(e.Graphics, sidebarAction, rectangle);
					e.Graphics.Restore(gstate);
				}
			}

			private string Description(SidebarAction action)
			{
				return action switch
				{
					SidebarAction.Back => "Back to previous window", 
					SidebarAction.Home => "Home — return to BIMlify tools", 
					SidebarAction.Contact => "Contact BIMlify by email or LinkedIn", 
					SidebarAction.Settings => "BIMlify settings", 
					_ => "Account and subscription", 
				};
			}

			private Rectangle ButtonBounds(SidebarAction action)
			{
				int num = action switch
				{
					SidebarAction.Back => 10, 
					SidebarAction.Home => 10, 
					SidebarAction.Settings => Math.Max(68, ClientSize.Height - 112), 
					SidebarAction.Contact => Math.Max(18, Math.Max(68, ClientSize.Height - 112) - 48), 
					_ => Math.Max(112, ClientSize.Height - 62), 
				};
				return new Rectangle((ClientSize.Width - 42) / 2, num, 42, 42);
			}

			private SidebarAction? HitTest(Point point)
			{
				SidebarAction[] array = new SidebarAction[4]
				{
					SidebarAction.Home,
					SidebarAction.Contact,
					SidebarAction.Settings,
					SidebarAction.Account
				};
				foreach (SidebarAction sidebarAction in array)
				{
					if (ButtonBounds(sidebarAction).Contains(point))
					{
						return sidebarAction;
					}
				}
				return null;
			}

			private void DrawGlyph(Graphics graphics, SidebarAction action, Rectangle bounds)
			{
				using Pen pen = new Pen((action == SidebarAction.Back || action == SidebarAction.Home) ? Color.FromArgb(214, 171, 61) : _iconColor, 2f);
				LineCap startCap = (pen.EndCap = LineCap.Round);
				pen.StartCap = startCap;
				float num = (float)bounds.Left + (float)bounds.Width / 2f;
				float num2 = (float)bounds.Top + (float)bounds.Height / 2f;
				switch (action)
				{
				case SidebarAction.Back:
					graphics.DrawLine(pen, num + 2f, num2 - 8f, num - 6f, num2);
					graphics.DrawLine(pen, num - 6f, num2, num + 2f, num2 + 8f);
					graphics.DrawLine(pen, num - 6f, num2, num + 6f, num2);
					break;
				case SidebarAction.Home:
					graphics.DrawLines(pen, new PointF[3]
					{
						new PointF(num - 10f, num2 - 1f),
						new PointF(num, num2 - 10f),
						new PointF(num + 10f, num2 - 1f)
					});
					graphics.DrawLine(pen, num - 7f, num2 - 2f, num - 7f, num2 + 9f);
					graphics.DrawLine(pen, num + 7f, num2 - 2f, num + 7f, num2 + 9f);
					graphics.DrawLine(pen, num - 7f, num2 + 9f, num - 2f, num2 + 9f);
					graphics.DrawLine(pen, num + 2f, num2 + 9f, num + 7f, num2 + 9f);
					graphics.DrawLine(pen, num - 2f, num2 + 9f, num - 2f, num2 + 3f);
					graphics.DrawLine(pen, num + 2f, num2 + 9f, num + 2f, num2 + 3f);
					graphics.DrawLine(pen, num - 2f, num2 + 3f, num + 2f, num2 + 3f);
					break;
				case SidebarAction.Contact:
					graphics.DrawRectangle(pen, num - 10f, num2 - 7f, 20f, 14f);
					graphics.DrawLine(pen, num - 10f, num2 - 6f, num, num2 + 1f);
					graphics.DrawLine(pen, num, num2 + 1f, num + 10f, num2 - 6f);
					break;
				case SidebarAction.Settings:
				{
					for (int i = 0; i < 8; i++)
					{
						double num3 = (double)i * Math.PI / 4.0;
						graphics.DrawLine(pen, num + (float)Math.Cos(num3) * 8f, num2 + (float)Math.Sin(num3) * 8f, num + (float)Math.Cos(num3) * 11f, num2 + (float)Math.Sin(num3) * 11f);
					}
					graphics.DrawEllipse(pen, num - 8f, num2 - 8f, 16f, 16f);
					graphics.DrawEllipse(pen, num - 3f, num2 - 3f, 6f, 6f);
					break;
				}
				case SidebarAction.Account:
					graphics.DrawEllipse(pen, num - 4f, num2 - 10f, 8f, 8f);
					graphics.DrawArc(pen, num - 10f, num2 - 1f, 20f, 17f, 190f, 160f);
					break;
				}
			}
		}

		private readonly SuiteHandler _handler;

		private readonly string _standaloneTool;

		private readonly string _standaloneTitle;

		private readonly ListBox _tools = new ListBox();

		private readonly DataGridView _grid = new DataGridView();

		private readonly DataGridView _traceGrid = new DataGridView();

		private TabControl _changeLogTabs;

		private TabPage _smartTracePage;

		private TabPage _smartLogPage;

		private readonly DataGridView _versionGrid = new DataGridView();

		private TabPage _versionsPage;

		private TabPage _collaboratorsPage;

		private TabControl _smartMapTabs;

		private TabControl _smartExportTabs;

		private TabPage _pdfExportPage;

		private TabPage _nwcExportPage;

		private TextBox _nwcFolder;

		private TextBox _nwcFileName;

		private ComboBox _nwcScope;

		private CheckedListBox _nwcViewPicker;

		private TextBox _nwcViewSearch;

		private readonly HashSet<long> _nwcSelectedViewIds = new HashSet<long>();

		private GoldCheckBox _nwcRoomAttribute;

		private GoldCheckBox _nwcFindMaterials;

		private GoldCheckBox _nwcExportUrls;

		private GoldCheckBox _nwcParts;

		private GoldCheckBox _nwcLights;

		private GoldCheckBox _nwcHideShaftOpeningLines;

		private GoldCheckBox _nwcHideMasses;

		private GoldCheckBox _nwcHideLines;

		private GoldCheckBox _nwcOpenAfterExport;

		private NumericUpDown _nwcFacetingFactor;

		private ComboBox _nwcCoordinates;

		private ComboBox _nwcParameters;

		private GoldCheckBox _nwcLinks;

		private GoldCheckBox _nwcElementIds;

		private GoldCheckBox _nwcRooms;

		private GoldCheckBox _nwcDivideLevels;

		private GoldCheckBox _nwcLinkedCad;

		private GoldCheckBox _nwcElementProperties;

		private Label _nwcReadiness;

		private Button _nwcExportButton;

		private Form _nwcOptionsForm;

		private bool _nwcViewsRequested;

		private bool _nwcFileNameEdited;

		private bool _settingNwcProjectName;

		private bool _lastNwcNameWasUserEdited;

		private string _nwcProjectName = "";

		private List<NwcViewInfo> _nwcAvailableViews = new List<NwcViewInfo>();

		private string _nwcReadinessMessage = "Preflight: the output folder, file name, view scope, and installed Navisworks exporter are checked before export.";

		private NwcExportRequest _lastNwcRequest;

		private Panel _smartMapContent;

		private TabPage _parameterMappingPage;

		private TabPage _excelRevitCheckerPage;

		private readonly DataGridView _collaboratorsGrid = new DataGridView();

		private readonly Label _collaboratorsSummary = new Label();

		private readonly Label _status = new Label();

		private readonly Label _toolTitle = new Label();

		private readonly Label _toolDescription = new Label();

		private readonly Panel _stageFilterBar = new Panel();

		private readonly ComboBox _stageFilter = new ComboBox();

		private readonly Label _filterLabel = new Label();

		private bool _updatingFilter;

		private readonly Button _run = new Button();

		private readonly Button _saveInventory = new Button();

		private readonly Button _locate = new Button();

		private readonly Button _import = new Button();

		private readonly Button _export = new Button();

		private readonly Button _snapshot = new Button();

		private readonly Button _trace = new Button();

		private readonly Button _refreshCollaborators = new Button();

		private readonly Button _addTask = new Button();

		private readonly Button _deleteTask = new Button();

		private readonly FlowLayoutPanel _actions = new FlowLayoutPanel();

		private readonly List<ReportRow> _inputRows = new List<ReportRow>();

		private List<PdfSheetInfo> _pdfSheets;

		private Form _pdfOptionsForm;

		private Action<string, bool> _pdfExportProgress;

		private List<string> _lodRules = new List<string>();

		internal string _lodStage = "Design Development";

		private string _inputForTool = "";

		private List<ReportRow> _rows = new List<ReportRow>();

		private string _rowsForTool = "";

		private bool _loadingPdfSheets;

		private bool _pdfEditPending;

		private readonly Dictionary<string, InventoryEdit> _inventoryChanges = new Dictionary<string, InventoryEdit>(StringComparer.Ordinal);

		private bool _gridLayoutQueued;

		private string _taskProjectKey = "";

		private string _taskProjectName = "";

		internal PdfExportRequest PdfRequest;

		internal NwcExportRequest NwcRequest;

		private static readonly Font ExportLabelFont = new Font("Segoe UI", 7.8f);

		private readonly CheckBox _onlySelected = new CheckBox
		{
			Text = "Use current Revit selection",
			Font = new Font("Segoe UI", 7.8f),
			AutoSize = true,
			Left = 344,
			Top = 8
		};

		private readonly CheckBox _includeRevitLinks = new CheckBox
		{
			Text = "Include Revit Links",
			Font = new Font("Segoe UI", 7.8f),
			AutoSize = true,
			Left = 520,
			Top = 8,
			Visible = false
		};

		private readonly TextBox _sheetAuditSearch = new TextBox
		{
			AccessibleName = "Search sheets by number or name",
			Visible = false
		};

		private const string AllSheetFindings = "All findings";

		private const string AllDoorWindowCategories = "Doors and windows";

		private bool _collaboratorsLoaded;

		private bool _collaboratorsLoading;

		private bool _snapshotPreviewRequested;

		private Button[] _versionActions = Array.Empty<Button>();

		private Dictionary<string, string> _collaboratorTraceTimes = new Dictionary<string, string>();

		private TabControl _auditTabs;

		private TabPage _auditEditPage;

		private DataGridView _inventory;

		private AuditScanningLabel _auditLoading;

		private Timer _auditLoadTimer;

		private readonly ComboBox _linkAction = new ComboBox();

		private readonly Label _linkActionLabel = new Label();

		private readonly ComboBox _quantityGrouping = new ComboBox();

		internal bool IncludeRevitLinks => _includeRevitLinks.Visible && _includeRevitLinks.Checked;

		internal bool UseRevitSelection => _onlySelected.Visible && _onlySelected.Checked;

		internal SuiteForm(SuiteHandler handler, string standaloneTool, string standaloneTitle)
		{
			_handler = handler;
			_standaloneTool = standaloneTool;
			_standaloneTitle = standaloneTitle;
			Dock = DockStyle.Fill;
			MinimumSize = new Size(0, 0);
			AutoScaleMode = AutoScaleMode.Dpi;
			BackColor = Color.FromArgb(238, 241, 245);
			ForeColor = Color.FromArgb(55, 67, 79);
			Font = new Font("Segoe UI", 9f);
			ApplyReviewCleanWindowFrame();
			Resize += (object s, EventArgs e) =>
			{
				ApplyReviewCleanWindowFrame();
			};
			Paint += (object s, PaintEventArgs e) =>
			{
				if (ClientSize.Width < 4 || ClientSize.Height < 4)
				{
					return;
				}
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				using Pen pen = new Pen(Color.FromArgb(222, 227, 233), 1f);
				using GraphicsPath path = ReviewCleanFramePath(new Rectangle(0, 0, ClientSize.Width - 1, ClientSize.Height - 1), 14);
				e.Graphics.DrawPath(pen, path);
			};
			Form dashboardWindow = DashboardEnhancements.DashboardWindow;
			ReviewCleanSidebar reviewCleanSidebar = new ReviewCleanSidebar(dashboardWindow, ReturnToDashboard)
			{
				Dock = DockStyle.Left
			};
			DashboardEnhancements.AttachToolSearchButton(reviewCleanSidebar, dashboardWindow, 108, fromQualitySuite: true);
			TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				RowCount = 3,
				BackColor = Color.FromArgb(238, 241, 245),
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 128f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 64f));
			Panel head = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = Color.FromArgb(247, 247, 245),
				Padding = new Padding(18, 9, 4, 9)
			};
			Label title = new Label
			{
				Text = (string.IsNullOrEmpty(_standaloneTitle) ? "Smart QA/QC" : _standaloneTitle),
				AutoSize = false,
				Font = new Font("Segoe UI", 10f, FontStyle.Bold),
				ForeColor = Color.FromArgb(78, 85, 92),
				Left = 18,
				Top = 10,
				Width = 650,
				Height = 25,
				TextAlign = ContentAlignment.MiddleLeft,
				Padding = Padding.Empty
			};
			Label sub = new Label
			{
				Text = (string.IsNullOrEmpty(_standaloneTool) ? "Review model quality, coordination and delivery requirements." : HeaderDescription(_standaloneTool)),
				AutoSize = false,
				Font = new Font("Segoe UI", 8f),
				ForeColor = Color.FromArgb(102, 109, 118),
				Left = 18,
				Top = 38,
				Width = 680,
				Height = 24,
				TextAlign = ContentAlignment.MiddleLeft,
				Padding = Padding.Empty,
				AutoEllipsis = true
			};
			Panel brand = new Panel
			{
				Width = 132,
				Height = 116,
				Dock = DockStyle.Right,
				BackColor = head.BackColor
			};
			PictureBox pictureBox = new PictureBox
			{
				Left = 4,
				Top = 14,
				Width = 108,
				Height = 88,
				SizeMode = PictureBoxSizeMode.Zoom,
				BackColor = head.BackColor
			};
			string text = Path.Combine(Path.GetDirectoryName(typeof(BimQualitySuite).Assembly.Location), "Branding", "LogoMarkWordmarkGoldTransparent.png");
			try
			{
				if (File.Exists(text))
				{
					using Image original = Image.FromFile(text);
					pictureBox.Image = new Bitmap(original);
				}
			}
			catch
			{
			}
			brand.Controls.Add(pictureBox);
			head.Controls.Add(title);
			head.Controls.Add(sub);
			head.Controls.Add(brand);
			Action layoutHeaderText = () =>
			{
				int num3 = Math.Max(220, head.ClientSize.Width - brand.Width - 42);
				title.Width = num3;
				sub.Width = num3;
				title.Top = 10;
				title.Height = 25;
				sub.Top = 38;
				sub.Height = 24;
				if (TextRenderer.MeasureText(sub.Text ?? string.Empty, sub.Font, new Size(Math.Max(1, sub.Width), 1000), TextFormatFlags.NoPrefix | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height <= 22)
				{
					sub.Height = 22;
					sub.TextAlign = ContentAlignment.MiddleLeft;
				}
				int num4 = Math.Max(title.Bottom, sub.Bottom) - Math.Min(title.Top, sub.Top);
				int num5 = Math.Max(0, head.ClientSize.Height - 2 - 14 - num4);
				int num6 = num5 - Math.Min(title.Top, sub.Top);
				title.Top += num6;
				sub.Top += num6;
			};
			layoutHeaderText();
			head.Resize += (object s, EventArgs e) =>
			{
				layoutHeaderText();
			};
			head.Paint += (object s, PaintEventArgs e) =>
			{
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				int num3 = head.Height - 2;
				using (Pen pen = new Pen(Color.FromArgb(214, 171, 61), 2f))
				{
					e.Graphics.DrawLine(pen, 1, num3, head.Width - 2, num3);
				}
				using Pen pen2 = new Pen(Color.FromArgb(224, 194, 116), 1.25f);
				e.Graphics.DrawLine(pen2, 9, Math.Max(8, title.Top - 2), 9, Math.Min(head.Height - 12, sub.Bottom + 2));
			};
			Panel panel = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = Color.FromArgb(238, 241, 245),
				Padding = new Padding(12, 10, 12, 10)
			};
			RoundedCard roundedCard = new RoundedCard
			{
				Dock = DockStyle.Fill,
				BackColor = Color.White,
				Padding = new Padding(8)
			};
			roundedCard.Width = 270;
			Label value = new Label
			{
				Text = "SMART QA/QC TOOLS",
				Dock = DockStyle.Top,
				Height = 28,
				TextAlign = ContentAlignment.MiddleLeft,
				Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
				ForeColor = Color.FromArgb(55, 67, 79),
				BackColor = Color.White
			};
			_tools.Dock = DockStyle.Fill;
			_tools.BorderStyle = BorderStyle.None;
			_tools.BackColor = Color.White;
			_tools.ForeColor = Color.FromArgb(55, 67, 79);
			_tools.Font = new Font("Segoe UI", 9f);
			_tools.DrawMode = DrawMode.OwnerDrawVariable;
			_tools.ItemHeight = 26;
			_tools.IntegralHeight = false;
			IEnumerable<string> source = (string.IsNullOrEmpty(_standaloneTool) ? ToolNames : ((!string.Equals(_standaloneTool, "Parameter Mapping", StringComparison.Ordinal)) ? ((!string.Equals(_standaloneTool, "PDF Batch Export", StringComparison.Ordinal)) ? new string[1] { _standaloneTool } : new string[2] { "PDF Batch Export", "NWC Export" }) : new string[2] { "Parameter Mapping", "Excel ↔ Revit Data Checker" }));
			foreach (string item in source.Where((string name) => name != "Model Health Score").Concat(source.Where((string name) => name == "Model Health Score")))
			{
				_tools.Items.Add(item);
			}
			_tools.MeasureItem += (object sender, MeasureItemEventArgs args) =>
			{
				args.ItemHeight = ((args.Index >= 0 && string.Equals(Convert.ToString(_tools.Items[args.Index]), "Model Health Score", StringComparison.Ordinal)) ? 40 : 26);
			};
			_tools.SelectedIndex = 0;
			_tools.DrawItem += (object s, DrawItemEventArgs e) =>
			{
				if (e.Index >= 0)
				{
					bool flag3 = (e.State & DrawItemState.Selected) != 0;
					bool flag4 = string.Equals(Convert.ToString(_tools.Items[e.Index]), "Model Health Score", StringComparison.Ordinal);
					Rectangle rect = e.Bounds;
					if (flag4)
					{
						using (SolidBrush brush = new SolidBrush(Color.White))
						{
							e.Graphics.FillRectangle(brush, e.Bounds);
						}
						using (Pen pen = new Pen(Color.FromArgb(242, 219, 155), 2f))
						{
							e.Graphics.DrawLine(pen, e.Bounds.Left + 8, e.Bounds.Top + 7, e.Bounds.Right - 8, e.Bounds.Top + 7);
						}
						rect = new Rectangle(e.Bounds.Left, e.Bounds.Top + 14, e.Bounds.Width, e.Bounds.Height - 14);
					}
					using (SolidBrush brush2 = new SolidBrush(flag3 ? Color.FromArgb(255, 247, 226) : (flag4 ? Color.FromArgb(241, 243, 245) : Color.White)))
					{
						e.Graphics.FillRectangle(brush2, rect);
					}
					if (flag4)
					{
						Rectangle rectangle = Rectangle.Inflate(rect, -2, -2);
						using Pen pen2 = new Pen(Color.FromArgb(168, 176, 184), 2f);
						e.Graphics.DrawLine(pen2, rectangle.Left, rectangle.Top + 2, rectangle.Left, rectangle.Bottom - 2);
					}
					else if (flag3)
					{
						using Pen pen3 = new Pen(Color.FromArgb(214, 171, 61), 2f);
						e.Graphics.DrawLine(pen3, rect.Left + 1, rect.Top + 2, rect.Left + 1, rect.Bottom - 2);
					}
					TextRenderer.DrawText(e.Graphics, Convert.ToString(_tools.Items[e.Index]), _tools.Font, Rectangle.Inflate(rect, -9, 0), Color.FromArgb(55, 67, 79), TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
			};
			roundedCard.Controls.Add(_tools);
			roundedCard.Controls.Add(value);
			RoundedCard roundedCard2 = new RoundedCard
			{
				Dock = DockStyle.Fill,
				BackColor = Color.White,
				Padding = new Padding(10)
			};
			Panel panel2 = new Panel
			{
				Dock = DockStyle.Top,
				Height = 62,
				BackColor = Color.White,
				Padding = new Padding(8, 8, 12, 6)
			};
			_toolTitle.Dock = DockStyle.Top;
			_toolTitle.Height = 20;
			_toolTitle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
			_toolTitle.ForeColor = Color.FromArgb(55, 67, 79);
			_toolTitle.Text = "Workset Checker";
			_toolDescription.Dock = DockStyle.Fill;
			_toolDescription.Font = new Font("Segoe UI", 8f);
			_toolDescription.ForeColor = Color.FromArgb(105, 117, 129);
			_toolDescription.TextAlign = ContentAlignment.MiddleLeft;
			_toolDescription.Text = ToolDescription(_toolTitle.Text);
			panel2.Controls.Add(_toolDescription);
			panel2.Controls.Add(_toolTitle);
			_stageFilterBar.Dock = DockStyle.Top;
			_stageFilterBar.Height = 38;
			_stageFilterBar.BackColor = Color.White;
			_stageFilterBar.Visible = true;
			_stageFilterBar.Controls.Add(_onlySelected);
			_stageFilterBar.Controls.Add(_includeRevitLinks);
			_includeRevitLinks.CheckedChanged += (object sender, EventArgs args) =>
			{
				ScheduleAuditLoad();
			};
			_filterLabel.Text = "Filter by category";
			_filterLabel.SetBounds(14, 9, 116, 20);
			_filterLabel.Font = new Font("Segoe UI", 8f);
			_filterLabel.ForeColor = Color.FromArgb(105, 117, 129);
			_filterLabel.TextAlign = ContentAlignment.MiddleLeft;
			_filterLabel.BackColor = Color.White;
			_stageFilter.SetBounds(136, 5, 190, 27);
			_stageFilter.DropDownStyle = ComboBoxStyle.DropDownList;
			_stageFilter.Font = new Font("Segoe UI", 8.5f);
			_stageFilter.SelectedIndexChanged += (object s, EventArgs e) =>
			{
				if (!_updatingFilter)
				{
					ApplyStageFilter();
				}
			};
			_stageFilterBar.Controls.Add(_filterLabel);
			_stageFilterBar.Controls.Add(_stageFilter);
			_sheetAuditSearch.AutoSize = false;
			_sheetAuditSearch.SetBounds(112, 7, 190, 23);
			SearchGlyph.Attach(_sheetAuditSearch);
			_sheetAuditSearch.Font = _stageFilter.Font;
			_sheetAuditSearch.TextChanged += (object s, EventArgs e) =>
			{
				ApplyStageFilter();
			};
			_stageFilterBar.Controls.Add(_sheetAuditSearch);
			_linkActionLabel.Text = "Link action";
			_linkActionLabel.SetBounds(346, 9, 72, 20);
			_linkActionLabel.Font = _filterLabel.Font;
			_linkActionLabel.ForeColor = _filterLabel.ForeColor;
			_linkActionLabel.TextAlign = ContentAlignment.MiddleLeft;
			_linkAction.SetBounds(422, 5, 214, 27);
			_linkAction.DropDownStyle = _stageFilter.DropDownStyle;
			_linkAction.Font = _stageFilter.Font;
			_linkAction.AccessibleName = "Link action";
			_linkAction.Items.AddRange(new object[3] { "Refresh links", "Reload selected link", "Change selected link path" });
			_linkAction.SelectedIndex = 0;
			_linkActionLabel.Visible = (_linkAction.Visible = _standaloneTool == "Smart Links");
			_linkAction.SelectedIndexChanged += (object s, EventArgs e) =>
			{
				ConfigureButtons();
			};
			_stageFilterBar.Controls.Add(_linkActionLabel);
			_stageFilterBar.Controls.Add(_linkAction);
			Label label = new Label
			{
				Text = "Group quantities by",
				Font = _filterLabel.Font,
				ForeColor = _filterLabel.ForeColor,
				TextAlign = ContentAlignment.MiddleLeft
			};
			label.SetBounds(346, 9, 114, 20);
			_quantityGrouping.SetBounds(464, 5, _stageFilter.Width, 27);
			_quantityGrouping.DropDownStyle = _stageFilter.DropDownStyle;
			_quantityGrouping.Font = _stageFilter.Font;
			_quantityGrouping.AccessibleName = label.Text;
			_quantityGrouping.Items.AddRange(new object[2] { "Category", "Level" });
			_quantityGrouping.SelectedIndex = 0;
			label.Visible = (_quantityGrouping.Visible = _standaloneTool == "Quantity Reports");
			_stageFilterBar.Controls.Add(label);
			_stageFilterBar.Controls.Add(_quantityGrouping);
			Panel gridFrame = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = Color.White,
				Padding = new Padding(1),
				Margin = new Padding(0, 8, 0, 0)
			};
			_grid.Dock = DockStyle.Fill;
			_grid.BackgroundColor = Color.White;
			_grid.BorderStyle = BorderStyle.None;
			_grid.AllowUserToAddRows = false;
			_grid.AllowUserToDeleteRows = false;
			_grid.AllowUserToResizeColumns = true;
			_grid.ReadOnly = true;
			_grid.RowHeadersVisible = false;
			_grid.AutoGenerateColumns = false;
			_grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
			_grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
			_grid.MultiSelect = true;
			ReportGridStyle.Apply(_grid);
			_grid.Columns.Add("Id", "Revit Element ID");
			_grid.Columns.Add("Category", "Category");
			_grid.Columns.Add("Element", "Element");
			_grid.Columns.Add("Finding", "Finding");
			_grid.Columns.Add("Details", "Details");
			_grid.Columns.Add("Stage", "Stage");
			_grid.Columns["Stage"].Visible = false;
			int[] array = new int[6] { 88, 80, 205, 115, 160, 120 };
			int[] array2 = new int[6] { 70, 68, 112, 88, 110, 90 };
			for (int num = 0; num < _grid.Columns.Count; num++)
			{
				_grid.Columns[num].Width = array[num];
				_grid.Columns[num].MinimumWidth = array2[num];
			}
			_grid.SizeChanged += (object s, EventArgs e) =>
			{
				QueueGridColumnLayout();
			};
			_grid.HandleCreated += (object s, EventArgs e) =>
			{
				QueueGridColumnLayout();
			};
			_grid.CellEndEdit += (object s, DataGridViewCellEventArgs e) =>
			{
				if (!DashboardEnhancements.IsCancellingGridEdit(_grid))
				{
					SavePdfSheetEdit(e);
				}
			};
			gridFrame.Controls.Add(_grid);
			if (string.IsNullOrEmpty(_standaloneTool))
			{
				AddInventoryTabs(gridFrame);
			}
			else if (string.Equals(_standaloneTool, "Quantity Reports", StringComparison.Ordinal))
			{
				_auditLoading = new AuditScanningLabel
				{
					BackgroundSource = () => _grid,
					Visible = false,
					Size = new Size(210, 28),
					TextAlign = ContentAlignment.MiddleCenter,
					BackColor = Color.White,
					ForeColor = Color.FromArgb(105, 117, 129),
					Font = new Font("Segoe UI", 7.5f),
					BorderStyle = BorderStyle.None
				};
				gridFrame.Controls.Add(_auditLoading);
				gridFrame.Resize += (object sender, EventArgs args) =>
				{
					CenterScanningMessage();
				};
				CenterScanningMessage();
			}
			if (string.Equals(_standaloneTool, "Parameter Mapping", StringComparison.Ordinal))
			{
				_smartMapTabs = new TabControl
				{
					Dock = DockStyle.Fill,
					Font = new Font("Segoe UI", 8.5f),
					Padding = new Point(12, 4),
					BackColor = Color.White,
					DrawMode = TabDrawMode.OwnerDrawFixed,
					SizeMode = TabSizeMode.Fixed,
					ItemSize = new Size(230, 30)
				};
				_smartMapTabs.DrawItem += (object s, DrawItemEventArgs e) =>
				{
					if (e.Index >= 0 && e.Index < _smartMapTabs.TabPages.Count)
					{
						Rectangle bounds = e.Bounds;
						bool flag3 = e.Index == _smartMapTabs.SelectedIndex;
						using (SolidBrush brush = new SolidBrush(flag3 ? Color.White : Color.FromArgb(222, 226, 231)))
						{
							e.Graphics.FillRectangle(brush, bounds);
						}
						using (Pen pen = new Pen(Color.FromArgb(161, 169, 178), 1f))
						{
							e.Graphics.DrawRectangle(pen, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
						}
						using (Font font = new Font(_smartMapTabs.Font, flag3 ? FontStyle.Bold : FontStyle.Regular))
						{
							TextRenderer.DrawText(e.Graphics, _smartMapTabs.TabPages[e.Index].Text, font, Rectangle.Inflate(bounds, -5, -2), Color.FromArgb(67, 76, 86), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
						}
						if (flag3)
						{
							using (Pen pen2 = new Pen(Color.FromArgb(220, 177, 82), 2f))
							{
								e.Graphics.DrawLine(pen2, bounds.Left + 1, bounds.Bottom - 2, bounds.Right - 2, bounds.Bottom - 2);
							}
						}
					}
				};
				_parameterMappingPage = new TabPage("Parameter Mapping")
				{
					BackColor = Color.White,
					Padding = new Padding(8)
				};
				_excelRevitCheckerPage = new TabPage("Excel ↔ Revit Data Checker")
				{
					BackColor = Color.White,
					Padding = new Padding(8)
				};
				_smartMapContent = new Panel
				{
					Dock = DockStyle.Fill,
					BackColor = Color.White
				};
				_smartMapContent.Controls.Add(gridFrame);
				_smartMapContent.Controls.Add(_stageFilterBar);
				_smartMapContent.Controls.Add(panel2);
				_parameterMappingPage.Controls.Add(_smartMapContent);
				_smartMapTabs.TabPages.Add(_parameterMappingPage);
				_smartMapTabs.TabPages.Add(_excelRevitCheckerPage);
				_smartMapTabs.SelectedIndexChanged += (object s, EventArgs e) =>
				{
					TabPage selectedTab = _smartMapTabs.SelectedTab;
					if (selectedTab != null && _smartMapContent != null)
					{
						_smartMapContent.Parent?.Controls.Remove(_smartMapContent);
						selectedTab.Controls.Add(_smartMapContent);
						int num3 = ((selectedTab == _excelRevitCheckerPage) ? 1 : 0);
						if (_tools.SelectedIndex != num3)
						{
							_tools.SelectedIndex = num3;
						}
						ConfigureButtons();
					}
				};
				roundedCard2.Controls.Add(_smartMapTabs);
			}
			else if (string.Equals(_standaloneTool, "Model Change Log", StringComparison.Ordinal))
			{
				_changeLogTabs = new TabControl
				{
					Dock = DockStyle.Fill,
					Font = new Font("Segoe UI", 8.5f),
					Padding = new Point(12, 4),
					BackColor = Color.White,
					DrawMode = TabDrawMode.OwnerDrawFixed,
					SizeMode = TabSizeMode.Fixed,
					ItemSize = new Size(152, 30)
				};
				_changeLogTabs.DrawItem += (object s, DrawItemEventArgs e) =>
				{
					if (e.Index >= 0 && e.Index < _changeLogTabs.TabPages.Count)
					{
						Rectangle bounds = e.Bounds;
						bool flag3 = e.Index == _changeLogTabs.SelectedIndex;
						using (SolidBrush brush = new SolidBrush(flag3 ? Color.White : Color.FromArgb(222, 226, 231)))
						{
							e.Graphics.FillRectangle(brush, bounds);
						}
						using (Pen pen = new Pen(Color.FromArgb(161, 169, 178), 1f))
						{
							e.Graphics.DrawRectangle(pen, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
						}
						using (Font font = new Font(_changeLogTabs.Font, flag3 ? FontStyle.Bold : FontStyle.Regular))
						{
							TextRenderer.DrawText(e.Graphics, _changeLogTabs.TabPages[e.Index].Text, font, Rectangle.Inflate(bounds, -5, -2), Color.FromArgb(67, 76, 86), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
						}
						if (flag3)
						{
							using (Pen pen2 = new Pen(Color.FromArgb(220, 177, 82), 2f))
							{
								e.Graphics.DrawLine(pen2, bounds.Left + 1, bounds.Bottom - 2, bounds.Right - 2, bounds.Bottom - 2);
							}
						}
					}
				};
				_smartTracePage = new TabPage("Smart Trace")
				{
					BackColor = Color.White,
					Padding = new Padding(8)
				};
				_smartLogPage = new TabPage("Smart Log")
				{
					BackColor = Color.White,
					Padding = new Padding(8)
				};
				_collaboratorsPage = new TabPage("Collaborators")
				{
					BackColor = Color.White,
					Padding = new Padding(8)
				};
				Panel panel3 = new Panel
				{
					Dock = DockStyle.Top,
					Height = 58,
					BackColor = Color.White,
					Padding = new Padding(8, 6, 8, 4)
				};
				Label value2 = new Label
				{
					Text = "Live Model Changes",
					Dock = DockStyle.Top,
					Height = 20,
					Font = new Font("Segoe UI", 9f, FontStyle.Bold),
					ForeColor = Color.FromArgb(55, 67, 79),
					BackColor = Color.White
				};
				Label value3 = new Label
				{
					Text = "Records Revit change events while tracking. Time is local; user is the signed-in Revit session, not verified authorship or ACC history.",
					Dock = DockStyle.Fill,
					Font = new Font("Segoe UI", 7.5f),
					ForeColor = Color.FromArgb(105, 117, 129),
					BackColor = Color.White,
					AutoEllipsis = true,
					TextAlign = ContentAlignment.MiddleLeft
				};
				panel3.Controls.Add(value3);
				panel3.Controls.Add(value2);
				Panel panel4 = new Panel
				{
					Dock = DockStyle.Fill,
					BackColor = Color.White,
					Padding = new Padding(1),
					Margin = new Padding(0, 8, 0, 0)
				};
				_traceGrid.Dock = DockStyle.Fill;
				_traceGrid.BackgroundColor = Color.White;
				_traceGrid.BorderStyle = BorderStyle.None;
				_traceGrid.AllowUserToAddRows = false;
				_traceGrid.AllowUserToDeleteRows = false;
				_traceGrid.AllowUserToResizeColumns = true;
				_traceGrid.ReadOnly = true;
				_traceGrid.RowHeadersVisible = false;
				_traceGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
				_traceGrid.MultiSelect = true;
				_traceGrid.EnableHeadersVisualStyles = false;
				_traceGrid.ColumnHeadersHeight = 30;
				_traceGrid.RowTemplate.Height = 28;
				_traceGrid.Font = new Font("Segoe UI", 7.8f);
				_traceGrid.GridColor = Color.FromArgb(220, 224, 229);
				_traceGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(247, 247, 245);
				_traceGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(55, 67, 79);
				_traceGrid.ColumnHeadersDefaultCellStyle.SelectionBackColor = _traceGrid.ColumnHeadersDefaultCellStyle.BackColor;
				_traceGrid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(55, 67, 79);
				_traceGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
				_traceGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
				_traceGrid.DefaultCellStyle.BackColor = Color.White;
				_traceGrid.DefaultCellStyle.ForeColor = Color.FromArgb(55, 67, 79);
				_traceGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 240, 201);
				_traceGrid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(55, 67, 79);
				_traceGrid.DefaultCellStyle.Padding = new Padding(3, 2, 3, 2);
				_traceGrid.DefaultCellStyle.WrapMode = DataGridViewTriState.False;
				_traceGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 252);
				string[] array3 = new string[7] { "Local time", "Session user", "Change", "Element ID", "Category", "Element", "Revit transaction" };
				float[] array4 = new float[7] { 1.25f, 1f, 0.85f, 0.95f, 1.25f, 1.7f, 1.5f };
				for (int num2 = 0; num2 < array3.Length; num2++)
				{
					DataGridViewColumn dataGridViewColumn = new DataGridViewTextBoxColumn
					{
						Name = "Trace" + num2.ToString(CultureInfo.InvariantCulture),
						HeaderText = array3[num2],
						AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill,
						FillWeight = array4[num2],
						MinimumWidth = 62,
						SortMode = DataGridViewColumnSortMode.NotSortable
					};
					_traceGrid.Columns.Add(dataGridViewColumn);
				}
				panel4.Controls.Add(_traceGrid);
				_smartTracePage.Controls.Add(panel4);
				_smartTracePage.Controls.Add(panel3);
				_smartLogPage.Controls.Add(gridFrame);
				_smartLogPage.Controls.Add(_stageFilterBar);
				AddLogImageButtons(_smartLogPage, gridFrame);
				Panel panel5 = new Panel
				{
					Dock = DockStyle.Top,
					Height = 76,
					BackColor = Color.White,
					Padding = new Padding(8, 6, 8, 4)
				};
				Label value4 = new Label
				{
					Text = "Worksharing Collaborators",
					Dock = DockStyle.Top,
					Height = 20,
					Font = new Font("Segoe UI", 9f, FontStyle.Bold),
					ForeColor = Color.FromArgb(55, 67, 79),
					BackColor = Color.White
				};
				_collaboratorsSummary.Text = "Refresh to inspect element owners and last-saved-by users in this workshared central or ACC cloud model. This is not the full ACC activity history.";
				_collaboratorsSummary.Dock = DockStyle.Fill;
				_collaboratorsSummary.Font = new Font("Segoe UI", 7.5f);
				_collaboratorsSummary.ForeColor = Color.FromArgb(105, 117, 129);
				_collaboratorsSummary.BackColor = Color.White;
				_collaboratorsSummary.AutoEllipsis = true;
				_collaboratorsSummary.TextAlign = ContentAlignment.MiddleLeft;
				panel5.Controls.Add(_collaboratorsSummary);
				panel5.Controls.Add(value4);
				Panel panel6 = new Panel
				{
					Dock = DockStyle.Fill,
					BackColor = Color.White,
					Padding = new Padding(1),
					Margin = new Padding(0, 8, 0, 0)
				};
				_collaboratorsGrid.Dock = DockStyle.Fill;
				_collaboratorsGrid.BackgroundColor = Color.White;
				_collaboratorsGrid.BorderStyle = BorderStyle.None;
				_collaboratorsGrid.AllowUserToAddRows = false;
				_collaboratorsGrid.AllowUserToDeleteRows = false;
				_collaboratorsGrid.ReadOnly = true;
				_collaboratorsGrid.RowHeadersVisible = false;
				_collaboratorsGrid.AutoGenerateColumns = false;
				_collaboratorsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
				_collaboratorsGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
				_collaboratorsGrid.MultiSelect = false;
				_collaboratorsGrid.EnableHeadersVisualStyles = false;
				_collaboratorsGrid.ColumnHeadersHeight = 30;
				_collaboratorsGrid.RowTemplate.Height = 28;
				_collaboratorsGrid.Font = new Font("Segoe UI", 8f);
				_collaboratorsGrid.GridColor = Color.FromArgb(220, 224, 229);
				_collaboratorsGrid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(247, 247, 245);
				_collaboratorsGrid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(55, 67, 79);
				_collaboratorsGrid.ColumnHeadersDefaultCellStyle.SelectionBackColor = _collaboratorsGrid.ColumnHeadersDefaultCellStyle.BackColor;
				_collaboratorsGrid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(55, 67, 79);
				_collaboratorsGrid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
				_collaboratorsGrid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
				_collaboratorsGrid.DefaultCellStyle.BackColor = Color.White;
				_collaboratorsGrid.DefaultCellStyle.ForeColor = Color.FromArgb(55, 67, 79);
				_collaboratorsGrid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 240, 201);
				_collaboratorsGrid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(55, 67, 79);
				_collaboratorsGrid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 251, 252);
				_collaboratorsGrid.Columns.Add(new DataGridViewTextBoxColumn
				{
					Name = "Collaborator",
					HeaderText = "User",
					FillWeight = 42f,
					MinimumWidth = 130
				});
				_collaboratorsGrid.Columns.Add(new DataGridViewTextBoxColumn
				{
					Name = "OwnedElements",
					HeaderText = "Currently owns elements",
					FillWeight = 29f,
					MinimumWidth = 130
				});
				_collaboratorsGrid.Columns.Add(new DataGridViewTextBoxColumn
				{
					Name = "LastChanged",
					HeaderText = "Last changed elements",
					FillWeight = 29f,
					MinimumWidth = 130
				});
				_collaboratorsGrid.Columns.Add(new DataGridViewTextBoxColumn
				{
					Name = "UserDetails",
					HeaderText = "Details",
					ReadOnly = true,
					AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
					Width = 64,
					SortMode = DataGridViewColumnSortMode.NotSortable
				});
				panel6.Controls.Add(_collaboratorsGrid);
				_collaboratorsPage.Controls.Add(panel6);
				_collaboratorsPage.Controls.Add(panel5);
				_versionsPage = BuildVersionsPage();
				_changeLogTabs.TabPages.Add(_smartTracePage);
				_changeLogTabs.TabPages.Add(_collaboratorsPage);
				_changeLogTabs.TabPages.Add(_smartLogPage);
				_changeLogTabs.TabPages.Add(_versionsPage);
				_changeLogTabs.SelectedTab = _smartTracePage;
				_changeLogTabs.SelectedIndexChanged += (object s, EventArgs e) =>
				{
					ConfigureButtons();
					if (IsCollaboratorsTab() && !_collaboratorsLoaded && !_collaboratorsLoading)
					{
						RefreshCollaborators();
					}
					if (IsSnapshotTab() && !_snapshotPreviewRequested)
					{
						QueueSnapshotPreview();
					}
				};
				roundedCard2.Controls.Add(_changeLogTabs);
			}
			else if (string.Equals(_standaloneTool, "PDF Batch Export", StringComparison.Ordinal))
			{
				_smartExportTabs = CreateSmartExportTabs();
				_pdfExportPage = new TabPage("PDF/DWG Batch")
				{
					BackColor = Color.White,
					Padding = new Padding(7)
				};
				_nwcExportPage = new TabPage("NWC Export")
				{
					BackColor = Color.White,
					Padding = new Padding(7)
				};
				Panel panel7 = new Panel
				{
					Dock = DockStyle.Fill,
					BackColor = Color.White
				};
				panel7.Controls.Add(gridFrame);
				panel7.Controls.Add(_stageFilterBar);
				panel7.Controls.Add(panel2);
				_pdfExportPage.Controls.Add(panel7);
				_nwcExportPage.Controls.Add(BuildNwcExportPage());
				_smartExportTabs.TabPages.Add(_pdfExportPage);
				_smartExportTabs.TabPages.Add(_nwcExportPage);
				_smartExportTabs.SelectedIndexChanged += (object s, EventArgs e) =>
				{
					string text2 = ((_smartExportTabs.SelectedTab == _nwcExportPage) ? "NWC Export" : "PDF Batch Export");
					if (!string.Equals(_tools.SelectedItem as string, text2, StringComparison.Ordinal))
					{
						_tools.SelectedItem = text2;
					}
					if (text2 == "NWC Export")
					{
						LoadNwcViews();
					}
					ConfigureButtons();
					if (text2 == "NWC Export")
					{
						SetStatus("Configure the output, scope, and model-data options before exporting.");
					}
				};
				roundedCard2.Controls.Add(_smartExportTabs);
			}
			else if (!string.Equals(_standaloneTool, "Parameter Mapping", StringComparison.Ordinal))
			{
				roundedCard2.Controls.Add(gridFrame);
				roundedCard2.Controls.Add(_stageFilterBar);
				roundedCard2.Controls.Add(panel2);
			}
			TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 3,
				RowCount = 1,
				BackColor = panel.BackColor,
				Margin = Padding.Empty,
				Padding = Padding.Empty
			};
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, string.IsNullOrEmpty(_standaloneTool) ? 270f : 0f));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, string.IsNullOrEmpty(_standaloneTool) ? 10f : 0f));
			tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel2.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			roundedCard.Visible = string.IsNullOrEmpty(_standaloneTool);
			tableLayoutPanel2.Controls.Add(roundedCard, 0, 0);
			tableLayoutPanel2.Controls.Add(new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = panel.BackColor,
				Margin = Padding.Empty
			}, 1, 0);
			tableLayoutPanel2.Controls.Add(roundedCard2, 2, 0);
			panel.Controls.Add(tableLayoutPanel2);
			Panel panel8 = new Panel
			{
				Dock = DockStyle.Fill,
				Height = 64,
				BackColor = Color.FromArgb(216, 221, 227),
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			_status.Text = "Ready. Select a check, then Run Check.";
			FooterLayoutSupport.ApplyStatusStyle(_status);
			_status.Left = 12;
			_status.Top = 12;
			_status.Height = 30;
			_status.Width = 400;
			_status.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
			_actions.Dock = DockStyle.Right;
			_actions.Width = 672;
			_actions.Height = 64;
			_actions.FlowDirection = FlowDirection.RightToLeft;
			_actions.WrapContents = false;
			_actions.BackColor = Color.Transparent;
			_actions.Padding = new Padding(0, 17, 12, 0);
			_actions.Margin = Padding.Empty;
			Button button = MakeButton("Close", 88, primary: false);
			button.Click += (object s, EventArgs e) =>
			{
				ReturnToDashboard();
			};
			_addTask = MakeButton("Add Task", 96, primary: false);
			_addTask.Click += (object s, EventArgs e) =>
			{
				AddTask();
			};
			_deleteTask = MakeButton("Delete", 88, primary: false);
			_deleteTask.Enabled = false;
			_deleteTask.Click += (object s, EventArgs e) =>
			{
				DeleteSelectedTasks();
			};
			_snapshot = MakeButton("Save Local Snapshot", 144, primary: false);
			_snapshot.Click += (object s, EventArgs e) =>
			{
				SaveSnapshot();
			};
			_trace = MakeButton("Start Trace", 104, primary: false);
			_trace.Click += (object s, EventArgs e) =>
			{
				ToggleTrace();
			};
			_collaboratorsGrid.CellClick += (object sender, DataGridViewCellEventArgs args) =>
			{
				if (args.ColumnIndex >= 0 && _collaboratorsGrid.Columns[args.ColumnIndex].Name == "UserDetails")
				{
					ShowCollaboratorDetails(args.RowIndex);
				}
			};
			_collaboratorsGrid.CellDoubleClick += (object sender, DataGridViewCellEventArgs args) =>
			{
				if (args.ColumnIndex >= 0 && _collaboratorsGrid.Columns[args.ColumnIndex].Name != "UserDetails")
				{
					ShowCollaboratorDetails(args.RowIndex);
				}
			};
			_refreshCollaborators = MakeButton("Refresh Users", 112, primary: false);
			_refreshCollaborators.Click += (object s, EventArgs e) =>
			{
				RefreshCollaborators();
			};
			_import = MakeButton("Import CSV", 104, primary: false);
			_import.Click += (object s, EventArgs e) =>
			{
				ImportCsv();
			};
			_export = MakeButton("Export CSV", 104, primary: false);
			_export.Click += (object s, EventArgs e) =>
			{
				ExportCsv();
			};
			_locate = MakeButton("Locate Element", 112, primary: false);
			_locate.Enabled = false;
			_locate.Click += (object s, EventArgs e) =>
			{
				LocateSelectedElements();
			};
			_run = MakeButton((_standaloneTool == "Quantity Reports") ? "Refresh" : "Run Check", 96, primary: true);
			_run.Click += (object s, EventArgs e) =>
			{
				RunSelected();
			};
			_saveInventory = MakeButton("Save Changes", 104, primary: true);
			_saveInventory.Visible = false;
			_saveInventory.Click += (object s, EventArgs e) =>
			{
				SaveInventoryChanges();
			};
			_actions.Controls.Add(button);
			_actions.Controls.Add(_saveInventory);
			_actions.Controls.Add(_addTask);
			_actions.Controls.Add(_deleteTask);
			_actions.Controls.Add(_snapshot);
			_actions.Controls.Add(_trace);
			_actions.Controls.Add(_refreshCollaborators);
			_actions.Controls.Add(_import);
			_actions.Controls.Add(_export);
			_actions.Controls.Add(_locate);
			_actions.Controls.Add(_run);
			if (string.Equals(_standaloneTool, "Smart Links", StringComparison.Ordinal))
			{
				Button button2 = MakeButton("VV / VG", 94, primary: false);
				button2.AccessibleName = "Open Visibility / Graphics for Revit Links";
				button2.Click += (object s, EventArgs e) =>
				{
					_handler.Request("Smart Links Open Visibility/Graphics");
					RaiseEvent();
				};
				_actions.Controls.Add(button2);
			}
			panel8.Controls.Add(_status);
			panel8.Controls.Add(_actions);
			panel8.Resize += (object s, EventArgs e) =>
			{
				LayoutFooter();
			};
			tableLayoutPanel.Controls.Add(head, 0, 0);
			tableLayoutPanel.Controls.Add(panel, 0, 1);
			tableLayoutPanel.Controls.Add(panel8, 0, 2);
			Panel panel9 = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = Color.FromArgb(238, 241, 245),
				Margin = Padding.Empty,
				Padding = Padding.Empty
			};
			panel9.Controls.Add(tableLayoutPanel);
			panel9.Controls.Add(reviewCleanSidebar);
			TableLayoutPanel tableLayoutPanel3 = new TableLayoutPanel
			{
				Dock = DockStyle.Fill,
				ColumnCount = 1,
				RowCount = 1,
				BackColor = Color.FromArgb(238, 241, 245),
				Padding = Padding.Empty,
				Margin = Padding.Empty
			};
			tableLayoutPanel3.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
			tableLayoutPanel3.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			tableLayoutPanel3.Controls.Add(panel9, 0, 0);
			Controls.Add(tableLayoutPanel3);
			DashboardEnhancements.ApplyLightGoldDropdowns(tableLayoutPanel3);
			_grid.SelectionChanged += (object s, EventArgs e) =>
			{
				UpdateLocateButton();
			};
			_grid.SelectionChanged += (object s, EventArgs e) =>
			{
				UpdateDeleteTaskButton();
			};
			_traceGrid.SelectionChanged += (object s, EventArgs e) =>
			{
				UpdateLocateButton();
			};
			_tools.SelectedIndexChanged += (object s, EventArgs e) =>
			{
				ToolSelectionChanged();
			};
			QueueGridColumnLayout();
			ToolSelectionChanged();
			ConfigureButtons();
            BIMlify.QuantityIdDetails.Attach(this);
			void CenterScanningMessage()
			{
				if (_auditLoading != null && !_auditLoading.IsDisposed)
				{
					_auditLoading.Location = new Point(Math.Max(0, (gridFrame.ClientSize.Width - _auditLoading.Width) / 2), Math.Max(0, (gridFrame.ClientSize.Height - _auditLoading.Height) / 2));
				}
			}
		}

		private void ReturnToDashboard()
		{
			NavigateHome();
		}

		internal bool IsStandaloneFor(string tool)
		{
			return string.Equals(_standaloneTool ?? "", tool ?? "", StringComparison.OrdinalIgnoreCase);
		}

		private TabControl CreateSmartExportTabs()
		{
			TabControl tabs = new TabControl
			{
				Dock = DockStyle.Fill,
				Font = new Font("Segoe UI", 8.5f),
				Padding = new Point(12, 4),
				BackColor = Color.White,
				DrawMode = TabDrawMode.OwnerDrawFixed,
				SizeMode = TabSizeMode.Fixed,
				ItemSize = new Size(132, 30)
			};
			tabs.DrawItem += (object s, DrawItemEventArgs e) =>
			{
				if (e.Index >= 0 && e.Index < tabs.TabPages.Count)
				{
					Rectangle bounds = e.Bounds;
					bool flag = e.Index == tabs.SelectedIndex;
					using (SolidBrush brush = new SolidBrush(flag ? Color.White : Color.FromArgb(222, 226, 231)))
					{
						e.Graphics.FillRectangle(brush, bounds);
					}
					using (Pen pen = new Pen(Color.FromArgb(161, 169, 178), 1f))
					{
						e.Graphics.DrawRectangle(pen, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
					}
					using (Font font = new Font(tabs.Font, flag ? FontStyle.Bold : FontStyle.Regular))
					{
						TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, font, Rectangle.Inflate(bounds, -5, -2), Color.FromArgb(67, 76, 86), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
					}
					if (flag)
					{
						using (Pen pen2 = new Pen(Color.FromArgb(220, 177, 82), 2f))
						{
							e.Graphics.DrawLine(pen2, bounds.Left + 1, bounds.Bottom - 2, bounds.Right - 2, bounds.Bottom - 2);
						}
					}
				}
			};
			return tabs;
		}

		private Control BuildNwcExportPage()
		{
			Color foreColor = Color.FromArgb(55, 67, 79);
			Color foreColor2 = Color.FromArgb(105, 117, 129);
			Color backColor = Color.FromArgb(247, 247, 245);
			Panel root = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = Color.White,
				Padding = new Padding(12, 10, 12, 10)
			};
			Label title = new Label
			{
				Text = "Navisworks Cache Export",
				Left = 10,
				Top = 10,
				Width = 760,
				Height = 24,
				Font = new Font("Segoe UI", 9f, FontStyle.Bold),
				ForeColor = foreColor,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
			};
			Label description = new Label
			{
				Text = "Create an NWC from the whole model, a selected 3D view, or the current Revit selection.",
				Left = 10,
				Top = 38,
				Width = 820,
				Height = 22,
				Font = new Font("Segoe UI", 8f),
				ForeColor = foreColor2,
				AutoEllipsis = true,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right)
			};
			RoundedCard summary = new RoundedCard
			{
				Left = 20,
				Top = 82,
				Width = 880,
				Height = 218,
				BackColor = backColor,
				Anchor = AnchorStyles.Top
			};
			Label value = new Label
			{
				Text = "NWC export setup",
				Left = 22,
				Top = 16,
				Width = 800,
				Height = 24,
				Font = new Font("Segoe UI", 9f, FontStyle.Bold),
				ForeColor = foreColor,
				BackColor = backColor
			};
			Label value2 = new Label
			{
				Text = "Review the main choices here, then open the full settings before exporting.",
				Left = 22,
				Top = 43,
				Width = 800,
				Height = 20,
				Font = new Font("Segoe UI", 8f),
				ForeColor = foreColor2,
				BackColor = backColor,
				AutoEllipsis = true
			};
			TableLayoutPanel choices = new TableLayoutPanel
			{
				Left = 18,
				Top = 76,
				Width = 844,
				Height = 112,
				ColumnCount = 3,
				RowCount = 1,
				BackColor = backColor,
				Margin = Padding.Empty,
				Padding = Padding.Empty
			};
			for (int i = 0; i < 3; i++)
			{
				choices.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 33.333f));
			}
			choices.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
			string[] array = new string[3] { "Output", "Scope & coordinates", "Model data" };
			string[] array2 = new string[3] { "Choose the destination folder and a clear file name.", "Export the model, a 3D view, or the current selection with shared or internal coordinates.", "Control linked models, element IDs, properties, rooms, levels, CAD conversion, and parameters." };
			for (int j = 0; j < array.Length; j++)
			{
				RoundedCard roundedCard = new RoundedCard
				{
					Dock = DockStyle.Fill,
					BackColor = Color.White,
					Margin = new Padding((j != 0) ? 6 : 0, 0, (j != 2) ? 6 : 0, 0),
					Padding = new Padding(12, 10, 12, 8)
				};
				Label value3 = new Label
				{
					Text = array[j],
					Dock = DockStyle.Top,
					Height = 22,
					Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
					ForeColor = foreColor,
					BackColor = Color.White
				};
				Label value4 = new Label
				{
					Text = array2[j],
					Dock = DockStyle.Fill,
					Font = new Font("Segoe UI", 8f),
					ForeColor = foreColor2,
					BackColor = Color.White,
					AutoEllipsis = true
				};
				roundedCard.Controls.Add(value4);
				roundedCard.Controls.Add(value3);
				choices.Controls.Add(roundedCard, j, 0);
			}
			summary.Controls.Add(choices);
			summary.Controls.Add(value2);
			summary.Controls.Add(value);
			Label readiness = new Label
			{
				Text = _nwcReadinessMessage,
				Left = 20,
				Top = 320,
				Width = 880,
				Height = 24,
				Font = new Font("Segoe UI", 7.5f),
				ForeColor = foreColor2,
				AutoEllipsis = true,
				Anchor = (AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
				TextAlign = ContentAlignment.MiddleLeft
			};
			root.Controls.Add(title);
			root.Controls.Add(description);
			root.Controls.Add(summary);
			root.Controls.Add(readiness);
			root.Resize += (object s, EventArgs e) =>
			{
				int num = Math.Max(0, Math.Min(920, root.ClientSize.Width - 24));
				title.Width = Math.Max(0, root.ClientSize.Width - 20);
				description.Width = Math.Max(0, root.ClientSize.Width - 20);
				summary.Width = num;
				summary.Left = Math.Max(12, (root.ClientSize.Width - num) / 2);
				choices.Width = Math.Max(0, num - 36);
				readiness.Left = summary.Left;
				readiness.Width = num;
				readiness.Top = Math.Max(summary.Bottom + 12, root.ClientSize.Height - readiness.Height - 2);
			};
			return root;
		}

		private Form NwcExportOptionsDialog()
		{
			_nwcFileNameEdited = _lastNwcNameWasUserEdited;
			Form form = DashboardEnhancements.CreateSettingsStyleDialog();
			form.Text = "NWC Export";
			form.Size = new Size(1080, 720);
			form.MinimumSize = new Size(980, 720);
			form.StartPosition = FormStartPosition.CenterScreen;
			form.ShowInTaskbar = false;
			form.AutoScaleMode = AutoScaleMode.None;
			form.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
			Color backColor = Color.FromArgb(238, 241, 245);
			Color white = Color.White;
			Color foreColor = Color.FromArgb(55, 67, 79);
			Color muted = Color.FromArgb(105, 117, 129);
			Panel page = new Panel
			{
				Dock = DockStyle.Fill,
				Size = new Size(1080, 626),
				BackColor = backColor,
				Padding = Padding.Empty
			};
			Label value = new Label
			{
				Text = "Navisworks Cache Export",
				Left = 20,
				Top = 12,
				Width = 760,
				Height = 24,
				Font = new Font("Segoe UI", 9f, FontStyle.Bold),
				ForeColor = foreColor,
				AutoEllipsis = true
			};
			Label value2 = new Label
			{
				Text = "Create an NWC from the whole model, selected 3D views, or the current Revit selection.",
				Left = 20,
				Top = 38,
				Width = 820,
				Height = 20,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				AutoEllipsis = true
			};
			RoundedCard outputCard = new RoundedCard
			{
				Left = 16,
				Top = 84,
				Width = 1048,
				Height = 108,
				BackColor = white
			};
			Label value3 = new Label
			{
				Text = "Output",
				Left = 16,
				Top = 9,
				Width = 160,
				Height = 20,
				Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
				ForeColor = foreColor,
				BackColor = white
			};
			Label value4 = new Label
			{
				Text = "Output folder",
				Left = 16,
				Top = 33,
				Width = 102,
				Height = 22,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			_nwcFolder = new TextBox
			{
				Left = 124,
				Top = 32,
				Width = 730,
				Height = 24,
				Font = new Font("Segoe UI", 8.5f),
				Text = (_lastNwcRequest?.Folder ?? Environment.GetFolderPath(Environment.SpecialFolder.Personal))
			};
			EnableTextClipboard(_nwcFolder);
			Button browse = DashboardEnhancements.CreateSettingsStyleButton("Browse…", DialogResult.None);
			browse.SetBounds(864, 31, 108, 26);
			Label value5 = new Label
			{
				Text = "File name",
				Left = 16,
				Top = 63,
				Width = 102,
				Height = 22,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			string value6 = _lastNwcRequest?.FileNameTemplate;
			if (string.IsNullOrWhiteSpace(value6))
			{
				value6 = (string.IsNullOrWhiteSpace(_nwcProjectName) ? "{Project}" : _nwcProjectName);
			}
			_nwcFileName = new TextBox
			{
				Left = 124,
				Top = 62,
				Width = 810,
				Height = 24,
				Font = new Font("Segoe UI", 8.5f),
				Text = value6
			};
			EnableTextClipboard(_nwcFileName);
			_nwcFileName.TextChanged += (object s, EventArgs e) =>
			{
				if (!_settingNwcProjectName)
				{
					_nwcFileNameEdited = true;
					_lastNwcNameWasUserEdited = true;
				}
			};
			Label extension = new Label
			{
				Text = ".nwc",
				Left = 944,
				Top = 63,
				Width = 48,
				Height = 22,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			Label fileNameHelp = new Label
			{
				Text = "Tokens: {Project}, {Date}, {ViewName}. Add a prefix or suffix as needed.",
				Left = 124,
				Top = 91,
				Width = 850,
				Height = 20,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				AutoEllipsis = false,
				TextAlign = ContentAlignment.MiddleLeft
			};
			outputCard.Controls.Add(value3);
			outputCard.Controls.Add(value4);
			outputCard.Controls.Add(_nwcFolder);
			outputCard.Controls.Add(browse);
			outputCard.Controls.Add(value5);
			outputCard.Controls.Add(_nwcFileName);
			outputCard.Controls.Add(extension);
			outputCard.Controls.Add(fileNameHelp);
			browse.Click += (object s, EventArgs e) =>
			{
				using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
				{
					SelectedPath = (Directory.Exists(_nwcFolder.Text) ? _nwcFolder.Text : Environment.GetFolderPath(Environment.SpecialFolder.Personal)),
					Description = "Choose the NWC output folder"
				};
				if (folderBrowserDialog.ShowDialog(form) == DialogResult.OK)
				{
					_nwcFolder.Text = folderBrowserDialog.SelectedPath;
				}
			};
			RoundedCard scopeCard = new RoundedCard
			{
				Left = 16,
				Top = 200,
				Width = 1048,
				Height = 166,
				BackColor = white
			};
			Label value7 = new Label
			{
				Text = "Export scope and coordinates",
				Left = 16,
				Top = 9,
				Width = 280,
				Height = 20,
				Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
				ForeColor = foreColor,
				BackColor = white
			};
			Label scopeLabel = new Label
			{
				Text = "Scope",
				Left = 16,
				Top = 34,
				Width = 100,
				Height = 24,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			_nwcScope = new ComboBox
			{
				Left = 124,
				Top = 33,
				Width = 228,
				Height = 25,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8.5f)
			};
			_nwcScope.Items.AddRange(new object[3] { "Entire model", "Selected 3D views", "Current selection" });
			string text = "Entire model";
			_nwcScope.SelectedItem = ((text == "Selected 3D view") ? "Selected 3D views" : text);
			if (_nwcScope.SelectedIndex < 0)
			{
				_nwcScope.SelectedIndex = 0;
			}
			Label coordinatesLabel = new Label
			{
				Text = "Coordinates",
				Left = 590,
				Top = 34,
				Width = 100,
				Height = 24,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			_nwcCoordinates = new ComboBox
			{
				Left = 700,
				Top = 33,
				Width = 292,
				Height = 25,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8.5f)
			};
			_nwcCoordinates.Items.AddRange(new object[2] { "Shared coordinates", "Internal coordinates" });
			_nwcCoordinates.SelectedItem = _lastNwcRequest?.Coordinates ?? "Shared coordinates";
			if (_nwcCoordinates.SelectedIndex < 0)
			{
				_nwcCoordinates.SelectedIndex = 0;
			}
			Label viewLabel = new Label
			{
				Text = "Search views",
				Left = 16,
				Top = 66,
				Width = 102,
				Height = 24,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			_nwcViewSearch = new TextBox
			{
				Left = 124,
				Top = 65,
				Width = 868,
				Height = 24,
				Font = new Font("Segoe UI", 8f),
				Enabled = false
			};
			SearchGlyph.Attach(_nwcViewSearch, "Search 3D views");
			Label viewListLabel = new Label
			{
				Text = "3D views",
				Left = 16,
				Top = 97,
				Width = 102,
				Height = 24,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			_nwcViewPicker = new CheckedListBox
			{
				Left = 124,
				Top = 95,
				Width = 868,
				Height = 59,
				CheckOnClick = true,
				IntegralHeight = false,
				BorderStyle = BorderStyle.FixedSingle,
				BackColor = white,
				ForeColor = foreColor,
				Font = new Font("Segoe UI", 8f),
				Enabled = false
			};
			if (_lastNwcRequest?.ViewIds != null)
			{
				foreach (long viewId in _lastNwcRequest.ViewIds)
				{
					_nwcSelectedViewIds.Add(viewId);
				}
			}
			Action applyViewFilter = () =>
			{
				if (_nwcViewPicker != null && !_nwcViewPicker.IsDisposed)
				{
					string query = (_nwcViewSearch?.Text ?? "").Trim();
					_nwcViewPicker.BeginUpdate();
					_nwcViewPicker.Items.Clear();
					foreach (NwcViewInfo item in _nwcAvailableViews.Where((NwcViewInfo v) => string.IsNullOrEmpty(query) || v.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
					{
						_nwcViewPicker.Items.Add(item, _nwcSelectedViewIds.Contains(item.Id));
					}
					_nwcViewPicker.EndUpdate();
				}
			};
			_nwcViewPicker.ItemCheck += (object s, ItemCheckEventArgs e) =>
			{
				if (e.Index >= 0 && e.Index < _nwcViewPicker.Items.Count && _nwcViewPicker.Items[e.Index] is NwcViewInfo nwcViewInfo)
				{
					if (e.NewValue == CheckState.Checked)
					{
						_nwcSelectedViewIds.Add(nwcViewInfo.Id);
					}
					else
					{
						_nwcSelectedViewIds.Remove(nwcViewInfo.Id);
					}
				}
			};
			_nwcViewSearch.TextChanged += (object s, EventArgs e) =>
			{
				applyViewFilter();
			};
			applyViewFilter();
			scopeCard.Controls.Add(value7);
			scopeCard.Controls.Add(scopeLabel);
			scopeCard.Controls.Add(_nwcScope);
			scopeCard.Controls.Add(coordinatesLabel);
			scopeCard.Controls.Add(_nwcCoordinates);
			scopeCard.Controls.Add(viewLabel);
			scopeCard.Controls.Add(_nwcViewSearch);
			scopeCard.Controls.Add(viewListLabel);
			scopeCard.Controls.Add(_nwcViewPicker);
			_nwcScope.SelectedIndexChanged += (object s, EventArgs e) =>
			{
				bool enabled = _nwcScope.SelectedIndex == 1;
				if (_nwcViewPicker != null)
				{
					_nwcViewPicker.Enabled = enabled;
				}
				if (_nwcViewSearch != null)
				{
					_nwcViewSearch.Enabled = enabled;
				}
				if (_nwcHideShaftOpeningLines != null)
				{
					_nwcHideShaftOpeningLines.Enabled = enabled;
				}
				if (_nwcHideMasses != null)
				{
					_nwcHideMasses.Enabled = enabled;
				}
				if (_nwcHideLines != null)
				{
					_nwcHideLines.Enabled = enabled;
				}
			};
			_nwcViewPicker.Enabled = _nwcScope.SelectedIndex == 1;
			_nwcViewSearch.Enabled = _nwcScope.SelectedIndex == 1;
			RoundedCard dataCard = new RoundedCard
			{
				Left = 16,
				Top = 374,
				Width = 1048,
				Height = 204,
				BackColor = white
			};
			Label value8 = new Label
			{
				Text = "Model data and geometry",
				Left = 16,
				Top = 9,
				Width = 300,
				Height = 20,
				Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
				ForeColor = foreColor,
				BackColor = white
			};
			_nwcLinks = CreateNwcCheck("Include linked models in one NWC", _lastNwcRequest?.ExportLinks ?? false);
			_nwcElementIds = CreateNwcCheck("Include Revit element IDs", _lastNwcRequest?.ExportElementIds ?? true);
			_nwcElementProperties = CreateNwcCheck("Include element properties", _lastNwcRequest?.ExportElementProperties ?? true);
			_nwcRooms = CreateNwcCheck("Export room geometry", _lastNwcRequest?.ExportRooms ?? true);
			_nwcDivideLevels = CreateNwcCheck("Divide model by levels", _lastNwcRequest?.DivideByLevels ?? true);
			_nwcLinkedCad = CreateNwcCheck("Convert linked CAD formats", _lastNwcRequest?.ConvertLinkedCad ?? true);
			_nwcParts = CreateNwcCheck("Export Revit parts", _lastNwcRequest?.ExportParts ?? false);
			_nwcRoomAttribute = CreateNwcCheck("Export room as attribute", _lastNwcRequest?.ExportRoomAsAttribute ?? true);
			_nwcFindMaterials = CreateNwcCheck("Find missing materials", _lastNwcRequest?.FindMissingMaterials ?? true);
			_nwcExportUrls = CreateNwcCheck("Export URLs", _lastNwcRequest?.ExportUrls ?? true);
			_nwcLights = CreateNwcCheck("Convert lights", _lastNwcRequest?.ConvertLights ?? false);
			_nwcHideShaftOpeningLines = CreateNwcCheck("Hide shaft openings", _lastNwcRequest?.HideShaftOpeningLines ?? false);
			_nwcHideMasses = CreateNwcCheck("Hide masses", _lastNwcRequest?.HideMasses ?? false);
			_nwcOpenAfterExport = CreateNwcCheck("Open file / folder after export", _lastNwcRequest?.OpenOutputAfterExport ?? false);
			_nwcHideShaftOpeningLines.Enabled = _nwcScope.SelectedIndex == 1;
			_nwcHideMasses.Enabled = _nwcScope.SelectedIndex == 1;
			ToolTip visibilityOptionsTip = new ToolTip
			{
				AutoPopDelay = 7000,
				InitialDelay = 400,
				ReshowDelay = 100,
				ShowAlways = true
			};
			visibilityOptionsTip.SetToolTip(_nwcHideShaftOpeningLines, "Hides shaft opening graphics in temporary copies of the selected 3D views for this export.");
			visibilityOptionsTip.SetToolTip(_nwcHideMasses, "Hides mass elements in temporary copies of the selected 3D views for this export.");
			form.Disposed += (object s, EventArgs e) =>
			{
				visibilityOptionsTip.Dispose();
			};
			_nwcFacetingFactor = new NumericUpDown
			{
				DecimalPlaces = 1,
				Increment = 0.1m,
				Minimum = 0.1m,
				Maximum = 10m,
				Value = (decimal)Math.Max(0.1, Math.Min(10.0, _lastNwcRequest?.FacetingFactor ?? 1.0)),
				Font = new Font("Segoe UI", 8.5f),
				BackColor = white,
				ForeColor = foreColor,
				ThousandsSeparator = false
			};
			Label facetingLabel = new Label
			{
				Text = "Faceting factor",
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			Label parametersLabel = new Label
			{
				Text = "Parameters",
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				BackColor = white,
				TextAlign = ContentAlignment.MiddleLeft
			};
			_nwcParameters = new ComboBox
			{
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8.5f)
			};
			_nwcParameters.Items.AddRange(new object[3] { "All parameters", "Element parameters", "No parameters" });
			_nwcParameters.SelectedItem = _lastNwcRequest?.Parameters ?? "All parameters";
			if (_nwcParameters.SelectedIndex < 0)
			{
				_nwcParameters.SelectedIndex = 0;
			}
			dataCard.Controls.Add(value8);
			dataCard.Controls.Add(_nwcLinks);
			dataCard.Controls.Add(_nwcElementIds);
			dataCard.Controls.Add(_nwcElementProperties);
			dataCard.Controls.Add(_nwcRooms);
			dataCard.Controls.Add(_nwcDivideLevels);
			dataCard.Controls.Add(_nwcLinkedCad);
			dataCard.Controls.Add(_nwcParts);
			dataCard.Controls.Add(_nwcRoomAttribute);
			dataCard.Controls.Add(_nwcFindMaterials);
			dataCard.Controls.Add(_nwcExportUrls);
			dataCard.Controls.Add(_nwcLights);
			dataCard.Controls.Add(_nwcHideShaftOpeningLines);
			dataCard.Controls.Add(_nwcHideMasses);
			_nwcHideLines = CreateNwcCheck("Hide lines", _lastNwcRequest?.HideLines ?? false);
			_nwcHideLines.Enabled = _nwcScope.SelectedIndex == 1;
			dataCard.Controls.Add(_nwcHideLines);
			dataCard.Controls.Add(_nwcOpenAfterExport);
			dataCard.Controls.Add(facetingLabel);
			dataCard.Controls.Add(_nwcFacetingFactor);
			dataCard.Controls.Add(parametersLabel);
			dataCard.Controls.Add(_nwcParameters);
			_nwcReadiness = new Label
			{
				Left = 20,
				Top = 586,
				Width = 960,
				Height = 32,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				TextAlign = ContentAlignment.MiddleLeft,
				AutoEllipsis = false,
				Text = _nwcReadinessMessage
			};
			Panel footer = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 58,
				BackColor = Color.FromArgb(216, 221, 227),
				Padding = new Padding(12, 0, 12, 0)
			};
			Panel actions = new Panel
			{
				Dock = DockStyle.Right,
				Width = 306,
				BackColor = Color.FromArgb(216, 221, 227)
			};
			Button export = DashboardEnhancements.CreateSettingsStyleButton("Export", DialogResult.None);
			export.Size = new Size(90, 30);
			_nwcExportButton = export;
			Button openVg = DashboardEnhancements.CreateSettingsStyleButton("Open VV / VG", DialogResult.None);
			openVg.Size = new Size(96, 30);
			Button close = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.Cancel);
			close.Size = new Size(90, 30);
			close.Click += (object s, EventArgs e) =>
			{
				form.Close();
			};
			actions.Controls.Add(openVg);
			actions.Controls.Add(export);
			actions.Controls.Add(close);
			Label footerStatus = new Label
			{
				Left = 14,
				Top = 18,
				Width = 650,
				Height = 20,
				Font = new Font("Segoe UI", 8f),
				ForeColor = muted,
				TextAlign = ContentAlignment.MiddleLeft,
				AutoEllipsis = true,
				Text = "Review the NWC scope and output settings before export."
			};
			footer.Controls.Add(footerStatus);
			footer.Controls.Add(actions);
			footerStatus.Anchor = AnchorStyles.Left;
			footerStatus.Top = (footer.Height - footerStatus.Height) / 2;
			export.Click += (object s, EventArgs e) =>
			{
				if (string.IsNullOrWhiteSpace(_nwcFolder.Text) || !Directory.Exists(_nwcFolder.Text))
				{
					DashboardEnhancements.ShowSettingsStyleMessage(form, "NWC Export", "Choose an existing output folder.");
				}
				else if (string.IsNullOrWhiteSpace(_nwcFileName.Text))
				{
					DashboardEnhancements.ShowSettingsStyleMessage(form, "NWC Export", "Enter a file name or use the {Project}_{Date} template.");
				}
				else
				{
					List<long> list = _nwcSelectedViewIds.Where((long id) => _nwcAvailableViews.Any((NwcViewInfo v) => v.Id == id)).Distinct().ToList();
					if (_nwcScope.SelectedIndex != 1 || list.Count != 0)
					{
						double facetingFactor = Convert.ToDouble(_nwcFacetingFactor.Value, CultureInfo.InvariantCulture);
						NwcExportRequest nwcExportRequest = new NwcExportRequest
						{
							Folder = _nwcFolder.Text.Trim(),
							FileNameTemplate = _nwcFileName.Text.Trim(),
							Scope = ((_nwcScope.SelectedIndex == 1) ? "Selected 3D views" : (Convert.ToString(_nwcScope.SelectedItem) ?? "Entire model")),
							ViewId = list.FirstOrDefault(),
							ViewIds = list,
							Coordinates = (Convert.ToString(_nwcCoordinates.SelectedItem) ?? "Shared coordinates"),
							Parameters = (Convert.ToString(_nwcParameters.SelectedItem) ?? "All parameters"),
							ExportLinks = _nwcLinks.Checked,
							ExportElementIds = _nwcElementIds.Checked,
							ExportRooms = _nwcRooms.Checked,
							DivideByLevels = _nwcDivideLevels.Checked,
							ConvertLinkedCad = _nwcLinkedCad.Checked,
							ExportElementProperties = _nwcElementProperties.Checked,
							ExportRoomAsAttribute = _nwcRoomAttribute.Checked,
							FindMissingMaterials = _nwcFindMaterials.Checked,
							ExportUrls = _nwcExportUrls.Checked,
							ExportParts = _nwcParts.Checked,
							ConvertLights = _nwcLights.Checked,
							HideShaftOpeningLines = (_nwcScope.SelectedIndex == 1 && _nwcHideShaftOpeningLines.Checked),
							HideMasses = (_nwcScope.SelectedIndex == 1 && _nwcHideMasses.Checked),
							HideLines = (_nwcScope.SelectedIndex == 1 && _nwcHideLines.Checked),
							OpenOutputAfterExport = _nwcOpenAfterExport.Checked,
							FacetingFactor = facetingFactor
						};
						_lastNwcRequest = nwcExportRequest;
						NwcRequest = nwcExportRequest;
						_nwcReadiness.Text = "NWC export queued. Revit is preparing the file; this window will remain open.";
						_nwcReadiness.ForeColor = muted;
						export.Enabled = false;
						SetStatus("Starting NWC export in Revit…");
						int total = ((!string.Equals(nwcExportRequest.Scope, "Selected 3D views", StringComparison.Ordinal) || nwcExportRequest.ViewIds == null) ? 1 : Math.Max(1, nwcExportRequest.ViewIds.Distinct().Count()));
						ExportWindowState.Begin(_nwcOptionsForm);
						Indicator.StartProgress("Waiting for Revit to start NWC export…", total, (_nwcOptionsForm != null && !_nwcOptionsForm.IsDisposed) ? _nwcOptionsForm.Handle : IntPtr.Zero);
						try
						{
							_handler.RequestNwcExport(nwcExportRequest);
							RaiseExportEvent();
							return;
						}
						catch (Exception ex)
						{
							Indicator.Stop();
							ExportWindowState.Finish(_nwcOptionsForm);
							export.Enabled = true;
							_nwcReadiness.Text = "Could not start export: " + ex.Message;
							SetStatus("Could not start NWC export: " + ex.Message);
							return;
						}
					}
					DashboardEnhancements.ShowCompactSettingsStyleMessage(form, "NWC Export", "Select at least one 3D view, or change the export scope.");
				}
			};
			openVg.Click += (object s, EventArgs e) =>
			{
				SetStatus("Opening Visibility/Graphics for the active Revit view…");
				try
				{
					_handler.Request("NWC Open Visibility/Graphics");
					RaiseEvent();
				}
				catch (Exception ex)
				{
					SetStatus("Could not open Visibility/Graphics: " + ex.Message);
				}
			};
			Action layout = () =>
			{
				int num = Math.Max(700, page.ClientSize.Width - 32);
				RoundedCard roundedCard = outputCard;
				RoundedCard roundedCard2 = scopeCard;
				int num2 = (dataCard.Left = 16);
				int left = (roundedCard2.Left = num2);
				roundedCard.Left = left;
				RoundedCard roundedCard3 = outputCard;
				RoundedCard roundedCard4 = scopeCard;
				num2 = (dataCard.Width = num);
				left = (roundedCard4.Width = num2);
				roundedCard3.Width = left;
				int num7 = Math.Max(486, page.ClientSize.Height - 76 - 26 - 8 - 16 - 12);
				int num8 = num7 - 486;
				int num9 = 124 + num8 / 3;
				int num10 = 164 + num8 / 2;
				int num11 = Math.Max(198, num7 - num9 - num10 + 6);
				outputCard.Top = 76;
				outputCard.Height = num9;
				scopeCard.Top = outputCard.Bottom + 8;
				scopeCard.Height = num10;
				dataCard.Top = scopeCard.Bottom + 8;
				dataCard.Height = num11;
				_nwcReadiness.Top = dataCard.Bottom;
				_nwcReadiness.Height = Math.Max(0, page.ClientSize.Height - dataCard.Bottom);
				int num12 = num - 16;
				browse.Left = num12 - browse.Width;
				_nwcFolder.Width = Math.Max(180, browse.Left - _nwcFolder.Left - 10);
				_nwcFileName.Width = _nwcFolder.Width;
				extension.Left = _nwcFileName.Right + 10;
				fileNameHelp.Width = Math.Max(200, num12 - fileNameHelp.Left);
				scopeLabel.Width = 100;
				coordinatesLabel.Width = scopeLabel.Width;
				viewLabel.Width = scopeLabel.Width;
				viewListLabel.Width = scopeLabel.Width;
				_nwcCoordinates.Width = Math.Max(340, _nwcScope.Width);
				_nwcCoordinates.Left = num12 - _nwcCoordinates.Width;
				coordinatesLabel.Left = _nwcCoordinates.Left - coordinatesLabel.Width - 8;
				_nwcViewSearch.Width = _nwcFolder.Width;
				_nwcViewPicker.Width = Math.Max(220, num12 - _nwcViewPicker.Left);
				int num13 = 12;
				int num14 = Math.Max(150, (num12 - 16 - 3 * num13) / 4);
				int num15 = 16;
				int num16 = num15 + num14 + num13;
				int num17 = num16 + num14 + num13;
				int num18 = num17 + num14 + num13;
				int num19 = Math.Max(140, num12 - num18);
				int num20 = 30;
				_nwcLinks.SetBounds(num15, 36, num14, 24);
				_nwcRooms.SetBounds(num15, 36 + num20, num14, 24);
				_nwcParts.SetBounds(num15, 36 + num20 * 2, num14, 24);
				_nwcExportUrls.SetBounds(num15, 36 + num20 * 3, num14, 24);
				_nwcElementIds.SetBounds(num16, 36, num14, 24);
				_nwcDivideLevels.SetBounds(num16, 36 + num20, num14, 24);
				_nwcRoomAttribute.SetBounds(num16, 36 + num20 * 2, num14, 24);
				_nwcLights.SetBounds(num16, 36 + num20 * 3, num14, 24);
				_nwcElementProperties.SetBounds(num17, 36, num14, 24);
				_nwcElementProperties.Anchor = AnchorStyles.Top | AnchorStyles.Left;
				_nwcLinkedCad.SetBounds(num17, 36 + num20, num14, 24);
				_nwcLinkedCad.Anchor = AnchorStyles.Top | AnchorStyles.Left;
				_nwcFindMaterials.SetBounds(num17, 36 + num20 * 2, num14, 24);
				_nwcFindMaterials.Anchor = AnchorStyles.Top | AnchorStyles.Left;
				facetingLabel.SetBounds(num17, 36 + num20 * 3, 96, 24);
				_nwcFacetingFactor.SetBounds(num17 + 104, 35 + num20 * 3, 82, 25);
				_nwcHideShaftOpeningLines.SetBounds(num18, 36, num19, 24);
				_nwcHideMasses.SetBounds(num18, 36 + num20, num19, 24);
				_nwcHideLines.SetBounds(num18, 36 + num20 * 2, num19, 24);
				_nwcOpenAfterExport.SetBounds(num18, 36 + num20 * 3, num19, 24);
				int num21 = Math.Min(dataCard.Height - 33, 36 + num20 * 3 + 30);
				parametersLabel.SetBounds(16, num21 + 1, scopeLabel.Width, 24);
				_nwcParameters.SetBounds(124, num21, Math.Max(220, num12 - 124), 25);
				_nwcReadiness.Width = Math.Max(200, page.ClientSize.Width - 40);
				footerStatus.Width = Math.Max(160, footer.ClientSize.Width - actions.Width - 40);
				int num22 = Math.Max(0, (actions.ClientSize.Height - 30) / 2);
				close.SetBounds(actions.ClientSize.Width - 96, num22, 90, 30);
				export.SetBounds(actions.ClientSize.Width - 194, num22, 90, 30);
				openVg.SetBounds(actions.ClientSize.Width - 296, num22, 96, 30);
			};
			page.SizeChanged += (object s, EventArgs e) =>
			{
				layout();
			};
			footer.SizeChanged += (object s, EventArgs e) =>
			{
				layout();
			};
			actions.SizeChanged += (object s, EventArgs e) =>
			{
				layout();
			};
			form.Shown += (object s, EventArgs e) =>
			{
				layout();
			};
			page.Controls.Add(value);
			page.Controls.Add(value2);
			page.Controls.Add(outputCard);
			page.Controls.Add(scopeCard);
			page.Controls.Add(dataCard);
			page.Controls.Add(_nwcReadiness);
			DashboardEnhancements.AddSettingsStyleMark(page);
			form.Controls.Add(page);
			form.Controls.Add(footer);
			DashboardEnhancements.AddSettingsStyleTitleBar(form);
			DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
			form.AcceptButton = export;
			form.CancelButton = close;
			layout();
			StyleExportLabels(page);
			return form;
		}

		private static void StyleExportLabels(Control page)
		{
			Color foreColor = Color.FromArgb(105, 117, 129);
			foreach (Label item in page.Controls.OfType<Label>().Concat(page.Controls.OfType<Panel>().SelectMany((Panel card) => card.Controls.OfType<Label>())))
			{
				if (!item.Font.Bold)
				{
					item.Font = ExportLabelFont;
					item.ForeColor = foreColor;
				}
			}
			DashboardEnhancements.ApplyLightGoldDropdowns(page);
		}

		private static GoldCheckBox CreateNwcCheck(string text, bool isChecked)
		{
			return new GoldCheckBox
			{
				Text = text,
				Checked = isChecked,
				Dock = DockStyle.None,
				AutoSize = false,
				Font = new Font("Segoe UI", 7.8f),
				ForeColor = Color.FromArgb(105, 117, 129),
				BackColor = Color.White,
				Margin = new Padding(0),
				Padding = new Padding(2, 0, 0, 0)
			};
		}

		private void LoadNwcViews()
		{
			if (_nwcViewsRequested || _handler == null)
			{
				return;
			}
			_nwcViewsRequested = true;
			_handler.Request("NWC Views Load");
			try
			{
				RaiseEvent();
			}
			catch
			{
				_nwcViewsRequested = false;
				SetNwcViews(new List<NwcViewInfo>(), "Revit is not ready to load 3D views.");
			}
		}

		internal void SetNwcViews(List<NwcViewInfo> views, string message = null, string projectName = null)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetNwcViews(views, message, projectName);
				}));
				return;
			}
			_nwcAvailableViews = views ?? new List<NwcViewInfo>();
			if (!string.IsNullOrWhiteSpace(projectName))
			{
				_nwcProjectName = projectName;
			}
			if (_nwcFileName != null && !_nwcFileName.IsDisposed && !_nwcFileNameEdited)
			{
				_settingNwcProjectName = true;
				try
				{
					_nwcFileName.Text = (string.IsNullOrWhiteSpace(projectName) ? "Project" : projectName);
				}
				finally
				{
					_settingNwcProjectName = false;
				}
			}
			ref string nwcReadinessMessage = ref _nwcReadinessMessage;
			string text;
			if (string.IsNullOrWhiteSpace(message))
			{
				text = ((_nwcAvailableViews.Count == 0) ? "No exportable 3D views were found. Choose Entire model or Current selection instead." : (_nwcAvailableViews.Count + " exportable 3D view(s) found. Review the output and coordination settings before exporting."));
			}
			else
			{
				text = message;
			}
			nwcReadinessMessage = text;
			if (_nwcViewPicker != null && !_nwcViewPicker.IsDisposed)
			{
				foreach (NwcViewInfo item in _nwcViewPicker.CheckedItems.Cast<NwcViewInfo>())
				{
					_nwcSelectedViewIds.Add(item.Id);
				}
				if (_lastNwcRequest?.ViewIds != null)
				{
					foreach (long viewId in _lastNwcRequest.ViewIds)
					{
						_nwcSelectedViewIds.Add(viewId);
					}
				}
				string query = (_nwcViewSearch?.Text ?? "").Trim();
				_nwcViewPicker.BeginUpdate();
				_nwcViewPicker.Items.Clear();
				foreach (NwcViewInfo item2 in _nwcAvailableViews.Where((NwcViewInfo v) => string.IsNullOrEmpty(query) || v.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
				{
					_nwcViewPicker.Items.Add(item2, _nwcSelectedViewIds.Contains(item2.Id));
				}
				_nwcViewPicker.EndUpdate();
			}
			if (_nwcReadiness != null && !_nwcReadiness.IsDisposed)
			{
				_nwcReadiness.Text = _nwcReadinessMessage;
			}
		}

		private void SizeGridColumnsToContent()
		{
			if (_grid.Columns.Count == 0 || _grid.ClientSize.Width < 100)
			{
				return;
			}
			bool flag = IsToolSelected("PDF Batch Export");
			int[] array = ((!flag) ? new int[6] { 70, 68, 112, 88, 110, 90 } : new int[6] { 70, 110, 180, 88, 110, 90 });
			int[] array2 = ((!flag) ? new int[6] { 150, 160, 300, 210, 260, 180 } : new int[6] { 150, 190, 360, 210, 260, 180 });
			for (int i = 0; i < _grid.Columns.Count; i++)
			{
				DataGridViewColumn dataGridViewColumn = _grid.Columns[i];
				if (!dataGridViewColumn.Visible)
				{
					continue;
				}
				int num = TextRenderer.MeasureText(dataGridViewColumn.HeaderText ?? "", _grid.ColumnHeadersDefaultCellStyle.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 20;
				foreach (DataGridViewRow item in (IEnumerable)_grid.Rows)
				{
					string text = Convert.ToString(item.Cells[i].FormattedValue) ?? "";
					if (text.Length != 0)
					{
						int num2 = TextRenderer.MeasureText(text, _grid.Font, Size.Empty, TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width + 18;
						if (num2 > num)
						{
							num = num2;
						}
						if (num >= array2[i])
						{
							num = array2[i];
							break;
						}
					}
				}
				dataGridViewColumn.MinimumWidth = array[i];
				dataGridViewColumn.Width = Math.Max(array[i], Math.Min(array2[i], num));
			}
			int num3 = Math.Max(0, _grid.ClientSize.Width - 4);
			if (_grid.Controls.OfType<VScrollBar>().Any((VScrollBar x) => x.Visible))
			{
				num3 -= SystemInformation.VerticalScrollBarWidth;
			}
			List<DataGridViewColumn> list = (from DataGridViewColumn x in _grid.Columns
				where x.Visible
				select x).ToList();
			int num4 = list.Sum((DataGridViewColumn x) => x.Width);
			int[] array3 = new int[6] { 2, 4, 3, 5, 1, 0 };
			int[] array4 = array3;
			foreach (int num6 in array4)
			{
				if (_grid.Columns[num6].Visible)
				{
					if (num4 <= num3)
					{
						break;
					}
					int num7 = Math.Min(num4 - num3, _grid.Columns[num6].Width - array[num6]);
					if (num7 > 0)
					{
						_grid.Columns[num6].Width -= num7;
						num4 -= num7;
					}
				}
			}
			if (num4 >= num3)
			{
				return;
			}
			int num8 = num3 - num4;
			int[] weights = new int[6] { 2, 3, 5, 4, 6, 3 };
			int num9 = list.Sum((DataGridViewColumn column) => weights[column.Index]);
			foreach (DataGridViewColumn item2 in list)
			{
				int num10 = weights[item2.Index];
				int num11 = num8 * num10 / num9;
				item2.Width += num11;
				num8 -= num11;
				num9 -= num10;
			}
		}

		private void QueueGridColumnLayout()
		{
			if (_gridLayoutQueued || _grid.IsDisposed || !_grid.IsHandleCreated)
			{
				return;
			}
			_gridLayoutQueued = true;
			try
			{
				_grid.BeginInvoke((Action)(() =>
				{
					_gridLayoutQueued = false;
					if (!_grid.IsDisposed)
					{
						SizeGridColumnsToContent();
					}
				}));
			}
			catch
			{
				_gridLayoutQueued = false;
			}
		}

		private void ConfigureResultFilter(bool isLod, IEnumerable<ReportRow> rows, IEnumerable<string> inventoryCategories = null)
		{
			_stageFilterBar.Visible = !IsToolSelected("PDF Batch Export");
			string text = _tools.SelectedItem as string;
			TabControl auditTabs = _auditTabs;
			bool flag = auditTabs != null && auditTabs.SelectedIndex == 1;
			isLod = isLod && !flag;
			_onlySelected.Visible = ToolNames.Contains(text) && (flag || (text != "Model Health Score" && !isLod));
			_includeRevitLinks.Visible = ToolNames.Contains(text);
			_includeRevitLinks.Left = (_onlySelected.Visible ? (_onlySelected.Left + _onlySelected.PreferredSize.Width + 8) : _onlySelected.Left);
			bool flag2 = text == "Sheet Audit";
			_sheetAuditSearch.Visible = flag2 & flag;
			_stageFilter.Visible = !_sheetAuditSearch.Visible;
			bool flag3 = !flag && text == "Model Health Score";
			Label filterLabel = _filterLabel;
			string text2;
			if (flag3)
			{
				text2 = "Check status";
			}
			else if (flag2)
			{
				text2 = (flag ? "Search sheets" : "Finding type");
			}
			else
			{
				text2 = (isLod ? "Filter by stage" : "Filter by category");
			}
			filterLabel.Text = text2;
			_filterLabel.Width = ((flag2 & flag) ? 92 : 116);
			_filterLabel.AccessibleDescription = ((flag2 & flag) ? "Search by sheet number or name." : "");
			bool flag4 = text == "Door & Window Audit";
			string text3 = _stageFilter.SelectedItem as string;
			_updatingFilter = true;
			try
			{
				_stageFilter.BeginUpdate();
				_stageFilter.Items.Clear();
				ComboBox.ObjectCollection items = _stageFilter.Items;
				string item;
				if (flag2 | flag3)
				{
					item = "All findings";
				}
				else if (isLod)
				{
					item = "All stages";
				}
				else
				{
					item = (flag4 ? "Doors and windows" : "All categories");
				}
				items.Add(item);
				if (flag2)
				{
					if (!flag)
					{
						string[] array = (from finding in new string[2] { "Duplicate sheet number", "Expected sheet is missing" }.Concat((rows ?? Enumerable.Empty<ReportRow>()).Select((ReportRow row) => row.Finding))
							where !string.IsNullOrWhiteSpace(finding)
							select finding).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
						ComboBox.ObjectCollection items2 = _stageFilter.Items;
						object[] items3 = array;
						items2.AddRange(items3);
					}
					_stageFilter.SelectedIndex = Math.Max(0, _stageFilter.Items.IndexOf(text3 ?? "All findings"));
					return;
				}
				if (flag3)
				{
					_stageFilter.Items.AddRange(new object[3] { "Passed", "Review needed", "Could not run" });
					_stageFilter.SelectedIndex = Math.Max(0, _stageFilter.Items.IndexOf(text3 ?? "All findings"));
					return;
				}
				if (flag4)
				{
					_stageFilter.Items.Add(LabelUtils.GetLabelFor((BuiltInCategory)(-2000023)));
					_stageFilter.Items.Add(LabelUtils.GetLabelFor((BuiltInCategory)(-2000014)));
					_stageFilter.SelectedIndex = Math.Max(0, _stageFilter.Items.IndexOf(text3 ?? "Doors and windows"));
					return;
				}
				if (isLod)
				{
					_stageFilter.Items.AddRange(new object[3] { "Design Development", "Shop Drawings", "As-Built" });
				}
				else
				{
					IEnumerable<string> source = inventoryCategories ?? (rows ?? Enumerable.Empty<ReportRow>()).Select((ReportRow r) => r.Category ?? "");
					if (text == "Finishes Checker" || text == "Room Data Checker")
					{
						source = new string[1] { LabelUtils.GetLabelFor((BuiltInCategory)(-2000160)) };
					}
					else if (text == "Level & Grid Audit")
					{
						source = new string[2]
						{
							LabelUtils.GetLabelFor((BuiltInCategory)(-2000240)),
							LabelUtils.GetLabelFor((BuiltInCategory)(-2000220))
						};
					}
					foreach (string item2 in source.Where((string c) => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy((string c) => c, StringComparer.CurrentCultureIgnoreCase))
					{
						_stageFilter.Items.Add(item2);
					}
				}
				_stageFilter.SelectedIndex = ((text3 != null) ? Math.Max(0, _stageFilter.Items.IndexOf(text3)) : 0);
			}
			finally
			{
				_stageFilter.EndUpdate();
				_updatingFilter = false;
			}
		}

		private void ApplyStageFilter()
		{
			if (!_stageFilterBar.Visible)
			{
				return;
			}
			string filter = Convert.ToString(_stageFilter.SelectedItem) ?? "";
			TabControl auditTabs = _auditTabs;
			bool editing = auditTabs != null && auditTabs.SelectedIndex == 1;
			DataGridView dataGridView = (editing ? _inventory : _grid);
			bool isLod = !editing && IsToolSelected("LOD & Deliverables Checker");
			bool sheetAudit = IsToolSelected("Sheet Audit");
			bool healthSummary = !editing && IsToolSelected("Model Health Score");
			string all;
			if (sheetAudit | healthSummary)
			{
				all = "All findings";
			}
			else if (isLod)
			{
				all = "All stages";
			}
			else
			{
				all = (IsToolSelected("Door & Window Audit") ? "Doors and windows" : "All categories");
			}
			string search = _sheetAuditSearch.Text.Trim();
			if (dataGridView.CurrentRow != null && !Matches(dataGridView.CurrentRow))
			{
				dataGridView.CurrentCell = null;
			}
			foreach (DataGridViewRow item in (IEnumerable)dataGridView.Rows)
			{
				item.Visible = Matches(item);
			}
			bool Matches(DataGridViewRow row)
			{
				if (sheetAudit & editing)
				{
					if (search.Length == 0)
					{
						return true;
					}
					return row.Tag is InventoryRow inventoryRow && (inventoryRow.Name.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0 || (inventoryRow.SheetNumber ?? "").IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0);
				}
				return string.Equals(filter, all, StringComparison.OrdinalIgnoreCase) || string.Equals(Convert.ToString(row.Cells[(sheetAudit | healthSummary) ? "Finding" : (isLod ? "Stage" : "Category")].Value), filter, StringComparison.OrdinalIgnoreCase);
			}
		}

		private void LayoutFooter()
		{
			if (_actions.Parent is Panel panel)
			{
				int num = 12;
				_actions.Height = panel.ClientSize.Height;
				_status.SetBounds(num, Math.Max(0, (panel.ClientSize.Height - 30) / 2), Math.Max(0, _actions.Left - num - 12), 30);
				_actions.BringToFront();
			}
		}

		private void ApplyReviewCleanWindowFrame()
		{
			if (Width >= 4 && Height >= 4)
			{
				Region region = Region;
				using (GraphicsPath path = ReviewCleanFramePath(new Rectangle(0, 0, Width, Height), 14))
				{
					Region = new Region(path);
				}
				region?.Dispose();
			}
		}

		private static GraphicsPath ReviewCleanFramePath(Rectangle bounds, int radius)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			int num = radius * 2;
			graphicsPath.StartFigure();
			graphicsPath.AddLine(bounds.Left, bounds.Top, bounds.Right, bounds.Top);
			graphicsPath.AddLine(bounds.Right, bounds.Top, bounds.Right, bounds.Bottom - radius);
			graphicsPath.AddArc(bounds.Right - num, bounds.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddLine(bounds.Right - radius, bounds.Bottom, bounds.Left + radius, bounds.Bottom);
			graphicsPath.AddArc(bounds.Left, bounds.Bottom - num, num, num, 90f, 90f);
			graphicsPath.AddLine(bounds.Left, bounds.Bottom - radius, bounds.Left, bounds.Top);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}

		internal void SelectTool(string name)
		{
			if (string.IsNullOrWhiteSpace(name))
			{
				return;
			}
			if (string.Equals(_standaloneTool, "Parameter Mapping", StringComparison.Ordinal) && _smartMapTabs != null)
			{
				_smartMapTabs.SelectedIndex = (string.Equals(name, "Excel ↔ Revit Data Checker", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
				return;
			}
			for (int i = 0; i < _tools.Items.Count; i++)
			{
				if (string.Equals(Convert.ToString(_tools.Items[i]), name, StringComparison.OrdinalIgnoreCase))
				{
					_tools.SelectedIndex = i;
					break;
				}
			}
		}

		internal bool IsToolSelected(string name)
		{
			return string.Equals(_tools.SelectedItem as string, name, StringComparison.Ordinal);
		}

		private void ToolSelectionChanged()
		{
			if (_smartExportTabs != null && (_tools.SelectedItem as string == "PDF Batch Export" || _tools.SelectedItem as string == "NWC Export"))
			{
				TabPage tabPage = (string.Equals(_tools.SelectedItem as string, "NWC Export", StringComparison.Ordinal) ? _nwcExportPage : _pdfExportPage);
				if (tabPage != null && _smartExportTabs.SelectedTab != tabPage)
				{
					_smartExportTabs.SelectedTab = tabPage;
				}
				if (tabPage == _nwcExportPage)
				{
					LoadNwcViews();
				}
				ConfigureButtons();
				return;
			}
			if (_auditTabs != null && _auditEditPage != null)
			{
				bool flag = IsToolSelected("Model Health Score");
				bool flag2 = _auditTabs.TabPages.Contains(_auditEditPage);
				if (flag & flag2)
				{
					_auditTabs.SelectedIndex = 0;
					_auditTabs.TabPages.Remove(_auditEditPage);
				}
				else if (!flag && !flag2)
				{
					_auditTabs.TabPages.Add(_auditEditPage);
				}
			}
			_rows = new List<ReportRow>();
			_rowsForTool = "";
			_inventory?.Rows.Clear();
			_grid.Rows.Clear();
			bool flag3 = string.Equals(_tools.SelectedItem as string, "LOD & Deliverables Checker", StringComparison.Ordinal);
			_grid.Columns["Stage"].Visible = flag3;
			ConfigureResultFilter(flag3, _rows);
			QueueGridColumnLayout();
			SetStatus("Ready. Select a check, then Run Check.");
			ConfigureButtons();
			ScheduleAuditLoad();
		}

		private static Region RoundedButtonRegion(int width, int height, int radius)
		{
			using GraphicsPath path = RoundedButtonPath(new Rectangle(0, 0, width, height), radius);
			return new Region(path);
		}

		private static GraphicsPath RoundedButtonPath(Rectangle r, int radius)
		{
			GraphicsPath graphicsPath = new GraphicsPath();
			int num = radius * 2;
			graphicsPath.AddArc(r.Left, r.Top, num, num, 180f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Top, num, num, 270f, 90f);
			graphicsPath.AddArc(r.Right - num, r.Bottom - num, num, num, 0f, 90f);
			graphicsPath.AddArc(r.Left, r.Bottom - num, num, num, 90f, 90f);
			graphicsPath.CloseFigure();
			return graphicsPath;
		}

		private Button MakeButton(string text, int width, bool primary)
		{
			Button button = DashboardEnhancements.CreateSharedStyleButton(text, primary);
			button.Width = Math.Max(96, width);
			button.Height = 30;
			button.Margin = new Padding(5, 0, 5, 0);
			button.Cursor = Cursors.Hand;
			return button;
		}

		private Button MakeButton(string text)
		{
			return MakeButton(text, 86, primary: false);
		}

		private void ConfigureButtons()
		{
			string text = (_tools.SelectedItem as string) ?? "";
			bool flag = _versionsPage != null && _changeLogTabs.SelectedTab == _versionsPage;
			bool flag2 = string.Equals(text, "Model Change Log", StringComparison.Ordinal) && IsSmartTraceTab();
			bool flag3 = string.Equals(text, "Model Change Log", StringComparison.Ordinal) && IsCollaboratorsTab();
			bool flag4 = string.Equals(text, "PDF Batch Export", StringComparison.Ordinal);
			bool flag5 = string.Equals(text, "NWC Export", StringComparison.Ordinal);
			_grid.ReadOnly = false;
			foreach (DataGridViewColumn column in _grid.Columns)
			{
				column.ReadOnly = _pdfEditPending || !flag4 || (column.Name != "Category" && column.Name != "Element");
			}
			_grid.Columns["Id"].HeaderText = (flag4 ? "Sheet ID" : text == "Quantity Reports" ? "IDs" : "Revit Element ID");
			_grid.Columns["Category"].HeaderText = (flag4 ? "Sheet Number" : "Category");
			_grid.Columns["Element"].HeaderText = (flag4 ? "Sheet Name" : "Element");
			_toolTitle.Text = text;
			_toolDescription.Text = ToolDescription(text);
			Button run = _run;
			string text2;
			if (flag4)
			{
				text2 = "Export PDF/DWG";
			}
			else if (flag5)
			{
				text2 = "Configure NWC";
			}
			else if (text == "Model Change Log")
			{
				text2 = "Compare";
			}
			else
			{
				text2 = ((text == "Quantity Reports") ? "Refresh" : "Run Check");
			}
			run.Text = text2;
			if (text == "Smart Links")
			{
				Button run2 = _run;
				string text3;
				if (_linkAction.SelectedIndex == 1)
				{
					text3 = "Reload Link";
				}
				else
				{
					text3 = ((_linkAction.SelectedIndex == 2) ? "Choose RVT" : "Refresh Links");
				}
				run2.Text = text3;
			}
			Button run3 = _run;
			int num;
			if (flag4)
			{
				num = 132;
			}
			else
			{
				num = ((flag5 || text == "Smart Links") ? 124 : 96);
			}
			run3.Width = num;
			TabControl auditTabs = _auditTabs;
			if (auditTabs != null && auditTabs.SelectedIndex == 0 && SupportsAutomaticAudit(text) && text != "Quantity Reports")
			{
				_run.Text = "Refresh Results";
				_run.Width = Math.Max(120, TextRenderer.MeasureText(_run.Text, _run.Font).Width + 24);
			}
			_run.Visible = text != "BIM Task Planner" && !flag2 && !flag;
			Button import = _import;
			bool visible = (_import.Enabled = text == "Sheet Audit" || text == "Parameter Mapping" || text == "Excel ↔ Revit Data Checker");
			import.Visible = visible;
			TabControl auditTabs2 = _auditTabs;
			if (auditTabs2 != null && auditTabs2.SelectedIndex == 1 && text != "Quantity Reports")
			{
				_run.Text = "Reload Elements";
				_run.Width = Math.Max(128, TextRenderer.MeasureText(_run.Text, _run.Font).Width + 24);
				UpdateInventorySaveState();
			}
			else if (_saveInventory != null)
			{
				_saveInventory.Visible = false;
			}
			_snapshot.Visible = text == "Model Change Log" && !flag2 && !flag;
			_snapshot.Enabled = _snapshot.Visible && !_collaboratorsLoading;
			_run.Enabled = !_collaboratorsLoading;
			_trace.Enabled = !_collaboratorsLoading;
			_trace.Visible = (text == "Model Change Log") & flag2;
			_refreshCollaborators.Visible = flag3;
			_refreshCollaborators.Enabled = flag3 && !_collaboratorsLoading;
			_trace.Text = (TraceTracking ? "Stop Trace" : "Start Trace");
			_addTask.Visible = text == "BIM Task Planner";
			_addTask.Enabled = _addTask.Visible && !string.IsNullOrWhiteSpace(_taskProjectKey);
			_deleteTask.Visible = text == "BIM Task Planner";
			_deleteTask.Enabled = _deleteTask.Visible && _grid.SelectedRows.Count > 0;
			Button export = _export;
			visible = (_export.Enabled = _rows.Count > 0 && string.Equals(_rowsForTool, text, StringComparison.Ordinal));
			export.Visible = visible;
			_locate.Visible = !flag5 && HasLocatableResults();
			UpdateLocateButton();
			Button[] versionActions = _versionActions;
			foreach (Button button in versionActions)
			{
				button.Visible = flag;
			}
			int num2 = (from x in _actions.Controls.OfType<Button>()
				where x.Visible
				select x).Sum((Button x) => x.Width + x.Margin.Horizontal);
			_actions.Width = num2 + _actions.Padding.Horizontal;
			LayoutFooter();
			if (flag4 && _pdfSheets == null && !_loadingPdfSheets)
			{
				LoadPdfSheets();
			}
		}

		private List<string> GetSelectedRevitElementIds()
		{
			List<string> list = new List<string>();
			DataGridView dataGridView = (IsSmartTraceTab() ? _traceGrid : _grid);
			foreach (DataGridViewRow selectedRow in dataGridView.SelectedRows)
			{
				string value = (IsSmartTraceTab() ? (Convert.ToString(selectedRow.Cells["Trace3"].Value) ?? "") : (Convert.ToString(selectedRow.Cells["Id"].Value) ?? ""));
				if (!IsSmartTraceTab() || !string.Equals(Convert.ToString(selectedRow.Cells["Trace2"].Value), "Deleted", StringComparison.OrdinalIgnoreCase))
				{
					list.AddRange(SplitTraceIds(value));
				}
			}
			return list.Distinct(StringComparer.Ordinal).ToList();
		}

		private bool IsSmartTraceTab()
		{
			return _changeLogTabs != null && _changeLogTabs.SelectedTab == _smartTracePage;
		}

		internal bool IsCollaboratorsTab()
		{
			return _changeLogTabs != null && _changeLogTabs.SelectedTab == _collaboratorsPage;
		}

		private TabPage BuildVersionsPage()
		{
			TabPage tabPage = new TabPage("Compare Versions")
			{
				BackColor = Color.White,
				Padding = new Padding(8)
			};
			_versionGrid.Dock = DockStyle.Fill;
			_versionGrid.Font = _grid.Font;
			_versionGrid.ColumnHeadersDefaultCellStyle = _grid.ColumnHeadersDefaultCellStyle.Clone();
			_versionGrid.DefaultCellStyle = _grid.DefaultCellStyle.Clone();
			_versionGrid.BackgroundColor = Color.White;
			_versionGrid.EnableHeadersVisualStyles = false;
			_versionGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
			_versionGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
			_versionGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
			_versionGrid.AllowUserToAddRows = false;
			_versionGrid.RowHeadersVisible = false;
			_versionGrid.ReadOnly = true;
			string[] array = new string[4] { "Change", "Category", "Element", "Details" };
			foreach (string text in array)
			{
				_versionGrid.Columns.Add(text, text);
			}
			Button button = MakeButton("Save Version Snapshot", 158, primary: false);
			Button button2 = MakeButton("Compare Two Snapshots", 174, primary: true);
			Button button3 = MakeButton("Locate", 96, primary: false);
			_versionActions = new Button[3] { button3, button2, button };
			Button[] versionActions = _versionActions;
			foreach (Button button4 in versionActions)
			{
				button4.Visible = false;
				_actions.Controls.Add(button4);
			}
			button.Click += (object sender, EventArgs args) =>
			{
				using SaveFileDialog saveFileDialog = new SaveFileDialog
				{
					Filter = "BIMlify snapshot (*.csv)|*.csv",
					FileName = "BIMlify-version.csv"
				};
				if (saveFileDialog.ShowDialog(FindForm()) == DialogResult.OK)
				{
					_handler.Request("Save Version Snapshot", new List<ReportRow>
					{
						new ReportRow("", "", saveFileDialog.FileName, "", "")
					});
					RaiseEvent();
				}
			};
			button2.Click += (object sender, EventArgs args) =>
			{
				using OpenFileDialog openFileDialog = new OpenFileDialog
				{
					Filter = "BIMlify snapshot (*.csv)|*.csv",
					Title = "Select the earlier snapshot"
				};
				if (openFileDialog.ShowDialog(FindForm()) == DialogResult.OK)
				{
					string fileName = openFileDialog.FileName;
					openFileDialog.Title = "Select the later snapshot";
					openFileDialog.FileName = "";
					if (openFileDialog.ShowDialog(FindForm()) == DialogResult.OK)
					{
						_handler.Request("Compare Versions", new List<ReportRow>
						{
							new ReportRow("", "", fileName, "", openFileDialog.FileName)
						});
						RaiseEvent();
					}
				}
			};
			button3.Click += (object sender, EventArgs args) =>
			{
				List<string> list = (from DataGridViewRow row in _versionGrid.SelectedRows
					select row.Tag as string into id
					where !string.IsNullOrWhiteSpace(id)
					select id).ToList();
				if (list.Count == 0)
				{
					SetStatus("Select a result that exists in the open model.");
				}
				else
				{
					_handler.Request("Locate Version Elements", null, list);
					RaiseEvent();
				}
			};
			tabPage.Controls.Add(_versionGrid);
			return tabPage;
		}

		internal void ShowVersionRows(List<ReportRow> rows)
		{
			_versionGrid.Rows.Clear();
			foreach (ReportRow row in rows)
			{
				_versionGrid.Rows[_versionGrid.Rows.Add(row.Finding, row.Category, row.Element, row.Details)].Tag = row.ElementId;
			}
			SetStatus(rows.Count + " changes between snapshots.");
		}

		internal bool IsSnapshotTab()
		{
			return _changeLogTabs != null && _changeLogTabs.SelectedTab == _smartLogPage;
		}

		internal void PreloadSmartLog()
		{
			RefreshCollaborators(preload: true);
		}

		private void QueueSnapshotPreview()
		{
			if (!_collaboratorsLoading && _externalEvent != null && !_externalEvent.IsPending)
			{
				_snapshotPreviewRequested = true;
				_handler.Request("Smart Log Preview");
				RaiseEvent();
			}
		}

		internal void CollaboratorRefreshFailed(string message)
		{
			_collaboratorsLoading = false;
			if (!_collaboratorsLoaded)
			{
				_collaboratorsSummary.Text = message;
			}
			if (IsCollaboratorsTab())
			{
				SetStatus(message);
			}
			ConfigureButtons();
		}

		private void RefreshCollaborators(bool preload = false)
		{
			//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
			//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
			if (!IsToolSelected("Model Change Log") || (!preload && !IsCollaboratorsTab()) || _collaboratorsLoading || (_externalEvent != null && _externalEvent.IsPending))
			{
				return;
			}
			_collaboratorsLoading = true;
			if (!_collaboratorsLoaded)
			{
				_collaboratorsSummary.Text = "Reading Revit worksharing data…";
			}
			if (IsCollaboratorsTab())
			{
				SetStatus("Refreshing collaborator information…");
			}
			ConfigureButtons();
			if (_handler == null || _externalEvent == null)
			{
				SetCollaborators(new List<CollaboratorSummary>(), "Revit's refresh event is unavailable. Close and reopen Smart Log, then try Refresh Users again.");
				return;
			}
			_handler.Request(preload ? "Smart Log Preload" : "Collaborators Refresh");
			try
			{
				string a = ((object)_externalEvent.Raise()/*cast due to constrained. prefix*/).ToString();
				if (string.Equals(a, "Denied", StringComparison.OrdinalIgnoreCase))
				{
					CollaboratorRefreshFailed("Revit is busy. Use Refresh Users to retry.");
				}
			}
			catch (Exception ex)
			{
				CollaboratorRefreshFailed("Could not start collaborator refresh: " + ex.Message);
			}
		}

		private void ShowCollaboratorDetails(int rowIndex)
		{
			if (rowIndex >= 0 && _collaboratorsGrid.Rows[rowIndex].Tag is CollaboratorSummary person)
			{
				ShowCollaboratorDetails(person);
			}
		}

		private void ShowCollaboratorDetails(CollaboratorSummary person)
		{
			Form details = DashboardEnhancements.CreateSettingsStyleDialog();
			details.Text = "BIMlify — Collaborator Details";
			details.Size = new Size(690, 480);
			details.MinimumSize = new Size(550, 340);
			details.StartPosition = FormStartPosition.CenterParent;
			details.ShowInTaskbar = false;
			details.Font = new Font("Segoe UI", 8.5f);
			Panel panel = new Panel
			{
				Dock = DockStyle.Fill,
				Padding = new Padding(16, 10, 16, 10),
				BackColor = Color.FromArgb(238, 241, 245)
			};
			Label value = new Label
			{
				Text = person.User,
				Dock = DockStyle.Top,
				Height = 30,
				AutoEllipsis = true,
				ForeColor = Color.FromArgb(55, 67, 79),
				Font = new Font("Segoe UI", 10f, FontStyle.Bold)
			};
			DataGridView elements = new DataGridView
			{
				Dock = DockStyle.Fill,
				ReadOnly = true,
				AllowUserToAddRows = false,
				RowHeadersVisible = false,
				AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
				SelectionMode = DataGridViewSelectionMode.FullRowSelect
			};
			ReportGridStyle.Apply(elements);
			elements.Columns.Add("Id", "Revit element ID");
			elements.Columns.Add("Observed", "Observed date / time");
			elements.Columns.Add("Record", "Worksharing record");
			elements.Columns.Add("TimeSource", "Time source");
			elements.Columns[3].FillWeight = 135f;
			Action<string, string, bool> action = (string id, string record, bool wasModified) =>
			{
				_collaboratorTraceTimes.TryGetValue(person.User + "|" + id, out var value2);
				elements.Rows.Add(id, value2 ?? "Not recorded", record, (value2 == null) ? "No Smart Trace record" : "Smart Trace observation");
			};
			foreach (string item in person.LastChangedElementIds ?? new List<string>())
			{
				action(item, "Last saved by", arg3: true);
			}
			foreach (string item2 in person.OwnedElementIds ?? new List<string>())
			{
				action(item2, "Currently owned", arg3: false);
			}
			FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
			{
				Dock = DockStyle.Bottom,
				Height = 56,
				FlowDirection = FlowDirection.RightToLeft,
				Padding = new Padding(12, 12, 12, 12),
				BackColor = Color.FromArgb(216, 221, 227),
				WrapContents = false
			};
			Button button = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.Cancel);
			button.Click += (object sender, EventArgs args) =>
			{
				details.Close();
			};
			Button locate = DashboardEnhancements.CreateSettingsStyleButton("Locate Elements", DialogResult.None);
			locate.Width = 126;
			locate.Enabled = elements.SelectedRows.Count > 0;
			elements.SelectionChanged += (object sender, EventArgs args) =>
			{
				locate.Enabled = elements.SelectedRows.Count > 0;
			};
			Label status = new Label
			{
				Dock = DockStyle.Bottom,
				Height = 34,
				ForeColor = Color.FromArgb(55, 67, 79),
				TextAlign = ContentAlignment.MiddleLeft
			};
			locate.Click += (object sender, EventArgs args) =>
			{
				//IL_00a4: Unknown result type (might be due to invalid IL or missing references)
				//IL_00aa: Invalid comparison between Unknown and I4
				List<string> list = (from DataGridViewRow row in elements.SelectedRows
					select Convert.ToString(row.Cells[0].Value)).ToList();
				if (list.Count != 0)
				{
					if (_externalEvent != null && !_externalEvent.IsPending)
					{
						try
						{
							_handler.Request("Locate Collaborator Elements", null, list, Report);
							if ((int)_externalEvent.Raise() == 2)
							{
								Report("Revit is busy. Try Locate Elements again.");
							}
							return;
						}
						catch (Exception ex)
						{
							Report(ex.Message);
							return;
						}
					}
					status.Text = "Revit is busy. Try Locate Elements again.";
				}
			};
			flowLayoutPanel.Controls.Add(button);
			flowLayoutPanel.Controls.Add(locate);
			panel.Controls.Add(elements);
			panel.Controls.Add(status);
			panel.Controls.Add(value);
			details.Controls.Add(panel);
			details.Controls.Add(flowLayoutPanel);
			details.CancelButton = button;
			DashboardEnhancements.AddSettingsStyleTitleBar(details);
			DashboardEnhancements.ApplySettingsStyleWindowCorners(details);
			details.Show(FindForm());
			void Report(string message)
			{
				if (!details.IsDisposed)
				{
					status.Text = message;
				}
			}
		}

		internal void SetCollaborators(List<CollaboratorSummary> collaborators, string message = null, Dictionary<string, string> traceTimes = null)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetCollaborators(collaborators, message, traceTimes);
				}));
				return;
			}
			_collaboratorsLoading = false;
			_collaboratorsLoaded = true;
			ConfigureButtons();
			if (IsSnapshotTab() && !_snapshotPreviewRequested)
			{
				BeginInvoke((Action)(() =>
				{
					if (!IsDisposed && IsSnapshotTab())
					{
						QueueSnapshotPreview();
					}
				}));
			}
			_collaboratorTraceTimes = traceTimes ?? new Dictionary<string, string>();
			_collaboratorsGrid.Rows.Clear();
			foreach (CollaboratorSummary item in collaborators ?? new List<CollaboratorSummary>())
			{
				List<string> list = item.LastChangedElementIds ?? new List<string>();
				string text = (item.HasElementRecords ? (item.LastChangedElements.ToString(CultureInfo.InvariantCulture) + ((list.Count > 0) ? (" · " + string.Join(", ", list.Take(2)) + ((list.Count > 2) ? ", …" : "")) : "")) : "—");
				int index = _collaboratorsGrid.Rows.Add(item.User, item.HasElementRecords ? ((object)item.OwnedElements) : "—", text);
				DataGridViewRow dataGridViewRow = _collaboratorsGrid.Rows[index];
				dataGridViewRow.Tag = item;
				dataGridViewRow.Cells["UserDetails"].Value = "…";
				dataGridViewRow.Cells["UserDetails"].Style.BackColor = Color.FromArgb(250, 230, 168);
				dataGridViewRow.Cells["UserDetails"].Style.SelectionBackColor = Color.FromArgb(250, 230, 168);
				dataGridViewRow.Cells["UserDetails"].Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
				dataGridViewRow.Cells["UserDetails"].ToolTipText = "Open element details for " + item.User;
				dataGridViewRow.Cells["OwnedElements"].ToolTipText = ((item.OwnedElementIds != null && item.OwnedElementIds.Count > 0) ? ("Currently owned element IDs: " + string.Join(", ", item.OwnedElementIds)) : "No elements are currently reported as owned by this user.");
				dataGridViewRow.Cells["LastChanged"].ToolTipText = ((list.Count > 0) ? ("Elements whose Revit LastChangedBy record names this user: " + string.Join(", ", list)) : "Revit returned no element IDs with this user as LastChangedBy.");
			}
			if (!string.IsNullOrWhiteSpace(message))
			{
				_collaboratorsSummary.Text = message;
				SetStatus(message);
				return;
			}
			int num = (collaborators ?? new List<CollaboratorSummary>()).Count((CollaboratorSummary person) => person.OwnedElements > 0);
			int num2 = (collaborators ?? new List<CollaboratorSummary>()).Count((CollaboratorSummary person) => person.LastChangedElements > 0);
			_collaboratorsSummary.Text = "Snapshot read " + DateTime.Now.ToString("dd MMM yyyy, HH:mm", CultureInfo.CurrentCulture) + " · " + num.ToString(CultureInfo.InvariantCulture) + " current element owners · " + num2.ToString(CultureInfo.InvariantCulture) + " users recorded as last saver. Revit does not provide per-element save timestamps here; ACC activity history is not connected. Click … beside a user to view element details.";
			if (IsCollaboratorsTab())
			{
				SetStatus("Collaborator snapshot refreshed from Revit worksharing data.");
			}
		}

		private void ToggleTrace()
		{
			if (!IsToolSelected("Model Change Log"))
			{
				return;
			}
			Form form = FindForm();
			if (form != null && !form.IsDisposed)
			{
				if (!form.Visible)
				{
					form.Show();
				}
				form.BringToFront();
			}
			_handler.Request("Smart Trace Toggle");
			SetStatus(TraceTracking ? "Stopping Smart Trace…" : "Starting Smart Trace for this Revit session…");
			Indicator.StartScan("Preparing Smart Trace. This window will remain open…", form?.Handle ?? IntPtr.Zero);
			try
			{
				RaiseExportEvent();
			}
			catch (Exception ex)
			{
				Indicator.Stop();
				SetStatus(ex.Message);
			}
		}

		internal void SetTraceTracking(bool tracking)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetTraceTracking(tracking);
				}));
				return;
			}
			if (_trace != null && !_trace.IsDisposed)
			{
				_trace.Text = (tracking ? "Stop Trace" : "Start Trace");
			}
			ConfigureButtons();
		}

		internal void SetTraceRows(List<TraceRecord> rows)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetTraceRows(rows);
				}));
				return;
			}
			_traceGrid.Rows.Clear();
			foreach (TraceRecord item in rows ?? new List<TraceRecord>())
			{
				int index = _traceGrid.Rows.Add(item.Time, item.User, item.Change, item.ElementId, item.Category, item.Element, item.Transaction);
				_traceGrid.Rows[index].Tag = item;
			}
			UpdateLocateButton();
		}

		private void AddInventoryTabs(Panel host)
		{
			_auditTabs = CreateSmartExportTabs();
			_auditTabs.ItemSize = new Size(170, 30);
			TabPage tabPage = new TabPage("Check Results")
			{
				BackColor = Color.White
			};
			TabPage tabPage2 = (_auditEditPage = new TabPage("Edit Project Elements")
			{
				BackColor = Color.White
			});
			_inventory = new DataGridView
			{
				Dock = DockStyle.Fill,
				RowHeadersVisible = false,
				AllowUserToAddRows = false,
				AllowUserToDeleteRows = false,
				AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
			};
			ReportGridStyle.Apply(_inventory);
			_inventory.BorderStyle = BorderStyle.None;
			string[] array = new string[5] { "Element ID", "Category", "Element", "Field", "Value (edit)" };
			foreach (string text in array)
			{
				_inventory.Columns.Add(text, text);
			}
			for (int j = 0; j < 4; j++)
			{
				_inventory.Columns[j].ReadOnly = true;
			}
			_inventory.CellEndEdit += (object sender, DataGridViewCellEventArgs args) =>
			{
				if (args.RowIndex >= 0 && !DashboardEnhancements.IsCancellingGridEdit(_inventory))
				{
					DataGridViewRow dataGridViewRow = _inventory.Rows[args.RowIndex];
					if (args.ColumnIndex == 4 && dataGridViewRow.Tag is InventoryRow { Field: not null } inventoryRow)
					{
						string text2 = Convert.ToString(dataGridViewRow.Cells[4].Value) ?? "";
						string key = inventoryRow.UniqueId + "|" + inventoryRow.Field;
						if (string.Equals(text2, inventoryRow.Value ?? "", StringComparison.Ordinal))
						{
							_inventoryChanges.Remove(key);
							dataGridViewRow.Cells[4].Style.BackColor = Color.FromArgb(255, 248, 226);
						}
						else
						{
							_inventoryChanges[key] = new InventoryEdit
							{
								Row = inventoryRow,
								Value = text2
							};
							dataGridViewRow.Cells[4].Style.BackColor = Color.FromArgb(255, 239, 196);
						}
						UpdateInventorySaveState();
					}
				}
			};
			tabPage.Controls.Add(_grid);
			tabPage2.Controls.Add(_inventory);
			_auditTabs.TabPages.Add(tabPage);
			_auditTabs.TabPages.Add(tabPage2);
			host.Controls.Add(_auditTabs);
			_auditLoading = new AuditScanningLabel
			{
				BackgroundSource = () => (_auditTabs.SelectedIndex == 1) ? _inventory : _grid,
				Visible = false,
				Size = new Size(210, 28),
				TextAlign = ContentAlignment.MiddleCenter,
				BackColor = Color.White,
				ForeColor = Color.FromArgb(105, 117, 129),
				Font = new Font("Segoe UI", 7.5f),
				BorderStyle = BorderStyle.None
			};
			host.Controls.Add(_auditLoading);
			host.Resize += (object sender, EventArgs args) =>
			{
				_auditLoading.Left = Math.Max(0, (host.ClientSize.Width - _auditLoading.Width) / 2);
				_auditLoading.Top = Math.Max(0, (host.ClientSize.Height - _auditLoading.Height) / 2);
			};
			_onlySelected.CheckedChanged += (object sender, EventArgs args) =>
			{
				ScheduleAuditLoad();
			};
			_auditTabs.SelectedIndexChanged += (object sender, EventArgs args) =>
			{
				bool flag = _auditTabs.SelectedIndex == 1;
				ConfigureResultFilter(IsToolSelected("LOD & Deliverables Checker"), _rows, flag ? Enumerable.Empty<string>() : null);
				ConfigureButtons();
				ScheduleAuditLoad();
			};
		}

		private static bool SupportsAutomaticAudit(string tool)
		{
			return (ToolNames.Contains(tool) || tool == "Quantity Reports") && tool != "Project Standards" && tool != "LOD & Deliverables Checker";
		}

		internal void ScheduleAuditLoad()
		{
			if ((_auditTabs == null && !string.Equals(_standaloneTool, "Quantity Reports", StringComparison.Ordinal)) || IsDisposed)
			{
				return;
			}
			if (_auditLoadTimer == null)
			{
				_auditLoadTimer = new Timer
				{
					Interval = 100
				};
				Disposed += (object sender, EventArgs args) =>
				{
					_auditLoadTimer.Dispose();
				};
				_auditLoadTimer.Tick += (object sender, EventArgs args) =>
				{
					if (!Visible)
					{
						_auditLoadTimer.Stop();
					}
					else if (_externalEvent != null && !_externalEvent.IsPending)
					{
						_auditLoadTimer.Stop();
						string text = _tools.SelectedItem as string;
						if (_auditTabs != null && _auditTabs.SelectedIndex == 1 && text != "Quantity Reports")
						{
							QueueInventory();
						}
						else if (SupportsAutomaticAudit(text))
						{
							RunSelected();
						}
					}
				};
			}
			_auditLoadTimer.Stop();
			_auditLoadTimer.Start();
		}

		private void QueueInventory()
		{
			if (_externalEvent == null || _externalEvent.IsPending)
			{
				SetStatus("Revit is busy. Try again shortly.");
				return;
			}
			_handler.RequestInventory(_tools.SelectedItem as string);
			SetStatus("Loading project elements…");
			RaiseEvent();
		}

		private void SaveInventoryChanges()
		{
			if (_inventoryChanges.Count == 0)
			{
				SetStatus("No edited values to save.");
				return;
			}
			if (_externalEvent == null || _externalEvent.IsPending)
			{
				SetStatus("Revit is busy. Try again shortly.");
				return;
			}
			_handler.RequestInventory(_tools.SelectedItem as string, _inventoryChanges.Values);
			_saveInventory.Enabled = false;
			SetStatus("Saving " + _inventoryChanges.Count + " change(s) in Revit…");
			RaiseEvent();
		}

		private void UpdateInventorySaveState()
		{
			if (_saveInventory != null && !_saveInventory.IsDisposed)
			{
				Button saveInventory = _saveInventory;
				TabControl auditTabs = _auditTabs;
				saveInventory.Visible = auditTabs != null && auditTabs.SelectedIndex == 1;
				_saveInventory.Enabled = _inventoryChanges.Count > 0;
				_saveInventory.Text = ((_inventoryChanges.Count > 0) ? ("Save Changes (" + _inventoryChanges.Count + ")") : "Save Changes");
				_saveInventory.Width = Math.Max(104, TextRenderer.MeasureText(_saveInventory.Text, _saveInventory.Font).Width + 16);
			}
		}

		internal void ShowInventory(List<InventoryRow> rows)
		{
			TabControl auditTabs = _auditTabs;
			if (auditTabs == null || auditTabs.SelectedIndex != 1)
			{
				return;
			}
			_inventory.SuspendLayout();
			try
			{
				_inventory.Rows.Clear();
				_inventoryChanges.Clear();
				foreach (InventoryRow row in rows)
				{
					int index = _inventory.Rows.Add(row.Id, row.Category, row.Name, row.Field, row.Value);
					DataGridViewRow dataGridViewRow = _inventory.Rows[index];
					dataGridViewRow.Tag = row;
					dataGridViewRow.Cells[4].ReadOnly = row.Field == null;
					if (row.Field != null)
					{
						dataGridViewRow.Cells[4].Style.BackColor = Color.FromArgb(255, 248, 226);
					}
				}
			}
			finally
			{
				_inventory.ResumeLayout();
			}
			ConfigureResultFilter(isLod: false, null, rows.Select((InventoryRow row) => row.Category));
			ApplyStageFilter();
			UpdateInventorySaveState();
			SetStatus((rows.Count == 0 && UseRevitSelection) ? "No matching elements in the current Revit selection." : (rows.Count + " row(s). Edit highlighted values, then click Save Changes."));
		}

		private void UpdateLocateButton()
		{
			if (_locate != null && !_locate.IsDisposed)
			{
				bool flag = HasLocatableResults();
				Button locate = _locate;
				int visible;
				if (flag)
				{
					TabControl auditTabs = _auditTabs;
					visible = ((auditTabs == null || auditTabs.SelectedIndex != 1) ? 1 : 0);
				}
				else
				{
					visible = 0;
				}
				locate.Visible = (byte)visible != 0;
				_locate.Enabled = flag && GetSelectedRevitElementIds().Count > 0;
				int num = (from x in _actions.Controls.OfType<Button>()
					where x.Visible
					select x).Sum((Button x) => x.Width + x.Margin.Horizontal);
				_actions.Width = num + _actions.Padding.Horizontal;
				LayoutFooter();
			}
		}

		private void UpdateDeleteTaskButton()
		{
			if (_deleteTask != null && !_deleteTask.IsDisposed)
			{
				bool flag = IsToolSelected("BIM Task Planner");
				_deleteTask.Visible = flag;
				_deleteTask.Enabled = flag && _grid.SelectedRows.Count > 0;
				int num = (from x in _actions.Controls.OfType<Button>()
					where x.Visible
					select x).Sum((Button x) => x.Width + x.Margin.Horizontal);
				_actions.Width = num + _actions.Padding.Horizontal;
				LayoutFooter();
			}
		}

		private bool HasLocatableResults()
		{
			string text = ((_tools == null) ? "" : ((_tools.SelectedItem as string) ?? ""));
			if (string.Equals(text, "Model Change Log", StringComparison.Ordinal) && IsSmartTraceTab())
			{
				return _traceGrid.Rows.Cast<DataGridViewRow>().Any((DataGridViewRow row) => row.Cells.Count > 3 && !string.Equals(Convert.ToString(row.Cells["Trace2"].Value), "Deleted", StringComparison.OrdinalIgnoreCase) && SplitTraceIds(Convert.ToString(row.Cells["Trace3"].Value)).Count > 0);
			}
			if (string.IsNullOrWhiteSpace(text) || !string.Equals(_rowsForTool, text, StringComparison.Ordinal))
			{
				return false;
			}
			switch (text)
			{
			default:
				if (!(text == "Sheet Audit"))
				{
					return (_rows ?? new List<ReportRow>()).Any((ReportRow row) => row != null && !string.IsNullOrWhiteSpace(row.Category) && long.TryParse(row.ElementId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result > 0);
				}
				goto case "BIM Task Planner";
			case "BIM Task Planner":
			case "Model Health Score":
			case "PDF Batch Export":
			case "Revision Manager":
				return false;
			}
		}

		internal async void SelectRevitLinksTab(IntPtr revitWindow)
		{
			bool selected;
			try
			{
				selected = await RevitLinksVisibilityTab.SelectWhenOpened(revitWindow);
			}
			catch (Exception ex) when (ex is InvalidOperationException || ex is COMException || ex is FileNotFoundException)
			{
				selected = false;
			}
			if (!IsDisposed && IsHandleCreated)
			{
				SetStatus(selected ? "Opened the Revit Links tab for the active view." : "If Visibility/Graphics is open, choose its Revit Links tab.");
			}
		}

		private void LocateSelectedElements()
		{
			List<string> selectedRevitElementIds = GetSelectedRevitElementIds();
			if (selectedRevitElementIds.Count == 0)
			{
				SetStatus("Select a result row with a Revit Element ID first. Deleted elements cannot be located.");
				return;
			}
			_handler.Request("Locate Selected Elements", null, selectedRevitElementIds);
			SetStatus("Locating selected Revit element(s)…");
			RaiseEvent();
		}

		internal void RefreshTraceRows(List<TraceRecord> rows)
		{
			SetTraceRows(rows);
		}

		private void LoadPdfSheets()
		{
			if (!_loadingPdfSheets)
			{
				_loadingPdfSheets = true;
				SetStatus("Loading project sheets…");
				_handler.Request("PDF Batch Load");
				RaiseEvent();
			}
		}

		internal void SetPdfSheets(List<PdfSheetInfo> sheets)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetPdfSheets(sheets);
				}));
				return;
			}
			_pdfSheets = sheets ?? new List<PdfSheetInfo>();
			_loadingPdfSheets = false;
			_pdfEditPending = false;
			if (!IsToolSelected("PDF Batch Export"))
			{
				return;
			}
			_rowsForTool = "PDF Batch Export";
			_rows = _pdfSheets.Select((PdfSheetInfo sheet) => new ReportRow(sheet.Id.ToString(CultureInfo.InvariantCulture), sheet.Number, sheet.Name, "Ready to export", "Printable project sheet")).ToList();
			_grid.Rows.Clear();
			_grid.Columns["Stage"].Visible = false;
			foreach (ReportRow row in _rows)
			{
				_grid.Rows.Add(row.ElementId, row.Category, row.Element, row.Finding, row.Details, row.Stage);
			}
			ConfigureResultFilter(isLod: false, _rows);
			QueueGridColumnLayout();
			SetStatus((_pdfSheets.Count == 0) ? "No printable sheets were found." : (_pdfSheets.Count + " project sheet(s) ready. Select Export PDF/DWG to choose a batch."));
			ConfigureButtons();
		}

		private void SavePdfSheetEdit(DataGridViewCellEventArgs e)
		{
			if (e == null || e.RowIndex < 0 || e.ColumnIndex < 0 || _pdfEditPending || !IsToolSelected("PDF Batch Export"))
			{
				return;
			}
			string name = _grid.Columns[e.ColumnIndex].Name;
			if (name != "Category" && name != "Element")
			{
				return;
			}
			DataGridViewRow dataGridViewRow = _grid.Rows[e.RowIndex];
			if (!long.TryParse(Convert.ToString(dataGridViewRow.Cells["Id"].Value), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
			{
				return;
			}
			string text = Convert.ToString(dataGridViewRow.Cells["Category"].Value)?.Trim() ?? "";
			string text2 = Convert.ToString(dataGridViewRow.Cells["Element"].Value)?.Trim() ?? "";
			PdfSheetInfo pdfSheetInfo = _pdfSheets?.FirstOrDefault((PdfSheetInfo sheet) => sheet.Id == id);
			if (pdfSheetInfo != null && (!string.Equals(text, pdfSheetInfo.Number, StringComparison.Ordinal) || !string.Equals(text2, pdfSheetInfo.Name, StringComparison.Ordinal)))
			{
				if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(text2))
				{
					SetPdfSheets(_pdfSheets);
					SetStatus("Sheet number and sheet name cannot be empty.");
					return;
				}
				_pdfEditPending = true;
				ConfigureButtons();
				SetStatus("Saving sheet number and name to the Revit model…");
				_handler.RequestPdfSheetEdit(id, text, text2);
				RaiseEvent();
			}
		}

		internal void SetPdfLoadError(string message)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetPdfLoadError(message);
				}));
				return;
			}
			_loadingPdfSheets = false;
			if (IsToolSelected("PDF Batch Export"))
			{
				SetStatus("Could not load project sheets: " + (message ?? "Unknown Revit error"));
			}
		}

		private static string ToolDescription(string tool)
		{
			return tool switch
			{
				"Workset Checker" => "Review worksets and inspect the elements assigned to each one.", 
				"Sheet Audit" => "Find duplicate or empty sheets; optionally compare a required sheet list.", 
				"Revision Manager" => "Check revision numbers and dates for blanks, duplicates and invalid dates.", 
				"PDF Batch Export" => "Export sheets to PDF. Edit sheet names and numbers here before exporting.", 
				"NWC Export" => "Export a Navisworks Cache with controlled scope, coordinates, links and model properties.", 
				"Parameter Audit" => "Find blank instance parameter values in the current model.", 
				"Naming Convention Checker" => "Review names of views, families, types, levels and grids for inconsistent spacing.", 
				"Model Health Score" => "Summarize pass/fail results across the active model quality checks.", 
				"Room Data Checker" => "Find rooms missing a number, name or department.", 
				"Door & Window Audit" => "Review door and window marks, types and dimensions.", 
				"Finishes Checker" => "Find rooms with unassigned wall, floor, ceiling or base finishes.", 
				"Level & Grid Audit" => "Find inconsistent level or grid names and levels placed at nearly identical elevations.", 
				"Opening Checker" => "Check placed opening elements for a valid host; Smart Openings remains the creation tool.", 
				"Model Change Log" => "Review captured Revit changes or compare saved model snapshots.", 
				"LOD & Deliverables Checker" => "Track project-stage deliverables in a saved checklist.", 
				"Parameter Mapping" => "Compare two parameter names using a SourceParameter, TargetParameter CSV.", 
				"Excel ↔ Revit Data Checker" => "Compare CSV values with matching Revit elements using Revit Element ID, Parameter and Value columns.", 
				"BIM Task Planner" => "Add and review locally saved BIM tasks and due dates.", 
				_ => "Choose a check and run it against the active Revit project.", 
			};
		}

		private static string HeaderDescription(string tool)
		{
			if (tool == "Smart Links")
			{
				return "Review project links and reload or change supported Revit and CAD links.";
			}
			if (string.Equals(tool, "Model Change Log", StringComparison.Ordinal))
			{
				return "Review Revit session changes or compare saved model snapshots.";
			}
			if (string.Equals(tool, "Parameter Mapping", StringComparison.Ordinal))
			{
				return "Compare Revit parameter names and values with imported CSV data.";
			}
			if (string.Equals(tool, "PDF Batch Export", StringComparison.Ordinal))
			{
				return "Export PDF sheet sets or Navisworks Cache coordination models.";
			}
			return ToolDescription(tool);
		}

		internal void PreloadLinks()
		{
			_linkAction.SelectedIndex = 0;
			if (_stageFilter.Items.Count > 0)
			{
				_stageFilter.SelectedIndex = 0;
			}
			_handler.Request("Smart Links");
			SetStatus("Loading project links…");
			RaiseEvent();
		}

		private List<ReportRow> ReadLinkAction(Form owner)
		{
			if (_linkAction.SelectedIndex <= 0)
			{
				return new List<ReportRow>();
			}
			List<string> ids = GetSelectedRevitElementIds();
			if (ids.Count != 1)
			{
				SetStatus("Select one link row first.");
				return null;
			}
			ReportRow reportRow = _rows.FirstOrDefault((ReportRow row) => row.ElementId == ids[0]);
			if (reportRow == null)
			{
				return null;
			}
			bool isCadLink = reportRow.Category == "CAD link";
			bool isRevitLink = reportRow.Category == "Revit link";
			if (!isCadLink && !isRevitLink)
			{
				SetStatus("This reference type can be reviewed here; manage it in Revit.");
				return null;
			}
			string details = "";
			if (_linkAction.SelectedIndex == 2)
			{
				using OpenFileDialog openFileDialog = new OpenFileDialog
				{
					Filter = isCadLink ? "AutoCAD drawing (*.dwg)|*.dwg" : "Revit project (*.rvt)|*.rvt",
					CheckFileExists = true
				};
				if (openFileDialog.ShowDialog(owner) != DialogResult.OK)
				{
					return null;
				}
				details = openFileDialog.FileName;
			}
			return new List<ReportRow>
			{
				new ReportRow(ids[0], "", "", "", details, reportRow.Stage)
			};
		}

		private void RunSelected()
		{
			_auditLoadTimer?.Stop();
			string tool = _tools.SelectedItem as string;
			if (string.IsNullOrEmpty(tool))
			{
				return;
			}
			TabControl auditTabs = _auditTabs;
			if (auditTabs != null && auditTabs.SelectedIndex == 1 && tool != "Quantity Reports")
			{
				QueueInventory();
			}
			else if (tool == "NWC Export")
			{
				if (_nwcOptionsForm != null && !_nwcOptionsForm.IsDisposed)
				{
					_nwcOptionsForm.Activate();
					return;
				}
				LoadNwcViews();
				Form dialog = NwcExportOptionsDialog();
				_nwcOptionsForm = dialog;
				dialog.FormClosed += (object s, FormClosedEventArgs e) =>
				{
					if (_nwcOptionsForm == dialog)
					{
						_nwcOptionsForm = null;
					}
				};
				dialog.Show(FindForm());
			}
			else if (tool == "PDF Batch Export")
			{
				if (_pdfSheets == null)
				{
					LoadPdfSheets();
					return;
				}
				if (_pdfOptionsForm != null && !_pdfOptionsForm.IsDisposed)
				{
					_pdfOptionsForm.Activate();
					return;
				}
				Form dialog2 = PdfExportOptionsDialog(_pdfSheets, (PdfExportRequest request, Action<string, bool> progress) =>
				{
					if (request == null || request.SheetIds == null || request.SheetIds.Count == 0)
					{
						return;
					}
					PdfRequest = request;
					_pdfExportProgress = progress;
					string text = (request.ExportDwg ? "Exporting selected sheets to PDF and DWG…" : "Exporting selected sheets to PDF…");
					progress?.Invoke(text, arg2: true);
					SetStatus(text);
					ExportWindowState.Begin(_pdfOptionsForm);
					int total = (request.Combine ? 1 : request.SheetIds.Count) + (request.ExportDwg ? request.SheetIds.Count : 0);
					Indicator.StartExport(text, total, request.ExportDwg ? "PDF / DWG" : "PDF", (_pdfOptionsForm != null && !_pdfOptionsForm.IsDisposed) ? _pdfOptionsForm.Handle : IntPtr.Zero);
					try
					{
						_handler.Request(tool);
						RaiseExportEvent();
					}
					catch (Exception ex)
					{
						SetPdfExportFailed("Could not start export: " + ex.Message);
					}
				});
				_pdfOptionsForm = dialog2;
				dialog2.FormClosed += (object s, FormClosedEventArgs e) =>
				{
					if (_pdfOptionsForm == dialog2)
					{
						_pdfOptionsForm = null;
					}
					_pdfExportProgress = null;
				};
				dialog2.Show(FindForm());
			}
			else if (tool == "BIM Task Planner")
			{
				ShowTasks();
			}
			else if (tool == "Smart Links" || tool == "Quantity Reports")
			{
				List<ReportRow> list = ((tool == "Smart Links") ? ReadLinkAction(FindForm()) : new List<ReportRow>
				{
					new ReportRow("", "", "", "", _quantityGrouping.Text)
				});
				if (list != null)
				{
					_handler.Request(tool, list);
					SetStatus("Running " + tool + "…");
					RaiseEvent();
				}
			}
			else if (tool == "Project Standards")
			{
				ReportRow reportRow = ReadProjectStandard(FindForm());
				if (reportRow != null)
				{
					_handler.Request(tool, new List<ReportRow> { reportRow });
					SetStatus("Checking project standards…");
					RaiseEvent();
				}
			}
			else if (tool == "LOD & Deliverables Checker")
			{
				List<string> list2 = ShowChecklist();
				if (list2 == null)
				{
					return;
				}
				if (list2.Count == 0)
				{
					SetStatus("Select at least one deliverable check to run.");
					return;
				}
				List<ReportRow> input = list2.Select((string x) => new ReportRow("", x, "", "Selected delivery check", "", _lodStage)).ToList();
				_handler.Request(tool, input);
				SetStatus("Checking selected delivery requirements…");
				RaiseEvent();
			}
			else
			{
				bool flag = tool == "Parameter Mapping" || tool == "Excel ↔ Revit Data Checker";
				bool flag2 = _inputForTool == tool && _inputRows.Count > 0;
				if (flag && !flag2)
				{
					SetStatus((tool == "Parameter Mapping") ? "Import a CSV with SourceParameter and TargetParameter columns first." : "Import a CSV with ElementId, Parameter and Value columns first.");
					return;
				}
				List<ReportRow> input2 = ((flag2 && (flag || tool == "Sheet Audit")) ? _inputRows.ToList() : new List<ReportRow>());
				_handler.Request(tool, input2);
				SetStatus("Running " + tool + "…");
				RaiseEvent();
			}
		}

		internal void ShowRows(string title, List<ReportRow> rows)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					ShowRows(title, rows);
				}));
			}
			else
			{
				if (!IsToolSelected(title))
				{
					return;
				}
				_rowsForTool = title ?? "";
				_rows = rows ?? new List<ReportRow>();
				bool flag = string.Equals(_rowsForTool, "LOD & Deliverables Checker", StringComparison.Ordinal);
				_grid.Columns["Stage"].Visible = flag;
				_grid.Rows.Clear();
				foreach (ReportRow row in _rows)
				{
					int index = _grid.Rows.Add(row.ElementId, row.Category, row.Element, row.Finding, row.Details, row.Stage);
					_grid.Rows[index].Cells["Details"].ToolTipText = row.Details ?? "";
				}
				ConfigureResultFilter(flag, _rows);
				ApplyStageFilter();
				SizeGridColumnsToContent();
				SetStatus(title + ": " + _rows.Count + " finding(s)." + ((ToolNames.Contains(title) && title != "Model Health Score") ? " Open Edit Project Elements to edit values." : ""));
				ConfigureButtons();
			}
		}

		internal void SetStatus(string text)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetStatus(text);
				}));
				return;
			}
			_status.Text = text;
			FooterLayoutSupport.ApplyStatusStyle(_status);
			if (_auditLoading != null)
			{
				if (!(text == "Loading project elements…") && !text.StartsWith("Checking ", StringComparison.Ordinal) && !text.StartsWith("Running ", StringComparison.Ordinal))
				{
					_auditLoading.Hide();
					return;
				}
				_auditLoading.Text = ((text == "Loading project elements…") ? "Loading project elements…" : "Scanning project…");
				Control control = _auditLoading.Parent;
				_auditLoading.Location = new Point(Math.Max(0, (control.ClientSize.Width - _auditLoading.Width) / 2), Math.Max(0, (control.ClientSize.Height - _auditLoading.Height) / 2));
				_auditLoading.CaptureBackground();
				_auditLoading.BringToFront();
				_auditLoading.Show();
				_auditLoading.Update();
			}
		}

		internal void SetStatusForTool(string tool, string text)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetStatusForTool(tool, text);
				}));
				return;
			}
			if (IsToolSelected(tool))
			{
				SetStatus(text);
			}
			if (string.Equals(tool, "NWC Export", StringComparison.Ordinal))
			{
				ExportWindowState.Finish(_nwcOptionsForm);
				if (_nwcReadiness != null && !_nwcReadiness.IsDisposed)
				{
					_nwcReadiness.Text = text;
				}
				if (_nwcExportButton != null && !_nwcExportButton.IsDisposed)
				{
					_nwcExportButton.Enabled = true;
				}
			}
		}

		internal void SetNwcExportSucceeded(string text)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetNwcExportSucceeded(text);
				}));
				return;
			}
			ExportWindowState.Finish(_nwcOptionsForm);
			if (IsToolSelected("NWC Export"))
			{
				_status.Text = text;
			}
			if (_nwcReadiness != null && !_nwcReadiness.IsDisposed)
			{
				_nwcReadiness.Text = text;
				_nwcReadiness.ForeColor = Color.FromArgb(39, 125, 72);
			}
			if (_nwcExportButton != null && !_nwcExportButton.IsDisposed)
			{
				_nwcExportButton.Enabled = true;
			}
		}

		internal void SetPdfExportSucceeded(string text)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetPdfExportSucceeded(text);
				}));
				return;
			}
			if (IsToolSelected("PDF Batch Export"))
			{
				_status.Text = text;
				FooterLayoutSupport.ApplyStatusStyle(_status);
			}
			Indicator.Stop();
			ExportWindowState.Finish(_pdfOptionsForm);
			_pdfExportProgress?.Invoke(text, arg2: false);
			PdfExportRequest request = PdfRequest;
			if (request == null || !Directory.Exists(request.ResultFolder))
			{
				return;
			}
			if (request.OpenOutputFolder)
			{
				try
				{
					Process.Start(new ProcessStartInfo
					{
						FileName = request.ResultFolder,
						UseShellExecute = true
					});
					return;
				}
				catch (Exception ex)
				{
					SetStatus("Export completed. Could not open the folder: " + ex.Message);
					return;
				}
			}
			BeginInvoke((Action)(() =>
			{
				ExportCompletion.Show(_pdfOptionsForm ?? FindForm(), text, request.ResultFolder, request.OutputFiles);
			}));
		}

		internal void SetPdfExportFailed(string text)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetPdfExportFailed(text);
				}));
				return;
			}
			if (IsToolSelected("PDF Batch Export"))
			{
				SetStatus(text);
			}
			Indicator.Stop();
			ExportWindowState.Finish(_pdfOptionsForm);
			_pdfExportProgress?.Invoke(text, arg2: false);
		}

		private void ExportCsv()
		{
			if (_rows.Count == 0)
			{
				SetStatus("There are no results to export.");
				return;
			}
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Filter = "CSV files (*.csv)|*.csv",
				FileName = "BIMlify_QAQC.csv"
			};
			if (saveFileDialog.ShowDialog(this) == DialogResult.OK)
			{
				List<string> list = new List<string> { "ElementId,Category,Element,Finding,Details,Stage" };
				list.AddRange(_rows.Select((ReportRow r) => string.Join(",", new string[6] { r.ElementId, r.Category, r.Element, r.Finding, r.Details, r.Stage }.Select(Csv))));
				File.WriteAllLines(saveFileDialog.FileName, list, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
				SetStatus("Report exported.");
				ExportCompletion.Show(FindForm(), "Report exported to " + saveFileDialog.FileName, Path.GetDirectoryName(saveFileDialog.FileName), new List<string> { saveFileDialog.FileName });
			}
		}

		private void ImportCsv()
		{
			string text = (_tools.SelectedItem as string) ?? "";
			using OpenFileDialog openFileDialog = new OpenFileDialog
			{
				Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*"
			};
			if (openFileDialog.ShowDialog(this) != DialogResult.OK)
			{
				return;
			}
			_inputRows.Clear();
			_inputForTool = "";
			try
			{
				string[] array = File.ReadAllLines(openFileDialog.FileName);
				if (array.Length == 0)
				{
					throw new InvalidDataException("The CSV file is empty.");
				}
				string[] headers = (from x in ParseCsv(array[0])
					select (x ?? "").Trim()).ToArray();
				int num = -1;
				int num2 = -1;
				int num3 = -1;
				int num4 = -1;
				int num5 = -1;
				int index = -1;
				if (text == "Parameter Mapping")
				{
					num4 = column("SourceParameter");
					num5 = column("TargetParameter");
					if (num4 < 0 || num5 < 0)
					{
						throw new InvalidDataException("Parameter Mapping requires SourceParameter and TargetParameter columns.");
					}
				}
				else if (text == "Sheet Audit")
				{
					num = column("SheetNumber");
					index = column("SheetName");
					if (num < 0)
					{
						throw new InvalidDataException("Sheet Audit reference requires a SheetNumber column.");
					}
				}
				else
				{
					num = column("ElementId");
					num2 = column("Parameter");
					num3 = column("Value");
					if (num < 0 || num2 < 0 || num3 < 0)
					{
						throw new InvalidDataException("This check requires ElementId, Parameter and Value columns.");
					}
				}
				_inputRows.Clear();
				foreach (string item in array.Skip(1))
				{
					string[] cells;
					if (!string.IsNullOrWhiteSpace(item))
					{
						cells = ParseCsv(item);
						if (text == "Parameter Mapping")
						{
							_inputRows.Add(new ReportRow(cell(num4), cell(num5), "", "Parameter mapping", cell(num4) + " → " + cell(num5)));
						}
						else if (text == "Sheet Audit")
						{
							_inputRows.Add(new ReportRow(cell(num), cell(index), "", "Expected sheet", "Required in this project"));
						}
						else
						{
							_inputRows.Add(new ReportRow(cell(num), cell(num2), cell(num3), "Reference value", "Imported from " + Path.GetFileName(openFileDialog.FileName)));
						}
					}
					string cell(int num6)
					{
						return (num6 >= 0 && num6 < cells.Length) ? cells[num6].Trim() : "";
					}
				}
				_inputForTool = text;
				_rows = _inputRows.ToList();
				_grid.Rows.Clear();
				_grid.Columns["Stage"].Visible = false;
				foreach (ReportRow row in _rows)
				{
					_grid.Rows.Add(row.ElementId, row.Category, row.Element, row.Finding, row.Details, row.Stage);
				}
				ConfigureResultFilter(isLod: false, _rows);
				SizeGridColumnsToContent();
				SetStatus("Imported " + _inputRows.Count + " reference row(s) for " + text + ". Select Run Check to compare.");
				ConfigureButtons();
				int column(string name)
				{
					return Array.FindIndex(headers, (string h) => string.Equals(h, name, StringComparison.OrdinalIgnoreCase));
				}
			}
			catch (Exception ex)
			{
				SetStatus("CSV import failed: " + ex.Message);
			}
		}

		private void AddLogImageButtons(TabPage page, Control content)
		{
			var actions = new TableLayoutPanel
			{
				Dock = DockStyle.Bottom,
				AutoSize = true,
				AutoSizeMode = AutoSizeMode.GrowAndShrink,
				ColumnCount = 3,
				RowCount = 1,
				RightToLeft = RightToLeft.No,
				Margin = Padding.Empty,
				Padding = new Padding(content.Padding.Left, Math.Max(0, page.Padding.Bottom - content.Padding.Bottom), 0, 0)
			};
			actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			actions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
			actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
			var save = MakeButton("Save Snapshot", 132, primary: true);
			var open = MakeButton("Open Snapshot", 132, primary: true);
			save.Click += (sender, args) =>
			{
				if (content.Width <= 0 || content.Height <= 0)
				{
					SetStatus("Open Smart Log before capturing it.");
					return;
				}
				try
				{
					using var bitmap = new Bitmap(content.Width, content.Height);
					using var stream = new MemoryStream();
					content.DrawToBitmap(bitmap, content.ClientRectangle);
					bitmap.Save(stream, ImageFormat.Png);
					_handler.Request("Save Smart Log Image", new List<ReportRow>
					{
						new ReportRow("", "", "", "", Convert.ToBase64String(stream.ToArray()))
					});
					RaiseEvent();
				}
				catch (Exception ex)
				{
					SetStatus("Could not capture Smart Log: " + ex.Message);
				}
			};
			open.Click += (sender, args) =>
			{
				_handler.Request("Open Smart Log Image");
				RaiseEvent();
			};
			save.Margin = new Padding(0, 0, 8, 0);
			open.Margin = Padding.Empty;
			actions.Controls.Add(save, 0, 0);
			actions.Controls.Add(open, 1, 0);
			content.Margin = Padding.Empty;
			page.Controls.Add(actions);
			page.Controls.SetChildIndex(content, 0);
		}

		internal void OpenLogImage(string encodedImage)
		{
			if (string.IsNullOrEmpty(encodedImage))
			{
				SetStatus("No image snapshot is saved in this project.");
				return;
			}
			using var stream = new MemoryStream(Convert.FromBase64String(encodedImage));
			using var image = Image.FromStream(stream);
			using var dialog = DashboardEnhancements.CreateSettingsStyleDialog();
			dialog.Text = "BIMlify — Smart Log Snapshot";
			dialog.ClientSize = new Size(900, 600);
			dialog.StartPosition = FormStartPosition.CenterParent;
			using var picture = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = image };
			dialog.Controls.Add(picture);
			dialog.ShowDialog(FindForm());
		}

		private void SaveSnapshot()
		{
			string text = _tools.SelectedItem as string;
			if (text != "Model Change Log")
			{
				SetStatus("Select Model Change Log before saving a snapshot.");
				return;
			}
			_handler.Request("Save Local Model Snapshot");
			SetStatus("Saving snapshot in your local BIMlify cache…");
			RaiseEvent();
		}

		private void AddTask()
		{
			if (!IsToolSelected("BIM Task Planner") || string.IsNullOrWhiteSpace(_taskProjectKey))
			{
				SetStatus("Open a Revit project to save tasks for that project.");
				return;
			}
			using Form form = TaskPrompt();
			if (form.ShowDialog(this) == DialogResult.OK)
			{
				string[] array = ((form.Tag as string) ?? "").Split('\t');
				string path = TaskFilePath();
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				if (!File.Exists(path))
				{
					File.WriteAllText(path, "Created,DueDate,Task" + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
				}
				File.AppendAllText(path, Csv(DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) + "," + Csv((array.Length != 0) ? array[0] : "") + "," + Csv((array.Length > 1) ? array[1] : "") + Environment.NewLine, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
				ShowTasks();
				SetStatus("Task saved for " + _taskProjectName + ".");
			}
		}

		private string TaskFilePath()
		{
			if (string.IsNullOrWhiteSpace(_taskProjectKey))
			{
				return "";
			}
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Tasks", _taskProjectKey + ".csv");
		}

		internal void SetTaskProjectContext(string identity, string projectName)
		{
			if (IsDisposed)
			{
				return;
			}
			if (InvokeRequired)
			{
				BeginInvoke((Action)(() =>
				{
					SetTaskProjectContext(identity, projectName);
				}));
				return;
			}
			if (string.IsNullOrWhiteSpace(identity))
			{
				_taskProjectKey = "";
				_taskProjectName = "";
				ShowTasks();
				ConfigureButtons();
				return;
			}
			if (string.IsNullOrWhiteSpace(projectName))
			{
				projectName = "Current Revit project";
			}
			string text;
			using (SHA256 sHA = SHA256.Create())
			{
				text = BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-", "").Substring(0, 20);
			}
			bool flag = !string.Equals(_taskProjectKey, text, StringComparison.OrdinalIgnoreCase);
			_taskProjectKey = text;
			_taskProjectName = projectName.Trim();
			if (flag || IsToolSelected("BIM Task Planner"))
			{
				ShowTasks();
			}
			ConfigureButtons();
		}

		private void DeleteSelectedTasks()
		{
			if (!IsToolSelected("BIM Task Planner"))
			{
				return;
			}
			List<int> list = (from index in (from DataGridViewRow row in _grid.SelectedRows
					where row != null && !row.IsNewRow && row.Tag is int
					select (int)row.Tag).Distinct()
				orderby index
				select index).ToList();
			if (list.Count == 0)
			{
				SetStatus("Select one or more tasks to delete.");
				return;
			}
			DialogResult dialogResult = MessageBox.Show(this, "Delete the selected task(s) from your local task list?", "Delete BIM Tasks", MessageBoxButtons.YesNo, MessageBoxIcon.Exclamation);
			if (dialogResult != DialogResult.Yes)
			{
				return;
			}
			string text = TaskFilePath();
			if (string.IsNullOrWhiteSpace(text) || !File.Exists(text))
			{
				SetStatus("The project task file is unavailable.");
				return;
			}
			try
			{
				string[] source = File.ReadAllLines(text);
				HashSet<int> selectedLines = new HashSet<int>(list);
				List<string> contents = source.Where((string line, int index) => !selectedLines.Contains(index)).ToList();
				File.WriteAllLines(text, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
				ShowTasks();
				SetStatus("Deleted " + list.Count + " task(s).");
			}
			catch (Exception ex)
			{
				SetStatus("Could not delete the selected task(s): " + ex.Message);
			}
		}

		private void ShowTasks()
		{
			string text = TaskFilePath();
			_rowsForTool = "BIM Task Planner";
			_grid.Columns["Stage"].Visible = false;
			_rows = new List<ReportRow>();
			_grid.Rows.Clear();
			if (string.IsNullOrWhiteSpace(text))
			{
				ConfigureResultFilter(isLod: false, _rows);
				SizeGridColumnsToContent();
				SetStatus("Open a Revit project to view its task list.");
				ConfigureButtons();
				return;
			}
			if (File.Exists(text))
			{
				string[] array = File.ReadAllLines(text);
				for (int i = 1; i < array.Length; i++)
				{
					string[] array2 = ParseCsv(array[i]);
					if (array2.Length >= 3)
					{
						ReportRow reportRow = new ReportRow("", "Task", array2[2], "Due " + array2[1], "Created " + array2[0]);
						_rows.Add(reportRow);
						int index = _grid.Rows.Add(reportRow.ElementId, reportRow.Category, reportRow.Element, reportRow.Finding, reportRow.Details, reportRow.Stage);
						_grid.Rows[index].Tag = i;
					}
				}
			}
			ConfigureResultFilter(isLod: false, _rows);
			SizeGridColumnsToContent();
			SetStatus(_rows.Count.ToString(CultureInfo.InvariantCulture) + " task(s) for " + _taskProjectName + ".");
			ConfigureButtons();
		}

		private Form PdfExportOptionsDialog(List<PdfSheetInfo> sheets, Action<PdfExportRequest, Action<string, bool>> requestExport)
		{
			List<PdfSheetInfo> availableSheets = sheets ?? new List<PdfSheetInfo>();
			string projectName = availableSheets.Select((PdfSheetInfo x) => x.ProjectName).FirstOrDefault((string x) => !string.IsNullOrWhiteSpace(x)) ?? "Project";
			Form form = DashboardEnhancements.CreateSettingsStyleDialog();
			form.Text = "PDF/DWG Batch Export";
			form.Size = new Size(1080, 720);
			form.MinimumSize = new Size(980, 720);
			form.StartPosition = FormStartPosition.CenterScreen;
			form.ShowInTaskbar = false;
			form.AutoScaleMode = AutoScaleMode.None;
			form.Font = new Font("Segoe UI", 8f, FontStyle.Regular);
			Color backColor = Color.FromArgb(238, 241, 245);
			Color foreColor = Color.FromArgb(55, 67, 79);
			Color foreColor2 = Color.FromArgb(105, 117, 129);
			Panel page = new Panel
			{
				Dock = DockStyle.Fill,
				Size = new Size(1080, 626),
				BackColor = backColor,
				Padding = new Padding(16, 10, 16, 8)
			};
			Label description = new Label
			{
				Text = "Choose sheets, set a consistent file name, and review print options before export.",
				Left = 4,
				Top = 42,
				Width = 800,
				Height = 18,
				Font = new Font("Segoe UI", 8f),
				ForeColor = foreColor2,
				AutoEllipsis = true
			};
			Label outputSection = new Label
			{
				Text = "OUTPUT NAMING",
				Left = 4,
				Top = 18,
				Width = 260,
				Height = 18,
				Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
				ForeColor = foreColor
			};
			Label folderLabel = new Label
			{
				Text = "Output folder",
				Left = 4,
				Top = 66,
				Width = 120,
				Height = 18,
				ForeColor = foreColor2
			};
			TextBox folder = new TextBox
			{
				Left = 4,
				Top = 86,
				Width = 430,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right),
				Text = Environment.GetFolderPath(Environment.SpecialFolder.Personal),
				Font = new Font("Segoe UI", 8f)
			};
			EnableTextClipboard(folder);
			Button browse = DashboardEnhancements.CreateSettingsStyleButton("Browse…", DialogResult.None);
			browse.SetBounds(442, 85, 92, 26);
			browse.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			Label nameLabel = new Label
			{
				Text = "File name template: {Project}, {Date}, {SheetNumber}, {SheetName}",
				Left = 4,
				Top = 116,
				Width = 600,
				Height = 18,
				ForeColor = foreColor2
			};
			TextBox template = new TextBox
			{
				Left = 4,
				Top = 136,
				Width = 530,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right),
				Text = projectName,
				Font = new Font("Segoe UI", 8f)
			};
			EnableTextClipboard(template);
			Label preview = new Label
			{
				Left = 4,
				Top = 158,
				Width = 760,
				Height = 16,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right),
				AutoEllipsis = true,
				Font = new Font("Segoe UI", 7.8f),
				ForeColor = Color.FromArgb(105, 117, 129),
				Text = "File name preview"
			};
			Label sheetsLabel = new Label
			{
				Text = "SHEETS TO EXPORT (" + availableSheets.Count.ToString(CultureInfo.InvariantCulture) + ")",
				Left = 4,
				Top = 181,
				Width = 320,
				Height = 18,
				Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
				ForeColor = foreColor
			};
			Label sheetHint = new Label
			{
				Text = "Edit sheet names and numbers in the previous Export screen.",
				Height = 18,
				Font = new Font("Segoe UI", 7.8f),
				ForeColor = foreColor2,
				AutoEllipsis = true
			};
			GoldCheckBox openOutputFolder = new GoldCheckBox
			{
				Text = "Open output folder when finished",
				Width = 260,
				Height = 22,
				Font = new Font("Segoe UI", 8f),
				ForeColor = foreColor,
				BackColor = backColor
			};
			CheckedListBox list = new CheckedListBox
			{
				Left = 4,
				Top = 202,
				Width = 570,
				Height = 168,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right),
				CheckOnClick = true,
				IntegralHeight = false,
				ScrollAlwaysVisible = true,
				HorizontalScrollbar = false,
				BackColor = Color.White,
				Font = new Font("Segoe UI", 8f, FontStyle.Regular),
				ItemHeight = 20
			};
			foreach (PdfSheetInfo item in availableSheets)
			{
				list.Items.Add(item, isChecked: true);
			}
			Button selectAll = DashboardEnhancements.CreateSettingsStyleButton("Select all", DialogResult.None);
			selectAll.SetBounds(4, 376, 96, 28);
			Button clear = DashboardEnhancements.CreateSettingsStyleButton("Clear Selection", DialogResult.None);
			clear.SetBounds(108, 376, 108, 28);
			clear.BackColor = Color.White;
			GoldCheckBox combine = new GoldCheckBox
			{
				Text = "Combine selected sheets into one PDF",
				Left = 4,
				Top = 411,
				Width = 270,
				Height = 22,
				Checked = true,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			GoldCheckBox exportDwg = new GoldCheckBox
			{
				Text = "Export DWG with PDF",
				Left = 290,
				Top = 411,
				Width = 174,
				Height = 22,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			Label dwgVersionLabel = new Label
			{
				Text = "DWG Version",
				Width = 86,
				Height = 22,
				ForeColor = foreColor,
				Font = new Font("Segoe UI", 8f),
				TextAlign = ContentAlignment.MiddleLeft
			};
			ComboBox dwgVersion = new ComboBox
			{
				Width = 140,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8f),
				Enabled = exportDwg.Checked
			};
			dwgVersion.Items.AddRange(new object[4] { "AutoCAD 2007", "AutoCAD 2010", "AutoCAD 2013", "AutoCAD 2018" });
			dwgVersion.SelectedIndex = 0;
			ACADVersion[] array = new ACADVersion[4] { (ACADVersion)3, (ACADVersion)16, (ACADVersion)22, (ACADVersion)28 };
			ACADVersion[] dwgVersions = array;
			ToolTip dwgCompatibility = new ToolTip
			{
				AutoPopDelay = 15000,
				InitialDelay = 300,
				ReshowDelay = 100
			};
			string[] dwgCompatibilityText = new string[4] { "DWG 2007 — opens in AutoCAD 2007 and later. Broadest compatibility available in Revit 2024.", "DWG 2010 — opens in AutoCAD 2010 and later, including versions 2011 and 2012.", "DWG 2013 — opens in AutoCAD 2013 and later, including versions 2014–2017.", "DWG 2018 — opens in AutoCAD 2018 and later, including AutoCAD 2024. No separate 2024 DWG format is needed." };
			Action explainDwgVersion = () =>
			{
				if (dwgVersion.SelectedIndex >= 0)
				{
					dwgCompatibility.SetToolTip(dwgVersion, dwgCompatibilityText[dwgVersion.SelectedIndex]);
					dwgCompatibility.SetToolTip(dwgVersionLabel, dwgCompatibilityText[dwgVersion.SelectedIndex]);
				}
			};
			dwgVersion.SelectedIndexChanged += (object sender, EventArgs args) =>
			{
				explainDwgVersion();
			};
			explainDwgVersion();
			form.Disposed += (object sender, EventArgs args) =>
			{
				dwgCompatibility.Dispose();
			};
			exportDwg.CheckedChanged += (object sender, EventArgs args) =>
			{
				dwgVersion.Enabled = exportDwg.Checked;
				dwgVersionLabel.Enabled = exportDwg.Checked;
			};
			Label printLabel = new Label
			{
				Text = "PRINT SETTINGS",
				Left = 4,
				Top = 410,
				Width = 200,
				Height = 18,
				Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
				ForeColor = foreColor
			};
			Label paperLabel = new Label
			{
				Text = "Paper size",
				Left = 4,
				Top = 433,
				Width = 150,
				Height = 18
			};
			ComboBox paper = new ComboBox
			{
				Left = 4,
				Top = 452,
				Width = 170,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8f)
			};
			paper.Items.AddRange(new object[10] { "Default (sheet size)", "ISO_A0", "ISO_A1", "ISO_A2", "ISO_A3", "ISO_A4", "ARCH_D", "ARCH_E", "ANSI_D", "ANSI_E" });
			paper.SelectedIndex = 0;
			Label orientationLabel = new Label
			{
				Text = "Orientation",
				Left = 192,
				Top = 433,
				Width = 150,
				Height = 18
			};
			ComboBox orientation = new ComboBox
			{
				Left = 192,
				Top = 452,
				Width = 150,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8f)
			};
			orientation.Items.AddRange(new object[3] { "Auto", "Portrait", "Landscape" });
			orientation.SelectedIndex = 0;
			Label colorLabel = new Label
			{
				Text = "Color depth",
				Left = 360,
				Top = 433,
				Width = 150,
				Height = 18
			};
			ComboBox color = new ComboBox
			{
				Left = 360,
				Top = 452,
				Width = 150,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8f)
			};
			color.Items.AddRange(new object[3] { "Color", "GrayScale", "BlackLine" });
			color.SelectedIndex = 0;
			Label placementLabel = new Label
			{
				Text = "Paper placement",
				Left = 4,
				Top = 486,
				Width = 150,
				Height = 18
			};
			ComboBox placement = new ComboBox
			{
				Left = 4,
				Top = 505,
				Width = 170,
				DropDownStyle = ComboBoxStyle.DropDownList,
				Font = new Font("Segoe UI", 8f)
			};
			placement.Items.AddRange(new object[2] { "Center", "LowerLeft" });
			placement.SelectedIndex = 0;
			GoldCheckBox hideCrop = new GoldCheckBox
			{
				Text = "Hide crop boundaries",
				Left = 192,
				Top = 507,
				Width = 170,
				Height = 22,
				Checked = true,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			GoldCheckBox raster = new GoldCheckBox
			{
				Text = "Use raster processing",
				Left = 360,
				Top = 507,
				Width = 180,
				Height = 22,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			GoldCheckBox hideScopes = new GoldCheckBox
			{
				Text = "Hide scope boxes",
				Left = 4,
				Top = 537,
				Width = 150,
				Height = 22,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			GoldCheckBox hidePlanes = new GoldCheckBox
			{
				Text = "Hide reference planes",
				Left = 170,
				Top = 537,
				Width = 180,
				Height = 22,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			GoldCheckBox hideTags = new GoldCheckBox
			{
				Text = "Hide unreferenced view tags",
				Left = 360,
				Top = 537,
				Width = 215,
				Height = 22,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			GoldCheckBox thinHalftone = new GoldCheckBox
			{
				Text = "Replace halftone with thin lines",
				Left = 4,
				Top = 564,
				Width = 220,
				Height = 22,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			GoldCheckBox maskLines = new GoldCheckBox
			{
				Text = "Mask coincident lines",
				Left = 240,
				Top = 564,
				Width = 190,
				Height = 22,
				ForeColor = foreColor,
				BackColor = backColor,
				Font = new Font("Segoe UI", 8f)
			};
			Panel footer = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 58,
				BackColor = Color.FromArgb(216, 221, 227),
				Padding = new Padding(12, 0, 16, 0)
			};
			FlowLayoutPanel buttons = new FlowLayoutPanel
			{
				Dock = DockStyle.Right,
				Width = 220,
				FlowDirection = FlowDirection.RightToLeft,
				WrapContents = false,
				BackColor = Color.FromArgb(216, 221, 227),
				Padding = new Padding(0, 14, 0, 0)
			};
			Label selectionSummary = new Label
			{
				Left = 14,
				Top = 18,
				Width = 600,
				Height = 20,
				Anchor = (AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right),
				Font = new Font("Segoe UI", 8f),
				ForeColor = foreColor2,
				TextAlign = ContentAlignment.MiddleLeft,
				AutoEllipsis = true
			};
			Button button = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.Cancel);
			button.Size = new Size(90, 30);
			button.Margin = Padding.Empty;
			Button export = DashboardEnhancements.CreateSettingsStyleButton("Export", DialogResult.None);
			export.Size = new Size(90, 30);
			export.Margin = new Padding(0, 0, 8, 0);
			export.BackColor = Color.FromArgb(247, 220, 137);
			Action updateSelectionSummary = () =>
			{
				int count = list.CheckedItems.Count;
				sheetsLabel.Text = "SHEETS TO EXPORT (" + availableSheets.Count.ToString(CultureInfo.InvariantCulture) + ")";
				selectionSummary.Text = count.ToString(CultureInfo.InvariantCulture) + " sheet(s) selected  ·  " + (combine.Checked ? "One combined PDF" : "Separate PDFs");
				PdfSheetInfo pdfSheetInfo = list.CheckedItems.Cast<PdfSheetInfo>().FirstOrDefault();
				if (pdfSheetInfo == null)
				{
					preview.Text = "Preview: select at least one sheet.";
				}
				else
				{
					string number = (combine.Checked ? "Sheets" : pdfSheetInfo.Number);
					string name = (combine.Checked ? "" : pdfSheetInfo.Name);
					string fileName = ExpandPdfName(template.Text, projectName, DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), number, name);
					if (!combine.Checked && list.CheckedItems.Cast<PdfSheetInfo>().Count((PdfSheetInfo sheet) => string.Equals(ExpandPdfName(template.Text, projectName, DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture), sheet.Number, sheet.Name), fileName, StringComparison.OrdinalIgnoreCase)) > 1)
					{
						fileName = SafeFileName(fileName + "-" + pdfSheetInfo.Number);
					}
					preview.Text = "Preview: " + fileName + ".pdf" + (combine.Checked ? "" : ("  (example: " + pdfSheetInfo.Number + ")"));
				}
			};
			template.TextChanged += (object s, EventArgs e) =>
			{
				updateSelectionSummary();
			};
			combine.CheckedChanged += (object s, EventArgs e) =>
			{
				updateSelectionSummary();
			};
			list.ItemCheck += (object s, ItemCheckEventArgs e) =>
			{
				try
				{
					form.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
					{
						updateSelectionSummary();
					}));
				}
				catch
				{
					updateSelectionSummary();
				}
			};
			browse.Click += (object s, EventArgs e) =>
			{
				using FolderBrowserDialog folderBrowserDialog = new FolderBrowserDialog
				{
					SelectedPath = folder.Text,
					Description = "Choose the location for a new export folder containing PDF and DWG subfolders"
				};
				if (folderBrowserDialog.ShowDialog(form) == DialogResult.OK)
				{
					folder.Text = folderBrowserDialog.SelectedPath;
				}
			};
			selectAll.Click += (object s, EventArgs e) =>
			{
				for (int i = 0; i < list.Items.Count; i++)
				{
					list.SetItemChecked(i, value: true);
				}
			};
			clear.Click += (object s, EventArgs e) =>
			{
				for (int i = 0; i < list.Items.Count; i++)
				{
					list.SetItemChecked(i, value: false);
				}
			};
			Button presetButton = DashboardEnhancements.CreateSharedStyleButton("Save Preset…", primary: true);
			page.Controls.Add(presetButton);
			string text = availableSheets.FirstOrDefault()?.ProjectIdentity;
			presetButton.Enabled = !string.IsNullOrWhiteSpace(text);
			ComboBox[] choices;
			CheckBox[] flags;
			using (SHA256 sHA = SHA256.Create())
			{
				string defaultPresetPath = (presetButton.Enabled ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Export Presets", BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "") + ".xml") : null);
				string activePresetPath = defaultPresetPath;
				choices = new ComboBox[4] { paper, orientation, color, placement };
				flags = new CheckBox[9] { combine, exportDwg, hideCrop, raster, hideScopes, hidePlanes, hideTags, thinHalftone, maskLines };
				presetButton.Click += (object sender, EventArgs args) =>
				{
					try
					{
						string text2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Export Presets");
						Directory.CreateDirectory(text2);
						using (SaveFileDialog saveFileDialog = new SaveFileDialog
						{
							Title = "Save BIMlify export preset",
							InitialDirectory = (Directory.Exists(Path.GetDirectoryName(activePresetPath)) ? Path.GetDirectoryName(activePresetPath) : text2),
							FileName = Path.GetFileName(activePresetPath),
							Filter = "BIMlify export preset (*.xml)|*.xml|All files (*.*)|*.*",
							DefaultExt = "xml",
							AddExtension = true,
							OverwritePrompt = true
						})
						{
							if (saveFileDialog.ShowDialog(form) != DialogResult.OK)
							{
								return;
							}
							activePresetPath = saveFileDialog.FileName;
						}
						XmlSerializer xmlSerializer = new XmlSerializer(typeof(string[]));
						string[] o = new string[2] { folder.Text, template.Text }.Concat(choices.Select((ComboBox choice) => Convert.ToString(choice.SelectedItem))).Concat(flags.Select((CheckBox flag) => flag.Checked ? "1" : "0")).Concat(new string[2]
						{
							"DWG_VERSION=" + Convert.ToString(dwgVersion.SelectedItem),
							"OPEN_FOLDER=" + (openOutputFolder.Checked ? "1" : "0")
						})
							.Concat(from PdfSheetInfo sheet in list.CheckedItems
								select sheet.UniqueId)
							.ToArray();
						Directory.CreateDirectory(Path.GetDirectoryName(activePresetPath));
						using (FileStream stream = File.Create(activePresetPath))
						{
							xmlSerializer.Serialize(stream, o);
						}
						selectionSummary.Text = "Export preset saved: " + Path.GetFileName(activePresetPath);
					}
					catch (Exception ex)
					{
						selectionSummary.Text = ex.Message;
					}
				};
				Button loadPresetButton = DashboardEnhancements.CreateSharedStyleButton("Load Preset…", primary: true);
				loadPresetButton.Enabled = defaultPresetPath != null;
				loadPresetButton.Click += (object sender, EventArgs args) =>
				{
					string text2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Export Presets");
					using OpenFileDialog openFileDialog = new OpenFileDialog
					{
						Title = "Load BIMlify export preset",
						InitialDirectory = (Directory.Exists(Path.GetDirectoryName(activePresetPath)) ? Path.GetDirectoryName(activePresetPath) : text2),
						FileName = (File.Exists(activePresetPath) ? Path.GetFileName(activePresetPath) : string.Empty),
						Filter = "BIMlify export preset (*.xml)|*.xml|All files (*.*)|*.*",
						CheckFileExists = true
					};
					if (openFileDialog.ShowDialog(form) == DialogResult.OK)
					{
						activePresetPath = openFileDialog.FileName;
						LoadPreset(activePresetPath);
					}
				};
				page.Controls.Add(loadPresetButton);
				form.Shown += (object sender, EventArgs args) =>
				{
					if (defaultPresetPath != null && File.Exists(defaultPresetPath))
					{
						LoadPreset(defaultPresetPath);
					}
				};
				EventHandler value = (object s, EventArgs e) =>
				{
					//IL_009e: Unknown result type (might be due to invalid IL or missing references)
					List<PdfSheetInfo> list2 = list.CheckedItems.Cast<PdfSheetInfo>().ToList();
					if (list2.Count == 0 || !Directory.Exists(folder.Text))
					{
						DashboardEnhancements.ShowSettingsStyleMessage(form, "PDF Batch Export", (list2.Count == 0) ? "Select at least one sheet." : "Choose an existing output folder.");
					}
					else
					{
						PdfExportRequest arg = new PdfExportRequest
						{
							OpenOutputFolder = openOutputFolder.Checked,
							ExportDwg = exportDwg.Checked,
							DwgVersion = dwgVersions[dwgVersion.SelectedIndex],
							Folder = folder.Text,
							Template = template.Text,
							Combine = combine.Checked,
							SheetIds = list2.Select((PdfSheetInfo x) => x.Id).ToList(),
							PaperFormat = ((paper.SelectedIndex == 0) ? "Default" : Convert.ToString(paper.SelectedItem)),
							Orientation = Convert.ToString(orientation.SelectedItem),
							ColorDepth = Convert.ToString(color.SelectedItem),
							PaperPlacement = Convert.ToString(placement.SelectedItem),
							HideCropBoundaries = hideCrop.Checked,
							AlwaysUseRaster = raster.Checked,
							HideScopeBoxes = hideScopes.Checked,
							HideReferencePlane = hidePlanes.Checked,
							HideUnreferencedViewTags = hideTags.Checked,
							ReplaceHalftoneWithThinLines = thinHalftone.Checked,
							MaskCoincidentLines = maskLines.Checked
						};
						requestExport?.Invoke(arg, (string message, bool busy) =>
						{
							if (!form.IsDisposed)
							{
								selectionSummary.Text = message;
								export.Enabled = !busy;
								export.Text = (busy ? "Exporting…" : "Export");
								form.UseWaitCursor = busy;
							}
						});
					}
				};
				export.Click += value;
				buttons.Controls.Add(button);
				buttons.Controls.Add(export);
				footer.Controls.Add(selectionSummary);
				footer.Controls.Add(buttons);
				selectionSummary.Top = (footer.Height - selectionSummary.Height) / 2;
				page.Controls.Add(sheetHint);
				page.Controls.Add(openOutputFolder);
				page.Controls.Add(dwgVersion);
				page.Controls.Add(dwgVersionLabel);
				page.Controls.Add(maskLines);
				page.Controls.Add(thinHalftone);
				page.Controls.Add(hideTags);
				page.Controls.Add(hidePlanes);
				page.Controls.Add(hideScopes);
				page.Controls.Add(raster);
				page.Controls.Add(hideCrop);
				page.Controls.Add(placement);
				page.Controls.Add(placementLabel);
				page.Controls.Add(color);
				page.Controls.Add(colorLabel);
				page.Controls.Add(orientation);
				page.Controls.Add(orientationLabel);
				page.Controls.Add(paper);
				page.Controls.Add(paperLabel);
				page.Controls.Add(printLabel);
				page.Controls.Add(exportDwg);
				page.Controls.Add(combine);
				page.Controls.Add(clear);
				page.Controls.Add(selectAll);
				page.Controls.Add(list);
				page.Controls.Add(sheetsLabel);
				page.Controls.Add(preview);
				page.Controls.Add(template);
				page.Controls.Add(nameLabel);
				page.Controls.Add(browse);
				page.Controls.Add(folder);
				page.Controls.Add(folderLabel);
				page.Controls.Add(outputSection);
				page.Controls.Add(description);
				Action layoutPdfControls = () =>
				{
					int num = page.ClientSize.Width;
					int num2 = 18;
					int num3 = 18;
					int num4 = page.ClientSize.Height;
					int num5 = 234;
					int num6 = Math.Max(424, num4 - 202);
					int num7 = num6 - 70;
					int top = num7 + 34;
					int num8 = num6 + 24;
					int num9 = num6 + 44;
					int top2 = num6 + 80;
					int num10 = num6 + 100;
					int num11 = num6 + 129;
					int num12 = num6 + 158;
					outputSection.Left = num2;
					outputSection.Top = 16;
					description.Left = num2;
					description.Top = 40;
					description.Width = Math.Max(260, Math.Min(700, num - num3 - num2 - 150));
					Label label = folderLabel;
					int left = (nameLabel.Left = num2);
					label.Left = left;
					folder.Left = num2;
					folderLabel.Top = 72;
					folder.Top = 94;
					browse.Top = 93;
					nameLabel.Top = 130;
					template.Top = 152;
					preview.Top = 180;
					sheetsLabel.Left = num2;
					sheetsLabel.Top = 210;
					list.Top = num5;
					list.Height = Math.Max(100, num7 - num5 - 8);
					selectAll.Left = num2;
					selectAll.Top = num7;
					clear.Left = selectAll.Right + 8;
					clear.Top = num7;
					presetButton.SetBounds(clear.Right + 8, num7, 120, 28);
					loadPresetButton.SetBounds(presetButton.Right + 8, num7, 120, 28);
					sheetHint.SetBounds(sheetsLabel.Right + 12, sheetsLabel.Top, Math.Max(120, num - sheetsLabel.Right - num3 - 12), 18);
					openOutputFolder.SetBounds(loadPresetButton.Right + 16, num7 + 3, 260, 22);
					combine.Left = num2;
					combine.Top = top;
					exportDwg.Left = combine.Right + 18;
					exportDwg.Top = top;
					dwgVersionLabel.Left = exportDwg.Right + 8;
					dwgVersionLabel.Top = top;
					dwgVersion.Left = dwgVersionLabel.Right + 6;
					dwgVersion.Top = top;
					printLabel.Left = num2;
					printLabel.Top = num6;
					browse.Left = Math.Max(num2 + 220, num - num3 - browse.Width);
					folder.Width = Math.Max(180, browse.Left - folder.Left - 10);
					template.Left = num2;
					template.Width = Math.Max(180, num - num2 - num3);
					preview.Width = template.Width;
					list.Left = num2;
					list.Width = Math.Max(220, num - num2 * 2);
					int num14 = 18;
					int num15 = Math.Max(170, (num - num2 * 2 - num14 * 2) / 3);
					int num16 = num2 + num15 + num14;
					int num17 = num16 + num15 + num14;
					Label label2 = paperLabel;
					Label label3 = placementLabel;
					GoldCheckBox goldCheckBox = hideScopes;
					int num18 = (thinHalftone.Left = num2);
					int num20 = (goldCheckBox.Left = num18);
					left = (label3.Left = num20);
					label2.Left = left;
					Label label4 = orientationLabel;
					GoldCheckBox goldCheckBox2 = hideCrop;
					GoldCheckBox goldCheckBox3 = hidePlanes;
					num18 = (maskLines.Left = num16);
					num20 = (goldCheckBox3.Left = num18);
					left = (goldCheckBox2.Left = num20);
					label4.Left = left;
					Label label5 = colorLabel;
					GoldCheckBox goldCheckBox4 = raster;
					num20 = (hideTags.Left = num17);
					left = (goldCheckBox4.Left = num20);
					label5.Left = left;
					Label label6 = paperLabel;
					Label label7 = orientationLabel;
					num20 = (colorLabel.Top = num8);
					left = (label7.Top = num20);
					label6.Top = left;
					ComboBox comboBox = paper;
					ComboBox comboBox2 = orientation;
					num20 = (color.Top = num9);
					left = (comboBox2.Top = num20);
					comboBox.Top = left;
					placementLabel.Top = top2;
					placement.Top = num10;
					GoldCheckBox goldCheckBox5 = hideCrop;
					left = (raster.Top = num10);
					goldCheckBox5.Top = left;
					GoldCheckBox goldCheckBox6 = hideScopes;
					GoldCheckBox goldCheckBox7 = hidePlanes;
					num20 = (hideTags.Top = num11);
					left = (goldCheckBox7.Top = num20);
					goldCheckBox6.Top = left;
					GoldCheckBox goldCheckBox8 = thinHalftone;
					left = (maskLines.Top = num12);
					goldCheckBox8.Top = left;
					ComboBox comboBox3 = paper;
					left = (placement.Left = num2);
					comboBox3.Left = left;
					orientation.Left = num16;
					color.Left = num17;
					ComboBox comboBox4 = paper;
					left = (placement.Width = Math.Max(150, num15 - 8));
					comboBox4.Width = left;
					ComboBox comboBox5 = orientation;
					left = (color.Width = Math.Max(140, num15 - 8));
					comboBox5.Width = left;
					int num39 = Math.Max(150, num15 - 8);
					GoldCheckBox goldCheckBox9 = hideCrop;
					GoldCheckBox goldCheckBox10 = raster;
					GoldCheckBox goldCheckBox11 = hideScopes;
					GoldCheckBox goldCheckBox12 = hidePlanes;
					GoldCheckBox goldCheckBox13 = hideTags;
					GoldCheckBox goldCheckBox14 = thinHalftone;
					int num40 = (maskLines.Width = num39);
					int num42 = (goldCheckBox14.Width = num40);
					int num44 = (goldCheckBox13.Width = num42);
					num18 = (goldCheckBox12.Width = num44);
					num20 = (goldCheckBox11.Width = num18);
					left = (goldCheckBox10.Width = num20);
					goldCheckBox9.Width = left;
				};
				page.SizeChanged += (object s, EventArgs e) =>
				{
					layoutPdfControls();
				};
				form.Shown += (object s, EventArgs e) =>
				{
					layoutPdfControls();
				};
				footer.Resize += (object s, EventArgs e) =>
				{
					selectionSummary.Width = Math.Max(120, footer.ClientSize.Width - buttons.Width - 44);
					buttons.Padding = new Padding(0, Math.Max(0, (buttons.ClientSize.Height - 30) / 2), 0, 0);
				};
				updateSelectionSummary();
				DashboardEnhancements.AddSettingsStyleMark(page);
				form.Controls.Add(page);
				form.Controls.Add(footer);
				DashboardEnhancements.AddSettingsStyleTitleBar(form);
				DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
				form.AcceptButton = export;
				form.CancelButton = button;
				StyleExportLabels(page);
				return form;
			}
			void LoadPreset(string presetPath)
			{
				try
				{
					XmlSerializer xmlSerializer = new XmlSerializer(typeof(string[]));
					if (presetPath == null || !File.Exists(presetPath))
					{
						selectionSummary.Text = "No export preset saved for this project.";
					}
					else
					{
						string[] array2;
						using (FileStream stream = File.OpenRead(presetPath))
						{
							array2 = (string[])xmlSerializer.Deserialize(stream);
						}
						if (array2 == null || array2.Length < 2 + choices.Length + flags.Length)
						{
							throw new InvalidDataException("This file does not contain a complete BIMlify export preset.");
						}
						if (array2.Length >= 2 + choices.Length + flags.Length)
						{
							folder.Text = array2[0];
							template.Text = array2[1];
							int count = 2;
							ComboBox[] array3 = choices;
							foreach (ComboBox comboBox in array3)
							{
								int num = comboBox.Items.IndexOf(array2[count++]);
								if (num >= 0)
								{
									comboBox.SelectedIndex = num;
								}
							}
							CheckBox[] array4 = flags;
							foreach (CheckBox checkBox in array4)
							{
								checkBox.Checked = array2[count++] == "1";
							}
							string text2 = array2.FirstOrDefault((string text3) => text3?.StartsWith("DWG_VERSION=", StringComparison.Ordinal) ?? false);
							if (text2 != null)
							{
								int num2 = dwgVersion.Items.IndexOf(text2.Substring("DWG_VERSION=".Length));
								if (num2 >= 0)
								{
									dwgVersion.SelectedIndex = num2;
								}
							}
							openOutputFolder.Checked = array2.Contains("OPEN_FOLDER=1");
							HashSet<string> hashSet = new HashSet<string>(from text3 in array2.Skip(count)
								where text3 == null || (!text3.StartsWith("DWG_VERSION=", StringComparison.Ordinal) && !text3.StartsWith("OPEN_FOLDER=", StringComparison.Ordinal))
								select text3, StringComparer.Ordinal);
							for (int num3 = 0; num3 < list.Items.Count; num3++)
							{
								list.SetItemChecked(num3, hashSet.Contains(((PdfSheetInfo)list.Items[num3]).UniqueId));
							}
							selectionSummary.Text = "Export preset loaded: " + Path.GetFileName(presetPath);
						}
					}
				}
				catch (Exception ex)
				{
					selectionSummary.Text = ex.Message;
				}
			}
		}

		private List<string> ShowChecklist()
		{
			string directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "LOD");
			string path = Path.Combine(directory, "deliverables.txt");
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			try
			{
				if (File.Exists(path))
				{
					string[] array = File.ReadAllLines(path);
					foreach (string text in array)
					{
						hashSet.Add(text.Trim());
					}
				}
			}
			catch
			{
			}
			Form form = DashboardEnhancements.CreateSettingsStyleDialog();
			try
			{
				Color backColor = Color.FromArgb(238, 241, 245);
				form.Text = "LOD & Deliverables Checklist";
				form.Size = new Size(600, 430);
				form.MinimumSize = new Size(560, 410);
				form.StartPosition = FormStartPosition.CenterScreen;
				form.BackColor = backColor;
				form.Font = new Font("Segoe UI", 9f);
				form.MaximizeBox = true;
				form.MinimizeBox = true;
				form.ShowIcon = false;
				form.ShowInTaskbar = false;
				Panel panel = new Panel
				{
					Dock = DockStyle.Fill,
					BackColor = backColor,
					Padding = new Padding(18, 12, 18, 10)
				};
				Label value = new Label
				{
					Text = "Select a project stage and checks to run against this model",
					Dock = DockStyle.Top,
					Height = 38,
					Padding = new Padding(18, 8, 4, 4),
					Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
					ForeColor = Color.FromArgb(55, 67, 79),
					BackColor = backColor
				};
				Label value2 = new Label
				{
					Text = "Project stage",
					Left = 18,
					Top = 52,
					Width = 120,
					Height = 20,
					Font = new Font("Segoe UI", 8f),
					ForeColor = Color.FromArgb(78, 85, 92),
					BackColor = backColor
				};
				ComboBox stage = new ComboBox
				{
					Left = 18,
					Top = 74,
					Width = 250,
					Height = 26,
					DropDownStyle = ComboBoxStyle.DropDownList,
					Font = new Font("Segoe UI", 9f)
				};
				stage.Items.AddRange(new object[3] { "Design Development", "Shop Drawings", "As-Built" });
				string selectedItem;
				if (hashSet.Contains("Shop Drawings"))
				{
					selectedItem = "Shop Drawings";
				}
				else
				{
					selectedItem = (hashSet.Contains("As-Built") ? "As-Built" : "Design Development");
				}
				stage.SelectedItem = selectedItem;
				Label value3 = new Label
				{
					Text = "Checks to run",
					Left = 18,
					Top = 112,
					Width = 180,
					Height = 20,
					Font = new Font("Segoe UI", 8f),
					ForeColor = Color.FromArgb(78, 85, 92),
					BackColor = backColor
				};
				CheckedListBox list = new CheckedListBox
				{
					Left = 18,
					Top = 134,
					Width = 506,
					Height = 140,
					Anchor = (AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
					CheckOnClick = true,
					BackColor = Color.White,
					ForeColor = Color.FromArgb(55, 67, 79),
					BorderStyle = BorderStyle.FixedSingle,
					Font = new Font("Segoe UI", 9f),
					IntegralHeight = false
				};
				string[] array2 = new string[5] { "Views named and organized", "Sheets complete", "Parameters populated", "Revisions complete", "Deliverables exported" };
				string[] array3 = array2;
				foreach (string item in array3)
				{
					list.Items.Add(item, hashSet.Contains(item) || hashSet.Count == 0);
				}
				Label value4 = new Label
				{
					Text = "The checks run against the active Revit model. Deliverables exported is recorded as a manual confirmation.",
					Left = 18,
					Top = 282,
					Width = 506,
					Height = 34,
					Anchor = (AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right),
					Font = new Font("Segoe UI", 8f),
					ForeColor = Color.FromArgb(105, 117, 129),
					BackColor = backColor
				};
				Panel panel2 = new Panel
				{
					Dock = DockStyle.Bottom,
					Height = 64,
					BackColor = Color.FromArgb(216, 221, 227),
					Padding = new Padding(12, 12, 16, 8)
				};
				Panel panel3 = new Panel
				{
					Dock = DockStyle.Right,
					Width = 224,
					BackColor = panel2.BackColor
				};
				Button button = DashboardEnhancements.CreateSettingsStyleButton("Run Checks", DialogResult.None);
				button.SetBounds(0, 3, 104, 30);
				Button button2 = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.Cancel);
				button2.SetBounds(120, 3, 96, 30);
				button.Click += (object s, EventArgs e) =>
				{
					try
					{
						List<string> list2 = (from object x in list.CheckedItems
							select x.ToString()).ToList();
						Directory.CreateDirectory(directory);
						_lodStage = ((stage.SelectedItem == null) ? "Design Development" : stage.SelectedItem.ToString());
						File.WriteAllLines(path, new string[1] { _lodStage }.Concat(list2), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
						form.Tag = string.Join("\n", list2);
						form.DialogResult = DialogResult.OK;
						form.Close();
					}
					catch (Exception ex)
					{
						DashboardEnhancements.ShowSettingsStyleMessage(form, "Smart QA/QC", "Checklist could not be saved: " + ex.Message);
					}
				};
				panel3.Controls.Add(button);
				panel3.Controls.Add(button2);
				panel2.Controls.Add(panel3);
				panel.Controls.Add(list);
				panel.Controls.Add(value4);
				panel.Controls.Add(value3);
				panel.Controls.Add(stage);
				panel.Controls.Add(value2);
				panel.Controls.Add(value);
				DashboardEnhancements.AddSettingsStyleMark(panel);
				form.Controls.Add(panel);
				form.Controls.Add(panel2);
				DashboardEnhancements.AddSettingsStyleTitleBar(form);
				DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
				form.AcceptButton = button;
				form.CancelButton = button2;
				if (form.ShowDialog(this) != DialogResult.OK)
				{
					return null;
				}
				_lodRules = ((form.Tag as string) ?? "").Split(new char[1] { '\n' }, StringSplitOptions.RemoveEmptyEntries).ToList();
				return _lodRules;
			}
			finally
			{
				if (form != null)
				{
					((IDisposable)form).Dispose();
				}
			}
		}

		private Form TaskPrompt()
		{
			Color backColor = Color.FromArgb(238, 241, 245);
			Form form = DashboardEnhancements.CreateSettingsStyleDialog();
			form.Text = "Add BIM Task";
			form.Size = new Size(600, 430);
			form.MinimumSize = new Size(560, 410);
			form.StartPosition = FormStartPosition.CenterScreen;
			form.BackColor = backColor;
			form.Font = new Font("Segoe UI", 9f);
			form.MaximizeBox = true;
			form.MinimizeBox = true;
			form.ShowIcon = false;
			form.ShowInTaskbar = false;
			Panel panel = new Panel
			{
				Dock = DockStyle.Fill,
				BackColor = backColor,
				Padding = new Padding(24, 18, 82, 12)
			};
			Label value = new Label
			{
				Text = "Task",
				Left = 24,
				Top = 22,
				Width = 400,
				Height = 20,
				Font = new Font("Segoe UI", 8f),
				ForeColor = Color.FromArgb(78, 85, 92),
				BackColor = backColor
			};
			TextBox box = new TextBox
			{
				Left = 24,
				Top = 44,
				Width = 430,
				Height = 27,
				Font = new Font("Segoe UI", 9f)
			};
			Label value2 = new Label
			{
				Text = "Due date",
				Left = 24,
				Top = 82,
				Width = 180,
				Height = 20,
				Font = new Font("Segoe UI", 8f),
				ForeColor = Color.FromArgb(78, 85, 92),
				BackColor = backColor
			};
			DateTimePicker due = new DateTimePicker
			{
				Left = 24,
				Top = 104,
				Width = 180,
				Format = DateTimePickerFormat.Short,
				Font = new Font("Segoe UI", 9f)
			};
			Panel panel2 = new Panel
			{
				Dock = DockStyle.Bottom,
				Height = 64,
				BackColor = Color.FromArgb(216, 221, 227),
				Padding = new Padding(12, 12, 16, 8)
			};
			Panel panel3 = new Panel
			{
				Dock = DockStyle.Right,
				Width = 208,
				BackColor = panel2.BackColor
			};
			Button button = DashboardEnhancements.CreateSettingsStyleButton("Save", DialogResult.None);
			Button button2 = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.Cancel);
			button.SetBounds(0, 3, 96, 30);
			button2.SetBounds(112, 3, 96, 30);
			button.Click += (object s, EventArgs e) =>
			{
				if (string.IsNullOrWhiteSpace(box.Text))
				{
					DashboardEnhancements.ShowSettingsStyleMessage(form, "Add BIM Task", "Enter a task name before saving.");
				}
				else
				{
					form.Tag = due.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "\t" + box.Text.Trim();
					form.DialogResult = DialogResult.OK;
					form.Close();
				}
			};
			panel3.Controls.Add(button);
			panel3.Controls.Add(button2);
			panel2.Controls.Add(panel3);
			panel.Controls.Add(value);
			panel.Controls.Add(box);
			panel.Controls.Add(value2);
			panel.Controls.Add(due);
			DashboardEnhancements.AddSettingsStyleMark(panel);
			form.Controls.Add(panel);
			form.Controls.Add(panel2);
			DashboardEnhancements.AddSettingsStyleTitleBar(form);
			DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
			form.AcceptButton = button;
			form.CancelButton = button2;
			return form;
		}

		private string PromptValue(string title, string initial)
		{
			Color backColor = Color.FromArgb(238, 241, 245);
			Form form = DashboardEnhancements.CreateSettingsStyleDialog();
			try
			{
				form.Text = title;
				form.Size = new Size(600, 430);
				form.MinimumSize = new Size(560, 410);
				form.StartPosition = FormStartPosition.CenterScreen;
				form.BackColor = backColor;
				form.Font = new Font("Segoe UI", 9f);
				form.MaximizeBox = true;
				form.MinimizeBox = true;
				form.ShowIcon = false;
				form.ShowInTaskbar = false;
				Panel panel = new Panel
				{
					Dock = DockStyle.Fill,
					BackColor = backColor,
					Padding = new Padding(24, 18, 82, 12)
				};
				Label value = new Label
				{
					Text = title,
					Left = 24,
					Top = 22,
					Width = 440,
					Height = 20,
					Font = new Font("Segoe UI", 8f),
					ForeColor = Color.FromArgb(78, 85, 92),
					BackColor = backColor
				};
				TextBox box = new TextBox
				{
					Left = 24,
					Top = 46,
					Width = 430,
					Height = 27,
					Text = (initial ?? ""),
					Font = new Font("Segoe UI", 9f)
				};
				Panel panel2 = new Panel
				{
					Dock = DockStyle.Bottom,
					Height = 64,
					BackColor = Color.FromArgb(216, 221, 227),
					Padding = new Padding(12, 12, 16, 8)
				};
				Panel panel3 = new Panel
				{
					Dock = DockStyle.Right,
					Width = 208,
					BackColor = panel2.BackColor
				};
				Button button = DashboardEnhancements.CreateSettingsStyleButton("OK", DialogResult.None);
				Button button2 = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.Cancel);
				button.SetBounds(0, 3, 96, 30);
				button2.SetBounds(112, 3, 96, 30);
				button.Click += (object s, EventArgs e) =>
				{
					form.Tag = box.Text;
					form.DialogResult = DialogResult.OK;
					form.Close();
				};
				panel3.Controls.Add(button);
				panel3.Controls.Add(button2);
				panel2.Controls.Add(panel3);
				panel.Controls.Add(value);
				panel.Controls.Add(box);
				DashboardEnhancements.AddSettingsStyleMark(panel);
				form.Controls.Add(panel);
				form.Controls.Add(panel2);
				DashboardEnhancements.AddSettingsStyleTitleBar(form);
				DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
				form.AcceptButton = button;
				form.CancelButton = button2;
				return (form.ShowDialog(this) == DialogResult.OK) ? (form.Tag as string) : null;
			}
			finally
			{
				if (form != null)
				{
					((IDisposable)form).Dispose();
				}
			}
		}
	}

	private static ExternalEvent _externalEvent;

	private static SuiteHandler _handler;

	private static SuiteForm _window;

	private static Form _layoutDashboard;

	private static readonly Dictionary<Control, bool> DashboardVisibility = new Dictionary<Control, bool>();

	private static readonly ConditionalWeakTable<Panel, object> DashboardTileShadows = new ConditionalWeakTable<Panel, object>();

	private static readonly object TraceSync = new object();

	private static readonly List<TraceRecord> TraceRows = new List<TraceRecord>();

	private static UIApplication TraceApplication;

	private static Form _traceMonitor;

	private static string TraceMonitorDocumentTitle = "";

	private static string TraceDocumentKey = "";

	private static string TraceFile = "";

	private static string TraceUser = "";

	private static bool TraceTracking;

	private static int TraceCurrentSessionCount;

	private static string _dashboardTitle;

	private static readonly string[] ToolNames = new string[13]
	{
		"Door & Window Audit", "Finishes Checker", "Level & Grid Audit", "LOD & Deliverables Checker", "Naming Convention Checker", "Opening Checker", "Parameter Audit", "Revision Manager", "Room Data Checker", "Sheet Audit",
		"Workset Checker", "Project Standards", "Model Health Score"
	};

	private static readonly string[] StandaloneToolNames = new string[6] { "PDF Batch Export", "Model Change Log", "Parameter Mapping", "BIM Task Planner", "Smart Links", "Quantity Reports" };

	private static readonly string[] StandaloneTitles = new string[6] { "Smart Export", "Smart Log", "Smart Map", "Smart Planner", "Smart Links", "Quantity Reports" };

	private static void EnableTextClipboard(TextBox box)
	{
		if (box == null)
		{
			return;
		}
		box.ShortcutsEnabled = true;
		ContextMenuStrip menu = new ContextMenuStrip();
		ToolStripMenuItem cut = new ToolStripMenuItem("Cut", null, (object s, EventArgs e) =>
		{
			try
			{
				if (box.SelectionLength > 0)
				{
					box.Cut();
				}
			}
			catch
			{
			}
		});
		ToolStripMenuItem copy = new ToolStripMenuItem("Copy", null, (object s, EventArgs e) =>
		{
			try
			{
				if (box.SelectionLength > 0)
				{
					box.Copy();
				}
			}
			catch
			{
			}
		});
		ToolStripMenuItem paste = new ToolStripMenuItem("Paste", null, (object s, EventArgs e) =>
		{
			try
			{
				if (Clipboard.ContainsText())
				{
					box.Paste();
				}
			}
			catch
			{
			}
		});
		ToolStripMenuItem selectAll = new ToolStripMenuItem("Select all", null, (object s, EventArgs e) =>
		{
			box.SelectAll();
		});
		menu.Items.AddRange(new ToolStripItem[5]
		{
			cut,
			copy,
			paste,
			new ToolStripSeparator(),
			selectAll
		});
		menu.Opening += (object s, CancelEventArgs e) =>
		{
			cut.Enabled = box.Enabled && !box.ReadOnly && box.SelectionLength > 0;
			copy.Enabled = box.SelectionLength > 0;
			try
			{
				paste.Enabled = box.Enabled && !box.ReadOnly && Clipboard.ContainsText();
			}
			catch
			{
				paste.Enabled = false;
			}
			selectAll.Enabled = box.TextLength > 0;
		};
		box.ContextMenuStrip = menu;
		box.KeyDown += (object s, KeyEventArgs e) =>
		{
			if (!e.Control)
			{
				return;
			}
			try
			{
				if (e.KeyCode == Keys.A)
				{
					box.SelectAll();
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
				else if (e.KeyCode == Keys.C && box.SelectionLength > 0)
				{
					box.Copy();
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
				else if (e.KeyCode == Keys.X && !box.ReadOnly && box.SelectionLength > 0)
				{
					box.Cut();
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
				else if (e.KeyCode == Keys.V && !box.ReadOnly && Clipboard.ContainsText())
				{
					box.SelectedText = Clipboard.GetText();
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
			}
			catch
			{
			}
		};
		box.Disposed += (object s, EventArgs e) =>
		{
			menu.Dispose();
		};
	}

	internal static void AttachDashboard(Form dashboard)
	{
		if (dashboard == null || dashboard.IsDisposed)
		{
			return;
		}
		FlowLayoutPanel flowLayoutPanel = DashboardEnhancements.Descendants(dashboard).OfType<FlowLayoutPanel>().FirstOrDefault((FlowLayoutPanel x) => x.Controls.OfType<Panel>().Any(IsExistingTile) && x.Controls.OfType<Panel>().Count(IsExistingTile) >= 3);
		if (flowLayoutPanel == null)
		{
			return;
		}
		if (flowLayoutPanel.Controls.ContainsKey("BIMlifyQaQcTile"))
		{
			AddStandaloneDashboardTiles(dashboard);
			return;
		}
		Panel tile = new Panel
		{
			Name = "BIMlifyQaQcTile",
			Width = 84,
			Height = 94,
			Margin = new Padding(2),
			BackColor = Color.White,
			Cursor = Cursors.Hand,
			TabStop = false,
			AccessibleRole = AccessibleRole.PushButton,
			AccessibleName = "Smart QA/QC"
		};
		PictureBox icon = new PictureBox
		{
			Width = 52,
			Height = 48,
			Left = 16,
			Top = 1,
			SizeMode = PictureBoxSizeMode.Zoom,
			BackColor = Color.Transparent
		};
		try
		{
			string text = Path.Combine(Path.GetDirectoryName(typeof(BimQualitySuite).Assembly.Location), "Icons", "smartqaqc.png");
			if (File.Exists(text))
			{
				using Image original = Image.FromFile(text);
				using Bitmap bitmap = new Bitmap(original);
				Rectangle alphaBounds = FastDashboardImage.GetAlphaBounds(bitmap, 0);
				if (!alphaBounds.IsEmpty)
				{
					int num = Math.Max(alphaBounds.Bottom - 1, bitmap.Height - 8);
					icon.Image = bitmap.Clone(new Rectangle(alphaBounds.Left, alphaBounds.Top, alphaBounds.Width, num - alphaBounds.Top + 1), PixelFormat.Format32bppArgb);
				}
			}
		}
		catch
		{
		}
		Label label = new Label
		{
			Text = "Smart\nQA/QC",
			Width = 82,
			Height = 34,
			Left = 1,
			Top = 58,
			TextAlign = ContentAlignment.TopCenter,
			ForeColor = Color.FromArgb(78, 85, 92),
			BackColor = Color.Transparent,
			Font = new Font("Segoe UI", 7.5f),
			AutoEllipsis = true
		};
		tile.Controls.Add(icon);
		tile.Controls.Add(label);
		ToolTip tileTips = new ToolTip
		{
			InitialDelay = 550,
			ReshowDelay = 120,
			AutoPopDelay = 9000,
			ShowAlways = true,
			IsBalloon = false,
			OwnerDraw = true
		};
		Font tileTipFont = new Font("Segoe UI", 8f, FontStyle.Regular);
		tileTips.Popup += (object s, PopupEventArgs e) =>
		{
			Size size = TextRenderer.MeasureText(tileTips.GetToolTip(e.AssociatedControl), tileTipFont, new Size(320, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
			e.ToolTipSize = new Size(Math.Min(340, Math.Max(150, size.Width + 16)), Math.Min(96, size.Height + 12));
		};
		tileTips.Draw += (object s, DrawToolTipEventArgs e) =>
		{
			e.DrawBackground();
			e.DrawBorder();
			Rectangle bounds = e.Bounds;
			bounds.Inflate(-8, -5);
			TextRenderer.DrawText(e.Graphics, e.ToolTipText, tileTipFont, bounds, Color.FromArgb(78, 85, 92), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
		};
		tileTips.SetToolTip(tile, "Review model quality, coordination, and delivery requirements with Smart QA/QC checks.");
		tileTips.SetToolTip(icon, "Review model quality, coordination, and delivery requirements with Smart QA/QC checks.");
		tileTips.SetToolTip(label, "Review model quality, coordination, and delivery requirements with Smart QA/QC checks.");
		tile.Disposed += (object s, EventArgs e) =>
		{
			tileTips.Dispose();
			tileTipFont.Dispose();
		};
		tile.Click += (object s, EventArgs e) =>
		{
			Open(null, null);
		};
		icon.Click += (object s, EventArgs e) =>
		{
			Open(null, null);
		};
		label.Click += (object s, EventArgs e) =>
		{
			Open(null, null);
		};
		bool hovered = false;
		int iconTarget = 48;
		Timer iconMotion = new Timer
		{
			Interval = 15
		};
		iconMotion.Tick += (object s, EventArgs e) =>
		{
			int height = icon.Height;
			if (height == iconTarget)
			{
				iconMotion.Stop();
			}
			else
			{
				height += ((height < iconTarget) ? 3 : (-3));
				if (Math.Abs(height - iconTarget) < 3)
				{
					height = iconTarget;
				}
				int num2 = (int)Math.Round(52.0 * (double)height / 48.0);
				icon.SetBounds((tile.Width - num2) / 2, Math.Max(0, 1 - (height - 48) / 2), num2, height);
			}
		};
		Action<bool> setHover = (bool active) =>
		{
			if (hovered != active)
			{
				hovered = active;
				iconTarget = (active ? 56 : 48);
				label.ForeColor = (active ? Color.FromArgb(174, 137, 53) : Color.FromArgb(48, 64, 84));
				tile.Invalidate();
				iconMotion.Start();
			}
		};
		EventHandler value = (object s, EventArgs e) =>
		{
			setHover(obj: true);
		};
		EventHandler value2 = (object s, EventArgs e) =>
		{
			if (!tile.ClientRectangle.Contains(tile.PointToClient(Control.MousePosition)))
			{
				setHover(obj: false);
			}
		};
		tile.MouseEnter += value;
		icon.MouseEnter += value;
		label.MouseEnter += value;
		tile.MouseLeave += value2;
		icon.MouseLeave += value2;
		label.MouseLeave += value2;
		tile.Disposed += (object s, EventArgs e) =>
		{
			iconMotion.Dispose();
		};
		tile.Paint += (object s, PaintEventArgs e) =>
		{
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (hovered)
			{
				Rectangle clientRectangle = tile.ClientRectangle;
				clientRectangle.Inflate(-2, -2);
				int num2 = 16;
				using GraphicsPath graphicsPath = new GraphicsPath();
				graphicsPath.AddArc(clientRectangle.Left, clientRectangle.Top, num2, num2, 180f, 90f);
				graphicsPath.AddArc(clientRectangle.Right - num2, clientRectangle.Top, num2, num2, 270f, 90f);
				graphicsPath.AddArc(clientRectangle.Right - num2, clientRectangle.Bottom - num2, num2, num2, 0f, 90f);
				graphicsPath.AddArc(clientRectangle.Left, clientRectangle.Bottom - num2, num2, num2, 90f, 90f);
				graphicsPath.CloseFigure();
				using SolidBrush brush = new SolidBrush(Color.FromArgb(255, 253, 248));
				using Pen pen = new Pen(Color.FromArgb(170, 231, 203, 135), 1f);
				e.Graphics.FillPath(brush, graphicsPath);
				e.Graphics.DrawPath(pen, graphicsPath);
			}
			if (tile.Focused)
			{
				using (Pen pen2 = new Pen(Color.FromArgb(214, 171, 61), 1f))
				{
					pen2.DashStyle = DashStyle.Dot;
					Rectangle clientRectangle2 = tile.ClientRectangle;
					clientRectangle2.Inflate(-2, -2);
					e.Graphics.DrawRectangle(pen2, clientRectangle2);
				}
			}
		};
		AttachUnifiedTileShadow(tile);
		flowLayoutPanel.Controls.Add(tile);
		AddStandaloneDashboardTiles(dashboard);
		try
		{
			if (_handler == null)
			{
				_handler = new SuiteHandler();
				_externalEvent = ExternalEvent.Create((IExternalEventHandler)(object)_handler);
			}
		}
		catch
		{
			tile.Enabled = false;
			tile.AccessibleDescription = "Reopen the dashboard after Revit finishes starting.";
		}
	}

	internal static void OpenFromSearch(string toolName)
	{
		NavigateHome();
		Open(null, null);
		if (_window != null && !_window.IsDisposed && !string.IsNullOrWhiteSpace(toolName))
		{
			_window.SelectTool(toolName);
		}
	}

	internal static void OpenStandaloneTool(string toolName)
	{
		bool flag = string.Equals(toolName, "Excel ↔ Revit Data Checker", StringComparison.Ordinal);
		string text = (flag ? "Parameter Mapping" : toolName);
		int num = Array.IndexOf(StandaloneToolNames, text);
		if (num >= 0)
		{
			if (DashboardVisibility.Count != 0)
			{
				NavigateHome();
			}
			Open(text, StandaloneTitles[num]);
			if (flag && _window != null && !_window.IsDisposed)
			{
				_window.SelectTool("Excel ↔ Revit Data Checker");
			}
		}
	}

	private static bool IsExistingTile(Panel p)
	{
		return p.Controls.OfType<PictureBox>().Any() && p.Controls.OfType<Label>().Any((Label x) => !string.IsNullOrWhiteSpace(x.Text));
	}

	private static void AddStandaloneDashboardTiles(Form dashboard)
	{
		FlowLayoutPanel[] array = (from x in DashboardEnhancements.Descendants(dashboard).OfType<FlowLayoutPanel>()
			where x.Controls.OfType<Panel>().Any(IsExistingTile)
			select x).Take(3).ToArray();
		if (array.Length < 3)
		{
			return;
		}
		FlowLayoutPanel[] array2 = array;
		foreach (FlowLayoutPanel flowLayoutPanel in array2)
		{
			Panel[] array3 = flowLayoutPanel.Controls.OfType<Panel>().Where(IsExistingTile).ToArray();
			foreach (Panel panel in array3)
			{
				if (!string.Equals(panel.Name, "BIMlifyQaQcTile", StringComparison.Ordinal) && !IsLegacyDashboardTile(panel))
				{
					AttachUnifiedTileShadow(panel);
				}
			}
		}
		int[] array4 = new int[6] { 0, 0, 1, 1, 0, 0 };
		string[] array5 = new string[6] { "Export coordinated project deliverables with consistent naming and preflight checks.", "Compare model snapshots and review changes.", "Map source parameters to target parameters.", "Create and review locally saved BIM tasks.", "Inspect Revit link status and reload links.", "Group element counts and material quantities, then export the report." };
		for (int num3 = 0; num3 < StandaloneToolNames.Length; num3++)
		{
			FlowLayoutPanel flowLayoutPanel2 = array[array4[num3]];
			string text = "BIMlifyStandaloneTile" + num3.ToString(CultureInfo.InvariantCulture);
			if (flowLayoutPanel2.Controls.ContainsKey(text))
			{
				continue;
			}
			Panel tile = new Panel
			{
				Name = text,
				Width = 84,
				Height = 94,
				Margin = new Padding(2),
				BackColor = flowLayoutPanel2.BackColor,
				Cursor = Cursors.Hand,
				TabStop = false,
				AccessibleRole = AccessibleRole.PushButton,
				AccessibleName = StandaloneTitles[num3]
			};
			PictureBox icon = new PictureBox
			{
				Width = 40,
				Height = 40,
				Left = 22,
				Top = 3,
				SizeMode = PictureBoxSizeMode.Zoom,
				BackColor = Color.Transparent,
				Cursor = Cursors.Hand
			};
			icon.Image = CreateStandaloneIcon(num3);
			Label label = new Label
			{
				Width = 82,
				Height = 38,
				Left = 1,
				Top = 54,
				Text = StandaloneTitles[num3].Replace(" ", "\n"),
				UseMnemonic = false,
				TextAlign = ContentAlignment.TopCenter,
				ForeColor = Color.FromArgb(55, 67, 79),
				Font = new Font("Segoe UI", 7.5f),
				BackColor = Color.Transparent,
				Cursor = Cursors.Hand
			};
			tile.Controls.Add(icon);
			tile.Controls.Add(label);
			Font tipFont = new Font("Segoe UI", 8f, FontStyle.Regular);
			ToolTip tip = new ToolTip
			{
				InitialDelay = 550,
				ReshowDelay = 120,
				AutoPopDelay = 9000,
				ShowAlways = true,
				IsBalloon = false,
				OwnerDraw = true
			};
			tip.Popup += (object s, PopupEventArgs e) =>
			{
				Size size = TextRenderer.MeasureText(tip.GetToolTip(e.AssociatedControl), tipFont, new Size(320, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
				e.ToolTipSize = new Size(Math.Min(340, Math.Max(150, size.Width + 16)), Math.Min(96, size.Height + 12));
			};
			tip.Draw += (object s, DrawToolTipEventArgs e) =>
			{
				e.DrawBackground();
				e.DrawBorder();
				Rectangle bounds = e.Bounds;
				bounds.Inflate(-8, -5);
				TextRenderer.DrawText(e.Graphics, e.ToolTipText, tipFont, bounds, Color.FromArgb(78, 85, 92), TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
			};
			tip.SetToolTip(tile, array5[num3]);
			tip.SetToolTip(icon, array5[num3]);
			tip.SetToolTip(label, array5[num3]);
			tile.Disposed += (object s, EventArgs e) =>
			{
				tip.Dispose();
				tipFont.Dispose();
				icon.Image?.Dispose();
			};
			int toolIndex = num3;
			EventHandler value = (object s, EventArgs e) =>
			{
				OpenStandaloneTool(StandaloneToolNames[toolIndex]);
			};
			tile.Click += value;
			icon.Click += value;
			label.Click += value;
			bool hovered = false;
			int target = 40;
			Timer motion = new Timer
			{
				Interval = 15
			};
			motion.Tick += (object s, EventArgs e) =>
			{
				int width = icon.Width;
				if (width == target)
				{
					motion.Stop();
				}
				else
				{
					width += ((width < target) ? 3 : (-3));
					if (Math.Abs(width - target) < 3)
					{
						width = target;
					}
					icon.SetBounds((tile.Width - width) / 2, Math.Max(0, 3 - (width - 42) / 2), width, width);
				}
			};
			Action<bool> setHover = (bool active) =>
			{
				if (hovered != active)
				{
					hovered = active;
					target = (active ? 46 : 40);
					label.ForeColor = (active ? Color.FromArgb(174, 137, 53) : Color.FromArgb(55, 67, 79));
					tile.Invalidate();
					motion.Start();
				}
			};
			EventHandler value2 = (object s, EventArgs e) =>
			{
				setHover(obj: true);
			};
			EventHandler value3 = (object s, EventArgs e) =>
			{
				if (!tile.ClientRectangle.Contains(tile.PointToClient(Control.MousePosition)))
				{
					setHover(obj: false);
				}
			};
			tile.MouseEnter += value2;
			icon.MouseEnter += value2;
			label.MouseEnter += value2;
			tile.MouseLeave += value3;
			icon.MouseLeave += value3;
			label.MouseLeave += value3;
			tile.Disposed += (object s, EventArgs e) =>
			{
				motion.Dispose();
			};
			tile.Paint += (object s, PaintEventArgs e) =>
			{
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				if (hovered)
				{
					Rectangle clientRectangle = tile.ClientRectangle;
					clientRectangle.Inflate(-2, -2);
					using GraphicsPath graphicsPath = new GraphicsPath();
					graphicsPath.AddArc(clientRectangle.Left, clientRectangle.Top, 16, 16, 180f, 90f);
					graphicsPath.AddArc(clientRectangle.Right - 16, clientRectangle.Top, 16, 16, 270f, 90f);
					graphicsPath.AddArc(clientRectangle.Right - 16, clientRectangle.Bottom - 16, 16, 16, 0f, 90f);
					graphicsPath.AddArc(clientRectangle.Left, clientRectangle.Bottom - 16, 16, 16, 90f, 90f);
					graphicsPath.CloseFigure();
					using SolidBrush brush = new SolidBrush(Color.FromArgb(255, 252, 245));
					using Pen pen = new Pen(Color.FromArgb(239, 226, 197), 0.65f);
					e.Graphics.FillPath(brush, graphicsPath);
					e.Graphics.DrawPath(pen, graphicsPath);
				}
			};
			AttachUnifiedTileShadow(tile);
			flowLayoutPanel2.Controls.Add(tile);
		}
	}

	private static bool IsLegacyDashboardTile(Panel tile)
	{
		if (tile == null)
		{
			return false;
		}
		string label = string.Join(" ", from x in tile.Controls.OfType<Label>()
			select x.Text);
		label = string.Join(" ", label.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
		string[] source = new string[17]
		{
			"Clash Detection", "Review & Clean", "Smart Cleaner", "Smart Openings", "Make Pattern", "Pattern Maker", "3D Room", "BIM Library", "Level Bubbles", "Smart Sheets",
			"Plan View Range", "Smart Templates", "Select and Isolate", "Select / Isolate", "Select by ID", "Select By ID", "Smart ID"
		};
		return source.Any((string name) => label.IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0);
	}

	private static Bitmap CreateStandaloneIcon(int kind)
	{
		Bitmap bitmap = new Bitmap(80, 80, PixelFormat.Format32bppArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			graphics.Clear(Color.Transparent);
			float num = kind switch
			{
				3 => 0.85f, 
				2 => 0.82f, 
				_ => 0.9f, 
			};
			using (Matrix transform = new Matrix(num, 0f, 0f, 1f, 40f * (1f - num), 0f))
			{
				graphics.Transform = transform;
			}
			using Pen pen = new Pen(Color.FromArgb(198, 151, 42), 2.75f);
			using Pen pen2 = new Pen(Color.FromArgb(198, 151, 42), 2.75f);
			using (new SolidBrush(Color.FromArgb(255, 255, 255, 255)))
			{
				pen.LineJoin = LineJoin.Round;
				pen2.LineJoin = LineJoin.Round;
				switch (kind)
				{
				case 0:
					graphics.DrawLines(pen, new Point[4]
					{
						new Point(19, 11),
						new Point(48, 11),
						new Point(61, 24),
						new Point(61, 49)
					});
					graphics.DrawLines(pen, new Point[4]
					{
						new Point(61, 49),
						new Point(61, 58),
						new Point(19, 58),
						new Point(19, 11)
					});
					graphics.DrawLine(pen2, 48, 12, 48, 23);
					graphics.DrawLine(pen2, 48, 23, 59, 23);
					graphics.DrawLine(pen, 31, 30, 51, 30);
					graphics.DrawLine(pen, 31, 37, 43, 37);
					graphics.DrawLine(pen2, 42, 39, 42, 51);
					graphics.DrawLine(pen2, 36, 46, 42, 52);
					graphics.DrawLine(pen2, 48, 46, 42, 52);
					break;
				case 1:
					graphics.DrawLine(pen2, 25, 13, 25, 57);
					graphics.DrawEllipse(pen, 19, 14, 12, 12);
					graphics.DrawEllipse(pen, 19, 30, 12, 12);
					graphics.DrawEllipse(pen, 19, 46, 12, 12);
					graphics.DrawLine(pen, 39, 20, 61, 20);
					graphics.DrawLine(pen2, 39, 36, 56, 36);
					graphics.DrawLine(pen, 39, 52, 61, 52);
					break;
				case 2:
					graphics.DrawRectangle(pen, 13, 17, 22, 18);
					graphics.DrawRectangle(pen, 45, 43, 22, 18);
					graphics.DrawLine(pen2, 31, 27, 48, 44);
					graphics.DrawLine(pen2, 42, 44, 48, 44);
					graphics.DrawLine(pen2, 48, 38, 48, 44);
					graphics.DrawLine(pen, 19, 26, 28, 26);
					graphics.DrawLine(pen, 51, 52, 60, 52);
					break;
				case 4:
					graphics.DrawRectangle(pen, 14, 12, 29, 35);
					graphics.DrawLine(pen, 21, 21, 35, 21);
					graphics.DrawLine(pen, 21, 28, 32, 28);
					graphics.DrawArc(pen2, 30, 34, 22, 15, 45, 270);
					graphics.DrawArc(pen2, 45, 45, 22, 15, 225, 270);
					graphics.DrawLine(pen2, 44, 43, 53, 50);
					break;
				case 5:
					graphics.DrawRectangle(pen, 16, 38, 11, 19);
					graphics.DrawRectangle(pen, 34, 27, 11, 30);
					graphics.DrawRectangle(pen, 52, 16, 11, 41);
					break;
				default:
					graphics.DrawRectangle(pen, 14, 19, 52, 39);
					graphics.DrawLine(pen2, 14, 31, 66, 31);
					graphics.DrawLine(pen, 26, 12, 26, 25);
					graphics.DrawLine(pen, 54, 12, 54, 25);
					graphics.DrawLine(pen, 25, 43, 31, 49);
					graphics.DrawLine(pen2, 31, 49, 44, 36);
					graphics.DrawLine(pen, 48, 51, 57, 51);
					break;
				}
			}
		}
		using (bitmap)
		{
			return bitmap.Clone(new Rectangle(12, 8, 56, 56), PixelFormat.Format32bppArgb);
		}
	}

	private static void AttachUnifiedTileShadow(Panel tile)
	{
		if (tile == null || tile.IsDisposed || DashboardTileShadows.TryGetValue(tile, out var _))
		{
			return;
		}
		PictureBox icon = tile.Controls.OfType<PictureBox>().FirstOrDefault();
		if (icon == null)
		{
			return;
		}
		DashboardTileShadows.Add(tile, new object());
		tile.Paint += (object s, PaintEventArgs e) =>
		{
			if (tile.IsDisposed || icon.IsDisposed)
			{
				return;
			}
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			float num = (float)icon.Height / 40f;
			float num2 = 26f * num;
			float height = 4.5f * num;
			float x = ((float)tile.ClientSize.Width - num2) / 2f;
			float y = (float)icon.Bottom + 1f;
			using GraphicsPath graphicsPath = new GraphicsPath();
			graphicsPath.AddEllipse(x, y, num2, height);
			using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
			pathGradientBrush.CenterColor = Color.FromArgb(55, 82, 91, 101);
			pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 82, 91, 101) };
			e.Graphics.FillPath(pathGradientBrush, graphicsPath);
		};
		icon.SizeChanged += (object s, EventArgs e) =>
		{
			tile.Invalidate();
		};
		icon.LocationChanged += (object s, EventArgs e) =>
		{
			tile.Invalidate();
		};
	}

	private static void Open(string standaloneTool, string standaloneTitle)
	{
		//IL_0260: Unknown result type (might be due to invalid IL or missing references)
		Form dashboardWindow = DashboardEnhancements.DashboardWindow;
		if (dashboardWindow == null || dashboardWindow.IsDisposed)
		{
			return;
		}
		if (_externalEvent == null)
		{
			DashboardEnhancements.ShowSettingsStyleMessage(dashboardWindow, "BIMlify", "Revit is not ready to open Smart QA/QC yet.");
			return;
		}
		if (_window == null || _window.IsDisposed || !_window.IsStandaloneFor(standaloneTool))
		{
			_window = new SuiteForm(_handler, standaloneTool, standaloneTitle);
			_handler.Window = _window;
		}
		dashboardWindow.SuspendLayout();
		try
		{
			if (DashboardVisibility.Count == 0)
			{
				_dashboardTitle = dashboardWindow.Text;
				foreach (Control control in dashboardWindow.Controls)
				{
					DashboardVisibility[control] = control.Visible;
					if (!IsSharedMainTitleBar(control))
					{
						control.Visible = false;
					}
				}
			}
			if (_window.Parent != dashboardWindow)
			{
				_window.Parent?.Controls.Remove(_window);
				_window.Dock = DockStyle.None;
				dashboardWindow.Controls.Add(_window);
			}
			if (_layoutDashboard != dashboardWindow)
			{
				if (_layoutDashboard != null)
				{
					_layoutDashboard.Resize -= LayoutSuiteWindow;
				}
				_layoutDashboard = dashboardWindow;
				_layoutDashboard.Resize += LayoutSuiteWindow;
			}
			dashboardWindow.Text = (string.IsNullOrEmpty(standaloneTitle) ? "BIMlify — Smart QA/QC" : ("BIMlify — " + standaloneTitle));
			LayoutSuiteWindow();
			_window.Visible = true;
			_window.SendToBack();
		}
		finally
		{
			dashboardWindow.ResumeLayout(performLayout: true);
		}
		if (string.Equals(standaloneTool, "BIM Task Planner", StringComparison.Ordinal))
		{
			_handler.Request("Task Planner Context");
			try
			{
				_externalEvent.Raise();
			}
			catch
			{
			}
		}
		QueueOpenedStatus();
		_window.ScheduleAuditLoad();
		if (string.Equals(standaloneTool, "Model Change Log", StringComparison.Ordinal))
		{
			_window.PreloadSmartLog();
		}
		if (string.Equals(standaloneTool, "Smart Links", StringComparison.Ordinal))
		{
			_window.PreloadLinks();
		}
	}

	private static void LayoutSuiteWindow(object sender = null, EventArgs e = null)
	{
		Form dashboardWindow = DashboardEnhancements.DashboardWindow;
		if (dashboardWindow != null && !dashboardWindow.IsDisposed && _window != null && !_window.IsDisposed && _window.Parent == dashboardWindow)
		{
			Control control = dashboardWindow.Controls.Cast<Control>().FirstOrDefault(IsSharedMainTitleBar);
			int num = ((control != null) ? Math.Max(0, control.Bottom) : 0);
			_window.Dock = DockStyle.None;
			_window.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
			_window.SetBounds(0, num, dashboardWindow.ClientSize.Width, Math.Max(0, dashboardWindow.ClientSize.Height - num));
		}
	}

	private static bool IsSharedMainTitleBar(Control control)
	{
		if (!(control is Panel) || control.Dock != DockStyle.Top || control.Height < 32 || control.Height > 36)
		{
			return false;
		}
		return control.Controls.OfType<Label>().Any((Label label) => label.Top == 0 && label.Height >= 32 && label.Text.StartsWith("BIMlify", StringComparison.OrdinalIgnoreCase));
	}

	private static bool _navigatingHome;

	internal static void NavigateHome()
	{
		if (_navigatingHome)
			return;

		Form dashboard = DashboardEnhancements.DashboardWindow;
		bool canLayout = dashboard != null && !dashboard.IsDisposed;
		_navigatingHome = true;
		if (canLayout)
			dashboard.SuspendLayout();
		try
		{
			if (_layoutDashboard != null)
				_layoutDashboard.Resize -= LayoutSuiteWindow;
			_layoutDashboard = null;
			if (_window != null && !_window.IsDisposed)
			{
				_window.Visible = false;
				_window.Parent?.Controls.Remove(_window);
			}
			if (canLayout)
			{
				foreach (KeyValuePair<Control, bool> item in DashboardVisibility)
				{
					if (!item.Key.IsDisposed && item.Key.Parent == dashboard)
						item.Key.Visible = item.Value;
				}
				if (!string.IsNullOrEmpty(_dashboardTitle))
					dashboard.Text = _dashboardTitle;
			}
			DashboardVisibility.Clear();
			_dashboardTitle = null;
		}
		finally
		{
			try
			{
				if (canLayout && !dashboard.IsDisposed)
					dashboard.ResumeLayout(performLayout: true);
			}
			finally
			{
				_navigatingHome = false;
			}
		}
		if (canLayout && !dashboard.IsDisposed)
		{
			dashboard.Invalidate(invalidateChildren: true);
			if (!dashboard.ContainsFocus)
				dashboard.Activate();
			DashboardEnhancements.SetExecutionResult(1);
		}
	}

	private static void QueueOpenedStatus()
	{
		Form dashboardWindow = DashboardEnhancements.DashboardWindow;
		if (dashboardWindow != null && !dashboardWindow.IsDisposed && dashboardWindow.IsHandleCreated)
		{
			try
			{
				dashboardWindow.BeginInvoke((Action)(() =>
				{
					DashboardEnhancements.SetExecutionResult(0);
				}));
				return;
			}
			catch
			{
			}
		}
		DashboardEnhancements.SetExecutionResult(0);
	}

	private static IEnumerable<Element> InventoryElements(Document doc, string tool)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0008: Expected Obj, but got Unknown
		//IL_01b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bc: Expected Obj, but got Unknown
		//IL_024c: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_02ac: Expected Obj, but got Unknown
		//IL_02ac: Expected Obj, but got Unknown
		//IL_02a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b1: Expected Obj, but got Unknown
		FilteredElementCollector val = new FilteredElementCollector(doc);
		switch (tool)
		{
		case "Door & Window Audit":
			return ((IEnumerable<Element>)val.WhereElementIsNotElementType()).Where((Element e) => e.Category != null && (e.Category.Id.Value == -2000023 || e.Category.Id.Value == -2000014));
		case "Room Data Checker":
		case "Finishes Checker":
			return (IEnumerable<Element>)val.OfCategory((BuiltInCategory)(-2000160)).WhereElementIsNotElementType();
		case "Level & Grid Audit":
			return (IEnumerable<Element>)val.WherePasses((ElementFilter)new ElementMulticlassFilter((IList<Type>)new List<Type>
			{
				typeof(Level),
				typeof(Grid)
			}));
		case "Sheet Audit":
			return (IEnumerable<Element>)(from ViewSheet sheet in (IEnumerable)val.OfClass(typeof(ViewSheet))
				where !sheet.IsPlaceholder
				select sheet);
		case "Revision Manager":
			return (IEnumerable<Element>)val.OfClass(typeof(Revision));
		case "Opening Checker":
			return ((IEnumerable<Element>)val.WhereElementIsNotElementType()).Where((Element e) =>
			{
				int result;
				if (!(e is Opening))
				{
					Category category = e.Category;
					if ((((category != null) ? category.Name : null) ?? "").IndexOf("opening", StringComparison.OrdinalIgnoreCase) < 0)
					{
						Element obj = ((e is FamilyInstance) ? e : null);
						object obj2;
						if (obj == null)
						{
							obj2 = null;
						}
						else
						{
							FamilySymbol symbol = ((FamilyInstance)obj).Symbol;
							obj2 = ((symbol != null) ? ((ElementType)symbol).FamilyName : null);
						}
						if (obj2 == null)
						{
							obj2 = "";
						}
						result = ((((string)obj2).IndexOf("opening", StringComparison.OrdinalIgnoreCase) >= 0) ? 1 : 0);
						goto IL_006c;
					}
				}
				result = 1;
				goto IL_006c;
				IL_006c:
				return (byte)result != 0;
			});
		case "Naming Convention Checker":
			return (IEnumerable<Element>)val.WherePasses((ElementFilter)new LogicalOrFilter((ElementFilter)new ElementIsElementTypeFilter(), (ElementFilter)new ElementMulticlassFilter((IList<Type>)new List<Type>
			{
				typeof(Family),
				typeof(View),
				typeof(Level),
				typeof(Grid)
			})));
		default:
			return ((IEnumerable<Element>)val.WhereElementIsNotElementType()).Where((Element e) => e.Category != null || e is View);
		}
	}

	private static IEnumerable<Tuple<RevitLinkInstance, Document>> LoadedAuditLinks(Document doc, HashSet<long> selected)
	{
		foreach (RevitLinkInstance instance in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance))).Cast<RevitLinkInstance>())
		{
			if (selected == null || selected.Contains(((Element)instance).Id.Value))
			{
				Document link = instance.GetLinkDocument();
				if (link != null)
				{
					yield return Tuple.Create<RevitLinkInstance, Document>(instance, link);
				}
			}
		}
	}

	private static List<InventoryRow> BuildInventory(Document doc, string tool, HashSet<ElementId> selectedIds)
	{
		List<InventoryRow> list = new List<InventoryRow>();
		foreach (Element item in InventoryElements(doc, tool))
		{
			if (selectedIds != null && !selectedIds.Contains(item.Id))
			{
				continue;
			}
			Category category = item.Category;
			string category2 = ((category != null) ? category.Name : null) ?? "";
			foreach (KeyValuePair<string, Tuple<string, Action<string>>> item2 in AuditFields(item, tool == "Workset Checker"))
			{
				if (item2.Key == "Element name" || item2.Key.StartsWith("Family name") || item2.Key.StartsWith("Type name") || tool == "Parameter Audit" || (tool == "Door & Window Audit" && (item2.Key.StartsWith("Mark [") || item2.Key.StartsWith("Type Mark") || item2.Key.StartsWith("Width") || item2.Key.StartsWith("Height"))) || (tool == "Room Data Checker" && (item2.Key.StartsWith("Number [") || item2.Key.StartsWith("Name [") || item2.Key.StartsWith("Department ["))) || (tool == "Finishes Checker" && item2.Key.Contains("Finish [")) || (tool == "Level & Grid Audit" && item2.Key == "Elevation") || (tool == "Sheet Audit" && item2.Key == "Sheet number") || (tool == "Revision Manager" && item2.Key == "Revision date") || (tool == "Workset Checker" && item2.Key == "Workset name"))
				{
					InventoryRow inventoryRow = new InventoryRow
					{
						UniqueId = item.UniqueId,
						Id = item.Id.Value.ToString(),
						Category = category2,
						Name = item.Name,
						Field = item2.Key,
						Value = (item2.Value.Item1 ?? "")
					};
					InventoryRow inventoryRow2 = inventoryRow;
					Element obj = ((item is ViewSheet) ? item : null);
					inventoryRow2.SheetNumber = ((obj != null) ? ((ViewSheet)obj).SheetNumber : null);
					list.Add(inventoryRow);
				}
			}
			if (!list.Any() || list[list.Count - 1].UniqueId != item.UniqueId)
			{
				InventoryRow inventoryRow = new InventoryRow
				{
					UniqueId = item.UniqueId,
					Id = item.Id.Value.ToString(),
					Category = category2,
					Name = item.Name
				};
				InventoryRow inventoryRow3 = inventoryRow;
				Element obj2 = ((item is ViewSheet) ? item : null);
				inventoryRow3.SheetNumber = ((obj2 != null) ? ((ViewSheet)obj2).SheetNumber : null);
				list.Add(inventoryRow);
			}
		}
		return list;
	}

	private static string AuditProjectKey(Document doc)
	{
		string[] array = new string[5] { doc.PathName, "|", doc.Title, "|", null };
		ProjectInfo projectInformation = doc.ProjectInformation;
		array[4] = ((projectInformation != null) ? ((Element)projectInformation).UniqueId : null);
		return string.Concat(array);
	}

	private static string RequiredName(string value)
	{
		string text = (value ?? "").Trim();
		if (text.Length == 0)
		{
			throw new InvalidOperationException("Enter a name before applying the edit.");
		}
		return text;
	}

	private static Dictionary<string, Tuple<string, Action<string>>> AuditFields(Element element, bool includeWorkset = true)
	{
		//IL_01e0: Unknown result type (might be due to invalid IL or missing references)
		//IL_01a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01af: Invalid comparison between Unknown and I4
		//IL_030f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0315: Invalid comparison between Unknown and I4
		//IL_031e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0324: Invalid comparison between Unknown and I4
		//IL_032d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0333: Invalid comparison between Unknown and I4
		//IL_0385: Unknown result type (might be due to invalid IL or missing references)
		//IL_038b: Invalid comparison between Unknown and I4
		//IL_0518: Unknown result type (might be due to invalid IL or missing references)
		//IL_051e: Invalid comparison between Unknown and I4
		Dictionary<string, Tuple<string, Action<string>>> dictionary = new Dictionary<string, Tuple<string, Action<string>>>();
		Element val = element;
		ElementType type = (ElementType)(object)((val is ElementType) ? val : null);
		if (type == null && element.GetTypeId() != ElementId.InvalidElementId)
		{
			Element element2 = element.Document.GetElement(element.GetTypeId());
			type = (ElementType)(object)((element2 is ElementType) ? element2 : null);
		}
		Element val2 = element;
		object obj = ((val2 is Family) ? val2 : null);
		if (obj == null)
		{
			ElementType val3 = type;
			ElementType obj2 = ((val3 is FamilySymbol) ? val3 : null);
			obj = ((obj2 != null) ? ((FamilySymbol)obj2).Family : null);
		}
		Family family = (Family)obj;
		if (family != null)
		{
			dictionary["Family name (all its types)"] = Tuple.Create<string, Action<string>>(((Element)family).Name, (string value) =>
			{
				((Element)family).Name = RequiredName(value);
			});
		}
		if (type != null)
		{
			dictionary["Type name (all its instances)"] = Tuple.Create<string, Action<string>>(((Element)type).Name, (string value) =>
			{
				((Element)type).Name = RequiredName(value);
			});
		}
		if (element is View || element is Level || element is Grid)
		{
			dictionary["Element name"] = Tuple.Create<string, Action<string>>(element.Name, (string value) =>
			{
				element.Name = RequiredName(value);
			});
		}
		Parameter workset = element.get_Parameter((BuiltInParameter)(-1002053));
		if (includeWorkset && element.Document.IsWorkshared && workset != null && !((APIObject)workset).IsReadOnly && (int)workset.StorageType == 1)
		{
			IList<Workset> userWorksets = new FilteredWorksetCollector(element.Document).OfKind((WorksetKind)4).ToWorksets();
			Workset workset2 = element.Document.GetWorksetTable().GetWorkset(element.WorksetId);
			dictionary["Workset name"] = Tuple.Create<string, Action<string>>((workset2 != null) ? ((WorksetPreview)workset2).Name : null, (string value) =>
			{
				Workset val9 = userWorksets.FirstOrDefault((Workset item) => string.Equals(((WorksetPreview)item).Name, value.Trim(), StringComparison.OrdinalIgnoreCase));
				if (val9 == null || !workset.Set(((WorksetPreview)val9).Id.IntegerValue))
				{
					throw new InvalidOperationException("Enter an existing user workset name.");
				}
			});
		}
		ElementType val4 = type;
		Parameter typeMark = ((val4 != null) ? val4.get_Parameter((BuiltInParameter)(-1001405)) : null);
		if (typeMark != null && !((APIObject)typeMark).IsReadOnly)
		{
			dictionary["Type Mark (all instances)"] = Tuple.Create<string, Action<string>>(typeMark.AsString(), (string value) =>
			{
				if (!typeMark.Set(value))
				{
					throw new InvalidOperationException("Revit rejected the type mark.");
				}
			});
		}
		foreach (Parameter parameter in from Parameter p in (IEnumerable)element.Parameters
			where !((APIObject)p).IsReadOnly
			select p)
		{
			if ((int)parameter.StorageType != 3 && (int)parameter.StorageType != 2 && (int)parameter.StorageType != 1)
			{
				continue;
			}
			dictionary[parameter.Definition.Name + " [" + parameter.Id.Value + "]"] = Tuple.Create<string, Action<string>>(((int)parameter.StorageType == 3) ? parameter.AsString() : parameter.AsValueString(), (string value) =>
			{
				//IL_0007: Unknown result type (might be due to invalid IL or missing references)
				//IL_000d: Invalid comparison between Unknown and I4
				if (!(((int)parameter.StorageType == 3) ? parameter.Set(value) : parameter.SetValueString(value)))
				{
					throw new InvalidOperationException("Revit rejected this parameter value.");
				}
			});
		}
		Element val5 = element;
		Level val6 = (Level)(object)((val5 is Level) ? val5 : null);
		if (val6 != null)
		{
			Parameter elevation = ((Element)val6).get_Parameter((BuiltInParameter)(-1007102));
			if (elevation != null && !((APIObject)elevation).IsReadOnly)
			{
				dictionary["Elevation"] = Tuple.Create<string, Action<string>>(elevation.AsValueString(), (string value) =>
				{
					if (!elevation.SetValueString(value))
					{
						throw new InvalidOperationException("Enter an elevation in project units.");
					}
				});
			}
		}
		if (type != null && element.Category != null && (element.Category.Id.Value == -2000023 || element.Category.Id.Value == -2000014))
		{
			string[] array = new string[2] { "Width", "Height" };
			foreach (string text in array)
			{
				Parameter parameter2 = ((Element)type).LookupParameter(text);
				if (parameter2 == null || ((APIObject)parameter2).IsReadOnly || (int)parameter2.StorageType != 2)
				{
					continue;
				}
				dictionary[text + " (all instances)"] = Tuple.Create<string, Action<string>>(parameter2.AsValueString(), (string value) =>
				{
					if (!parameter2.SetValueString(value) || parameter2.AsDouble() <= 0.0)
					{
						throw new InvalidOperationException("Enter a positive dimension in project units.");
					}
				});
			}
		}
		Element val7 = element;
		ViewSheet sheet = (ViewSheet)(object)((val7 is ViewSheet) ? val7 : null);
		if (sheet != null)
		{
			dictionary["Sheet number"] = Tuple.Create<string, Action<string>>(sheet.SheetNumber, (string value) =>
			{
				sheet.SheetNumber = RequiredName(value);
			});
		}
		Element val8 = element;
		Revision revision = (Revision)(object)((val8 is Revision) ? val8 : null);
		if (revision != null)
		{
			dictionary["Revision date"] = Tuple.Create<string, Action<string>>(revision.RevisionDate, (string value) =>
			{
				revision.RevisionDate = value.Trim();
			});
		}
		return dictionary;
	}

	private static List<CollaboratorSummary> BuildCollaboratorSummaries(Document doc)
	{
		//IL_0110: Unknown result type (might be due to invalid IL or missing references)
		if (doc == null || !doc.IsWorkshared)
		{
			return new List<CollaboratorSummary>();
		}
		Dictionary<string, int> owners = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, int> lastEditors = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, List<string>> ownedIds = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, List<string>> changedIds = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
		try
		{
			ModelPath worksharingCentralModelPath = doc.GetWorksharingCentralModelPath();
			if (worksharingCentralModelPath != null)
			{
				foreach (WorksetPreview item2 in WorksharingUtils.GetUserWorksetInfo(worksharingCentralModelPath) ?? new List<WorksetPreview>())
				{
					string text = (((item2 != null) ? item2.Owner : null) ?? "").Trim();
					if (text.Length > 0 && !owners.ContainsKey(text))
					{
						owners[text] = 0;
					}
				}
			}
		}
		catch
		{
		}
		foreach (Element item3 in new FilteredElementCollector(doc).WhereElementIsNotElementType())
		{
			WorksharingTooltipInfo val = null;
			try
			{
				val = WorksharingUtils.GetWorksharingTooltipInfo(doc, item3.Id);
				string text2 = (((val != null) ? val.Owner : null) ?? "").Trim();
				string text3 = (((val != null) ? val.LastChangedBy : null) ?? "").Trim();
				string item = item3.Id.Value.ToString(CultureInfo.InvariantCulture);
				if (text2.Length > 0)
				{
					owners[text2] = ((!owners.ContainsKey(text2)) ? 1 : (owners[text2] + 1));
					if (!ownedIds.ContainsKey(text2))
					{
						ownedIds[text2] = new List<string>();
					}
					ownedIds[text2].Add(item);
				}
				if (text3.Length > 0)
				{
					lastEditors[text3] = ((!lastEditors.ContainsKey(text3)) ? 1 : (lastEditors[text3] + 1));
					if (!changedIds.ContainsKey(text3))
					{
						changedIds[text3] = new List<string>();
					}
					changedIds[text3].Add(item);
				}
			}
			catch
			{
			}
			finally
			{
				if (val != null)
				{
					val.Dispose();
				}
			}
		}
		return (from user in owners.Keys.Concat(lastEditors.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
			select new CollaboratorSummary(user, owners.ContainsKey(user) ? owners[user] : 0, lastEditors.ContainsKey(user) ? lastEditors[user] : 0, (owners.ContainsKey(user) && owners[user] > 0) || (lastEditors.ContainsKey(user) && lastEditors[user] > 0), ownedIds.ContainsKey(user) ? ownedIds[user] : new List<string>(), changedIds.ContainsKey(user) ? changedIds[user] : new List<string>()) into user
			orderby user.OwnedElements descending, user.LastChangedElements descending
			select user).ThenBy((CollaboratorSummary user) => user.User, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	private static List<TraceRecord> ReadTraceHistory(Document doc)
	{
		string text = TraceKey(doc);
		lock (TraceSync)
		{
			if (string.Equals(text, TraceDocumentKey, StringComparison.OrdinalIgnoreCase))
			{
				return TraceRows.ToList();
			}
			string path = TracePath(doc, text);
			if (!File.Exists(path))
			{
				return new List<TraceRecord>();
			}
			return CompactTraceRows(from fields in File.ReadLines(path).Skip(1).Select(ParseTraceCsv)
				where fields.Count >= 7
				select new TraceRecord(fields[0], fields[1], fields[2], fields[3], fields[4], fields[5], fields[6]));
		}
	}

	private static void ToggleSmartTrace(UIApplication app, Document doc)
	{
		string text = TraceKey(doc);
		lock (TraceSync)
		{
			if (TraceTracking && string.Equals(TraceDocumentKey, text, StringComparison.OrdinalIgnoreCase))
			{
				StopSmartTrace();
				return;
			}
			if (TraceTracking && TraceApplication != null)
			{
				TraceApplication.Application.DocumentChanged -= OnTraceDocumentChanged;
			}
			TraceDocumentKey = text;
			TraceFile = TracePath(doc, text);
			TraceRows.Clear();
			TraceCurrentSessionCount = 0;
			if (File.Exists(TraceFile))
			{
				foreach (string item in File.ReadAllLines(TraceFile).Skip(1))
				{
					List<string> list = ParseTraceCsv(item);
					if (list.Count >= 7)
					{
						TraceRows.Add(new TraceRecord(list[0], list[1], list[2], list[3], list[4], list[5], list[6]));
					}
				}
			}
			List<TraceRecord> collection = CompactTraceRows(TraceRows);
			TraceRows.Clear();
			TraceRows.AddRange(collection);
			TraceUser = (string.IsNullOrWhiteSpace(app.Application.Username) ? Environment.UserName : app.Application.Username);
			TraceApplication = app;
			app.Application.DocumentChanged += OnTraceDocumentChanged;
			TraceTracking = true;
			try
			{
				SaveTraceRows();
			}
			catch
			{
			}
			_window?.SetTraceRows(TraceRows.ToList());
			_window?.SetTraceTracking(tracking: true);
			_window?.SetStatus("Tracking Revit changes now. Saved local entries may also be shown; the username is the current Revit session, not verified authorship or ACC history.");
			ShowTraceMonitor(doc.Title, TraceCurrentSessionCount, app.MainWindowHandle);
		}
	}

	private static void StopSmartTrace()
	{
		lock (TraceSync)
		{
			if (TraceApplication != null)
			{
				TraceApplication.Application.DocumentChanged -= OnTraceDocumentChanged;
			}
			TraceTracking = false;
			TraceApplication = null;
		}
		_window?.SetTraceTracking(tracking: false);
		_window?.SetTraceRows(TraceRows.ToList());
		_window?.SetStatus("Smart Trace stopped. Saved local Revit session events remain available in this project.");
		UpdateTraceMonitor(TraceCurrentSessionCount);
	}

	private static void ShowTraceMonitor(string documentTitle, int capturedChanges, IntPtr ownerHandle)
	{
		if (_traceMonitor != null && !_traceMonitor.IsDisposed)
		{
			UpdateTraceMonitor(capturedChanges);
			if (!_traceMonitor.Visible)
			{
				_traceMonitor.Show();
			}
			_traceMonitor.Activate();
			return;
		}
		Form monitor = new Form
		{
			Text = "BIMlify — Smart Trace",
			FormBorderStyle = FormBorderStyle.FixedSingle,
			StartPosition = FormStartPosition.CenterScreen,
			ClientSize = new Size(460, 128),
			ShowInTaskbar = false,
			MinimizeBox = false,
			MaximizeBox = false,
			BackColor = Color.FromArgb(238, 241, 245),
			ForeColor = Color.FromArgb(55, 67, 79),
			Font = new Font("Segoe UI", 8.5f)
		};
		Label value = new Label
		{
			Name = "BIMlifyTraceMonitorTitle",
			Text = "Smart Trace is running",
			Left = 14,
			Top = 8,
			Width = 420,
			Height = 21,
			Font = new Font("Segoe UI", 9f, FontStyle.Bold),
			ForeColor = Color.FromArgb(78, 85, 92),
			TextAlign = ContentAlignment.MiddleLeft
		};
		Label value2 = new Label
		{
			Text = "Captures Revit change events while running; this is not an ACC audit.",
			Left = 14,
			Top = 31,
			Width = 420,
			Height = 19,
			Font = new Font("Segoe UI", 8f),
			ForeColor = Color.FromArgb(102, 109, 118),
			TextAlign = ContentAlignment.MiddleLeft,
			AutoEllipsis = true
		};
		Label value3 = new Label
		{
			Name = "BIMlifyTraceMonitorStatus",
			Left = 14,
			Top = 53,
			Width = 420,
			Height = 18,
			AutoEllipsis = true,
			ForeColor = Color.FromArgb(102, 109, 118),
			TextAlign = ContentAlignment.MiddleLeft
		};
		ProgressBar value4 = new ProgressBar
		{
			Left = 14,
			Top = 94,
			Width = 285,
			Height = 16,
			Anchor = (AnchorStyles.Bottom | AnchorStyles.Left),
			Style = ProgressBarStyle.Marquee,
			MarqueeAnimationSpeed = 24
		};
		Button button = DashboardEnhancements.CreateSharedStyleButton("Stop Trace", primary: false);
		button.AutoSize = false;
		button.MinimumSize = Size.Empty;
		button.SetBounds(320, 88, 124, 28);
		button.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
		button.Cursor = Cursors.Hand;
		monitor.Controls.Add(value);
		monitor.Controls.Add(value2);
		monitor.Controls.Add(value3);
		monitor.Controls.Add(value4);
		monitor.Controls.Add(button);
		button.Click += (object s, EventArgs e) =>
		{
			if (_handler != null)
			{
				_handler.Request(TraceTracking ? "Smart Trace Stop" : "Smart Trace Resume");
				RaiseEvent();
			}
		};
		monitor.FormClosed += (object s, FormClosedEventArgs e) =>
		{
			if (_traceMonitor == monitor)
			{
				_traceMonitor = null;
				if (TraceTracking && _handler != null)
				{
					_handler.Request("Smart Trace Stop");
					RaiseEvent();
				}
			}
		};
		_traceMonitor = monitor;
		TraceMonitorDocumentTitle = documentTitle ?? "";
		UpdateTraceMonitor(capturedChanges, documentTitle);
		if (ownerHandle != IntPtr.Zero)
		{
			monitor.Show(new TraceWindowOwner(ownerHandle));
		}
		else
		{
			monitor.Show();
		}
	}

	private static void ApplyTraceMonitorCorners(Form monitor)
	{
		if (monitor == null || monitor.IsDisposed || monitor.Width < 2 || monitor.Height < 2)
		{
			return;
		}
		using GraphicsPath graphicsPath = new GraphicsPath();
		int num = 16;
		Rectangle rectangle = new Rectangle(0, 0, monitor.Width, monitor.Height);
		graphicsPath.AddArc(rectangle.Left, rectangle.Top, num, num, 180f, 90f);
		graphicsPath.AddArc(rectangle.Right - num, rectangle.Top, num, num, 270f, 90f);
		graphicsPath.AddArc(rectangle.Right - num, rectangle.Bottom - num, num, num, 0f, 90f);
		graphicsPath.AddArc(rectangle.Left, rectangle.Bottom - num, num, num, 90f, 90f);
		graphicsPath.CloseFigure();
		Region region = monitor.Region;
		monitor.Region = new Region(graphicsPath);
		region?.Dispose();
	}

	[DllImport("user32.dll")]
	private static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	private static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

	[DllImport("dwmapi.dll")]
	private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int valueSize);

	private static GraphicsPath RoundedButtonPath(Rectangle bounds, int radius)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		int num = Math.Max(2, radius * 2);
		Rectangle rect = new Rectangle(bounds.X, bounds.Y, num, num);
		graphicsPath.AddArc(rect, 180f, 90f);
		rect.X = bounds.Right - num;
		graphicsPath.AddArc(rect, 270f, 90f);
		rect.Y = bounds.Bottom - num;
		graphicsPath.AddArc(rect, 0f, 90f);
		rect.X = bounds.X;
		graphicsPath.AddArc(rect, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	private static Region RoundedButtonRegion(int width, int height, int radius)
	{
		using GraphicsPath path = RoundedButtonPath(new Rectangle(0, 0, Math.Max(1, width - 1), Math.Max(1, height - 1)), radius);
		return new Region(path);
	}

	private static void UpdateTraceMonitor(int capturedChanges, string documentTitle = null)
	{
		Form traceMonitor = _traceMonitor;
		if (traceMonitor == null || traceMonitor.IsDisposed)
		{
			return;
		}
		if (traceMonitor.InvokeRequired)
		{
			try
			{
				traceMonitor.BeginInvoke((Action)(() =>
				{
					UpdateTraceMonitor(capturedChanges, documentTitle);
				}));
				return;
			}
			catch
			{
				return;
			}
		}
		if (traceMonitor.Controls["BIMlifyTraceMonitorStatus"] is Label label)
		{
			string text = (string.IsNullOrWhiteSpace(documentTitle) ? TraceMonitorDocumentTitle : documentTitle);
			if (!string.IsNullOrWhiteSpace(documentTitle))
			{
				TraceMonitorDocumentTitle = documentTitle;
			}
			if (traceMonitor.Controls["BIMlifyTraceMonitorTitle"] is Label label2)
			{
				label2.Text = (TraceTracking ? "Smart Trace is running" : "Smart Trace stopped");
			}
			label.Text = (string.IsNullOrWhiteSpace(text) ? "Revit session" : text) + "  •  " + capturedChanges.ToString(CultureInfo.InvariantCulture) + " changes captured this session";
			ProgressBar progressBar = traceMonitor.Controls.OfType<ProgressBar>().FirstOrDefault();
			if (progressBar != null)
			{
				progressBar.Style = (TraceTracking ? ProgressBarStyle.Marquee : ProgressBarStyle.Blocks);
				progressBar.MarqueeAnimationSpeed = (TraceTracking ? 24 : 0);
				progressBar.Value = 0;
			}
			Button button = traceMonitor.Controls.OfType<Button>().FirstOrDefault();
			if (button != null)
			{
				button.Text = (TraceTracking ? "Stop Trace" : "Continue Trace");
				button.Enabled = true;
			}
		}
	}

	private static string TraceKey(Document doc)
	{
		string text = ((doc != null) ? doc.PathName : null);
		string text2;
		if (!string.IsNullOrWhiteSpace(text))
		{
			text2 = "saved:" + text.Trim();
		}
		else
		{
			string text3 = "";
			try
			{
				object obj;
				if (doc == null)
				{
					obj = null;
				}
				else
				{
					ProjectInfo projectInformation = doc.ProjectInformation;
					obj = ((projectInformation != null) ? ((Element)projectInformation).UniqueId : null);
				}
				if (obj == null)
				{
					obj = "";
				}
				text3 = (string)obj;
			}
			catch
			{
			}
			text2 = "unsaved:" + ((!string.IsNullOrWhiteSpace(text3)) ? text3 : (((doc != null) ? doc.Title : null) ?? "New Revit document"));
		}
		using SHA256 sHA = SHA256.Create();
		return BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(text2 ?? ""))).Replace("-", "").Substring(0, 16);
	}

	private static string TaskProjectIdentity(Document doc)
	{
		if (doc == null)
		{
			return "";
		}
		string text = "";
		try
		{
			if (doc.IsWorkshared)
			{
				ModelPath worksharingCentralModelPath = doc.GetWorksharingCentralModelPath();
				if (worksharingCentralModelPath != null)
				{
					text = "workshared:" + ModelPathUtils.ConvertModelPathToUserVisiblePath(worksharingCentralModelPath);
				}
			}
		}
		catch
		{
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			try
			{
				if (!string.IsNullOrWhiteSpace(doc.PathName))
				{
					text = "saved:" + doc.PathName.Trim();
				}
			}
			catch
			{
			}
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			string text2 = "";
			try
			{
				ProjectInfo projectInformation = doc.ProjectInformation;
				text2 = ((projectInformation != null) ? ((Element)projectInformation).UniqueId : null) ?? "";
			}
			catch
			{
			}
			text = "unsaved:" + (string.IsNullOrWhiteSpace(text2) ? (doc.Title ?? "New Revit document") : text2);
		}
		return text;
	}

	private static string TracePath(Document doc, string key)
	{
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Trace");
		Directory.CreateDirectory(text);
		string text2 = Regex.Replace(Path.GetFileNameWithoutExtension(doc.Title ?? "Model"), "[^A-Za-z0-9_-]", "_");
		return Path.Combine(text, text2 + "_" + key + ".csv");
	}

	private static string TraceCsv(string value)
	{
		return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
	}

	private static List<string> ParseTraceCsv(string line)
	{
		List<string> list = new List<string>();
		if (line == null)
		{
			return list;
		}
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = false;
		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];
			switch (c)
			{
			case '"':
				if (flag && i + 1 < line.Length && line[i + 1] == '"')
				{
					stringBuilder.Append('"');
					i++;
				}
				else
				{
					flag = !flag;
				}
				continue;
			case ',':
				if (!flag)
				{
					list.Add(stringBuilder.ToString());
					stringBuilder.Clear();
					continue;
				}
				break;
			}
			stringBuilder.Append(c);
		}
		list.Add(stringBuilder.ToString());
		return list;
	}

	private static List<string> SplitTraceIds(string value)
	{
		return (from id in (value ?? "").Split(new char[1] { ';' }, StringSplitOptions.RemoveEmptyEntries)
			select id.Trim() into id
			where long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result > 0
			select id).Distinct(StringComparer.Ordinal).ToList();
	}

	private static string TraceElementSummary(IEnumerable<string> names)
	{
		List<string> list = (names ?? Enumerable.Empty<string>()).Where((string name) => !string.IsNullOrWhiteSpace(name)).Distinct(StringComparer.CurrentCultureIgnoreCase).ToList();
		if (list.Count <= 1)
		{
			return list.FirstOrDefault() ?? "";
		}
		string text = string.Join(", ", list.Take(3));
		return list.Count.ToString(CultureInfo.InvariantCulture) + " elements: " + text + ((list.Count > 3) ? ", …" : "");
	}

	private static List<TraceRecord> CompactTraceRows(IEnumerable<TraceRecord> rows)
	{
		return (rows ?? Enumerable.Empty<TraceRecord>()).GroupBy((TraceRecord row) => string.Join("\u001f", row.Time, row.User, row.Change, row.Transaction), StringComparer.Ordinal).Select((IGrouping<string, TraceRecord> group) =>
		{
			List<TraceRecord> list = group.ToList();
			if (list.Count == 1)
			{
				return list[0];
			}
			string id = string.Join(";", list.SelectMany((TraceRecord item) => SplitTraceIds(item.ElementId)).Distinct(StringComparer.Ordinal));
			string category = string.Join(", ", (from item in list
				select item.Category into value
				where !string.IsNullOrWhiteSpace(value)
				select value).Distinct(StringComparer.CurrentCultureIgnoreCase));
			return new TraceRecord(list[0].Time, list[0].User, list[0].Change, id, category, TraceElementSummary(list.Select((TraceRecord item) => item.Element)), list[0].Transaction);
		}).ToList();
	}

	private static void SaveTraceRows()
	{
		if (!string.IsNullOrWhiteSpace(TraceFile))
		{
			File.WriteAllLines(TraceFile, new string[1] { "Time,User,Change,Element ID,Category,Element,Transaction" }.Concat(TraceRows.Select((TraceRecord x) => string.Join(",", new string[7] { x.Time, x.User, x.Change, x.ElementId, x.Category, x.Element, x.Transaction }.Select(TraceCsv)))), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
		}
	}

	private static void OnTraceDocumentChanged(object sender, DocumentChangedEventArgs args)
	{
		try
		{
			Document doc = args.GetDocument();
			if (doc == null || !string.Equals(TraceKey(doc), TraceDocumentKey, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
			string time = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
			string transaction = string.Join(" / ", args.GetTransactionNames() ?? new List<string>());
			List<TraceRecord> added = new List<TraceRecord>();
			Action<ICollection<ElementId>, string> action = (ICollection<ElementId> ids, string change) =>
			{
				List<ElementId> list = (from id in ids ?? new List<ElementId>()
					where id != (ElementId)null
					group id by id.Value into @group
					select @group.First()).ToList();
				if (list.Count != 0)
				{
					List<Element> source = (from id in list
						where change != "Deleted"
						select doc.GetElement(id) into val
						where val != null
						select val).ToList();
					string category = string.Join(", ", (from name in source.Select((Element val) =>
						{
							Category category2 = val.Category;
							return ((category2 != null) ? category2.Name : null) ?? "";
						})
						where !string.IsNullOrWhiteSpace(name)
						select name).Distinct(StringComparer.CurrentCultureIgnoreCase));
					string element = ((change == "Deleted") ? (list.Count.ToString(CultureInfo.InvariantCulture) + " deleted elements") : TraceElementSummary(source.Select((Element val) => val.Name)));
					added.Add(new TraceRecord(time, TraceUser, change, string.Join(";", list.Select((ElementId id) => id.Value.ToString(CultureInfo.InvariantCulture))), category, element, transaction));
				}
			};
			action(args.GetAddedElementIds(), "Added");
			action(args.GetModifiedElementIds(), "Modified");
			action(args.GetDeletedElementIds(), "Deleted");
			if (added.Count == 0)
			{
				return;
			}
			int traceCurrentSessionCount;
			List<TraceRecord> traceRows;
			lock (TraceSync)
			{
				TraceRows.InsertRange(0, added);
				if (TraceRows.Count > 5000)
				{
					TraceRows.RemoveRange(5000, TraceRows.Count - 5000);
				}
				TraceCurrentSessionCount += added.Count;
				traceCurrentSessionCount = TraceCurrentSessionCount;
				SaveTraceRows();
				traceRows = TraceRows.ToList();
			}
			_window?.SetTraceRows(traceRows);
			UpdateTraceMonitor(traceCurrentSessionCount, doc.Title);
		}
		catch
		{
		}
	}

	private static void RaiseExportEvent()
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Invalid comparison between Unknown and I4
		if (_externalEvent == null)
		{
			throw new InvalidOperationException("Reopen Smart Export after Revit finishes starting.");
		}
		ExternalEventRequest val = _externalEvent.Raise();
		if ((int)val != 0 && (int)val != 1)
		{
			throw new InvalidOperationException("Revit is busy. Export did not start; try again.");
		}
	}

	private static void RaiseEvent()
	{
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Invalid comparison between Unknown and I4
		try
		{
			if (_externalEvent == null)
			{
				_window?.SetStatus("Revit refresh event is not ready; reopen Smart Log and try again.");
			}
			else if ((int)_externalEvent.Raise() == 2)
			{
				_window?.SetStatus("Revit is busy; try again shortly.");
			}
		}
		catch
		{
			_window?.SetStatus("Revit is busy; try again shortly.");
		}
	}

	private static string Csv(string s)
	{
		return "\"" + (s ?? "").Replace("\"", "\"\"") + "\"";
	}

	private static string[] ParseCsv(string line)
	{
		List<string> list = new List<string>();
		StringBuilder stringBuilder = new StringBuilder();
		bool flag = false;
		for (int i = 0; i < line.Length; i++)
		{
			char c = line[i];
			switch (c)
			{
			case '"':
				if (flag && i + 1 < line.Length && line[i + 1] == '"')
				{
					stringBuilder.Append('"');
					i++;
				}
				else
				{
					flag = !flag;
				}
				continue;
			case ',':
				if (!flag)
				{
					list.Add(stringBuilder.ToString());
					stringBuilder.Clear();
					continue;
				}
				break;
			}
			stringBuilder.Append(c);
		}
		list.Add(stringBuilder.ToString());
		return list.ToArray();
	}

	private static ReportRow ReadProjectStandard(Form owner)
	{
		using Form form = DashboardEnhancements.CreateSettingsStyleDialog();
		form.Text = "BIMlify — Project Standards";
		form.Size = new Size(600, 430);
		form.Font = new Font("Segoe UI", 9f);
		form.BackColor = Color.FromArgb(238, 241, 245);
		form.StartPosition = FormStartPosition.CenterParent;
		TextBox textBox = new TextBox();
		TextBox textBox2 = new TextBox();
		TextBox textBox3 = new TextBox();
		Panel body = new Panel
		{
			Dock = DockStyle.Fill,
			Font = new Font("Segoe UI", 8.5f)
		};
		AddField("Category", "Leave blank to check every category for required parameters.", textBox, 28);
		AddField("Required parameters", "Separate parameter names with commas, for example Mark, Comments.", textBox2, 120);
		AddField("Sheet number pattern", "Optional regular expression, for example ^A-[0-9]{3}$ matches A-101.", textBox3, 212);
		DashboardEnhancements.AddSettingsStyleMark(body);
		Panel footer = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 64,
			BackColor = Color.FromArgb(216, 221, 227)
		};
		Button cancel = DashboardEnhancements.CreateSettingsStyleButton("Cancel", DialogResult.Cancel);
		Button run = DashboardEnhancements.CreateSettingsStyleButton("Run Check", DialogResult.OK);
		run.BackColor = Color.FromArgb(250, 230, 168);
		footer.Controls.AddRange(new Control[2] { run, cancel });
		footer.Resize += (object s, EventArgs e) =>
		{
			LayoutButtons();
		};
		form.Controls.Add(body);
		form.Controls.Add(footer);
		LayoutButtons();
		form.AcceptButton = run;
		form.CancelButton = cancel;
		DashboardEnhancements.AddSettingsStyleTitleBar(form);
		if (form.ShowDialog(owner) != DialogResult.OK)
		{
			return null;
		}
		return new ReportRow("", textBox.Text.Trim(), textBox2.Text.Trim(), "", textBox3.Text.Trim());
		void AddField(string text, string help, TextBox input, int top)
		{
			Label label = new Label
			{
				Text = text,
				AutoSize = true,
				Left = 26,
				Top = top
			};
			Label label2 = new Label
			{
				Text = help,
				AutoSize = true,
				Left = 26
			};
			input.SetBounds(26, top + 30, 462, 26);
			input.AccessibleName = text;
			body.Controls.AddRange(new Control[3] { label, input, label2 });
			input.Top = Math.Max(input.Top, label.Bottom + 8);
			label2.Top = input.Bottom + 6;
		}
		void LayoutButtons()
		{
			cancel.SetBounds(footer.ClientSize.Width - 125, 17, 96, 30);
			run.SetBounds(cancel.Left - 108, 17, 96, 30);
		}
	}

	private static List<ReportRow> AuditProjectStandard(Document doc, List<ReportRow> input)
	{
		//IL_02ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_019d: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c7: Expected Obj, but got Unknown
		ReportRow rule = input.FirstOrDefault();
		if (rule == null)
		{
			throw new InvalidOperationException("Enter a project standard before running the check.");
		}
		string[] array = (from name in rule.Element.Split(',')
			select name.Trim() into name
			where name.Length > 0
			select name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
		Regex regex = ((rule.Details.Length == 0) ? null : new Regex(rule.Details, RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(250.0)));
		if (array.Length == 0 && regex == null)
		{
			throw new InvalidOperationException("Enter required parameters, a sheet number pattern, or both.");
		}
		List<ReportRow> list = new List<ReportRow>();
		if (array.Length != 0)
		{
			List<ElementId> list2 = (from Category category in (IEnumerable)doc.Settings.Categories
				where string.Equals(category.Name, rule.Category, StringComparison.CurrentCultureIgnoreCase)
				select category.Id).ToList();
			if (rule.Category.Length > 0 && list2.Count == 0)
			{
				throw new InvalidOperationException("The project has no category named " + rule.Category + ".");
			}
			FilteredElementCollector val = new FilteredElementCollector(doc).WhereElementIsNotElementType();
			if (list2.Count > 0)
			{
				val.WherePasses((ElementFilter)new ElementMulticategoryFilter((ICollection<ElementId>)list2));
			}
			foreach (Element item in val)
			{
				if (item.Category == null)
				{
					continue;
				}
				View val2 = (View)(object)((item is View) ? item : null);
				if (val2 != null && val2.IsTemplate)
				{
					continue;
				}
				string[] array2 = array;
				foreach (string text in array2)
				{
					IList<Parameter> parameters = item.GetParameters(text);
					if (!parameters.Any((Parameter value) =>
					{
						//IL_0009: Unknown result type (might be due to invalid IL or missing references)
						//IL_000f: Invalid comparison between Unknown and I4
						return value.HasValue && ((int)value.StorageType != 3 || !string.IsNullOrWhiteSpace(value.AsString()));
					}))
					{
						list.Add(new ReportRow(item.Id.Value.ToString(), item.Category.Name, item.Name, (parameters.Count == 0) ? "Missing parameter" : "Empty parameter", text));
					}
				}
			}
		}
		if (regex != null)
		{
			foreach (ViewSheet item2 in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))).Cast<ViewSheet>())
			{
				if (!item2.IsPlaceholder && !regex.IsMatch(item2.SheetNumber))
				{
					list.Add(new ReportRow(((Element)item2).Id.Value.ToString(), "Sheets", ((Element)item2).Name, "Sheet number does not match", item2.SheetNumber));
				}
			}
		}
		return list;
	}

	private static List<ReportRow> Audit(Document doc, string tool, List<ReportRow> input)
	{
		//IL_1432: Unknown result type (might be due to invalid IL or missing references)
		//IL_1439: Expected Obj, but got Unknown
		//IL_0356: Unknown result type (might be due to invalid IL or missing references)
		//IL_0168: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d3: Expected Obj, but got Unknown
		//IL_0ca3: Unknown result type (might be due to invalid IL or missing references)
		//IL_09d6: Unknown result type (might be due to invalid IL or missing references)
		//IL_1492: Unknown result type (might be due to invalid IL or missing references)
		//IL_1498: Invalid comparison between Unknown and I4
		//IL_0384: Unknown result type (might be due to invalid IL or missing references)
		//IL_038a: Invalid comparison between Unknown and I4
		//IL_0112: Unknown result type (might be due to invalid IL or missing references)
		//IL_011c: Expected Obj, but got Unknown
		//IL_13e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0f59: Unknown result type (might be due to invalid IL or missing references)
		//IL_0f5f: Invalid comparison between Unknown and I4
		//IL_0129: Unknown result type (might be due to invalid IL or missing references)
		//IL_012f: Invalid comparison between Unknown and I4
		//IL_1577: Unknown result type (might be due to invalid IL or missing references)
		//IL_0f76: Unknown result type (might be due to invalid IL or missing references)
		//IL_0a5c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0141: Unknown result type (might be due to invalid IL or missing references)
		//IL_0146: Unknown result type (might be due to invalid IL or missing references)
		//IL_16fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_15d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_1ab2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0251: Unknown result type (might be due to invalid IL or missing references)
		//IL_0256: Unknown result type (might be due to invalid IL or missing references)
		//IL_1c3f: Unknown result type (might be due to invalid IL or missing references)
		//IL_1e56: Unknown result type (might be due to invalid IL or missing references)
		//IL_1808: Unknown result type (might be due to invalid IL or missing references)
		//IL_164a: Unknown result type (might be due to invalid IL or missing references)
		//IL_1dc0: Unknown result type (might be due to invalid IL or missing references)
		//IL_1dc6: Invalid comparison between Unknown and I4
		List<ReportRow> rows = new List<ReportRow>();
		Func<Element, string> cat = (Element e) => (e.Category == null) ? "" : e.Category.Name;
		Action<Element, string, string> action = (Element e, string f, string d) =>
		{
			rows.Add(new ReportRow(e.Id.Value.ToString(), cat(e), e.Name, f, d));
		};
		switch (tool)
		{
		case "Project Standards":
			return AuditProjectStandard(doc, input);
		case "Smart Links":
		{
			ReportRow reportRow = input.FirstOrDefault();
			if (reportRow != null && long.TryParse(reportRow.ElementId, out var result))
			{
				if (!(reportRow.Stage != AuditProjectKey(doc)))
				{
					Element element2 = doc.GetElement(new ElementId(result));
					RevitLinkType val8 = (RevitLinkType)(object)((element2 is RevitLinkType) ? element2 : null);
					if (val8 != null)
					{
						LinkLoadResult val9 = ((reportRow.Details.Length == 0) ? val8.Reload() : val8.LoadFrom(ModelPathUtils.ConvertUserVisiblePathToModelPath(reportRow.Details), new WorksetConfiguration()));
						if ((int)val9.LoadResult != 1)
						{
							throw new InvalidOperationException("Revit link load result: " + ((object)val9.LoadResult/*cast due to constrained. prefix*/).ToString());
						}
						goto IL_0161;
					}
					if (element2 is CADLinkType cad && (element2.IsExternalFileReference() || element2.RefersToExternalResourceReferences()))
					{
						LinkLoadResult cadResult = string.IsNullOrEmpty(reportRow.Details) ? cad.Reload() : cad.LoadFrom(reportRow.Details);
						if (cadResult.LoadResult != LinkLoadResultType.LinkLoaded)
							throw new InvalidOperationException("CAD link load result: " + cadResult.LoadResult);
						goto IL_0161;
					}
				}
				throw new InvalidOperationException("The selected link is unavailable in this project.");
			}
			goto IL_0161;
		}
		case "Quantity Reports":
		{
			bool flag3 = input.FirstOrDefault()?.Details == "Level";
			Dictionary<string, int> dictionary3 = new Dictionary<string, int>();
            var quantityIds = new Dictionary<string, List<string>>();
            var materialElementIds = new Dictionary<Tuple<string, ElementId>, List<string>>();
			Dictionary<Tuple<string, ElementId>, (int, double, double)> dictionary4 = new Dictionary<Tuple<string, ElementId>, (int, double, double)>();
			foreach (Element item in new FilteredElementCollector(doc).WhereElementIsNotElementType())
			{
				Category category2 = item.Category;
				if (category2 == null || (int)category2.CategoryType != 1 || item is View || item is RevitLinkInstance)
				{
					continue;
				}
				object obj2;
				if (!flag3)
				{
					obj2 = item.Category.Name;
				}
				else
				{
					Element element4 = doc.GetElement(item.LevelId);
					obj2 = ((element4 != null) ? element4.Name : null) ?? "No level";
				}
				string text9 = (string)obj2;
				dictionary3.TryGetValue(text9, out var value2);
				dictionary3[text9] = value2 + 1;
                if (!quantityIds.ContainsKey(text9)) quantityIds[text9] = new List<string>();
                quantityIds[text9].Add(item.Id.Value.ToString(CultureInfo.InvariantCulture));
				if (!item.Category.HasMaterialQuantities)
				{
					continue;
				}
				foreach (ElementId materialId in item.GetMaterialIds(false))
				{
					Tuple<string, ElementId> key = Tuple.Create<string, ElementId>(text9, materialId);
					dictionary4.TryGetValue(key, out var value3);
                    if (!materialElementIds.ContainsKey(key)) materialElementIds[key] = new List<string>();
                    materialElementIds[key].Add(item.Id.Value.ToString(CultureInfo.InvariantCulture));
					dictionary4[key] = (value3.Item1 + 1, value3.Item2 + item.GetMaterialArea(materialId, false), value3.Item3 + item.GetMaterialVolume(materialId));
				}
			}
			foreach (KeyValuePair<string, int> item2 in dictionary3.OrderBy((KeyValuePair<string, int> pair) => pair.Key))
			{
				rows.Add(new ReportRow(string.Join("; ", quantityIds[item2.Key]), item2.Key, "Elements", "Count", item2.Value.ToString(CultureInfo.InvariantCulture)));
			}
			foreach (KeyValuePair<Tuple<string, ElementId>, (int, double, double)> item3 in dictionary4.OrderBy((KeyValuePair<Tuple<string, ElementId>, (int Count, double Area, double Volume)> pair) => pair.Key.Item1))
			{
				(int, double, double) value4 = item3.Value;
				Element element5 = doc.GetElement(item3.Key.Item2);
				string element6 = ((element5 != null) ? element5.Name : null) ?? item3.Key.Item2.Value.ToString();
				rows.Add(new ReportRow(string.Join("; ", materialElementIds[item3.Key].Distinct()), item3.Key.Item1, element6, "Material quantity", FormattableString.Invariant($"{value4.Item1} elements | {UnitUtils.ConvertFromInternalUnits(value4.Item2, UnitTypeId.SquareMeters):0.###} m² | {UnitUtils.ConvertFromInternalUnits(value4.Item3, UnitTypeId.CubicMeters):0.###} m³")));
			}
			return rows;
		}
		case "Excel ↔ Revit Data Checker":
			return CompareImportedData(doc, input, rows);
		case "Parameter Mapping":
			return ReviewParameterMappings(doc, input, rows);
		case "LOD & Deliverables Checker":
		{
			string text5 = (input ?? new List<ReportRow>()).Select((ReportRow x) => x.Stage).FirstOrDefault((string x) => !string.IsNullOrWhiteSpace(x)) ?? ((_window == null) ? "Selected project stage" : _window._lodStage);
			Dictionary<string, string> dictionary2 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
			{
				{ "Views named and organized", "Naming Convention Checker" },
				{ "Sheets complete", "Sheet Audit" },
				{ "Parameters populated", "Parameter Audit" },
				{ "Revisions complete", "Revision Manager" }
			};
			foreach (ReportRow item4 in input ?? new List<ReportRow>())
			{
				string text6 = item4.Category ?? "";
				if (text6.Equals("Deliverables exported", StringComparison.OrdinalIgnoreCase))
				{
					rows.Add(new ReportRow("", "Delivery", text5, "Manual confirmation", "Marked complete in the checklist; verify the required files in the delivery folder.", text5));
				}
				else
				{
					if (!dictionary2.TryGetValue(text6, out var value))
					{
						continue;
					}
					List<ReportRow> list3 = Audit(doc, value, new List<ReportRow>());
					if (list3.Count == 0)
					{
						rows.Add(new ReportRow("", "Delivery", text5 + " / " + text6, "Passed", "No findings from " + value + ".", text5));
						continue;
					}
					foreach (ReportRow item5 in list3)
					{
						rows.Add(new ReportRow(item5.ElementId, item5.Category, item5.Element, "Delivery · " + item5.Finding, text5 + " / " + text6 + " — " + item5.Details, text5));
					}
				}
			}
			return rows;
		}
		case "Workset Checker":
		{
			if (!doc.IsWorkshared)
			{
				rows.Add(new ReportRow("", "Worksets", "", "Not workshared", "Enable worksharing to use workset assignment."));
				return rows;
			}
			IList<Element> list = new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements();
			Dictionary<int, int> dictionary = (from e in list
				group e by e.WorksetId.IntegerValue).ToDictionary((IGrouping<int, Element> g) => g.Key, (IGrouping<int, Element> g) => g.Count());
			int num4 = 0;
			foreach (Workset w in new FilteredWorksetCollector(doc).ToWorksets())
			{
				int num5 = (dictionary.ContainsKey(((WorksetPreview)w).Id.IntegerValue) ? dictionary[((WorksetPreview)w).Id.IntegerValue] : 0);
				rows.Add(new ReportRow("", "Workset", ((WorksetPreview)w).Name, "Element count", num5 + " element(s)"));
				foreach (Element item6 in list.Where((Element e) => e.WorksetId.IntegerValue == ((WorksetPreview)w).Id.IntegerValue).Take(Math.Max(0, 1200 - num4)))
				{
					rows.Add(new ReportRow(item6.Id.Value.ToString(), (item6.Category == null) ? "" : item6.Category.Name, item6.Name, "Assigned to workset", ((WorksetPreview)w).Name));
					num4++;
				}
				if (num4 >= 1200)
				{
					break;
				}
			}
			if (list.Count > num4)
			{
				rows.Add(new ReportRow("", "Workset", "", "Member list limited", "Listed " + num4 + " elements of " + list.Count + "; counts above include all elements."));
			}
			return rows;
		}
		case "Sheet Audit":
		{
			List<ViewSheet> source = (from ViewSheet s in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
				where !s.IsPlaceholder
				select s).ToList();
			if (input != null && input.Count > 0)
			{
				HashSet<string> hashSet2 = new HashSet<string>(source.Select((ViewSheet x) => x.SheetNumber), StringComparer.OrdinalIgnoreCase);
				foreach (ReportRow item7 in input)
				{
					if (!string.IsNullOrWhiteSpace(item7.ElementId) && !hashSet2.Contains(item7.ElementId))
					{
						rows.Add(new ReportRow("", "Sheet", item7.Category, "Expected sheet is missing", "Sheet number: " + item7.ElementId));
					}
				}
			}
			foreach (IGrouping<string, ViewSheet> item8 in from g in source.GroupBy((ViewSheet s) => s.SheetNumber, StringComparer.OrdinalIgnoreCase)
				where g.Count() > 1
				select g)
			{
				foreach (ViewSheet item9 in item8)
				{
					action((Element)(object)item9, "Duplicate sheet number", item9.SheetNumber);
				}
			}
			foreach (ViewSheet item10 in source.Where((ViewSheet sheet) => sheet.GetAllPlacedViews().Count == 0))
			{
				action((Element)(object)item10, "Empty sheet", "No views placed on sheet");
			}
			return rows;
		}
		case "Revision Manager":
		{
			List<Revision> list5 = (from r in Revision.GetAllRevisionIds(doc).Select((ElementId id) =>
				{
					Element element7 = doc.GetElement(id);
					return (Revision)(object)((element7 is Revision) ? element7 : null);
				})
				where r != null
				select r).ToList();
			bool flag = (int)RevisionSettings.GetRevisionSettings(doc).RevisionNumbering == 1;
			if (flag)
			{
				foreach (ViewSheet item11 in from ViewSheet s in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
					where !s.IsPlaceholder
					select s)
				{
					List<Tuple<Revision, string>> list6 = new List<Tuple<Revision, string>>();
					foreach (ElementId allRevisionId in item11.GetAllRevisionIds())
					{
						Element element3 = doc.GetElement(allRevisionId);
						Revision val11 = (Revision)(object)((element3 is Revision) ? element3 : null);
						if (val11 != null)
						{
							string text7 = item11.GetRevisionNumberOnSheet(allRevisionId) ?? "";
							if (!string.IsNullOrWhiteSpace(text7))
							{
								list6.Add(Tuple.Create<Revision, string>(val11, text7));
							}
						}
					}
					foreach (IGrouping<string, Tuple<Revision, string>> item12 in from g in list6.GroupBy((Tuple<Revision, string> x) => x.Item2, StringComparer.OrdinalIgnoreCase)
						where g.Count() > 1
						select g)
					{
						foreach (Tuple<Revision, string> item13 in item12)
						{
							rows.Add(new ReportRow(((Element)item13.Item1).Id.Value.ToString(), "Revision", ((Element)item13.Item1).Name, "Duplicate revision number on sheet", item11.SheetNumber + " — " + item12.Key));
						}
					}
				}
			}
			else
			{
				foreach (IGrouping<string, Revision> item14 in from g in list5.Where((Revision r) => !string.IsNullOrWhiteSpace(r.RevisionNumber)).GroupBy((Revision r) => r.RevisionNumber, StringComparer.OrdinalIgnoreCase)
					where g.Count() > 1
					select g)
				{
					foreach (Revision item15 in item14)
					{
						action((Element)(object)item15, "Duplicate revision number", item15.RevisionNumber);
					}
				}
				foreach (Revision item16 in list5)
				{
					if (string.IsNullOrWhiteSpace(item16.RevisionNumber))
					{
						action((Element)(object)item16, "Revision number is blank", item16.RevisionDate);
					}
				}
			}
			foreach (Revision item17 in list5)
			{
				DateTime result2;
				if (string.IsNullOrWhiteSpace(item17.RevisionDate))
				{
					action((Element)(object)item17, "Revision date is blank", flag ? "Per-sheet numbering" : ("Revision number: " + item17.RevisionNumber));
				}
				else if (!DateTime.TryParse(item17.RevisionDate, CultureInfo.CurrentCulture, DateTimeStyles.None, out result2))
				{
					action((Element)(object)item17, "Revision date format", item17.RevisionDate);
				}
			}
			return rows;
		}
		case "Parameter Audit":
		{
			HashSet<string> hashSet = new HashSet<string>(new string[9] { "Number", "Name", "Department", "Mark", "Type Mark", "Wall Finish", "Floor Finish", "Ceiling Finish", "Base Finish" }, StringComparer.OrdinalIgnoreCase);
			foreach (Element item18 in new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements().Take(10000))
			{
				foreach (Parameter parameter in item18.Parameters)
				{
					Parameter val10 = parameter;
					try
					{
						if (val10 == null || val10.Definition == null || hashSet.Contains(val10.Definition.Name) || val10.Id == (ElementId)null || val10.Id.Value < 0)
						{
							continue;
						}
						if (!val10.HasValue || ((int)val10.StorageType == 3 && string.IsNullOrWhiteSpace(val10.AsString())))
						{
							action(item18, "Blank custom parameter", val10.Definition.Name);
						}
						goto IL_14d4;
					}
					catch
					{
						goto IL_14d4;
					}
					IL_14d4:
					if (rows.Count >= 1000)
					{
						break;
					}
				}
				if (rows.Count >= 1000)
				{
					break;
				}
			}
			return rows;
		}
		case "Naming Convention Checker":
			foreach (Element item19 in new FilteredElementCollector(doc).WhereElementIsElementType())
			{
				if (InvalidName(item19.Name))
				{
					action(item19, "Inconsistent type name", item19.Name);
				}
			}
			foreach (Family item20 in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(Family))).Cast<Family>())
			{
				if (InvalidName(((Element)item20).Name))
				{
					action((Element)(object)item20, "Inconsistent family name", ((Element)item20).Name);
				}
			}
			foreach (Element item21 in new FilteredElementCollector(doc).WhereElementIsNotElementType())
			{
				if ((item21 is View || item21 is Level || item21 is Grid || item21.Category != null) && InvalidName(item21.Name))
				{
					action(item21, "Inconsistent element name", item21.Name);
				}
			}
			return rows;
		case "Level & Grid Audit":
		{
			List<Level> list4 = (from Level x in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(Level))
				orderby x.Elevation
				select x).ToList();
			foreach (Level item22 in list4)
			{
				if (InvalidName(((Element)item22).Name))
				{
					action((Element)(object)item22, "Inconsistent level name", "Check leading/trailing or repeated spaces and control characters.");
				}
			}
			for (int num10 = 1; num10 < list4.Count; num10++)
			{
				if (Math.Abs(list4[num10].Elevation - list4[num10 - 1].Elevation) < 0.003280839895)
				{
					action((Element)(object)list4[num10], "Nearly duplicate level elevation", "Another level is within 1 mm. Review level names and elevations.");
				}
			}
			foreach (Grid item23 in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(Grid))).Cast<Grid>())
			{
				if (InvalidName(((Element)item23).Name))
				{
					action((Element)(object)item23, "Inconsistent grid name", "Check leading/trailing or repeated spaces and control characters.");
				}
			}
			return rows;
		}
		case "Model Health Score":
		{
			string[] array4 = new string[9] { "Sheet Audit", "Revision Manager", "Parameter Audit", "Naming Convention Checker", "Room Data Checker", "Door & Window Audit", "Finishes Checker", "Level & Grid Audit", "Opening Checker" };
			int num6 = 0;
			int num7 = 0;
			string[] array5 = array4;
			foreach (string text4 in array5)
			{
				try
				{
					List<ReportRow> list2 = Audit(doc, text4, new List<ReportRow>());
					if (list2.Count == 0)
					{
						num6++;
					}
					else
					{
						num7 += list2.Count;
					}
					rows.Add(new ReportRow("", "Quality area", text4, (list2.Count == 0) ? "Passed" : "Review needed", list2.Count + " finding(s)"));
				}
				catch (Exception ex)
				{
					num7++;
					rows.Add(new ReportRow("", "Quality area", text4, "Could not run", ex.Message));
				}
			}
			int num9 = (int)Math.Round(100.0 * (double)num6 / (double)array4.Length);
			rows.Insert(0, new ReportRow("", "Model Health", doc.Title, "Score: " + num9 + " / 100", num6 + " of " + array4.Length + " audit areas passed; " + num7 + " total finding(s). Each audit area has equal weight."));
			return rows;
		}
		default:
			if (!(tool == "Finishes Checker"))
			{
				switch (tool)
				{
				case "Door & Window Audit":
				{
					IEnumerable<Element> enumerable = from e in new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements()
						where e.Category != null && (e.Category.Id.Value == -2000023 || e.Category.Id.Value == -2000014)
						select e;
					foreach (Element item24 in enumerable)
					{
						Element element = doc.GetElement(item24.GetTypeId());
						Parameter val2 = item24.LookupParameter("Mark");
						if (val2 == null || !val2.HasValue || string.IsNullOrWhiteSpace(val2.AsString()))
						{
							action(item24, "Missing mark", "Mark");
						}
						Parameter val3 = ((element == null) ? null : element.LookupParameter("Type Mark"));
						if (val3 == null || !val3.HasValue || string.IsNullOrWhiteSpace(val3.AsString()))
						{
							action(item24, "Missing type mark", (element == null) ? "Type is unavailable" : "Type Mark");
						}
						FamilyInstance val4 = (FamilyInstance)(object)((item24 is FamilyInstance) ? item24 : null);
						if (val4 != null && val4.Symbol == null)
						{
							action(item24, "Missing type", "Family instance has no type");
						}
						string[] array = new string[2] { "Width", "Height" };
						foreach (string text in array)
						{
							Parameter val5 = item24.LookupParameter(text) ?? ((element == null) ? null : element.LookupParameter(text));
							if (val5 != null && val5.HasValue && (int)val5.StorageType == 2 && val5.AsDouble() <= 0.0)
							{
								action(item24, "Invalid dimension", text + " is zero or negative");
							}
						}
					}
					return rows;
				}
				case "Opening Checker":
					foreach (Element item25 in new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements().Where((Element e) =>
					{
						int result3;
						if (cat(e).IndexOf("opening", StringComparison.OrdinalIgnoreCase) < 0)
						{
							Element obj3 = ((e is FamilyInstance) ? e : null);
							object obj4;
							if (obj3 == null)
							{
								obj4 = null;
							}
							else
							{
								FamilySymbol symbol = ((FamilyInstance)obj3).Symbol;
								obj4 = ((symbol != null) ? ((ElementType)symbol).FamilyName : null);
							}
							if (obj4 == null)
							{
								obj4 = "";
							}
							result3 = ((((string)obj4).IndexOf("opening", StringComparison.OrdinalIgnoreCase) >= 0) ? 1 : 0);
						}
						else
						{
							result3 = 1;
						}
						return (byte)result3 != 0;
					}))
					{
						FamilyInstance val = (FamilyInstance)(object)((item25 is FamilyInstance) ? item25 : null);
						if (val == null || val.Host == null)
						{
							action(item25, "Opening has no host", "Check host and placement");
						}
					}
					return rows;
				case "Model Change Log":
					return CompareSnapshot(doc);
				default:
					return rows;
				}
			}
			goto case "Room Data Checker";
		case "Room Data Checker":
			{
				foreach (Element item26 in new FilteredElementCollector(doc).OfCategory((BuiltInCategory)(-2000160)).WhereElementIsNotElementType().ToElements())
				{
					if (tool == "Room Data Checker")
					{
						string[] array2 = new string[3] { "Number", "Name", "Department" };
						foreach (string text2 in array2)
						{
							Parameter val6 = item26.LookupParameter(text2);
							if (val6 == null || !val6.HasValue || string.IsNullOrWhiteSpace(val6.AsString()))
							{
								action(item26, "Missing room data", text2);
							}
						}
						continue;
					}
					string[] array3 = new string[4] { "Wall Finish", "Floor Finish", "Ceiling Finish", "Base Finish" };
					foreach (string text3 in array3)
					{
						Parameter val7 = item26.LookupParameter(text3);
						if (val7 != null && (!val7.HasValue || string.IsNullOrWhiteSpace(val7.AsString())))
						{
							action(item26, "Finish not assigned", text3);
						}
					}
				}
				return rows;
			}
			IL_0161:
			foreach (RevitLinkType item27 in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(RevitLinkType))).Cast<RevitLinkType>())
			{
				ExternalFileReference val12 = (((Element)item27).IsExternalFileReference() ? ((Element)item27).GetExternalFileReference() : null);
				ModelPath val13 = ((val12 != null) ? val12.GetAbsolutePath() : null);
				string text8 = ((val13 == null) ? "" : ModelPathUtils.ConvertModelPathToUserVisiblePath(val13));
				bool flag2 = ((Element)item27).RefersToExternalResourceReferences();
				if (string.IsNullOrWhiteSpace(text8) & flag2)
				{
					text8 = ((Element)item27).GetExternalResourceReferences().Values.Select((ExternalResourceReference resource) => resource.InSessionPath).FirstOrDefault((string resourcePath) => !string.IsNullOrWhiteSpace(resourcePath)) ?? "";
				}
				string finding = ((val12 != null) ? ((object)val12.GetLinkedFileStatus()/*cast due to constrained. prefix*/).ToString() : null) ?? (RevitLinkType.IsLoaded(doc, ((Element)item27).Id) ? "Loaded" : "Not loaded");
				string category = "Revit link";
				rows.Add(new ReportRow(((Element)item27).Id.Value.ToString(), category, ((Element)item27).Name, finding, text8, AuditProjectKey(doc)));
			}
			var listedExternalIds = new HashSet<ElementId>();
			foreach (ElementId id in ExternalFileUtils.GetAllExternalFileReferences(doc))
			{
				Element referenceElement = doc.GetElement(id);
				if (referenceElement == null || referenceElement is RevitLinkType || !referenceElement.IsExternalFileReference()) continue;
				listedExternalIds.Add(id);
				ExternalFileReference reference = referenceElement.GetExternalFileReference();
				if (reference == null) continue;
				string kind = reference.ExternalFileReferenceType.ToString();
				string category = referenceElement is CADLinkType ? "CAD link" : "External reference · " + kind;
				string displayPath = "";
				try { ModelPath path = reference.GetAbsolutePath(); displayPath = path == null ? "" : ModelPathUtils.ConvertModelPathToUserVisiblePath(path); }
				catch (Autodesk.Revit.Exceptions.ApplicationException) { displayPath = "Path unavailable"; }
				rows.Add(new ReportRow(referenceElement.Id.Value.ToString(), category, referenceElement.Name ?? "", reference.GetLinkedFileStatus().ToString(), displayPath, AuditProjectKey(doc)));
			}
			foreach (CADLinkType cad in new FilteredElementCollector(doc).OfClass(typeof(CADLinkType)).Cast<CADLinkType>())
			{
				Element item = cad;
				if (listedExternalIds.Contains(item.Id) || !item.RefersToExternalResourceReferences()) continue;
				string resourcePath = item.GetExternalResourceReferences().Values.Select(resource => resource.InSessionPath).FirstOrDefault(path => !string.IsNullOrWhiteSpace(path)) ?? "";
				rows.Add(new ReportRow(item.Id.Value.ToString(), "CAD link", item.Name ?? "", "External resource", resourcePath, AuditProjectKey(doc)));
			}
			return rows;
		}
	}

	private static List<ReportRow> CompareImportedData(Document doc, List<ReportRow> input, List<ReportRow> rows)
	{
		//IL_00d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Invalid comparison between Unknown and I4
		foreach (ReportRow item in input ?? new List<ReportRow>())
		{
			Element val = ResolveElement(doc, item.ElementId);
			if (val == null)
			{
				rows.Add(new ReportRow(item.ElementId, "", "", "Element not found", "CSV row could not be matched to a Revit element."));
				continue;
			}
			Parameter val2 = val.LookupParameter(item.Category ?? "");
			if (val2 == null)
			{
				rows.Add(new ReportRow(item.ElementId, (val.Category == null) ? "" : val.Category.Name, val.Name, "Parameter not found", item.Category));
				continue;
			}
			string text = (((int)val2.StorageType == 3) ? val2.AsString() : val2.AsValueString());
			if (!string.Equals((text ?? "").Trim(), (item.Element ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
			{
				rows.Add(new ReportRow(val.Id.Value.ToString(), (val.Category == null) ? "" : val.Category.Name, val.Name, "Value differs", item.Category + ": Revit=" + (text ?? "<blank>") + "; CSV=" + (item.Element ?? "<blank>")));
			}
		}
		return rows;
	}

	private static List<ReportRow> ReviewParameterMappings(Document doc, List<ReportRow> input, List<ReportRow> rows)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0137: Unknown result type (might be due to invalid IL or missing references)
		//IL_013d: Invalid comparison between Unknown and I4
		//IL_0153: Unknown result type (might be due to invalid IL or missing references)
		//IL_0159: Invalid comparison between Unknown and I4
		List<Element> list = new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements().Take(10000)
			.ToList();
		foreach (ReportRow item in input ?? new List<ReportRow>())
		{
			string text = item.ElementId ?? "";
			string text2 = item.Category ?? "";
			if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(text2))
			{
				continue;
			}
			foreach (Element item2 in list)
			{
				Parameter val = item2.LookupParameter(text);
				Parameter val2 = item2.LookupParameter(text2);
				if (val == null && val2 == null)
				{
					continue;
				}
				if (val == null || val2 == null)
				{
					rows.Add(new ReportRow(item2.Id.Value.ToString(), (item2.Category == null) ? "" : item2.Category.Name, item2.Name, "Mapping parameter missing", text + " → " + text2));
					continue;
				}
				string text3 = (((int)val.StorageType == 3) ? val.AsString() : val.AsValueString());
				string text4 = (((int)val2.StorageType == 3) ? val2.AsString() : val2.AsValueString());
				if (!string.Equals((text3 ?? "").Trim(), (text4 ?? "").Trim(), StringComparison.OrdinalIgnoreCase))
				{
					rows.Add(new ReportRow(item2.Id.Value.ToString(), (item2.Category == null) ? "" : item2.Category.Name, item2.Name, "Mapped values differ", text + "=" + (text3 ?? "<blank>") + " → " + text2 + "=" + (text4 ?? "<blank>")));
				}
				if (rows.Count < 1000)
				{
					continue;
				}
				return rows;
			}
		}
		return rows;
	}

	private static Element ResolveElement(Document doc, string id)
	{
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Expected Obj, but got Unknown
		if (string.IsNullOrWhiteSpace(id))
		{
			return null;
		}
		Element val = null;
		if (long.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
		{
			try
			{
				val = doc.GetElement(new ElementId(result));
			}
			catch
			{
			}
		}
		if (val == null)
		{
			try
			{
				val = doc.GetElement(id);
			}
			catch
			{
			}
		}
		return val;
	}

	private static bool InvalidName(string s)
	{
		return string.IsNullOrWhiteSpace(s) || s != s.Trim() || Regex.IsMatch(s, "\\s{2,}") || s.Any(char.IsControl);
	}

	private static string Fingerprint(Element e)
	{
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Expected Obj, but got Unknown
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0042: Invalid comparison between Unknown and I4
		try
		{
			StringBuilder stringBuilder = new StringBuilder();
			foreach (Parameter parameter in e.Parameters)
			{
				Parameter val = parameter;
				if (val != null && val.Definition != null)
				{
					string text = (((int)val.StorageType == 3) ? val.AsString() : val.AsValueString());
					stringBuilder.Append(val.Definition.Name).Append("=").Append(text ?? "")
						.Append(";");
				}
			}
			using SHA256 sHA = SHA256.Create();
			return BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(stringBuilder.ToString()))).Replace("-", "");
		}
		catch
		{
			return "";
		}
	}

	private static readonly Guid LogImageSchemaId = new Guid("e8809c50-8331-4940-8c08-2adbc23646f8");

	private static void SaveLogImage(Document document, string image)
	{
		var project = document.ProjectInformation ?? throw new InvalidOperationException("Open a Revit project to save a Smart Log snapshot.");
		var schema = Schema.Lookup(LogImageSchemaId);
		if (schema == null)
		{
			var builder = new SchemaBuilder(LogImageSchemaId);
			builder.SetSchemaName("BIMlifySmartLogImage");
			builder.SetReadAccessLevel(AccessLevel.Public);
			builder.SetWriteAccessLevel(AccessLevel.Public);
			builder.AddSimpleField("PngBase64", typeof(string));
			schema = builder.Finish();
		}
		var entity = new Entity(schema);
		entity.Set<string>(schema.GetField("PngBase64"), image);
		using var transaction = new Transaction(document, "Save Smart Log snapshot");
		if (transaction.Start() != TransactionStatus.Started)
			throw new InvalidOperationException("Could not start the Smart Log transaction.");
		project.SetEntity(entity);
		if (transaction.Commit() != TransactionStatus.Committed)
			throw new InvalidOperationException("Revit could not commit the snapshot.");
	}

	private static string ReadLogImage(Document document)
	{
		var schema = Schema.Lookup(LogImageSchemaId);
		var project = document.ProjectInformation;
		if (schema == null || project == null)
			return null;
		var entity = project.GetEntity(schema);
		return entity.IsValid() ? entity.Get<string>(schema.GetField("PngBase64")) : null;
	}

	private static string SnapshotPath(Document d)
	{
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BIMlify", "Snapshots");
		Directory.CreateDirectory(text);
		string text2 = Regex.Replace(Path.GetFileNameWithoutExtension(d.Title ?? "Model"), "[^A-Za-z0-9_-]", "_");
		string text3;
		if (string.IsNullOrWhiteSpace(d.PathName))
		{
			string title = d.Title;
			ProjectInfo projectInformation = d.ProjectInformation;
			text3 = title + "|" + ((projectInformation != null) ? ((Element)projectInformation).UniqueId : null);
		}
		else
		{
			text3 = d.PathName;
		}
		string s = text3;
		string text4;
		using (SHA256 sHA = SHA256.Create())
		{
			text4 = BitConverter.ToString(sHA.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").Substring(0, 16);
		}
		return Path.Combine(text, text2 + "_" + text4 + ".csv");
	}

	private static List<ReportRow> CompareSnapshot(Document doc, bool updateBaseline = true, string snapshotPath = null)
	{
		//IL_000e: Unknown result type (might be due to invalid IL or missing references)
		string path = snapshotPath ?? SnapshotPath(doc);
		List<Element> source = new FilteredElementCollector(doc).WhereElementIsNotElementType().ToElements().ToList();
		Dictionary<string, string> dictionary = source.ToDictionary((Element e) => e.UniqueId, (Element e) => string.Join(",", Csv(e.UniqueId), Csv(e.Id.Value.ToString(CultureInfo.InvariantCulture)), Csv((e.Category == null) ? "" : e.Category.Name), Csv(e.Name), Csv(Fingerprint(e)), Csv(SnapshotParameterValues(e))), StringComparer.Ordinal);
		DateTime now = DateTime.Now;
		List<ReportRow> list = new List<ReportRow>();
		if (snapshotPath == null && File.Exists(path))
		{
			Dictionary<string, string[]> old = (from fields in (from line in File.ReadAllLines(path).Skip(1)
					where !string.IsNullOrWhiteSpace(line)
					select line).Select(ParseCsv)
				where fields.Length >= 5
				select fields).ToDictionary((string[] fields) => fields[0], (string[] fields) => fields, StringComparer.Ordinal);
			Dictionary<string, string[]> now2 = dictionary.Values.Select(ParseCsv).ToDictionary((string[] fields) => fields[0], (string[] fields) => fields, StringComparer.Ordinal);
			if (old.Values.Any((string[] fields) => fields.Length < 6))
			{
				list.Add(new ReportRow("", "Snapshot", doc.Title, "Baseline refreshed", "Updated the local snapshot format without reporting changes, to avoid false results. Compare again after a model update to review meaningful parameter differences."));
			}
			else
			{
				int num = now2.Keys.Count((string id) => !old.ContainsKey(id));
				int num2 = old.Keys.Count((string id) => !now2.ContainsKey(id));
				int num3 = now2.Keys.Count((string id) => old.ContainsKey(id) && !string.Equals(now2[id][5], old[id][5], StringComparison.Ordinal));
				list.Add(new ReportRow("", "Snapshot", doc.Title, "Added " + num + " · Modified " + num3 + " · Removed " + num2, "Compared editable element values with the previous local snapshot at " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ". The comparison time is not the actual edit time."));
				foreach (KeyValuePair<string, string[]> item in now2.Where((KeyValuePair<string, string[]> pair) => !old.ContainsKey(pair.Key)))
				{
					list.Add(new ReportRow(item.Value[1], item.Value[2], item.Value[3], "Added since snapshot", "New element in the current comparison."));
				}
				foreach (KeyValuePair<string, string[]> item2 in old.Where((KeyValuePair<string, string[]> pair) => !now2.ContainsKey(pair.Key)))
				{
					list.Add(new ReportRow(item2.Value[1], item2.Value[2], item2.Value[3], "Removed since snapshot", "Element existed in the previous local snapshot."));
				}
				foreach (KeyValuePair<string, string[]> item3 in now2.Where((KeyValuePair<string, string[]> pair) => old.ContainsKey(pair.Key) && !string.Equals(pair.Value[5], old[pair.Key][5], StringComparison.Ordinal)))
				{
					string details = DescribeSnapshotParameterChanges(old[item3.Key][5], item3.Value[5]);
					list.Add(new ReportRow(item3.Value[1], item3.Value[2], item3.Value[3], "Element data changed", details));
				}
			}
		}
		else
		{
			list.Add(new ReportRow("", "Snapshot", doc.Title, "Baseline saved", "Saved a local baseline of " + dictionary.Count + " elements at " + now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + ". Run Compare again after an update to see differences."));
		}
		if (updateBaseline)
		{
			File.WriteAllLines(path, new string[1] { "UniqueId,ElementId,Category,Element,ParameterFingerprint,EditableParameters" }.Concat(dictionary.Values), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
		}
		return list;
	}

	private static List<ReportRow> CompareSavedVersions(string earlier, string later)
	{
		Dictionary<string, string[]> dictionary = Read(earlier);
		Dictionary<string, string[]> dictionary2 = Read(later);
		List<ReportRow> list = new List<ReportRow>();
		foreach (KeyValuePair<string, string[]> item in dictionary)
		{
			if (!dictionary2.ContainsKey(item.Key))
			{
				list.Add(new ReportRow("", item.Value[2], item.Value[3], "Deleted", "Present in the earlier snapshot."));
			}
		}
		foreach (KeyValuePair<string, string[]> item2 in dictionary2)
		{
			string[] value = item2.Value;
			if (!dictionary.TryGetValue(item2.Key, out var value2))
			{
				list.Add(new ReportRow(item2.Key, value[2], value[3], "Added", "Present in the later snapshot."));
			}
			else if (value2[3] != value[3] || value2[4] != value[4] || value2[5] != value[5])
			{
				list.Add(new ReportRow(item2.Key, value[2], value[3], "Modified", (value2[3] != value[3]) ? ("Previous name: " + value2[3]) : DescribeSnapshotParameterChanges(value2[5], value[5])));
			}
		}
		return list;
		static Dictionary<string, string[]> Read(string path)
		{
			string[] array = File.ReadAllLines(path);
			if (array.Length == 0 || !array[0].StartsWith("UniqueId,ElementId,Category,Element,ParameterFingerprint,EditableParameters", StringComparison.Ordinal))
			{
				throw new InvalidOperationException("Choose snapshots saved by BIMlify.");
			}
			return (from fields in (from line in array.Skip(1)
					where !string.IsNullOrWhiteSpace(line)
					select line).Select(ParseCsv)
				where fields.Length >= 6
				select fields).ToDictionary((string[] fields) => fields[0], StringComparer.Ordinal);
		}
	}

	private static string SnapshotParameterValues(Element element)
	{
		//IL_0044: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected Obj, but got Unknown
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d9: Invalid comparison between Unknown and I4
		if (element == null)
		{
			return "";
		}
		SortedDictionary<string, string> sortedDictionary = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		Dictionary<string, int> dictionary = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
		foreach (Parameter parameter in element.Parameters)
		{
			Parameter val = parameter;
			if (val != null && val.Definition != null && !((APIObject)val).IsReadOnly)
			{
				string text = val.Definition.Name ?? "Parameter";
				int num = (dictionary[text] = ((!dictionary.ContainsKey(text)) ? 1 : (dictionary[text] + 1)));
				string key = ((num == 1) ? text : (text + " [" + num.ToString(CultureInfo.InvariantCulture) + "]"));
				string text2 = (((int)val.StorageType == 3) ? val.AsString() : val.AsValueString());
				sortedDictionary[key] = text2 ?? "";
			}
		}
		return string.Join("\n", sortedDictionary.Select((KeyValuePair<string, string> pair) => Convert.ToBase64String(Encoding.UTF8.GetBytes(pair.Key)) + "|" + Convert.ToBase64String(Encoding.UTF8.GetBytes(pair.Value))));
	}

	private static string DescribeSnapshotParameterChanges(string previous, string current)
	{
		Func<string, Dictionary<string, string>> func = (string text2) =>
		{
			Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			string[] array = (text2 ?? "").Split(new char[1] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
			foreach (string text3 in array)
			{
				string[] array2 = text3.Split('|');
				if (array2.Length == 2)
				{
					try
					{
						dictionary[Encoding.UTF8.GetString(Convert.FromBase64String(array2[0]))] = Encoding.UTF8.GetString(Convert.FromBase64String(array2[1]));
					}
					catch
					{
					}
				}
			}
			return dictionary;
		};
		Dictionary<string, string> oldValues = func(previous);
		Dictionary<string, string> newValues = func(current);
		List<string> list = (from key in (from key in oldValues.Keys.Concat(newValues.Keys).Distinct(StringComparer.OrdinalIgnoreCase)
				where !oldValues.ContainsKey(key) || !newValues.ContainsKey(key) || !string.Equals(oldValues[key], newValues[key], StringComparison.Ordinal)
				select key).OrderBy((string key) => key, StringComparer.CurrentCultureIgnoreCase)
			select key + ": " + (oldValues.ContainsKey(key) ? oldValues[key] : "(new)") + " → " + (newValues.ContainsKey(key) ? newValues[key] : "(removed)")).ToList();
		if (list.Count == 0)
		{
			return "Element data differs from the previous snapshot; editable parameter details were unavailable.";
		}
		int num = Math.Min(4, list.Count);
		string text = string.Join("; ", list.Take(num));
		if (list.Count > num)
		{
			text = text + "; and " + (list.Count - num).ToString(CultureInfo.InvariantCulture) + " more changed parameter(s)";
		}
		return text;
	}

	private static void OpenNwcOutput(IList<string> createdFiles, string folder)
	{
		try
		{
			string text = ((createdFiles != null && createdFiles.Count == 1 && File.Exists(createdFiles[0])) ? createdFiles[0] : folder);
			if (!string.IsNullOrWhiteSpace(text) && (File.Exists(text) || Directory.Exists(text)))
			{
				Process.Start(new ProcessStartInfo
				{
					FileName = text,
					UseShellExecute = true
				});
			}
		}
		catch (Exception ex)
		{
			_window?.SetStatus("Export completed, but the output could not be opened: " + ex.Message);
		}
	}

	private static List<string> ExportNwc(Document doc, UIDocument uiDocument, NwcExportRequest request)
	{
		//IL_0829: Unknown result type (might be due to invalid IL or missing references)
		//IL_0830: Expected Obj, but got Unknown
		//IL_0833: Unknown result type (might be due to invalid IL or missing references)
		//IL_0844: Unknown result type (might be due to invalid IL or missing references)
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_013f: Expected Obj, but got Unknown
		//IL_05d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_05dc: Expected Obj, but got Unknown
		//IL_0496: Unknown result type (might be due to invalid IL or missing references)
		//IL_049d: Expected Obj, but got Unknown
		//IL_04a0: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ba: Unknown result type (might be due to invalid IL or missing references)
		if (request == null)
		{
			throw new InvalidOperationException("Choose NWC export settings before exporting.");
		}
		if (string.IsNullOrWhiteSpace(request.Folder) || !Directory.Exists(request.Folder))
		{
			throw new DirectoryNotFoundException("Choose an existing output folder.");
		}
		if (!OptionalFunctionalityUtils.IsNavisworksExporterAvailable())
		{
			throw new InvalidOperationException("The Revit Navisworks NWC exporter is not available. Install or enable the Navisworks NWC Export Utility for Revit 2024, then restart Revit.");
		}
		bool flag = string.Equals(request.Scope, "Selected 3D views", StringComparison.Ordinal) || string.Equals(request.Scope, "Selected 3D view", StringComparison.Ordinal);
		List<View3D> list = new List<View3D>();
		if (flag)
		{
			List<long> list2 = ((request.ViewIds == null) ? new List<long>() : request.ViewIds.Distinct().ToList());
			if (list2.Count == 0 && request.ViewId > 0)
			{
				list2.Add(request.ViewId);
			}
			foreach (long item in list2)
			{
				Element element = doc.GetElement(new ElementId(item));
				View3D val = (View3D)(object)((element is View3D) ? element : null);
				if (val == null || ((View)val).IsTemplate)
				{
					throw new InvalidOperationException("One of the selected 3D views is no longer exportable. Refresh the list and choose valid views.");
				}
				list.Add(val);
			}
			if (list.Count == 0)
			{
				throw new InvalidOperationException("Select at least one exportable 3D view.");
			}
		}
		else if (string.Equals(request.Scope, "Current selection", StringComparison.Ordinal))
		{
			object obj;
			if (uiDocument == null)
			{
				obj = null;
			}
			else
			{
				Selection selection = uiDocument.Selection;
				obj = ((selection != null) ? selection.GetElementIds() : null);
			}
			ICollection<ElementId> collection = (ICollection<ElementId>)obj;
			if (collection == null || collection.Count == 0)
			{
				throw new InvalidOperationException("Select one or more Revit elements before exporting the current selection.");
			}
		}
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(doc.Title);
		string date = DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
		List<Tuple<View3D, string>> list3 = new List<Tuple<View3D, string>>();
		if (flag)
		{
			foreach (View3D item2 in list)
			{
				string text = ExpandNwcName(request.FileNameTemplate, fileNameWithoutExtension, date, ((Element)item2).Name);
				if (list.Count > 1 && (request.FileNameTemplate ?? "").IndexOf("{ViewName}", StringComparison.OrdinalIgnoreCase) < 0)
				{
					text = SafeFileName(text + "_" + ((Element)item2).Name);
				}
				list3.Add(Tuple.Create<View3D, string>(item2, text));
			}
		}
		else
		{
			list3.Add(Tuple.Create<View3D, string>(null, ExpandNwcName(request.FileNameTemplate, fileNameWithoutExtension, date)));
		}
		List<string> list4 = list3.Select((Tuple<View3D, string> item) => Path.Combine(request.Folder, item.Item2.EndsWith(".nwc", StringComparison.OrdinalIgnoreCase) ? item.Item2 : (item.Item2 + ".nwc"))).ToList();
		if (list4.Distinct(StringComparer.OrdinalIgnoreCase).Count() != list4.Count)
		{
			throw new InvalidOperationException("The file name template creates duplicate names for the selected views. Add {ViewName} to the template.");
		}
		string text2 = list4.FirstOrDefault(File.Exists);
		if (!string.IsNullOrEmpty(text2))
		{
			throw new IOException("An NWC file already exists at " + text2 + ". Change the file name to avoid overwriting it.");
		}
		Indicator.StartProgress("Starting NWC export…", list3.Count);
		try
		{
			int num = 0;
			foreach (Tuple<View3D, string> item3 in list3)
			{
				Indicator.SetStage("Exporting NWC " + (num + 1).ToString(CultureInfo.InvariantCulture) + " of " + list3.Count.ToString(CultureInfo.InvariantCulture) + ": " + item3.Item2);
				ElementId val2 = null;
				try
				{
					ElementId viewId = ((item3.Item1 == null) ? null : ((Element)item3.Item1).Id);
					if (item3.Item1 != null && (request.HideShaftOpeningLines || request.HideMasses || request.HideLines))
					{
						Transaction val3 = new Transaction(doc, "BIMlify temporary NWC export view");
						try
						{
							val3.Start();
							val2 = ((View)item3.Item1).Duplicate((ViewDuplicateOption)0);
							Element element2 = doc.GetElement(val2);
							View3D val4 = (View3D)(object)((element2 is View3D) ? element2 : null);
							if (val4 == null)
							{
								throw new InvalidOperationException("Could not create a temporary 3D view for the NWC visibility options.");
							}
							if (request.HideShaftOpeningLines)
							{
								HideNwcCategories(val4, doc, "shaft openings", (BuiltInCategory)(-2000996), (BuiltInCategory)(-2009513));
							}
							if (request.HideMasses)
							{
								BuiltInCategory[] array = new BuiltInCategory[4] { (BuiltInCategory)(-2003400), (BuiltInCategory)(-2000185), (BuiltInCategory)(-2003404), (BuiltInCategory)(-2009532) };
								HideNwcCategories(val4, doc, "masses", array);
							}
							if (request.HideLines)
							{
								HideNwcCategories(val4, doc, "lines", (BuiltInCategory)(-2000051));
							}
							if (request.ExportLinks && (request.HideShaftOpeningLines || request.HideMasses || request.HideLines))
							{
								ApplyHostCategoryVisibilityToNwcLinks(val4, doc);
							}
							val3.Commit();
						}
						finally
						{
							((IDisposable)val3)?.Dispose();
						}
						viewId = val2;
					}
					NavisworksExportOptions val5 = new NavisworksExportOptions();
					try
					{
						val5.ExportLinks = request.ExportLinks;
						val5.ExportElementIds = request.ExportElementIds;
						val5.ExportRoomGeometry = request.ExportRooms;
						val5.ExportRoomAsAttribute = request.ExportRoomAsAttribute;
						val5.DivideFileIntoLevels = request.DivideByLevels;
						val5.ConvertLinkedCADFormats = request.ConvertLinkedCad;
						val5.ConvertElementProperties = request.ExportElementProperties;
						val5.FindMissingMaterials = request.FindMissingMaterials;
						val5.ExportUrls = request.ExportUrls;
						val5.ExportParts = request.ExportParts;
						val5.ConvertLights = request.ConvertLights;
						val5.FacetingFactor = request.FacetingFactor;
						val5.Coordinates = (string.Equals(request.Coordinates, "Internal coordinates", StringComparison.Ordinal) ? NavisworksCoordinates.Internal : NavisworksCoordinates.Shared);
						val5.Parameters = (NavisworksParameters)(string.Equals(request.Parameters, "Element parameters", StringComparison.Ordinal) ? 1 : ((!string.Equals(request.Parameters, "No parameters", StringComparison.Ordinal)) ? 2 : 0));
						if (string.Equals(request.Scope, "Current selection", StringComparison.Ordinal))
						{
							val5.ExportScope = (NavisworksExportScope)2;
							val5.SetSelectedElementIds(uiDocument.Selection.GetElementIds());
						}
						else if (item3.Item1 != null)
						{
							val5.ExportScope = (NavisworksExportScope)1;
							val5.ViewId = viewId;
						}
						else
						{
							val5.ExportScope = (NavisworksExportScope)0;
						}
						doc.Export(request.Folder, item3.Item2, val5);
					}
					finally
					{
						((IDisposable)val5)?.Dispose();
					}
					num++;
					Indicator.SetProgress(num, list3.Count, "NWC files completed: " + num.ToString(CultureInfo.InvariantCulture) + " of " + list3.Count.ToString(CultureInfo.InvariantCulture));
				}
				finally
				{
					if (val2 != (ElementId)null && doc.GetElement(val2) != null)
					{
						Transaction val6 = new Transaction(doc, "Remove temporary NWC export view");
						try
						{
							val6.Start();
							doc.Delete(val2);
							val6.Commit();
						}
						finally
						{
							((IDisposable)val6)?.Dispose();
						}
					}
				}
			}
		}
		finally
		{
			Indicator.Stop();
		}
		return list4;
	}

	private static void HideNwcCategories(View3D view, Document doc, string displayName, params BuiltInCategory[] builtInCategories)
	{
		//IL_0049: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_009b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a2: Expected Obj, but got Unknown
		//IL_01a1: Unknown result type (might be due to invalid IL or missing references)
		if (view == null || doc == null)
		{
			return;
		}
		List<Category> list = new List<Category>();
		BuiltInCategory[] array = builtInCategories ?? new BuiltInCategory[0];
		foreach (BuiltInCategory val in array)
		{
			Category val2 = null;
			try
			{
				val2 = doc.Settings.Categories.get_Item(val);
			}
			catch
			{
			}
			if (val2 == null)
			{
				continue;
			}
			list.Add(val2);
			try
			{
				foreach (Category subCategory in val2.SubCategories)
				{
					Category val3 = subCategory;
					if (val3 != null)
					{
						list.Add(val3);
					}
				}
			}
			catch
			{
			}
		}
		list = (from category in list
			group category by category.Id.Value into @group
			select @group.First()).ToList();
		if (list.Count == 0)
		{
			throw new InvalidOperationException("Revit could not resolve the NWC visibility categories for " + displayName + ". No NWC was exported. Open Visibility/Graphics (VV/VG) in the source 3D view, hide the category, and retry.");
		}
		HashSet<long> targetIds = new HashSet<long>(list.Select((Category category) => category.Id.Value));
		List<Element> list2 = ((IEnumerable<Element>)new FilteredElementCollector(doc, ((Element)view).Id).WhereElementIsNotElementType()).Where((Element element) => element.Category != null && targetIds.Contains(element.Category.Id.Value)).ToList();
		HashSet<long> hiddenCategoryIds = new HashSet<long>();
		foreach (Category item in list)
		{
			try
			{
				if (((View)view).CanCategoryBeHidden(item.Id))
				{
					((View)view).SetCategoryHidden(item.Id, true);
					if (((View)view).GetCategoryHidden(item.Id))
					{
						hiddenCategoryIds.Add(item.Id.Value);
					}
				}
			}
			catch
			{
			}
		}
		List<ElementId> list3 = new List<ElementId>();
		List<Element> list4 = new List<Element>();
		foreach (Element item2 in list2)
		{
			try
			{
				if (!hiddenCategoryIds.Contains(item2.Category.Id.Value))
				{
					if (item2.CanBeHidden((View)(object)view))
					{
						list3.Add(item2.Id);
					}
					else
					{
						list4.Add(item2);
					}
				}
			}
			catch
			{
			}
		}
		if (list3.Count > 0)
		{
			((View)view).HideElements((ICollection<ElementId>)list3.Distinct().ToList());
		}
		List<Element> list5 = list2.Where((Element element) =>
		{
			if (!hiddenCategoryIds.Contains(element.Category.Id.Value))
			{
				try
				{
					return !element.IsHidden((View)(object)view);
				}
				catch
				{
					return true;
				}
			}
			return false;
		}).ToList();
		if (list4.Count <= 0 && list5.Count <= 0)
		{
			return;
		}
		string text = string.Join(", ", list.Select((Category category) => category.Name).Distinct().Take(5));
		throw new InvalidOperationException("Revit could not reliably hide all " + displayName + " in the temporary NWC export view (" + text + "). No NWC was exported. Hide these categories in Visibility/Graphics (VV/VG) for the source 3D view, or turn off Export Links if the remaining objects are inside a linked model, then retry.");
	}

	private static void ApplyHostCategoryVisibilityToNwcLinks(View3D view, Document doc)
	{
		//IL_0003: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Expected Obj, but got Unknown
		foreach (RevitLinkInstance item in ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance))).Cast<RevitLinkInstance>())
		{
			try
			{
				RevitLinkGraphicsSettings val = new RevitLinkGraphicsSettings();
				val.LinkVisibilityType = (LinkVisibility)0;
				((View)view).SetLinkOverrides(((Element)item).Id, val);
			}
			catch (Exception innerException)
			{
				throw new InvalidOperationException("Revit could not apply the temporary host-view visibility rules to linked model '" + ((Element)item).Name + "'. No NWC was exported. Turn off Export Links or hide the categories in the linked model's export view, then retry.", innerException);
			}
		}
	}

	private static string ExpandNwcName(string template, string project, string date, string viewName = "")
	{
		string s = (template ?? "{Project}_{Date}").Replace("{Project}", project ?? "").Replace("{Date}", date ?? "").Replace("{ViewName}", viewName ?? "");
		return SafeFileName(s);
	}

	private static string ExportPdf(Document doc, PdfExportRequest request)
	{
		//IL_006f: Unknown result type (might be due to invalid IL or missing references)
		//IL_06ea: Unknown result type (might be due to invalid IL or missing references)
		//IL_06ef: Unknown result type (might be due to invalid IL or missing references)
		//IL_06f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_0701: Unknown result type (might be due to invalid IL or missing references)
		//IL_070b: Expected Obj, but got Unknown
		//IL_083e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0844: Invalid comparison between Unknown and I4
		//IL_084c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0853: Invalid comparison between Unknown and I4
		//IL_085b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0862: Invalid comparison between Unknown and I4
		if (request == null || string.IsNullOrWhiteSpace(request.Folder) || !Directory.Exists(request.Folder))
		{
			throw new DirectoryNotFoundException("Choose an existing output folder.");
		}
		HashSet<long> selected = new HashSet<long>(request.SheetIds ?? new List<long>());
		List<ViewSheet> list = (from ViewSheet s in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
			where !s.IsPlaceholder && selected.Contains(((Element)s).Id.Value)
			select s).ToList();
		if (list.Count == 0)
		{
			throw new InvalidOperationException("Select at least one exportable sheet.");
		}
		string project = Path.GetFileNameWithoutExtension(doc.Title);
		string date = DateTime.Now.ToString("yyyyMMdd");
		string text = SafeFileName(project + "_Export_" + DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture));
		string text2 = Path.Combine(request.Folder, text);
		int num = 2;
		while (Directory.Exists(text2) || File.Exists(text2))
		{
			text2 = Path.Combine(request.Folder, text + "_" + num);
			num++;
		}
		request.ResultFolder = text2;
		string pdfFolder = Path.Combine(text2, "PDF");
		string dwgFolder = Path.Combine(text2, "DWG");
		Directory.CreateDirectory(pdfFolder);
		if (request.ExportDwg)
		{
			Directory.CreateDirectory(dwgFolder);
		}
		Dictionary<long, string> dictionary = list.ToDictionary((ViewSheet sheet) => ((Element)sheet).Id.Value, (ViewSheet sheet) => ExpandPdfName(request.Template, project, date, sheet.SheetNumber, ((Element)sheet).Name));
		HashSet<string> hashSet = new HashSet<string>(from @group in dictionary.Values.GroupBy((string name) => name, StringComparer.OrdinalIgnoreCase)
			where @group.Count() > 1
			select @group.Key, StringComparer.OrdinalIgnoreCase);
		Dictionary<long, string> plannedNames = new Dictionary<long, string>();
		HashSet<string> hashSet2 = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (ViewSheet item in list)
		{
			string text3 = dictionary[((Element)item).Id.Value];
			string text4 = (hashSet.Contains(text3) ? SafeFileName(text3 + "-" + item.SheetNumber) : text3);
			if (!hashSet2.Add(text4))
			{
				string text5 = SafeFileName(item.SheetNumber);
				text4 = text3 + "-" + text5;
				int num2 = 2;
				while (!hashSet2.Add(text4))
				{
					text4 = text3 + "-" + text5 + "-" + num2;
					num2++;
				}
			}
			plannedNames[((Element)item).Id.Value] = text4;
		}
		string text6 = ExpandPdfName(request.Template, project, date, "Sheets", "");
		List<string> list2 = new List<string>();
		if (request.Combine)
		{
			list2.Add(Path.Combine(pdfFolder, text6 + ".pdf"));
		}
		else
		{
			list2.AddRange(list.Select((ViewSheet sheet) => Path.Combine(pdfFolder, plannedNames[((Element)sheet).Id.Value] + ".pdf")));
		}
		if (request.ExportDwg)
		{
			list2.AddRange(list.Select((ViewSheet sheet) => Path.Combine(dwgFolder, plannedNames[((Element)sheet).Id.Value] + ".dwg")));
		}
		request.OutputFiles = list2;
		string text7 = list2.FirstOrDefault(File.Exists);
		if (text7 != null)
		{
			throw new IOException("Output already exists. Choose another output folder or naming template: " + text7);
		}
		int num3 = 0;
		int total = (request.Combine ? 1 : list.Count) + (request.ExportDwg ? list.Count : 0);
		Indicator.SetStage("Exporting PDF…");
		if (request.Combine)
		{
			string text8 = text6;
			PDFExportOptions val = BuildPdfOptions(request);
			try
			{
				val.Combine = true;
				val.FileName = text8;
				if (!doc.Export(pdfFolder, (IList<ElementId>)list.Select((ViewSheet s) => ((Element)s).Id).ToList(), val))
				{
					throw new IOException("Revit reported that the combined PDF export did not complete.");
				}
			}
			finally
			{
				((IDisposable)val)?.Dispose();
			}
			if (!File.Exists(Path.Combine(pdfFolder, text8 + ".pdf")))
			{
				throw new IOException("Revit did not create the expected combined PDF.");
			}
			num3 = 1;
			Indicator.SetProgress(num3, total, "Combined PDF completed.");
		}
		else
		{
			foreach (ViewSheet item2 in list)
			{
				string text9 = plannedNames[((Element)item2).Id.Value];
				PDFExportOptions val2 = BuildPdfOptions(request);
				try
				{
					val2.Combine = true;
					val2.FileName = text9;
					if (!doc.Export(pdfFolder, (IList<ElementId>)new List<ElementId> { ((Element)item2).Id }, val2))
					{
						throw new IOException("Revit reported that PDF export did not complete for sheet " + item2.SheetNumber + ".");
					}
				}
				finally
				{
					((IDisposable)val2)?.Dispose();
				}
				if (!File.Exists(Path.Combine(pdfFolder, text9 + ".pdf")))
				{
					throw new IOException("Revit did not create the expected PDF for sheet " + item2.SheetNumber + ".");
				}
				num3++;
				Indicator.SetProgress(num3, total, "PDF completed: " + item2.SheetNumber);
			}
		}
		int num4 = 0;
		if (request.ExportDwg)
		{
			DWGExportOptions val3 = new DWGExportOptions
			{
				FileVersion = request.DwgVersion,
				MergedViews = true
			};
			try
			{
				foreach (ViewSheet item3 in list)
				{
					string text10 = plannedNames[((Element)item3).Id.Value];
					HashSet<string> before = new HashSet<string>(Directory.GetFiles(dwgFolder, "*.dwg"), StringComparer.OrdinalIgnoreCase);
					if (!doc.Export(dwgFolder, text10, (ICollection<ElementId>)new List<ElementId> { ((Element)item3).Id }, val3))
					{
						throw new IOException("Revit could not export DWG for sheet " + item3.SheetNumber + ".");
					}
					string text11 = Path.Combine(dwgFolder, text10 + ".dwg");
					if (!File.Exists(text11))
					{
						string[] array = (from path in Directory.GetFiles(dwgFolder, "*.dwg")
							where !before.Contains(path)
							select path).ToArray();
						if (array.Length != 1)
						{
							throw new IOException("Revit did not produce one DWG for sheet " + item3.SheetNumber + ".");
						}
						File.Move(array[0], text11);
					}
					string text12;
					if ((int)request.DwgVersion == 3)
					{
						text12 = "AC1021";
					}
					else if ((int)request.DwgVersion == 16)
					{
						text12 = "AC1024";
					}
					else
					{
						text12 = (((int)request.DwgVersion == 22) ? "AC1027" : "AC1032");
					}
					byte[] array2 = new byte[6];
					using (FileStream fileStream = File.OpenRead(text11))
					{
						if (fileStream.Read(array2, 0, array2.Length) != array2.Length)
						{
							throw new IOException("The exported DWG is incomplete.");
						}
					}
					if (Encoding.ASCII.GetString(array2) != text12)
					{
						throw new IOException("The DWG header does not match the selected AutoCAD version.");
					}
					num4++;
					Indicator.SetProgress(num3 + num4, total, "DWG completed: " + item3.SheetNumber);
				}
			}
			finally
			{
				((IDisposable)val3)?.Dispose();
			}
		}
		string text13 = (request.Combine ? (list.Count.ToString(CultureInfo.InvariantCulture) + " sheet(s) combined into one PDF") : (num3.ToString(CultureInfo.InvariantCulture) + " PDF file(s)"));
		return "Export completed: " + text13 + ((num4 > 0) ? (" and " + num4.ToString(CultureInfo.InvariantCulture) + " DWG file(s)") : "") + " in " + pdfFolder + (request.ExportDwg ? (" and " + dwgFolder + " (" + ((object)request.DwgVersion/*cast due to constrained. prefix*/).ToString().Replace("R", "DWG ") + ")") : "") + ".";
	}

	private static PDFExportOptions BuildPdfOptions(PdfExportRequest request)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Expected Obj, but got Unknown
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		PDFExportOptions val = new PDFExportOptions();
		val.Combine = true;
		val.PaperFormat = (ExportPaperFormat)Enum.Parse(typeof(ExportPaperFormat), string.IsNullOrWhiteSpace(request.PaperFormat) ? "Default" : request.PaperFormat);
		val.PaperOrientation = (PageOrientationType)Enum.Parse(typeof(PageOrientationType), string.IsNullOrWhiteSpace(request.Orientation) ? "Auto" : request.Orientation);
		val.ColorDepth = (ColorDepthType)Enum.Parse(typeof(ColorDepthType), string.IsNullOrWhiteSpace(request.ColorDepth) ? "Color" : request.ColorDepth);
		val.PaperPlacement = (PaperPlacementType)Enum.Parse(typeof(PaperPlacementType), string.IsNullOrWhiteSpace(request.PaperPlacement) ? "Center" : request.PaperPlacement);
		val.HideCropBoundaries = request.HideCropBoundaries;
		val.AlwaysUseRaster = request.AlwaysUseRaster;
		val.HideScopeBoxes = request.HideScopeBoxes;
		val.HideReferencePlane = request.HideReferencePlane;
		val.HideUnreferencedViewTags = request.HideUnreferencedViewTags;
		val.ReplaceHalftoneWithThinLines = request.ReplaceHalftoneWithThinLines;
		val.MaskCoincidentLines = request.MaskCoincidentLines;
		return val;
	}

	private static string ExpandPdfName(string template, string project, string date, string number, string name)
	{
		string text = (template ?? "{Project}_{Date}").Replace("{Project}", project ?? "").Replace("{Date}", date ?? "").Replace("{SheetNumber}", number ?? "")
			.Replace("{SheetName}", name ?? "");
		text = text.Trim().TrimEnd('.');
		while (text.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) || text.EndsWith(".dwg", StringComparison.OrdinalIgnoreCase))
		{
			text = text.Substring(0, text.Length - 4).TrimEnd();
		}
		return SafeFileName(text);
	}

	private static string SafeFileName(string s)
	{
		char[] invalidFileNameChars = Path.GetInvalidFileNameChars();
		foreach (char oldChar in invalidFileNameChars)
		{
			s = s.Replace(oldChar, '_');
		}
		return string.IsNullOrWhiteSpace(s) ? "BIMlify_Sheets" : s;
	}
}
