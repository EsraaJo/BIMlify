using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.DirectContext3D;
using Autodesk.Revit.DB.ExternalService;
using Autodesk.Revit.UI;

namespace BIMlify.SmartOpenings;

internal sealed class OpeningEditPreview : IExternalEventHandler
{
	private sealed class PreviewServer : IDirectContext3DServer, IExternalServer
	{
		private sealed class OutlineSnapshot
		{
			internal Document Document;

			internal ElementId ViewId;

			internal XYZ[] Vertices;
		}

		private volatile OutlineSnapshot outline;

		public Guid GetServerId()
		{
			return new Guid("f122c0d5-f667-488b-9a72-cc563f8c9c96");
		}

		public ExternalServiceId GetServiceId()
		{
			return ExternalServices.BuiltInExternalServices.DirectContext3DService;
		}

		public string GetVendorId()
		{
			return "BMLF";
		}

		public string GetName()
		{
			return "BIMlify opening edit preview";
		}

		public string GetDescription()
		{
			return "Temporary outline of the proposed opening";
		}

		public string GetApplicationId()
		{
			return "BIMlify";
		}

		public string GetSourceId()
		{
			return "SmartOpenings";
		}

		public bool UsesHandles()
		{
			return false;
		}

		public bool UseInTransparentPass(View view)
		{
			return false;
		}

		public bool CanExecute(View view)
		{
			return Matches(outline, view);
		}

		private static bool Matches(OutlineSnapshot snapshot, View view)
		{
			return snapshot != null && view != null && ((object)snapshot.Document).Equals((object)((Element)view).Document) && snapshot.ViewId == ((Element)view).Id;
		}

		internal void Clear(Document document)
		{
			OutlineSnapshot outlineSnapshot = outline;
			if (outlineSnapshot != null && ((object)outlineSnapshot.Document).Equals((object)document))
			{
				outline = null;
			}
		}

		internal void Show(View view, OpeningCandidate opening)
		{
			outline = null;
			if (opening.Center != null && !(opening.Width <= 0.0) && !(opening.Height <= 0.0))
			{
				XYZ val = (opening.CutDirection ?? XYZ.BasisZ).Normalize();
				XYZ val2 = opening.ProfileX ?? ((Math.Abs(val.X) < 0.9) ? XYZ.BasisX : XYZ.BasisY);
				XYZ x = val2 - val * val2.DotProduct(val);
				if (x.GetLength() < 1E-08)
				{
					val2 = ((Math.Abs(val.X) < 0.9) ? XYZ.BasisX : XYZ.BasisY);
					x = val2 - val * val2.DotProduct(val);
				}
				x = x.Normalize();
				XYZ y = val.CrossProduct(x).Normalize();
				double halfWidth = opening.Width / 2.0;
				double halfHeight = opening.Height / 2.0;
				XYZ[] source = (opening.Circle ? Enumerable.Range(0, 48).Select((int i) =>
				{
					double num = (double)i * Math.PI / 24.0;
					return x * (halfWidth * Math.Cos(num)) + y * (halfHeight * Math.Sin(num));
				}).ToArray() : new XYZ[4]
				{
					-x * halfWidth - y * halfHeight,
					x * halfWidth - y * halfHeight,
					x * halfWidth + y * halfHeight,
					-x * halfWidth + y * halfHeight
				});
				XYZ offset = val * (Math.Max(0.0, opening.CutDepth) / 2.0 + 0.025);
				XYZ[] vertices = source.Select((XYZ point) => opening.Center + point + offset).Concat(source.Select((XYZ point) => opening.Center + point - offset)).ToArray();
				outline = new OutlineSnapshot
				{
					Document = ((Element)view).Document,
					ViewId = ((Element)view).Id,
					Vertices = vertices
				};
			}
		}

		public Outline GetBoundingBox(View view)
		{
			//IL_0095: Unknown result type (might be due to invalid IL or missing references)
			//IL_0109: Unknown result type (might be due to invalid IL or missing references)
			//IL_0113: Expected Obj, but got Unknown
			//IL_0113: Expected Obj, but got Unknown
			//IL_010e: Unknown result type (might be due to invalid IL or missing references)
			//IL_0114: Expected Obj, but got Unknown
			OutlineSnapshot outlineSnapshot = outline;
			if (!Matches(outlineSnapshot, view))
			{
				return null;
			}
			XYZ[] vertices = outlineSnapshot.Vertices;
			return new Outline(new XYZ(vertices.Min((XYZ p) => p.X), vertices.Min((XYZ p) => p.Y), vertices.Min((XYZ p) => p.Z)), new XYZ(vertices.Max((XYZ p) => p.X), vertices.Max((XYZ p) => p.Y), vertices.Max((XYZ p) => p.Z)));
		}

