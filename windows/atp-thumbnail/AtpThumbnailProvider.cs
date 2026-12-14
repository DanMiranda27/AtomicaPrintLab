using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

[assembly: ComVisible(false)]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace AtomicaPrintLab.Shell
{
    // IThumbnailProvider: {E357FCCD-A995-4576-B01F-234630154E96}
    [ComVisible(true)]
    [Guid("E357FCCD-A995-4576-B01F-234630154E96")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IThumbnailProvider
    {
        [PreserveSig]
        int GetThumbnail(uint cx, out IntPtr phbmp, out WTS_ALPHATYPE pdwAlpha);
    }

    // IInitializeWithStream: {B824B49D-22AC-4161-AC8A-9916E8FA3F7F}
    [ComVisible(true)]
    [Guid("B824B49D-22AC-4161-AC8A-9916E8FA3F7F")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IInitializeWithStream
    {
        [PreserveSig]
        int Initialize(IStream pstream, uint grfMode);
    }

    public enum WTS_ALPHATYPE
    {
        WTSAT_UNKNOWN = 0,
        WTSAT_RGB = 1,
        WTSAT_ARGB = 2
    }

    [ComVisible(true)]
    [Guid("A8C1F891-EB70-4BB1-8A7C-6ABF27D90A61")]
    [ProgId("AtomicaPrintLab.AtpThumbnailProvider")]
    [ClassInterface(ClassInterfaceType.None)]
    [ComDefaultInterface(typeof(IThumbnailProvider))]
    public sealed class AtpThumbnailProvider : IThumbnailProvider, IInitializeWithStream
    {
        private IStream _source;

        public int Initialize(IStream pstream, uint grfMode)
        {
            if (pstream == null)
                return unchecked((int)0x80070057);

            _source = pstream;
            return 0;
        }

        public int GetThumbnail(uint cx, out IntPtr phbmp, out WTS_ALPHATYPE pdwAlpha)
        {
            phbmp = IntPtr.Zero;
            pdwAlpha = WTS_ALPHATYPE.WTSAT_UNKNOWN;

            try
            {
                if (_source == null)
                    return unchecked((int)0x80004005);

                // O .atp é um ZIP. A leitura por stream com seek permite acessar
                // o diretório central e cover.png sem copiar o projeto inteiro.
                using (var source = new ComStreamAdapter(_source))
                using (var archive = new ZipArchive(source, ZipArchiveMode.Read, true))
                {
                    ZipArchiveEntry cover = archive.GetEntry("cover.png");
                    if (cover == null || cover.Length < 1 || cover.Length > 12L * 1024L * 1024L)
                        return unchecked((int)0x80004005);

                    using (Stream coverStream = cover.Open())
                    using (var pngBuffer = new MemoryStream())
                    {
                        // A entrada ZIP usa um stream deflate não seekable. GDI+
                        // precisa de um stream seekable; a capa já tem limite de 12 MB.
                        coverStream.CopyTo(pngBuffer);
                        pngBuffer.Position = 0;
                        using (Image image = Image.FromStream(pngBuffer, false, true))
                        {
                        int requested = (int)Math.Max(32U, Math.Min(cx, 1024U));
                        double scale = Math.Min(
                            (double)requested / Math.Max(1, image.Width),
                            (double)requested / Math.Max(1, image.Height)
                        );
                        int width = Math.Max(1, (int)Math.Round(image.Width * scale));
                        int height = Math.Max(1, (int)Math.Round(image.Height * scale));

                        using (var bitmap = new Bitmap(width, height, PixelFormat.Format32bppRgb))
                        using (Graphics graphics = Graphics.FromImage(bitmap))
                        {
                            graphics.Clear(Color.White);
                            graphics.CompositingQuality = CompositingQuality.HighQuality;
                            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            graphics.SmoothingMode = SmoothingMode.HighQuality;
                            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
                            graphics.DrawImage(image, new Rectangle(0, 0, width, height));

                            // A capa é uma página opaca; WTSAT_RGB evita depender
                            // de canal alfa no HBITMAP retornado ao Explorer.
                            phbmp = bitmap.GetHbitmap(Color.White);
                            pdwAlpha = WTS_ALPHATYPE.WTSAT_RGB;
                        }
                        }
                    }
                }

                return phbmp == IntPtr.Zero ? unchecked((int)0x80004005) : 0;
            }
            catch (Exception ex)
            {
                phbmp = IntPtr.Zero;
                pdwAlpha = WTS_ALPHATYPE.WTSAT_UNKNOWN;
                return Marshal.GetHRForException(ex);
            }
        }
    }

    // Adaptador seekable para IStream. ZipArchive lê somente o diretório central
    // e o membro cover.png, sem carregar um projeto ATP de centenas de MB.
    internal sealed class ComStreamAdapter : Stream
    {
        private readonly IStream _stream;

        public ComStreamAdapter(IStream stream)
        {
            _stream = stream;
            _stream.Seek(0, 0, IntPtr.Zero);
        }

        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override bool CanWrite { get { return false; } }

        public override long Length
        {
            get
            {
                System.Runtime.InteropServices.ComTypes.STATSTG stat;
                _stream.Stat(out stat, 1);
                return stat.cbSize;
            }
        }

        public override long Position
        {
            get { return Seek(0, SeekOrigin.Current); }
            set { Seek(value, SeekOrigin.Begin); }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (count == 0) return 0;

            byte[] target = (offset == 0 && count == buffer.Length) ? buffer : new byte[count];
            IntPtr bytesRead = Marshal.AllocHGlobal(sizeof(int));
            try
            {
                Marshal.WriteInt32(bytesRead, 0);
                _stream.Read(target, count, bytesRead);
                int read = Marshal.ReadInt32(bytesRead);
                if (read < 0 || read > count)
                    throw new IOException("O Windows retornou uma leitura inválida do arquivo ATP.");
                if (!Object.ReferenceEquals(target, buffer) && read > 0)
                    Buffer.BlockCopy(target, 0, buffer, offset, read);
                return read;
            }
            finally
            {
                Marshal.FreeHGlobal(bytesRead);
            }
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            IntPtr newPosition = Marshal.AllocHGlobal(sizeof(long));
            try
            {
                _stream.Seek(offset, (int)origin, newPosition);
                return Marshal.ReadInt64(newPosition);
            }
            finally
            {
                Marshal.FreeHGlobal(newPosition);
            }
        }

        public override void Flush() { }
        public override void SetLength(long value) { throw new NotSupportedException(); }
        public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }

        protected override void Dispose(bool disposing)
        {
            // O IStream pertence ao Shell. Não o liberar nem fechar aqui.
            base.Dispose(disposing);
        }
    }
}
