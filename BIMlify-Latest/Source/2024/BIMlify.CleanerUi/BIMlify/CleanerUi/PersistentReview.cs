using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Events;
using Autodesk.Revit.UI;
using BIMlify.PlanRangeUi;
using BIMlify.ProgressOverlay;
using BIMlify.ReviewRunGate;

namespace BIMlify.CleanerUi;

public static class PersistentReview
{
	private sealed class CandidateCache
	{
		internal IList Review;

		internal IList Cad;

		internal long Revision;
	}

	[ThreadStatic]
	private static UIDocument current;

	[ThreadStatic]
	private static bool cad;

	[ThreadStatic]
	private static string group;

	[ThreadStatic]
	private static CancellationToken scanCancellation;

	private static readonly ConditionalWeakTable<Document, CandidateCache> CandidateCaches = new ConditionalWeakTable<Document, CandidateCache>();

	private static bool cacheInvalidationAttached;

	private static long documentRevision;

	private static Type Actions => (from a in AppDomain.CurrentDomain.GetAssemblies()
		select a.GetType("BIMlify.BimActions", throwOnError: false)).First((Type t) => t != null);

	public static void CheckScanCancellation()
	{
		scanCancellation.ThrowIfCancellationRequested();
	}

	private static IList Scan(string message, IntPtr owner, bool refresh = false)
	{
		return RunCancellableScan(message, owner, () => ReadCandidates(refresh));
	}

	private static T RunCancellableScan<T>(string message, IntPtr owner, Func<T> scan)
	{
		CancellationTokenSource cancellation = new CancellationTokenSource();
		try
		{
			scanCancellation = cancellation.Token;
			Indicator.StartCancellableScan(message, owner, () =>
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
				T result = scan();
				CheckScanCancellation();
				return result;
			}
			catch (TargetInvocationException ex) when (ex.InnerException is OperationCanceledException)
			{
				throw new OperationCanceledException();
			}
			finally
			{
				scanCancellation = default;
				Indicator.Stop();
			}
		}
		finally
		{
			if (cancellation != null)
			{
				((IDisposable)cancellation).Dispose();
			}
		}
	}

	public static bool ScanSmartCleaner(Action scan)
	{
		try
		{
			Form[] array = (from Form window in System.Windows.Forms.Application.OpenForms
				where window.Visible && window.Text.IndexOf("Smart Cleaner", StringComparison.OrdinalIgnoreCase) >= 0
				select window).ToArray();
			foreach (Form form in array)
			{
				try
				{
					form.Close();
				}
				catch
				{
				}
			}
			return RunCancellableScan("Scanning unused items and model warnings…", DashboardEnhancements.DashboardWindow?.Handle ?? IntPtr.Zero, () =>
			{
				scan();
				return true;
			});
		}
		catch (OperationCanceledException)
		{
			DashboardEnhancements.SetExecutionResult(1);
			return false;
		}
	}

