using YWML.Src.Plugin.DataClasses;

namespace YWML.Src.Plugin
{
    public static class CPluginCatalog
    {
        public static IReadOnlyList<SPluginGame> Games { get; } =
        [
            new() { Name = "Youkai Watch", Region = "JPN", TitleId = "00040000000CF400" },
            new() { Name = "Youkai Watch 2 Ganso", Region = "JPN", TitleId = "000400000012F900" },
            new() { Name = "Youkai Watch 2 Honke", Region = "JPN", TitleId = "000400000012F800" },
            new() { Name = "Youkai Watch 2 Shinuchi", Region = "JPN", TitleId = "0004000000155100" },
            new() { Name = "Youkai Watch 3 Sukiyaki", Region = "JPN", TitleId = "00040000001AF400" },
            new() { Name = "Youkai Watch 3 Sushi", Region = "JPN", TitleId = "0004000000191000" },
            new() { Name = "Youkai Watch 3 Tempura", Region = "JPN", TitleId = "0004000000191100" },
            new() { Name = "Youkai Watch Busters Akanekodan", Region = "JPN", TitleId = "000400000016C700" },
            new() { Name = "Youkai Watch Busters Shiroinutai", Region = "JPN", TitleId = "000400000016C600" },
            new() { Name = "Youkai Watch Busters 2 Sword", Region = "JPN", TitleId = "00040000001C9400" },
            new() { Name = "Youkai Watch Busters 2 Magnum", Region = "JPN", TitleId = "00040000001C9C00" },
            new() { Name = "YO-KAI WATCH", Region = "EUR", TitleId = "0004000000167800" },
            new() { Name = "YO-KAI WATCH 2 Bony Spirits", Region = "EUR", TitleId = "000400000019AB00" },
            new() { Name = "YO-KAI WATCH 2 Fleshy Souls", Region = "EUR", TitleId = "000400000019AC00" },
            new() { Name = "YO-KAI WATCH 2 Psychic Specters", Region = "EUR", TitleId = "00040000001B2900" },
            new() { Name = "YO-KAI WATCH 3", Region = "EUR", TitleId = "00040000001D6800" },
            new() { Name = "YO-KAI WATCH BLASTERS Red Cat Corps", Region = "EUR", TitleId = "00040000001CEC00" },
            new() { Name = "YO-KAI WATCH BLASTERS White Dog Squad", Region = "EUR", TitleId = "00040000001CF000" },
            new() { Name = "YO-KAI WATCH", Region = "USA", TitleId = "0004000000167700" },
            new() { Name = "YO-KAI WATCH 2 Bony Spirits", Region = "USA", TitleId = "000400000019A900" },
            new() { Name = "YO-KAI WATCH 2 Fleshy Souls", Region = "USA", TitleId = "000400000019AA00" },
            new() { Name = "YO-KAI WATCH 2 Psychic Specters", Region = "USA", TitleId = "00040000001B2700" },
            new() { Name = "YO-KAI WATCH 3", Region = "USA", TitleId = "00040000001D6700" },
            new() { Name = "YO-KAI WATCH BLASTERS Red Cat Corps", Region = "USA", TitleId = "00040000001CEB00" },
            new() { Name = "YO-KAI WATCH BLASTERS White Dog Squad", Region = "USA", TitleId = "00040000001CEF00" }
        ];

        public static bool IsSupported(string? titleId)
        {
            return GetByTitleId(titleId) != null;
        }

        public static SPluginGame? GetByTitleId(string? titleId)
        {
            if (string.IsNullOrWhiteSpace(titleId))
            {
                return null;
            }

            return Games.FirstOrDefault(game => string.Equals(game.TitleId, titleId, StringComparison.OrdinalIgnoreCase));
        }
    }
}
