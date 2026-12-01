using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;
using BIMlify.PlanRangeUi;

namespace BIMlify.CleanerUi;

public static class LegacyPurgeSelection
{
	private sealed class Attachment
	{
		internal Panel Host;

		internal DataGridView Grid;

		internal Timer RefreshTimer;

		internal bool Syncing;

		internal int[] PendingCheckboxRows;
	}

	private sealed class RowFields
	{
		internal string Name;

		internal string Type;

		internal string Id;

		internal string Category;
	}

	private static readonly ConditionalWeakTable<CheckedListBox, Attachment> Attached = new ConditionalWeakTable<CheckedListBox, Attachment>();

	public static DialogResult ShowPersistentCleaner(Form form, UIDocument ui)
	{
		CheckedListBox list = DashboardEnhancements.Descendants(form).OfType<CheckedListBox>().FirstOrDefault();
		TabControl tabs = DashboardEnhancements.Descendants(form).OfType<TabControl>().FirstOrDefault((TabControl tab) => tab.TabPages.Cast<TabPage>().Any((TabPage page) => page.Text.Contains("Unused")));
		if (list == null || tabs == null || !Attached.TryGetValue(list, out var view))
		{
			return PlanRangeInteraction.ShowOwnedDialog(form);
		}
		CleanupWindowSession session = new CleanupWindowSession(form, ui, "BIMlify — Smart Cleaner deletion");
		ComboBox comboBox = DashboardEnhancements.Descendants(form).OfType<ComboBox>().FirstOrDefault((ComboBox combo) => combo.Items.Cast<object>().Any((object item) => string.Equals(item as string, "All types", StringComparison.OrdinalIgnoreCase)));
		if (comboBox != null)
		{
			comboBox.FormattingEnabled = true;
			comboBox.Format += (object sender, ListControlConvertEventArgs args) =>
			{
				if (args.ListItem is string name)
				{
					args.Value = ReviewGridPerformance.FormatViewTypeName(name);
				}
			};
		}
		List<Button> source = DashboardEnhancements.Descendants(form).OfType<Button>().ToList();
		Button clear = source.FirstOrDefault((Button button2) => button2.Text.Trim() == "Clear Selection" || button2.Text.Trim() == "Clear");
		if (clear != null)
		{
			clear.Text = "Clear Selection";
			int width = Math.Max(116, TextRenderer.MeasureText(clear.Text, clear.Font).Width + 20);
			clear.MinimumSize = new Size(width, clear.MinimumSize.Height);
			clear.Width = width;
			SelectionButtonColors.ApplyFlatButton(clear);
		}
		Button select = source.FirstOrDefault((Button button2) => button2.Text.Trim() == "Select All");
		if (clear != null && select == null)
		{
			select = DashboardEnhancements.CreateSettingsStyleButton("Select All", DialogResult.None);
			clear.Parent.Controls.Add(select);
		}
		if (select != null && clear != null)
		{
			select.Parent = clear.Parent;
			select.Width = 106;
			select.Left = clear.Left - select.Width - 12;
			select.Top = clear.Top;
		}
		Button[] deletes = source.Where((Button button2) => button2.Text.Trim() == "Delete" || button2.Text.Trim() == "Purge").ToArray();
		TabPage warningsPage = tabs.TabPages.Cast<TabPage>().FirstOrDefault((TabPage page) => page.Text.IndexOf("Warning", StringComparison.OrdinalIgnoreCase) >= 0);
		DataGridView warningGrid = ((warningsPage == null) ? null : DashboardEnhancements.Descendants(warningsPage).OfType<DataGridView>().FirstOrDefault());
		if (warningGrid != null)
		{
			warningGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
			warningGrid.RowTemplate.Height = Math.Max(warningGrid.RowTemplate.Height, 36);
		}
		if (warningGrid != null)
		{
			warningGrid.ReadOnly = false;
			warningGrid.MultiSelect = true;
			foreach (DataGridViewColumn column in warningGrid.Columns)
			{
				column.ReadOnly = true;
			}
			DataGridViewCheckBoxColumn columnPick = new DataGridViewCheckBoxColumn
			{
				Name = "BIMlifyWarningSelect",
				HeaderText = "Select",
				Width = 68,
				MinimumWidth = 62,
				AutoSizeMode = DataGridViewAutoSizeColumnMode.None
			};
			warningGrid.Columns.Add(columnPick);
			columnPick.DisplayIndex = 0;
			warningGrid.CurrentCellDirtyStateChanged += (object s, EventArgs e) =>
			{
				if (warningGrid.IsCurrentCellDirty && warningGrid.CurrentCell?.OwningColumn.Name == "BIMlifyWarningSelect")
				{
					warningGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
				}
			};
			warningGrid.CellValueChanged += (object s, DataGridViewCellEventArgs e) =>
			{
				if (e.RowIndex >= 0 && e.ColumnIndex == columnPick.Index)
				{
					warningGrid.Rows[e.RowIndex].Selected = Convert.ToBoolean(warningGrid.Rows[e.RowIndex].Cells["BIMlifyWarningSelect"].Value ?? ((object)false));
				}
			};
			foreach (Button item in source.Where((Button button2) => button2.Text.IndexOf("Locate", StringComparison.OrdinalIgnoreCase) >= 0))
			{
				EventHandler old = ReviewGridPerformance.ReadClick(item);
				ReviewGridPerformance.ClearClick(item);
				item.Click += (object sender, EventArgs args) =>
				{
					session.Run(() =>
					{
						if (tabs.SelectedTab != warningsPage)
						{
							old?.Invoke(sender, args);
							return;
						}
						DataGridViewRow[] array2 = (from DataGridViewRow row in warningGrid.Rows
							where row.Visible && Convert.ToBoolean(row.Cells["BIMlifyWarningSelect"].Value ?? ((object)false))
							select row).ToArray();
						DataGridViewRow[] source2 = ((array2.Length != 0) ? array2 : (from DataGridViewRow row in warningGrid.SelectedRows
							where row.Visible
							select row).ToArray());
						try
						{
							Document document = ui.Document;
							if (document != null && document.IsValidObject)
							{
								UIDocument activeUIDocument = ui.Application.ActiveUIDocument;
								if (((object)document).Equals((object)((activeUIDocument != null) ? activeUIDocument.Document : null)))
								{
									List<ElementId> list2 = (from id in source2.SelectMany((DataGridViewRow row) => (row.Tag?.GetType().GetField("ElementIds", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(row.Tag) as IEnumerable<ElementId>) ?? Enumerable.Empty<ElementId>()).Distinct()
										where ui.Document.GetElement(id) != null
										select id).ToList();
									if (list2.Count == 0)
									{
										OperationNotice.Show(form, "Model Warnings", "No available elements for the selected warnings.");
									}
									else
									{
										ui.Selection.SetElementIds((ICollection<ElementId>)list2);
										if (list2.Count <= 100)
										{
											try
											{
												ui.ShowElements((ICollection<ElementId>)list2);
												return;
											}
											catch (InvalidOperationException)
											{
												return;
											}
										}
										OperationNotice.Show(form, "Model Warnings", list2.Count + " elements selected. Select a smaller group to zoom to it.");
									}
									return;
								}
							}
							throw new InvalidOperationException("Return to the project that was scanned.");
						}
						catch (Exception ex2)
						{
							OperationNotice.Show(form, "Model Warnings", ex2.Message);
						}
					});
				};
			}
		}
		bool working = false;
		Label status = DashboardEnhancements.Descendants(form).OfType<Label>().FirstOrDefault((Label label) => label.Text.IndexOf("checked", StringComparison.OrdinalIgnoreCase) >= 0);
		if (status != null)
		{
			status.Name = "BIMlifyCleanupFooterStatus";
		}
		if (select != null)
		{
			ReviewGridPerformance.ClearClick(select);
			select.Click += (object s, EventArgs e) =>
			{
				SetChecks(value: true);
			};
		}
		if (clear != null)
		{
			ReviewGridPerformance.ClearClick(clear);
			clear.Click += (object s, EventArgs e) =>
			{
				SetChecks(value: false);
			};
		}
		Dictionary<ElementId, object> deletedItems = new Dictionary<ElementId, object>();
		session.DeletionUndone += (ICollection<ElementId> ids) =>
		{
			int num2 = 0;
			foreach (ElementId id2 in ids)
			{
				if (deletedItems.TryGetValue(id2, out var value))
				{
					if (!list.Items.Contains(value))
					{
						list.Items.Add(value);
					}
					deletedItems.Remove(id2);
					num2++;
				}
			}
			if (num2 != 0)
			{
				SyncRows(list, view);
				Update();
				if (status != null)
				{
					status.Text = "Undo restored " + num2 + " item(s).";
				}
			}
		};
		Button[] array = deletes;
		foreach (Button button in array)
		{
			button.DialogResult = DialogResult.None;
			ReviewGridPerformance.ClearClick(button);
			button.Click += (object s, EventArgs e) =>
			{
				session.Run(DeleteChecked);
			};
		}
		Font fieldLabelFont = new Font("Segoe UI", 8.5f, FontStyle.Regular);
		form.Disposed += (object s, EventArgs e) =>
		{
			fieldLabelFont.Dispose();
		};
		tabs.SelectedIndexChanged += (object s, EventArgs e) =>
		{
			Update();
			LayoutFieldLabels();
		};
		form.Shown += (object s, EventArgs e) =>
		{
			Update();
			LayoutFieldLabels();
			form.BeginInvoke(new Action(LayoutFieldLabels));
			FooterLayoutSupport.Attach(form);
		};
		form.Activated += (object s, EventArgs e) =>
		{
			Update();
		};
		form.FormClosing += (object s, FormClosingEventArgs e) =>
		{
			if (working)
			{
				e.Cancel = true;
			}
		};
		Update();
		session.Show();
		return DialogResult.Cancel;
		void DeleteChecked()
		{
			//IL_0283: Unknown result type (might be due to invalid IL or missing references)
			//IL_0289: Invalid comparison between Unknown and I4
			//IL_0279: Unknown result type (might be due to invalid IL or missing references)
			//IL_010d: Unknown result type (might be due to invalid IL or missing references)
			//IL_0114: Expected Obj, but got Unknown
			//IL_0116: Unknown result type (might be due to invalid IL or missing references)
			//IL_011c: Invalid comparison between Unknown and I4
			//IL_01a6: Unknown result type (might be due to invalid IL or missing references)
			//IL_01ad: Expected Obj, but got Unknown
			//IL_01b0: Unknown result type (might be due to invalid IL or missing references)
			//IL_01fe: Unknown result type (might be due to invalid IL or missing references)
			//IL_0204: Invalid comparison between Unknown and I4
			//IL_01eb: Unknown result type (might be due to invalid IL or missing references)
			if (!working && Unused())
			{
				ElementId[] array2 = (from val4 in list.CheckedItems.Cast<object>().Select(Id)
					where val4 != (ElementId)null
					select val4).Distinct().ToArray();
				if (array2.Length == 0)
				{
					OperationNotice.Show(form, "Smart Cleaner", "Select unused items to delete.");
				}
				else if (OperationNotice.Show(form, "Confirm cleanup", "Delete " + array2.Length + " checked unused item(s)? Unused family types may be removed with their family. Placed or unrelated elements will be preserved.", confirm: true))
				{
					working = true;
					Update();
					HashSet<ElementId> hashSet = new HashSet<ElementId>();
					int num2 = 0;
					string text = null;
					try
					{
						Document document = ui.Document;
						ISet<ElementId> unusedElements = document.GetUnusedElements((ISet<ElementId>)new HashSet<ElementId>());
						TransactionGroup val = new TransactionGroup(document, "BIMlify — Smart Cleaner deletion");
						try
						{
							if ((int)val.Start() != 1)
							{
								throw new InvalidOperationException("Could not start cleanup.");
							}
							ElementId[] array3 = array2;
							foreach (ElementId id in array3)
							{
								try
								{
									if (!hashSet.Contains(id))
									{
										if (!unusedElements.Contains(id) || document.GetElement(id) == null)
										{
											throw new InvalidOperationException("Item is no longer unused or available.");
										}
										Transaction val2 = new Transaction(document, "BIMlify — delete unused item");
										try
										{
											val2.Start();
											CleanupFailureHandling.Attach(val2);
											ICollection<ElementId> source2 = document.Delete(id);
											if (source2.Any((ElementId other) => other != id))
											{
												val2.RollBack();
												throw new InvalidOperationException("Dependent elements would also be removed.");
											}
											if ((int)val2.Commit() != 3)
											{
												throw new InvalidOperationException("Revit could not commit the deletion.");
											}
										}
										finally
										{
											((IDisposable)val2)?.Dispose();
										}
										hashSet.Add(id);
									}
								}
								catch (Exception ex)
								{
									num2++;
									if (text == null)
									{
										text = ex.Message;
									}
								}
							}
							if (hashSet.Count == 0)
							{
								val.RollBack();
							}
							else if ((int)val.Assimilate() != 3)
							{
								throw new InvalidOperationException("Revit could not commit this cleanup batch.");
							}
							if (hashSet.Count > 0)
							{
								ToolUndoShortcut.RecordCleanupDeletion(document, "BIMlify — Smart Cleaner deletion");
							}
							for (int num4 = list.Items.Count - 1; num4 >= 0; num4--)
							{
								ElementId val3 = Id(list.Items[num4]);
								if (val3 != null && hashSet.Contains(val3))
								{
									deletedItems[val3] = list.Items[num4];
									list.Items.RemoveAt(num4);
								}
							}
						}
						finally
						{
							((IDisposable)val)?.Dispose();
						}
					}
					catch (Exception ex2)
					{
						hashSet.RemoveWhere((ElementId val4) => ui.Document.GetElement(val4) != null);
						num2 = array2.Length - array2.Count(hashSet.Contains);
						text = text ?? ex2.Message;
					}
					finally
					{
						working = false;
						Update();
					}
					string text2 = "Deleted " + array2.Count(hashSet.Contains) + " checked unused item(s); failed/skipped " + num2 + "." + ((text == null) ? "" : ("\n\n" + text));
					if (status != null)
					{
						status.Text = text2;
					}
					session.ShowResult(text2);
				}
			}
		}
		static ElementId Id(object item)
		{
			if (item == null)
			{
				return null;
			}
			object obj = item.GetType().GetField("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item) ?? item.GetType().GetProperty("Id", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?.GetValue(item);
			return (ElementId)((obj is ElementId) ? obj : null);
		}
		void LayoutFieldLabels()
		{
			foreach (Label label in from label2 in DashboardEnhancements.Descendants(tabs).OfType<Label>()
				where label2.Text == "Type" || label2.Text == "Category" || label2.Text == "Severity"
				select label2)
			{
				label.Font = fieldLabelFont;
				label.UseCompatibleTextRendering = false;
				label.UseMnemonic = false;
				label.AutoEllipsis = false;
				ComboBox comboBox2 = (from box in label.Parent.Controls.OfType<ComboBox>()
					where box.Left > label.Left
					orderby box.Left
					select box).FirstOrDefault();
				int val = TextRenderer.MeasureText(label.Text, label.Font).Width + 8;
				label.Width = Math.Max(label.Width, val);
				if (comboBox2 != null)
				{
					int num2 = label.Right + 6;
					if (comboBox2.Left < num2 && comboBox2.Right - num2 >= 72)
					{
						comboBox2.SetBounds(num2, comboBox2.Top, comboBox2.Right - num2, comboBox2.Height);
					}
				}
			}
		}
		bool Overview()
		{
			return tabs.SelectedTab?.Text.Trim() == "Overview";
		}
		void SetChecks(bool value)
		{
			if (!working && !Overview())
			{
				if (Unused())
				{
					ApplyChecks(list, view, from DataGridViewRow row in view.Grid.Rows
						where row.Visible
						select row.Index, value);
				}
				else
				{
					DataGridView dataGridView = DashboardEnhancements.Descendants(tabs.SelectedTab).OfType<DataGridView>().FirstOrDefault();
					if (dataGridView != null)
					{
						if (dataGridView == warningGrid)
						{
							foreach (DataGridViewRow item2 in (IEnumerable)dataGridView.Rows)
							{
								if (item2.Visible || !value)
								{
									item2.Cells["BIMlifyWarningSelect"].Value = value;
								}
							}
						}
						if (value)
						{
							foreach (DataGridViewRow item3 in (IEnumerable)dataGridView.Rows)
							{
								item3.Selected = item3.Visible;
							}
						}
						else
						{
							dataGridView.ClearSelection();
						}
					}
				}
				Update();
			}
		}
		bool Unused()
		{
			TabPage selectedTab = tabs.SelectedTab;
			return selectedTab != null && selectedTab.Text.IndexOf("Unused", StringComparison.OrdinalIgnoreCase) >= 0;
		}
		void Update()
		{
			if (!form.IsDisposed)
			{
				if (clear != null)
				{
					clear.Visible = !Overview();
					clear.Enabled = !working && !Overview();
				}
				if (select != null)
				{
					select.Visible = !Overview();
					select.Enabled = !working && !Overview();
				}
				Button[] array2 = deletes;
				foreach (Button button2 in array2)
				{
					button2.Visible = Unused();
					button2.Enabled = !working && Unused() && list.CheckedItems.Count > 0;
				}
			}
		}
	}

	public static void Apply(Form form)
	{
		try
		{
			CheckedListBox list = form?.Controls.Find("BIMlifyPurgeList", searchAllChildren: true).OfType<CheckedListBox>().FirstOrDefault() ?? All(form).OfType<CheckedListBox>().FirstOrDefault();
			if (list == null || list.IsDisposed || Attached.TryGetValue(list, out var _))
			{
				return;
			}
			list.Enabled = true;
			list.CheckOnClick = false;
			list.SelectionMode = SelectionMode.One;
			list.Visible = false;
			Attachment view = AttachGrid(list);
			Attached.Add(list, view);
			view.Grid.MouseDown += (object s, MouseEventArgs e) =>
			{
				DataGridView.HitTestInfo hitTestInfo = view.Grid.HitTest(e.X, e.Y);
				if (hitTestInfo.RowIndex >= 0 && hitTestInfo.ColumnIndex == 0)
				{
					int[] array = (from DataGridViewRow row in view.Grid.Rows
						where row.Selected
						select row.Index).ToArray();
					view.PendingCheckboxRows = ((array.Contains(hitTestInfo.RowIndex) && array.Length > 1) ? array : new int[1] { hitTestInfo.RowIndex });
				}
			};
			view.Grid.CurrentCellDirtyStateChanged += (object s, EventArgs e) =>
			{
				if (view.Grid.IsCurrentCellDirty && view.Grid.CurrentCell is DataGridViewCheckBoxCell)
				{
					view.Grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
				}
			};
			view.Grid.CellValueChanged += (object s, DataGridViewCellEventArgs e) =>
			{
				if (view.Syncing || e.RowIndex < 0 || e.ColumnIndex != 0 || e.RowIndex >= list.Items.Count)
				{
					return;
				}
				try
				{
					bool check = Convert.ToBoolean(view.Grid.Rows[e.RowIndex].Cells[0].Value ?? ((object)false));
					int[] array = view.PendingCheckboxRows ?? (from DataGridViewRow row in view.Grid.Rows
						where row.Selected
						select row.Index into index
						where index >= 0 && index < list.Items.Count
						select index).Distinct().ToArray();
					int[] indices = ((array.Length > 1 && array.Contains(e.RowIndex)) ? array : new int[1] { e.RowIndex });
					view.PendingCheckboxRows = null;
					ApplyChecks(list, view, indices, check);
				}
				catch
				{
				}
			};
			view.Grid.CellPainting += (object s, DataGridViewCellPaintingEventArgs e) =>
			{
				if (e.RowIndex < 0 || e.ColumnIndex != 0)
				{
					return;
				}
				try
				{
					e.Paint(e.ClipBounds, DataGridViewPaintParts.Background | DataGridViewPaintParts.Border);
					int num = Math.Max(96, view.Grid.DeviceDpi);
					int num2 = Math.Max(13, (int)Math.Round(15.0 * (double)num / 96.0));
					Rectangle rect = new Rectangle(e.CellBounds.Left + (e.CellBounds.Width - num2) / 2, e.CellBounds.Top + (e.CellBounds.Height - num2) / 2, num2, num2);
					bool flag = Convert.ToBoolean(e.Value ?? ((object)false));
					using (SolidBrush brush = new SolidBrush(flag ? Color.FromArgb(214, 171, 61) : Color.White))
					{
						using Pen pen = new Pen(Color.FromArgb(118, 126, 134), Math.Max(1f, (float)num / 96f));
						e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
						e.Graphics.FillRectangle(brush, rect);
						e.Graphics.DrawRectangle(pen, rect);
						if (flag)
						{
							using Pen pen2 = new Pen(Color.Black, Math.Max(1.6f, 1.9f * (float)num / 96f));
							pen2.StartCap = LineCap.Round;
							pen2.EndCap = LineCap.Round;
							e.Graphics.DrawLines(pen2, new Point[3]
							{
								new Point(rect.Left + num2 / 4, rect.Top + num2 / 2),
								new Point(rect.Left + num2 / 2 - 1, rect.Bottom - num2 / 4),
								new Point(rect.Right - num2 / 5, rect.Top + num2 / 4)
							});
						}
					}
					e.Handled = true;
				}
				catch
				{
				}
			};
			view.Grid.SelectionChanged += (object s, EventArgs e) =>
			{
				if (view.Syncing || view.Grid.CurrentRow == null)
				{
					return;
				}
				try
				{
					int index = view.Grid.CurrentRow.Index;
					if (index >= 0 && index < list.Items.Count)
					{
						list.SelectedIndex = index;
					}
				}
				catch
				{
				}
			};
			view.Grid.KeyDown += (object s, KeyEventArgs e) =>
			{
				if (e.KeyCode != Keys.Space || view.Grid.SelectedRows.Count == 0)
				{
					return;
				}
				try
				{
					bool check = view.Grid.SelectedRows.Cast<DataGridViewRow>().Any((DataGridViewRow row) => !Convert.ToBoolean(row.Cells[0].Value ?? ((object)false)));
					int[] indices = (from DataGridViewRow row in view.Grid.SelectedRows
						select row.Index).ToArray();
					ApplyChecks(list, view, indices, check);
					e.Handled = true;
					e.SuppressKeyPress = true;
				}
				catch
				{
				}
			};
			list.ItemCheck += (object s, ItemCheckEventArgs e) =>
			{
				try
				{
					if (!view.Grid.IsDisposed && view.Grid.IsHandleCreated)
					{
						int index = e.Index;
						bool check = e.NewValue == CheckState.Checked;
						view.Grid.BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
						{
							SetGridCheck(view, index, check);
						}));
					}
				}
				catch
				{
				}
			};
			view.RefreshTimer = new Timer
			{
				Interval = 400
			};
			view.RefreshTimer.Tick += (object s, EventArgs e) =>
			{
				SyncRows(list, view);
			};
			view.RefreshTimer.Start();
			if (form != null)
			{
				form.FormClosed += (object s, FormClosedEventArgs e) =>
				{
					try
					{
						view.RefreshTimer?.Stop();
						view.RefreshTimer?.Dispose();
					}
					catch
					{
					}
				};
			}
			SyncRows(list, view);
		}
		catch
		{
		}
	}

