using NotificationService.Messaging;

namespace NotificationService.Tests;

public class MessageHeadersTests
{
    [Fact]
    public void GetRetryCount_MissingHeaders_ReturnsZero()
    {
        Assert.Equal(0, MessageHeaders.GetRetryCount(null));
        Assert.Equal(
            0,
            MessageHeaders.GetRetryCount(new Dictionary<string, object?>()));
    }

    [Theory]
    [InlineData((byte)2, 2)]
    [InlineData((short)3, 3)]
    [InlineData(4, 4)]
    [InlineData(5L, 5)]
    public void GetRetryCount_AcceptsNumericHeaderTypes(
        object value,
        int expected)
    {
        var headers = new Dictionary<string, object?>
        {
            [MessageHeaders.RetryCount] = value
        };

        Assert.Equal(expected, MessageHeaders.GetRetryCount(headers));
    }

    [Fact]
    public void GetRetryCount_AcceptsNumericStrings()
    {
        var headers = new Dictionary<string, object?>
        {
            [MessageHeaders.RetryCount] = "3"
        };

        Assert.Equal(3, MessageHeaders.GetRetryCount(headers));
    }

    [Fact]
    public void GetRetryCount_IgnoresUnusableValues()
    {
        var headers = new Dictionary<string, object?>
        {
            [MessageHeaders.RetryCount] = new object()
        };

        Assert.Equal(0, MessageHeaders.GetRetryCount(headers));
    }

    [Fact]
    public void CopyHeaders_DoesNotMutateTheSource()
    {
        var source = new Dictionary<string, object?>
        {
            [MessageHeaders.RetryCount] = (byte)1
        };

        var copy = MessageHeaders.CopyHeaders(source);
        copy[MessageHeaders.RetryCount] = (byte)2;

        Assert.Equal((byte)1, source[MessageHeaders.RetryCount]);
    }

    [Fact]
    public void TruncateError_ShortensLongMessages()
    {
        var truncated = MessageHeaders.TruncateError(new string('x', 900));

        Assert.NotNull(truncated);
        Assert.Equal(500, truncated!.Length);
    }
}
