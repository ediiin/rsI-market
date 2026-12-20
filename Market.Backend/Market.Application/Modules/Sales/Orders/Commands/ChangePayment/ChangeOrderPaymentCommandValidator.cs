using Market.Domain.Entities.Sales;

namespace Market.Application.Modules.Sales.Orders.Commands.ChangePayment;

public sealed class ChangeOrderPaymentCommandValidator : AbstractValidator<ChangeOrderPaymentCommand>
{
    public ChangeOrderPaymentCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);

        RuleFor(x => x.PaymentMethod)
            .NotNull().WithMessage("Način plaćanja je obavezan.")
            .IsInEnum().WithMessage("Način plaćanja nije ispravan.");

        RuleFor(x => x.CurrencyCode)
            .Must(code => code == PaymentEntity.Constraints.BaseCurrencyCode || code == PaymentEntity.Constraints.EurCurrencyCode)
                .WithMessage("Valuta mora biti BAM ili EUR.");

        RuleFor(x => x.CurrencyCode)
            .Equal(PaymentEntity.Constraints.BaseCurrencyCode).WithMessage("Pouzeće se plaća samo u KM.")
            .When(x => x.PaymentMethod == PaymentMethodType.CashOnDelivery);
    }
}
