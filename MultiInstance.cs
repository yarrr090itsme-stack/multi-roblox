namespace MyRobloxLauncher;

/// <summary>
/// Lets more than one Roblox window run at once.
/// Roblox checks for a named lock called "ROBLOX_singletonMutex" to decide if it is
/// already running. If THIS app grabs that lock first, Roblox cannot, so every
/// Roblox window thinks it is the only one.
///
/// Nothing is injected into Roblox and no Roblox file is changed.
/// It only works if it is turned on BEFORE any Roblox window is open.
/// Roblox updates may change this and stop it from working.
/// </summary>
public static class MultiInstance
{
    private static Mutex? _lock;

    public static bool IsOn => _lock != null;

    /// <summary>Takes the lock. Returns false if Roblox (or something else) already holds it.</summary>
    public static bool TurnOn()
    {
        if (_lock != null) return true;
        var mutex = new Mutex(true, "ROBLOX_singletonMutex", out bool createdNew);
        if (!createdNew)
        {
            mutex.Dispose();
            return false;
        }
        _lock = mutex;
        return true;
    }

    /// <summary>Releases the lock. Roblox windows opened after this behave normally again.</summary>
    public static void TurnOff()
    {
        if (_lock == null) return;
        _lock.ReleaseMutex();
        _lock.Dispose();
        _lock = null;
    }
}
