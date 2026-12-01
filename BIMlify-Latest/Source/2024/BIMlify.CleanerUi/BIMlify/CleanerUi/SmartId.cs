using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using Autodesk.Revit.Exceptions;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using BIMlify.PlanRangeUi;

namespace BIMlify.CleanerUi;

public static class SmartId
{
	private sealed class LinkChoice
	{
		internal long Id;

		internal string Name;

		public override string ToString()
		{
			return Name;
		}
	}

	private sealed class PickFilter : ISelectionFilter
	{
		internal long Link;

		public bool AllowElement(Element element)
		{
			return (Link > 0) ? (element.Id.Value == Link) : (!(element is RevitLinkInstance));
		}

		public bool AllowReference(Reference reference, XYZ point)
		{
			return Link > 0 && reference.ElementId.Value == Link && reference.LinkedElementId != ElementId.InvalidElementId;
		}
	}

	private sealed class Session : IExternalEventHandler, IDisposable
	{
		internal Form Window;

		internal Document Project;

		internal RichTextBox HostIds;

		internal RichTextBox LinkIds;

		internal ComboBox Source;

		internal TabControl Tabs;

		internal Label Feedback;

		private ExternalEvent externalEvent;

		private bool busy;

		private bool linked;

		private long linkId;

		private string operation;

		private string input;

		internal Session()
		{
			externalEvent = ExternalEvent.Create((IExternalEventHandler)(object)this);
		}

		internal void Request(string action)
		{
			//IL_00e0: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e5: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
			//IL_00e9: Unknown result type (might be due to invalid IL or missing references)
			//IL_00eb: Invalid comparison between Unknown and I4
			if (busy || externalEvent.IsPending)
			{
				Feedback.Text = "Wait for the current Smart ID action to finish.";
				return;
			}
			linked = Tabs.SelectedIndex == 1;
			linkId = (Source.SelectedItem as LinkChoice)?.Id ?? 0;
			if (linked && linkId == 0)
			{
				Feedback.Text = "Choose a loaded Revit link first.";
				return;
			}
			operation = action;
			input = (linked ? LinkIds : HostIds).Text;
			busy = true;
			Feedback.Text = "Working in Revit…";
			try
			{
				ExternalEventRequest val = externalEvent.Raise();
				if ((int)val != 0 && (int)val != 1)
				{
					throw new InvalidOperationException("Revit is busy. Try again.");
				}
			}
			catch (Exception ex)
			{
				busy = false;
				Feedback.Text = ex.Message;
			}
		}

		public string GetName()
		{
			return "BIMlify Smart ID";
		}

