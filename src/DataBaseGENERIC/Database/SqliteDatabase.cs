using System.Collections.Concurrent;
using System.Reflection;
using Dapper;
using Microsoft.Data.Sqlite;

namespace DataBaseGENERIC;

/// <summary>Небольшой учебный CRUD-класс поверх SQLite и Dapper.</summary>
public sealed class SqliteDatabase : IAsyncDisposable
{
    private readonly SqliteConnection _connection;
    private static readonly ConcurrentDictionary<Type, EntityMap> Maps = new();

    public SqliteDatabase(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            ForeignKeys = true
        }.ToString());
    }

    public Task OpenAsync(CancellationToken cancellationToken = default) =>
        _connection.OpenAsync(cancellationToken);

    public async Task EnsureCreatedAsync<T>(CancellationToken cancellationToken = default)
    {
        var map = GetMap(typeof(T));
        var definitions = map.Properties.Select(p =>
        {
            var sqlType = GetSqlType(p.Property.PropertyType);
            if (p.IsKey) return $"{Quote(p.ColumnName)} INTEGER PRIMARY KEY AUTOINCREMENT";
            var required = p.IsRequired || (!IsNullable(p.Property.PropertyType) && p.Property.PropertyType.IsValueType);
            return $"{Quote(p.ColumnName)} {sqlType}{(required ? " NOT NULL" : string.Empty)}";
        });
        var sql = $"CREATE TABLE IF NOT EXISTS {Quote(map.TableName)} ({string.Join(", ", definitions)});";
        await _connection.ExecuteAsync(new CommandDefinition(sql, cancellationToken: cancellationToken));
    }

    public async Task<long> AddAsync<T>(T entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var map = GetMap(typeof(T));
        var properties = map.Properties.Where(p => !p.IsKey).ToArray();
        var columns = string.Join(", ", properties.Select(p => Quote(p.ColumnName)));
        var values = string.Join(", ", properties.Select(p => "@" + p.Property.Name));
        var sql = $"INSERT INTO {Quote(map.TableName)} ({columns}) VALUES ({values}); SELECT last_insert_rowid();";
        return await _connection.ExecuteScalarAsync<long>(new CommandDefinition(sql, entity, cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<T>> GetAllAsync<T>(CancellationToken cancellationToken = default)
    {
        var map = GetMap(typeof(T));
        var sql = $"SELECT {SelectColumns(map)} FROM {Quote(map.TableName)} ORDER BY {Quote(map.Key.ColumnName)};";
        var rows = await _connection.QueryAsync<T>(new CommandDefinition(sql, cancellationToken: cancellationToken));
        return rows.AsList();
    }

    public Task<T?> GetAsync<T>(long id, CancellationToken cancellationToken = default)
    {
        var map = GetMap(typeof(T));
        var sql = $"SELECT {SelectColumns(map)} FROM {Quote(map.TableName)} WHERE {Quote(map.Key.ColumnName)} = @Id LIMIT 1;";
        return _connection.QuerySingleOrDefaultAsync<T>(new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public async Task<int> UpdateAsync<T>(T entity, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(entity);
        var map = GetMap(typeof(T));
        var updates = map.Properties.Where(p => !p.IsKey).Select(p => $"{Quote(p.ColumnName)} = @{p.Property.Name}");
        var sql = $"UPDATE {Quote(map.TableName)} SET {string.Join(", ", updates)} WHERE {Quote(map.Key.ColumnName)} = @Id;";
        var parameters = new DynamicParameters(entity);
        parameters.Add("Id", map.Key.Property.GetValue(entity));
        return await _connection.ExecuteAsync(new CommandDefinition(sql, parameters, cancellationToken: cancellationToken));
    }

    public Task<int> DeleteAsync<T>(long id, CancellationToken cancellationToken = default)
    {
        var map = GetMap(typeof(T));
        var sql = $"DELETE FROM {Quote(map.TableName)} WHERE {Quote(map.Key.ColumnName)} = @Id;";
        return _connection.ExecuteAsync(new CommandDefinition(sql, new { Id = id }, cancellationToken: cancellationToken));
    }

    public ValueTask DisposeAsync() => _connection.DisposeAsync();

    private static EntityMap GetMap(Type type) => Maps.GetOrAdd(type, BuildMap);

    private static EntityMap BuildMap(Type type)
    {
        var table = type.GetCustomAttribute<TableAttribute>()?.Name ?? type.Name;
        var properties = type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.GetCustomAttribute<IgnoreAttribute>() is null)
            .Select(p => new PropertyMap(p, p.GetCustomAttribute<ColumnAttribute>()?.Name ?? p.Name,
                p.GetCustomAttribute<KeyAttribute>() is not null, p.GetCustomAttribute<RequiredAttribute>() is not null))
            .ToArray();
        var keys = properties.Where(p => p.IsKey).ToArray();
        if (keys.Length != 1) throw new InvalidOperationException($"Тип {type.Name} должен иметь ровно одно свойство [Key].");
        if (keys[0].Property.PropertyType != typeof(int) && keys[0].Property.PropertyType != typeof(long))
            throw new InvalidOperationException("Для учебной SQLite-библиотеки [Key] должен иметь тип int или long.");
        if (properties.Select(p => p.ColumnName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != properties.Length)
            throw new InvalidOperationException($"В типе {type.Name} есть повторяющиеся имена столбцов.");
        return new EntityMap(table, properties, keys[0]);
    }

    private static string SelectColumns(EntityMap map) =>
        string.Join(", ", map.Properties.Select(p => $"{Quote(p.ColumnName)} AS {Quote(p.Property.Name)}"));

    private static string Quote(string identifier) => $"\"{identifier.Replace("\"", "\"\"", StringComparison.Ordinal)}\"";

    private static bool IsNullable(Type type) => Nullable.GetUnderlyingType(type) is not null || !type.IsValueType;

    private static string GetSqlType(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || type == typeof(Guid) || type == typeof(DateTime) || type == typeof(DateTimeOffset)) return "TEXT";
        if (type == typeof(bool) || type == typeof(byte) || type == typeof(short) || type == typeof(int) || type == typeof(long)) return "INTEGER";
        if (type == typeof(float) || type == typeof(double) || type == typeof(decimal)) return "REAL";
        if (type == typeof(byte[])) return "BLOB";
        throw new NotSupportedException($"Тип {type.Name} пока не поддерживается.");
    }

    private sealed record PropertyMap(PropertyInfo Property, string ColumnName, bool IsKey, bool IsRequired);
    private sealed record EntityMap(string TableName, PropertyMap[] Properties, PropertyMap Key);
}
