using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Il2Cpp;

namespace StarBoards;

internal sealed class BoardRecord
{
    public string Image { get; set; } = "";
    public string Sector { get; set; } = "";
    public long GameTicks { get; set; }
}

internal sealed class StoreData
{
    public Dictionary<string, Dictionary<string, BoardRecord>> Slots { get; set; } = new Dictionary<string, Dictionary<string, BoardRecord>>();
}

// Remembers finished billboards per save slot, outside the game's own save file.
// The live set is copied into a slot whenever the game saves there, and restored when that slot loads.
internal static class BoardStore
{
    private static readonly object Gate = new object();
    private static StoreData _data = new StoreData();
    private static Dictionary<string, BoardRecord> _live = new Dictionary<string, BoardRecord>();
    private static bool _readOnly, _session;
    private static string FilePath => Path.Combine(ImageLibrary.Root, "boards.json");

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            _data = JsonSerializer.Deserialize<StoreData>(File.ReadAllText(FilePath)) ?? new StoreData();
            _data.Slots ??= new Dictionary<string, Dictionary<string, BoardRecord>>();
        }
        catch (Exception ex)
        {
            Log.Warn("Could not read boards.json: " + ex.Message);
            try { File.Copy(FilePath, FilePath + ".bad", true); } catch { _readOnly = true; }
            _data = new StoreData();
        }
    }

    private static void Write()
    {
        if (_readOnly) return;
        try
        {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(_data, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, FilePath, true);
        }
        catch (Exception ex) { Log.Warn("Could not save boards.json: " + ex.Message); }
    }

    public static void OnGameLoaded(int slot, bool empty)
    {
        lock (Gate)
        {
            _session = true;
            _live = !empty && _data.Slots.TryGetValue(slot.ToString(), out var d) && d != null
                ? new Dictionary<string, BoardRecord>(d)
                : new Dictionary<string, BoardRecord>();
        }
    }

    public static void OnNewGame() => OnGameLoaded(-1, true);

    public static void OnGameSaved(int slot)
    {
        lock (Gate)
        {
            if (!_session || slot < 0) return;
            string key = slot.ToString();
            if (_live.Count == 0) { if (!_data.Slots.Remove(key)) return; }
            else _data.Slots[key] = new Dictionary<string, BoardRecord>(_live);
            Write();
        }
    }

    public static void OnSlotCleared(int slot)
    {
        lock (Gate) if (_data.Slots.Remove(slot.ToString())) Write();
    }

    private static long Now { get { try { return GalacticTime.ticks; } catch { return 0; } } }

    private static bool Expired(BoardRecord r)
    {
        int days = ModConfig.KeepDays.Value;
        return days > 0 && Now - r.GameTicks > days * TimeSpan.TicksPerDay;
    }

    public static BoardRecord Get(string key)
    {
        lock (Gate) return _live.TryGetValue(key, out var r) && r != null && !Expired(r) ? r : null;
    }

    public static void Put(string key, string image, string sector)
    {
        lock (Gate)
        {
            _session = true;
            _live[key] = new BoardRecord { Image = image ?? "", Sector = sector ?? "", GameTicks = Now };
        }
    }

    public static int Count
    {
        get
        {
            lock (Gate)
            {
                int n = 0;
                foreach (var r in _live.Values) if (r != null && !Expired(r)) n++;
                return n;
            }
        }
    }

    public static void Clear()
    {
        lock (Gate) _live.Clear();
    }
}