		public void Execute(UIApplication app)
		{
			//IL_0072: Unknown result type (might be due to invalid IL or missing references)
			//IL_007c: Expected Obj, but got Unknown
			//IL_024f: Unknown result type (might be due to invalid IL or missing references)
			//IL_0259: Expected Obj, but got Unknown
			//IL_0511: Unknown result type (might be due to invalid IL or missing references)
			//IL_0518: Expected Obj, but got Unknown
			//IL_0418: Unknown result type (might be due to invalid IL or missing references)
			//IL_0422: Expected Obj, but got Unknown
			//IL_058a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0591: Expected Obj, but got Unknown
			//IL_05bf: Unknown result type (might be due to invalid IL or missing references)
			//IL_05c6: Expected Obj, but got Unknown
			bool flag = operation == "pick";
			try
			{
				UIDocument ui = app.ActiveUIDocument;
				if (ui == null || !((object)ui.Document).Equals((object)Project))
				{
					throw new InvalidOperationException("Return to the project where Smart ID was opened.");
				}
				object obj;
				if (!linked)
				{
					obj = null;
				}
				else
				{
					Element element = Project.GetElement(new ElementId(linkId));
					obj = ((element is RevitLinkInstance) ? element : null);
				}
				RevitLinkInstance link = (RevitLinkInstance)obj;
				object obj2;
				if (!linked)
				{
					obj2 = Project;
				}
				else
				{
					RevitLinkInstance val = link;
					obj2 = ((val != null) ? val.GetLinkDocument() : null);
				}
				Document val2 = (Document)obj2;
				if (val2 == null)
				{
					throw new InvalidOperationException("The selected link is unloaded or unavailable.");
				}
				if (flag)
				{
					Window.Hide();
					IList<Reference> list = ui.Selection.PickObjects((ObjectType)((!linked) ? 1 : 5), (ISelectionFilter)(object)new PickFilter
					{
						Link = (linked ? linkId : 0)
					}, "Pick individual elements, then click Finish. Esc cancels picking.");
					IEnumerable<long> values = list.Select((Reference reference) => linked ? reference.LinkedElementId.Value : reference.ElementId.Value).Distinct();
					string text = string.Join(", ", values);
					(linked ? LinkIds : HostIds).Text = (string.IsNullOrWhiteSpace(input) ? text : (input.TrimEnd() + ((text.Length > 0) ? (", " + text) : "")));
					Feedback.Text = "Added " + list.Count + " individual element ID(s). Click Locate Elements to frame them.";
					return;
				}
				List<Element> list2 = new List<Element>();
				HashSet<long> hashSet = new HashSet<long>();
				int num = 0;
				string[] array = input.Split(new char[6] { ',', ';', ' ', '\r', '\n', '\t' }, StringSplitOptions.RemoveEmptyEntries);
				foreach (string s in array)
				{
					if (!long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) || result <= 0)
					{
						num++;
					}
					else if (hashSet.Add(result))
					{
						Element element2 = val2.GetElement(new ElementId(result));
						if (element2 == null || element2 is RevitLinkInstance)
						{
							num++;
						}
						else
						{
							list2.Add(element2);
						}
					}
				}
				if (list2.Count == 0)
				{
					throw new InvalidOperationException("No matching individual elements. Enter IDs from the selected model.");
				}
				if (!linked)
				{
					ui.Selection.SetElementIds((ICollection<ElementId>)list2.Select((Element val8) => val8.Id).ToList());
					ui.ShowElements((ICollection<ElementId>)list2.Select((Element val8) => val8.Id).ToList());
				}
				else
				{
					ui.Selection.SetReferences((IList<Reference>)list2.Select((Element val8) =>
					{
						//IL_0001: Unknown result type (might be due to invalid IL or missing references)
						return new Reference(val8).CreateLinkReference(link);
					}).ToList());
					List<XYZ> list3 = new List<XYZ>();
					Transform totalTransform = ((Instance)link).GetTotalTransform();
					foreach (Element item in list2)
					{
						BoundingBoxXYZ val3 = item.get_BoundingBox((View)null);
						if (val3 != null)
						{
							for (int num3 = 0; num3 < 8; num3++)
							{
								list3.Add(totalTransform.OfPoint(val3.Transform.OfPoint(new XYZ(((num3 & 1) == 0) ? val3.Min.X : val3.Max.X, ((num3 & 2) == 0) ? val3.Min.Y : val3.Max.Y, ((num3 & 4) == 0) ? val3.Min.Z : val3.Max.Z))));
							}
						}
					}
					UIView val4 = ui.GetOpenUIViews().FirstOrDefault((UIView item) => item.ViewId == ((Element)ui.ActiveView).Id);
					if (val4 == null || list3.Count == 0)
					{
						throw new InvalidOperationException("The linked elements are selected. Open a model view to frame their geometry.");
					}
					XYZ val5 = new XYZ(list3.Min((XYZ point) => point.X), list3.Min((XYZ point) => point.Y), list3.Min((XYZ point) => point.Z));
					XYZ val6 = new XYZ(list3.Max((XYZ point) => point.X), list3.Max((XYZ point) => point.Y), list3.Max((XYZ point) => point.Z));
					double num4 = Math.Max(1.0, (val6 - val5).GetLength() * 0.1);
					XYZ val7 = new XYZ(num4, num4, num4);
					val4.ZoomAndCenterRectangle(val5 - val7, val6 + val7);
				}
				Feedback.Text = "Located " + list2.Count + (linked ? " individual linked element(s). " : " element(s). ") + ((num > 0) ? (num + " invalid or missing ID(s) skipped.") : "");
			}
			catch (OperationCanceledException)
			{
				Feedback.Text = "Picking cancelled. The entered IDs were kept.";
			}
			catch (Exception ex2)
			{
				Feedback.Text = ex2.Message;
			}
			finally
			{
				busy = false;
				if (!Window.IsDisposed)
				{
					if (!Window.Visible)
					{
						Window.Show();
					}
					Window.Activate();
				}
			}
		}

