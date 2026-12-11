using System;
using System.IO;
using System.Linq;
using System.Threading;
using WFAS.Update3;

// Developer/admin-only verifier and isolated transaction rehearsal. Never installed in Revit.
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

    // No destination parameter: this is a rehearsal, not a live publisher.
    // Use an exclusive, newly created private temporary directory and never
    // load or execute anything contained in the package.
    private static void Rehearse(UnifiedReleaseDescriptor descriptor, byte[] archive, PackageLayout layout)
    {
        string root = Path.Combine(Path.GetTempPath(), "wfas-update3-rehearsal-" + Guid.NewGuid().ToString("N"));
        if (Directory.Exists(root) || File.Exists(root))
            throw new IOException("Temporary directory already exists");
        Directory.CreateDirectory(root);
        try
        {
            var publisher = new UnifiedFolderPublisher(root, descriptor.Product, descriptor.RevitYear);
            publisher.Publish(descriptor, archive, layout, CancellationToken.None);
            publisher.Publish(descriptor, archive, layout, CancellationToken.None); // exact retry
            string target = Path.Combine(root, descriptor.Product, "Revit" + descriptor.RevitYear);
            string folder = Path.Combine(target, descriptor.Version.ToString(3));
            string stem = UnifiedReleaseTarget.Stem(descriptor);
            var pointer = UnifiedReleaseDescriptor.Decode(Read(Path.Combine(target, "latest.txt"), 4096));
            var saved = UnifiedReleaseDescriptor.Decode(Read(Path.Combine(folder, stem + "-release.txt"), 4096));
            UnifiedReleaseTarget.RequireSame(descriptor, pointer);
            UnifiedReleaseTarget.RequireSame(descriptor, saved);
            var bytes = Read(Path.Combine(folder, stem + ".zip"), PackageVerifier.MaxArchiveBytes);
            if (!bytes.SequenceEqual(archive)) throw new InvalidDataException("Rehearsed archive differs");
            saved.Verify(bytes, layout);
            // Exercise the same reader source used inside the three product Bootstraps.
            using (var client = new UnifiedFolderReleaseClient(root, descriptor.Product, descriptor.RevitYear))
            {
                if (client.CheckAsync(descriptor, CancellationToken.None).GetAwaiter().GetResult() != null)
                    throw new InvalidDataException("Exact installed version unexpectedly offered");
                var baselineVersion = new Version(0, 0, 1);
                if (descriptor.Version > baselineVersion)
                {
                    var baseline = new UnifiedReleaseDescriptor(descriptor.Product, descriptor.RevitYear,
                        baselineVersion, descriptor.Commit, descriptor.ArchiveHash, descriptor.LoaderHash,
                        descriptor.CoreHash, descriptor.DependencyHash, descriptor.BootstrapHash, descriptor.Contract);
                    var offer = client.CheckAsync(baseline, CancellationToken.None).GetAwaiter().GetResult();
                    if (offer == null || !offer.Descriptor.Equals(descriptor))
                        throw new InvalidDataException("Update3 reader did not discover published package");
                    var received = client.DownloadAsync(offer, layout, CancellationToken.None).GetAwaiter().GetResult();
                    if (!received.Descriptor.Equals(descriptor) ||
                        !received.CopyFile(layout.CorePath).SequenceEqual(saved.Verify(bytes, layout).CopyFile(layout.CorePath)))
                        throw new InvalidDataException("Update3 reader returned different package");
                }
            }
            Console.WriteLine("PASS isolated folder transaction: " + descriptor.Product + " " + descriptor.RevitYear);
        }
        finally
        {
            Directory.Delete(root, true); // only the unique scratch directory created above
        }
    }

    private static int Main(string[] args)
    {
        try
        {
            bool rehearse = args.Length > 0 && args[0] == "--rehearse-folder";
            if (rehearse) args = args.Skip(1).ToArray();
            if (args.Length < 6 || args.Length > 129)
                throw new ArgumentException("descriptor archive bootstrap loader core addin [extra...]");
            var layout = new PackageLayout(args[2], args[3], args[4], args[5], args.Skip(6));
            var descriptor = UnifiedReleaseDescriptor.Decode(Read(args[0], 4096));
            var archive = Read(args[1], PackageVerifier.MaxArchiveBytes);
            var verified = descriptor.Verify(archive, layout);
            if (rehearse) Rehearse(descriptor, archive, layout);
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
