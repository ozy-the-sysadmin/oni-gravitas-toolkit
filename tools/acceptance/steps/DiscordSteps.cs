// DiscordStatus: what the player's Discord shows. The harness game never talks to the real Discord app (the acceptance
// hooks point the mod's Discord connection at a pipe name nothing serves, GravitasAcceptance.KeepOffRealDiscord); a
// scenario that needs Discord starts a stand-in: a local pipe speaking Discord's IPC (handshake, SET_ACTIVITY, ping,
// close), which keeps the status it was last sent, as Discord shows it to the player's friends.
using System;
using System.Collections;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using GravitasToolkit.Features.Discord;
using Newtonsoft.Json.Linq;
using OniTests.Acceptance;

namespace OniTests
{
    /// <summary>A Discord stand-in on <c>\\.\pipe\&lt;prefix&gt;0</c>; its own thread touches nothing of the game.</summary>
    public sealed class FakeDiscord
    {
        public const string Prefix = "gravitas-acceptance-discord-";

        private readonly string baseName;
        private readonly object gate = new object();
        private volatile bool stopping;
        private Thread thread;
        private string details, state;
        private bool shown;

        /// <summary>The pipe exists and waits for a client: a connection attempt now finds Discord.</summary>
        public bool Listening { get; private set; }

        public int Handshakes { get; private set; }
        public int Updates { get; private set; }
        public string LastError { get; private set; }

        public FakeDiscord()
        {
            baseName = Prefix + System.Diagnostics.Process.GetCurrentProcess().Id + "-";
        }

        /// <summary>The pipe name before its index, as the mod's DiscordIpc.BaseName takes it.</summary>
        public string BaseName => baseName;

        /// <summary>The two lines of the status shown now, or null when none is shown.</summary>
        public string[] Shown()
        {
            lock (gate) return shown ? new[] { details ?? "", state ?? "" } : null;
        }

        public void Start()
        {
            thread = new Thread(Run) { IsBackground = true, Name = "Acceptance fake Discord" };
            thread.Start();
        }

        public void Stop()
        {
            stopping = true;
            thread?.Join(3000);
        }

        private void Run()
        {
            while (!stopping)
            {
                try
                {
                    using (var pipe = new NamedPipeServerStream(baseName + "0", PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous))
                    {
                        Task wait = pipe.WaitForConnectionAsync();
                        Listening = true;
                        while (!stopping && !wait.Wait(200)) { }
                        if (stopping) return;
                        Serve(pipe);
                    }
                }
                catch (Exception e)
                {
                    LastError = e.GetType().Name + ": " + e.Message;
                    if (!stopping) Thread.Sleep(200);
                }
                lock (gate) shown = false;   // Discord drops a client's status when its connection closes
            }
        }

        private void Serve(NamedPipeServerStream pipe)
        {
            var header = new byte[8];
            while (!stopping)
            {
                if (!ReadExactly(pipe, header, 8)) return;
                int op = BitConverter.ToInt32(header, 0), length = BitConverter.ToInt32(header, 4);
                if (length < 0 || length > 1 << 20) throw new IOException("a frame of " + length + " bytes");
                var body = new byte[length];
                if (!ReadExactly(pipe, body, length)) return;
                string json = Encoding.UTF8.GetString(body);
                switch (op)
                {
                    case 0:
                        Handshakes++;
                        Send(pipe, 1, "{\"cmd\":\"DISPATCH\",\"evt\":\"READY\",\"data\":{\"v\":1,\"user\":{\"id\":\"0\",\"username\":\"acceptance\"}},\"nonce\":null}");
                        break;
                    case 1:
                        JObject cmd = JObject.Parse(json);
                        if ((string)cmd["cmd"] == "SET_ACTIVITY")
                        {
                            JToken activity = cmd["args"]?["activity"];
                            lock (gate)
                            {
                                shown = activity != null && activity.Type == JTokenType.Object;
                                details = shown ? (string)activity["details"] : null;
                                state = shown ? (string)activity["state"] : null;
                            }
                            Updates++;
                        }
                        Send(pipe, 1, "{\"cmd\":" + cmd["cmd"].ToString(Newtonsoft.Json.Formatting.None) + ",\"data\":{},\"evt\":null,\"nonce\":"
                            + (cmd["nonce"] ?? JValue.CreateNull()).ToString(Newtonsoft.Json.Formatting.None) + "}");
                        break;
                    case 2:
                        return;
                    case 3:
                        Send(pipe, 4, json);
                        break;
                }
            }
        }

