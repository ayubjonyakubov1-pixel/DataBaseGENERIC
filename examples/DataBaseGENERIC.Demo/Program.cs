using DataBaseGENERIC;
using DataBaseGENERIC.Generated;

var databasePath = Path.Combine(AppContext.BaseDirectory, "demo.db");
await using var db = new SqliteDatabase(databasePath);
await db.OpenAsync();
await db.EnsureCreatedAsync<User>();

Console.WriteLine("SQL, созданный Source Generator:");
Console.WriteLine(UserGeneratedSql.CreateTableSql);

var id = await db.AddAsync(new User { Name = "Айюб", Email = "ayub@example.com" });
Console.WriteLine($"Добавлен пользователь с ID: {id}");

var users = await db.GetAllAsync<User>();
foreach (var user in users)
    Console.WriteLine($"{user.Id}: {user.Name} ({user.Email})");

var saved = await db.GetAsync<User>(id);
if (saved is not null)
{
    saved.Name = "Айюб (обновлено)";
    await db.UpdateAsync(saved);
}

Console.WriteLine("Демонстрация завершена.");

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
