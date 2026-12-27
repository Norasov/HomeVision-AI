using HomeVision.Domain.Planning;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace HomeVision.Infrastructure.Data;

/// <summary>Преобразователь EF Core: работает и с PostgreSQL, и с InMemory в тестах.</summary>
public class PlanConverter() : ValueConverter<Plan, string>(
    plan => PlanSerializer.Serialize(plan),
    json => PlanSerializer.Deserialize(json));
