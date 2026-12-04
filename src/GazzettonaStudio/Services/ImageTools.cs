using GazzettonaStudio.Core;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace GazzettonaStudio.Services;

/// <summary>Уменьшенные JPEG-копии картинок для лёгкого PDF (лежат в _light/ папки выпуска).</summary>
public static class ImageTools
{
    public const uint MaxSide = 1100;

    public static async Task MakeLightCopiesAsync(string issueFolder, IEnumerable<string> imageFiles)
    {
        foreach (var rel in imageFiles.Distinct())
        {
            var src = Path.Combine(issueFolder, rel.Replace('/', Path.DirectorySeparatorChar));
            var dst = Path.Combine(issueFolder, RenderOptions.LightImagePath(rel).Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(src)) continue;
            if (File.Exists(dst) && File.GetLastWriteTimeUtc(dst) >= File.GetLastWriteTimeUtc(src)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            try { await ResizeAsync(src, dst); }
            catch (Exception)
            {
                // не удалось уменьшить (например, редкий формат) — берём оригинал
                File.Copy(src, dst, overwrite: true);
            }
        }
    }

    private static async Task ResizeAsync(string src, string dst)
    {
        var inFile = await StorageFile.GetFileFromPathAsync(src);
        using IRandomAccessStream input = await inFile.OpenAsync(FileAccessMode.Read);
        var decoder = await BitmapDecoder.CreateAsync(input);
        var longest = Math.Max(decoder.PixelWidth, decoder.PixelHeight);
        var scale = longest > MaxSide ? (double)MaxSide / longest : 1.0;

        using var bitmap = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Ignore);
        var folder = await StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(dst)!);
        var outFile = await folder.CreateFileAsync(Path.GetFileName(dst), CreationCollisionOption.ReplaceExisting);
        using IRandomAccessStream output = await outFile.OpenAsync(FileAccessMode.ReadWrite);
        var props = new BitmapPropertySet
        {
            { "ImageQuality", new BitmapTypedValue(0.72, PropertyType.Single) }
        };
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.JpegEncoderId, output, props);
        encoder.SetSoftwareBitmap(bitmap);
        encoder.BitmapTransform.ScaledWidth = (uint)Math.Max(1, Math.Round(decoder.PixelWidth * scale));
        encoder.BitmapTransform.ScaledHeight = (uint)Math.Max(1, Math.Round(decoder.PixelHeight * scale));
        encoder.BitmapTransform.InterpolationMode = BitmapInterpolationMode.Fant;
        await encoder.FlushAsync();
    }
}
