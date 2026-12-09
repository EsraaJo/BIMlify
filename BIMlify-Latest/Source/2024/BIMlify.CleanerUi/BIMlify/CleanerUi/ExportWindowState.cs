using System;
using System.Runtime.CompilerServices;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal static class ExportWindowState
{
	private sealed class State
	{
		internal bool Busy;

		internal bool WasTopMost;
	}

	private static readonly ConditionalWeakTable<Form, State> States = new ConditionalWeakTable<Form, State>();

	internal static void Begin(Form form)
	{
		if (form == null || form.IsDisposed)
		{
			return;
		}
		if (form.WindowState != FormWindowState.Normal)
		{
			form.WindowState = FormWindowState.Normal;
		}
		State value = States.GetValue(form, (Form window) =>
		{
			State result = new State();
			window.FormClosing += (object sender, FormClosingEventArgs args) =>
			{
				if (result.Busy)
				{
					args.Cancel = true;
				}
			};
			return result;
		});
		if (value.Busy)
		{
			throw new InvalidOperationException("An export is already running in this window.");
		}
		value.WasTopMost = form.TopMost;
		value.Busy = true;
		form.TopMost = true;
		if (!form.Visible)
		{
			form.Show();
		}
		form.BringToFront();
		form.Update();
	}

	internal static void Finish(Form form)
	{
		if (form != null && !form.IsDisposed && States.TryGetValue(form, out var value))
		{
			value.Busy = false;
			form.TopMost = value.WasTopMost;
			if (!form.Visible)
			{
				form.Show();
			}
			form.BringToFront();
			form.Activate();
		}
	}
}
