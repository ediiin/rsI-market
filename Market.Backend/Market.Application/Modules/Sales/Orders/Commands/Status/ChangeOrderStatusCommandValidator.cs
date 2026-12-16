using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.Status;

public sealed class ChangeOrderStatusCommandValidator : AbstractValidator<ChangeOrderStatusCommand>
{
    public ChangeOrderStatusCommandValidator()
    {
        RuleFor(x => x.NewStatus)
            .IsInEnum().WithMessage("Status nije ispravan.");

        RuleFor(x => x.Note)
            .MaximumLength(OrderStatusHistoryEntity.Constraints.NoteMaxLength)
                .WithMessage($"Napomena može imati najviše {OrderStatusHistoryEntity.Constraints.NoteMaxLength} znakova.");
    }
}
