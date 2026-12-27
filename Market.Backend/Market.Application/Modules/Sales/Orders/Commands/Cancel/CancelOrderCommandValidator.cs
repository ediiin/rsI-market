using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Cancel;

public sealed class CancelOrderCommandValidator : AbstractValidator<CancelOrderCommand>
{
    public CancelOrderCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.Note)
            .MaximumLength(OrderStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Razlog može imati najviše {OrderStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
