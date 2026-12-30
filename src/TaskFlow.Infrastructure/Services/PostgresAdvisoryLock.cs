using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using Npgsql;
using TaskFlow.Application.Common.Interfaces;

namespace TaskFlow.Infrastructure.Services;

/// <summary>
/// Cross-instance non-blocking advisory lock backed by PostgreSQL <c>pg_try_advisory_lock</c>.
/// Each acquired lease owns a dedicated <see cref="NpgsqlConnection"/> so the lock stays bound
/// to the session and is automatically released by PostgreSQL if the process crashes.
/// </summary>
public sealed class PostgresAdvisoryLock : IDistributedLock
{
    private readonly string _connectionString;

    public PostgresAdvisoryLock(string connectionString)
    {
        _connectionString = connectionString;
    }

    public async Task<IAsyncDisposable?> TryAcquireAsync(string lockName, CancellationToken cancellationToken = default)
    {
        var key = ComputeLockKey(lockName);
        var connection = new NpgsqlConnection(_connectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
            await using var cmd = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", connection);
            cmd.Parameters.AddWithValue("key", key);
            var acquired = (bool)(await cmd.ExecuteScalarAsync(cancellationToken) ?? false);
            if (!acquired)
            {
                await connection.DisposeAsync();
                return null;
            }

            return new AdvisoryLockLease(connection, key);
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    private static long ComputeLockKey(string lockName)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(lockName));
        return BinaryPrimitives.ReadInt64BigEndian(hash);
    }

    private sealed class AdvisoryLockLease(NpgsqlConnection connection, long key) : IAsyncDisposable
    {
        private int _disposed;

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            try
            {
                await using var cmd = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", connection);
                cmd.Parameters.AddWithValue("key", key);
                await cmd.ExecuteScalarAsync(CancellationToken.None);
            }
            catch
            {
                // If the connection broke, PostgreSQL automatically releases session advisory locks.
            }
            finally
            {
                await connection.DisposeAsync();
            }
        }
    }
}
