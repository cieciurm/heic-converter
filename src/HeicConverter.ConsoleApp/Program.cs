using Openize.Heic.Decoder;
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

        var completed = 0;
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Min(Environment.ProcessorCount, 4)
        };

        Parallel.ForEach(heicFiles, parallelOptions, filePath =>
        {
            var number = Interlocked.Increment(ref completed);
            ConvertFile(filePath, directory, ratio, prefix, number);
        });

        Console.ForegroundColor = ConsoleColor.Blue;
        Console.WriteLine($"Converting done.");
        Console.ResetColor();

        Console.ReadLine();
    }

    private static void ConvertFile(string filePath, string directory, double ratio, string prefix, int number)
    {
        lock (Console.Out)
        {
            Console.WriteLine($"{number}. Converting {filePath}...");
        }

        using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var image = HeicImage.Load(fs);

        var pixels = image.GetInt32Array(Openize.Heic.Decoder.PixelFormat.Argb32);
        var width = (int)image.Width;
        var height = (int)image.Height;

        using var myBitmap = CreateBitmap(pixels, width, height);

        var fileName = Path.GetFileNameWithoutExtension(filePath);
        var newFilePath = Path.Combine(directory, $"{prefix}_{fileName}.png");

        using var resizedBitmap = new Bitmap(myBitmap, (int)(ratio * myBitmap.Width), (int)(ratio * myBitmap.Height));

        resizedBitmap.Save(newFilePath, ImageFormat.Png);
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
