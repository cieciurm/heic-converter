#:package Openize.HEIC@26.9.0
#:package System.Drawing.Common@11.0.0
#:property TargetFramework=net11.0-windows
#:property ImplicitUsings=enable
#:property Nullable=enable
#:property PublishAot=false

using Openize.Heic.Decoder;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;

namespace HeicConverter.ConsoleApp;

internal class Program
{
    internal static void Main(string[] args)
    {
        var directory = args[0];
        var ratio = args.Length > 1 ? double.Parse(args[1], CultureInfo.InvariantCulture) : 0.25;
        var prefix = args.Length > 2 ? args[2] : "out";

        var heicFiles = Directory.EnumerateFiles(directory)
            .Where(x => Path.GetExtension(x).Equals(".heic", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Console.ForegroundColor = ConsoleColor.Green;
        Console.WriteLine($"Found {heicFiles.Count} HEIC files to convert in {directory}.");
        Console.WriteLine($"Ratio {ratio}.");
        Console.ResetColor();

        InitializeDecoders();

        var stopwatch = Stopwatch.StartNew();
        var completed = 0;
        var converted = 0;
        var failed = new ConcurrentBag<(string FilePath, string Error, string? MovedTo)>();
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 4)
        };

        Parallel.ForEach(heicFiles, parallelOptions, filePath =>
        {
            var number = Interlocked.Increment(ref completed);
            try
            {
                ConvertFile(filePath, directory, ratio, prefix, number);
                Interlocked.Increment(ref converted);
            }
            catch (Exception ex)
            {
                var movedTo = MoveToFailedDirectory(filePath, directory);
                failed.Add((filePath, ex.Message, movedTo));
            }
        });

        stopwatch.Stop();

        Console.ForegroundColor = ConsoleColor.Blue;
        Console.WriteLine($"Converting done in {stopwatch.Elapsed.TotalSeconds:F1}s. Converted {converted} of {heicFiles.Count}.");
        Console.ResetColor();

        if (!failed.IsEmpty)
        {
            Console.ForegroundColor = ConsoleColor.Red;
            Console.WriteLine($"Failed: {failed.Count}");
            foreach (var item in failed.OrderBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase))
            {
                var location = item.MovedTo is null ? "left in place" : $"moved to {item.MovedTo}";
                Console.WriteLine($"  - {Path.GetFileName(item.FilePath)}: {item.Error} ({location})");
            }
            Console.ResetColor();
        }
    }

    private static void ConvertFile(string filePath, string directory, double ratio, string prefix, int number)
    {
        lock (Console.Out)
        {
            Console.WriteLine($"{number}. Converting {filePath}...");
        }

        var fileName = Path.GetFileNameWithoutExtension(filePath);
        if (IsJpeg(filePath))
        {
            var jpgFilePath = Path.Combine(directory, $"{prefix}_{fileName}.jpg");
            File.Move(filePath, jpgFilePath, overwrite: true);
            lock (Console.Out)
            {
                Console.WriteLine($"   {Path.GetFileName(filePath)} is actually a JPEG; renamed to {Path.GetFileName(jpgFilePath)}.");
            }
            return;
        }

        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var image = HeicImage.Load(fs);

        var pixels = image.GetInt32Array(Openize.Heic.Decoder.PixelFormat.Argb32);
        var width = (int)image.Width;
        var height = (int)image.Height;

        using var myBitmap = CreateBitmap(pixels, width, height);

        var newFilePath = Path.Combine(directory, $"{prefix}_{fileName}.png");

        using var resizedBitmap = new Bitmap(myBitmap, (int)(ratio * myBitmap.Width), (int)(ratio * myBitmap.Height));

        var tempFilePath = newFilePath + ".tmp";
        try
        {
            resizedBitmap.Save(tempFilePath, ImageFormat.Png);
            File.Move(tempFilePath, newFilePath, overwrite: true);
        }
        catch
        {
            if (File.Exists(tempFilePath))
            {
                File.Delete(tempFilePath);
            }
            throw;
        }
    }

    private static bool IsJpeg(string filePath)
    {
        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> header = stackalloc byte[3];
        return fs.Read(header) == 3
            && header[0] == 0xFF
            && header[1] == 0xD8
            && header[2] == 0xFF;
    }

    private static string? MoveToFailedDirectory(string filePath, string directory)
    {
        try
        {
            var failedDirectory = Path.Combine(directory, "failed");
            Directory.CreateDirectory(failedDirectory);

            var destination = Path.Combine(failedDirectory, Path.GetFileName(filePath));
            if (File.Exists(destination))
            {
                var name = Path.GetFileNameWithoutExtension(filePath);
                var extension = Path.GetExtension(filePath);
                destination = Path.Combine(failedDirectory, $"{name}_{Guid.NewGuid():N}{extension}");
            }

            File.Move(filePath, destination);
            return destination;
        }
        catch
        {
            return null;
        }
    }

    private static void InitializeDecoders()
    {
        var scansType = typeof(HeicImage).Assembly.GetType("Openize.Heic.Decoder.Scans");
        scansType?.GetMethod("Initialize", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
    }

    private static Bitmap CreateBitmap(int[] pixels, int width, int height)
    {
        var bmp = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        var data = bmp.LockBits(
            new System.Drawing.Rectangle(0, 0, width, height),
            ImageLockMode.WriteOnly,
            System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < height; y++)
            {
                IntPtr dest = data.Scan0 + y * data.Stride;
                Marshal.Copy(pixels, y * width, dest, width);
            }
        }
        finally
        {
            bmp.UnlockBits(data);
        }
        return bmp;
    }
}
