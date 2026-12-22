namespace Market.Application.Modules.Identity.UserAddresses.Queries.List;

public sealed class ListUserAddressesQueryValidator : AbstractValidator<ListUserAddressesQuery>
{
    public ListUserAddressesQueryValidator()
    {
        RuleFor(x => x.Search)
            .MaximumLength(ListUserAddressesQuery.SearchMaxLength).WithMessage($"Pretraga može imati najviše {ListUserAddressesQuery.SearchMaxLength} znakova.");
    }
}
