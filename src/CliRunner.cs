using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace SleepTimer
{
    [DataContract]
    internal sealed class CliOutputPayload
    {
        [DataMember(Order = 1)]
        public bool ok { get; set; }

        [DataMember(Order = 2)]
        public string action { get; set; }

        [DataMember(Order = 3)]
        public string state { get; set; }

        [DataMember(Order = 4)]
        public string outcome { get; set; }

        [DataMember(Order = 5)]
        public int exitCode { get; set; }

        [DataMember(Order = 6)]
        public int remainingSeconds { get; set; }

        [DataMember(Order = 7)]
        public string targetLocal { get; set; }

        [DataMember(Order = 8)]
        public string targetUtc { get; set; }

        [DataMember(Order = 9)]
        public bool forceClose { get; set; }

        [DataMember(Order = 10)]
        public bool eventLogAvailable { get; set; }

        [DataMember(Order = 11)]
        public string externalProcess { get; set; }

        [DataMember(Order = 12)]
        public string message { get; set; }
    }

    internal static class CliRunner
    {
        private const int AttachParentProcess = -1;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

        private static readonly IntPtr HwndBroadcast = new IntPtr(0xFFFF);

        private enum CliAction
        {
            None = 0,
            Help = 1,
            Status = 2,
            Schedule = 3,
            Cancel = 4
        }

        public static bool IsCliInvocation(string[] args)
        {
            if (args == null || args.Length == 0) return false;
            for (int i = 0; i < args.Length; i++)
            {
                string a = (args[i] ?? "").Trim();
                if (Eq(a, "--help") || Eq(a, "-h") || Eq(a, "/?") ||
                    Eq(a, "--status") || Eq(a, "--cancel") || Eq(a, "--schedule") ||
                    Eq(a, "--after") || Eq(a, "--minutes") || Eq(a, "--at") ||
                    a.StartsWith("--schedule=", StringComparison.OrdinalIgnoreCase) ||
                    a.StartsWith("--after=", StringComparison.OrdinalIgnoreCase) ||
                    a.StartsWith("--minutes=", StringComparison.OrdinalIgnoreCase) ||
                    a.StartsWith("--at=", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static int Run(string[] args)
        {
            AttachParentConsoleIfNeeded();

            CliAction action = CliAction.None;
            int? delaySeconds = null;
            DateTime? explicitTargetLocal = null;
            bool forceClose = false;
            bool ifIdle = false;
            bool jsonOutput = false;
            LanguagePreference langPref = LanguagePreference.Auto;
            string parseError = null;

            for (int i = 0; i < args.Length; i++)
            {
                string raw = (args[i] ?? "").Trim();
                if (string.IsNullOrEmpty(raw)) continue;

                if (Eq(raw, "--help") || Eq(raw, "-h") || Eq(raw, "/?"))
                {
                    action = CliAction.Help;
                }
                else if (Eq(raw, "--status"))
                {
                    action = CliAction.Status;
                }
                else if (Eq(raw, "--cancel"))
                {
                    action = CliAction.Cancel;
                }
                else if (Eq(raw, "--force") || Eq(raw, "/f"))
                {
                    forceClose = true;
                }
                else if (Eq(raw, "--if-idle"))
                {
                    ifIdle = true;
                }
                else if (Eq(raw, "--json"))
                {
                    jsonOutput = true;
                }
                else if (Eq(raw, "--lang=en"))
                {
                    langPref = LanguagePreference.EnUs;
                }
                else if (Eq(raw, "--lang=zh"))
                {
                    langPref = LanguagePreference.ZhCn;
                }
                else if (Eq(raw, "--schedule") || Eq(raw, "--after"))
                {
                    action = CliAction.Schedule;
                    int val;
                    if (i + 1 < args.Length && int.TryParse(args[i + 1], NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
                    {
                        delaySeconds = val;
                        i++;
                    }
                    else if (!delaySeconds.HasValue)
                    {
                        delaySeconds = 60;
                    }
                }
                else if (raw.StartsWith("--schedule=", StringComparison.OrdinalIgnoreCase) ||
                         raw.StartsWith("--after=", StringComparison.OrdinalIgnoreCase))
                {
                    action = CliAction.Schedule;
                    string numPart = raw.Substring(raw.IndexOf('=') + 1);
                    int val;
                    if (!int.TryParse(numPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out val))
                    {
                        parseError = "Invalid seconds value: " + numPart;
                        break;
                    }
                    delaySeconds = val;
                }
                else if (Eq(raw, "--minutes") || raw.StartsWith("--minutes=", StringComparison.OrdinalIgnoreCase))
                {
                    action = CliAction.Schedule;
                    string numPart = raw.Contains("=")
                        ? raw.Substring(raw.IndexOf('=') + 1)
                        : (i + 1 < args.Length ? args[++i] : "");
                    int mins;
                    if (!int.TryParse(numPart, NumberStyles.Integer, CultureInfo.InvariantCulture, out mins) || mins < 1)
                    {
                        parseError = "Invalid minutes value: " + numPart;
                        break;
                    }
                    delaySeconds = mins * 60;
                }
                else if (Eq(raw, "--at") || raw.StartsWith("--at=", StringComparison.OrdinalIgnoreCase))
                {
                    action = CliAction.Schedule;
                    string timePart = raw.Contains("=")
                        ? raw.Substring(raw.IndexOf('=') + 1)
                        : (i + 1 < args.Length ? args[++i] : "");
                    DateTime parsedAt;
                    if (!DateTime.TryParseExact(timePart, new string[] { "HH:mm", "H:mm", "HH:mm:ss", "H:mm:ss" },
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out parsedAt))
                    {
                        parseError = "Invalid --at time (expected HH:mm): " + timePart;
                        break;
                    }
                    DateTime candidate = DateTime.Today.Add(parsedAt.TimeOfDay);
                    if (candidate <= DateTime.Now.AddSeconds(10)) candidate = candidate.AddDays(1);
                    explicitTargetLocal = candidate;
                }
                else
                {
                    parseError = "Unknown CLI argument: " + raw;
                    break;
                }
            }

            Strings.CurrentPreference = langPref;

            if (!string.IsNullOrEmpty(parseError))
            {
                WriteResult(jsonOutput, new CliOutputPayload
                {
                    ok = false,
                    action = "parse",
                    exitCode = 2,
                    message = parseError
                });
                return 2;
            }

            if (action == CliAction.Help || action == CliAction.None)
            {
                PrintHelp();
                return 0;
            }

            using (ShutdownSyncService service = new ShutdownSyncService())
            {
                if (langPref == LanguagePreference.Auto)
                {
                    Strings.CurrentPreference = (LanguagePreference)service.Settings.LanguageMode;
                }

                SyncSnapshot current = service.SyncFromSystem(false);

                if (action == CliAction.Status)
                {
                    CliOutputPayload payload = BuildPayload(true, "status", "ok", 0, current, FormatStatusSummary(current));
                    WriteResult(jsonOutput, payload);
                    return 0;
                }

                if (action == CliAction.Cancel)
                {
                    CancelResult cancelRes = service.Cancel();
                    if (cancelRes.Outcome == CancelOutcome.Cancelled || cancelRes.Outcome == CancelOutcome.AlreadyIdle)
                    {
                        PostMessage(HwndBroadcast, Program.WmSyncState, IntPtr.Zero, IntPtr.Zero);
                    }

                    bool ok = cancelRes.Outcome == CancelOutcome.Cancelled || cancelRes.Outcome == CancelOutcome.AlreadyIdle;
                    int code = ok ? 0 : (cancelRes.Outcome == CancelOutcome.AccessDenied ? 5 : 1);
                    CliOutputPayload payload = BuildPayload(
                        ok,
                        "cancel",
                        cancelRes.Outcome.ToString(),
                        cancelRes.ExitCode,
                        cancelRes.Snapshot,
                        cancelRes.Message);
                    WriteResult(jsonOutput, payload);
                    return code;
                }

                // CliAction.Schedule
                if (ifIdle && current.Kind != SyncStateKind.Idle)
                {
                    string busyMsg = Strings.IsChinese
                        ? "当前系统已有待执行的关机计划，已按 --if-idle 保护策略跳过覆盖。"
                        : "An active shutdown schedule already exists; skipped overwrite due to --if-idle.";
                    CliOutputPayload busyPayload = BuildPayload(false, "schedule", "AlreadyScheduled", 2, current, busyMsg);
                    WriteResult(jsonOutput, busyPayload);
                    return 2;
                }

                DateTime targetLocal = explicitTargetLocal.HasValue
                    ? explicitTargetLocal.Value
                    : DateTime.Now.AddSeconds(delaySeconds.HasValue ? delaySeconds.Value : 60);

                ScheduleResult schedRes = service.Schedule(targetLocal, forceClose);
                if (schedRes.Success)
                {
                    PostMessage(HwndBroadcast, Program.WmSyncState, IntPtr.Zero, IntPtr.Zero);
                    CliOutputPayload okPayload = BuildPayload(true, "schedule", "Scheduled", 0, schedRes.Snapshot, schedRes.Message);
                    WriteResult(jsonOutput, okPayload);
                    return 0;
                }

                int errExit = schedRes.ExitCode == 5 ? 5 : (schedRes.ExitCode == -2 ? 2 : 1);
                CliOutputPayload errPayload = BuildPayload(false, "schedule", "Failed", schedRes.ExitCode, schedRes.Snapshot, schedRes.Message);
                WriteResult(jsonOutput, errPayload);
                return errExit;
            }
        }

        private static CliOutputPayload BuildPayload(
            bool ok,
            string action,
            string outcome,
            int exitCode,
            SyncSnapshot snap,
            string message)
        {
            int remain = 0;
            string targetLocal = "";
            string targetUtc = "";

            if (snap != null && snap.TargetUtc.HasValue)
            {
                DateTime utc = snap.TargetUtc.Value;
                remain = Math.Max(0, (int)Math.Ceiling((utc - DateTime.UtcNow).TotalSeconds));
                targetUtc = utc.ToString("o", CultureInfo.InvariantCulture);
                targetLocal = utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }

            return new CliOutputPayload
            {
                ok = ok,
                action = action,
                state = snap != null ? snap.Kind.ToString() : "Idle",
                outcome = outcome,
                exitCode = exitCode,
                remainingSeconds = remain,
                targetLocal = targetLocal,
                targetUtc = targetUtc,
                forceClose = snap != null && snap.ForceClose,
                eventLogAvailable = snap != null && snap.EventLogAvailable,
                externalProcess = snap != null ? (snap.ExternalProcess ?? "") : "",
                message = message ?? ""
            };
        }

        private static string FormatStatusSummary(SyncSnapshot snap)
        {
            if (snap == null || snap.Kind == SyncStateKind.Idle)
            {
                return Strings.MainIdleSubtitle;
            }
            if (snap.Kind == SyncStateKind.ExternalScheduled)
            {
                return Strings.BadgeExternal + ": " + (snap.ExternalProcess ?? Strings.ExternalFallbackProc);
            }
            if (snap.TargetUtc.HasValue)
            {
                return string.Format(
                    CultureInfo.InvariantCulture,
                    Strings.FmtShutdownAt,
                    Strings.FormatFriendlyTarget(snap.TargetUtc.Value.ToLocalTime()));
            }
            return Strings.BadgeScheduled;
        }

        private static void WriteResult(bool jsonOutput, CliOutputPayload payload)
        {
            if (jsonOutput)
            {
                using (MemoryStream ms = new MemoryStream())
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(CliOutputPayload));
                    ser.WriteObject(ms, payload);
                    string rawJson = Encoding.UTF8.GetString(ms.ToArray());
                    Console.WriteLine(EscapeNonAsciiForJson(rawJson));
                }
            }
            else
            {
                Console.WriteLine(payload.message);
            }
        }

        private static string EscapeNonAsciiForJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            StringBuilder sb = new StringBuilder(json.Length + 16);
            for (int i = 0; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch > 0x7F)
                {
                    sb.Append("\\u");
                    sb.Append(((int)ch).ToString("x4", CultureInfo.InvariantCulture));
                }
                else
                {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        private static void PrintHelp()
        {
            Console.WriteLine("WinSleepTimer CLI (headless automation interface)");
            Console.WriteLine("Usage:");
            Console.WriteLine("  SleepTimer.exe --status [--json]");
            Console.WriteLine("  SleepTimer.exe --schedule [seconds] [--force] [--if-idle] [--json]");
            Console.WriteLine("  SleepTimer.exe --minutes <min> [--force] [--if-idle] [--json]");
            Console.WriteLine("  SleepTimer.exe --at <HH:mm> [--force] [--if-idle] [--json]");
            Console.WriteLine("  SleepTimer.exe --cancel [--json]");
            Console.WriteLine("GUI options:");
            Console.WriteLine("  SleepTimer.exe [--minimized] [--lang=zh|en]");
        }

        private static void AttachParentConsoleIfNeeded()
        {
            try
            {
                if (!Console.IsOutputRedirected)
                {
                    AttachConsole(AttachParentProcess);
                }
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch
            {
                // 无父控制台或输出句柄受限时安全忽略
            }
        }

        private static bool Eq(string a, string b)
        {
            return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
        }
    }
}
