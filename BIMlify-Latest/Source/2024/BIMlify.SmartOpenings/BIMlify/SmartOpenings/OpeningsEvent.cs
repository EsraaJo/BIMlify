using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using Autodesk.Revit.UI.Selection;
using BIMlify.CleanerUi;
using BIMlify.ProgressOverlay;

namespace BIMlify.SmartOpenings;

internal sealed class OpeningsEvent : IExternalEventHandler
{
	private sealed class AutoJob
	{
		internal Document Source;

		internal Transform Transform;

		internal List<ElementId> Services;

		internal int Index;

		internal int PairIndex;

		internal int CreateIndex;

		internal int Created;

		internal List<ElementId> Hosts = new List<ElementId>();

		internal Element Service;

		internal BoundingBoxXYZ Bounds;

		internal bool Structural;

		internal bool Commit;

		internal bool Cancelled;

		internal bool Creating;

		internal bool Deleting;

		internal bool ManualSave;

		internal double Clearance;

		internal string Shape;

		internal string SourceKey;

		internal int FailedChecks;

		internal string FirstSaveError;

		internal string FirstSaveNote;

		internal List<Opening> Existing;

		internal readonly List<OpeningCandidate> Pending = new List<OpeningCandidate>();
	}

	private AutoJob autoJob;

	private System.Windows.Forms.Timer autoTimer;

	private Form linkPreviewWindow;

	private Label linkPreviewStatus;

	private LinkedOpeningCopy.PreviewRow locatePreviewRow;

	private long locatePreviewLinkId;

	private readonly SmartOpeningsForm form;

	private readonly ExternalEvent externalEvent;

	private string operation;

	private ElementId locateId;

	private List<ElementId> locateIds;

	private Document candidateProject;

	private bool busy;

	private readonly List<OpeningCandidate> candidates = new List<OpeningCandidate>();

	private bool syncDisposed;

	private void StartAuto(UIDocument ui, bool structural, bool commit)
	{
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0049: Expected Obj, but got Unknown
		//IL_00c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Expected Obj, but got Unknown
		//IL_010d: Unknown result type (might be due to invalid IL or missing references)
		//IL_011c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0126: Expected Obj, but got Unknown
		//IL_0133: Unknown result type (might be due to invalid IL or missing references)
		//IL_013d: Expected Obj, but got Unknown
		//IL_014a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0154: Expected Obj, but got Unknown
		//IL_0157: Unknown result type (might be due to invalid IL or missing references)
		//IL_0161: Expected Obj, but got Unknown
		//IL_01c0: Unknown result type (might be due to invalid IL or missing references)
		long selectedSourceLinkId = form.SelectedSourceLinkId;
		if (selectedSourceLinkId == 0)
		{
			throw new InvalidOperationException("Choose a service source model first.");
		}
		Document val = ui.Document;
		Transform transform = null;
		if (selectedSourceLinkId > 0)
		{
			Element element = ui.Document.GetElement(new ElementId(selectedSourceLinkId));
			RevitLinkInstance val2 = (RevitLinkInstance)(object)((element is RevitLinkInstance) ? element : null);
			val = ((val2 != null) ? val2.GetLinkDocument() : null);
			transform = ((val2 != null) ? ((Instance)val2).GetTotalTransform() : null);
			if (val == null)
			{
				throw new InvalidOperationException("The selected link is unavailable.");
			}
		}
		List<BuiltInCategory> list = ServiceCategories.Get(structural);
		autoJob = new AutoJob
		{
			Source = val,
			Transform = transform,
			Structural = structural,
			Commit = commit,
			SourceKey = ((selectedSourceLinkId > 0) ? ui.Document.GetElement(new ElementId(selectedSourceLinkId)).UniqueId : "HOST"),
			Clearance = UnitUtils.ConvertToInternalUnits(form.ClearanceMm, UnitTypeId.Millimeters),
			Shape = form.Shape,
			Services = (from val3 in ((IEnumerable<Element>)new FilteredElementCollector(val).WherePasses((ElementFilter)new LogicalOrFilter((IList<ElementFilter>)new List<ElementFilter>
				{
					(ElementFilter)new ElementMulticategoryFilter((ICollection<BuiltInCategory>)list),
					(ElementFilter)new ElementClassFilter(typeof(FamilyInstance)),
					(ElementFilter)new ElementClassFilter(typeof(DirectShape))
				})).WhereElementIsNotElementType()).Where((Element val3) =>
				{
					//IL_000e: Unknown result type (might be due to invalid IL or missing references)
					//IL_0014: Invalid comparison between Unknown and I4
					return val3.Category != null && (int)val3.Category.CategoryType == 1 && val3.Category.Id.Value != -2000023 && val3.Category.Id.Value != -2000014;
				})
				select val3.Id).ToList(),
			Existing = ((IEnumerable)new FilteredElementCollector(ui.Document).OfClass(typeof(Opening))).Cast<Opening>().ToList()
		};
		candidates.Clear();
		candidates.AddRange(OpeningRecords.Read(ui.Document));
		form.StartWorkflow(structural ? "Structural" : "MEP");
		form.SetAutoBusy(value: true);
		form.ShowAfterAction("Automatic openings: preparing services… Cancel stops between host checks.");
		ScheduleAuto();
	}

	private void StartSaveChanges(UIDocument ui)
	{
		List<OpeningCandidate> list = candidates.Where((OpeningCandidate item) => item.CreatedOpeningId == (ElementId)null || item.HasEdits).ToList();
		if (list.Count == 0)
		{
			form.ShowAfterAction("No pending changes to save.");
			OperationNotice.Show(form.FindForm(), "Opening changes", "No pending shape or dimension changes were found.");
			return;
		}
		if (list.Count <= 5)
		{
			Create(ui);
			return;
		}
		autoJob = new AutoJob
		{
			Source = ui.Document,
			Creating = true,
			Commit = true,
			ManualSave = true
		};
		autoJob.Pending.AddRange(list);
		form.SetAutoBusy(value: true);
		form.ShowAfterAction("Saving " + list.Count + " opening change(s)…");
		ScheduleAuto();
	}

	private void ScheduleAuto()
	{
		if (autoJob == null)
		{
			return;
		}
		if (autoTimer == null)
		{
			autoTimer = new System.Windows.Forms.Timer
			{
				Interval = 40
			};
			autoTimer.Tick += (object sender, EventArgs args) =>
			{
				//IL_0057: Unknown result type (might be due to invalid IL or missing references)
				//IL_005c: Unknown result type (might be due to invalid IL or missing references)
				//IL_005d: Unknown result type (might be due to invalid IL or missing references)
				//IL_005f: Invalid comparison between Unknown and I4
				//IL_0061: Unknown result type (might be due to invalid IL or missing references)
				//IL_0063: Invalid comparison between Unknown and I4
				autoTimer.Stop();
				if (autoJob == null || busy)
				{
					if (autoJob != null)
					{
						autoTimer.Start();
					}
					return;
				}
				operation = "auto-tick";
				busy = true;
				try
				{
					ExternalEventRequest val = externalEvent.Raise();
					if ((int)val == 2 || (int)val == 3)
					{
						busy = false;
						autoTimer.Start();
					}
				}
				catch (Exception ex)
				{
					busy = false;
					FinishAuto("Automatic openings stopped: " + ex.Message);
				}
			};
		}
		autoTimer.Start();
	}

	private void FinishAuto(string message)
	{
		bool flag = autoJob != null && (autoJob.ManualSave || autoJob.Deleting);
		autoTimer?.Stop();
		autoJob = null;
		form.SetAutoBusy(value: false);
		form.SetCandidates(candidates, "Openings");
		form.ShowAfterAction(message);
		if (flag)
		{
			OperationNotice.Show(form.FindForm(), "Opening changes", message);
		}
	}

	private void RunAutoTick(UIDocument ui)
	{
		Stopwatch stopwatch = Stopwatch.StartNew();
		bool flag = autoJob != null && autoJob.Creating;
		int num = 0;
		while (autoJob != null && num < (flag ? 1 : 16))
		{
			RunAutoUnit(ui);
			if (stopwatch.ElapsedMilliseconds >= 40 || (autoJob != null && autoJob.Creating))
			{
				break;
			}
			num++;
		}
		ScheduleAuto();
	}

