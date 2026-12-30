using Microsoft.Extensions.Options;
using TaskFlow.Application.Common.Interfaces;
using TaskFlow.Application.Common.Settings;

namespace TaskFlow.Infrastructure.Services.Media;

/// <summary>
/// Local disk implementation of <see cref="IMediaStorage"/> ported from Uhda,
/// with strict path-traversal protection and atomic <c>.part</c> file writes.
/// </summary>
public sealed class LocalFileMediaStorage : IMediaStorage
{
    public string RootDirectory { get; }

    public LocalFileMediaStorage(IOptions<MediaSettings> options)
        : this(ResolveRootDirectory(options.Value))
    {
    }

    public LocalFileMediaStorage(string rootDirectory)
    {
        RootDirectory = Path.GetFullPath(rootDirectory);
    }

    public static string ResolveRootDirectory(MediaSettings settings)
    {
        if (!string.IsNullOrWhiteSpace(settings.RootDir))
            return Path.GetFullPath(settings.RootDir.Trim());

        var env = Environment.GetEnvironmentVariable("MEDIA_ROOT_DIR");
        if (!string.IsNullOrWhiteSpace(env))
            return Path.GetFullPath(env.Trim());

        if (OperatingSystem.IsWindows())
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(
                string.IsNullOrEmpty(localAppData) ? Path.GetTempPath() : localAppData,
                "TaskFlow",
                "media");
        }

        return "/var/lib/taskflow/media";
    }

    public async Task<string> SaveRawTempAsync(Guid assetId, byte[] bytes, CancellationToken cancellationToken = default)
    {
        var key = $"tmp/{assetId:N}.raw";
        var fullPath = ResolveSafePath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await WriteAtomicAsync(fullPath, bytes, cancellationToken);
        return key;
    }

    public async Task<byte[]?> ReadRawTempAsync(string? tempPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tempPath))
            return null;

        try
        {
            var fullPath = ResolveSafePath(tempPath);
            if (!File.Exists(fullPath))
                return null;
            return await File.ReadAllBytesAsync(fullPath, cancellationToken);
        }
        catch
        {
            return null;
        }
    }

    public Task<Stream?> OpenReadRawTempAsync(string? tempPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tempPath))
            return Task.FromResult<Stream?>(null);

        try
        {
            var fullPath = ResolveSafePath(tempPath);
            return Task.FromResult(OpenReadStreamIfExists(fullPath));
        }
        catch
        {
            return Task.FromResult<Stream?>(null);
        }
    }

    public Task TryDeleteRawTempAsync(string? tempPath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(tempPath))
            return Task.CompletedTask;

        try
        {
            var fullPath = ResolveSafePath(tempPath);
            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch
        {
            // Best-effort temp cleanup.
        }

        return Task.CompletedTask;
    }

    public async Task SaveObjectAsync(string storageKey, byte[] bytes, CancellationToken cancellationToken = default)
    {
        var fullPath = ResolveSafePath(storageKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await WriteAtomicAsync(fullPath, bytes, cancellationToken);
    }

    public async Task<byte[]?> ReadObjectAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            return null;

        var fullPath = ResolveSafePath(storageKey);
        if (!File.Exists(fullPath))
            return null;

        return await File.ReadAllBytesAsync(fullPath, cancellationToken);
    }

    public Task<Stream?> OpenReadObjectAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            return Task.FromResult<Stream?>(null);

        var fullPath = ResolveSafePath(storageKey);
        return Task.FromResult(OpenReadStreamIfExists(fullPath));
    }

    public Task DeleteObjectIfExistsAsync(string? storageKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
            return Task.CompletedTask;

        try
        {
            var fullPath = ResolveSafePath(storageKey);
            if (File.Exists(fullPath))
                File.Delete(fullPath);
        }
        catch
        {
            // Best-effort delete.
        }

        return Task.CompletedTask;
    }

    private string ResolveSafePath(string relativeKey)
    {
        var candidate = relativeKey.Trim();
        if (string.IsNullOrWhiteSpace(candidate)
            || candidate.StartsWith('/')
            || candidate.Contains('\\')
            || candidate.Contains('\0')
            || candidate.Any(char.IsControl)
            || candidate.Contains("..", StringComparison.Ordinal)
            || candidate.Contains("%2e", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("%2f", StringComparison.OrdinalIgnoreCase)
            || candidate.Contains("%5c", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Storage path traversal blocked.");
        }

        var segments = candidate.Split('/');
        foreach (var seg in segments)
        {
            if (seg.Length == 0 || seg is "." or "..")
                throw new InvalidOperationException("Storage path traversal blocked.");
        }

        var combined = Path.GetFullPath(Path.Combine(RootDirectory, Path.Combine(segments)));
        var rootWithSep = RootDirectory.EndsWith(Path.DirectorySeparatorChar)
            ? RootDirectory
            : RootDirectory + Path.DirectorySeparatorChar;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!combined.StartsWith(rootWithSep, comparison))
            throw new InvalidOperationException("Storage path escapes root directory.");

        return combined;
    }

    private static Stream? OpenReadStreamIfExists(string fullPath)
    {
        try
        {
            return new FileStream(
                fullPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read | FileShare.Delete,
                bufferSize: 64 * 1024,
                useAsync: true);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static async Task WriteAtomicAsync(string destPath, byte[] bytes, CancellationToken cancellationToken)
    {
        var stage = $"{destPath}.{Guid.NewGuid():N}.part";
        try
        {
            await File.WriteAllBytesAsync(stage, bytes, cancellationToken);
            File.Move(stage, destPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(stage))
                File.Delete(stage);
        }
    }
}
