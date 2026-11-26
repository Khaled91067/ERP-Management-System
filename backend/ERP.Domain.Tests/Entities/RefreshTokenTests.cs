namespace ERP.Domain.Tests.Entities;

using System;

using ERP.Domain.Identity.Users;
using ERP.Domain.Shared.Exceptions;

using FluentAssertions;

using Xunit;

public class RefreshTokenTests
{
    private const string SampleHash = "A665A45920422F9D417E4867EFDC4FB8A04A1F3FFF1FA07E998E86F7F7A27AE3";

    [Fact]
    public void Constructor_SetsTokenHash_AndAssignsNonEmptyTokenFamilyId()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7));

        token.TokenHash.Should().Be(SampleHash);
        token.TokenFamilyId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public void Constructor_WithExplicitTokenFamilyId_PreservesTokenFamilyId()
    {
        var familyId = Guid.NewGuid();
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7), familyId);

        token.TokenFamilyId.Should().Be(familyId);
    }

    [Fact]
    public void Constructor_WithEmptyTokenFamilyId_ThrowsDomainException()
    {
        var act = () => new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7), Guid.Empty);

        act.Should().Throw<BusinessRuleValidationException>()
            .WithMessage("*Token family ID must be valid*");
    }

    [Fact]
    public void IsExpired_WhenExpiryIsInTheFuture_ReturnsFalse()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7));
        token.IsExpired.Should().BeFalse();
    }

    [Fact]
    public void IsExpired_WhenExpiryIsInThePast_ReturnsTrue()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(-1));
        token.IsExpired.Should().BeTrue();
    }

    [Fact]
    public void IsRevoked_WhenRevokedAtIsNull_ReturnsFalse()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7));
        token.IsRevoked.Should().BeFalse();
    }

    [Fact]
    public void IsRevoked_WhenRevoked_SetsRevokedAtAndReplacedByTokenHash()
    {
        var replacementHash = "B665A45920422F9D417E4867EFDC4FB8A04A1F3FFF1FA07E998E86F7F7A27AE4";
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7));

        token.Revoke(replacementHash);

        token.IsRevoked.Should().BeTrue();
        token.RevokedAt.Should().NotBeNull();
        token.ReplacedByTokenHash.Should().Be(replacementHash);
    }

    [Fact]
    public void IsActive_WhenNotExpiredAndNotRevoked_ReturnsTrue()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7));
        token.IsActive.Should().BeTrue();
    }

    [Fact]
    public void IsActive_WhenExpired_ReturnsFalse()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(-1));
        token.IsActive.Should().BeFalse();
    }

    [Fact]
    public void IsActive_WhenRevoked_ReturnsFalse()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(7));
        token.Revoke();
        token.IsActive.Should().BeFalse();
    }

    [Fact]
    public void IsActive_WhenExpiredAndRevoked_ReturnsFalse()
    {
        var token = new RefreshToken(SampleHash, 1, DateTime.UtcNow.AddDays(-1));
        token.Revoke();
        token.IsActive.Should().BeFalse();
    }
}
