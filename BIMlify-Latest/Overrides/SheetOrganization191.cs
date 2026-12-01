using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Electrical;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;
using BIMlify.SearchControls;

namespace BIMlify.CleanerUi;

public static class SheetOrganization191
{
	private sealed class PendingSheetCopy
	{
		internal ViewSheet Source;

		internal bool WithViews;
	}

	private sealed class GroupEditUndo
	{
		internal int Column;

		internal bool RestoreUse;

		internal readonly List<GroupEditUndoCell> Cells = new List<GroupEditUndoCell>();

		internal Dictionary<DataGridViewRow, HashSet<ElementId>> PendingRevisions;
	}

	private sealed class GroupEditUndoCell
	{
		internal DataGridViewRow Row;

		internal object Value;

		internal object Use;
	}

	private sealed class PlacementReference
	{
		internal string Label;

		internal XYZ Point;

		internal int Segment = -1;

		public override string ToString()
		{
			return Label;
		}
	}

	private sealed class PlacementFailures : IFailuresPreprocessor
	{
		internal string Error;

		public FailureProcessingResult PreprocessFailures(FailuresAccessor accessor)
		{
			//IL_0019: Unknown result type (might be due to invalid IL or missing references)
			//IL_001f: Invalid comparison between Unknown and I4
			//IL_0034: Unknown result type (might be due to invalid IL or missing references)
			//IL_004d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0050: Unknown result type (might be due to invalid IL or missing references)
			foreach (FailureMessageAccessor failureMessage in accessor.GetFailureMessages())
			{
				if ((int)failureMessage.GetSeverity() == 1)
				{
					continue;
				}
				Error = failureMessage.GetDescriptionText();
				return (FailureProcessingResult)2;
			}
			return (FailureProcessingResult)0;
		}
	}

	private static readonly Font SheetDescriptionFont = new Font("Segoe UI", 8f);

	private static readonly Guid PlacementSchemaId = new Guid("546c8d85-5ea5-4a17-b6d6-48ccb5182623");

