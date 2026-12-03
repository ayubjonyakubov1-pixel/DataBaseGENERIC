
using DataBaseGENERIC;
using DataBaseGENERIC.Generated;

var databasePath = Path.Combine(AppContext.BaseDirectory, "demo.db");

await using var db = new SqliteDatabase(databasePath);

await db.OpenAsync();
await db.EnsureCreatedAsync<User>();

Console.WriteLine("SQL, созданный Source Generator:");
Console.WriteLine(UserGeneratedSql.CreateTableSql);

// CREATE
var id = await db.AddAsync(new User
{
    Name = "Айюб",
    Email = "ayub@example.com"
});

Console.WriteLine($"\nCREATE: добавлен пользователь ID = {id}");

// READ
var user = await db.GetAsync<User>(id);

if (user is null)
{
    throw new InvalidOperationException("Пользователь не найден.");
}

Console.WriteLine($"READ: {user.Id}: {user.Name} ({user.Email})");

// UPDATE
user.Name = "Айюб (обновлено)";

var updated = await db.UpdateAsync(user);

Console.WriteLine($"UPDATE: изменено записей: {updated}");

var updatedUser = await db.GetAsync<User>(id);

Console.WriteLine(
    $"После обновления: {updatedUser?.Name}");

// DELETE
var deleted = await db.DeleteAsync<User>(id);

Console.WriteLine($"DELETE: удалено записей: {deleted}");

// Проверка удаления
var deletedUser = await db.GetAsync<User>(id);

Console.WriteLine(
    deletedUser is null
        ? "Проверка: пользователь успешно удалён."
        : "Ошибка: пользователь всё ещё существует.");

Console.WriteLine("\nДемонстрация CRUD завершена.");

[Table("Users")]
[GenerateSql]
public sealed class User
{
    [Key]
    public long Id { get; set; }

    [Required]
    public string Name { get; set; } = string.Empty;

    public string? Email { get; set; }
}

