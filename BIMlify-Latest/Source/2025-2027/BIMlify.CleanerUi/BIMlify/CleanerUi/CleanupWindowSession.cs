using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.ApplicationServices;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using BIMlify.PlanRangeUi;

namespace BIMlify.CleanerUi;

public sealed class CleanupWindowSession : IExternalEventHandler
{
	private static readonly ConditionalWeakTable<Control, object> Retained = new ConditionalWeakTable<Control, object>();

	private static readonly object RetentionMarker = new object();

	private readonly Form form;

	private readonly Document document;

	private readonly IntPtr revitWindowHandle;

	private readonly ExternalEvent externalEvent;

	private readonly UIApplication uiApplication;

	private bool releaseRequested;

	private bool released;

	private Action pending;

	internal const string ReviewDeletion = "BIMlify — Review and Clean deletion";

	internal const string SmartCleanerDeletion = "BIMlify — Smart Cleaner deletion";

	private readonly string deletionTransaction;

	internal event Action<ICollection<ElementId>> DeletionUndone;

	internal CleanupWindowSession(Form form, UIDocument ui, string deletionTransaction)
	{
		this.form = form;
		this.deletionTransaction = deletionTransaction;
		uiApplication = ui.Application;
		ToolUndoShortcut.RegisterCleanupForm(form);
		document = ui.Document;
		revitWindowHandle = ui.Application.MainWindowHandle;
		externalEvent = ExternalEvent.Create((IExternalEventHandler)(object)this);
		ToolUndoShortcut.Initialize();
		ToolUndoShortcut.Watch(ui.Application);
		Autodesk.Revit.ApplicationServices.Application application = ui.Application.Application;
		application.DocumentChanged += OnDocumentChanged;
		uiApplication.Idling += OnRevitIdling;
		ReviewUndoFilter filter = new ReviewUndoFilter(form, RequestUndo);
		System.Windows.Forms.Application.AddMessageFilter(filter);
		form.FormClosing += (object sender, FormClosingEventArgs args) =>
		{
			if (pending != null)
			{
				args.Cancel = true;
			}
		};
		form.Disposed += (object sender, EventArgs args) =>
		{
			releaseRequested = true;
			System.Windows.Forms.Application.RemoveMessageFilter(filter);
		};
	}

	private void OnRevitIdling(object sender, IdlingEventArgs args)
	{
		if (releaseRequested && !released)
		{
			released = true;
			uiApplication.Idling -= OnRevitIdling;
			uiApplication.Application.DocumentChanged -= OnDocumentChanged;
			externalEvent.Dispose();
		}
	}

	private void OnDocumentChanged(object sender, DocumentChangedEventArgs args)
	{
		//IL_000f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Invalid comparison between Unknown and I4
		if ((int)args.Operation != 3 || !((object)document).Equals((object)args.GetDocument()) || form.IsDisposed || !form.IsHandleCreated)
		{
			return;
		}
		List<ElementId> added = new List<ElementId>(args.GetAddedElementIds());
		if (added.Count <= 0)
		{
			return;
		}
		form.BeginInvoke((Action)(() =>
		{
			if (!form.IsDisposed)
			{
				DeletionUndone?.Invoke(added);
			}
		}));
	}

	private bool RequestUndo()
	{
		if (pending != null || !ToolUndoShortcut.CanRequestCleanup(document, deletionTransaction))
		{
			return false;
		}
		foreach (Control item in DashboardEnhancements.Descendants(form))
		{
			if (item is TextBoxBase { Focused: not false, ReadOnly: false, CanUndo: not false })
			{
				return false;
			}
			if (item is DataGridView { ContainsFocus: not false, IsCurrentCellInEditMode: not false })
			{
				return false;
			}
		}
		return ToolUndoShortcut.Request();
	}

	internal void Show()
	{
		RetainTree(form);
		try
		{
			ToolOwnerVisibility.Attach(form, new Form[1] { DashboardEnhancements.DashboardWindow }, restoreHidden: true);
			PlanRangeInteraction.ShowOwnedModelessDialog(form, revitWindowHandle);
			RetainTree(form);
		}
		catch
		{
			form.Dispose();
			throw;
		}
	}

	private static void RetainTree(Control control)
	{
		Retained.GetValue(control, (Control key) => RetentionMarker);
		foreach (Control control2 in control.Controls)
		{
			RetainTree(control2);
		}
	}

	public static void DisposeUnlessModeless(IDisposable item)
	{
		if (!(item is Control key) || !Retained.TryGetValue(key, out var _))
		{
			item.Dispose();
		}
	}

	internal void Run(Action action)
	{
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0024: Invalid comparison between Unknown and I4
		if (pending != null)
		{
			return;
		}
		pending = action;
		try
		{
			if ((int)externalEvent.Raise() == 0)
			{
				return;
			}
			throw new InvalidOperationException("Revit is busy. Try again when the current command finishes.");
		}
		catch (Exception ex)
		{
			pending = null;
			OperationNotice.Show(form, form.Text, ex.Message);
		}
	}

	internal void ShowResult(string summary)
	{
		form.BeginInvoke((Action)(() =>
		{
			if (!form.IsDisposed && form.Visible)
			{
				OperationNotice.Show(form, "Cleanup results", summary);
			}
		}));
	}

	public void Execute(UIApplication application)
	{
		Action action = pending;
		pending = null;
		if (action == null || form.IsDisposed)
		{
			return;
		}
		try
		{
			if (document.IsValidObject)
			{
				Document val = document;
				UIDocument activeUIDocument = application.ActiveUIDocument;
				if (((object)val).Equals((object)((activeUIDocument != null) ? activeUIDocument.Document : null)))
				{
					action();
					return;
				}
			}
			throw new InvalidOperationException("Return to the project that was scanned.");
		}
		catch (Exception ex)
		{
			OperationNotice.Show(form, form.Text, ex.Message);
		}
	}

	public string GetName()
	{
		return "BIMlify cleanup action";
	}
}
