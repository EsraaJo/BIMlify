using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;

namespace BIMlify.CleanerUi;

internal sealed class ToolUndoShortcut : IExternalEventHandler
{
	private sealed class LocalUndoBinding
	{
		internal Func<bool> Undo;

		internal Action Clear;
	}

	private sealed class GridEditState
	{
		internal int Row = -1;

		internal int Column = -1;

		internal object Before;
	}

	private static readonly ToolUndoShortcut Handler = new ToolUndoShortcut();

	private static readonly ConditionalWeakTable<Form, object> Forms = new ConditionalWeakTable<Form, object>();

	private static readonly ConditionalWeakTable<Form, LocalUndoBinding> LocalUndo = new ConditionalWeakTable<Form, LocalUndoBinding>();

	private static readonly ConditionalWeakTable<Form, Stack<Action>> CellUndo = new ConditionalWeakTable<Form, Stack<Action>>();

	private static readonly ConditionalWeakTable<DataGridView, GridEditState> GridEdits = new ConditionalWeakTable<DataGridView, GridEditState>();

	private static readonly ConditionalWeakTable<DataGridView, object> ObservedGrids = new ConditionalWeakTable<DataGridView, object>();

	private static readonly ConditionalWeakTable<Control, object> ObservedControls = new ConditionalWeakTable<Control, object>();

	private static readonly List<WeakReference<Form>> OpenForms = new List<WeakReference<Form>>();

	private static ExternalEvent externalEvent;

	private static bool watching;

	private Document lastProject;

	private string lastCleanup;

	private static readonly ConditionalWeakTable<Form, object> CleanupForms = new ConditionalWeakTable<Form, object>();

	private bool lastWasBimlify;

	private bool requested;

	private long revision;

	private long requestedRevision;

	internal static void Initialize()
	{
		if (externalEvent == null)
		{
			externalEvent = ExternalEvent.Create((IExternalEventHandler)(object)Handler);
		}
	}

	internal static void Watch(UIApplication app)
	{
		if (app != null && !watching)
		{
			app.Application.DocumentChanged += Handler.DocumentChanged;
			watching = true;
		}
	}

	private void DocumentChanged(object sender, DocumentChangedEventArgs args)
	{
		//IL_0037: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Invalid comparison between Unknown and I4
		//IL_0065: Unknown result type (might be due to invalid IL or missing references)
		//IL_006b: Invalid comparison between Unknown and I4
		revision++;
		IList<string> transactionNames = args.GetTransactionNames();
		Document changedDocument = args.GetDocument();
		lastProject = changedDocument;
		lastCleanup = (((int)args.Operation == 0 && transactionNames.Count == 1) ? transactionNames.Single() : null);
		lastWasBimlify = (int)args.Operation == 0;
		if ((int)args.Operation != 3)
		{
			return;
		}
		lock (OpenForms)
		{
			for (int num = OpenForms.Count - 1; num >= 0; num--)
			{
				if (!OpenForms[num].TryGetTarget(out var form) || form.IsDisposed)
				{
					OpenForms.RemoveAt(num);
				}
				else if (form.IsHandleCreated)
				{
					try
					{
						form.BeginInvoke((Action)(() =>
						{
							RemoveUndoneSheetRows(form, changedDocument);
						}));
					}
					catch (InvalidOperationException)
					{
					}
				}
			}
		}
	}

	internal static void RecordCleanupDeletion(Document document, string transaction)
	{
		Handler.revision++;
		Handler.lastProject = document;
		Handler.lastWasBimlify = true;
		Handler.lastCleanup = transaction;
	}

	internal static void RegisterCleanupForm(Form form)
	{
		CleanupForms.GetValue(form, (Form key) => new object());
	}

	internal static void RegisterLocalUndo(Form form, Func<bool> undo, Action clear)
	{
		if (form != null && undo != null && !LocalUndo.TryGetValue(form, out var _))
		{
			LocalUndo.Add(form, new LocalUndoBinding
			{
				Undo = undo,
				Clear = clear
			});
		}
	}

	internal static void ClearLocalUndo(Form form)
	{
		if (form != null && LocalUndo.TryGetValue(form, out var value))
		{
			value.Clear?.Invoke();
		}
		if (form != null && CellUndo.TryGetValue(form, out var value2))
		{
			value2.Clear();
		}
	}