		public void Dispose()
		{
			externalEvent.Dispose();
		}
	}

	private static Form current;

	private static Document currentProject;

	public static void Show(UIDocument ui)
	{
		//IL_0221: Unknown result type (might be due to invalid IL or missing references)
		//IL_0245: Unknown result type (might be due to invalid IL or missing references)
		//IL_024c: Expected Obj, but got Unknown
		if (current != null && !current.IsDisposed)
		{
			if (((object)ui.Document).Equals((object)currentProject))
			{
				current.Show();
				current.Activate();
				return;
			}
			current.Close();
		}
		Form form = DashboardEnhancements.CreateSettingsStyleDialog();
		current = form;
		currentProject = ui.Document;
		form.Text = "BIMlify — Smart ID";
		form.Size = new Size(600, 430);
		form.MinimumSize = new Size(600, 430);
		form.Padding = Padding.Empty;
		form.BackColor = Color.FromArgb(238, 241, 245);
		form.StartPosition = FormStartPosition.CenterScreen;
		form.Font = new Font("Segoe UI", 9f);
		TabControl tabs = new TabControl
		{
			Dock = DockStyle.Fill,
			Padding = new Point(12, 5)
		};
		TabPage tabPage = new TabPage("Host Elements")
		{
			Padding = new Padding(12)
		};
		TabPage tabPage2 = new TabPage("Linked Elements")
		{
			Padding = new Padding(12)
		};
		tabs.TabPages.Add(tabPage);
		tabs.TabPages.Add(tabPage2);
		RichTextBox richTextBox = new RichTextBox
		{
			Dock = DockStyle.Fill,
			Multiline = true,
			ScrollBars = RichTextBoxScrollBars.Vertical,
			DetectUrls = false
		};
		RichTextBox linkIds = new RichTextBox
		{
			Dock = DockStyle.Fill,
			Multiline = true,
			ScrollBars = RichTextBoxScrollBars.Vertical,
			DetectUrls = false
		};
		tabPage.Controls.Add(richTextBox);
		ComboBox comboBox = new ComboBox
		{
			Dock = DockStyle.Top,
			Height = 28,
			DropDownStyle = ComboBoxStyle.DropDownList
		};
		foreach (RevitLinkInstance item in new FilteredElementCollector(ui.Document).OfClass(typeof(RevitLinkInstance)))
		{
			RevitLinkInstance val = item;
			if (val.GetLinkDocument() != null)
			{
				comboBox.Items.Add(new LinkChoice
				{
					Id = ((Element)val).Id.Value,
					Name = ((Element)val).Name
				});
			}
		}
		if (comboBox.Items.Count > 0)
		{
			comboBox.SelectedIndex = 0;
		}
		tabPage2.Controls.Add(linkIds);
		tabPage2.Controls.Add(comboBox);
		Panel header = new Panel
		{
			Dock = DockStyle.Top,
			Height = 80,
			BackColor = form.BackColor
		};
		Label value = new Label
		{
			Text = "SMART ID",
			Left = 18,
			Top = 14,
			Width = 400,
			Height = 22,
			Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
			ForeColor = Color.FromArgb(78, 85, 92)
		};
		Label description = new Label
		{
			Left = 18,
			Top = 40,
			Width = 470,
			Height = 32,
			Font = new Font("Segoe UI", 8f),
			ForeColor = Color.FromArgb(102, 109, 118)
		};
		header.Controls.Add(value);
		header.Controls.Add(description);
		DashboardEnhancements.AddSettingsStyleMark(header);
		Action describeTab = () =>
		{
			description.Text = ((tabs.SelectedIndex == 1) ? "Choose a link, then enter IDs or pick individual elements inside it." : "Enter IDs or pick elements in this project, then choose Locate Elements.");
		};
		tabs.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			describeTab();
		};
		describeTab();
		header.Resize += (object sender, EventArgs args) =>
		{
			description.Width = Math.Max(220, header.ClientSize.Width - 96);
		};
		Panel panel = new Panel
		{
			Dock = DockStyle.Fill,
			Padding = new Padding(18, 0, 18, 8),
			BackColor = form.BackColor
		};
		panel.Controls.Add(tabs);
		Label feedback = new Label
		{
			Dock = DockStyle.Bottom,
			Height = 46,
			Text = "Ready. You can continue working in Revit while Smart ID is open.",
			Padding = new Padding(18, 5, 18, 5),
			TextAlign = ContentAlignment.MiddleLeft,
			Font = new Font("Segoe UI", 8f)
		};
		Panel footer = new Panel
		{
			Dock = DockStyle.Bottom,
			Height = 58,
			BackColor = Color.FromArgb(216, 221, 227)
		};
		Button close = DashboardEnhancements.CreateSettingsStyleButton("Close", DialogResult.None);
		Button locate = DashboardEnhancements.CreateSettingsStyleButton("Locate Elements", DialogResult.None);
		locate.Width = 140;
		Button pick = DashboardEnhancements.CreateSharedStyleButton("Pick Elements", primary: true);
		pick.Width = 120;
		Button[] array = new Button[3] { close, locate, pick };
		foreach (Button button in array)
		{
			button.Height = 30;
			button.Anchor = AnchorStyles.Top | AnchorStyles.Right;
			footer.Controls.Add(button);
		}
		Action arrangeButtons = () =>
		{
			int num2 = footer.ClientSize.Width - 18;
			Button[] array2 = new Button[3] { close, locate, pick };
			foreach (Button button2 in array2)
			{
				button2.SetBounds(num2 - button2.Width, (footer.Height - 30) / 2, button2.Width, 30);
				num2 = button2.Left - 12;
			}
		};
		footer.Resize += (object sender, EventArgs args) =>
		{
			arrangeButtons();
		};
		arrangeButtons();
		Session session = new Session
		{
			Window = form,
			Project = ui.Document,
			HostIds = richTextBox,
			LinkIds = linkIds,
			Source = comboBox,
			Tabs = tabs,
			Feedback = feedback
		};
		close.Click += (object sender, EventArgs args) =>
		{
			form.Close();
		};
		pick.Click += (object sender, EventArgs args) =>
		{
			session.Request("pick");
		};
		locate.Click += (object sender, EventArgs args) =>
		{
			session.Request("locate");
		};
		comboBox.SelectedIndexChanged += (object sender, EventArgs args) =>
		{
			linkIds.Clear();
			feedback.Text = "Link changed. Enter or pick IDs from this link.";
		};
		form.Controls.Add(panel);
		form.Controls.Add(feedback);
		form.Controls.Add(footer);
		form.Controls.Add(header);
		DashboardEnhancements.AddSettingsStyleTitleBar(form);
		DashboardEnhancements.ApplySettingsStyleWindowCorners(form);
		form.Shown += (object sender, EventArgs args) =>
		{
			form.Padding = Padding.Empty;
			arrangeButtons();
		};
		List<Form> list = (from Form window in System.Windows.Forms.Application.OpenForms
			where window != form && string.Equals((window.Text ?? "").Trim(), "BIMlify", StringComparison.OrdinalIgnoreCase)
			select window).ToList();
		Form dashboard = DashboardEnhancements.DashboardWindow;
		if (dashboard != null && !dashboard.IsDisposed)
		{
			list.Add(dashboard);
		}
		dashboard = list.FirstOrDefault((Form window) => !window.IsDisposed && window.Visible) ?? dashboard;
		if (dashboard != null && !dashboard.IsDisposed)
		{
			if (!dashboard.Visible)
			{
				dashboard.Show();
			}
			form.Owner = dashboard;
			form.TopMost = dashboard.TopMost;
		}
		form.FormClosed += (object sender, FormClosedEventArgs args) =>
		{
			session.Dispose();
			if (current == form)
			{
				current = null;
			}
			if (dashboard != null && !dashboard.IsDisposed)
			{
				if (!dashboard.Visible)
				{
					dashboard.Show();
				}
				dashboard.Activate();
			}
		};
		PlanRangeInteraction.ShowOwnedModelessDialog(form, (dashboard != null && !dashboard.IsDisposed) ? dashboard.Handle : ui.Application.MainWindowHandle);
	}
}
