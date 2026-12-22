using Market.Application.Modules.B2B.B2BQuotes.Commands.Create;
using Market.Application.Modules.B2B.B2BQuotes.Commands.Offer;
using Market.Application.Modules.B2B.B2BQuotes.Queries.Preview;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Application.Modules.Sales.Orders.Commands.Update;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// A list like <c>"items": [null]</c> is a wrong request (400), not a server error (500).
/// </summary>
public class EmptyItemValidatorUnitTests
{
    [Fact]
    public void Validators_NullItem_IsInvalid()
    {
        // Act
        var results = new[]
        {
            new CreateOrderCommandValidator().Validate(new CreateOrderCommand { Items = [null!] }),
            new UpdateOrderCommandValidator().Validate(new UpdateOrderCommand { Items = [null!] }),
            new CreateB2BQuoteCommandValidator().Validate(new CreateB2BQuoteCommand { Items = [null!] }),
            new PreviewB2BQuoteQueryValidator().Validate(new PreviewB2BQuoteQuery { Items = [null!] }),
            new OfferB2BQuoteCommandValidator().Validate(new OfferB2BQuoteCommand { Items = [null!] })
        };

        // Assert: exactly one error for the items (the other fields are not filled in here)
        Assert.All(results, result => Assert.Equal("Stavka ne može biti prazna.",
            Assert.Single(result.Errors, x => x.PropertyName == "Items").ErrorMessage));
    }
}
