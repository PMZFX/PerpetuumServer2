using Microsoft.Data.SqlClient;
using System.Collections.Concurrent;
using System.Data;
using System.Transactions;

namespace Perpetuum.Data
{
    /// <summary>
    /// Keeps the auto-enlisted SQL connection open for the lifetime of an ambient transaction.
    /// This lets SqlClient retain its lightweight, promotable transaction while successive
    /// DbQuery calls share one physical resource manager instead of forcing an MSDTC promotion.
    /// </summary>
    public sealed class AmbientDbConnectionFactory
    {
        private readonly string _connectionString;
        private readonly ConcurrentDictionary<string, AmbientConnection> _connections = new();

        public AmbientDbConnectionFactory(string connectionString)
        {
            var builder = new SqlConnectionStringBuilder(connectionString)
            {
                Enlist = true,
            };

            _connectionString = builder.ConnectionString;
        }

        public IDbConnection CreateConnection()
        {
            Transaction? transaction = Transaction.Current;
            if (transaction is null)
            {
                return new SqlConnection(_connectionString);
            }

            string transactionId = transaction.TransactionInformation.LocalIdentifier;
            AmbientConnection connection = _connections.GetOrAdd(
                transactionId,
                ignored => new AmbientConnection(
                    new SqlConnection(_connectionString),
                    transaction,
                    () => _connections.TryRemove(transactionId, out _)));

            return new AmbientConnectionLease(connection);
        }

        private sealed class AmbientConnection
        {
            private readonly object _sync = new();
            private readonly SqlConnection _connection;
            private readonly Transaction _transaction;
            private readonly Action _remove;
            private bool _disposed;

            public AmbientConnection(SqlConnection connection, Transaction transaction, Action remove)
            {
                _connection = connection;
                _transaction = transaction;
                _remove = remove;
                _transaction.TransactionCompleted += OnTransactionCompleted;
            }

            public string ConnectionString
            {
                get => _connection.ConnectionString;
                set => _connection.ConnectionString = value;
            }

            public int ConnectionTimeout => _connection.ConnectionTimeout;
            public string Database => _connection.Database;
            public ConnectionState State => _connection.State;

            public void Open()
            {
                lock (_sync)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    if (_connection.State == ConnectionState.Open)
                    {
                        return;
                    }

                    // Opening inside the ambient scope is intentional. SqlClient's automatic
                    // enlistment is what establishes the promotable single-phase transaction;
                    // calling EnlistTransaction manually here promotes immediately on Linux.
                    _connection.Open();
                }
            }

            public void ChangeDatabase(string databaseName)
            {
                lock (_sync)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    _connection.ChangeDatabase(databaseName);
                }
            }

            public IDbTransaction BeginTransaction(System.Data.IsolationLevel isolationLevel)
            {
                lock (_sync)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    return _connection.BeginTransaction(isolationLevel);
                }
            }

            public IDbCommand CreateCommand()
            {
                lock (_sync)
                {
                    ObjectDisposedException.ThrowIf(_disposed, this);
                    return _connection.CreateCommand();
                }
            }

            private void OnTransactionCompleted(object? sender, TransactionEventArgs eventArgs)
            {
                lock (_sync)
                {
                    if (_disposed)
                    {
                        return;
                    }

                    _disposed = true;
                    _transaction.TransactionCompleted -= OnTransactionCompleted;
                    _connection.Dispose();
                }

                _remove();
            }
        }

        private sealed class AmbientConnectionLease(AmbientConnection connection) : IDbConnection
        {
            public string ConnectionString
            {
                get => connection.ConnectionString;
                set => connection.ConnectionString = value;
            }

            public int ConnectionTimeout => connection.ConnectionTimeout;
            public string Database => connection.Database;
            public ConnectionState State => connection.State;

            public IDbTransaction BeginTransaction() => BeginTransaction(System.Data.IsolationLevel.Unspecified);
            public IDbTransaction BeginTransaction(System.Data.IsolationLevel isolationLevel) => connection.BeginTransaction(isolationLevel);
            public void ChangeDatabase(string databaseName) => connection.ChangeDatabase(databaseName);
            public void Close() { }
            public IDbCommand CreateCommand() => connection.CreateCommand();
            public void Open() => connection.Open();
            public void Dispose() { }
        }
    }
}
