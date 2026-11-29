using VoiceInk.Windows.Core;
using VoiceInk.Windows.Services;
using Xunit;

namespace VoiceInk.Windows.Tests;

public class TextProcessorTests
{
    [Fact]
    public void RemoveFillers_RemovesWholeWordFillersOnly()
    {
        var result = TextProcessor.RemoveFillers("So um I think uh this is hummus", new[] { "um", "uh" });
        Assert.DoesNotContain(" um ", " " + result + " ");
        Assert.DoesNotContain(" uh ", " " + result + " ");
        Assert.Contains("hummus", result); // must not be damaged
    }

    [Fact]
    public void StripReasoning_RemovesThinkBlocks()
    {
        Assert.Equal("Hello", TextProcessor.StripReasoning("<think>secret plan</think>\nHello"));
    }

    [Fact]
    public void StripAnnotations_RemovesBlankAudioTag()
    {
        Assert.DoesNotContain("BLANK_AUDIO", TextProcessor.StripAnnotations("Hi [BLANK_AUDIO] there"));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("one two  three", 3)]
    [InlineData(null, 0)]
    public void CountWords_Counts(string? text, int expected) => Assert.Equal(expected, TextProcessor.CountWords(text));

    [Fact]
    public void NormalizeSpaces_CollapsesAndTrims() => Assert.Equal("a b", TextProcessor.NormalizeSpaces("  a    b "));
}

public class ReplacementTests
{
    [Fact]
    public void Variants_AreSplitAndDeduplicated()
    {
        var v = WordReplacementVariants.Parse("btw, BTW , by the way,");
        Assert.Equal(2, v.Count);
    }

    [Fact]
    public void Cycle_IsDetected()
    {
        var existing = new[] { ("a", "b") };
        Assert.True(WordReplacementVariants.WouldCreateCycle(new[] { ("b", "a") }, existing));
        Assert.False(WordReplacementVariants.WouldCreateCycle(new[] { ("b", "c") }, existing));
    }
}

public class PhoneticTests
{
    [Fact]
    public void Matcher_CorrectsMisheardVocabularyWord()
    {
        var m = new PhoneticVocabularyMatcher(new[] { "Kubernetes" });
        Assert.Contains("Kubernetes", m.Correct("we deploy to kubernetis tomorrow"));
    }

    [Fact]
    public void Matcher_LeavesUnrelatedTextAlone()
    {
        var m = new PhoneticVocabularyMatcher(new[] { "Kubernetes" });
        Assert.Equal("the weather is nice", m.Correct("the weather is nice"));
    }
}

public class ModeAndShortcutTests
{
    [Fact]
    public void ModeValidator_RejectsEmptyName()
    {
        var m = new Mode { Name = "  " };
        var issues = ModeValidator.Validate(m, new[] { m });
        Assert.Contains(issues, i => i.Level == ModeIssueLevel.Error);
    }

    [Fact]
    public void ModifierAndFunctionKeys_AreRecognised()
    {
        Assert.True(Shortcut.IsModifierVk(0xA3));   // Right Ctrl
        Assert.False(Shortcut.IsModifierVk(0x41));  // A
        Assert.True(Shortcut.IsFunctionKey(0x71));  // F2
    }
}

public class LocalizationTests
{
    [Fact]
    public void UnknownKey_FallsBackToEnglish() => Assert.Equal("Some brand-new string", Loc.T("Some brand-new string"));

    [Fact]
    public void Format_UsesPlaceholders() => Assert.Contains("5", Loc.F("Words: {0}", 5));
}

public class BackupSecretsTests
{
    const string Enh = "{\"SelectedProviderId\":\"openai\",\"Providers\":{\"openai\":{\"Model\":\"m\",\"ApiKeyProtected\":\"SECRET1\"},\"groq\":{\"ApiKeyProtected\":\"SECRET2\"}}}";

    [Fact]
    public void Strip_BlanksNestedApiKeys()
    {
        var json = BackupService.StripSecrets(Enh);
        Assert.DoesNotContain("SECRET1", json);
        Assert.DoesNotContain("SECRET2", json);
        Assert.Contains("\"Model\": \"m\"", json); // non-secret data kept
    }

    [Fact]
    public void Merge_RestoresExistingKeysIntoStrippedBackup()
    {
        var restored = System.Text.Json.Nodes.JsonNode.Parse(BackupService.StripSecrets(Enh))!;
        BackupService.MergeSecrets(restored, System.Text.Json.Nodes.JsonNode.Parse(Enh));
        var text = restored.ToJsonString();
        Assert.Contains("SECRET1", text);
        Assert.Contains("SECRET2", text);
    }
}
