using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using Shouldly;
using Xunit;

namespace TP04.ExternalProducts;

/// <summary>
/// TP final (F1-3, RF-06): validación del DTO de la búsqueda por texto.
/// En la API, ABP ejecuta esta misma validación antes de invocar al AppService y
/// responde HTTP 400 si el texto es inválido (no se consulta al proveedor).
/// </summary>
public class ExternalProductTextSearchDto_Tests
{
    [Theory]
    [InlineData("ab")]
    [InlineData("nutella")]
    [InlineData("  dulce de leche  ")]
    public void Validate_Should_Accept_Text_When_It_Has_Between_2_And_100_Characters(string text)
    {
        var errors = Validate(new ExternalProductTextSearchDto { Text = text });

        errors.ShouldBeEmpty();
    }

    [Fact]
    public void Validate_Should_Accept_Text_When_It_Has_Exactly_100_Characters()
    {
        var errors = Validate(new ExternalProductTextSearchDto { Text = new string('a', 100) });

        errors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    [InlineData("  a  ")] // 5 caracteres, pero 1 sin los espacios de los extremos
    public void Validate_Should_Reject_Text_When_It_Is_Empty_Or_Too_Short(string? text)
    {
        var errors = Validate(new ExternalProductTextSearchDto { Text = text! });

        errors.ShouldContain(e => e.MemberNames.Contains(nameof(ExternalProductTextSearchDto.Text)));
    }

    [Fact]
    public void Validate_Should_Reject_Text_When_It_Has_More_Than_100_Characters()
    {
        var errors = Validate(new ExternalProductTextSearchDto { Text = new string('a', 101) });

        errors.ShouldContain(e => e.MemberNames.Contains(nameof(ExternalProductTextSearchDto.Text)));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(50)]
    public void Validate_Should_Accept_Page_Size_When_It_Is_Between_1_And_50(int maxResultCount)
    {
        var errors = Validate(new ExternalProductTextSearchDto { Text = "nutella", MaxResultCount = maxResultCount });

        errors.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    [InlineData(1000)]
    public void Validate_Should_Reject_Page_Size_When_It_Is_Out_Of_Range(int maxResultCount)
    {
        var errors = Validate(new ExternalProductTextSearchDto { Text = "nutella", MaxResultCount = maxResultCount });

        errors.ShouldContain(e => e.MemberNames.Contains(nameof(ExternalProductTextSearchDto.MaxResultCount)));
    }

    [Fact]
    public void MaxResultCount_Should_Be_10_When_Not_Specified()
    {
        new ExternalProductTextSearchDto().MaxResultCount.ShouldBe(ExternalProductConsts.DefaultSearchPageSize);
    }

    private static List<ValidationResult> Validate(ExternalProductTextSearchDto input)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(input, new ValidationContext(input), results, validateAllProperties: true);
        return results;
    }
}
