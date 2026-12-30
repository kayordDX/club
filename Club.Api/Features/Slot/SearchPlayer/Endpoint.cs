using Club.Common;
using Club.Data;
using Club.Features.Booking.Common;
using Club.Features.Slot.GetContracts;
using Club.Services;
using Microsoft.EntityFrameworkCore;

namespace Club.Features.Slot.SearchPlayer;

public class Endpoint(AppDbContext dbContext, ICustomKeycloakService keycloakService) : Endpoint<SlotSearchPlayerRequest, SlotSearchPlayerResponse?>
{
    public override void Configure()
    {
        Get("/slot/{SlotId}/player/search");
        Description(x => x.WithName("SlotSearchPlayer"));
    }

    public override async Task HandleAsync(SlotSearchPlayerRequest req, CancellationToken ct)
    {
        if (Helpers.GetCurrentUserId(HttpContext) is null)
        {
            await Send.UnauthorizedAsync(ct);
            return;
        }

        var slot = await dbContext.Slot.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.SlotId, ct);
        if (slot is null)
        {
            await Send.NotFoundAsync(ct);
            return;
        }

        var query = req.Query.Trim();
        var local = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(x => x.Email == query || x.PhoneNumber == query, ct);
        Guid? userId = local?.Id;
        string? firstName = local?.FirstName;
        string? lastName = local?.LastName;
        string? email = local?.Email;
        string? phoneNumber = local?.PhoneNumber;

        if (local is null)
        {
            var keycloakUser = await keycloakService.FindUserAsync(query, ct);
            if (keycloakUser is null)
            {
                await Send.OkAsync(null, ct);
                return;
            }

            userId = keycloakUser.Id;
            firstName = keycloakUser.FirstName;
            lastName = keycloakUser.LastName;
            email = keycloakUser.Email;
            phoneNumber = keycloakUser.PhoneNumber;
        }

        var userContracts = await dbContext.UserContract.Where(x => x.UserId == userId && x.IsActive).ToListAsync(ct);
        var slotContracts = await dbContext.SlotContract.AsNoTracking().Where(x => x.SlotId == slot.Id).Include(x => x.Contract).ToListAsync(ct);
        var contracts = slotContracts
            .Where(x => ContractEligibility.IsAllowed(x.Contract, slot.StartDatetime, userContracts))
            .Select(x => new SlotGetContractsResponse
            {
                Id = x.Id,
                SlotId = x.SlotId,
                ContractId = x.ContractId,
                ContractName = x.Contract.Name,
                Price = x.Price,
                ValidationId = x.ValidationId,
                CanPayLater = x.CanPayLater,
                Description = x.Description,
            })
            .OrderBy(x => x.Price)
            .ToList();

        await Send.OkAsync(
            new SlotSearchPlayerResponse
            {
                UserId = userId!.Value,
                FirstName = firstName,
                LastName = lastName,
                Email = email,
                PhoneNumber = phoneNumber,
                Contracts = contracts,
            },
            ct
        );
    }
}
