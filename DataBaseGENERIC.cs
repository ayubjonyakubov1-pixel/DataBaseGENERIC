// Нужны NuGet-пакеты: Dapper, Microsoft.Data.Sqlite
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Data.Sqlite;

namespace DataBaseGENERIC;

// ======================= Программа =======================
public static class Program
{
    public static async Task Main(string[] args)
    {
        var sw = Stopwatch.StartNew();

        await using var db = new UserDB("users.db");
        await db.OpenAsync();
        await db.EnsureCreatedAsync();

        var u = new User(0, "Ayubjon", "a@mail.com");
        await db.AddAsync(u);                       // u.Id теперь заполнен
        Console.WriteLine($"Добавлен: {u}");

        await db.UpdateAsync(u with { Name = "Новое имя" });
        Console.WriteLine($"Найдено: {(await db.FindByNameAsync("Нов")).Count}");
        Console.WriteLine($"Всего: {(await db.GetAllAsync()).Count}");

        await db.DeleteAsync(u.Id);

        await db.CloseAsync();
        sw.Stop();
        Console.WriteLine($"{sw.ElapsedMilliseconds} ms");
    }
}

// ======================= Атрибуты =======================
/// <summary>Первичный ключ (INTEGER PRIMARY KEY AUTOINCREMENT)</summary>
[AttributeUsage(AttributeTargets.Property)] public class KeyAttribute : Attribute { }

/// <summary>Свойство не попадает в БД</summary>
[AttributeUsage(AttributeTargets.Property)] public class IgnoreAttribute : Attribute { }

/// <summary>Имя таблицы вместо имени класса</summary>
[AttributeUsage(AttributeTargets.Class)]
public class TableAttribute(string name) : Attribute { public string Name { get; } = name; }

/// <summary>Имя колонки вместо имени свойства</summary>
[AttributeUsage(AttributeTargets.Property)]
public class ColumnAttribute(string name) : Attribute { public string Name { get; } = name; }

/// <summary>NOT NULL</summary>
[AttributeUsage(AttributeTargets.Property)] public class RequiredAttribute : Attribute { }

/// <summary>UNIQUE</summary>
[AttributeUsage(AttributeTargets.Property)] public class UniqueAttribute : Attribute { }

/// <summary>Создать индекс по колонке</summary>
[AttributeUsage(AttributeTargets.Property)] public class IndexAttribute : Attribute { }

// ======================= Генератор SQL =======================
// Для каждого типа T строится один раз (статический конструктор).
public static class Gen<T> where T : notnull
{
    public static readonly string Table =
        typeof(T).GetCustomAttribute<TableAttribute>()?.Name ?? typeof(T).Name;

