using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SleepTimer
{
    internal enum SyncStateKind
    {
        Idle = 0,
        Scheduled = 1,
        ExternalScheduled = 2
    }

    internal enum CancelOutcome
    {
        Cancelled = 0,
        AlreadyIdle = 1,
        AccessDenied = 2,
        Failed = 3
    }

    internal sealed class ScheduleResult
    {
        public bool Success { get; set; }
        public int ExitCode { get; set; }
        public string Message { get; set; }
        public SyncSnapshot Snapshot { get; set; }
    }

    internal sealed class CancelResult
    {
        public CancelOutcome Outcome { get; set; }
        public int ExitCode { get; set; }
        public string Message { get; set; }
        public SyncSnapshot Snapshot { get; set; }
    }

    internal sealed class SyncSnapshot
    {
        public SyncStateKind Kind { get; set; }
        public DateTime? TargetUtc { get; set; }
        public DateTime? ScheduledUtc { get; set; }
        public int TotalSeconds { get; set; }
        public bool ForceClose { get; set; }
        public bool EventLogAvailable { get; set; }
        public DateTime LastSyncUtc { get; set; }
        public string ExternalProcess { get; set; }
        public string ExternalShutdownType { get; set; }
        public DateTime? ExternalCreatedUtc { get; set; }
        public long? EventRecordId { get; set; }
    }

    internal sealed class SyncChangedEventArgs : EventArgs
    {
        public SyncSnapshot Snapshot { get; private set; }
        public string Notice { get; private set; }
        public bool IsWarningNotice { get; private set; }

        public SyncChangedEventArgs(SyncSnapshot snapshot, string notice, bool isWarningNotice)
        {
            Snapshot = snapshot;
            Notice = notice;
            IsWarningNotice = isWarningNotice;
        }
    }

    [DataContract]
    internal sealed class PersistedState
    {
        [DataMember(Order = 1)]
        public int ModeIndex { get; set; }

        [DataMember(Order = 2)]
        public int LastMinutes { get; set; }

        [DataMember(Order = 3)]
        public int LastTargetHour { get; set; }

        [DataMember(Order = 4)]
        public int LastTargetMinute { get; set; }

        [DataMember(Order = 5)]
        public bool ForceClose { get; set; }

        [DataMember(Order = 6)]
        public int ThemeMode { get; set; }

        [DataMember(Order = 7)]
        public bool MinimizeToTrayOnClose { get; set; }

        [DataMember(Order = 8)]
        public long ActiveTargetUtcTicks { get; set; }

        [DataMember(Order = 9)]
        public long ActiveScheduledUtcTicks { get; set; }

        [DataMember(Order = 10)]
        public int ActiveTotalSeconds { get; set; }

        [DataMember(Order = 11)]
        public bool ActiveForceClose { get; set; }

        [DataMember(Order = 12)]
        public long ActiveEventRecordId { get; set; }

        [DataMember(Order = 13)]
        public long DismissedEventRecordId { get; set; }

        [DataMember(Order = 14)]
        public int LanguageMode { get; set; }

        public static PersistedState CreateDefault()
        {
            return new PersistedState
            {
                ModeIndex = 0,
                LastMinutes = 60,
                LastTargetHour = 23,
                LastTargetMinute = 30,
                ForceClose = false,
                ThemeMode = (int)ThemePreference.Auto,
                MinimizeToTrayOnClose = true,
                LanguageMode = (int)LanguagePreference.Auto
            };
        }

        public void Normalize()
        {
            if (ModeIndex != 0 && ModeIndex != 1) ModeIndex = 0;
            if (LastMinutes < 1) LastMinutes = 60;
            if (LastMinutes > 43200) LastMinutes = 43200;
            if (LastTargetHour < 0 || LastTargetHour > 23) LastTargetHour = 23;
            if (LastTargetMinute < 0 || LastTargetMinute > 59) LastTargetMinute = 30;
            if (ThemeMode < 0 || ThemeMode > 2) ThemeMode = (int)ThemePreference.Auto;
            if (LanguageMode < 0 || LanguageMode > 2) LanguageMode = (int)LanguagePreference.Auto;
            if (ActiveTotalSeconds < 0) ActiveTotalSeconds = 0;
        }
    }

    internal sealed class ShutdownSyncService : IDisposable
    {
        private const string SystemEventQueryXPath =
            "*[System[(Provider[@Name='User32'] and (EventID=1074 or EventID=1075)) or (Provider[@Name='Microsoft-Windows-Kernel-General'] and EventID=12)]]";

        private const string WatcherEventQueryXPath =
            "*[System[Provider[@Name='User32'] and (EventID=1074 or EventID=1075)]]";

        private const string CommentPrefixZh = "SleepTimer 定时关机：预计于 ";
        private const string CommentSuffixZh = " 关机";
        private const string CommentPrefixEn = "SleepTimer: Scheduled shutdown at ";

        // 兼容历史中文与双语格式备注，切换语言后依然可从系统事件日志无损还原计划
        private static readonly Regex CommentTargetRegex = new Regex(
            @"SleepTimer(?:\s*定时关机[：:]\s*预计于|\s*:\s*Scheduled shutdown at)\s*(\d{4}-\d{2}-\d{2}\s+\d{2}:\d{2}:\d{2})(?:\s*关机)?(\s*(?:（强制）|\(Force\)))?",
            RegexOptions.Compiled);

        private readonly object syncLock = new object();
        private readonly string stateFilePath;
        private readonly string shutdownExePath;

        private PersistedState persisted;
        private SyncSnapshot currentSnapshot;
        private EventLogWatcher eventWatcher;
        private Timer debounceTimer;
        private DateTime internalOpGuardUntilUtc;
        private bool disposed;

        public event EventHandler<SyncChangedEventArgs> SyncChanged;

        [DllImport("kernel32.dll")]
        private static extern ulong GetTickCount64();

        public ShutdownSyncService()
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SleepTimer");
            stateFilePath = Path.Combine(appDataDir, "state.json");
            shutdownExePath = Path.Combine(Environment.SystemDirectory, "shutdown.exe");

            persisted = LoadState();
            currentSnapshot = new SyncSnapshot
            {
                Kind = SyncStateKind.Idle,
                EventLogAvailable = true,
                LastSyncUtc = DateTime.UtcNow
            };
        }

        public PersistedState Settings
        {
            get
            {
                lock (syncLock)
                {
                    return persisted;
                }
            }
        }

        public SyncSnapshot Current
        {
            get
            {
                lock (syncLock)
                {
                    return CloneSnapshot(currentSnapshot);
                }
            }
        }

        public void Start()
        {
            SyncFromSystem(false);
            StartEventWatcher();
        }

        public SyncSnapshot ReloadActiveFromDiskAndSync()
        {
            lock (syncLock)
            {
                PersistedState disk = LoadState();
                persisted.ActiveTargetUtcTicks = disk.ActiveTargetUtcTicks;
                persisted.ActiveScheduledUtcTicks = disk.ActiveScheduledUtcTicks;
                persisted.ActiveTotalSeconds = disk.ActiveTotalSeconds;
                persisted.ActiveForceClose = disk.ActiveForceClose;
                persisted.ActiveEventRecordId = disk.ActiveEventRecordId;
                persisted.DismissedEventRecordId = disk.DismissedEventRecordId;
            }
            return SyncFromSystem(true);
        }

        public void SavePreferences(int modeIndex, int minutes, int targetHour, int targetMinute,
            bool forceClose, ThemePreference themeMode, bool minimizeToTray, LanguagePreference languageMode)
        {
            lock (syncLock)
            {
                persisted.ModeIndex = modeIndex;
                persisted.LastMinutes = minutes;
                persisted.LastTargetHour = targetHour;
                persisted.LastTargetMinute = targetMinute;
                persisted.ForceClose = forceClose;
                persisted.ThemeMode = (int)themeMode;
                persisted.MinimizeToTrayOnClose = minimizeToTray;
                persisted.LanguageMode = (int)languageMode;
                persisted.Normalize();
                SaveStateUnsafe();
            }
        }

        public ScheduleResult Schedule(DateTime targetLocal, bool forceClose)
        {
            DateTime nowLocal = DateTime.Now;
            int seconds = (int)Math.Ceiling((targetLocal - nowLocal).TotalSeconds);
            if (seconds < 10)
            {
                return new ScheduleResult
                {
                    Success = false,
                    ExitCode = -2,
                    Message = Strings.ErrTooClose,
                    Snapshot = Current
                };
            }

            if (seconds > 43200 * 60)
            {
                seconds = 43200 * 60;
                targetLocal = nowLocal.AddSeconds(seconds);
            }

            DateTime normalizedTargetLocal = new DateTime(
                targetLocal.Year, targetLocal.Month, targetLocal.Day,
                targetLocal.Hour, targetLocal.Minute, targetLocal.Second, DateTimeKind.Local);

            string isoStamp = normalizedTargetLocal.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string comment = Strings.IsChinese
                ? (CommentPrefixZh + isoStamp + CommentSuffixZh + (forceClose ? "（强制）" : ""))
                : (CommentPrefixEn + isoStamp + (forceClose ? " (Force)" : ""));

            string scheduleArgs = string.Format(
                CultureInfo.InvariantCulture,
                "/s /t {0}{1} /c \"{2}\"",
                seconds,
                forceClose ? " /f" : "",
                comment);

            lock (syncLock)
            {
                // 保护窗口内忽略本进程先 /a 再 /s 触发的瞬态事件，防止界面闪烁误报外部变更
                internalOpGuardUntilUtc = DateTime.UtcNow.AddSeconds(2.0);
            }

            // 先清理已有计划避免 1190 冲突（1116 表示原本无计划，属正常）
            ExecOutput preAbort = RunShutdownExe("/a");
            if (preAbort.ExitCode == 5)
            {
                return new ScheduleResult
                {
                    Success = false,
                    ExitCode = 5,
                    Message = Strings.ErrAccessDeniedSchedule,
                    Snapshot = Current
                };
            }

            ExecOutput res = RunShutdownExe(scheduleArgs);
            if (res.ExitCode == 1190)
            {
                // 极端并发下再次中止并重试一次
                RunShutdownExe("/a");
                res = RunShutdownExe(scheduleArgs);
            }

            if (res.ExitCode != 0)
            {
                string detail = res.ExitCode == 5
                    ? Strings.ErrAccessDeniedSchedule
                    : string.Format(CultureInfo.InvariantCulture, Strings.FmtErrScheduleFailed, res.ExitCode);
                return new ScheduleResult
                {
                    Success = false,
                    ExitCode = res.ExitCode,
                    Message = detail,
                    Snapshot = Current
                };
            }

            DateTime scheduledUtc = DateTime.UtcNow;
            DateTime targetUtc = normalizedTargetLocal.ToUniversalTime();
            SyncSnapshot snap;

            lock (syncLock)
            {
                internalOpGuardUntilUtc = DateTime.UtcNow.AddMilliseconds(900);

                // 尽量捕获本次新建 1074 的 RecordId 以便精确绑定
                long recordId = TryReadLatest1074RecordIdAfter(scheduledUtc.AddSeconds(-3));

                persisted.ActiveTargetUtcTicks = targetUtc.Ticks;
                persisted.ActiveScheduledUtcTicks = scheduledUtc.Ticks;
                persisted.ActiveTotalSeconds = seconds;
                persisted.ActiveForceClose = forceClose;
                persisted.ActiveEventRecordId = recordId;
                persisted.ForceClose = forceClose;
                SaveStateUnsafe();

                currentSnapshot = new SyncSnapshot
                {
                    Kind = SyncStateKind.Scheduled,
                    TargetUtc = targetUtc,
                    ScheduledUtc = scheduledUtc,
                    TotalSeconds = seconds,
                    ForceClose = forceClose,
                    EventLogAvailable = currentSnapshot.EventLogAvailable,
                    LastSyncUtc = DateTime.UtcNow,
                    EventRecordId = recordId > 0 ? (long?)recordId : null
                };
                snap = CloneSnapshot(currentSnapshot);
            }

            return new ScheduleResult
            {
                Success = true,
                ExitCode = 0,
                Message = string.Format(
                    CultureInfo.InvariantCulture,
                    Strings.FmtMsgScheduled,
                    Strings.FormatFriendlyTarget(normalizedTargetLocal)),
                Snapshot = snap
            };
        }

        public CancelResult Cancel()
        {
            lock (syncLock)
            {
                internalOpGuardUntilUtc = DateTime.UtcNow.AddSeconds(1.8);
            }

            // 修复原版致命 Bug：/a 仅执行一次，不再在退出码 0 后重复调用导致误报 1116
            ExecOutput res = RunShutdownExe("/a");

            if (res.ExitCode == 5)
            {
                return new CancelResult
                {
                    Outcome = CancelOutcome.AccessDenied,
                    ExitCode = 5,
                    Message = Strings.ErrAccessDeniedCancel,
                    Snapshot = Current
                };
            }

            if (res.ExitCode != 0 && res.ExitCode != 1116)
            {
                return new CancelResult
                {
                    Outcome = CancelOutcome.Failed,
                    ExitCode = res.ExitCode,
                    Message = string.Format(CultureInfo.InvariantCulture, Strings.FmtErrCancelFailed, res.ExitCode),
                    Snapshot = Current
                };
            }

            SyncSnapshot snap;
            lock (syncLock)
            {
                internalOpGuardUntilUtc = DateTime.UtcNow.AddMilliseconds(900);

                // 当系统返回 1116（无进行中关机）时，标记已知旧 1074 记录为已确认失效，防止再次被识别为外部计划
                if (res.ExitCode == 1116 && currentSnapshot.EventRecordId.HasValue &&
                    currentSnapshot.EventRecordId.Value > persisted.DismissedEventRecordId)
                {
                    persisted.DismissedEventRecordId = currentSnapshot.EventRecordId.Value;
                }

                ClearActiveUnsafe();
                SaveStateUnsafe();

                currentSnapshot = new SyncSnapshot
                {
                    Kind = SyncStateKind.Idle,
                    EventLogAvailable = currentSnapshot.EventLogAvailable,
                    LastSyncUtc = DateTime.UtcNow
                };
                snap = CloneSnapshot(currentSnapshot);
            }

            if (res.ExitCode == 0)
            {
                return new CancelResult
                {
                    Outcome = CancelOutcome.Cancelled,
                    ExitCode = 0,
                    Message = Strings.MsgCancelled,
                    Snapshot = snap
                };
            }

            return new CancelResult
            {
                Outcome = CancelOutcome.AlreadyIdle,
                ExitCode = 1116,
                Message = Strings.MsgAlreadyIdle,
                Snapshot = snap
            };
        }

        public SyncSnapshot SyncFromSystem(bool fromExternalEvent)
        {
            bool eventLogOk;
            SystemEventInfo latest = QueryLatestSystemEvent(out eventLogOk);
            DateTime bootUtc = DateTime.UtcNow - TimeSpan.FromMilliseconds(GetTickCount64());
            DateTime nowUtc = DateTime.UtcNow;

            SyncSnapshot next;
            string notice = null;
            bool isWarning = false;
            bool changed = false;

            lock (syncLock)
            {
                SyncSnapshot prev = currentSnapshot;
                bool inInternalGuard = nowUtc < internalOpGuardUntilUtc;

                if (!eventLogOk)
                {
                    // 事件日志不可读取时优雅降级为本地持久化倒计时
                    next = BuildLocalFallbackSnapshot(nowUtc, false);
                }
                else
                {
                    DateTime activeScheduledUtc = persisted.ActiveScheduledUtcTicks > 0
                        ? new DateTime(persisted.ActiveScheduledUtcTicks, DateTimeKind.Utc)
                        : DateTime.MinValue;
                    DateTime activeTargetUtc = persisted.ActiveTargetUtcTicks > 0
                        ? new DateTime(persisted.ActiveTargetUtcTicks, DateTimeKind.Utc)
                        : DateTime.MinValue;
                    bool hasValidLocalPlan = activeTargetUtc > nowUtc.AddSeconds(-4) &&
                        activeScheduledUtc >= bootUtc.AddSeconds(-10);

                    if (latest == null || latest.TimeUtc < bootUtc.AddSeconds(-10) || latest.EventId == 12)
                    {
                        // 本次开机前或刚开机事件：若本地存在开机后新写入且未过期的计划（EventLog 1074 可能尚未落盘），予以保留
                        bool bootAfterPlan = latest != null && latest.EventId == 12 && latest.TimeUtc > activeScheduledUtc.AddSeconds(1);
                        if (hasValidLocalPlan && !bootAfterPlan)
                        {
                            next = BuildLocalFallbackSnapshot(nowUtc, true);
                        }
                        else
                        {
                            ClearActiveUnsafe();
                            SaveStateUnsafe();
                            next = new SyncSnapshot
                            {
                                Kind = SyncStateKind.Idle,
                                EventLogAvailable = true,
                                LastSyncUtc = nowUtc
                            };
                        }
                    }
                    else if (latest.EventId == 1075)
                    {
                        // 只有严格晚于本次计划的 1075 才能中止本次计划：
                        // 发生在 Schedule 完成前的旧 1075（包括重新定时前的旧取消记录）在 1074 尚未落盘时绝不可覆盖新计划
                        bool cancelIsOlderThanPlan = hasValidLocalPlan &&
                            (persisted.ActiveEventRecordId > 0
                                ? latest.RecordId < persisted.ActiveEventRecordId
                                : latest.TimeUtc <= activeScheduledUtc);

                        bool cancelDuringSelfReschedule = inInternalGuard &&
                            hasValidLocalPlan &&
                            latest.TimeUtc <= activeScheduledUtc.AddSeconds(0.5);

                        if (cancelIsOlderThanPlan || cancelDuringSelfReschedule)
                        {
                            next = BuildLocalFallbackSnapshot(nowUtc, true);
                        }
                        else
                        {
                            bool wasActive = prev.Kind == SyncStateKind.Scheduled || prev.Kind == SyncStateKind.ExternalScheduled;
                            ClearActiveUnsafe();
                            SaveStateUnsafe();
                            next = new SyncSnapshot
                            {
                                Kind = SyncStateKind.Idle,
                                EventLogAvailable = true,
                                LastSyncUtc = nowUtc,
                                EventRecordId = latest.RecordId
                            };

                            if (fromExternalEvent && wasActive && !inInternalGuard)
                            {
                                notice = Strings.NoticeExternalCancelled;
                            }
                        }
                    }
                    else
                    {
                        // EventId == 1074：系统曾发起关机或重启
                        next = ReconcileEvent1074Unsafe(latest, prev, nowUtc, fromExternalEvent && !inInternalGuard,
                            out notice, out isWarning);
                    }
                }

                changed = !AreSnapshotsEquivalent(prev, next);
                currentSnapshot = next;
                next = CloneSnapshot(currentSnapshot);
            }

            if (changed || !string.IsNullOrEmpty(notice))
            {
                RaiseSyncChanged(next, notice, isWarning);
            }

            return next;
        }

        public void HandleCountdownElapsed()
        {
            SyncSnapshot snap;
            bool becameIdle = false;

            lock (syncLock)
            {
                if (currentSnapshot.Kind == SyncStateKind.Scheduled &&
                    currentSnapshot.TargetUtc.HasValue &&
                    DateTime.UtcNow > currentSnapshot.TargetUtc.Value.AddSeconds(5))
                {
                    if (currentSnapshot.EventRecordId.HasValue &&
                        currentSnapshot.EventRecordId.Value > persisted.DismissedEventRecordId)
                    {
                        persisted.DismissedEventRecordId = currentSnapshot.EventRecordId.Value;
                    }
                    ClearActiveUnsafe();
                    SaveStateUnsafe();
                    currentSnapshot = new SyncSnapshot
                    {
                        Kind = SyncStateKind.Idle,
                        EventLogAvailable = currentSnapshot.EventLogAvailable,
                        LastSyncUtc = DateTime.UtcNow
                    };
                    becameIdle = true;
                }
                snap = CloneSnapshot(currentSnapshot);
            }

            if (becameIdle)
            {
                RaiseSyncChanged(snap, Strings.NoticeElapsedReset, false);
            }
        }

        private SyncSnapshot ReconcileEvent1074Unsafe(
            SystemEventInfo ev,
            SyncSnapshot prev,
            DateTime nowUtc,
            bool notifyExternal,
            out string notice,
            out bool isWarning)
        {
            notice = null;
            isWarning = false;

            if (ev.RecordId <= persisted.DismissedEventRecordId)
            {
                return new SyncSnapshot
                {
                    Kind = SyncStateKind.Idle,
                    EventLogAvailable = true,
                    LastSyncUtc = nowUtc,
                    EventRecordId = ev.RecordId
                };
            }

            // 1) 检查是否与本地 state.json 保存的活动计划匹配
            if (persisted.ActiveTargetUtcTicks > 0 && persisted.ActiveScheduledUtcTicks > 0)
            {
                DateTime savedTargetUtc = new DateTime(persisted.ActiveTargetUtcTicks, DateTimeKind.Utc);
                DateTime savedSchedUtc = new DateTime(persisted.ActiveScheduledUtcTicks, DateTimeKind.Utc);
                bool recordMatched = persisted.ActiveEventRecordId > 0 && persisted.ActiveEventRecordId == ev.RecordId;
                bool timeMatched = Math.Abs((ev.TimeUtc - savedSchedUtc).TotalSeconds) <= 12.0;

                if (recordMatched || timeMatched)
                {
                    if (savedTargetUtc > nowUtc.AddSeconds(-4))
                    {
                        if (persisted.ActiveEventRecordId != ev.RecordId)
                        {
                            persisted.ActiveEventRecordId = ev.RecordId;
                            SaveStateUnsafe();
                        }

                        return new SyncSnapshot
                        {
                            Kind = SyncStateKind.Scheduled,
                            TargetUtc = savedTargetUtc,
                            ScheduledUtc = savedSchedUtc,
                            TotalSeconds = Math.Max(1, persisted.ActiveTotalSeconds),
                            ForceClose = persisted.ActiveForceClose,
                            EventLogAvailable = true,
                            LastSyncUtc = nowUtc,
                            EventRecordId = ev.RecordId
                        };
                    }
                    else
                    {
                        // 目标时刻已过期，归位为空闲并标记该记录已过期
                        persisted.DismissedEventRecordId = ev.RecordId;
                        ClearActiveUnsafe();
                        SaveStateUnsafe();
                        return new SyncSnapshot
                        {
                            Kind = SyncStateKind.Idle,
                            EventLogAvailable = true,
                            LastSyncUtc = nowUtc,
                            EventRecordId = ev.RecordId
                        };
                    }
                }
            }

            // 2) 若 state.json 丢失或由其他实例写入，尝试从 SleepTimer 备注中直接还原精准目标时刻
            DateTime parsedTargetLocal;
            bool parsedForceClose;
            if (TryParseSleepTimerComment(ev.Comment, out parsedTargetLocal, out parsedForceClose))
            {
                DateTime parsedTargetUtc = parsedTargetLocal.ToUniversalTime();
                if (parsedTargetUtc > nowUtc.AddSeconds(-4))
                {
                    int totalSec = Math.Max(10, (int)Math.Round((parsedTargetUtc - ev.TimeUtc).TotalSeconds));
                    persisted.ActiveTargetUtcTicks = parsedTargetUtc.Ticks;
                    persisted.ActiveScheduledUtcTicks = ev.TimeUtc.Ticks;
                    persisted.ActiveTotalSeconds = totalSec;
                    persisted.ActiveForceClose = parsedForceClose;
                    persisted.ActiveEventRecordId = ev.RecordId;
                    SaveStateUnsafe();

                    if (notifyExternal && prev.EventRecordId != ev.RecordId)
                    {
                        notice = Strings.NoticeRecoveredFromEvent;
                    }

                    return new SyncSnapshot
                    {
                        Kind = SyncStateKind.Scheduled,
                        TargetUtc = parsedTargetUtc,
                        ScheduledUtc = ev.TimeUtc,
                        TotalSeconds = totalSec,
                        ForceClose = parsedForceClose,
                        EventLogAvailable = true,
                        LastSyncUtc = nowUtc,
                        EventRecordId = ev.RecordId
                    };
                }
                else
                {
                    persisted.DismissedEventRecordId = ev.RecordId;
                    ClearActiveUnsafe();
                    SaveStateUnsafe();
                    return new SyncSnapshot
                    {
                        Kind = SyncStateKind.Idle,
                        EventLogAvailable = true,
                        LastSyncUtc = nowUtc,
                        EventRecordId = ev.RecordId
                    };
                }
            }

            // 3) 外部程序/命令行发起的系统关机或重启计划
            ClearActiveUnsafe();
            SaveStateUnsafe();

            if (notifyExternal && (prev.Kind != SyncStateKind.ExternalScheduled || prev.EventRecordId != ev.RecordId))
            {
                notice = Strings.NoticeExternalScheduled;
                isWarning = true;
            }

            return new SyncSnapshot
            {
                Kind = SyncStateKind.ExternalScheduled,
                EventLogAvailable = true,
                LastSyncUtc = nowUtc,
                ExternalProcess = SimplifyProcessName(ev.ProcessName),
                ExternalShutdownType = string.IsNullOrEmpty(ev.ShutdownType) ? "关机" : ev.ShutdownType,
                ExternalCreatedUtc = ev.TimeUtc,
                EventRecordId = ev.RecordId
            };
        }

        private SyncSnapshot BuildLocalFallbackSnapshot(DateTime nowUtc, bool eventLogAvailable)
        {
            if (persisted.ActiveTargetUtcTicks > 0)
            {
                DateTime targetUtc = new DateTime(persisted.ActiveTargetUtcTicks, DateTimeKind.Utc);
                if (targetUtc > nowUtc)
                {
                    DateTime schedUtc = persisted.ActiveScheduledUtcTicks > 0
                        ? new DateTime(persisted.ActiveScheduledUtcTicks, DateTimeKind.Utc)
                        : nowUtc;
                    return new SyncSnapshot
                    {
                        Kind = SyncStateKind.Scheduled,
                        TargetUtc = targetUtc,
                        ScheduledUtc = schedUtc,
                        TotalSeconds = Math.Max(1, persisted.ActiveTotalSeconds),
                        ForceClose = persisted.ActiveForceClose,
                        EventLogAvailable = eventLogAvailable,
                        LastSyncUtc = nowUtc
                    };
                }
                ClearActiveUnsafe();
                SaveStateUnsafe();
            }

            return new SyncSnapshot
            {
                Kind = SyncStateKind.Idle,
                EventLogAvailable = eventLogAvailable,
                LastSyncUtc = nowUtc
            };
        }

        private void StartEventWatcher()
        {
            try
            {
                debounceTimer = new Timer(OnWatcherDebounceTick, null, Timeout.Infinite, Timeout.Infinite);
                EventLogQuery query = new EventLogQuery("System", PathType.LogName, WatcherEventQueryXPath);
                eventWatcher = new EventLogWatcher(query);
                eventWatcher.EventRecordWritten += OnEventRecordWritten;
                eventWatcher.Enabled = true;
            }
            catch
            {
                // 事件日志服务不可用时不影响核心定时功能，仅关闭实时推送
                lock (syncLock)
                {
                    currentSnapshot.EventLogAvailable = false;
                }
            }
        }

        private void OnEventRecordWritten(object sender, EventRecordWrittenEventArgs e)
        {
            if (disposed || e == null || e.EventException != null) return;
            try
            {
                if (debounceTimer != null)
                {
                    // 350ms 防抖合并同一波 /a + /s 事件
                    debounceTimer.Change(350, Timeout.Infinite);
                }
            }
            catch
            {
                // 退出销毁竞态时忽略
            }
        }

        private void OnWatcherDebounceTick(object state)
        {
            if (disposed) return;
            try
            {
                SyncFromSystem(true);
            }
            catch
            {
                // 后台同步异常不崩溃主进程
            }
        }

        private long TryReadLatest1074RecordIdAfter(DateTime thresholdUtc)
        {
            bool ok;
            SystemEventInfo ev = QueryLatestSystemEvent(out ok);
            if (ok && ev != null && ev.EventId == 1074 && ev.TimeUtc >= thresholdUtc)
            {
                return ev.RecordId;
            }
            return 0;
        }

        private static SystemEventInfo QueryLatestSystemEvent(out bool available)
        {
            available = true;
            try
            {
                EventLogQuery query = new EventLogQuery("System", PathType.LogName, SystemEventQueryXPath);
                query.ReverseDirection = true;
                using (EventLogReader reader = new EventLogReader(query))
                {
                    using (EventRecord rec = reader.ReadEvent())
                    {
                        if (rec == null) return null;

                        SystemEventInfo info = new SystemEventInfo();
                        info.EventId = rec.Id;
                        info.RecordId = rec.RecordId.HasValue ? rec.RecordId.Value : 0;
                        info.TimeUtc = rec.TimeCreated.HasValue
                            ? rec.TimeCreated.Value.ToUniversalTime()
                            : DateTime.UtcNow;

                        if (rec.Id == 1074 && rec.Properties != null)
                        {
                            IList<EventProperty> props = rec.Properties;
                            if (props.Count > 0 && props[0].Value != null) info.ProcessName = props[0].Value.ToString();
                            if (props.Count > 4 && props[4].Value != null) info.ShutdownType = props[4].Value.ToString();
                            if (props.Count > 5 && props[5].Value != null) info.Comment = props[5].Value.ToString();
                        }

                        return info;
                    }
                }
            }
            catch
            {
                available = false;
                return null;
            }
        }

        private static bool TryParseSleepTimerComment(string comment, out DateTime targetLocal, out bool forceClose)
        {
            targetLocal = DateTime.MinValue;
            forceClose = false;
            if (string.IsNullOrEmpty(comment)) return false;

            Match m = CommentTargetRegex.Match(comment);
            if (!m.Success) return false;

            DateTime parsed;
            if (DateTime.TryParseExact(
                m.Groups[1].Value,
                "yyyy-MM-dd HH:mm:ss",
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeLocal,
                out parsed))
            {
                targetLocal = DateTime.SpecifyKind(parsed, DateTimeKind.Local);
                forceClose = m.Groups[2].Success;
                return true;
            }
            return false;
        }

        private static string SimplifyProcessName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return Strings.ExternalFallbackProc;
            int paren = raw.IndexOf(" (");
            string clean = paren > 0 ? raw.Substring(0, paren).Trim() : raw.Trim();
            try
            {
                string fileName = Path.GetFileName(clean);
                if (!string.IsNullOrEmpty(fileName)) return fileName;
            }
            catch
            {
                // 路径含特殊字符时保留原文
            }
            return clean;
        }

        private ExecOutput RunShutdownExe(string args)
        {
            ExecOutput result = new ExecOutput();
            result.ExitCode = -1;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = File.Exists(shutdownExePath) ? shutdownExePath : "shutdown.exe";
                psi.Arguments = args;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;

                using (Process proc = Process.Start(psi))
                {
                    Task<string> outTask = proc.StandardOutput.ReadToEndAsync();
                    Task<string> errTask = proc.StandardError.ReadToEndAsync();

                    if (!proc.WaitForExit(6000))
                    {
                        try { proc.Kill(); } catch { }
                        result.ExitCode = -1;
                        return result;
                    }

                    Task.WaitAll(new Task[] { outTask, errTask }, 1000);
                    result.ExitCode = proc.ExitCode;
                    result.StdOut = outTask.IsCompleted ? outTask.Result : "";
                    result.StdErr = errTask.IsCompleted ? errTask.Result : "";
                    return result;
                }
            }
            catch
            {
                result.ExitCode = -1;
                return result;
            }
        }

        private PersistedState LoadState()
        {
            try
            {
                if (!File.Exists(stateFilePath)) return PersistedState.CreateDefault();
                byte[] bytes = File.ReadAllBytes(stateFilePath);
                int offset = 0;
                // 兼容外部编辑器保存时可能附带的 UTF-8 BOM
                if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                {
                    offset = 3;
                }
                using (MemoryStream ms = new MemoryStream(bytes, offset, bytes.Length - offset))
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(PersistedState));
                    PersistedState loaded = ser.ReadObject(ms) as PersistedState;
                    if (loaded != null)
                    {
                        loaded.Normalize();
                        return loaded;
                    }
                }
            }
            catch
            {
                // 配置文件损坏时回退默认值，不阻塞启动
            }
            return PersistedState.CreateDefault();
        }

        private void SaveStateUnsafe()
        {
            try
            {
                string dir = Path.GetDirectoryName(stateFilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                using (MemoryStream ms = new MemoryStream())
                {
                    DataContractJsonSerializer ser = new DataContractJsonSerializer(typeof(PersistedState));
                    ser.WriteObject(ms, persisted);
                    string tmpPath = stateFilePath + ".tmp";
                    File.WriteAllBytes(tmpPath, ms.ToArray());
                    if (File.Exists(stateFilePath))
                    {
                        File.Replace(tmpPath, stateFilePath, null);
                    }
                    else
                    {
                        File.Move(tmpPath, stateFilePath);
                    }
                }
            }
            catch
            {
                // 持久化失败不影响关机命令执行
            }
        }

        private void ClearActiveUnsafe()
        {
            persisted.ActiveTargetUtcTicks = 0;
            persisted.ActiveScheduledUtcTicks = 0;
            persisted.ActiveTotalSeconds = 0;
            persisted.ActiveForceClose = false;
            persisted.ActiveEventRecordId = 0;
        }

        private void RaiseSyncChanged(SyncSnapshot snap, string notice, bool isWarning)
        {
            EventHandler<SyncChangedEventArgs> handler = SyncChanged;
            if (handler != null)
            {
                handler(this, new SyncChangedEventArgs(snap, notice, isWarning));
            }
        }

        private static bool AreSnapshotsEquivalent(SyncSnapshot a, SyncSnapshot b)
        {
            if (a == null || b == null) return false;
            return a.Kind == b.Kind &&
                a.TargetUtc == b.TargetUtc &&
                a.ForceClose == b.ForceClose &&
                a.EventRecordId == b.EventRecordId &&
                a.EventLogAvailable == b.EventLogAvailable &&
                string.Equals(a.ExternalProcess, b.ExternalProcess, StringComparison.Ordinal);
        }

        private static SyncSnapshot CloneSnapshot(SyncSnapshot src)
        {
            return new SyncSnapshot
            {
                Kind = src.Kind,
                TargetUtc = src.TargetUtc,
                ScheduledUtc = src.ScheduledUtc,
                TotalSeconds = src.TotalSeconds,
                ForceClose = src.ForceClose,
                EventLogAvailable = src.EventLogAvailable,
                LastSyncUtc = src.LastSyncUtc,
                ExternalProcess = src.ExternalProcess,
                ExternalShutdownType = src.ExternalShutdownType,
                ExternalCreatedUtc = src.ExternalCreatedUtc,
                EventRecordId = src.EventRecordId
            };
        }

        internal static string FormatFriendlyTarget(DateTime targetLocal)
        {
            return Strings.FormatFriendlyTarget(targetLocal);
        }

        internal static string FormatDurationChinese(TimeSpan span)
        {
            return Strings.FormatDuration(span);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            if (eventWatcher != null)
            {
                try
                {
                    eventWatcher.Enabled = false;
                    eventWatcher.EventRecordWritten -= OnEventRecordWritten;
                    eventWatcher.Dispose();
                }
                catch { }
                eventWatcher = null;
            }

            if (debounceTimer != null)
            {
                try { debounceTimer.Dispose(); } catch { }
                debounceTimer = null;
            }
        }

        private sealed class SystemEventInfo
        {
            public int EventId { get; set; }
            public long RecordId { get; set; }
            public DateTime TimeUtc { get; set; }
            public string ProcessName { get; set; }
            public string ShutdownType { get; set; }
            public string Comment { get; set; }
        }

        private sealed class ExecOutput
        {
            public int ExitCode { get; set; }
            public string StdOut { get; set; }
            public string StdErr { get; set; }
        }
    }
}
