using System.Text.Json;
using HomeVision.Application.DTOs;
using HomeVision.Domain.Planning;

namespace HomeVision.Application.Services;

/// <summary>
/// Каталог оформления. Допустимые сочетания заданы в catalog.v1.json, тот же файл читает сайт.
/// Готовый файл не меняется: на его коды ссылаются сохранённые проекты.
/// </summary>
public class AppearanceCatalog
{
    private const string ErrorCode = "appearance";

    private readonly CatalogFile _catalog = Load();

    /// <summary>Возвращает проверенное оформление или первую ошибку с именем поля.</summary>
    public Result<Appearance> Validate(AppearanceDto dto, Plan plan)
    {
        if (plan.Mode != PlanMode.House || plan.Site is null)
            return Result<Appearance>.Fail(ErrorCode, "Поле appearance: оформление есть только у дома на участке.");
        if (dto.SchemaVersion != _catalog.SchemaVersion)
            return Fail("schemaVersion", $"поддерживается версия {_catalog.SchemaVersion}.");
        if (dto.CatalogVersion != _catalog.CatalogVersion)
            return Fail("catalogVersion", $"поддерживается версия {_catalog.CatalogVersion}.");
        if (_catalog.Styles.FirstOrDefault(s => s.Id == dto.StyleId) is not { } style)
            return Fail("styleId", "такого стиля нет в каталоге.");
        if (style.Variants.FirstOrDefault(v => v.Id == dto.VariantId) is not { } variant)
            return Fail("variantId", "у стиля нет такого варианта.");
        if (dto.AppearanceSeed is not >= 0)
            return Fail("appearanceSeed", $"от 0 до {int.MaxValue}.");

        // Крышу человек меняет сам, остальное должно совпасть с выбранным вариантом
        if (_catalog.RoofTypes.FirstOrDefault(t => t.Id == dto.RoofType) is not { } roof)
            return Fail("roofType", $"одно из значений: {string.Join(", ", _catalog.RoofTypes.Select(t => t.Id))}.");
        if (dto.RisePer1000 is not { } rise || !roof.RisesPer1000.Contains(rise))
            return Fail("risePer1000", $"для этой крыши: {string.Join(", ", roof.RisesPer1000)}.");
        var overhangs = _catalog.OverhangsMm.Where(o => o <= style.MaxOverhangMm).ToList();
        if (dto.OverhangMm is not { } overhang || !overhangs.Contains(overhang))
            return Fail("overhangMm", $"для этого стиля: {string.Join(", ", overhangs)}.");

        (string Field, string? Actual, string Expected)[] codes =
        [
            ("roofMaterialId", dto.RoofMaterialId, variant.RoofMaterialId),
            ("wallMaterialId", dto.WallMaterialId, variant.WallMaterialId),
            ("accentMaterialId", dto.AccentMaterialId, variant.AccentMaterialId),
            ("baseMaterialId", dto.BaseMaterialId, variant.BaseMaterialId),
            ("frameId", dto.FrameId, variant.FrameId),
            ("trimId", dto.TrimId, variant.TrimId),
            ("entranceId", dto.EntranceId, variant.EntranceId),
            ("lightingId", dto.LightingId, variant.LightingId),
            ("detailVariantId", dto.DetailVariantId, variant.DetailVariantId)
        ];
        foreach (var (field, actual, expected) in codes)
        {
            if (actual != expected)
                return Fail(field, $"у этого варианта — {expected}.");
        }

        return Result<Appearance>.Ok(new Appearance(
            _catalog.SchemaVersion, _catalog.CatalogVersion, style.Id, variant.Id, dto.AppearanceSeed.Value,
            roof.Id, variant.RoofMaterialId, rise, overhang,
            variant.WallMaterialId, variant.AccentMaterialId, variant.BaseMaterialId,
            variant.FrameId, variant.TrimId, variant.EntranceId, variant.LightingId, variant.DetailVariantId));
    }

    private static Result<Appearance> Fail(string field, string message) =>
        Result<Appearance>.Fail(ErrorCode, $"Поле appearance.{field}: {message}");

    private static CatalogFile Load()
    {
        using var stream = typeof(AppearanceCatalog).Assembly.GetManifestResourceStream("catalog.v1.json")!;
        return JsonSerializer.Deserialize<CatalogFile>(stream, JsonSerializerOptions.Web)!;
    }

    // Из файла читается только нужное серверу. Цвета и размеры деталей нужны сайту
    private sealed record CatalogFile(
        int SchemaVersion, int CatalogVersion, List<RoofOption> RoofTypes, List<int> OverhangsMm, List<Style> Styles);

    private sealed record RoofOption(string Id, List<int> RisesPer1000);

    private sealed record Style(string Id, int MaxOverhangMm, List<Variant> Variants);

    private sealed record Variant(
        string Id, string RoofMaterialId, string WallMaterialId, string AccentMaterialId, string BaseMaterialId,
        string FrameId, string TrimId, string EntranceId, string LightingId, string DetailVariantId);
}
