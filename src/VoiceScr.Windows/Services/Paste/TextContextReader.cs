using System;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace VoiceScr.Windows.Services;

/// <summary>Best-effort read of the text around the caret via UI Automation (works in Notepad, Word, WPF/WinForms edits; not in most browsers).</summary>
public static class TextContextReader
{
    public static async Task<(string Before, string After)?> ReadAsync(int timeoutMs = 350)
    {
        var task = Task.Run<(string, string)?>(() =>
        {
            try
            {
                var el = AutomationElement.FocusedElement;
                if (el == null) return null;
                if (!el.TryGetCurrentPattern(TextPattern.Pattern, out var po) || po is not TextPattern tp) return null;
                var sel = tp.GetSelection();
                if (sel == null || sel.Length == 0) return null;
                var r = sel[0];

                var rb = r.Clone();
                rb.MoveEndpointByRange(TextPatternRangeEndpoint.End, r, TextPatternRangeEndpoint.Start);
                rb.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -256);
                var ra = r.Clone();
                ra.MoveEndpointByRange(TextPatternRangeEndpoint.Start, r, TextPatternRangeEndpoint.End);
                ra.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, 256);
                return (rb.GetText(256), ra.GetText(256));
            }
            catch { return null; }
        });
        var done = await Task.WhenAny(task, Task.Delay(timeoutMs));
        return done == task ? task.Result : null;
    }
}
