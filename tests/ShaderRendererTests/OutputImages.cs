using System.Runtime.InteropServices;
using SkiaSharp;

internal static class OutputImages
{
    // GL readback has bottom row first. PNG uses top row first; keep exact RGBA.
    public static void Save(string path, byte[] rgba, int width = 640, int height = 480)
    {
        if(rgba.Length != width * height * 4) throw new ArgumentException("Unexpected RGBA buffer length.");
        byte[] topFirst = new byte[rgba.Length];
        for(int y = 0; y < height; y++) Buffer.BlockCopy(rgba, y * width * 4, topFirst, (height - 1 - y) * width * 4, width * 4);
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul);
        Marshal.Copy(topFirst, 0, bitmap.GetPixels(), topFirst.Length);
        using var image = SKImage.FromBitmap(bitmap);
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        using var stream = File.Create(path);
        png.SaveTo(stream);
    }
}
