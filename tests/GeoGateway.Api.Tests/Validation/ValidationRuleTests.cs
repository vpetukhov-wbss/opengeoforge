using GeoGateway.Api.Configuration;
using GeoGateway.Api.Configuration.Rules;
using GeoGateway.Api.Validation;
using Xunit;

namespace GeoGateway.Api.Tests.Validation;

public sealed class ValidationRuleTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \t\r\n")]
    public void One_required_rule_rejects_missing_or_blank_names(string? name)
    {
        var rule = new RequiredServiceNameRule();
        var validation = new ValidatingRule<GatewayOptions>(rule);

        Assert.Equal([rule.ErrorMessage], validation.Validate(new GatewayOptions { ServiceName = name! }));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(64)]
    public void Required_and_length_rules_accept_valid_boundary_names(int length)
    {
        var validation = new ValidatingRule<GatewayOptions>(new RequiredServiceNameRule(), new ServiceNameLengthRule());

        Assert.Empty(validation.Validate(new GatewayOptions { ServiceName = new string('a', length) }));
    }

    [Fact]
    public void Length_rule_rejects_sixty_five_characters()
    {
        var rule = new ServiceNameLengthRule();
        var validation = new ValidatingRule<GatewayOptions>(rule);

        Assert.Equal([rule.ErrorMessage], validation.Validate(new GatewayOptions { ServiceName = new string('a', 65) }));
    }

    [Fact]
    public void A_collection_reports_every_failed_rule_in_registration_order()
    {
        IValidationRule<GatewayOptions>[] rules = [new RequiredServiceNameRule(), new ServiceNameLengthRule()];
        var validation = new ValidatingRule<GatewayOptions>(rules);

        Assert.Equal(rules.Select(rule => rule.ErrorMessage),
            validation.Validate(new GatewayOptions { ServiceName = new string(' ', 65) }));
    }

    [Fact]
    public void Empty_or_null_rule_composition_fails_instead_of_accepting_values()
    {
        Assert.Throws<ArgumentException>(() => new ValidatingRule<GatewayOptions>());
        Assert.Throws<ArgumentNullException>(() => new ValidatingRule<GatewayOptions>(null!));
        Assert.Throws<ArgumentException>(() => new ValidatingRule<GatewayOptions>([new RequiredServiceNameRule(), null!]));
    }
}
