using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace VoiceInk.Windows.Services;

public static class TextContextReader
{
	public static async Task<(string Before, string After)?> ReadAsync(int timeoutMs = 350)
	{
		Task<(string, string)?> task = Task.Run(delegate
		{
			try
			{
				AutomationElement focusedElement = AutomationElement.FocusedElement;
				if (focusedElement == null)
				{
					return ((string, string)?)null;
				}
				if (!focusedElement.TryGetCurrentPattern(TextPattern.Pattern, out var patternObject) || !(patternObject is TextPattern textPattern))
				{
					return ((string, string)?)null;
				}
				TextPatternRange[] selection = textPattern.GetSelection();
				if (selection == null || selection.Length == 0)
				{
					return ((string, string)?)null;
				}
				TextPatternRange textPatternRange = selection[0];
				TextPatternRange textPatternRange2 = textPatternRange.Clone();
				textPatternRange2.MoveEndpointByRange(TextPatternRangeEndpoint.End, textPatternRange, TextPatternRangeEndpoint.Start);
				textPatternRange2.MoveEndpointByUnit(TextPatternRangeEndpoint.Start, TextUnit.Character, -256);
				TextPatternRange textPatternRange3 = textPatternRange.Clone();
				textPatternRange3.MoveEndpointByRange(TextPatternRangeEndpoint.Start, textPatternRange, TextPatternRangeEndpoint.End);
				textPatternRange3.MoveEndpointByUnit(TextPatternRangeEndpoint.End, TextUnit.Character, 256);
				return (textPatternRange2.GetText(256), textPatternRange3.GetText(256));
			}
			catch
			{
				return ((string, string)?)null;
			}
		});
		return (await Task.WhenAny(task, Task.Delay(timeoutMs)) == task) ? task.Result : null;
	}
}
