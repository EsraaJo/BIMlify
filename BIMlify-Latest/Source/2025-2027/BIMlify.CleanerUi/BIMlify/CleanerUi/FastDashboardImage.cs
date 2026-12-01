using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace BIMlify.CleanerUi;

public static class FastDashboardImage
{
	private static readonly Dictionary<string, Tuple<DateTime, Bitmap>> Cache = new Dictionary<string, Tuple<DateTime, Bitmap>>(StringComparer.OrdinalIgnoreCase);

	internal static Rectangle GetAlphaBounds(Bitmap bitmap, byte threshold)
	{
		int num = bitmap.Width;
		int num2 = bitmap.Height;
		int num3 = -1;
		int num4 = -1;
		BitmapData bitmapData = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
		try
		{
			byte[] array = new byte[bitmap.Width * 4];
			for (int i = 0; i < bitmap.Height; i++)
			{
				Marshal.Copy(IntPtr.Add(bitmapData.Scan0, i * bitmapData.Stride), array, 0, array.Length);
				for (int j = 0; j < bitmap.Width; j++)
				{
					if (array[j * 4 + 3] > threshold)
					{
						num = Math.Min(num, j);
						num3 = Math.Max(num3, j);
						num2 = Math.Min(num2, i);
						num4 = Math.Max(num4, i);
					}
				}
			}
		}
		finally
		{
			bitmap.UnlockBits(bitmapData);
		}
		return (num3 < num || num4 < num2) ? Rectangle.Empty : new Rectangle(num, num2, num3 - num + 1, num4 - num2 + 1);
	}

	public static Image Load(string path)
	{
		DateTime lastWriteTimeUtc = File.GetLastWriteTimeUtc(path);
		lock (Cache)
		{
			if (Cache.TryGetValue(path, out var value) && value.Item1 == lastWriteTimeUtc)
			{
				return new Bitmap(value.Item2);
			}
			using Image original = Image.FromFile(path);
			using Bitmap bitmap = new Bitmap(original);
			Rectangle alphaBounds = GetAlphaBounds(bitmap, 16);
			Bitmap bitmap2 = (alphaBounds.IsEmpty ? new Bitmap(bitmap) : bitmap.Clone(alphaBounds, PixelFormat.Format32bppArgb));
			value?.Item2.Dispose();
			Cache[path] = Tuple.Create(lastWriteTimeUtc, bitmap2);
			return new Bitmap(bitmap2);
		}
	}
}
