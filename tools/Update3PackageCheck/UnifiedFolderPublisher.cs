using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace WFAS.Update3
{
    // Internal filesystem transaction only. No live publication entrypoint:
    // a future administrator adapter must independently verify source evidence
    // and require explicit approval plus live acceptance before calling this.
    internal sealed class UnifiedFolderPublisher
    {
        readonly string target;
        readonly string product;
        readonly int year;

        internal UnifiedFolderPublisher(string root, string product, int year)
        {
            UnifiedReleaseTarget.Validate(product, year);
            this.product = product;
            this.year = year;
            string absoluteRoot = FolderReleaseIo.Root(root);
            if (!Directory.Exists(absoluteRoot))
                throw new DirectoryNotFoundException(absoluteRoot);
            FolderReleaseIo.Ordinary(absoluteRoot, CancellationToken.None);
            target = Path.Combine(absoluteRoot, product, "Revit" + year);
        }

        // A missing path is distinct from an unreadable or nonordinary path.
        static bool Exists(string path)
        {
            try
            {
                var attributes = File.GetAttributes(path);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Reparse point in publication path");
                return true;
            }
            catch (FileNotFoundException) { return false; }
            catch (DirectoryNotFoundException) { return false; }
        }

        void RequireTarget(UnifiedReleaseDescriptor descriptor)
        {
            if (!UnifiedReleaseTarget.Matches(descriptor, product, year))
                throw new InvalidDataException("Wrong publication target");
        }

        string VersionDirectory(UnifiedReleaseDescriptor descriptor)
            => Path.Combine(target, descriptor.Version.ToString(3));

        static byte[] ReadVersion(string directory, UnifiedReleaseDescriptor descriptor,
            CancellationToken token)
        {
            FolderReleaseIo.Ordinary(directory, token);
            string stem = UnifiedReleaseTarget.Stem(descriptor);
            string manifest = stem + "-release.txt", archive = stem + ".zip";
            var names = Directory.EnumerateFileSystemEntries(directory)
                .Select(path => Path.GetFileName(path)).ToArray();
            if (names.Length != 2 || !names.Contains(manifest, StringComparer.Ordinal) ||
                !names.Contains(archive, StringComparer.Ordinal))
                throw new InvalidDataException("Incomplete or unexpected published files");
            UnifiedReleaseTarget.RequireSame(descriptor, UnifiedReleaseDescriptor.Decode(
                FolderReleaseIo.Read(Path.Combine(directory, manifest), 4096, null, token)));
            byte[] bytes = FolderReleaseIo.Read(Path.Combine(directory, archive),
                PackageVerifier.MaxArchiveBytes, null, token);
            if (PackageVerifier.Sha256(bytes) != descriptor.ArchiveHash)
                throw new InvalidDataException("Published archive SHA256 mismatch");
            return bytes;
        }

        internal void Publish(UnifiedReleaseDescriptor descriptor, byte[] archive,
            PackageLayout layout, CancellationToken token)
        {
            RequireTarget(descriptor);
            if (archive == null || layout == null) throw new ArgumentNullException();
            if (archive.Length == 0 || archive.Length > PackageVerifier.MaxArchiveBytes)
                throw new InvalidDataException("Archive size");
            token.ThrowIfCancellationRequested();
            // Verify a private snapshot before touching the destination.
            byte[] snapshot = (byte[])archive.Clone();
            descriptor.Verify(snapshot, layout);
            byte[] encoded = descriptor.Encode();
            token.ThrowIfCancellationRequested();
            VersionStoreIo.MakeDirectory(target);
            string pointer = Path.Combine(target, "latest.txt");
            // The persistent lock file is never removed; the OS/SMB handle
            // releases the exclusive lease when the publisher process exits.
            using (VersionStoreIo.Lock(Path.Combine(target, ".publish.lock"), FileShare.None))
            {
                token.ThrowIfCancellationRequested();
                byte[] oldBytes = null;
                if (Exists(pointer))
                {
                    oldBytes = FolderReleaseIo.Read(pointer, 4096, null, token, true);
                    var old = UnifiedReleaseDescriptor.Decode(oldBytes);
                    RequireTarget(old);
                    if (descriptor.Version < old.Version)
                        throw new InvalidDataException("Publication downgrade");
                    if (descriptor.Version == old.Version)
                        UnifiedReleaseTarget.RequireSame(old, descriptor);
                    ReadVersion(VersionDirectory(old), old, token);
                }

                string final = VersionDirectory(descriptor);
                string stem = UnifiedReleaseTarget.Stem(descriptor);
                if (!Exists(final))
                {
                    string stage = Path.Combine(target, ".stage-" + Guid.NewGuid().ToString("N"));
                    Directory.CreateDirectory(stage);
                    VersionStoreIo.WriteNew(Path.Combine(stage, stem + ".zip"), snapshot);
                    VersionStoreIo.WriteNew(Path.Combine(stage, stem + "-release.txt"), encoded);
                    descriptor.Verify(ReadVersion(stage, descriptor, token), layout);
                    token.ThrowIfCancellationRequested();
                    // No overwrite; stage and final are on the same share.
                    Directory.Move(stage, final);
                }

                // An interrupted commit may have left a complete immutable
                // version without a pointer. Resume only on exact verified bytes.
                byte[] committed = ReadVersion(final, descriptor, token);
                if (!committed.SequenceEqual(snapshot))
                    throw new InvalidDataException("Immutable archive conflict");
                descriptor.Verify(committed, layout);
                if (oldBytes != null && oldBytes.SequenceEqual(encoded))
                    return; // exact retry is a no-op

                string temporary = Path.Combine(target, ".latest-" + Guid.NewGuid().ToString("N"));
                VersionStoreIo.WriteNew(temporary, encoded);
                token.ThrowIfCancellationRequested();
                if (oldBytes == null)
                {
                    if (Exists(pointer)) throw new InvalidDataException("Pointer appeared");
                    File.Move(temporary, pointer);
                }
                else
                {
                    if (!FolderReleaseIo.Read(pointer, 4096, null, token, true).SequenceEqual(oldBytes))
                        throw new InvalidDataException("Pointer changed during publication");
                    // Atomic replace only: no delete-then-move fallback.
                    File.Replace(temporary, pointer, null);
                }
                // Cancellation after the commit point cannot undo publication.
                UnifiedReleaseTarget.RequireSame(descriptor, UnifiedReleaseDescriptor.Decode(
                    FolderReleaseIo.Read(pointer, 4096, null, CancellationToken.None, true)));
            }
            // On error, leave any owned temporary stage/pointer for diagnosis.
            // Never remove existing versions, or clean a stranger's files.
        }
    }
}
