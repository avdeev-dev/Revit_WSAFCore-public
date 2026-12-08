using System;
using System.IO;
using System.Linq;
using WFAS.Update;

// Developer/admin-only read-only process. Never installed in Revit.
// Exact layout is supplied from independently reviewed product sources,
// not from the package or its manifest. No assembly loading or publication.
internal static class Program
{
    private static byte[] Read(string path, int limit)
    {
        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length <= 0 || file.Length > limit)
            throw new InvalidDataException("Invalid input size");
        var bytes = new byte[(int)file.Length];
        int pos = 0;
        while (pos < bytes.Length)
        {
            int n = file.Read(bytes, pos, bytes.Length - pos);
            if (n == 0) throw new EndOfStreamException();
            pos += n;
        }
        if (file.ReadByte() != -1) throw new InvalidDataException("Input changed");
        return bytes;
    }

    private static int Main(string[] args)
    {
        try
        {
            if (args.Length < 6 || args.Length > 129)
                throw new ArgumentException("descriptor archive bootstrap loader core addin [extra...]");
            var layout = new PackageLayout(args[2], args[3], args[4], args[5], args.Skip(6));
            var descriptor = UnifiedReleaseDescriptor.Decode(Read(args[0], 4096));
            var verified = descriptor.Verify(Read(args[1], PackageVerifier.MaxArchiveBytes), layout);
            Console.WriteLine("PASS Update3 package layout and integrity: " +
                verified.Descriptor.Product + " " + verified.Descriptor.RevitYear + " " + verified.Descriptor.Version);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Package check rejected: " + ex.GetType().Name + ": " + ex.Message);
            return 1;
        }
    }
}
