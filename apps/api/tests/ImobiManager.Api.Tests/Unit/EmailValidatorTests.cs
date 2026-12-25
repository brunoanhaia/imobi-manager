using System.Net;
using ImobiManager.Api.Common;
using Xunit;

namespace ImobiManager.Api.Tests.Unit;

public class EmailValidatorTests
{
    [Theory]
    [InlineData("user@example.com")]
    [InlineData("first.last+tag@sub.example.com")]
    [InlineData(" user@example.com ")]
    public void IsSingleAddress_AcceptsPlainAddress(string value)
    {
        Assert.True(EmailValidator.IsSingleAddress(value));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("a@b.com, c@d.com")]
    [InlineData("a@b.com;c@d.com")]
    [InlineData("Name <a@b.com>")]
    [InlineData("a@b@c.com")]
    public void IsSingleAddress_RejectsListsAndMalformedValues(string? value)
    {
        Assert.False(EmailValidator.IsSingleAddress(value));
    }
}
