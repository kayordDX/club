using Club.Common;
using Club.Services;

namespace Club.Features.Account.Credential;

public class Endpoint(ICustomKeycloakService keycloakService) : EndpointWithoutRequest<AccountCredentialResponse>
{
    public override void Configure()
    {
        Get("/account/credential");
        Description(x => x.WithName("AccountCredential"));
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var userId = Helpers.GetCurrentUserId(HttpContext);
        if (userId == null)
        {
            await Send.UnauthorizedAsync(ct);
            return;
        }

        var summary = await keycloakService.GetCredentialSummaryAsync(userId.Value, ct);
        var response = new AccountCredentialResponse { IsTwoFactorEnabled = summary.IsTwoFactorEnabled, HasCredential = summary.HasCredential };

        await Send.OkAsync(response, ct);
    }
}
