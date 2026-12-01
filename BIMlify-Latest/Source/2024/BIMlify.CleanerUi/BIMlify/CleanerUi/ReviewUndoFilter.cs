using System;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal sealed class ReviewUndoFilter : IMessageFilter
{
	private readonly Form form;

	private readonly Func<bool> undo;

	internal ReviewUndoFilter(Form form, Func<bool> undo)
	{
		this.form = form;
		this.undo = undo;
	}

	public bool PreFilterMessage(ref Message message)
	{
		if (message.Msg != 256 || message.WParam.ToInt32() != 90 || Control.ModifierKeys != Keys.Control || form.IsDisposed || !form.ContainsFocus)
		{
			return false;
		}
		return undo();
	}
}
