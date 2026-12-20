using System;

namespace CupheadOnline.Sync
{
    // SceneLoader silently ignores a second load during its transition. Do not
    // change seed, level, mode or load permissions until it can accept the call.
    // Only the host's latest destination matters if several loads overlap.
    internal static class SceneInbox
    {
        static Action _pending;
        internal static bool HasPending => _pending != null;

        static SceneInbox()
        {
            MultiplayerSession.OnSessionEnded += Clear;
        }

        static void Clear() => _pending = null;

        internal static void Receive(Action load)
        {
            if (!MultiplayerSession.IsClient) return;
            _pending = load;
            Update();
        }

        internal static void Update()
        {
            if (_pending == null || SceneLoader.CurrentlyLoading) return;
            var load = _pending;
            Clear();
            if (MultiplayerSession.IsClient) load();
        }
    }
}
