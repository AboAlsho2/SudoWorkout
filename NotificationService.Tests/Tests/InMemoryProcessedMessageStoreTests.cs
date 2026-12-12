using NotificationService.Idempotency;

namespace NotificationService.Tests;

public class InMemoryProcessedMessageStoreTests
{
    [Fact]
    public async Task ContainsAsync_IsFalseUntilMarked()
    {
        var store = new InMemoryProcessedMessageStore(TimeProvider.System);
        var key = Guid.NewGuid().ToString("D");

        Assert.False(await store.ContainsAsync(key));

        await store.MarkProcessedAsync(key);

        Assert.True(await store.ContainsAsync(key));
    }

    [Fact]
    public async Task MarkProcessedAsync_IsIdempotent()
    {
        var store = new InMemoryProcessedMessageStore(TimeProvider.System);
        var key = Guid.NewGuid().ToString("D");

        await store.MarkProcessedAsync(key);
        await store.MarkProcessedAsync(key);

        Assert.True(await store.ContainsAsync(key));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task BlankKeys_AreRejected(string key)
    {
        var store = new InMemoryProcessedMessageStore(TimeProvider.System);

        await Assert.ThrowsAsync<ArgumentException>(
            () => store.ContainsAsync(key));
    }
}
