using Mikew.NestCore.Helpers.Content;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace LetMeHatch.Core.Cloning;

/// <summary>Publish an immutable built-in pack directory from exact embedded bytes.</summary>
public static class IntegrationPackMaterializer
{
    public static bool IsAllowedPath(string path)
    {
        var parts = path.Split('/');
        if (!parts.All(AssetPathPolicy.SafeSegment))
            return false;
        if (parts.Length == 1)
            return string.Equals(parts[0], "content.json", StringComparison.Ordinal)
                || string.Equals(parts[0], "manifest.json", StringComparison.Ordinal);
        if (parts.Length == 2 && parts[0] == "i18n")
            return parts[1].EndsWith(".json", StringComparison.OrdinalIgnoreCase);
        if (parts.Length == 3 && parts[0] == "textures")
            return Enum.GetValues<LetMeHatch.EnumsAndStrings.Enums.TextureType>().Any(type =>
                string.Equals(parts[2], MaleCloneTexturePolicy.FileName(type), StringComparison.OrdinalIgnoreCase));
        return false;
    }

    public static string Publish(string cacheRoot, IReadOnlyDictionary<string, byte[]> files)
    {
        if (!files.ContainsKey("content.json") || files.Count == 0 || files.Keys.Any(p => !IsAllowedPath(p))
            || files.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != files.Count)
            throw new InvalidDataException("Invalid or ambiguous built-in integration inventory.");

        // Path and bytes both enter the identity; locale or texture changes produce a new directory.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var entry in files.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            hash.AppendData(Encoding.UTF8.GetBytes(entry.Key));
            hash.AppendData(new byte[] { 0 });
            hash.AppendData(SHA256.HashData(entry.Value));
        }
        var key = Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        Directory.CreateDirectory(cacheRoot);
        if (IsLink(cacheRoot))
            throw new IOException("Integration cache root is a symbolic link.");
        var target = Path.Combine(cacheRoot, key);
        if (Directory.Exists(target))
        {
            try
            {
                Verify(target, files);
                return target;
            }
            catch (IOException)
            {
                // Never overwrite a modified cache directory (or one owned by another tool).
                target = Path.Combine(cacheRoot, key + "-" + Guid.NewGuid().ToString("N"));
            }
        }

        var staging = Path.Combine(cacheRoot, $".stage-{Guid.NewGuid():N}");
        Directory.CreateDirectory(staging);
        try
        {
            foreach (var (relative, bytes) in files)
            {
                var destination = Path.Combine(staging, relative.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                using var stream = new FileStream(destination, FileMode.CreateNew, FileAccess.Write);
                stream.Write(bytes, 0, bytes.Length);
                stream.Flush(flushToDisk: true);
            }

            Verify(staging, files);
            try { Directory.Move(staging, target); }
            catch (IOException) when (Directory.Exists(target))
            {
                // A concurrent startup may have published the same immutable inventory.
                Verify(target, files);
            }
            return target;
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
    }

    private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static void Verify(string root, IReadOnlyDictionary<string, byte[]> files)
    {
        var observed = new HashSet<string>(StringComparer.Ordinal);
        void Walk(string directory, string relative)
        {
            if (IsLink(directory))
                throw new IOException("Integration cache contains a symbolic link.");
            foreach (var path in Directory.EnumerateFileSystemEntries(directory))
            {
                if (IsLink(path))
                    throw new IOException("Integration cache contains a symbolic link.");
                var key = relative + Path.GetFileName(path);
                if (Directory.Exists(path))
                    Walk(path, key + "/");
                else if (!files.TryGetValue(key, out var expected) || !File.ReadAllBytes(path).SequenceEqual(expected)
                    || !observed.Add(key))
                    throw new IOException($"Integration cache inventory differs at '{key}'.");
            }
        }
        Walk(root, "");
        if (observed.Count != files.Count)
            throw new IOException("Integration cache is incomplete.");
    }
}
