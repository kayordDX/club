using Club.Common;
using Club.Services;

namespace Club.Features.Account.Session.RevokeAll;

public class Endpoint(IKeycloakSessionService sessionService) : EndpointWithoutRequest
{
    public override void Configure()
    {
        Post("/account/session/revokeAll");
        Description(x => x.WithName("AccountSessionRevokeAll"));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var userId = Helpers.GetCurrentUserId(HttpContext);
        if (userId == null)
        {
            await Send.UnauthorizedAsync(ct);
            return;
        }

        var revoked = await sessionService.RevokeAllAsync(userId.Value, ct);
        if (!revoked)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        await Send.NoContentAsync(ct);
    }
}
