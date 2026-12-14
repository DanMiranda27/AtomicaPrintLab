using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

[ComImport]
[Guid("B824B49D-22AC-4161-AC8A-9916E8FA3F7F")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IInitializeWithStream
{
    [PreserveSig]
    int Initialize(IStream stream, uint mode);
}

[ComImport]
[Guid("E357FCCD-A995-4576-B01F-234630154E96")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IThumbnailProvider
{
    [PreserveSig]
    int GetThumbnail(uint cx, out IntPtr bitmap, out WTS_ALPHATYPE alpha);
}

enum WTS_ALPHATYPE
{
    WTSAT_UNKNOWN = 0,
    WTSAT_RGB = 1,
    WTSAT_ARGB = 2
}

class TestAtpThumbnailProvider
{
    const string ProviderClsid = "A8C1F891-EB70-4BB1-8A7C-6ABF27D90A61";

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    static extern int SHCreateStreamOnFileEx(
        string path, uint mode, uint attributes, bool create,
        IStream template, out IStream stream);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr handle);

    static int Main()
    {
        string atpPath = Path.Combine(Path.GetTempPath(), "AtpThumbnailProvider-CI-Test.atp");
        object comObject = null;
        IStream fileStream = null;
        IntPtr bitmapHandle = IntPtr.Zero;

        try
        {
            // Monta um projeto .atp mínimo com a mesma entrada que o provedor lê.
            using (var bitmap = new Bitmap(96, 64))
            using (var graphics = Graphics.FromImage(bitmap))
            using (var png = new MemoryStream())
            {
                graphics.Clear(Color.White);
                graphics.FillEllipse(Brushes.Magenta, 10, 8, 48, 48);
                bitmap.Save(png, ImageFormat.Png);
                png.Position = 0;

                using (var archive = ZipFile.Open(atpPath, ZipArchiveMode.Create))
                {
                    var entry = archive.CreateEntry("cover.png", CompressionLevel.Optimal);
                    using (var output = entry.Open())
                        png.CopyTo(output);
                }
            }

            int hr = SHCreateStreamOnFileEx(atpPath, 0, 0, false, null, out fileStream);
            Marshal.ThrowExceptionForHR(hr);
            if (fileStream == null)
                throw new InvalidOperationException("SHCreateStreamOnFileEx não retornou IStream.");

            Type comType = Type.GetTypeFromCLSID(new Guid(ProviderClsid), true);
            comObject = Activator.CreateInstance(comType);

            var provider = (IThumbnailProvider)comObject;
            Console.WriteLine("IThumbnailProvider QueryInterface: OK");
            var initializer = (IInitializeWithStream)comObject;
            Console.WriteLine("IInitializeWithStream QueryInterface: OK");
            int initializeHr = initializer.Initialize(fileStream, 0);
            Marshal.ThrowExceptionForHR(initializeHr);
            WTS_ALPHATYPE alpha;
            int thumbnailHr = provider.GetThumbnail(256, out bitmapHandle, out alpha);
            Marshal.ThrowExceptionForHR(thumbnailHr);

            if (bitmapHandle == IntPtr.Zero)
                throw new InvalidOperationException("O provedor não retornou um HBITMAP.");
            if (alpha != WTS_ALPHATYPE.WTSAT_RGB && alpha != WTS_ALPHATYPE.WTSAT_ARGB)
                throw new InvalidOperationException("O provedor retornou um tipo de alfa inválido.");

            Console.WriteLine("COM activation: OK");
            Console.WriteLine("IInitializeWithStream: OK");
            Console.WriteLine("GetThumbnail: OK");
            Console.WriteLine("HBITMAP: " + bitmapHandle);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            return 1;
        }
        finally
        {
            if (bitmapHandle != IntPtr.Zero)
                DeleteObject(bitmapHandle);
            if (fileStream != null && Marshal.IsComObject(fileStream))
                Marshal.ReleaseComObject(fileStream);
            if (comObject != null && Marshal.IsComObject(comObject))
                Marshal.ReleaseComObject(comObject);
            try { File.Delete(atpPath); } catch { }
        }
    }
}
