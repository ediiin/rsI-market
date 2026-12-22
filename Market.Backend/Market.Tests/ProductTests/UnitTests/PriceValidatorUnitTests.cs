using Market.Application.Modules.Buyback.BuybackRequests.Commands.Complete;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.Create;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.CreateProduct;
using Market.Application.Modules.Buyback.BuybackRequests.Commands.PreApprove;
using Market.Application.Modules.Catalog.Products.Commands.Create;
using Market.Application.Modules.Catalog.Products.Commands.Update;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Create;
using Market.Application.Modules.Catalog.ProductVariants.Commands.Update;

namespace Market.Tests.ProductTests.UnitTests;

/// <summary>
/// The price columns are decimal(18,2), so every price in a request has at most 2 decimals and 16 digits before them.
/// </summary>
public class PriceValidatorUnitTests
{
    [Theory]
    [InlineData("10", true)]
    [InlineData("10.05", true)]
    [InlineData("10.0500", true)] // zeros at the end do not change the price
    [InlineData("10.005", false)]
    [InlineData("10000000000000000", false)] // 17 digits do not fit in the column
    public void Validators_PriceHasAtMostTwoDecimals(string text, bool isValid)
    {
        // Arrange
        var price = decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

        // Act
        var results = new[]
        {
            new CreateProductCommandValidator().Validate(new CreateProductCommand { Name = "A", Sku = "A", Price = price }),
            new UpdateProductCommandValidator().Validate(new UpdateProductCommand { Name = "A", Sku = "A", IsEnabled = true, Price = price }),
            new CreateProductVariantCommandValidator().Validate(new CreateProductVariantCommand { Name = "A", Sku = "A", Price = price }),
            new UpdateProductVariantCommandValidator().Validate(new UpdateProductVariantCommand { Name = "A", Sku = "A", IsEnabled = true, Price = price }),
            new CreateBuybackProductCommandValidator().Validate(new CreateBuybackProductCommand { Price = price }),
            new PreApproveBuybackRequestCommandValidator().Validate(new PreApproveBuybackRequestCommand { EstimatedPrice = price }),
            new CompleteBuybackRequestCommandValidator().Validate(new CompleteBuybackRequestCommand { FinalPrice = price }),
            new CreateBuybackRequestCommandValidator().Validate(new CreateBuybackRequestCommand { ExpectedPrice = price })
        };

        // Assert: only the price is checked here (the other fields are not filled in)
        Assert.All(results, result => Assert.Equal(isValid, !result.Errors.Any(x => x.PropertyName.EndsWith("Price"))));
    }
}
