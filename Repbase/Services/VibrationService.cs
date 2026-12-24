using Repbase.Core.Services;

namespace Repbase.Services;

public sealed class VibrationService : IVibrationService
{
    public bool IsSupported
    {
        get
        {
            try
            {
                return Vibration.Default.IsSupported;
            }
            catch
            {
                return false;
            }
        }
    }

    public void Vibrate(TimeSpan duration)
    {
        try
        {
            if (Vibration.Default.IsSupported)
                Vibration.Default.Vibrate(duration);
        }
        catch (FeatureNotSupportedException)
        {
        }
        catch (PermissionException)
        {
        }
        catch
        {
            // Niektóre nakładki Android potrafią rzucić SecurityException lub inny błąd sprzętowy
        }
    }
}
