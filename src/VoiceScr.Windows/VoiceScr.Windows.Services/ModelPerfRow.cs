namespace VoiceScr.Windows.Services;

public record ModelPerfRow(string Model, int Samples, double AvgAudioSeconds, double AvgTranscribeSeconds, double SpeedFactor);
