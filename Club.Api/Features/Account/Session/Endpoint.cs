using Club.Common;
using Club.Services;

namespace Club.Features.Account.Session;

public class Endpoint(IKeycloakSessionService sessionService) : EndpointWithoutRequest<List<AccountSessionResponse>>
{
    public override void Configure()
    {
        Get("/account/session");
        Description(x => x.WithName("AccountSession"));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var userId = Helpers.GetCurrentUserId(HttpContext);
        if (userId == null)
        {
            await Send.UnauthorizedAsync(ct);
            return;
        }

        var sessions = await sessionService.GetOfflineSessionsAsync(userId.Value, ct);
        if (sessions is null)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        var response = sessions
            .Select(session => new AccountSessionResponse
            {
                Id = session.Id,
                IpAddress = session.IpAddress,
                Start = session.Start,
                LastAccess = session.LastAccess,
                Username = session.Username,
            })
            .OrderByDescending(s => s.LastAccess)
            .ToList();

        await Send.OkAsync(response, ct);
    }
}
