using System;
using System.Collections.Generic;
using SSMP.Logging;
using SSMP.Networking.Packet;
using Xunit;

namespace SSMP.Tests;

/// <summary>What reaches a game before its handlers are registered (EarlyMessages, PacketHandlerRegistry).</summary>
[Collection(AddsLogger.Name)]
public class EarlyMessagesTests {
    /// <summary>The main thread's queue: what is dispatched runs when the test says so, in order.</summary>
    private class Queue : IPacketHandlerRegistryDispatcher {
        public readonly List<Action> Waiting = [];
        public void Dispatch(Action action) => Waiting.Add(action);
        public bool LogsMissing { get; set; } = true;

        public void Run() {
            var now = new List<Action>(Waiting);
            Waiting.Clear();
            foreach (var action in now) action();
        }
    }

    private readonly Queue _queue = new();
    private readonly List<string> _ran = [];
    private readonly PacketHandlerRegistry<int, Action<string>> _registry;

    public EarlyMessagesTests() => _registry = new PacketHandlerRegistry<int, Action<string>>("test", _queue);

    private void Arrives(int id, string data) => _registry.Execute(id, handler => handler(data));

    [Fact]
    public void AMessageBeforeItsHandlerWaitsBehindTheJoinAndRunsOnce() {
        _queue.Dispatch(() => _registry.Register(1, _ran.Add)); // the connect event, queued at the acceptance
        Arrives(1, "crest");
        Assert.Empty(_ran);
        _queue.Run();
        Assert.Equal(["crest"], _ran);
        _queue.Run();
        Assert.Equal(["crest"], _ran);
    }

    [Fact]
    public void EarlyMessagesRunInTheOrderTheyCameWhateverTheirKind() {
        _queue.Dispatch(() => {
            _registry.Register(2, data => _ran.Add("b " + data));
            _registry.Register(1, data => _ran.Add("a " + data));
        });
        Arrives(1, "1");
        Arrives(2, "2");
        Arrives(1, "3");
        _queue.Run();
        Arrives(1, "4");
        _queue.Run();
        Assert.Equal(["a 1", "b 2", "a 3", "a 4"], _ran);
    }

    [Fact]
    public void AJoinThatEndedFirstLeavesItsMessagesNoHandler() {
        _registry.Register(1, _ran.Add);
        _queue.Dispatch(() => _registry.Deregister(1));
        Arrives(1, "old");
        _queue.Run();
        Assert.Empty(_ran);
        _queue.Dispatch(() => _registry.Register(1, _ran.Add)); // the next join gets none of them
        _queue.Run();
        Assert.Empty(_ran);
        Assert.Empty(_queue.Waiting);
    }

    /// <summary>The error lines of this test's own registry (tests share the logger).</summary>
    private sealed class Errors(string registry) : ILogger {
        public readonly List<string> Lines = [];
        public void Info(string message) { }
        public void Message(string message) { }
        public void Debug(string message) { }
        public void Warn(string message) { }
        public void Error(string message) {
            if (message.Contains(registry)) Lines.Add(message);
        }
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void APacketNothingHandlesIsAnErrorOnlyWhileConnected(bool connected, int lines) {
        var name = $"connected {connected}";
        var errors = new Errors(name);
        Logger.AddLogger(errors);
        var registry = new PacketHandlerRegistry<int, Action<string>>(name, _queue);
        registry.Register(1, _ran.Add);
        registry.Execute(1, handler => handler("still queued"));
        registry.Deregister(1); // the leave takes the handlers off before the packet's turn
        _queue.LogsMissing = connected;
        _queue.Run();
        Assert.Empty(_ran);
        Assert.Equal(lines, errors.Lines.Count);
    }

    [Fact]
    public void AHandlerThatThrowsDoesNotStopTheNext() {
        _registry.Register(1, data => {
            if (data == "bad") throw new InvalidOperationException();
            _ran.Add(data);
        });
        Arrives(1, "bad");
        Arrives(1, "good");
        _queue.Run();
        Assert.Equal(["good"], _ran);
    }
}
