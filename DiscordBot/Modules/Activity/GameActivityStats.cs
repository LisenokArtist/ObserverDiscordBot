using DiscordBot.Entities.Activity;

namespace DiscordBot.Modules.Activity
{
    public sealed record PopularGame(string Name, int Players, int Launches, long Seconds);

    public sealed record NewGame(string Name, DateTime FirstSeenAt);

    public static class GameActivityStats
    {
        public static PopularGame? Popular(IEnumerable<GameSessionModel> sessions, DateTime dayStart, DateTime now, int gapMinutes)
        {
            var dayEnd = dayStart.AddDays(1);
            var relevant = sessions
                .Where(session => OverlapSeconds(session, dayStart, dayEnd, now) > 0 || (session.StartedAt >= dayStart && session.StartedAt < dayEnd))
                .ToList();
            if (relevant.Count == 0)
                return null;

            var gap = TimeSpan.FromMinutes(GameActivityLimits.ClampGap(gapMinutes));
            PopularGame? best = null;
            foreach (var group in relevant.GroupBy(session => session.GameKey))
            {
                var players = group
                    .Where(session => OverlapSeconds(session, dayStart, dayEnd, now) > 0)
                    .Select(session => session.UserId)
                    .Distinct()
                    .Count();
                var launches = CountLaunches(group.Where(session => session.StartedAt >= dayStart && session.StartedAt < dayEnd), gap);
                var seconds = group.Sum(session => OverlapSeconds(session, dayStart, dayEnd, now));
                var name = group.OrderByDescending(session => session.LastSeenAt).First().GameName;
                var candidate = new PopularGame(name, players, launches, seconds);
                if (best == null
                    || candidate.Players > best.Players
                    || (candidate.Players == best.Players && candidate.Launches > best.Launches)
                    || (candidate.Players == best.Players && candidate.Launches == best.Launches && candidate.Seconds > best.Seconds))
                    best = candidate;
            }

            return best;
        }

        public static GameSessionModel? Longest(IEnumerable<GameSessionModel> sessions, DateTime now)
        {
            GameSessionModel? best = null;
            var bestSeconds = -1L;
            foreach (var session in sessions)
            {
                if (!session.StartConfirmed)
                    continue;
                if (!session.IsOpen && !session.EndConfirmed)
                    continue;

                var seconds = session.IsOpen ? Seconds(session.StartedAt, now) : session.DurationSeconds;
                if (seconds > bestSeconds)
                {
                    best = session;
                    bestSeconds = seconds;
                }
            }

            return best;
        }

        public static long CurrentSeconds(GameSessionModel session, DateTime now)
        {
            if (session.IsOpen && session.StartConfirmed)
                return Seconds(session.StartedAt, now);
            return session.DurationSeconds;
        }

        public static IReadOnlyList<NewGame> NewGames(IEnumerable<GameSessionModel> sessions, DateTime now, int limit)
        {
            var from = now - GameActivityLimits.NewGameWindow;
            return sessions
                .GroupBy(session => session.GameKey)
                .Select(group => group.OrderBy(session => session.StartedAt).First())
                .Where(session => session.StartedAt >= from)
                .OrderByDescending(session => session.StartedAt)
                .Take(limit)
                .Select(session => new NewGame(session.GameName, session.StartedAt))
                .ToList();
        }

        public static int CountLaunches(IEnumerable<GameSessionModel> sessions, TimeSpan gap)
        {
            var launches = 0;
            foreach (var group in sessions.GroupBy(session => (session.UserId, session.GameKey)))
            {
                DateTime? previousEnd = null;
                foreach (var session in group.OrderBy(item => item.StartedAt))
                {
                    if (!session.StartConfirmed)
                    {
                        previousEnd = session.EndedAt ?? session.LastSeenAt;
                        continue;
                    }

                    var isNew = previousEnd == null || session.StartedAt - previousEnd.Value >= gap;
                    if (isNew)
                        launches++;
                    previousEnd = session.EndedAt ?? session.LastSeenAt;
                }
            }

            return launches;
        }

        private static long OverlapSeconds(GameSessionModel session, DateTime from, DateTime to, DateTime now)
        {
            var end = session.IsOpen ? now : session.EndedAt ?? session.LastSeenAt;
            var clipStart = session.StartedAt > from ? session.StartedAt : from;
            var clipEnd = end < to ? end : to;
            return Seconds(clipStart, clipEnd);
        }

        private static long Seconds(DateTime start, DateTime end)
        {
            var span = end - start;
            if (span <= TimeSpan.Zero)
                return 0;
            return (long)span.TotalSeconds;
        }
    }
}
