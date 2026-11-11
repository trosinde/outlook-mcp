using System.Text;
using OutlookMcp.Core.Ipc;
using Shouldly;

namespace OutlookMcp.Tests.Ipc;

public class IpcChannelTests
{
    [Fact]
    public async Task WrittenMessages_AreReadBackInOrder()
    {
        var ct = TestContext.Current.CancellationToken;
        var buffer = new MemoryStream();
        await using (var writer = new IpcChannel(new NonClosingStream(buffer)))
        {
            await writer.WriteAsync(new HelloMessage("claude-code", null, 1, "2.0.0"), ct);
            await writer.WriteAsync(new ApprovalCancelMessage(Guid.Empty), ct);
        }

        buffer.Position = 0;
        await using var reader = new IpcChannel(buffer);
        (await reader.ReadAsync(ct)).ShouldBeOfType<HelloMessage>().ClientName.ShouldBe("claude-code");
        (await reader.ReadAsync(ct)).ShouldBeOfType<ApprovalCancelMessage>();
        (await reader.ReadAsync(ct)).ShouldBeNull();
    }

    [Fact]
    public async Task Read_SkipsEmptyLines()
    {
        var ct = TestContext.Current.CancellationToken;
        var bytes = Encoding.UTF8.GetBytes("\n\n" + IpcSerializer.Serialize(new ApprovalCancelMessage(Guid.Empty)) + "\n");
        await using var channel = new IpcChannel(new MemoryStream(bytes));

        (await channel.ReadAsync(ct)).ShouldBeOfType<ApprovalCancelMessage>();
    }

    [Fact]
    public async Task Write_UsesLfAndNoBom()
    {
        var ct = TestContext.Current.CancellationToken;
        var buffer = new MemoryStream();
        await using (var channel = new IpcChannel(new NonClosingStream(buffer)))
        {
            await channel.WriteAsync(new ApprovalCancelMessage(Guid.Empty), ct);
        }

        var bytes = buffer.ToArray();
        bytes[0].ShouldBe((byte)'{');
        bytes[^1].ShouldBe((byte)'\n');
        bytes[^2].ShouldNotBe((byte)'\r');
    }

    private sealed class NonClosingStream(Stream inner) : Stream
    {
        public override bool CanRead => inner.CanRead;

        public override bool CanSeek => inner.CanSeek;

        public override bool CanWrite => inner.CanWrite;

        public override long Length => inner.Length;

        public override long Position { get => inner.Position; set => inner.Position = value; }

        public override void Flush() => inner.Flush();

        public override int Read(byte[] buffer, int offset, int count) => inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => inner.Seek(offset, origin);

        public override void SetLength(long value) => inner.SetLength(value);

        public override void Write(byte[] buffer, int offset, int count) => inner.Write(buffer, offset, count);

        // Keep the inner stream open so the test can read it afterwards.
        protected override void Dispose(bool disposing) => base.Dispose(disposing);
    }
}
