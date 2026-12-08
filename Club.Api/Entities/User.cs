using Microsoft.AspNetCore.Identity;

namespace Club.Entities;

public class User : IdentityUser<Guid>
{
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public string? Picture { get; set; }
    public DateTime? Created { get; set; }
    public ICollection<UserContract> UserContracts { get; set; } = [];
    public ICollection<UserRole> UserRoles { get; set; } = [];
    public Wallet? Wallet { get; set; }

    public override string ToString()
    {
        return FirstName + " " + LastName;
    }

    public DateTime LastSync { get; set; }
}
