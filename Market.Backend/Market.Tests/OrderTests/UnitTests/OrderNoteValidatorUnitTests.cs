using Market.Application.Modules.B2B.B2BQuotes.Commands.Accept;
using Market.Application.Modules.Sales.Orders.Commands.Create;
using Market.Application.Modules.Sales.Orders.Commands.Update;

namespace Market.Tests.OrderTests.UnitTests;

/// <summary>
/// The note of an order has the same limit in every place where a customer can write it.
/// </summary>
public class OrderNoteValidatorUnitTests
{
    [Theory]
    [InlineData(500, null)]
    [InlineData(501, "Napomena može imati najviše 500 znakova.")]
    public void Validators_CheckTheLengthOfTheNote(int length, string? expectedMessage)
    {
        // Arrange
        var note = new string('a', length);

        // Act
        var results = new[]
        {
            new CreateOrderCommandValidator().Validate(new CreateOrderCommand { Note = note, Items = [] }),
            new UpdateOrderCommandValidator().Validate(new UpdateOrderCommand { Note = note, Items = [] }),
            new AcceptB2BQuoteCommandValidator().Validate(new AcceptB2BQuoteCommand { Note = note })
        };

        // Assert: the other fields are not filled in here, so only the errors of the note are checked
        Assert.All(results, result => Assert.Equal(expectedMessage,
            result.Errors.SingleOrDefault(x => x.PropertyName == "Note")?.ErrorMessage));
    }
}
