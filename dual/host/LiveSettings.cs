internal static partial class Program
{
    private static string? ApplyLiveSettings(Settings next, ref Settings active, ref int activeId, Action<Settings> persist)
    {
        if (!TryChord(next.Key, out uint mods, out uint key)) return "撮影キーを確認してください。";
        TryChord(active.Key, out uint oldMods, out uint oldKey);
        int candidate = 0;
        if (activeId == 0 || oldMods != mods || oldKey != key)
        {
            candidate = activeId % 0xbfff + 1;
            // Keep the old registration until the replacement is registered and persisted.
            if (!RegisterHotKey(IntPtr.Zero, candidate, mods, key))
                return next.Key + " を登録できません。他のアプリで使用中か確認してください。設定は変更されていません。";
        }
        try { persist(next); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (candidate != 0) UnregisterHotKey(IntPtr.Zero, candidate);
            return "設定を保存できません。変更前の設定を維持しました。";
        }
        if (candidate != 0)
        {
            if (activeId != 0) UnregisterHotKey(IntPtr.Zero, activeId);
            activeId = candidate;
        }
        active = next;
        return null;
    }

    private static int CheckLiveSettings()
    {
        // Use isolated, uncommon chords and an in-memory settings store.
        var initial = Defaults() with { Key = "Ctrl+Alt+Shift+F10" };
        var next = initial with { Key = "Ctrl+Alt+Shift+F11" };
        var busy = initial with { Key = "Ctrl+Alt+Shift+F8" };
        Settings stored = initial, active = initial;
        int id = 0;
        const int conflictId = 0xbfff;
        TryChord(busy.Key, out uint mods, out uint key);
        if (!RegisterHotKey(IntPtr.Zero, conflictId, mods, key)) return 2;
        try
        {
            void Persist(Settings value) => stored = value;
            bool started = ApplyLiveSettings(initial, ref active, ref id, Persist) is null && id != 0;
            int first = id;
            bool conflict = ApplyLiveSettings(busy, ref active, ref id, Persist) is not null
                && id == first && active == initial && stored == initial;
            bool failedWrite = ApplyLiveSettings(next, ref active, ref id, _ => throw new IOException()) is not null
                && id == first && active == initial && stored == initial;
            bool changed = ApplyLiveSettings(next, ref active, ref id, Persist) is null
                && id != first && active == next && stored == next;
            int second = id;
            var equivalent = next with { Key = "Shift+Ctrl+Alt+F11" };
            bool sameChord = ApplyLiveSettings(equivalent, ref active, ref id, Persist) is null
                && id == second && active == equivalent && stored == equivalent;
            bool previousReleased = ApplyLiveSettings(initial, ref active, ref id, Persist) is null
                && id != second && active == initial && stored == initial;
            Send(new { type = "liveSettings", started, conflict, failedWrite, changed, sameChord, previousReleased });
            return started && conflict && failedWrite && changed && sameChord && previousReleased ? 0 : 1;
        }
        finally
        {
            if (id != 0) UnregisterHotKey(IntPtr.Zero, id);
            UnregisterHotKey(IntPtr.Zero, conflictId);
        }
    }
}