        private bool ReadExactly(Stream s, byte[] buffer, int count)
        {
            int got = 0;
            while (got < count)
            {
                Task<int> read = s.ReadAsync(buffer, got, count - got);
                while (!read.Wait(200))
                    if (stopping) return false;
                if (read.Result <= 0) return false;
                got += read.Result;
            }
            return true;
        }

        private static void Send(Stream s, int op, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            var frame = new byte[8 + body.Length];
            BitConverter.GetBytes(op).CopyTo(frame, 0);
            BitConverter.GetBytes(body.Length).CopyTo(frame, 4);
            body.CopyTo(frame, 8);
            s.Write(frame, 0, frame.Length);
            s.Flush();
        }
    }

    public static class DiscordSteps
    {
        private const string FakeKey = "discord steps: fake Discord";

        private static FakeDiscord Fake() =>
            ScenarioContext.Values.TryGetValue(FakeKey, out object v) ? (FakeDiscord)v : throw new Exception("no Discord: \"Given Discord is running on this computer\" first");

        /// <summary>
        /// The stand-in started, and the mod's connection pointed at it. A connection the mod already holds (or a wait
        /// between attempts, 45 s) is ended first, as quitting and starting Discord would.
        /// </summary>
        [Given("Discord is running on this computer")]
        public static IEnumerator DiscordRunning()
        {
            ScenarioContext.SetupOnly("starting a Discord stand-in");
            var fake = new FakeDiscord();
            fake.Start();
            ScenarioContext.Values[FakeKey] = fake;
            string before = DiscordIpc.BaseName;
            DiscordIpc.BaseName = fake.BaseName;
            ScenarioContext.OnCleanup(() =>
            {
                DiscordIpc.BaseName = before.StartsWith(FakeDiscord.Prefix, StringComparison.Ordinal) ? GravitasAcceptance.NoDiscord : before;
                fake.Stop();
            });
            // A client that tried before the pipe existed would wait 45 s before trying again.
            yield return Wait.Until(() => fake.Listening, 10f, "the Discord stand-in's pipe" + (fake.LastError != null ? " (" + fake.LastError + ")" : ""));
            DiscordStatus feature = DiscordStatus.instance;
            if (feature != null && feature.Active)
            {
                feature.StopClient(0);
                feature.Refresh();
            }
            yield return Kit.Frames(3);
        }

        private static IEnumerator Shows(string details, string state)
        {
            FakeDiscord fake = Fake();
            // The mod sends at most one update every 5 s, and the first after connecting.
            float end = UnityEngine.Time.realtimeSinceStartup + 20f;
            while (true)
            {
                string[] s = fake.Shown();
                if (s != null && s[0] == details && s[1] == state) yield break;
                if (UnityEngine.Time.realtimeSinceStartup > end)
                    throw new StepFailed("Discord shows " + (s == null ? "nothing" : "\"" + s[0] + "\" / \"" + s[1] + "\"") + " after 20 s, not \"" + details + "\" / \"" + state + "\" ("
                        + fake.Handshakes + " connection(s), " + fake.Updates + " update(s)" + (fake.LastError != null ? ", " + fake.LastError : "") + ")");
                yield return null;
            }
        }

        /// <summary>What the colony's top bar shows: its name, the cycle and the Duplicants.</summary>
        [Then("Discord shows the colony's name, its cycle and its number of Duplicants")]
        public static IEnumerator ShowsColony()
        {
            int n = Components.LiveMinionIdentities.Count;
            string dupes = n == 1 ? "1 Duplicant" : n + " Duplicants";
            return Shows(SaveGame.Instance.BaseName + " colony", "Cycle " + GameUtil.GetCurrentCycle() + " · " + dupes);
        }

        [Then("Discord shows {string}")]
        public static IEnumerator ShowsText(string text) => Shows(text, "");

        [When("the player quits to the main menu")]
        public static IEnumerator QuitsToMainMenu() => NewColonySteps.QuitToMainMenu();
    }
}
