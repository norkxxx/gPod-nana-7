using System;

namespace Nana
{
    // EFT supplies a culture code. Keep display text separate from metadata, paths and preset names.
    internal static class UiText
    {
        public static bool Russian { get; private set; }

        public static void SetCulture(string culture)
        {
            if (string.IsNullOrWhiteSpace(culture))
                return; // Keep the last known choice while EFT reloads its localization data.
            Russian = culture.Equals("ru", StringComparison.OrdinalIgnoreCase)
                || culture.StartsWith("ru-", StringComparison.OrdinalIgnoreCase)
                || culture.StartsWith("ru_", StringComparison.OrdinalIgnoreCase)
                || culture.Equals("Russian", StringComparison.OrdinalIgnoreCase)
                || culture.Equals("rus", StringComparison.OrdinalIgnoreCase);
        }

        public static string T(string ru, string en) => Russian ? ru : en;
        public static string Manage => T("УПРАВЛЕНИЕ  ·  gPod", "MANAGE  ·  gPod");
        public static string PresetName(string name, bool localize)
        {
            if (!localize || Russian)
                return name;
            return name switch
            {
                "Ровно" => "Flat",
                "Бас" => "Bass",
                "Вокал" => "Vocals",
                "Рок" => "Rock",
                "Свой" => "Custom",
                _ => name
            };
        }
    }
}
