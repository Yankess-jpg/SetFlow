namespace Repbase.Core.Services;

public interface IVibrationService
{
    bool IsSupported { get; }
    void Vibrate(TimeSpan duration);
}
