namespace Club.Data;

public static class DevSeedData
{
    public const string Password = "DevPass123!";

    public static readonly DevSeedUser Customer = new(
        Guid.Parse("11111111-1111-4111-8111-111111111111"),
        "customer",
        "customer@club.test",
        "Casey",
        "Customer"
    );

    public static readonly DevSeedUser Member = new(Guid.Parse("22222222-2222-4222-8222-222222222222"), "member", "member@club.test", "Morgan", "Member");

    public static readonly DevSeedUser Manager = new(
        Guid.Parse("33333333-3333-4333-8333-333333333333"),
        "manager",
        "manager@club.test",
        "Taylor",
        "Manager",
        IsManager: true
    );

    public static readonly DevSeedUser Admin = new(
        Guid.Parse("44444444-4444-4444-8444-444444444444"),
        "admin",
        "admin@club.test",
        "Alex",
        "Admin",
        IsManager: true
    );

    public static readonly DevSeedUser Fresh = new(Guid.Parse("55555555-5555-4555-8555-555555555555"), "fresh", "fresh@club.test", "New", "User");

    public static readonly IReadOnlyList<DevSeedUser> Users = [Customer, Member, Manager, Admin, Fresh];

    public const decimal MemberWalletBalance = 500m;
    public const string MemberContractName = "Member";
}

public sealed record DevSeedUser(Guid Id, string UserName, string Email, string FirstName, string LastName, bool IsManager = false);
