using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Linq;
using Aethelgard.BaseClass;
using Aethelgard.Entities;
using Aethelgard.Entities.Monsters;
using Aethelgard.Structs;
using Aethelgard.World;
using Aethelgard.Systems;
using Aethelgard.Data;
using Aethelgard.Net;

namespace Aethelgard.Systems
{

    /// <summary>
    /// Game settings — full parity with Python core/settings.py.
    /// </summary>
    public class Settings
    {
        public int Volume = 7;
        public bool Fullscreen = false;
        public bool ShowFps = false;
        public bool ShowMinimap = true;
        public int[] Resolution = { 1920, 1080 };
        public string? DevConsoleSalt;

        // ── Биндинги (#15): действие → имя клавиши (MonoGame Keys.Parse).
        // Редактируются в settings.json (секция "bindings"), UI не нужен.
        // Значения — имена enum Keys ("W", "Space", "Escape", "D1"…);
        // неизвестные имена игнорируются → работает дефолт.
        public Dictionary<string, string> Bindings = DefaultBindings();

        /// <summary>Дефолтные биндинги — текущая раскладка GameController.</summary>
        public static Dictionary<string, string> DefaultBindings() => new()
        {
            ["MoveUp"] = "W",
            ["MoveDown"] = "S",
            ["MoveLeft"] = "A",
            ["MoveRight"] = "D",
            ["Attack"] = "Space",
            ["Interact"] = "F",
            ["Harvest"] = "E",
            ["QuickPotion"] = "H",
            ["Inventory"] = "I",
            ["Skills"] = "N",
            ["Craft"] = "K",
            ["Stats"] = "C",
            ["Quests"] = "L",
            ["Talk"] = "T",
            ["Bigmap"] = "B",
            ["Bestiary"] = "J",
            ["Pause"] = "Escape",
        };

        public static string SettingsFile => Path.Combine(Config.DataDir, "settings.json");

        public static Settings Load()
        {
            if (!File.Exists(SettingsFile)) return new Settings();
            try
            {
                var json = File.ReadAllText(SettingsFile);
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var s = new Settings();
                if (root.TryGetProperty("volume", out var vol)) s.Volume = vol.GetInt32();
                if (root.TryGetProperty("fullscreen", out var fs)) s.Fullscreen = fs.GetBoolean();
                if (root.TryGetProperty("show_fps", out var fps)) s.ShowFps = fps.GetBoolean();
                if (root.TryGetProperty("show_minimap", out var mm)) s.ShowMinimap = mm.GetBoolean();
                if (root.TryGetProperty("resolution", out var res) && res.ValueKind == JsonValueKind.Array)
                {
                    var list = new List<int>();
                    foreach (var v in res.EnumerateArray()) list.Add(v.GetInt32());
                    if (list.Count >= 2) s.Resolution = new[] { list[0], list[1] };
                }
                if (root.TryGetProperty("dev_console_salt", out var salt)) s.DevConsoleSalt = salt.GetString();
                // Секция "bindings" (#15): старые settings.json без неё
                // остаются на дефолтах, назначенных выше.
                if (root.TryGetProperty("bindings", out var b) && b.ValueKind == JsonValueKind.Object)
                {
                    foreach (var p in b.EnumerateObject())
                    {
                        if (p.Value.ValueKind != JsonValueKind.String) continue;
                        var key = p.Value.GetString();
                        if (!string.IsNullOrEmpty(key)) s.Bindings[p.Name] = key;
                    }
                }
                return s;
            }
            catch
            {
                return new Settings();
            }
        }

        public void Save()
        {
            var tmp = SettingsFile + ".tmp";
            try
            {
                var json = JsonSerializer.Serialize(new Dictionary<string, object?>
                {
                    ["volume"] = Volume,
                    ["fullscreen"] = Fullscreen,
                    ["show_fps"] = ShowFps,
                    ["show_minimap"] = ShowMinimap,
                    ["resolution"] = Resolution,
                    ["dev_console_salt"] = DevConsoleSalt,
                    ["bindings"] = Bindings,
                }, new JsonSerializerOptions { WriteIndented = true });
                Directory.CreateDirectory(Config.DataDir);
                File.WriteAllText(tmp, json);
                if (File.Exists(SettingsFile))
                {
                    // File.Replace меняет файл атомарно и оставляет .bak:
                    // окна «файл удалён, но ещё не записан» больше нет.
                    File.Replace(tmp, SettingsFile, SettingsFile + ".bak");
                }
                else
                {
                    File.Move(tmp, SettingsFile);
                }
            }
            catch
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
        }
    }
}
