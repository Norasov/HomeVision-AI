using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Interfaces;

public interface IPasswordResetService
{
    Task<GenericResponse<object?>> RequestAsync(ForgotPasswordDto dto, CancellationToken cancellationToken);

    Task<GenericResponse<object?>> ResetAsync(ResetPasswordDto dto);
}
