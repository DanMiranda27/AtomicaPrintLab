using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate int InitializeDelegate(IntPtr self, IntPtr stream, uint mode);

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
delegate int GetThumbnailDelegate(IntPtr self, uint cx, out IntPtr bitmap, out int alpha);

class TestAtpThumbnailProvider
{
    static readonly Guid ProviderClsid = new Guid("A8C1F891-EB70-4BB1-8A7C-6ABF27D90A61");
    static readonly Guid InitializeWithStreamIid = new Guid("B824B49D-22AC-4161-AC8A-9916E8FA3F7F");
    static readonly Guid ThumbnailProviderIid = new Guid("E357FCCD-A995-4576-B01F-234630154E96");

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode, PreserveSig = true)]
    static extern int SHCreateStreamOnFileEx(string path, uint mode, uint attributes, bool create, IStream template, out IStream stream);

    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr handle);

    static IntPtr GetMethod(IntPtr interfacePointer, int slot)
    {
        IntPtr vtable = Marshal.ReadIntPtr(interfacePointer);
        return Marshal.ReadIntPtr(vtable, slot * IntPtr.Size);
    }

    static int Main()
    {
        string atpPath = Path.Combine(Path.GetTempPath(), "AtpThumbnailProvider-CI-Test.atp");
        object comObject = null;
        IStream fileStream = null;
        IntPtr unknown = IntPtr.Zero;
        IntPtr initializeInterface = IntPtr.Zero;
        IntPtr thumbnailInterface = IntPtr.Zero;
        IntPtr streamPointer = IntPtr.Zero;
        IntPtr bitmapHandle = IntPtr.Zero;

        try
        {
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
                    using (var output = entry.Open()) png.CopyTo(output);
                }
            }

            int hr = SHCreateStreamOnFileEx(atpPath, 0, 0, false, null, out fileStream);
            Marshal.ThrowExceptionForHR(hr);
            if (fileStream == null) throw new InvalidOperationException("SHCreateStreamOnFileEx não retornou IStream.");

            Type comType = Type.GetTypeFromCLSID(ProviderClsid, true);
            comObject = Activator.CreateInstance(comType);

            // QueryInterface explícito: o teste não depende de casts RCW/CCW
            // que podem desembrulhar a classe gerenciada no mesmo processo CLR.
            unknown = Marshal.GetIUnknownForObject(comObject);
            Guid initializeIid = InitializeWithStreamIid;
            hr = Marshal.QueryInterface(unknown, ref initializeIid, out initializeInterface);
            Marshal.ThrowExceptionForHR(hr);
            Guid thumbnailIid = ThumbnailProviderIid;
            hr = Marshal.QueryInterface(unknown, ref thumbnailIid, out thumbnailInterface);
            Marshal.ThrowExceptionForHR(hr);

            streamPointer = Marshal.GetIUnknownForObject(fileStream);
            var initialize = (InitializeDelegate)Marshal.GetDelegateForFunctionPointer(GetMethod(initializeInterface, 3), typeof(InitializeDelegate));
            hr = initialize(initializeInterface, streamPointer, 0);
            Marshal.ThrowExceptionForHR(hr);

            var getThumbnail = (GetThumbnailDelegate)Marshal.GetDelegateForFunctionPointer(GetMethod(thumbnailInterface, 3), typeof(GetThumbnailDelegate));
            int alpha;
            hr = getThumbnail(thumbnailInterface, 256, out bitmapHandle, out alpha);
            Marshal.ThrowExceptionForHR(hr);

            if (bitmapHandle == IntPtr.Zero) throw new InvalidOperationException("O provedor não retornou um HBITMAP.");
            if (alpha != 1 && alpha != 2) throw new InvalidOperationException("O provedor retornou um tipo de alfa inválido.");

            Console.WriteLine("COM activation: OK");
            Console.WriteLine("QueryInterface(IInitializeWithStream): OK");
            Console.WriteLine("QueryInterface(IThumbnailProvider): OK");
            Console.WriteLine("Initialize: OK");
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
            if (bitmapHandle != IntPtr.Zero) DeleteObject(bitmapHandle);
            if (streamPointer != IntPtr.Zero) Marshal.Release(streamPointer);
            if (initializeInterface != IntPtr.Zero) Marshal.Release(initializeInterface);
            if (thumbnailInterface != IntPtr.Zero) Marshal.Release(thumbnailInterface);
            if (unknown != IntPtr.Zero) Marshal.Release(unknown);
            if (fileStream != null && Marshal.IsComObject(fileStream)) Marshal.ReleaseComObject(fileStream);
            if (comObject != null && Marshal.IsComObject(comObject)) Marshal.ReleaseComObject(comObject);
            try { File.Delete(atpPath); } catch { }
        }
    }
}
