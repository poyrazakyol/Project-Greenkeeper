using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Greenkeeper.Core
{
    /// <summary>One window size the monitor supports, at its best refresh rate.</summary>
    public readonly struct ScreenSize : IEquatable<ScreenSize>
    {
        public readonly int Width;
        public readonly int Height;
        public readonly int RefreshHz;

        public ScreenSize(int width, int height, int refreshHz = 0)
        {
            Width = width;
            Height = height;
            RefreshHz = refreshHz;
        }

        public bool SameSize(ScreenSize other) => Width == other.Width && Height == other.Height;
        public bool Equals(ScreenSize other) => SameSize(other) && RefreshHz == other.RefreshHz;
        public override bool Equals(object obj) => obj is ScreenSize other && Equals(other);
        public override int GetHashCode() => Width * 397 ^ Height * 31 ^ RefreshHz;
        public override string ToString() => $"{Width} × {Height}";
    }

    /// <summary>The monitor the game window is on.</summary>
    public readonly struct MonitorModes
    {
        public readonly string Name;
        public readonly ScreenSize Native;
        /// <summary>Usable sizes, small to large, each once.</summary>
        public readonly IReadOnlyList<ScreenSize> Sizes;
        /// <summary>Free desktop area for a normal window (without the taskbar).</summary>
        public readonly Vector2Int WorkArea;

        public MonitorModes(string name, ScreenSize native, IReadOnlyList<ScreenSize> sizes, Vector2Int workArea)
        {
            Name = name;
            Native = native;
            Sizes = sizes;
            WorkArea = workArea;
        }
    }

    /// <summary>
    /// Applies the display part of the settings (M.10c): resolution, window
    /// mode, VSync and frame limit. The resolution list belongs to the monitor
    /// the window is on, not to the main one: a laptop and an external screen
    /// give different lists. In the editor the Game view keeps its own size;
    /// everything else runs the same.
    /// </summary>
    public static class DisplaySettings
    {
        /// <summary>Smallest size the UI is laid out for.</summary>
        public const int MinWidth = 1280;
        public const int MinHeight = 720;

        // ---------------------------------------------------------------- pure

        /// <summary>
        /// Raw monitor modes → list for the player: too small and larger than
        /// native ones out, one row per size (refresh rates merged, best kept),
        /// native always in.
        /// </summary>
        public static List<ScreenSize> Usable(IEnumerable<ScreenSize> raw, ScreenSize native)
        {
            var best = new Dictionary<(int, int), int> { [(native.Width, native.Height)] = native.RefreshHz };
            foreach (ScreenSize m in raw)
            {
                bool tooSmall = m.Width < MinWidth || m.Height < MinHeight;
                bool tooLarge = m.Width > native.Width || m.Height > native.Height;
                // Portrait sizes some drivers list for rotated use.
                if (tooSmall || tooLarge || (m.Width < m.Height && native.Width > native.Height))
                {
                    continue;
                }
                best.TryGetValue((m.Width, m.Height), out int hz);
                best[(m.Width, m.Height)] = Math.Max(hz, m.RefreshHz);
            }
            var list = new List<ScreenSize>(best.Count);
            foreach (KeyValuePair<(int w, int h), int> e in best)
            {
                list.Add(new ScreenSize(e.Key.w, e.Key.h, e.Value));
            }
            list.Sort((a, b) => a.Width != b.Width ? a.Width.CompareTo(b.Width) : a.Height.CompareTo(b.Height));
            return list;
        }

        /// <summary>
        /// Sizes to offer: all of the monitor's for a full screen; for a normal
        /// window only those that leave room for its frame and the taskbar.
        /// </summary>
        public static List<ScreenSize> Choices(WindowModeOption mode, in MonitorModes monitor)
        {
            var list = new List<ScreenSize>();
            foreach (ScreenSize m in monitor.Sizes)
            {
                if (mode != WindowModeOption.Windowed || Fits(m, monitor.WorkArea))
                {
                    list.Add(m);
                }
            }
            if (list.Count == 0 && monitor.Sizes.Count > 0)
            {
                list.Add(monitor.Sizes[0]);
            }
            return list;
        }

        /// <summary>
        /// Size to use on this monitor: the stored one if it is on offer, else
        /// the largest on offer (0 × 0, or stored on another monitor).
        /// </summary>
        public static ScreenSize Resolve(in GameSettings s, in MonitorModes monitor)
        {
            List<ScreenSize> choices = Choices(s.WindowMode, monitor);
            foreach (ScreenSize m in choices)
            {
                if (m.Width == s.ResolutionWidth && m.Height == s.ResolutionHeight)
                {
                    return m;
                }
            }
            return choices.Count > 0 ? choices[choices.Count - 1] : monitor.Native;
        }

        private static bool Fits(ScreenSize size, Vector2Int area)
        {
            const int frame = 40; // title bar and borders
            return size.Width <= area.x && size.Height <= area.y - frame;
        }

        public static FullScreenMode ToUnity(WindowModeOption mode) =>
            mode == WindowModeOption.Fullscreen ? FullScreenMode.ExclusiveFullScreen
            : mode == WindowModeOption.Borderless ? FullScreenMode.FullScreenWindow
            : FullScreenMode.Windowed;

        // ------------------------------------------------------------- applying

        /// <summary>VSync and frame limit; takes effect at once and never needs a confirmation.</summary>
        public static void ApplyPacing(in GameSettings s)
        {
            RememberEditorPacing();
            QualitySettings.vSyncCount = s.VSync ? 1 : 0;
            Application.targetFrameRate = s.FrameLimit > 0 ? s.FrameLimit : -1;
        }

        private static (int, int, WindowModeOption)? _requested;

        /// <summary>
        /// Resolution and window mode. Acts only when these settings changed
        /// since the last call: moving a volume bar must not resize a window
        /// the player dragged to another monitor.
        /// </summary>
        public static void ApplyWindow(in GameSettings s)
        {
            (int, int, WindowModeOption) request = (s.ResolutionWidth, s.ResolutionHeight, s.WindowMode);
            if (Application.isEditor || request == _requested)
            {
                return;
            }
            _requested = request;
            ScreenSize size = Resolve(s, CurrentMonitor());
            FullScreenMode mode = ToUnity(s.WindowMode);
            if (Screen.width == size.Width && Screen.height == size.Height && Screen.fullScreenMode == mode)
            {
                return;
            }
            var refresh = new RefreshRate { numerator = (uint)Math.Max(size.RefreshHz, 0), denominator = 1 };
            if (mode == FullScreenMode.ExclusiveFullScreen && size.RefreshHz > 0)
            {
                Screen.SetResolution(size.Width, size.Height, mode, refresh);
            }
            else
            {
                Screen.SetResolution(size.Width, size.Height, mode);
            }
        }

#if UNITY_EDITOR
        private static bool _remembered;
#endif

        /// <summary>Quality settings changed while playing would stay changed in the editor; put them back.</summary>
        private static void RememberEditorPacing()
        {
#if UNITY_EDITOR
            if (_remembered)
            {
                return;
            }
            _remembered = true;
            int vSync = QualitySettings.vSyncCount;
            int target = Application.targetFrameRate;
            void Restore()
            {
                Application.quitting -= Restore;
                QualitySettings.vSyncCount = vSync;
                Application.targetFrameRate = target;
                _remembered = false;
            }
            Application.quitting += Restore;
#endif
        }

        // -------------------------------------------------------------- monitor

        /// <summary>Changes when the window moves to another monitor; cheap enough to ask often.</summary>
        public static long CurrentMonitorId
        {
            get
            {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
                return Win.WindowMonitor().ToInt64();
#else
                return Screen.mainWindowDisplayInfo.name.GetHashCode();
#endif
            }
        }

        public static MonitorModes CurrentMonitor()
        {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (Win.TryRead(Win.WindowMonitor(), out MonitorModes monitor))
            {
                return monitor;
            }
#endif
            DisplayInfo info = Screen.mainWindowDisplayInfo;
            var native = new ScreenSize(info.width, info.height, Mathf.RoundToInt((float)info.refreshRate.value));
            var raw = new List<ScreenSize>();
            foreach (Resolution r in Screen.resolutions)
            {
                raw.Add(new ScreenSize(r.width, r.height, Mathf.RoundToInt((float)r.refreshRateRatio.value)));
            }
            return new MonitorModes(info.name, native, Usable(raw, native), new Vector2Int(info.workArea.width, info.workArea.height));
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        /// <summary>
        /// Windows' own mode list for one monitor. Screen.resolutions does not
        /// say which monitor it describes, so with two screens it is not enough.
        /// </summary>
        public static class Win
        {
            private const int CurrentSettings = -1;
            /// <summary>The desktop's stored mode: stays right while the game holds an exclusive one.</summary>
            private const int DesktopSettings = -2;
            private const uint DefaultToPrimary = 1;

            [StructLayout(LayoutKind.Sequential)]
            private struct Rect
            {
                public int Left, Top, Right, Bottom;
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct MonitorInfo
            {
                public int Size;
                public Rect Monitor;
                public Rect Work;
                public uint Flags;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device;
            }

            [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
            private struct DevMode
            {
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
                public ushort SpecVersion, DriverVersion, Size, DriverExtra;
                public uint Fields;
                public int PositionX, PositionY;
                public uint Orientation, FixedOutput;
                public short Color, Duplex, YResolution, TTOption, Collate;
                [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
                public ushort LogPixels;
                public uint BitsPerPel, PelsWidth, PelsHeight, DisplayFlags, DisplayFrequency;
                public uint IcmMethod, IcmIntent, MediaType, DitherType, Reserved1, Reserved2, PanningWidth, PanningHeight;
            }

            private delegate bool MonitorCallback(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);
            private delegate bool WindowCallback(IntPtr window, IntPtr data);

            [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr window, uint flags);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfoW(IntPtr monitor, ref MonitorInfo info);
            [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplaySettingsW(string device, int mode, ref DevMode result);
            [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint thread, WindowCallback callback, IntPtr data);
            [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
            [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();

            /// <summary>Monitor of the game window (found by thread, so it works without focus).</summary>
            public static IntPtr WindowMonitor()
            {
                _window = IntPtr.Zero;
                EnumThreadWindows(GetCurrentThreadId(), FirstVisible, IntPtr.Zero);
                return MonitorFromWindow(_window, DefaultToPrimary);
            }

            private static IntPtr _window;

            [AOT.MonoPInvokeCallback(typeof(WindowCallback))]
            private static bool FirstVisible(IntPtr window, IntPtr data)
            {
                if (!IsWindowVisible(window))
                {
                    return true;
                }
                _window = window;
                return false;
            }

            public static bool TryRead(IntPtr monitor, out MonitorModes result)
            {
                result = default;
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                var mode = new DevMode { Size = (ushort)Marshal.SizeOf<DevMode>() };
                if (monitor == IntPtr.Zero || !GetMonitorInfoW(monitor, ref info) ||
                    (!EnumDisplaySettingsW(info.Device, DesktopSettings, ref mode) &&
                     !EnumDisplaySettingsW(info.Device, CurrentSettings, ref mode)))
                {
                    return false;
                }
                var native = new ScreenSize((int)mode.PelsWidth, (int)mode.PelsHeight, (int)mode.DisplayFrequency);
                var raw = new List<ScreenSize>();
                for (int i = 0; EnumDisplaySettingsW(info.Device, i, ref mode); i++)
                {
                    raw.Add(new ScreenSize((int)mode.PelsWidth, (int)mode.PelsHeight, (int)mode.DisplayFrequency));
                }
                result = new MonitorModes(info.Device, native, Usable(raw, native),
                    new Vector2Int(info.Work.Right - info.Work.Left, info.Work.Bottom - info.Work.Top));
                return true;
            }
        }
#endif
    }
}