		public void RenderScene(View view, DisplayStyle displayStyle)
		{
			//IL_0049: Unknown result type (might be due to invalid IL or missing references)
			//IL_0050: Expected Obj, but got Unknown
			//IL_0052: Unknown result type (might be due to invalid IL or missing references)
			//IL_0059: Expected Obj, but got Unknown
			//IL_005a: Unknown result type (might be due to invalid IL or missing references)
			//IL_0061: Expected Obj, but got Unknown
			//IL_0062: Unknown result type (might be due to invalid IL or missing references)
			//IL_0069: Expected Obj, but got Unknown
			//IL_0088: Unknown result type (might be due to invalid IL or missing references)
			//IL_008f: Expected Obj, but got Unknown
			//IL_00a5: Unknown result type (might be due to invalid IL or missing references)
			//IL_00af: Expected Obj, but got Unknown
			//IL_00ed: Unknown result type (might be due to invalid IL or missing references)
			//IL_00f7: Expected Obj, but got Unknown
			//IL_0102: Unknown result type (might be due to invalid IL or missing references)
			//IL_010c: Expected Obj, but got Unknown
			OutlineSnapshot outlineSnapshot = outline;
			if (!Matches(outlineSnapshot, view) || DrawContext.IsTransparentPass())
			{
				return;
			}
			XYZ[] vertices = outlineSnapshot.Vertices;
			int num = vertices.Length;
			int num2 = num / 2;
			int num3 = num * VertexPositionColored.GetSizeInFloats();
			int num4 = num * IndexLine.GetSizeInShortInts();
			VertexBuffer val = new VertexBuffer(num3);
			try
			{
				IndexBuffer val2 = new IndexBuffer(num4);
				try
				{
					VertexFormat val3 = new VertexFormat((VertexFormatBits)5);
					try
					{
						EffectInstance val4 = new EffectInstance((VertexFormatBits)5);
						try
						{
							val.Map(num3);
							VertexStreamPositionColored vertexStreamPositionColored = val.GetVertexStreamPositionColored();
							ColorWithTransparency val5 = new ColorWithTransparency(0u, 210u, 255u, 0u);
							XYZ[] array = vertices;
							foreach (XYZ val6 in array)
							{
								vertexStreamPositionColored.AddVertex(new VertexPositionColored(val6, val5));
							}
							val.Unmap();
							val2.Map(num4);
							IndexStreamLine indexStreamLine = val2.GetIndexStreamLine();
							for (int j = 0; j < num2; j++)
							{
								int num5 = (j + 1) % num2;
								indexStreamLine.AddLine(new IndexLine(j, num5));
								indexStreamLine.AddLine(new IndexLine(j + num2, num5 + num2));
							}
							val2.Unmap();
							DrawContext.FlushBuffer(val, num, val2, num * 2, val3, val4, (PrimitiveType)1, 0, num);
						}
						finally
						{
							((IDisposable)val4)?.Dispose();
						}
					}
					finally
					{
						((IDisposable)val3)?.Dispose();
					}
				}
				finally
				{
					((IDisposable)val2)?.Dispose();
				}
			}
			finally
			{
				((IDisposable)val)?.Dispose();
			}
		}
	}

	private static readonly PreviewServer Server = new PreviewServer();

	private static ExternalEvent refreshEvent;

	private static OpeningEditPreview refreshHandler;

	private static Document pendingProject;

	private static OpeningCandidate pendingOpening;

	internal static void Initialize()
	{
		if (refreshEvent == null)
		{
			refreshHandler = new OpeningEditPreview();
			refreshEvent = ExternalEvent.Create((IExternalEventHandler)(object)refreshHandler);
		}
	}

	internal static bool Request(Document project, OpeningCandidate opening)
	{
		//IL_0036: Unknown result type (might be due to invalid IL or missing references)
		//IL_003b: Unknown result type (might be due to invalid IL or missing references)
		//IL_003c: Unknown result type (might be due to invalid IL or missing references)
		//IL_003f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Invalid comparison between Unknown and I4
		if (refreshEvent == null)
		{
			return false;
		}
		pendingProject = project;
		pendingOpening = opening;
		if (opening == null)
		{
			Server.Clear(project);
		}
		ExternalEventRequest val = refreshEvent.Raise();
		return (int)val == 0 || (int)val == 1;
	}

	public string GetName()
	{
		return "BIMlify temporary opening outline";
	}

	public void Execute(UIApplication application)
	{
		Document val = pendingProject;
		OpeningCandidate openingCandidate = pendingOpening;
		pendingProject = null;
		pendingOpening = null;
		UIDocument activeUIDocument = application.ActiveUIDocument;
		if (activeUIDocument == null || !((object)activeUIDocument.Document).Equals((object)val))
		{
			return;
		}
		if (openingCandidate != null)
		{
			try
			{
				ExternalService service = ExternalServiceRegistry.GetService(Server.GetServiceId());
				MultiServerService val2 = (MultiServerService)(object)((service is MultiServerService) ? service : null);
				if (val2 == null)
				{
					return;
				}
				if (!((ExternalService)val2).IsRegisteredServerId(Server.GetServerId()))
				{
					((ExternalService)val2).AddServer((IExternalServer)(object)Server);
				}
				List<Guid> list = val2.GetActiveServerIds().ToList();
				if (!list.Contains(Server.GetServerId()))
				{
					list.Add(Server.GetServerId());
					val2.SetActiveServers((IList<Guid>)list);
				}
				Server.Show(activeUIDocument.ActiveView, openingCandidate);
			}
			catch (Exception error)
			{
				Server.Clear(val);
				OpeningDiagnostics.Record(openingCandidate, "Draw unsaved opening preview", error);
			}
		}
		activeUIDocument.RefreshActiveView();
	}
}
