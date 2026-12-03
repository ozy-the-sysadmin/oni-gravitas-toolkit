// DiscordStatus: the colony in the player's Discord status, over Discord's local IPC.
// arg: steps separated by ';' (default "frame;json;absent;build;events;fake;burst;unix;menu"); run in a colony.
//   frame   frame encoding: little-endian opcode and length, UTF-8 body; SET_ACTIVITY command with and without activity
//   json    activity JSON: two lines, timestamp, long and short texts
//   absent  no Discord (endpoint name nobody serves): turning the option on neither blocks nor throws, the client tries
//           once, logs, and does not retry before its delay
//   build   the activity follows the colony: name, cycle, Duplicant count, time; each sub-option removes its part
//   events  a new cycle and a Duplicant leaving or arriving rebuild the activity; nothing else does (no polling)
//   fake    against a fake Discord (a named pipe served by this test, Windows only): handshake v1 with the application
//           id, the colony's SET_ACTIVITY with the game's pid, an answer per nonce; option off clears the status and
//           sends CLOSE
//   burst   ten changes in a row become at most two SET_ACTIVITY, the last one the newest; spacing >= MinSendSeconds
//   unix    the Unix socket transport against an AF_UNIX server in the temp folder (where the OS has AF_UNIX); info only
//           when unsupported
//   menu    quits to the main menu (last: the game stays there): "In the main menu" is built and sent on the same
//           connection
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using GravitasToolkit.Core;
using GravitasToolkit.Features.Discord;
using Microsoft.Win32.SafeHandles;
using Newtonsoft.Json.Linq;

namespace OniTests
{
    public static class DiscordStatusTest
    {
        const string TestPipe = "gtk-test-ipc-";

