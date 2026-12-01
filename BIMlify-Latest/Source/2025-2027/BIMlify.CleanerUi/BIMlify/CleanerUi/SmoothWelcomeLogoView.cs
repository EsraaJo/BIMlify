using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace BIMlify.CleanerUi;

internal sealed class SmoothWelcomeLogoView : Control
{
	private const int FadeFrameCount = 49;

	private Image _logo;

	private Bitmap _staticLayer;

	private Bitmap[] _logoFrames = new Bitmap[0];

	private readonly Pen _orbitPen = new Pen(Color.Transparent, 1.15f);

	private readonly Pen _innerOrbitPen = new Pen(Color.Transparent, 1f);

	private double _motion;

	private double _orbitMotion;

	private int _fadeFrame;

	public Image Logo
	{
		get
		{
			return _logo;
		}
		set
		{
			_logo = value;
			RebuildStaticLayer();
			RebuildLogoFrames();
			Invalidate();
		}
	}

	public double Motion
	{
		get
		{
			return _motion;
		}
		set
		{
			_motion = Clamp(value, 0.0, 1.0);
			_fadeFrame = (int)Math.Round(_motion * 48.0);
		}
	}

	public double OrbitMotion
	{
		get
		{
			return _orbitMotion;
		}
		set
		{
			_orbitMotion = Clamp(value, 0.0, 1.38);
		}
	}

	public SmoothWelcomeLogoView()
	{
		SetStyle(ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, value: true);
		BackColor = Color.White;
		_orbitPen.StartCap = LineCap.Round;
		_orbitPen.EndCap = LineCap.Round;
		_innerOrbitPen.StartCap = LineCap.Round;
		_innerOrbitPen.EndCap = LineCap.Round;
	}