	internal static void Attach(Form form)
	{
		if (form == null || Forms.TryGetValue(form, out var _))
		{
			return;
		}
		Forms.Add(form, new object());
		CellUndo.GetValue(form, (Form key) => new Stack<Action>());
		lock (OpenForms)
		{
			OpenForms.Add(new WeakReference<Form>(form));
		}
		ObserveControls(form, form);
		form.ControlAdded += (object sender, ControlEventArgs args) =>
		{
			ObserveControls(args.Control, form);
		};
		form.KeyPreview = true;
		long openedAt = Handler.revision;
		form.Shown += (object sender, EventArgs args) =>
		{
			openedAt = Handler.revision;
		};
		form.KeyDown += (object sender, KeyEventArgs args) =>
		{
			if (!CleanupForms.TryGetValue(form, out var _) && !args.Handled && args.KeyData == (Keys.Z | Keys.Control) && !DashboardEnhancements.Descendants(form).OfType<TextBoxBase>().Any((TextBoxBase box) => box.Focused && !box.ReadOnly) && !DashboardEnhancements.Descendants(form).OfType<DataGridView>().Any((DataGridView grid) => grid.ContainsFocus && grid.IsCurrentCellInEditMode))
			{
				if (LocalUndo.TryGetValue(form, out var value3) && value3.Undo())
				{
					args.Handled = true;
					args.SuppressKeyPress = true;
				}
				else
				{
					if (CellUndo.TryGetValue(form, out var value4) && value4.Count > 0)
					{
						try
						{
							value4.Pop()();
							args.Handled = true;
							args.SuppressKeyPress = true;
							return;
						}
						catch (Exception)
						{
							return;
						}
					}
					if (externalEvent != null && (form.Text.IndexOf("Smart Openings", StringComparison.OrdinalIgnoreCase) < 0 || !DashboardEnhancements.Descendants(form).OfType<DataGridView>().Any((DataGridView grid) => grid.ContainsFocus)))
					{
						if (form.Modal)
						{
							if (Handler.lastWasBimlify && Handler.revision != openedAt)
							{
								Form owner = form.Owner;
								if ((owner == null || !owner.Modal) && form.Text.IndexOf("Review & Clean", StringComparison.OrdinalIgnoreCase) < 0 && form.Text.IndexOf("CAD Review", StringComparison.OrdinalIgnoreCase) < 0)
								{
									Form dashboard = DashboardEnhancements.DashboardWindow;
									if (dashboard != null && !dashboard.IsDisposed && dashboard.IsHandleCreated)
									{
										long expected = Handler.revision;
										FormClosedEventHandler afterClose = null;
										afterClose = (object obj, FormClosedEventArgs closed) =>
										{
											form.FormClosed -= afterClose;
											if (!dashboard.IsDisposed && dashboard.IsHandleCreated)
											{
												dashboard.BeginInvoke((Action)(() =>
												{
													Request(expected);
												}));
											}
										};
										form.FormClosed += afterClose;
										args.Handled = true;
										args.SuppressKeyPress = true;
										try
										{
											form.DialogResult = DialogResult.Cancel;
											form.Close();
										}
										catch (InvalidOperationException)
										{
											form.FormClosed -= afterClose;
										}
									}
								}
							}
						}
						else if (Request())
						{
							args.Handled = true;
							args.SuppressKeyPress = true;
						}
					}
				}
			}
		};
	}

	private static void ObserveControls(Control root, Form form)
	{
		if (root == null || form == null || ObservedControls.TryGetValue(root, out var _))
		{
			return;
		}
		ObservedControls.Add(root, new object());
		if (root is DataGridView grid)
		{
			ObserveGrid(grid, form);
		}
		root.ControlAdded += (object sender, ControlEventArgs args) =>
		{
			ObserveControls(args.Control, form);
		};
		foreach (Control control in root.Controls)
		{
			ObserveControls(control, form);
		}
		if (root is Button button && button.Text.Trim().Equals("Save Changes", StringComparison.OrdinalIgnoreCase))
		{
			button.Click += (object sender, EventArgs args) =>
			{
				ClearLocalUndo(form);
			};
		}
	}