	private static Attachment AttachGrid(CheckedListBox list)
	{
		Control parent = list.Parent;
		Panel panel = new Panel
		{
			BackColor = Color.White,
			Margin = list.Margin,
			Padding = Padding.Empty
		};
		if (parent is TableLayoutPanel tableLayoutPanel)
		{
			TableLayoutPanelCellPosition cellPosition = tableLayoutPanel.GetCellPosition(list);
			int columnSpan = tableLayoutPanel.GetColumnSpan(list);
			int rowSpan = tableLayoutPanel.GetRowSpan(list);
			tableLayoutPanel.Controls.Remove(list);
			panel.Dock = DockStyle.Fill;
			tableLayoutPanel.Controls.Add(panel, cellPosition.Column, cellPosition.Row);
			tableLayoutPanel.SetColumnSpan(panel, columnSpan);
			tableLayoutPanel.SetRowSpan(panel, rowSpan);
		}
		else if (parent != null)
		{
			DockStyle dock = list.Dock;
			AnchorStyles anchor = list.Anchor;
			Rectangle bounds = list.Bounds;
			parent.Controls.Remove(list);
			panel.Dock = dock;
			panel.Anchor = anchor;
			if (dock == DockStyle.None)
			{
				panel.Bounds = bounds;
			}
			parent.Controls.Add(panel);
		}
		list.Dock = DockStyle.None;
		list.Size = new Size(1, 1);
		list.Location = new Point(-4, -4);
		list.Visible = false;
		panel.Controls.Add(list);
		DataGridView grid = new DataGridView
		{
			Name = "BIMlifyPurgeSelectionGrid",
			Dock = DockStyle.Fill,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			AllowUserToResizeRows = false,
			AutoGenerateColumns = false,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			BackgroundColor = Color.FromArgb(247, 248, 250),
			BorderStyle = BorderStyle.FixedSingle,
			CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
			ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
			EnableHeadersVisualStyles = false,
			RowHeadersVisible = false,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			MultiSelect = true,
			EditMode = DataGridViewEditMode.EditOnEnter,
			GridColor = Color.FromArgb(213, 219, 226),
			Font = new Font("Segoe UI", 9f),
			ColumnHeadersHeight = Math.Max(28, (int)Math.Round(30.0 * (double)Math.Max(96, list.DeviceDpi) / 96.0)),
			RowTemplate = 
			{
				Height = Math.Max(25, (int)Math.Round(26.0 * (double)Math.Max(96, list.DeviceDpi) / 96.0))
			}
		};
		grid.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(232, 235, 239);
		grid.ColumnHeadersDefaultCellStyle.ForeColor = Color.FromArgb(38, 55, 73);
		grid.ColumnHeadersDefaultCellStyle.SelectionBackColor = grid.ColumnHeadersDefaultCellStyle.BackColor;
		grid.ColumnHeadersDefaultCellStyle.SelectionForeColor = Color.FromArgb(38, 55, 73);
		grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
		grid.DefaultCellStyle.BackColor = Color.FromArgb(247, 248, 250);
		grid.DefaultCellStyle.ForeColor = Color.FromArgb(49, 82, 111);
		grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(255, 240, 201);
		grid.DefaultCellStyle.SelectionForeColor = Color.FromArgb(49, 82, 111);
		grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(237, 240, 244);
		grid.CellFormatting += (object s, DataGridViewCellFormattingEventArgs e) =>
		{
			if (e.RowIndex >= 0 && e.RowIndex < grid.Rows.Count)
			{
				bool flag = Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value ?? ((object)false));
				DataGridViewCellStyle cellStyle = e.CellStyle;
				Color backColor = (flag ? Color.FromArgb(255, 240, 201) : ((e.RowIndex % 2 == 0) ? Color.FromArgb(247, 248, 250) : Color.FromArgb(237, 240, 244)));
				cellStyle.BackColor = backColor;
				e.CellStyle.SelectionBackColor = Color.FromArgb(255, 240, 201);
				e.CellStyle.ForeColor = Color.FromArgb(49, 82, 111);
				e.CellStyle.SelectionForeColor = Color.FromArgb(49, 82, 111);
			}
		};
		DataGridViewCheckBoxColumn dataGridViewColumn = new DataGridViewCheckBoxColumn
		{
			Name = "Delete",
			HeaderText = "Delete",
			FillWeight = 8f,
			MinimumWidth = 68,
			ThreeState = false,
			TrueValue = true,
			FalseValue = false,
			DefaultCellStyle = 
			{
				Alignment = DataGridViewContentAlignment.MiddleCenter
			}
		};
		grid.Columns.Add(dataGridViewColumn);
		AddTextColumn(grid, "Name", "Name", 23f, 180);
		AddTextColumn(grid, "Type", "Type", 13f, 100);
		AddTextColumn(grid, "ElementId", "Element ID", 11f, 90);
		AddTextColumn(grid, "ReviewNote", "Review note", 28f, 150);
		AddTextColumn(grid, "Category", "Category", 17f, 110);
		panel.Controls.Add(grid);
		grid.BringToFront();
		return new Attachment
		{
			Host = panel,
			Grid = grid
		};
	}

	private static void AddTextColumn(DataGridView grid, string name, string header, float weight, int minWidth)
	{
		grid.Columns.Add(new DataGridViewTextBoxColumn
		{
			Name = name,
			HeaderText = header,
			FillWeight = weight,
			MinimumWidth = minWidth,
			ReadOnly = true,
			SortMode = DataGridViewColumnSortMode.NotSortable
		});
	}

	private static void SyncRows(CheckedListBox list, Attachment view)
	{
		if (list.IsDisposed || view.Grid.IsDisposed)
		{
			return;
		}
		try
		{
			bool flag = view.Grid.Rows.Count != list.Items.Count;
			if (!flag)
			{
				for (int i = 0; i < list.Items.Count; i++)
				{
					RowFields rowFields = ParseRow(list.GetItemText(list.Items[i]));
					DataGridViewRow dataGridViewRow = view.Grid.Rows[i];
					if (!string.Equals(Convert.ToString(dataGridViewRow.Cells[1].Value), rowFields.Name, StringComparison.Ordinal) || !string.Equals(Convert.ToString(dataGridViewRow.Cells[2].Value), rowFields.Type, StringComparison.Ordinal) || !string.Equals(Convert.ToString(dataGridViewRow.Cells[3].Value), rowFields.Id, StringComparison.Ordinal) || !string.Equals(Convert.ToString(dataGridViewRow.Cells[5].Value), rowFields.Category, StringComparison.Ordinal))
					{
						flag = true;
						break;
					}
				}
			}
			view.Syncing = true;
			if (flag)
			{
				view.Grid.Rows.Clear();
				for (int j = 0; j < list.Items.Count; j++)
				{
					AddRow(list, view.Grid, j);
				}
				return;
			}
			for (int k = 0; k < list.Items.Count; k++)
			{
				bool itemChecked = list.GetItemChecked(k);
				if (!object.Equals(view.Grid.Rows[k].Cells[0].Value, itemChecked))
				{
					view.Grid.Rows[k].Cells[0].Value = itemChecked;
				}
			}
		}
		catch
		{
		}
		finally
		{
			view.Syncing = false;
		}
	}

	private static void AddRow(CheckedListBox list, DataGridView grid, int index)
	{
		RowFields rowFields = ParseRow(list.GetItemText(list.Items[index]));
		int index2 = grid.Rows.Add(list.GetItemChecked(index), rowFields.Name, rowFields.Type, rowFields.Id, "Revit reports unused", rowFields.Category);
		grid.Rows[index2].Tag = index;
	}

	private static void SetGridCheck(Attachment view, int index, bool check)
	{
		if (view.Grid.IsDisposed || index < 0 || index >= view.Grid.Rows.Count)
		{
			return;
		}
		try
		{
			view.Syncing = true;
			view.Grid.Rows[index].Cells[0].Value = check;
		}
		catch
		{
		}
		finally
		{
			view.Syncing = false;
		}
	}

	private static void ApplyChecks(CheckedListBox list, Attachment view, IEnumerable<int> indices, bool check)
	{
		int[] array = indices.Where((int num3) => num3 >= 0 && num3 < list.Items.Count && num3 < view.Grid.Rows.Count).Distinct().ToArray();
		try
		{
			view.Syncing = true;
			int[] array2 = array;
			foreach (int index in array2)
			{
				if (!object.Equals(view.Grid.Rows[index].Cells[0].Value, check))
				{
					view.Grid.Rows[index].Cells[0].Value = check;
				}
			}
			int[] array3 = array;
			foreach (int index2 in array3)
			{
				if (list.GetItemChecked(index2) != check)
				{
					list.SetItemChecked(index2, check);
				}
			}
		}
		catch
		{
		}
		finally
		{
			view.Syncing = false;
		}
	}

	private static RowFields ParseRow(string text)
	{
		text = text ?? "";
		string category = "";
		string text2 = text;
		string text3 = "";
		string id = "";
		int num = text.IndexOf('|');
		if (num >= 0)
		{
			category = text.Substring(0, num).Trim();
			text2 = text.Substring(num + 1).Trim();
		}
		int num2 = text2.IndexOf('—');
		if (num2 >= 0)
		{
			text3 = text2.Substring(num2 + 1).Trim();
			text2 = text2.Substring(0, num2).Trim();
		}
		int num3 = text3.LastIndexOf('[');
		int num4 = text3.LastIndexOf(']');
		if (num3 >= 0 && num4 > num3)
		{
			id = text3.Substring(num3 + 1, num4 - num3 - 1).Trim();
			text3 = text3.Substring(0, num3).Trim();
		}
		else
		{
			num3 = text2.LastIndexOf('[');
			num4 = text2.LastIndexOf(']');
			if (num3 >= 0 && num4 > num3)
			{
				id = text2.Substring(num3 + 1, num4 - num3 - 1).Trim();
				text2 = text2.Substring(0, num3).Trim();
			}
		}
		return new RowFields
		{
			Name = text2,
			Type = ReviewGridPerformance.FormatViewTypeName(text3),
			Id = id,
			Category = category
		};
	}

	private static IEnumerable<Control> All(Control root)
	{
		if (root == null)
		{
			yield break;
		}
		foreach (Control child in root.Controls)
		{
			yield return child;
			foreach (Control item in All(child))
			{
				yield return item;
			}
		}
	}
}