	private static Button PopulateSheetCreation(TabPage page, DataGridView style, UIDocument ui, IReadOnlyDictionary<string, ElementId> revisionChoices, string noRevision, out Button checkNumbers)
	{
		//IL_00dd: Unknown result type (might be due to invalid IL or missing references)
		Document doc = ui.Document;
		DataGridView grid = PlacementGrid(style);
		grid.ReadOnly = false;
		grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
		grid.MultiSelect = true;
		grid.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
		grid.BorderStyle = BorderStyle.None;
		DashboardEnhancements.AttachGridEditEscape(grid);
		grid.AllowUserToAddRows = true;
		grid.AllowUserToDeleteRows = true;
		grid.Columns.Add("Number", "Sheet number");
		grid.Columns.Add("Name", "Sheet name");
		List<FamilySymbol> list = (from symbol in ((IEnumerable)new FilteredElementCollector(doc).OfCategory((BuiltInCategory)(-2000280)).WhereElementIsElementType()).OfType<FamilySymbol>()
			orderby ((ElementType)symbol).FamilyName, ((Element)symbol).Name
			select symbol).ToList();
		Dictionary<string, ElementId> choices = new Dictionary<string, ElementId> { 
		{
			"No title block",
			ElementId.InvalidElementId
		} };
		foreach (FamilySymbol item in list)
		{
			string text = ((ElementType)item).FamilyName + " — " + ((Element)item).Name;
			if (choices.ContainsKey(text))
			{
				text = text + " [" + ((Element)item).Id.Value + "]";
			}
			choices.Add(text, ((Element)item).Id);
		}
		DataGridViewComboBoxColumn dataGridViewComboBoxColumn = new DataGridViewComboBoxColumn
		{
			Name = "Block",
			HeaderText = "Title block",
			FlatStyle = FlatStyle.Flat
		};
		dataGridViewComboBoxColumn.Items.AddRange(choices.Keys.Cast<object>().ToArray());
		grid.Columns.Add(dataGridViewComboBoxColumn);
		DataGridViewComboBoxColumn dataGridViewComboBoxColumn2 = new DataGridViewComboBoxColumn
		{
			Name = "Revision",
			HeaderText = "Revision",
			FlatStyle = FlatStyle.Flat,
			AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
			Width = 160,
			MinimumWidth = 130,
			DropDownWidth = 420,
			DataSource = revisionChoices.Keys.OrderBy((string text2) => (text2 == noRevision) ? "" : text2).ToArray()
		};
		dataGridViewComboBoxColumn2.DefaultCellStyle.NullValue = noRevision;
		dataGridViewComboBoxColumn2.HeaderCell.ToolTipText = "Optional project revision to include on the new sheet.";
		grid.Columns.Add(dataGridViewComboBoxColumn2);
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			Name = "Status",
			HeaderText = "Status",
			ReadOnly = true
		});
		AttachBatchSheetNames(grid, "Name");
		grid.Columns["Number"].FillWeight = 18f;
		grid.Columns["Name"].FillWeight = 37f;
		grid.Columns["Block"].FillWeight = 25f;
		grid.Columns["Status"].FillWeight = 20f;
		foreach (DataGridViewColumn column in grid.Columns)
		{
			column.SortMode = DataGridViewColumnSortMode.NotSortable;
		}
		grid.Columns["Status"].DefaultCellStyle.ForeColor = Color.FromArgb(103, 115, 127);
		grid.CellValueChanged += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (args.RowIndex >= 0 && grid.Columns[args.ColumnIndex].Name != "Status")
			{
				grid.Rows[args.RowIndex].Cells["Status"].Value = null;
			}
		};
		grid.DefaultValuesNeeded += (object sender, DataGridViewRowEventArgs args) =>
		{
			args.Row.Cells["Block"].Value = "No title block";
			args.Row.Cells["Revision"].Value = noRevision;
		};
		Label heading = CreateSheetTabDescription("Enter a unique sheet number and name. Title block and revision are optional.");
		heading.Height += 10;
		heading.Padding = new Padding(8, 0, 8, 10);
		grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
		grid.ColumnHeadersHeight = Math.Max(30, style.ColumnHeadersHeight);
		Button button = DashboardEnhancements.CreateSettingsStyleButton("Create Sheets", DialogResult.None);
		button.BackColor = Color.FromArgb(250, 230, 168);
		Button button2 = (checkNumbers = DashboardEnhancements.CreateSettingsStyleButton("Check Numbers", DialogResult.None));
		page.Controls.Add(grid);
		page.Controls.Add(heading);
		grid.CellDoubleClick += (object sender, DataGridViewCellEventArgs args) =>
		{
			int rowIndex = args.RowIndex;
			SheetWorkspace.Run(grid, () =>
			{
				if (rowIndex >= 0)
				{
					object tag = grid.Rows[rowIndex].Tag;
					ElementId val = (ElementId)((tag is ElementId) ? tag : null);
					if (val != null)
					{
						Element element = doc.GetElement(val);
						ViewSheet val2 = (ViewSheet)(object)((element is ViewSheet) ? element : null);
						if (val2 != null)
						{
							try
							{
								ui.RequestViewChange((View)(object)val2);
								return;
							}
							catch (Exception ex)
							{
								heading.Text = ex.Message;
								return;
							}
						}
						heading.Text = "The created sheet is no longer available in this project.";
					}
				}
			});
		};
		button2.Click += (object sender, EventArgs args) =>
		{
			SheetWorkspace.Run(grid, () =>
			{
				Validate();
			});
		};
		button.Click += (object sender, EventArgs args) =>
		{
			SheetWorkspace.Run(grid, () =>
			{
				//IL_0054: Unknown result type (might be due to invalid IL or missing references)
				//IL_005a: Expected Obj, but got Unknown
				//IL_005c: Unknown result type (might be due to invalid IL or missing references)
				//IL_017c: Unknown result type (might be due to invalid IL or missing references)
				//IL_0182: Invalid comparison between Unknown and I4
				List<DataGridViewRow> list2 = Validate();
				if (list2.Count == 0 || list2.Any((DataGridViewRow row) => Text(row, "Status") != "Ready"))
				{
					return;
				}
				try
				{
					List<ElementId> list3 = new List<ElementId>();
					Transaction val = new Transaction(doc, "BIMlify — Create Sheets");
					try
					{
						val.Start();
						PlacementFailures placementFailures = new PlacementFailures();
						val.SetFailureHandlingOptions(val.GetFailureHandlingOptions().SetFailuresPreprocessor((IFailuresPreprocessor)(object)placementFailures).SetClearAfterRollback(true));
						foreach (DataGridViewRow item2 in list2)
						{
							if (!choices.TryGetValue(Text(item2, "Block"), out var value))
							{
								value = ElementId.InvalidElementId;
							}
							ViewSheet val2 = ViewSheet.Create(doc, value);
							val2.SheetNumber = Text(item2, "Number");
							((Element)val2).Name = Text(item2, "Name");
							string text2 = Text(item2, "Revision");
							if (text2.Length > 0 && revisionChoices.TryGetValue(text2, out var value2) && value2 != ElementId.InvalidElementId)
							{
								val2.SetAdditionalRevisionIds((ICollection<ElementId>)new List<ElementId> { value2 });
							}
							list3.Add(((Element)val2).Id);
						}
						if ((int)val.Commit() != 3)
						{
							throw new InvalidOperationException(placementFailures.Error ?? "Revit could not create the sheets.");
						}
					}
					finally
					{
						((IDisposable)val)?.Dispose();
					}
					for (int num = 0; num < list2.Count; num++)
					{
						DataGridViewRow dataGridViewRow = list2[num];
						dataGridViewRow.Tag = list3[num];
						dataGridViewRow.Cells["Status"].Value = "Created successfully";
						dataGridViewRow.Cells["Status"].ToolTipText = "Double-click to open this sheet in Revit.";
						dataGridViewRow.Cells["Status"].Style.ForeColor = Color.FromArgb(36, 112, 65);
						dataGridViewRow.ReadOnly = true;
					}
					heading.Text = list2.Count + " sheets created. Double-click a created row to open its sheet in Revit.";
				}
				catch (Exception ex)
				{
					heading.Text = ex.Message;
				}
			});
		};
		return button;
		List<DataGridViewRow> Validate()
		{
			//IL_0061: Unknown result type (might be due to invalid IL or missing references)
			if (!grid.EndEdit())
			{
				return new List<DataGridViewRow>();
			}
			List<DataGridViewRow> list2 = (from DataGridViewRow row in grid.Rows
				where !row.IsNewRow && !row.ReadOnly && (Text(row, "Number").Length > 0 || Text(row, "Name").Length > 0)
				select row).ToList();
			HashSet<string> hashSet = new HashSet<string>(from ViewSheet sheet in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
				select sheet.SheetNumber, StringComparer.OrdinalIgnoreCase);
			HashSet<string> hashSet2 = new HashSet<string>(from @group in list2.GroupBy((DataGridViewRow row) => Text(row, "Number"), StringComparer.OrdinalIgnoreCase)
				where @group.Count() > 1
				select @group.Key, StringComparer.OrdinalIgnoreCase);
			foreach (DataGridViewRow item3 in list2)
			{
				string text2 = Text(item3, "Number");
				DataGridViewCell dataGridViewCell = item3.Cells["Status"];
				string value;
				if (text2.Length != 0)
				{
					if (Text(item3, "Name").Length != 0)
					{
						if (hashSet.Contains(text2))
						{
							value = "Number already exists";
						}
						else
						{
							value = (hashSet2.Contains(text2) ? "Duplicate in this list" : "Ready");
						}
					}
					else
					{
						value = "Sheet name required";
					}
				}
				else
				{
					value = "Sheet number required";
				}
				dataGridViewCell.Value = value;
				string text3 = Text(item3, "Revision");
				if (text3.Length > 0 && (!revisionChoices.TryGetValue(text3, out var value2) || (value2 != ElementId.InvalidElementId && !(doc.GetElement(value2) is Revision))))
				{
					item3.Cells["Status"].Value = "Revision is unavailable";
				}
			}
			int num = list2.Count((DataGridViewRow row) => Text(row, "Status") == "Ready");
			heading.Text = ((list2.Count == 0) ? "Enter a sheet number and name in a new row." : (num + " of " + list2.Count + " sheets ready. Review the Status column."));
			return list2;
		}
	}

	private static string Text(DataGridViewRow row, string column)
	{
		return Convert.ToString(row.Cells[column].Value).Trim();
	}

	public static void Attach(Form form, UIDocument ui)
	{
		ToolUndoShortcut.Attach(form);
		if (ui == null || form == null)
		{
			return;
		}
		try
		{
			ToolUndoShortcut.Initialize();
		}
		catch (InvalidOperationException)
		{
		}
		ToolUndoShortcut.Watch(ui.Application);
		DataGridView original = form.Controls.OfType<Panel>().SelectMany((Panel panel) => panel.Controls.OfType<DataGridView>()).FirstOrDefault((DataGridView grid) => grid.Columns.Cast<DataGridViewColumn>().Any((DataGridViewColumn column) => column.HeaderText == "Preview Number"));
		if (original == null)
		{
			return;
		}
		// The original grid has legacy batch-edit handlers. Use an independent grid
		// with the same appearance and data so both tabs share the new workflow.
		DataGridView legacyGrid = original;
		original = CloneSheetGrid(legacyGrid);
		original.Columns[0].Name = "Use";
		legacyGrid.Parent.Controls.Add(original);
		legacyGrid.Parent.Controls.Remove(legacyGrid);
		SheetWorkspace.Attach(form, ui);
		Control parent = original.Parent;
		TabControl tabs = new TabControl
		{
			Dock = DockStyle.Fill,
			DrawMode = TabDrawMode.OwnerDrawFixed,
			SizeMode = TabSizeMode.Fixed,
			ItemSize = new Size(170, 32),
			Padding = new Point(12, 4),
			Font = new Font("Segoe UI", 9f),
			BackColor = Color.FromArgb(238, 241, 245)
		};
		tabs.DrawItem += (object sender, DrawItemEventArgs args) =>
		{
			if (args.Index >= 0 && args.Index < tabs.TabPages.Count)
			{
				Rectangle bounds = args.Bounds;
				bool flag = args.Index == tabs.SelectedIndex;
				using (SolidBrush brush = new SolidBrush(flag ? Color.White : Color.FromArgb(222, 226, 231)))
				{
					args.Graphics.FillRectangle(brush, bounds);
				}
				using (Pen pen = new Pen(Color.FromArgb(161, 169, 178)))
				{
					args.Graphics.DrawRectangle(pen, bounds.Left, bounds.Top, bounds.Width - 1, bounds.Height - 1);
				}
				using (Font font = new Font(tabs.Font, flag ? FontStyle.Bold : FontStyle.Regular))
				{
					TextRenderer.DrawText(args.Graphics, tabs.TabPages[args.Index].Text, font, Rectangle.Inflate(bounds, -6, -2), Color.FromArgb(67, 76, 86), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter);
				}
				if (flag)
				{
					using (Pen pen2 = new Pen(Color.FromArgb(220, 177, 82), 2f))
					{
						args.Graphics.DrawLine(pen2, bounds.Left + 1, bounds.Bottom - 2, bounds.Right - 2, bounds.Bottom - 2);
					}
				}
			}
		};
		TabPage organization = new TabPage("Sheets organization")
		{
			BackColor = Color.White
		};
		TabPage tools = new TabPage("Edit/copy sheets")
		{
			BackColor = Color.White
		};
		List<Revision> source = (from revision in Revision.GetAllRevisionIds(ui.Document).Select((ElementId id) =>
			{
				Element element = ui.Document.GetElement(id);
				return (Revision)(object)((element is Revision) ? element : null);
			})
			where revision != null
			orderby revision.SequenceNumber
			select revision).ToList();
		Dictionary<string, ElementId> revisionChoices = source.GroupBy(RevisionLabel, StringComparer.Ordinal).ToDictionary((IGrouping<string, Revision> group) => group.Key, (IGrouping<string, Revision> group) => ((Element)group.Last()).Id, StringComparer.Ordinal);
		revisionChoices["(No revision)"] = ElementId.InvalidElementId;
		var pendingRevisions = new Dictionary<DataGridViewRow, HashSet<ElementId>>();
		Action saveCopyTab = PopulateTools(form, tools, original, ui.Document, revisionChoices, "(No revision)", pendingRevisions, out var copyActions, out var _, out var copyStatus);
		parent.Controls.Remove(original);
		organization.Controls.Add(original);
		AddSheetSearch(organization, original);
		tabs.TabPages.Add(organization);
		tabs.TabPages.Add(tools);
		TabPage creation = new TabPage("Create Sheets")
		{
			BackColor = Color.White,
			Padding = new Padding(6)
		};
		tabs.TabPages.Add(creation);
		Button createAction = PopulateSheetCreation(creation, original, ui, revisionChoices, "(No revision)", out var checkNumbers);
		TabPage placement = new TabPage("Place Views on Sheets")
		{
			BackColor = Color.White,
			Padding = new Padding(8)
		};
		tabs.TabPages.Add(placement);
		AddSheetTabDescription(organization, "Edit sheet names and numbers in the table, then click Save Changes.");
		AddSheetTabDescription(tools, "Edit sheet details or select the sheets you want to copy.");
		Button[] placementActions = null;
		parent.Controls.Add(tabs);
		Button button = form.Controls.Cast<Control>().SelectMany(Descendants).OfType<Button>()
			.FirstOrDefault((Button button3) => button3.Text == "Apply Organization");
		if (button == null)
		{
			return;
		}
		Control footer = button.Parent;
		Button save = DashboardEnhancements.CreateSettingsStyleButton("Save Changes", DialogResult.None);
		save.Name = "BIMlifyConfirmContinue";
		save.BackColor = Color.FromArgb(250, 230, 168);
		save.Bounds = button.Bounds;
		int num = Math.Max(104, button.Width - 8);
		save.SetBounds(button.Right - num, button.Top, num, button.Height);
		save.Anchor = button.Anchor;
		footer.Controls.Add(save);
		button.Visible = false;
		save.BringToFront();
		Button cancel = footer.Controls.OfType<Button>().FirstOrDefault((Button button3) => button3.DialogResult == DialogResult.Cancel || button3.Text == "Cancel");
		if (cancel != null)
		{
			cancel.Click += (object sender, EventArgs args) =>
			{
				form.Close();
			};
		}
		if (cancel != null && cancel.Left < save.Left)
		{
			int right = save.Right;
			save.Left = cancel.Left;
			cancel.Left = right - cancel.Width;
		}
		MoveActionToFooter(createAction);
		MoveActionToFooter(checkNumbers);
		Button[] array = copyActions;
		foreach (Button button2 in array)
		{
			MoveActionToFooter(button2);
		}
		Label label = Descendants(form).OfType<Label>().FirstOrDefault((Label label3) => label3.Text == "Filter sheets");
		if (label?.Parent != null)
		{
			label.Parent.Hide();
		}
		Control actionPanel = footer.Parent;
		Label loadedStatus = actionPanel.Controls.OfType<Label>().FirstOrDefault((Label label3) => label3.Dock == DockStyle.Left);
		if (loadedStatus != null)
		{
			loadedStatus.Width = 150;
			loadedStatus.Visible = false;
		}
		if (copyStatus != null)
		{
			copyStatus.Parent?.Controls.Remove(copyStatus);
			actionPanel.Controls.Add(copyStatus);
			copyStatus.Dock = DockStyle.Left;
			copyStatus.Width = 230;
			copyStatus.Height = 24;
			copyStatus.Padding = new Padding(12, 0, 0, 0);
			copyStatus.TextAlign = ContentAlignment.MiddleLeft;
			copyStatus.Font = new Font("Segoe UI", 8f);
			copyStatus.BackColor = actionPanel.BackColor;
			copyStatus.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left;
			copyStatus.BringToFront();
		}
		Button all = DashboardEnhancements.CreateSettingsStyleButton("Select all", DialogResult.None);
		Button none = DashboardEnhancements.CreateSettingsStyleButton("Clear Selection", DialogResult.None);
		all.SetBounds(174, 18, 96, 30);
		none.SetBounds(all.Right + 12, all.Top, all.Width, all.Height);
		footer.Controls.Add(all);
		footer.Controls.Add(none);
		all.BringToFront();
		none.BringToFront();
		all.Click += (object sender, EventArgs args) =>
		{
			SetChecked(original, value: true);
		};
		none.Click += (object sender, EventArgs args) =>
		{
			SetChecked(original, value: false);
		};
		DataGridViewComboBoxColumn dataGridViewColumn = new DataGridViewComboBoxColumn
		{
			Name = "CurrentRevision",
			HeaderText = "Current revision",
			DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
			FlatStyle = FlatStyle.Flat,
			DataSource = revisionChoices.Keys.OrderBy((string text) => (text == "(No revision)") ? "" : text).ToArray(),
			AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
			Width = 160,
			MinimumWidth = 130,
			DropDownWidth = 420,
			SortMode = DataGridViewColumnSortMode.NotSortable
		};
		original.Columns.RemoveAt(1);
		original.Columns.Insert(1, dataGridViewColumn);
		original.Columns[2].HeaderText = "Sheet preview";
		original.Columns[2].HeaderCell.ToolTipText = "Preview of the sheet number and sheet name in this row.";
		original.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
		original.Columns[2].Width = Math.Max(original.Columns[2].Width, 260);
		original.Columns[2].MinimumWidth = 240;
		original.Columns[3].HeaderCell.ToolTipText = "Edit this number and click Save Changes.";
		Label label2 = Descendants(form).OfType<Label>().FirstOrDefault((Label label3) => label3.Text.StartsWith("Group Code ="));
		if (label2 != null)
		{
			label2.Text = "Edit sheet numbers in the table, then click Save Changes.";
		}
		original.Columns[3].ReadOnly = false;
		foreach (DataGridViewRow item in (IEnumerable)original.Rows)
		{
			item.Cells[0].Value = false;
			DataGridViewCell dataGridViewCell = item.Cells[1];
			object tag = item.Tag;
			ViewSheet val = (ViewSheet)((tag is ViewSheet) ? tag : null);
			dataGridViewCell.Value = ((val != null) ? CurrentRevisionLabel(val, ui.Document, "(No revision)") : "(No revision)");
		}
		original.ClearSelection();
		SelectFirstRowOnOpen(form, original);
		original.CellFormatting += (object sender, DataGridViewCellFormattingEventArgs args) =>
		{
			if (args.RowIndex >= 0 && args.ColumnIndex == 2)
			{
				args.Value = Convert.ToString(original.Rows[args.RowIndex].Cells[4].Value) + " — " + Convert.ToString(original.Rows[args.RowIndex].Cells[3].Value);
			}
		};
		original.CellDoubleClick += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (args.RowIndex >= 0 && (args.ColumnIndex == 1 || args.ColumnIndex == 3 || args.ColumnIndex == 4))
			{
				original.CurrentCell = original.Rows[args.RowIndex].Cells[args.ColumnIndex];
				original.BeginEdit(selectAll: true);
			}
		};
		AttachSheetCheckboxes(original);
		KeepOrganizationGroupHighlight(original);
		DashboardEnhancements.AttachGridEditEscape(original);
		DataGridViewRow[] batchRows = Array.Empty<DataGridViewRow>();
		GroupEditUndo batchSnapshot = null;
		Func<DataGridViewRow, int, DataGridViewRow[]> readSelection = TrackBatchSelection(original, 1, 3, 4);
		string originalValue = null;
		Stack<GroupEditUndo> groupUndo = new Stack<GroupEditUndo>();
		bool restoringGroupUndo = false;
		int argsColumn = -1;
		bool UndoLastGroupEdit()
		{
			if (groupUndo.Count == 0)
				return false;

			GroupEditUndo undo = groupUndo.Pop();
			restoringGroupUndo = true;
			var selectedCells = original.SelectedCells.Cast<DataGridViewCell>().ToArray();
			try
			{
				// The original sheet grid also propagates cell changes to selected rows.
				// Clear the UI selection while restoring, so that handler cannot overwrite
				// individual saved values; it may still act on its cached batch once.
				original.ClearSelection();
				foreach (GroupEditUndoCell cell in undo.Cells)
				{
					if (cell.Row.DataGridView == original && !cell.Row.IsNewRow)
					{
						cell.Row.Cells[undo.Column].Value = cell.Value;
						cell.Row.Cells[0].Value = cell.Use;
					}
				}
				if (undo.PendingRevisions != null)
				{
					foreach (GroupEditUndoCell cell in undo.Cells) pendingRevisions.Remove(cell.Row);
					foreach (var entry in undo.PendingRevisions) pendingRevisions[entry.Key] = new HashSet<ElementId>(entry.Value);
				}
				// Reapply the first value after the old handler has cleared its cached batch.
				if (undo.Cells.Count > 0 && undo.Cells[0].Row.DataGridView == original)
					undo.Cells[0].Row.Cells[undo.Column].Value = undo.Cells[0].Value;
				foreach (var cell in selectedCells)
					if (cell.DataGridView == original && cell.Visible) cell.Selected = true;
				if (undo.Column == 1)
				{
					batchSnapshot = new GroupEditUndo { Column = 1 };
					foreach (var row in batchRows.Where(row => row.DataGridView == original && !row.IsNewRow))
						batchSnapshot.Cells.Add(new GroupEditUndoCell { Row = row, Value = row.Cells[1].Value, Use = row.Cells[0].Value });
				}
				original.Invalidate();
				return true;
			}
			finally
			{
				restoringGroupUndo = false;
			}
		}
		KeyEventHandler undoOrganization = (_, args) =>
		{
			if (args.Control && args.KeyCode == Keys.Z)
			{
				if (original.IsCurrentCellInEditMode) original.EndEdit();
				if (UndoLastGroupEdit()) { args.Handled = true; args.SuppressKeyPress = true; }
			}
		};
		AttachGridUndoKey(original, undoOrganization);
		form.KeyPreview = true;
		form.KeyDown += (sender, args) =>
		{
			if (tabs.SelectedTab == organization && original.ContainsFocus && !args.Handled)
				undoOrganization(sender, args);
		};
		original.CellBeginEdit += (object sender, DataGridViewCellCancelEventArgs args) =>
		{
			DataGridViewRow dataGridViewRow2 = original.Rows[args.RowIndex];
			originalValue = Convert.ToString(dataGridViewRow2.Cells[args.ColumnIndex].Value);
			batchRows = (from row in readSelection(dataGridViewRow2, args.ColumnIndex)
				where row.Visible && row.Tag is ViewSheet
				select row).ToArray();
			if (Convert.ToBoolean(dataGridViewRow2.Cells[0].Value))
			{
				batchRows = (from DataGridViewRow row in original.Rows
					where row.Visible && row.Tag is ViewSheet && Convert.ToBoolean(row.Cells[0].Value)
					select row).ToArray();
			}
			batchSnapshot = new GroupEditUndo { Column = args.ColumnIndex };
			foreach (DataGridViewRow row in batchRows)
				batchSnapshot.Cells.Add(new GroupEditUndoCell { Row = row, Value = row.Cells[args.ColumnIndex].Value, Use = row.Cells[0].Value });
		};
		original.CellEndEdit += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (!restoringGroupUndo && !DashboardEnhancements.IsCancellingGridEdit(original) && args.RowIndex >= 0 && (args.ColumnIndex == 3 || args.ColumnIndex == 4))
			{
				DataGridViewRow dataGridViewRow2 = original.Rows[args.RowIndex];
				string text = Convert.ToString(dataGridViewRow2.Cells[args.ColumnIndex].Value);
				if (!string.Equals(originalValue, text, StringComparison.Ordinal))
				{
					if (batchRows.Length > 1 && batchRows.Contains(dataGridViewRow2))
					{
						if (args.ColumnIndex == 3)
						{
							Match match = Regex.Match(text, "[0-9]+$");
							if (!match.Success || !long.TryParse(match.Value, out var result) || result < Array.IndexOf(batchRows, dataGridViewRow2) || result > long.MaxValue - batchRows.Length)
							{
								dataGridViewRow2.Cells[3].Value = originalValue;
								DashboardEnhancements.ShowSettingsStyleMessage(form, "Smart Sheets", "For a group edit, enter a sheet number ending in digits, such as A-101.");
								return;
							}
						}
						groupUndo.Push(batchSnapshot);
						argsColumn = args.ColumnIndex;
						if (args.ColumnIndex == 1 || args.ColumnIndex == 4)
						{
							DataGridViewRow[] array2 = batchRows;
							foreach (DataGridViewRow dataGridViewRow3 in array2)
							{
								dataGridViewRow3.Cells[args.ColumnIndex].Value = text;
								dataGridViewRow3.Cells[0].Value = true;
							}
						}
						else
						{
							Match match = Regex.Match(text, "[0-9]+$");
							long.TryParse(match.Value, out var result);
							long num3 = result - Array.IndexOf(batchRows, dataGridViewRow2);
							for (int j = 0; j < batchRows.Length; j++)
							{
								batchRows[j].Cells[3].Value = text.Substring(0, match.Index) + (num3 + j).ToString("D" + match.Length, CultureInfo.InvariantCulture);
								batchRows[j].Cells[0].Value = true;
							}
						}
						original.Invalidate();
					}
					dataGridViewRow2.Cells[0].Value = true;
					original.InvalidateRow(args.RowIndex);
				}
			}
		};
		ConnectRevisionSelection(original, original, revisionChoices, pendingRevisions, copyStatus, groupUndo, attachUndo: false);
		save.Click += (object sender, EventArgs args) =>
		{
			SheetWorkspace.Run(original, () =>
			{
				if (tabs.SelectedTab != placement && tabs.SelectedTab != creation)
				{
					if (tabs.SelectedTab == tools)
					{
						saveCopyTab();
					}
					else if (original.EndEdit())
					{
						try
						{
							SaveSheetRows(ui.Document, from DataGridViewRow row in original.Rows
								where Convert.ToBoolean(row.Cells[0].Value)
								select row, 3, 4);
							SaveSheetRevisions(ui.Document, from DataGridViewRow row in original.Rows
								where Convert.ToBoolean(row.Cells[0].Value)
								select row, 1, revisionChoices, "(No revision)");
							var existingSheetChanges = pendingRevisions.Where(entry => entry.Key.Tag is ViewSheet)
								.ToDictionary(entry => entry.Key, entry => entry.Value);
							SavePendingSheetRevisions(ui.Document, existingSheetChanges);
							foreach (var row in existingSheetChanges.Keys)
							{
								row.Cells[1].Value = CurrentRevisionLabel((ViewSheet)row.Tag, ui.Document, "(No revision)");
								pendingRevisions.Remove(row);
							}
							RefreshOrganizationRevisions(original, ui.Document, "(No revision)");
							if (loadedStatus != null)
							{
								loadedStatus.ForeColor = Color.FromArgb(39, 125, 72);
								loadedStatus.Text = "Sheet changes saved.";
							}
						}
						catch (Exception ex2)
						{
							DashboardEnhancements.ShowSettingsStyleMessage(form, "Smart Sheets", ex2.Message);
						}
					}
				}
			});
		};
		actionPanel.SizeChanged += (object sender, EventArgs args) =>
		{
			LayoutActions();
		};
		form.Shown += (object sender, EventArgs args) =>
		{
			LayoutActions();
		};
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			tabs.Invalidate();
			Button button3 = all;
			bool visible = (none.Visible = tabs.SelectedTab == organization);
			button3.Visible = visible;
			bool flag2 = tabs.SelectedTab == placement;
			bool flag3 = tabs.SelectedTab == tools;
			if (flag2 && placementActions == null)
			{
				placementActions = PopulateViewPlacement(placement, original, ui);
				Button[] array2 = placementActions;
				foreach (Button button4 in array2)
				{
					MoveActionToFooter(button4);
				}
			}
			LayoutActions();
			if (tabs.SelectedTab != organization)
			{
				return;
			}
			foreach (DataGridViewRow item2 in (IEnumerable)original.Rows)
			{
				object tag2 = item2.Tag;
				ViewSheet val2 = (ViewSheet)((tag2 is ViewSheet) ? tag2 : null);
				if (val2 != null && ((Element)val2).IsValidObject && !Convert.ToBoolean(item2.Cells[0].Value))
				{
					item2.Cells[3].Value = val2.SheetNumber;
				}
			}
		};
		void LayoutActions()
		{
			bool flag = tabs.SelectedTab == placement;
			bool flag2 = tabs.SelectedTab == tools;
			bool flag3 = tabs.SelectedTab == creation;
			List<Button> list = new List<Button>();
			if (tabs.SelectedTab == organization)
			{
				list.AddRange(new Button[2] { all, none });
			}
			if (flag2)
			{
				list.AddRange(copyActions);
			}
			if (flag3)
			{
				list.AddRange(new Button[2] { checkNumbers, createAction });
			}
			else if (flag && placementActions != null)
			{
				list.AddRange(placementActions);
			}
			else
			{
				list.Add(save);
			}
			if (cancel != null)
			{
				list.Add(cancel);
			}
			int[] array2 = list.Select((Button button3) => Math.Max(96, TextRenderer.MeasureText(button3.Text, button3.Font).Width + 24)).ToArray();
			int num3 = Math.Max(0, 18 - actionPanel.Padding.Right);
			int num4 = array2.Sum() + 12 * (list.Count - 1) + num3;
			if (footer.Width != num4)
			{
				footer.Width = num4;
			}
			int num5 = footer.ClientSize.Width - num4;
			for (int num6 = 0; num6 < list.Count; num6++)
			{
				list[num6].Anchor = AnchorStyles.Top | AnchorStyles.Left;
				list[num6].SetBounds(num5, Math.Max(0, (footer.ClientSize.Height - 30) / 2), array2[num6], 30);
				num5 += array2[num6] + 12;
			}
			foreach (Button item3 in footer.Controls.OfType<Button>())
			{
				item3.Visible = list.Contains(item3);
			}
		}
		void MoveActionToFooter(Button button3)
		{
			button3.Dock = DockStyle.None;
			button3.Bounds = save.Bounds;
			button3.Anchor = save.Anchor;
			footer.Controls.Add(button3);
			button3.Visible = false;
			button3.BringToFront();
		}
	}

	private static DataGridView CloneSheetGrid(DataGridView source)
	{
		var grid = new DataGridView
		{
			Dock = source.Dock, Font = source.Font, BackgroundColor = source.BackgroundColor,
			BorderStyle = source.BorderStyle, GridColor = source.GridColor,
			AllowUserToAddRows = source.AllowUserToAddRows, AllowUserToDeleteRows = source.AllowUserToDeleteRows,
			AllowUserToResizeRows = source.AllowUserToResizeRows, RowHeadersVisible = source.RowHeadersVisible,
			MultiSelect = source.MultiSelect, SelectionMode = source.SelectionMode, EditMode = source.EditMode,
			AutoSizeColumnsMode = source.AutoSizeColumnsMode, EnableHeadersVisualStyles = source.EnableHeadersVisualStyles,
			ColumnHeadersHeight = source.ColumnHeadersHeight,
			ColumnHeadersDefaultCellStyle = source.ColumnHeadersDefaultCellStyle.Clone(),
			DefaultCellStyle = source.DefaultCellStyle.Clone(),
			AlternatingRowsDefaultCellStyle = source.AlternatingRowsDefaultCellStyle.Clone()
		};
		grid.RowTemplate.Height = source.RowTemplate.Height;
		foreach (DataGridViewColumn column in source.Columns) grid.Columns.Add((DataGridViewColumn)column.Clone());
		foreach (DataGridViewRow row in source.Rows)
		{
			if (row.IsNewRow) continue;
			int index = grid.Rows.Add(row.Cells.Cast<DataGridViewCell>().Select(cell => cell.Value).ToArray());
			grid.Rows[index].Tag = row.Tag;
			grid.Rows[index].Height = row.Height;
		}
		return grid;
	}

	private static Func<DataGridViewRow, int, DataGridViewRow[]> TrackBatchSelection(DataGridView grid, params int[] editableColumns)
	{
		Dictionary<int, DataGridViewRow[]> groups = editableColumns.ToDictionary((int column) => column, (int column) => Array.Empty<DataGridViewRow>());
		grid.SelectionChanged += (object sender, EventArgs args) =>
		{
			int[] array = editableColumns;
			foreach (int num in array)
			{
				DataGridViewRow[] array2 = Selected(num);
				if (array2.Length > 1 || array2.Length == 0 || !groups[num].Contains(array2[0]))
				{
					groups[num] = array2;
				}
			}
		};
		return (DataGridViewRow row, int column) =>
		{
			if (!groups.TryGetValue(column, out var value))
			{
				return Array.Empty<DataGridViewRow>();
			}
			DataGridViewRow[] array = Selected(column);
			DataGridViewRow[] result = ((array.Length > 1) ? array : (value.Contains(row) ? value.Where((DataGridViewRow item) => item.DataGridView == grid && item.Visible).ToArray() : array));
			return result;
		};
		DataGridViewRow[] Selected(int column)
		{
			return (from row in (from row in grid.SelectedRows.Cast<DataGridViewRow>().Concat(from DataGridViewCell cell in grid.SelectedCells
						where cell.ColumnIndex == column
						select cell.OwningRow)
					where row.Visible && !row.IsNewRow
					select row).Distinct()
				orderby row.Index
				select row).ToArray();
		}
	}

	private static void SelectFirstRowOnOpen(Form form, DataGridView grid)
	{
		bool selected = false;
		void SelectFirst()
		{
			if (selected || grid.IsDisposed || !grid.Visible) return;
			var row = grid.Rows.Cast<DataGridViewRow>().FirstOrDefault(item => item.Visible && !item.IsNewRow);
			if (row == null) return;
			var cell = row.Cells.Cast<DataGridViewCell>().FirstOrDefault(item => item.Visible);
			if (cell == null) return;
			grid.ClearSelection();
			grid.CurrentCell = cell;
			row.Selected = true;
			selected = true;
		}
		grid.VisibleChanged += (_, __) => SelectFirst();
		form.Shown += (_, __) => SelectFirst();
		SelectFirst();
	}

	private static void KeepOrganizationGroupHighlight(DataGridView grid, int useColumnIndex = 0)
	{
		grid.CurrentCellChanged += (_, __) => grid.Invalidate();
		grid.CellValueChanged += (_, args) =>
		{
			if (args.RowIndex >= 0 && args.ColumnIndex == useColumnIndex)
			{
				grid.Invalidate();
			}
		};
		grid.CellFormatting += (_, args) =>
		{
			if (args.RowIndex >= 0 &&
				grid.CurrentRow?.Cells[useColumnIndex].Value is true &&
				grid.Rows[args.RowIndex].Cells[useColumnIndex].Value is true)
			{
				args.CellStyle.BackColor = args.CellStyle.SelectionBackColor;
				args.CellStyle.ForeColor = args.CellStyle.SelectionForeColor;
			}
		};
	}

	private static void AttachGridUndoKey(DataGridView grid, KeyEventHandler handler)
	{
		grid.KeyDown += handler;
		grid.EditingControlShowing += (_, args) =>
		{
			args.Control.KeyDown -= handler;
			args.Control.KeyDown += handler;
		};
	}

	private static void AttachBatchSheetNames(DataGridView grid, string column, Stack<GroupEditUndo> sharedUndo = null)
	{
		int nameIndex = grid.Columns[column].Index;
		Func<DataGridViewRow, int, DataGridViewRow[]> readSelection = TrackBatchSelection(grid, nameIndex);
		DataGridViewRow[] targets = Array.Empty<DataGridViewRow>();
		GroupEditUndo nameSnapshot = null;
		string before = null;
		Stack<GroupEditUndo> undoStack = sharedUndo ?? new Stack<GroupEditUndo>();
		KeyEventHandler undoNames = (_, args) =>
		{
			if (args.Handled || !args.Control || args.KeyCode != Keys.Z)
				return;
			if (grid.IsCurrentCellInEditMode && grid.CurrentCell != null && grid.CurrentCell.ColumnIndex == nameIndex) grid.EndEdit();
			if (undoStack.Count == 0) return;

			GroupEditUndo undo = undoStack.Pop();
			foreach (GroupEditUndoCell cell in undo.Cells)
			{
				if (cell.Row.DataGridView == grid && !cell.Row.IsNewRow)
					cell.Row.Cells[undo.Column].Value = cell.Value;
			}
			grid.Invalidate();
			args.Handled = true;
			args.SuppressKeyPress = true;
		};
		if (sharedUndo == null) AttachGridUndoKey(grid, undoNames);
		grid.CellBeginEdit += (object sender, DataGridViewCellCancelEventArgs args) =>
		{
			if (args.ColumnIndex == nameIndex)
			{
				DataGridViewRow dataGridViewRow = grid.Rows[args.RowIndex];
				before = Convert.ToString(dataGridViewRow.Cells[nameIndex].Value);
				targets = readSelection(dataGridViewRow, nameIndex);
				if (grid.Columns.Contains("Use") && Convert.ToBoolean(dataGridViewRow.Cells["Use"].Value))
					targets = grid.Rows.Cast<DataGridViewRow>().Where(row => row.Visible && !row.IsNewRow && Convert.ToBoolean(row.Cells["Use"].Value)).ToArray();
				nameSnapshot = new GroupEditUndo { Column = nameIndex };
				foreach (DataGridViewRow target in targets)
					nameSnapshot.Cells.Add(new GroupEditUndoCell { Row = target, Value = target.Cells[nameIndex].Value });
			}
		};
		grid.CellEndEdit += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (args.ColumnIndex == nameIndex && args.RowIndex >= 0 && !DashboardEnhancements.IsCancellingGridEdit(grid))
			{
				DataGridViewRow row = grid.Rows[args.RowIndex];
				string text = Convert.ToString(row.Cells[nameIndex].Value);
				if (!(text == before) && targets.Contains(row))
				{
					if (targets.Length > 1)
					{
						undoStack.Push(nameSnapshot);
					}
					foreach (DataGridViewRow item in targets.Where((DataGridViewRow target) => target != row && target.DataGridView == grid && target.Visible && !target.Cells[nameIndex].ReadOnly))
					{
						item.Cells[nameIndex].Value = text;
					}
				}
			}
		};
	}

	private static void AddSheetTabDescription(TabPage page, string text)
	{
		Label description = CreateSheetTabDescription(text);
		description.Height += 4;
		description.Padding = new Padding(8, 4, 8, 0);
		page.Controls.Add(description);
		description.SendToBack();
	}

	private static Label CreateSheetTabDescription(string text)
	{
		return new Label
		{
			Text = text,
			Dock = DockStyle.Top,
			Height = 32,
			Padding = new Padding(8, 0, 8, 0),
			Font = SheetDescriptionFont,
			ForeColor = Color.FromArgb(102, 109, 118),
			TextAlign = ContentAlignment.MiddleLeft,
			AutoEllipsis = true
		};
	}

	private static IEnumerable<Control> Descendants(Control control)
	{
		yield return control;
		foreach (Control child in control.Controls)
		{
			foreach (Control item in Descendants(child))
			{
				yield return item;
			}
		}
	}

	private static string DisplayBrowserGroup(BrowserOrganization browser, ViewSheet sheet)
	{
		return (browser == null) ? "" : string.Join(" / ", from folder in browser.GetFolderItems(((Element)sheet).Id)
			select (folder.Name ?? "").Trim() into name
			where name.Length > 0 && name.Any((char character) => character != '?')
			select name);
	}

	private static Action PopulateTools(Form form, TabPage page, DataGridView original, Document doc, IReadOnlyDictionary<string, ElementId> revisionChoices, string noRevision, Dictionary<DataGridViewRow, HashSet<ElementId>> pendingRevisions, out Button[] actions, out CheckBox duplicateViews, out Label copyStatus)
	{
		//IL_0055: Unknown result type (might be due to invalid IL or missing references)
		BrowserOrganization browser = BrowserOrganization.GetCurrentBrowserOrganizationForSheets(doc);
		Func<ViewSheet, string> groupPath = (ViewSheet sheet) => DisplayBrowserGroup(browser, sheet);
		var list = (from ViewSheet sheet in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
			where !sheet.IsPlaceholder
			select new
			{
				Sheet = sheet,
				Group = groupPath(sheet)
			}).OrderBy(item => item.Group, StringComparer.CurrentCultureIgnoreCase).ThenBy(item => item.Sheet.SheetNumber, StringComparer.CurrentCultureIgnoreCase).ToList();
		DataGridView grid = new DataGridView
		{
			Dock = DockStyle.Fill,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			RowHeadersVisible = false,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect
		};
		DashboardEnhancements.AttachGridEditEscape(grid);
		EventHandler eventHandler = (object sender, EventArgs args) =>
		{
			grid.Font = original.Font;
			grid.EnableHeadersVisualStyles = original.EnableHeadersVisualStyles;
			grid.ColumnHeadersDefaultCellStyle = original.ColumnHeadersDefaultCellStyle.Clone();
			grid.DefaultCellStyle = original.DefaultCellStyle.Clone();
			grid.AlternatingRowsDefaultCellStyle = original.AlternatingRowsDefaultCellStyle.Clone();
			grid.GridColor = original.GridColor;
			grid.BackgroundColor = original.BackgroundColor;
			grid.BorderStyle = original.BorderStyle;
			grid.ColumnHeadersHeight = original.ColumnHeadersHeight;
			var referenceRow = original.Rows.Cast<DataGridViewRow>().FirstOrDefault(row => !row.IsNewRow && row.Visible);
			grid.RowTemplate.Height = referenceRow?.Height ?? original.RowTemplate.Height;
			foreach (DataGridViewRow item in (IEnumerable)grid.Rows)
			{
				item.Height = grid.RowTemplate.Height;
			}
		};
		eventHandler(form, EventArgs.Empty);
		form.Shown += eventHandler;
		grid.VisibleChanged += (_, __) => { if (grid.Visible) eventHandler(grid, EventArgs.Empty); };
		grid.Columns.Add("Group", "Revit browser group");
		grid.Columns["Group"].Visible = false;
		DataGridViewComboBoxColumn dataGridViewColumn = new DataGridViewComboBoxColumn
		{
			Name = "CurrentRevision",
			HeaderText = "Current revision",
			DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton,
			FlatStyle = FlatStyle.Flat,
			DataSource = revisionChoices.Keys.OrderBy((string text) => (text == noRevision) ? "" : text).ToArray(),
			AutoSizeMode = DataGridViewAutoSizeColumnMode.None,
			Width = 160,
			MinimumWidth = 130,
			DropDownWidth = 420,
			SortMode = DataGridViewColumnSortMode.NotSortable
		};
		grid.Columns.Add(dataGridViewColumn);
		grid.Columns.Add("Current", "Current sheet number");
		grid.Columns.Add("Number", "New sheet number");
		grid.Columns.Add("Name", "Sheet name");
		var useColumn = (DataGridViewCheckBoxColumn)original.Columns[0].Clone();
		useColumn.Name = "Use";
		useColumn.HeaderText = "Use";
		useColumn.ReadOnly = false;
		useColumn.Visible = true;
		useColumn.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
		useColumn.Width = original.Columns[0].Width;
		useColumn.MinimumWidth = original.Columns[0].MinimumWidth;
		useColumn.Resizable = original.Columns[0].Resizable;
		useColumn.SortMode = original.Columns[0].SortMode;
		useColumn.DefaultCellStyle = original.Columns[0].DefaultCellStyle.Clone();
		useColumn.HeaderCell.Style = original.Columns[0].HeaderCell.Style.Clone();
		useColumn.HeaderCell.ToolTipText = original.Columns[0].HeaderCell.ToolTipText;
		grid.Columns.Add(useColumn);
		useColumn.DisplayIndex = 0;
		useColumn.Frozen = true;
		void MatchUseColumnWidth()
		{
			if (!grid.IsDisposed && !original.IsDisposed && useColumn.DataGridView == grid)
				useColumn.Width = Math.Max(useColumn.MinimumWidth, original.Columns[0].Width);
		}
		original.ColumnWidthChanged += (_, args) =>
		{
			if (args.Column == original.Columns[0]) MatchUseColumnWidth();
		};
		grid.VisibleChanged += (_, __) => { if (grid.Visible) MatchUseColumnWidth(); };
		form.Shown += (_, __) => MatchUseColumnWidth();
		AttachSheetCheckboxes(grid, useColumn.Index);
		KeepOrganizationGroupHighlight(grid, useColumn.Index);
		grid.Columns["Current"].HeaderText = "Sheet preview";
		grid.Columns["Current"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
		grid.Columns["Current"].Width = 300;
		grid.Columns["Current"].MinimumWidth = 260;
		DataGridViewColumn dataGridViewColumn2 = grid.Columns[0];
		bool readOnly = (grid.Columns[2].ReadOnly = true);
		dataGridViewColumn2.ReadOnly = readOnly;
		grid.CellFormatting += (object sender, DataGridViewCellFormattingEventArgs args) =>
		{
			if (args.RowIndex >= 0 && args.ColumnIndex == grid.Columns["Current"].Index)
			{
				args.Value = Convert.ToString(grid.Rows[args.RowIndex].Cells["Current"].Value) + " — " + Convert.ToString(grid.Rows[args.RowIndex].Cells["Name"].Value);
			}
		};
		var copyGroupUndo = new Stack<GroupEditUndo>();
		AttachBatchSheetNames(grid, "Name", copyGroupUndo);
		foreach (var item2 in list)
		{
			int index = grid.Rows.Add(item2.Group, CurrentRevisionLabel(item2.Sheet, doc, noRevision), item2.Sheet.SheetNumber, item2.Sheet.SheetNumber, ((Element)item2.Sheet).Name, false);
			grid.Rows[index].Tag = item2.Sheet;
		}
		SelectFirstRowOnOpen(form, grid);
		grid.Columns["Use"].Visible = true;
		grid.Columns["Use"].DisplayIndex = 0;
		FlowLayoutPanel flowLayoutPanel = new FlowLayoutPanel
		{
			Dock = DockStyle.Bottom,
			AutoSize = true,
			Padding = new Padding(8)
		};
		Button button = DashboardEnhancements.CreateSharedStyleButton("Copy Sheets", primary: true);
		button.BackColor = Color.FromArgb(250, 230, 168);
		button.Width = 144;
		CheckBox withViews = new CheckBox
		{
			Text = "Duplicate placed views with detailing",
			Checked = true,
			AutoSize = true,
			Font = new Font("Segoe UI", 8.5f),
			ForeColor = Color.FromArgb(78, 85, 92)
		};
		Button button2 = DashboardEnhancements.CreateSharedStyleButton("Change browser group", primary: true);
		button2.BackColor = Color.FromArgb(250, 230, 168);
		button2.Width = 150;
		Label status = new Label
		{
			Name = "BIMlifyCopyStatus",
			AutoSize = true,
			Padding = new Padding(8, 6, 0, 0),
			Font = new Font("Segoe UI", 8f)
		};
		actions = new Button[2] { button, button2 };
		duplicateViews = withViews;
		copyStatus = status;
		flowLayoutPanel.Controls.Add(status);
		flowLayoutPanel.Visible = false;
		Action reload = () =>
		{
			//IL_002b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0031: Expected Obj, but got Unknown
			foreach (DataGridViewRow item3 in (IEnumerable)grid.Rows)
			{
				ViewSheet val = (ViewSheet)item3.Tag;
				item3.Cells[0].Value = groupPath(val);
				item3.Cells[1].Value = CurrentRevisionLabel(val, doc, noRevision);
				DataGridViewCell dataGridViewCell = item3.Cells[2];
				object value = (item3.Cells[3].Value = val.SheetNumber);
				dataGridViewCell.Value = value;
				item3.Cells[4].Value = ((Element)val).Name;
			}
		};
		Action result = () =>
		{
			//IL_030d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0313: Invalid comparison between Unknown and I4
			//IL_031d: Unknown result type (might be due to invalid IL or missing references)
			//IL_01bd: Unknown result type (might be due to invalid IL or missing references)
			//IL_01c4: Expected Obj, but got Unknown
			//IL_01c7: Unknown result type (might be due to invalid IL or missing references)
			//IL_02ea: Unknown result type (might be due to invalid IL or missing references)
			//IL_02f0: Invalid comparison between Unknown and I4
			if (!grid.EndEdit())
			{
				return;
			}
			try
			{
				List<DataGridViewRow> list2 = (from DataGridViewRow row in grid.Rows
					where row.Tag is PendingSheetCopy
					select row).ToList();
				Dictionary<DataGridViewRow, object> dictionary = list2.ToDictionary((DataGridViewRow row) => row, (DataGridViewRow row) => row.Tag);
				if (list2.Count > 0 || pendingRevisions.Count > 0)
				{
					List<string> list3 = list2.Select((DataGridViewRow row) => Convert.ToString(row.Cells[3].Value).Trim()).ToList();
					List<string> source = list2.Select((DataGridViewRow row) => Convert.ToString(row.Cells[4].Value).Trim()).ToList();
					if (list3.Any(string.IsNullOrWhiteSpace) || source.Any(string.IsNullOrWhiteSpace))
					{
						throw new InvalidOperationException("Enter a sheet number and sheet name for every staged copy before saving.");
					}
					if (list3.Distinct(StringComparer.OrdinalIgnoreCase).Count() != list3.Count || list3.Any((string b) =>
					{
						//IL_0019: Unknown result type (might be due to invalid IL or missing references)
						Document val2 = doc;
						ViewSheet val3 = ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))).Cast<ViewSheet>().FirstOrDefault((ViewSheet sheet) => string.Equals(sheet.SheetNumber, b, StringComparison.OrdinalIgnoreCase));
						return val2.GetElement(((val3 != null) ? ((Element)val3).Id : null) ?? ElementId.InvalidElementId) != null;
					}))
					{
						throw new InvalidOperationException("Each new sheet number must be unique in the project and among the staged copies.");
					}
					TransactionGroup val = new TransactionGroup(doc, "BIMlify save sheet edits and copies");
					try
					{
						val.Start();
						try
						{
							foreach (DataGridViewRow item4 in list2)
							{
								PendingSheetCopy draft = (PendingSheetCopy)item4.Tag;
								ViewSheet copy = null;
								string number = Convert.ToString(item4.Cells[3].Value).Trim();
								string name = Convert.ToString(item4.Cells[4].Value).Trim();
								Commit(doc, "BIMlify copy sheet", () =>
								{
									copy = CopySheet(doc, draft.Source, draft.WithViews);
									copy.SheetNumber = number;
									((Element)copy).Name = name;
								});
								item4.Tag = copy;
							}
							SaveSheetRows(doc, grid.Rows.Cast<DataGridViewRow>(), 3, 4);
							SaveSheetRevisions(doc, grid.Rows.Cast<DataGridViewRow>(), 1, revisionChoices, noRevision);
							SavePendingSheetRevisions(doc, pendingRevisions);
							if ((int)val.Assimilate() != 3)
							{
								throw new InvalidOperationException("Revit did not save the sheet changes.");
							}
						}
						catch
						{
							if ((int)val.GetStatus() == 1)
							{
								val.RollBack();
							}
							foreach (KeyValuePair<DataGridViewRow, object> item5 in dictionary)
							{
								item5.Key.Tag = item5.Value;
							}
							throw;
						}
					}
					finally
					{
						((IDisposable)val)?.Dispose();
					}
				}
				else
				{
					SaveSheetRows(doc, grid.Rows.Cast<DataGridViewRow>(), 3, 4);
					SaveSheetRevisions(doc, grid.Rows.Cast<DataGridViewRow>(), 1, revisionChoices, noRevision);
					SavePendingSheetRevisions(doc, pendingRevisions);
				}
				pendingRevisions.Clear();
				RefreshOrganizationRevisions(original, doc, noRevision);
				reload();
				status.ForeColor = Color.FromArgb(39, 125, 72);
				status.Text = ((list2.Count == 0) ? "Sheet edits saved." : (list2.Count + " sheet copy/copies and edits saved."));
			}
			catch (Exception ex)
			{
				DashboardEnhancements.ShowSettingsStyleMessage(form, "Smart Sheets", ex.Message);
			}
		};
		button2.Click += (object sender, EventArgs args) =>
		{
			SheetWorkspace.Run(grid, () =>
			{
				//IL_003b: Unknown result type (might be due to invalid IL or missing references)
				//IL_0041: Expected Obj, but got Unknown
				//IL_0418: Unknown result type (might be due to invalid IL or missing references)
				//IL_0422: Expected Obj, but got Unknown
				if (browser == null || grid.CurrentRow == null)
				{
					return;
				}
				try
				{
					ViewSheet val = (ViewSheet)grid.CurrentRow.Tag;
					HashSet<ElementId> folderIds = new HashSet<ElementId>(from folder in browser.GetFolderItems(((Element)val).Id)
						select folder.ElementId);
					List<Parameter> fields = ((IEnumerable)((Element)val).Parameters).Cast<Parameter>().Where((Parameter parameter) =>
					{
						//IL_001c: Unknown result type (might be due to invalid IL or missing references)
						//IL_0022: Invalid comparison between Unknown and I4
						return folderIds.Contains(parameter.Id) && !((APIObject)parameter).IsReadOnly && (int)parameter.StorageType == 3;
					}).ToList();
					if (fields.Count == 0)
					{
						throw new InvalidOperationException("This browser group has no writable text grouping parameter.");
					}
					using Form form2 = DashboardEnhancements.CreateSettingsStyleDialog();
					form2.Text = "Change Revit browser group";
					form2.Size = new Size(600, 430);
					form2.StartPosition = FormStartPosition.CenterParent;
					form2.Font = new Font("Segoe UI", 8.5f);
					Panel panel = new Panel
					{
						Dock = DockStyle.Fill,
						BackColor = Color.FromArgb(238, 241, 245)
					};
					ComboBox field = new ComboBox
					{
						Left = 26,
						Top = 30,
						Width = 430,
						DropDownStyle = ComboBoxStyle.DropDownList
					};
					TextBox value = new TextBox
					{
						Left = 26,
						Top = 68,
						Width = 430
					};
					Panel panel2 = new Panel
					{
						Dock = DockStyle.Bottom,
						Height = 64,
						BackColor = Color.FromArgb(216, 221, 227)
					};
					Panel panel3 = new Panel
					{
						Dock = DockStyle.Right,
						Width = 208
					};
					Button button3 = DashboardEnhancements.CreateSettingsStyleButton("Cancel", DialogResult.Cancel);
					Button button4 = DashboardEnhancements.CreateSettingsStyleButton("Apply", DialogResult.OK);
					button3.SetBounds(0, 16, 96, 30);
					button4.SetBounds(112, 16, 96, 30);
					panel3.Controls.Add(button3);
					panel3.Controls.Add(button4);
					panel2.Controls.Add(panel3);
					field.Items.AddRange(((IEnumerable<Parameter>)fields).Select((Func<Parameter, object>)((Parameter parameter) => parameter.Definition.Name)).ToArray());
					field.SelectedIndexChanged += (object s, EventArgs e) =>
					{
						value.Text = fields[field.SelectedIndex].AsString() ?? "";
					};
					field.SelectedIndex = 0;
					panel.Controls.Add(value);
					panel.Controls.Add(field);
					DashboardEnhancements.AddSettingsStyleMark(panel);
					form2.Controls.Add(panel);
					form2.Controls.Add(panel2);
					DashboardEnhancements.AddSettingsStyleTitleBar(form2);
					DashboardEnhancements.ApplySettingsStyleWindowCorners(form2);
					form2.AcceptButton = button4;
					form2.CancelButton = button3;
					if (form2.ShowDialog(form) == DialogResult.OK)
					{
						Parameter choice = fields[field.SelectedIndex];
						List<ViewSheet> targets = grid.SelectedRows.Cast<DataGridViewRow>().Select((Func<DataGridViewRow, ViewSheet>)((DataGridViewRow row) =>
						{
							//IL_0006: Unknown result type (might be due to invalid IL or missing references)
							//IL_000c: Expected Obj, but got Unknown
							return (ViewSheet)row.Tag;
						})).ToList();
						Commit(doc, "BIMlify change browser group", () =>
						{
							foreach (ViewSheet item6 in targets)
							{
								Parameter val2 = ((IEnumerable)((Element)item6).Parameters).Cast<Parameter>().FirstOrDefault((Parameter candidate) => candidate.Id == choice.Id);
								if (val2 == null || ((APIObject)val2).IsReadOnly || !val2.Set(value.Text))
								{
									throw new InvalidOperationException("Revit rejected the group change on " + item6.SheetNumber + ".");
								}
							}
						});
						foreach (DataGridViewRow item7 in (IEnumerable)grid.Rows)
						{
							item7.Cells[0].Value = groupPath((ViewSheet)item7.Tag);
						}
						grid.Sort(grid.Columns[0], ListSortDirection.Ascending);
						status.Text = targets.Count + " sheets regrouped";
					}
				}
				catch (Exception ex)
				{
					MessageBox.Show(form, ex.Message, "Change group");
				}
			});
		};
		button.Click += (object sender, EventArgs args) =>
		{
			SheetWorkspace.Run(grid, () =>
			{
				if (grid.EndEdit())
				{
					ViewSheet[] array = (from DataGridViewRow row in CheckedCopyRows(grid)
						orderby row.Index
						select row.Tag).OfType<ViewSheet>().ToArray();
					if (array.Length == 0)
					{
						status.Text = "Check the sheets to copy.";
					}
					else
					{
						bool withViews2 = withViews.Checked;
						grid.ClearSelection();
						ViewSheet[] array2 = array;
						foreach (ViewSheet val in array2)
						{
							string text = UniqueDraftSheetNumber(doc, grid, val);
							string text2 = UniqueDraftSheetName(doc, grid, val);
							int index2 = grid.Rows.Add(groupPath(val), CurrentRevisionLabel(val, doc, noRevision), val.SheetNumber + " — " + ((Element)val).Name, text, text2, false);
							grid.Rows[index2].Tag = new PendingSheetCopy
							{
								Source = val,
								WithViews = withViews2
							};
							grid.Rows[index2].Selected = true;
						}
						status.ForeColor = Color.FromArgb(39, 125, 72);
						status.Text = array.Length + " sheet copy draft(s). Save Changes creates them; Close or Home discards drafts.";
					}
				}
			});
		};
		page.Controls.Add(grid);
		page.Controls.Add(flowLayoutPanel);
		AddSheetSearch(page, grid);
		ConnectRevisionSelection(grid, original, revisionChoices, pendingRevisions, status, copyGroupUndo);
		return result;
	}

	private static void AddSheetSearch(TabPage page, DataGridView grid)
	{
		var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 48, Padding = new Padding(8, 7, 8, 8), WrapContents = false };
		var search = new TextBox { Width = 320, AccessibleName = "Search sheets by number or name" };
		StyleSheetSearch(search);
		bar.Controls.Add(new Label { Text = "Search sheets", AutoSize = true, Font = search.Font, ForeColor = Color.FromArgb(102, 109, 118), Margin = new Padding(0, 6, 8, 0) });
		bar.Controls.Add(search);
		search.TextChanged += (_, __) =>
		{
			if (!grid.EndEdit())
				return;

			string query = search.Text.Trim();
			bool Matches(DataGridViewRow row) =>
				query.Length == 0 || row.IsNewRow ||
				Enumerable.Range(2, 3).Any(index =>
					(Convert.ToString(row.Cells[index].Value) ?? "").IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0);

			if (grid.CurrentRow != null && !Matches(grid.CurrentRow))
				grid.CurrentCell = null;
			foreach (DataGridViewRow row in grid.Rows)
			{
				if (!row.IsNewRow)
					row.Visible = Matches(row);
			}
		};
		page.Controls.Add(bar);
		bar.SendToBack();
	}

	private static IEnumerable<DataGridViewRow> CheckedCopyRows(DataGridView grid)
	{
		return grid.Rows.Cast<DataGridViewRow>().Where(row => !row.IsNewRow && Convert.ToBoolean(row.Cells["Use"].Value));
	}

	private static void ConnectRevisionSelection(DataGridView grid, DataGridView organization,
		IReadOnlyDictionary<string, ElementId> choices, Dictionary<DataGridViewRow, HashSet<ElementId>> pending, Label status, Stack<GroupEditUndo> undoStack, bool attachUndo = true)
	{
		bool applying = false;
		string priorChoice = null;
		GroupEditUndo revisionSnapshot = null;
		KeyEventHandler undoRevisions = (_, args) =>
		{
			if (args.Handled || !args.Control || args.KeyCode != Keys.Z)
				return;
			if (grid.IsCurrentCellInEditMode) grid.EndEdit();
			if (undoStack.Count == 0) return;

			GroupEditUndo undo = undoStack.Pop();
			foreach (GroupEditUndoCell cell in undo.Cells)
			{
				if (cell.Row.DataGridView == grid && !cell.Row.IsNewRow)
					cell.Row.Cells[undo.Column].Value = cell.Value;
			}
			if (undo.PendingRevisions != null)
			{
				foreach (GroupEditUndoCell cell in undo.Cells) pending.Remove(cell.Row);
				foreach (var entry in undo.PendingRevisions)
					pending[entry.Key] = new HashSet<ElementId>(entry.Value);
			}
			status.Text = "Group update undone.";
			grid.Invalidate();
			args.Handled = true;
			args.SuppressKeyPress = true;
		};
		if (attachUndo) AttachGridUndoKey(grid, undoRevisions);
		grid.CellBeginEdit += (_, args) =>
		{
			if (args.RowIndex >= 0 && args.ColumnIndex == grid.Columns["CurrentRevision"].Index)
			{
				priorChoice = Convert.ToString(grid.Rows[args.RowIndex].Cells[args.ColumnIndex].Value);
				var currentRow = grid.Rows[args.RowIndex];
				var selectedRows = Convert.ToBoolean(currentRow.Cells["Use"].Value) ? CheckedCopyRows(grid).Where(row => row.Visible).ToArray() : new[] { currentRow };
				revisionSnapshot = new GroupEditUndo { Column = args.ColumnIndex, PendingRevisions = new Dictionary<DataGridViewRow, HashSet<ElementId>>() };
				foreach (var row in selectedRows)
				{
					revisionSnapshot.Cells.Add(new GroupEditUndoCell { Row = row, Value = row.Cells[args.ColumnIndex].Value, Use = row.Cells["Use"].Value });
					if (pending.TryGetValue(row, out var previous)) revisionSnapshot.PendingRevisions[row] = new HashSet<ElementId>(previous);
				}
			}
		};
		grid.CurrentCellDirtyStateChanged += (_, __) =>
		{
			if (applying || !grid.IsCurrentCellDirty || !(grid.CurrentCell is DataGridViewComboBoxCell cell) ||
				cell.OwningColumn.Name != "CurrentRevision")
				return;

			var rows = Convert.ToBoolean(cell.OwningRow.Cells["Use"].Value) ? CheckedCopyRows(grid).Where(row => row.Visible).ToArray() : Array.Empty<DataGridViewRow>();
			if (rows.Length == 0)
				rows = new[] { cell.OwningRow };
			if (rows.Length > 1)
			{
				if (revisionSnapshot != null) undoStack.Push(revisionSnapshot);
			}

			applying = true;
			try
			{
				if (!grid.CommitEdit(DataGridViewDataErrorContexts.Commit))
					return;
				string choice = Convert.ToString(cell.Value) ?? "";
				bool addRevision = choices.TryGetValue(choice, out var revision) && revision != ElementId.InvalidElementId;
				foreach (var row in rows)
				{
					row.Cells[cell.ColumnIndex].Value = cell.Value;
					if (addRevision)
						pending[row] = new HashSet<ElementId> { revision };
					else
						pending.Remove(row);
				}

				foreach (DataGridViewRow row in organization.Rows)
				{
					if (!(row.Tag is ViewSheet sheet))
						continue;
					var staged = pending.Where(entry => entry.Key.Tag is ViewSheet source && source.Id == sheet.Id)
						.SelectMany(entry => entry.Value).Distinct().ToArray();
					row.Cells[1].ToolTipText = staged.Length == 0 ? "" : "Pending revision: " +
						string.Join(", ", choices.Where(entry => staged.Contains(entry.Value)).Select(entry => entry.Key));
				}
				status.Text = addRevision ? "Revision staged for " + rows.Length + " sheet(s). Click Save Changes to apply." : "";
			}
			finally
			{
				applying = false;
			}
		};
	}

	private static void RefreshOrganizationRevisions(DataGridView organization, Document doc, string empty)
	{
		foreach (DataGridViewRow row in organization.Rows)
		{
			if (!(row.Tag is ViewSheet sheet))
				continue;
			row.Cells[1].Value = CurrentRevisionLabel(sheet, doc, empty);
			row.Cells[1].ToolTipText = "";
		}
	}

	private static void SavePendingSheetRevisions(Document doc, Dictionary<DataGridViewRow, HashSet<ElementId>> pending)
	{
		if (pending.Count == 0)
			return;

		Commit(doc, "BIMlify add sheet revisions", () =>
		{
			foreach (var entry in pending)
			{
				if (!(entry.Key.Tag is ViewSheet sheet))
					continue;
				var existing = new HashSet<ElementId>(sheet.GetAllRevisionIds());
				var additional = sheet.GetAdditionalRevisionIds().ToList();
				foreach (var id in entry.Value)
				{
					if (!(doc.GetElement(id) is Revision))
						throw new InvalidOperationException("A selected revision is no longer available.");
					if (existing.Add(id))
						additional.Add(id);
				}
				if (additional.Count != sheet.GetAdditionalRevisionIds().Count)
					sheet.SetAdditionalRevisionIds(additional);
			}
		});
	}

	private static void SetChecked(DataGridView grid, bool value)
	{
		foreach (DataGridViewRow item in (IEnumerable)grid.Rows)
		{
			if (item.Visible)
			{
				item.Cells[0].Value = value;
			}
		}
	}

	private static void SaveSheetRows(Document doc, IEnumerable<DataGridViewRow> rows, int numberColumn, int nameColumn)
	{
		var edits = (from item in rows.Where((DataGridViewRow row) => row.Tag is ViewSheet).Select((DataGridViewRow row) =>
			{
				//IL_0006: Unknown result type (might be due to invalid IL or missing references)
				//IL_0050: Expected Obj, but got Unknown
				return new
				{
					Sheet = (ViewSheet)row.Tag,
					Number = Convert.ToString(row.Cells[numberColumn].Value).Trim(),
					Name = Convert.ToString(row.Cells[nameColumn].Value).Trim()
				};
			})
			where item.Number != item.Sheet.SheetNumber || item.Name != ((Element)item.Sheet).Name
			select item).ToList();
		if (edits.Count == 0)
		{
			return;
		}
		if (edits.Any(item => item.Number.Length == 0 || item.Name.Length == 0))
		{
			throw new InvalidOperationException("Sheet number and name are required.");
		}
		Commit(doc, "BIMlify edit sheets", () =>
		{
			var list = edits.Where(item => item.Number != item.Sheet.SheetNumber).ToList();
			foreach (var item in list)
			{
				item.Sheet.SheetNumber = "BIMlify-" + Guid.NewGuid().ToString("N");
			}
			foreach (var item2 in list)
			{
				item2.Sheet.SheetNumber = item2.Number;
			}
			foreach (var item3 in edits.Where(item => item.Name != ((Element)item.Sheet).Name))
			{
				((Element)item3.Sheet).Name = item3.Name;
			}
		});
	}

	private static string RevisionLabel(Revision revision)
	{
		string text;
		try
		{
			text = revision.RevisionNumber;
		}
		catch
		{
			text = revision.SequenceNumber.ToString(CultureInfo.InvariantCulture);
		}
		string text2 = (revision.Description ?? "").Trim();
		return string.IsNullOrWhiteSpace(text2) ? text : (text + " — " + text2);
	}

	private static string CurrentRevisionLabel(ViewSheet sheet, Document doc, string empty)
	{
		Revision val = (from revision in sheet.GetAllRevisionIds().Select((ElementId id) =>
			{
				Element element = doc.GetElement(id);
				return (Revision)(object)((element is Revision) ? element : null);
			})
			where revision != null
			orderby revision.SequenceNumber
			select revision).LastOrDefault();
		return (val == null) ? empty : RevisionLabel(val);
	}

	private static void SaveSheetRevisions(Document doc, IEnumerable<DataGridViewRow> rows, int revisionColumn, IReadOnlyDictionary<string, ElementId> choices, string empty)
	{
		var changes = (from item in rows.Where((DataGridViewRow row) => row.Tag is ViewSheet).Select((DataGridViewRow row) =>
			{
				//IL_0006: Unknown result type (might be due to invalid IL or missing references)
				//IL_002b: Expected Obj, but got Unknown
				return new
				{
					Sheet = (ViewSheet)row.Tag,
					Choice = Convert.ToString(row.Cells[revisionColumn].Value)
				};
			})
			where !string.IsNullOrWhiteSpace(item.Choice) && item.Choice != empty && choices.TryGetValue(item.Choice, out var value) && value != ElementId.InvalidElementId && !item.Sheet.GetAllRevisionIds().Contains(value)
			select item).ToList();
		if (changes.Count == 0)
		{
			return;
		}
		Commit(doc, "BIMlify set sheet revisions", () =>
		{
			foreach (var item2 in changes)
			{
				ElementId item = choices[item2.Choice];
				List<ElementId> list = item2.Sheet.GetAdditionalRevisionIds().ToList();
				if (!list.Contains(item))
				{
					list.Add(item);
					item2.Sheet.SetAdditionalRevisionIds((ICollection<ElementId>)list);
				}
			}
		});
	}

	private static ViewSheet CopySheet(Document doc, ViewSheet source, bool withViews)
	{
		//IL_0059: Unknown result type (might be due to invalid IL or missing references)
		//IL_005b: Unknown result type (might be due to invalid IL or missing references)
		//IL_006e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0079: Unknown result type (might be due to invalid IL or missing references)
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0023: Unknown result type (might be due to invalid IL or missing references)
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_003e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0045: Expected Obj, but got Unknown
		//IL_00b6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Expected Obj, but got Unknown
		//IL_00ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d1: Expected Obj, but got Unknown
		//IL_019a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0100: Unknown result type (might be due to invalid IL or missing references)
		//IL_0104: Unknown result type (might be due to invalid IL or missing references)
		//IL_012d: Unknown result type (might be due to invalid IL or missing references)
		if (withViews)
		{
			SheetDuplicateOption[] array = new SheetDuplicateOption[2]
			{
				(SheetDuplicateOption)3,
				(SheetDuplicateOption)2
			};
			foreach (SheetDuplicateOption val in array)
			{
				if (source.CanBeDuplicated(val))
				{
					return (ViewSheet)doc.GetElement(source.Duplicate(val));
				}
			}
		}
		SheetDuplicateOption val2 = (SheetDuplicateOption)1;
		ViewSheet val3 = ((!source.CanBeDuplicated(val2)) ? CreateSheetShell(doc, source) : ((ViewSheet)doc.GetElement(source.Duplicate(val2))));
		if (!withViews)
		{
			return val3;
		}
		foreach (ElementId allViewport in source.GetAllViewports())
		{
			Viewport val4 = (Viewport)doc.GetElement(allViewport);
			View val5 = (View)doc.GetElement(val4.ViewId);
			ElementId val6 = ((Element)val5).Id;
			if (!Viewport.CanAddViewToSheet(doc, ((Element)val3).Id, val6))
			{
				ViewDuplicateOption val7 = (ViewDuplicateOption)(val5.CanViewBeDuplicated((ViewDuplicateOption)2) ? 2 : 0);
				if (!val5.CanViewBeDuplicated(val7))
				{
					throw new InvalidOperationException("View cannot be copied: " + ((Element)val5).Name);
				}
				val6 = val5.Duplicate(val7);
			}
			Viewport val8 = Viewport.Create(doc, ((Element)val3).Id, val6, val4.GetBoxCenter());
			if (((Element)val8).GetTypeId() != ((Element)val4).GetTypeId())
			{
				((Element)val8).ChangeTypeId(((Element)val4).GetTypeId());
			}
		}
		foreach (ScheduleSheetInstance item in ((IEnumerable)new FilteredElementCollector(doc, ((Element)source).Id).OfClass(typeof(ScheduleSheetInstance))).Cast<ScheduleSheetInstance>())
		{
			if (!item.IsTitleblockRevisionSchedule)
			{
				ScheduleSheetInstance.Create(doc, ((Element)val3).Id, item.ScheduleId, item.Point);
			}
		}
		return val3;
	}

	private static string UniqueDraftSheetNumber(Document doc, DataGridView grid, ViewSheet source)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		HashSet<string> hashSet = new HashSet<string>(from ViewSheet sheet in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
			select sheet.SheetNumber, StringComparer.OrdinalIgnoreCase);
		foreach (DataGridViewRow item in (IEnumerable)grid.Rows)
		{
			if (!item.IsNewRow)
			{
				hashSet.Add(Convert.ToString(item.Cells[3].Value));
			}
		}
		string text = source.SheetNumber + "-COPY";
		string text2 = text;
		int num = 2;
		while (hashSet.Contains(text2))
		{
			text2 = text + "-" + num++;
		}
		return text2;
	}

	private static string UniqueDraftSheetName(Document doc, DataGridView grid, ViewSheet source)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		HashSet<string> hashSet = new HashSet<string>(from ViewSheet sheet in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
			select ((Element)sheet).Name, StringComparer.OrdinalIgnoreCase);
		foreach (DataGridViewRow item in (IEnumerable)grid.Rows)
		{
			if (!item.IsNewRow)
			{
				hashSet.Add(Convert.ToString(item.Cells[4].Value));
			}
		}
		string text = ((Element)source).Name + " Copy";
		string text2 = text;
		int num = 2;
		while (hashSet.Contains(text2))
		{
			text2 = text + " " + num++;
		}
		return text2;
	}

	private static ViewSheet CreateSheetShell(Document doc, ViewSheet source)
	{
		//IL_0008: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c4: Expected Obj, but got Unknown
		//IL_00e1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e7: Invalid comparison between Unknown and I4
		Element val = ((IEnumerable<Element>)new FilteredElementCollector(doc, ((Element)source).Id).OfCategory((BuiltInCategory)(-2000280)).WhereElementIsNotElementType()).FirstOrDefault();
		ElementId val2 = ((val != null) ? val.GetTypeId() : null) ?? ElementId.InvalidElementId;
		ViewSheet val3 = ViewSheet.Create(doc, val2);
		((Element)val3).Name = ((Element)source).Name;
		BrowserOrganization currentBrowserOrganizationForSheets = BrowserOrganization.GetCurrentBrowserOrganizationForSheets(doc);
		if (currentBrowserOrganizationForSheets != null)
		{
			HashSet<ElementId> hashSet = new HashSet<ElementId>(from folder in currentBrowserOrganizationForSheets.GetFolderItems(((Element)source).Id)
				select folder.ElementId);
			foreach (Parameter parameter in ((Element)source).Parameters)
			{
				Parameter original = parameter;
				if (hashSet.Contains(original.Id) && (int)original.StorageType == 3)
				{
					Parameter val4 = ((IEnumerable)((Element)val3).Parameters).Cast<Parameter>().FirstOrDefault((Parameter parameter) => parameter.Id == original.Id);
					if (val4 != null && !((APIObject)val4).IsReadOnly)
					{
						val4.Set(original.AsString() ?? "");
					}
				}
			}
		}
		return val3;
	}

	private static void Commit(Document doc, string title, Action changes)
	{
		//IL_0003: Unknown result type (might be due to invalid IL or missing references)
		//IL_0009: Expected Obj, but got Unknown
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_001f: Invalid comparison between Unknown and I4
		Transaction val = new Transaction(doc, title);
		try
		{
			val.Start();
			changes();
			if ((int)val.Commit() != 3)
			{
				throw new InvalidOperationException("Revit did not commit the sheet changes.");
			}
		}
		finally
		{
			((IDisposable)val)?.Dispose();
		}
	}

	private static Button[] PopulateViewPlacement(TabPage page, DataGridView style, UIDocument ui)
	{
		Document doc = ui.Document;
		TableLayoutPanel tableLayoutPanel = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 2,
			RowCount = 2
		};
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		tableLayoutPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		tableLayoutPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
		page.Controls.Add(tableLayoutPanel);
		Font bodyFont = new Font(style.Font.FontFamily, 8f, FontStyle.Regular);
		Font headerFont = new Font(bodyFont, FontStyle.Bold);
		page.Disposed += (object sender, EventArgs args) =>
		{
			headerFont.Dispose();
			bodyFont.Dispose();
		};
		DataGridView viewGrid = PlacementGrid(style);
		viewGrid.Columns.Add("Type", "Type");
		viewGrid.Columns.Add("View", "View name");
		viewGrid.Columns[0].FillWeight = 45f;
		viewGrid.MultiSelect = false;
		DataGridView sheetGrid = PlacementGrid(style);
		sheetGrid.ReadOnly = false;
		sheetGrid.Columns.Add(new DataGridViewCheckBoxColumn
		{
			HeaderText = "Use",
			FillWeight = 20f
		});
		sheetGrid.Columns.Add("Number", "Sheet number");
		sheetGrid.Columns.Add("Name", "Sheet name");
		sheetGrid.Columns.Add("Status", "Placement");
		foreach (DataGridViewColumn item in sheetGrid.Columns.Cast<DataGridViewColumn>().Skip(1))
		{
			item.ReadOnly = true;
		}
		DataGridView[] array = new DataGridView[2] { viewGrid, sheetGrid };
		foreach (DataGridView dataGridView in array)
		{
			dataGridView.Font = bodyFont;
			dataGridView.DefaultCellStyle.Font = bodyFont;
			dataGridView.AlternatingRowsDefaultCellStyle.Font = bodyFont;
			dataGridView.ColumnHeadersDefaultCellStyle.Font = headerFont;
			dataGridView.ColumnHeadersDefaultCellStyle.Padding = new Padding(4, 2, 4, 2);
			dataGridView.ColumnHeadersDefaultCellStyle.WrapMode = DataGridViewTriState.False;
			dataGridView.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
			dataGridView.ColumnHeadersHeight = Math.Max(30, TextRenderer.MeasureText("Sheet number", headerFont).Height + 12);
			dataGridView.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
			dataGridView.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(55, 67, 79);
			dataGridView.ColumnHeadersDefaultCellStyle.SelectionBackColor = dataGridView.ColumnHeadersDefaultCellStyle.BackColor;
			dataGridView.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(55, 67, 79);
			dataGridView.DefaultCellStyle.Padding = new Padding(5, 2, 5, 2);
			dataGridView.AlternatingRowsDefaultCellStyle.Padding = new Padding(5, 2, 5, 2);
		}
		sheetGrid.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
		sheetGrid.Columns[0].Width = 42;
		AttachSheetCheckboxes(sheetGrid);
		TextBox viewSearch = new TextBox
		{
			AccessibleName = "Search views by name or type"
		};
		TextBox sheetSearch = new TextBox
		{
			AccessibleName = "Search sheets by number or name"
		};
		ComboBox references = new ComboBox
		{
			DropDownStyle = ComboBoxStyle.DropDownList,
			AccessibleName = "Placement reference"
		};
		CheckBox detailing = new CheckBox
		{
			Text = "Keep detailing when duplicating",
			Checked = true,
			AutoSize = true
		};
		ComboBox viewType = new ComboBox
		{
			Dock = DockStyle.Fill,
			DropDownStyle = ComboBoxStyle.DropDownList,
			Font = bodyFont,
			AccessibleName = "View type"
		};
		TableLayoutPanel tableLayoutPanel2 = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 2,
			RowCount = 1,
			Margin = Padding.Empty
		};
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 82f));
		tableLayoutPanel2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		tableLayoutPanel2.Controls.Add(new Label
		{
			Text = "View type",
			Font = bodyFont,
			Dock = DockStyle.Fill,
			TextAlign = ContentAlignment.MiddleLeft,
			ForeColor = style.ForeColor
		}, 0, 0);
		tableLayoutPanel2.Controls.Add(viewType, 1, 0);
		TableLayoutPanel tableLayoutPanel3 = (TableLayoutPanel)PlacementCard(style, "1. Choose view", "Search views by name", viewSearch, viewGrid, new Label
		{
			Text = "Placement reference",
			TextAlign = ContentAlignment.MiddleLeft
		}, references, detailing);
		detailing.Margin = new Padding(3, 11, 3, 3);
		Control[] array2 = tableLayoutPanel3.Controls.Cast<Control>().OrderByDescending(tableLayoutPanel3.GetRow).ToArray();
		foreach (Control control in array2)
		{
			if (tableLayoutPanel3.GetRow(control) >= 1)
			{
				tableLayoutPanel3.SetRow(control, tableLayoutPanel3.GetRow(control) + 2);
			}
		}
		tableLayoutPanel3.RowStyles.Insert(1, new RowStyle(SizeType.Absolute, 30f));
		tableLayoutPanel3.RowStyles.Insert(2, new RowStyle(SizeType.Absolute, 34f));
		tableLayoutPanel3.Controls.Add(new Label
		{
			Text = "Choose a view and check the target sheets.",
			Font = bodyFont,
			ForeColor = Color.Black,
			Dock = DockStyle.Fill,
			TextAlign = ContentAlignment.MiddleLeft
		}, 0, 1);
		tableLayoutPanel3.Controls.Add(tableLayoutPanel2, 0, 2);
		DashboardEnhancements.ApplyLightGoldDropdowns(tableLayoutPanel3);
		tableLayoutPanel.Controls.Add(tableLayoutPanel3, 0, 0);
		tableLayoutPanel.Controls.Add(PlacementCard(style, "2. Select target sheets", "Search sheets by number or name", sheetSearch, sheetGrid), 1, 0);
		TableLayoutPanel tableLayoutPanel4 = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			Margin = Padding.Empty
		};
		tableLayoutPanel4.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		Label status = new Label
		{
			Dock = DockStyle.Fill,
			TextAlign = ContentAlignment.MiddleLeft,
			AutoEllipsis = true,
			Font = bodyFont
		};
		Button button = DashboardEnhancements.CreateSettingsStyleButton("Select all", DialogResult.None);
		Button button2 = DashboardEnhancements.CreateSettingsStyleButton("Clear Selection", DialogResult.None);
		Button place = DashboardEnhancements.CreateSettingsStyleButton("Place on Selected Sheets", DialogResult.None);
		place.BackColor = Color.FromArgb(250, 230, 168);
		tableLayoutPanel4.Controls.Add(status, 0, 0);
		tableLayoutPanel.Controls.Add(tableLayoutPanel4, 0, 1);
		tableLayoutPanel.SetColumnSpan(tableLayoutPanel4, 2);
		bool loadingViews = false;
		viewSearch.TextChanged += (object sender, EventArgs args) =>
		{
			LoadViews();
		};
		viewType.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			if (!loadingViews)
			{
				LoadViews();
			}
		};
		sheetSearch.TextChanged += (object sender, EventArgs args) =>
		{
			FilterSheets();
		};
		viewGrid.SelectionChanged += (object sender, EventArgs args) =>
		{
			RefreshPreview();
		};
		button.Click += (object sender, EventArgs args) =>
		{
			SetPlacementChecks(value: true);
		};
		button2.Click += (object sender, EventArgs args) =>
		{
			SetPlacementChecks(value: false);
		};
		place.Click += (object sender, EventArgs args) =>
		{
			SheetWorkspace.Run(sheetGrid, () =>
			{
				//IL_00ff: Unknown result type (might be due to invalid IL or missing references)
				//IL_0106: Expected Obj, but got Unknown
				//IL_011e: Unknown result type (might be due to invalid IL or missing references)
				//IL_0125: Expected Obj, but got Unknown
				//IL_00af: Unknown result type (might be due to invalid IL or missing references)
				//IL_00b6: Expected Obj, but got Unknown
				//IL_0128: Unknown result type (might be due to invalid IL or missing references)
				//IL_016f: Unknown result type (might be due to invalid IL or missing references)
				//IL_0175: Invalid comparison between Unknown and I4
				//IL_0265: Unknown result type (might be due to invalid IL or missing references)
				//IL_026b: Invalid comparison between Unknown and I4
				//IL_025b: Unknown result type (might be due to invalid IL or missing references)
				//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
				//IL_00be: Invalid comparison between Unknown and I4
				//IL_02c4: Unknown result type (might be due to invalid IL or missing references)
				if (sheetGrid.EndEdit())
				{
					View val = SelectedView();
					if (val != null)
					{
						List<DataGridViewRow> list = (from DataGridViewRow row in sheetGrid.Rows
							where row.Visible && !row.Cells[0].ReadOnly && Convert.ToBoolean(row.Cells[0].Value)
							select row).ToList();
						if (list.Count != 0)
						{
							PlacementReference reference = (PlacementReference)references.SelectedItem;
							int num3 = 0;
							Dictionary<ElementId, string> dictionary = new Dictionary<ElementId, string>();
							TransactionGroup val2 = new TransactionGroup(doc, "BIMlify — Place views on sheets");
							try
							{
								if ((int)val2.Start() != 1)
								{
									status.Text = "Could not start placement.";
								}
								else
								{
									foreach (DataGridViewRow item2 in list)
									{
										ViewSheet val3 = (ViewSheet)item2.Tag;
										try
										{
											Transaction val4 = new Transaction(doc, "BIMlify — Place view on " + val3.SheetNumber);
											try
											{
												val4.Start();
												PlacementFailures placementFailures = new PlacementFailures();
												val4.SetFailureHandlingOptions(val4.GetFailureHandlingOptions().SetFailuresPreprocessor((IFailuresPreprocessor)(object)placementFailures).SetClearAfterRollback(true));
												ElementId val5 = PlaceViewOnSheet(doc, val3, val, reference, detailing.Checked);
												if ((int)val4.Commit() != 3)
												{
													throw new InvalidOperationException(placementFailures.Error ?? "Revit did not commit the placement.");
												}
												Element element = doc.GetElement(val5);
												Viewport val6 = (Viewport)(object)((element is Viewport) ? element : null);
												ElementId val7 = ((val6 != null) ? val6.SheetId : ((element != null) ? element.OwnerViewId : null));
												if (val7 != ((Element)val3).Id)
												{
													throw new InvalidOperationException("Revit did not retain the placement on this sheet.");
												}
											}
											finally
											{
												((IDisposable)val4)?.Dispose();
											}
											num3++;
											dictionary.Add(((Element)val3).Id, "Placed");
										}
										catch (Exception ex)
										{
											dictionary.Add(((Element)val3).Id, ex.Message);
										}
									}
									if (num3 == 0)
									{
										val2.RollBack();
									}
									else if ((int)val2.Assimilate() != 3)
									{
										status.Text = "Revit could not commit the placement batch.";
										return;
									}
									RefreshPreview();
									foreach (DataGridViewRow item3 in (IEnumerable)sheetGrid.Rows)
									{
										if (dictionary.TryGetValue(((Element)(ViewSheet)item3.Tag).Id, out var value))
										{
											item3.Cells[3].Value = value;
											item3.Cells[3].ToolTipText = value;
											if (value == "Placed")
											{
												item3.Cells[0].Value = false;
												item3.Cells[0].ReadOnly = true;
											}
										}
									}
									int num4 = list.Count - num3;
									Label label = status;
									string text = ((num4 == 0) ? (num3 + " placed. Double-click a sheet marked Placed to open it in Revit.") : ((list.Count == 1) ? dictionary.Values.Single() : (num3 + " placed. " + num4 + " failed. Hover over a sheet status for details.")));
									label.Text = text;
									status.ForeColor = ((num3 == list.Count) ? Color.FromArgb(36, 112, 65) : style.ForeColor);
								}
								return;
							}
							finally
							{
								((IDisposable)val2)?.Dispose();
							}
						}
						status.Text = "Check one or more available sheets.";
					}
				}
			});
		};
		sheetGrid.CellDoubleClick += (object sender, DataGridViewCellEventArgs args) =>
		{
			int rowIndex = args.RowIndex;
			SheetWorkspace.Run(sheetGrid, () =>
			{
				//IL_008b: Unknown result type (might be due to invalid IL or missing references)
				//IL_0095: Expected Obj, but got Unknown
				if (rowIndex >= 0 && args.ColumnIndex >= 1)
				{
					DataGridViewRow dataGridViewRow = sheetGrid.Rows[rowIndex];
					string text = Convert.ToString(dataGridViewRow.Cells[3].Value);
					if (!(text != "Placed") || !(text != "Already placed"))
					{
						try
						{
							ui.RequestViewChange((View)(ViewSheet)dataGridViewRow.Tag);
						}
						catch (Exception ex)
						{
							status.Text = ex.Message;
						}
					}
				}
			});
		};
		page.Enter += (object sender, EventArgs args) =>
		{
			LoadViews();
		};
		LoadViews();
		return new Button[3] { button, button2, place };
		void FilterSheets()
		{
			sheetGrid.CurrentCell = null;
			foreach (DataGridViewRow item4 in (IEnumerable)sheetGrid.Rows)
			{
				item4.Visible = PlacementSearch(sheetSearch.Text, Convert.ToString(item4.Cells[1].Value), Convert.ToString(item4.Cells[2].Value));
			}
		}
		void LoadViews()
		{
			//IL_0033: Unknown result type (might be due to invalid IL or missing references)
			//IL_01d0: Unknown result type (might be due to invalid IL or missing references)
			View val = SelectedView();
			ElementId val2 = ((val != null) ? ((Element)val).Id : null);
			loadingViews = true;
			try
			{
				viewGrid.Rows.Clear();
				List<View> list = ((IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(View))).Cast<View>().Where((View v) =>
				{
					int result;
					if (!v.IsTemplate && !(v is ViewSheet))
					{
						ViewSchedule val3 = (ViewSchedule)(object)((v is ViewSchedule) ? v : null);
						result = (((val3 == null) ? (v is PanelScheduleView || v.CanBePrinted) : (!val3.IsTitleblockRevisionSchedule && !val3.IsInternalKeynoteSchedule)) ? 1 : 0);
					}
					else
					{
						result = 0;
					}
					return (byte)result != 0;
				}).OrderBy((View v) =>
				{
					//IL_0001: Unknown result type (might be due to invalid IL or missing references)
					return v.ViewType;
				})
					.ThenBy((View v) => ((Element)v).Name)
					.ToList();
				string text = (viewType.SelectedItem as string) ?? "All types";
				string[] array3 = new string[1] { "All types" }.Concat(list.Select((View view) =>
				{
					//IL_0001: Unknown result type (might be due to invalid IL or missing references)
					return PlacementViewTypeLabel(view.ViewType);
				}).Distinct().OrderBy((string type) => type, StringComparer.CurrentCultureIgnoreCase)).ToArray();
				if (!viewType.Items.Cast<string>().SequenceEqual(array3))
				{
					viewType.Items.Clear();
					ComboBox.ObjectCollection items = viewType.Items;
					object[] items2 = array3;
					items.AddRange(items2);
					viewType.SelectedIndex = Math.Max(0, Array.IndexOf(array3, text));
					text = (string)viewType.SelectedItem;
				}
				foreach (View item5 in list)
				{
					string text2 = PlacementViewTypeLabel(item5.ViewType);
					if ((!(text != "All types") || !(text != text2)) && PlacementSearch(viewSearch.Text, ((Element)item5).Name))
					{
						DataGridViewRow dataGridViewRow = viewGrid.Rows[viewGrid.Rows.Add(text2, ((Element)item5).Name)];
						dataGridViewRow.Tag = item5;
						if (((Element)item5).Id == val2)
						{
							viewGrid.CurrentCell = dataGridViewRow.Cells[0];
						}
					}
				}
			}
			finally
			{
				loadingViews = false;
			}
			RefreshPreview();
		}
		void RefreshPreview()
		{
			//IL_013b: Unknown result type (might be due to invalid IL or missing references)
			//IL_025f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0266: Invalid comparison between Unknown and I4
			if (!loadingViews)
			{
				View val = SelectedView();
				string text = references.SelectedItem?.ToString();
				references.Items.Clear();
				references.Items.Add(new PlacementReference
				{
					Label = "Find free space on each sheet"
				});
				HashSet<ElementId> hashSet = (from DataGridViewRow r in sheetGrid.Rows
					where Convert.ToBoolean(r.Cells[0].Value)
					select r).Select((DataGridViewRow r) =>
				{
					//IL_0006: Unknown result type (might be due to invalid IL or missing references)
					return ((Element)(ViewSheet)r.Tag).Id;
				}).ToHashSet();
				sheetGrid.Rows.Clear();
				ILookup<ElementId, Element> lookup = PlacementInstances(doc, val).ToLookup((Element instance) =>
				{
					Viewport val3 = (Viewport)(object)((instance is Viewport) ? instance : null);
					return (val3 != null) ? val3.SheetId : instance.OwnerViewId;
				});
				bool flag = val is ViewSchedule || val is PanelScheduleView;
				bool flag2 = val != null && (val.CanViewBeDuplicated((ViewDuplicateOption)2) || val.CanViewBeDuplicated((ViewDuplicateOption)0));
				foreach (ViewSheet item6 in from ViewSheet s in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ViewSheet))
					where !s.IsPlaceholder
					orderby s.SheetNumber
					select s)
				{
					foreach (Element item7 in lookup[((Element)item6).Id])
					{
						PlacementReference placementReference = ReferencePlacement(item7);
						placementReference.Label = item6.SheetNumber + ((placementReference.Segment >= 0) ? (" · segment " + (placementReference.Segment + 1)) : "");
						references.Items.Add(placementReference);
					}
					string text2;
					if (val == null)
					{
						text2 = "Choose a view";
					}
					else if (lookup.Contains(((Element)item6).Id))
					{
						text2 = "Already placed";
					}
					else if (flag || ((int)val.ViewType == 11 && Viewport.CanAddViewToSheet(doc, ((Element)item6).Id, ((Element)val).Id)))
					{
						text2 = "Use original view";
					}
					else if (flag2)
					{
						text2 = "Place or duplicate";
					}
					else
					{
						text2 = (Viewport.CanAddViewToSheet(doc, ((Element)item6).Id, ((Element)val).Id) ? "Use original view" : "Unavailable");
					}
					bool flag3 = text2 == "Use original view" || text2 == "Place or duplicate";
					DataGridViewRow dataGridViewRow = sheetGrid.Rows[sheetGrid.Rows.Add(flag3 && hashSet.Contains(((Element)item6).Id), item6.SheetNumber, ((Element)item6).Name, text2)];
					dataGridViewRow.Tag = item6;
					dataGridViewRow.Cells[0].ReadOnly = !flag3;
				}
				FilterSheets();
				int val2 = references.FindStringExact(text ?? "");
				references.SelectedIndex = Math.Max(0, val2);
				place.Enabled = val != null;
			}
		}
		View SelectedView()
		{
			object obj = viewGrid.CurrentRow?.Tag;
			return (View)((obj is View) ? obj : null);
		}
		void SetPlacementChecks(bool value)
		{
			foreach (DataGridViewRow item8 in (IEnumerable)sheetGrid.Rows)
			{
				if (item8.Visible && !item8.Cells[0].ReadOnly)
				{
					item8.Cells[0].Value = value;
				}
			}
		}
	}

	private static void AttachSheetCheckboxes(DataGridView grid, int checkColumnIndex = 0)
	{
		DataGridViewRow anchor = null;
		DataGridViewRow[] previous = Array.Empty<DataGridViewRow>();
		DataGridViewRow[] pending = Array.Empty<DataGridViewRow>();
		grid.MultiSelect = true;
		grid.SelectionChanged += (object sender, EventArgs args) =>
		{
			DataGridViewRow[] array = Selected();
			if (array.Length > 1)
			{
				previous = array;
			}
		};
		grid.MouseDown += (object sender, MouseEventArgs args) =>
		{
			DataGridView.HitTestInfo hitTestInfo = grid.HitTest(args.X, args.Y);
			if (args.Button != MouseButtons.Left || hitTestInfo.ColumnIndex != checkColumnIndex || hitTestInfo.RowIndex < 0)
			{
				previous = (pending = Array.Empty<DataGridViewRow>());
			}
			else
			{
				DataGridViewRow dataGridViewRow = grid.Rows[hitTestInfo.RowIndex];
				DataGridViewRow[] array = Selected();
				pending = ((array.Length > 1 && array.Contains(dataGridViewRow)) ? array : (previous.Contains(dataGridViewRow) ? previous : new DataGridViewRow[1] { dataGridViewRow }));
			}
		};
		grid.CellBeginEdit += (object sender, DataGridViewCellCancelEventArgs args) =>
		{
			if (args.ColumnIndex == checkColumnIndex)
			{
				args.Cancel = true;
			}
		};
		grid.CellMouseClick += (object sender, DataGridViewCellMouseEventArgs args) =>
		{
			if (args.Button == MouseButtons.Left && args.ColumnIndex == checkColumnIndex && args.RowIndex >= 0)
			{
				DataGridViewRow dataGridViewRow = grid.Rows[args.RowIndex];
				DataGridViewRow[] array = (pending.Contains(dataGridViewRow) ? pending : new DataGridViewRow[1] { dataGridViewRow });
				if ((Control.ModifierKeys & Keys.Shift) != 0 && anchor?.DataGridView == grid)
				{
					array = (from index in Enumerable.Range(Math.Min(anchor.Index, dataGridViewRow.Index), Math.Abs(anchor.Index - dataGridViewRow.Index) + 1)
						select grid.Rows[index]).ToArray();
				}
				Toggle(dataGridViewRow, array);
				foreach (DataGridViewRow item in array.Where(Eligible))
				{
					item.Selected = true;
				}
				anchor = dataGridViewRow;
				pending = Array.Empty<DataGridViewRow>();
			}
		};
		grid.KeyDown += (object sender, KeyEventArgs args) =>
		{
			if (args.KeyCode == Keys.Space)
			{
				DataGridViewCell currentCell = grid.CurrentCell;
				if (currentCell != null && currentCell.ColumnIndex == checkColumnIndex)
				{
					DataGridViewRow[] array = Selected();
					DataGridViewRow currentRow = grid.CurrentRow;
					Toggle(currentRow, array.Contains(currentRow) ? array : new DataGridViewRow[1] { currentRow });
					bool handled = (args.SuppressKeyPress = true);
					args.Handled = handled;
				}
			}
		};
		grid.CellPainting += (object sender, DataGridViewCellPaintingEventArgs args) =>
		{
			if (args.RowIndex >= 0 && args.ColumnIndex == checkColumnIndex)
			{
				args.Paint(args.CellBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border | DataGridViewPaintParts.Focus | DataGridViewPaintParts.SelectionBackground);
				bool flag = Convert.ToBoolean(grid.Rows[args.RowIndex].Cells[checkColumnIndex].Value);
				int num = Math.Max(13, (int)Math.Round(args.Graphics.DpiX * 15f / 96f));
				Rectangle rect = new Rectangle(args.CellBounds.Left + (args.CellBounds.Width - num) / 2, args.CellBounds.Top + (args.CellBounds.Height - num) / 2, num, num);
				using (SolidBrush brush = new SolidBrush(flag ? Color.FromArgb(217, 169, 51) : Color.White))
				{
					using Pen pen = new Pen(Color.FromArgb(118, 126, 134));
					args.Graphics.FillRectangle(brush, rect);
					args.Graphics.DrawRectangle(pen, rect);
				}
				if (flag)
				{
					using Pen pen2 = new Pen(Color.Black, Math.Max(1.5f, (float)num / 8f));
					args.Graphics.DrawLines(pen2, new Point[3]
					{
						new Point(rect.Left + num / 4, rect.Top + num / 2),
						new Point(rect.Left + num * 7 / 16, rect.Top + num * 3 / 4),
						new Point(rect.Left + num * 4 / 5, rect.Top + num / 4)
					});
				}
				args.Handled = true;
			}
		};
		bool Eligible(DataGridViewRow row)
		{
			return row.DataGridView == grid && row.Visible && !row.IsNewRow && !row.Cells[checkColumnIndex].ReadOnly;
		}
		DataGridViewRow[] Selected()
		{
			return grid.SelectedRows.Cast<DataGridViewRow>().ToArray();
		}
		void Toggle(DataGridViewRow source, IEnumerable<DataGridViewRow> targets)
		{
			if (!Eligible(source))
			{
				return;
			}
			bool flag = !Convert.ToBoolean(source.Cells[checkColumnIndex].Value);
			foreach (DataGridViewRow item2 in targets.Where(Eligible))
			{
				item2.Cells[checkColumnIndex].Value = flag;
			}
		}
	}

	private static bool PlacementSearch(string query, params string[] fields)
	{
		return fields.Any((string field) => field.IndexOf(query.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0);
	}

	private static string PlacementViewTypeLabel(ViewType type)
	{
		string text = ((object)type/*cast due to constrained. prefix*/).ToString();
		switch (text)
		{
		case "ThreeD":
			return ReviewGridPerformance.FormatViewTypeName("ThreeD");
		case "CeilingPlan":
			return "Reflected Ceiling Plan";
		case "EngineeringPlan":
			return "Structural Plan";
		case "AreaPlan":
			return "Area Plan";
		case "PanelSchedule":
			return "Panel Schedule";
		default:
			if (text == "DraftingView")
			{
				return "Drafting View";
			}
			return Regex.Replace(text, "(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ");
		}
	}

	private static DataGridView PlacementGrid(DataGridView style)
	{
		return new DataGridView
		{
			Dock = DockStyle.Fill,
			Font = style.Font,
			BackgroundColor = Color.White,
			BorderStyle = style.BorderStyle,
			GridColor = style.GridColor,
			DefaultCellStyle = style.DefaultCellStyle.Clone(),
			AlternatingRowsDefaultCellStyle = style.AlternatingRowsDefaultCellStyle.Clone(),
			ColumnHeadersDefaultCellStyle = style.ColumnHeadersDefaultCellStyle.Clone(),
			EnableHeadersVisualStyles = false,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			RowHeadersVisible = false,
			ReadOnly = true,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			RowTemplate = new DataGridViewRow
			{
				Height = style.RowTemplate.Height
			}
		};
	}

	private static void StyleSheetSearch(TextBox search)
	{
		search.Font = new Font("Segoe UI", 8f);
		SearchGlyph.Attach(search);
	}

	private static Control PlacementCard(DataGridView style, string heading, string prompt, TextBox search, DataGridView grid, params Control[] options)
	{
		TableLayoutPanel card = new TableLayoutPanel
		{
			Dock = DockStyle.Fill,
			ColumnCount = 1,
			Padding = new Padding(12, 10, 12, 10),
			Margin = new Padding(5),
			BackColor = Color.White,
			CellBorderStyle = TableLayoutPanelCellBorderStyle.None
		};
		card.Paint += (object sender, PaintEventArgs args) =>
		{
			int num2 = card.ClientSize.Width - 1;
			int num3 = card.ClientSize.Height - 1;
			if (num2 < 12 || num3 < 12)
			{
				return;
			}
			using GraphicsPath graphicsPath = new GraphicsPath();
			using Pen pen = new Pen(Color.FromArgb(210, 215, 220));
			graphicsPath.AddArc(0, 0, 12, 12, 180f, 90f);
			graphicsPath.AddArc(num2 - 12, 0, 12, 12, 270f, 90f);
			graphicsPath.AddArc(num2 - 12, num3 - 12, 12, 12, 0f, 90f);
			graphicsPath.AddArc(0, num3 - 12, 12, 12, 90f, 90f);
			graphicsPath.CloseFigure();
			args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			args.Graphics.DrawPath(pen, graphicsPath);
		};
		card.Resize += (object sender, EventArgs args) =>
		{
			card.Invalidate();
		};
		card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
		card.RowStyles.Add(new RowStyle(SizeType.Absolute, 26f));
		card.RowStyles.Add(new RowStyle(SizeType.Absolute, 22f));
		card.RowStyles.Add(new RowStyle(SizeType.Absolute, 32f));
		card.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
		Label control = new Label
		{
			Text = heading,
			Font = (grid.ColumnHeadersDefaultCellStyle.Font ?? grid.Font),
			ForeColor = style.ForeColor,
			TextAlign = ContentAlignment.MiddleLeft,
			Dock = DockStyle.Fill
		};
		card.Controls.Add(control, 0, 0);
		card.Controls.Add(new Label
		{
			Text = prompt,
			Font = grid.Font,
			ForeColor = style.ForeColor,
			Dock = DockStyle.Fill,
			TextAlign = ContentAlignment.MiddleLeft
		}, 0, 1);
		StyleSheetSearch(search);
		search.Anchor = AnchorStyles.Left | AnchorStyles.Right;
		card.Controls.Add(search, 0, 2);
		card.Controls.Add(grid, 0, 3);
		for (int num = 0; num < options.Length; num++)
		{
			Control control2 = options[num];
			control2.Font = grid.Font;
			control2.Margin = new Padding(3, 5, 3, 3);
			control2.ForeColor = style.ForeColor;
			control2.Dock = DockStyle.Fill;
			card.RowStyles.Add(new RowStyle(SizeType.AutoSize));
			card.Controls.Add(control2, 0, 4 + num);
		}
		return card;
	}

	private static IEnumerable<Element> PlacementInstances(Document doc, View source)
	{
		//IL_0039: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a9: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		if (source == null)
		{
			return Enumerable.Empty<Element>();
		}
		if (source is PanelScheduleView)
		{
			return (IEnumerable<Element>)(from PanelScheduleSheetInstance instance in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(PanelScheduleSheetInstance))
				where instance.ScheduleId == ((Element)source).Id
				select instance);
		}
		if (source is ViewSchedule)
		{
			return (IEnumerable<Element>)(from ScheduleSheetInstance instance in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(ScheduleSheetInstance))
				where instance.ScheduleId == ((Element)source).Id || IsPlacementCopy((Element)(object)instance, source)
				select instance);
		}
		return (IEnumerable<Element>)(from Viewport instance in (IEnumerable)new FilteredElementCollector(doc).OfClass(typeof(Viewport))
			where instance.ViewId == ((Element)source).Id || IsPlacementCopy((Element)(object)instance, source)
			select instance);
	}

	private static bool IsPlacementCopy(Element instance, View source)
	{
		Schema val = Schema.Lookup(PlacementSchemaId);
		if (val == null)
		{
			return false;
		}
		Entity entity = instance.GetEntity(val);
		return entity.IsValid() && entity.Get<string>("SourceView") == ((Element)source).UniqueId;
	}

	private static PlacementReference ReferencePlacement(Element instance)
	{
		//IL_005c: Unknown result type (might be due to invalid IL or missing references)
		Viewport val = (Viewport)(object)((instance is Viewport) ? instance : null);
		if (val != null)
		{
			return new PlacementReference
			{
				Point = val.GetBoxCenter()
			};
		}
		ScheduleSheetInstance val2 = (ScheduleSheetInstance)(object)((instance is ScheduleSheetInstance) ? instance : null);
		if (val2 != null)
		{
			return new PlacementReference
			{
				Point = val2.Point,
				Segment = val2.SegmentIndex
			};
		}
		return new PlacementReference
		{
			Point = ((PanelScheduleSheetInstance)instance).Origin
		};
	}

	private static ElementId PlaceViewOnSheet(Document doc, ViewSheet sheet, View source, PlacementReference reference, bool detailing)
	{
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Expected Obj, but got Unknown
		//IL_0078: Unknown result type (might be due to invalid IL or missing references)
		//IL_0296: Unknown result type (might be due to invalid IL or missing references)
		//IL_029d: Expected Obj, but got Unknown
		//IL_025f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0266: Expected Obj, but got Unknown
		//IL_01b9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d8: Unknown result type (might be due to invalid IL or missing references)
		BoundingBoxUV outline = ((View)sheet).Outline;
		XYZ val = new XYZ((outline.Min.U + outline.Max.U) / 2.0, (outline.Min.V + outline.Max.V) / 2.0, 0.0);
		XYZ val2 = reference.Point ?? val;
		List<BoundingBoxXYZ> occupied = (from element in (IEnumerable<Element>)new FilteredElementCollector(doc).OwnedByView(((Element)sheet).Id).WhereElementIsNotElementType()
			where element is Viewport || element is ScheduleSheetInstance || element is PanelScheduleSheetInstance
			select element.get_BoundingBox((View)(object)sheet) into box
			where box != null
			select box).ToList();
		Element val4;
		if (source is PanelScheduleView)
		{
			PanelScheduleSheetInstance val3 = PanelScheduleSheetInstance.Create(doc, ((Element)source).Id, (View)(object)sheet);
			val3.Origin = val2;
			val4 = (Element)(object)val3;
		}
		else if (source is ViewSchedule)
		{
			val4 = (Element)(object)((reference.Segment < 0) ? ScheduleSheetInstance.Create(doc, ((Element)sheet).Id, ((Element)source).Id, val2) : ScheduleSheetInstance.Create(doc, ((Element)sheet).Id, ((Element)source).Id, val2, reference.Segment));
		}
		else
		{
			ElementId val5 = ((Element)source).Id;
			if (!Viewport.CanAddViewToSheet(doc, ((Element)sheet).Id, val5))
			{
				ViewDuplicateOption val6 = (ViewDuplicateOption)((detailing && source.CanViewBeDuplicated((ViewDuplicateOption)2)) ? 2 : 0);
				if (!source.CanViewBeDuplicated(val6))
				{
					throw new InvalidOperationException("Revit cannot place or duplicate this view for this sheet.");
				}
				val5 = source.Duplicate(val6);
				if (!Viewport.CanAddViewToSheet(doc, ((Element)sheet).Id, val5))
				{
					throw new InvalidOperationException("Revit cannot place this copy on the target sheet.");
				}
			}
			val4 = (Element)(object)Viewport.Create(doc, ((Element)sheet).Id, val5, val2);
		}
		doc.Regenerate();
		FitPlacement(doc, sheet, val4, val2, reference.Point != null, occupied);
		Schema val7 = Schema.Lookup(PlacementSchemaId);
		if (val7 == null)
		{
			SchemaBuilder val8 = new SchemaBuilder(PlacementSchemaId);
			val8.SetSchemaName("BIMlifyViewPlacement");
			val8.AddSimpleField("SourceView", typeof(string));
			val7 = val8.Finish();
		}
		Entity val9 = new Entity(val7);
		val9.Set<string>("SourceView", ((Element)source).UniqueId);
		val4.SetEntity(val9);
		return val4.Id;
	}

	private static void FitPlacement(Document doc, ViewSheet sheet, Element placed, XYZ origin, bool exact, List<BoundingBoxXYZ> occupied)
	{
		//IL_01eb: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f2: Expected Obj, but got Unknown
		//IL_0251: Unknown result type (might be due to invalid IL or missing references)
		BoundingBoxXYZ bounds = placed.get_BoundingBox((View)(object)sheet);
		BoundingBoxUV outline = ((View)sheet).Outline;
		if (bounds == null || outline.Max.U <= outline.Min.U || outline.Max.V <= outline.Min.V || Fits(XYZ.Zero))
		{
			return;
		}
		if (!exact)
		{
			IOrderedEnumerable<double> orderedEnumerable = from x in occupied.Select((BoundingBoxXYZ box) => box.Max.X + 0.02).Prepend(outline.Min.U + 0.02).Distinct()
				orderby x
				select x;
			IOrderedEnumerable<double> orderedEnumerable2 = from y in occupied.Select((BoundingBoxXYZ box) => box.Min.Y - 0.02).Prepend(outline.Max.V - 0.02).Distinct()
				orderby y descending
				select y;
			foreach (double item in orderedEnumerable2)
			{
				foreach (double item2 in orderedEnumerable)
				{
					XYZ val = new XYZ(item2 - bounds.Min.X, item - bounds.Max.Y, 0.0);
					if (!Fits(val))
					{
						continue;
					}
					Viewport val2 = (Viewport)(object)((placed is Viewport) ? placed : null);
					if (val2 != null)
					{
						val2.SetBoxCenter(origin + val);
						return;
					}
					ScheduleSheetInstance val3 = (ScheduleSheetInstance)(object)((placed is ScheduleSheetInstance) ? placed : null);
					if (val3 != null)
					{
						val3.Point = origin + val;
					}
					else
					{
						((PanelScheduleSheetInstance)placed).Origin = origin + val;
					}
					return;
				}
			}
		}
		throw new InvalidOperationException(exact ? "Reference position is outside the sheet or overlaps another placement." : "No free area found for this view on the target sheet.");
		bool Fits(XYZ delta)
		{
			double left = bounds.Min.X + delta.X;
			double right = bounds.Max.X + delta.X;
			double bottom = bounds.Min.Y + delta.Y;
			double top = bounds.Max.Y + delta.Y;
			return left >= outline.Min.U - 0.001 && right <= outline.Max.U + 0.001 && bottom >= outline.Min.V - 0.001 && top <= outline.Max.V + 0.001 && !occupied.Any((BoundingBoxXYZ box) => left < box.Max.X - 0.001 && right > box.Min.X + 0.001 && bottom < box.Max.Y - 0.001 && top > box.Min.Y + 0.001);
		}
	}
}