	private static void ObserveGrid(DataGridView grid, Form form)
	{
		if (ObservedGrids.TryGetValue(grid, out var _))
		{
			return;
		}
		ObservedGrids.Add(grid, new object());
		GridEditState state = GridEdits.GetValue(grid, (DataGridView key) => new GridEditState());
		grid.CellBeginEdit += (object sender, DataGridViewCellCancelEventArgs args) =>
		{
			state.Row = args.RowIndex;
			state.Column = args.ColumnIndex;
			state.Before = ((args.RowIndex >= 0 && args.RowIndex < grid.Rows.Count && args.ColumnIndex >= 0 && args.ColumnIndex < grid.Columns.Count) ? grid.Rows[args.RowIndex].Cells[args.ColumnIndex].Value : null);
		};
		grid.CellEndEdit += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (state.Row == args.RowIndex && state.Column == args.ColumnIndex)
			{
				int rowIndex = state.Row;
				int columnIndex = state.Column;
				object before = state.Before;
				state.Row = (state.Column = -1);
				state.Before = null;
				if (rowIndex >= 0 && rowIndex < grid.Rows.Count && columnIndex >= 0 && columnIndex < grid.Columns.Count)
				{
					object value2 = grid.Rows[rowIndex].Cells[columnIndex].Value;
					if (!object.Equals(before, value2))
					{
						CellUndo.GetValue(form, (Form key) => new Stack<Action>()).Push(() =>
						{
							if (!grid.IsDisposed && rowIndex < grid.Rows.Count && columnIndex < grid.Columns.Count)
							{
								grid.Rows[rowIndex].Cells[columnIndex].Value = before;
								grid.InvalidateCell(columnIndex, rowIndex);
							}
						});
					}
				}
			}
		};
	}

	private static void RemoveUndoneSheetRows(Form form, Document document)
	{
		if (form.IsDisposed || document == null || !document.IsValidObject)
		{
			return;
		}
		foreach (DataGridView item in DashboardEnhancements.Descendants(form).OfType<DataGridView>())
		{
			for (int num = item.Rows.Count - 1; num >= 0; num--)
			{
				DataGridViewRow dataGridViewRow = item.Rows[num];
				if (!dataGridViewRow.IsNewRow)
				{
					object tag = dataGridViewRow.Tag;
					Element val = (Element)((tag is Element) ? tag : null);
					if (val != null)
					{
						try
						{
							if (!val.IsValidObject && ((object)val.Document).Equals((object)document))
							{
								item.Rows.RemoveAt(num);
							}
						}
						catch (InvalidObjectException)
						{
							item.Rows.RemoveAt(num);
						}
					}
				}
			}
		}
	}

	internal static bool CanRequestCleanup(Document document, string transaction)
	{
		return string.Equals(Handler.lastCleanup, transaction, StringComparison.Ordinal) && Handler.lastWasBimlify && Handler.lastProject != null && Handler.lastProject.IsValidObject && ((object)Handler.lastProject).Equals((object)document);
	}

	internal static bool Request()
	{
		return Request(Handler.revision);
	}

	private static bool Request(long expectedRevision)
	{
		//IL_0051: Unknown result type (might be due to invalid IL or missing references)
		//IL_0056: Unknown result type (might be due to invalid IL or missing references)
		//IL_0057: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005c: Invalid comparison between Unknown and I4
		if (externalEvent == null || Handler.revision != expectedRevision)
		{
			return false;
		}
		if (Handler.requested)
		{
			return true;
		}
		Handler.requestedRevision = expectedRevision;
		Handler.requested = true;
		try
		{
			ExternalEventRequest val = externalEvent.Raise();
			if ((int)val != 0 && (int)val != 1)
			{
				Handler.requested = false;
			}
		}
		catch (InvalidOperationException)
		{
			Handler.requested = false;
		}
		return Handler.requested;
	}

	public string GetName()
	{
		return "BIMlify Undo shortcut";
	}

	public void Execute(UIApplication application)
	{
		requested = false;
		UIDocument activeUIDocument = application.ActiveUIDocument;
		Document val = ((activeUIDocument != null) ? activeUIDocument.Document : null);
		if (val == null || requestedRevision != revision || !lastWasBimlify || lastProject == null || !lastProject.IsValidObject || !((object)lastProject).Equals((object)val))
		{
			DashboardEnhancements.SetToolUndoStatus("There is no recent model change to undo in this project.");
			return;
		}
		RevitCommandId val2 = RevitCommandId.LookupPostableCommandId((PostableCommand)33032);
		if (val2 == null || !application.CanPostCommand(val2))
		{
			DashboardEnhancements.SetToolUndoStatus("Revit Undo is currently unavailable.");
		}
		else
		{
			application.PostCommand(val2);
		}
	}
}
