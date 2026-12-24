// Hallow Clock - Font Awesome icons (path data in Icons.g.cs). Buttons get their icon from their label,
// so a label that changes ("Pause" -> "Resume") changes its icon too.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Shapes;

namespace HallowClock
{
    public static partial class Icons
    {
        static readonly Dictionary<string, Geometry> cache = new Dictionary<string, Geometry>();

        // exact label -> icon
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "Timers", "hourglass-half" }, { "Alarms", "bell" }, { "Stopwatch", "stopwatch" }, { "Reminders", "note-sticky" }, { "World clocks", "globe" },
            { "Settings", "gear" }, { "Start", "play" }, { "Resume", "play" }, { "Pause", "pause" }, { "Restart", "rotate-left" }, { "+1 min", "plus" },
            { "Reset", "rotate-left" }, { "x", "xmark" }, { "Add alarm", "plus" }, { "Add", "plus" }, { "Stop", "circle-stop" }, { "Lap", "flag-checkered" },
            { "Dismiss", "check" }, { "Play", "volume-high" }, { "Choose .wav", "folder-open" }, { "Check for updates", "arrows-rotate" }, { "Updating...", "spinner" },
            { "Crash reports", "folder-open" }, { "Quit", "power-off" }, { "Close", "xmark" }, { "OK", "check" }, { "Cancel", "xmark" }, { "Save", "floppy-disk" },
            // 1.2
            { "Edit", "pen" }, { "Rename", "pen" }, { "More", "ellipsis" }, { "Duplicate", "clone" }, { "Skip next", "forward-step" }, { "Don't skip", "rotate-left" },
            { "Preview", "volume-low" }, { "Delete", "trash-can" },
            // 1.3
            { "Start pomodoro", "play" }, { "Next part", "forward-step" }, { "Stop pomodoro", "circle-stop" },
            // 1.6
            { "Focus", "hourglass-half" }, { "Start focus", "play" }, { "Now", "clock" }, { "+15 min", "plus" }, { "Start sleep timer", "moon" }, { "Cancel sleep timer", "xmark" },
            { "Sleep now", "moon" }, { "Shut down now", "power-off" },
            // 1.7
            { "Add countdown", "plus" }, { "Clear passed", "trash-can" }, { "New sequence", "plus" }, { "Add step", "plus" }, { "Skip step", "forward-step" }, { "Start step", "play" }, { "Save and start", "play" },
        };
        static readonly string[][] Prefixes = { new[] { "Update", "download" }, new[] { "Snooze", "bell-slash" } };
        public static string ForLabel(string label)
        {
            if (string.IsNullOrEmpty(label)) return null;
            string n; if (Labels.TryGetValue(label.Trim(), out n)) return n;
            foreach (var p in Prefixes) if (label.StartsWith(p[0], StringComparison.OrdinalIgnoreCase)) return p[1];
            if (System.Text.RegularExpressions.Regex.IsMatch(label, @"^\d+ min$")) return "hourglass-half";   // the timer presets
            return null;
        }
        public static bool Has(string name) { return name != null && Data.ContainsKey(name); }

        public static Geometry Get(string name)
        {
            if (name == null) return null;
            Geometry g;
            if (!cache.TryGetValue(name, out g))
            {
                string d; if (!Data.TryGetValue(name, out d)) return null;
                g = Geometry.Parse(d); g.Freeze(); cache[name] = g;
            }
            return g;
        }

        // A standalone icon.
        public static FrameworkElement Make(string name, double size, Brush fill)
        {
            return new Path { Data = Get(name), Fill = fill, Stretch = Stretch.Uniform, Width = size, Height = size, SnapsToDevicePixels = true };
        }
        // Icon + text for places that aren't styled buttons.
        public static FrameworkElement WithText(string name, string text, double size, Brush fill)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            var ic = Make(name, size, fill); ic.Margin = new Thickness(0, 0, 7, 0); ic.VerticalAlignment = VerticalAlignment.Center;
            sp.Children.Add(ic); sp.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
            return sp;
        }
    }

    // Used by the button styles in Theme.xaml.
    public class IconConv : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { return Icons.Get(Icons.ForLabel(v as string)); }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
    public class IconVis : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { return Icons.ForLabel(v as string) != null ? Visibility.Visible : Visibility.Collapsed; }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
    public class IconGap : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { var s = v as string; return s != null && s.Length > 1 ? new Thickness(0, 0, 7, 0) : new Thickness(0); }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
    public class LabelVis : IValueConverter
    {
        public object Convert(object v, Type t, object p, CultureInfo c) { var s = v as string; return s != null && s.Length == 1 && Icons.ForLabel(s) != null ? Visibility.Collapsed : Visibility.Visible; }
        public object ConvertBack(object v, Type t, object p, CultureInfo c) { throw new NotSupportedException(); }
    }
}
