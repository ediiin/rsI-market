namespace Market.Application.Modules.Identity.UserAddresses.Queries.GetById;

public sealed class GetUserAddressByIdQueryValidator : AbstractValidator<GetUserAddressByIdQuery>
{
    public GetUserAddressByIdQueryValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0).WithMessage("Id mora biti pozitivan broj.");
    }
}
