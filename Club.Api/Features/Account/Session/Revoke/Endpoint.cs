using Club.Common;
using Club.Services;

namespace Club.Features.Account.Session.Revoke;

public class Endpoint(IKeycloakSessionService sessionService) : Endpoint<AccountSessionRevokeRequest>
{
    public override void Configure()
    {
        Post("/account/session/revoke");
        Description(x => x.WithName("AccountSessionRevoke"));
    }

    public override async Task HandleAsync(AccountSessionRevokeRequest req, CancellationToken ct)
    {
        var userId = Helpers.GetCurrentUserId(HttpContext);
        if (userId == null)
        {
            await Send.UnauthorizedAsync(ct);
            return;
        }

        var revoked = await sessionService.RevokeOfflineSessionAsync(userId.Value, req.Id, ct);
        if (!revoked)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        await Send.NoContentAsync(ct);
    }
}
