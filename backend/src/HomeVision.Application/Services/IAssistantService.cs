using HomeVision.Application.DTOs;
using HomeVision.Application.Responses;

namespace HomeVision.Application.Services;

public interface IAssistantService
{
    Task<GenericResponse<AssistantReplyDto>> SendAsync(AssistantMessageDto dto, CancellationToken cancellationToken);
}