	private void RunAutoUnit(UIDocument ui)
	{
		//IL_054c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0553: Expected Obj, but got Unknown
		//IL_0577: Unknown result type (might be due to invalid IL or missing references)
		//IL_057e: Expected Obj, but got Unknown
		//IL_05c1: Unknown result type (might be due to invalid IL or missing references)
		//IL_05c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_05d2: Expected Obj, but got Unknown
		//IL_05d4: Unknown result type (might be due to invalid IL or missing references)
		//IL_05de: Expected Obj, but got Unknown
		AutoJob autoJob = this.autoJob;
		if (autoJob == null)
		{
			return;
		}
		if (autoJob.Cancelled)
		{
			FinishAuto(autoJob.Deleting ? "Deletion cancelled. Completed deletions were kept." : "Automatic openings cancelled. Completed host cuts remain saved in this project.");
			return;
		}
		if (!autoJob.Source.IsValidObject)
		{
			throw new InvalidOperationException("The service model is no longer available.");
		}
		if (autoJob.Deleting)
		{
			RunDeleteUnit(ui, autoJob);
		}
		else if (autoJob.Creating)
		{
			if (autoJob.CreateIndex >= autoJob.Pending.Count)
			{
				FinishAuto(autoJob.Created + " opening(s) saved; " + (autoJob.Pending.Count - autoJob.Created) + " could not be cut; " + autoJob.FailedChecks + " geometry check(s) skipped. Save the RVT to retain changes." + ((autoJob.FirstSaveError == null) ? "" : (" Not saved: " + autoJob.FirstSaveError)) + ((autoJob.FirstSaveNote == null) ? "" : ("\n\n" + autoJob.FirstSaveNote)));
				return;
			}
			OpeningCandidate openingCandidate = autoJob.Pending[autoJob.CreateIndex++];
			ElementId createdOpeningId = openingCandidate.CreatedOpeningId;
			bool hasEdits = openingCandidate.HasEdits;
			Create(ui, openingCandidate);
			if (openingCandidate.CreatedOpeningId != (ElementId)null && (createdOpeningId == (ElementId)null || openingCandidate.CreatedOpeningId != createdOpeningId || (hasEdits && !openingCandidate.HasEdits)))
			{
				autoJob.Created++;
			}
			if (openingCandidate.SaveError != null && autoJob.FirstSaveError == null)
			{
				autoJob.FirstSaveError = openingCandidate.SaveError;
			}
			if (openingCandidate.SaveError == null && openingCandidate.SaveNote != null && autoJob.FirstSaveNote == null)
			{
				autoJob.FirstSaveNote = openingCandidate.SaveNote;
			}
			form.ShowAfterAction("Automatic openings: saving " + autoJob.CreateIndex + " / " + autoJob.Pending.Count + "; " + autoJob.Created + " host cuts saved.");
		}
		else
		{
			if (autoJob.PairIndex < autoJob.Hosts.Count)
			{
				Element element = ui.Document.GetElement(autoJob.Hosts[autoJob.PairIndex++]);
				if (element == null || autoJob.Service == null)
				{
					return;
				}
				try
				{
					bool circle = autoJob.Shape == "Circular" || (autoJob.Shape == "Auto by service" && IsRoundService(autoJob.Service));
					OpeningCandidate item = ForMep(element, autoJob.Service, element.get_BoundingBox(null), autoJob.Bounds, autoJob.Clearance, circle, autoJob.Transform, Math.Max(autoJob.Clearance, 125.0 / 381.0));
					if (item != null && !HasExistingOpening(autoJob.Existing, item))
					{
						item.PreviewTab = (autoJob.Structural ? "Structural" : "MEP");
						item.ServiceKey = autoJob.SourceKey + ":" + autoJob.Service.UniqueId;
						if (!candidates.Any((OpeningCandidate c) => c.HostId == item.HostId && (c.ServiceKey == item.ServiceKey || (c.Center.DistanceTo(item.Center) < 0.003 && Math.Abs(c.Width - item.Width) < 0.003 && Math.Abs(c.Height - item.Height) < 0.003))))
						{
							candidates.Add(item);
							autoJob.Pending.Add(item);
						}
					}
					return;
				}
				catch
				{
					autoJob.FailedChecks++;
					return;
				}
			}
			if (autoJob.Index < autoJob.Services.Count)
			{
				autoJob.Service = autoJob.Source.GetElement(autoJob.Services[autoJob.Index++]);
				autoJob.Hosts.Clear();
				autoJob.PairIndex = 0;
				Element service = autoJob.Service;
				BoundingBoxXYZ val = ((service != null) ? service.get_BoundingBox(null) : null);
				if (val != null)
				{
					autoJob.Bounds = ((autoJob.Transform == null) ? val : TransformBounds(val, autoJob.Transform));
					XYZ val2 = new XYZ(Math.Max(autoJob.Clearance, 125.0 / 381.0), Math.Max(autoJob.Clearance, 125.0 / 381.0), Math.Max(autoJob.Clearance, 125.0 / 381.0));
					Outline val3 = new Outline(autoJob.Bounds.Min - val2, autoJob.Bounds.Max + val2);
					try
					{
						List<BuiltInCategory> list = new List<BuiltInCategory>
						{
							(BuiltInCategory)(-2000011),
							(BuiltInCategory)(-2000032),
							(BuiltInCategory)(-2000035),
							(BuiltInCategory)(-2000038)
						};
						autoJob.Hosts = new FilteredElementCollector(ui.Document).WherePasses((ElementFilter)new ElementMulticategoryFilter((ICollection<BuiltInCategory>)list)).WherePasses((ElementFilter)new BoundingBoxIntersectsFilter(val3)).WhereElementIsNotElementType()
							.ToElementIds()
							.ToList();
					}
					finally
					{
						((IDisposable)val3)?.Dispose();
					}
				}
				form.ShowAfterAction("Automatic openings: checking service " + autoJob.Index + " / " + autoJob.Services.Count + "; " + autoJob.Pending.Count + " valid host crossings.");
			}
			else if (!autoJob.Commit)
			{
				FinishAuto(autoJob.Pending.Count + " host crossings prepared. Choose Save Changes to create them.");
			}
			else
			{
				autoJob.Creating = true;
			}
		}
	}

