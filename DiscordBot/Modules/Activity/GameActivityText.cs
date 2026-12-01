using DiscordBot.Entities.Activity;

namespace DiscordBot.Modules.Activity
{
    public static class GameActivityText
    {
        public static string Popular(PopularGame? game, int gapMinutes)
        {
            if (game == null)
                return "За текущие сутки UTC запусков нет.";

            return $"{game.Name} — {Count(game.Players, "игрок", "игрока", "игроков")}, {Count(game.Launches, "запуск", "запуска", "запусков")}, {Duration(game.Seconds)} за сутки UTC.\nВозврат в ту же игру быстрее {gapMinutes} мин. считается одним запуском.";
        }

        public static string Longest(GameSessionModel? session, DateTime now)
        {
            if (session == null)
                return "Подтверждённых непрерывных сессий пока нет.";

            var seconds = GameActivityStats.CurrentSeconds(session, now);
            var state = session.IsOpen ? ", идёт" : "";
            return $"{session.GameName} — {session.UserName}, {Duration(seconds)}, с {Stamp(session.StartedAt)} UTC{state}.";
        }

        public static string Recent(IReadOnlyList<GameSessionModel> sessions, DateTime now)
        {
            if (sessions.Count == 0)
                return "Сохранённых сессий пока нет.";

            return string.Join("\n", sessions.Select((session, index) =>
            {
                var seconds = session.IsOpen && session.StartConfirmed
                    ? GameActivityStats.CurrentSeconds(session, now)
                    : session.DurationSeconds;
                var mark = Mark(session);
                var suffix = mark.Length == 0 ? "" : $", {mark}";
                return $"{index + 1}. {session.GameName} — {session.UserName}, {Stamp(session.StartedAt)} UTC, {Duration(seconds)}{suffix}";
            }));
        }

        public static string NewGames(IReadOnlyList<NewGame> games)
        {
            if (games.Count == 0)
                return "За последние 7 дней новых игр нет.";

            var lines = games.Select((game, index) => $"{index + 1}. {game.Name} — впервые {Stamp(game.FirstSeenAt)} UTC");
            return "Новые игры за 7 дней:\n" + string.Join("\n", lines);
        }

        public static string Mark(GameSessionModel session)
        {
            if (session.IsOpen && session.StartConfirmed)
                return "идёт";
            if (session.IsOpen && !session.StartConfirmed)
                return "идёт, начало не подтверждено";
            if (!session.StartConfirmed && !session.EndConfirmed)
                return "начало и конец не подтверждены";
            if (!session.StartConfirmed)
                return "начало не подтверждено";
            if (!session.EndConfirmed)
                return "конец не подтверждён";
            return "";
        }

        public static string Duration(long seconds)
        {
            if (seconds < 60)
                return $"{seconds} с";

            var span = TimeSpan.FromSeconds(seconds);
            if (span.TotalHours >= 1)
                return $"{(int)span.TotalHours} ч {span.Minutes} мин";
            return $"{(int)span.TotalMinutes} мин";
        }

        private static string Stamp(DateTime value)
        {
            var utc = value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
            return utc.ToString("dd.MM HH:mm");
        }

        private static string Count(int value, string one, string few, string many)
        {
            var word = many;
            var tail = value % 100;
            if (tail < 11 || tail > 14)
            {
                word = (value % 10) switch
                {
                    1 => one,
                    2 or 3 or 4 => few,
                    _ => many
                };
            }

            return $"{value} {word}";
        }
    }
}
