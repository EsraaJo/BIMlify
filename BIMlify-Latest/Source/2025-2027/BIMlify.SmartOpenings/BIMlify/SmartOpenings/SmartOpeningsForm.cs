using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using BIMlify.CleanerUi;

namespace BIMlify.SmartOpenings;

internal sealed class SmartOpeningsForm : UserControl
{
	private sealed class OpeningEditGrid : DataGridView
	{
		private DataGridViewRow[] mouseSelection;

		private int mouseRow = -1;

		internal DataGridViewRow[] EditRows { get; private set; } = Array.Empty<DataGridViewRow>();

		private bool CanBatch(int column)
		{
			return !Columns[column].ReadOnly;
		}

		protected override void OnMouseDown(MouseEventArgs e)
		{
			HitTestInfo hitTestInfo = HitTest(e.X, e.Y);
			mouseRow = -1;
			mouseSelection = null;
			if (e.Button == MouseButtons.Left && Control.ModifierKeys == Keys.None && hitTestInfo.RowIndex >= 0 && hitTestInfo.ColumnIndex >= 0 && CanBatch(hitTestInfo.ColumnIndex) && Rows[hitTestInfo.RowIndex].Selected && SelectedRows.Count > 1)
			{
				mouseRow = hitTestInfo.RowIndex;
				mouseSelection = SelectedRows.Cast<DataGridViewRow>().ToArray();
			}
			DataGridViewRow[] array = mouseSelection;
			base.OnMouseDown(e);
			if (array != null)
			{
				DataGridViewRow[] array2 = array;
				foreach (DataGridViewRow dataGridViewRow in array2)
				{
					dataGridViewRow.Selected = true;
				}
			}
		}

		protected override void OnCellBeginEdit(DataGridViewCellCancelEventArgs e)
		{
			EditRows = ((!CanBatch(e.ColumnIndex)) ? Array.Empty<DataGridViewRow>() : (((mouseRow == e.RowIndex) ? mouseSelection : null) ?? (Rows[e.RowIndex].Selected ? SelectedRows.Cast<DataGridViewRow>().ToArray() : Array.Empty<DataGridViewRow>())));
			mouseRow = -1;
			mouseSelection = null;
			base.OnCellBeginEdit(e);
		}

		protected override void OnCellEndEdit(DataGridViewCellEventArgs e)
		{
			base.OnCellEndEdit(e);
			EditRows = Array.Empty<DataGridViewRow>();
		}
	}

	private readonly OpeningsEvent handler;

	private readonly ToolTip statusTip = new ToolTip
	{
		AutoPopDelay = 20000,
		InitialDelay = 350
	};

	private readonly DataGridView mepPreview;

	private readonly DataGridView structPreview;

	private readonly DataGridView linkedPreview;

	private readonly Dictionary<DataGridView, ComboBox> openingShapeFilters = new Dictionary<DataGridView, ComboBox>();

	private readonly ComboBox copySource = new ComboBox();

	private readonly NumericUpDown mepClearance = new NumericUpDown();

	private readonly NumericUpDown structClearance = new NumericUpDown();

	private readonly NumericUpDown width = new NumericUpDown();

	private readonly NumericUpDown height = new NumericUpDown();

	private readonly ComboBox mepShape = new ComboBox();

	private readonly ComboBox structShape = new ComboBox();

	private readonly ComboBox mepSource = new ComboBox();

	private readonly ComboBox structSource = new ComboBox();

	private readonly Button create;

	private Button locateButton;

	private Button cancelAuto;

	private bool updatingRows;

	private readonly Label status = new CenteredFooterStatus
	{
		Text = "Choose MEP openings or structural openings to begin.",
		Font = new Font("Segoe UI", 8f)
	};

	private readonly TabControl tabs;

	internal double ClearanceMm = 50.0;

	internal double WidthMm = 300.0;

	internal double HeightMm = 300.0;

	internal string Shape = "Auto by service";

	internal long SelectedCopyLinkId => (copySource.SelectedItem as OpeningSource)?.LinkInstanceId ?? 0;

	internal long SelectedSourceLinkId => ((tabs.SelectedIndex == 1) ? (structSource.SelectedItem as OpeningSource) : (mepSource.SelectedItem as OpeningSource))?.LinkInstanceId ?? 0;

	internal void SetAutoBusy(bool value)
	{
		if (cancelAuto != null)
		{
			cancelAuto.Visible = value;
		}
		DataGridView[] array = new DataGridView[3] { mepPreview, structPreview, linkedPreview };
		foreach (DataGridView dataGridView in array)
		{
			if (dataGridView != null)
			{
				dataGridView.ReadOnly = value;
			}
		}
		if (create != null)
		{
			create.Enabled = !value && new DataGridView[3] { mepPreview, structPreview, linkedPreview }.Any((DataGridView grid) => grid != null && grid.Rows.Count > 0);
		}
	}

