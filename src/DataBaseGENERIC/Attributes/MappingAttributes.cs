namespace DataBaseGENERIC;

[AttributeUsage(AttributeTargets.Class)]
public sealed class TableAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class ColumnAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

[AttributeUsage(AttributeTargets.Property)]
public sealed class KeyAttribute : Attribute { }

[AttributeUsage(AttributeTargets.Property)]
public sealed class IgnoreAttribute : Attribute { }

[AttributeUsage(AttributeTargets.Property)]
public sealed class RequiredAttribute : Attribute { }

/// <summary>Просит Source Generator создать SQL-схему для модели.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class GenerateSqlAttribute : Attribute { }
