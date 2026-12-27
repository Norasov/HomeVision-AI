using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HomeVision.Infrastructure.Data;

/// <summary>Хранит значение в столбце jsonb. Работает и с PostgreSQL, и с InMemory в тестах.</summary>
public class JsonColumnConverter<T>() : ValueConverter<T, string>(
    value => JsonSerializer.Serialize(value, PlanSerializer.Options),
    json => JsonSerializer.Deserialize<T>(json, PlanSerializer.Options)!);
