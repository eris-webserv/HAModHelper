using System.Diagnostics;
using System.Net.Sockets;
using System.Text;
using static System.Buffers.Binary.BinaryPrimitives;

namespace HAModHelper.GamePlugin.Networking.Systems;

internal sealed record FriendEndpoint(string Host, int Port)
{
    internal static readonly FriendEndpoint Default = new(ServerControl.DefaultFriendIp, ServerControl.DefaultFriendPort);
    internal static readonly (string Name, FriendEndpoint Address)[] Bundled =
    [
        ("HAMP", Default),
#if DEBUG
        ("Local development", new("127.0.0.1", 7002)),
#endif
    ];

    public override string ToString() => $"{Host}:{Port}";

    internal static FriendEndpoint? Parse(string input)
    {
        if (!ServerControl.TryParseEndpoint(input, ServerControl.DefaultFriendPort, out var host, out int port)
            || host.Length > 253 || Uri.CheckHostName(host) is not (UriHostNameType.Dns or UriHostNameType.IPv4))
            return null;
        return new(host.ToLowerInvariant(), port);
    }

    internal async Task<string> Ping(CancellationToken cancel)
    {
        string fallback = "Offline / no response";
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        timeout.CancelAfter(3000);
        var token = timeout.Token;
        try
        {
            using var socket = new TcpClient(AddressFamily.InterNetwork) { NoDelay = true };
            await socket.ConnectAsync(Host, Port, token);
            fallback = "TCP reachable / Friend protocol unknown";
            using var stream = socket.GetStream();
            var timer = Stopwatch.StartNew();
            var heartbeat = await Exchange(stream, 0x0f, token);
            if (heartbeat.Length != 1) return fallback;
            string online = $"Online / {timer.ElapsedMilliseconds} ms";
            fallback = $"{online} / mod support unknown";
            var pong = await Exchange(stream, 0xe2, token);
            if (pong.Length < 9 || ReadUInt16LittleEndian(pong.AsSpan(7)) != pong.Length - 9
                || (pong.Length - 9) % 2 != 0) return fallback;
            var name = Encoding.Unicode.GetString(pong, 9, pong.Length - 9);
            if (name.Length is 0 or > 64 || name.Any(char.IsControl)) return fallback;
            int protocol = ReadUInt16LittleEndian(pong.AsSpan(1));
            int version = ReadUInt16LittleEndian(pong.AsSpan(3));
            int players = ReadUInt16LittleEndian(pong.AsSpan(5));
            return $"{online} / Modded: {name} / API {protocol} / Friends v{version} / {players} online";
        }
        catch (Exception e) when (e is IOException or SocketException or OperationCanceledException or InvalidDataException)
        {
            return fallback;
        }
    }

    static async Task<byte[]> Exchange(NetworkStream stream, byte opcode, CancellationToken token)
    {
        byte[] frame = [10, 0, 1, 1, 3, 1, 0, 0, 0, opcode];
        await stream.WriteAsync(frame, token);
        await stream.ReadExactlyAsync(frame.AsMemory(0, 9), token);
        int length = ReadInt32LittleEndian(frame.AsSpan(5));
        if (length is < 1 or > 256 || ReadUInt16LittleEndian(frame) != length + 9
            || frame[2] != 1 || frame[3] > 3 || frame[4] != 3) throw new InvalidDataException();
        var payload = new byte[length];
        await stream.ReadExactlyAsync(payload, token);
        if (payload[0] != opcode) throw new InvalidDataException();
        return payload;
    }
}
