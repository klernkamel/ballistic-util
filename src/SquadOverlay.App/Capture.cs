using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ImageFormat = System.Drawing.Imaging.ImageFormat;
using Path = System.IO.Path;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Rectangle = System.Drawing.Rectangle;
using Tesseract;

namespace SquadOverlay.App;

internal static class ScreenGrab
{
    public static Bitmap Capture(ScreenRect rect)
    {
        var bitmap = new Bitmap(rect.Width, rect.Height, PixelFormat.Format24bppRgb);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.CopyFromScreen(rect.X, rect.Y, 0, 0, bitmap.Size, CopyPixelOperation.SourceCopy);
        return bitmap;
    }
}

internal static class FramePrep
{
    public static byte[] ToThresholdPng(Bitmap source)
    {
        int width = Math.Max(1, source.Width * 3);
        int height = Math.Max(1, source.Height * 3);
        using var scaled = new Bitmap(width, height, PixelFormat.Format24bppRgb);
        using (var graphics = Graphics.FromImage(scaled))
        {
            graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
            graphics.PixelOffsetMode = PixelOffsetMode.Half;
            graphics.DrawImage(source, 0, 0, width, height);
        }

        var data = scaled.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.ReadWrite, PixelFormat.Format24bppRgb);
        try
        {
            int stride = data.Stride;
            var bytes = new byte[stride * height];
            Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
            for (int y = 0; y < height; y++)
            {
                int row = y * stride;
                for (int x = 0; x < width; x++)
                {
                    int index = row + x * 3;
                    int lightness = (bytes[index] + bytes[index + 1] + bytes[index + 2]) / 3;
                    byte value = (byte)(lightness > 150 ? 255 : 0);
                    bytes[index] = value;
                    bytes[index + 1] = value;
                    bytes[index + 2] = value;
                }
            }

            Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
        }
        finally
        {
            scaled.UnlockBits(data);
        }

        using var stream = new MemoryStream();
        scaled.Save(stream, ImageFormat.Png);
        return stream.ToArray();
    }
}

internal sealed class OcrEngine : IDisposable
{
    private readonly TesseractEngine? _engine;
    public string? Fault { get; }

    public OcrEngine(string tessdataDirectory)
    {
        string trained = Path.Combine(tessdataDirectory, "eng.traineddata");
        if (!File.Exists(trained))
        {
            Fault = "Нет assets/ocr/eng.traineddata";
            return;
        }

        try
        {
            // eng.traineddata — tessdata_fast (Apache-2.0), не модели SquadBC.
            _engine = new TesseractEngine(tessdataDirectory, "eng", EngineMode.Default);
            _engine.SetVariable("tessedit_char_whitelist", "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789- ");
            _engine.DefaultPageSegMode = PageSegMode.SingleLine;
        }
        catch (Exception ex)
        {
            Fault = ex.Message;
        }
    }

    public bool TryRead(ScreenRect rect, out string text, out string error)
    {
        text = "";
        error = Fault ?? "";
        if (_engine == null)
            return false;
        if (!rect.IsUsable)
        {
            error = "Область не задана";
            return false;
        }

        try
        {
            using var shot = ScreenGrab.Capture(rect);
            using var pix = Pix.LoadFromMemory(FramePrep.ToThresholdPng(shot));
            using var page = _engine.Process(pix);
            text = page.GetText()?.Trim() ?? "";
            error = "";
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public void Dispose() => _engine?.Dispose();
}