	private static object Field(object item, string name)
	{
		return item?.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item);
	}

	private static IList ReadCandidates(bool refresh)
	{
		Document document = current.Document;
		if (!cacheInvalidationAttached)
		{
			current.Application.Application.DocumentChanged += (object sender, DocumentChangedEventArgs args) =>
			{
				documentRevision++;
			};
			cacheInvalidationAttached = true;
		}
		CandidateCache value = CandidateCaches.GetValue(document, (Document key) => new CandidateCache());
		if (value.Revision != documentRevision)
		{
			value.Review = (value.Cad = null);
			value.Revision = documentRevision;
		}
		IList list;
		if (refresh)
		{
			list = null;
		}
		else
		{
			list = (cad ? value.Cad : value.Review);
		}
		if (list == null)
		{
			list = (IList)Actions.GetMethod(cad ? "BuildCadCandidates" : "BuildCleanupCandidates", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[1] { document });
			CheckScanCancellation();
			if (cad)
			{
				value.Cad = list;
			}
			else
			{
				value.Review = list;
			}
		}
		IList list2 = (IList)Activator.CreateInstance(list.GetType());
		foreach (object item in list)
		{
			if (string.IsNullOrEmpty(group) || Convert.ToString(Field(item, "Group")) == group)
			{
				list2.Add(item);
			}
		}
		return list2;
	}

	public static void Open(UIDocument ui, bool cadOnly, string onlyGroup)
	{
		if (ui == null || (!cadOnly && string.IsNullOrEmpty(onlyGroup) && !Entry.Confirm()))
		{
			return;
		}
		current = ui;
		cad = cadOnly;
		group = onlyGroup;
		try
		{
			IList list = Scan("Scanning review candidates…", DashboardEnhancements.DashboardWindow?.Handle ?? IntPtr.Zero);
			Actions.GetMethod("ShowCandidateGrid", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[2]
			{
				list,
				cadOnly ? "CAD Review" : "Review and Clean"
			});
		}
		catch (OperationCanceledException)
		{
			DashboardEnhancements.SetExecutionResult(1);
		}
		catch (TargetInvocationException ex2)
		{
			ui.Application.Application.WriteJournalComment("BIMlify Review & Clean: " + (ex2.InnerException ?? ex2), false);
			OperationNotice.Show(null, "Review and Clean", ex2.InnerException?.Message ?? ex2.Message);
		}
		finally
		{
			current = null;
		}
	}

	public static DialogResult ShowDialog(Form form)
	{
		if (current == null)
		{
			return PlanRangeInteraction.ShowOwnedDialog(form);
		}
		Document document = current.Document;
		DataGridView[] grids = DashboardEnhancements.Descendants(form).OfType<DataGridView>().ToArray();
		Button delete = DashboardEnhancements.Descendants(form).OfType<Button>().FirstOrDefault((Button b) => b.Text.Trim() == "Delete");
		if (delete == null)
		{
			return PlanRangeInteraction.ShowOwnedDialog(form);
		}
		delete.DialogResult = DialogResult.None;
		ReviewGridPerformance.ClearClick(delete);
		Label status = DashboardEnhancements.Descendants(form).OfType<Label>().FirstOrDefault((Label label) => label.Text.StartsWith("Candidates:"));
		if (status != null)
		{
			status.Name = "BIMlifyCleanupFooterStatus";
		}
		bool working = false;
		CleanupWindowSession session = new CleanupWindowSession(form, current, "BIMlify — Review and Clean deletion");
		UIDocument reviewUi = current;
		bool reviewCad = cad;
		string reviewGroup = group;
		foreach (Button item in from button3 in DashboardEnhancements.Descendants(form).OfType<Button>()
			where button3.Text.StartsWith("Locate", StringComparison.OrdinalIgnoreCase)
			select button3)
		{
			EventHandler original = ReviewGridPerformance.ReadClick(item);
			ReviewGridPerformance.ClearClick(item);
			item.Click += (object sender, EventArgs args) =>
			{
				session.Run(() =>
				{
					original?.Invoke(sender, args);
				});
			};
		}
		Control parent = delete.Parent;
		while (parent.Parent != null && parent.Height < 40)
		{
			parent = parent.Parent;
		}
		Button refresh = DashboardEnhancements.CreateSettingsStyleButton("Refresh", DialogResult.None);
		refresh.Width = 94;
		parent.Controls.Add(refresh);
		FooterLayoutSupport.Attach(form);
		string outcome = null;
		HashSet<long> deleted = new HashSet<long>();
		System.Windows.Forms.Timer countTimer = new System.Windows.Forms.Timer
		{
			Interval = 80
		};
		session.DeletionUndone += (ICollection<ElementId> ids) =>
		{
			HashSet<long> hashSet = new HashSet<long>(ids.Select((ElementId id) => id.Value).Where(deleted.Contains));
			if (hashSet.Count != 0)
			{
				DataGridView[] array2 = grids;
				foreach (DataGridView dataGridView2 in array2)
				{
					foreach (DataGridViewRow item2 in (IEnumerable)dataGridView2.Rows)
					{
						object obj = Field(item2.Tag, "Id");
						ElementId val = (ElementId)((obj is ElementId) ? obj : null);
						if (val != null && hashSet.Contains(val.Value))
						{
							item2.ReadOnly = false;
							item2.DefaultCellStyle.BackColor = Color.Empty;
							item2.DefaultCellStyle.ForeColor = Color.Empty;
							item2.Cells[4].Value = Field(item2.Tag, "Reason");
							item2.Cells[4].ToolTipText = "";
						}
					}
				}
				deleted.ExceptWith(hashSet);
				outcome = "Undo restored " + hashSet.Count + " item(s).";
				UpdateCount();
			}
		};
		countTimer.Tick += (object s, EventArgs e) =>
		{
			countTimer.Stop();
			if (!working)
			{
				UpdateCount();
			}
		};
		DataGridView[] array = grids;
		foreach (DataGridView dataGridView in array)
		{
			dataGridView.CellValueChanged += (object s, DataGridViewCellEventArgs e) =>
			{
				if (!working)
				{
					outcome = null;
					countTimer.Stop();
					countTimer.Start();
				}
			};
		}
		foreach (Button item3 in (from b in DashboardEnhancements.Descendants(form).OfType<Button>()
			where b.Text.Trim() == "Select All" || b.Text.Trim() == "Clear All" || b.Text.Trim() == "Clear Selection"
			select b).ToList())
		{
			bool select = item3.Text.Trim() == "Select All";
			if (!select)
			{
				item3.Text = "Clear Selection";
				item3.Width = Math.Max(item3.Width, 116);
				SelectionButtonColors.ApplyFlatButton(item3);
			}
			ReviewGridPerformance.ClearClick(item3);
			item3.Click += (object s, EventArgs e) =>
			{
				if (!working)
				{
                    working = true;
                    countTimer.Stop();
                    foreach (DataGridView grid in grids) grid.SuspendLayout();
                    try
                    {
                        foreach (DataGridViewRow item4 in from r in Rows()
                            where !r.ReadOnly && (r.Visible || !@select)
                            select r)
                        {
                            if (!object.Equals(item4.Cells[0].Value, select)) item4.Cells[0].Value = select;
                            if (item4.Selected != select) item4.Selected = select;
                        }
                    }
                    finally
                    {
                        foreach (DataGridView grid in grids) grid.ResumeLayout();
                        working = false;
                        UpdateCount();
                    }
				}
			};
		}
		delete.Click += (object s, EventArgs e) =>
		{
			session.Run(() =>
			{
				//IL_0307: Unknown result type (might be due to invalid IL or missing references)
				//IL_030d: Invalid comparison between Unknown and I4
				//IL_02fd: Unknown result type (might be due to invalid IL or missing references)
				//IL_0110: Unknown result type (might be due to invalid IL or missing references)
				//IL_0117: Expected Obj, but got Unknown
				//IL_0119: Unknown result type (might be due to invalid IL or missing references)
				//IL_011f: Invalid comparison between Unknown and I4
				//IL_01b8: Unknown result type (might be due to invalid IL or missing references)
				//IL_01bf: Expected Obj, but got Unknown
				//IL_01c1: Unknown result type (might be due to invalid IL or missing references)
				//IL_01c7: Invalid comparison between Unknown and I4
				//IL_0234: Unknown result type (might be due to invalid IL or missing references)
				//IL_023a: Invalid comparison between Unknown and I4
				//IL_0221: Unknown result type (might be due to invalid IL or missing references)
				if (!working)
				{
					DataGridView[] array2 = grids;
					foreach (DataGridView dataGridView2 in array2)
					{
						dataGridView2.EndEdit();
					}
					List<DataGridViewRow> list = (from r in Rows()
						where r.Visible && !r.ReadOnly && Convert.ToBoolean(r.Cells[0].Value ?? ((object)false))
						select r).ToList();
					if (list.Count == 0)
					{
						OperationNotice.Show(form, "Review and Clean", "Select one or more rows to delete.");
					}
					else if (OperationNotice.Show(form, "Confirm cleanup", "Delete " + list.Count + " checked item(s)? Items whose deletion also removes unselected model elements will be preserved.", confirm: true))
					{
						working = true;
						delete.Enabled = false;
						refresh.Enabled = false;
						int num2 = 0;
						int num3 = 0;
						string text = null;
						List<(DataGridViewRow, ElementId)> list2 = new List<(DataGridViewRow, ElementId)>();
						try
						{
							Transaction val = new Transaction(document, "BIMlify — Review and Clean deletion");
							try
							{
								if ((int)val.Start() != 1)
								{
									throw new InvalidOperationException("Could not start cleanup.");
								}
								CleanupFailureHandling.Attach(val);
								foreach (DataGridViewRow item5 in list)
								{
									object obj = Field(item5.Tag, "Id");
									ElementId id = (ElementId)((obj is ElementId) ? obj : null);
									try
									{
										if (id == (ElementId)null || document.GetElement(id) == null)
										{
											throw new InvalidOperationException("Element is no longer available.");
										}
										SubTransaction val2 = new SubTransaction(document);
										try
										{
											if ((int)val2.Start() != 1)
											{
												throw new InvalidOperationException("Could not start this deletion.");
											}
											ICollection<ElementId> collection = document.Delete(id);
											if (!collection.Contains(id) || collection.Any((ElementId other) => other != id))
											{
												val2.RollBack();
												throw new InvalidOperationException("Deleting this item would remove other model elements.");
											}
											if ((int)val2.Commit() != 3)
											{
												throw new InvalidOperationException("Revit could not commit this deletion.");
											}
											list2.Add((item5, id));
										}
										finally
										{
											((IDisposable)val2)?.Dispose();
										}
									}
									catch (Exception ex)
									{
										num3++;
										item5.Cells[4].Value = "Not deleted: " + ex.Message;
										item5.Cells[4].ToolTipText = ex.ToString();
										text = text ?? ex.Message;
									}
								}
								if (list2.Count == 0)
								{
									val.RollBack();
								}
								else if ((int)val.Commit() != 3)
								{
									throw new InvalidOperationException("Revit could not commit this cleanup batch.");
								}
								if (list2.Count > 0)
								{
									ToolUndoShortcut.RecordCleanupDeletion(document, "BIMlify — Review and Clean deletion");
								}
								foreach (var item6 in list2)
								{
									var (dataGridViewRow2, _) = item6;
									deleted.Add(item6.Item2.Value);
									num2++;
									dataGridViewRow2.Cells[0].Value = false;
									dataGridViewRow2.ReadOnly = true;
									dataGridViewRow2.DefaultCellStyle.BackColor = Color.FromArgb(251, 224, 224);
									dataGridViewRow2.DefaultCellStyle.ForeColor = Color.FromArgb(150, 75, 75);
									dataGridViewRow2.Cells[4].Value = "Deleted in this session";
								}
							}
							finally
							{
								((IDisposable)val)?.Dispose();
							}
						}
						catch (Exception ex2)
						{
							num3 = list.Count - num2;
							text = ex2.Message;
						}
						finally
						{
							working = false;
							refresh.Enabled = true;
							UpdateCount();
						}
						string summary = "Deleted " + num2 + " item(s); failed/skipped " + num3 + "." + ((text == null) ? "" : ("\n\n" + text));
						outcome = "Deleted " + num2 + "  |  Failed / skipped " + num3;
						if (status != null)
						{
							status.Text = outcome;
						}
						session.ShowResult(summary);
					}
				}
			});
		};
		refresh.Click += (object s, EventArgs e) =>
		{
			session.Run(() =>
			{
				//IL_019a: Unknown result type (might be due to invalid IL or missing references)
				if (working)
				{
					return;
				}
				working = true;
				refresh.Enabled = false;
				try
				{
					current = reviewUi;
					cad = reviewCad;
					group = reviewGroup;
					IList list = Scan("Refreshing review candidates…", form.Handle, refresh: true);
					DataGridView[] array2 = grids;
					foreach (DataGridView dataGridView2 in array2)
					{
						TabPage tabPage = null;
						for (Control parent2 = dataGridView2.Parent; parent2 != null; parent2 = parent2.Parent)
						{
							if (parent2 is TabPage tabPage2)
							{
								tabPage = tabPage2;
								break;
							}
						}
						dataGridView2.Rows.Clear();
						foreach (object item7 in list)
						{
							string text = Convert.ToString(Field(item7, "Group"));
							text = text switch
							{
								"Unplaced Views" => "Views", 
								"View Templates" => "Templates", 
								"Families & Types" => "Families", 
								_ => text, 
							};
							if (grids.Length <= 1 || tabPage == null || !(text != tabPage.Text))
							{
								object[] source = new object[6]
								{
									false,
									Field(item7, "Name"),
									ReviewGridPerformance.FormatViewTypeName(Convert.ToString(Field(item7, "Kind"))),
									((ElementId)Field(item7, "Id")).Value,
									Field(item7, "Reason"),
									text
								};
								int index = dataGridView2.Rows.Add(source.Take(dataGridView2.Columns.Count).ToArray());
								dataGridView2.Rows[index].Tag = item7;
							}
						}
						if (dataGridView2.Tag is Action action)
						{
							action();
						}
					}
					deleted.Clear();
					outcome = null;
				}
				catch (OperationCanceledException)
				{
					form.BeginInvoke(new Action(form.Close));
				}
				catch (Exception ex2)
				{
					OperationNotice.Show(form, "Refresh failed", ex2.InnerException?.Message ?? ex2.Message);
				}
				finally
				{
					current = null;
					group = null;
					working = false;
					refresh.Enabled = true;
					UpdateCount();
				}
			});
		};
		form.FormClosing += (object s, FormClosingEventArgs e) =>
		{
			if (working)
			{
				e.Cancel = true;
			}
		};
		form.Disposed += (object s, EventArgs e) =>
		{
			countTimer.Dispose();
		};
		form.Shown += (object s, EventArgs e) =>
		{
			UpdateCount();
		};
		foreach (TabControl item8 in DashboardEnhancements.Descendants(form).OfType<TabControl>())
		{
			item8.SelectedIndexChanged += (object s, EventArgs e) =>
			{
				UpdateCount();
			};
		}
		UpdateCount();
		session.Show();
		return DialogResult.Cancel;
		IEnumerable<DataGridViewRow> Rows()
		{
			return from r in grids.Where((DataGridView g) => !g.IsDisposed && g.Visible).SelectMany((DataGridView g) => g.Rows.Cast<DataGridViewRow>())
				where !r.IsNewRow
				select r;
		}
		void UpdateCount()
		{
			List<DataGridViewRow> source = Rows().ToList();
			int num2 = source.Count((DataGridViewRow r) => r.Visible && !r.ReadOnly && Convert.ToBoolean(r.Cells[0].Value ?? ((object)false)));
			delete.Enabled = !working && num2 > 0;
			if (status != null)
			{
				status.Text = outcome ?? ("Candidates: " + source.Count((DataGridViewRow r) => !r.ReadOnly) + " | Selected: " + num2 + " | Deleted: " + deleted.Count);
			}
		}
	}
}
