using System;
using System.IO;
using System.Linq;
using System.Threading;
using WFAS.Update;

static class UnifiedFolderPublisherTests
{
    static int count;
    static void Check(bool yes, string label)
    {
        if (!yes) throw new Exception("Unified folder publisher: " + label);
        count++;
        Console.WriteLine("PASS unified folder publisher: " + label);
    }

    static void Reject(Action action, string label)
    {
        try { action(); }
        catch (InvalidDataException) { Check(true, label); return; }
        catch (IOException) { Check(true, label); return; }
        catch (OperationCanceledException) { Check(true, label); return; }
        throw new Exception("Expected rejection: " + label);
    }

    internal static void Run()
    {
        count = 0;
        var layout = PackageTests.L();
        var files = PackageTests.Files(layout);
        byte[] zip = PackageTests.Zip(files);
        var hashes = PackageTests.Hashes(files);
        UnifiedReleaseDescriptor D(int patch, char commit = 'a', int year = 2024)
            => new UnifiedReleaseDescriptor("WFAS_Tools", year, new Version(5, 0, patch),
                new string(commit, 40), PackageVerifier.Sha256(zip), hashes[layout.LoaderPath],
                hashes[layout.CorePath], PackageVerifier.NonHotDigest(layout, hashes),
                hashes[layout.BootstrapPath], 2);

        string root = Path.Combine(Path.GetTempPath(), "wfas-publish-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            var publisher = new UnifiedFolderPublisher(root, "WFAS_Tools", 2024);
            var first = D(1); var next = D(2); var third = D(3);
            string target = Path.Combine(root, "WFAS_Tools", "Revit2024");
            string pointer = Path.Combine(target, "latest.txt");
            string ZipPath(UnifiedReleaseDescriptor d) => Path.Combine(target, d.Version.ToString(3),
                UnifiedReleaseTarget.Stem(d) + ".zip");
            void Publish(UnifiedReleaseDescriptor d) => publisher.Publish(d, zip, layout, CancellationToken.None);
            bool PointsTo(UnifiedReleaseDescriptor d) => File.ReadAllBytes(pointer).SequenceEqual(d.Encode());

            byte[] corrupt = (byte[])zip.Clone(); corrupt[0] ^= 1;
            Reject(() => publisher.Publish(first, corrupt, layout, CancellationToken.None), "bad ZIP before mutation");
            Check(!Directory.Exists(target), "bad package creates no destination");
            Reject(() => Publish(D(1, year: 2025)), "wrong year rejected");
            Publish(first);
            Check(PointsTo(first), "first pointer");
            Publish(first);
            Check(PointsTo(first), "exact idempotent retry");
            Publish(next);
            Check(PointsTo(next), "atomic replacement");
            Check(File.ReadAllBytes(ZipPath(first)).SequenceEqual(zip), "previous version intact");
            Reject(() => Publish(first), "downgrade");
            Reject(() => Publish(D(2, 'b')), "same version different commit");
            Check(PointsTo(next), "rejections keep pointer");

            using (var lease = new FileStream(Path.Combine(target, ".publish.lock"),
                FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                Reject(() => Publish(third), "concurrent writer excluded");
            Check(PointsTo(next) && !File.Exists(ZipPath(third)), "busy writer causes no commit");
            using (var cancel = new CancellationTokenSource())
            {
                cancel.Cancel();
                Reject(() => publisher.Publish(third, zip, layout, cancel.Token), "cancel before staging");
            }

            // Simulate interruption after immutable directory rename, before
            // latest pointer commit. No live share or Revit is used.
            Directory.CreateDirectory(Path.GetDirectoryName(ZipPath(third)));
            File.WriteAllBytes(ZipPath(third), zip);
            string manifest = Path.Combine(Path.GetDirectoryName(ZipPath(third)),
                UnifiedReleaseTarget.Stem(third) + "-release.txt");
            File.WriteAllBytes(manifest, D(3, 'b').Encode());
            Reject(() => Publish(third), "conflicting orphan not overwritten");
            Check(PointsTo(next) && File.ReadAllBytes(manifest).SequenceEqual(D(3, 'b').Encode()),
                "conflict preserves existing orphan and pointer");
            // Test fixture only: correct orphan to represent an exact retry.
            File.WriteAllBytes(manifest, third.Encode());
            Publish(third);
            Check(PointsTo(third), "resume complete exact orphan");

            using (var client = new UnifiedFolderReleaseClient(root, "WFAS_Tools", 2024))
            {
                var offer = client.CheckAsync(next, CancellationToken.None).GetAwaiter().GetResult();
                Check(offer != null && offer.Descriptor.Equals(third), "real reader discovers publisher output");
                Check(client.DownloadAsync(offer, layout, CancellationToken.None).GetAwaiter().GetResult()
                    .Descriptor.Equals(third), "real reader verifies publisher archive");
            }

            File.WriteAllBytes(ZipPath(third), corrupt);
            Reject(() => Publish(D(4)), "damaged current version prevents promotion");
            Check(PointsTo(third) && !File.Exists(ZipPath(D(4))), "failed validation leaves pointer unchanged");
        }
        finally { Directory.Delete(root, true); }
        Console.WriteLine("PASS " + count + " unified folder publisher assertions; local filesystem only.");
    }
}
