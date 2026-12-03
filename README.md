# DataBaseGENERIC

**Минималистичная учебная библиотека для быстрого знакомства с SQLite в C# / .NET 10.**

Проект не пытается заменить Entity Framework Core. Его задача — на небольшом примере показать, как устроены атрибуты, CRUD, асинхронный доступ к SQLite, Reflection и Source Generator.

## Что демонстрирует проект

- SQLite через `Microsoft.Data.Sqlite`.
- Выполнение SQL через Dapper.
- Атрибуты `[Table]`, `[Column]`, `[Key]`, `[Required]`, `[Ignore]`.
- Reflection и кеширование метаданных модели.
- Асинхронные CRUD-методы с `CancellationToken`.
- Отдельный Roslyn Source Generator, который создаёт SQL `CREATE TABLE` для моделей с `[GenerateSql]`.
- Небольшой Demo-проект, который показывает результат генерации.

## Требования

- .NET SDK 10.0.
- Доступ к NuGet для восстановления пакетов.

## Быстрый запуск

Из корня репозитория:

```bash
dotnet restore DataBaseGENERIC.sln
dotnet build DataBaseGENERIC.sln
dotnet run --project examples/DataBaseGENERIC.Demo/DataBaseGENERIC.Demo.csproj
```

## Пример модели

```csharp
using DataBaseGENERIC;

[Table("Users")]
[GenerateSql]
public sealed class User
{
    [Key] public long Id { get; set; }
    [Required] public string Name { get; set; } = string.Empty;
    public string? Email { get; set; }
}
```

Source Generator создаёт класс `UserGeneratedSql` в пространстве имён `DataBaseGENERIC.Generated`. В нём доступны `TableName` и `CreateTableSql`. Это учебная демонстрация compile-time генерации; CRUD в примере использует Reflection-метаданные библиотеки.

## Пример CRUD

```csharp
await using var db = new SqliteDatabase("app.db");
await db.OpenAsync();
await db.EnsureCreatedAsync<User>();

var id = await db.AddAsync(new User { Name = "Alex" });
var users = await db.GetAllAsync<User>();
var user = await db.GetAsync<User>(id);
if (user is not null)
{
    user.Name = "Alex Updated";
    await db.UpdateAsync(user);
}
await db.DeleteAsync<User>(id);
```

Все методы работы с БД имеют асинхронные варианты и принимают необязательный `CancellationToken`.

## Структура

```text
DataBaseGENERIC/
├── src/
│   ├── DataBaseGENERIC/              # SQLite + Dapper + Reflection + Async CRUD
│   └── DataBaseGENERIC.Generator/    # Roslyn Source Generator
├── examples/
│   └── DataBaseGENERIC.Demo/         # Демонстрационное приложение
├── DataBaseGENERIC.sln
├── global.json
├── README.md
└── LICENSE
```

## Границы проекта

Это учебный CRUD-инструмент, а не production ORM. Здесь намеренно нет LINQ-провайдера, change tracking, lazy loading, сложных связей, миграций, пагинации и универсальной абстракции над разными СУБД. Для крупных приложений и сложных моделей используйте EF Core или другой подходящий ORM.

## Важно

- `EnsureCreatedAsync` создаёт только отсутствующую таблицу; он не обновляет схему уже существующей таблицы.
- Для простоты первичный ключ должен быть один и иметь тип `int` или `long`.
- Source Generator в текущем учебном примере генерирует SQL-схему, но не заменяет Reflection CRUD-слоя.
- Перед использованием в реальном приложении добавьте тесты, миграции и обработку сценариев конкретного проекта.

## Лицензия

MIT.
