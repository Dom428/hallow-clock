// Hallow Clock - the Hallow family link (v1): a named pipe other Hallow apps talk to ("HallowFamily.Clock.<user>"),
// "HallowClock.exe --cmd <line>" for scripts, and status.json for apps that only read. Only this Windows user can open the pipe,
// never over the network. status.json has counts only - never a timer label, alarm label or reminder text.
//   ping                                -> ok {"app":"Clock","version":"1.2","look":"dark"}
//   status                              -> ok <the same JSON as status.json: counts and states only>
//   open [timers|alarms|stopwatch|reminders|clocks|settings]  -> ok
//   timer <minutes> [label]             -> ok {"id":"t3","seconds":600}       starts a new timer (minutes may be 2.5)
//   remind <minutes> <text>             -> ok {"id":"r2","due":"2026-11-28T21:40:00"}
//   remind <text with a time>           -> ok ... ("remind in 20 min to stretch", "remind at 9pm call mum", "remind tomorrow 8:00 bins")
//   stopwatch start|stop|lap|reset      -> ok {"running":true,"ms":12345,"laps":2}
//   list                                -> ok {"timers":[...],"alarms":[...],"reminders":[...],"stopwatch":{...},"ringing":[...]}
//                                          (labels ARE in list - the pipe is this user's only; Hallow Remote shows them on your phone)
//   pause|resume|cancel|plus <id>       -> ok          a timer by id ("plus" = +1 minute; 1.2: "plus <id> 5" = +5 minutes)
//   quick <minutes>                     -> ok {"id":"t3","extended":true,"seconds":540}   1.2: more time on the ringing / next timer,
//                                          or a new timer when none runs (the tray's "+5 / +10 / +15")
//   rename <id> <name>                  -> ok          1.2: a timer's or alarm's name, or a reminder's words (same id)
//   skip|unskip <alarm id>              -> ok {"next":"..."}   1.2: skip the next ring of a repeating alarm / put it back
//   duplicate <alarm id>                -> ok {"id":"a7"}      1.2: a copy just below it
//   sound <alarm id> <tone|default>     -> ok          1.2: chime|bell|beep|digital|soft|rise|custom|silent|default
//   pomodoro [start|stop|next|status]   -> ok {"on":true,"phase":"focus","round":1,"rounds":4,"id":"t3","state":"running","seconds":1500,...}  1.3
//   dismiss [id] / snooze [id]          -> ok {"dismissed":1}   what's ringing now (all, or one)
// 1.3 the other way: when something rings, Hallow Clock sends Hallow Remote's pipe one line (if Remote runs; the reply is ignored):
//   clock-ring {"kind":"timer|alarm|reminder","title":"Pizza","text":"Time's up","missed":false,"note":null}
//   menu / invoke <id>                  -> Hallow Hub's one tray icon (same format as Mixer / Clips / Net)
//   quit                                -> ok (then exits; timers and alarms are saved and carry on next start)
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace HallowClock
{
    public static class Family
    {
        // test mode: a pipe of its own (so a test copy runs next to the real one and Hub never sees it); 1.3: the other apps' pipes get
        // the ".test" name the family's test copies use (Hallow Remote's HALLOW_REMOTE_TESTDIR), so a test never reaches a real app
        public static string PipeName(string app)
        {
            var n = "HallowFamily." + app + "." + Environment.UserName;
            if (app == "Clock" && Paths.TestMode) n += ".test" + (Paths.TestDir.ToLowerInvariant().GetHashCode() & 0x7FFFFFFF);
            else if (Paths.TestMode) n += ".test";
            return n;
        }

        // only this Windows user (allow), never over the network (deny) - the family pipe and the helper's pipe both use it
        public static PipeSecurity UserOnly()
        {
            var sec = new PipeSecurity();
            sec.SetAccessRuleProtection(true, false);   // no inherited entries: exactly these two
            sec.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User, PipeAccessRights.FullControl, AccessControlType.Allow));
            sec.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            return sec;
        }

        public static volatile bool Stopping;
        public static void Serve(string app, Func<string, string> handler)
        {
            new Thread(() =>
            {
                var name = PipeName(app); int fails = 0;
                while (!Stopping)
                {
                    NamedPipeServerStream pipe = null;
                    try
                    {
                        pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 8, PipeTransmissionMode.Byte, PipeOptions.None, 4096, 4096, UserOnly());
                        pipe.WaitForConnection(); fails = 0;
                        var p = pipe; pipe = null;
                        new Thread(() => Handle(p, handler)) { IsBackground = true, Name = "family pipe" }.Start();
                    }
                    catch
                    {
                        if (pipe != null) try { pipe.Dispose(); } catch { }
                        Thread.Sleep(Math.Min(30000, 500 * ++fails));
                    }
                }
            }) { IsBackground = true, Name = "family server" }.Start();
        }
        static void Handle(NamedPipeServerStream p, Func<string, string> handler)
        {
            try
            {
                var line = ReadLine(p, 2000); string reply;
                if (line == null) reply = "error no command";
                else { try { reply = handler(line.Trim()) ?? "error unknown command"; } catch (Exception e) { reply = "error " + OneLine(e.Message); } }
                var b = new UTF8Encoding(false).GetBytes(OneLine(reply) + "\n");
                p.Write(b, 0, b.Length); p.Flush();
                try { p.WaitForPipeDrain(); } catch { }
            }
            catch { }
            finally { try { p.Dispose(); } catch { } }
        }
        public static string OneLine(string s) { return (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); }

        static string ReadLine(Stream s, int ms)
        {
            string result = null;
            var t = new Thread(() =>
            {
                try
                {
                    var buf = new List<byte>(); var one = new byte[1];
                    while (buf.Count < 65536) { int n = s.Read(one, 0, 1); if (n <= 0 || one[0] == (byte)'\n') break; buf.Add(one[0]); }
                    result = Encoding.UTF8.GetString(buf.ToArray()).TrimEnd('\r');
                }
                catch { }
            }) { IsBackground = true };
            t.Start();
            if (!t.Join(ms)) { try { s.Dispose(); } catch { } return null; }
            return result;
        }

        // a line to another running Hallow app; null = not running (or no answer in time)
        public static string Send(string app, string line, int replyMs)
        {
            try
            {
                using (var c = new NamedPipeClientStream(".", PipeName(app), PipeDirection.InOut))
                {
                    c.Connect(1500);
                    var b = new UTF8Encoding(false).GetBytes(OneLine(line) + "\n"); c.Write(b, 0, b.Length); c.Flush();
                    return ReadLine(c, replyMs);
                }
            }
            catch { return null; }
        }

        // "HallowClock.exe --cmd <line>": prints the reply. 0 = ok, 1 = error, 2 = Hallow Clock isn't running.
        [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);
        [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int n);
        // the console that started us
        public static TextWriter ConsoleOut()
        {
            var h = GetStdHandle(-11);
            if (h == IntPtr.Zero || h == new IntPtr(-1)) AttachConsole(-1);
            try { return new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true }; } catch { return TextWriter.Null; }
        }
        public static int RunCmd(string line)
        {
            var h = GetStdHandle(-11);
            if (h == IntPtr.Zero || h == new IntPtr(-1)) AttachConsole(-1);
            string reply = string.IsNullOrWhiteSpace(line) ? "error no command" : Send("Clock", line.Trim(), 30000);
            int code = reply == null ? 2 : reply == "ok" || reply.StartsWith("ok ") ? 0 : 1;
            try { var o = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true }; o.WriteLine(reply ?? "error Hallow Clock isn't running"); } catch { }
            return code;
        }

        public static string Json(object o) { return new JavaScriptSerializer { MaxJsonLength = 1024 * 1024 }.Serialize(o); }
        public static string Time(DateTime t) { return t.ToString("yyyy-MM-ddTHH:mm:ss", System.Globalization.CultureInfo.InvariantCulture); }
        static readonly object fileLock = new object();
        public static void WriteStatus(string json)
        {
            lock (fileLock)
            {
                try
                {
                    Directory.CreateDirectory(Paths.Dir);
                    var f = Path.Combine(Paths.Dir, "status.json"); var tmp = f + ".tmp";
                    File.WriteAllText(tmp, json, new UTF8Encoding(false));
                    for (int i = 0; ; i++)
                    {
                        try { if (File.Exists(f)) File.Replace(tmp, f, null); else File.Move(tmp, f); break; }
                        catch { if (i >= 5) throw; Thread.Sleep(50); }
                    }
                }
                catch { }
            }
        }
    }
}