	internal SmartOpeningsForm(UIDocument ui)
	{
		mepPreview = MakePreview();
		structPreview = MakePreview();
		linkedPreview = MakePreview();
		Text = "BIMlify — Smart Openings";
		Dock = DockStyle.Fill;
		Font = new Font("Segoe UI", 9f);
		BackColor = Color.FromArgb(238, 241, 245);
		AutoScaleMode = AutoScaleMode.Dpi;
		tabs = new TabControl
		{
			Dock = DockStyle.Fill,
			Padding = new System.Drawing.Point(14, 5),
			Font = new Font("Segoe UI", 9f),
			BackColor = Color.FromArgb(238, 241, 245)
		};
		TabPage tabPage = new TabPage("MEP openings")
		{
			BackColor = Color.FromArgb(238, 241, 245),
			Padding = new Padding(8)
		};
		TabPage tabPage2 = new TabPage("Structural openings")
		{
			BackColor = Color.FromArgb(238, 241, 245),
			Padding = new Padding(8)
		};
		tabs.TabPages.Add(tabPage);
		tabs.TabPages.Add(tabPage2);
		TabPage tabPage3 = new TabPage("Copy from Link")
		{
			BackColor = Color.FromArgb(238, 241, 245),
			Padding = new Padding(8)
		};
		Panel copyHeader = new Panel
		{
			Dock = DockStyle.Top,
			Height = 98,
			BackColor = Color.White
		};
		copyHeader.Controls.Add(new Label
		{
			Text = "Choose a link to copy its existing rectangular and circular openings once into matching hosts in this project.",
			Left = 12,
			Top = 10,
			Width = 860,
			Height = 30,
			Font = new Font("Segoe UI", 8f)
		});
		ConfigureSources(ui.Document, copySource);
		OpeningSource[] array = (from OpeningSource item in copySource.Items
			where item.LinkInstanceId <= 0
			select item).ToArray();
		foreach (OpeningSource value in array)
		{
			copySource.Items.Remove(value);
		}
		if (copySource.Items.Count > 0)
		{
			copySource.SelectedIndex = 0;
		}
		copySource.SetBounds(12, 46, 450, 28);
		copyHeader.Controls.Add(copySource);
		Button previewLink = MakeButton("Copy", 140, primary: true);
		previewLink.SetBounds(copySource.Right + 12, 44, 140, 30);
		copyHeader.Controls.Add(previewLink);
		tabPage3.Controls.Add(linkedPreview);
		Label description = new Label
		{
			Text = "Review copied openings from the selected link, or filter the list by shape.",
			Height = 38,
			Padding = new Padding(12, 7, 8, 0),
			ForeColor = Color.FromArgb(78, 85, 92),
			Font = new Font("Segoe UI", 8f)
		};
		tabPage3.Controls.Add(CreateShapeFilterBar(linkedPreview, description));
		tabPage3.Controls.Add(copyHeader);
		tabs.TabPages.Add(tabPage3);
		Button inspectLink = MakeButton("Preview Openings", 140, primary: true);
		inspectLink.SetBounds(previewLink.Right + 12, previewLink.Top, 140, 30);
		copyHeader.Controls.Add(inspectLink);
		copyHeader.Resize += (object sender, EventArgs args) =>
		{
			int num2 = Math.Max(450, copyHeader.ClientSize.Width - 12 - 12 - 280 - 24);
			copySource.SetBounds(12, 46, num2, 28);
			previewLink.SetBounds(copySource.Right + 12, 44, 140, 30);
			inspectLink.SetBounds(previewLink.Right + 12, 44, 140, 30);
		};
		inspectLink.Click += (object sender, EventArgs args) =>
		{
			handler.Request("inspect-link");
		};
		Panel panel = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 48,
			BackColor = Color.White
		};
		AddOpeningSelectionButtons(panel, linkedPreview, 12, 8, primaryDelete: true);
		tabPage3.Controls.Add(panel);
		previewLink.Click += (object sender, EventArgs args) =>
		{
			handler.Request("copy-link");
		};
		tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
		tabs.SizeMode = TabSizeMode.Fixed;
		tabs.ItemSize = new Size(170, 30);
		tabs.DrawItem += (object s, DrawItemEventArgs e) =>
		{
			if (e.Index >= 0 && e.Index < tabs.TabPages.Count)
			{
				e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
				bool flag = e.Index == tabs.SelectedIndex;
				using (SolidBrush brush = new SolidBrush(flag ? Color.FromArgb(247, 247, 245) : Color.FromArgb(216, 221, 227)))
				{
					e.Graphics.FillRectangle(brush, e.Bounds);
				}
				using (Font font2 = new Font("Segoe UI", 9f, flag ? FontStyle.Bold : FontStyle.Regular))
				{
					TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, font2, e.Bounds, Color.FromArgb(78, 85, 92), TextFormatFlags.EndEllipsis | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
				}
				using (Pen pen = new Pen(Color.FromArgb(185, 185, 185), 1f))
				{
					e.Graphics.DrawRectangle(pen, e.Bounds.Left, e.Bounds.Top, e.Bounds.Width - 1, e.Bounds.Height - 1);
				}
				if (flag)
				{
					using (Pen pen2 = new Pen(Color.FromArgb(198, 151, 42), 3f))
					{
						e.Graphics.DrawLine(pen2, e.Bounds.Left + 2, e.Bounds.Bottom - 2, e.Bounds.Right - 3, e.Bounds.Bottom - 2);
					}
				}
			}
		};
		tabs.SelectedIndexChanged += (object s, EventArgs e) =>
		{
			tabs.Invalidate();
		};
		ConfigureCombo(mepShape, "Auto by service", "Circular", "Rectangular");
		ConfigureCombo(structShape, "Rectangular", "Circular");
		ConfigureNumber(mepClearance, 0m, 500m, 50m);
		ConfigureNumber(structClearance, 0m, 500m, 50m);
		ConfigureNumber(width, 50m, 10000m, 300m);
		ConfigureNumber(height, 50m, 10000m, 300m);
		ConfigureSources(ui.Document, mepSource);
		ConfigureSources(ui.Document, structSource);
		Font font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
		mepSource.Font = font;
		mepShape.Font = font;
		structSource.Font = font;
		structShape.Font = font;
		Panel mepOptions = new Panel
		{
			Dock = DockStyle.Top,
			Height = 92,
			BackColor = Color.White,
			Padding = Padding.Empty
		};
		Color white = Color.White;
		Color foreColor = Color.FromArgb(49, 82, 111);
		Label mepSourceLabel = new Label
		{
			Text = "Service source",
			AutoSize = false,
			Height = 28,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white,
			ForeColor = foreColor
		};
		Label mepShapeLabel = new Label
		{
			Text = "Shape",
			AutoSize = false,
			Height = 36,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white,
			ForeColor = foreColor
		};
		Label mepClearanceLabel = new Label
		{
			Text = "Clearance (mm)",
			AutoSize = false,
			Height = 36,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white,
			ForeColor = foreColor
		};
		mepOptions.Controls.AddRange(new Control[6] { mepSourceLabel, mepSource, mepShapeLabel, mepShape, mepClearanceLabel, mepClearance });
		Action layoutMepOptions = () =>
		{
			int num2 = Math.Max(400, mepOptions.ClientSize.Width - 24);
			int num3 = 98;
			int num4 = num3;
			int num5 = 112;
			int num6 = 84;
			int num7 = 12;
			int val = Math.Max(180, num2 - num4 - num5 - num6 - num7 * 3);
			int num8 = Math.Max(180, Math.Min(520, val));
			int num9 = 12;
			mepSourceLabel.SetBounds(num9, 12, num3, 28);
			mepSource.SetBounds(num9 + num3 + num7, 12, num8, 28);
			mepShapeLabel.SetBounds(num9, 49, num4, 36);
			num9 += num4 + num7;
			mepShape.SetBounds(num9, 53, num8, 28);
			num9 += num8 + num7;
			mepClearanceLabel.SetBounds(num9, 49, num5, 36);
			num9 += num5 + 4;
			mepClearance.SetBounds(num9, 53, num6, 28);
		};
		layoutMepOptions();
		mepOptions.Resize += (object s, EventArgs e) =>
		{
			layoutMepOptions();
		};
		Label description2 = new Label
		{
			Text = "Create matched openings automatically from the selected service source.",
			Dock = DockStyle.Top,
			Height = 38,
			Padding = new Padding(12, 7, 8, 0),
			ForeColor = Color.FromArgb(78, 85, 92),
			Font = new Font("Segoe UI", 8f)
		};
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 48,
			BackColor = Color.White
		};
		Button button = MakeButton("Auto-create all openings", 210, primary: true);
		button.SetBounds(12, 8, 210, 32);
		panel2.Controls.Add(button);
		AddOpeningSelectionButtons(panel2, mepPreview, 234, 8);
		tabPage.Controls.Add(mepPreview);
		tabPage.Controls.Add(panel2);
		tabPage.Controls.Add(CreateShapeFilterBar(mepPreview, description2));
		tabPage.Controls.Add(mepOptions);
		Panel structOptions = new Panel
		{
			Dock = DockStyle.Top,
			Height = 92,
			BackColor = Color.White,
			Padding = Padding.Empty
		};
		Color white2 = Color.White;
		Color foreColor2 = Color.FromArgb(49, 82, 111);
		Label structSourceLabel = new Label
		{
			Text = "Service source",
			AutoSize = false,
			Height = 28,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white2,
			ForeColor = foreColor2
		};
		Label structShapeLabel = new Label
		{
			Text = "Shape",
			AutoSize = false,
			Height = 36,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white2,
			ForeColor = foreColor2
		};
		Label widthLabel = new Label
		{
			Text = "Width / diameter (mm)",
			AutoSize = false,
			Height = 36,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white2,
			ForeColor = foreColor2
		};
		Label heightLabel = new Label
		{
			Text = "Height (mm)",
			AutoSize = false,
			Height = 36,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white2,
			ForeColor = foreColor2
		};
		Label structClearanceLabel = new Label
		{
			Text = "Clearance (mm)",
			AutoSize = false,
			Height = 36,
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleLeft,
			BackColor = white2,
			ForeColor = foreColor2
		};
		structOptions.Controls.AddRange(new Control[10] { structSourceLabel, structSource, structShapeLabel, structShape, widthLabel, width, heightLabel, height, structClearanceLabel, structClearance });
		Action layoutStructOptions = () =>
		{
			int num2 = Math.Max(400, structOptions.ClientSize.Width - 24);
			structSourceLabel.SetBounds(12, 12, 98, 28);
			structSource.SetBounds(122, 12, Math.Max(220, Math.Min(520, num2 - 110)), 28);
			int num3 = 98;
			int num4 = 120;
			int num5 = 160;
			int num6 = 70;
			int num7 = 100;
			int num8 = 70;
			int num9 = 112;
			int num10 = 70;
			int num11 = num3 + num4 + num5 + num6 + num7 + num8 + num9 + num10;
			int num12 = Math.Max(4, (num2 - num11) / 7);
			int num13 = 12;
			structShapeLabel.SetBounds(num13, 49, num3, 36);
			structShape.SetBounds(122, 53, num4, 28);
			num13 = 122 + num4 + num12;
			widthLabel.SetBounds(num13, 49, num5, 36);
			num13 += num5 + num12;
			width.SetBounds(num13, 53, num6, 28);
			num13 += num6 + num12;
			heightLabel.SetBounds(num13, 49, num7, 36);
			num13 += num7 + num12;
			height.SetBounds(num13, 53, num8, 28);
			num13 += num8 + num12;
			structClearanceLabel.SetBounds(num13, 49, num9, 36);
			num13 += num9 + 4;
			structClearance.SetBounds(num13, 53, num10, 28);
		};
		layoutStructOptions();
		structOptions.Resize += (object s, EventArgs e) =>
		{
			layoutStructOptions();
		};
		Label description3 = new Label
		{
			Text = "Create structural openings automatically from the selected service source. Save Changes applies later edits.",
			Dock = DockStyle.Top,
			Height = 38,
			Padding = new Padding(12, 7, 8, 0),
			ForeColor = Color.FromArgb(78, 85, 92),
			Font = new Font("Segoe UI", 8f)
		};
		Panel panel3 = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 48,
			BackColor = Color.White
		};
		Button button2 = MakeButton("Auto-create all openings", 210, primary: true);
		button2.SetBounds(12, 8, 210, 32);
		panel3.Controls.Add(button2);
		AddOpeningSelectionButtons(panel3, structPreview, 234, 8);
		tabPage2.Controls.Add(structPreview);
		tabPage2.Controls.Add(panel3);
		tabPage2.Controls.Add(CreateShapeFilterBar(structPreview, description3));
		tabPage2.Controls.Add(structOptions);
		Panel header = new Panel
		{
			Dock = DockStyle.Top,
			Height = 128,
			BackColor = Color.FromArgb(247, 247, 245),
			Padding = new Padding(18, 9, 4, 9)
		};
		Label title = new Label
		{
			Text = "Smart Openings",
			AutoSize = false,
			Bounds = new Rectangle(18, 12, 650, 24),
			Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
			ForeColor = Color.FromArgb(78, 85, 92),
			BackColor = header.BackColor,
			TextAlign = ContentAlignment.MiddleLeft,
			Padding = Padding.Empty
		};
		Label subtitle = new Label
		{
			Text = "Preview and create MEP and structural openings in your model.",
			AutoSize = false,
			Bounds = new Rectangle(18, 39, 680, 52),
			Font = new Font("Segoe UI", 8f),
			ForeColor = Color.FromArgb(102, 109, 118),
			BackColor = header.BackColor,
			TextAlign = ContentAlignment.TopLeft,
			Padding = Padding.Empty
		};
		header.Controls.Add(title);
		header.Controls.Add(subtitle);
		AddBrandLockup(header);
		AddSharedHeaderAccent(header);
		header.Resize += (object s, EventArgs e) =>
		{
			int num2 = Math.Max(300, header.ClientSize.Width - 240);
			title.Width = num2;
			subtitle.Width = num2;
		};
		Button button3 = MakeButton("Close", 92);
		create = MakeButton("Save Changes", 116, primary: true);
		create.Enabled = false;
		Button locate = MakeButton("Locate Elements", 122);
		locateButton = locate;
		locate.Enabled = false;
		Button button4 = MakeButton("Refresh", 92, primary: true);
		Button button5 = MakeButton("Export CSV", 104, primary: true);
		Button button6 = MakeButton("Revert Changes", 122);
		button6.Click += (object sender, EventArgs args) =>
		{
			handler.Request("revert");
		};
		cancelAuto = MakeButton("Cancel operation", 140, primary: true);
		cancelAuto.Visible = false;
		Panel value2 = CreateSharedFooter(status, cancelAuto, button6, button4, button5, locate, create, button3);
		button4.Click += (object sender, EventArgs args) =>
		{
			handler.Request("refresh");
		};
		button5.Click += (object sender, EventArgs args) =>
		{
			ExportOpeningsCsv();
		};
		Panel panel4 = new Panel
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(14, 12, 14, 5),
			BackColor = Color.FromArgb(238, 241, 245)
		};
		panel4.Controls.Add(tabs);
		Controls.Add(panel4);
		Controls.Add(value2);
		Controls.Add(header);
		button3.Click += (object s, EventArgs e) =>
		{
			FindForm()?.Close();
		};
		DashboardEnhancements.ApplyLightGoldDropdowns(this);
		handler = new OpeningsEvent(this, ui.Document);
		handler.AttachUndoSync(ui.Application);
		cancelAuto.Click += (object sender, EventArgs args) =>
		{
			handler.Request("cancel-auto");
		};
		Timer linkTimer = new Timer
		{
			Interval = 250
		};
		copySource.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			linkTimer.Stop();
			if (SelectedCopyLinkId > 0)
			{
				ShowAfterAction("Reading openings from the selected link…");
				linkTimer.Start();
			}
		};
		linkTimer.Tick += (object sender, EventArgs args) =>
		{
			linkTimer.Stop();
			handler.Request("copy-link");
		};
		Disposed += (object sender, EventArgs args) =>
		{
			linkTimer.Stop();
			linkTimer.Dispose();
		};
		bool initialized = false;
		HandleCreated += (object sender, EventArgs args) =>
		{
			if (!initialized)
			{
				initialized = true;
				BeginInvoke((Action)(() =>
				{
					handler.Request("refresh");
				}));
			}
		};
		Func<DataGridView> activeGrid = () => (tabs.SelectedIndex == 2) ? linkedPreview : ((tabs.SelectedIndex == 1) ? structPreview : mepPreview);
		Action updateLocate = () =>
		{
			locate.Enabled = activeGrid().SelectedRows.Cast<DataGridViewRow>().Any((DataGridViewRow row) => row.Tag is OpeningCandidate openingCandidate && openingCandidate.CreatedOpeningId != (ElementId)null);
		};
		locate.Click += (object sender, EventArgs args) =>
		{
			List<ElementId> list = (from DataGridViewRow row in activeGrid().SelectedRows
				select row.Tag as OpeningCandidate into candidate
				where candidate?.CreatedOpeningId != (ElementId)null
				select candidate.CreatedOpeningId).Distinct().ToList();
			if (list.Count > 0)
			{
				handler.Request("locate", list[0], list);
			}
			else
			{
				ShowAfterAction("Select one or more saved openings in the table first.");
			}
		};
		mepPreview.SelectionChanged += (object sender, EventArgs args) =>
		{
			updateLocate();
		};
		structPreview.SelectionChanged += (object sender, EventArgs args) =>
		{
			updateLocate();
		};
		linkedPreview.SelectionChanged += (object sender, EventArgs args) =>
		{
			updateLocate();
		};
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			updateLocate();
		};
		mepPreview.CellDoubleClick += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (args.ColumnIndex >= 0 && mepPreview.Columns[args.ColumnIndex].ReadOnly)
			{
				LocateOpening(mepPreview, args.RowIndex);
			}
		};
		structPreview.CellDoubleClick += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (args.ColumnIndex >= 0 && structPreview.Columns[args.ColumnIndex].ReadOnly)
			{
				LocateOpening(structPreview, args.RowIndex);
			}
		};
		linkedPreview.CellDoubleClick += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (args.ColumnIndex >= 0 && linkedPreview.Columns[args.ColumnIndex].ReadOnly)
			{
				LocateOpening(linkedPreview, args.RowIndex);
			}
		};
		button.Click += (object sender, EventArgs args) =>
		{
			ClearanceMm = (double)mepClearance.Value;
			Shape = mepShape.Text;
			handler.Request("auto-save");
		};
		button2.Click += (object sender, EventArgs args) =>
		{
			ClearanceMm = (double)structClearance.Value;
			Shape = structShape.Text;
			handler.Request("auto-save-structural");
		};
		create.Click += (object sender, EventArgs args) =>
		{
			DataGridView[] array2 = new DataGridView[3] { mepPreview, structPreview, linkedPreview };
			foreach (DataGridView dataGridView in array2)
			{
				if (!dataGridView.EndEdit())
				{
					ShowAfterAction("Correct the highlighted opening dimension before saving.");
					return;
				}
				foreach (DataGridViewRow item in (IEnumerable)dataGridView.Rows)
				{
					if (item.Tag is OpeningCandidate openingCandidate)
					{
						string text = Convert.ToString(item.Cells["EditShape"].Value);
						if (text == "Circular" || text == "Square" || text == "Rectangular")
						{
							openingCandidate.PendingShape = ((text == openingCandidate.ShapeName && !openingCandidate.RequiresEditableProperties) ? null : text);
						}
						if (double.TryParse(Convert.ToString(item.Cells["WidthMm"].Value), out var result) && result > 0.0)
						{
							openingCandidate.PendingWidth = ((Math.Abs(result / 304.8 - openingCandidate.Width) > 0.00032808398950131233) ? new double?(result / 304.8) : ((double?)null));
						}
						if (double.TryParse(Convert.ToString(item.Cells["HeightMm"].Value), out var result2) && result2 > 0.0)
						{
							openingCandidate.PendingHeight = ((Math.Abs(result2 / 304.8 - openingCandidate.Height) > 0.00032808398950131233) ? new double?(result2 / 304.8) : ((double?)null));
						}
					}
				}
			}
			ShowAfterAction("Save Changes requested. Waiting for Revit…");
			handler.Request("create");
		};
		Disposed += (object s, EventArgs e) =>
		{
			handler.Dispose();
			statusTip.Dispose();
		};
	}

	private static void ConfigureSources(Document document, ComboBox combo)
	{
		//IL_0069: Unknown result type (might be due to invalid IL or missing references)
		combo.DropDownStyle = ComboBoxStyle.DropDownList;
		combo.Font = new Font("Segoe UI", 8.5f);
		combo.Items.Add(new OpeningSource
		{
			Name = "Select a service source model…",
			LinkInstanceId = 0L
		});
		combo.Items.Add(new OpeningSource
		{
			Name = "Host model",
			LinkInstanceId = -1L
		});
		foreach (RevitLinkInstance item in ((IEnumerable)new FilteredElementCollector(document).OfClass(typeof(RevitLinkInstance))).Cast<RevitLinkInstance>())
		{
			try
			{
				if (item.GetLinkDocument() != null)
				{
					combo.Items.Add(new OpeningSource
					{
						Name = ((Element)item).Name + " [" + ((Element)item).Id.Value + "]",
						LinkInstanceId = ((Element)item).Id.Value
					});
				}
			}
			catch
			{
			}
		}
		combo.SelectedIndex = 0;
	}

	private void AddSharedHeaderAccent(Control header)
	{
		try
		{
			((from a in AppDomain.CurrentDomain.GetAssemblies()
				select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null)?.GetMethod("AddYellowPanelAccent", BindingFlags.Static | BindingFlags.NonPublic))?.Invoke(null, new object[3]
			{
				header,
				Color.FromArgb(198, 151, 42),
				false
			});
		}
		catch
		{
		}
	}

	private void AddBrandLockup(Control header)
	{
		try
		{
			if (((from a in AppDomain.CurrentDomain.GetAssemblies()
				select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null)?.GetMethod("CreateBrandLockup", BindingFlags.Static | BindingFlags.NonPublic))?.Invoke(null, new object[2] { header.BackColor, null }) is Control value)
			{
				header.Controls.Add(value);
			}
		}
		catch
		{
		}
	}

	private static Panel CreateSharedFooter(Label message, params Button[] buttons)
	{
		Panel footer = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 64,
			BackColor = Color.FromArgb(216, 221, 227)
		};
		message.AutoSize = false;
		message.Padding = Padding.Empty;
		message.RightToLeft = RightToLeft.No;
		message.AutoEllipsis = true;
		message.Name = "BIMlifyOpeningFooterStatus";
		FooterLayoutSupport.ApplyStatusStyle(message);
		footer.Controls.Add(message);
		Button[] array = buttons;
		foreach (Button value in array)
		{
			footer.Controls.Add(value);
		}
		Button[] array2 = buttons;
		foreach (Button button in array2)
		{
			button.VisibleChanged += (object sender, EventArgs args) =>
			{
				LayoutFooter();
			};
		}
		footer.Resize += (object sender, EventArgs args) =>
		{
			LayoutFooter();
		};
		LayoutFooter();
		return footer;
		void LayoutFooter()
		{
			int num = footer.ClientSize.Width - 18;
			Button[] array3 = buttons.Where((Button button3) => button3.Visible).ToArray();
			for (int num2 = array3.Length - 1; num2 >= 0; num2--)
			{
				Button button2 = array3[num2];
				button2.SetBounds(num - button2.Width, (footer.ClientSize.Height - 30) / 2, button2.Width, 30);
				num = button2.Left - 12;
			}
			message.SetBounds(18, 4, Math.Max(100, num - 28), footer.ClientSize.Height - 8);
		}
	}

	private void ExportOpeningsCsv()
	{
		using (SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			Title = "Export project openings",
			Filter = "CSV files (*.csv)|*.csv",
			FileName = "BIMlify-Openings.csv",
			AddExtension = true,
			DefaultExt = "csv"
		})
		{
			if (saveFileDialog.ShowDialog(FindForm()) != DialogResult.OK)
			{
				return;
			}
			try
			{
				List<string> list = new List<string> { "Opening ID,Host ID,Workflow,Shape,Width mm,Height mm,State,Created UTC,Description" };
				foreach (OpeningCandidate item in from row in mepPreview.Rows.Cast<DataGridViewRow>().Concat(structPreview.Rows.Cast<DataGridViewRow>()).Concat(linkedPreview.Rows.Cast<DataGridViewRow>())
					select row.Tag as OpeningCandidate into item
					where item != null
					select item)
				{
					string[] array = new string[9];
					ElementId createdOpeningId = item.CreatedOpeningId;
					array[0] = ((createdOpeningId != null) ? createdOpeningId.Value.ToString() : null) ?? "";
					array[1] = item.HostId.Value.ToString();
					array[2] = item.PreviewTab;
					array[3] = item.ShapeName;
					array[4] = (item.Width * 304.8).ToString("0.###", CultureInfo.InvariantCulture);
					array[5] = (item.Height * 304.8).ToString("0.###", CultureInfo.InvariantCulture);
					ref string reference = ref array[6];
					string obj;
					if (item.CreatedOpeningId == (ElementId)null)
					{
						obj = "Pending";
					}
					else
					{
						obj = (item.NewThisSession ? "New" : "Existing");
					}
					reference = obj;
					array[7] = item.CreatedUtc ?? "";
					array[8] = item.Summary;
					list.Add(string.Join(",", array.Select(Quote)));
				}
				File.WriteAllLines(saveFileDialog.FileName, list, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
				ShowAfterAction("Exported " + (list.Count - 1) + " opening(s) to " + saveFileDialog.FileName);
				ExportCompletion.Show(FindForm(), "Exported " + (list.Count - 1) + " openings to " + saveFileDialog.FileName, Path.GetDirectoryName(saveFileDialog.FileName), new List<string> { saveFileDialog.FileName });
			}
			catch (Exception ex)
			{
				ShowAfterAction("CSV export failed: " + ex.Message);
			}
		}
		static string Quote(string value)
		{
			return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
		}
	}

	private void AddOpeningSelectionButtons(Panel panel, DataGridView grid, int left, int top, bool primaryDelete = false)
	{
		Button button = MakeButton("Select All", 94, primary: true);
		button.SetBounds(left, top, 94, 30);
		button.Click += (object sender, EventArgs args) =>
		{
			if (!grid.EndEdit())
			{
				return;
			}
			foreach (DataGridViewRow item in (IEnumerable)grid.Rows)
			{
				if (item.Visible && !item.Selected)
				{
					item.Selected = true;
				}
			}
		};
		Button button2 = MakeButton("Clear Selection", 116);
		button2.SetBounds(button.Right + 12, top, 116, 30);
		button2.Click += (object sender, EventArgs args) =>
		{
			grid.ClearSelection();
		};
		panel.Controls.Add(button);
		panel.Controls.Add(button2);
		AddDeleteButton(panel, grid, button2.Right + 12, top, primaryDelete);
	}

	private void AddDeleteButton(Panel panel, DataGridView grid, int left, int top, bool primary = false)
	{
		Button button = MakeButton("Delete Selected", 140, primary);
		if (!primary)
		{
			button.Name = "BIMlifyOpeningDeleteSelected";
		}
		if (!primary && button.GetType() == typeof(Button))
		{
			button.BackColor = Color.FromArgb(232, 236, 240);
			button.FlatAppearance.MouseOverBackColor = Color.FromArgb(240, 243, 246);
		}
		button.SetBounds(left, top, 140, 30);
		panel.Controls.Add(button);
		button.Click += (object sender, EventArgs args) =>
		{
			List<ElementId> list = (from DataGridViewRow row in grid.SelectedRows
				select row.Tag as OpeningCandidate into item
				where item?.CreatedOpeningId != (ElementId)null
				select item.CreatedOpeningId).Distinct().ToList();
			if (list.Count == 0)
			{
				ShowAfterAction("Select saved openings first. Use Ctrl/Shift for multiple rows, or Ctrl+A for all.");
			}
			else if (OperationNotice.Show(FindForm(), "Delete openings", "Delete " + list.Count + " selected BIMlify opening(s)? This changes the Revit model. Other openings and dependent model elements will be preserved.", confirm: true))
			{
				handler.Request("delete-selected", null, list);
			}
		};
	}

	private DataGridView MakePreview()
	{
		OpeningEditGrid grid = new OpeningEditGrid
		{
			MultiSelect = true,
			ReadOnly = false,
			AllowUserToAddRows = false,
			AllowUserToDeleteRows = false,
			RowHeadersVisible = false,
			SelectionMode = DataGridViewSelectionMode.FullRowSelect,
			AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
			Dock = DockStyle.Fill,
			BackgroundColor = Color.White
		};
		ReportGridStyle.Apply(grid);
		grid.Columns.Add("Opening", "Opening ID");
		grid.Columns.Add("Host", "Host ID");
		grid.Columns.Add(new DataGridViewComboBoxColumn
		{
			Name = "EditShape",
			HeaderText = "Change Shape",
			DataSource = new string[3] { "Square", "Circular", "Rectangular" },
			Width = 132,
			MinimumWidth = 132,
			AutoSizeMode = DataGridViewAutoSizeColumnMode.None
		});
		grid.Columns.Add("WidthMm", "Width / Ø mm");
		grid.Columns.Add("HeightMm", "Height mm");
		grid.Columns.Add("State", "State");
		grid.Columns.Add("Created", "Created");
		grid.Columns.Add("Summary", "Opening details");
		string[] array = new string[5] { "Opening", "Host", "State", "Created", "Summary" };
		foreach (string columnName in array)
		{
			grid.Columns[columnName].ReadOnly = true;
		}
		string[] array2 = new string[4] { "Opening", "Host", "WidthMm", "HeightMm" };
		foreach (string text in array2)
		{
			grid.Columns[text].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
			grid.Columns[text].Width = (text.EndsWith("Mm") ? 94 : 112);
		}
		DataGridViewColumn dataGridViewColumn = grid.Columns["State"];
		DataGridViewAutoSizeColumnMode autoSizeMode = (grid.Columns["Created"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None);
		dataGridViewColumn.AutoSizeMode = autoSizeMode;
		grid.Columns["State"].Width = 76;
		grid.Columns["Created"].Width = 126;
		grid.Columns["Summary"].MinimumWidth = 195;
		grid.Columns["Summary"].FillWeight = 340f;
		grid.CurrentCellDirtyStateChanged += (object sender, EventArgs args) =>
		{
			if (grid.IsCurrentCellDirty && grid.CurrentCell is DataGridViewComboBoxCell)
			{
				grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
			}
		};
		grid.CellValidating += (object sender, DataGridViewCellValidatingEventArgs args) =>
		{
			if (args.RowIndex >= 0 && (!(grid.Columns[args.ColumnIndex].Name != "WidthMm") || !(grid.Columns[args.ColumnIndex].Name != "HeightMm")) && (!double.TryParse(Convert.ToString(args.FormattedValue), out var result) || double.IsNaN(result) || double.IsInfinity(result) || result <= 0.0))
			{
				args.Cancel = true;
				ShowAfterAction("Enter a positive opening dimension in millimetres.");
			}
		};
		bool batchingEdits = false;
		grid.CellValueChanged += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (!updatingRows && args.RowIndex >= 0 && grid.Rows[args.RowIndex].Tag is OpeningCandidate openingCandidate)
			{
				string name = grid.Columns[args.ColumnIndex].Name;
				string text2 = Convert.ToString(grid.Rows[args.RowIndex].Cells[name].Value);
				if (name == "EditShape")
				{
					openingCandidate.PendingShape = ((text2 == openingCandidate.ShapeName) ? null : text2);
				}
				else
				{
					if ((!(name == "WidthMm") && !(name == "HeightMm")) || !double.TryParse(text2, out var result) || result <= 0.0 || double.IsInfinity(result) || double.IsNaN(result))
					{
						return;
					}
					string text3 = openingCandidate.PendingShape ?? openingCandidate.ShapeName;
					double num2 = result / 304.8;
					if (text3 == "Circular" || text3 == "Square")
					{
						openingCandidate.PendingWidth = ((Math.Abs(num2 - openingCandidate.Width) < 0.00032808398950131233 && openingCandidate.PendingShape == null) ? ((double?)null) : new double?(num2));
						openingCandidate.PendingHeight = null;
					}
					else if (name == "WidthMm")
					{
						openingCandidate.PendingWidth = ((Math.Abs(num2 - openingCandidate.Width) < 0.00032808398950131233) ? ((double?)null) : new double?(num2));
					}
					else
					{
						openingCandidate.PendingHeight = ((Math.Abs(num2 - openingCandidate.Height) < 0.00032808398950131233) ? ((double?)null) : new double?(num2));
					}
				}
				openingCandidate.SaveError = null;
				DataGridViewCell dataGridViewCell = grid.Rows[args.RowIndex].Cells["State"];
				string value = (openingCandidate.HasEdits ? "Modified" : (openingCandidate.NewThisSession ? "New" : "Existing"));
				dataGridViewCell.Value = value;
				grid.Rows[args.RowIndex].DefaultCellStyle.BackColor = (openingCandidate.HasEdits ? Color.FromArgb(232, 241, 252) : (openingCandidate.NewThisSession ? Color.FromArgb(231, 246, 233) : Color.FromArgb(251, 237, 237)));
				updatingRows = true;
				try
				{
					OpeningCandidate openingCandidate2 = openingCandidate.EditedCopy();
					grid.Rows[args.RowIndex].Cells["WidthMm"].Value = (openingCandidate2.Width * 304.8).ToString("0.###");
					grid.Rows[args.RowIndex].Cells["HeightMm"].Value = (openingCandidate2.Height * 304.8).ToString("0.###");
				}
				finally
				{
					updatingRows = false;
				}
				if (!batchingEdits)
				{
					if (grid.EditRows.Length > 1)
					{
						ApplySelectedOpeningEdit(name, text2, grid.EditRows, grid.Rows[args.RowIndex]);
					}
					else
					{
						create.Enabled = new DataGridView[3] { mepPreview, structPreview, linkedPreview }.Any((DataGridView view) => view != null && view.Rows.Count > 0);
						handler.PreviewEdit(openingCandidate.HasEdits ? openingCandidate : null);
						ShowAfterAction(openingCandidate.HasEdits ? "Proposed outline in Revit. Save Changes applies the cut." : "Original shape restored. No unsaved change remains on this opening.");
					}
				}
			}
		};
		grid.KeyDown += (object sender, KeyEventArgs args) =>
		{
			if (!grid.IsCurrentCellInEditMode && !grid.ReadOnly && (args.KeyCode == Keys.Back || (args.Control && args.KeyCode == Keys.Z)))
			{
				List<OpeningCandidate> list = (from DataGridViewRow row in grid.SelectedRows
					select row.Tag as OpeningCandidate into item
					where item != null
					select item).ToList();
				if (!list.Any((OpeningCandidate item) => item.CreatedOpeningId == (ElementId)null || item.HasEdits))
				{
					if (args.Control && args.KeyCode == Keys.Z && DashboardEnhancements.RequestToolUndo())
					{
						args.Handled = true;
						args.SuppressKeyPress = true;
					}
				}
				else
				{
					args.Handled = true;
					args.SuppressKeyPress = true;
					handler.RevertPendingRows(list);
				}
			}
		};
		ContextMenuStrip menu = new ContextMenuStrip();
		ToolStripMenuItem changeShape = new ToolStripMenuItem("Change Shape for Selected");
		string[] array3 = (string[])((DataGridViewComboBoxColumn)grid.Columns["EditShape"]).DataSource;
		string[] array4 = array3;
		foreach (string shape in array4)
		{
			changeShape.DropDownItems.Add(shape, null, (object sender, EventArgs args) =>
			{
				if (grid.EndEdit())
				{
					ApplySelectedOpeningEdit("EditShape", shape);
				}
			});
		}
		menu.Items.Add(changeShape);
		menu.Opening += (object sender, CancelEventArgs args) =>
		{
			changeShape.Enabled = !grid.ReadOnly && grid.SelectedRows.Cast<DataGridViewRow>().Any((DataGridViewRow row) => row.Visible && row.Tag is OpeningCandidate);
		};
		ToolStripItem enableProperties = menu.Items.Add("Enable editable Properties (Save Changes)");
		menu.Opening += (object sender, CancelEventArgs args) =>
		{
			enableProperties.Enabled = !grid.ReadOnly && grid.SelectedRows.Cast<DataGridViewRow>().Any((DataGridViewRow row) => row.Tag is OpeningCandidate openingCandidate && openingCandidate.CreatedOpeningId != (ElementId)null && !openingCandidate.PropertiesEditable);
		};
		enableProperties.Click += (object sender, EventArgs args) =>
		{
			int num2 = 0;
			foreach (DataGridViewRow item2 in grid.SelectedRows.Cast<DataGridViewRow>())
			{
				if (item2.Tag is OpeningCandidate openingCandidate && openingCandidate.CreatedOpeningId != (ElementId)null && !openingCandidate.PropertiesEditable)
				{
					openingCandidate.RequiresEditableProperties = true;
					openingCandidate.PendingShape = openingCandidate.PendingShape ?? openingCandidate.ShapeName;
					item2.Cells["State"].Value = "Modified";
					num2++;
				}
			}
			if (num2 > 0)
			{
				create.Enabled = true;
			}
			ShowAfterAction(num2 + " opening(s) staged for editable Properties. Save Changes upgrades their cutting family; Close leaves the original unchanged.");
		};
		grid.CellMouseDown += (object sender, DataGridViewCellMouseEventArgs args) =>
		{
			if (args.Button == MouseButtons.Right && args.RowIndex >= 0 && !grid.Rows[args.RowIndex].Selected)
			{
				grid.ClearSelection();
				grid.Rows[args.RowIndex].Selected = true;
			}
		};
		grid.ContextMenuStrip = menu;
		grid.Disposed += (object sender, EventArgs args) =>
		{
			menu.Dispose();
		};
		grid.DataError += (object sender, DataGridViewDataErrorEventArgs args) =>
		{
			args.ThrowException = false;
			ShowAfterAction("Choose a supported shape or enter a valid dimension.");
		};
		return grid;
		void ApplySelectedOpeningEdit(string field, string value, IEnumerable<DataGridViewRow> targetRows = null, DataGridViewRow edited = null)
		{
			if (!grid.ReadOnly)
			{
				DataGridViewRow[] array5 = (from row in targetRows ?? grid.SelectedRows.Cast<DataGridViewRow>()
					where row.Visible && row.Tag is OpeningCandidate
					orderby row.Index
					select row).ToArray();
				List<OpeningCandidate> list = new List<OpeningCandidate>();
				if (edited?.Tag is OpeningCandidate item)
				{
					list.Add(item);
				}
				grid.SuspendLayout();
				batchingEdits = true;
				try
				{
					DataGridViewRow[] array6 = array5;
					foreach (DataGridViewRow dataGridViewRow in array6)
					{
						DataGridViewCell dataGridViewCell = dataGridViewRow.Cells[field];
						if (dataGridViewRow != edited && !dataGridViewCell.ReadOnly && !string.Equals(Convert.ToString(dataGridViewCell.Value), value, StringComparison.Ordinal))
						{
							dataGridViewCell.Value = value;
							list.Add((OpeningCandidate)dataGridViewRow.Tag);
						}
					}
				}
				finally
				{
					batchingEdits = false;
					grid.ResumeLayout();
				}
				if (list.Count == 0)
				{
					ShowAfterAction("The selected openings already have this value.");
				}
				else
				{
					if (edited == null)
					{
						ApplyOpeningShapeFilter(grid);
					}
					create.Enabled = new DataGridView[3] { mepPreview, structPreview, linkedPreview }.Any((DataGridView view) => view.Rows.Cast<DataGridViewRow>().Any((DataGridViewRow row) => row.Tag is OpeningCandidate openingCandidate && (openingCandidate.CreatedOpeningId == (ElementId)null || openingCandidate.HasEdits)));
					handler.PreviewEdit(list.FirstOrDefault((OpeningCandidate openingCandidate) => openingCandidate.HasEdits));
					ShowAfterAction(list.Count + " opening(s) updated in the table. Save Changes applies the pending cuts.");
				}
			}
		}
	}

	private void LocateOpening(DataGridView grid, int index)
	{
		if (index >= 0 && grid.Rows[index].Tag is OpeningCandidate openingCandidate)
		{
			if (openingCandidate.CreatedOpeningId != (ElementId)null)
			{
				handler.Request("locate", openingCandidate.CreatedOpeningId);
			}
			else
			{
				ShowAfterAction("This opening is pending. Save Changes before locating it.");
			}
		}
	}

	private static Button MakeButton(string text, int width, bool primary = false)
	{
		try
		{
			Type type = (from a in AppDomain.CurrentDomain.GetAssemblies()
				select a.GetType("BIMlify.BimActions", throwOnError: false)).FirstOrDefault((Type t) => t != null)?.GetNestedType("GlassButton", BindingFlags.NonPublic);
			Button button = ((type == null) ? null : (Activator.CreateInstance(type, nonPublic: true) as Button));
			if (button != null)
			{
				button.Text = text;
				button.Width = width;
				button.Height = 30;
				type.GetProperty("Primary", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(button, primary || string.Equals(text, "Close", StringComparison.OrdinalIgnoreCase), null);
				return button;
			}
		}
		catch
		{
		}
		Button button2 = new Button
		{
			Text = text,
			Width = width,
			Height = 30,
			FlatStyle = FlatStyle.Flat,
			UseVisualStyleBackColor = false,
			BackColor = ((primary || string.Equals(text, "Close", StringComparison.OrdinalIgnoreCase)) ? Color.FromArgb(250, 230, 168) : Color.FromArgb(255, 248, 226)),
			ForeColor = Color.FromArgb(67, 75, 82),
			Font = new Font("Segoe UI", 8.5f),
			Cursor = Cursors.Hand
		};
		button2.FlatAppearance.BorderColor = (string.Equals(text, "Close", StringComparison.OrdinalIgnoreCase) ? Color.FromArgb(198, 151, 42) : Color.FromArgb(176, 184, 192));
		if (string.Equals(text, "Close", StringComparison.OrdinalIgnoreCase))
		{
			button2.FlatAppearance.MouseOverBackColor = SelectionButtonColors.GoldHover;
			button2.FlatAppearance.MouseDownBackColor = Color.FromArgb(250, 230, 168);
		}
		return button2;
	}

	private static Button MakePrimaryActionButton(string text, int width)
	{
		Button button = new Button
		{
			Text = text,
			Width = width,
			Height = 30,
			FlatStyle = FlatStyle.Flat,
			UseVisualStyleBackColor = false,
			BackColor = Color.FromArgb(239, 205, 120),
			ForeColor = Color.FromArgb(67, 75, 82),
			Font = new Font("Segoe UI", 8.5f),
			Cursor = Cursors.Hand
		};
		button.FlatAppearance.BorderColor = Color.FromArgb(198, 151, 42);
		button.FlatAppearance.BorderSize = 1;
		button.FlatAppearance.MouseOverBackColor = Color.FromArgb(245, 218, 150);
		button.FlatAppearance.MouseDownBackColor = Color.FromArgb(201, 153, 45);
		return button;
	}

	private static void ConfigureCombo(ComboBox c, params string[] values)
	{
		c.DropDownStyle = ComboBoxStyle.DropDownList;
		c.Items.AddRange(values);
		c.SelectedIndex = 0;
	}

	private static void ConfigureNumber(NumericUpDown n, decimal min, decimal max, decimal value)
	{
		n.Font = new Font("Segoe UI", 8.5f);
		n.Minimum = min;
		n.Maximum = max;
		n.Value = value;
	}

	internal void StartWorkflow(string mode)
	{
		create.Enabled = false;
		if (string.Equals(mode, "Structural", StringComparison.OrdinalIgnoreCase))
		{
			structPreview.Rows.Clear();
			tabs.SelectedIndex = 1;
		}
		else
		{
			mepPreview.Rows.Clear();
			tabs.SelectedIndex = 0;
		}
	}

	private Control CreateShapeFilterBar(DataGridView grid, Label description = null)
	{
		Panel panel = new Panel
		{
			Dock = DockStyle.Top,
			Height = 38,
			BackColor = Color.FromArgb(238, 241, 245)
		};
		Panel panel2 = new Panel
		{
			Dock = DockStyle.Right,
			Width = 182,
			BackColor = Color.FromArgb(238, 241, 245)
		};
		Label label = new Label
		{
			Text = "Filter",
			Left = 0,
			Top = 7,
			Width = 46,
			Height = 26,
			ForeColor = Color.FromArgb(78, 85, 92),
			Font = new Font("Segoe UI", 8f),
			TextAlign = ContentAlignment.MiddleRight
		};
		ComboBox filter = new ComboBox
		{
			Left = 52,
			Top = 5,
			Width = 116,
			DropDownStyle = ComboBoxStyle.DropDownList,
			FlatStyle = FlatStyle.Flat,
			BackColor = Color.FromArgb(255, 245, 215),
			ForeColor = label.ForeColor,
			Font = label.Font,
			AccessibleName = "Filter openings by shape"
		};
		filter.Items.AddRange(new object[4] { "All shapes", "Circular", "Square", "Rectangular" });
		filter.SelectedIndex = 0;
		openingShapeFilters.Add(grid, filter);
		filter.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			ApplyOpeningShapeFilter(grid);
		};
		grid.CellEndEdit += (object sender, DataGridViewCellEventArgs args) =>
		{
			if (filter.SelectedIndex > 0 && grid.IsHandleCreated)
			{
				grid.BeginInvoke((Action)(() =>
				{
					ApplyOpeningShapeFilter(grid);
				}));
			}
		};
		panel2.Controls.Add(label);
		panel2.Controls.Add(filter);
		if (description != null)
		{
			description.Dock = DockStyle.Fill;
			description.AutoEllipsis = true;
			ToolTip tip = new ToolTip();
			tip.SetToolTip(description, description.Text);
			panel.Disposed += (object sender, EventArgs args) =>
			{
				tip.Dispose();
			};
			panel.Controls.Add(description);
		}
		panel.Controls.Add(panel2);
		return panel;
	}

	private void ApplyOpeningShapeFilter(DataGridView grid)
	{
		if (grid.IsDisposed || !openingShapeFilters.TryGetValue(grid, out var value))
		{
			return;
		}
		string shape = ((value.SelectedIndex > 0) ? (value.SelectedItem as string) : null);
		if (grid.CurrentRow != null && !Matches(grid.CurrentRow))
		{
			if (grid.IsCurrentCellInEditMode && !grid.EndEdit())
			{
				return;
			}
			grid.CurrentCell = null;
		}
		grid.SuspendLayout();
		try
		{
			foreach (DataGridViewRow item in (IEnumerable)grid.Rows)
			{
				bool flag = Matches(item);
				if (item.Visible != flag)
				{
					if (!flag)
					{
						item.Selected = false;
					}
					item.Visible = flag;
				}
			}
		}
		finally
		{
			grid.ResumeLayout();
		}
		bool Matches(DataGridViewRow row)
		{
			return shape == null || string.Equals(Convert.ToString(row.Cells["EditShape"].Value), shape, StringComparison.Ordinal);
		}
	}

	internal void SelectOpeningFromRevit(ElementId id)
	{
		if (IsDisposed || !Visible || updatingRows || id == (ElementId)null)
		{
			return;
		}
		DataGridView dataGridView;
		if (tabs.SelectedIndex == 2)
		{
			dataGridView = linkedPreview;
		}
		else
		{
			dataGridView = ((tabs.SelectedIndex == 1) ? structPreview : mepPreview);
		}
		if (dataGridView.IsCurrentCellInEditMode || dataGridView.SelectedRows.Count > 1)
		{
			return;
		}
		DataGridView[] array = new DataGridView[3] { mepPreview, structPreview, linkedPreview };
		foreach (DataGridView dataGridView2 in array)
		{
			DataGridViewRow dataGridViewRow = dataGridView2.Rows.Cast<DataGridViewRow>().FirstOrDefault((DataGridViewRow candidate) => candidate.Tag is OpeningCandidate openingCandidate && openingCandidate.CreatedOpeningId == id);
			if (dataGridViewRow == null)
			{
				continue;
			}
			if (!dataGridViewRow.Visible && openingShapeFilters.TryGetValue(dataGridView2, out var value))
			{
				value.SelectedIndex = 0;
			}
			if (!dataGridViewRow.Visible)
			{
				break;
			}
			if (dataGridView2.Parent is TabPage selectedTab)
			{
				tabs.SelectedTab = selectedTab;
			}
			if (!dataGridViewRow.Selected || dataGridView2.CurrentRow != dataGridViewRow)
			{
				dataGridView2.ClearSelection();
				dataGridView2.CurrentCell = dataGridViewRow.Cells["Opening"];
				dataGridViewRow.Selected = true;
				if (!dataGridViewRow.Displayed)
				{
					dataGridView2.FirstDisplayedScrollingRowIndex = dataGridViewRow.Index;
				}
				status.Text = "Selected Revit opening #" + id.Value + " in the table.";
			}
			break;
		}
	}

	internal void SetCandidates(List<OpeningCandidate> candidates, string title)
	{
		handler.PreviewEdit(null);
		updatingRows = true;
		mepPreview.Rows.Clear();
		structPreview.Rows.Clear();
		linkedPreview.Rows.Clear();
		foreach (OpeningCandidate candidate in candidates)
		{
			DataGridView dataGridView;
			if (candidate.PreviewTab == "Linked")
			{
				dataGridView = linkedPreview;
			}
			else
			{
				dataGridView = ((candidate.PreviewTab == "Structural") ? structPreview : mepPreview);
			}
			DataGridViewRowCollection rows = dataGridView.Rows;
			object[] array = new object[8];
			ElementId createdOpeningId = candidate.CreatedOpeningId;
			array[0] = ((createdOpeningId != null) ? createdOpeningId.Value.ToString() : null) ?? "Pending";
			ElementId hostId = candidate.HostId;
			array[1] = ((hostId != null) ? hostId.Value.ToString() : null);
			array[2] = candidate.PendingShape ?? candidate.ShapeName;
			array[3] = ((candidate.PendingWidth ?? candidate.Width) * 304.8).ToString("0.###");
			array[4] = ((candidate.PendingHeight ?? candidate.Height) * 304.8).ToString("0.###");
			ref object reference = ref array[5];
			string obj;
			if (candidate.SaveError != null)
			{
				obj = "Not saved";
			}
			else if (candidate.CreatedOpeningId == (ElementId)null)
			{
				obj = "Pending";
			}
			else if (candidate.HasEdits)
			{
				obj = "Modified";
			}
			else
			{
				obj = (candidate.NewThisSession ? "New" : "Existing");
			}
			reference = obj;
			array[6] = (DateTime.TryParse(candidate.CreatedUtc, null, DateTimeStyles.RoundtripKind, out var result) ? result.ToLocalTime().ToString("yyyy-MM-dd HH:mm") : "Not recorded");
			array[7] = candidate.Summary;
			int index = rows.Add(array);
			dataGridView.Rows[index].Tag = candidate;
			if (candidate.SaveError != null || candidate.SaveNote != null)
			{
				dataGridView.Rows[index].Cells["State"].ToolTipText = candidate.SaveError ?? candidate.SaveNote;
			}
			DataGridViewCellStyle defaultCellStyle = dataGridView.Rows[index].DefaultCellStyle;
			Color backColor;
			if (candidate.CreatedOpeningId == (ElementId)null)
			{
				backColor = Color.FromArgb(255, 247, 226);
			}
			else
			{
				backColor = (candidate.NewThisSession ? Color.FromArgb(231, 246, 233) : Color.FromArgb(251, 237, 237));
			}
			defaultCellStyle.BackColor = backColor;
			dataGridView.Rows[index].DefaultCellStyle.SelectionBackColor = (candidate.NewThisSession ? Color.FromArgb(207, 235, 211) : Color.FromArgb(255, 230, 195));
		}
		updatingRows = false;
		DataGridView[] array2 = new DataGridView[3] { mepPreview, structPreview, linkedPreview };
		foreach (DataGridView dataGridView2 in array2)
		{
			dataGridView2.ClearSelection();
			dataGridView2.CurrentCell = null;
			ApplyOpeningShapeFilter(dataGridView2);
		}
		if (locateButton != null)
		{
			locateButton.Enabled = false;
		}
		create.Enabled = candidates.Count > 0;
		if (candidates.Any((OpeningCandidate candidate) => candidate.CreatedOpeningId == (ElementId)null || candidate.HasEdits))
		{
			ShowAfterAction(candidates.Count((OpeningCandidate candidate) => candidate.CreatedOpeningId == (ElementId)null) + " proposed opening(s). Save Changes creates the cuts. Close leaves these previews unsaved.");
		}
	}

	internal void ShowMessage(string text)
	{
		if (IsDisposed)
		{
			return;
		}
		if (InvokeRequired)
		{
			BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
			{
				status.Text = text;
				statusTip.SetToolTip(status, text);
			}));
		}
		else
		{
			status.Text = text;
			statusTip.SetToolTip(status, text);
		}
	}

	internal void ShowAfterAction(string text)
	{
		if (IsDisposed)
		{
			return;
		}
		if (InvokeRequired)
		{
			BeginInvoke((System.Windows.Forms.MethodInvoker)(() =>
			{
				ShowAfterAction(text);
			}));
			return;
		}
		status.Text = text;
		statusTip.SetToolTip(status, text);
		if (!Visible)
		{
			Show();
		}
		Form form = FindForm();
		if (form != null)
		{
			if (form.WindowState == FormWindowState.Minimized)
			{
				form.WindowState = FormWindowState.Normal;
			}
			form.Show();
			form.Activate();
		}
	}
}