        public static IEnumerator Run(string arg, StringBuilder o)
        {
            Report r = new Report("DiscordStatus", o);
            Options opts = Options.Instance;
            bool was = opts.DiscordStatus, wasColony = opts.DiscordStatusColony, wasDupes = opts.DiscordStatusDuplicants, wasTime = opts.DiscordStatusTime;
            string wasBase = DiscordIpc.BaseName;
            FakeDiscord fake = null;
            try
            {
                foreach (string step in (string.IsNullOrEmpty(arg) ? "frame;json;absent;build;events;fake;burst;unix;menu" : arg).Split(';'))
                {
                    switch (step)
                    {
                        case "frame":
                        {
                            byte[] f = DiscordIpc.Encode(1, "{\"a\":\"é\"}");
                            r.Equal(8 + 10, f.Length, "frame length (é is two bytes)");
                            r.Equal("01-00-00-00-0A-00-00-00", BitConverter.ToString(f, 0, 8), "header little-endian");
                            r.Equal("{\"a\":\"é\"}", Encoding.UTF8.GetString(f, 8, f.Length - 8), "body UTF-8");
                            byte[] big = DiscordIpc.Encode(2, new string('x', 70000));
                            r.Equal(70000, DiscordIpc.ReadInt(big, 4), "length over 65535");
                            r.Equal(2, DiscordIpc.ReadInt(big, 0), "opcode CLOSE");
                            JObject cmd = JObject.Parse(DiscordClient.Command(4242, "{\"details\":\"x y\"}", "7"));
                            r.Equal("SET_ACTIVITY", (string)cmd["cmd"], "cmd");
                            r.Equal(4242, (int)cmd["args"]["pid"], "pid");
                            r.Equal("x y", (string)cmd["args"]["activity"]["details"], "activity");
                            r.Equal("7", (string)cmd["nonce"], "nonce");
                            JObject clear = JObject.Parse(DiscordClient.Command(4242, null, "8"));
                            r.Check(clear["args"]["activity"] == null, "clear has no activity");
                            break;
                        }
                        case "json":
                        {
                            JObject a = JObject.Parse(DiscordStatus.ActivityJson("Slushino colony", "Cycle 152 · 12 Duplicants", 1700000000));
                            r.Equal("Slushino colony", (string)a["details"], "details");
                            r.Equal("Cycle 152 · 12 Duplicants", (string)a["state"], "state");
                            r.Equal(1700000000L, (long)a["timestamps"]["start"], "start");
                            JObject b = JObject.Parse(DiscordStatus.ActivityJson("In the main menu", null, 0));
                            r.Check(b["state"] == null && b["timestamps"] == null, "main menu: one line, no time");
                            JObject c = JObject.Parse(DiscordStatus.ActivityJson(new string('w', 300) + "\"\\", "x", 0));
                            r.Equal(128, ((string)c["details"]).Length, "long text cut to 128");
                            r.Equal(2, ((string)c["state"]).Length, "short text padded to 2");
                            break;
                        }
                        case "absent":
                        {
                            DiscordIpc.BaseName = "gtk-nobody-ipc-";
                            TestLab.SetOpt("DiscordStatus=False", o);
                            var sw = System.Diagnostics.Stopwatch.StartNew();
                            TestLab.SetOpt("DiscordStatus=True", o);
                            sw.Stop();
                            r.Check(Kit.Feature("DiscordStatus").Active, "active");
                            r.AtMost(50f, (float)sw.Elapsed.TotalMilliseconds, "turning on took ms");
                            DiscordClient c = DiscordStatus.Client;
                            r.Check(c != null, "client made");
                            yield return Kit.RealSeconds(2f);
                            r.Equal(1, c.Attempts, "one attempt");
                            r.Equal(0, c.Connects, "no connection");
                            r.Equal(0, c.Sends, "nothing sent");
                            yield return Kit.RealSeconds(3f);
                            r.Equal(1, c.Attempts, "no retry within seconds");
                            TestLab.SetOpt("DiscordStatus=False", o);
                            r.Check(DiscordStatus.Client == null, "off drops the client");
                            break;
                        }
                        case "build":
                        {
                            DiscordIpc.BaseName = "gtk-nobody-ipc-";
                            TestLab.SetOpt("DiscordStatusColony=True", o);
                            TestLab.SetOpt("DiscordStatusDuplicants=True", o);
                            TestLab.SetOpt("DiscordStatusTime=True", o);
                            TestLab.SetOpt("DiscordStatus=True", o);
                            JObject a = JObject.Parse(DiscordStatus.LastActivity);
                            string name = SaveGame.Instance.BaseName;
                            int n = Components.LiveMinionIdentities.Count;
                            r.Info("activity " + DiscordStatus.LastActivity);
                            r.Equal(name + " colony", (string)a["details"], "colony line");
                            r.Equal("Cycle " + GameUtil.GetCurrentCycle() + " · " + (n == 1 ? "1 Duplicant" : n + " Duplicants"), (string)a["state"], "cycle and Duplicants");
                            long start = (long)a["timestamps"]["start"];
                            long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                            r.Check(start > now - 86400 && start <= now, "start is the colony load time", start + " vs " + now);
                            TestLab.SetOpt("DiscordStatusDuplicants=False", o);
                            a = JObject.Parse(DiscordStatus.LastActivity);
                            r.Equal("Cycle " + GameUtil.GetCurrentCycle(), (string)a["state"], "no Duplicants");
                            TestLab.SetOpt("DiscordStatusColony=False", o);
                            a = JObject.Parse(DiscordStatus.LastActivity);
                            r.Equal("In a colony", (string)a["details"], "no colony name");
                            r.Check(a["state"] == null, "no state line");
                            TestLab.SetOpt("DiscordStatusTime=False", o);
                            a = JObject.Parse(DiscordStatus.LastActivity);
                            r.Check(a["timestamps"] == null, "no time");
                            TestLab.SetOpt("DiscordStatusColony=True", o);
                            TestLab.SetOpt("DiscordStatusDuplicants=True", o);
                            TestLab.SetOpt("DiscordStatusTime=True", o);
                            break;
                        }
                        case "events":
                        {
                            DiscordIpc.BaseName = "gtk-nobody-ipc-";
                            TestLab.SetOpt("DiscordStatus=True", o);
                            int before = DiscordStatus.Builds;
                            yield return Kit.RealSeconds(1f);
                            r.Equal(before, DiscordStatus.Builds, "no rebuild while nothing happens");
                            GameClock.Instance.Trigger((int)GameHashes.NewDay);
                            r.Equal(before + 1, DiscordStatus.Builds, "new cycle rebuilds");
                            // Removing a real Duplicant from the list would also run the game's own listeners: check that
                            // ours is subscribed to both events, then call it.
                            foreach (string ev in new[] { "OnAdd", "OnRemove" })
                            {
                                var d = HarmonyLib.Traverse.Create(Components.LiveMinionIdentities).Field(ev).GetValue<Delegate>();
                                r.Check(d != null && d.GetInvocationList().Count(x => x.Method.Name == "OnDuplicantChanged") == 1,
                                    "subscribed once to LiveMinionIdentities." + ev);
                            }
                            HarmonyLib.AccessTools.Method(typeof(DiscordStatus), "OnDuplicantChanged").Invoke(null, new object[] { null });
                            r.Equal(before + 2, DiscordStatus.Builds, "Duplicant change rebuilds");
                            TestLab.SetOpt("DiscordStatus=False", o);
                            TestLab.SetOpt("DiscordStatus=True", o);
                            var d2 = HarmonyLib.Traverse.Create(Components.LiveMinionIdentities).Field("OnAdd").GetValue<Delegate>();
                            r.Equal(1, d2.GetInvocationList().Count(x => x.Method.Name == "OnDuplicantChanged"), "off and on does not subscribe twice");
                            break;
                        }
                        case "fake":
                        {
                            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                            {
                                r.Info("fake: Windows only, skipped");
                                break;
                            }
                            TestLab.SetOpt("DiscordStatus=False", o);
                            DiscordIpc.BaseName = TestPipe;
                            fake = new FakeDiscord(@"\\.\pipe\" + TestPipe + "0");
                            TestLab.SetOpt("DiscordStatus=True", o);
                            bool[] got = new bool[1];
                            yield return Kit.Until(() => fake.Count(DiscordIpc.OpFrame) >= 1, 10f, got);
                            r.Check(got[0], "SET_ACTIVITY received");
                            var hs = fake.Frames.FirstOrDefault();
                            r.Equal(DiscordIpc.OpHandshake, hs.Key, "handshake first");
                            if (hs.Value != null)
                            {
                                JObject h = JObject.Parse(hs.Value);
                                r.Equal(1, (int)h["v"], "version 1");
                                r.Equal(DiscordStatus.ApplicationId, (string)h["client_id"], "client id");
                            }
                            var set = fake.Frames.FirstOrDefault(f => f.Key == DiscordIpc.OpFrame);
                            if (set.Value != null)
                            {
                                JObject s = JObject.Parse(set.Value);
                                r.Equal("SET_ACTIVITY", (string)s["cmd"], "command");
                                r.Equal(System.Diagnostics.Process.GetCurrentProcess().Id, (int)s["args"]["pid"], "game pid");
                                r.Equal(JObject.Parse(DiscordStatus.LastActivity).ToString(), s["args"]["activity"].ToString(), "the colony's activity");
                                r.Info("sent " + set.Value);
                            }
                            yield return Kit.RealSeconds(0.5f);
                            r.Equal(1, DiscordStatus.Client.Connects, "connected once");
                            r.Equal(1, DiscordStatus.Client.Sends, "one send (answered)");
                            r.Check(DiscordStatus.Client.LastError == null, "no error", DiscordStatus.Client.LastError);
                            int framesBefore = fake.Frames.Count;
                            TestLab.SetOpt("DiscordStatus=False", o);
                            yield return Kit.Until(() => fake.Count(DiscordIpc.OpClose) >= 1, 10f, got);
                            r.Check(got[0], "CLOSE received after option off");
                            var after = fake.Frames.Skip(framesBefore).ToList();
                            r.Check(after.Count >= 2 && after[0].Key == DiscordIpc.OpFrame
                                && JObject.Parse(after[0].Value)["args"]["activity"] == null, "cleared before closing",
                                string.Join(" | ", after.Select(f => f.Key + ":" + f.Value)));
                            break;
                        }
                        case "burst":
                        {
                            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
                            {
                                r.Info("burst: Windows only, skipped");
                                break;
                            }
                            TestLab.SetOpt("DiscordStatus=False", o);
                            DiscordIpc.BaseName = TestPipe;
                            if (fake == null) fake = new FakeDiscord(@"\\.\pipe\" + TestPipe + "0");
                            fake.Clear();
                            var c = new DiscordClient("123", true, 1);
                            try
                            {
                                c.Show(DiscordStatus.ActivityJson("first", null, 0));
                                bool[] got = new bool[1];
                                yield return Kit.Until(() => c.Sends >= 1, 10f, got);
                                r.Check(got[0], "first sent");
                                for (int i = 1; i <= 10; i++)
                                {
                                    c.Show(DiscordStatus.ActivityJson("change " + i, null, 0));
                                    yield return null;
                                }
                                yield return Kit.RealSeconds((float)DiscordClient.MinSendSeconds + 2f);
                                var sets = fake.Frames.Where(f => f.Key == DiscordIpc.OpFrame).ToList();
                                r.Equal(2, sets.Count, "first + one coalesced send");
                                if (sets.Count > 0)
                                    r.Equal("change 10", (string)JObject.Parse(sets.Last().Value)["args"]["activity"]["details"], "newest sent");
                                if (fake.Times.Count >= 2)
                                    r.AtLeast((float)DiscordClient.MinSendSeconds - 0.2f, (float)(fake.Times[1] - fake.Times[0]).TotalSeconds, "spacing s");
                                c.Show(DiscordStatus.ActivityJson("change 10", null, 0));
                                yield return Kit.RealSeconds(1f);
                                r.Equal(2, fake.Frames.Count(f => f.Key == DiscordIpc.OpFrame), "same activity not resent");
                            }
                            finally
                            {
                                c.Stop(3000);
                            }
                            break;
                        }
                        case "unix":
                        {
                            string path = Path.Combine(Path.GetTempPath(), "gtk-ipc-test-" + Environment.TickCount);
                            Socket server = null;
                            IpcPipe client = null;
                            Socket accepted = null;
                            try
                            {
                                server = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
                                server.Bind(new UnixPathEndPoint(path));
                                server.Listen(1);
                            }
                            catch (Exception e)
                            {
                                r.Info("unix: AF_UNIX server unavailable here (" + e.GetType().Name + ": " + e.Message + "), skipped");
                                server?.Close();
                                server = null;
                            }
                            if (server == null) break;
                            try
                            {
                                client = UnixSocketPipe.Open(path);
                                r.Check(client != null, "unix connect");
                                if (client != null)
                                {
                                    accepted = server.Accept();
                                    DiscordIpc.Send(client, DiscordIpc.OpHandshake, "{\"v\":1}");
                                    byte[] buf = new byte[64];
                                    Thread.Sleep(100);
                                    int len = accepted.Receive(buf);
                                    r.Equal(8 + 7, len, "unix frame bytes");
                                    accepted.Send(DiscordIpc.Encode(DiscordIpc.OpFrame, "{\"evt\":\"READY\"}"));
                                    bool ok = DiscordIpc.TryReceive(client, 2000, out int op, out string json);
                                    r.Check(ok && op == 1 && json.Contains("READY"), "unix frame back");
                                    accepted.Close();
                                    accepted = null;
                                    Exception closed = null;
                                    try { DiscordIpc.TryReceive(client, 1000, out op, out json); }
                                    catch (Exception e) { closed = e; }
                                    r.Check(closed is IOException, "peer close noticed", closed?.Message);
                                }
                            }
                            finally
                            {
                                client?.Dispose();
                                accepted?.Close();
                                server.Close();
                                try { File.Delete(path); } catch (Exception) { }
                            }
                            break;
                        }
                        case "menu":
                        {
                            TestLab.SetOpt("DiscordStatus=False", o);
                            DiscordIpc.BaseName = TestPipe;
                            if (fake == null) fake = new FakeDiscord(@"\\.\pipe\" + TestPipe + "0");
                            fake.Clear();
                            TestLab.SetOpt("DiscordStatus=True", o);
                            bool[] got = new bool[1];
                            yield return Kit.Until(() => fake.Count(DiscordIpc.OpFrame) >= 1, 10f, got);
                            r.Check(got[0], "colony status sent");
                            PauseScreen.TriggerQuitGame();
                            yield return Kit.Until(() => MainMenu.Instance != null && Game.Instance == null, 60f, got);
                            r.Check(got[0], "main menu reached");
                            r.Equal(DiscordStatus.ActivityJson("In the main menu", null, 0), DiscordStatus.LastActivity, "main menu activity");
                            yield return Kit.Until(() => fake.Frames.Any(f => f.Key == DiscordIpc.OpFrame && f.Value.Contains("In the main menu")), 15f, got);
                            r.Check(got[0], "main menu status sent");
                            r.Equal(1, DiscordStatus.Client.Connects, "same connection across the scene change");
                            break;
                        }
                        default:
                            r.Check(false, "unknown step " + step);
                            break;
                    }
                }
            }
            finally
            {
                TestLab.SetOpt("DiscordStatus=False", null);
                DiscordIpc.BaseName = wasBase;
                fake?.Dispose();
                TestLab.SetOpt("DiscordStatusColony=" + wasColony, null);
                TestLab.SetOpt("DiscordStatusDuplicants=" + wasDupes, null);
                TestLab.SetOpt("DiscordStatusTime=" + wasTime, null);
                TestLab.SetOpt("DiscordStatus=" + was, null);
            }
            r.Summary();
        }

        /// <summary>
        /// A Discord stand-in on a Windows named pipe: answers the handshake with READY and every command with a reply
        /// carrying its nonce; records every frame. One client at a time, any number in a row.
        /// </summary>
        sealed class FakeDiscord : IDisposable
        {
            readonly string name;
            readonly Thread thread;
            volatile bool stop;
            readonly object gate = new object();
            readonly List<KeyValuePair<int, string>> frames = new List<KeyValuePair<int, string>>();
            readonly List<System.DateTime> times = new List<System.DateTime>();

            public FakeDiscord(string name)
            {
                this.name = name;
                thread = new Thread(Serve) { IsBackground = true, Name = "FakeDiscord" };
                thread.Start();
                Thread.Sleep(100);
            }

            public List<KeyValuePair<int, string>> Frames { get { lock (gate) return frames.ToList(); } }
            public List<System.DateTime> Times { get { lock (gate) return times.ToList(); } }
            public int Count(int op) { lock (gate) return frames.Count(f => f.Key == op); }
            public void Clear() { lock (gate) { frames.Clear(); times.Clear(); } }

            void Serve()
            {
                while (!stop)
                {
                    SafeFileHandle h = CreateNamedPipeW(name, 3, 0, 1, 65536, 65536, 0, IntPtr.Zero);
                    if (h.IsInvalid) { Thread.Sleep(200); continue; }
                    if (!ConnectNamedPipe(h, IntPtr.Zero) && Marshal.GetLastWin32Error() != 535)
                    {
                        h.Dispose();
                        continue;
                    }
                    var pipe = new WindowsPipe(h);
                    try
                    {
                        while (!stop)
                        {
                            if (!DiscordIpc.TryReceive(pipe, 200, out int op, out string json)) continue;
                            lock (gate)
                            {
                                frames.Add(new KeyValuePair<int, string>(op, json));
                                if (op == DiscordIpc.OpFrame) times.Add(System.DateTime.UtcNow);
                            }
                            if (op == DiscordIpc.OpHandshake)
                                DiscordIpc.Send(pipe, DiscordIpc.OpFrame, "{\"cmd\":\"DISPATCH\",\"evt\":\"READY\",\"data\":{\"v\":1}}");
                            else if (op == DiscordIpc.OpFrame)
                            {
                                JObject cmd = JObject.Parse(json);
                                DiscordIpc.Send(pipe, DiscordIpc.OpFrame, "{\"cmd\":\"SET_ACTIVITY\",\"evt\":null,\"data\":{},\"nonce\":\"" + (string)cmd["nonce"] + "\"}");
                            }
                            else if (op == DiscordIpc.OpClose) break;
                        }
                    }
                    catch (Exception)
                    {
                        // The client went away.
                    }
                    DisconnectNamedPipe(h);
                    pipe.Dispose();
                }
            }

            public void Dispose()
            {
                stop = true;
                // Unblock a ConnectNamedPipe still waiting for a client.
                WindowsPipe.Open(name)?.Dispose();
                thread.Join(2000);
            }

            [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
            static extern SafeFileHandle CreateNamedPipeW(string name, uint openMode, uint pipeMode, uint maxInstances,
                uint outSize, uint inSize, uint timeout, IntPtr security);

            [DllImport("kernel32.dll", SetLastError = true)]
            static extern bool ConnectNamedPipe(SafeFileHandle pipe, IntPtr overlapped);

            [DllImport("kernel32.dll", SetLastError = true)]
            static extern bool DisconnectNamedPipe(SafeFileHandle pipe);
        }
    }
}
