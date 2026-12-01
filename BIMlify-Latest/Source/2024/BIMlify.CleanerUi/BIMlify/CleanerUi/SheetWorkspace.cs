using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.UI;
using BIMlify.PlanRangeUi;

namespace BIMlify.CleanerUi;

public sealed class SheetWorkspace : IExternalEventHandler
{
	private static readonly ConditionalWeakTable<Form, SheetWorkspace> Sessions = new ConditionalWeakTable<Form, SheetWorkspace>();

	private readonly Form _form;

	private readonly UIDocument _document;

	private readonly ExternalEvent _event;

	private Action _pending;

	private Form _dashboard;

	private EventHandler _keepDashboardHidden;

	private SheetWorkspace(Form form, UIDocument document)
	{
		_form = form;
		_document = document;
		_event = ExternalEvent.Create((IExternalEventHandler)(object)this);
		form.Disposed += (object sender, EventArgs args) =>
		{
			_pending = null;
			RestoreDashboard();
			_event.Dispose();
		};
	}

	internal static void Attach(Form form, UIDocument document)
	{
		Sessions.Add(form, new SheetWorkspace(form, document));
	}

	internal static void Run(Control control, Action action)
	{
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0061: Invalid comparison between Unknown and I4
		Form form = control.FindForm();
		if (form == null || !Sessions.TryGetValue(form, out var value))
		{
			return;
		}
		if (value._pending != null)
		{
			DashboardEnhancements.ShowSettingsStyleMessage(form, "Smart Sheets", "A sheet action is already queued.");
			return;
		}
		value._pending = action;
		try
		{
			ExternalEventRequest val = value._event.Raise();
			if ((int)val == 0 || (int)val == 1)
			{
				return;
			}
			throw new InvalidOperationException("Revit is busy. Try the sheet action again.");
		}
		catch (Exception ex)
		{
			value._pending = null;
			DashboardEnhancements.ShowSettingsStyleMessage(form, "Smart Sheets", ex.Message);
		}
	}

	public string GetName()
	{
		return "BIMlify Smart Sheets";
	}

	public void Execute(UIApplication app)
	{
		Action pending = _pending;
		_pending = null;
		if (pending == null || _form.IsDisposed)
		{
			return;
		}
		try
		{
			if (!_document.Document.IsValidObject || app.ActiveUIDocument == null || !((object)app.ActiveUIDocument.Document).Equals((object)_document.Document))
			{
				throw new InvalidOperationException("Activate the project where Smart Sheets was opened.");
			}
			pending();
		}
		catch (Exception ex)
		{
			DashboardEnhancements.ShowSettingsStyleMessage(_form, "Smart Sheets", ex.Message);
		}
	}

	public static DialogResult Show(Form form)
	{
		if (!Sessions.TryGetValue(form, out var value))
		{
			return PlanRangeInteraction.ShowOwnedDialog(form);
		}
		value.HideDashboard();
		try
		{
			PlanRangeInteraction.ShowOwnedModelessDialog(form, value._document.Application.MainWindowHandle);
		}
		catch
		{
			value.RestoreDashboard();
			throw;
		}
		return DialogResult.None;
	}

	private void HideDashboard()
	{
		Form dashboardWindow = DashboardEnhancements.DashboardWindow;
		if (dashboardWindow == null || dashboardWindow.IsDisposed || dashboardWindow == _form)
		{
			return;
		}
		_dashboard = dashboardWindow;
		_keepDashboardHidden = (object sender, EventArgs args) =>
		{
			if (_dashboard != null && !_dashboard.IsDisposed && _dashboard.Visible && !_form.IsDisposed)
			{
				_dashboard.Hide();
			}
		};
		_dashboard.VisibleChanged += _keepDashboardHidden;
		if (_dashboard.Visible)
		{
			_dashboard.Hide();
		}
	}

	private void RestoreDashboard()
	{
		if (_dashboard != null && !_dashboard.IsDisposed)
		{
			if (_keepDashboardHidden != null)
			{
				_dashboard.VisibleChanged -= _keepDashboardHidden;
			}
			if (_dashboard.WindowState == FormWindowState.Minimized)
			{
				_dashboard.WindowState = FormWindowState.Normal;
			}
			if (!_dashboard.Visible)
			{
				_dashboard.Show();
			}
			_dashboard.Activate();
			_dashboard = null;
			_keepDashboardHidden = null;
		}
	}

	public static void DisposeAfterDialog(IDisposable value)
	{
		if (value is Control control)
		{
			Form form = control.FindForm();
			if (form != null && form.Visible && Sessions.TryGetValue(form, out var _))
			{
				return;
			}
		}
		value.Dispose();
	}
}
