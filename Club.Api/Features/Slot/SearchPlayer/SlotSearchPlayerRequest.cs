using FluentValidation;

namespace Club.Features.Slot.SearchPlayer;

public class SlotSearchPlayerRequest
{
    public Guid SlotId { get; set; }
    public string Query { get; set; } = "";
}

public class Validator : Validator<SlotSearchPlayerRequest>
{
    public Validator()
    {
        RuleFor(x => x.SlotId).NotEmpty();
        RuleFor(x => x.Query)
            .Must(query => !string.IsNullOrWhiteSpace(query) && query.Trim().Length is >= 3 and <= 256)
            .WithMessage("Search with at least 3 characters (maximum 256).");
    }
}
