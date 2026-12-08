namespace Market.Application.Modules.Identity.UserAddresses.Commands.SetDefault;

public sealed class SetDefaultUserAddressCommand : IRequest<Unit>
{
    public required int Id { get; set; }
}
