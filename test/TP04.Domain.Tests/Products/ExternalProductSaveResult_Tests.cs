using System;
using Shouldly;
using Xunit;

namespace TP04.Products
{
    /// <summary>
    /// RF-08: el resultado conserva el producto y si ya existía (de eso depende que
    /// se inserte o se actualice).
    /// </summary>
    public class ExternalProductSaveResult_Tests
    {
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Constructor_Should_Keep_The_Product_And_Whether_It_Existed(bool alreadyExisted)
        {
            var product = new Product(Guid.NewGuid(), "7790000000001", "Galletitas", null);

            var result = new ExternalProductSaveResult(product, alreadyExisted);

            result.Product.ShouldBeSameAs(product);
            result.AlreadyExisted.ShouldBe(alreadyExisted);
        }
    }
}