	private void ShowLinkedPreview(UIDocument ui)
	{
		long linkId = form.SelectedCopyLinkId;
		List<LinkedOpeningCopy.PreviewRow> rows = new List<LinkedOpeningCopy.PreviewRow>();
		LinkedOpeningCopy.Preview(ui.Document, linkId, out var _, rows);
		linkPreviewWindow?.Close();
		Form dialog = DashboardEnhancements.CreateSettingsStyleDialog();
		linkPreviewWindow = dialog;
		dialog.Text = "BIMlify — Preview Openings";
		dialog.Size = new Size(690, 480);
		dialog.MinimumSize = new Size(550, 340);
		dialog.StartPosition = FormStartPosition.CenterParent;
		dialog.MaximizeBox = false;
		dialog.MinimizeBox = false;
		dialog.ShowInTaskbar = false;
		dialog.Font = new Font("Segoe UI", 8.5f);
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(16, 10, 16, 10),
			BackColor = Color.FromArgb(238, 241, 245)
		};
		Label heading = new Label
		{
			Text = rows.Count + " linked opening(s) detected",
			Dock = DockStyle.Top,
			Height = 42,
			ForeColor = Color.FromArgb(55, 67, 79),
			TextAlign = ContentAlignment.MiddleLeft
		};
		linkPreviewStatus = heading;
		DataGridView grid = new DataGridView
		{
			Dock = DockStyle.Fill,
			ReadOnly = true,
			RowHeadersVisible = false,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			BackgroundColor = Color.White
		};
		grid.Columns.Add("Id", "Linked ID");
		grid.Columns.Add("Shape", "Shape");
		grid.Columns.Add("Width", "Width / Ø (mm)");
		grid.Columns.Add("Height", "Height (mm)");
		grid.Columns.Add("Status", "Copy status");
		ReportGridStyle.Apply(grid);
		grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
		grid.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.True;
		grid.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 4, 4, 4);
		grid.Columns[2].MinimumWidth = 110;
		grid.Columns[3].MinimumWidth = 92;
		grid.Columns[4].FillWeight = 145f;
		foreach (LinkedOpeningCopy.PreviewRow item in rows)
		{
			DataGridViewRowCollection rows2 = grid.Rows;
			DataGridViewRowCollection rows3 = grid.Rows;
			object[] values = Cells(item);
			rows2[rows3.Add(values)].Tag = item;
		}
		panel.Controls.Add(grid);
		panel.Controls.Add(heading);
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			Height = 56,
			FlowDirection = FlowDirection.RightToLeft,
			Padding = new Padding(12),
			BackColor = Color.FromArgb(216, 221, 227),
			WrapContents = false
		};
		Button button = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.None);
		button.Click += (object sender, EventArgs args) =>
		{
			dialog.Close();
		};
		Button locate = DashboardEnhancements.CreateSettingsStyleButton("Locate Elements", DialogResult.None);
		Button button2 = DashboardEnhancements.CreateSettingsStyleButton("Export CSV", DialogResult.None);
		locate.Width = 126;
		button2.Width = 110;
		locate.Enabled = grid.SelectedRows.Count > 0;
		button2.Enabled = rows.Count > 0;
		grid.SelectionChanged += (object sender, EventArgs args) =>
		{
			locate.Enabled = grid.SelectedRows.Count > 0;
		};
		locate.Click += (object sender, EventArgs args) =>
		{
			if (grid.SelectedRows.Count != 0 && grid.SelectedRows[0].Tag is LinkedOpeningCopy.PreviewRow previewRow)
			{
				if (busy || autoJob != null)
				{
					heading.Text = "Wait for the current Revit action to finish.";
				}
				else
				{
					locatePreviewRow = previewRow;
					locatePreviewLinkId = linkId;
					Request("locate-link-preview");
				}
			}
		};
		button2.Click += (object sender, EventArgs args) =>
		{
			using SaveFileDialog saveFileDialog = new SaveFileDialog
			{
				Filter = "CSV (*.csv)|*.csv",
				FileName = "Linked Openings.csv",
				AddExtension = true
			};
			if (saveFileDialog.ShowDialog(dialog) != DialogResult.OK)
			{
				return;
			}
			try
			{
				File.WriteAllLines(saveFileDialog.FileName, new string[1] { "Linked ID,Shape,Width or diameter (mm),Height (mm),Copy status" }.Concat(rows.Select((LinkedOpeningCopy.PreviewRow row) => string.Join(",", Cells(row).Select(Quote)))));
				ExportCompletion.Show(dialog, rows.Count + " opening(s) exported.", Path.GetDirectoryName(saveFileDialog.FileName), new List<string> { saveFileDialog.FileName });
			}
			catch (Exception ex)
			{
				OperationNotice.Show(dialog, "Export failed", ex.Message);
			}
		};
		Button button3 = DashboardEnhancements.CreateSettingsStyleButton("VV / VG", DialogResult.None);
		button3.Width = 94;
		button3.AccessibleName = "Open Visibility / Graphics for the active Revit view";
		button3.Click += (object sender, EventArgs args) =>
		{
			if (busy || autoJob != null)
			{
				SetLinkedPreviewStatus("Wait for the current Revit action to finish.");
			}
			else
			{
				Request("linked-preview-vg");
			}
		};
		flowLayoutPanel.Controls.AddRange(new Control[4] { button, button2, locate, button3 });
		dialog.Controls.Add(panel);
		dialog.Controls.Add(flowLayoutPanel);
		DashboardEnhancements.AddSettingsStyleTitleBar(dialog);
		DashboardEnhancements.ApplySettingsStyleWindowCorners(dialog);
		dialog.FormClosed += (object sender, FormClosedEventArgs args) =>
		{
			if (linkPreviewWindow == dialog)
			{
				linkPreviewWindow = null;
				linkPreviewStatus = null;
			}
			OpeningEditPreview.Request(candidateProject, null);
		};
		dialog.Show(form.FindForm());
		static string[] Cells(LinkedOpeningCopy.PreviewRow row)
		{
			OpeningCandidate opening = row.Opening;
			return new string[5]
			{
				opening.CreatedOpeningId.Value.ToString(CultureInfo.InvariantCulture),
				opening.SupportedProfile ? opening.ShapeName : "Unsupported",
				Mm(opening.Width),
				Mm(opening.Height),
				row.Status
			};
		}
		static string Mm(double value)
		{
			return (value > 0.0) ? (value * 304.8).ToString("0.###", CultureInfo.InvariantCulture) : "";
		}
		static string Quote(string value)
		{
			return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
		}
	}

	private void SetLinkedPreviewStatus(string message)
	{
		if (linkPreviewStatus != null && !linkPreviewStatus.IsDisposed)
		{
			linkPreviewStatus.Text = message;
		}
	}

	private void ReportLinkedVisibilityIssue(string message)
	{
		SetLinkedPreviewStatus(message);
		if (linkPreviewWindow != null && !linkPreviewWindow.IsDisposed)
		{
			OperationNotice.Show(linkPreviewWindow, "Locate linked opening", message);
		}
	}

	private void OpenLinkedPreviewVisibility(UIApplication application)
	{
		RevitCommandId val = RevitCommandId.LookupPostableCommandId((PostableCommand)33175);
		if (val == null || !application.CanPostCommand(val))
		{
			SetLinkedPreviewStatus("VV / VG is unavailable in this view. Activate a model view and try again.");
			return;
		}
		SetLinkedPreviewStatus("In Visibility / Graphics, open Revit Links and enable the link. Then try Locate Elements again.");
		DashboardEnhancements.PostVisibilityGraphics(application, linkPreviewWindow);
	}

	private void LocateLinkedPreview(UIDocument ui)
	{
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0047: Expected Obj, but got Unknown
		//IL_01c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d0: Expected Obj, but got Unknown
		//IL_01e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_01eb: Expected Obj, but got Unknown
		//IL_02e8: Unknown result type (might be due to invalid IL or missing references)
		OpeningCandidate openingCandidate = locatePreviewRow?.Opening;
		locatePreviewRow = null;
		if (openingCandidate == null)
		{
			return;
		}
		Element element = ui.Document.GetElement(new ElementId(locatePreviewLinkId));
		RevitLinkInstance link = (RevitLinkInstance)(object)((element is RevitLinkInstance) ? element : null);
		RevitLinkInstance val = link;
		Document val2 = ((val != null) ? val.GetLinkDocument() : null);
		if (val2 == null)
		{
			ReportLinkedVisibilityIssue("The link is unloaded or unavailable. Load or reload it in Manage Links, then reopen this preview.");
			return;
		}
		Element element2 = val2.GetElement(openingCandidate.CreatedOpeningId);
		if (element2 == null)
		{
			SetLinkedPreviewStatus("This opening is no longer in the link. Refresh the preview.");
			return;
		}
		View activeView = ui.ActiveView;
		UIView val3 = ui.GetOpenUIViews().FirstOrDefault((UIView item) => item.ViewId == ((Element)activeView).Id);
		if (val3 == null || !FilteredElementCollector.IsViewValidForElementIteration(ui.Document, ((Element)activeView).Id))
		{
			SetLinkedPreviewStatus("Open a model view to locate the linked opening.");
			return;
		}
		if (((Element)link).IsHidden(activeView) || (((Element)link).Category != null && activeView.CanCategoryBeHidden(((Element)link).Category.Id) && activeView.GetCategoryHidden(((Element)link).Category.Id)) || (activeView.IsTemporaryHideIsolateActive() && !activeView.IsElementVisibleInTemporaryViewMode((TemporaryViewMode)2, ((Element)link).Id)))
		{
			ReportLinkedVisibilityIssue("The link is hidden in this view. Use VV / VG, Reveal Hidden Elements, or reset Temporary Hide/Isolate.");
			return;
		}
		FilteredElementCollector val4 = new FilteredElementCollector(ui.Document, ((Element)activeView).Id, ((Element)link).Id);
		try
		{
			ElementIdSetFilter val5 = new ElementIdSetFilter((ICollection<ElementId>)new ElementId[1] { element2.Id });
			bool flag = val4.WherePasses((ElementFilter)(object)val5).FirstElementId() == element2.Id;
			BoundingBoxXYZ val6 = element2.get_BoundingBox(null);
			XYZ val7 = ((val6 == null) ? openingCandidate.Center : ((Instance)link).GetTotalTransform().OfPoint((val6.Min + val6.Max) / 2.0));
			if (val7 == null)
			{
				SetLinkedPreviewStatus("Revit could not find a location for this linked opening.");
				return;
			}
			double num = Math.Max(1.0, Math.Max(openingCandidate.Width, openingCandidate.Height));
			XYZ val8 = (activeView.RightDirection + activeView.UpDirection) * num;
			val3.ZoomAndCenterRectangle(val7 - val8, val7 + val8);
			try
			{
				ui.Selection.SetReferences((IList<Reference>)new Reference[1] { new Reference(element2).CreateLinkReference(link) });
			}
			catch (ArgumentException)
			{
				SetLinkedPreviewStatus("Revit could not select this linked element. Check VV / VG and whether Select Links is enabled.");
				return;
			}
			bool flag2 = ui.Selection.GetReferences().Any((Reference reference) => reference.ElementId == ((Element)link).Id && reference.LinkedElementId == element2.Id);
			if (openingCandidate.SupportedProfile && openingCandidate.Center != null)
			{
				OpeningEditPreview.Request(ui.Document, openingCandidate);
			}
			ui.RefreshActiveView();
			if (!flag2)
			{
				ReportLinkedVisibilityIssue("Revit did not select this linked opening. Check VV / VG and whether Select Links is enabled.");
			}
			else if (!flag)
			{
				ReportLinkedVisibilityIssue("Opening #" + element2.Id.Value + " selected, but Revit reports no visible geometry here. Check VV / VG or try a 3D view.");
			}
			else
			{
				SetLinkedPreviewStatus("Selected and located linked opening #" + element2.Id.Value + ".");
			}
		}
		finally
		{
			((IDisposable)val4)?.Dispose();
		}
	}

	private void StartDelete(UIDocument ui)
	{
		HashSet<ElementId> ids = new HashSet<ElementId>(locateIds ?? new List<ElementId>());
		List<OpeningCandidate> list = candidates.Where((OpeningCandidate item) => item.CreatedOpeningId != (ElementId)null && ids.Contains(item.CreatedOpeningId)).ToList();
		if (list.Count == 0)
		{
			form.ShowAfterAction("Select saved openings to delete. Ctrl+A selects all rows; Ctrl/Shift select a group.");
			return;
		}
		autoJob = new AutoJob
		{
			Source = ui.Document,
			Deleting = true,
			Creating = true
		};
		autoJob.Pending.AddRange(list);
		form.SetAutoBusy(value: true);
		form.ShowAfterAction("Deleting " + list.Count + " selected opening(s)…");
		ScheduleAuto();
	}

	private void RunDeleteUnit(UIDocument ui, AutoJob job)
	{
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0065: Expected Obj, but got Unknown
		//IL_0067: Unknown result type (might be due to invalid IL or missing references)
		//IL_006d: Invalid comparison between Unknown and I4
		//IL_02ec: Unknown result type (might be due to invalid IL or missing references)
		//IL_02f2: Invalid comparison between Unknown and I4
		//IL_02e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_0133: Unknown result type (might be due to invalid IL or missing references)
		//IL_013a: Expected Obj, but got Unknown
		//IL_013c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0212: Unknown result type (might be due to invalid IL or missing references)
		//IL_0218: Invalid comparison between Unknown and I4
		//IL_01ff: Unknown result type (might be due to invalid IL or missing references)
		Document document = ui.Document;
		List<OpeningCandidate> list = new List<OpeningCandidate>();
		List<OpeningCandidate> list2 = new List<OpeningCandidate>();
		CancellationTokenSource cancellation = new CancellationTokenSource();
		try
		{
			Indicator.StartCancellableScan("Deleting selected openings…", form.FindForm()?.Handle ?? IntPtr.Zero, () =>
			{
				try
				{
					cancellation.Cancel();
				}
				catch (ObjectDisposedException)
				{
				}
			});
			try
			{
				TransactionGroup val = new TransactionGroup(document, "BIMlify — Delete selected openings");
				try
				{
					if ((int)val.Start() != 1)
					{
						throw new InvalidOperationException("Could not start opening deletion.");
					}
					foreach (OpeningCandidate item in job.Pending)
					{
						if (cancellation.IsCancellationRequested)
						{
							break;
						}
						job.CreateIndex++;
						try
						{
							Element val2 = ((!string.IsNullOrEmpty(item.CreatedOpeningUniqueId)) ? document.GetElement(item.CreatedOpeningUniqueId) : document.GetElement(item.CreatedOpeningId));
							if (val2 == null)
							{
								list2.Add(item);
								continue;
							}
							if (!OpeningRecords.IsManaged(val2))
							{
								throw new InvalidOperationException("This opening has no BIMlify ownership record and was preserved.");
							}
							Transaction val3 = new Transaction(document, "BIMlify Delete Opening");
							try
							{
								val3.Start();
								OpeningFailureHandling.Attach(val3);
								HashSet<ElementId> allowed = new HashSet<ElementId> { val2.Id };
								foreach (ElementId dependentElement in val2.GetDependentElements((ElementFilter)null))
								{
									Element element = document.GetElement(dependentElement);
									if (element is Sketch || element is SketchPlane || element is CurveElement)
									{
										allowed.Add(dependentElement);
									}
								}
								if (document.Delete(val2.Id).Any((ElementId id) => !allowed.Contains(id)))
								{
									val3.RollBack();
									throw new InvalidOperationException("Deletion would also remove dependent model elements; the opening was preserved.");
								}
								if ((int)val3.Commit() != 3)
								{
									throw new InvalidOperationException("Revit could not commit this deletion.");
								}
								list.Add(item);
							}
							finally
							{
								((IDisposable)val3)?.Dispose();
							}
						}
						catch (Exception ex)
						{
							item.SaveError = ex.Message;
							job.FirstSaveError = job.FirstSaveError ?? ex.Message;
							OpeningDiagnostics.Record(item, "Delete opening", ex);
						}
						Indicator.SetProgress(job.CreateIndex, job.Pending.Count, list.Count + " openings deleted");
					}
					if (list.Count == 0)
					{
						val.RollBack();
					}
					else if ((int)val.Assimilate() != 3)
					{
						throw new InvalidOperationException("Revit could not commit the opening deletion batch.");
					}
					foreach (OpeningCandidate item2 in list.Concat(list2))
					{
						candidates.Remove(item2);
					}
					job.Created = list.Count;
				}
				finally
				{
					((IDisposable)val)?.Dispose();
				}
			}
			finally
			{
				Indicator.Stop();
			}
			string text = (cancellation.IsCancellationRequested ? "Deletion stopped. " : "") + "Deleted " + job.Created + " opening(s); failed/skipped " + (job.Pending.Count - job.Created) + ".";
			if (job.Created > 0)
			{
				text += " Revit Undo restores this deletion batch.";
			}
			if (job.FirstSaveError != null)
			{
				text = text + " " + job.FirstSaveError;
			}
			FinishAuto(text);
		}
		finally
		{
			if (cancellation != null)
			{
				((IDisposable)cancellation).Dispose();
			}
		}
	}

	internal void RevertPendingRows(IEnumerable<OpeningCandidate> rows)
	{
		if (busy || autoJob != null)
		{
			form.ShowAfterAction("Finish or cancel the current operation before reverting edits.");
			return;
		}
		int num = 0;
		foreach (OpeningCandidate item in rows.Distinct().ToList())
		{
			if (candidates.Contains(item))
			{
				if (item.CreatedOpeningId == (ElementId)null)
				{
					candidates.Remove(item);
					num++;
				}
				else if (item.HasEdits)
				{
					item.RevertEdits();
					num++;
				}
			}
		}
		form.SetCandidates(candidates, "Reverted");
		form.ShowAfterAction(num + " pending row change(s) reverted. Saved model elements were preserved. After Save Changes, use Revit Undo.");
	}

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(IntPtr windowHandle);

	internal OpeningsEvent(SmartOpeningsForm f, Document project)
	{
		//IL_0029: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Expected Obj, but got Unknown
		form = f;
		candidateProject = project;
		OpeningEditPreview.Initialize();
		externalEvent = ExternalEvent.Create((IExternalEventHandler)(object)this);
	}

	internal void Request(string op, ElementId id = null, List<ElementId> ids = null)
	{
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0083: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_0086: Invalid comparison between Unknown and I4
		//IL_0088: Unknown result type (might be due to invalid IL or missing references)
		//IL_008a: Invalid comparison between Unknown and I4
		if (op == "cancel-auto")
		{
			if (autoJob != null)
			{
				autoJob.Cancelled = true;
			}
			return;
		}
		if (autoJob != null || busy)
		{
			form.ShowAfterAction("Smart Openings is still working on the current action.");
			return;
		}
		operation = op;
		locateId = id;
		locateIds = ids;
		busy = true;
		try
		{
			ExternalEventRequest val = externalEvent.Raise();
			if ((int)val == 2 || (int)val == 3)
			{
				busy = false;
				form.ShowAfterAction("Revit could not start this action. Wait for Revit to finish, then try again.");
			}
		}
		catch (Exception ex)
		{
			busy = false;
			form.ShowAfterAction("Revit could not start this action: " + ex.Message);
		}
	}

	internal void PreviewEdit(OpeningCandidate opening)
	{
		OpeningEditPreview.Request(candidateProject, opening?.EditedCopy());
	}

	internal void Dispose()
	{
		linkPreviewWindow?.Close();
		OpeningEditPreview.Request(candidateProject, null);
		syncDisposed = true;
		try
		{
			if (autoTimer != null)
			{
				autoTimer.Stop();
				autoTimer.Dispose();
			}
			autoJob = null;
			externalEvent.Dispose();
		}
		catch
		{
		}
	}

	public string GetName()
	{
		return "BIMlify Smart Openings";
	}

	public void Execute(UIApplication app)
	{
		UIDocument activeUIDocument = app.ActiveUIDocument;
		if (activeUIDocument == null)
		{
			FinishAuto("No active Revit project is available. The operation was stopped.");
			busy = false;
			return;
		}
		Form form = this.form.FindForm();
		bool flag = operation == "mep" || operation == "structural";
		if (flag)
		{
			form?.Hide();
			try
			{
				if (app.MainWindowHandle != IntPtr.Zero)
				{
					SetForegroundWindow(app.MainWindowHandle);
				}
			}
			catch
			{
			}
		}
		try
		{
			if (!((object)activeUIDocument.Document).Equals((object)candidateProject))
			{
				throw new InvalidOperationException("Return to the project where Smart Openings was opened.");
			}
			if (operation == "delete-selected")
			{
				StartDelete(activeUIDocument);
				return;
			}
			if (operation == "auto-tick")
			{
				RunAutoTick(activeUIDocument);
				return;
			}
			if (operation == "refresh")
			{
				candidates.Clear();
				candidates.AddRange(OpeningRecords.Read(activeUIDocument.Document));
				this.form.SetCandidates(candidates, "Saved openings");
				this.form.ShowAfterAction(candidates.Count + " saved opening(s) loaded from this project. Pending previews were discarded.");
				return;
			}
			if (operation == "revert")
			{
				candidates.RemoveAll((OpeningCandidate item) => item.CreatedOpeningId == (ElementId)null);
				foreach (OpeningCandidate candidate in candidates)
				{
					candidate.RevertEdits();
				}
				this.form.SetCandidates(candidates, "Saved openings");
				this.form.ShowAfterAction("Unsaved edits reverted. The saved Revit openings were kept.");
				return;
			}
			if (operation == "inspect-link")
			{
				ShowLinkedPreview(activeUIDocument);
				return;
			}
			if (operation == "locate-link-preview" || operation == "linked-preview-vg")
			{
				try
				{
					if (operation == "locate-link-preview")
					{
						LocateLinkedPreview(activeUIDocument);
					}
					else
					{
						OpenLinkedPreviewVisibility(app);
					}
					return;
				}
				catch (Exception ex)
				{
					SetLinkedPreviewStatus(ex.Message);
					return;
				}
			}
			if (operation == "copy-link")
			{
				List<OpeningCandidate> list = LinkedOpeningCopy.Preview(activeUIDocument.Document, this.form.SelectedCopyLinkId, out var message);
				candidates.RemoveAll((OpeningCandidate item) => item.CreatedOpeningId == (ElementId)null);
				candidates.AddRange(list);
				this.form.SetCandidates(candidates, "Linked openings ready to copy");
				this.form.ShowAfterAction(message + ((list.Count > 0) ? " Ready to copy. Save Changes applies these openings; Close discards unsaved changes." : " No changes were made."));
			}
			else if (operation == "locate" || operation == "locate-host")
			{
				List<ElementId> list2 = new List<ElementId>();
				int num = 0;
				foreach (ElementId requestedId in locateIds ?? new List<ElementId> { locateId })
				{
					if (requestedId == (ElementId)null)
					{
						continue;
					}
					OpeningCandidate openingCandidate = candidates.FirstOrDefault((OpeningCandidate item) => item.CreatedOpeningId == requestedId);
					Element val = ((openingCandidate != null && !string.IsNullOrEmpty(openingCandidate.CreatedOpeningUniqueId)) ? activeUIDocument.Document.GetElement(openingCandidate.CreatedOpeningUniqueId) : activeUIDocument.Document.GetElement(requestedId));
					if (val == null)
					{
						num++;
						continue;
					}
					list2.Add(val.Id);
					if (openingCandidate != null)
					{
						openingCandidate.CreatedOpeningId = val.Id;
					}
				}
				list2 = list2.Distinct().ToList();
				if (num > 0)
				{
					candidates.RemoveAll((OpeningCandidate item) => item.CreatedOpeningId != (ElementId)null && (string.IsNullOrEmpty(item.CreatedOpeningUniqueId) ? (activeUIDocument.Document.GetElement(item.CreatedOpeningId) == null) : (activeUIDocument.Document.GetElement(item.CreatedOpeningUniqueId) == null)));
					this.form.SetCandidates(candidates, "Updated openings");
				}
				if (list2.Count == 0)
				{
					this.form.ShowAfterAction("The selected opening was deleted or undone. The list was updated; select an existing opening.");
					return;
				}
				activeUIDocument.Selection.SetElementIds((ICollection<ElementId>)list2);
				List<XYZ> list3 = new List<XYZ>();
				double num2 = 1.0;
				foreach (ElementId id in list2)
				{
					OpeningCandidate openingCandidate2 = candidates.FirstOrDefault((OpeningCandidate item) => item.CreatedOpeningId == id);
					if (openingCandidate2 != null)
					{
						list3.Add(openingCandidate2.Center);
						num2 = Math.Max(num2, Math.Max(openingCandidate2.Width, Math.Max(openingCandidate2.Height, openingCandidate2.CutDepth)));
						continue;
					}
					BoundingBoxXYZ val2 = activeUIDocument.Document.GetElement(id).get_BoundingBox(null);
					if (val2 != null)
					{
						list3.Add(val2.Min);
						list3.Add(val2.Max);
					}
				}
				if (list3.Count == 0)
				{
					activeUIDocument.ShowElements((ICollection<ElementId>)list2);
				}
				else
				{
					UIView val3 = activeUIDocument.GetOpenUIViews().FirstOrDefault((UIView item) => item.ViewId == ((Element)activeUIDocument.ActiveView).Id);
					if (val3 == null)
					{
						throw new InvalidOperationException("Open a model view to locate the selected opening.");
					}
					XYZ center = list3.Aggregate(XYZ.Zero, (XYZ sum, XYZ point) => sum + point) / (double)list3.Count;
					XYZ right = activeUIDocument.ActiveView.RightDirection;
					XYZ up = activeUIDocument.ActiveView.UpDirection;
					double num3 = list3.Min((XYZ point) => (point - center).DotProduct(right)) - num2;
					double num4 = list3.Min((XYZ point) => (point - center).DotProduct(up)) - num2;
					double num5 = list3.Max((XYZ point) => (point - center).DotProduct(right)) + num2;
					double num6 = list3.Max((XYZ point) => (point - center).DotProduct(up)) + num2;
					val3.ZoomAndCenterRectangle(center + right * num3 + up * num4, center + right * num5 + up * num6);
				}
				activeUIDocument.RefreshActiveView();
				this.form.ShowAfterAction("Selected and located " + list2.Count + " Revit opening(s)." + ((num > 0) ? (" " + num + " deleted opening(s) removed from the list.") : ""));
			}
			else if (operation == "mep")
			{
				candidateProject = activeUIDocument.Document;
				CollectMep(activeUIDocument);
			}
			else if (operation == "auto" || operation == "auto-save")
			{
				candidateProject = activeUIDocument.Document;
				StartAuto(activeUIDocument, structural: false, operation == "auto-save");
			}
			else if (operation == "auto-structural" || operation == "auto-save-structural")
			{
				candidateProject = activeUIDocument.Document;
				StartAuto(activeUIDocument, structural: true, operation == "auto-save-structural");
			}
			else if (operation == "structural")
			{
				candidateProject = activeUIDocument.Document;
				CollectStructural(activeUIDocument);
			}
			else if (operation == "create")
			{
				if (!((object)activeUIDocument.Document).Equals((object)candidateProject))
				{
					throw new InvalidOperationException("Return to the project where the opening preview was generated.");
				}
				StartSaveChanges(activeUIDocument);
			}
		}
		catch (Autodesk.Revit.Exceptions.OperationCanceledException)
		{
			this.form.ShowAfterAction("Selection cancelled. No opening was created.");
		}
		catch (System.OperationCanceledException)
		{
			this.form.ShowAfterAction("Selection cancelled.");
		}
		catch (Exception ex4)
		{
			FinishAuto("Smart Openings could not complete: " + ex4.Message);
		}
		finally
		{
			busy = false;
			if (flag && form != null && !form.IsDisposed && !form.Visible)
			{
				form.Show();
				form.Activate();
			}
		}
	}

	private void CollectMep(UIDocument ui)
	{
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Expected Obj, but got Unknown
		//IL_020a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0219: Expected Obj, but got Unknown
		candidates.RemoveAll((OpeningCandidate openingCandidate2) => openingCandidate2.CreatedOpeningId == (ElementId)null);
		form.StartWorkflow("MEP");
		form.ShowMessage("Step 1 of 2: select project hosts, then click Finish.");
		List<Element> list = (from r in ui.Selection.PickObjects((ObjectType)1, (ISelectionFilter)(object)new HostFilter(), "Select opening hosts")
			select ui.Document.GetElement(r.ElementId) into e
			where e != null
			select e).ToList();
		long selectedSourceLinkId = form.SelectedSourceLinkId;
		bool flag = selectedSourceLinkId > 0;
		form.ShowMessage(list.Count + " host(s) selected. Step 2 of 2: select crossing MEP services" + (flag ? " in the selected link" : " in the project") + ", then click Finish.");
		List<Tuple<Element, Transform, string>> list2 = new List<Tuple<Element, Transform, string>>();
		if (flag)
		{
			IList<Reference> list3 = ui.Selection.PickObjects((ObjectType)5, (ISelectionFilter)(object)new LinkedMepFilter(ui.Document, selectedSourceLinkId), "Select MEP services in the selected Revit link");
			foreach (Reference item2 in list3)
			{
				Element element = ui.Document.GetElement(item2.ElementId);
				RevitLinkInstance val = (RevitLinkInstance)(object)((element is RevitLinkInstance) ? element : null);
				Document val2 = ((val != null) ? val.GetLinkDocument() : null);
				Element val3 = ((val2 != null) ? val2.GetElement(item2.LinkedElementId) : null);
				if (val != null && val3 != null)
				{
					try
					{
						list2.Add(Tuple.Create<Element, Transform, string>(val3, ((Instance)val).GetTotalTransform(), ((Element)val).Name));
					}
					catch
					{
					}
				}
			}
		}
		else
		{
			foreach (Reference item3 in ui.Selection.PickObjects((ObjectType)1, (ISelectionFilter)(object)new MepFilter(), "Select pipes, ducts, trays, or conduits in the project"))
			{
				Element element2 = ui.Document.GetElement(item3.ElementId);
				if (element2 != null)
				{
					list2.Add(Tuple.Create<Element, Transform, string>(element2, null, ""));
				}
			}
		}
		candidates.RemoveAll((OpeningCandidate openingCandidate2) => openingCandidate2.CreatedOpeningId == (ElementId)null);
		double clearance = UnitUtils.ConvertToInternalUnits(form.ClearanceMm, UnitTypeId.Millimeters);
		string shape = form.Shape;
		List<OpeningCandidate> list4 = new List<OpeningCandidate>();
		foreach (Element item4 in list)
		{
			foreach (Tuple<Element, Transform, string> item5 in list2)
			{
				Element item = item5.Item1;
				BoundingBoxXYZ val4 = item4.get_BoundingBox(null);
				BoundingBoxXYZ val5 = item.get_BoundingBox(null);
				BoundingBoxXYZ val6 = ((item5.Item2 == null) ? val5 : TransformBounds(val5, item5.Item2));
				if (val4 == null || val6 == null || !Overlaps(val4, val6))
				{
					continue;
				}
				bool circle = shape == "Circular" || (shape == "Auto by service" && IsRoundService(item));
				OpeningCandidate openingCandidate = ForMep(item4, item, val4, val6, clearance, circle, item5.Item2);
				if (openingCandidate != null)
				{
					openingCandidate.PreviewTab = "MEP";
					if (item5.Item2 != null)
					{
						openingCandidate.Summary = "Linked model: " + item5.Item3 + " — " + openingCandidate.Summary;
					}
					candidates.Add(openingCandidate);
					list4.Add(openingCandidate);
				}
			}
		}
		form.SetCandidates(candidates, "MEP preview");
		if (list4.Count == 0)
		{
			form.ShowAfterAction("No openings were created: none of the selected services cross the selected hosts within the current clearance. Pick intersecting hosts and services, or use Auto-create.");
			return;
		}
		foreach (OpeningCandidate item6 in list4)
		{
			Create(ui, item6);
		}
		form.SetCandidates(candidates, "Saved openings");
		int num = list4.Count((OpeningCandidate opening) => opening.CreatedOpeningId != (ElementId)null);
		int num2 = list4.Count - num;
		form.ShowAfterAction(num + " of " + list4.Count + " manually selected MEP opening(s) created." + ((num2 > 0) ? (" " + num2 + " failed: " + string.Join(" | ", (from opening in list4
			where opening.SaveError != null
			select opening.SaveError).Take(3))) : " Use Save Changes for later edits; Revit Undo can undo the creation."));
	}

	private void AutoCreateMep(UIDocument ui, bool structuralMode, long selectedSourceLinkId = -1L)
	{
		//IL_00a5: Unknown result type (might be due to invalid IL or missing references)
		//IL_0152: Unknown result type (might be due to invalid IL or missing references)
		//IL_0159: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Expected Obj, but got Unknown
		//IL_042e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0435: Unknown result type (might be due to invalid IL or missing references)
		//IL_043f: Expected Obj, but got Unknown
		//IL_02e7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_036d: Unknown result type (might be due to invalid IL or missing references)
		candidates.RemoveAll((OpeningCandidate openingCandidate3) => openingCandidate3.CreatedOpeningId == (ElementId)null);
		form.StartWorkflow(structuralMode ? "Structural" : "MEP");
		Document document = ui.Document;
		if (selectedSourceLinkId == 0)
		{
			form.ShowAfterAction("Choose a source model before scanning for openings.");
			return;
		}
		double clearance = UnitUtils.ConvertToInternalUnits(form.ClearanceMm, UnitTypeId.Millimeters);
		string shape = form.Shape;
		List<Opening> openings = ((IEnumerable)new FilteredElementCollector(document).OfClass(typeof(Opening))).Cast<Opening>().ToList();
		HashSet<string> hashSet = new HashSet<string>(StringComparer.Ordinal);
		if (selectedSourceLinkId < 0)
		{
			List<Element> list = ((IEnumerable<Element>)new FilteredElementCollector(document).WhereElementIsNotElementType()).Where((Element e) => new HostFilter().AllowElement(e)).ToList();
			foreach (Element item3 in list)
			{
				BoundingBoxXYZ val = item3.get_BoundingBox(null);
				if (val == null)
				{
					continue;
				}
				IList<Element> list2;
				try
				{
					list2 = new FilteredElementCollector(document).WherePasses((ElementFilter)new ElementIntersectsElementFilter(item3)).WhereElementIsNotElementType().ToElements();
				}
				catch
				{
					continue;
				}
				foreach (Element item4 in list2)
				{
					if (!new MepFilter().AllowElement(item4))
					{
						continue;
					}
					string item = item3.Id.Value + ":" + item4.Id.Value;
					if (!hashSet.Add(item))
					{
						continue;
					}
					BoundingBoxXYZ val2 = item4.get_BoundingBox(null);
					if (val2 != null && Overlaps(val, val2))
					{
						bool circle = shape == "Circular" || (shape == "Auto by service" && IsRoundService(item4));
						OpeningCandidate openingCandidate = ForMep(item3, item4, val, val2, clearance, circle);
						if (openingCandidate != null && !HasExistingOpening(openings, openingCandidate))
						{
							openingCandidate.PreviewTab = (structuralMode ? "Structural" : "MEP");
							candidates.Add(openingCandidate);
						}
					}
				}
			}
		}
		else
		{
			foreach (RevitLinkInstance item5 in from RevitLinkInstance x in (IEnumerable)new FilteredElementCollector(document).OfClass(typeof(RevitLinkInstance))
				where ((Element)x).Id.Value == selectedSourceLinkId
				select x)
			{
				Document linkDocument = item5.GetLinkDocument();
				if (linkDocument == null)
				{
					continue;
				}
				Transform totalTransform;
				try
				{
					totalTransform = ((Instance)item5).GetTotalTransform();
				}
				catch
				{
					continue;
				}
				List<Element> list3 = ((IEnumerable<Element>)new FilteredElementCollector(linkDocument).WhereElementIsNotElementType()).Where((Element e) => new MepFilter().AllowElement(e)).ToList();
				foreach (Element item6 in list3)
				{
					BoundingBoxXYZ val3;
					try
					{
						val3 = TransformBounds(item6.get_BoundingBox(null), totalTransform);
					}
					catch
					{
						continue;
					}
					if (val3 == null)
					{
						continue;
					}
					List<Solid> list4 = TransformedSolids(item6, totalTransform).ToList();
					if (list4.Count == 0)
					{
						continue;
					}
					HashSet<ElementId> hashSet2 = new HashSet<ElementId>();
					foreach (Solid item7 in list4)
					{
						try
						{
							foreach (Element item8 in new FilteredElementCollector(document).WherePasses((ElementFilter)new ElementIntersectsSolidFilter(item7)).WhereElementIsNotElementType())
							{
								if (new HostFilter().AllowElement(item8))
								{
									hashSet2.Add(item8.Id);
								}
							}
						}
						catch
						{
						}
					}
					foreach (ElementId item9 in hashSet2)
					{
						Element element = document.GetElement(item9);
						if (element == null)
						{
							continue;
						}
						string item2 = ((Element)item5).Id.Value + ":" + element.Id.Value + ":" + item6.Id.Value;
						if (!hashSet.Add(item2))
						{
							continue;
						}
						BoundingBoxXYZ val4 = element.get_BoundingBox(null);
						if (val4 != null && Overlaps(val4, val3))
						{
							bool circle2 = shape == "Circular" || (shape == "Auto by service" && IsRoundService(item6));
							OpeningCandidate openingCandidate2 = ForMep(element, item6, val4, val3, clearance, circle2, totalTransform);
							if (openingCandidate2 != null && !HasExistingOpening(openings, openingCandidate2))
							{
								openingCandidate2.Summary = "Linked model: " + ((Element)item5).Name + " — " + openingCandidate2.Summary;
								openingCandidate2.PreviewTab = (structuralMode ? "Structural" : "MEP");
								candidates.Add(openingCandidate2);
							}
						}
					}
				}
			}
		}
		if (candidates.Count == 0)
		{
			form.ShowAfterAction("No new MEP openings were found. Existing openings are left unchanged.");
		}
		else
		{
			form.SetCandidates(candidates, structuralMode ? "Structural preview" : "MEP preview");
		}
	}

	private static BoundingBoxXYZ TransformBounds(BoundingBoxXYZ box, Transform transform)
	{
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_013a: Unknown result type (might be due to invalid IL or missing references)
		//IL_013e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0148: Expected Obj, but got Unknown
		//IL_0149: Unknown result type (might be due to invalid IL or missing references)
		//IL_014f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0159: Expected Obj, but got Unknown
		//IL_015c: Expected Obj, but got Unknown
		//IL_00bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c6: Expected Obj, but got Unknown
		if (box == null || transform == null)
		{
			return null;
		}
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MaxValue;
		double num4 = double.MinValue;
		double num5 = double.MinValue;
		double num6 = double.MinValue;
		for (int i = 0; i < 8; i++)
		{
			XYZ val = transform.OfPoint(new XYZ(((i & 1) == 0) ? box.Min.X : box.Max.X, ((i & 2) == 0) ? box.Min.Y : box.Max.Y, ((i & 4) == 0) ? box.Min.Z : box.Max.Z));
			num = Math.Min(num, val.X);
			num2 = Math.Min(num2, val.Y);
			num3 = Math.Min(num3, val.Z);
			num4 = Math.Max(num4, val.X);
			num5 = Math.Max(num5, val.Y);
			num6 = Math.Max(num6, val.Z);
		}
		return new BoundingBoxXYZ
		{
			Min = new XYZ(num, num2, num3),
			Max = new XYZ(num4, num5, num6)
		};
	}

	private static IEnumerable<Solid> TransformedSolids(Element element, Transform linkTransform)
	{
		Options options = new Options
		{
			DetailLevel = (ViewDetailLevel)3,
			IncludeNonVisibleObjects = false
		};
		GeometryElement geometry = element.get_Geometry(options);
		if ((GeometryObject)geometry == (GeometryObject)null)
		{
			yield break;
		}
		foreach (Solid item in TransformedSolids(geometry, linkTransform))
		{
			yield return item;
		}
	}

	private static IEnumerable<Solid> TransformedSolids(GeometryElement geometry, Transform linkTransform)
	{
		foreach (GeometryObject obj in geometry)
		{
			Solid solid = (Solid)((obj is Solid) ? obj : null);
			if ((GeometryObject)(object)solid != (GeometryObject)null && solid.Volume > 1E-09)
			{
				Solid transformed = null;
				try
				{
					transformed = SolidUtils.CreateTransformed(solid, linkTransform);
				}
				catch
				{
				}
				if ((GeometryObject)transformed != (GeometryObject)null)
				{
					yield return transformed;
				}
				continue;
			}
			GeometryInstance instance = (GeometryInstance)((obj is GeometryInstance) ? obj : null);
			if ((GeometryObject)(object)instance == (GeometryObject)null)
			{
				continue;
			}
			GeometryElement nested = null;
			try
			{
				nested = instance.GetInstanceGeometry();
			}
			catch
			{
			}
			if (!((GeometryObject)nested != (GeometryObject)null))
			{
				continue;
			}
			foreach (Solid item in TransformedSolids(nested, linkTransform))
			{
				yield return item;
			}
		}
	}

	private static bool HasExistingOpening(IEnumerable<Opening> openings, OpeningCandidate c)
	{
		XYZ val = (c.Wall ? c.Axis : XYZ.BasisX);
		XYZ val2 = c.Center - val * (c.Width / 2.0) - XYZ.BasisZ * (c.Height / 2.0);
		XYZ val3 = c.Center + val * (c.Width / 2.0) + XYZ.BasisZ * (c.Height / 2.0);
		double num = Math.Min(val2.X, val3.X);
		double num2 = Math.Max(val2.X, val3.X);
		double num3 = Math.Min(val2.Y, val3.Y);
		double num4 = Math.Max(val2.Y, val3.Y);
		double num5 = Math.Min(val2.Z, val3.Z);
		double num6 = Math.Max(val2.Z, val3.Z);
		foreach (Opening opening in openings)
		{
			try
			{
				if (opening.Host != null && !(opening.Host.Id != c.HostId))
				{
					BoundingBoxXYZ val4 = ((Element)opening).get_BoundingBox(null);
					if (val4 != null && num <= val4.Max.X && val4.Min.X <= num2 && num3 <= val4.Max.Y && val4.Min.Y <= num4 && num5 <= val4.Max.Z && val4.Min.Z <= num6)
					{
						return true;
					}
				}
			}
			catch
			{
			}
		}
		return false;
	}

	private void CollectStructural(UIDocument ui)
	{
		//IL_0060: Unknown result type (might be due to invalid IL or missing references)
		//IL_006f: Expected Obj, but got Unknown
		candidates.RemoveAll((OpeningCandidate item) => item.CreatedOpeningId == (ElementId)null);
		form.StartWorkflow("Structural");
		form.ShowMessage("Step 1 of 2: pick a host wall, floor, roof, or ceiling.");
		Element element = ui.Document.GetElement(ui.Selection.PickObject((ObjectType)1, (ISelectionFilter)(object)new HostFilter(), "Select a wall, floor, roof, or ceiling"));
		form.ShowMessage("Host selected. Step 2 of 2: click the centre point for the opening.");
		XYZ val = ui.Selection.PickPoint("Pick the centre of the structural opening");
		BoundingBoxXYZ val2 = element.get_BoundingBox(null);
		if (val2 == null)
		{
			throw new InvalidOperationException("The selected host has no usable model bounds.");
		}
		bool flag = element is Wall;
		bool flag2 = form.Shape == "Circular";
		double num = UnitUtils.ConvertToInternalUnits(form.WidthMm + 2.0 * form.ClearanceMm, UnitTypeId.Millimeters);
		double height = UnitUtils.ConvertToInternalUnits(form.HeightMm + 2.0 * form.ClearanceMm, UnitTypeId.Millimeters);
		candidates.RemoveAll((OpeningCandidate item) => item.CreatedOpeningId == (ElementId)null);
		if (flag2)
		{
			height = num;
		}
		XYZ axis = WallAxis(element);
		XYZ center = (flag ? ProjectToWall(element, val) : val);
		List<OpeningCandidate> list = candidates;
		OpeningCandidate openingCandidate = new OpeningCandidate
		{
			HostId = element.Id,
			Center = center,
			Axis = axis,
			Width = num,
			Height = height,
			Circle = flag2,
			Wall = flag,
			PreviewTab = "Structural"
		};
		string[] array = new string[10]
		{
			element.Category.Name,
			" #",
			element.Id.Value.ToString(),
			" · ",
			flag2 ? "Circular" : "Rectangular",
			" · ",
			null,
			null,
			null,
			null
		};
		double widthMm = form.WidthMm;
		array[6] = widthMm.ToString();
		array[7] = " × ";
		widthMm = form.HeightMm;
		array[8] = widthMm.ToString();
		array[9] = " mm";
		openingCandidate.Summary = string.Concat(array);
		list.Add(openingCandidate);
		form.SetCandidates(candidates, "Structural preview");
		Create(ui, openingCandidate);
		form.SetCandidates(candidates, "Saved openings");
		form.ShowAfterAction((openingCandidate.CreatedOpeningId != (ElementId)null) ? "Structural opening created in the selected host. Use Save Changes for later edits; Revit Undo can undo the creation." : ("No opening was created. " + (openingCandidate.SaveError ?? "Revit could not cut the selected host. Check the picked point and dimensions, then try again.")));
	}

	private void Create(UIDocument ui, OpeningCandidate only = null)
	{
		List<OpeningCandidate> list = candidates.Where((OpeningCandidate item) => (item.CreatedOpeningId == (ElementId)null || item.HasEdits) && (only == null || item == only)).ToList();
		if (list.Count == 0)
		{
			form.ShowAfterAction("No pending changes. Prepare an opening preview first.");
			return;
		}
		foreach (OpeningCandidate item in list)
		{
			item.SaveError = null;
		}
		Dictionary<OpeningCandidate, FamilySymbol> dictionary = new Dictionary<OpeningCandidate, FamilySymbol>();
		Dictionary<OpeningCandidate, OpeningCandidate> dictionary2 = new Dictionary<OpeningCandidate, OpeningCandidate>();
		List<string> list2 = new List<string>();
		foreach (OpeningCandidate item2 in list)
		{
			try
			{
				if (item2.HostId == (ElementId)null || item2.HostId == ElementId.InvalidElementId)
				{
					throw new InvalidOperationException("No host assigned. No opening was created.");
				}
				Element element = ui.Document.GetElement(item2.HostId);
				if (element == null)
				{
					throw new InvalidOperationException("Host no longer exists.");
				}
				OpeningCandidate openingCandidate = item2.EditedCopy();
				if (openingCandidate.CutDepth <= 0.0)
				{
					if (item2.CreatedOpeningId == (ElementId)null)
					{
						OpeningCutGeometry.PositionManual(element, openingCandidate);
					}
					else
					{
						BoundingBoxXYZ val = element.get_BoundingBox(null);
						Wall val2 = (Wall)(object)((element is Wall) ? element : null);
						openingCandidate.CutDepth = ((val2 != null) ? (val2.Width / Math.Max(0.01, Math.Abs(openingCandidate.CutDirection.Normalize().DotProduct(val2.Orientation))) + 0.2) : ((val.Max.Z - val.Min.Z) / Math.Max(0.01, Math.Abs(openingCandidate.CutDirection.Normalize().Z)) + 0.2));
					}
				}
				if (item2.CreatedOpeningId == (ElementId)null)
				{
					OpeningCutGeometry.ValidateHost(ui.Document, element, openingCandidate);
				}
				dictionary2[item2] = openingCandidate;
				try
				{
					dictionary[item2] = OpeningCutGeometry.Prepare(ui.Document, openingCandidate);
				}
				catch (Exception ex) when (!item2.PropertiesEditable && !item2.RequiresEditableProperties)
				{
					OpeningDiagnostics.Record(item2, "Build editable family", ex);
					dictionary[item2] = OpeningCutGeometry.Prepare(ui.Document, openingCandidate, parametric: false);
					openingCandidate.SaveNote = "The shape was saved using a fixed-size cutter. Editable Properties failed: " + ex.Message;
				}
			}
			catch (Exception ex2)
			{
				OpeningDiagnostics.Record(item2, "Prepare cutting family", ex2);
				item2.SaveError = ex2.Message;
				ElementId hostId = item2.HostId;
				list2.Add("Host " + (((hostId != null) ? hostId.Value.ToString() : null) ?? "not assigned") + ": " + ex2.Message);
			}
		}
		List<OpeningCandidate> list3 = new List<OpeningCandidate>();
		foreach (KeyValuePair<OpeningCandidate, FamilySymbol> item3 in dictionary)
		{
			OpeningCandidate key = item3.Key;
			OpeningCandidate openingCandidate2 = dictionary2[key];
			try
			{
				try
				{
					CommitOpening(ui.Document, key, openingCandidate2, item3.Value);
				}
				catch (Exception ex3) when (openingCandidate2.PropertiesEditable && !key.PropertiesEditable && !key.RequiresEditableProperties)
				{
					OpeningDiagnostics.Record(key, "Apply editable cutting family", ex3);
					FamilySymbol symbol = OpeningCutGeometry.Prepare(ui.Document, openingCandidate2, parametric: false);
					openingCandidate2.SaveNote = "The shape was saved using a fixed-size cutter. Editable Properties failed: " + ex3.Message;
					CommitOpening(ui.Document, key, openingCandidate2, symbol);
				}
				list3.Add(key);
			}
			catch (Exception ex4)
			{
				OpeningDiagnostics.Record(key, "Apply host cut", ex4);
				key.SaveError = ex4.Message;
				list2.Add("Host " + key.HostId.Value + ": " + ex4.Message);
			}
		}
		if (only == null)
		{
			form.SetCandidates(candidates, "Saved openings");
			string text = list3.Count + " opening change(s) saved; " + list2.Count + " failed. Save the RVT to retain completed changes." + ((list2.Count > 0) ? ("\n\n" + string.Join("\n", list2.Take(5))) : "");
			string text2 = list3.Select((OpeningCandidate item) => item.SaveNote).FirstOrDefault((string value) => value != null);
			if (text2 != null)
			{
				text = text + "\n\n" + text2;
			}
			form.ShowAfterAction(text);
			OperationNotice.Show(form.FindForm(), "Opening changes", text);
		}
	}

	private static void CommitOpening(Document doc, OpeningCandidate item, OpeningCandidate edited, FamilySymbol symbol)
	{
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Expected Obj, but got Unknown
		//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
		//IL_0021: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_03b6: Invalid comparison between Unknown and I4
		//IL_00c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ce: Expected Obj, but got Unknown
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01df: Expected Obj, but got Unknown
		//IL_00d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ed: Expected Obj, but got Unknown
		//IL_00f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_026a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0226: Unknown result type (might be due to invalid IL or missing references)
		Transaction val = new Transaction(doc, "BIMlify Save Opening");
		try
		{
			val.Start();
			OpeningFailureHandling openingFailureHandling = OpeningFailureHandling.Attach(val);
			Element element = doc.GetElement(item.HostId);
			Element val2 = null;
			if (item.CreatedOpeningId != (ElementId)null)
			{
				Element val3 = ((!string.IsNullOrEmpty(item.CreatedOpeningUniqueId)) ? doc.GetElement(item.CreatedOpeningUniqueId) : doc.GetElement(item.CreatedOpeningId));
				if (val3 == null)
				{
					throw new InvalidOperationException("Original opening no longer exists. Refresh first.");
				}
				if (edited.PropertiesEditable && OpeningCutGeometry.CanChangeInPlace((FamilyInstance)(object)((val3 is FamilyInstance) ? val3 : null), symbol))
				{
					SubTransaction val4 = new SubTransaction(doc);
					try
					{
						val4.Start();
						try
						{
							val2 = OpeningCutGeometry.ChangeInPlace(doc, element, (FamilyInstance)val3, edited, symbol);
							val4.Commit();
						}
						catch (Exception error)
						{
							val4.RollBack();
							val2 = null;
							OpeningDiagnostics.Record(item, "Change opening while retaining dependents", error);
						}
					}
					finally
					{
						((IDisposable)val4)?.Dispose();
					}
				}
				if (val2 == null)
				{
					HashSet<ElementId> allowed = new HashSet<ElementId> { val3.Id };
					foreach (ElementId dependentElement in val3.GetDependentElements((ElementFilter)null))
					{
						Element element2 = doc.GetElement(dependentElement);
						if (element2 is Sketch || element2 is SketchPlane || element2 is CurveElement)
						{
							allowed.Add(dependentElement);
						}
					}
					SubTransaction val5 = new SubTransaction(doc);
					try
					{
						val5.Start();
						List<ElementId> list = (from item2 in doc.Delete(val3.Id)
							where !allowed.Contains(item2)
							select item2).ToList();
						if (list.Count > 0)
						{
							val5.RollBack();
							IEnumerable<string> values = list.Take(5).Select((ElementId val7) =>
							{
								Element element3 = doc.GetElement(val7);
								object obj;
								if (element3 == null)
								{
									obj = null;
								}
								else
								{
									Category category = element3.Category;
									obj = ((category != null) ? category.Name : null);
								}
								if (obj == null)
								{
									obj = "Element";
								}
								return (string)obj + " #" + val7.Value;
							});
							throw new InvalidOperationException("Changing this opening would also remove " + string.Join(", ", values) + ". The original was preserved.");
						}
						val5.Commit();
					}
					finally
					{
						((IDisposable)val5)?.Dispose();
					}
					doc.Regenerate();
				}
			}
			Element val6 = val2 ?? OpeningCutGeometry.Cut(doc, element, edited, symbol);
			if (string.IsNullOrEmpty(edited.CreatedUtc))
			{
				edited.CreatedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);
			}
			string text = edited.Summary ?? "";
			int num = text.IndexOf(" · Cut: ", StringComparison.Ordinal);
			if (num >= 0)
			{
				text = text.Substring(0, num);
			}
			edited.Summary = text + " · Cut: " + edited.ShapeName + " · " + (edited.Width * 304.8).ToString("0.###") + " × " + (edited.Height * 304.8).ToString("0.###") + " mm";
			OpeningRecords.Write(val6, edited, doc);
			ElementId id = val6.Id;
			string uniqueId = val6.UniqueId;
			if ((int)val.Commit() != 3)
			{
				throw new InvalidOperationException(openingFailureHandling.Description ?? "Revit could not commit the host cut.");
			}
			item.AcceptEdit(edited, id, uniqueId);
		}
		finally
		{
			((IDisposable)val)?.Dispose();
		}
	}

	private static OpeningCandidate ForMep(Element host, Element service, BoundingBoxXYZ hb, BoundingBoxXYZ sb, double clearance, bool circle, Transform transform = null, double searchExtension = 0.0)
	{
		return OpeningCutGeometry.ForService(host, service, clearance, circle, transform, searchExtension);
	}

	private static bool IsRoundService(Element service)
	{
		return OpeningCutGeometry.Round(service);
	}

	private static XYZ WallAxis(Element host)
	{
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Expected Obj, but got Unknown
		Location location = host.Location;
		Location val = ((location is LocationCurve) ? location : null);
		Curve val2 = ((val != null) ? ((LocationCurve)val).Curve : null);
		return ((GeometryObject)val2 == (GeometryObject)null) ? XYZ.BasisX : val2.GetEndPoint(1).Subtract(val2.GetEndPoint(0)).Normalize();
	}

	private static XYZ ProjectToWall(Element host, XYZ point)
	{
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0028: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Expected Obj, but got Unknown
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_008f: Expected Obj, but got Unknown
		Location location = host.Location;
		Location val = ((location is LocationCurve) ? location : null);
		Curve val2 = ((val != null) ? ((LocationCurve)val).Curve : null);
		if (!((GeometryObject)val2 == (GeometryObject)null))
		{
			IntersectionResult val3 = val2.Project(point);
			double num = ((val3 != null) ? val3.XYZPoint.X : point.X);
			IntersectionResult val4 = val2.Project(point);
			return new XYZ(num, (val4 != null) ? val4.XYZPoint.Y : point.Y, point.Z);
		}
		return point;
	}

	private static bool Overlaps(BoundingBoxXYZ a, BoundingBoxXYZ b)
	{
		return a.Min.X < b.Max.X && b.Min.X < a.Max.X && a.Min.Y < b.Max.Y && b.Min.Y < a.Max.Y && a.Min.Z < b.Max.Z && b.Min.Z < a.Max.Z;
	}

	internal void AttachUndoSync(UIApplication application)
	{
		bool pending = false;
		ElementId selectionToFind = null;
		EventHandler<SelectionChangedEventArgs> selectionChanged = (object sender, SelectionChangedEventArgs args) =>
		{
			if (!syncDisposed && ((object)args.GetDocument()).Equals((object)candidateProject))
			{
				ISet<ElementId> selectedElements = args.GetSelectedElements();
				selectionToFind = ((selectedElements.Count == 1) ? selectedElements.First() : null);
			}
		};
		EventHandler<DocumentChangedEventArgs> changed = (object sender, DocumentChangedEventArgs args) =>
		{
			//IL_0039: Unknown result type (might be due to invalid IL or missing references)
			//IL_003f: Invalid comparison between Unknown and I4
			//IL_0042: Unknown result type (might be due to invalid IL or missing references)
			//IL_0048: Invalid comparison between Unknown and I4
			if (!syncDisposed && !form.IsDisposed && ((object)args.GetDocument()).Equals((object)candidateProject) && ((int)args.Operation == 3 || (int)args.Operation == 4))
			{
				pending = true;
			}
		};
		EventHandler<IdlingEventArgs> idle = null;
		idle = (object sender, IdlingEventArgs args) =>
		{
			if (syncDisposed || form.IsDisposed)
			{
				application.Application.DocumentChanged -= changed;
				application.SelectionChanged -= selectionChanged;
				application.Idling -= idle;
			}
			else if (!busy && (pending || !(selectionToFind == (ElementId)null)))
			{
				UIDocument activeUIDocument = application.ActiveUIDocument;
				if (activeUIDocument != null && ((object)activeUIDocument.Document).Equals((object)candidateProject))
				{
					if (pending)
					{
						pending = false;
						autoTimer?.Stop();
						autoJob = null;
						form.SetAutoBusy(value: false);
						try
						{
							candidates.Clear();
							candidates.AddRange(OpeningRecords.Read(activeUIDocument.Document));
							form.SetCandidates(candidates, "Undo/Redo");
							form.ShowAfterAction("Revit Undo/Redo synchronized. The table now shows the actual saved opening shapes.");
							return;
						}
						catch (Exception ex)
						{
							form.ShowAfterAction("Could not synchronize Undo/Redo: " + ex.Message + ". Use Refresh.");
							return;
						}
					}
					ElementId id = selectionToFind;
					selectionToFind = null;
					form.SelectOpeningFromRevit(id);
				}
			}
		};
		application.Application.DocumentChanged += changed;
		application.SelectionChanged += selectionChanged;
		application.Idling += idle;
	}
}
