using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GravitasToolkit.Features.Discord
{
    using DateTime = System.DateTime;

    /// <summary>
    /// Discord's local RPC transport: frames of a little-endian int32 opcode, a little-endian int32 payload length and
    /// that many bytes of UTF-8 JSON, over the named pipe <c>\\.\pipe\discord-ipc-N</c> on Windows or the Unix socket
    /// <c>discord-ipc-N</c> elsewhere (N from 0 to 9, the first that answers). Reads never block: they wait for data with
    /// a deadline, so a silent client cannot hold the worker thread.
    /// </summary>
    internal static class DiscordIpc
    {
        internal const int OpHandshake = 0;
        internal const int OpFrame = 1;
        internal const int OpClose = 2;
        internal const int OpPing = 3;
        internal const int OpPong = 4;

        /// <summary>A payload longer than this is not a Discord frame: the stream is out of step.</summary>
        internal const int MaxPayload = 1 << 20;

        /// <summary>Pipe or socket name before the index; a test points it at its own fake server.</summary>
        internal static string BaseName = "discord-ipc-";

        internal static byte[] Encode(int opcode, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json ?? "");
            byte[] frame = new byte[8 + body.Length];
            WriteInt(frame, 0, opcode);
            WriteInt(frame, 4, body.Length);
            Buffer.BlockCopy(body, 0, frame, 8, body.Length);
            return frame;
        }

        internal static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)value;
            buffer[offset + 1] = (byte)(value >> 8);
            buffer[offset + 2] = (byte)(value >> 16);
            buffer[offset + 3] = (byte)(value >> 24);
        }

        internal static int ReadInt(byte[] buffer, int offset) =>
            buffer[offset] | (buffer[offset + 1] << 8) | (buffer[offset + 2] << 16) | (buffer[offset + 3] << 24);

        internal static void Send(IpcPipe pipe, int opcode, string json)
        {
            byte[] frame = Encode(opcode, json);
            pipe.Write(frame, frame.Length);
        }

        /// <summary>Reads one frame, or returns false when none arrived before the deadline.</summary>
        internal static bool TryReceive(IpcPipe pipe, int timeoutMs, out int opcode, out string json)
        {
            opcode = -1;
            json = null;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
            byte[] header = new byte[8];
            if (!ReadExactly(pipe, header, 8, deadline))
            {
                return false;
            }
            opcode = ReadInt(header, 0);
            int length = ReadInt(header, 4);
            if (length < 0 || length > MaxPayload)
            {
                throw new IOException("bad Discord frame length " + length);
            }
            byte[] body = new byte[length];
            if (!ReadExactly(pipe, body, length, deadline.AddSeconds(2)))
            {
                throw new IOException("Discord frame cut short");
            }
            json = Encoding.UTF8.GetString(body);
            return true;
        }

        private static bool ReadExactly(IpcPipe pipe, byte[] buffer, int count, DateTime deadline)
        {
            int got = 0;
            while (got < count)
            {
                int available = pipe.Available;
                if (available > 0)
                {
                    int n = pipe.Read(buffer, got, Math.Min(available, count - got));
                    if (n <= 0)
                    {
                        throw new IOException("Discord closed the connection");
                    }
                    got += n;
                    continue;
                }
                if (got == 0 && DateTime.UtcNow >= deadline)
                {
                    return false;
                }
                if (DateTime.UtcNow >= deadline.AddSeconds(2))
                {
                    throw new IOException("Discord frame cut short");
                }
                Thread.Sleep(15);
            }
            return true;
        }

        /// <summary>Connects to the first Discord endpoint that answers, or returns null.</summary>
        internal static IpcPipe Connect(bool windows)
        {
            if (windows)
            {
                for (int i = 0; i < 10; i++)
                {
                    IpcPipe pipe = WindowsPipe.Open(@"\\.\pipe\" + BaseName + i);
                    if (pipe != null)
                    {
                        return pipe;
                    }
                }
                return null;
            }
            foreach (string folder in UnixFolders())
            {
                for (int i = 0; i < 10; i++)
                {
                    string path = Path.Combine(folder, BaseName + i);
                    if (File.Exists(path))
                    {
                        IpcPipe pipe = UnixSocketPipe.Open(path);
                        if (pipe != null)
                        {
                            return pipe;
                        }
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Where Discord clients put their socket: the runtime or temporary folder (XDG_RUNTIME_DIR, TMPDIR, TMP, TEMP,
        /// /tmp), or a Flatpak or Snap folder inside it.
        /// </summary>
        internal static List<string> UnixFolders()
        {
            var bases = new List<string>();
            foreach (string name in new[] { "XDG_RUNTIME_DIR", "TMPDIR", "TMP", "TEMP" })
            {
                string value = Environment.GetEnvironmentVariable(name);
                if (!string.IsNullOrEmpty(value) && !bases.Contains(value))
                {
                    bases.Add(value);
                }
            }
            if (!bases.Contains("/tmp"))
            {
                bases.Add("/tmp");
            }
            var folders = new List<string>();
            foreach (string b in bases)
            {
                folders.Add(b);
                folders.Add(Path.Combine(b, "app/com.discordapp.Discord"));
                folders.Add(Path.Combine(b, "app/com.discordapp.DiscordCanary"));
                folders.Add(Path.Combine(b, ".flatpak/dev.vencord.Vesktop/xdg-run"));
                folders.Add(Path.Combine(b, "snap.discord"));
                folders.Add(Path.Combine(b, "snap.discord-canary"));
            }
            return folders;
        }
    }

    /// <summary>One connection to a Discord client.</summary>
    internal abstract class IpcPipe : IDisposable
    {
        /// <summary>Bytes that can be read without blocking; throws when the connection is gone.</summary>
        public abstract int Available { get; }

        public abstract int Read(byte[] buffer, int offset, int count);

        public abstract void Write(byte[] buffer, int count);

        public abstract void Dispose();
    }

    /// <summary>
    /// A Windows named pipe opened with CreateFile, read only as far as PeekNamedPipe says is there, so no call waits
    /// on Discord (a blocked synchronous read would also block writes on the same handle).
    /// </summary>
    internal sealed class WindowsPipe : IpcPipe
    {
        private const uint GenericRead = 0x80000000;
        private const uint GenericWrite = 0x40000000;
        private const uint OpenExisting = 3;

        private readonly SafeFileHandle handle;

        internal WindowsPipe(SafeFileHandle handle)
        {
            this.handle = handle;
        }

        internal static WindowsPipe Open(string name)
        {
            SafeFileHandle h = CreateFileW(name, GenericRead | GenericWrite, 0, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);
            if (h.IsInvalid)
            {
                h.Dispose();
                return null;
            }
            return new WindowsPipe(h);
        }

        public override int Available
        {
            get
            {
                if (!PeekNamedPipe(handle, IntPtr.Zero, 0, IntPtr.Zero, out uint total, IntPtr.Zero))
                {
                    throw new IOException("pipe closed (" + Marshal.GetLastWin32Error() + ")");
                }
                return (int)Math.Min(total, int.MaxValue);
            }
        }

        public override unsafe int Read(byte[] buffer, int offset, int count)
        {
            fixed (byte* p = buffer)
            {
                if (!ReadFile(handle, p + offset, (uint)count, out uint read, IntPtr.Zero))
                {
                    throw new IOException("pipe read failed (" + Marshal.GetLastWin32Error() + ")");
                }
                return (int)read;
            }
        }

        public override unsafe void Write(byte[] buffer, int count)
        {
            int done = 0;
            fixed (byte* p = buffer)
            {
                while (done < count)
                {
                    if (!WriteFile(handle, p + done, (uint)(count - done), out uint written, IntPtr.Zero) || written == 0)
                    {
                        throw new IOException("pipe write failed (" + Marshal.GetLastWin32Error() + ")");
                    }
                    done += (int)written;
                }
            }
        }

        public override void Dispose()
        {
            handle.Dispose();
        }

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFileW(string name, uint access, uint share, IntPtr security,
            uint creation, uint flags, IntPtr template);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool PeekNamedPipe(SafeFileHandle pipe, IntPtr buffer, uint size, IntPtr read,
            out uint totalAvailable, IntPtr leftThisMessage);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern unsafe bool ReadFile(SafeFileHandle file, byte* buffer, uint count, out uint read, IntPtr overlapped);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern unsafe bool WriteFile(SafeFileHandle file, byte* buffer, uint count, out uint written, IntPtr overlapped);
    }

    /// <summary>A Unix domain stream socket (Linux, macOS), addressed through <see cref="UnixPathEndPoint"/>.</summary>
    internal sealed class UnixSocketPipe : IpcPipe
    {
        private readonly Socket socket;

        internal UnixSocketPipe(Socket socket)
        {
            this.socket = socket;
        }

        internal static UnixSocketPipe Open(string path)
        {
            Socket s = null;
            try
            {
                s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                s.Connect(new UnixPathEndPoint(path));
                return new UnixSocketPipe(s);
            }
            catch (SocketException)
            {
                s?.Close();
                return null;
            }
        }

        public override int Available
        {
            get
            {
                // Poll reports readable with nothing to read once the peer has closed.
                int n = socket.Available;
                if (n == 0 && socket.Poll(0, SelectMode.SelectRead) && socket.Available == 0)
                {
                    throw new IOException("Discord closed the connection");
                }
                return n;
            }
        }

        public override int Read(byte[] buffer, int offset, int count) => socket.Receive(buffer, offset, count, SocketFlags.None);

        public override void Write(byte[] buffer, int count)
        {
            int done = 0;
            while (done < count)
            {
                done += socket.Send(buffer, done, count - done, SocketFlags.None);
            }
        }

        public override void Dispose()
        {
            socket.Close();
        }
    }

    /// <summary>
    /// A filesystem path as a socket address (sockaddr_un). The game's class library has no Unix endpoint type, and
    /// its Socket connects any EndPoint through <see cref="Serialize"/>, which leaves the family bytes to SocketAddress.
    /// </summary>
    internal sealed class UnixPathEndPoint : EndPoint
    {
        internal readonly string Path;

        internal UnixPathEndPoint(string path)
        {
            Path = path;
        }

        public override AddressFamily AddressFamily => AddressFamily.Unix;

        public override SocketAddress Serialize()
        {
            byte[] bytes = Encoding.UTF8.GetBytes(Path);
            var address = new SocketAddress(AddressFamily.Unix, 2 + bytes.Length + 1);
            for (int i = 0; i < bytes.Length; i++)
            {
                address[2 + i] = bytes[i];
            }
            address[2 + bytes.Length] = 0;
            return address;
        }

        public override EndPoint Create(SocketAddress socketAddress)
        {
            int length = 0;
            while (2 + length < socketAddress.Size && socketAddress[2 + length] != 0)
            {
                length++;
            }
            byte[] bytes = new byte[length];
            for (int i = 0; i < length; i++)
            {
                bytes[i] = socketAddress[2 + i];
            }
            return new UnixPathEndPoint(Encoding.UTF8.GetString(bytes));
        }

        public override string ToString() => Path;
    }
}
