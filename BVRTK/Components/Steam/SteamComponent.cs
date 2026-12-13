using Steamworks;

namespace BVRTK.Components.Steam;

public static class SteamComponent
{
    #region LifeTime
    private static bool _ok = false;
    
    public static bool Init()
    {
        SteamAPI.RestartAppIfNecessary(new AppId_t(Constants.SteamAppId));
        _ok = SteamAPI.Init();
        Console.WriteLine(_ok ? "Steam connected!" : "Could not connect to Steam");
        RegisterCallbacks();
        return _ok;
    }

    public static void RunCallbacks()
    {
        if(_ok) SteamAPI.RunCallbacks();
    }

    public static void Shutdown()
    {
        if(_ok) SteamAPI.Shutdown();
        _ok = false;
    }
    #endregion

    #region Callbacks
    /// Example callback, not sure if I will actually use it, it's a test implementation.
    private static CallResult<NumberOfCurrentPlayers_t>? _playersResult;
    private static void RegisterCallbacks()
    {
        _playersResult = CallResult<NumberOfCurrentPlayers_t>.Create((r, ioFailure) =>
            Console.WriteLine("Players: {0}, ok: {1}", 
                r.m_cPlayers, 
                !ioFailure && r.m_bSuccess == 1)
            );
        _playersResult.Set(SteamUserStats.GetNumberOfCurrentPlayers());    
    }
    #endregion
}