    public static readonly PropertyInfo[] Props = typeof(T)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanRead && p.GetCustomAttribute<IgnoreAttribute>() == null)
        .ToArray();

    public static readonly PropertyInfo Key =
        Props.FirstOrDefault(p => p.GetCustomAttribute<KeyAttribute>() != null)
        ?? Props.FirstOrDefault(p => p.Name == "Id")
        ?? throw new InvalidOperationException($"{Table}: нужен [Key] или свойство Id");

    public static readonly string Create, Insert, Update, SelectAll, SelectOne, Delete;
    public static readonly string[] Indexes;

    /// <summary>Имя колонки в БД для свойства</summary>
    public static string Col(PropertyInfo p) =>
        p.GetCustomAttribute<ColumnAttribute>()?.Name ?? p.Name;

    static Gen()
    {
        var data = Props.Where(p => p != Key).ToArray();

        var defs = Props.Select(p => p == Key
            ? $"\"{Col(p)}\" INTEGER PRIMARY KEY AUTOINCREMENT"
            : $"\"{Col(p)}\" {SqlType(p.PropertyType)}{Constraints(p)}");

        var cols   = string.Join(", ", data.Select(p => $"\"{Col(p)}\""));
        var pars   = string.Join(", ", data.Select(p => "@" + p.Name));
        var sets   = string.Join(", ", data.Select(p => $"\"{Col(p)}\" = @{p.Name}"));
        var where  = $"WHERE \"{Col(Key)}\" = @{Key.Name}";
        // алиасы, чтобы Dapper нашёл свойства, даже если колонка названа иначе
        var select = string.Join(", ", Props.Select(p => $"\"{Col(p)}\" AS \"{p.Name}\""));

        Create    = $"CREATE TABLE IF NOT EXISTS \"{Table}\" ({string.Join(", ", defs)})";
        Insert    = $"INSERT INTO \"{Table}\" ({cols}) VALUES ({pars}); SELECT last_insert_rowid();";
        Update    = $"UPDATE \"{Table}\" SET {sets} {where}";
        SelectAll = $"SELECT {select} FROM \"{Table}\"";
        SelectOne = $"{SelectAll} {where}";
        Delete    = $"DELETE FROM \"{Table}\" {where}";

        Indexes = Props
            .Where(p => p.GetCustomAttribute<IndexAttribute>() != null)
            .Select(p => $"CREATE INDEX IF NOT EXISTS \"IX_{Table}_{Col(p)}\" ON \"{Table}\" (\"{Col(p)}\")")
            .ToArray();
    }

    static string Constraints(PropertyInfo p)
    {
        var s = "";
        if (p.GetCustomAttribute<RequiredAttribute>() != null) s += " NOT NULL";
        if (p.GetCustomAttribute<UniqueAttribute>() != null)   s += " UNIQUE";
        return s;
    }

    static string SqlType(Type t)
    {
        t = Nullable.GetUnderlyingType(t) ?? t;
        if (t == typeof(int) || t == typeof(long) || t == typeof(short)
            || t == typeof(byte) || t == typeof(bool) || t.IsEnum) return "INTEGER";
        if (t == typeof(double) || t == typeof(float) || t == typeof(decimal)) return "REAL";
        if (t == typeof(byte[])) return "BLOB";
        return "TEXT"; // string, DateTime, Guid и т.д.
    }

    public static DynamicParameters KeyParam(long id)
    {
        var p = new DynamicParameters();
        p.Add(Key.Name, id);
        return p;
    }
}

// ======================= Базовый класс: подключение + CRUD =======================
public class AnyDB<T> : SqliteConnection where T : notnull
{
    public AnyDB(string path) : base("Data Source=" + path) { }

    public async Task EnsureCreatedAsync()
    {
        await this.ExecuteAsync(Gen<T>.Create);
        foreach (var sql in Gen<T>.Indexes) await this.ExecuteAsync(sql);
    }

    /// <summary>Вставляет запись, записывает Id обратно в объект и возвращает его.</summary>
    public async Task<long> AddAsync(T item)
    {
        var id = await this.ExecuteScalarAsync<long>(Gen<T>.Insert, item);
        if (Gen<T>.Key.CanWrite)
            Gen<T>.Key.SetValue(item, Convert.ChangeType(id, Gen<T>.Key.PropertyType));
        return id;
    }

    public async Task<List<T>> GetAllAsync() =>
        (await this.QueryAsync<T>(Gen<T>.SelectAll)).AsList();

    public Task<T?> GetAsync(long id) =>
        this.QueryFirstOrDefaultAsync<T?>(Gen<T>.SelectOne, Gen<T>.KeyParam(id));

    public async Task<bool> UpdateAsync(T item) =>
        await this.ExecuteAsync(Gen<T>.Update, item) > 0;

    public async Task<bool> DeleteAsync(long id) =>
        await this.ExecuteAsync(Gen<T>.Delete, Gen<T>.KeyParam(id)) > 0;
}

// ======================= Пример модели и наследника =======================
[Table("users")]
public record User(
    [property: Key] long Id,
    [property: Required, Index] string Name,
    [property: Unique, Column("e_mail")] string? Email);

public class UserDB : AnyDB<User>
{
    public UserDB(string path) : base(path) { }

    public async Task<List<User>> FindByNameAsync(string name) =>
        (await this.QueryAsync<User>(
            $"{Gen<User>.SelectAll} WHERE \"Name\" LIKE @n",
            new { n = $"%{name}%" })).AsList();
}