	public void WarmUpRenderer()
	{
		if (ClientSize.Width >= 1 && ClientSize.Height >= 1)
		{
			Motion = 1.0;
			OrbitMotion = 1.0;
			using (Bitmap bitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb))
			{
				DrawToBitmap(bitmap, new Rectangle(Point.Empty, ClientSize));
			}
			Motion = 0.0;
			OrbitMotion = 0.0;
			Invalidate();
		}
	}

	protected override void OnSizeChanged(EventArgs e)
	{
		base.OnSizeChanged(e);
		RebuildStaticLayer();
	}

	private void RebuildStaticLayer()
	{
		_staticLayer?.Dispose();
		_staticLayer = null;
		if (ClientSize.Width < 1 || ClientSize.Height < 1)
		{
			return;
		}
		Bitmap bitmap = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb);
		using (Graphics graphics = Graphics.FromImage(bitmap))
		{
			graphics.Clear(BackColor);
			graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (_logo != null && _logo.Width > 0)
			{
				float num = (float)ClientSize.Width / 2f;
				float num2 = (float)ClientSize.Height / 2f;
				float num3 = 180f;
				float num4 = num3 * (float)_logo.Height / (float)_logo.Width;
				using (GraphicsPath graphicsPath = new GraphicsPath())
				{
					graphicsPath.AddEllipse(num - num3 * 0.48f, num2 - num4 * 0.5f, num3 * 0.96f, num4 * 0.98f);
					using PathGradientBrush pathGradientBrush = new PathGradientBrush(graphicsPath);
					pathGradientBrush.CenterColor = Color.FromArgb(16, 214, 171, 61);
					pathGradientBrush.SurroundColors = new Color[1] { Color.FromArgb(0, 214, 171, 61) };
					graphics.FillPath(pathGradientBrush, graphicsPath);
				}
				RectangleF rect = new RectangleF(num - 116f, num2 + num4 / 2f - 2f, 232f, 22f);
				using GraphicsPath graphicsPath2 = new GraphicsPath();
				graphicsPath2.AddEllipse(rect);
				using PathGradientBrush pathGradientBrush2 = new PathGradientBrush(graphicsPath2);
				pathGradientBrush2.CenterColor = Color.FromArgb(44, 79, 76, 68);
				pathGradientBrush2.SurroundColors = new Color[1] { Color.FromArgb(0, 79, 76, 68) };
				graphics.FillPath(pathGradientBrush2, graphicsPath2);
			}
		}
		_staticLayer = bitmap;
	}

	private void RebuildLogoFrames()
	{
		Bitmap[] logoFrames = _logoFrames;
		for (int i = 0; i < logoFrames.Length; i++)
		{
			logoFrames[i]?.Dispose();
		}
		_logoFrames = new Bitmap[0];
		if (_logo == null || _logo.Width < 1 || _logo.Height < 1)
		{
			return;
		}
		int num = 180;
		int num2 = Math.Max(1, (int)Math.Round((double)num * (double)_logo.Height / (double)_logo.Width));
		Bitmap[] array = new Bitmap[49];
		using (ImageAttributes imageAttributes = new ImageAttributes())
		{
			ColorMatrix colorMatrix = new ColorMatrix();
			for (int j = 0; j < array.Length; j++)
			{
				colorMatrix.Matrix33 = (float)j / (float)(array.Length - 1);
				imageAttributes.SetColorMatrix(colorMatrix);
				Bitmap bitmap = new Bitmap(num, num2, PixelFormat.Format32bppPArgb);
				using (Graphics graphics = Graphics.FromImage(bitmap))
				{
					graphics.Clear(Color.Transparent);
					graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
					graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
					graphics.DrawImage(_logo, new Rectangle(0, 0, num, num2), 0, 0, _logo.Width, _logo.Height, GraphicsUnit.Pixel, imageAttributes);
				}
				array[j] = bitmap;
			}
		}
		_logoFrames = array;
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		base.OnPaint(e);
		if (ClientSize.Width >= 1 && ClientSize.Height >= 1)
		{
			e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
			if (_staticLayer != null)
			{
				e.Graphics.DrawImageUnscaled(_staticLayer, 0, 0);
			}
			if (_logoFrames.Length != 0)
			{
				Bitmap bitmap = _logoFrames[Math.Max(0, Math.Min(_fadeFrame, _logoFrames.Length - 1))];
				e.Graphics.DrawImageUnscaled(bitmap, (ClientSize.Width - bitmap.Width) / 2, (ClientSize.Height - bitmap.Height) / 2);
			}
			if (!(_orbitMotion <= 0.0))
			{
				double num = Math.Min(1.0, _orbitMotion);
				double num2 = ((_orbitMotion <= 1.0) ? 1.0 : Math.Max(0.0, 1.0 - Math.Min(1.0, (_orbitMotion - 1.0) / 0.38)));
				int num3 = (int)(105.0 * (0.55 + 0.45 * Math.Sin(num * Math.PI)) * num2);
				_orbitPen.Color = Color.FromArgb(num3, 214, 171, 61);
				_innerOrbitPen.Color = Color.FromArgb(Math.Max(0, num3 / 3), 214, 171, 61);
				float num4 = 316f;
				float num5 = (float)ClientSize.Width / 2f - num4 / 2f - 10f;
				float num6 = (float)ClientSize.Height / 2f - num4 / 2f;
				float sweepAngle = Math.Min(360f, 360f * (float)num);
				e.Graphics.DrawArc(_orbitPen, num5, num6, num4, num4, -18f, sweepAngle);
				e.Graphics.DrawArc(_innerOrbitPen, num5 + 8f, num6 + 5f, num4 - 16f, num4 - 10f, -20f, sweepAngle);
			}
		}
	}

	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_staticLayer?.Dispose();
			Bitmap[] logoFrames = _logoFrames;
			for (int i = 0; i < logoFrames.Length; i++)
			{
				logoFrames[i]?.Dispose();
			}
			_orbitPen.Dispose();
			_innerOrbitPen.Dispose();
		}
		base.Dispose(disposing);
	}

	private static double Clamp(double value, double min, double max)
	{
		return Math.Max(min, Math.Min(max, value));
	}
}
