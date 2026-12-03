using System;
using System.IO;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace GravitasToolkit.Features.Discord
{
    using DateTime = System.DateTime;

    /// <summary>
    /// Sends the activity to the local Discord client from a background thread. The main thread only hands over the
    /// newest activity (<see cref="Show"/>); the thread connects when there is something to show, retries a missing
    /// Discord every <see cref="RetrySeconds"/>, and sends at most one SET_ACTIVITY every <see cref="MinSendSeconds"/>
    /// (Discord allows about five per 20 s), always the latest, so a burst of changes becomes one update.
    /// </summary>
    internal sealed class DiscordClient
    {
        internal const double RetrySeconds = 45;
        internal const double MinSendSeconds = 5;
        private const int ReplyTimeoutMs = 5000;
        private const int HealthCheckMs = 15000;

        private readonly string clientId;
        private readonly bool windows;
        private readonly int pid;
        private readonly object gate = new object();
        private bool woken;

        // Shared with the main thread under 'gate'.
        private string wanted;
        private bool wantedSet;
        private bool stopping;
        private Thread thread;

        // Worker thread only.
        private IpcPipe pipe;
        private string sent;
        private bool sentAny;
        private DateTime lastSend = DateTime.MinValue;
        private DateTime lastAttempt = DateTime.MinValue;
        private int nonce;

        // Read by tests.
        internal volatile int Sends;
        internal volatile int Connects;
        internal volatile int Attempts;
        internal volatile string LastError;

        internal DiscordClient(string clientId, bool windows, int pid)
        {
            this.clientId = clientId;
            this.windows = windows;
            this.pid = pid;
        }

        internal bool Connected => pipe != null;

        /// <summary>The activity JSON to show, or null to clear it. Never waits.</summary>
        internal void Show(string activityJson)
        {
            lock (gate)
            {
                if (wantedSet && wanted == activityJson)
                {
                    return;
                }
                wanted = activityJson;
                wantedSet = true;
                if (thread == null && !stopping)
                {
                    thread = new Thread(Run) { IsBackground = true, Name = "GravitasToolkit Discord" };
                    thread.Start();
                }
                woken = true;
                Monitor.Pulse(gate);
            }
        }

        /// <summary>Clears the activity, closes the connection and ends the thread, within about a second.</summary>
        internal void Stop(int waitMs)
        {
            Thread t;
            lock (gate)
            {
                stopping = true;
                t = thread;
                Monitor.Pulse(gate);
            }
            if (t != null && waitMs > 0)
            {
                t.Join(waitMs);
            }
        }

        private void Run()
        {
            try
            {
                while (true)
                {
                    string target;
                    bool stop;
                    lock (gate)
                    {
                        target = wanted;
                        stop = stopping;
                    }
                    if (stop)
                    {
                        break;
                    }
                    int sleepMs = Step(target);
                    lock (gate)
                    {
                        if (!woken && !stopping)
                        {
                            Monitor.Wait(gate, sleepMs);
                        }
                        woken = false;
                    }
                }
            }
            catch (Exception e)
            {
                LastError = e.Message;
                DiscordStatus.Report("worker", e.ToString());
            }
            finally
            {
                Close(true);
                lock (gate)
                {
                    thread = null;
                }
            }
        }

        /// <summary>One pass: connect or send if due; returns how long to sleep before the next pass.</summary>
        private int Step(string target)
        {
            DateTime now = DateTime.UtcNow;
            if (pipe != null && sentAny && target == sent)
            {
                return KeepAlive() ? HealthCheckMs : 0;
            }
            if (pipe == null)
            {
                if (target == null)
                {
                    // Discord drops a client's status when its connection closes: nothing to clear.
                    return Timeout.Infinite;
                }
                double sinceAttempt = (now - lastAttempt).TotalSeconds;
                if (sinceAttempt < RetrySeconds)
                {
                    return (int)((RetrySeconds - sinceAttempt) * 1000) + 10;
                }
                lastAttempt = now;
                if (!TryConnect())
                {
                    return (int)(RetrySeconds * 1000);
                }
                sentAny = false;
            }
            double sinceSend = (now - lastSend).TotalSeconds;
            if (sinceSend < MinSendSeconds)
            {
                return (int)((MinSendSeconds - sinceSend) * 1000) + 10;
            }
            try
            {
                SetActivity(target);
                sent = target;
                sentAny = true;
                lastSend = DateTime.UtcNow;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                DiscordStatus.Report("lost", "the connection to Discord was lost: " + e.Message);
                Close(false);
            }
            return 0;
        }

        /// <summary>
        /// Answers pings and notices a Discord that quit, so the status comes back by itself when Discord is restarted.
        /// Returns false when the connection was lost.
        /// </summary>
        private bool KeepAlive()
        {
            try
            {
                while (pipe.Available > 0)
                {
                    if (!DiscordIpc.TryReceive(pipe, 100, out int op, out string json))
                    {
                        break;
                    }
                    if (op == DiscordIpc.OpPing)
                    {
                        DiscordIpc.Send(pipe, DiscordIpc.OpPong, json);
                    }
                    else if (op == DiscordIpc.OpClose)
                    {
                        throw new IOException("Discord closed the connection: " + json);
                    }
                }
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                DiscordStatus.Report("lost", "the connection to Discord was lost: " + e.Message);
                pipe.Dispose();
                pipe = null;
                sentAny = false;
                return false;
            }
        }

        private bool TryConnect()
        {
            Attempts++;
            IpcPipe p = null;
            try
            {
                p = DiscordIpc.Connect(windows);
                if (p == null)
                {
                    DiscordStatus.Report("absent", "Discord is not running; looking again every " + RetrySeconds + " s");
                    return false;
                }
                DiscordIpc.Send(p, DiscordIpc.OpHandshake, "{\"v\":1,\"client_id\":" + JsonConvert.ToString(clientId) + "}");
                if (!DiscordIpc.TryReceive(p, ReplyTimeoutMs, out int op, out string json))
                {
                    throw new IOException("no answer to the handshake");
                }
                if (op != DiscordIpc.OpFrame)
                {
                    throw new IOException("handshake refused: " + json);
                }
                pipe = p;
                Connects++;
                DiscordStatus.Report("connected", "connected to Discord");
                return true;
            }
            catch (Exception e)
            {
                LastError = e.Message;
                DiscordStatus.Report("connect", "could not talk to Discord: " + e.Message);
                p?.Dispose();
                return false;
            }
        }

        private void SetActivity(string activityJson)
        {
            string id = (++nonce).ToString(System.Globalization.CultureInfo.InvariantCulture);
            DiscordIpc.Send(pipe, DiscordIpc.OpFrame, Command(pid, activityJson, id));
            Sends++;
            DateTime deadline = DateTime.UtcNow.AddMilliseconds(ReplyTimeoutMs);
            while (DateTime.UtcNow < deadline)
            {
                if (!DiscordIpc.TryReceive(pipe, (int)Math.Max(1, (deadline - DateTime.UtcNow).TotalMilliseconds), out int op, out string json))
                {
                    break;
                }
                if (op == DiscordIpc.OpPing)
                {
                    DiscordIpc.Send(pipe, DiscordIpc.OpPong, json);
                    continue;
                }
                if (op == DiscordIpc.OpClose)
                {
                    throw new IOException("Discord closed the connection: " + json);
                }
                JObject reply = JObject.Parse(json);
                if ((string)reply["nonce"] != id)
                {
                    continue;
                }
                if ((string)reply["evt"] == "ERROR")
                {
                    DiscordStatus.Report("refused", "Discord refused the status: " + reply["data"]);
                }
                return;
            }
            throw new IOException("Discord did not answer");
        }

        /// <summary>The SET_ACTIVITY command; a null activity clears the status.</summary>
        internal static string Command(int pid, string activityJson, string nonce) =>
            "{\"cmd\":\"SET_ACTIVITY\",\"args\":{\"pid\":" + pid.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + (activityJson != null ? ",\"activity\":" + activityJson : "")
            + "},\"nonce\":" + JsonConvert.ToString(nonce) + "}";

        private void Close(bool clearFirst)
        {
            if (pipe == null)
            {
                return;
            }
            try
            {
                if (clearFirst && sentAny && sent != null)
                {
                    SetActivity(null);
                }
                DiscordIpc.Send(pipe, DiscordIpc.OpClose, "{}");
            }
            catch (Exception)
            {
                // Discord is gone already: nothing left to close politely.
            }
            pipe.Dispose();
            pipe = null;
        }
    }
}
