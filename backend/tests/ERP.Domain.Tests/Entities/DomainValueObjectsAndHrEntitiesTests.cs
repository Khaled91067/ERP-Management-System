namespace ERP.Domain.Tests.Entities;

using System;

using ERP.Domain.HR.Departments;
using ERP.Domain.HR.Employees;
using ERP.Domain.Shared.Constants;
using ERP.Domain.Shared.Exceptions;
using ERP.Domain.Shared.ValueObjects;

using FluentAssertions;

using Xunit;

public class DomainValueObjectsAndHrEntitiesTests
{
    [Fact]
    public void Money_WithNegativeAmount_ThrowsDomainException()
    {
        FluentActions.Invoking(() => new Money(-0.01m))
            .Should().Throw<BusinessRuleValidationException>()
            .WithMessage("*Money amount cannot be negative*");
    }

    [Fact]
    public void Money_ArithmeticOperatorsAndEquality_BehaveCorrectly()
    {
        var a = new Money(100m);
        var b = new Money(40m);

        (a + b).Should().Be(new Money(140m));
        (a - b).Should().Be(new Money(60m));
        (a * 1.5m).Should().Be(new Money(150m));
        (2m * b).Should().Be(new Money(80m));
        a.Currency.Should().Be(CurrencyConstants.DefaultCurrency);
        a.ToString().Should().Be("100");
    }

    [Fact]
    public void Email_NormalizesToLowercaseAndValidatesFormat()
    {
        var email = new Email("  Admin.User@ERPCo.com  ");

        email.Value.Should().Be("admin.user@erpco.com");
        email.ToString().Should().Be("admin.user@erpco.com");
        email.Should().Be(new Email("admin.user@erpco.com"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-an-email")]
    [InlineData("missing-domain@")]
    public void Email_WithInvalidValue_ThrowsDomainException(string invalidEmail)
    {
        FluentActions.Invoking(() => new Email(invalidEmail))
            .Should().Throw<BusinessRuleValidationException>();
    }

    [Fact]
    public void Department_ConstructorAndUpdateName_TrimsAndValidatesName()
    {
        var dept = new Department("  Engineering  ");
        dept.Name.Should().Be("Engineering");

        dept.UpdateName("  Finance & Ops ");
        dept.Name.Should().Be("Finance & Ops");

        FluentActions.Invoking(() => dept.UpdateName("   "))
            .Should().Throw<BusinessRuleValidationException>()
            .WithMessage("*Department name is required*");
    }

    [Fact]
    public void Employee_LinkUser_ValidatesAndSetsOptionalUserId()
    {
        var employee = new Employee("Alice", "Smith", "alice@erp.com", "555", 1, "Analyst", DateTime.UtcNow, 5000m);
        employee.LinkUser(42);
        employee.UserId.Should().Be(42);

        employee.LinkUser(null);
        employee.UserId.Should().BeNull();

        FluentActions.Invoking(() => employee.LinkUser(0))
            .Should().Throw<BusinessRuleValidationException>();
    }
}
