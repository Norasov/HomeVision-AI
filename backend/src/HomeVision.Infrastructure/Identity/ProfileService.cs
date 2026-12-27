using HomeVision.Application.DTOs;
using HomeVision.Application.Interfaces;
using HomeVision.Application.Responses;
using HomeVision.Domain.Entities;
using HomeVision.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace HomeVision.Infrastructure.Identity;

public class ProfileService(AppDbContext context, IListingCache cache) : IProfileService
{
    public async Task<GenericResponse<UserDto>> GetAsync(string userId, CancellationToken cancellationToken) =>
        await context.QueryUsers().SingleOrDefaultAsync(u => u.Id == userId, cancellationToken) is { } user
            ? GenericResponse<UserDto>.Ok(user)
            : NotFound();

    public async Task<GenericResponse<UserDto>> UpdateAsync(
        string userId, UpdateProfileDto dto, CancellationToken cancellationToken)
    {
        var hasDisplayName = !string.IsNullOrWhiteSpace(dto.DisplayName);
        if (dto.Bio is not null && !hasDisplayName)
            return GenericResponse<UserDto>.Fail(400, "Вместе с полем bio нужно поле displayName.");

        var user = await context.Users.SingleOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
            return NotFound();

        user.FullName = dto.FullName!.Trim();
        if (hasDisplayName)
        {
            var profile = await context.AuthorProfiles.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken);
            if (profile is null)
            {
                profile = new AuthorProfile { UserId = userId };
                context.AuthorProfiles.Add(profile);
            }

            profile.DisplayName = dto.DisplayName!.Trim();
            profile.Bio = dto.Bio?.Trim() ?? "";
        }

        await context.SaveChangesAsync(cancellationToken);

        // Имя автора лежит в кэше вместе с его публикациями (К-02)
        if (hasDisplayName)
        {
            var listingIds = await context.Listings.Where(l => l.AuthorId == userId).Select(l => l.Id).ToListAsync(CancellationToken.None);
            await cache.InvalidateAsync(listingIds);
        }

        return await GetAsync(userId, cancellationToken);
    }

    private static GenericResponse<UserDto> NotFound() => GenericResponse<UserDto>.Fail(404, "Пользователь не найден.");
}
