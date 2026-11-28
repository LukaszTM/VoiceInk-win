namespace VoiceInk.Windows.Services;

public record TriggerTemplate(string Id, string Name, string Icon, (string Name, string Process)[] Apps, string[] Websites);
